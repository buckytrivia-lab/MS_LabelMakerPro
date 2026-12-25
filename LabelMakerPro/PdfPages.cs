using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace LabelMakerPro
{
    /// <summary>Makes a PDF with vector shapes and real text.</summary>
    public static class PdfPages
    {
        /// <summary>Writes the pages to the stream and leaves it open. It can run in the background.</summary>
        /// <param name="onPage">Called after each page, with its number.</param>
        /// <exception cref="OperationCanceledException">The user has cancelled.</exception>
        public static void Save(IEnumerable<PageDrawing> pages, Stream stream, Action<int>? onPage = null, CancellationToken cancel = default)
        {
            using var document = new PdfDocument();
            // Asks PDF programs to print at the real size. Some don't follow it.
            document.ViewerPreferences.Elements.SetName("/PrintScaling", "/None");
            // The same picture on many labels is in the file only once.
            var pictures = new Dictionary<LabelImage, XImage>();
            foreach (var drawing in pages)
            {
                cancel.ThrowIfCancellationRequested();
                var page = document.AddPage();
                page.Width = XUnit.FromMillimeter(drawing.Width);
                page.Height = XUnit.FromMillimeter(drawing.Height);
                using var graphics = XGraphics.FromPdfPage(page);
                foreach (var item in drawing.Items) Draw(graphics, item, pictures);
                onPage?.Invoke(document.PageCount);
            }
            document.Save(stream, closeStream: false);
            foreach (var picture in pictures.Values) picture.Dispose();
        }

        private static double Points(double mm) => mm * 72 / 25.4;

        private static XRect Points(MmRect box) => new(Points(box.X), Points(box.Y), Points(box.Width), Points(box.Height));

        private static XColor Colour(PageItem item) => XColor.FromArgb(item.Colour.A, item.Colour.R, item.Colour.G, item.Colour.B);

        private static XPen Pen(PageItem item, double lineWidth) => new(Colour(item), Points(lineWidth));

        private static void Draw(XGraphics graphics, PageItem item, Dictionary<LabelImage, XImage> pictures)
        {
            switch (item)
            {
                case OutlineItem { Shape: LabelShape.Round } round:
                    graphics.DrawEllipse(Pen(round, round.LineWidth), Points(round.Box));
                    break;
                case OutlineItem outline:
                    var corner = Points(outline.CornerRadius * 2);
                    graphics.DrawRoundedRectangle(Pen(outline, outline.LineWidth), Points(outline.Box),
                        new XSize(corner, corner));
                    break;
                case LineItem line:
                    graphics.DrawLine(Pen(line, line.LineWidth),
                        Points(line.X1), Points(line.Y1), Points(line.X2), Points(line.Y2));
                    break;
                case ShapeItem shape:
                    graphics.DrawPolygon(new XSolidBrush(Colour(shape)),
                        [.. shape.Points.Select(point => new XPoint(Points(point.X), Points(point.Y)))], XFillMode.Winding);
                    break;
                case TextItem text:
                    DrawText(graphics, text);
                    break;
                case PictureItem picture:
                    if (!pictures.TryGetValue(picture.Image, out var image))
                        pictures[picture.Image] = image = XImage.FromStream(picture.Image.OpenFile());
                    graphics.DrawImage(image, Points(picture.Box));
                    break;
                case BarsItem bars:
                    // One shape for all, so that no thin white lines show between boxes that touch.
                    var path = new XGraphicsPath { FillMode = XFillMode.Winding };
                    foreach (var bar in bars.Bars) path.AddRectangle(Points(bar));
                    graphics.DrawPath(new XSolidBrush(Colour(bars)), path);
                    break;
                default:
                    throw new NotSupportedException(item.GetType().Name);
            }
        }

        private static void DrawText(XGraphics graphics, TextItem text)
        {
            var brush = new XSolidBrush(Colour(text));
            if (text.Shape is { } shape)
            {
                DrawShape(graphics, text, shape, brush);
                return;
            }

            var font = LabelFont.Get(text.Size, text.Face);
            if (text.Spacing == 0)
            {
                Draw(text.Text, text.Left);
                return;
            }

            // PDFsharp has no room between letters, so each one is drawn at its own place.
            var x = text.Left;
            foreach (var letter in text.Text.EnumerateRunes().Select(rune => rune.ToString()))
            {
                Draw(letter, x);
                x += LabelFont.Measure(letter, text.Size, text.Face) + LabelFont.Millimetres(text.Size * text.Spacing);
            }

            void Draw(string letters, double left) =>
                graphics.DrawString(letters, font, brush, Points(left), Points(text.Y), XStringFormats.BaseLineLeft);
        }

        // Letters that PDFsharp can't join or shape: their outlines.
        private static void DrawShape(XGraphics graphics, TextItem text, ShapedText shape, XBrush brush)
        {
            var path = new XGraphicsPath { FillMode = XFillMode.Winding };
            foreach (var figure in shape.Figures)
            {
                path.StartFigure();
                path.AddBeziers([Place(figure.Start), .. figure.Curves.Select(Place)]);
                path.CloseFigure();
            }
            if (shape.Figures.Count > 0) graphics.DrawPath(brush, path);

            XPoint Place(MmPoint point) => new(Points(text.Left) + point.X * text.Size, Points(text.Y) + point.Y * text.Size);
        }
    }
}
