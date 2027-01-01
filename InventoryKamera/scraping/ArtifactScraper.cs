using InventoryKamera.game;
using Nefarius.ViGEm.Client.Targets.Xbox360;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using static InventoryKamera.Artifact;

namespace InventoryKamera
{
    internal class ArtifactScraper : InventoryScraper
	{
		private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();

		internal int RepeatedCards { get; private set; }

		public ArtifactScraper(IOcrService ocrService, IImagePreprocessor imagePreprocessor, IScanSettings scanSettings, IScanProgressReporter progressReporter) : base(ocrService, imagePreprocessor, scanSettings, progressReporter)
		{
			inventoryPage = InventoryPage.Artifacts;
            // Level takes precedence over rarity: sort by level whenever a real minimum level is set,
            // else fall back to rarity. Threshold is the level floor -- artifact levels are 0-based
            // (0-20, floor 0), so "> 0", vs WeaponScraper's 1-based levels (floor 1, "> 1").
            SortByLevel = scanSettings.MinimumArtifactLevel > 0;
            SortByObtained = scanSettings.SortByObtained;
        }

        private void SetSortByObtained(GameController controller)
        {
            const int maxTries = 4;
            bool wanted = SortByObtained > 0;

            for (int tries = 0; ; tries++)
            {
                if (IsSortedByObtained() == wanted)
                {
                    Logger.Info("Sort-by-obtained is {0} after {1} press(es).", wanted ? "on" : "off", tries);
                    return;
                }
                if (tries == maxTries || GameScanner.CancelRequested) break;

                controller.MoveStep(GameController.MenuDirection.Up, holdMs: MenuDelay(100, 60), settleMs: MenuDelay(200, 120));
                controller.TapButton(Xbox360Button.B, holdMs: MenuDelay(100, 80));
                game.PreciseTimer.Wait(MenuDelay(500, 350));
                controller.MoveStep(GameController.MenuDirection.Down, holdMs: MenuDelay(100, 60), settleMs: MenuDelay(200, 200));
            }

            progressReporter.AddError(wanted
                ? "Could not turn on Sort by Obtained in Genshin, so the newest artifacts may not be the ones scanned."
                : "Could not turn off Sort by Obtained in Genshin, so some artifacts may be missing. Turn it off in the artifact inventory and scan again.");
        }

        private bool IsSortedByObtained()
        {
            using (var x = Navigation.CaptureRegion(
                x: (int)(0.6563 * Navigation.GetWidth()),
                y: (int)((Navigation.IsNormal ? 0.1247 : 0.1121) * Navigation.GetHeight()),
                width: (int)(0.0112 * Navigation.GetWidth()),
                height: (int)(0.0218 * Navigation.GetHeight())))
            {
                SaveDebugScreenshot(x, "artifacts/sortbyobtained/region");
                double gold = GoldShare(x);
                Logger.Info("Sort-by-obtained switch is {0:P0} gold.", gold);
                return gold > 0.5;
            }
        }

        internal static double GoldShare(Bitmap image)
        {
            Color gold = Color.FromArgb(255, 212, 188, 142);
            int matches = 0;
            for (int y = 0; y < image.Height; y++)
                for (int x = 0; x < image.Width; x++)
                    if (GenshinProcesor.CompareColors(gold, image.GetPixel(x, y))) matches++;
            return (double)matches / (image.Width * image.Height);
        }

        private void ClearFilters(GameController controller)
        {
            const int maxTries = 3;
            for (int tries = 0; IsFilterActive(); tries++)
            {
                if (tries == maxTries || GameScanner.CancelRequested)
                {
                    progressReporter.AddError("Could not clear the artifact filters in Genshin, so some artifacts may be missing. Clear them and scan again.");
                    return;
                }

                Logger.Info("Artifact filters active -- clearing.");
                controller.TapButton(Xbox360Button.Left, holdMs: MenuDelay(100, 80));
                game.PreciseTimer.Wait(MenuDelay(200, 200));
                controller.TapButton(Xbox360Button.LeftThumb, holdMs: MenuDelay(100, 80));
                game.PreciseTimer.Wait(MenuDelay(500, 350));
                controller.TapButton(Xbox360Button.A, holdMs: MenuDelay(100, 80));
                game.PreciseTimer.Wait(MenuDelay(200, 350));
            }
        }

