using System.Linq;
using Xunit;

namespace InventoryKamera.Tests
{
    public class MaterialQuantityTests
    {
        private static double[] Rows(int length, params (int start, int count)[] white)
        {
            var rows = new double[length];
            foreach (var (start, count) in white)
                for (int y = start; y < start + count; y++) rows[y] = 0.9;
            return rows;
        }

        [Fact]
        public void FindQuantityBand_FindsABandFarFromTheEstimate()
        {
            Assert.Equal(40, MaterialScraper.FindQuantityBand(Rows(300, (40, 45)), expectedTop: 129, bandHeight: 44));
        }

        [Fact]
        public void FindQuantityBand_FindsABandThatRunsIntoABrightGap()
        {
            Assert.Equal(128, MaterialScraper.FindQuantityBand(Rows(303, (128, 82)), expectedTop: 129, bandHeight: 44));
        }

        [Theory]
        [InlineData(122, 122)]
        [InlineData(109, -1)]
        public void FindQuantityBand_AcceptsABrightLastRowOnlyWhereExpected(int start, int expected)
        {
            Assert.Equal(expected, MaterialScraper.FindQuantityBand(Rows(303, (start, 303 - start)), expectedTop: 129, bandHeight: 44));
        }

        [Fact]
        public void ClearMarksTouchingEdge_KeepsOnlyMarksInside()
        {
            using (var digits = new System.Drawing.Bitmap(40, 20))
            {
                using (var g = System.Drawing.Graphics.FromImage(digits))
                {
                    g.Clear(System.Drawing.Color.White);
                    g.FillRectangle(System.Drawing.Brushes.Black, 0, 14, 5, 6);
                    g.FillRectangle(System.Drawing.Brushes.Black, 15, 5, 6, 10);
                }

                MaterialScraper.ClearMarksTouchingEdge(digits);

                Assert.Equal(255, digits.GetPixel(2, 17).R);
                Assert.Equal(0, digits.GetPixel(18, 10).R);
            }
        }

        [Theory]
        [InlineData(3840, 2160, 44)]
        [InlineData(3840, 2400, 44)]
        [InlineData(1920, 1080, 22)]
        [InlineData(1920, 1200, 22)]
        public void QuantityHeight_FollowsTheWindowWidth(int width, int height, int pixels)
        {
            Assert.Equal(pixels, (int)(MaterialScraper.QuantityHeightFor(width, height) * height));
        }

        [Fact]
        public void FindQuantityBand_IgnoresACutOffBand()
        {
            Assert.Equal(200, MaterialScraper.FindQuantityBand(Rows(300, (0, 22), (110, 8), (200, 45)), expectedTop: 100, bandHeight: 44));
        }

        [Fact]
        public void FindQuantityBand_PicksTheClosestBand()
        {
            Assert.Equal(120, MaterialScraper.FindQuantityBand(Rows(300, (10, 45), (120, 45)), expectedTop: 100, bandHeight: 44));
        }

        [Fact]
        public void FindQuantityBand_FindsABandAtTheBottomEdge()
        {
            Assert.Equal(255, MaterialScraper.FindQuantityBand(Rows(300, (255, 45)), expectedTop: 200, bandHeight: 44));
        }

        [Fact]
        public void FindQuantityBand_ReportsNoBand()
        {
            Assert.Equal(-1, MaterialScraper.FindQuantityBand(Rows(300, (0, 300)), expectedTop: 100, bandHeight: 44));
        }

        [Theory]
        [InlineData("188|188", 188, true)]
        [InlineData("[74|1071|74|1071", 1071, true)]
        [InlineData("1151|115|115", 115, true)]
        [InlineData("x|65||", 65, false)]
        [InlineData("0|0|LL:", 0, false)]
        [InlineData("a|b|c|d|e", 0, false)]
        public void PickQuantity_NeedsTwoMatchingReads(string reads, int expected, bool sure)
        {
            Assert.Equal((expected, sure), MaterialScraper.PickQuantity(reads.Split('|')));
        }

        [Fact]
        public void PickQuantity_StopsReadingOnceSure()
        {
            int used = 0;
            MaterialScraper.PickQuantity(new[] { "6", "6", "6", "6" }.Select(read => { used++; return read; }));
            Assert.Equal(2, used);
        }
    }
}
