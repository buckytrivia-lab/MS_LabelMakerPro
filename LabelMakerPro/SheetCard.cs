using Microsoft.UI.Xaml;

namespace LabelMakerPro
{
    /// <summary>A sheet in the list of the Sheet step.</summary>
    public sealed class SheetCard(LabelSheet sheet)
    {
        // Own sizes are in the units that the user has chosen, the others as on the packet.
        private readonly string _size = Messages.LabelSize(
            sheet, sheet.OwnName is null ? sheet.Paper == PaperSize.Letter : Units.AreInches);

        public LabelSheet Sheet => sheet;

        public string Title => sheet.OwnName ?? Messages.PerSheet(sheet.Count);

        public string Details => sheet.OwnName is null ? _size : $"{Messages.LabelsOnPaper(sheet)}\n{_size}";

        public string Mark => Messages.YourSize;

        public Visibility MarkVisibility => sheet.OwnName is null ? Visibility.Collapsed : Visibility.Visible;

        /// <summary>What a screen reader says.</summary>
        public override string ToString() =>
            $"{Title}, {Details.Replace("\n", ", ", StringComparison.Ordinal)}{(sheet.OwnName is null ? "" : ", " + Mark)}";
    }
}
