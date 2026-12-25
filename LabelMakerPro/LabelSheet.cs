namespace LabelMakerPro
{
    /// <summary>A place on the page in millimetres, from the top left corner of the paper.</summary>
    public readonly record struct MmRect(double X, double Y, double Width, double Height)
    {
        public double Right => X + Width;
        public double Bottom => Y + Height;
    }

    public enum LabelShape
    {
        Rectangle,
        Round,
    }

    /// <summary>A sheet of labels. All sizes are in millimetres.</summary>
    public sealed record LabelSheet
    {
        public required string Name { get; init; }
        public required double PageWidth { get; init; }
        public required double PageHeight { get; init; }
        public required double LabelWidth { get; init; }
        public required double LabelHeight { get; init; }
        public required int Columns { get; init; }
        public required int Rows { get; init; }
        public required double LeftMargin { get; init; }
        public required double TopMargin { get; init; }

        /// <summary>From the left edge of one label to the left edge of the next one.</summary>
        public required double StepAcross { get; init; }

        /// <summary>From the top edge of one label to the top edge of the one below.</summary>
        public required double StepDown { get; init; }

        public double CornerRadius { get; init; }
        public LabelShape Shape { get; init; }

        /// <summary>How many labels are on one sheet.</summary>
        public int Count => Columns * Rows;

        /// <summary>The place of a label. Number 1 is at the top left, number 2 is to the right of it.</summary>
        /// <param name="moveRight">Correction for the printer. Negative moves to the left.</param>
        /// <param name="moveDown">Correction for the printer. Negative moves up.</param>
        public MmRect GetLabel(int number, double moveRight = 0, double moveDown = 0)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(number, 1);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(number, Count);
            var (row, column) = Math.DivRem(number - 1, Columns);
            return new(LeftMargin + column * StepAcross + moveRight, TopMargin + row * StepDown + moveDown,
                LabelWidth, LabelHeight);
        }

        public static LabelSheet A4With21 { get; } = new()
        {
            Name = "A4, 21 labels",
            PageWidth = 210, PageHeight = 297,
            LabelWidth = 63.5, LabelHeight = 38.1,
            Columns = 3, Rows = 7,
            LeftMargin = 7.25, TopMargin = 15.15,
            StepAcross = 66.0, StepDown = 38.1,
            CornerRadius = 1.5,
        };

        public static LabelSheet A4With8 { get; } = new()
        {
            Name = "A4, 8 labels",
            PageWidth = 210, PageHeight = 297,
            LabelWidth = 99.1, LabelHeight = 67.7,
            Columns = 2, Rows = 4,
            LeftMargin = 4.65, TopMargin = 13.1,
            StepAcross = 101.6, StepDown = 67.7,
            CornerRadius = 1.5,
        };

        public static LabelSheet LetterWith30 { get; } = new()
        {
            Name = "US Letter, 30 labels",
            PageWidth = 215.9, PageHeight = 279.4,
            LabelWidth = 66.675, LabelHeight = 25.4,
            Columns = 3, Rows = 10,
            LeftMargin = 4.7625, TopMargin = 12.7,
            StepAcross = 69.85, StepDown = 25.4,
            CornerRadius = 1.5,
        };
    }
}
