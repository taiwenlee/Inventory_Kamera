using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace InventoryKamera
{
    internal sealed class ConstellationPage
    {
        internal const double Left = 0.77, Width = 0.08;

        private const int ReferenceWidth = 1920;
        private const int StripTop = 270, StripHeight = 562;
        private const int SearchMargin = 10;
        private const int Directions = 24;

        private static readonly PointF[] Icons =
        {
            new PointF(1518.5f, 320), new PointF(1564, 412), new PointF(1593, 504.5f),
            new PointF(1593, 597), new PointF(1564, 690), new PointF(1504, 783),
        };

        private enum Icon { Unclear, Locked, Activated }

        private readonly int extraHeight;
        private int? knownShift;
        private int shift;

        internal ConstellationPage(double heightPerWidth)
        {
            int referenceHeight = (int)Math.Round(ReferenceWidth * heightPerWidth);
            extraHeight = Math.Max(0, referenceHeight - 1080);
            Top = StripTop / (double)referenceHeight;
            Height = (StripHeight + extraHeight) / (double)referenceHeight;
            if (extraHeight == 0) knownShift = 0;
        }

        internal double Top { get; }
        internal double Height { get; }
        internal int Shift => shift;

        internal int? CountActivated(Bitmap strip)
        {
            if (knownShift.HasValue)
            {
                shift = knownShift.Value;
                int? activated = CountAtShift(strip);
                if (activated.HasValue || extraHeight == 0) return activated;
            }

            var matches = new List<(int shift, int activated)>();
            for (shift = -SearchMargin; shift <= extraHeight + SearchMargin; shift++)
            {
                int? activated = CountAtShift(strip);
                if (activated.HasValue) matches.Add((shift, activated.Value));
            }
            if (matches.Count == 0) return null;

            (shift, int count) = matches[matches.Count / 2];
            knownShift = shift;
            return count;
        }

        private int? CountAtShift(Bitmap strip)
        {
            Icon[] icons = Enumerable.Range(0, Icons.Length).Select(i => ReadIcon(strip, i)).ToArray();
            int activated = icons.TakeWhile(icon => icon == Icon.Activated).Count();
            return icons.Skip(activated).All(icon => icon == Icon.Locked) ? activated : null;
        }

        internal byte[] SampleIcons(Bitmap strip)
        {
            return Enumerable.Range(0, Icons.Length)
                .SelectMany(i => Enumerable.Range(-6, 13).SelectMany(y => Enumerable.Range(-6, 13).Select(x => (byte)Brightness(strip, i, x * 3, y * 3))))
                .ToArray();
        }

        internal static bool IsSamePage(byte[] previous, byte[] current)
        {
            return previous != null && previous.Zip(current, (a, b) => Math.Abs(a - b)).Average() < 4;
        }

        private Icon ReadIcon(Bitmap strip, int icon)
        {
            int litDirections = Enumerable.Range(0, Directions).Count(d => BrightestAlong(strip, icon, d * 2 * Math.PI / Directions, 25, 30) >= 190);
            if (litDirections >= 20) return Icon.Activated;
            if (litDirections > 10) return Icon.Unclear;

            double inside = Enumerable.Range(0, Directions).Average(d => Brightness(strip, icon, 21 * Math.Cos(d * 2 * Math.PI / Directions), 21 * Math.Sin(d * 2 * Math.PI / Directions)));
            bool hasLock = new[] { -6, 6 }.All(x => new[] { 2, 5, 8 }.All(y => Brightness(strip, icon, x, y) >= 215));
            return hasLock && inside <= 100 ? Icon.Locked : Icon.Unclear;
        }

        private double BrightestAlong(Bitmap strip, int icon, double angle, int from, int to)
        {
            return Enumerable.Range(from, to - from + 1).Max(r => Brightness(strip, icon, r * Math.Cos(angle), r * Math.Sin(angle)));
        }

        private double Brightness(Bitmap strip, int icon, double offsetX, double offsetY)
        {
            double x = (Icons[icon].X + offsetX - Left * ReferenceWidth) / (Width * ReferenceWidth) * strip.Width;
            double y = (Icons[icon].Y + shift + offsetY - StripTop) / (StripHeight + extraHeight) * strip.Height;
            Color pixel = strip.GetPixel(Math.Clamp((int)x, 0, strip.Width - 1), Math.Clamp((int)y, 0, strip.Height - 1));
            return (pixel.R + pixel.G + pixel.B) / 3.0;
        }
    }
}
