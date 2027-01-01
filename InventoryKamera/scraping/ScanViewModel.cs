using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Threading;

namespace InventoryKamera
{
    internal enum CharacterImage { Name, Level, Details }

    /// <summary>
    /// <see cref="MainForm"/> owns one long-lived instance, subscribes to <see
    /// cref="CountersChanged"/>/ <see cref="ProgramStatusChanged"/>/<see cref="ErrorAdded"/>/<see
    /// cref="ErrorsReset"/>/ <see cref="GearChanged"/>/<see cref="MaterialChanged"/>/<see
    /// cref="MoraChanged"/>/ <see cref="NavigationImageChanged"/>/the character display events once at startup, and renders those
    /// controls itself -- instead of a shared static facade owning them.
    /// </summary>
    internal sealed class ScanViewModel : IScanProgressReporter
    {
        private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();

        private int weaponCount;
        private int? weaponMax;
        private int artifactCount;
        private int? artifactMax;
        private int characterCount;
        private int? characterMax;
        private int materialCount;
        private readonly Stopwatch scanStopwatch = new Stopwatch();
        private ScanEstimate estimate;

        private string programStatus = "";
        private bool programStatusOk = true;

        private readonly object imageLock = new object();
        private Bitmap gearImage;
        private string gearText = "";

        private Bitmap materialNameplateImage;
        private Bitmap materialQuantityImage;
        private string materialText = "";

        private Bitmap moraImage;
        private string moraText = "";

        private Bitmap navigationImage;

        private readonly Bitmap[] characterImages = new Bitmap[Enum.GetValues(typeof(CharacterImage)).Length];

        /// <summary>
        /// Raised after any counter-related state changes. Scan logic calls this from background
        /// worker threads; subscribers are responsible for marshaling onto the UI thread themselves.
        /// </summary>
        public event Action CountersChanged;

        public int WeaponCount => weaponCount;

        /// <summary>Null until <see cref="SetWeapon_Max"/> runs -- matches the original "?" placeholder.</summary>
        public int? WeaponMax => weaponMax;
        public int ArtifactCount => artifactCount;

        /// <summary>Null until <see cref="SetArtifact_Max"/> runs -- matches the original "?" placeholder.</summary>
        public int? ArtifactMax => artifactMax;
        public int CharacterCount => characterCount;

        /// <summary>
        /// Null until <see cref="SetCharacter_Max"/> runs -- unlike weapon/artifact max, this is only
        /// known when the user has set a specific "characters to scan" count (not "All"), since
        /// scanning "all" characters has no fixed total known in advance.
        /// </summary>
        public int? CharacterMax => characterMax;

        /// <summary>
        /// Count of distinct materials scanned so far. No corresponding "max" -- material scanning
        /// scrolls until it sees a repeat, so the total isn't known in advance.
        /// </summary>
        public int MaterialCount => materialCount;

        public TimeSpan? EstimatedTimeRemaining => estimate?.Remaining;

        public void BeginScan(IScanSettings settings)
        {
            scanStopwatch.Restart();
            estimate = new ScanEstimate(settings, Properties.Settings.Default.ScanTimes, () => scanStopwatch.Elapsed.TotalSeconds);
            estimate.Begin(ScanStage.Opening);
        }

        public void BeginStage(ScanStage stage) => estimate?.Begin(stage);

        public void ItemScanned() => estimate?.ItemScanned();

        public void EndScan(bool completed)
        {
            ScanEstimate ended = Interlocked.Exchange(ref estimate, null);
            if (ended == null || !completed) return;
            ended.End();
            Properties.Settings.Default.ScanTimes = ended.History;
            Properties.Settings.Default.Save();
            Logger.Info("Scan took {0:0} s.", scanStopwatch.Elapsed.TotalSeconds);
        }

        /// <summary>Raised after <see cref="SetProgramStatus"/> runs.</summary>
        public event Action ProgramStatusChanged;

