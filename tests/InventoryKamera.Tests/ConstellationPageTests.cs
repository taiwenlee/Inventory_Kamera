using System.Drawing;
using Xunit;

namespace InventoryKamera.Tests
{
    public class ConstellationPageTests
    {
        private static readonly PointF[] Icons =
        {
            new PointF(1518.5f, 320), new PointF(1564, 412), new PointF(1593, 504.5f),
            new PointF(1593, 597), new PointF(1564, 690), new PointF(1504, 783),
        };

        private static ConstellationPage Normal => new ConstellationPage(9 / 16.0);
        private static ConstellationPage Tall => new ConstellationPage(10 / 16.0);

        private static Bitmap Page(string icons, int extraHeight = 0, int shift = 0)
        {
            var strip = new Bitmap(154, 562 + extraHeight);
            using (var g = Graphics.FromImage(strip))
            {
                g.Clear(Color.FromArgb(40, 30, 90));
                g.TranslateTransform((float)(-ConstellationPage.Left * 1920), shift - 270);
                for (int i = 0; i < icons.Length; i++)
                {
                    float x = Icons[i].X, y = Icons[i].Y;
                    if (icons[i] == ' ') continue;
                    g.FillEllipse(new SolidBrush(Color.FromArgb(25, 20, 30)), x - 25, y - 25, 50, 50);
                    if (icons[i] == 'A') g.DrawEllipse(new Pen(Color.FromArgb(225, 250, 255), 5), x - 27, y - 27, 54, 54);
                    if (icons[i] == 'L') g.FillRectangle(Brushes.White, x - 9, y - 2, 18, 14);
                }
            }
            return strip;
        }

        [Theory]
        [InlineData("LLLLLL", 0)]
        [InlineData("AALLLL", 2)]
        [InlineData("AAAAAA", 6)]
        [InlineData("      ", null)]
        [InlineData("AA LLL", null)]
        [InlineData("LLALLL", null)]
        public void CountActivated_OnlyTrustsACompletePage(string icons, int? expected)
        {
            using (Bitmap page = Page(icons)) Assert.Equal(expected, Normal.CountActivated(page));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(37)]
        [InlineData(60)]
        [InlineData(120)]
        public void CountActivated_FindsTheIconsOnATallScreen(int shift)
        {
            ConstellationPage tall = Tall;
            using (Bitmap blank = Page("      ", 120, shift)) Assert.Null(tall.CountActivated(blank));
            using (Bitmap first = Page("AAALLL", 120, shift)) Assert.Equal(3, tall.CountActivated(first));
            Assert.InRange(tall.Shift, shift - 2, shift + 2);
            using (Bitmap second = Page("LLLLLL", 120, shift)) Assert.Equal(0, tall.CountActivated(second));
            using (Bitmap third = Page("AAAAAA", 120, shift)) Assert.Equal(6, tall.CountActivated(third));
        }

        [Fact]
        public void IsSamePage_NoticesADifferentCharacter()
        {
            using (Bitmap first = Page("AALLLL"))
            using (Bitmap second = Page("AAALLL"))
            {
                ConstellationPage reader = Normal;
                byte[] icons = reader.SampleIcons(first);

                Assert.False(ConstellationPage.IsSamePage(null, icons));
                Assert.True(ConstellationPage.IsSamePage(icons, reader.SampleIcons(first)));
                Assert.False(ConstellationPage.IsSamePage(icons, reader.SampleIcons(second)));
            }
        }
    }
}
