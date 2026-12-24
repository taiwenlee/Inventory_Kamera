using InventoryKamera.game;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.Serialization;
using System.Text.RegularExpressions;

namespace InventoryKamera
{
    [Serializable]
	public struct Material : ISerializable
	{
		public string name;
		public int count;

		public Material(string _name, int _count)
		{
			name = _name;
			count = _count;
		}

		public void GetObjectData(SerializationInfo info, StreamingContext context) => info.AddValue(name, count);

		public override int GetHashCode()
		{
			return name.GetHashCode();
		}

		public override bool Equals(object obj)
		{
			return obj is Material material && name == material.name;
		}
	}

	internal class MaterialScraper : InventoryScraper
	{
		private static NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();


		public MaterialScraper(IOcrService ocrService, IImagePreprocessor imagePreprocessor, IScanSettings scanSettings, IScanProgressReporter progressReporter) : base(ocrService, imagePreprocessor, scanSettings, progressReporter)
		{
			inventoryPage = InventoryPage.CharacterDevelopmentItems;
		}

		public MaterialScraper(IOcrService ocrService, IImagePreprocessor imagePreprocessor, IScanSettings scanSettings, IScanProgressReporter progressReporter, InventoryPage section) : base(ocrService, imagePreprocessor, scanSettings, progressReporter)
		{
			inventoryPage = section;
		}

		internal void SetInventoryPage(InventoryPage page)
		{
			if (materialPages.Contains(page)) inventoryPage = page;
		}

		private int ScanMora()
		{
			var region = new Rectangle(
				x: (int)(125 / 1280.0 * Navigation.GetWidth()),
				y: (int)(665 / 720.0 * Navigation.GetHeight()),
				width: (int)(300 / 1280.0 * Navigation.GetWidth()),
				height: (int)(30 / 720.0 * Navigation.GetHeight()));

			if (Navigation.GetAspectRatio() == new Size(8, 5))
			{
				region.Y = (int)( 740 / 800.0 * Navigation.GetHeight() );
			}

			using (var screenshot = Navigation.CaptureRegion(region))
			{
				string mora = ParseMoraFromScreenshot(screenshot);

				if (int.TryParse(mora, out int count))
				{
					progressReporter.ResetCharacterDisplay();
					progressReporter.SetMora(screenshot, count);
                    if (scanSettings.LogScreenshots) 
						SaveInventoryBitmap(screenshot, "mora.png");
				}
				else
				{
					progressReporter.SetNavigation_Image(screenshot);
					progressReporter.AddError("Unable to parse mora count");
					SaveInventoryBitmap(screenshot, "mora.png");
				}
				return count;
			}
		}

		public string ParseMoraFromScreenshot(Bitmap screenshot)
		{
			using (var gray = imagePreprocessor.ConvertToGrayscale(screenshot))
			{
				var invert = (Bitmap)gray.Clone();
				imagePreprocessor.SetInvert(ref invert);
				var input = ocrService.AnalyzeText(invert).Split(' ').ToList();
				Logger.Debug("Scanned mora input: {0}", input.ToString());
				input.RemoveAll(e => Regex.IsMatch(e.Trim(), @"[^0-9]") || string.IsNullOrWhiteSpace(e.Trim()));
				var mora = input.LastOrDefault();
				Logger.Debug("Parsed mora input: {0}", mora);
				return mora;
			}
		}

		private static KeyValuePair<int, int>? SafeExtractMaxCounter(Dictionary<int, int> counts)
		{
            return counts.Count == 0 ? null : (KeyValuePair<int, int>?)counts.Aggregate((l, r) => l.Value > r.Value ? l : r);
        }

