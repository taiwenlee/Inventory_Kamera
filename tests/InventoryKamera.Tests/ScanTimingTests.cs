using InventoryKamera.game;
using Xunit;

namespace InventoryKamera.Tests
{
    public class ScanTimingTests
    {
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
            double shortest = double.MaxValue;
            for (int i = 0; i < 40; i++)
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                Assert.True(PreciseTimer.WaitPrecisely(10));
                shortest = System.Math.Min(shortest, watch.Elapsed.TotalMilliseconds);
            }

            Assert.InRange(shortest, 9, 14);
        }
    }
}
