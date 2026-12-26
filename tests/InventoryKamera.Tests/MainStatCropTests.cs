using Xunit;

namespace InventoryKamera.Tests
{
    public class MainStatCropTests
    {
        [Theory]
        [InlineData(1280, 720, 800)]
        [InlineData(1680, 945, 1050)]
        [InlineData(1920, 1080, 1200)]
        [InlineData(2560, 1440, 1600)]
        public void TallerWindow_DoesNotReachTheValueBelow(int width, int normalHeight, int tallHeight)
        {
            Assert.Equal(width * 9, normalHeight * 16);
            Assert.Equal(width * 10, tallHeight * 16);

            int normal = ArtifactScraper.MainStatHeight((int)(0.7556 * normalHeight), true);
            int tall = ArtifactScraper.MainStatHeight((int)(0.7800 * tallHeight), false);

            Assert.InRange(tall, normal - 1, normal);
        }
    }
}
