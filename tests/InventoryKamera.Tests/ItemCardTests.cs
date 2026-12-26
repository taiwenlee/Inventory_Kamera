using System.Drawing;
using System.Drawing.Imaging;
using Xunit;

namespace InventoryKamera.Tests
{
    public class ItemCardTests
    {
        private static byte[] Sample(string digit, int offset = 0)
        {
            using var card = new Bitmap(980, 1660, PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(card))
            {
                g.Clear(Color.FromArgb(236 - offset, 229 - offset, 216 - offset));
                g.FillRectangle(Brushes.Black, 418, 900, 6, 42);
                if (digit == "8")
                {
                    g.FillRectangle(Brushes.Black, 400, 900, 6, 42);
                    g.FillRectangle(Brushes.Black, 400, 900, 24, 6);
                    g.FillRectangle(Brushes.Black, 400, 918, 24, 6);
                    g.FillRectangle(Brushes.Black, 400, 936, 24, 6);
                }
            }
            return InventoryScraper.SampleCard(card);
        }

        [Fact]
        public void IsSameCard_IgnoresSlightColorNoise()
        {
            Assert.True(InventoryScraper.IsSameCard(Sample("8"), Sample("8", offset: 5)));
        }

        [Fact]
        public void IsSameCard_NoticesASingleChangedDigit()
        {
            Assert.False(InventoryScraper.IsSameCard(Sample("8"), Sample("1")));
        }

        [Fact]
        public void IsSameCard_IsFalseForTheFirstCard()
        {
            Assert.False(InventoryScraper.IsSameCard(null, Sample("8")));
        }
    }
}