        private bool IsFilterActive()
        {
            using (var x = Navigation.CaptureRegion(
                x: (int)(0.0740 * Navigation.GetWidth()),
                y: (int)((Navigation.IsNormal ? 0.8499 : 0.8658) * Navigation.GetHeight()),
                width: (int)(0.2032 * Navigation.GetWidth()),
                height: (int)(0.0306 * Navigation.GetHeight())))
            {
                SaveDebugScreenshot(x, "artifacts/filters/indicator");
                string text = ocrService.AnalyzeText(x).Trim().ToLower();
                Logger.Info("Filter-active OCR: rawText=\"{0}\" containsFilter={1}", text, text.Contains("filter"));
                return text.Contains("filter");
            }
        }

        private Bitmap GetGearSlotBitmap(Bitmap card)
        {
            return GenshinProcesor.CopyBitmap(card, new Rectangle(
                x: (int)(card.Width * 0.0492),
                y: (int)(card.Height * (Navigation.IsNormal ? 0.0676 : 0.0586)),
                width: (int)(card.Width * 0.5009),
                height: (int)(card.Height * 0.0333)));
        }

        private Bitmap GetMainStatBitmap(Bitmap card)
        {
            return GenshinProcesor.CopyBitmap(card, new Rectangle(
                x: (int)(card.Width * 0.0528),
                y: (int)(card.Height * (Navigation.IsNormal ? 0.1500 : 0.1319)),
                width: (int)(card.Width * 0.4663),
                height: MainStatHeight(card.Height, Navigation.IsNormal)));
        }

        internal static int MainStatHeight(int cardHeight, bool isNormal) => (int)(cardHeight * (isNormal ? 0.0306 : 0.0267));

        private double SanctifyShift = Navigation.IsNormal ? 0.0426 : 0.0349;

        /// <summary><paramref name="isSanctified"/> shifts the crop down by the sanctify banner's own height
        /// (see <see cref="SanctifyShift"/>).</summary>
        private Bitmap GetLevelBitmap(Bitmap card, bool isSanctified = false)
        {
            double yShift = isSanctified ? SanctifyShift : 0.0;
            return GenshinProcesor.CopyBitmap(card, new Rectangle(
                x: (int)(card.Width * 0.0565),
                y: (int)(card.Height * ((Navigation.IsNormal ? 0.3120 : 0.2735) + yShift)),
                width: (int)(card.Width * 0.1184),
                height: (int)(card.Height * 0.0306)));
        }

        private Bitmap GetSubstatsBitmap(Bitmap card, bool isSanctified = false)
        {
            double yShift = isSanctified ? SanctifyShift : 0.0;
            return GenshinProcesor.CopyBitmap(card, new Rectangle(
                x: (int)(card.Width * 0.0437),
                y: (int)(card.Height * ((Navigation.IsNormal ? 0.3611 : 0.3150) + yShift)),
                width: (int)(card.Width * 0.8397),
                height: (int)(card.Height * 0.1991)));
        }

        private const double LockSamplePosition = 0.2;

        private Bitmap GetLockedBitmap(Bitmap card, bool isSanctified = false)
        {
            double yShift = isSanctified ? SanctifyShift : 0.0;
            return GenshinProcesor.CopyBitmap(card, new Rectangle(
                x: (int)(card.Width * 0.6321),
                y: (int)(card.Height * ((Navigation.IsNormal ? 0.3056 : 0.2650) + yShift)),
                width: (int)(card.Width * 0.0893),
                height: (int)(card.Height * 0.0435)));
        }

        private Bitmap GetSanctifyIconBitmap(Bitmap card)
        {
            return GenshinProcesor.CopyBitmap(card, new Rectangle(
                x: (int)(card.Width * 0.0055),
                y: (int)(card.Height * (Navigation.IsNormal ? 0.2907 : 0.2515)),
                width: (int)(card.Width * 0.0473),
                height: (int)(card.Height * 0.0398)));
        }

        private bool DetectSanctifiedFromBitmap(Bitmap sanctifyIcon)
        {
            Color sanctifiedColor = Color.FromArgb(255, 220, 192, 255);
            Color sampled = sanctifyIcon.GetPixel(sanctifyIcon.Width / 2, sanctifyIcon.Height / 2);
            bool sanctified = GenshinProcesor.CompareColors(sanctifiedColor, sampled);
            Logger.Debug("Sanctify icon pixel check: sampled={0} reference={1} matched={2}", sampled, sanctifiedColor, sanctified);
            return sanctified;
        }

