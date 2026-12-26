namespace LabelMakerPro
{
    /// <summary>
    /// Labels on one sheet or more: one label a number of times, or one for each row of a list, with the copies of a row one
    /// after the other. It makes the pages for the preview, the printer and the PDF, so they can't differ. Nothing in it
    /// changes, so a PDF can be made from it in the background.
    /// </summary>
    /// <param name="Labels">What is printed on each different label, from its top left corner.</param>
    /// <param name="First">The first empty label of the first sheet. The labels before it are used already.</param>
    /// <param name="Copies">How many of each.</param>
    /// <param name="Move">The correction for the printer.</param>
    public sealed record LabelJob(
        LabelSheet Sheet, IReadOnlyList<IReadOnlyList<PageItem>> Labels, int First, int Copies, SheetMove Move, bool HasOutlines)
    {
        public const int MostLabels = 2000;

        // In millimetres. Wide enough to cut along, and not black: it stays on the label if the cut is not exact.
        private const double OutlineWidth = 0.2;

        /// <summary>How many labels, on all sheets together.</summary>
        public int Count => Labels.Count * Copies;

        public int PageCount => (First - 1 + Count + Sheet.Count - 1) / Sheet.Count;

        /// <summary>The first and the last label that are printed on a page.</summary>
        /// <param name="page">From 1.</param>
        public (int From, int To) LabelsOn(int page) =>
            (page == 1 ? First : 1, Math.Min(Sheet.Count, First - 1 + Count - (page - 1) * Sheet.Count));

        /// <summary>Which of the labels is at a place.</summary>
        private int IndexAt(int page, int number) => ((page - 1) * Sheet.Count + number - First) / Copies;

        /// <param name="page">From 1.</param>
        public PageDrawing GetPage(int page)
        {
            var items = new List<PageItem>();
            var (from, to) = LabelsOn(page);
            for (var number = from; number <= to; number++)
            {
                var place = Sheet.GetLabel(number, Move.Right, Move.Down);
                items.AddRange(Labels[IndexAt(page, number)].Select(item => item.Move(place.X, place.Y)));
                if (HasOutlines) items.Add(Outline(Sheet, place) with { Colour = LabelColours.Outline });
            }
            return new(Sheet.PageWidth, Sheet.PageHeight, items);
        }

        /// <summary>The line around a label, for paper that is cut by hand and for the test page.</summary>
        public static OutlineItem Outline(LabelSheet sheet, MmRect place) => new(place, sheet.Shape, sheet.CornerRadius, OutlineWidth);

        /// <summary>The move puts a part of the labels off the paper.</summary>
        public bool IsOverEdge => IsOutside(Sheet.Page);

        /// <summary>The size correction makes the page so large that a part of the labels is not on it any more.</summary>
        public bool IsTooLargeWith(PrintSize size) => size.Factor > 1 && IsOutside(size.OnPaper(Sheet.Page, Sheet));

        private bool IsOutside(MmRect room) => Places().Any(place => !IsInside(place, room));

        // How far from the side of the paper a label has to start, so that no printer cuts its colours there. In millimetres.
        private const double SafeSide = 6;

        /// <summary>A coloured part, a picture or a border is so near the side of the paper that many printers can't reach all of it.</summary>
        public bool HasColourAtSide
        {
            get
            {
                return IsAnyPart(ColouredBox, part => part.X < SafeSide || part.Right > Sheet.PageWidth - SafeSide);
            }
        }

        // White is not missed at the side.
        private static MmRect? ColouredBox(PageItem item) => item switch
        {
            PictureItem picture => picture.Box,
            _ when item.Colour == LabelColours.Paper => null,
            OutlineItem border => border.Box,
            ShapeItem { Points.Count: > 0 } shape => Around(shape.Points),
            _ => null,
        };

        private static MmRect Around(IReadOnlyList<MmPoint> points)
        {
            var (left, top) = (points.Min(point => point.X), points.Min(point => point.Y));
            return new(left, top, points.Max(point => point.X) - left, points.Max(point => point.Y) - top);
        }

        /// <summary>Words, a barcode or a picture are where the printer can't print.</summary>
        /// <param name="printable">The part of the paper that the printer can reach.</param>
        public bool IsCutBy(MmRect printable) => IsAnyPart(item => item.MustBeWhole, part => !IsInside(part, printable));

        // Every label at every place where it is printed. A row of a list can be at the side of the paper only once.
        private bool IsAnyPart(Func<PageItem, MmRect?> boxOf, Func<MmRect, bool> isWrong)
        {
            var parts = Labels.Select(label => label.Select(boxOf).OfType<MmRect>().ToList()).ToList();
            var isOneLabel = Labels.Count == 1;
            return Enumerable.Range(1, isOneLabel ? Math.Min(PageCount, 2) : PageCount).Any(page =>
            {
                var (from, to) = LabelsOn(page);
                return Enumerable.Range(from, to - from + 1).Any(number =>
                {
                    var place = Sheet.GetLabel(number, Move.Right, Move.Down);
                    return parts[IndexAt(page, number)].Any(part => isWrong(part.Move(place.X, place.Y)));
                });
            });
        }

        // Every place where a label is printed, once.
        private IEnumerable<MmRect> Places() => Enumerable.Range(1, Math.Min(PageCount, 2)).SelectMany(page =>
        {
            var (from, to) = LabelsOn(page);
            return Enumerable.Range(from, to - from + 1).Select(number => Sheet.GetLabel(number, Move.Right, Move.Down));
        });

        // What nobody can see is not an error: sizes in inches are rounded.
        private static bool IsInside(MmRect box, MmRect room)
        {
            const double tolerance = 0.05;
            return box.X >= room.X - tolerance && box.Y >= room.Y - tolerance
                && box.Right <= room.Right + tolerance && box.Bottom <= room.Bottom + tolerance;
        }
    }

    /// <summary>How far the printing is moved, in millimetres. Kept for each sheet: printers and packets differ.</summary>
    /// <param name="Right">Negative is to the left.</param>
    /// <param name="Down">Negative is up.</param>
    public readonly record struct SheetMove(double Right, double Down)
    {
        /// <summary>In both directions.</summary>
        public const double Most = 10;

        private bool IsRight => Math.Abs(Right) <= Most && Math.Abs(Down) <= Most;

        /// <summary>The move that the user has saved for this sheet.</summary>
        public static SheetMove Of(LabelSheet sheet) =>
            AppSettings.Values.Moves?.GetValueOrDefault(sheet.Id) is { IsRight: true } move ? move : default;

        /// <returns>False if it could not be saved. Then it counts until the app closes.</returns>
        public static bool Save(LabelSheet sheet, SheetMove move) => move == Of(sheet) || AppSettings.Change(data =>
        {
            data.Moves ??= [];
            if (move == default) data.Moves.Remove(sheet.Id);
            else data.Moves[sheet.Id] = move;
        });
    }
}
