using System;
using Xunit;

namespace InventoryKamera.Tests
{
    public class ScanEstimateTests
    {
        internal sealed class Settings : IScanSettings
        {
            public bool ScanWeapons { get; init; } = true;
            public bool ScanArtifacts { get; init; } = true;
            public bool ScanCharacters { get; init; } = true;
            public bool ScanCharDevItems { get; init; } = true;
            public bool ScanMaterials { get; init; } = true;
            public int ScanSpeed { get; init; }
            public decimal MinimumWeaponRarity { get; init; } = 3;
            public decimal MinimumArtifactRarity => 4;
            public decimal MinimumWeaponLevel { get; init; } = 20;
            public decimal MinimumArtifactLevel => 0;
            public bool LogScreenshots => false;
            public int OcrConfidenceThreshold => 60;
            public string TravelerName => "";
            public string WandererName => "";
            public int SortByObtained { get; init; }
            public int NumOfCharToScan { get; init; }
            public string Manequin1Name => "";
            public string Manequin2Name => "";
        }

        private double now;

        private void RunStage(ScanEstimate estimate, ScanStage stage, double seconds, int items = 0, int? total = null)
        {
            estimate.Begin(stage);
            if (total.HasValue) estimate.SetTotal(total.Value);
            for (int i = 0; i < items; i++)
            {
                now += seconds / items;
                estimate.ItemScanned();
            }
            if (items == 0) now += seconds;
        }

        private string FullScan(Settings settings, string history = "", int artifacts = 1000)
        {
            var estimate = new ScanEstimate(settings, history, () => now);
            RunStage(estimate, ScanStage.Opening, 6);
            RunStage(estimate, ScanStage.Weapons, 10, 100, 900);
            RunStage(estimate, ScanStage.Artifacts, 100, artifacts, artifacts);
            RunStage(estimate, ScanStage.DevItems, 30, 300);
            RunStage(estimate, ScanStage.Materials, 20, 200);
            RunStage(estimate, ScanStage.Characters, 40);
            RunStage(estimate, ScanStage.Finishing, 5);
            estimate.End();
            Assert.Equal(TimeSpan.Zero, estimate.Remaining);
            return estimate.History;
        }

        [Fact]
        public void RepeatedScan_IsEstimatedFromTheLastOne()
        {
            string history = FullScan(new Settings());
            var estimate = new ScanEstimate(new Settings(), history, () => now);
            Assert.Equal(211, estimate.Remaining.TotalSeconds, 0);

            RunStage(estimate, ScanStage.Opening, 6);
            RunStage(estimate, ScanStage.Weapons, 5, 50, 900);
            Assert.Equal(200, estimate.Remaining.TotalSeconds, 0);
        }

        [Fact]
        public void MoreArtifacts_TakeLonger()
        {
            var estimate = new ScanEstimate(new Settings { ScanWeapons = false, ScanCharDevItems = false, ScanMaterials = false }, FullScan(new Settings()), () => now);
            estimate.Begin(ScanStage.Artifacts);
            estimate.SetTotal(2000);
            Assert.Equal(245, estimate.Remaining.TotalSeconds, 0);
        }

        [Fact]
        public void SlowerPace_RaisesTheEstimate()
        {
            var estimate = new ScanEstimate(new Settings { ScanCharDevItems = false, ScanMaterials = false, ScanCharacters = false }, FullScan(new Settings()), () => now);
            RunStage(estimate, ScanStage.Artifacts, 100, 500, 1000);
            Assert.Equal(105, estimate.Remaining.TotalSeconds, 0);
        }

        [Fact]
        public void ItemCounts_CarryOverToOtherSpeeds()
        {
            string history = FullScan(new Settings(), artifacts: 3000);
            var other = new Settings { ScanSpeed = 2, ScanWeapons = false, ScanCharDevItems = false, ScanMaterials = false, ScanCharacters = false };
            Assert.InRange(new ScanEstimate(other, history, () => now).Remaining.TotalSeconds, 300, 400);
        }

        [Fact]
        public void LimitedScans_DontChangeWhatIsRemembered()
        {
            string history = FullScan(new Settings());
            var estimate = new ScanEstimate(new Settings { SortByObtained = 1, NumOfCharToScan = 2 }, history, () => now);
            RunStage(estimate, ScanStage.Artifacts, 3, 8, 8);
            RunStage(estimate, ScanStage.Characters, 2);
            RunStage(estimate, ScanStage.Finishing, 5);
            estimate.End();
            double before = new ScanEstimate(new Settings(), history, () => now).Remaining.TotalSeconds;
            double after = new ScanEstimate(new Settings(), estimate.History, () => now).Remaining.TotalSeconds;
            Assert.Equal(before, after, 3);
        }

        [Fact]
        public void OneSlowScan_DoesNotSpoilTheNextEstimate()
        {
            string history = FullScan(new Settings(), FullScan(new Settings()));
            var slow = new ScanEstimate(new Settings(), history, () => now);
            RunStage(slow, ScanStage.Characters, 400);
            RunStage(slow, ScanStage.Finishing, 90);
            slow.End();
            Assert.Equal(211, new ScanEstimate(new Settings(), slow.History, () => now).Remaining.TotalSeconds, 0);
        }

        [Fact]
        public void PassingTheUsualWeaponCount_KeepsTimeOnTheClock()
        {
            var estimate = new ScanEstimate(new Settings(), FullScan(new Settings()), () => now);
            RunStage(estimate, ScanStage.Weapons, 30, 300, 900);
            Assert.True(estimate.Remaining.TotalSeconds > 195 + 5);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("broken")]
        [InlineData("{\"0\":null}")]
        [InlineData("{\"0\":{\"Weapons\":null}}")]
        [InlineData("{\"0\":{\"Weapons\":[null]}}")]
        public void UnreadableHistory_IsIgnored(string history)
        {
            for (int speed = 0; speed < 6; speed++)
                Assert.InRange(new ScanEstimate(new Settings { ScanSpeed = speed }, history, () => now).Remaining.TotalMinutes, 2, 30);
        }
    }
}
