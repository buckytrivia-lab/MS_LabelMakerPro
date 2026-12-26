using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace LabelMakerPro
{
    /// <summary>Asks how long the 100 mm line is on the last test page.</summary>
    internal sealed partial class LineDialog : ContentDialog
    {
        private readonly PrintSize _size;
        private double? _line;

        private LineDialog(PrintSize size)
        {
            _size = size;
            InitializeComponent();
            if (size.IsOn)
            {
                NowText.Text = Messages.LineWithCorrection(size);
                NowText.Visibility = Visibility.Visible;
            }
            LineBox.Header = Messages.LineLength;
            LineBox.SpokenName = $"{Messages.LineTitle} {Messages.LineLength}";
            LineBox.FirstText = "";
            LineBox.MaxLength = 12;
            LineBox.Changed += (_, _) => LineBox.Error = null;
            Opened += (_, _) => LineBox.FocusBox();
        }

        /// <param name="size">The correction that is on now.</param>
        /// <returns>The length in millimetres, one that <see cref="PrintSize.After"/> can use. Null if the user has cancelled.</returns>
        public static async Task<double?> AskAsync(PrintSize size)
        {
            var dialog = new LineDialog(size);
            return await Dialogs.AskAsync(dialog) ? dialog._line : null;
        }

        private void OnOk(ContentDialog sender, ContentDialogButtonClickEventArgs args)
        {
            _line = Numbers.Read(LineBox.Text) is { } line and >= PrintSize.ShortestLine and <= PrintSize.LongestLine ? line : null;
            var error = _line is not { } length ? Messages.TypeLine
                : PrintSize.IsRight(length) || _size.After(length) is not null ? null : Messages.TooMuchToCorrect;
            if (error is null) return;

            args.Cancel = true;
            LineBox.Error = error;
            LineBox.FocusBox();
        }
    }
}
