using System.Globalization;
using System.Runtime.InteropServices;

namespace LabelMakerPro
{
    /// <summary>One closed line of a letter: a start, and then three points for each curve. In parts of the font size.</summary>
    public sealed record LetterFigure(MmPoint Start, List<MmPoint> Curves);

    /// <summary>
    /// A line of text as Windows shapes it: Hindi and Telugu signs in their places, Arabic letters joined and from right to
    /// left. All sizes are in parts of the font size, from the left end of the line that the letters stand on; down is positive.
    /// </summary>
    /// <param name="LetterWidths">For each char, in the order of the text.</param>
    /// <param name="IsMissing">No font on this PC has some of the letters.</param>
    /// <param name="OtherFont">The first font that was used for letters that the chosen one doesn't have. Null if there is none.</param>
    public sealed record ShapedText(
        double Width, double Top, double Bottom, IReadOnlyList<double> LetterWidths, IReadOnlyList<LetterFigure> Figures,
        bool IsMissing, string? OtherFont);

    /// <summary>
    /// Gets the outlines of letters from Windows (GDI and Uniscribe). PDFsharp can't join or shape letters, so all outputs
    /// draw the same outlines for these languages, and can't differ.
    /// </summary>
    internal static class LetterShapes
    {
        // The letters are drawn this large, so that whole numbers are exact enough.
        private const int DrawSize = 2048;
        private const int MostKept = 2000;

        private const int OutOfMemory = unchecked((int)0x8007000E);

        // After the chosen font. The fonts for Chinese characters are added in the order of the language.
        private static readonly string[] First =
            [LabelFont.Default, "Nirmala UI", "Leelawadee UI", "Ebrima", "Gadugi", "Myanmar Text"];
        private static readonly string[] Last =
        [
            "Segoe UI Symbol", "Segoe UI Emoji", "Segoe UI Historic",
            "Microsoft Himalaya", "Mongolian Baiti", "Microsoft Yi Baiti", "Microsoft Tai Le", "Microsoft New Tai Lue",
            "Microsoft PhagsPa", "Javanese Text", "Sylfaen", "MV Boli", "Cambria Math", "SimSun-ExtB", "Sans Serif Collection",
        ];

        private static readonly object Turn = new();
        private static readonly Dictionary<(string Name, bool IsBold, bool IsItalic), Font> Fonts = [];
        private static readonly Dictionary<(string Text, LabelFace Face), ShapedText> Kept = [];
        private static readonly nint Canvas = MakeCanvas();

        /// <summary>Is the font on this PC, and may a PDF have a part of it inside?</summary>
        public static bool IsUsable(string name)
        {
            lock (Turn)
            {
                foreach (var (isBold, isItalic) in new[] { (false, false), (true, false), (false, true), (true, true) })
                {
                    var font = Get(name, isBold, isItalic);
                    if (!font.IsThere || !font.IsAllowed) return false;
                }
                return true;
            }
        }

        /// <summary>The whole font file.</summary>
        public static byte[] GetFile(string name, bool isBold, bool isItalic)
        {
            lock (Turn)
            {
                Get(name, isBold, isItalic).Select();
                var size = GetFontData(Canvas, 0, 0, null, 0);
                if (size is 0 or uint.MaxValue) throw new FileNotFoundException("Font");
                var data = new byte[size];
                GetFontData(Canvas, 0, 0, data, size);
                return data;
            }
        }

        /// <summary>Does this font have all the letters? Only for letters of one char.</summary>
        public static bool HasLetters(LabelFace face, string letters)
        {
            if (letters.Length == 0) return true;
            lock (Turn)
            {
                Get(face.Name, face.IsBold, face.IsItalic).Select();
                var glyphs = new ushort[letters.Length];
                GetGlyphIndices(Canvas, letters, letters.Length, glyphs, 1);
                return !glyphs.Contains((ushort)0xffff);
            }
        }

        public static ShapedText Make(string text, LabelFace face)
        {
            lock (Turn)
            {
                if (Kept.TryGetValue((text, face), out var kept)) return kept;
                // Every letter that is typed makes new lines.
                if (Kept.Count >= MostKept) Kept.Clear();
                return Kept[(text, face)] = Shape(text, face);
            }
        }

        // ---- Shaping ----

        // Some letters that belong together: one font, one direction.
        private sealed record Run(int Start, int Length, Analysis Analysis, Font Font, Glyphs Glyphs, bool IsMissing);

        private sealed record Glyphs(ushort[] Codes, int[] Widths, Offset[] Offsets, int[] LetterWidths);

