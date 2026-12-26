using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace LabelMakerPro
{
    /// <summary>"Type it" or "Use a list", at the top of the Edit step.</summary>
    public sealed partial class SourceSwitch : UserControl
    {
        private bool _isFilling;

        public SourceSwitch()
        {
            InitializeComponent();
            // Each of the two pages has its own switch, and they must not turn each other off.
            TypeButton.GroupName = ListButton.GroupName = Guid.NewGuid().ToString();
            OneTabStop.Use(Choices);
        }

        /// <summary>The user has chosen the other one. True for a list.</summary>
        public event EventHandler<bool>? Chosen;

        /// <summary>Which one is on.</summary>
        public void Show(bool usesList)
        {
            _isFilling = true;
            (usesList ? ListButton : TypeButton).IsChecked = true;
            _isFilling = false;
        }

        /// <summary>The keyboard goes to the choice that is on.</summary>
        public void FocusChoice() => (ListButton.IsChecked == true ? ListButton : TypeButton).Focus(FocusState.Keyboard);

        private void OnChecked(object sender, RoutedEventArgs e)
        {
            if (!_isFilling) Chosen?.Invoke(this, ReferenceEquals(sender, ListButton));
        }
    }
}
