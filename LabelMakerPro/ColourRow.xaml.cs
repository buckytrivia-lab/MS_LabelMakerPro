using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;
using Windows.UI;

namespace LabelMakerPro
{
    /// <summary>Some colours to choose from, and a button for more.</summary>
    public sealed partial class ColourRow : UserControl
    {
        private readonly string _group = Guid.NewGuid().ToString();
        private Color _colour;
        private bool _isFilling;

        public ColourRow()
        {
            InitializeComponent();
            foreach (var (name, colour) in LabelColours.Usual) Usual.Children.Add(MakeButton(name, colour, _group));
            foreach (var (name, colour) in LabelColours.More)
            {
                var button = MakeButton(name, colour, _group + "+");
                // Not when the arrow keys go through them.
                button.Click += (_, _) => MoreFlyout.Hide();
                More.Children.Add(button);
            }
            OneTabStop.Use(Usual);
            OneTabStop.Use(More, More.MaximumRowsOrColumns);
        }

        /// <summary>The user has chosen a colour.</summary>
        public event EventHandler<Color>? Chosen;

        /// <summary>What a screen reader says for the whole row.</summary>
        public string Header
        {
            set => AutomationProperties.SetName(Usual, value);
        }

        /// <summary>The colour that the thing has now.</summary>
        public Color Colour
        {
            get => _colour;
            set
            {
                _colour = value;
                _isFilling = true;
                Mark(Usual);
                Mark(More);
                _isFilling = false;
                // The usual ones have their own mark.
                var isOther = !LabelColours.Usual.Any(usual => usual.Colour == value);
                OtherColour.Visibility = isOther ? Visibility.Visible : Visibility.Collapsed;
                OtherColour.Fill = new SolidColorBrush(value);
            }
        }

        private RadioButton MakeButton(string name, Color colour, string group)
        {
            var button = new RadioButton
            {
                Style = (Style)Application.Current.Resources["ColourStyle"],
                Background = new SolidColorBrush(colour), GroupName = group, Tag = colour,
            };
            AutomationProperties.SetName(button, name);
            ToolTipService.SetToolTip(button, name);
            button.Checked += (_, _) =>
            {
                if (!_isFilling) Chosen?.Invoke(this, colour);
            };
            return button;
        }

        private void Mark(Panel panel)
        {
            foreach (var button in panel.Children.OfType<RadioButton>()) button.IsChecked = (Color)button.Tag == _colour;
        }

        private void OnOpened(object sender, object e)
        {
            CodeBox.Text = $"#{_colour.R:X2}{_colour.G:X2}{_colour.B:X2}";
            CodeNote.Visibility = Visibility.Collapsed;
            More.Children.OfType<RadioButton>().FirstOrDefault(button => button.IsChecked == true)?.Focus(FocusState.Programmatic);
        }

        private void OnCodeKeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key != VirtualKey.Enter) return;
            e.Handled = true;
            UseCode();
        }

        private void OnUseCode(object sender, RoutedEventArgs e) => UseCode();

        private void UseCode()
        {
            if (Read(CodeBox.Text) is not { } colour)
            {
                CodeNote.Text = Messages.WrongColourCode;
                CodeNote.Visibility = Visibility.Visible;
                ScreenReader.Say(CodeBox, Messages.WrongColourCode);
                return;
            }
            MoreFlyout.Hide();
            Chosen?.Invoke(this, colour);
        }

        /// <summary>"#1F6B47" or "1f6b47".</summary>
        internal static Color? Read(string text)
        {
            var code = text.Trim().TrimStart('#');
            return code.Length == 6 && int.TryParse(code, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value)
                ? Color.FromArgb(255, (byte)(value >> 16), (byte)(value >> 8), (byte)value)
                : null;
        }
    }
}