        /// <summary>Captures and detects sanctify status in one step, disposing the capture
        /// afterward -- for callers (like the single-item debug read) that don't need to keep the
        /// bitmap around. <see cref="QueueScan"/> instead keeps the bitmap alive since it
        /// needs to hand it into the worker queue.</summary>
        private bool DetectSanctified(Bitmap card)
        {
            using (var region = GetSanctifyIconBitmap(card))
            {
                SaveDebugScreenshot(region, "SelectedArtifactDetailsSanctifyIcon");
                return DetectSanctifiedFromBitmap(region);
            }
        }

        public (string SetName, string GearSlot, string MainStat, int Level, bool Sanctified, string Equipped, bool Locked, string SubStatsSummary) ReadSelectedArtifactDetails()
        {
            using (var card = GetItemCard())
            {
                SaveDebugScreenshot(card, "SelectedArtifactDetailsCard");

                string setName;
                using (var nameBitmap = GetItemNameBitmap(card))
                {
                    SaveDebugScreenshot(nameBitmap, "SelectedArtifactDetailsName");
                    // Ad-hoc dev read: take the raw best-guess set name and ignore any deferred
                    // correction -- there's no catalogued record here to patch after the fact.
                    setName = ScanArtifactSetDeferred(nameBitmap).setName;
                }

                string gearSlot;
                using (var gearSlotBitmap = GetGearSlotBitmap(card))
                {
                    SaveDebugScreenshot(gearSlotBitmap, "SelectedArtifactDetailsGearSlot");
                    gearSlot = ScanArtifactGearSlot(gearSlotBitmap);
                }

                string mainStat;
                using (var mainStatBitmap = GetMainStatBitmap(card))
                {
                    SaveDebugScreenshot(mainStatBitmap, "SelectedArtifactDetailsMainStat");
                    mainStat = ScanArtifactMainStat(mainStatBitmap, gearSlot);
                }

                bool sanctified = DetectSanctified(card);

                int level;
                using (var levelBitmap = GetLevelBitmap(card, sanctified))
                {
                    SaveDebugScreenshot(levelBitmap, "SelectedArtifactDetailsLevel");
                    level = ScanArtifactLevel(levelBitmap);
                }

                string subStatsSummary;
                using (var subStatsBitmap = GetSubstatsBitmap(card, sanctified))
                {
                    SaveDebugScreenshot(subStatsBitmap, "SelectedArtifactDetailsSubstats");
                    var (active, unactivated) = ScanArtifactSubStats(subStatsBitmap);
                    subStatsSummary = string.Join(", ", active.Select(s => $"{s.stat}:{s.value}"));
                    if (unactivated.Count > 0)
                        subStatsSummary += $" (unactivated: {string.Join(", ", unactivated.Select(s => $"{s.stat}:{s.value}"))})";
                }

                string equipped;
                using (var equippedBitmap = GetEquippedBitmap(card))
                {
                    SaveDebugScreenshot(equippedBitmap, "SelectedArtifactDetailsEquipped");
                    equipped = ScanArtifactEquippedCharacter(equippedBitmap);
                }

                bool locked;
                using (var lockedBitmap = GetLockedBitmap(card, sanctified))
                {
                    SaveDebugScreenshot(lockedBitmap, "SelectedArtifactDetailsLocked");
                    locked = IsLocked(lockedBitmap, LockSamplePosition);
                }

                return (setName, gearSlot, mainStat, level, sanctified, equipped, locked, subStatsSummary);
            }
        }

