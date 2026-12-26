using Xunit;

namespace InventoryKamera.Tests
{
    public class TartagliaPartyTests
    {
        [Theory]
        [InlineData(new[] { 1, 1, 10, 6 }, 2, 0)]
        [InlineData(new[] { 2, 7, 10, 6 }, 2, 4)]
        [InlineData(new[] { 10, 2, 1, 6 }, 0, 2)]
        [InlineData(new[] { 10, 2, 9 }, 0, 3)]
        [InlineData(new[] { 9, 9, 9, 9 }, 6, 0)]
        public void PartySizeWithTartaglia_LeavesOutCharactersWithoutHisBonus(int[] autoLevels, int tartaglia, int expected)
        {
            Assert.Equal(expected, CharacterScraper.PartySizeWithTartaglia(autoLevels, tartaglia));
        }
    }
}
