using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace InventoryKamera.Tests
{
    public class RepeatedArtifactTests
    {
        private static Inventory Scanned(params decimal[] critRates)
        {
            var inventory = new Inventory();
            for (int id = critRates.Length - 1; id >= 0; id--)
            {
                var subStats = new List<Artifact.SubStat> { new Artifact.SubStat { stat = "critRate_", value = critRates[id] } };
                inventory.Add(new Artifact("ObsidianCodex", 5, 20, "flower", "hp", subStats, new List<Artifact.SubStat>(), "", id, true));
            }
            return inventory;
        }

        [Theory]
        [InlineData(0, 4)]
        [InlineData(1, 3)]
        [InlineData(5, 3)]
        public void RemoveRepeatedArtifacts_RemovesNoMoreThanWereReadTwice(int count, int expectedLeft)
        {
            var inventory = Scanned(3.1m, 10.1m, 10.1m, 6.6m);

            var removed = inventory.RemoveRepeatedArtifacts(count);

            Assert.Equal(expectedLeft, inventory.Artifacts.Count);
            Assert.All(removed, artifact => Assert.Equal(2, artifact.Id));
        }

        [Fact]
        public void RemoveRepeatedArtifacts_KeepsMatchesThatWereNotReadInARow()
        {
            var inventory = Scanned(10.1m, 3.1m, 10.1m);

            Assert.Empty(inventory.RemoveRepeatedArtifacts(1));
            Assert.Equal(3, inventory.Artifacts.Count());
        }
    }
}
