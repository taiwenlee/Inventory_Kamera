using System.Drawing;
using System.Drawing.Imaging;
using Xunit;

namespace InventoryKamera.Tests
{
    public class LockIconTests
    {
        private static Bitmap Icon(double lockedShare, int offset = 0)
        {
            int Mix(int unlocked, int locked) => (int)(unlocked + (locked - unlocked) * lockedShare) + offset;

            var icon = new Bitmap(37, 36, PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(icon))
            using (var brush = new SolidBrush(Color.FromArgb(Mix(243, 70), Mix(238, 80), Mix(232, 100))))
            {
                g.Clear(Color.FromArgb(236, 229, 216));
                g.FillRectangle(brush, 3, 3, 31, 30);
            }
            return icon;
        }

        [Theory]
        [InlineData(74, 71)]
        [InlineData(49, 47)]
        [InlineData(37, 35)]
        [InlineData(32, 35)]
        [InlineData(27, 30)]
        [InlineData(24, 27)]
        public void IsLocked_ChecksTheSamePartOfTheIconAtEverySize(int width, int height)
        {
            using (var icon = new Bitmap(width, height, PixelFormat.Format24bppRgb))
            using (var g = Graphics.FromImage(icon))
            using (var button = new SolidBrush(Color.FromArgb(70, 80, 100)))
            {
                g.Clear(Color.FromArgb(236, 229, 216));
                g.FillRectangle(button, width * 0.1f, width * 0.1f, width * 0.8f, width * 0.8f);
                g.FillRectangle(Brushes.Salmon, width * 0.3f, width * 0.3f, width * 0.4f, width * 0.4f);
                Assert.True(InventoryScraper.IsLocked(icon, 0.2));
            }
        }

        private static (bool locked, int reads) Read(ref byte[] unlockedIcon, params double[] frames)
        {
            int reads = 0;
            using (var icon = InventoryScraper.WaitForLockIcon(Icon(frames[0]), 0.2, ref unlockedIcon,
                () => Icon(frames[System.Math.Min(++reads, frames.Length - 1)])))
                return (InventoryScraper.IsLocked(icon, 0.2), reads);
        }

        [Fact]
        public void LockedIcon_IsNotReadAgain()
        {
            byte[] unlockedIcon = null;
            Assert.Equal((true, 0), Read(ref unlockedIcon, 1));
        }

        [Fact]
        public void KnownUnlockedIcon_IsNotReadAgain()
        {
            byte[] unlockedIcon = InventoryScraper.SampleCard(Icon(0, offset: 2));
            Assert.Equal((false, 0), Read(ref unlockedIcon, 0));
        }

        [Theory]
        [InlineData(0.1)]
        [InlineData(0.5)]
        [InlineData(0.9)]
        public void LockStillFadingIn_IsReadAsLocked(double firstFrame)
        {
            byte[] unlockedIcon = InventoryScraper.SampleCard(Icon(0));
            Assert.Equal((true, 2), Read(ref unlockedIcon, firstFrame, 0.93, 1));
        }

        [Fact]
        public void FirstUnlockedIcon_IsRemembered()
        {
            byte[] unlockedIcon = null;
            Assert.Equal((false, 1), Read(ref unlockedIcon, 0, 0));
            Assert.Equal((false, 0), Read(ref unlockedIcon, 0));
        }

        [Fact]
        public void IconThatNeverSettles_StopsBeingRead()
        {
            byte[] unlockedIcon = null;
            int reads = 0;
            using (var icon = InventoryScraper.WaitForLockIcon(Icon(0.2), 0.2, ref unlockedIcon,
                () => Icon(++reads % 2 == 0 ? 0.2 : 0.4)))
                Assert.False(InventoryScraper.IsLocked(icon, 0.2));
            Assert.Equal(12, reads);
            Assert.Null(unlockedIcon);
        }
    }
}