        /// <summary>
        /// Raised after <see cref="AddError"/> runs, with the newly-added error. Incremental (not a
        /// full re-render) since errors only ever accumulate until <see cref="ResetErrors"/>.
        /// </summary>
        public event Action<string> ErrorAdded;

        /// <summary>Raised after <see cref="ResetErrors"/> runs.</summary>
        public event Action ErrorsReset;

        public string ProgramStatus => programStatus;
        public bool ProgramStatusOk => programStatusOk;

        /// <summary>Raised after the gear (weapon/artifact) image or text changes.</summary>
        public event Action GearChanged;

        /// <summary>
        /// Owned by this instance -- cloned from whatever <see cref="Bitmap"/> scan logic passes in
        /// (matching the original <c>UpdatePictureBox</c>'s defensive clone, so scan logic can dispose
        /// its own copy freely). <see cref="GameScanner"/>'s worker pool runs multiple background
        /// threads concurrently, any of which can call <see cref="SetGear(Bitmap, Weapon)"/>/
        /// <see cref="SetGearPictureBox"/> at the same time, so reading this field directly and handing
        /// it to a <c>PictureBox</c> is unsafe -- a second thread's dispose-and-replace could run between
        /// the read and the paint, leaving the control holding a disposed image (renders as a white box
        /// with red X's). Use <see cref="CloneGearImage"/> for rendering instead; this property exists
        /// for tests that only inspect state on one thread.
        /// </summary>
        public Bitmap GearImage { get { lock (imageLock) return gearImage; } }
        public string GearText => gearText;

        /// <summary>
        /// Thread-safe snapshot for rendering: clones the current gear image under the same lock the
        /// writers use, so the returned <see cref="Bitmap"/> is independently owned by the caller and
        /// can never be disposed out from under it by a concurrent scan-logic thread. Returns null if
        /// there's no current image.
        /// </summary>
        public Bitmap CloneGearImage()
        {
            lock (imageLock)
            {
                return gearImage == null ? null : CloneBitmap(gearImage);
            }
        }

        /// <summary>
        /// Raised after a material is set (<see cref="SetMaterial"/>). Full-replace, not incremental --
        /// <c>MaterialScraper</c> calls <see cref="ResetCharacterDisplay"/> immediately before every
        /// <see cref="SetMaterial"/>, so the original UI only ever showed the most recently scanned
        /// material, never an accumulating log.
        /// </summary>
        public event Action MaterialChanged;

        public string MaterialText => materialText;

        public Bitmap CloneMaterialNameplateImage()
        {
            lock (imageLock)
            {
                return materialNameplateImage == null ? null : CloneBitmap(materialNameplateImage);
            }
        }

        public Bitmap CloneMaterialQuantityImage()
        {
            lock (imageLock)
            {
                return materialQuantityImage == null ? null : CloneBitmap(materialQuantityImage);
            }
        }

        /// <summary>Raised after <see cref="SetMora"/> runs. Same full-replace reasoning as <see cref="MaterialChanged"/>.</summary>
        public event Action MoraChanged;

        public string MoraText => moraText;

        public Bitmap CloneMoraImage()
        {
            lock (imageLock)
            {
                return moraImage == null ? null : CloneBitmap(moraImage);
            }
        }

        /// <summary>
        /// Raised after <see cref="SetNavigation_Image"/> runs. This is a generic "current capture
        /// region" preview called from every scraper (weapons/artifacts/characters/materials), not
        /// specific to any one scan phase.
        /// </summary>
        public event Action NavigationImageChanged;

        public Bitmap CloneNavigationImage()
        {
            lock (imageLock)
            {
                return navigationImage == null ? null : CloneBitmap(navigationImage);
            }
        }

        public void SetWeapon_Max(int value)
        {
            weaponMax = value;
            estimate?.SetTotal(value);
            CountersChanged?.Invoke();
        }

        public void SetArtifact_Max(int value)
        {
            artifactMax = value;
            estimate?.SetTotal(value);
            CountersChanged?.Invoke();
        }