		/// <summary>
		/// Controller-mode equivalent of <see cref="ScanMaterialName"/>: reads from the
		/// always-visible detail card (<see cref="InventoryScraper.GetItemNameBitmap"/>) instead of
		/// the mouse-hover popup region.
		/// </summary>
		private string ScanMaterialName(Bitmap nameBitmap)
		{
			// SetGamma/ConvertToGrayscale clone and reassign rather than mutate in place -- plain
			// locals (not `using`-declared) since C# disallows passing a using variable by ref, and
			// each stage's bitmap is disposed explicitly once the next stage's copy exists.
			Bitmap bm = (Bitmap)nameBitmap.Clone();
			GenshinProcesor.SetGamma(0.2, 0.2, 0.2, ref bm);

			Bitmap n = imagePreprocessor.ConvertToGrayscale(bm);
			bm.Dispose();
			imagePreprocessor.SetInvert(ref n);

			string text;
			using (n)
			{
				text = ocrService.AnalyzeText(n, Tesseract.PageSegMode.Auto);
			}
			text = Regex.Replace(text, @"[\W\s]", string.Empty).ToLower();

			if (inventoryPage == InventoryPage.CharacterDevelopmentItems)
				return GenshinProcesor.FindClosestDevelopmentName(text);

			if (inventoryPage == InventoryPage.Materials)
				return GenshinProcesor.FindClosestMaterialName(text);

			return null;
		}

		// Controller mode's grid is 10 items per row -- also used as ArtifactScraper.ScanArtifacts's
		// per-row page cap.
		private const int itemsPerRow = 10;

		// 5 rows fit on screen before the grid needs to scroll at 16:9; 6 rows fit at 16:10. That
		// means only RowsVisiblePreScroll + 1 fixed y-positions ever exist (the pre-scroll rows,
		// plus one shared "scrolled" position for every row past that), not one per inventory row.
		private static int RowsVisiblePreScroll => Navigation.IsNormal ? 5 : 6;

		private const double quantityColStep = 0.061044;
		private const double quantityBaseX = 0.0831;
		private static double QuantityRow0Y => Navigation.IsNormal ? 0.2150 : 0.1943;
		private static double QuantityLastPreScrollRowY => Navigation.IsNormal ? 0.7340 : 0.7771;
		private static double QuantityRowStep => (QuantityLastPreScrollRowY - QuantityRow0Y) / (RowsVisiblePreScroll - 1);
		private static double QuantityPostScrollY => Navigation.IsNormal ? 0.7674 : 0.7900;
		private static double QuantityWidth => Navigation.IsNormal ? 0.0510 : 0.0509;
		private static double QuantityHeight => Navigation.IsNormal ? 0.0206 : 0.01615;

		private const double quantityDriftPerScrollRowMaterials = 0.0015;
		private const double quantityDriftPerScrollRowCharDevItems = 0.001;

		/// <summary>
		/// Only a starting estimate / fallback now -- <see cref="DetectRowQuantityBand"/> refines it
		/// per row against the actual on-screen band.
		/// </summary>
		private double ExpectedRowQuantityTop(int globalRow)
		{
			if (globalRow < RowsVisiblePreScroll)
				return QuantityRow0Y + globalRow * QuantityRowStep;
			double driftPerScrollRow = inventoryPage == InventoryPage.CharacterDevelopmentItems
				? quantityDriftPerScrollRowCharDevItems
				: quantityDriftPerScrollRowMaterials;
			return QuantityPostScrollY + (globalRow - RowsVisiblePreScroll) * driftPerScrollRow;
		}

