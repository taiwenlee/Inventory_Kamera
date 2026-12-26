using Xunit;

namespace InventoryKamera.Tests
{
    public class ArtifactSubstatTests
    {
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
