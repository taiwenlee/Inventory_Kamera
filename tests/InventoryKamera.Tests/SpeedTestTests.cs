using System.Collections.Generic;
using InventoryKamera.game;
using Xunit;

namespace InventoryKamera.Tests
{
    public class SpeedTestTests
    {
        [Fact]
        public void Compare_FindsChangedMissingAndExtraItems()
        {
            var expected = new Dictionary<string, string> { ["a"] = "1", ["b"] = "2", ["c"] = "3" };
            var actual = new Dictionary<string, string> { ["a"] = "1", ["b"] = "9", ["d"] = "4" };

            Assert.Equal(3, SpeedTest.Compare(expected, actual).Count);
            Assert.Empty(SpeedTest.Compare(expected, expected));
        }

        [Theory]
        [InlineData(new[] { 30.0, 25.0, 20.0 }, 2)]
        [InlineData(new[] { 30.0, 20.4, 20.0 }, 1)]
        [InlineData(new[] { 20.0, 25.0 }, 0)]
        public void PickFastest_KeepsLongerWaitsWhenTheGainIsSmall(double[] seconds, int expected)
        {
            Assert.Equal(expected, SpeedTest.PickFastest(seconds));
        }

        [Fact]
        public void FirstArtifacts_KeepsOnlyTheFirstOnes()
        {
            var artifacts = new Dictionary<string, string> { ["Artifact 9"] = "a", ["Artifact 10"] = "b", ["Artifact 299"] = "c" };

            Assert.Equal(new[] { "Artifact 9" }, SpeedTest.FirstArtifacts(artifacts, 10).Keys);
        }

        [Theory]
        [InlineData(0, 2)]
        [InlineData(1, 4)]
        [InlineData(2, 5)]
        public void OldDelaySettingsKeepTheirSpeed(int scannerDelay, int speed)
        {
            double oldDelay = new[] { 0.5, 1, 1.5 }[scannerDelay];

            Assert.Equal(speed, ScanTiming.SpeedFromOldDelay(scannerDelay));
            Assert.Equal((ScanTiming.Normal, oldDelay), ScanTiming.ForSpeed(speed));
        }

        [Fact]
        public void WaitPrecisely_IsCloseToTheRequestedTime()
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 20; i++) Assert.True(PreciseTimer.WaitPrecisely(10));

            Assert.InRange(watch.Elapsed.TotalMilliseconds, 195, 400);
        }
    }
}
