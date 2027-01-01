using System.Drawing;
using Xunit;

namespace InventoryKamera.Tests
{
    public class OwnerLabelTests
    {
        [Theory]
        [InlineData(255, 231, 186, true)]
        [InlineData(236, 229, 215, false)]
        public void HasOwner_IgnoresThePortrait(int red, int green, int blue, bool expected)
        {
            using (var label = new Bitmap(424, 45))
            using (var graphics = Graphics.FromImage(label))
            {
                graphics.Clear(Color.FromArgb(red, green, blue));
                graphics.FillRectangle(Brushes.Black, 0, 0, 40, label.Height);
                Assert.Equal(expected, InventoryScraper.HasOwner(label));
            }
        }
    }
}
