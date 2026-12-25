using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace LabelMakerPro
{
    public enum NoteKind
    {
        Good,

        /// <summary>The user is not finished yet.</summary>
        Hint,
        Wrong,
    }

    /// <summary>A box for words on the label, with its name above it and a note below it.</summary>
    public sealed partial class WordBox : UserControl
    {
        private const double LinesHeight = 128;

        private string _note = "";

        public WordBox() => InitializeComponent();

        /// <summary>The user has typed.</summary>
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
            set
            {
                HeaderText.Text = value;
                AutomationProperties.SetName(Box, value);
            }
        }

        /// <summary>Shown in grey while the box is empty.</summary>
        public string Example
        {
            set => Box.PlaceholderText = value;
        }

        /// <summary>For a whole address.</summary>
        public bool HasLines
        {
            set
            {
                Box.AcceptsReturn = value;
                Box.TextWrapping = value ? TextWrapping.Wrap : TextWrapping.NoWrap;
                Box.Height = value ? LinesHeight * TextScale.Factor : double.NaN;
                ScrollViewer.SetVerticalScrollBarVisibility(Box, value ? ScrollBarVisibility.Auto : ScrollBarVisibility.Hidden);
            }
        }

        /// <param name="text">Empty for no note.</param>
        public void ShowNote(NoteKind kind, string text)
        {
            var isNew = text != _note && text.Length > 0;
            if (isNew) ScreenReader.Say(Box, text);
            _note = text;
            NotePart.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            GoodIcon.Visibility = kind == NoteKind.Good ? Visibility.Visible : Visibility.Collapsed;
            GoodText.Text = kind == NoteKind.Good ? text : "";
            HintText.Text = kind == NoteKind.Hint ? text : "";
            WrongText.Text = kind == NoteKind.Wrong ? text : "";
            AutomationProperties.SetHelpText(Box, text);
            // In a small window it would be below the part that the user sees.
            if (isNew && Box.FocusState != FocusState.Unfocused) NotePart.StartBringIntoView();
        }

        public void FocusBox()
        {
            Box.Focus(FocusState.Programmatic);
            Box.Select(Box.Text.Length, 0);
        }

        private void OnTextChanged(object sender, TextChangedEventArgs e) => Changed?.Invoke(this, EventArgs.Empty);
    }
}
