using System;

namespace InventoryKamera
{
    internal sealed class ScanStartException : Exception
    {
        internal ScanStartException(string message) : base(message) { }

        internal static ScanStartException MenuNotOpened(string menu) => new ScanStartException(
            $"Kamera couldn't open the {menu}. Genshin probably didn't switch to controller mode.\n\n" +
            "In Genshin, go to Settings > Controls and turn on the setting that automatically switches " +
            "between keyboard and controller, then scan again.");
    }
}