        public void SetCharacter_Max(int value)
        {
            characterMax = value;
            CountersChanged?.Invoke();
        }

        public void IncrementWeaponCount()
        {
            Interlocked.Increment(ref weaponCount);
            CountersChanged?.Invoke();
        }

        public void IncrementArtifactCount()
        {
            Interlocked.Increment(ref artifactCount);
            CountersChanged?.Invoke();
        }

        public void IncrementCharacterCount()
        {
            Interlocked.Increment(ref characterCount);
            CountersChanged?.Invoke();
        }

        public void ResetCounters()
        {
            Volatile.Write(ref weaponCount, 0);
            weaponMax = null;
            Volatile.Write(ref artifactCount, 0);
            artifactMax = null;
            Volatile.Write(ref characterCount, 0);
            characterMax = null;
            Volatile.Write(ref materialCount, 0);
            CountersChanged?.Invoke();
        }

        public void ResetAll()
        {
            ResetGearDisplay();
            ResetMaterialAndMoraDisplay();
            ResetCharacterDisplay();
            ResetCounters();
            ResetErrors();
        }

        private void ResetMaterialAndMoraDisplay()
        {
            lock (imageLock)
            {
                materialNameplateImage?.Dispose();
                materialNameplateImage = null;
                materialQuantityImage?.Dispose();
                materialQuantityImage = null;
                moraImage?.Dispose();
                moraImage = null;
                // Deliberately not paired with a NavigationImageChanged notification, so the
                // control keeps showing the last preview until the next SetNavigation_Image call.
                navigationImage?.Dispose();
                navigationImage = null;
            }
            materialText = "";
            moraText = "";
        }

        public void SetProgramStatus(string status, bool ok = true)
        {
            programStatus = status;
            programStatusOk = ok;
            ProgramStatusChanged?.Invoke();
        }

        public void AddError(string error)
        {
            Logger.Error(error);
            ErrorAdded?.Invoke(error);
        }

        public void ResetErrors()
        {
            ErrorsReset?.Invoke();
        }

        public void SetGear(Bitmap bm, Weapon weapon)
        {
            SetGearImage(bm);
            gearText = weapon.ToString();
            GearChanged?.Invoke();
        }

        public void SetGear(Bitmap bm, Artifact artifact)
        {
            SetGearImage(bm);
            gearText = artifact.ToString();
            GearChanged?.Invoke();
        }

        public void SetGearPictureBox(Bitmap bm)
        {
            SetGearImage(bm);
            GearChanged?.Invoke();
        }

        public void SetGearTextBox(string text)
        {
            gearText = text;
            GearChanged?.Invoke();
        }

        public void ResetGearDisplay()
        {
            lock (imageLock)
            {
                gearImage?.Dispose();
                gearImage = null;
            }
            gearText = "";
            GearChanged?.Invoke();
        }

        private void SetGearImage(Bitmap bm)
        {
            var clone = CloneBitmap(bm);
            lock (imageLock)
            {
                gearImage?.Dispose();
                gearImage = clone;
            }
        }

        private static Bitmap CloneBitmap(Bitmap bm)
        {
            var clone = new Bitmap(bm.Width, bm.Height);
            using (var g = Graphics.FromImage(clone)) g.DrawImage(bm, 0, 0);
            return clone;
        }

        public void SetMaterial(Bitmap nameplate, Bitmap quantity, string name, int count)
        {
            var nameplateClone = CloneBitmap(nameplate);
            var quantityClone = CloneBitmap(quantity);
            lock (imageLock)
            {
                materialNameplateImage?.Dispose();
                materialNameplateImage = nameplateClone;
                materialQuantityImage?.Dispose();
                materialQuantityImage = quantityClone;
            }
            materialText = $"Name: {name}\nCount: {count}";
            Interlocked.Increment(ref materialCount);
            MaterialChanged?.Invoke();
            CountersChanged?.Invoke();
        }

