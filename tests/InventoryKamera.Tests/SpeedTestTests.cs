using System.Collections.Generic;
using InventoryKamera.game;
using Xunit;

namespace InventoryKamera.Tests
{
    public class SpeedTestTests
    {
        [Fact]
        public void Compare_FindsChangedMissingAndExtraItems()
        {
            var expected = new Dictionary<string, string> { ["a"] = "1", ["b"] = "2", ["c"] = "3" };
            var actual = new Dictionary<string, string> { ["a"] = "1", ["b"] = "9", ["d"] = "4" };

            Assert.Equal(3, SpeedTest.Compare(expected, actual).Count);
            Assert.Empty(SpeedTest.Compare(expected, expected));
        }
    }
}