        private static ShapedText Shape(string text, LabelFace face)
        {
            var widths = new double[text.Length];
            if (text.Length == 0) return new(0, 0, 0, widths, [], false, null);

            var runs = new List<Run>();
            foreach (var (start, length, analysis) in GetItems(text, face.IsRightToLeft)) AddRuns(runs, text, start, length, analysis, face);

            // From the order of the letters to their places from left to right.
            var order = new int[runs.Count];
            Check(ScriptLayout(runs.Count, [.. runs.Select(run => run.Analysis.Level)], order, null));

            var figures = new List<LetterFigure>();
            double top = 0, bottom = 0;
            long x = 0;
            var isMissing = false;
            string? other = null;
            foreach (var run in order.Select(index => runs[index]))
            {
                var isDrawn = TryAddFigures(figures, run, (double)x / DrawSize, ref top, ref bottom) && !run.IsMissing;
                if (!isDrawn) isMissing = true;
                else if (run.Font.Name != face.Name) other ??= run.Font.Name;
                for (var i = 0; i < run.Length; i++) widths[run.Start + i] = (double)run.Glyphs.LetterWidths[i] / DrawSize;
                x += run.Glyphs.Widths.Sum();
            }
            return new((double)x / DrawSize, -top, bottom, widths, figures, isMissing, other);
        }

        private static List<(int Start, int Length, Analysis Analysis)> GetItems(string text, bool isRightToLeft)
        {
            var items = new Item[text.Length + 2];
            uint control = 0;
            var state = (ushort)(isRightToLeft ? 1 : 0);
            Check(ScriptItemize(text, text.Length, items.Length - 1, ref control, ref state, items, out var count));
            return [.. Enumerable.Range(0, count).Select(i => (items[i].Start, items[i + 1].Start - items[i].Start, items[i].Analysis))];
        }

        private static void AddRuns(List<Run> runs, string text, int start, int length, Analysis analysis, LabelFace face)
        {
            var fonts = GetFonts(face);
            foreach (var font in fonts)
            {
                if (TryGlyphs(font, text.Substring(start, length), analysis, false) is not { } glyphs) continue;
                runs.Add(new(start, length, analysis, font, glyphs, false));
                return;
            }

            // No font has them all: each letter with its signs gets the first one that has it.
            var end = start + length;
            var from = start;
            Font? last = null;
            for (var at = start; at < end;)
            {
                var letter = StringInfo.GetNextTextElement(text, at);
                if (at + letter.Length > end) letter = text[at..end];
                var next = last is not null && TryGlyphs(last, letter, analysis, false) is not null
                    ? last
                    : fonts.FirstOrDefault(font => TryGlyphs(font, letter, analysis, false) is not null);
                if (at > start && next != last)
                {
                    AddRun(from, at, last);
                    from = at;
                }
                last = next;
                at += letter.Length;
            }
            AddRun(from, end, last);

            void AddRun(int first, int after, Font? font)
            {
                var part = text[first..after];
                var isMissing = font is null;
                var glyphs = font is null ? null : TryGlyphs(font, part, analysis, false);
                if (glyphs is null)
                {
                    // Boxes, so that the user sees where letters are missing.
                    font = fonts[0];
                    isMissing = true;
                    glyphs = TryGlyphs(font, part, analysis, true) ?? new([], [], [], new int[part.Length]);
                }
                runs.Add(new(first, after - first, analysis, font!, glyphs, isMissing));
            }
        }

        private static List<Font> GetFonts(LabelFace face)
        {
            string[] han = face.Han switch
            {
                HanStyle.Japanese => ["Yu Gothic UI", "Meiryo UI", "Microsoft YaHei UI", "Malgun Gothic"],
                HanStyle.Korean => ["Malgun Gothic", "Microsoft YaHei UI", "Yu Gothic UI"],
                HanStyle.Traditional => ["Microsoft JhengHei UI", "Microsoft YaHei UI", "Yu Gothic UI", "Malgun Gothic"],
                _ => ["Microsoft YaHei UI", "Yu Gothic UI", "Malgun Gothic"],
            };
            return
            [
                .. new[] { face.Name }.Concat(First).Concat(han).Concat(Last).Distinct()
                    .Select(name => Get(name, face.IsBold, face.IsItalic)).Where(font => font.IsAllowed),
            ];
        }

