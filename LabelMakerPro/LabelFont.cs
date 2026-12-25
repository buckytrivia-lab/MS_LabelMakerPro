using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using PdfSharp.Drawing;
using PdfSharp.Fonts;

namespace LabelMakerPro
{
    /// <summary>Chinese, Japanese and Korean share characters, but write some of them in another way.</summary>
    public enum HanStyle
    {
        Chinese,
        Traditional,
        Japanese,
        Korean,
    }

    /// <summary>With which letters a line is drawn. The default is plain Segoe UI.</summary>
    /// <param name="Font">Null for the usual font.</param>
    /// <param name="IsShaped">The line has letters that PDFsharp can't draw: all outputs draw its outlines, from <see cref="LetterShapes"/>.</param>
    /// <param name="IsRightToLeft">The line starts on the right. Always together with <paramref name="IsShaped"/>.</param>
    public readonly record struct LabelFace(
        string? Font = null, bool IsBold = false, bool IsItalic = false, HanStyle Han = HanStyle.Chinese,
        bool IsShaped = false, bool IsRightToLeft = false)
    {
        public string Name => Font ?? LabelFont.Default;
    }

    /// <summary>
    /// The fonts of all label text, and the only place where text is measured. PdfPages and XamlPage both draw with
    /// these widths, so that lines break and stand at the same places in the PDF and on the printed page.
    /// </summary>
    public static class LabelFont
    {
        /// <summary>It is part of every Windows.</summary>
        public const string Default = "Segoe UI";

        // Large, because PDFsharp's result is then exact enough for every size.
        private const double MeasureSize = 100;

        // Fonts that come with Windows or Office. All have their own bold and italic letters: made-up ones differ in the outputs.
        private static readonly string[] Common =
        [
            Default, "Arial", "Calibri", "Comic Sans MS", "Courier New", "Georgia", "Palatino Linotype", "Times New Roman",
            "Trebuchet MS", "Verdana",
        ];

        private static readonly ConcurrentDictionary<(Rune Letter, LabelFace Face), double> Widths = new();
        private static readonly ConcurrentDictionary<(LabelFace Face, int Kind), (double Top, double Bottom)> Heights = new();
        private static readonly Lazy<IReadOnlyList<string>> Usable = new(() => Common.Where(LetterShapes.IsUsable).ToList());

        // PDFsharp finds no fonts by itself.
        static LabelFont() => GlobalFontSettings.FontResolver ??= new WindowsFonts();

        /// <summary>The fonts that the user can choose: they are on this PC and their licence settings allow them in a PDF.</summary>
        public static IReadOnlyList<string> Choices => Usable.Value;

        /// <summary>Millimetres from points.</summary>
        public static double Millimetres(double points) => points * 25.4 / 72;

        /// <summary>The font for PDFsharp.</summary>
        public static XFont Get(double size, LabelFace face) => new(face.Name, size,
            (face.IsBold ? XFontStyleEx.Bold : XFontStyleEx.Regular) | (face.IsItalic ? XFontStyleEx.Italic : XFontStyleEx.Regular));

        /// <summary>The same face, set up for the letters of this line.</summary>
        public static LabelFace For(string line, LabelFace face)
        {
            var isRightToLeft = IsRightToLeft(line) == true;
            var isShaped = isRightToLeft || !line.All(IsSimple) || !LetterShapes.HasLetters(face, line);
            return face with { IsShaped = isShaped, IsRightToLeft = isRightToLeft };
        }

        /// <summary>The outlines of a line. Null if it can be drawn as text.</summary>
        public static ShapedText? Shape(string text, LabelFace face) => face.IsShaped ? LetterShapes.Make(text, face) : null;

        /// <summary>The width of one line in millimetres. Without kerning: PDFsharp doesn't have it.</summary>
        /// <param name="spacing">Not used for shaped lines: it would tear joined letters apart.</param>
        public static double Measure(string text, double size, LabelFace face, double spacing = 0)
        {
            if (Shape(text, face) is { } shape) return Millimetres(shape.Width * size);

            double width = 0;
            var count = 0;
            foreach (var letter in text.EnumerateRunes())
            {
                width += Widths.GetOrAdd((letter, face), Measure);
                count++;
            }
            return Millimetres((width + Math.Max(0, count - 1) * spacing) * size);
        }

