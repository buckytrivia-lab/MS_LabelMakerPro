namespace LabelMakerPro
{
    /// <summary>
    /// The correction for a printer that always makes the page smaller or larger: everything is drawn larger or smaller
    /// around the middle of the page, so that it has its real size on the paper. One for all sheets, and off at the start.
    /// </summary>
    /// <param name="Factor">1 is off. 1.031 draws everything 3.1 % larger.</param>
    public readonly record struct PrintSize(double Factor)
    {
        /// <summary>The length of the line on the test page, in millimetres.</summary>
        public const double Line = 100;

        // What the user can have measured on the line.
        public const double ShortestLine = 85;
        public const double LongestLine = 110;

        // Nobody can measure it better on paper.
        private const double LineTolerance = 0.2;

        private const double Smallest = 0.90;
        private const double Largest = 1.15;

        // Also for sums that are not exact in binary.
        private const double Rounding = 1e-9;

        public static PrintSize Off => new(1);

        public bool IsOn => Factor != 1;

        private bool IsAllowed => Factor is >= Smallest - Rounding and <= Largest + Rounding;

        /// <summary>What the user has saved.</summary>
        public static PrintSize Saved => AppSettings.Values.PrintSize is { } factor && new PrintSize(factor) is { IsAllowed: true } size ? size : Off;

        /// <returns>False if it could not be saved. Then it counts until the app closes.</returns>
        public static bool Save(PrintSize size) => size == Saved || AppSettings.Change(data => data.PrintSize = size.IsOn ? size.Factor : null);

        /// <summary>The line is 100 mm, as well as anybody can measure it.</summary>
        public static bool IsRight(double line) => Math.Abs(line - Line) <= LineTolerance + Rounding;

        /// <summary>The correction that makes the line 100 mm long.</summary>
        /// <param name="line">How long the line is on a test page that was printed with this correction.</param>
        /// <returns>Null if the correction would be too large. Off if the printer needs none any more.</returns>
        public PrintSize? After(double line)
        {
            var size = new PrintSize(Factor * Line / line);
            return !size.IsAllowed ? null : IsRight(size.Factor * Line) ? Off : size;
        }

        /// <summary>
        /// The page as it goes to the printer or into the PDF. The only place where the correction is put on a page.
        /// </summary>
        /// <remarks>
        /// "Move right" and "Move down" are in the page already, so they get larger too. The printer then makes them smaller
        /// again, and a move of 2.0 mm is 2.0 mm on the paper. The same for the bars of a barcode: on the paper they have
        /// the width that <see cref="Barcode"/> gave them.
        /// </remarks>
        public PageDrawing PutOn(PageDrawing page)
        {
            // Without a correction it is the same page, not one that was multiplied by 1.
            if (!IsOn) return page;
            var (factor, x, y) = (Factor, page.Width / 2 * (1 - Factor), page.Height / 2 * (1 - Factor));
            return page with { Items = page.Items.Select(item => item.Resize(factor).Move(x, y)).ToList() };
        }

        /// <summary>Which part of the paper something on the page comes to, after the printer has changed the size.</summary>
        public MmRect OnPaper(MmRect box, LabelSheet sheet) => new(
            sheet.PageWidth / 2 + (box.X - sheet.PageWidth / 2) / Factor, sheet.PageHeight / 2 + (box.Y - sheet.PageHeight / 2) / Factor,
            box.Width / Factor, box.Height / Factor);
    }
}
