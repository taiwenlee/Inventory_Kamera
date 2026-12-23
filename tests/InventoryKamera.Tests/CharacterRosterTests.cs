using InventoryKamera;
using Xunit;

namespace InventoryKamera.Tests
{
    public class CharacterRosterTests
    {
        [Fact]
        public void Matches_TravelerByScreenNameAndElement()
        {
            var traveler = new Character { NameGOOD = "Traveler", Element = "Cryo" };

            Assert.Equal("TravelerCryo", traveler.NameGOOD);
            Assert.True(traveler.Matches("Traveler", "Cryo"));
            Assert.False(traveler.Matches("Traveler", "Pyro"));
        }

        [Fact]
        public void Matches_RejectsAnotherOrUnreadableCharacter()
        {
            var jean = new Character { NameGOOD = "Jean", Element = "Anemo" };

            Assert.True(jean.Matches("Jean", "Anemo"));
            Assert.False(jean.Matches("Sucrose", "Anemo"));
            Assert.False(jean.Matches(null, null));
        }

        [Theory]
        [InlineData(0, 5, 0, 5)]     // unknown roster size: never wraps
        [InlineData(5, 0, 0, -5)]
        [InlineData(0, 3, 108, 3)]
        [InlineData(0, 106, 108, -2)] // shorter to go left past the start
        [InlineData(107, 1, 108, 2)]  // shorter to go right past the end
        [InlineData(50, 40, 108, -10)]
        [InlineData(4, 4, 108, 0)]
        public void SignedTaps_TakesTheShorterWay(int from, int to, int lap, int expected)
        {
            Assert.Equal(expected, CharacterScraper.SignedTaps(from, to, lap));
        }
    }
}
