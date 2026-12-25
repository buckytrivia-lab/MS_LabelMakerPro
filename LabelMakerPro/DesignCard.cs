namespace LabelMakerPro
{
    /// <summary>A design in the list of the Design step, with its picture.</summary>
    public sealed class DesignCard(LabelDesign design)
    {
        // The most used label. The jar label is for round ones, and on a small one its words can be read here.
        private static readonly LabelSheet Usual = SheetLists.A4[0];
        private static readonly LabelSheet Round = SheetLists.A4.Last(sheet => sheet.Shape == LabelShape.Round);

        public LabelDesign Design => design;

        public string Name => design.Name;

        public DrawnLabel Label { get; } = LabelLayout.Make(
            design, new(), LabelLook.Original, design.Kind == DesignKind.RoundJar ? Round : Usual, LabelView.Sample);

        /// <summary>What a screen reader says.</summary>
        public override string ToString() => Name;
    }
}
