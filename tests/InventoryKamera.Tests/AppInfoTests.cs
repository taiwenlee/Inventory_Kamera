using System;
using InventoryKamera;
using Xunit;

namespace InventoryKamera.Tests
{
    public class AppInfoTests
    {
        [Theory]
        [InlineData("v1.4.5", "1.4.5")]
        [InlineData("2.0.0", "2.0.0")]
        [InlineData("v2.0.0-a", "2.0.0")]
        [InlineData("v2.0.0-alpha", "2.0.0")]
        [InlineData("v2.0.0-alpha.2", "2.0.0")]
        public void TryParseReleaseTag_ReadsNumericVersion(string tag, string expected)
        {
            Assert.True(AppInfo.TryParseReleaseTag(tag, out var version));
            Assert.Equal(new Version(expected), version);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("latest")]
        public void TryParseReleaseTag_RejectsTagsWithoutAVersion(string tag)
        {
            Assert.False(AppInfo.TryParseReleaseTag(tag, out _));
        }
    }
}