        /// <summary>
        /// Controller-mode equivalent of <see cref="QueueScan"/>: takes an already-captured card
        /// (from <see cref="ScanArtifacts"/>'s navigation loop) instead of re-capturing
        /// via the mouse-hover-popup region. Same field set, index order, filtering, and queue
        /// dispatch as the mouse path so both feed the identical worker/cataloguing pipeline.
        /// </summary>
        private void QueueScan(Bitmap card, int id, Action beginMove = null)
        {
            Bitmap name = GetItemNameBitmap(card);
            Bitmap gearSlot = GetGearSlotBitmap(card);
            Bitmap mainStat = GetMainStatBitmap(card);
            Bitmap sanctify = GetSanctifyIconBitmap(card);
            bool sanctified = DetectSanctifiedFromBitmap(sanctify);

            Bitmap level = GetLevelBitmap(card, sanctified);
            Bitmap subStats = GetSubstatsBitmap(card, sanctified);
            Bitmap equipped = GetEquippedBitmap(card);
            Bitmap locked = GetLockedBitmap(card, sanctified);

            List<Bitmap> artifactImages = new List<Bitmap>
            {
                name, //0
                gearSlot,
                mainStat,
                level,
                subStats,
                equipped, //5
                locked,
                sanctify,
                card
            };

            bool belowRarity = GetRarity(name) < scanSettings.MinimumArtifactRarity;
            if (beginMove != null)
            {
                if (!belowRarity)
                    artifactImages[6] = WaitForLockIcon(locked, LockSamplePosition, nextCard => GetLockedBitmap(nextCard, sanctified));
                beginMove();
            }
            bool belowLevel = ScanArtifactLevel(level) < scanSettings.MinimumArtifactLevel;

            // Never sets StopScanning here -- unlike WeaponScraper's controller path, artifact
            // sort-mode selection hasn't been ported (mouse mode's artifact sort, SetSort/
            // SortByObtained, is a different mechanism than weapons' Level/Quality/Type dropdown, and
            // hasn't been confirmed reachable via controller at all). Filtering (not queuing) a
            // disqualified item is still safe on an unsorted grid; stopping the whole scan early is
            // not, since it'd risk silently skipping later qualifying artifacts.
            if (belowRarity || belowLevel)
            {
                Logger.Info("Artifact scan #{0}: filtered out (belowRarity={1}, belowLevel={2}, sanctified={3}).",
                    id, belowRarity, belowLevel, sanctified);
                // Filtered-out items never reach ProcessImageCollectionAsync (GameScanner.cs),
                // the only place that normally saves per-region crops -- without this, a wrong
                // belowLevel/belowRarity read (e.g. a miscalibrated crop) filtered an item with zero
                // visual evidence of what was actually captured.
                SaveDebugScreenshot(name, $"artifacts/artifact{id}/name/name");
                SaveDebugScreenshot(level, $"artifacts/artifact{id}/level/level");
                SaveDebugScreenshot(card, $"artifacts/artifact{id}/card");
                artifactImages.ForEach(i => i.Dispose());
                return;
            }

            if (beginMove == null)
                artifactImages[6] = WaitForLockIcon(locked, LockSamplePosition, nextCard => GetLockedBitmap(nextCard, sanctified));

            Logger.Info("Artifact scan #{0}: queued for cataloguing (sanctified={1}).", id, sanctified);
            GameScanner.workerChannel.Writer.TryWrite(new OCRImageCollection(artifactImages, "artifact", id));
        }