        /// <param name="isAnyway">Takes the font also if it doesn't have the letters.</param>
        /// <returns>Null if the font doesn't have all the letters, or doesn't know how to join them.</returns>
        private static Glyphs? TryGlyphs(Font font, string text, Analysis analysis, bool isAnyway)
        {
            if (isAnyway) analysis = analysis.WithoutScript();
            font.Select();
            var clusters = new ushort[text.Length];
            for (var most = text.Length * 3 / 2 + 16; ; most *= 2)
            {
                var codes = new ushort[most];
                var looks = new ushort[most];
                var result = ScriptShape(Canvas, ref font.Cache, text, text.Length, most, ref analysis, codes, clusters, looks, out var count);
                if (result == OutOfMemory && most < 100_000) continue;
                // The script is not in the font, or Windows can't shape it. For some rare scripts, such as Adlam, it gives
                // other errors than the documented one.
                if (result < 0) return null;

                Array.Resize(ref codes, count);
                if (!isAnyway && codes.Contains((ushort)0)) return null;
                var widths = new int[count];
                var offsets = new Offset[count];
                if (ScriptPlace(Canvas, ref font.Cache, codes, count, looks, ref analysis, widths, offsets, out _) < 0) return null;
                var letterWidths = new int[text.Length];
                if (ScriptGetLogicalWidths(ref analysis, text.Length, count, widths, clusters, looks, letterWidths) < 0) return null;
                return new(codes, widths, offsets, letterWidths);
            }
        }

        // ---- Outlines ----

        /// <returns>False if Windows can't draw the letters.</returns>
        private static bool TryAddFigures(List<LetterFigure> figures, Run run, double left, ref double top, ref double bottom)
        {
            if (run.Glyphs.Codes.Length == 0) return true;

            run.Font.Select();
            var analysis = run.IsMissing ? run.Analysis.WithoutScript() : run.Analysis;
            BeginPath(Canvas);
            var result = ScriptTextOut(Canvas, ref run.Font.Cache, 0, 0, 0, 0, ref analysis, 0, 0,
                run.Glyphs.Codes, run.Glyphs.Codes.Length, run.Glyphs.Widths, 0, run.Glyphs.Offsets);
            EndPath(Canvas);
            if (result < 0) return false;
            var count = GetPath(Canvas, null, null, 0);
            if (count <= 0) return true;

            var points = new PathPoint[count];
            var kinds = new byte[count];
            GetPath(Canvas, points, kinds, count);

            MmPoint Place(int i) => new(left + (double)points[i].X / DrawSize, (double)points[i].Y / DrawSize);

            for (var i = 0; i < count;)
            {
                // Each figure starts with a move.
                var start = Place(i++);
                var last = start;
                var curves = new List<MmPoint>();
                while (i < count && (kinds[i] & 6) != 6)
                {
                    if ((kinds[i] & 4) != 0)
                    {
                        for (var next = 0; next < 3; next++) curves.Add(Place(i + next));
                        i += 3;
                    }
                    else
                    {
                        // A straight side is a curve too, so that the outputs need only one kind.
                        var end = Place(i++);
                        curves.Add(last);
                        curves.Add(end);
                        curves.Add(end);
                    }
                    last = curves[^1];
                }
                if (curves.Count == 0) continue;
                figures.Add(new(start, curves));
                foreach (var point in curves)
                {
                    top = Math.Min(top, point.Y);
                    bottom = Math.Max(bottom, point.Y);
                }
            }
            return true;
        }

        // ---- Windows ----

        private sealed class Font(string name, nint handle)
        {
            /// <summary>Uniscribe's own notes about the font.</summary>
            public nint Cache;

            public string Name => name;
            public bool IsThere { get; init; }

            /// <summary>The licence settings in the font: it may be in a document, also as a part.</summary>
            public bool IsAllowed { get; init; }

            public void Select() => SelectObject(Canvas, handle);
        }

        private static nint MakeCanvas()
        {
            var canvas = CreateCompatibleDC(0);
            // The letters stand on the line, and nothing is drawn behind them.
            SetTextAlign(canvas, 24);
            SetBkMode(canvas, 1);
            return canvas;
        }

