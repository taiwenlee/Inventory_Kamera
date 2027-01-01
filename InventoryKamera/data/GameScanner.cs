using InventoryKamera.game;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace InventoryKamera
{
    public class GameScanner
	{

		private static NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();

		[JsonProperty]
		public List<Character> Characters;

		[JsonProperty]
		public Inventory Inventory;

		private List<Artifact> equippedArtifacts;
		private List<Weapon> equippedWeapons;

		/// <summary>
		/// Hand-off from the weapon/artifact scan loops (producers) to the background OCR workers
		/// (consumers). Producers call <see cref="Channel{T}.Writer"/>.TryWrite; a normal end of work
		/// is signaled by completing the writer (see <see cref="AwaitProcessors"/>/GatherData), which
		/// lets ReadAllAsync drain every already-queued item before finishing. An abrupt stop (see
		/// <see cref="StopImageProcessorWorkers"/>) instead cancels <see cref="workerAbortCts"/>, which
		/// drops whatever is still queued.
		/// </summary>
		public static Channel<OCRImageCollection> workerChannel;
		private CancellationTokenSource workerAbortCts;
		private List<Task> imageProcessorTasks;

		private readonly IOcrService ocrService;
		private readonly IImagePreprocessor imagePreprocessor;
		private readonly IScanSettings scanSettings;
		private readonly IScanProgressReporter progressReporter;
		private readonly Action<string> selectProfile;

		private WeaponScraper weaponScraper;
		private ArtifactScraper artifactScraper;
		private CharacterScraper characterScraper;
		private MaterialScraper materialScraper;

		private readonly int NumWorkers;

		/// <summary>
		/// Checked between scan phases and within each scraper's per-item loop, since .NET no longer
		/// supports Thread.Abort for interrupting the scan thread outright.
		/// </summary>
		internal static volatile bool CancelRequested;

		public bool HasData
        {
			get { return Characters.Count > 0 || Inventory.Size > 0; }
        }

		/// <param name="progressReporter">
		/// Owned by the caller (<see cref="MainForm"/>), not constructed here: unlike
		/// <c>ocrService</c>/<c>imagePreprocessor</c>/<c>scanSettings</c>, a <see cref="ScanViewModel"/>
		/// needs to outlive any single <see cref="GameScanner"/> instance (MainForm recreates one
		/// per scan) so its subscribers don't have to re-subscribe every time.
		/// </param>
		/// <param name="selectProfile">Switches to the named profile before the scan reads any custom names.</param>
		internal GameScanner(IScanProgressReporter progressReporter, Action<string> selectProfile = null)
		{
			Characters = new List<Character>();
			Inventory = new Inventory();
			equippedArtifacts = new List<Artifact>();
			equippedWeapons = new List<Weapon>();
			imageProcessorTasks = new List<Task>();
			workerChannel = Channel.CreateUnbounded<OCRImageCollection>();
			workerAbortCts = new CancellationTokenSource();

			ocrService = new OcrService();
			imagePreprocessor = new ImageProcessor();
			scanSettings = new ScanSettings();
			this.progressReporter = progressReporter;
			this.selectProfile = selectProfile;

			weaponScraper = new WeaponScraper(ocrService, imagePreprocessor, scanSettings, progressReporter);
			artifactScraper = new ArtifactScraper(ocrService, imagePreprocessor, scanSettings, progressReporter);
			characterScraper = new CharacterScraper(ocrService, imagePreprocessor, scanSettings, progressReporter);
			materialScraper = new MaterialScraper(ocrService, imagePreprocessor, scanSettings, progressReporter);

			// Base worker count on available CPU (leaving headroom for the UI/navigation thread) so
			// small machines don't oversubscribe; the scanner-speed setting further caps it down for
			// the slower, lower-load profiles.
			int baseWorkers = Math.Max(1, Environment.ProcessorCount - 1);
			int userCap = scanSettings.ScanSpeed == 0 ? 6 : scanSettings.ScanSpeed <= 2 ? 3 : 2;
			NumWorkers = Math.Min(baseWorkers, userCap);

			Logger.Info("Kamera initialized");
		}

		public void ResetLogging()
		{
			try
			{
				Directory.Delete("./logging/weapons", true);
				Directory.Delete("./logging/artifacts", true);
				Directory.Delete("./logging/characters", true);
				Directory.Delete("./logging/materials", true);
			}
			catch { }

			Directory.CreateDirectory("./logging/weapons");
			Directory.CreateDirectory("./logging/artifacts");
			Directory.CreateDirectory("./logging/characters");
			Directory.CreateDirectory("./logging/materials");

			Logger.Info("Logging directory reset");
		}

		public void StopImageProcessorWorkers()
		{
			workerAbortCts.Cancel();
			AwaitProcessors();
			workerChannel = Channel.CreateUnbounded<OCRImageCollection>();
			workerAbortCts = new CancellationTokenSource();
		}

		private void SelectProfileFromGame()
		{
			NameProfiles profiles = NameProfiles.Load();
			if (selectProfile == null || profiles.Names.Count < 2) return;

			const int maxAttempts = 3;
			string name = "";
			for (int attempt = 0; attempt < maxAttempts && !CancelRequested; attempt++)
			{
				if (attempt > 0) Navigation.Wait(300);

				string read = CharacterScraper.ScanMainCharacterName(ocrService, imagePreprocessor, progressReporter);
				if (read != "") name = read;

				IReadOnlyList<string> matches = profiles.FindByTraveler(read);
				if (matches.Contains(profiles.CurrentName))
				{
					Logger.Info("Read \"{0}\" in the game; staying on profile {1}", read, profiles.CurrentName);
					return;
				}
				if (matches.Count == 1)
				{
					Logger.Info("Read \"{0}\" in the game; switching from profile {1} to {2}", read, profiles.CurrentName, matches[0]);
					selectProfile(matches[0]);
					return;
				}
				if (matches.Count > 1)
				{
					progressReporter.AddError($"More than one profile uses the Traveler name \"{read}\", so Kamera is using {profiles.CurrentName}.");
					return;
				}
			}

			if (CancelRequested) return;
			progressReporter.AddError(name == ""
				? $"Couldn't read your name in the game, so Kamera is using profile {profiles.CurrentName}."
				: $"No profile has the Traveler name \"{name}\", so Kamera is using {profiles.CurrentName}.");
		}

		public void GatherData()
		{
			CancelRequested = false;

			ResetLogging();
			Logger.Info("Scan timing: {0}", ScanTiming.Current);

			progressReporter.BeginScan(scanSettings);
			GenshinProcesor.ReloadData();

			// Initialize Image Processors
			for (int i = 0; i < NumWorkers; i++)
			{
				imageProcessorTasks.Add(Task.Run(() => ImageProcessorWorkerAsync(workerAbortCts.Token)));
			}
			Logger.Debug("Added {0} workers", NumWorkers);

			ocrService.Restart();


			SelectProfileFromGame();

			// Assign Traveler's custom name
			GenshinProcesor.AssignTravelerName(scanSettings.TravelerName, ocrService, imagePreprocessor, progressReporter);

            // Assign Wanderer's custom name
            GenshinProcesor.UpdateCharacterName("wanderer", scanSettings.WandererName);

			foreach (var (key, name) in new[] { ("manequin1", scanSettings.Manequin1Name), ("manequin2", scanSettings.Manequin2Name) })
			{
				if (GenshinProcesor.Characters.ContainsKey(key)) GenshinProcesor.UpdateCharacterName(key, name);
				else Logger.Warn("characters.json has no {0} entry; that manequin won't be recognized.", key);
			}

			string travelerName = (string)GenshinProcesor.Characters["traveler"]["CustomName"];
			string nameConflict = LookupService.FindNameConflict(travelerName, scanSettings.WandererName,
				scanSettings.Manequin1Name, scanSettings.Manequin2Name, GenshinProcesor.Characters.Keys);
			if (nameConflict != null && (scanSettings.ScanCharacters || scanSettings.ScanWeapons || scanSettings.ScanArtifacts))
			{
				throw new ScanStartException(nameConflict);
			}

			bool scanInventory = scanSettings.ScanWeapons || scanSettings.ScanArtifacts
				|| scanSettings.ScanCharDevItems || scanSettings.ScanMaterials;
			bool workerChannelCompleted = false;

			if ((scanInventory || scanSettings.ScanCharacters) && !CancelRequested)
			{
				using (var controller = new GameController())
				{
					if (!controller.IsAvailable)
					{
						progressReporter.AddError($"Controller scan unavailable: {controller.FailureReason}");
					}
					else
					{
						if (scanInventory && !CancelRequested)
						{
							try
							{
								weaponScraper.EnterInventory(controller);
							}
							catch (FormatException ex) { progressReporter.AddError(ex.Message); }
							catch (Exception ex)
							{
								progressReporter.AddError(ex.Message + "\n" + ex.StackTrace);
							}

							string currentTab = CancelRequested ? null : weaponScraper.DetectCurrentTab();
							if (currentTab == null && !CancelRequested)
							{
								Logger.Warn("The inventory didn't open; going back to the game to try once more.");
								controller.MashBack();
								Navigation.SystemWait(Navigation.Speed.UI);
								weaponScraper.EnterInventory(controller);
								currentTab = CancelRequested ? null : weaponScraper.DetectCurrentTab();
							}
							if (currentTab == null && !CancelRequested) throw ScanStartException.MenuNotOpened("inventory");

							if (scanSettings.ScanWeapons && !CancelRequested)
							{
								Logger.Info("Scanning weapons...");
								progressReporter.BeginStage(ScanStage.Weapons);
								try
								{
									currentTab = weaponScraper.ScanWeapons(controller, knownCurrentTab: currentTab);
								}
								catch (FormatException ex) { progressReporter.AddError(ex.Message); }
								catch (Exception ex)
								{
									progressReporter.AddError(ex.Message + "\n" + ex.StackTrace);
								}
								Logger.Info("Done scanning weapons");
							}

							if (scanSettings.ScanArtifacts && !CancelRequested)
							{
								Logger.Info("Scanning artifacts...");
								progressReporter.BeginStage(ScanStage.Artifacts);
								try
								{
									currentTab = artifactScraper.ScanArtifacts(controller, knownCurrentTab: currentTab);
								}
								catch (FormatException ex) { progressReporter.AddError(ex.Message); }
								catch (Exception ex)
								{
									progressReporter.AddError(ex.Message + "\n" + ex.StackTrace);
								}
								Logger.Info("Done scanning artifacts");
							}

							if (scanSettings.ScanCharDevItems && !CancelRequested)
							{
								Logger.Info("Scanning character development materials...");
								progressReporter.BeginStage(ScanStage.DevItems);
								try
								{
									materialScraper.SetInventoryPage(InventoryPage.CharacterDevelopmentItems);
									currentTab = materialScraper.ScanMaterials(controller, ref Inventory, knownCurrentTab: currentTab);
								}
								catch (FormatException ex) { progressReporter.AddError(ex.Message); }
								catch (Exception ex)
								{
									progressReporter.AddError(ex.Message + "\n" + ex.StackTrace);
								}
								Logger.Info("Done scanning character development materials");
							}

							if (scanSettings.ScanMaterials && !CancelRequested)
							{
								Logger.Info("Scanning materials...");
								progressReporter.BeginStage(ScanStage.Materials);
								try
								{
									materialScraper.SetInventoryPage(InventoryPage.Materials);
									currentTab = materialScraper.ScanMaterials(controller, ref Inventory, knownCurrentTab: currentTab);
								}
								catch (FormatException ex) { progressReporter.AddError(ex.Message); }
								catch (Exception ex)
								{
									progressReporter.AddError(ex.Message + "\n" + ex.StackTrace);
								}
								Logger.Info("Done scanning materials");
							}
						}

						// All inventory items (if any) are queued -- let the image-processor workers
						// drain and finish while the character phase runs below. Characters don't queue
						// to this channel, so it's safe to close it now.
						workerChannel.Writer.Complete();
						workerChannelCompleted = true;

						if (scanSettings.ScanCharacters && !CancelRequested)
						{
							Logger.Info("Scanning characters...");
							progressReporter.BeginStage(ScanStage.Characters);
							try
							{
								characterScraper.ScanCharacters(controller, ref Characters, fromInventory: scanInventory);
							}
							catch (ScanStartException ex) when (scanInventory) { progressReporter.AddError(ex.Message); }
							catch (ScanStartException) { throw; }
							catch (Exception ex)
							{
								progressReporter.AddError(ex.Message + "\n" + ex.StackTrace);
							}
							Logger.Info("Done scanning characters");
						}
					}
				}
			}

			// Guarantee the worker channel is closed on every path (controller unavailable, or no
			// controller-driven phase enabled at all) so AwaitProcessors below never hangs waiting for
			// a completion signal that otherwise wouldn't come.
			if (!workerChannelCompleted) workerChannel.Writer.Complete();

			progressReporter.BeginStage(ScanStage.Finishing);
			if (scanSettings.ScanWeapons || scanSettings.ScanArtifacts || scanSettings.ScanCharDevItems ||
				scanSettings.ScanMaterials || scanSettings.ScanCharacters)
			{
				Navigation.sim.Keyboard.KeyPress(Navigation.escapeKey);
				Navigation.SystemWait(Navigation.Speed.UI);
				Navigation.sim.Keyboard.KeyPress(Navigation.escapeKey);
				Navigation.SystemWait(Navigation.Speed.UI);
			}

			// Wait for Image Processors to finish
			AwaitProcessors();
			progressReporter.EndScan(completed: !CancelRequested);

			// Every weapon/artifact is now catalogued (from raw best-guess names). Show the batched
			// low-confidence name corrections the scan deferred, and let each patch its record --
			// after the workers have drained (so the callbacks' inventory mutations run single-threaded)
			// and before the assignment passes below (so a correction that rescues an equipped item is
			// assigned to its character).
			progressReporter.FlushDeferredCorrections();

			if (scanSettings.ScanArtifacts)
			{
				var repeats = Inventory.RemoveRepeatedArtifacts(artifactScraper.RepeatedCards);
				equippedArtifacts.RemoveAll(artifact => repeats.Any(repeat => ReferenceEquals(repeat, artifact)));
				foreach (var repeat in repeats) Logger.Info("Removed artifact #{0}, which was read twice.", repeat.Id);
			}

			if (scanSettings.ScanCharacters)
			{
				// Assign Artifacts to Characters
				if (scanSettings.ScanArtifacts)
					AssignArtifacts();
				if (scanSettings.ScanWeapons)
					AssignWeapons();
			}

			// Character Development Items and Materials are now scanned via controller above, in the
			// same GameController session as Weapons/Artifacts.
		}

		private void AwaitProcessors()
		{
			Task.WaitAll(imageProcessorTasks.ToArray());
			imageProcessorTasks.Clear();
		}

		public async Task ImageProcessorWorkerAsync(CancellationToken abortToken)
		{
			Logger.Debug("Worker task starting");
			try
			{
				await foreach (var imageCollection in workerChannel.Reader.ReadAllAsync(abortToken))
				{
					try
					{
						await ProcessImageCollectionAsync(imageCollection);
					}
					catch (Exception ex)
					{
						// A single bad item shouldn't take the whole worker down; log and keep going.
						Logger.Error(ex, "Image processor worker failed on a queued {0} item", imageCollection.Type);
					}
				}
			}
			catch (OperationCanceledException)
			{
				// Abrupt stop requested (StopImageProcessorWorkers); drop whatever's still queued.
				Logger.Debug("Worker task cancelled");
			}
			Logger.Debug("Worker task exit");
		}

		private async Task ProcessImageCollectionAsync(OCRImageCollection imageCollection)
		{
					switch (imageCollection.Type)
					{
						case "weapon":
							if (weaponScraper.IsEnhancementMaterial(imageCollection.Bitmaps.First()))
							{
								Logger.Debug("Enhancement material found for weapon #{0}", imageCollection.Id);
								weaponScraper.StopScanning = true;
								break;
							}

							progressReporter.SetGearPictureBox(imageCollection.Bitmaps.Last());

							// Scan as weapon
							var (weapon, pendingWeaponName) = await weaponScraper.CatalogueFromBitmapsAsync(imageCollection.Bitmaps, imageCollection.Id);
							progressReporter.SetGear(imageCollection.Bitmaps.Last(), weapon);

							string weaponPath = $"./logging/weapons/weapon{weapon.Id}/";

							if (scanSettings.LogScreenshots) Directory.CreateDirectory(weaponPath);

							if (weapon.IsValid())
							{
								Logger.Info("Weapon scan #{0}: scanned OK -- {1}", weapon.Id, weapon.ToString());
								progressReporter.IncrementWeaponCount();
								Inventory.Add(weapon);
								if (!string.IsNullOrWhiteSpace(weapon.EquippedCharacter))
									equippedWeapons.Add(weapon);
							}
							else
							{
								progressReporter.AddError($"Unable to validate information for weapon ID#{weapon.Id}");
								string error = "";
								if (!weapon.HasValidWeaponName()) error += "Invalid weapon name\n";
								if (!weapon.HasValidRarity()) error += "Invalid weapon rarity\n";
								if (!weapon.HasValidLevel()) error += "Invalid weapon level\n";
								if (!weapon.HasValidRefinementLevel()) error += "Invalid refinement level\n";
								if (!weapon.HasValidEquippedCharacter()) error += "Inavlid equipped character\n";
								progressReporter.AddError(error + weapon.ToString());
								Logger.Warn("Weapon scan #{0}: FAILED validation -- {1}scanned as: {2}",
									weapon.Id, error.Replace("\n", "; "), weapon.ToString());
								Directory.CreateDirectory(weaponPath);
								using (var writer = File.CreateText(weaponPath + "log.txt"))
								{
									writer.WriteLine($"Version: {AppInfo.Version}");
									writer.WriteLine($"Resolution: {Navigation.GetWidth()}x{Navigation.GetHeight()}");
									writer.WriteLine($"Error log:\n\t{error.Replace("\n", "\n\t")}");
								}
							}

                            if (!weapon.IsValid() || scanSettings.LogScreenshots)
                            {
                                Directory.CreateDirectory(weaponPath + "name");
                                imageCollection.Bitmaps[0].Save(weaponPath + "name/name.png");
                                Directory.CreateDirectory(weaponPath + "rarity");
                                imageCollection.Bitmaps[0].Save(weaponPath + "rarity/rarity.png");
                                Directory.CreateDirectory(weaponPath + "level");
                                imageCollection.Bitmaps[1].Save(weaponPath + "level/level.png");
                                Directory.CreateDirectory(weaponPath + "refinement");
                                imageCollection.Bitmaps[2].Save(weaponPath + "refinement/refinement.png");
                                Directory.CreateDirectory(weaponPath + "locked");
                                imageCollection.Bitmaps[3].Save(weaponPath + "locked/locked.png");
                                Directory.CreateDirectory(weaponPath + "equipped");
                                imageCollection.Bitmaps[4].Save(weaponPath + "equipped/equipped.png");

                                imageCollection.Bitmaps.Last().Save(weaponPath + "card.png");
								Task.Run(() => LogObject(weapon, weaponPath + "weapon.json"));
                            }

                            if (pendingWeaponName != null)
                            {
                                bool wasAdded = weapon.IsValid();
                                progressReporter.EnqueueCorrection(
                                    imageCollection.Bitmaps[0], pendingWeaponName.RecognizedText,
                                    pendingWeaponName.ConfidencePercent, pendingWeaponName.FieldLabel,
                                    corrected =>
                                    {
                                        string resolved = pendingWeaponName.Resolve(corrected);
                                        if (resolved == null) return;
                                        weapon.UpdateName(resolved);
                                        Logger.Info("Weapon scan #{0}: name corrected post-scan to \"{1}\".", weapon.Id, weapon.Name);
                                        if (!wasAdded && weapon.IsValid())
                                        {
                                            progressReporter.IncrementWeaponCount();
                                            Inventory.Add(weapon);
                                            if (!string.IsNullOrWhiteSpace(weapon.EquippedCharacter))
                                                equippedWeapons.Add(weapon);
                                        }
                                    });
                            }

                            // Dispose of everything
                            imageCollection.Bitmaps.ForEach(b => b.Dispose());
							break;

						case "artifact":
							if (artifactScraper.IsEnhancementMaterial(imageCollection.Bitmaps.Last()))
							{
								Logger.Debug("Enhancement material found for artifact #{0}", imageCollection.Id);
								artifactScraper.StopScanning = true;
								break;
							}

							progressReporter.SetGearPictureBox(imageCollection.Bitmaps.Last());
							// Scan as artifact
							var (artifact, pendingArtifactSet) = await artifactScraper.CatalogueFromBitmapsAsync(imageCollection.Bitmaps, imageCollection.Id);
							progressReporter.SetGear(imageCollection.Bitmaps.Last(), artifact);

							string artifactPath = $"./logging/artifacts/artifact{artifact.Id}/";

                            if (scanSettings.LogScreenshots) Directory.CreateDirectory(artifactPath);

							if (artifact.IsValid())
							{
								Logger.Info("Artifact scan #{0}: scanned OK -- {1}", artifact.Id, artifact.ToString());
								progressReporter.IncrementArtifactCount();
								Inventory.Add(artifact);
								if (!string.IsNullOrWhiteSpace(artifact.EquippedCharacter))
									equippedArtifacts.Add(artifact);
							}
							else
							{
								progressReporter.AddError($"Unable to validate information for artifact ID#{artifact.Id}");
								string error = "";
								if (!artifact.HasValidSlot()) error += "Invalid artifact gear slot\n";
								if (!artifact.HasValidSetName()) error += "Invalid artifact set name\n";
								if (!artifact.HasValidRarity()) error += "Invalid artifact rarity\n";
								if (!artifact.HasValidLevel()) error += "Invalid artifact level\n";
								if (!artifact.HasValidMainStat()) error += "Invalid artifact main stat\n";
								if (!artifact.HasValidSubStats()) error += "Invalid artifact sub stats\n";
								if (!artifact.HasValidEquippedCharacter()) error += "Invalid equipped character\n";
								progressReporter.AddError(error + artifact.ToString());
								Logger.Warn("Artifact scan #{0}: FAILED validation -- {1}scanned as: {2}",
									artifact.Id, error.Replace("\n", "; "), artifact.ToString());
								Directory.CreateDirectory(artifactPath);
								using (var writer = File.CreateText(artifactPath + "log.txt"))
								{
									writer.WriteLine($"Version: {AppInfo.Version}");
									writer.WriteLine($"Resolution: {Navigation.GetWidth()}x{Navigation.GetHeight()}");
									writer.WriteLine($"Error Log:\n\t{error.Replace("\n", "\n\t")}");
								}
							}

                            if (!artifact.IsValid() || scanSettings.LogScreenshots)
                            {
                                Directory.CreateDirectory(artifactPath + "name");
                                imageCollection.Bitmaps[0].Save(artifactPath + "name/name.png");
                                Directory.CreateDirectory(artifactPath + "slot");
								imageCollection.Bitmaps[1].Save(artifactPath + "slot/slot.png");
                                Directory.CreateDirectory(artifactPath + "mainstat");
                                imageCollection.Bitmaps[2].Save(artifactPath + "mainstat/mainstat.png");
								Directory.CreateDirectory(artifactPath + "level");
								imageCollection.Bitmaps[3].Save(artifactPath + "level/level.png");
								Directory.CreateDirectory(artifactPath + "substats");
								imageCollection.Bitmaps[4].Save(artifactPath + "substats/substats.png");
								Directory.CreateDirectory(artifactPath + "equipped");
								imageCollection.Bitmaps[5].Save(artifactPath + "equipped/equipped.png");
								Directory.CreateDirectory(artifactPath + "locked");
								imageCollection.Bitmaps[6].Save(artifactPath + "locked/locked.png");
                                Directory.CreateDirectory(artifactPath + "sanctify");
                                imageCollection.Bitmaps[7].Save(artifactPath + "sanctify/sanctify.png");


                                imageCollection.Bitmaps.Last().Save(artifactPath + "card.png");

								Task.Run(()=>LogObject(artifact, artifactPath + "artifact.json"));
							}

							// A low-confidence artifact set name is queued for correction after the
							// whole scan finishes (see FlushDeferredCorrections) rather than
							// corrected inline.
							if (pendingArtifactSet != null)
							{
								bool wasAdded = artifact.IsValid();
								progressReporter.EnqueueCorrection(
									imageCollection.Bitmaps[0], pendingArtifactSet.RecognizedText,
									pendingArtifactSet.ConfidencePercent, pendingArtifactSet.FieldLabel,
									corrected =>
									{
										string resolved = pendingArtifactSet.Resolve(corrected);
										if (resolved == null) return;
										artifact.UpdateSetName(resolved);
										Logger.Info("Artifact scan #{0}: set name corrected post-scan to \"{1}\".", artifact.Id, artifact.SetName);
										if (!wasAdded && artifact.IsValid())
										{
											progressReporter.IncrementArtifactCount();
											Inventory.Add(artifact);
											if (!string.IsNullOrWhiteSpace(artifact.EquippedCharacter))
												equippedArtifacts.Add(artifact);
										}
									});
							}

							// Dispose of everything
							imageCollection.Bitmaps.ForEach(b => b.Dispose());
							break;

						default:
							MainForm.UnexpectedError("Unknown Image type for Image Processor");
							break;
					}
		}

        private static void LogObject(object obj, string path)
        {
            using (var file = new StreamWriter(path))
            {
                var serializer = new JsonSerializer
                {
                    Formatting = Formatting.Indented
                };
                serializer.Serialize(file, obj);
            }
        }

        public void AssignArtifacts()
		{
			foreach (Artifact artifact in equippedArtifacts)
			{
				foreach (Character character in Characters)
				{
					if (artifact.EquippedCharacter == character.LocationKey)
					{
						character.AssignArtifact(artifact); // Do we even need to do this?
						Logger.Debug("Assigned {0} to {1}", artifact.GearSlot, character.NameGOOD);
						break;
					}
				}
			}
		}

		public void AssignWeapons()
		{
			foreach (Character character in Characters)
			{
				foreach (Weapon weapon in equippedWeapons)
				{
					if (weapon.EquippedCharacter == character.LocationKey)
					{
						character.AssignWeapon(weapon);
						Logger.Debug("Assigned {0} to {1}", weapon.Name, character.NameGOOD);
						break;
					}
				}
				if (character.Weapon is null)
				{
					Inventory.Add(new Weapon(character.WeaponType, character.LocationKey));
					Logger.Info("Default weapon assigned to {0}", character.NameGOOD);
				}
			}
		}
	}
}