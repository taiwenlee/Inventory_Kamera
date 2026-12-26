using System.Drawing;
using Xunit;

namespace InventoryKamera.Tests
{
    public class SortSwitchTests
    {
        private static readonly Color Gold = Color.FromArgb(211, 188, 142);

        [Fact]
        public void GoldShare_IsLowWhenOnlyTheCrossIsGold()
        {
            using (var off = new Bitmap(21, 23))
            using (var g = Graphics.FromImage(off))
            using (var pen = new Pen(Gold, 3))
            {
                g.Clear(Color.FromArgb(54, 62, 80));
                g.FillEllipse(Brushes.Linen, 0, 2, 19, 19);
                g.DrawLine(pen, 6, 8, 14, 16);
                g.DrawLine(pen, 14, 8, 6, 16);
                Assert.InRange(ArtifactScraper.GoldShare(off), 0.01, 0.35);
            }
        }

        [Fact]
        public void GoldShare_IsHighWhenTheSwitchIsOn()
        {
            using (var on = new Bitmap(21, 23))
            using (var g = Graphics.FromImage(on))
            {
                g.Clear(Gold);
                g.FillRectangle(Brushes.Linen, 0, 0, 21, 2);
                Assert.True(ArtifactScraper.GoldShare(on) > 0.8);
            }
        }
    }
}
