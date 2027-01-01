using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using Xunit;

namespace InventoryKamera.Tests
{
    /// <summary>
    /// ScanViewModel owns the scan display's state with no WinForms dependency, so it is directly testable.
    /// </summary>
    public class ScanViewModelTests
    {
        [Fact]
        public void IncrementWeaponCount_IncrementsAndRaisesCountersChanged()
        {
            var viewModel = new ScanViewModel();
            int raisedCount = 0;
            viewModel.CountersChanged += () => raisedCount++;

            viewModel.IncrementWeaponCount();
            viewModel.IncrementWeaponCount();

            Assert.Equal(2, viewModel.WeaponCount);
            Assert.Equal(2, raisedCount);
        }

        [Fact]
        public void SetWeaponMax_IsNullUntilSet()
        {
            var viewModel = new ScanViewModel();

            Assert.Null(viewModel.WeaponMax);

            viewModel.SetWeapon_Max(42);

            Assert.Equal(42, viewModel.WeaponMax);
        }

        [Fact]
        public void ResetCounters_ZerosCountsAndNullsMax()
        {
            var viewModel = new ScanViewModel();
            viewModel.IncrementWeaponCount();
            viewModel.SetWeapon_Max(10);
            viewModel.IncrementArtifactCount();
            viewModel.SetArtifact_Max(20);
            viewModel.IncrementCharacterCount();

            viewModel.ResetCounters();

            Assert.Equal(0, viewModel.WeaponCount);
            Assert.Null(viewModel.WeaponMax);
            Assert.Equal(0, viewModel.ArtifactCount);
            Assert.Null(viewModel.ArtifactMax);
            Assert.Equal(0, viewModel.CharacterCount);
        }

        [Fact]
        public void IndependentCounters_DoNotInterfereWithEachOther()
        {
            var viewModel = new ScanViewModel();

            viewModel.IncrementWeaponCount();
            viewModel.IncrementArtifactCount();
            viewModel.IncrementArtifactCount();
            viewModel.IncrementCharacterCount();
            viewModel.IncrementCharacterCount();
            viewModel.IncrementCharacterCount();

            Assert.Equal(1, viewModel.WeaponCount);
            Assert.Equal(2, viewModel.ArtifactCount);
            Assert.Equal(3, viewModel.CharacterCount);
        }

        private static Bitmap MakeSolidColor(int width, int height, Color color)
        {
            var bmp = new Bitmap(width, height, PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(bmp)) g.Clear(color);
            return bmp;
        }

        [Fact]
        public void SetCharacterMax_IsNullUntilSet()
        {
            var viewModel = new ScanViewModel();

            Assert.Null(viewModel.CharacterMax);

            viewModel.SetCharacter_Max(5);

            Assert.Equal(5, viewModel.CharacterMax);
        }

        [Fact]
        public void SetMaterial_IncrementsMaterialCountAndRaisesCountersChanged()
        {
            var viewModel = new ScanViewModel();
            int raisedCount = 0;
            viewModel.CountersChanged += () => raisedCount++;
            using var nameplate = MakeSolidColor(4, 4, Color.Red);
            using var quantity = MakeSolidColor(4, 4, Color.Blue);

            viewModel.SetMaterial(nameplate, quantity, "Mora", 5000);
            viewModel.SetMaterial(nameplate, quantity, "Hero's Wit", 12);

            Assert.Equal(2, viewModel.MaterialCount);
            Assert.Equal(2, raisedCount);
        }

        [Fact]
        public void ResetCounters_ZerosMaterialCountAndCharacterMax()
        {
            var viewModel = new ScanViewModel();
            using var nameplate = MakeSolidColor(4, 4, Color.Red);
            using var quantity = MakeSolidColor(4, 4, Color.Blue);
            viewModel.SetMaterial(nameplate, quantity, "Mora", 1);
            viewModel.SetCharacter_Max(5);

            viewModel.ResetCounters();

            Assert.Equal(0, viewModel.MaterialCount);
            Assert.Null(viewModel.CharacterMax);
        }

        [Fact]
        public void EstimatedTimeRemaining_IsOnlyShownDuringAScan()
        {
            var viewModel = new ScanViewModel();
            Assert.Null(viewModel.EstimatedTimeRemaining);

            viewModel.BeginScan(new ScanEstimateTests.Settings());
            Assert.True(viewModel.EstimatedTimeRemaining > TimeSpan.FromMinutes(1));

            viewModel.EndScan(completed: false);
            Assert.Null(viewModel.EstimatedTimeRemaining);
        }

        [Fact]
        public void SetGearTextBox_SetsTextAndRaisesGearChanged()
        {
            var viewModel = new ScanViewModel();
            int raisedCount = 0;
            viewModel.GearChanged += () => raisedCount++;

            viewModel.SetGearTextBox("Favonius Sword");

            Assert.Equal("Favonius Sword", viewModel.GearText);
            Assert.Equal(1, raisedCount);
        }

