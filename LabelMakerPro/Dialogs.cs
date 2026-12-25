using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace LabelMakerPro
{
    /// <summary>Shows dialogs in the app's theme and one after the other: Windows allows only one at a time.</summary>
    internal static class Dialogs
    {
        private static readonly SemaphoreSlim Turn = new(1);

        /// <summary>Asks a question. Cancel is the default.</summary>
        /// <param name="yes">The words on the button that goes on.</param>
        /// <returns>Whether the user wants to go on.</returns>
        public static async Task<bool> AskAsync(string title, string text, string yes)
        {
            var dialog = Make(title, text, Messages.Cancel);
            dialog.PrimaryButtonText = yes;
            return await ShowInTurnAsync(dialog) == ContentDialogResult.Primary;
        }

        /// <summary>Two ways to go on. The first one is the default.</summary>
        /// <returns>1 or 2. 0 if the user has cancelled.</returns>
        public static async Task<int> ChooseAsync(string title, string text, string first, string second)
        {
            var dialog = Make(title, text, Messages.Cancel);
            (dialog.PrimaryButtonText, dialog.SecondaryButtonText, dialog.DefaultButton) = (first, second, ContentDialogButton.Primary);
            return (int)await ShowInTurnAsync(dialog);
        }

        /// <summary>Says something that the user must not miss.</summary>
        public static async Task TellAsync(string title, string text) =>
            await ShowInTurnAsync(Make(title, text, Messages.Close));

        private static ContentDialog Make(string title, string text, string close) => new()
        {
            // A dialog made in code doesn't get its style by itself.
            Style = (Style)Application.Current.Resources["DefaultContentDialogStyle"],
            Title = title,
            Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap },
            CloseButtonText = close,
            DefaultButton = ContentDialogButton.Close,
        };

        // Waits until no other dialog is open. Call it on the UI thread.
        private static async Task<ContentDialogResult> ShowInTurnAsync(ContentDialog dialog)
        {
            await Turn.WaitAsync();
            try
            {
                dialog.XamlRoot = App.MainWindow!.Content.XamlRoot;
                AppTheme.Follow(dialog);
                return await dialog.ShowAsync();
            }
            finally
            {
                Turn.Release();
            }
        }
    }
}
