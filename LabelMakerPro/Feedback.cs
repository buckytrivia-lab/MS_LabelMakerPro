using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel;
using Windows.ApplicationModel.DataTransfer;
using Windows.Services.Store;
using Windows.System;
using WinRT.Interop;

namespace LabelMakerPro
{
    /// <summary>
    /// What "Rate this app" and "Send feedback" do, in the side menu, in Settings and on the rating card. If that is not
    /// possible, a dialog says so. Use it on the UI thread.
    /// </summary>
    internal static class Feedback
    {
        private static bool _isBusy;

        /// <summary>Opens the window of the Store for a rating. The app doesn't ask for one by itself after that.</summary>
        public static Task RateAsync() => OnceAsync(async () =>
        {
            // Whether they really rate can't be known.
            RatingRules.NeverAgain();
            if (await OpenStoreAsync() is { } problem) await Dialogs.TellAsync(Messages.RateApp, problem);
        });

        /// <summary>Opens a new, empty email in the user's email app, or shows the address. The user sends it, or not.</summary>
        public static Task WriteAsync() => OnceAsync(async () =>
        {
            if (!await OpenEmailAsync()) await Dialogs.TellAsync(Messages.SendFeedback, Messages.NoEmailApp, MakeAddress());
        });

        // Not twice for two quick clicks.
        private static async Task OnceAsync(Func<Task> work)
        {
            if (_isBusy) return;

            _isBusy = true;
            try
            {
                await work();
            }
            finally
            {
                _isBusy = false;
            }
        }

        /// <returns>What to tell the user, or null.</returns>
        private static async Task<string?> OpenStoreAsync()
        {
            try
            {
                // Keep this check: in a copy that is not from the Store the call can end the app inside Windows.
                if (!IsFromStore()) return Messages.RateOnlyFromStore;

                var context = StoreContext.GetDefault();
                // A desktop app has to say which window the window of the Store belongs to.
                InitializeWithWindow.Initialize(context, WindowNative.GetWindowHandle(App.MainWindow!));
                var result = await context.RequestRateAndReviewAppAsync();
                if (result.Status is StoreRateAndReviewStatus.Succeeded or StoreRateAndReviewStatus.CanceledByUser) return null;
                if (result.ExtendedError is { } error) CrashLog.Write(error, $"Store rating: {result.Status}");
            }
            catch (Exception ex)
            {
                CrashLog.Write(ex, "Store rating");
            }
            return Messages.StoreFailed;
        }

        private static bool IsFromStore()
        {
            try
            {
                return Package.Current.SignatureKind == PackageSignatureKind.Store;
            }
            catch (InvalidOperationException)
            {
                // The app without a package.
                return false;
            }
        }

        /// <returns>False if there is no email app.</returns>
        private static async Task<bool> OpenEmailAsync()
        {
            try
            {
                // Only the name and version of the app. Never add label text, file names or anything about the user.
                var subject = Uri.EscapeDataString(Messages.NameAndVersion(CrashLog.Version));
                var email = new Uri($"mailto:{Messages.FeedbackAddress}?subject={subject}");
                // Asked first, because without an email app Windows would offer to look for one in the Store.
                return await Launcher.QueryUriSupportAsync(email, LaunchQuerySupportType.Uri) == LaunchQuerySupportStatus.Available
                    && await Launcher.LaunchUriAsync(email);
            }
            catch (Exception ex)
            {
                CrashLog.Write(ex, "Email app");
                return false;
            }
        }

        private static LinesPanel MakeAddress()
        {
            var address = new TextBlock
            {
                Text = Messages.FeedbackAddress,
                Style = (Style)Application.Current.Resources["SubheadingStyle"],
                IsTextSelectionEnabled = true,
                Margin = new(0, 6, 0, 0),
            };
            AutomationProperties.SetHeadingLevel(address, Microsoft.UI.Xaml.Automation.Peers.AutomationHeadingLevel.None);
            var copy = new Button { Content = Messages.Copy, Style = (Style)Application.Current.Resources["PlainButtonStyle"] };
            copy.Click += (_, _) =>
            {
                try
                {
                    var data = new DataPackage();
                    data.SetText(Messages.FeedbackAddress);
                    Clipboard.SetContent(data);
                    // So that it is still there when the app is closed.
                    Clipboard.Flush();
                    copy.Content = Messages.Copied;
                    ScreenReader.Say(copy, Messages.Copied);
                }
                catch (Exception ex)
                {
                    // Another program can be using the clipboard. The address can also be selected.
                    CrashLog.Write(ex, "Copy the address");
                }
            };
            return new() { Spacing = 14, Children = { address, copy } };
        }
    }
}
