using System.Text.Json.Serialization;

namespace LabelMakerPro
{
    /// <summary>A label sheet that the user has measured. Kept in the settings file. All sizes are in millimetres.</summary>
    public sealed record OwnSize
    {
        public const int MaxNameLength = 40;
        public const int MaxLabelsInLine = 50;
        public const double SmallestLabel = 3;

        // What the user can't see or measure is not an error: sizes in inches are rounded.
        private const double Tolerance = 0.05;

        public string Id { get; init; } = "";
        public string Name { get; init; } = "";
        public PaperSize Paper { get; init; }
        public LabelShape Shape { get; init; }
        public int Across { get; init; }
        public int Down { get; init; }
        public double Width { get; init; }

        /// <summary>The same as the width if the label is round.</summary>
        public double Height { get; init; }

        public double Left { get; init; }
        public double Top { get; init; }
        public double GapAcross { get; init; }
        public double GapDown { get; init; }

        public static string NewId() => $"own-{Guid.NewGuid():N}";

        /// <summary>A sheet from the lists as the start of an own one.</summary>
        public static OwnSize From(LabelSheet sheet, string name) => new()
        {
            Id = NewId(),
            Name = name,
            Paper = sheet.Paper,
            Shape = sheet.Shape,
            Across = sheet.Columns,
            Down = sheet.Rows,
            Width = sheet.LabelWidth,
            Height = sheet.LabelHeight,
            Left = sheet.LeftMargin,
            Top = sheet.TopMargin,
            // Subtracting leaves tiny errors, such as 2.4999999999999996.
            GapAcross = Math.Round(sheet.StepAcross - sheet.LabelWidth, 6),
            GapDown = Math.Round(sheet.StepDown - sheet.LabelHeight, 6),
        };

        public LabelSheet ToSheet() => new()
        {
            Id = Id,
            OwnName = Name,
            Paper = Paper,
            Shape = Shape,
            Columns = Across,
            Rows = Down,
            LabelWidth = Width,
            LabelHeight = Shape == LabelShape.Round ? Width : Height,
            LeftMargin = Left,
            TopMargin = Top,
            StepAcross = Width + GapAcross,
            StepDown = (Shape == LabelShape.Round ? Width : Height) + GapDown,
            CornerRadius = Shape == LabelShape.Round ? 0 : 1.5,
        };

        /// <summary>How far the labels go over the right edge of the page. 0 if they fit.</summary>
        [JsonIgnore]
        public double TooWide => Over(ToSheet() is var sheet ? sheet.LeftMargin + sheet.AllWidth - sheet.PageWidth : 0);

        /// <summary>How far the labels go over the bottom edge of the page. 0 if they fit.</summary>
        [JsonIgnore]
        public double TooHigh => Over(ToSheet() is var sheet ? sheet.TopMargin + sheet.AllHeight - sheet.PageHeight : 0);

        /// <summary>The app can use it. False for what somebody has changed in the settings file by hand.</summary>
        [JsonIgnore]
        public bool IsRight =>
            Id is { Length: > 4 } && Id.StartsWith("own-", StringComparison.Ordinal)
            && Name is { Length: > 0 and <= MaxNameLength }
            && Enum.IsDefined(Paper) && Enum.IsDefined(Shape)
            && Across is > 0 and <= MaxLabelsInLine && Down is > 0 and <= MaxLabelsInLine
            && Width >= SmallestLabel && (Height >= SmallestLabel || Shape == LabelShape.Round)
            && Left >= 0 && Top >= 0 && GapAcross >= 0 && GapDown >= 0
            && TooWide == 0 && TooHigh == 0;

        /// <summary>The margins that put the labels in the middle of the page. Null if they are too large for it.</summary>
        public OwnSize? Centred()
        {
            var sheet = ToSheet();
            var (left, top) = ((sheet.PageWidth - sheet.AllWidth) / 2, (sheet.PageHeight - sheet.AllHeight) / 2);
            return left < -Tolerance / 2 || top < -Tolerance / 2
                ? null
                : this with { Left = Math.Max(0, Math.Round(left, 3)), Top = Math.Max(0, Math.Round(top, 3)) };
        }

        private static double Over(double size) => size > Tolerance ? size : 0;
    }
}
