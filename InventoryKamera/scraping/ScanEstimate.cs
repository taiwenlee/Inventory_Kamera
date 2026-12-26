using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace InventoryKamera
{
    internal enum ScanStage { Opening, Weapons, Artifacts, DevItems, Materials, Characters, Finishing }

    internal sealed record StageTime(double Seconds, int Items, string Filter = "");

    internal sealed class ScanEstimate
    {
        private const double TrustPaceAfter = 0.25;
        private const double SmallestShareLeft = 0.03;
        private const int ScansRemembered = 3;

        private readonly object sync = new object();
        private readonly int speed;
        private readonly List<ScanStage> waiting;
        private readonly string weaponFilter;
        private readonly bool limitedArtifacts, limitedCharacters;
        private readonly Dictionary<int, Dictionary<ScanStage, List<StageTime>>> history;
        private readonly Func<double> clock;

        private ScanStage? current;
        private double stageStarted;
        private int? stageTotal;
        private int stageDone;

        internal ScanEstimate(IScanSettings settings, string history, Func<double> clock)
        {
            speed = Math.Clamp(settings.ScanSpeed, 0, ScanTiming.SpeedNames.Length - 1);
            this.history = Parse(history);
            this.clock = clock;
            weaponFilter = $"{settings.MinimumWeaponRarity:0}/{settings.MinimumWeaponLevel:0}";
            limitedArtifacts = settings.SortByObtained > 0;
            limitedCharacters = settings.NumOfCharToScan > 0;
            CharacterLimit = settings.NumOfCharToScan;

            waiting = new List<ScanStage> { ScanStage.Opening };
            if (settings.ScanWeapons) waiting.Add(ScanStage.Weapons);
            if (settings.ScanArtifacts) waiting.Add(ScanStage.Artifacts);
            if (settings.ScanCharDevItems) waiting.Add(ScanStage.DevItems);
            if (settings.ScanMaterials) waiting.Add(ScanStage.Materials);
            if (settings.ScanCharacters) waiting.Add(ScanStage.Characters);
            waiting.Add(ScanStage.Finishing);
        }

        private int CharacterLimit { get; }

        internal string History => JsonConvert.SerializeObject(history);

        internal void Begin(ScanStage stage)
        {
            lock (sync)
            {
                EndStage();
                waiting.RemoveAll(s => s <= stage);
                current = stage;
                stageStarted = clock();
                stageTotal = null;
                stageDone = 0;
            }
        }

        internal void SetTotal(int total)
        {
            lock (sync) stageTotal = total;
        }

        internal void ItemScanned()
        {
            lock (sync) stageDone++;
        }

        internal void End()
        {
            lock (sync)
            {
                EndStage();
                waiting.Clear();
            }
        }

        internal TimeSpan Remaining
        {
            get
            {
                lock (sync)
                {
                    double seconds = waiting.Sum(stage => ExpectedSeconds(stage, ExpectedItems(stage, null)));
                    if (current.HasValue) seconds += CurrentSecondsLeft();
                    return TimeSpan.FromSeconds(seconds);
                }
            }
        }

        private double CurrentSecondsLeft()
        {
            int items = ExpectedItems(current.Value, stageTotal);
            if (current == ScanStage.Weapons && stageDone >= items)
                items = Math.Min(stageTotal ?? int.MaxValue, Math.Max(stageDone + 1, stageDone * 5 / 4));

            double elapsed = clock() - stageStarted;
            double expected = ExpectedSeconds(current.Value, items);
            double left = Math.Max(expected - elapsed, expected * SmallestShareLeft);
            if (stageDone == 0 || items <= 0) return left;

            double share = Math.Min(1, stageDone / (double)items);
            double trust = Math.Min(1, share / TrustPaceAfter);
            double leftAtThisPace = elapsed / share - elapsed;
            return trust * leftAtThisPace + (1 - trust) * left;
        }

        private void EndStage()
        {
            if (!current.HasValue) return;
            ScanStage stage = current.Value;
            current = null;

            if ((stage == ScanStage.Artifacts && limitedArtifacts) || (stage == ScanStage.Characters && limitedCharacters)) return;
            bool countsItems = stage == ScanStage.Weapons || stage == ScanStage.Artifacts || stage == ScanStage.DevItems || stage == ScanStage.Materials;
            if (countsItems && stageDone == 0) return;

            if (!history.TryGetValue(speed, out var times)) history[speed] = times = new Dictionary<ScanStage, List<StageTime>>();
            if (!times.TryGetValue(stage, out var recent)) times[stage] = recent = new List<StageTime>();
            recent.Add(new StageTime(Math.Round(clock() - stageStarted, 1), stageDone, stage == ScanStage.Weapons ? weaponFilter : ""));
            if (recent.Count > ScansRemembered) recent.RemoveAt(0);
        }

        private int ExpectedItems(ScanStage stage, int? total)
        {
            if (stage == ScanStage.Artifacts && total.HasValue) return total.Value;

            string filter = stage == ScanStage.Weapons ? weaponFilter : "";
            StageTime last = history.OrderBy(h => h.Key == speed ? 0 : 1)
                .Select(h => h.Value.GetValueOrDefault(stage)?.LastOrDefault(time => time.Items > 0 && time.Filter == filter))
                .FirstOrDefault(time => time != null);
            int items = last?.Items ?? DefaultItems(stage, total);
            return total.HasValue ? Math.Min(items, total.Value) : items;
        }

        private int DefaultItems(ScanStage stage, int? total)
        {
            switch (stage)
            {
                case ScanStage.Weapons: return weaponFilter == "1/1" ? total ?? 500 : (total ?? 1000) / 6;
                case ScanStage.Artifacts: return 1500;
                case ScanStage.DevItems: return 350;
                case ScanStage.Materials: return 230;
                case ScanStage.Characters: return limitedCharacters ? CharacterLimit : 80;
                default: return 1;
            }
        }

        private double ExpectedSeconds(ScanStage stage, int items)
        {
            var recent = history.GetValueOrDefault(speed)?.GetValueOrDefault(stage);
            if (recent?.Count > 0 && !(stage == ScanStage.Characters && limitedCharacters))
            {
                var paces = recent.Select(time => time.Items > 0 ? time.Seconds / time.Items * items : time.Seconds).OrderBy(s => s).ToList();
                return paces[(paces.Count - 1) / 2];
            }
            return DefaultSecondsPerItem(stage) * items;
        }

        private double DefaultSecondsPerItem(ScanStage stage)
        {
            double slower = new[] { 1, 1, 1, 1.7, 2.7, 3.7 }[speed];
            double Pick(double fastest, double fast, double normal) => speed == 0 ? fastest : speed == 1 ? fast : normal * slower;
            switch (stage)
            {
                case ScanStage.Opening: return Pick(6, 8, 8);
                case ScanStage.Finishing: return 5;
                case ScanStage.Characters: return Pick(0.45, 1.2, 1.4);
                case ScanStage.Artifacts: return Pick(0.08, 0.087, 0.113);
                case ScanStage.Weapons: return Pick(0.085, 0.1, 0.1);
                default: return Pick(0.078, 0.093, 0.134);
            }
        }

        private static Dictionary<int, Dictionary<ScanStage, List<StageTime>>> Parse(string json)
        {
            try
            {
                var parsed = JsonConvert.DeserializeObject<Dictionary<int, Dictionary<ScanStage, List<StageTime>>>>(json ?? "");
                if (parsed != null && parsed.Values.All(times => times != null && times.Values.All(recent => recent != null && recent.All(time => time != null && time.Seconds >= 0))))
                    return parsed;
            }
            catch (JsonException) { }
            return new Dictionary<int, Dictionary<ScanStage, List<StageTime>>>();
        }
    }
}
