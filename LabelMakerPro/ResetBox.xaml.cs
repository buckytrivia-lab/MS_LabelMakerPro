using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace LabelMakerPro
{
    /// <summary>A text box whose only button is an X that puts the first value back.</summary>
    public sealed partial class ResetBox : UserControl
    {
        private string _firstText = "";

        public ResetBox() => InitializeComponent();

        /// <summary>The text changed, by the user, by the X or by the app. Comes a moment later.</summary>
        public event EventHandler? Changed;

        public string Text
        {
            get => Box.Text;
            set => Box.Text = value;
        }

        public int MaxLength
        {
            set => Box.MaxLength = value;
        }

        /// <summary>The words above the box.</summary>
        public string Header
        {
            set => HeaderText.Text = value;
        }

        /// <summary>What a screen reader says: with the unit, which is not above the box.</summary>
        public string SpokenName
        {
            set
            {
                AutomationProperties.SetName(Box, value);
                NameButton();
            }
        }

        /// <summary>What the X puts back.</summary>
        public string FirstText
        {
            get => _firstText;
            set
            {
                _firstText = value;
                NameButton();
                ToolTipService.SetToolTip(ResetButton, Messages.PutBack(value));
            }
        }

        /// <summary>What is wrong with the text, under the box. Null if nothing is.</summary>
        public string? Error
        {
            set
            {
                if (value is not null && value != ErrorText.Text) ScreenReader.Say(Box, value);
                ErrorText.Text = value ?? "";
                ErrorText.Visibility = value is null ? Visibility.Collapsed : Visibility.Visible;
                AutomationProperties.SetHelpText(Box, value ?? "");
            }
        }

        // With the box that it belongs to.
        private void NameButton() =>
            AutomationProperties.SetName(ResetButton, Messages.ButtonFor(Messages.PutBack(_firstText), AutomationProperties.GetName(Box)));

        public void FocusBox()
        {
            Box.Focus(FocusState.Programmatic);
            Box.SelectAll();
        }

        /// <summary>WinUI's own X, which only clears a box, would show beside ours while typing. Not when the box loads: it may be hidden then, without its parts.</summary>
        internal static void HideOwnX(TextBox box)
        {
            if (VisualTreeHelper.GetChildrenCount(box) > 0
                && VisualTreeHelper.GetChild(box, 0) is FrameworkElement root
                && root.FindName("DeleteButton") is Button own)
                own.MinWidth = own.MaxWidth = 0;
        }

        private void OnBoxFocus(object sender, RoutedEventArgs e) => HideOwnX(Box);

        private void OnTextChanged(object sender, TextChangedEventArgs e) => Changed?.Invoke(this, EventArgs.Empty);

        private void OnReset(object sender, RoutedEventArgs e)
        {
            Box.Text = _firstText;
            FocusBox();
        }
    }
}