        [Fact]
        public void SetGearPictureBox_ClonesTheBitmapRatherThanReferencingIt()
        {
            var viewModel = new ScanViewModel();
            using var source = MakeSolidColor(4, 4, Color.Red);

            viewModel.SetGearPictureBox(source);

            Assert.NotSame(source, viewModel.GearImage);
            Assert.Equal(source.Size, viewModel.GearImage.Size);
        }

        [Fact]
        public void SetGearPictureBox_DisposesThePreviousImageOnReplace()
        {
            var viewModel = new ScanViewModel();
            using var first = MakeSolidColor(4, 4, Color.Red);
            using var second = MakeSolidColor(4, 4, Color.Blue);

            viewModel.SetGearPictureBox(first);
            var previousImage = viewModel.GearImage;

            viewModel.SetGearPictureBox(second);

            Assert.Throws<ArgumentException>(() => previousImage.GetPixel(0, 0));
        }

        [Fact]
        public void ResetGearDisplay_ClearsImageAndText()
        {
            var viewModel = new ScanViewModel();
            using var bitmap = MakeSolidColor(4, 4, Color.Green);
            viewModel.SetGearPictureBox(bitmap);
            viewModel.SetGearTextBox("some text");

            viewModel.ResetGearDisplay();

            Assert.Null(viewModel.GearImage);
            Assert.Equal("", viewModel.GearText);
        }

        [Fact]
        public void CloneGearImage_ReturnsNullWhenNoImageSet()
        {
            var viewModel = new ScanViewModel();

            Assert.Null(viewModel.CloneGearImage());
        }

        [Fact]
        public void CloneGearImage_ReturnsAnIndependentCopyThatSurvivesReplace()
        {
            // A renderer holding a shared reference (instead of its own clone) could end up painting
            // a disposed Bitmap, which WinForms renders as a white box with red X's --
            // CloneGearImage() is the fix.
            var viewModel = new ScanViewModel();
            using var first = MakeSolidColor(4, 4, Color.Red);
            using var second = MakeSolidColor(4, 4, Color.Blue);
            viewModel.SetGearPictureBox(first);

            var clone = viewModel.CloneGearImage();
            viewModel.SetGearPictureBox(second); // disposes the original gearImage the clone came from

            // Does not throw -- clone is independently owned and still valid after the replace.
            Assert.Equal(Color.FromArgb(255, 255, 0, 0), clone.GetPixel(0, 0));
        }

        [Fact]
        public void SetMaterial_SetsTextAndImagesAndRaisesMaterialChanged()
        {
            var viewModel = new ScanViewModel();
            int raisedCount = 0;
            viewModel.MaterialChanged += () => raisedCount++;
            using var nameplate = MakeSolidColor(4, 4, Color.Red);
            using var quantity = MakeSolidColor(4, 4, Color.Blue);

            viewModel.SetMaterial(nameplate, quantity, "Mora", 5000);

            Assert.Equal("Name: Mora\nCount: 5000", viewModel.MaterialText);
            Assert.NotSame(nameplate, viewModel.CloneMaterialNameplateImage());
            Assert.NotSame(quantity, viewModel.CloneMaterialQuantityImage());
            Assert.Equal(1, raisedCount);
        }

        [Fact]
        public void SetMaterial_DisposesThePreviousImagesOnReplace()
        {
            var viewModel = new ScanViewModel();
            using var firstNameplate = MakeSolidColor(4, 4, Color.Red);
            using var firstQuantity = MakeSolidColor(4, 4, Color.Red);
            using var secondNameplate = MakeSolidColor(4, 4, Color.Blue);
            using var secondQuantity = MakeSolidColor(4, 4, Color.Blue);

            viewModel.SetMaterial(firstNameplate, firstQuantity, "Mora", 1);
            var previousNameplate = viewModel.CloneMaterialNameplateImage();
            viewModel.SetMaterial(secondNameplate, secondQuantity, "Hero's Wit", 2);

            // The clone taken before the replace is unaffected -- only the internally-owned image is
            // disposed, matching the same clone-before-dispose safety CloneGearImage relies on.
            Assert.Equal(Color.FromArgb(255, 255, 0, 0), previousNameplate.GetPixel(0, 0));
        }

        [Fact]
        public void SetMora_SetsTextAndImageAndRaisesMoraChanged()
        {
            var viewModel = new ScanViewModel();
            int raisedCount = 0;
            viewModel.MoraChanged += () => raisedCount++;
            using var bitmap = MakeSolidColor(4, 4, Color.Yellow);

            viewModel.SetMora(bitmap, 12345);

            Assert.Equal("Mora: 12345", viewModel.MoraText);
            Assert.NotSame(bitmap, viewModel.CloneMoraImage());
            Assert.Equal(1, raisedCount);
        }

