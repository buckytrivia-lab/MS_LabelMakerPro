using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf;

namespace LabelMakerPro
{
    /// <summary>Makes a PDF with vector shapes and real text.</summary>
    public static class PdfPages
    {
        /// <summary>The font of all label text. It is part of every Windows. XamlPage uses it too.</summary>
        public const string FontName = "Segoe UI";

        // PDFsharp finds no fonts by itself.
        static PdfPages() => GlobalFontSettings.FontResolver ??= new WindowsFonts();

        /// <summary>Writes the pages to the stream and leaves it open.</summary>
        public static void Save(IEnumerable<PageDrawing> pages, Stream stream)
        {
            using var document = new PdfDocument();
            // Asks PDF programs to print at the real size. Some don't follow it.
            document.ViewerPreferences.Elements.SetName("/PrintScaling", "/None");
            foreach (var drawing in pages)
            {
                var page = document.AddPage();
                page.Width = XUnit.FromMillimeter(drawing.Width);
                page.Height = XUnit.FromMillimeter(drawing.Height);
                using var graphics = XGraphics.FromPdfPage(page);
                foreach (var item in drawing.Items) Draw(graphics, item);
            }
            document.Save(stream, closeStream: false);
        }

        private static double Points(double mm) => mm * 72 / 25.4;

        private static XRect Points(MmRect box) => new(Points(box.X), Points(box.Y), Points(box.Width), Points(box.Height));

        private static void Draw(XGraphics graphics, PageItem item)
        {
            switch (item)
            {
                case OutlineItem { Shape: LabelShape.Round } round:
                    graphics.DrawEllipse(new XPen(XColors.Black, Points(round.LineWidth)), Points(round.Box));
                    break;
                case OutlineItem outline:
                    var corner = Points(outline.CornerRadius * 2);
                    graphics.DrawRoundedRectangle(new XPen(XColors.Black, Points(outline.LineWidth)), Points(outline.Box),
                        new XSize(corner, corner));
                    break;
                case LineItem line:
                    graphics.DrawLine(new XPen(XColors.Black, Points(line.LineWidth)),
                        Points(line.X1), Points(line.Y1), Points(line.X2), Points(line.Y2));
                    break;
                case TextItem text:
                    var font = new XFont(FontName, text.Size, text.IsBold ? XFontStyleEx.Bold : XFontStyleEx.Regular);
                    graphics.DrawString(text.Text, font, XBrushes.Black, Points(text.X), Points(text.Y),
                        text.IsCentred ? XStringFormats.BaseLineCenter : XStringFormats.BaseLineLeft);
                    break;
                case BarsItem bars:
                    // One shape for all, so that no thin white lines show between boxes that touch.
                    var path = new XGraphicsPath { FillMode = XFillMode.Winding };
                    foreach (var bar in bars.Bars) path.AddRectangle(Points(bar));
                    graphics.DrawPath(XBrushes.Black, path);
                    break;
                default:
                    throw new NotSupportedException(item.GetType().Name);
            }
        }

        // Takes the fonts from Windows. The PDF gets only the letters that it uses.
        private sealed class WindowsFonts : IFontResolver
        {
            private const string Regular = "segoeui.ttf";
            private const string Bold = "segoeuib.ttf";

            public FontResolverInfo ResolveTypeface(string familyName, bool isBold, bool isItalic) => new(isBold ? Bold : Regular);

            public byte[] GetFont(string faceName) =>
                File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), faceName));
        }
    }
}