        /// <summary>
        /// Takes an already-connected <paramref name="controller"/> that's already inside Inventory.
        /// Switches to Artifacts, sets sort-by-obtained and clears filters, then repeatedly reads
        /// the selected item's card and advances with a single left-stick push to the Right. No
        /// sort-MODE selection, i.e. Level/ Quality/Type (see <see cref="QueueScan"/>'s own comment)
        /// -- scans in whatever order the grid is currently in, filtering without early-stop.
        /// </summary>
        /// <param name="knownCurrentTab">See <see cref="InventoryScraper.SwitchToTab"/> --
        /// pass the previous controller-driven phase's returned tab (e.g. "Weapons") to skip
        /// re-detecting via OCR.</param>
        public string ScanArtifacts(GameController controller, int count = 0, string knownCurrentTab = null)
        {
            StopScanning = false;

            string currentTab = SwitchToTab(controller, "Artifacts", knownCurrentTab);
            SetSortByObtained(controller);
            ClearFilters(controller);

            int artifactCount = count == 0 ? ScanItemCount() : count;
            bool scansWholeList = count == 0;
            RepeatedCards = 0;

            // Mouse-mode's ScanArtifacts() caps the scan to SortByObtained * fullPage items when
            // that setting is active (fullPage = cols*rows from GetPageOfItems' blob detection,
            // "only scan the N most-recently-obtained pages").
            const int artifactsPerRow = 10;
            if (SortByObtained > 0 && SortByObtained * artifactsPerRow <= artifactCount)
            {
                artifactCount = SortByObtained * artifactsPerRow;
                scansWholeList = false;
            }

            ScanTiming timing = ScanTiming.Current;

            progressReporter.SetArtifact_Max(artifactCount);

            void MoveToNext() => controller.MoveStep(GameController.MenuDirection.Right,
                holdMs: ScaledControllerDelay(timing.ArtifactHold), settleMs: ScaledControllerDelay(timing.ArtifactSettle));

            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            byte[] previousCard = null;
            int scanned = 0, stuckReads = 0;
            double cardSeconds = 0, moveSeconds = 0;

            while (scanned < artifactCount && !GameScanner.CancelRequested && !StopScanning)
            {
                progressReporter.WaitIfCorrectionPending();

                // Not wrapped in `using` -- QueueScan hands `card` into
                // artifactImages, which either gets disposed immediately (filtered out) or flows
                // into the worker channel for async cataloguing/disposal, matching QueueScan's
                // mouse-path pattern. Disposing it here would race the worker thread.
                double started = stopwatch.Elapsed.TotalSeconds;
                Bitmap card = GetNextItemCard(ref previousCard);
                if (cardStayedTheSame) stuckReads++;
                cardSeconds += stopwatch.Elapsed.TotalSeconds - started;
                Task move = null;
                bool isLast = scanned + 1 >= artifactCount;
                QueueScan(card, scanned, timing.MoveWhileReading && !isLast ? () => move = Task.Run(MoveToNext) : null);
                scanned++;
                progressReporter.ItemScanned();

                if (isLast) break;

                started = stopwatch.Elapsed.TotalSeconds;
                if (move != null) move.GetAwaiter().GetResult();
                else MoveToNext();
                moveSeconds += stopwatch.Elapsed.TotalSeconds - started;
            }

            const int maxRepeats = 20;
            while (scansWholeList && scanned == artifactCount + RepeatedCards && RepeatedCards < maxRepeats
                && !GameScanner.CancelRequested && !StopScanning)
            {
                MoveToNext();
                Bitmap card = GetNextItemCard(ref previousCard);
                if (cardStayedTheSame)
                {
                    card.Dispose();
                    break;
                }
                QueueScan(card, scanned++);
                RepeatedCards++;
            }
            if (RepeatedCards > 0) Logger.Warn("Found {0} artifact(s) past the expected end of the list.", RepeatedCards);

            const int tooManyStuckReads = 10;
            if (stuckReads >= tooManyStuckReads)
                progressReporter.AddError($"The artifact scan stopped moving for {stuckReads} items, so some artifacts are probably missing.");

            Logger.Info("Artifact scan time: {0:0.0} s, {1:0.0} s of it capturing cards and {2:0.0} s waiting for moves.",
                stopwatch.Elapsed.TotalSeconds, cardSeconds, moveSeconds);

            Logger.Info("Controller artifact scan finished: {0} of {1} scanned (cancelled={2}, stopped={3})",
                scanned, artifactCount, GameScanner.CancelRequested, StopScanning);

            // Always report "Artifacts" here, not whatever SwitchToTab returned -- see
            // WeaponScraper.ScanWeapons's matching comment: by the time we get here the
            // inventory is on Artifacts regardless of whether the pre-switch OCR detection succeeded,
            // and reporting the real value lets the next phase skip re-running that same flaky OCR.
            return "Artifacts";
        }

