using System.Collections.Generic;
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
            Assert.Equal("Traveler", traveler.LocationKey);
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
        [InlineData("Level 90 / 90", 90, 90)]
        [InlineData("Level 90 / 90 2", 90, 90)]
        [InlineData("Level 90 /.90 -", 90, 90)]
        [InlineData("abel 95 / 95", 95, 95)]
        [InlineData("Level.90./ 90 -", 90, 90)]
        [InlineData("Level 80 / 90", 80, 90)]
        [InlineData("Level 90 / 100", 90, 100)]
        [InlineData("Level 1/20", 1, 20)]
        public void TryParseLevel_ReadsValidLevels(string text, int level, int maxLevel)
        {
            Assert.True(CharacterScraper.TryParseLevel(text, out int actualLevel, out int actualMax));
            Assert.Equal((level, maxLevel), (actualLevel, actualMax));
        }

        [Theory]
        [InlineData("Level 9Q / 90")]
        [InlineData("Level 9 / 90")]
        [InlineData("Level 90 / 902")]
        [InlineData("Level 95 71 95")]
        [InlineData("Level 90 J 90")]
        [InlineData("")]
        public void TryParseLevel_RejectsMisreads(string text)
        {
            Assert.False(CharacterScraper.TryParseLevel(text, out _, out _));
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

        [Theory]
        [InlineData("Manequin2", "Cryo", "Citlali", 1)]
        [InlineData("Manequin1", "Cryo", "Citlali", 2)]
        [InlineData("Wriothesley", "Cryo", "Citlali", -1)]
        [InlineData("Furina", "Hydro", "Escoffier", 1)]
        [InlineData("Escoffier", "Cryo", "Furina", -1)]
        [InlineData("Citlali", "Cryo", "Citlali", 0)]
        [InlineData("Nahida", "Dendro", "Citlali", 0)]
        [InlineData(null, null, "Citlali", 0)]
        public void TapsToCharacter_FindsTheWayFromTheSelectedSlot(string currentName, string currentElement, string targetName, int expected)
        {
            var slots = new[]
            {
                new CharacterScraper.RosterSlot("Escoffier", "Cryo", 0),
                new CharacterScraper.RosterSlot("Odette", "Cryo", 1),
                new CharacterScraper.RosterSlot("Manequin1", "Cryo", 2),
                new CharacterScraper.RosterSlot("Manequin2", "Cryo", 3),
                new CharacterScraper.RosterSlot("Citlali", "Cryo", 4),
                new CharacterScraper.RosterSlot("Wriothesley", "Cryo", 5),
                new CharacterScraper.RosterSlot("Furina", "Hydro", 6),
            };
            var target = new Character { NameGOOD = targetName, Element = targetName == "Furina" ? "Hydro" : "Cryo" };

            Assert.Equal(expected, CharacterScraper.TapsToCharacter(slots, currentName, currentElement, target, lap: 7));
        }

        [Fact]
        public void TapsToCharacter_FindsTheTraveler()
        {
            var slots = new[]
            {
                new CharacterScraper.RosterSlot("Qiqi", "Cryo", 0),
                new CharacterScraper.RosterSlot("Traveler", "Cryo", 1),
            };
            var traveler = new Character { NameGOOD = "Traveler", Element = "Cryo" };

            Assert.Equal(1, CharacterScraper.TapsToCharacter(slots, "Qiqi", "Cryo", traveler, lap: 0));
        }

        [Theory]
        [InlineData(0, false)]
        [InlineData(1, false)]
        [InlineData(2, true)]
        [InlineData(5, true)]
        public void TalentRecheck_IsSkippedForAClearReadAtFastSpeeds(int speed, bool expected)
        {
            ScanTiming timing = ScanTiming.ForSpeed(speed).timing;
            Assert.Equal(expected, CharacterScraper.NeedsTalentRecheck(timing, new List<int> { 1, 9, 10 }, new List<int> { 1, 4, 4 }, firstRead: true));
        }

        [Fact]
        public void TalentRecheck_StaysWhenTheFirstReadCouldBeWrong()
        {
            var levels = new List<int> { 1, 4, 4 };
            Assert.True(CharacterScraper.NeedsTalentRecheck(ScanTiming.Fastest, levels, new List<int> { 1, 4, 4 }, firstRead: true));
            Assert.True(CharacterScraper.NeedsTalentRecheck(ScanTiming.Fastest, levels, null, firstRead: true));
            Assert.True(CharacterScraper.NeedsTalentRecheck(ScanTiming.Fastest, levels, new List<int> { 1, 9, 10 }, firstRead: false));
        }
    }
}
