using System.Linq;
using Xunit;

namespace InventoryKamera.Tests
{
    public class NameProfilesTests
    {
        private static readonly NameProfile Mine = new NameProfile { Traveler = "Lumi", Wanderer = "Kuni" };

        private static NameProfiles Reload(NameProfiles profiles, NameProfile inUse = null) =>
            new NameProfiles(profiles.Json, profiles.CurrentName, inUse ?? profiles.Current);

        [Theory]
        [InlineData("")]
        [InlineData(null)]
        [InlineData("not json")]
        [InlineData("[]")]
        [InlineData("[null]")]
        public void FirstUse_KeepsTheNamesAlreadySet(string json)
        {
            var profiles = new NameProfiles(json, "", Mine);
            Assert.Equal(new[] { "Default" }, profiles.Names);
            Assert.Equal("Lumi", profiles.Current.Traveler);
            Assert.Equal("Kuni", profiles.Current.Wanderer);
        }

        [Fact]
        public void Switching_BringsBackEachProfilesNames()
        {
            var profiles = new NameProfiles("", "", Mine);
            profiles.Add("Alt");
            Assert.Equal("", profiles.Current.Traveler);
            Assert.Equal("Wanderer", profiles.Current.Wanderer);

            profiles = Reload(profiles, profiles.Current with { Traveler = "Aeth" });
            profiles.Select("Default");
            Assert.Equal("Lumi", profiles.Current.Traveler);

            profiles = Reload(profiles);
            profiles.Select("alt");
            Assert.Equal("Alt", profiles.CurrentName);
            Assert.Equal("Aeth", profiles.Current.Traveler);
        }

        [Fact]
        public void Renaming_KeepsTheNames()
        {
            var profiles = new NameProfiles("", "", Mine);
            profiles.RenameCurrent(" Main ");
            Assert.Equal("Main", profiles.CurrentName);
            Assert.Equal("Lumi", Reload(profiles).Current.Traveler);
        }

        [Fact]
        public void Deleting_KeepsTheLastProfile()
        {
            var profiles = new NameProfiles("", "", Mine);
            profiles.Add("Alt");
            profiles.DeleteCurrent();
            Assert.Equal("Lumi", profiles.Current.Traveler);
            profiles.DeleteCurrent();
            Assert.Single(profiles.Names);
        }

        private static NameProfiles WithTravelers(params string[] travelers)
        {
            var profiles = new NameProfiles("", "", new NameProfile { Traveler = travelers[0] });
            for (int i = 1; i < travelers.Length; i++)
            {
                profiles.Add("P" + i);
                profiles = Reload(profiles, profiles.Current with { Traveler = travelers[i] });
            }
            return profiles;
        }

        [Theory]
        [InlineData("lumine", "Default")]
        [InlineData("LUMINE", "Default")]
        [InlineData("lumlne", "Default")]
        [InlineData("luminex", "Default")]
        [InlineData("mrsmith", "P1")]
        [InlineData("tail", "P2")]
        [InlineData("tai1", "P2")]
        public void GameName_FindsItsProfile(string scanned, string expected)
        {
            Assert.Equal(new[] { expected }, WithTravelers("Lumine", "Mr. Smith", "Tai1").FindByTraveler(scanned));
        }

        [Theory]
        [InlineData("")]
        [InlineData(null)]
        [InlineData("tai2")]
        [InlineData("lumi")]
        [InlineData("aether")]
        public void UnknownGameName_FindsNoProfile(string scanned)
        {
            Assert.Empty(WithTravelers("Lumine", "", "Tai1").FindByTraveler(scanned));
        }

        [Fact]
        public void ExactGameName_BeatsACloseOne()
        {
            Assert.Equal(new[] { "P1" }, WithTravelers("Lumine", "Lumina").FindByTraveler("lumina"));
        }

        [Fact]
        public void SharedGameName_FindsEveryProfileUsingIt()
        {
            Assert.Equal(new[] { "Default", "P1" }, WithTravelers("Lumine", "lumine").FindByTraveler("lumine"));
        }

        [Fact]
        public void ProfileNames_MustBeFilledInAndDifferent()
        {
            var profiles = new NameProfiles("", "", Mine);
            profiles.Add("Alt");
            Assert.NotNull(profiles.FindNameProblem(" ", renaming: false));
            Assert.NotNull(profiles.FindNameProblem("default", renaming: true));
            Assert.NotNull(profiles.FindNameProblem(new string('a', 41), renaming: false));
            Assert.Null(profiles.FindNameProblem("ALT", renaming: true));
            profiles.Add("alt");
            Assert.Equal(2, profiles.Names.Count());
        }
    }
}
