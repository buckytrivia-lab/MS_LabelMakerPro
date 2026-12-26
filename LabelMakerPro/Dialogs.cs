using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace LabelMakerPro
{
    /// <summary>Shows dialogs in the app's theme and one after the other: Windows allows only one at a time.</summary>
    internal static class Dialogs
    {
        private static readonly SemaphoreSlim Turn = new(1);

        private static ContentDialog? _open;

        /// <summary>A dialog is there now, or is just coming or going.</summary>
        public static bool IsOpen => Turn.CurrentCount == 0;

        /// <summary>The same as Cancel in the dialog that is open. For when the user closes the window behind it.</summary>
        public static void CancelOpen() => _open?.Hide();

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

        /// <summary>Asks for the name of a label.</summary>
        /// <param name="name">What is in the box at first.</param>
        /// <param name="yes">The words on the button that goes on.</param>
        /// <returns>Null if the user has cancelled.</returns>
        public static async Task<string?> AskNameAsync(string title, string name, string yes)
        {
            var box = new TextBox
            {
                Style = (Style)Application.Current.Resources["BoxStyle"],
                Padding = new(11, 7, 8, 6),
                MaxLength = LabelFile.MaxNameLength,
                Text = name,
            };
            AutomationProperties.SetName(box, Messages.LabelName);
            var header = new TextBlock { Text = Messages.LabelName, Style = (Style)Application.Current.Resources["LabelStyle"] };
            var dialog = Make(title, "", Messages.Cancel);
            dialog.Content = new StackPanel { Spacing = 5, MinWidth = 320, Children = { header, box } };
            (dialog.PrimaryButtonText, dialog.DefaultButton) = (yes, ContentDialogButton.Primary);
            dialog.IsPrimaryButtonEnabled = name.Trim().Length > 0;
            box.TextChanged += (_, _) => dialog.IsPrimaryButtonEnabled = box.Text.Trim().Length > 0;
            dialog.Opened += (_, _) =>
            {
                box.Focus(FocusState.Programmatic);
                box.SelectAll();
            };
            return await ShowInTurnAsync(dialog) == ContentDialogResult.Primary ? box.Text.Trim() : null;
        }

        /// <summary>Asks with an own dialog.</summary>
        /// <returns>Whether the user has chosen its first button.</returns>
        public static async Task<bool> AskAsync(ContentDialog dialog) => await ShowInTurnAsync(dialog) == ContentDialogResult.Primary;

        /// <summary>Shows an own dialog, or one with more than text in it.</summary>
        public static Task ShowAsync(ContentDialog dialog) => ShowInTurnAsync(dialog);

        /// <summary>Says something that the user must not miss.</summary>
        /// <param name="more">Shown below the text.</param>
        public static async Task TellAsync(string title, string text, UIElement more)
        {
            var dialog = Make(title, text, Messages.Close);
            var words = (UIElement)dialog.Content;
            dialog.Content = new StackPanel { Spacing = 10, Children = { words, more } };
            await ShowInTurnAsync(dialog);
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
                _open = dialog;
                return await dialog.ShowAsync();
            }
            finally
            {
                _open = null;
                Turn.Release();
            }
        }
    }
}
