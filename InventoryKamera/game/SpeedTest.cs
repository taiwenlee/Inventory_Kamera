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

        private const int LongArtifactSample = 900;
        private const int ShortArtifactSample = 300;
        internal const double WorthwhileGain = 0.03;

        public const string Introduction =
            "This scans artifacts, materials and characters again and again with different short waits, " +
            "and checks every result against the Fast setting. It takes about 16 minutes.\n\n" +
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
            public int ScanSpeed => 0;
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

        private static readonly (int hold, int settle)[] MoveSteps = { (25, 15), (25, 8), (25, 1), (22, 15), (22, 8), (20, 15) };

        private static ScanTiming[] Candidates(Part part)
        {
            const int scale = 4;
            ScanTiming start = ScanTiming.Fastest;
            switch (part)
            {
                case Part.Artifacts:
                    return MoveSteps.Select(m => start with
                    {
                        Name = $"press {m.hold} ms, release {m.settle} ms", ArtifactHold = m.hold * scale, ArtifactSettle = m.settle * scale,
                    }).ToArray();
                case Part.Materials:
                    return MoveSteps.Select(m => start with
                    {
                        Name = $"press {m.hold} ms, release {m.settle} ms", MaterialHold = m.hold * scale, MaterialSettle = m.settle * scale,
                    }).ToArray();
                default:
                    return new[] { (20, 12, 30), (20, 12, 17), (17, 5, 17) }.Select(c => start with
                    {
                        Name = $"press {c.Item1} ms, release {c.Item2} ms, talent check {c.Item3} ms",
                        RosterHold = c.Item1 * scale, RosterSettle = c.Item2 * scale, TalentRecheck = c.Item3 * 2,
                    }).ToArray();
            }
        }

        public static string Run(ScanViewModel progressReporter)
        {
            var summary = new StringBuilder();
            Navigation.SetDelay(0.5);
            try
            {
                foreach (Part part in new[] { Part.Artifacts, Part.Materials, Part.Characters })
                {
                    ScanTiming best = FindFastest(part, progressReporter, summary);
                    if (best == null) continue;

                    switch (part)
                    {
                        case Part.Artifacts:
                            ScanTiming.Fastest = ScanTiming.Fastest with { ArtifactHold = best.ArtifactHold, ArtifactSettle = best.ArtifactSettle };
                            break;
                        case Part.Materials:
                            ScanTiming.Fastest = ScanTiming.Fastest with
                            {
                                MaterialHold = best.MaterialHold, MaterialSettle = best.MaterialSettle,
                                WeaponHold = best.MaterialHold, WeaponSettle = best.MaterialSettle,
                            };
                            break;
                        default:
                            ScanTiming.Fastest = ScanTiming.Fastest with
                            {
                                RosterHold = best.RosterHold, RosterSettle = best.RosterSettle, TalentRecheck = best.TalentRecheck,
                            };
                            break;
                    }
                }
                summary.AppendLine().Append("The Fastest speed setting now uses the best results until you close Kamera.");
            }
            catch (OperationCanceledException)
            {
                summary.AppendLine().Append("Stopped early. The Fastest speed setting uses whatever was finished.");
            }
            finally
            {
                Logger.Info("Speed test result:\n{0}\nFastest is now: {1}", summary, ScanTiming.Fastest);
            }
            return summary.ToString();
        }

        private static ScanTiming FindFastest(Part part, ScanViewModel progressReporter, StringBuilder summary)
        {
            summary.AppendLine($"{part}:");
            ScanTiming baseline = ScanTiming.Fast with { ArtifactLimit = LongArtifactSample, OnePictureConstellations = false };
            var expected = RunOnce(part, baseline, progressReporter, out double baselineSeconds);
            summary.AppendLine($"  Fast setting: {baselineSeconds:0.0} s, {expected.Count} read");
            if (expected.Count == 0)
            {
                summary.AppendLine("  nothing was read, so this part was skipped");
                return null;
            }

            bool Passes(ScanTiming candidate, int limit, string label, out double seconds)
            {
                var actual = RunOnce(part, candidate with { ArtifactLimit = limit }, progressReporter, out seconds);
                var wanted = part == Part.Artifacts ? FirstArtifacts(expected, limit) : expected;
                List<string> differences = Compare(wanted, actual);
                summary.AppendLine($"  {label}: {seconds:0.0} s, {differences.Count} different");
                foreach (string difference in differences.Take(20))
                    Logger.Warn("Speed test {0} \"{1}\": {2}", part, label, difference);
                return differences.Count == 0;
            }

            var passed = new List<(ScanTiming timing, double seconds)>();
            foreach (ScanTiming candidate in Candidates(part))
            {
                if (Passes(candidate, ShortArtifactSample, candidate.Name, out double seconds)) passed.Add((candidate, seconds));
            }

            while (passed.Count > 0)
            {
                int pick = PickFastest(passed.Select(p => p.seconds).ToList());
                ScanTiming fastest = passed[pick].timing;
                if (Passes(fastest, LongArtifactSample, fastest.Name + ", long check", out _)) return fastest;
                passed.RemoveAt(pick);
            }
            return null;
        }

        internal static int PickFastest(IReadOnlyList<double> seconds)
        {
            double limit = seconds.Min() * (1 + WorthwhileGain);
            return Enumerable.Range(0, seconds.Count).First(i => seconds[i] <= limit);
        }

        internal static Dictionary<string, string> FirstArtifacts(Dictionary<string, string> artifacts, int limit)
        {
            return artifacts.Where(a => int.Parse(a.Key.Split(' ')[1]) < limit).ToDictionary(a => a.Key, a => a.Value);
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
            ScanTiming.Current = timing;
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
