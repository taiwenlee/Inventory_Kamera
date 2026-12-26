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
		private static double QuantityHeight => QuantityHeightFor(Navigation.GetWidth(), Navigation.GetHeight());

		internal static double QuantityHeightFor(int windowWidth, int windowHeight) => 0.0206 * 9 / 16 * windowWidth / windowHeight;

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

		private (double topFrac, bool found) DetectRowQuantityBand(int globalRow)
		{
			const double searchMargin = 0.06;

			double expectedTop = ExpectedRowQuantityTop(globalRow);
			int winW = Navigation.GetWidth(), winH = Navigation.GetHeight();
			int stripX = (int)(quantityBaseX * winW);
			int stripY = Math.Max(0, (int)((expectedTop - searchMargin) * winH));
			int stripW = Math.Min((int)((quantityColStep * (itemsPerRow - 1) + QuantityWidth) * winW), winW - stripX);
			int stripH = Math.Min((int)((QuantityHeight + 2 * searchMargin) * winH), winH - stripY);

			using (Bitmap strip = Navigation.CaptureRegion(new Rectangle(stripX, stripY, stripW, stripH)))
			using (Bitmap gray = imagePreprocessor.ConvertToGrayscale(strip))
			{
				if (scanSettings.LogScreenshots)
					SaveInventoryBitmap(strip, $"quantityband/{inventoryPage}_row{globalRow}_strip.png");

				int bandHeight = (int)(QuantityHeight * winH);
				int expectedY = (int)(expectedTop * winH) - stripY;
				double step = quantityColStep * winW, cardWidth = QuantityWidth * winW;
				int top = FindQuantityBand(WhiteShare(gray, step, cardWidth, itemsPerRow), expectedY, bandHeight);
				if (top < 0) top = FindQuantityBand(WhiteShare(gray, step, cardWidth, 1), expectedY, bandHeight);

				if (top < 0)
				{
					Logger.Debug("Row {0} quantity-band: no full-height band found -- using fixed estimate {1:0.0000}.", globalRow, expectedTop);
					return (expectedTop, false);
				}

				double topFrac = (stripY + top) / (double)winH;
				Logger.Debug("Row {0} quantity-band: estimate top={1:0.0000} -> detected band top={2:0.0000}", globalRow, expectedTop, topFrac);
				return (topFrac, true);
			}
		}

		internal static double[] WhiteShare(Bitmap gray, double columnStep, double cardWidth, int columns)
		{
			const int whiteThreshold = 200;
			const int xStep = 4;

			var share = new double[gray.Height];
			for (int y = 0; y < gray.Height; y++)
			{
				int white = 0, total = 0;
				for (int column = 0; column < columns; column++)
				{
					int right = Math.Min(gray.Width, (int)(column * columnStep + cardWidth * 0.95));
					for (int x = (int)(column * columnStep + cardWidth * 0.05); x < right; x += xStep, total++)
						if (gray.GetPixel(x, y).R >= whiteThreshold) white++;
				}
				share[y] = (double)white / total;
			}
			return share;
		}

		internal static int FindQuantityBand(double[] whiteShare, int expectedTop, int bandHeight)
		{
			int best = -1;
			int runStart = -1;

			for (int y = 0; y <= whiteShare.Length; y++)
			{
				if (y < whiteShare.Length && whiteShare[y] >= 0.7)
				{
					if (runStart < 0) runStart = y;
					continue;
				}

				bool fullHeight = runStart >= 0 && y - runStart >= bandHeight * 0.85 && y - runStart <= bandHeight * 2.3;
				bool openEnded = runStart > 0 && y == whiteShare.Length && y - runStart >= bandHeight
					&& Math.Abs(runStart - expectedTop) <= bandHeight / 4;
				if ((fullHeight || openEnded) && (best < 0 || Math.Abs(runStart - expectedTop) < Math.Abs(best - expectedTop)))
					best = runStart;
				runStart = -1;
			}
			return best;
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

		private static readonly Color QuantityTextColor = Color.FromArgb(73, 83, 102);

		internal (int count, bool sure) ScanQuantityBitmap(Bitmap quantityBitmap)
		{
			using (Bitmap digits = GenshinProcesor.IsolateColors(quantityBitmap, 100, QuantityTextColor))
			{
				using (Bitmap cleared = (Bitmap)digits.Clone())
				{
					ClearMarksTouchingEdge(cleared);
					var result = PickQuantity(ReadQuantity(cleared).Concat(ReadFramedQuantity(quantityBitmap)));
					return result.count > 0 ? result : (PickQuantity(ReadQuantity(digits)).count, false);
				}
			}
		}

		internal static void ClearMarksTouchingEdge(Bitmap digits)
		{
			var pending = new Stack<Point>();
			for (int x = 0; x < digits.Width; x++) { pending.Push(new Point(x, 0)); pending.Push(new Point(x, digits.Height - 1)); }
			for (int y = 0; y < digits.Height; y++) { pending.Push(new Point(0, y)); pending.Push(new Point(digits.Width - 1, y)); }

			while (pending.Count > 0)
			{
				Point p = pending.Pop();
				if (p.X < 0 || p.Y < 0 || p.X >= digits.Width || p.Y >= digits.Height || digits.GetPixel(p.X, p.Y).R >= 250) continue;

				digits.SetPixel(p.X, p.Y, Color.White);
				for (int dx = -1; dx <= 1; dx++)
					for (int dy = -1; dy <= 1; dy++)
						pending.Push(new Point(p.X + dx, p.Y + dy));
			}
		}

		private IEnumerable<string> ReadQuantity(Bitmap digits)
		{
			foreach (double scale in new[] { 1.0, 2.0, 3.0, 1.5, 2.5 })
			{
				using (Bitmap scaled = GenshinProcesor.ResizeImage(digits, (int)(digits.Width * scale), (int)(digits.Height * scale)))
				{
					string text = ocrService.AnalyzeText(scaled).Trim();
					Logger.Debug("Material quantity OCR: raw=\"{0}\" scale={1}", text, scale);
					yield return text;
				}
			}

		}

		private IEnumerable<string> ReadFramedQuantity(Bitmap quantityBitmap)
		{
			using (Bitmap digits = GenshinProcesor.IsolateColors(quantityBitmap, 150, QuantityTextColor))
			{
				ClearMarksTouchingEdge(digits);
				Rectangle ink = FindInk(digits);
				if (ink.IsEmpty) yield break;
				ink.Inflate(1, 1);
				ink.Intersect(new Rectangle(0, 0, digits.Width, digits.Height));

				foreach (int height in new[] { 20, 32, 40, 26, 60 })
				{
					using (Bitmap framed = FrameDigits(digits, ink, height))
					{
						string text = ocrService.AnalyzeText(framed, Tesseract.PageSegMode.SingleLine).Trim();
						Logger.Debug("Material quantity OCR: raw=\"{0}\" digit height={1}", text, height);
						yield return text;
					}
				}
			}
		}

		internal static Rectangle FindInk(Bitmap digits)
		{
			int left = digits.Width, top = digits.Height, right = -1, bottom = -1;
			for (int y = 0; y < digits.Height; y++)
			{
				for (int x = 0; x < digits.Width; x++)
				{
					if (digits.GetPixel(x, y).R >= 128) continue;
					left = Math.Min(left, x);
					right = Math.Max(right, x);
					top = Math.Min(top, y);
					bottom = Math.Max(bottom, y);
				}
			}
			return right < 0 ? Rectangle.Empty : Rectangle.FromLTRB(left, top, right + 1, bottom + 1);
		}

		private static Bitmap FrameDigits(Bitmap digits, Rectangle ink, int height)
		{
			const int margin = 20;
			int width = Math.Max(1, ink.Width * height / ink.Height);
			var framed = new Bitmap(width + margin * 2, height + margin * 2, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
			using (Graphics graphics = Graphics.FromImage(framed))
			using (Bitmap cut = digits.Clone(ink, digits.PixelFormat))
			using (Bitmap enlarged = GenshinProcesor.ResizeImage(cut, width, height))
			{
				graphics.Clear(Color.White);
				graphics.DrawImage(enlarged, new Rectangle(margin, margin, width, height));
			}
			return framed;
		}

		internal static (int count, bool sure) PickQuantity(IEnumerable<string> reads)
		{
			var votes = new Dictionary<int, int>();

			foreach (string read in reads)
			{
				if (!int.TryParse(read, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int count) || count == 0)
					continue;

				votes.TryGetValue(count, out int seen);
				votes[count] = seen + 1;
				if (votes[count] == 2) return (count, true);
			}
			return (votes.Keys.FirstOrDefault(), false);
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
			double rowQuantityTop = ExpectedRowQuantityTop(0);
			bool rowQuantityFound = false;

			ScanTiming timing = ScanTiming.Current;
			void MoveToNext() => controller.MoveStep(GameController.MenuDirection.Right,
				holdMs: ScaledControllerDelay(timing.MaterialHold), settleMs: ScaledControllerDelay(timing.MaterialSettle));

			System.Threading.Tasks.Task move = null;
			var stopwatch = System.Diagnostics.Stopwatch.StartNew();

			while (!GameScanner.CancelRequested && !StopScanning)
			{
				progressReporter.WaitIfCorrectionPending();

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
					if (column == 0)
					{
						const int maxLooks = 6;
						(rowQuantityTop, rowQuantityFound) = DetectRowQuantityBand(globalRow);
						for (int look = 1; look < maxLooks && !rowQuantityFound; look++)
						{
							game.PreciseTimer.Wait(25);
							(rowQuantityTop, rowQuantityFound) = DetectRowQuantityBand(globalRow);
						}
					}

					using Bitmap earlyQuantity = timing.MoveWhileReading
						? Navigation.CaptureRegion(GetQuantityRegion(rowQuantityTop, QuantityHeight, column))
						: null;
					if (timing.MoveWhileReading) move = System.Threading.Tasks.Task.Run(MoveToNext);

					string name = ScanMaterialName(nameBitmap);
					if (string.IsNullOrEmpty(name)) name = ReadEnlarged(nameBitmap, ScanMaterialName);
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
						using (Bitmap quantity = earlyQuantity ?? Navigation.CaptureRegion(GetQuantityRegion(rowQuantityTop, QuantityHeight, column)))
						{
							(int count, bool sure) = ScanQuantityBitmap(quantity);
							sure &= rowQuantityFound;
							if (count == 0)
							{
								progressReporter.AddError($"Failed to parse quantity for {name}");
							}
							else if (!sure)
							{
								progressReporter.AddError($"Not sure about the quantity for {name}. Read it as {count}.");
							}
							if (scanSettings.LogScreenshots || !sure)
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

				if (move != null) move.GetAwaiter().GetResult();
				else MoveToNext();
				move = null;

				column++;
				if (column >= itemsPerRow)
				{
					column = 0;
					globalRow++;
				}
			}

			move?.GetAwaiter().GetResult();
			ScanTiming.LastSeconds = stopwatch.Elapsed.TotalSeconds;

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