        public async Task<(Artifact artifact, PendingNameCorrection pending)> CatalogueFromBitmapsAsync(List<Bitmap> bm, int id)
		{
			// Init Variables
			string gearSlot = null;
			string mainStat = null;
			string setName = null;
			string equippedCharacter = null;
			List<SubStat> subStats = new List<SubStat>();
            List<SubStat> unactivatedSubStats = new List<SubStat>();
            int rarity = 0;
			int level = 0;
			bool _lock = false;
			PendingNameCorrection pendingSet = null;

			if (bm.Count >= 6)
			{
				int a_name = 0; int a_gearSlot = 1; int a_mainStat = 2; int a_level = 3; int a_subStats = 4; int a_equippedCharacter = 5; int a_lock = 6; 
				// Get Rarity
				rarity = GetRarity(bm[a_name]);

				bool b_equipped = HasOwner(bm[a_equippedCharacter]);

				// Check for lock color
				_lock = IsLocked(bm[a_lock], LockSamplePosition);

				// Improved Scanning using multi threading
				List<Task> tasks = new List<Task>();

				var taskGear  = Task.Run(() => gearSlot = ScanArtifactGearSlot(bm[a_gearSlot]));
				var taskMain  = taskGear.ContinueWith( (antecedent) => mainStat = ScanArtifactMainStat(bm[a_mainStat], antecedent.Result));
				var taskLevel = Task.Run(() => level = ScanArtifactLevel(bm[a_level]));
				var taskSubs  = Task.Run(() => (subStats, unactivatedSubStats) = ScanArtifactSubStats(bm[a_subStats]));
				var taskName = Task.Run(() => (setName, pendingSet) = ScanArtifactSetDeferred(bm[a_name]));

				tasks.Add(taskGear);
				tasks.Add(taskMain);
				tasks.Add(taskLevel);
				tasks.Add(taskSubs);
				tasks.Add(taskName);
				if (b_equipped)
				{
					var taskEquip = Task.Run(() => equippedCharacter = ScanArtifactEquippedCharacter(bm[a_equippedCharacter]));
					tasks.Add(taskEquip);
				}

				await Task.WhenAll(tasks.ToArray());
			}
			return (new Artifact(setName, rarity, level, gearSlot, mainStat, subStats, unactivatedSubStats, equippedCharacter, id, _lock), pendingSet);
		}

