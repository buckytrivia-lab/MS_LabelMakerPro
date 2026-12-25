namespace LabelMakerPro
{
    /// <summary>
    /// What is on one page, in millimetres. PdfPages and XamlPage draw the same page from this, so that the PDF and
    /// the printed page can't differ.
    /// </summary>
    public sealed record PageDrawing(double Width, double Height, IReadOnlyList<PageItem> Items);

    public abstract record PageItem;

    /// <summary>The edge of a label. The middle of the line is exactly on the edge.</summary>
    public sealed record OutlineItem(MmRect Box, LabelShape Shape, double CornerRadius, double LineWidth) : PageItem;

    public sealed record LineItem(double X1, double Y1, double X2, double Y2, double LineWidth) : PageItem;

    /// <summary>One line of text. Y is the line that the letters stand on.</summary>
    /// <param name="X">The left end of the text, or its middle if IsCentred.</param>
    /// <param name="Size">The font size in points.</param>
    public sealed record TextItem(string Text, double X, double Y, double Size, bool IsBold = false, bool IsCentred = false) : PageItem;

    /// <summary>Filled black boxes: the bars of a barcode.</summary>
    public sealed record BarsItem(IReadOnlyList<MmRect> Bars) : PageItem;
}
