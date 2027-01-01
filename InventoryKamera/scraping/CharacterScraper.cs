using InventoryKamera.game;
using Nefarius.ViGEm.Client.Targets.Xbox360;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace InventoryKamera
{
    internal class CharacterScraper
	{
		private static NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();

		protected int NumOfCharToScan;

		private readonly IOcrService ocrService;
		private readonly IImagePreprocessor imagePreprocessor;
		private readonly IScanSettings scanSettings;
		private readonly IScanProgressReporter progressReporter;

        public CharacterScraper(IOcrService ocrService, IImagePreprocessor imagePreprocessor, IScanSettings scanSettings, IScanProgressReporter progressReporter)
		{
			this.ocrService = ocrService;
			this.imagePreprocessor = imagePreprocessor;
			this.scanSettings = scanSettings;
			this.progressReporter = progressReporter;
			NumOfCharToScan = scanSettings.NumOfCharToScan;
		}

		/// <summary>
		/// Childe (Tartaglia) passive buff fix -- his kit grants +1 auto-attack talent level to the
		/// first 4 party members once he's Ascension 4+, which the raw scanned talent level doesn't
		/// reflect. Used by the controller-driven batched path (<see cref="ScanCharacters"/>)
		/// since it only needs the final assembled roster, not how it was scanned.
		/// </summary>
		private void ApplyTartagliaFix(List<Character> Characters)
		{
			for (int i = 0; i < Characters.Count; i++)
			{
				if (Characters[i].NameGOOD.ToLower() == "tartaglia" && Characters[i].Ascension >= 4)
				{
					Logger.Info("Ascension 4+ Tartaglia found at position {0}.", i);
					int partySize = PartySizeWithTartaglia(Characters.Take(4).Select(c => c.Talents["auto"]).ToArray(), i);
					if (partySize > 0)
					{
						for (int j = 0; j < partySize; j++)
						{
							Characters[j].Talents["auto"] -= 1;
							Logger.Info("Applied Tartaglia auto attack fix to {0} at position {1}.", Characters[j].NameGOOD, j);
						}
						break;
					}
					else
					{
						Characters[i].Talents["auto"] -= 1;
						Logger.Info("Applied Tartaglia auto attack fix to self only.");
						break;
					}
				}
				else if (Characters[i].NameGOOD.ToLower() == "tartaglia") break;
			}
		}

		internal static int PartySizeWithTartaglia(int[] autoLevels, int tartaglia)
		{
			if (tartaglia >= autoLevels.Length) return 0;

			int unboosted = Array.IndexOf(autoLevels, 1);
			if (unboosted < 0) return autoLevels.Length;
			return unboosted > tartaglia ? unboosted : 0;
		}

		private void ApplySkirkFix(List<Character> Characters)
		{
			if (Characters.Count < 4) return;

			int skirkIndex = Characters.FindIndex(c => c.NameGOOD.ToLower() == "skirk");
			if (skirkIndex < 0 || skirkIndex >= 4) return;

			bool wholeTeamHydroOrCryo = Characters.Take(4).All(c =>
				c.Element != null && (c.Element.ToLower() == "hydro" || c.Element.ToLower() == "cryo"));

			if (!wholeTeamHydroOrCryo) return;

			Logger.Info("Skirk found on an all-Hydro/Cryo team -- applying team Skill buff correction.");
			for (int j = 0; j < 4; j++)
			{
				Characters[j].Talents["skill"] -= 1;
				Logger.Info("Applied Skirk skill fix to {0} at position {1}.", Characters[j].NameGOOD, j);
			}
		}

		/// <summary>
		/// Controller-driven character scan, batched by sub-tab across the whole roster instead of
		/// per-character. Interleaving sub-tabs per character would pay that animation cost
		/// repeatedly per character; this instead pays it exactly twice for the whole scan
		/// (Attributes to Constellations, a 3-step move past Weapons/Artifacts; Constellations to
		/// Talents, 1 step), independent of roster size -- at the cost of doing 3 full passes over
		/// the roster instead of 1. That trade favors batching since shoulder-tap advance is the
		/// cheap, already-fast-tuned primitive elsewhere (see <see
		/// cref="WeaponScraper.ScanWeapons"/>). Weapons and Artifacts sub-tabs are only transited
		/// through, never scanned, from this method (equipped gear is already covered by <see
		/// cref="WeaponScraper"/>/<see cref="ArtifactScraper"/>'s own controller scans). No
		/// dedicated rewind-to-start step exists between phases: a full scan's cursor is already
		/// back on the first character after Phase 1's wraparound detection, so Phase 2/3 just read
		/// forward again (which wraps around for free, since count equals the whole roster). A
		/// partial scan's cursor instead sits one character past the last one scanned (no
		/// wraparound, since the roster has more characters left over) -- Phase 2 reads backward
		/// from there (<see cref="ScanRosterBackward"/>) to reach the same characters a
		/// rewind-then-forward pass would, in half the shoulder taps, which conveniently leaves the
		/// cursor back on the first character for Phase 3 to read forward (<see
		/// cref="ScanRosterForward"/>) same as the full-scan case. Constellation-node navigation and
		/// talent reading each get their own controller-native method (<see
		/// cref="ScanConstellations"/>/<see cref="ScanTalents"/>) rather than reusing the mouse
		/// path's per-node click loop.
		/// <paramref name="Characters"/> is scanned up to <see cref="NumOfCharToScan"/> entries (0 =
		/// whole roster).
		/// </summary>
		public void ScanCharacters(GameController controller, ref List<Character> Characters, bool fromInventory = false)
		{
			int maxToScan = NumOfCharToScan;
			if (maxToScan != 0) progressReporter.SetCharacter_Max(maxToScan);
			progressReporter.ResetCharacterDisplay();

			if (!fromInventory)
			{
				EnterCharacterMenu(controller);
			}
			else if (!SwitchFromInventory(controller) && !GameScanner.CancelRequested)
			{
				Logger.Warn("The character screen didn't open from the inventory; going back to the game to open it.");
				controller.MashBack();
				game.PreciseTimer.Wait(Math.Max(4000, InventoryScraper.ScaledControllerDelay(3000)));
				EnterCharacterMenu(controller);
			}

			string firstName = null;
			var scanned = new HashSet<string>();

			// True once the loop breaks via wraparound (cursor already sitting back on the first
			// character); false if it breaks via the scan-count cap or a cancel request (cursor
			// sitting one character past the last one scanned, since the roster has more characters
			// than were scanned so no wraparound happened). Drives Phase 2's read direction below.
			bool endedAtFirstCharacter = false;

			var gapsBeforeEach = new List<int>();
			int gapSinceLastRecorded = 0;
			int wrapGap = 0; // taps from the last recorded character back to the first, once wrapped
			int unrecognizedCount = 0; // non-manequin slots whose name/element couldn't be read
			string previousName = null;
			int repeatedTaps = 0;
			var slots = new List<RosterSlot>();
			int position = 0;

			bool IsNewOnScreen(string shownName, string shownElement) => shownName != previousName && shownName != firstName;

			while (true)
			{
				string name = null, element = null;
				string rawRead = ScanNameAndElement(ref name, ref element, IsNewOnScreen);

				for (int wait = 0; wait < 10 && !string.IsNullOrWhiteSpace(name) && name == previousName; wait++)
				{
					game.PreciseTimer.Wait(InventoryScraper.ScaledControllerDelay(100));
					rawRead = ScanNameAndElement(ref name, ref element, IsNewOnScreen);
				}

				if (!string.IsNullOrWhiteSpace(name) && name == previousName && repeatedTaps < 2 && !GameScanner.CancelRequested)
				{
					Logger.Warn("Still on {0} after moving to the next character; trying again.", name);
					repeatedTaps++;
					AdvanceRoster(controller, Xbox360Button.RightShoulder, 1);
					continue;
				}
				repeatedTaps = 0;
				previousName = name;

				bool isManequin = name == "Manequin1" || name == "Manequin2";
				bool hasValidNameAndElement = !isManequin && !string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(element);

				if (!string.IsNullOrWhiteSpace(name) && !slots.Any(slot => slot.Is(name, element)))
					slots.Add(new RosterSlot(name, element, position));

				if (hasValidNameAndElement)
				{
					if (Characters.Count > 0 && name == firstName)
					{
						// Wrapped back to the first character -- stop before advancing again so the
						// cursor is left sitting on it.
						wrapGap = gapSinceLastRecorded;
						endedAtFirstCharacter = true;
						break;
					}

					bool ascended = false;
					int level = ScanLevel(ref ascended);
					if (level == -1)
					{
						progressReporter.AddError($"Could not determine {name}'s level. Setting to 1.");
						level = 1;
						ascended = false;
					}

					// Log the Attributes screen here -- after name/element/level are read but before the
					// duplicate gate below -- so the full-window capture always lands even when level (or
					// any other field) failed to parse. That failing case is exactly what's worth
					// debugging for a new aspect ratio like 16:10, where a mis-placed region is the reason
					// the read failed in the first place.
					LogCharacterScreenshot(name, "attributes", NameElementRegion());
					LogCharacterWindow(name, "attributes");

					if (!scanned.Contains(name))
					{
						var character = new Character
						{
							NameGOOD = name,
							Element = element,
							Level = level,
							Ascended = ascended
						};
						Characters.Add(character);
						gapsBeforeEach.Add(gapSinceLastRecorded);
						gapSinceLastRecorded = 0;
						scanned.Add(name);
						progressReporter.IncrementCharacterCount();
						if (Characters.Count == 1) firstName = name;
						Logger.Info("{0} attributes: element={1}, level={2}{3}", character.NameGOOD, character.Element, character.Level, character.Ascended ? "+" : "");
					}
					else
					{
						Logger.Info("Prevented {0} duplicate scan (controller)", name);
					}
				}
				else if (!isManequin)
				{
					// Name and element are read from a single combined OCR string and always fail
					// together (ScanNameAndElement clears both on any parse/element-mismatch failure),
					// so this is one combined error, not two -- with the raw OCR text so the user can see
					// what was actually read.
					progressReporter.AddError($"Could not determine character element and name (\"{rawRead}\")");

					// Unrecognized, non-manequin slot: it never gets added to Characters, so it's
					// already skipped by the Constellations (Phase 2) and Talents (Phase 3) passes (both
					// only iterate recorded characters). Save one full-window screenshot so the user can
					// identify who was skipped -- it goes in the top-level characters folder (not a
					// per-character subfolder, since we have no name to file it under). Saved regardless
					// of LogScreenshots: an unrecognized character is a failure worth capturing.
					unrecognizedCount++;
					Logger.Warn("Unrecognized character (raw OCR: \"{0}\") -- skipping all passes and saving a full screenshot.", rawRead);
					Directory.CreateDirectory("./logging/characters");
					using (var screenshot = Navigation.CaptureWindow())
						screenshot.Save($"./logging/characters/unrecognized_{unrecognizedCount}.png");

					if (unrecognizedCount >= 3 && slots.Count == 0 && !GameScanner.CancelRequested)
						throw ScanStartException.MenuNotOpened("character screen");
				}

				controller.TapButton(Xbox360Button.RightShoulder, InventoryScraper.ScaledControllerDelay(ScanTiming.Current.RosterHold));
				game.PreciseTimer.Wait(InventoryScraper.ScaledControllerDelay(ScanTiming.Current.RosterSettle));
				gapSinceLastRecorded++;
				position++;

				if (maxToScan != 0 && Characters.Count >= maxToScan) break;
				if (GameScanner.CancelRequested)
				{
					Logger.Info("Stopping character scan: cancel requested");
					break;
				}
			}

			int count = Characters.Count;
			if (count == 0) return;

			// If Phase 1 itself was cancelled, skip straight to the Tartaglia fix on whatever was
			// scanned rather than starting Phase 2/3 at all.
			if (GameScanner.CancelRequested)
			{
				ApplyTartagliaFix(Characters);
				ApplySkirkFix(Characters);
				return;
			}

			// Local functions/lambdas below can't capture the `ref` parameter Characters directly
			// (CS1628) -- alias it to a plain local. Same List<Character> instance either way.
			List<Character> characterList = Characters;

			// Gap from the last recorded character to wherever the cursor now sits: back at the
			// first character (full scan, via wrapGap) or however many manequin/duplicate slots past
			// the last one scanned (partial scan or cancel, via whatever accrued since).
			int gapAfterLast = endedAtFirstCharacter ? wrapGap : gapSinceLastRecorded;

			controller.Move(GameController.MenuDirection.Down, 3,
				holdMs: InventoryScraper.ScaledControllerDelay(150), settleMs: InventoryScraper.ScaledControllerDelay(150));

			var positions = new List<int>();
			foreach (int gap in gapsBeforeEach) positions.Add(gap + (positions.Count > 0 ? positions[positions.Count - 1] : 0));
			int lap = endedAtFirstCharacter ? positions[count - 1] + wrapGap - positions[0] : 0;

			bool ScanConstellation(Character character)
			{
				// Verify the roster cursor is actually on this character before pressing B -- on a
				// manequin (no constellation page) B closes the whole Character menu and derails the
				// scan. See VerifyOnExpectedCharacter.
				if (!VerifyOnExpectedCharacter(controller, character, slots, lap, "Constellation")) return false;

				character.Constellation = ReadConstellationPage(character)
					?? (IsFourStarCharacter(character)
						? ScanConstellationsGreedy(controller, character)
						: ScanConstellations(controller, character));
				Logger.Info("{0} Constellation: {1}", character.NameGOOD, character.Constellation);
				return true;
			}

			List<int> skipped = endedAtFirstCharacter
				? ScanRosterForward(controller, characterList, gapsBeforeEach, gapAfterLast, ScanConstellation)
				: ScanRosterBackward(controller, characterList, gapsBeforeEach, gapAfterLast, ScanConstellation);

			foreach (int i in RetrySkipped(controller, characterList, positions, lap, startIndex: 0, returnToFirst: true, skipped, ScanConstellation))
				progressReporter.AddError($"Could not read {characterList[i].NameGOOD}'s constellation. It was recorded as 0, and their talent levels may be too high.");

			if (GameScanner.CancelRequested)
			{
				ApplyTartagliaFix(Characters);
				ApplySkirkFix(Characters);
				return;
			}

			// --- Phase 3: Talents for the whole roster ---
			// Talents is immediately adjacent to Constellations in the sub-tab order, so this stays a
			// single step. Both Phase 2 branches above leave the cursor sitting back on the first
			// character (a full lap for the forward read, or the natural endpoint of the backward
			// read), so this phase can always read forward. No trailing gap needed (null) since this
			// is the last phase -- nothing follows that needs the cursor back at the start.
			controller.Move(GameController.MenuDirection.Down, 1,
				holdMs: InventoryScraper.ScaledControllerDelay(150), settleMs: InventoryScraper.ScaledControllerDelay(150));

			lastTalentLevels = null;

			bool ScanTalent(Character character)
			{
				// Same identity check as the constellation pass: confirm the cursor is on this
				// character before reading talents, so a drifted cursor doesn't record a manequin's or
				// the wrong character's talent levels.
				if (!VerifyOnExpectedCharacter(controller, character, slots, lap, "Talent"))
				{
					lastTalentLevels = null;
					return false;
				}

				character.Talents = ScanTalents(character);
				Logger.Info("{0} Talents: {1}", character.NameGOOD, "{" + string.Join(", ", character.Talents.Select(kv => kv.Key + "=" + kv.Value).ToArray()) + "}");

				ApplyConstellationTalentScaling(character);
				return true;
			}

			skipped = ScanRosterForward(controller, characterList, gapsBeforeEach, null, ScanTalent);
			foreach (int i in RetrySkipped(controller, characterList, positions, lap, startIndex: count - 1, returnToFirst: false, skipped, ScanTalent))
				progressReporter.AddError($"Could not read {characterList[i].NameGOOD}'s talents. They were recorded as 0.");

			ApplyTartagliaFix(Characters);
			ApplySkirkFix(Characters);
		}

		private void AdvanceRoster(GameController controller, Xbox360Button button, int taps)
		{
			for (int t = 0; t < taps; t++)
			{
				controller.TapButton(button, InventoryScraper.ScaledControllerDelay(ScanTiming.Current.RosterHold));
				game.PreciseTimer.Wait(InventoryScraper.ScaledControllerDelay(ScanTiming.Current.RosterSettle));
			}
		}

		/// <summary>
		/// Runs <paramref name="scanCharacter"/> once per character in <paramref
		/// name="characters"/>, assuming the cursor is already sitting on the first one, advancing
		/// forward (right shoulder) by the exact physical gap to the next character after each read
		/// -- <paramref name="gapsBeforeEach"/>[i] is the gap consumed to reach <paramref
		/// name="characters"/>[i], reused here to advance from character i to i+1. After the last
		/// character, advances by <paramref name="gapAfterLast"/> if given (used when the following
		/// phase also needs the cursor back at the start), or not at all if null (the last phase
		/// needs no such trailing move).
		/// </summary>
		private List<int> ScanRosterForward(GameController controller, List<Character> characters, List<int> gapsBeforeEach, int? gapAfterLast, Func<Character, bool> scanCharacter)
		{
			var skipped = new List<int>();
			int count = characters.Count;
			for (int i = 0; i < count; i++)
			{
				if (!scanCharacter(characters[i])) skipped.Add(i);

				if (GameScanner.CancelRequested)
				{
					Logger.Info("Stopping character scan: cancel requested");
					break;
				}

				int? gap = i < count - 1 ? gapsBeforeEach[i + 1] : gapAfterLast;
				if (gap.HasValue) AdvanceRoster(controller, Xbox360Button.RightShoulder, gap.Value);
			}
			return skipped;
		}

		/// <summary>
		/// Runs <paramref name="scanCharacter"/> once per character in <paramref name="characters"/>,
		/// last to first, assuming the cursor is sitting <paramref name="gapAfterLast"/> physical
		/// positions past the last character, advancing backward (left shoulder) by the exact gap
		/// before each read -- the mirror image of <see cref="ScanRosterForward"/>, reusing the same
		/// <paramref name="gapsBeforeEach"/> measurements since the physical distance between two
		/// characters doesn't depend on which direction it's crossed. Used for a partial scan, where
		/// reading backward from Phase 1's stopping point reaches the same characters a
		/// rewind-to-start-then-forward pass would, without the wasted rewind taps.
		/// </summary>
		private List<int> ScanRosterBackward(GameController controller, List<Character> characters, List<int> gapsBeforeEach, int gapAfterLast, Func<Character, bool> scanCharacter)
		{
			var skipped = new List<int>();
			int count = characters.Count;
			for (int i = count - 1; i >= 0; i--)
			{
				int gap = i == count - 1 ? gapAfterLast : gapsBeforeEach[i + 1];
				AdvanceRoster(controller, Xbox360Button.LeftShoulder, gap);
				if (!scanCharacter(characters[i])) skipped.Add(i);

				if (GameScanner.CancelRequested)
				{
					Logger.Info("Stopping character scan: cancel requested");
					break;
				}
			}
			return skipped;
		}

		private List<int> RetrySkipped(GameController controller, List<Character> characters, List<int> positions, int lap,
			int startIndex, bool returnToFirst, List<int> skipped, Func<Character, bool> scanCharacter)
		{
			var failed = new List<int>(skipped);
			if (skipped.Count == 0 || GameScanner.CancelRequested) return failed;

			Logger.Info("Going back to {0} skipped character(s)", skipped.Count);
			int cursor = positions[startIndex];

			void MoveTo(int position)
			{
				int taps = SignedTaps(cursor, position, lap);
				AdvanceRoster(controller, taps < 0 ? Xbox360Button.LeftShoulder : Xbox360Button.RightShoulder, Math.Abs(taps));
				cursor = position;
			}

			foreach (int i in skipped)
			{
				MoveTo(positions[i]);
				if (scanCharacter(characters[i])) failed.Remove(i);
				if (GameScanner.CancelRequested) return failed;
			}

			if (returnToFirst) MoveTo(positions[0]);
			return failed;
		}

		internal static int SignedTaps(int from, int to, int lap)
		{
			int taps = to - from;
			if (lap <= 0) return taps;

			taps = ((taps % lap) + lap) % lap;
			return taps > lap / 2 ? taps - lap : taps;
		}

		/// <summary>
		/// Opens Genshin's pause menu and navigates the controller-mode tab bar to the Character
		/// screen, then confirms with B. Unlike the Inventory sub-tab row (which does remember its
		/// last-viewed tab, see <see cref="InventoryScraper.SwitchToTab"/>), the pause menu's own
		/// top-level tab bar resets to [0,0] every time it's opened fresh from gameplay -- so
		/// Move(Right,2) then Move(Down,1) from [0,0] is always correct here, provided this is
		/// entered from the unpaused free-roam state.
		/// </summary>
		private void EnterCharacterMenu(GameController controller)
		{
			Navigation.sim.Keyboard.KeyPress(Navigation.escapeKey);
			Navigation.SystemWait(Navigation.Speed.UI);

			// Safety net (same idiom as GameController.ExitControllerMode): the previous
			// controller-driven phase's teardown already backs out of any nested menu, but
			// EnterControllerMode()'s A-press below assumes a clean free-roam state to avoid
			// triggering an unwanted in-game action instead of a scheme-switch nudge. Over-pressing
			// A here is harmless once already at the root (per MashBack's own doc comment).
			controller.MashBack();

			controller.EnterControllerMode();
			game.PreciseTimer.Wait(InventoryScraper.ScaledControllerDelay(2000));
			controller.OpenMenu();
			game.PreciseTimer.Wait(InventoryScraper.ScaledControllerDelay(2000));
			controller.Move(GameController.MenuDirection.Right, 2,
				holdMs: InventoryScraper.ScaledControllerDelay(300), settleMs: InventoryScraper.ScaledControllerDelay(300));
			controller.Move(GameController.MenuDirection.Down, 1,
				holdMs: InventoryScraper.ScaledControllerDelay(300), settleMs: InventoryScraper.ScaledControllerDelay(300));
			game.PreciseTimer.Wait(InventoryScraper.ScaledControllerDelay(600));
			controller.TapButton(Xbox360Button.B, holdMs: InventoryScraper.ScaledControllerDelay(300));
			game.PreciseTimer.Wait(Math.Max(ScanTiming.Current.MenuWaitMs, InventoryScraper.ScaledControllerDelay(2000)));
		}

		private bool SwitchFromInventory(GameController controller)
		{
			int moveDelay = InventoryScraper.ScaledControllerDelay(300);

			controller.TapButton(Xbox360Button.A);
			game.PreciseTimer.Wait(Math.Max(1500, InventoryScraper.ScaledControllerDelay(2000)));
			controller.Move(GameController.MenuDirection.Right, 2, holdMs: moveDelay, settleMs: moveDelay);
			controller.Move(GameController.MenuDirection.Up, 1, holdMs: moveDelay, settleMs: moveDelay);
			game.PreciseTimer.Wait(InventoryScraper.ScaledControllerDelay(600));
			if (scanSettings.LogScreenshots)
			{
				Directory.CreateDirectory("./logging/characters");
				using (var screenshot = Navigation.CaptureWindow())
					screenshot.Save("./logging/characters/menu_before_characters.png");
			}
			controller.TapButton(Xbox360Button.B, holdMs: moveDelay);
			game.PreciseTimer.Wait(Math.Max(ScanTiming.Current.MenuWaitMs, InventoryScraper.ScaledControllerDelay(2000)));

			string name = null, element = null;
			ScanNameAndElement(ref name, ref element, (_, _) => false);
			return !string.IsNullOrWhiteSpace(name);
		}

		private bool VerifyOnExpectedCharacter(GameController controller, Character character, List<RosterSlot> slots, int lap, string phaseLabel)
		{
			const int maxCorrections = 3;
			for (int correction = 0; ; correction++)
			{
				string currentName = null, currentElement = null;
				for (int attempt = 0; attempt < 4; attempt++)
				{
					if (attempt > 0) game.PreciseTimer.Wait(InventoryScraper.ScaledControllerDelay(100));

					ScanNameAndElement(ref currentName, ref currentElement, character.Matches);
					if (character.Matches(currentName, currentElement)) return true;
					if (currentName == null) break;
				}

				int taps = correction < maxCorrections && !GameScanner.CancelRequested
					? TapsToCharacter(slots, currentName, currentElement, character, lap)
					: 0;
				if (taps == 0)
				{
					Logger.Warn("{0} scan expected \"{1}\" but the selected slot reads \"{2}\" -- skipping this character.",
						phaseLabel, character.NameGOOD, currentName ?? "(unreadable)");
					Directory.CreateDirectory("./logging/characters");
					using (var screenshot = Navigation.CaptureWindow())
						screenshot.Save($"./logging/characters/{phaseLabel}_{character.NameGOOD}_unreadable.png".ToLower());
					return false;
				}

				Logger.Info("{0} scan expected \"{1}\" but the selected slot reads \"{2}\"; moving {3} slot(s) to it.",
					phaseLabel, character.NameGOOD, currentName, taps);
				AdvanceRoster(controller, taps < 0 ? Xbox360Button.LeftShoulder : Xbox360Button.RightShoulder, Math.Abs(taps));
			}
		}

		internal static int TapsToCharacter(IReadOnlyList<RosterSlot> slots, string currentName, string currentElement, Character target, int lap)
		{
			RosterSlot from = slots.FirstOrDefault(slot => slot.Is(currentName, currentElement));
			RosterSlot to = slots.FirstOrDefault(slot => target.Matches(slot.Name, slot.Element));
			return from == null || to == null ? 0 : SignedTaps(from.Position, to.Position, lap);
		}

		internal sealed class RosterSlot
		{
			internal RosterSlot(string name, string element, int position)
			{
				Name = name;
				Element = element;
				Position = position;
			}

			internal string Name { get; }
			internal string Element { get; }
			internal int Position { get; }

			internal bool Is(string name, string element) =>
				Name == name && string.Equals(Element, element, StringComparison.OrdinalIgnoreCase);
		}

		/// <summary>
		/// The always-visible name/element header region on the Character screen. Shared by <see
		/// cref="ScanNameAndElement"/>'s OCR read and Phase 1's per-character attributes screenshot.
		/// </summary>
		private static Rectangle NameElementRegion() => new RECT(
			Left:   (int)( 0.0941 * Navigation.GetWidth() ),
			Top:    (int)( 0.0430 * Navigation.GetHeight() ),
			Right:  (int)( 0.2442 * Navigation.GetWidth() ),
			Bottom: (int)( 0.0920 * Navigation.GetHeight() ));

		/// <summary>
		/// Saves a screenshot of just <paramref name="region"/> (the section actually being scanned,
		/// not the whole window) under a per-character logging folder, gated on
		/// <see cref="scanSettings"/>'s LogScreenshots setting -- shared by every controller-path
		/// capture point (<see cref="ScanCharacters"/>'s Attributes read,
		/// <see cref="ScanConstellations"/> per node, <see cref="ScanTalents"/>). <paramref
		/// name="relativeName"/> may contain '/' to nest into a subfolder (e.g.
		/// <c>"constellations/constellation_1"</c>).
		/// </summary>
		private void LogCharacterScreenshot(string characterName, string relativeName, Rectangle region, bool force = false)
		{
			if (!force && !scanSettings.LogScreenshots) return;

			string path = $"./logging/characters/{characterName}/{relativeName}.png";
			Directory.CreateDirectory(Path.GetDirectoryName(path));
			using (var screenshot = Navigation.CaptureRegion(region))
				screenshot.Save(path);
		}

		/// <summary>
		/// Saves a full-window screenshot (the whole game window, not just the scanned region) next to
		/// the region crop that <see cref="LogCharacterScreenshot"/> writes, gated on the same
		/// LogScreenshots setting. Purpose is coordinate discovery: every character-scan region in this
		/// class is expressed as a window-size fraction, and re-deriving those fractions for a new
		/// aspect ratio (e.g. 16:10) needs a full-window capture of each screen to measure against. The
		/// resolution is baked into the filename so captures from different resolutions/aspect ratios
		/// sit side by side instead of overwriting each other. <paramref name="relativeName"/> may
		/// contain '/' to nest into a subfolder, same as <see cref="LogCharacterScreenshot"/>.
		/// </summary>
		private void LogCharacterWindow(string characterName, string relativeName)
		{
			if (!scanSettings.LogScreenshots) return;

			string path = $"./logging/characters/{characterName}/{relativeName}_full_{Navigation.GetWidth()}x{Navigation.GetHeight()}.png";
			Directory.CreateDirectory(Path.GetDirectoryName(path));
			using (var screenshot = Navigation.CaptureWindow())
				screenshot.Save(path);
		}

		/// <summary>
		/// Applies the constellation-3/5 talent-level discount (Genshin auto-grants a talent level
		/// via certain constellations, which the raw scanned talent level doesn't reflect). Used by
		/// the controller-driven batched path (<see cref="ScanCharacters"/>), since it
		/// only needs the assembled name/element/constellation/talents, not how they were scanned.
		/// </summary>
		private void ApplyConstellationTalentScaling(Character character)
		{
			// Pyro Traveler's own constellation scan can't be trusted: the secondary constellations
			// that grant +3 to a talent are visually embedded in the same 6 nodes as the base
			// unlocks, so ScanConstellations can misreport a lower-constellation Pyro Traveler as
			// C6. This replaces, rather than supplements, the generic scanned-Constellation-based
			// discount below for this character.
			if (character.NameGOOD.Contains("Traveler") && character.Element?.ToLower() == "pyro")
			{
				int constellation = 0;

				if (character.Talents.TryGetValue("skill", out int skillLevel) && skillLevel >= 11)
				{
					constellation = 3;
					character.Talents["skill"] -= 3;
					Logger.Info("{0}: scanned Skill level {1} implies at least C3 -- adjusted to {2}.",
						character.NameGOOD, skillLevel, character.Talents["skill"]);
				}

				if (character.Talents.TryGetValue("burst", out int burstLevel) && burstLevel >= 11)
				{
					constellation = 5;
					character.Talents["burst"] -= 3;
					Logger.Info("{0}: scanned Burst level {1} implies at least C5 -- adjusted to {2}.",
						character.NameGOOD, burstLevel, character.Talents["burst"]);
				}

				Logger.Info("{0} (Pyro): constellation corrected from scanned {1} to inferred {2}.",
					character.NameGOOD, character.Constellation, constellation);
				character.Constellation = constellation;
				return;
			}

			if (character.Constellation < 3) return;

			string lookupKey = character.NameGOOD.Contains("Traveler") ? "traveler" : character.NameGOOD.ToLower();

			if (GenshinProcesor.Characters.TryGetValue(lookupKey, out var characterData))
			{
				if (characterData["ConstellationOrder"] == null)
				{
					// Every character in the database should have this field -- its absence
					// means the character data failed to fully download/parse, not that this
					// character legitimately lacks constellation-order data.
					progressReporter.AddError($"{character.NameGOOD}: missing ConstellationOrder data. Talent levels were not adjusted for constellation bonuses.");
					return;
				}

				// For the Traveler the order is keyed by element (a JObject); every other
				// character stores a flat [const3Talent, const5Talent] JArray. Resolve to that
				// two-element array up front and validate it. A Traveler whose per-element entry
				// is missing or malformed (an incomplete auto-build, or a legacy nested
				// characters.json) would otherwise index into null here and throw a
				// NullReferenceException that aborts the entire character scan.
				JToken constellationOrder;
				if (character.NameGOOD.Contains("Traveler"))
				{
					constellationOrder = characterData["ConstellationOrder"] is JObject elementOrders && character.Element != null
						? elementOrders[character.Element.ToLower()]
						: null;
				}
				else
				{
					constellationOrder = characterData["ConstellationOrder"];
				}

				if (!(constellationOrder is JArray order) || order.Count < 2)
				{
					progressReporter.AddError($"{character.NameGOOD}: missing or malformed ConstellationOrder data. Talent levels were not adjusted for constellation bonuses.");
					return;
				}

				string talentLeveledAtConst3 = (string)order[0];
				string talentLeveledAtConst5 = (string)order[1];

				if (character.Constellation >= 3)
				{
					Logger.Info("{0} constellation 3+, adjusting scanned {1} level", character.NameGOOD, talentLeveledAtConst3);
					character.Talents[talentLeveledAtConst3] -= 3;
				}

				if (character.Constellation >= 5)
				{
					Logger.Info("{0} constellation 5+, adjusting scanned {1} level", character.NameGOOD, talentLeveledAtConst5);
					character.Talents[talentLeveledAtConst5] -= 3;
				}
			}
		}

		public static string ScanMainCharacterName(IOcrService ocrService, IImagePreprocessor imagePreprocessor, IScanProgressReporter progressReporter)
		{
			var xReference = 1280.0;
			var yReference = 720.0;
			if (Navigation.GetAspectRatio() == new Size(8, 5))
			{
				yReference = 800.0;
			}

			RECT region = new RECT(
				Left:   (int)(185 / xReference * Navigation.GetWidth()),
				Top:    (int)(26  / yReference * Navigation.GetHeight()),
				Right:  (int)(460 / xReference * Navigation.GetWidth()),
				Bottom: (int)(60  / yReference * Navigation.GetHeight()));

			Bitmap nameBitmap = Navigation.CaptureRegion(region);

			//Image Operations
			GenshinProcesor.SetGamma(0.2, 0.2, 0.2, ref nameBitmap);
			imagePreprocessor.SetInvert(ref nameBitmap);
			Bitmap n = imagePreprocessor.ConvertToGrayscale(nameBitmap);

			progressReporter.SetNavigation_Image(nameBitmap);

			string text = ocrService.AnalyzeText(n).Trim();
			if (text != "")
			{
				// Only keep a-Z and 0-9
				text = Regex.Replace(text, @"[\W_]", string.Empty).ToLower();

				// Only keep text up until first space
				text = Regex.Replace(text, @"\s+\w*", string.Empty);

			}
			n.Dispose();
			nameBitmap.Dispose();
			return text;
		}

		/// <summary>
		/// Reads the always-visible name/element region on the Attributes sub-tab. Returns the raw
		/// OCR text from the final attempt (name and element are read from one combined OCR string,
		/// so callers can surface it in a failure message to show what was actually read).
		/// </summary>
		private string ScanNameAndElement(ref string name, ref string element, Func<string, string, bool> shouldDisplay)
		{
			const int maxAttempts = 20;
			int attempts = 0;
			Rectangle region = NameElementRegion();
			string rawText = "";

			do
			{
				using (Bitmap bm = Navigation.CaptureRegion(region))
				{
					Bitmap n;
					if (attempts < 14)
					{
						n = GenshinProcesor.IsolateColors(bm, attempts % 4 < 2 ? 40 : 80, NameTextColor);
						if (attempts % 4 > 0)
						{
							Bitmap small = n;
							n = GenshinProcesor.ScaleImage(small, attempts % 4 == 3 ? 3 : 2);
							small.Dispose();
						}
					}
					else
					{
						n = imagePreprocessor.ConvertToGrayscale(bm);
						imagePreprocessor.SetThreshold(110, ref n);
						imagePreprocessor.SetInvert(ref n);
						n = GenshinProcesor.ResizeImage(n, n.Width * 2, n.Height * 2);
					}

					string line = ocrService.AnalyzeText(n, Tesseract.PageSegMode.SingleLine).ToLower().Trim();

					// Characters with wrapped names will not have a slash
					string nameAndElement = line.Contains("/")
						? line
						: ocrService.AnalyzeText(n, Tesseract.PageSegMode.Auto).ToLower().Trim();
					rawText = nameAndElement;

					if (nameAndElement.Contains("/"))
					{
						var split = nameAndElement.Split('/');

						// Search for element and character name in block

						string namePart1 = "";
						if (!split[0].Contains(" "))
						{
							element = GenshinProcesor.FindElementByName(split[0].Trim());
						}
						else
						{
							var firstLineWords = split[0].Split(new[] { ' ' }, 2);
							element = GenshinProcesor.FindElementByName(firstLineWords[0].Trim());
							if (firstLineWords.Length > 1) namePart1 = firstLineWords[1];
						}

						// Find character based on the leftover first-line text (if any) plus the
						// string after /. Long name characters might search by their last name only
						// but it'll still work in the non-wrapped case (namePart1 stays empty).
						string nameText = Regex.Replace(namePart1 + split[1], @"[\W]", string.Empty);
						name = GenshinProcesor.FindClosestCharacterName(nameText);
						if (string.IsNullOrWhiteSpace(name)) name = GenshinProcesor.FindContainedCharacterName(nameText, element);

						if (!GenshinProcesor.CharacterMatchesElement(name, element)) { name = ""; element = ""; }
                    }
					n.Dispose();

					if (!string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(element))
					{
						Logger.Debug("Scanned character name as {0} with element {1}", name, element);
						if (shouldDisplay(name, element)) progressReporter.SetCharacter_NameAndElement(bm, name, element);
						return rawText;
					}
					else
                    {
                        // A single full-window screenshot is saved once by the Phase 1 caller if the
                        // character stays unrecognized after all retries (unrecognized_N.png).
                        Logger.Debug("Could not parse character name/element (attempt {0}/{1}). Retrying...", attempts+1, maxAttempts);
                    }
				}
				attempts++;
				Navigation.SystemWait(200f);
			} while ( attempts < maxAttempts );
			name = null;
			element = null;
			return rawText;
		}

		/// <summary>
		/// Expressed as position + size: the crop's x/width/height are shared across aspect ratios,
		/// so only the y position branches -- the window is letterboxed vertically, but the
		/// horizontal axis and the box's dimensions don't change.
		/// </summary>
		private int ScanLevel(ref bool ascended)
		{
            int attempt = 0;
			(int level, int maxLevel)? previous = null;

			// Shared x/width/height; only the y position shifts by aspect ratio (see doc comment).
			Rectangle region = new Rectangle(
				x:      (int)( 0.7626 * Navigation.GetWidth() ),
				y:      (int)( (Navigation.IsNormal ? 0.1895 : 0.1695) * Navigation.GetHeight() ),   // 16:9 : 16:10
				width:  (int)( 0.1209 * Navigation.GetWidth() ),
				height: (int)( 0.0352 * Navigation.GetHeight() ));

			do
			{
				Bitmap bm = Navigation.CaptureRegion(region);

				bm = GenshinProcesor.ResizeImage(bm, bm.Width * 2, bm.Height * 2);
				Bitmap n = imagePreprocessor.ConvertToGrayscale(bm);
				imagePreprocessor.SetInvert(ref n);
				imagePreprocessor.SetContrast(30.0, ref n);

				string text = ocrService.AnalyzeText(n).Trim();
				Logger.Debug("Scanned character level as {0}", text);

				bool parsed = TryParseLevel(text, out int level, out int maxLevel);
				if (parsed && (level == maxLevel || previous == (level, maxLevel)))
				{
					maxLevel = (int)Math.Round(maxLevel / 10.0, MidpointRounding.AwayFromZero) * 10;
					ascended = 20 <= level && level < maxLevel;
					progressReporter.SetCharacter_Level(bm, level, maxLevel);
					n.Dispose();
					bm.Dispose();
					Logger.Debug("Parsed character level as {0}", level);
					return level;
				}
				if (parsed)
				{
					Logger.Debug("Checking character level {0} / {1} again", level, maxLevel);
					previous = (level, maxLevel);
				}
				else
				{
					Logger.Debug("Failed to parse character level and ascension from {0} (text), retrying", text);
					previous = null;
				}

				attempt++;

                n.Dispose();
                bm.Dispose();
                Navigation.SystemWait(Navigation.Speed.Fast);
			} while (attempt < 20);

			return -1;
		}

		private static readonly int[] LevelCaps = { 20, 40, 50, 60, 70, 80, 90, 95, 100 };

		internal static bool TryParseLevel(string text, out int level, out int maxLevel)
		{
			level = maxLevel = 0;
			var match = Regex.Match(text, @"(?<!\w)(\d{1,3})\W*/\W*(\d{1,3})(?!\w)");
			if (!match.Success) return false;

			level = int.Parse(match.Groups[1].Value);
			maxLevel = int.Parse(match.Groups[2].Value);

			int cap = Array.IndexOf(LevelCaps, maxLevel);
			if (cap < 0) return false;
			int minLevel = cap == 0 ? 1 : Math.Min(90, LevelCaps[cap - 1]);
			return minLevel <= level && level <= maxLevel;
		}

		/// <summary>
		/// Controller-mode constellation scan. Unlock state is read via OCR for the literal word
		/// "Activated" rather than the mouse path's white-background color sample. Exits via cancel
		/// (A) once done or once a locked constellation is found.
		/// </summary>
		private int ScanConstellations(GameController controller, Character character)
		{
			Rectangle activatedRegion = new RECT(
				Left:   (int)( 0.1574 * Navigation.GetWidth() ),
				Top:    (int)( 0.8323 * Navigation.GetHeight() ),
				Right:  (int)( 0.2241 * Navigation.GetWidth() ),
				Bottom: (int)( 0.8777 * Navigation.GetHeight() ));

			int constellation;

			controller.TapButton(Xbox360Button.B, InventoryScraper.ScaledControllerDelay(ScanTiming.Current.ConstellationHold));
			game.PreciseTimer.Wait(InventoryScraper.ScaledControllerDelay(ScanTiming.Current.ConstellationOpen));

			Bitmap constellationShot = null;
			for (constellation = 0; constellation < 6; constellation++)
			{
				if (constellation > 0)
				{
					controller.MoveStep(GameController.MenuDirection.Down,
						holdMs: InventoryScraper.ScaledControllerDelay(100), settleMs: InventoryScraper.ScaledControllerDelay(ScanTiming.Current.ConstellationStep));
				}

				LogCharacterScreenshot(character.NameGOOD, $"constellations/constellation_{constellation + 1}", activatedRegion);
				LogCharacterWindow(character.NameGOOD, $"constellations/constellation_{constellation + 1}");

				bool activated = ReadConstellationActivated(activatedRegion);

				// Capture the constellation region to show in the UI: keep the last ACTIVATED node,
				// falling back to the first node examined so a C0 character still shows something.
				if (activated || constellationShot == null)
				{
					constellationShot?.Dispose();
					constellationShot = Navigation.CaptureRegion(activatedRegion);
				}

				if (!activated) break;
			}

			controller.TapButton(Xbox360Button.A, InventoryScraper.ScaledControllerDelay(ScanTiming.Current.ConstellationHold));
			game.PreciseTimer.Wait(InventoryScraper.ScaledControllerDelay(ScanTiming.Current.ConstellationClose));

			progressReporter.SetCharacter_Constellation(constellationShot, constellation);
			constellationShot?.Dispose();
			return constellation;
		}

		private ConstellationPage constellationPage;
		private byte[] previousConstellationIcons;
		private int unclearConstellationPages;

		private int? ReadConstellationPage(Character character)
		{
			const int maxReads = 40;
			const int maxUnclearPages = 3;
			if (unclearConstellationPages >= maxUnclearPages) return null;

			constellationPage ??= new ConstellationPage(Navigation.GetHeight() / (double)Navigation.GetWidth());

			for (int read = 1; read <= maxReads; read++)
			{
				using (Bitmap strip = Navigation.CaptureRegion(
					x: (int)(ConstellationPage.Left * Navigation.GetWidth()),
					y: (int)(constellationPage.Top * Navigation.GetHeight()),
					width: (int)(ConstellationPage.Width * Navigation.GetWidth()),
					height: (int)(constellationPage.Height * Navigation.GetHeight())))
				{
					int? activated = constellationPage.CountActivated(strip);
					byte[] icons = constellationPage.SampleIcons(strip);
					if (activated.HasValue && !ConstellationPage.IsSamePage(previousConstellationIcons, icons))
					{
						if (read > 1) Logger.Debug("Constellation page of {0} was ready after {1} reads (icons shifted by {2})", character.NameGOOD, read, constellationPage.Shift);
						previousConstellationIcons = icons;
						unclearConstellationPages = 0;
						progressReporter.SetCharacter_Constellation(strip, activated.Value);
						return activated;
					}
				}
				game.PreciseTimer.Wait(10);
			}

			unclearConstellationPages++;
			Logger.Warn("Could not read {0}'s constellation from the page; checking each one instead.", character.NameGOOD);
			return null;
		}

		private bool ReadConstellationActivated(Rectangle activatedRegion)
		{
			int attempts = ScanTiming.Current.ConstellationReads;
			for (int readAttempt = 1; readAttempt <= attempts; readAttempt++)
			{
				if (readAttempt > 1) Navigation.SystemWait(200f);

				Bitmap bm = Navigation.CaptureRegion(activatedRegion);
				Bitmap n;
				if (readAttempt < attempts)
				{
					n = GenshinProcesor.IsolateColors(bm, 120, ActivatedTextColor);
				}
				else
				{
					GenshinProcesor.SetGamma(0.2, 0.2, 0.2, ref bm);
					imagePreprocessor.SetInvert(ref bm);
					n = imagePreprocessor.ConvertToGrayscale(bm);
				}

				string text = ocrService.AnalyzeText(n, Tesseract.PageSegMode.SingleBlock).Trim().ToLower();

				n.Dispose();
				bm.Dispose();

				if (text.Contains("tivated")) return true;

				Logger.Debug("Constellation not read as activated (attempt {0}/{1}): \"{2}\"", readAttempt, attempts, text);
			}
			return false;
		}

		private static readonly Color NameTextColor = Color.FromArgb(211, 188, 142);
		private static readonly Color ActivatedTextColor = Color.FromArgb(255, 204, 50);
		private static readonly Color TalentLevelColor = Color.FromArgb(236, 229, 216);
		private static readonly Color BoostedTalentLevelColor = Color.FromArgb(56, 252, 252);

		/// <summary>
		/// Greedy variant of <see cref="ScanConstellations"/>: instead of walking C1 to C6 forward
		/// and stopping at the first lock, jumps straight to C6 and reads backward. Since unlocks
		/// are always sequential (C6 unlocked implies C1-C5 are too), if C6 reads Activated the
		/// whole scan is done in a single read instead of up to six.
		/// </summary>
		private int ScanConstellationsGreedy(GameController controller, Character character)
		{
			Rectangle activatedRegion = new RECT(
				Left:   (int)( 0.1574 * Navigation.GetWidth() ),
				Top:    (int)( 0.8323 * Navigation.GetHeight() ),
				Right:  (int)( 0.2241 * Navigation.GetWidth() ),
				Bottom: (int)( 0.8777 * Navigation.GetHeight() ));

			controller.TapButton(Xbox360Button.B, InventoryScraper.ScaledControllerDelay(ScanTiming.Current.ConstellationHold));
			game.PreciseTimer.Wait(InventoryScraper.ScaledControllerDelay(ScanTiming.Current.ConstellationOpen));

			controller.MoveStep(GameController.MenuDirection.Up,
				holdMs: InventoryScraper.ScaledControllerDelay(100), settleMs: InventoryScraper.ScaledControllerDelay(ScanTiming.Current.ConstellationStep));

			Bitmap constellationShot = null;
			int constellation = 0;
			for (int node = 5; node >= 0; node--)
			{
				LogCharacterScreenshot(character.NameGOOD, $"constellations/constellation_greedy_{node + 1}", activatedRegion);

				bool activated = ReadConstellationActivated(activatedRegion);

				// Capture the constellation region for the UI: the activated node found, or the first
				// node examined as a fallback if none are activated (C0).
				if (activated || constellationShot == null)
				{
					constellationShot?.Dispose();
					constellationShot = Navigation.CaptureRegion(activatedRegion);
				}

				if (activated)
				{
					constellation = node + 1;
					break;
				}

				if (node > 0)
				{
					controller.MoveStep(GameController.MenuDirection.Up,
						holdMs: InventoryScraper.ScaledControllerDelay(100), settleMs: InventoryScraper.ScaledControllerDelay(ScanTiming.Current.ConstellationStep));
				}
			}

			controller.TapButton(Xbox360Button.A, InventoryScraper.ScaledControllerDelay(ScanTiming.Current.ConstellationHold));
			game.PreciseTimer.Wait(InventoryScraper.ScaledControllerDelay(ScanTiming.Current.ConstellationClose));

			progressReporter.SetCharacter_Constellation(constellationShot, constellation);
			constellationShot?.Dispose();
			return constellation;
		}

		/// <summary>
		/// Whether <paramref name="character"/>'s database entry has Rarity == 4. Missing Rarity is
		/// treated as "unknown" (false) rather than assumed, so callers fall back to the safe
		/// non-greedy scan instead of guessing.
		/// </summary>
		private bool IsFourStarCharacter(Character character)
		{
			string lookupKey = character.NameGOOD.Contains("Traveler") ? "traveler" : character.NameGOOD.ToLower();
			return GenshinProcesor.Characters.TryGetValue(lookupKey, out var data)
				&& data["Rarity"] != null
				&& data["Rarity"].ToObject<int>() == 4;
		}

		/// <summary>
		/// Controller-mode talent scan. Parses every "Lv. XX" match out of the single captured
		/// region, in on-screen top-to-bottom order, and assigns the first three as
		/// auto/skill/burst. Retries until all 3 rows are found, and until two reads in a row agree
		/// when <see cref="NeedsTalentRecheck"/> says the first one could be wrong.
		/// </summary>
		private Dictionary<string, int> ScanTalents(Character character)
		{
			var talents = new Dictionary<string, int>
			{
				{ "auto" , -1 },
				{ "skill", -1 },
				{ "burst", -1 }
			};

			Rectangle region = new RECT(
				Left:   (int)( 0.8290 * Navigation.GetWidth() ),
				Top:    (int)( 0.1248 * Navigation.GetHeight() ),
				Right:  (int)( 0.8743 * Navigation.GetWidth() ),
				// Mona and Ayaka have a sprint talent without a level, so their burst is one row lower.
				Bottom: (int)( 0.4250 * Navigation.GetHeight() ));

			const int requiredRows = 3;
			int attempt = 0;
			List<int> previousLevels = null;

			while (attempt < 20)
			{
				Bitmap bm = Navigation.CaptureRegion(region);
				List<int> levels = ReadTalentLevels(bm, talentReadMethod);
				for (int step = 1; attempt >= 2 && levels.Count < requiredRows && step < TalentReadMethods; step++)
				{
					int method = (talentReadMethod + step) % TalentReadMethods;
					List<int> retry = ReadTalentLevels(bm, method);
					if (retry.Count < requiredRows) continue;
					levels = retry;
					talentReadMethod = method;
				}
				bool complete = levels.Count == requiredRows;

				bool confirmed = previousLevels != null
					? complete && levels.SequenceEqual(previousLevels)
					: complete && !NeedsTalentRecheck(ScanTiming.Current, levels, lastTalentLevels, firstRead: attempt == 0);

				if (confirmed)
				{
					talents["auto"] = levels[0];
					talents["skill"] = levels[1];
					talents["burst"] = levels[2];
					lastTalentLevels = levels;

					progressReporter.SetCharacter_Talent(bm, talents["auto"].ToString(), 0);
					progressReporter.SetCharacter_Talent(bm, talents["skill"].ToString(), 1);
					progressReporter.SetCharacter_Talent(bm, talents["burst"].ToString(), 2);
					LogCharacterScreenshot(character.NameGOOD, "talents", region);
					LogCharacterWindow(character.NameGOOD, "talents");

					bm.Dispose();
					break;
				}

				if (!complete)
					Logger.Debug("Controller talent scan: found {0}/{1} \"Lv. XX\" rows, retrying", levels.Count, requiredRows);
				else if (previousLevels != null)
					Logger.Debug("Controller talent scan: read {0} after {1}, retrying", string.Join("/", levels), string.Join("/", previousLevels));
				previousLevels = complete ? levels : null;
				bm.Dispose();
				attempt++;
				Navigation.SystemWait((float)ScanTiming.Current.TalentRecheck);
			}

			// The loop only sets all three talents together (on a successful read) then breaks; if
			// it exhausted every attempt without that, they're still -1.
			if (talents["auto"] < 1 || talents["skill"] < 1 || talents["burst"] < 1)
			{
				lastTalentLevels = null;
				progressReporter.AddError($"Could not determine {character.NameGOOD}'s talents.");
				LogCharacterScreenshot(character.NameGOOD, "talents_unconfirmed", region, force: true);
			}

			return talents;
		}

		private List<int> lastTalentLevels;

		/// <summary>
		/// The same levels as the last character may mean the page hasn't changed yet, and an
		/// incomplete earlier read means the numbers were still fading in.
		/// </summary>
		internal static bool NeedsTalentRecheck(ScanTiming timing, List<int> levels, List<int> lastCharacterLevels, bool firstRead) =>
			timing.AlwaysRecheckTalents
			|| !firstRead
			|| lastCharacterLevels == null
			|| levels.SequenceEqual(lastCharacterLevels);

		internal const int TalentReadMethods = 5;
		private int talentReadMethod;

		internal List<int> ReadTalentLevels(Bitmap source, int method)
		{
			using (Bitmap prepared = PrepareTalentImage(source, method))
			{
				var levels = new List<int>();
				foreach (var line in ocrService.AnalyzeText(prepared, Tesseract.PageSegMode.SingleBlock).Trim().Split('\n'))
				{
					var match = Regex.Match(line, @"[Ll][Vv]\.?\s*(\d+)");
					if (match.Success && int.TryParse(match.Groups[1].Value, out int level) && level >= 1 && level <= 15)
						levels.Add(level);
				}
				return levels.Take(3).ToList();
			}
		}

		private Bitmap PrepareTalentImage(Bitmap source, int method)
		{
			switch (method)
			{
				case 0:
					return GenshinProcesor.IsolateColors(source, 40, TalentLevelColor, BoostedTalentLevelColor);
				case 1:
					using (Bitmap isolated = GenshinProcesor.IsolateColors(source, 80, TalentLevelColor, BoostedTalentLevelColor))
						return GenshinProcesor.ResizeImage(isolated, isolated.Width * 2, isolated.Height * 2);
				case 2:
					return GenshinProcesor.IsolateColors(source, 100, TalentLevelColor, BoostedTalentLevelColor);
				case 3:
					return GenshinProcesor.IsolateColors(source, 60, TalentLevelColor, BoostedTalentLevelColor);
				default:
					Bitmap gray;
					using (Bitmap resized = GenshinProcesor.ResizeImage(source, source.Width * 2, source.Height * 2))
						gray = imagePreprocessor.ConvertToGrayscale(resized);
					imagePreprocessor.SetContrast(60, ref gray);
					imagePreprocessor.SetInvert(ref gray);
					return gray;
			}
		}
	}
}