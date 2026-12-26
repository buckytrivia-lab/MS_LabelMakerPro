using Microsoft.UI.Xaml;

namespace LabelMakerPro
{
    /// <summary>A sheet in the list of the Sheet step.</summary>
    /// <param name="isFromLabel">Only the saved label that is open has this sheet.</param>
    public sealed class SheetCard(LabelSheet sheet, bool isFromLabel)
    {
        private readonly string _size = Messages.LabelSize(sheet);

        public LabelSheet Sheet => sheet;

        public string Title => sheet.OwnName ?? Messages.PerSheet(sheet.Count);

        public string Details => sheet.OwnName is null ? _size : $"{Messages.LabelsOnPaper(sheet)}\n{_size}";

        public string Mark => isFromLabel ? Messages.SizeOfLabel : Messages.YourSize;

        public Visibility MarkVisibility => sheet.OwnName is null && !isFromLabel ? Visibility.Collapsed : Visibility.Visible;

        /// <summary>What a screen reader says.</summary>
        public override string ToString() =>
            $"{Title}, {Details.Replace("\n", ", ", StringComparison.Ordinal)}{(MarkVisibility == Visibility.Collapsed ? "" : ", " + Mark)}";
    }
}
