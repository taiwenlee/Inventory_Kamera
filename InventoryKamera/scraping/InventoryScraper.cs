using InventoryKamera.game;
using Nefarius.ViGEm.Client.Targets.Xbox360;
using NLog;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace InventoryKamera
{

    public enum InventoryPage
    {
        Weapons,
        Artifacts,
        CharacterDevelopmentItems,
        Food,
        Materials,
        Gadget,
        Quest,
        PreciousItems,
        Furnishings,
    }

    public enum Quality
    {
        INVALID,
        ONESTAR,
        TWOSTAR,
        THREESTAR,
        FOURSTAR,
        FIVESTAR
    }

    internal static class InventoryPageExtension
    {
        public static string ToString(this InventoryPage page)
        {
            switch (page)
            {
                case InventoryPage.CharacterDevelopmentItems:
                    return "CharDevItems";
                default:
                    return page.ToString();
            }
        }
    }

    internal class InventoryScraper
    {
        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

        protected InventoryPage inventoryPage;

        protected bool SortByLevel = false;

        protected int SortByObtained = 0;

        protected readonly List<InventoryPage> materialPages;

        protected readonly IOcrService ocrService;
        protected readonly IImagePreprocessor imagePreprocessor;
        protected readonly IScanSettings scanSettings;
        protected readonly IScanProgressReporter progressReporter;

        /// <summary>
        /// <paramref name="relativePath"/> may contain '/' to nest into subfolders (e.g.
        /// <c>"weapons/weapon0/name/name"</c>), matching the per-item folder layout
        /// <c>InventoryKamera.ProcessImageCollectionAsync</c> already uses for cataloguing failures --
        /// so scan attempts saved from here land in the same kind of organized tree instead of a flat
        /// dump of files directly under <c>./logging</c>.
        /// </summary>
        protected void SaveDebugScreenshot(Bitmap bitmap, string relativePath, bool force = false)
        {
            if (!force && !scanSettings.LogScreenshots) return;

            string fullPath = Path.Combine("./logging", relativePath + ".png");
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
            bitmap.Save(fullPath);
        }

        public InventoryScraper(IOcrService ocrService, IImagePreprocessor imagePreprocessor, IScanSettings scanSettings, IScanProgressReporter progressReporter)
        {
            this.ocrService = ocrService;
            this.imagePreprocessor = imagePreprocessor;
            this.scanSettings = scanSettings;
            this.progressReporter = progressReporter;

            materialPages = new List<InventoryPage>();

            materialPages.AddRange(Enum.GetValues(typeof(InventoryPage)).Cast<InventoryPage>());
            materialPages.Remove(InventoryPage.Weapons);
            materialPages.Remove(InventoryPage.Artifacts);
        }

        internal bool StopScanning { get; set; }

        /// <summary>
        /// Parses the item name from an item card's nameplate
        /// </summary>
        /// <param name="nameplate">The item nameplate to parse</param>
        /// <returns>String parsed from nameplate</returns>
        internal string ScanItemName(Bitmap nameplate)
        {
            return ScanItemNameWithConfidence(nameplate).Text;
        }

        /// <summary>
        /// Same recognition as <see cref="ScanItemName"/>, also returning Tesseract's confidence --
        /// used by callers that gate low-confidence item names on inline correction. Not the default
        /// <see cref="ScanItemName"/> return shape because one caller
        /// (<c>WeaponScraper.ScanEnchancementOreName</c>) runs on every weapon used as upgrade
        /// fodder, often dozens per scan -- gating correction there would mean a popup for nearly
        /// every junk item fed to a bulk enhancement, so only callers that specifically opt in (the
        /// weapon's own headline name) should request the confidence and act on it.
        /// </summary>
        internal (string Text, float ConfidencePercent) ScanItemNameWithConfidence(Bitmap nameplate)
        {
            GenshinProcesor.SetGamma(0.2, 0.2, 0.2, ref nameplate);
            Bitmap n = imagePreprocessor.ConvertToGrayscale(nameplate);
            imagePreprocessor.SetInvert(ref n);

            // Analyze
            var (rawText, confidence) = ocrService.AnalyzeTextWithConfidence(n, Tesseract.PageSegMode.SingleBlock);
            string text = Regex.Replace(rawText.ToLower(), @"[\W]", string.Empty);

            n.Dispose();

            return (text, confidence * 100);
        }

        /// <summary>
        /// Parses the number of items from for the current inventory page.
        /// </summary>
        /// <remarks>Note: This is primarily for the Weapons, Artifacts, and Furnishing inventories
        /// since they have specific inventory item counts and capacities. All other inventory pages
        /// have a "shared" inventory item counts and capacities.</remarks>
        /// <param name="inventoryPage">The current inventory page</param>
        /// <returns>The number of unique items for the current inventory</returns>
        /// <exception cref="FormatException">The inventory item count could not be found where it is expected</exception>
        internal int ScanItemCount()
        {
            Rectangle region = new Rectangle(
                x: (int)(0.8865 * Navigation.GetWidth()),
                y: (int)(0.0509 * Navigation.GetHeight()),
                width: (int)(0.0641 * Navigation.GetWidth()),
                height: (int)(0.0269 * Navigation.GetHeight()));

            return ScanItemCountFromRegion(region);
        }

        private int ScanItemCountFromRegion(Rectangle region)
        {
            using (Bitmap countBitmap = Navigation.CaptureRegion(region))
            {
                progressReporter.SetNavigation_Image(countBitmap);

                Bitmap n = imagePreprocessor.ConvertToGrayscale(countBitmap);
                imagePreprocessor.SetContrast(60.0, ref n);
                imagePreprocessor.SetInvert(ref n);

                var (rawText, confidence) = ocrService.AnalyzeTextWithConfidence(n);
                string text = rawText.Trim();
                n.Dispose();

                // Remove any non-numeric and '/' characters
                text = Regex.Replace(text, @"[^0-9/]", string.Empty);

                float confidencePercent = confidence * 100;
                Logger.Debug("{0} item count OCR: rawText=\"{1}\" confidence={2:0.0}% threshold={3}%", inventoryPage, text, confidencePercent, scanSettings.OcrConfidenceThreshold);
                if (string.IsNullOrWhiteSpace(text) || confidencePercent < scanSettings.OcrConfidenceThreshold)
                {
                    Logger.Debug("{0} item count below confidence threshold -- requesting inline correction", inventoryPage);
                    string corrected = progressReporter.RequestCorrection(countBitmap, text, confidencePercent, $"{inventoryPage} item count");
                    text = Regex.Replace(corrected ?? string.Empty, @"[^0-9/]", string.Empty);

                    if (!Navigation.RefocusGame())
                    {
                        progressReporter.AddError($"Could not switch back to Genshin after confirming the {inventoryPage} item count -- stopping this scan phase.");
                        StopScanning = true;
                    }
                }

                if (string.IsNullOrWhiteSpace(text) || scanSettings.LogScreenshots)
                {
                    SaveInventoryBitmap(countBitmap, "ItemCount.png");
                    SaveInventoryBitmap(Navigation.CaptureWindow(), $"InventoryWindow_{Navigation.GetWidth()}x{Navigation.GetHeight()}.png");
                    if (string.IsNullOrWhiteSpace(text)) throw new FormatException($"Unable to locate {inventoryPage} item count.");
                }

                int count;
                string pageCapacity;
                switch (inventoryPage)
                {
                    case InventoryPage.Artifacts:
                        pageCapacity = "1800";
                        break;
                    default:
                        pageCapacity = "2000";
                        break;
                }

                if (Regex.IsMatch(text, "/")) // Check for slash
                {
                    count = int.Parse(text.Split('/')[0]);
                }
                else if (Regex.Matches(text, pageCapacity).Count == 1) // Remove the inventory capacity from number
                {
                    text = text.Replace(pageCapacity, string.Empty);
                    count = int.Parse(text);
                }
                else // Extreme worst case
                {
                    count = 2000;
                    Logger.Debug("Defaulted to 2000 for inventory page capacity");
                }

                return count;
            }
        }

        /// <summary>
        /// Determines the quality of an item based on it's nameplate
        /// </summary>
        /// <param name="nameplate">The an item card's nameplate</param>
        /// <returns>An integer representing quality from 0 - 5 (invalid - 5 star)</returns>
        internal int GetQuality(Bitmap nameplate)
        {
            var avg = imagePreprocessor.AverageColor(nameplate);
            var averageColor = Color.FromArgb((int)avg.R, (int)avg.G, (int)avg.B);

            Color fiveStar = Color.FromArgb(255, 188, 105, 50);
            Color fourStar = Color.FromArgb(255, 161, 86, 224);
            Color threeStar = Color.FromArgb(255, 81, 127, 203);
            Color twoStar = Color.FromArgb(255, 42, 143, 114);
            Color oneStar = Color.FromArgb(255, 114, 119, 138);

            var colors = new List<Color> { Color.Black, oneStar, twoStar, threeStar, fourStar, fiveStar };

            var c = GenshinProcesor.ClosestColor(colors, averageColor);

            return colors.IndexOf(c);
        }

        /// <summary>
        /// Extracts a bitmap copy of an item card's nameplate.
        /// </summary>
        internal static Bitmap GetItemNameBitmap(Bitmap card)
        {
            return GenshinProcesor.CopyBitmap(card,
                new Rectangle(
                    x: 0,
                    y: 0,
                    width: card.Width,
                    height: (int)(card.Height * 0.0574)));
        }

        internal static Bitmap GetEquippedBitmap(Bitmap card)
        {
            return GenshinProcesor.CopyBitmap(card,
                new Rectangle(
                    x: (int)(card.Width * 0.1527),
                    y: (int)(card.Height * 0.9444),
                    width: (int)(card.Width * 0.8309),
                    height: (int)(card.Height * 0.0519)));
        }

        // Genshin's inventory remembers whichever tab was last open, so tab-switching can't assume a
        // known starting tab -- the tab name label gets OCR'd and fuzzy-matched against this list.
        // Shared across Weapons/Artifacts/Character Development Items.
        internal static readonly string[] ControllerInventoryTabNames =
        {
            "Weapons", "Artifacts", "Character Development Items", "Food", "Materials",
            "Gadget", "Quest", "Precious Items", "Furnishings",
        };

        private const int ScreenUpdateMs = 24;

        protected bool cardStayedTheSame;

        internal static bool NeedsSecondCapture(long captureMs) => captureMs < 15;

        internal Bitmap GetNextItemCard(ref byte[] previousSample)
        {
            int waitMs = ScanTiming.Current.CardPollMs;
            int maxWaits = 250 / waitMs;

            for (int waits = 0; ; waits++)
            {
                var sinceCapture = System.Diagnostics.Stopwatch.StartNew();
                Bitmap card = GetItemCard();
                byte[] sample = SampleCard(card);

                if (!IsSameCard(previousSample, sample) || waits == maxWaits)
                {
                    if (waits < maxWaits && NeedsSecondCapture(sinceCapture.ElapsedMilliseconds))
                    {
                        card.Dispose();
                        game.PreciseTimer.Wait(ScreenUpdateMs - (int)sinceCapture.ElapsedMilliseconds);
                        card = GetItemCard();
                        sample = SampleCard(card);
                    }
                    if (waits > 0)
                        Logger.Debug("Item card matched the previous one; waited {0}ms ({1}).", waits * waitMs,
                            waits == maxWaits ? "unchanged" : "changed");
                    cardStayedTheSame = waits == maxWaits;
                    previousSample = sample;
                    return card;
                }

                card.Dispose();
                game.PreciseTimer.Wait(waitMs);
            }
        }

        private static readonly Color LockedColor = Color.FromArgb(255, 70, 80, 100);
        private byte[] unlockedIcon;

        private static readonly Color OwnerLabelColor = Color.FromArgb(255, 255, 231, 187);
        private static readonly double[] OwnerSamplePositions = { 0.5, 0.6, 0.7, 0.8, 0.9 };

        internal static bool HasOwner(Bitmap label) =>
            OwnerSamplePositions.Count(x => GenshinProcesor.CompareColors(OwnerLabelColor, label.GetPixel((int)(label.Width * x), label.Height / 8))) >= 3;

        internal static string ReadOwner(Bitmap image, IOcrService ocr, IImagePreprocessor preprocessor)
        {
            var reads = new List<string>();
            foreach (var (scale, contrast) in new[] { (1, 60.0), (2, 60.0), (3, 60.0), (2, 0.0), (3, 0.0) })
            {
                using (Bitmap scaled = GenshinProcesor.ScaleImage(image, scale))
                {
                    Bitmap gray = preprocessor.ConvertToGrayscale(scaled);
                    preprocessor.SetContrast(contrast, ref gray);
                    using (gray)
                    {
                        string text = ocr.AnalyzeText(gray).ToLower();
                        string name = Regex.Replace(text.Substring(text.IndexOf(':') + 1), @"[\W]", string.Empty);
                        if (!text.Contains(':')) name = name.Replace("equipped", string.Empty);

                        string owner = GenshinProcesor.FindClosestCharacterName(name);
                        if (!string.IsNullOrEmpty(owner)) return owner;
                        reads.Add(name);
                    }
                }
            }

            string closest = reads.Select(read => GenshinProcesor.FindClosestCharacterName(read, 70)).FirstOrDefault(owner => !string.IsNullOrEmpty(owner));
            Logger.Warn("Unclear owner name, read as \"{0}\". Using \"{1}\".", string.Join("\", \"", reads), closest);
            Directory.CreateDirectory("./logging/owners");
            image.Save($"./logging/owners/{Guid.NewGuid():N}.png");
            return closest;
        }

        internal static string ReadEnlarged(Bitmap image, Func<Bitmap, string> read)
        {
            using (Bitmap enlarged = GenshinProcesor.ScaleImage(image, 2)) return read(enlarged);
        }

        internal static bool IsLocked(Bitmap icon, double samplePosition) =>
            GenshinProcesor.CompareColors(LockedColor, icon.GetPixel((int)(icon.Width * samplePosition), (int)(icon.Width * samplePosition)));

        internal Bitmap WaitForLockIcon(Bitmap icon, double samplePosition, Func<Bitmap, Bitmap> cropIcon) =>
            WaitForLockIcon(icon, samplePosition, ref unlockedIcon, () =>
            {
                game.PreciseTimer.Wait(30);
                using (Bitmap card = GetItemCard()) return cropIcon(card);
            });

        internal static Bitmap WaitForLockIcon(Bitmap icon, double samplePosition, ref byte[] unlockedIcon, Func<Bitmap> captureNext)
        {
            const int maxReads = 12;

            byte[] sample = SampleCard(icon);
            if (IsLocked(icon, samplePosition) || IsSameCard(unlockedIcon, sample, channelTolerance: 8)) return icon;

            int reads = 0;
            bool settled = false;
            while (!settled && reads < maxReads)
            {
                Bitmap next = captureNext();
                byte[] nextSample = SampleCard(next);
                reads++;

                bool unchanged = IsSameCard(sample, nextSample, channelTolerance: 3);
                icon.Dispose();
                icon = next;
                sample = nextSample;

                if (IsLocked(icon, samplePosition)) settled = true;
                else if (unchanged)
                {
                    unlockedIcon = sample;
                    settled = true;
                }
            }

            Logger.Debug("Lock icon was still changing; read it {0} more time(s) (locked={1}, settled={2}).",
                reads, IsLocked(icon, samplePosition), settled);
            return icon;
        }

        internal static byte[] SampleCard(Bitmap card)
        {
            const int step = 2;
            var data = card.LockBits(new Rectangle(0, 0, card.Width, card.Height),
                System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
            try
            {
                int columns = (data.Width + step - 1) / step;
                int rows = (data.Height + step - 1) / step;
                var sample = new byte[columns * rows * 3];
                var row = new byte[data.Width * 3];
                int next = 0;

                for (int y = 0; y < data.Height; y += step)
                {
                    System.Runtime.InteropServices.Marshal.Copy(data.Scan0 + y * data.Stride, row, 0, row.Length);
                    for (int x = 0; x < row.Length; x += step * 3)
                    {
                        sample[next++] = row[x];
                        sample[next++] = row[x + 1];
                        sample[next++] = row[x + 2];
                    }
                }
                return sample;
            }
            finally
            {
                card.UnlockBits(data);
            }
        }

        internal static bool IsSameCard(byte[] previous, byte[] current, int channelTolerance = 24)
        {
            if (previous == null || previous.Length != current.Length) return false;

            int allowedDifferences = current.Length / 3 / 10000;
            int differences = 0;

            for (int i = 0; i < current.Length; i += 3)
            {
                if (Math.Abs(previous[i] - current[i]) > channelTolerance ||
                    Math.Abs(previous[i + 1] - current[i + 1]) > channelTolerance ||
                    Math.Abs(previous[i + 2] - current[i + 2]) > channelTolerance)
                {
                    if (++differences > allowedDifferences) return false;
                }
            }
            return true;
        }

        internal Bitmap GetItemCard()
        {
            return Navigation.CaptureRegion(
                x: (int)(0.7031 * Navigation.GetWidth()),
                y: (int)((Navigation.IsNormal ? 0.1231 : 0.1120) * Navigation.GetHeight()),
                width: (int)(0.2167 * Navigation.GetWidth()),
                height: (int)((Navigation.IsNormal ? 0.7556 : 0.7800) * Navigation.GetHeight()));
        }
        internal void EnterInventory(GameController controller)
        {
            // The mouse-based scan's Navigation.InventoryScreen() started every phase with a real
            // Escape press to guarantee a known baseline (unpaused, no menu open) before doing
            // anything else -- controller-mode ad-hoc tests never needed this because the user
            // manually alt-tabbed into that same baseline state before clicking a test. A real scan
            // can't assume that: Genshin might already be sitting in a menu (paused, or left open by
            // a previous phase) when this runs, and EnterControllerMode()'s stick-nudge+A sequence
            // only reliably flips the input scheme from the free-roam state, not from inside a menu.
            Navigation.sim.Keyboard.KeyPress(Navigation.escapeKey);
            Navigation.SystemWait(Navigation.Speed.UI);

            controller.EnterControllerMode();
            game.PreciseTimer.Wait(ScaledControllerDelay(2000));
            controller.OpenMenu();
            game.PreciseTimer.Wait(ScaledControllerDelay(2000));
            controller.Move(GameController.MenuDirection.Down, 2, holdMs: ScaledControllerDelay(300), settleMs: ScaledControllerDelay(300));
            game.PreciseTimer.Wait(ScaledControllerDelay(600));
            controller.TapButton(Xbox360Button.B, holdMs: ScaledControllerDelay(300));
            game.PreciseTimer.Wait(Math.Max(ScanTiming.Current.MenuWaitMs, ScaledControllerDelay(2000)));
        }

        /// <summary>
        /// Captures the tab-name label (top-left of the inventory screen), OCRs it, and fuzzy-matches
        /// it against <see cref="ControllerInventoryTabNames"/>. Returns the matched index (-1 if no
        /// confident match). Must be called while already inside Inventory (see
        /// <see cref="EnterInventory"/>) and before the owning <c>GameController</c> is
        /// disposed -- disposal mashes back out of the menu as a safety net.
        /// </summary>
        internal int DetectCurrentTabIndex(out string rawText)
        {
            using (var region = Navigation.CaptureRegion(
                x: (int)(0.09 * Navigation.GetWidth()),
                y: (int)(0.035 * Navigation.GetHeight()),
                width: (int)(0.20 * Navigation.GetWidth()),
                height: (int)(0.05 * Navigation.GetHeight())))
            {
                SaveDebugScreenshot(region, "tabdetection/region");

                var preprocessor = new ImageProcessor();
                Bitmap processed = preprocessor.ConvertToGrayscale(region);
                preprocessor.SetContrast(60.0, ref processed);
                preprocessor.SetInvert(ref processed);

                SaveDebugScreenshot(processed, "tabdetection/processed");

                using (processed)
                using (var ocr = new OcrService())
                {
                    rawText = ocr.AnalyzeText(processed, Tesseract.PageSegMode.SingleLine).Trim();
                }
            }

            var normalizedTabs = ControllerInventoryTabNames.Select(t => t.ToLower().Replace(" ", "")).ToArray();
            string normalizedText = Regex.Replace(rawText.ToLower(), @"[\W]", string.Empty);
            string matchedNormalized = TextNormalizer.FindClosestInList(normalizedText, new HashSet<string>(normalizedTabs));
            return Array.IndexOf(normalizedTabs, matchedNormalized);
        }

        internal string DetectCurrentTab()
        {
            int index = DetectCurrentTabIndexWithRetries(out _);
            return index < 0 ? null : ControllerInventoryTabNames[index];
        }

        private int DetectCurrentTabIndexWithRetries(out string rawText)
        {
            game.PreciseTimer.Wait(ScaledControllerDelay(500));

            int maxDetectAttempts = ScanTiming.Current.MenuWaitMs < 3000 ? 8 : 3;
            for (int attempt = 1; ; attempt++)
            {
                int index = DetectCurrentTabIndex(out rawText);
                if (index >= 0 || attempt == maxDetectAttempts) return index;

                Logger.Warn("Tab detection attempt {0} failed (raw=\"{1}\") -- retrying.", attempt, rawText);
                game.PreciseTimer.Wait(ScaledControllerDelay(300));
            }
        }

        /// <summary>
        /// Switches to <paramref name="targetTab"/> from wherever the cursor currently is, cycling
        /// LB/RB (the inventory sub-tab row's own input, distinct from the pause menu's stick-driven
        /// grid). Tabs wrap around (circular) -- takes whichever direction is fewer presses. Must run
        /// inside Inventory already (see <see cref="EnterInventory"/>).
        /// </summary>
        /// <param name="knownCurrentTab">
        /// If the caller already knows which tab is active (e.g. the previous scan phase just
        /// finished switching to and scanning that exact tab, and nothing changes tabs mid-scan),
        /// pass it here to skip OCR detection entirely.
        /// </param>
        /// <returns>The tab actually active after this call (<paramref name="targetTab"/> on success,
        /// or the original tab if detection failed and the switch was skipped) -- pass this into the
        /// next phase's <paramref name="knownCurrentTab"/> to keep the chain going without OCR.</returns>
        internal string SwitchToTab(GameController controller, string targetTab, string knownCurrentTab = null)
        {
            int currentIndex;
            string rawText = null;

            if (knownCurrentTab != null)
            {
                currentIndex = Array.IndexOf(ControllerInventoryTabNames, knownCurrentTab);
                Logger.Info("Tab switch: using known current tab \"{0}\" (skipping OCR detection).", knownCurrentTab);
            }
            else
            {
                currentIndex = DetectCurrentTabIndexWithRetries(out rawText);
            }

            int targetIndex = Array.IndexOf(ControllerInventoryTabNames, targetTab);

            if (targetIndex < 0)
            {
                string warning = $"\"{targetTab}\" is not a recognized inventory tab name -- skipped tab switch.";
                Logger.Warn(warning);
                progressReporter.AddError(warning);
                return knownCurrentTab;
            }

            if (currentIndex < 0)
            {
                // Ending this phase's scan (StopScanning) is safe:
                // WeaponScraper/ArtifactScraper/MaterialScraper's own scan loops all check
                // StopScanning before every iteration, so this stops before a single item is read
                // rather than partway through a wrong-tab grid.
                string warning = $"Could not confidently detect the current inventory tab (last OCR: \"{rawText}\") -- " +
                    $"stopping this scan phase instead of switching to {targetTab} blind.";
                Logger.Warn(warning);
                progressReporter.AddError(warning);
                StopScanning = true;
                return knownCurrentTab; // unknown tab either way; nothing better to report back
            }

            string currentTabName = ControllerInventoryTabNames[currentIndex];

            if (currentIndex == targetIndex)
            {
                Logger.Info("Tab switch: scanned in on \"{0}\" (raw=\"{1}\"), already the target -- 0 shoulder presses needed.", currentTabName, rawText);
                return targetTab;
            }

            int tabCount = ControllerInventoryTabNames.Length;
            int forwardSteps = ((targetIndex - currentIndex) % tabCount + tabCount) % tabCount;
            int backwardSteps = tabCount - forwardSteps;
            bool goForward = forwardSteps <= backwardSteps;
            int steps = Math.Min(forwardSteps, backwardSteps);
            Xbox360Button shoulderButton = goForward ? Xbox360Button.RightShoulder : Xbox360Button.LeftShoulder;

            Logger.Info("Tab switch: scanned in on \"{0}\" (raw=\"{1}\"), target \"{2}\" -- {3} {4} ({5}) presses.",
                currentTabName, rawText, targetTab, steps, shoulderButton, goForward ? "forward/right" : "backward/left");

            for (int i = 0; i < steps; i++)
            {
                controller.TapButton(shoulderButton, holdMs: ScaledControllerDelay(200));
                game.PreciseTimer.Wait(ScaledControllerDelay(800));
            }
            game.PreciseTimer.Wait(ScaledControllerDelay(1000));

            return targetTab;
        }

        /// <summary>
        /// Scales a base controller-timing duration by the app's existing scan-speed setting (<see
        /// cref="Navigation.GetDelay"/> -- the same 0.5x/Fast, 1x/Normal, 1.5x/Slow multiplier
        /// already applied to every mouse-path scan timing via <see
        /// cref="Navigation.SystemWait(Speed)"/>), so per-item controller-scan timing speeds
        /// up/slows down consistently with the rest of the app instead of being hardcoded. A 20ms
        /// floor guards against a degenerate near-zero hold if the underlying setting is ever
        /// extended below 0.5x.
        /// </summary>
        internal static int MenuDelay(int baseMs, int minimumMs) => Math.Max(minimumMs, ScaledControllerDelay(baseMs));

        internal static int ScaledControllerDelay(int baseMs)
        {
            double delay = Navigation.GetDelay();
            if (delay < 1) delay *= delay;
            return Math.Max(ScanTiming.Current.MinimumWaitMs, (int)(baseMs * delay));
        }

        internal void SaveInventoryBitmap(Bitmap image, string filename)
        {
            var path = "./logging/";

            if (materialPages.Contains(inventoryPage))
                path += "Materials/";
            else path += inventoryPage.ToString() + "/";

            // filename may itself contain '/' to nest into a subfolder (e.g. "quantity/Iron_Quantity.png")
            // -- GatherData only creates the top-level per-page folder (./logging/materials/) up front,
            // so any subfolder needs creating here rather than assuming it already exists.
            Directory.CreateDirectory(Path.GetDirectoryName(path + filename));
            image.Save(path + filename);
        }

    }
}