        /// <summary>How far the letters of this text can be above and below the line that they stand on, in parts of the font size.</summary>
        public static (double Ascent, double Descent) Height(string text, LabelFace face)
        {
            // Accents stand on top of capital letters, and in Vietnamese two of them.
            var kind = 0;
            foreach (var letter in text)
            {
                if (letter is >= '\u1e00' and <= '\u1eff') kind = 2;
                else if (letter > '~') kind = Math.Max(kind, 1);
            }
            // A shaped line can mix languages. Its own letters say the rest.
            if (Shape(text, face) is not { } shape) return Heights.GetOrAdd((face, kind), GetHeight);
            return (Math.Max(0.78, shape.Top + 0.01), Math.Max(0.23, shape.Bottom + 0.01));
        }

        /// <summary>From one line to the next, in parts of the font size.</summary>
        public static double LineStep(double ascent, double descent) => Math.Max(1.22, ascent + descent);

        /// <summary>The direction of the first letter that has one. Null if there is none, as in "12.50".</summary>
        public static bool? IsRightToLeft(string text)
        {
            foreach (var letter in text)
            {
                if (!char.IsLetter(letter)) continue;
                return letter is >= '\u0590' and <= '\u08ff' or >= '\ufb1d' and <= '\ufdff' or >= '\ufe70' and <= '\ufeff';
            }
            return null;
        }

        /// <summary>Chinese and Japanese have no spaces: a line can end after nearly every character.</summary>
        public static bool CanBreakBetween(char before, char after) =>
            (IsWide(before) || IsWide(after)) && !NotAtStart.Contains(after) && !NotAtEnd.Contains(before)
            && !char.IsLowSurrogate(after) && before != ' ' && after != ' '
            && CharUnicodeInfo.GetUnicodeCategory(after) is not (UnicodeCategory.NonSpacingMark or UnicodeCategory.Format);

        private const string NotAtStart = "、。，．・）」』】〉》〕！？：；ーぁぃぅぇぉっゃゅょゎァィゥェォッャュョヮ々)]}!?,.:;%’”…";
        private const string NotAtEnd = "（「『【〈《〔([{$£¥￥€‘“";

        private static bool IsWide(char letter) =>
            letter is >= '\u2e80' and <= '\u9fff' or >= '\uf900' and <= '\ufaff' or >= '\uff00' and <= '\uffef' or >= '\ud840' and <= '\ud88f';

        // One char, one picture, side by side: Latin, Greek and Cyrillic letters, punctuation and common signs.
        private static bool IsSimple(char letter) => letter is
            >= ' ' and <= '~' or >= '\u00a0' and < '\u0300' or >= '\u0370' and < '\u0483' or >= '\u048a' and < '\u0590'
            or >= '\u1e00' and < '\u2000' or >= '\u2010' and <= '\u2027' or >= '\u2030' and <= '\u205e' or >= '\u2070' and < '\u20d0'
            or >= '\u2100' and <= '\u23ff' or >= '\u2500' and <= '\u25ff';

        // From real letters: the numbers in the font files are for line distances and too large.
        private static (double Ascent, double Descent) GetHeight((LabelFace Face, int Kind) key)
        {
            var (ascent, descent) = key.Kind switch { 2 => (1.08, 0.23), 1 => (0.97, 0.23), _ => (0.78, 0.23) };
            // The usual font, and never less than that: then lines stay where they are when another font is chosen.
            var letters = key.Kind switch
            {
                2 => "ẤỆỖỘgjpqy",
                1 => "ÅÄÊÉÑŐŽČĞΆЙЁÇĄŞщцgjpqy",
                _ => "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789$&",
            };
            var shape = LetterShapes.Make(letters, key.Face);
            return key.Face.Font is null or Default ? (ascent, descent) : (Math.Max(ascent, shape.Top + 0.005), Math.Max(descent, shape.Bottom + 0.005));
        }

        private static double Measure((Rune Letter, LabelFace Face) key)
        {
            using var context = XGraphics.CreateMeasureContext(new XSize(1000, 1000), XGraphicsUnit.Point, XPageDirection.Downwards);
            return context.MeasureString(key.Letter.ToString(), Get(MeasureSize, key.Face)).Width / MeasureSize;
        }

        // Takes the fonts from Windows. The PDF gets only the letters that it uses.
        private sealed class WindowsFonts : IFontResolver
        {
            public FontResolverInfo ResolveTypeface(string familyName, bool isBold, bool isItalic) =>
                new($"{familyName}|{(isBold ? "b" : "")}{(isItalic ? "i" : "")}");

            public byte[] GetFont(string faceName)
            {
                var parts = faceName.Split('|');
                return LetterShapes.GetFile(parts[0], parts[1].Contains('b'), parts[1].Contains('i'));
            }
        }
    }
}
