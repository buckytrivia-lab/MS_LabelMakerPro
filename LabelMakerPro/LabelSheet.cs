using System.Text.Json.Serialization;

namespace LabelMakerPro
{
    /// <summary>A place on the page in millimetres, from the top left corner of the paper.</summary>
    public readonly record struct MmRect(double X, double Y, double Width, double Height)
    {
        public double Right => X + Width;
        public double Bottom => Y + Height;

        public MmRect Move(double right, double down) => this with { X = X + right, Y = Y + down };

        /// <summary>Larger or smaller, around the top left corner of the page.</summary>
        public MmRect Resize(double factor) => new(X * factor, Y * factor, Width * factor, Height * factor);
    }

    public enum LabelShape
    {
        Rectangle,
        Round,
    }

    public enum PaperSize
    {
        A4,
        Letter,
    }

    /// <summary>A sheet of labels. All sizes are in millimetres.</summary>
    public sealed record LabelSheet
    {
        // Not public: XAML would try to make one without its sizes.
        [JsonConstructor]
        internal LabelSheet()
        {
        }

        /// <summary>Never changes, because the settings file and saved labels have it: "a4-21", "letter-30" or "own-" and a code.</summary>
        public required string Id { get; init; }

        public required PaperSize Paper { get; init; }

        /// <summary>The user's name for a sheet of their own. Null for the sheets in <see cref="SheetLists"/>.</summary>
        public string? OwnName { get; init; }

        public double PageWidth => Paper == PaperSize.A4 ? 210 : 8.5 * 25.4;
        public double PageHeight => Paper == PaperSize.A4 ? 297 : 11 * 25.4;

        /// <summary>The whole paper.</summary>
        internal MmRect Page => new(0, 0, PageWidth, PageHeight);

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

        /// <summary>From the left edge of the first label to the right edge of the last one.</summary>
        public double AllWidth => (Columns - 1) * StepAcross + LabelWidth;

        /// <summary>From the top edge of the first label to the bottom edge of the last one.</summary>
        public double AllHeight => (Rows - 1) * StepDown + LabelHeight;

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
    }
}