		/// <summary>
		/// Detects the current row's quantity-band TOP (window-height fraction) so every column reads off
		/// one band -- one detection per row, not per cell. The quantity band is a solid WHITE strip at
		/// the bottom of each cell (dark digits on white), so it's the brightest full-width horizontal
		/// feature in the row; icons (colored) and inter-cell gaps (dark) don't match. Captures a
		/// full-row-width strip around <see cref="ExpectedRowQuantityTop"/>, counts near-white pixels per
		/// scan-line, and finds the longest contiguous run that's mostly white. Only the band TOP is
		/// detected (for scroll-drift correction); the crop height stays fixed at <see cref="QuantityHeight"/>,
		/// since <see cref="ScanQuantityBitmap"/>'s top-25% whiteout is tuned to that tight height and a
		/// taller crop lets it eat into the digits. Falls back to the fixed estimate if no clear band is
		/// found -- so a failed detection is never worse than the old behavior.
		/// </summary>
		private (double topFrac, double heightFrac) DetectRowQuantityBand(int globalRow)
		{
			double expectedTop = ExpectedRowQuantityTop(globalRow);

			int winW = Navigation.GetWidth(), winH = Navigation.GetHeight();
			double marginFrac = QuantityHeight * 1.5;   // vertical slack for scroll shift
			int stripX = (int)(quantityBaseX * winW);
			int stripY = (int)((expectedTop - marginFrac) * winH);
			int stripW = (int)((quantityColStep * (itemsPerRow - 1) + QuantityWidth) * winW);
			int stripH = (int)((QuantityHeight + 2 * marginFrac) * winH);

			// Clamp fully inside the window so CaptureRegion can't throw on an out-of-bounds rect.
			stripX = Math.Max(0, stripX);
			stripY = Math.Max(0, stripY);
			stripW = Math.Min(stripW, winW - stripX);
			stripH = Math.Min(stripH, winH - stripY);
			if (stripW <= 0 || stripH <= 0) return (expectedTop, QuantityHeight);

			using (Bitmap strip = Navigation.CaptureRegion(new Rectangle(stripX, stripY, stripW, stripH)))
			using (Bitmap gray = imagePreprocessor.ConvertToGrayscale(strip))
			{
				if (scanSettings.LogScreenshots)
					SaveInventoryBitmap(strip, $"quantityband/row{globalRow}_strip.png");

				const int whiteThreshold = 200;   // near-white
				int h = gray.Height, w = gray.Width;
				int required = (int)(w * 0.5);    // a band row is >=50% white across the row width

				int runTop = -1, runLen = 0, bestTop = -1, bestLen = 0;
				for (int y = 0; y < h; y++)
				{
					int white = 0;
					for (int x = 0; x < w; x++)
						if (gray.GetPixel(x, y).R >= whiteThreshold) white++;

					if (white >= required)
					{
						if (runTop < 0) runTop = y;
						runLen++;
						if (runLen > bestLen) { bestLen = runLen; bestTop = runTop; }
					}
					else { runTop = -1; runLen = 0; }
				}

				if (bestTop < 0)
				{
					Logger.Debug("Row {0} quantity-band: no white band found -- using fixed estimate {1:0.0000}.", globalRow, expectedTop);
					return (expectedTop, QuantityHeight);
				}

				double bandTopFrac = (stripY + bestTop) / (double)winH;
				Logger.Debug("Row {0} quantity-band: estimate top={1:0.0000} -> detected band top={2:0.0000} ({3}px), height fixed at {4:0.0000}",
					globalRow, expectedTop, bandTopFrac, bestLen, QuantityHeight);
				return (bandTopFrac, QuantityHeight);
			}
		}

		/// <summary>
		/// The quantity crop for one cell, given the row's (detected) band top + height and the column.
		/// Columns never shift horizontally, so x is always quantityBaseX + column*quantityColStep.
		/// </summary>
		private Rectangle GetQuantityRegion(double rowTopFrac, double rowHeightFrac, int column)
		{
			double x = quantityBaseX + column * quantityColStep;
			return new Rectangle(
				x: (int)(x * Navigation.GetWidth()),
				y: (int)(rowTopFrac * Navigation.GetHeight()),
				width: (int)(QuantityWidth * Navigation.GetWidth()),
				height: (int)(rowHeightFrac * Navigation.GetHeight()));
		}

