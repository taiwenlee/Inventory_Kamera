using System.Drawing;
using Tesseract;

namespace InventoryKamera
{
    internal interface IOcrService
    {
        /// <summary>
        /// (Re)creates the engine pool, disposing any existing engines first. Called once per scan
        /// so each scan starts with a fresh pool.
        /// </summary>
        void Restart();

        /// <summary>Recognizes text in a captured region.</summary>
        string AnalyzeText(Bitmap bitmap, PageSegMode pageMode = PageSegMode.SingleLine, bool numbersOnly = false);

        /// <summary>
        /// Recognizes text in a captured region, also returning Tesseract's own mean confidence
        /// (0.0-1.0, page-level average across recognized text lines) for that recognition. Used by
        /// callers that need to decide whether a result is trustworthy enough to use automatically
        /// or should be surfaced for inline user correction — most callers that just need the text
        /// should keep using <see cref="AnalyzeText"/>.
        /// </summary>
        (string Text, float Confidence) AnalyzeTextWithConfidence(Bitmap bitmap, PageSegMode pageMode = PageSegMode.SingleLine, bool numbersOnly = false);
    }
}
