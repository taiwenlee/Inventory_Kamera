using InventoryKamera.game;
using InventoryKamera.ui;
using Nefarius.ViGEm.Client.Targets.Xbox360;
using Xunit;

namespace InventoryKamera.Tests
{
    public class ControllerButtonTests
    {
        [Fact]
        public void ButtonToPress_SwapsOnlyAAndB()
        {
            Assert.Equal(Xbox360Button.B, GameController.ButtonToPress(Xbox360Button.A, true));
            Assert.Equal(Xbox360Button.A, GameController.ButtonToPress(Xbox360Button.B, true));
            Assert.Equal(Xbox360Button.Start, GameController.ButtonToPress(Xbox360Button.Start, true));
            Assert.Equal(Xbox360Button.A, GameController.ButtonToPress(Xbox360Button.A, false));
            Assert.Equal(Xbox360Button.B, GameController.ButtonToPress(Xbox360Button.B, false));
        }

        [Theory]
        [InlineData(0, true, true)]
        [InlineData(0, false, false)]
        [InlineData(1, true, false)]
        [InlineData(2, false, true)]
        public void ChoosesDark_FollowsWindowsUnlessAThemeIsPicked(int theme, bool windowsIsDark, bool expected) =>
            Assert.Equal(expected, UiTheme.ChoosesDark(theme, windowsIsDark));
    }
}