        // These few fonts are kept until the app closes.
        private static Font Get(string name, bool isBold, bool isItalic)
        {
            if (Fonts.TryGetValue((name, isBold, isItalic), out var font)) return font;

            var handle = CreateFont(-DrawSize, 0, 0, 0, isBold ? 700 : 400, isItalic ? 1u : 0, 0, 0, 1, 0, 0, 0, 0, name);
            SelectObject(Canvas, handle);
            var used = new char[64];
            var length = GetTextFace(Canvas, used.Length, used);
            var isThere = new string(used, 0, Math.Max(0, length)).TrimEnd('\0').Equals(name, StringComparison.OrdinalIgnoreCase);
            // The two bytes "fsType" in the table "OS/2".
            var rights = new byte[2];
            var isRead = GetFontData(Canvas, 0x322F534F, 8, rights, 2) == 2;
            var isAllowed = isRead && (rights[1] & 0xf) != 2 && (rights[0] & 3) == 0;
            return Fonts[(name, isBold, isItalic)] = new(name, handle) { IsThere = isThere, IsAllowed = isAllowed };
        }

        private static void Check(int result)
        {
            if (result < 0) Marshal.ThrowExceptionForHR(result);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Analysis
        {
            private ushort _script;
            private readonly ushort _state;

            /// <summary>Odd is from right to left.</summary>
            public readonly byte Level => (byte)(_state & 0x1f);

            /// <summary>Only the letters as they are in the font.</summary>
            public readonly Analysis WithoutScript() => this with { _script = (ushort)(_script & 0x7c00) };
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Item
        {
            public int Start;
            public Analysis Analysis;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Offset
        {
            public int Right;
            public int Up;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PathPoint
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Sides
        {
            public int Before;
            public int Ink;
            public int After;
        }

        [DllImport("gdi32.dll")]
        private static extern nint CreateCompatibleDC(nint canvas);

        [DllImport("gdi32.dll", EntryPoint = "CreateFontW", CharSet = CharSet.Unicode)]
        private static extern nint CreateFont(int height, int width, int slope, int turn, int weight, uint isItalic, uint isUnderlined,
            uint isStruckOut, uint letters, uint precision, uint clip, uint quality, uint family, string name);

        [DllImport("gdi32.dll")]
        private static extern nint SelectObject(nint canvas, nint thing);

        [DllImport("gdi32.dll")]
        private static extern uint SetTextAlign(nint canvas, uint align);

        [DllImport("gdi32.dll")]
        private static extern int SetBkMode(nint canvas, int mode);

        [DllImport("gdi32.dll", EntryPoint = "GetTextFaceW", CharSet = CharSet.Unicode)]
        private static extern int GetTextFace(nint canvas, int most, [Out] char[] name);

        [DllImport("gdi32.dll")]
        private static extern uint GetFontData(nint canvas, uint table, uint from, [Out] byte[]? data, uint size);

        [DllImport("gdi32.dll", EntryPoint = "GetGlyphIndicesW", CharSet = CharSet.Unicode)]
        private static extern uint GetGlyphIndices(nint canvas, string text, int length, [Out] ushort[] glyphs, uint marksMissing);

        [DllImport("gdi32.dll")]
        private static extern int BeginPath(nint canvas);

        [DllImport("gdi32.dll")]
        private static extern int EndPath(nint canvas);

        [DllImport("gdi32.dll")]
        private static extern int GetPath(nint canvas, [Out] PathPoint[]? points, [Out] byte[]? kinds, int count);

        [DllImport("usp10.dll", CharSet = CharSet.Unicode)]
        private static extern int ScriptItemize(string text, int length, int most, ref uint control, ref ushort state, [Out] Item[] items, out int count);

        [DllImport("usp10.dll", CharSet = CharSet.Unicode)]
        private static extern int ScriptShape(nint canvas, ref nint cache, string text, int length, int most, ref Analysis analysis,
            [Out] ushort[] glyphs, [Out] ushort[] clusters, [Out] ushort[] looks, out int count);

        [DllImport("usp10.dll")]
        private static extern int ScriptPlace(nint canvas, ref nint cache, [In] ushort[] glyphs, int count, [In] ushort[] looks,
            ref Analysis analysis, [Out] int[] widths, [Out] Offset[] offsets, out Sides sides);

        [DllImport("usp10.dll")]
        private static extern int ScriptGetLogicalWidths(ref Analysis analysis, int letters, int glyphs, [In] int[] widths,
            [In] ushort[] clusters, [In] ushort[] looks, [Out] int[] letterWidths);

        [DllImport("usp10.dll")]
        private static extern int ScriptLayout(int count, [In] byte[] levels, [Out] int[] visualToLogical, [Out] int[]? logicalToVisual);

        [DllImport("usp10.dll")]
        private static extern int ScriptTextOut(nint canvas, ref nint cache, int x, int y, uint options, nint box, ref Analysis analysis,
            nint reserved, int reservedCount, [In] ushort[] glyphs, int count, [In] int[] widths, nint justified, [In] Offset[] offsets);
    }
}