		private int GetRarity(Bitmap bm)
		{
			var avg = imagePreprocessor.AverageColor(bm);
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

		public bool IsEnhancementMaterial(Bitmap card)
		{
			RECT reference = Navigation.GetAspectRatio() == new Size(16, 9) ?
				new RECT(new Rectangle(862, 80, 327, 560)) : (RECT)new Rectangle(862, 80, 328, 640);
			Bitmap nameBitmap = card.Clone(new RECT(
				Left: 0,
				Top: 0,
				Right: card.Width,
				Bottom: (int)( 38.0 / reference.Height * card.Height )), card.PixelFormat);
			string material = ScanEnhancementMaterialName(nameBitmap);
			return !string.IsNullOrWhiteSpace(material) && GenshinProcesor.enhancementMaterials.Contains(material.ToLower());
		}

		private string ScanEnhancementMaterialName(Bitmap bm)
		{
			GenshinProcesor.SetGamma(0.2, 0.2, 0.2, ref bm);
			Bitmap n = imagePreprocessor.ConvertToGrayscale(bm);
			imagePreprocessor.SetInvert(ref n);

			// Analyze
			string name = Regex.Replace(ocrService.AnalyzeText(n).ToLower(), @"[\W]", string.Empty);
			name = GenshinProcesor.FindClosestMaterialName(name);
			n.Dispose();

			return name;
		}

		#region Task Methods

		private string ScanArtifactGearSlot(Bitmap bm)
		{
			// Process Img
			Bitmap n = imagePreprocessor.ConvertToGrayscale(bm);
			imagePreprocessor.SetContrast(80.0, ref n);
			imagePreprocessor.SetInvert(ref n);

			string gearSlot = ocrService.AnalyzeText(n).Trim().ToLower();
			gearSlot = Regex.Replace(gearSlot, @"[\W_]", string.Empty);
			gearSlot = GenshinProcesor.FindClosestGearSlot(gearSlot);
			n.Dispose();
			return gearSlot;
		}

		private string ScanArtifactMainStat(Bitmap bm, string gearSlot)
		{
			switch (gearSlot)
			{
				// Flower of Life. Flat HP
				case "flower":
					return GenshinProcesor.Stats["hp"];

				// Plume of Death. Flat ATK
				case "plume":
					return GenshinProcesor.Stats["atk"];

				// Otherwise it's either sands, goblet or circlet.
				default:
					Bitmap copy = (Bitmap)bm.Clone();
					imagePreprocessor.SetContrast(100.0, ref copy);
					Bitmap n = imagePreprocessor.ConvertToGrayscale(copy);
					
					imagePreprocessor.SetThreshold(135, ref n);
					imagePreprocessor.SetInvert(ref n);

					// Get Main Stat
					string mainStat = ocrService.AnalyzeText(n).ToLower().Trim();
					

					// Remove anything not a-z as well as removes spaces/underscores
					mainStat = Regex.Replace(mainStat, @"[\W_0-9]", string.Empty);

					mainStat = GenshinProcesor.FindClosestStat(mainStat, 80);

					if (mainStat == "def" || mainStat == "atk" || mainStat == "hp")
					{
						mainStat += "_";
					}
					n.Dispose();
					copy.Dispose();
					return mainStat;
			}
		}

		private int ScanArtifactLevel(Bitmap bm)
		{
			// Process Img
			Bitmap n = imagePreprocessor.ConvertToGrayscale(bm);
			imagePreprocessor.SetContrast(80.0, ref n);
			imagePreprocessor.SetInvert(ref n);

			// numbersOnly = true => seems to interpret the '+' as a '4'
			string text = ocrService.AnalyzeText(n, Tesseract.PageSegMode.SingleWord).Trim().ToLower();
			n.Dispose();

			// Get rid of all non digits
			text = Regex.Replace(text, @"[\D]", string.Empty);

			return int.TryParse(text, out int level) ? level : -1;
		}

		internal static string RepairPercent(string line) => Regex.Replace(line, @"(\d\.\d)(?!\d{2}|%)\w?", "$1%");

		internal static (string stat, string value) SplitSubstat(string line)
		{
			Match result = Regex.Match(line, @"^(.*?)\d*\+\D{0,2}(\d.*)");
			if (!result.Success) result = Regex.Match(line, @"^(.*?)(\d+.*)");
			return (Regex.Replace(result.Groups[1].Value, @"[^\w]", string.Empty), result.Groups[2].Value);
		}

		private (List<SubStat> active, List<SubStat> unactivated) ScanArtifactSubStats(Bitmap artifactImage)
        {
            var first = ReadArtifactSubStats(artifactImage);
            if (SubStatsLookComplete(first.active.Concat(first.unactivated))) return first;

            using (Bitmap enlarged = GenshinProcesor.ScaleImage(artifactImage, 2))
            {
                var second = ReadArtifactSubStats(enlarged);
                return SubStatsLookComplete(second.active.Concat(second.unactivated)) ? second : first;
            }
        }

        internal static bool SubStatsLookComplete(IEnumerable<SubStat> substats)
        {
            return substats.Any() && substats.All(s => !string.IsNullOrWhiteSpace(s.stat) && s.value >= (s.stat.Contains("_") ? 1 : 9));
        }

		private (List<SubStat> active, List<SubStat> unactivated) ReadArtifactSubStats(Bitmap artifactImage)
        {
            Bitmap bm = (Bitmap)artifactImage.Clone();
			List<string> lines = new List<string>();
			List<SubStat> substats = new List<SubStat>();
			List<SubStat> unactivated = new List<SubStat>();
			string text;
            GenshinProcesor.SetBrightness(-30, ref bm);
            imagePreprocessor.SetContrast(85, ref bm);
			bool hasUnactivated = false;
			using (var n = imagePreprocessor.ConvertToGrayscale(bm))
			{
				text = ocrService.AnalyzeText(n, Tesseract.PageSegMode.Auto).ToLower();
			}

			if(text.Contains("(unactivated)"))
			{
				hasUnactivated = true;
			}

            lines = new List<string>(text.Split('\n'));
            lines.RemoveAll(line => string.IsNullOrWhiteSpace(line));

            var index = lines.FindIndex(line =>
				Regex.IsMatch(line, @"(piece|set|2-)") ||
				Regex.IsMatch(line.Trim(), @"^[A-Za-z\s]+:$")
			);
            if (index >= 0)
			{
				lines.RemoveRange(index, lines.Count - index);
			}

            bm.Dispose();
			for (int i = 0; i < lines.Count; i++)
			{
				var line = Regex.Replace(lines[i], @"(?:^[^a-zA-Z]*)", string.Empty).Replace(" ", string.Empty);

				if (line.Any(char.IsDigit))
				{
					Logger.Debug("Parsing artifact substat: {0}", line);

					SubStat substat = new SubStat();
					var (stat, value) = SplitSubstat(RepairPercent(line));

					string name = RepairPercent(line).Contains("%") ? stat + "%" : stat;

					substat.stat = GenshinProcesor.FindClosestStat(name, 80) ?? "";

					// Remove any non digits.
					value = Regex.Replace(value, @"[^0-9]", string.Empty);

					// Try to parse number
					if (!decimal.TryParse(value, out substat.value))
					{
						Logger.Debug("Failed to parse stat value from: {0}", line);
						substat.value = -1;
					}

					if (substat.value != -1 && substat.stat.Contains("_"))
					{
						substat.value /= 10;
					}

					if (string.IsNullOrWhiteSpace(substat.stat) || substat.value == -1)
					{
						Logger.Debug("Failed to parse stat from: {0}", line);
					}

					// Was substats.Insert(i, substat) -- i is the outer loop's index into *all* lines,
					// but substats only grows for lines that contain a digit (see the `if` above), so
					// i drifts past substats.Count as soon as any earlier line gets skipped, throwing
					// ArgumentOutOfRangeException on Insert. The intent is clearly to append parsed
					// substats in encountered order, which Add does correctly regardless of how many
					// lines were skipped.
					substats.Add(substat);
				}
			}

            if (substats.Count == 0)
			{
				Logger.Debug("Failed to obtain substats");
			}

			//if theres an unactivated substat, moves the last one (should be the only unactivated) to the unactivated list
			if (hasUnactivated && substats.Count > 0)
			{
				SubStat lastSubstat = substats[substats.Count - 1];
				unactivated.Insert(0, lastSubstat);
				substats.Remove(lastSubstat);
			}

            return (substats, unactivated);
        }

        private string ScanArtifactEquippedCharacter(Bitmap bm) => ReadOwner(bm, ocrService, imagePreprocessor);

		private (string setName, PendingNameCorrection pending) ScanArtifactSetDeferred(Bitmap itemName)
        {
            GenshinProcesor.SetGamma(0.2, 0.2, 0.2, ref itemName);
            Bitmap grayscale = imagePreprocessor.ConvertToGrayscale(itemName);
            imagePreprocessor.SetInvert(ref grayscale);

            // Analyze
            using (Bitmap padded = new Bitmap((int)(grayscale.Width + grayscale.Width * .1), grayscale.Height + (int)(grayscale.Height * .5)))
            {
                using (Graphics g = Graphics.FromImage(padded))
                {
                    g.Clear(Color.White);
                    g.DrawImage(grayscale, (padded.Width - grayscale.Width) / 2, (padded.Height - grayscale.Height) / 2);

                    var (rawText, confidence) = ocrService.AnalyzeTextWithConfidence(grayscale, Tesseract.PageSegMode.Auto);
                    var scannedText = rawText.ToLower().Replace("\n", " ");
                    string text = Regex.Replace(scannedText, @"[\W]", string.Empty);
                    string setName = GenshinProcesor.FindClosestArtifactSetFromArtifactName(text);

                    float confidencePercent = confidence * 100;
                    Logger.Debug("Artifact set name OCR: rawText=\"{0}\" matchedSet=\"{1}\" confidence={2:0.0}% threshold={3}%", text, setName, confidencePercent, scanSettings.OcrConfidenceThreshold);
                    // No fuzzy-match hit at all (setName null) is always worth a correction regardless
                    // of OCR confidence -- Tesseract can be very confident about text that still
                    // doesn't resemble any known artifact set.
                    PendingNameCorrection pending = null;
                    if (string.IsNullOrWhiteSpace(setName) || confidencePercent < scanSettings.OcrConfidenceThreshold)
                    {
                        Logger.Debug("Artifact set name below confidence threshold or no fuzzy match -- deferring inline correction to end of scan");
                        pending = new PendingNameCorrection(text, confidencePercent, "Artifact set name", corrected =>
                        {
                            if (string.IsNullOrWhiteSpace(corrected)) return null;
                            string normalized = Regex.Replace(corrected.ToLower(), @"[\W]", string.Empty);
                            return GenshinProcesor.FindClosestArtifactSetFromArtifactName(normalized) ?? corrected;
                        });
                    }

					grayscale.Dispose();

					return (setName, pending);
                }
            }
        }

        #endregion Task Methods
    }
}