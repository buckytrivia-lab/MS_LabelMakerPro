using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace LabelMakerPro
{
    /// <summary>How something ended, or how far it is. It stays until the user closes it or something new starts.</summary>
    public sealed partial class NoteBar : UserControl
    {
        private Action? _action;

        public NoteBar() => InitializeComponent();

        /// <param name="button">The words on its button. Null for none.</param>
        public void ShowGood(string title, string text, string? button = null, Action? action = null) =>
            Show(GoodFill, title, text, button, action);

        public void ShowWrong(string title, string text, string? button = null, Action? action = null) =>
            Show(WrongFill, title, text, button, action);

        /// <summary>Something that takes a while.</summary>
        /// <param name="cancel">Null if it can't be stopped.</param>
        public void ShowBusy(string title, Action? cancel)
        {
            Show(BusyFill, title, "", cancel is null ? null : Messages.Cancel, cancel);
            Progress.IsIndeterminate = true;
        }

        /// <summary>How far it is.</summary>
        public void SetProgress(int page, int count)
        {
            Progress.IsIndeterminate = false;
            (Progress.Maximum, Progress.Value) = (count, page);
            NoteText.Text = Messages.PageOf(page, count);
            NoteText.Visibility = Visibility.Visible;
        }

        public void Hide() => Visibility = Visibility.Collapsed;

        /// <summary>A good message is still there.</summary>
        public bool IsGood => Visibility == Visibility.Visible && GoodFill.Visibility == Visibility.Visible;

        private void Show(Border fill, string title, string text, string? button, Action? action)
        {
            foreach (var each in new[] { GoodFill, WrongFill, BusyFill }) ShowIf(each, each == fill);
            ShowIf(GoodIcon, fill == GoodFill);
            ShowIf(WrongIcon, fill == WrongFill);
            ShowIf(Progress, fill == BusyFill);
            ShowIf(CloseButton, fill != BusyFill);
            NoteTitle.Text = title;
            NoteText.Text = text;
            ShowIf(NoteText, text.Length > 0);
            NoteButton.Content = button;
            ShowIf(NoteButton, button is not null);
            _action = action;
            Visibility = Visibility.Visible;
            ScreenReader.Say(this, text.Length > 0 ? $"{title}. {text}" : title);
        }

        private static void ShowIf(UIElement part, bool isShown) => part.Visibility = isShown ? Visibility.Visible : Visibility.Collapsed;

        private void OnAction(object sender, RoutedEventArgs e) => _action?.Invoke();

        private void OnClose(object sender, RoutedEventArgs e) => Hide();
    }
}
