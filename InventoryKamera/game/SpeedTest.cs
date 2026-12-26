using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;

namespace InventoryKamera.game
{
    internal static class SpeedTest
    {
        private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();

        private const int ArtifactSample = 300;

        public const string Introduction =
            "This scans your characters several times with shorter and shorter constellation waits, and checks every " +
            "result against a normal-speed scan. It takes about 12 minutes.\n\n" +
            "Leave Genshin open with no menu showing, and don't touch the mouse, keyboard or game until it finishes. " +
            "Press Enter to stop early.\n\n" +
            "Nothing is exported.";

        private enum Part { Artifacts, Materials, Characters }

        private sealed class TestSettings : IScanSettings
        {
            private readonly ScanSettings inner = new ScanSettings();
            private readonly Part part;

            public TestSettings(Part part) => this.part = part;

            public bool ScanWeapons => false;
            public bool ScanArtifacts => part == Part.Artifacts;
            public bool ScanCharacters => part == Part.Characters;
            public bool ScanCharDevItems => false;
            public bool ScanMaterials => part == Part.Materials;
            public int ScannerDelay => 0;
            public decimal MinimumWeaponRarity => inner.MinimumWeaponRarity;
            public decimal MinimumArtifactRarity => inner.MinimumArtifactRarity;
            public decimal MinimumWeaponLevel => inner.MinimumWeaponLevel;
            public decimal MinimumArtifactLevel => inner.MinimumArtifactLevel;
            public bool LogScreenshots => false;
            public int OcrConfidenceThreshold => 0;
            public string TravelerName => inner.TravelerName;
            public string WandererName => inner.WandererName;
            public int SortByObtained => 0;
            public int NumOfCharToScan => 0;
            public string Manequin1Name => inner.Manequin1Name;
            public string Manequin2Name => inner.Manequin2Name;
        }

        private static readonly ScanTiming Normal = new ScanTiming();

        private static readonly ScanTiming[] CharacterCandidates =
        {
            ScanTiming.Fast with { Name = "shorter waits", ConstellationHold = 200, ConstellationOpen = 400, ConstellationStep = 240, ConstellationClose = 160 },
            ScanTiming.Fast with { Name = "much shorter waits", ConstellationHold = 160, ConstellationOpen = 240, ConstellationStep = 120, ConstellationClose = 80 },
            ScanTiming.Fast with { Name = "shortest waits", ConstellationHold = 100, ConstellationOpen = 120, ConstellationStep = 80, ConstellationClose = 80 },
        };

        public static string Run(ScanViewModel progressReporter)
        {
            var summary = new StringBuilder();
            ScanTiming.Current = Normal;
            Navigation.SetDelay(0.5);
            try
            {
                ScanTiming.Current = FindFastest(Part.Characters, CharacterCandidates, ScanTiming.Fast, progressReporter, summary) with { ArtifactLimit = 0 };
                summary.AppendLine().Append("The fastest correct settings are on until you close Kamera. Press Start to try them on a full scan.");
            }
            catch (OperationCanceledException)
            {
                ScanTiming.Current = ScanTiming.Fast;
                summary.AppendLine().Append("Stopped early. The earlier fast settings are back on.");
            }
            catch
            {
                ScanTiming.Current = ScanTiming.Fast;
                throw;
            }

            Logger.Info("Speed test result:\n{0}\nNow using: {1}", summary, ScanTiming.Current);
            return summary.ToString();
        }

        private static ScanTiming FindFastest(Part part, ScanTiming[] candidates, ScanTiming fallback, ScanViewModel progressReporter, StringBuilder summary)
        {
            summary.AppendLine($"{part}:");
            var expected = RunOnce(part, Normal, progressReporter, out double normalSeconds);
            summary.AppendLine($"  normal: {normalSeconds:0.0} s, {expected.Count} read");
            if (expected.Count == 0)
            {
                summary.AppendLine("  nothing was read, so this part was skipped");
                return fallback;
            }

            bool Passes(ScanTiming candidate, string label)
            {
                var actual = RunOnce(part, candidate, progressReporter, out double seconds);
                List<string> differences = Compare(expected, actual);
                summary.AppendLine($"  {label}: {seconds:0.0} s, {differences.Count} different");
                foreach (string difference in differences.Take(20))
                    Logger.Warn("Speed test {0} \"{1}\": {2}", part, label, difference);
                return differences.Count == 0;
            }

            var passed = new Stack<ScanTiming>();
            foreach (ScanTiming candidate in candidates)
            {
                if (!Passes(candidate, candidate.Name)) break;
                passed.Push(candidate);
            }

            while (passed.Count > 0)
            {
                ScanTiming fastest = passed.Pop();
                if (Passes(fastest, fastest.Name + ", again")) return fastest;
            }
            return fallback;
        }

        internal static List<string> Compare(Dictionary<string, string> expected, Dictionary<string, string> actual)
        {
            return expected.Keys.Union(actual.Keys)
                .Select(key => (key, was: expected.GetValueOrDefault(key, "(missing)"), now: actual.GetValueOrDefault(key, "(missing)")))
                .Where(item => item.was != item.now)
                .Select(item => $"{item.key}: expected {item.was}, got {item.now}")
                .ToList();
        }

        private static Dictionary<string, string> RunOnce(Part part, ScanTiming timing, ScanViewModel progressReporter, out double seconds)
        {
            Logger.Info("Speed test starting: {0}, {1}", part, timing.Name);
            progressReporter.ResetCounters();
            progressReporter.SetProgramStatus($"Speed test: {part}, {timing.Name}");
            ScanTiming.Current = timing with { ArtifactLimit = ArtifactSample };
            ScanTiming.LastSeconds = 0;

            var scanner = new GameScanner(progressReporter, new TestSettings(part));
            try
            {
                scanner.GatherData();
            }
            catch
            {
                scanner.StopImageProcessorWorkers();
                throw;
            }
            if (GameScanner.CancelRequested) throw new OperationCanceledException();

            seconds = ScanTiming.LastSeconds;
            Dictionary<string, string> results = Describe(part, scanner);
            Logger.Info("Speed test finished: {0}, {1}: {2:0.00} s, {3} read", part, timing.Name, seconds, results.Count);
            Thread.Sleep(2000);
            return results;
        }

        private static Dictionary<string, string> Describe(Part part, GameScanner scanner)
        {
            switch (part)
            {
                case Part.Artifacts:
                    return scanner.Inventory.Artifacts.ToDictionary(a => $"Artifact {a.Id}",
                        a => (a + "Unactivated: " + string.Join(", ", a.unactivatedSubstats)).Replace("\n", "; "));
                case Part.Materials:
                    return scanner.Inventory.Materials.ToDictionary(m => m.name, m => m.count.ToString());
                default:
                    return scanner.Characters.ToDictionary(c => c.NameGOOD,
                        c => $"{c.Element} level {c.Level}{(c.Ascended ? "+" : "")} C{c.Constellation} " +
                             string.Join("/", c.Talents.OrderBy(t => t.Key).Select(t => t.Value)));
            }
        }
    }
}
