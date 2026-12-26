using Microsoft.UI;
using Windows.UI;

namespace LabelMakerPro
{
    /// <summary>
    /// What is on one page, in millimetres. PdfPages and XamlPage draw the same page from this, so that the PDF, the
    /// printed page and the preview can't differ.
    /// </summary>
    public sealed record PageDrawing(double Width, double Height, IReadOnlyList<PageItem> Items);

    public readonly record struct MmPoint(double X, double Y);

    public abstract record PageItem
    {
        public Color Colour { get; init; } = Colors.Black;

        /// <summary>The same thing at another place.</summary>
        public abstract PageItem Move(double right, double down);

        /// <summary>The same thing larger or smaller, with its lines and letters. The top left corner of the page stays where it is.</summary>
        public abstract PageItem Resize(double factor);

        /// <summary>The place of words, a barcode or a picture. Null for what may be cut off at the edge of the paper.</summary>
        public virtual MmRect? MustBeWhole => null;
    }

    /// <summary>The edge of a label. The middle of the line is exactly on the edge.</summary>
    public sealed record OutlineItem(MmRect Box, LabelShape Shape, double CornerRadius, double LineWidth) : PageItem
    {
        public override PageItem Move(double right, double down) => this with { Box = Box.Move(right, down) };

        public override PageItem Resize(double factor) =>
            this with { Box = Box.Resize(factor), CornerRadius = CornerRadius * factor, LineWidth = LineWidth * factor };
    }

    public sealed record LineItem(double X1, double Y1, double X2, double Y2, double LineWidth) : PageItem
    {
        public override PageItem Move(double right, double down) =>
            this with { X1 = X1 + right, X2 = X2 + right, Y1 = Y1 + down, Y2 = Y2 + down };

        public override PageItem Resize(double factor) =>
            this with { X1 = X1 * factor, X2 = X2 * factor, Y1 = Y1 * factor, Y2 = Y2 * factor, LineWidth = LineWidth * factor };
    }

    /// <summary>A filled shape with straight sides. Round corners are many short sides, see <see cref="LabelPanel"/>.</summary>
    public sealed record ShapeItem(IReadOnlyList<MmPoint> Points) : PageItem
    {
        public override PageItem Move(double right, double down) =>
            this with { Points = Points.Select(point => new MmPoint(point.X + right, point.Y + down)).ToList() };

        public override PageItem Resize(double factor) =>
            this with { Points = Points.Select(point => new MmPoint(point.X * factor, point.Y * factor)).ToList() };
    }

    public enum TextSide
    {
        Left,
        Centre,
        Right,
    }

    /// <summary>One line of text. Y is the line that the letters stand on.</summary>
    /// <param name="X">The left end of the text, its middle or its right end, as <paramref name="Side"/> says.</param>
    /// <param name="Size">The font size in points.</param>
    /// <param name="Spacing">Extra room between the letters, in parts of the font size.</param>
    public sealed record TextItem(
        string Text, double X, double Y, double Size, LabelFace Face = default, TextSide Side = TextSide.Left, double Spacing = 0) : PageItem
    {
        /// <summary>In millimetres.</summary>
        public double Width => LabelFont.Measure(Text, Size, Face, Spacing);

        /// <summary>The outlines of letters that must be drawn as shapes. Null for normal text.</summary>
        public ShapedText? Shape => LabelFont.Shape(Text, Face);

        /// <summary>Where the text starts. Both outputs use it, so that a centred text can't be at two places.</summary>
        public double Left => Side switch
        {
            TextSide.Centre => X - Width / 2,
            TextSide.Right => X - Width,
            _ => X,
        };

        public override PageItem Move(double right, double down) => this with { X = X + right, Y = Y + down };

        public override PageItem Resize(double factor) => this with { X = X * factor, Y = Y * factor, Size = Size * factor };

        public override MmRect? MustBeWhole
        {
            get
            {
                var (size, height) = (LabelFont.Millimetres(Size), LabelFont.Height(Text, Face));
                return new(Left, Y - size * height.Ascent, Width, size * (height.Ascent + height.Descent));
            }
        }
    }

    /// <summary>The user's picture. The box has the shape of the picture, so nothing is stretched.</summary>
    public sealed record PictureItem(LabelImage Image, MmRect Box) : PageItem
    {
        public override PageItem Move(double right, double down) => this with { Box = Box.Move(right, down) };

        public override PageItem Resize(double factor) => this with { Box = Box.Resize(factor) };

        public override MmRect? MustBeWhole => Box;
    }

    /// <summary>Filled boxes: the bars of a barcode.</summary>
    public sealed record BarsItem(IReadOnlyList<MmRect> Bars) : PageItem
    {
        public override PageItem Move(double right, double down) => this with { Bars = Bars.Select(bar => bar.Move(right, down)).ToList() };

        public override PageItem Resize(double factor) => this with { Bars = Bars.Select(bar => bar.Resize(factor)).ToList() };

        public override MmRect? MustBeWhole
        {
            get
            {
                if (Bars.Count == 0) return null;
                var (left, top) = (Bars.Min(bar => bar.X), Bars.Min(bar => bar.Y));
                return new(left, top, Bars.Max(bar => bar.Right) - left, Bars.Max(bar => bar.Bottom) - top);
            }
        }
    }
}