		/// <summary>
		/// Controller-mode equivalent of <see cref="ScanMaterialCount"/>'s digit-recognition pipeline
		/// (multi-scale color filter -> grayscale -> invert -> threshold -> OCR, majority-vote fallback
		/// across scales) -- identical to that method's logic, just fed a bitmap already captured from
		/// <see cref="GetQuantityRegion"/> instead of re-deriving a grid-cell's bottom
		/// strip from a mouse-detected rectangle (there is no such rectangle in controller mode).
		/// </summary>
		private int ScanQuantityBitmap(Bitmap quantityBitmap)
		{
			Dictionary<int, int> counts = new Dictionary<int, int>();

			var rRange = new IntRange(0, 150);
			var bRange = new IntRange(0, 150);
			var gRange = new IntRange(0, 150);

			for (var scale = 1.0; scale <= 3; scale += 0.5)
			{
				using (Bitmap rescaled = GenshinProcesor.ResizeImage(quantityBitmap, (int)(quantityBitmap.Width * scale), (int)(quantityBitmap.Height * scale)))
				{
					Bitmap copy = (Bitmap)rescaled.Clone();
					imagePreprocessor.FilterColors(ref copy, rRange, bRange, gRange);

					for (int i = 0; i < copy.Width; i++)
						for (int j = 0; j < copy.Height * 0.25; j++)
							copy.SetPixel(i, j, Color.White);

					Bitmap n = imagePreprocessor.ConvertToGrayscale(copy);

					imagePreprocessor.SetInvert(ref n);
					imagePreprocessor.SetThreshold(50, ref n);

					string original = ocrService.AnalyzeText(n).Trim();

					n.Dispose();
					copy.Dispose();

					if (int.TryParse(original, out int val)) return val;

					var cleaned = original;
					cleaned = cleaned.Replace("M", "111");
					cleaned = Regex.Replace(cleaned, @"[^0-9]", string.Empty);

					int.TryParse(cleaned, out val);

					Logger.Debug("Material quantity OCR: raw=\"{0}\" cleaned=\"{1}\" parsed={2}", original, cleaned, val);

					if (counts.TryGetValue(val, out var counter))
					{
						if (counter >= 3 && val != 0) return val;
						counts[val]++;
					}
					else
					{
						counts.Add(val, 1);
					}
				}
			}

			var nullableMode = SafeExtractMaxCounter(counts);
			if (nullableMode == null)
				return 0;

			var mode = nullableMode.Value;
			if (mode.Key == 0 && counts.Count >= 5)
				return 0;

			counts.Remove(mode.Key);
			return SafeExtractMaxCounter(counts)?.Value ?? 0;
		}