        public void SetMora(Bitmap mora, int count)
        {
            var clone = CloneBitmap(mora);
            lock (imageLock)
            {
                moraImage?.Dispose();
                moraImage = clone;
            }
            moraText = $"Mora: {count}";
            MoraChanged?.Invoke();
        }

        public void SetNavigation_Image(Bitmap bm)
        {
            var clone = CloneBitmap(bm);
            lock (imageLock)
            {
                navigationImage?.Dispose();
                navigationImage = clone;
            }
            NavigationImageChanged?.Invoke();
        }

        /// <summary>
        /// Raised by <see cref="RequestCorrection"/> on the calling (scan) thread. Subscribers must
        /// marshal onto the UI thread themselves (matching every other event here) and set
        /// <see cref="OcrCorrectionEventArgs.ResolvedText"/> before returning from that marshaled
        /// call -- typically by showing a modal dialog inside <c>Control.Invoke</c>, whose own
        /// blocking-until-closed behavior is what pauses the scan thread; no separate wait handle is
        /// needed here.
        /// </summary>
        public event Action<OcrCorrectionEventArgs> CorrectionRequested;

        // The remaining inline RequestCorrection caller is the inventory item-count read, which runs
        // on the main scan (click/scroll) thread and so blocks that loop directly while its dialog is
        // open -- the gate below is redundant for it, but is kept because it's cheap, still correctly
        // scoped, and lets any future worker-thread inline correction reuse it. (Weapon-name and
        // artifact-set-name corrections, which DO run on background workers, no longer block at all:
        // they're deferred and shown in a batch after the scan via EnqueueCorrection/
        // FlushDeferredCorrections, so they never need the gate.) correctionsPending is a count, not a
        // flag, so the gate stays closed until every outstanding inline correction resolves.
        private int correctionsPending;
        private readonly ManualResetEventSlim correctionGate = new ManualResetEventSlim(true);

        /// <summary>Blocks the calling thread while any inline correction is awaiting user input.</summary>
        public void WaitIfCorrectionPending() => correctionGate.Wait();

        public string RequestCorrection(Bitmap image, string recognizedText, float confidencePercent, string fieldLabel)
        {
            // No subscriber (headless run, unit test) -- degrade to "use the OCR result as-is"
            // instead of raising an event nobody will ever resolve, which would block forever.
            if (CorrectionRequested == null) return recognizedText;

            if (Interlocked.Increment(ref correctionsPending) == 1)
            {
                correctionGate.Reset();
                scanStopwatch.Stop();
            }

            var clone = CloneBitmap(image);
            try
            {
                var args = new OcrCorrectionEventArgs(clone, recognizedText, confidencePercent, fieldLabel);
                CorrectionRequested.Invoke(args);
                return args.ResolvedText ?? recognizedText;
            }
            finally
            {
                clone.Dispose();
                if (Interlocked.Decrement(ref correctionsPending) == 0)
                {
                    scanStopwatch.Start();
                    correctionGate.Set();
                }
            }
        }

        // Deferred corrections (weapon name / artifact set name) collected during the scan and shown
        // in a batch once it's done (see IScanProgressReporter.EnqueueCorrection). Unlike
        // RequestCorrection, these never block the scan -- the record keeps its raw best-guess until
        // FlushDeferredCorrections patches it at the end. Multiple background workers enqueue
        // concurrently, so the list is lock-guarded.
        private sealed class DeferredCorrection
        {
            public Bitmap Image;             // clone owned here; disposed after its dialog closes
            public string RecognizedText;
            public float ConfidencePercent;
            public string FieldLabel;
            public Action<string> Apply;
        }

        private readonly List<DeferredCorrection> deferredCorrections = new List<DeferredCorrection>();
        private readonly object deferredLock = new object();

