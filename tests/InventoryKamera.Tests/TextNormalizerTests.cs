using Newtonsoft.Json.Linq;
using System.Collections.Generic;
using Xunit;

namespace InventoryKamera.Tests
{
    public class TextNormalizerTests
    {
        [Fact]
        public void FindClosestGearSlot_ReturnsFirstContainedSlot()
        {
            var gearSlots = new List<string> { "flower", "plume", "sands" };

            Assert.Equal("flower", TextNormalizer.FindClosestGearSlot("theflower", gearSlots));
            Assert.Equal("noise", TextNormalizer.FindClosestGearSlot("noise", gearSlots));
        }

        [Fact]
        public void FindClosestStat_ReturnsExactMatch()
        {
            var stats = new Dictionary<string, string> { ["critrate"] = "critRate_", ["critdmg"] = "critDMG_" };

            Assert.Equal("critRate_", TextNormalizer.FindClosestStat("critrate", stats));
        }

        [Fact]
        public void FindClosestStat_FuzzyMatchesTypos()
        {
            var stats = new Dictionary<string, string> { ["elementalmastery"] = "eleMas" };

            // One-character typo in a longer string stays above the default 90% similarity threshold.
            Assert.Equal("eleMas", TextNormalizer.FindClosestStat("elementalmaster1", stats));
        }

        [Fact]
        public void FindClosestStat_ReturnsEmptyWhenNoConfidentMatch()
        {
            // FindClosestInDict reassigns `source` to the fuzzy-match result (empty when nothing
            // clears the confidence threshold), so a total miss returns "", not the original input.
            var stats = new Dictionary<string, string> { ["critrate"] = "critRate_" };

            Assert.Equal("", TextNormalizer.FindClosestStat("completelydifferent", stats));
        }

        [Fact]
        public void FindClosestMaterialName_ReturnsEmptyWhenNoMatch()
        {
            var materials = new Dictionary<string, string> { ["mora"] = "Mora" };

            Assert.Equal("Mora", TextNormalizer.FindClosestMaterialName("mora", materials));
            Assert.Equal("", TextNormalizer.FindClosestMaterialName("unknownitem", materials));
        }

        [Fact]
        public void FindClosestDevelopmentName_FallsBackFromDevItemsToMaterials()
        {
            var devItems = new Dictionary<string, string> { ["heroswit"] = "Hero's Wit" };
            var materials = new Dictionary<string, string> { ["mora"] = "Mora" };

            Assert.Equal("Hero's Wit", TextNormalizer.FindClosestDevelopmentName("heroswit", devItems, materials));
            Assert.Equal("Mora", TextNormalizer.FindClosestDevelopmentName("mora", devItems, materials));
        }

        [Fact]
        public void FindClosestCharacterName_PrefersCustomName()
        {
            var characterJson = new JObject { ["CustomName"] = "MyDiluc", ["GOOD"] = "Diluc" };
            var characters = new Dictionary<string, JObject> { ["diluc"] = characterJson };

            Assert.Equal("Diluc", TextNormalizer.FindClosestCharacterName("MyDiluc", characters));
        }

        [Theory]
        [InlineData("aventi", "anemo", "Venti")]
        [InlineData("aventi", "pyro", "")]
        [InlineData("jeanventi", "anemo", "")]
        [InlineData("danica", "electro", "")]
        [InlineData("", "anemo", "")]
        [InlineData("aventi", "", "")]
        public void FindContainedCharacterName_NeedsOneClearMatchOfTheSameElement(string text, string element, string expected)
        {
            var characters = new Dictionary<string, JObject>
            {
                ["venti"] = new JObject { ["GOOD"] = "Venti", ["Element"] = new JArray("anemo") },
                ["jean"] = new JObject { ["GOOD"] = "Jean", ["Element"] = new JArray("anemo") },
                ["manequin1"] = new JObject { ["GOOD"] = "Manequin1", ["CustomName"] = "ani", ["Element"] = new JArray("anemo", "electro") },
            };

            Assert.Equal(expected, TextNormalizer.FindContainedCharacterName(text, element, characters));
        }

        [Fact]
        public void FindContainedCharacterName_RejectsTwoPossibleNames()
        {
            var characters = new Dictionary<string, JObject>
            {
                ["venti"] = new JObject { ["GOOD"] = "Venti", ["Element"] = new JArray("anemo") },
                ["manequin1"] = new JObject { ["GOOD"] = "Manequin1", ["CustomName"] = "Vent", ["Element"] = new JArray("anemo") },
            };

            Assert.Equal("", TextNormalizer.FindContainedCharacterName("aventi", "anemo", characters));
        }

        [Fact]
        public void FindClosestSetName_MatchesExactKey()
        {
            var setJson = new JObject { ["GOOD"] = "GladiatorsFinale" };
            var artifacts = new Dictionary<string, JObject> { ["gladiatorsfinale"] = setJson };

            Assert.Equal("GladiatorsFinale", TextNormalizer.FindClosestSetName("gladiatorsfinale", artifacts));
        }

        [Fact]
        public void FindClosestArtifactSetFromArtifactName_MatchesByNormalizedArtifactName()
        {
            // "artifacts" is a JObject keyed by slot (flower/plume/...), .Values() enumerates the
            // per-slot artifact JObjects -- not a JArray.
            var artifactEntry = new JObject { ["normalizedName"] = "gladiatorsnostalgia" };
            var artifactsBySlot = new JObject { ["flower"] = artifactEntry };
            var setJson = new JObject { ["GOOD"] = "GladiatorsFinale", ["artifacts"] = artifactsBySlot };
            var artifacts = new Dictionary<string, JObject> { ["gladiatorsfinale"] = setJson };

            Assert.Equal("GladiatorsFinale", TextNormalizer.FindClosestArtifactSetFromArtifactName("gladiatorsnostalgia", artifacts));
            Assert.Null(TextNormalizer.FindClosestArtifactSetFromArtifactName("somethingelse", artifacts));
        }

        [Fact]
        public void FindClosestWeapon_ReturnsExactMatch()
        {
            var weapons = new Dictionary<string, string> { ["favoniussword"] = "Favonius Sword" };

            Assert.Equal("Favonius Sword", TextNormalizer.FindClosestWeapon("favoniussword", weapons));
        }
    }
}
