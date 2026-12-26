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
            var watch = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 20; i++) Assert.True(PreciseTimer.WaitPrecisely(10));

            Assert.InRange(watch.Elapsed.TotalMilliseconds, 195, 400);
        }
    }
}