        public void EnqueueCorrection(Bitmap image, string recognizedText, float confidencePercent, string fieldLabel, Action<string> apply)
        {
            // No subscriber (headless run, unit test): drop it and leave the record's best-guess as-is,
            // exactly as if no correction UI existed -- and, crucially, do NOT invoke apply here, which
            // would run its inventory mutation on a background worker thread and race the other workers.
            if (CorrectionRequested == null) return;

            var clone = CloneBitmap(image);
            lock (deferredLock)
            {
                deferredCorrections.Add(new DeferredCorrection
                {
                    Image = clone,
                    RecognizedText = recognizedText,
                    ConfidencePercent = confidencePercent,
                    FieldLabel = fieldLabel,
                    Apply = apply,
                });
            }
        }

        public void FlushDeferredCorrections()
        {
            List<DeferredCorrection> pending;
            lock (deferredLock)
            {
                if (deferredCorrections.Count == 0) return;
                pending = new List<DeferredCorrection>(deferredCorrections);
                deferredCorrections.Clear();
            }

            Logger.Info("Showing {0} deferred OCR correction(s) after scan completion.", pending.Count);
            foreach (var d in pending)
            {
                try
                {
                    string resolved = d.RecognizedText;
                    if (CorrectionRequested != null)
                    {
                        var args = new OcrCorrectionEventArgs(d.Image, d.RecognizedText, d.ConfidencePercent, d.FieldLabel);
                        CorrectionRequested.Invoke(args);
                        resolved = args.ResolvedText ?? d.RecognizedText;
                    }
                    d.Apply?.Invoke(resolved);
                }
                catch (Exception ex)
                {
                    // One bad correction shouldn't abort the rest of the batch.
                    Logger.Error(ex, "Deferred OCR correction for \"{0}\" failed to apply.", d.FieldLabel);
                }
                finally
                {
                    d.Image.Dispose();
                }
            }
        }

        /// <summary>
        /// Raised with each new piece of character text. Incremental like <see cref="ErrorAdded"/>,
        /// since the text builds up over the whole roster until <see cref="CharacterDisplayReset"/>.
        /// </summary>
        public event Action<string> CharacterTextAdded;

        public event Action<CharacterImage> CharacterImageChanged;

        public event Action CharacterDisplayReset;

        public Bitmap CloneCharacterImage(CharacterImage slot)
        {
            lock (imageLock)
            {
                Bitmap image = characterImages[(int)slot];
                return image == null ? null : CloneBitmap(image);
            }
        }

        public void SetMainCharacterName(string text) => CharacterTextAdded?.Invoke($"Traveler name: {text}");

        public void SetCharacter_NameAndElement(Bitmap bm, string name, string element)
        {
            SetCharacterImage(CharacterImage.Name, bm);
            CharacterTextAdded?.Invoke($"Name: {name}\nElement: {element}");
        }

        public void SetCharacter_Level(Bitmap bm, int level, int maxLevel)
        {
            SetCharacterImage(CharacterImage.Level, bm);
            CharacterTextAdded?.Invoke($"Level: {level} / {maxLevel}");
        }

        public void SetCharacter_Constellation(Bitmap bm, int level)
        {
            if (bm != null) SetCharacterImage(CharacterImage.Details, bm);
            CharacterTextAdded?.Invoke($"Constellation: {level}");
        }

        public void SetCharacter_Talent(Bitmap bm, string text, int i)
        {
            if (i < 0 || i > 2) return;

            // All three talents are read from one image, so show it once.
            if (i == 0) SetCharacterImage(CharacterImage.Details, bm);
            CharacterTextAdded?.Invoke($"Talent {i + 1}: {text}");
        }

        public void ResetCharacterDisplay()
        {
            lock (imageLock)
            {
                for (int i = 0; i < characterImages.Length; i++)
                {
                    characterImages[i]?.Dispose();
                    characterImages[i] = null;
                }
            }
            CharacterDisplayReset?.Invoke();
        }

        private void SetCharacterImage(CharacterImage slot, Bitmap bm)
        {
            var clone = CloneBitmap(bm);
            lock (imageLock)
            {
                characterImages[(int)slot]?.Dispose();
                characterImages[(int)slot] = clone;
            }
            CharacterImageChanged?.Invoke(slot);
        }
    }
}
