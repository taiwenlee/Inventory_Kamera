using System;

namespace InventoryKamera
{
    internal sealed record ScanTiming
    {
        public static readonly string[] SpeedNames = { "Fastest", "Fast", "Normal", "Slow", "Slower", "Slowest" };
        public const int DefaultSpeed = 2;

        public static readonly ScanTiming Normal = new ScanTiming();

        public static readonly ScanTiming Fast = new ScanTiming
        {
            Name = "fast",
            MoveWhileReading = true,
            CardPollMs = 10,
            ArtifactHold = 80,
            ArtifactSettle = 60,
            ConstellationHold = 160,
            ConstellationOpen = 240,
            ConstellationStep = 120,
            ConstellationClose = 80,
            ConstellationReads = 2,
        };

        public static ScanTiming Fastest { get; set; } = Fast with
        {
            Name = "fastest",
            PreciseWaits = true,
            MinimumWaitMs = 1,
            CardPollMs = 5,
            ArtifactHold = 100,
            ArtifactSettle = 60,
            MaterialHold = 100,
            MaterialSettle = 60,
            WeaponHold = 100,
            WeaponSettle = 60,
            RosterSettle = 48,
            TalentRecheck = 60,
            MenuWaitMs = 500,
        };

        public static ScanTiming Current { get; set; } = Normal;
        public static double LastSeconds { get; set; }

        public string Name { get; init; } = "normal";
        public bool PreciseWaits { get; init; }
        public int MinimumWaitMs { get; init; } = 20;
        public int MenuWaitMs { get; init; } = 3000;
        public int ArtifactLimit { get; init; }
        public bool OnePictureConstellations { get; init; } = true;
        public bool MoveWhileReading { get; init; }
        public int CardPollMs { get; init; } = 50;
        public int WeaponHold { get; init; } = 80;
        public int WeaponSettle { get; init; } = 100;
        public int ArtifactHold { get; init; } = 100;
        public int ArtifactSettle { get; init; } = 150;
        public int MaterialHold { get; init; } = 80;
        public int MaterialSettle { get; init; } = 100;
        public int RosterHold { get; init; } = 80;
        public int RosterSettle { get; init; } = 100;
        public int TalentRecheck { get; init; } = 100;
        public int ConstellationHold { get; init; } = 300;
        public int ConstellationOpen { get; init; } = 600;
        public int ConstellationStep { get; init; } = 400;
        public int ConstellationClose { get; init; } = 250;
        public int ConstellationReads { get; init; } = 4;

        public static (ScanTiming timing, double delay) ForSpeed(int speed)
        {
            switch (Math.Clamp(speed, 0, SpeedNames.Length - 1))
            {
                case 0: return (Fastest, 0.5);
                case 1: return (Fast, 0.5);
                case 2: return (Normal, 0.5);
                case 3: return (Normal, 0.75);
                case 4: return (Normal, 1);
                default: return (Normal, 1.5);
            }
        }

        public static int SpeedFromOldDelay(int scannerDelay)
        {
            switch (scannerDelay)
            {
                case 1: return 4;
                case 2: return 5;
                default: return DefaultSpeed;
            }
        }
    }
}