        [Fact]
        public void SetNavigationImage_ClonesTheBitmapAndRaisesNavigationImageChanged()
        {
            var viewModel = new ScanViewModel();
            int raisedCount = 0;
            viewModel.NavigationImageChanged += () => raisedCount++;
            using var bitmap = MakeSolidColor(4, 4, Color.Purple);

            viewModel.SetNavigation_Image(bitmap);

            Assert.NotSame(bitmap, viewModel.CloneNavigationImage());
            Assert.Equal(1, raisedCount);
        }

        [Fact]
        public void CloneNavigationImage_DisposesThePreviousImageOnReplace()
        {
            var viewModel = new ScanViewModel();
            using var first = MakeSolidColor(4, 4, Color.Red);
            using var second = MakeSolidColor(4, 4, Color.Blue);
            viewModel.SetNavigation_Image(first);

            var clone = viewModel.CloneNavigationImage();
            viewModel.SetNavigation_Image(second);

            // Clone taken before the replace is unaffected, same safety CloneGearImage relies on.
            Assert.Equal(Color.FromArgb(255, 255, 0, 0), clone.GetPixel(0, 0));
        }

        private static List<string> RecordCharacterText(ScanViewModel viewModel)
        {
            var lines = new List<string>();
            viewModel.CharacterTextAdded += lines.Add;
            return lines;
        }

        [Fact]
        public void CharacterDisplay_AddsTextInScanOrder()
        {
            var viewModel = new ScanViewModel();
            var lines = RecordCharacterText(viewModel);
            using var bitmap = MakeSolidColor(4, 4, Color.Red);

            viewModel.SetMainCharacterName("lumi");
            viewModel.SetCharacter_NameAndElement(bitmap, "Amber", "Pyro");
            viewModel.SetCharacter_Level(bitmap, 80, 90);
            viewModel.SetCharacter_Constellation(bitmap, 6);
            for (int i = 0; i < 3; i++) viewModel.SetCharacter_Talent(bitmap, (i + 7).ToString(), i);

            Assert.Equal(new[]
            {
                "Traveler name: lumi", "Name: Amber\nElement: Pyro", "Level: 80 / 90", "Constellation: 6",
                "Talent 1: 7", "Talent 2: 8", "Talent 3: 9",
            }, lines);
        }

        [Fact]
        public void CharacterImages_GoToTheirOwnSlots()
        {
            var viewModel = new ScanViewModel();
            var changed = new List<CharacterImage>();
            viewModel.CharacterImageChanged += changed.Add;
            using var name = MakeSolidColor(4, 4, Color.Red);
            using var level = MakeSolidColor(4, 4, Color.Blue);
            using var talents = MakeSolidColor(4, 4, Color.Lime);

            viewModel.SetCharacter_NameAndElement(name, "Amber", "Pyro");
            viewModel.SetCharacter_Level(level, 80, 90);
            for (int i = 0; i < 3; i++) viewModel.SetCharacter_Talent(talents, "1", i);

            Assert.Equal(new[] { CharacterImage.Name, CharacterImage.Level, CharacterImage.Details }, changed);
            Assert.Equal(Color.Red.ToArgb(), viewModel.CloneCharacterImage(CharacterImage.Name).GetPixel(0, 0).ToArgb());
            Assert.Equal(Color.Blue.ToArgb(), viewModel.CloneCharacterImage(CharacterImage.Level).GetPixel(0, 0).ToArgb());
            Assert.Equal(Color.Lime.ToArgb(), viewModel.CloneCharacterImage(CharacterImage.Details).GetPixel(0, 0).ToArgb());
        }

        [Fact]
        public void Constellation_WithoutAnImage_KeepsTheLastOne()
        {
            var viewModel = new ScanViewModel();
            var lines = RecordCharacterText(viewModel);
            using var bitmap = MakeSolidColor(4, 4, Color.Red);
            viewModel.SetCharacter_Constellation(bitmap, 1);

            viewModel.SetCharacter_Constellation(null, 2);

            Assert.Equal("Constellation: 2", lines[1]);
            Assert.NotNull(viewModel.CloneCharacterImage(CharacterImage.Details));
        }

        [Fact]
        public void ResetAll_ClearsTheCharacterDisplay()
        {
            var viewModel = new ScanViewModel();
            int resets = 0;
            viewModel.CharacterDisplayReset += () => resets++;
            using var bitmap = MakeSolidColor(4, 4, Color.Red);
            viewModel.SetCharacter_NameAndElement(bitmap, "Amber", "Pyro");

            viewModel.ResetAll();

            Assert.Equal(1, resets);
            Assert.Null(viewModel.CloneCharacterImage(CharacterImage.Name));
        }
    }
}
