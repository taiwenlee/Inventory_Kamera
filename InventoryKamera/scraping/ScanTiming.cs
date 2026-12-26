namespace InventoryKamera
{
    internal sealed record ScanTiming
    {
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

        public static ScanTiming Current { get; set; } = Fast;
        public static double LastSeconds { get; set; }

        public string Name { get; init; } = "normal";
        public int ArtifactLimit { get; init; }
        public bool MoveWhileReading { get; init; }
        public int CardPollMs { get; init; } = 50;
        public int ArtifactHold { get; init; } = 100;
        public int ArtifactSettle { get; init; } = 150;
        public int MaterialHold { get; init; } = 80;
        public int MaterialSettle { get; init; } = 100;
        public int ConstellationHold { get; init; } = 300;
        public int ConstellationOpen { get; init; } = 600;
        public int ConstellationStep { get; init; } = 400;
        public int ConstellationClose { get; init; } = 250;
        public int ConstellationReads { get; init; } = 4;
    }
}
