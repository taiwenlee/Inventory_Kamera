using System.Drawing;
using System.Drawing.Imaging;
using Xunit;

namespace InventoryKamera.Tests
{
    public class IsolateColorsTests
    {
        [Fact]
        public void IsolateColors_KeepsOnlyTheGivenColors()
        {
            var cream = Color.FromArgb(236, 229, 216);
            var cyan = Color.FromArgb(56, 252, 252);
            using var source = new Bitmap(3, 1, PixelFormat.Format24bppRgb);
            source.SetPixel(0, 0, cream);
            source.SetPixel(1, 0, cyan);
            source.SetPixel(2, 0, Color.FromArgb(255, 170, 120));

            using var result = GenshinProcesor.IsolateColors(source, 40, cream, cyan);

            Assert.Equal(0, result.GetPixel(0, 0).R);
            Assert.Equal(0, result.GetPixel(1, 0).R);
            Assert.Equal(255, result.GetPixel(2, 0).R);
        }
    }
}
