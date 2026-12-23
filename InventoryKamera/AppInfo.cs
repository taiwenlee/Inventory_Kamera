using System.Reflection;
using System.Text.RegularExpressions;

namespace InventoryKamera
{
    /// <summary>
    /// Single source of the human-facing application version string, used for the window title and
    /// every log that records the running version. The numeric core comes from
    /// <see cref="AssemblyVersion"/> (kept numeric because the auto-update check compares it against
    /// GitHub release tags); the prerelease stage is the one knob below.
    /// </summary>
    internal static class AppInfo
    {
        /// <summary>
        /// SemVer prerelease suffix for preview builds, e.g. "-alpha", "-alpha.2", "-preview.1".
        /// Set to "" for a stable release. This is the single line to edit when moving a preview along.
        /// </summary>
        private const string PreReleaseTag = "-alpha.2";

        /// <summary>e.g. "2.0.0-alpha" for a preview, "2.0.0" once <see cref="PreReleaseTag"/> is "".</summary>
        public static string Version =>
            Assembly.GetExecutingAssembly().GetName().Version.ToString(3) + PreReleaseTag;

        /// <summary>
        /// Reads the numeric version from a GitHub release tag, ignoring the "v" prefix and any
        /// prerelease/build suffix: "v2.0.0-alpha.2" gives 2.0.0.
        /// </summary>
        /// <returns>False if the tag doesn't start with a version number.</returns>
        public static bool TryParseReleaseTag(string tag, out System.Version version)
        {
            var match = Regex.Match(tag ?? "", @"^v?(\d+(?:\.\d+){1,3})(?![\d.])", RegexOptions.IgnoreCase);
            return System.Version.TryParse(match.Groups[1].Value, out version);
        }
    }
}
