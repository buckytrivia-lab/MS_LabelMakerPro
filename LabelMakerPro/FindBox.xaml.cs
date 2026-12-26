using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace LabelMakerPro
{
    /// <summary>A box to search in a list, with an X that clears it.</summary>
    public sealed partial class FindBox : UserControl
    {
        public FindBox() => InitializeComponent();

        /// <summary>The text changed. Comes a moment later.</summary>
        public event EventHandler? Changed;

        public string Text
        {
            get => Box.Text;
            set => Box.Text = value;
        }

        /// <summary>What can be searched. Shown in grey while the box is empty.</summary>
        public string Hint
        {
            get => Box.PlaceholderText;
            set
            {
                Box.PlaceholderText = value;
                AutomationProperties.SetName(Box, value);
            }
        }

        public void FocusBox() => Box.Focus(FocusState.Programmatic);

        private void OnBoxFocus(object sender, RoutedEventArgs e) => ResetBox.HideOwnX(Box);

        private void OnTextChanged(object sender, TextChangedEventArgs e)
        {
            var isEmpty = Box.Text.Length == 0;
            SearchIcon.Visibility = isEmpty ? Visibility.Visible : Visibility.Collapsed;
            ClearButton.Visibility = isEmpty ? Visibility.Collapsed : Visibility.Visible;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        private void OnClear(object sender, RoutedEventArgs e)
        {
            Box.Text = "";
            FocusBox();
        }
    }
}
