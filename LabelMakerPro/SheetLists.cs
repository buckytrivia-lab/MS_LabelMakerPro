namespace LabelMakerPro
{
    /// <summary>
    /// The label sheets that the app knows, the most used ones first. NOTES.md says where the measurements were
    /// checked. Never change an Id: the settings file has it.
    /// </summary>
    public static class SheetLists
    {
        // Only for the pictures: a guess.
        private const double Corner = 1.5;

        public static IReadOnlyList<LabelSheet> A4 { get; } = new List<LabelSheet>
        {
            // Columns, rows, label width and height, left and top margin, step across and down. In mm.
            OnA4(3, 7, 63.5, 38.1, 7.25, 15.15, 66, 38.1),
            OnA4(3, 8, 63.5, 33.9, 7.25, 12.9, 66, 33.9),
            OnA4(2, 7, 99.1, 38.1, 4.65, 15.15, 101.6, 38.1),
            OnA4(3, 4, 63.5, 72, 7.25, 4.5, 66, 72),
            OnA4(2, 4, 99.1, 67.7, 4.65, 13.1, 101.6, 67.7),
            OnA4(5, 13, 38.1, 21.2, 4.75, 10.7, 40.6, 21.2),
            OnA4(1, 1, 210, 297, 0, 0, 210, 297) with { CornerRadius = 0 },
            OnA4(1, 2, 199.6, 143.5, 5.2, 5, 199.6, 143.5),
            OnA4(2, 2, 99.1, 139, 4.65, 9.5, 101.6, 139),
            OnA4(2, 3, 99.1, 93.1, 4.65, 8.85, 101.6, 93.1),
            OnA4(2, 5, 99.1, 57, 4.65, 6, 101.6, 57),
            OnA4(2, 8, 99.1, 33.9, 4.65, 12.9, 101.6, 33.9),
            OnA4(3, 6, 63.5, 46.6, 7.25, 8.7, 66, 46.6),
            Round(OnA4(3, 4, 63.5, 63.5, 5.25, 14.75, 68, 68)),
            Round(OnA4(3, 5, 51, 51, 26.5, 17, 53, 53)),
            Round(OnA4(4, 6, 40, 40, 16, 13.5, 46, 46)),
            Round(OnA4(5, 7, 37, 37, 8.5, 13, 39, 39)),
        };

        public static IReadOnlyList<LabelSheet> Letter { get; } = new List<LabelSheet>
        {
            // The same, in inches.
            OnLetter(3, 10, 2.625, 1, 0.1875, 0.5, 2.75, 1),
            OnLetter(2, 5, 4, 2, 0.15625, 0.5, 4.1875, 2),
            OnLetter(2, 10, 4, 1, 0.15625, 0.5, 4.1875, 1),
            OnLetter(4, 20, 1.75, 0.5, 0.28125, 0.5, 2.0625, 0.5),
            OnLetter(2, 7, 4, 4 / 3.0, 0.15625, 0.8333, 4.1875, 4 / 3.0),
            OnLetter(2, 3, 4, 10 / 3.0, 0.15625, 0.5, 4.1875, 10 / 3.0),
            OnLetter(1, 1, 8.5, 11, 0, 0, 8.5, 11) with { CornerRadius = 0 },
            Round(OnLetter(4, 5, 1.5, 1.5, 0.5, 0.75, 2, 2)),
        };

        public static IReadOnlyList<LabelSheet> Of(PaperSize paper) => paper == PaperSize.A4 ? A4 : Letter;

        private static LabelSheet OnA4(
            int columns, int rows, double width, double height, double left, double top, double across, double down) => new()
            {
                Id = $"a4-{columns * rows}",
                Paper = PaperSize.A4,
                Columns = columns, Rows = rows,
                LabelWidth = width, LabelHeight = height,
                LeftMargin = left, TopMargin = top,
                StepAcross = across, StepDown = down,
                CornerRadius = Corner,
            };

        private static LabelSheet OnLetter(
            int columns, int rows, double width, double height, double left, double top, double across, double down) =>
            OnA4(columns, rows, width * 25.4, height * 25.4, left * 25.4, top * 25.4, across * 25.4, down * 25.4) with
            {
                Id = $"letter-{columns * rows}",
                Paper = PaperSize.Letter,
            };

        private static LabelSheet Round(LabelSheet sheet) =>
            sheet with { Id = sheet.Id + "-round", Shape = LabelShape.Round, CornerRadius = 0 };
    }
}