		/// <summary>
		/// Controller-driven materials/character-development-items scan. Name is read via the same
		/// always-visible detail card technique as <see cref="WeaponScraper.ScanWeapons"/>/<see
		/// cref="ArtifactScraper.ScanArtifacts"/>. Since this tab has no per-page item-count readout
		/// (<see cref="InventoryScraper.ScanItemCount"/> only covers Weapons/Artifacts/
		/// Furnishings), this stops once a scanned name repeats one already
		/// recorded.
		/// </summary>
		/// <returns>The tab actually active once this method returns, to hand into the next
		/// controller-driven phase (see <see cref="InventoryScraper.SwitchToTab"/>).</returns>
		internal string ScanMaterials(GameController controller, ref Inventory inventory, string knownCurrentTab = null)
		{
			StopScanning = false;

			string targetTab = inventoryPage == InventoryPage.CharacterDevelopmentItems
				? "Character Development Items"
				: "Materials";

			string currentTab = SwitchToTab(controller, targetTab, knownCurrentTab);

			// Full-window reference shot of the grid before scanning starts -- useful alongside the
			// per-item quantity crops for judging whether GetQuantityRegion's fixed
			// percentages actually line up with the real grid (e.g. the 16:10 row-count/spacing gap).
			if (scanSettings.LogScreenshots)
			{
				using (var fullInventory = Navigation.CaptureWindow())
				{
					SaveInventoryBitmap(fullInventory, $"FullInventory_{Navigation.GetWidth()}x{Navigation.GetHeight()}.png");
				}
			}

			byte[] previousCard = null;
			int scanned = 0;
			int column = 0;
			int globalRow = 0;
			int consecutiveEmptyReads = 0;
			const int maxConsecutiveEmptyReads = 3;
			bool loggedPostScrollShot = false;
			// Detected once per row (at column 0) and reused for all 10 columns -- every quantity in a
			// row shares one band. Falls back to the fixed estimate inside DetectRowQuantityBand.
			double rowQuantityTop = ExpectedRowQuantityTop(0);
			double rowQuantityHeight = QuantityHeight;

			while (!GameScanner.CancelRequested && !StopScanning)
			{
				progressReporter.WaitIfCorrectionPending();

				// New row: find where this row's white quantity band actually sits.
				if (column == 0)
					(rowQuantityTop, rowQuantityHeight) = DetectRowQuantityBand(globalRow);

				if (scanSettings.LogScreenshots && !loggedPostScrollShot && globalRow == RowsVisiblePreScroll)
				{
					loggedPostScrollShot = true;
					using (var postScrollShot = Navigation.CaptureWindow())
					{
						SaveInventoryBitmap(postScrollShot, $"FullInventory_PostScroll_{Navigation.GetWidth()}x{Navigation.GetHeight()}.png");
					}
				}

				using (Bitmap card = GetNextItemCard(ref previousCard))
				using (Bitmap nameBitmap = GetItemNameBitmap(card))
				{
					string name = ScanMaterialName(nameBitmap);
					Material material = new Material(name, 0);

					if (string.IsNullOrEmpty(name))
					{
						consecutiveEmptyReads++;
						if (consecutiveEmptyReads >= maxConsecutiveEmptyReads)
						{
							Logger.Debug("{0} consecutive unreadable item names -- assuming end of {1} list, stopping controller scan.",
								consecutiveEmptyReads, inventoryPage);
							break;
						}
					}
					else
					{
						consecutiveEmptyReads = 0;
					}

					if (!string.IsNullOrEmpty(name) && inventory.Materials.Contains(material))
					{
						Logger.Debug("Repeat material found ({0}) -- stopping controller {1} scan.", name, inventoryPage);
						break;
					}

					if (!string.IsNullOrEmpty(name))
					{
						using (Bitmap quantity = Navigation.CaptureRegion(GetQuantityRegion(rowQuantityTop, rowQuantityHeight, column)))
						{
							int count = ScanQuantityBitmap(quantity);
							if (count == 0)
							{
								progressReporter.AddError($"Failed to parse quantity for {name}");
							}
							if (scanSettings.LogScreenshots || count == 0)
							{
								SaveInventoryBitmap(quantity, $"quantity/{name}_Quantity.png");
							}

							material.count = count;
							inventory.Materials.Add(material);
							progressReporter.ResetCharacterDisplay();
							progressReporter.SetMaterial(nameBitmap, quantity, name, count);
							scanned++;
						}
					}
				}

				controller.MoveStep(GameController.MenuDirection.Right,
					holdMs: ScaledControllerDelay(80), settleMs: ScaledControllerDelay(100));

				column++;
				if (column >= itemsPerRow)
				{
					column = 0;
					globalRow++;
				}
			}

			Logger.Info("Controller {0} scan finished: {1} scanned (cancelled={2}, stopped={3})",
				inventoryPage, scanned, GameScanner.CancelRequested, StopScanning);

			// Always report targetTab here, not whatever SwitchToTab returned -- see
			// WeaponScraper.ScanWeapons's matching comment: by the time we get here the
			// inventory is on targetTab regardless of whether the pre-switch OCR detection succeeded,
			// and reporting the real value lets the next phase skip re-running that same flaky OCR.
			return targetTab;
		}
    }
}