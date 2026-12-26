using Xunit;

namespace InventoryKamera.Tests
{
    public class ArtifactSubstatTests
    {
        [Theory]
        [InlineData("def+6.67", "def+6.6%")]
        [InlineData("def+6.6", "def+6.6%")]
        [InlineData("def+6.6%", "def+6.6%")]
        [InlineData("critdmg+15.6%(unactivated)", "critdmg+15.6%(unactivated)")]
        [InlineData("hp+1.016", "hp+1.016")]
        [InlineData("hp+209", "hp+209")]
        public void RepairPercent_RestoresAMisreadPercentSign(string line, string expected)
        {
            Assert.Equal(expected, ArtifactScraper.RepairPercent(line));
        }

        [Theory]
        [InlineData("critdmg+5.6%", "critdmg", "5.6%")]
        [InlineData("critdmg1+5.6%", "critdmg", "5.6%")]
        [InlineData("hp+1,016", "hp", "1,016")]
        [InlineData("hp+209(unactivated)", "hp", "209(unactivated)")]
        [InlineData("atk18", "atk", "18")]
        public void SplitSubstat_SeparatesNameAndValue(string line, string stat, string value)
        {
            Assert.Equal((stat, value), ArtifactScraper.SplitSubstat(line));
        }
    }
}
