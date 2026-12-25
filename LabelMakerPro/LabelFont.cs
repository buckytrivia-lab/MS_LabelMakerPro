using System.Collections.Concurrent;
using System.Text;
using PdfSharp.Drawing;
using PdfSharp.Fonts;

namespace LabelMakerPro
{
    /// <summary>
    /// The font of all label text, and the only place where text is measured. PdfPages and XamlPage both draw with
    /// these widths, so that lines break and stand at the same places in the PDF and on the printed page.
    /// </summary>
    public static class LabelFont
    {
        /// <summary>It is part of every Windows.</summary>
        public const string Name = "Segoe UI";

        /// <summary>Below the line that the letters stand on, in parts of the font size.</summary>
        public const double Descent = 0.23;

        // Large, because PDFsharp's result is then exact enough for every size.
        private const double MeasureSize = 100;

        private static readonly ConcurrentDictionary<(Rune Letter, bool IsBold), double> Widths = new();

        // PDFsharp finds no fonts by itself.
        static LabelFont() => GlobalFontSettings.FontResolver ??= new WindowsFonts();

        /// <summary>Millimetres from points.</summary>
        public static double Millimetres(double points) => points * 25.4 / 72;

        /// <summary>The font for PDFsharp.</summary>
        public static XFont Get(double size, bool isBold) => new(Name, size, isBold ? XFontStyleEx.Bold : XFontStyleEx.Regular);

        /// <summary>The width of one line in millimetres. Without kerning: PDFsharp doesn't have it.</summary>
        public static double Measure(string text, double size, bool isBold, double spacing = 0)
        {
            double width = 0;
            var count = 0;
            foreach (var letter in text.EnumerateRunes())
            {
                width += Widths.GetOrAdd((letter, isBold), Measure);
                count++;
            }
            return Millimetres((width + Math.Max(0, count - 1) * spacing) * size);
        }

        /// <summary>How high the letters of this text can be, in parts of the font size.</summary>
        public static double Ascent(string text)
        {
            // Accents stand on top of capital letters, and in Vietnamese two of them.
            var highest = 0.78;
            foreach (var letter in text)
            {
                if (letter is >= '\u1e00' and <= '\u1eff') return 1.08;
                if (letter > '~') highest = 0.97;
            }
            return highest;
        }

        /// <summary>From one line to the next, in parts of the font size.</summary>
        public static double LineStep(double ascent) => Math.Max(1.22, ascent + Descent);

        private static double Measure((Rune Letter, bool IsBold) key)
        {
            using var context = XGraphics.CreateMeasureContext(new XSize(1000, 1000), XGraphicsUnit.Point, XPageDirection.Downwards);
            return context.MeasureString(key.Letter.ToString(), Get(MeasureSize, key.IsBold)).Width / MeasureSize;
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
