using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace LabelMakerPro
{
    /// <summary>Says which print size to choose, before the print window or the save window. Use it through <see cref="PrintReminder"/>.</summary>
    internal sealed partial class PrintSizeDialog : ContentDialog
    {
        private Button? _continue;
        private bool _hasFocus;

        private PrintSizeDialog(PrintSize size, PaperSize paper)
        {
            InitializeComponent();
            UsualPart.Visibility = size.IsOn ? Visibility.Collapsed : Visibility.Visible;
            CorrectedPart.Visibility = size.IsOn ? Visibility.Visible : Visibility.Collapsed;
            CustomText.Text = Messages.OnlyCustom(paper);
            CorrectionText.Text = size.IsOn ? Messages.SizeIsCorrected(size) : "";
            // Windows chooses the box first. A Space that was meant for the button before would tick it.
            GettingFocus += (_, args) =>
                _hasFocus = _hasFocus || args.NewFocusedElement == _continue || _continue is not null && args.TrySetNewFocusedElement(_continue);
        }

        /// <returns>False for Cancel and Esc. Then the box "Don't show this again" doesn't count either.</returns>
        public static async Task<bool> AskAsync(PrintSize size, PaperSize paper)
        {
            var dialog = new PrintSizeDialog(size, paper);
            if (!await Dialogs.AskAsync(dialog)) return false;
            if (dialog.HideBox.IsChecked == true) PrintReminder.Choose(false);
            return true;
        }

        protected override void OnApplyTemplate()
        {
            base.OnApplyTemplate();
            _continue = GetTemplateChild("PrimaryButton") as Button;
        }
    }
}
