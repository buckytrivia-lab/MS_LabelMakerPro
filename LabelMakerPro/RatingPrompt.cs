using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace LabelMakerPro
{
    /// <summary>
    /// Shows the rating card at a good moment after a print or a PDF. <see cref="RatingRules"/> knows whether it is time
    /// for it. At a bad moment nothing is shown, and the next finished job tries again. Use it on the UI thread.
    /// </summary>
    internal static class RatingPrompt
    {
        // So that the user sees first that the job went well.
        private static readonly TimeSpan Delay = TimeSpan.FromSeconds(2);

        private static bool _isActive;

        // The app has opened a folder. Until the user was there and is back, nothing is shown.
        private static bool _isLeaving;
        private static bool _hasLeft;

        private static TaskCompletionSource _back = new();

        private static bool IsHere => _isActive && !_isLeaving;

        /// <summary>Call it once, before the window is activated.</summary>
        public static void Start(Window window) => window.Activated += (_, args) =>
        {
            _isActive = args.WindowActivationState != WindowActivationState.Deactivated;
            if (!_isActive)
            {
                _hasLeft = true;
                return;
            }
            if (_hasLeft) _isLeaving = false;
            if (!IsHere) return;
            _back.TrySetResult();
            _back = new();
        };

        /// <summary>Asks for a rating if it is time for that. Call it after <see cref="FinishedJobs.Add"/>, only if all went well.</summary>
        /// <param name="isGoodMoment">The message about this job is still there, and the user has not started anything else.</param>
        public static async void OnFinished(Func<bool> isGoodMoment)
        {
            try
            {
                _isLeaving = false;
                if (!RatingRules.IsDue) return;
                do
                {
                    if (!IsHere) await _back.Task;
                    await Task.Delay(Delay);
                    if (!isGoodMoment()) return;
                }
                while (!IsHere);
                // Two jobs can have waited for the same moment.
                if (HasPopup() || !RatingRules.IsDue) return;
                await RatingCard.AskAsync();
            }
            catch (Exception ex)
            {
                CrashLog.Write(ex, "Rating card");
            }
        }

        /// <summary>Call it just before the app opens a folder in another program.</summary>
        public static void OnLeaving()
        {
            _isLeaving = true;
            _hasLeft = false;
        }

        // A dialog, a menu or an open list.
        private static bool HasPopup() =>
            Dialogs.IsOpen || App.MainWindow?.Content?.XamlRoot is not { } root
            || VisualTreeHelper.GetOpenPopupsForXamlRoot(root).Any(popup => popup.Child is not (null or ToolTip));
    }
}
