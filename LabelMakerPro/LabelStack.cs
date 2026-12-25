using Windows.UI;

namespace LabelMakerPro
{
    /// <summary>A part of the label where things may stand. In a round label it ends at a circle.</summary>
    internal sealed record Region(MmRect Box, MmPoint Centre = default, double Radius = 0)
    {
        public bool IsRound => Radius > 0;

        /// <summary>The room from left to right that is free everywhere between two heights.</summary>
        public (double Left, double Right) Between(double top, double bottom)
        {
            if (!IsRound) return (Box.X, Box.Right);

            var far = Math.Max(Math.Abs(top - Centre.Y), Math.Abs(bottom - Centre.Y));
            var half = far < Radius ? Math.Sqrt(Radius * Radius - far * far) : 0;
            return (Math.Max(Box.X, Centre.X - half), Math.Min(Box.Right, Centre.X + half));
        }

        /// <summary>The same circle with another box in it.</summary>
        public Region With(double left, double top, double right, double bottom) =>
            this with { Box = new(left, top, Math.Max(0, right - left), Math.Max(0, bottom - top)) };
    }

    /// <summary>One thing in a stack.</summary>
    internal abstract class StackPart
    {
        /// <summary>The free room above it in millimetres. It gets smaller together with the text.</summary>
        public double Gap { get; init; }
    }

    internal readonly record struct TextLine(string Text, bool IsBold);

    /// <summary>The widths of a line, added up once: a line is measured many times until its size is found.</summary>
    internal sealed class LineWidths
    {
        private readonly double[] _widths;
        private readonly int[] _letters;

        public LineWidths(TextLine line)
        {
            _widths = new double[line.Text.Length + 1];
            _letters = new int[line.Text.Length + 1];
            var at = 0;
            foreach (var letter in line.Text.EnumerateRunes())
            {
                var next = at + letter.Utf16SequenceLength;
                var width = _widths[at] + LabelFont.Measure(letter.ToString(), 1, line.IsBold);
                for (var i = at + 1; i <= next; i++) (_widths[i], _letters[i]) = (width, _letters[at] + 1);
                at = next;
            }
        }

        /// <summary>From one letter up to another one, in millimetres.</summary>
        public double Between(int start, int end, double size, double spacing) =>
            (_widths[end] - _widths[start] + Math.Max(0, _letters[end] - _letters[start] - 1) * LabelFont.Millimetres(spacing)) * size;
    }

    /// <summary>The text of one field. All its lines have the same size.</summary>
    internal sealed class TextPart : StackPart
    {
        private double? _ascent;
        private List<LineWidths>? _widths;

        public required LabelField Field { get; init; }

        /// <summary>As the user has typed them. Each can break into two.</summary>
        public required List<TextLine> Lines { get; init; }

        public List<LineWidths> Widths => _widths ??= [.. Lines.Select(line => new LineWidths(line))];

        /// <summary>Of the highest letter in it, in parts of the font size.</summary>
        public double Ascent => _ascent ??= Lines.Max(line => LabelFont.Ascent(line.Text));

        /// <summary>In points, if there is enough room.</summary>
        public required double Size { get; init; }

        public required Color Colour { get; init; }
        public double Spacing { get; init; }

        /// <summary>Prices look better a little smaller than in two lines.</summary>
        public bool PrefersOneLine { get; init; }

        /// <summary>It takes its place but is not drawn: the example of an empty field, when the label is printed.</summary>
        public bool IsHidden { get; init; }

        /// <summary>An example is never the user's mistake.</summary>
        public bool IsExample { get; init; }
    }

    /// <summary>A thin line in the middle.</summary>
    internal sealed class RulePart : StackPart
    {
        public const double Thickness = 0.3;

        /// <summary>In parts of the width.</summary>
        public double Width { get; init; } = 0.73;

        public required Color Colour { get; init; }
        public bool IsHidden { get; init; }
    }

    /// <summary>Room for a barcode, or for other things side by side.</summary>
    internal sealed class SpacePart : StackPart
    {
        public double SmallestWidth { get; init; }
        public required double SmallestHeight { get; init; }
        public required double Height { get; init; }
    }

    /// <param name="Spaces">The places of the SpaceParts, in their order.</param>
    /// <param name="Fits">False if a SpacePart got no place.</param>
    /// <param name="Smallest">The smallest text in parts of the size that it should have. Less if a word is broken.</param>
    internal sealed record StackResult(
        List<PageItem> Items, List<MmRect> Spaces, HashSet<LabelField> TooLong, bool Fits, double Smallest);

    /// <summary>
    /// Puts texts, lines and spaces below each other, in the middle of a region. A text that is too long first breaks into
    /// two lines, then gets smaller, and at the smallest size it is shortened with "...".
    /// </summary>
    internal static class LabelStack
    {
        /// <summary>In points. Smaller text is hard to read.</summary>
        public const double SmallestText = 6;

        private const double Step = 0.96;
        private const string Dots = "...";

        public static StackResult Make(Region region, TextSide side, StackPart[] parts)
        {
            var left = parts.ToList();
            var tooLong = new HashSet<LabelField>();
            var most = 2;
            var lines = left.OfType<TextPart>().Select(part => part.Lines.Count).DefaultIfEmpty(1).Max();
            var isShort = false;
            while (true)
            {
                // Everything gets smaller together until it fits. When that can't help any more, only the gaps do.
                var smallest = left.Select(SmallestScale).DefaultIfEmpty(1).Min();
                for (var scale = isShort ? smallest : 1.0; ; scale = scale > smallest ? Math.Max(smallest, scale * Step) : scale > 0.05 ? scale / 2 : 0)
                {
                    if (TryPlace(region, side, left, scale, most, lines, tooLong) is { } result) return result;
                    if (scale == 0) break;
                }

                // Too much even with the smallest text. So first one line each, then fewer of the user's own lines.
                if (most > 1) most = 1;
                else if (lines > 1)
                {
                    lines--;
                    isShort = true;
                }
                else if (left.OfType<SpacePart>().Any()) return new([], [], tooLong, false, 0);
                else
                {
                    var last = left.FindLastIndex(part => part is TextPart);
                    if (last < 0) return new([], [], tooLong, true, 0);
                    if (left[last] is TextPart { IsExample: false } text) tooLong.Add(text.Field);
                    left.RemoveRange(last, left.Count - last);
                }
            }
        }

        /// <summary>A part doesn't get smaller below this scale.</summary>
        private static double SmallestScale(StackPart part) => part switch
        {
            TextPart text => Math.Min(1, SmallestText / text.Size),
            SpacePart space => space.SmallestHeight / space.Height,
            _ => 1,
        };

        // One text while its size is being looked for.
        private sealed class Draft(TextPart part, double size, double lineStep)
        {
            public TextPart Part => part;
            public double Size { get; set; } = size;

            /// <summary>For each line of the user: how many lines it has here.</summary>
            public int[] Counts { get; set; } = [];

            public List<TextLine> Lines { get; set; } = [];
            public double Ascent => part.Ascent;
            public double LineStep => lineStep;
            public bool HasBrokenWord { get; set; }

            public double Height(int count) =>
                LabelFont.Millimetres(Size) * (Ascent + LabelFont.Descent + (count - 1) * LineStep);
        }

        /// <param name="most">Into how many lines a line of the user can break.</param>
        /// <param name="lines">How many lines of the user are used.</param>
        /// <returns>Null if it is too high, or if a space is too narrow.</returns>
        private static StackResult? TryPlace(
            Region region, TextSide side, List<StackPart> parts, double scale, int most, int lines, HashSet<LabelField> alreadyTooLong)
        {
            var tooLong = new HashSet<LabelField>(alreadyTooLong);
            var drafts = new Dictionary<StackPart, Draft>();
            var isTight = scale == 0;
            foreach (var part in parts.OfType<TextPart>())
            {
                // The lines only move together when nothing else helps. They still don't touch each other.
                var step = isTight ? part.Ascent + LabelFont.Descent : LabelFont.LineStep(part.Ascent);
                var draft = new Draft(part, Math.Max(SmallestText, part.Size * scale), step);
                draft.Counts = [.. Enumerable.Repeat(1, Math.Min(lines, part.Lines.Count))];
                if (lines < part.Lines.Count && !part.IsExample) tooLong.Add(part.Field);
                drafts[part] = draft;
            }

            double Height(StackPart part) => part switch
            {
                TextPart => drafts[part].Height(drafts[part].Counts.Sum()),
                SpacePart space => Math.Max(space.SmallestHeight, space.Height * scale),
                _ => RulePart.Thickness,
            };

            double top;
            while (true)
            {
                var height = parts.Select((part, index) => Height(part) + (index > 0 ? part.Gap * scale : 0)).Sum();
                if (height > region.Box.Height + 1e-6) return null;

                top = region.Box.Y + (region.Box.Height - height) / 2;
                var isChanged = false;
                var y = top;
                for (var index = 0; index < parts.Count; index++)
                {
                    var part = parts[index];
                    if (index > 0) y += part.Gap * scale;
                    var bottom = y + Height(part);
                    var (left, right) = region.Between(y, bottom);
                    y = bottom;
                    if (part is SpacePart space && right - left < space.SmallestWidth) return null;
                    if (part is not TextPart) continue;

                    if (Break(drafts[part], right - left, side, region.IsRound, scale, most, tooLong) is not { } changed) return null;
                    if (!changed) continue;
                    isChanged = true;
                    break;
                }
                if (!isChanged) break;
            }
            return Draw(region, side, parts, drafts, scale, top, Height, tooLong);
        }

        /// <returns>True if the text needs another height now. Null if everything has to get smaller first.</returns>
        private static bool? Break(
            Draft draft, double width, TextSide side, bool isRound, double scale, int most, HashSet<LabelField> tooLong)
        {
            var part = draft.Part;
            var isOneLine = part.PrefersOneLine && draft.Size > Math.Max(SmallestText, part.Size * scale * 0.6);
            var broken = new List<TextLine>();
            var counts = new int[draft.Counts.Length];
            for (var index = 0; index < counts.Length; index++)
            {
                var line = part.Lines[index];
                var pieces = Pieces(line.Text, part.Widths[index], draft.Size, part.Spacing, width, isOneLine ? 1 : most, side == TextSide.Centre);
                if (pieces is null)
                {
                    if (draft.Size > SmallestText)
                    {
                        // At the top and bottom of a circle there is little room: then the other text gets smaller too.
                        var smallest = isRound ? Math.Max(SmallestText, part.Size * scale * 0.6) : SmallestText;
                        if (draft.Size <= smallest) return null;
                        draft.Size = Math.Max(smallest, draft.Size * Step);
                        draft.Counts = [.. draft.Counts.Select(_ => 1)];
                        return true;
                    }
                    pieces = Shorten(line, draft.Size, part.Spacing, width, most, out var isCut);
                    draft.HasBrokenWord = true;
                    if (isCut && !part.IsExample) tooLong.Add(part.Field);
                }
                counts[index] = pieces.Count;
                broken.AddRange(pieces.Select(piece => new TextLine(piece, line.IsBold)));
            }

            // Some of the user's lines have no room at all.
            if (counts.Length < part.Lines.Count && broken.Count > 0)
            {
                var last = broken[^1];
                broken[^1] = last with { Text = CutTo(last.Text + " ", draft.Size, last.IsBold, part.Spacing, width) };
            }
            draft.Lines = broken;
            // Never fewer lines than before: in a circle that could go back and forth without end.
            var isHigher = counts.Zip(draft.Counts).Any(pair => pair.First > pair.Second);
            if (isHigher) draft.Counts = [.. counts.Zip(draft.Counts, Math.Max)];
            return isHigher;
        }

        private static StackResult Draw(
            Region region, TextSide side, List<StackPart> parts, Dictionary<StackPart, Draft> drafts, double scale, double top,
            Func<StackPart, double> getHeight, HashSet<LabelField> tooLong)
        {
            var items = new List<PageItem>();
            var spaces = new List<MmRect>();
            var smallest = 1.0;
            var y = top;
            for (var index = 0; index < parts.Count; index++)
            {
                var part = parts[index];
                if (index > 0) y += part.Gap * scale;
                var height = getHeight(part);
                var (left, right) = region.Between(y, y + height);
                switch (part)
                {
                    case SpacePart:
                        spaces.Add(new(left, y, right - left, height));
                        break;
                    case RulePart { IsHidden: false } rule:
                        var half = (right - left) * rule.Width / 2;
                        var middle = (left + right) / 2;
                        items.Add(new LineItem(middle - half, y + height / 2, middle + half, y + height / 2, height) { Colour = rule.Colour });
                        break;
                    case TextPart text:
                        var draft = drafts[part];
                        smallest = Math.Min(smallest, draft.Size / Math.Max(SmallestText, text.Size) * (draft.HasBrokenWord ? 0.5 : 1));
                        if (text.IsHidden) break;
                        var x = side switch { TextSide.Left => left, TextSide.Right => right, _ => (left + right) / 2 };
                        var size = LabelFont.Millimetres(draft.Size);
                        for (var line = 0; line < draft.Lines.Count; line++)
                        {
                            if (draft.Lines[line].Text.Length == 0) continue;
                            items.Add(new TextItem(draft.Lines[line].Text, x, y + size * (draft.Ascent + line * draft.LineStep),
                                draft.Size, draft.Lines[line].IsBold, side, text.Spacing) { Colour = text.Colour });
                        }
                        break;
                }
                y += height;
            }
            return new(items, spaces, tooLong, true, smallest);
        }

        // ---- Lines ----

        /// <returns>Null if the text needs more lines than allowed, or if a word is too long.</returns>
        private static List<string>? Pieces(string text, LineWidths widths, double size, double spacing, double width, int most, bool isEven)
        {
            if (Fits(0, text.Length, width)) return [text];
            if (most < 2 || Split(width) is not { } pieces) return null;

            // In the middle, two lines of about the same length look better than a full one and a single word.
            for (var narrow = width * 0.97; isEven && Split(narrow) is { } better; narrow *= 0.97) pieces = better;
            return pieces;

            bool Fits(int start, int end, double room) => widths.Between(start, end, size, spacing) <= room + 1e-6;

            List<string>? Split(double room)
            {
                // The last space that leaves the first line short enough.
                for (var i = text.Length - 2; i > 0; i--)
                {
                    if (text[i] != ' ' || text[i - 1] == ' ' || IsInNumber(text, i) || !Fits(0, i, room)) continue;
                    var next = i + 1;
                    while (text[next] == ' ') next++;
                    return Fits(next, text.Length, room) ? [text[..i], text[next..]] : null;
                }
                return null;
            }
        }

        // "1 299" must not become "1" and "299".
        private static bool IsInNumber(string text, int space) => char.IsDigit(text[space - 1]) && char.IsDigit(text[space + 1]);

        /// <summary>At the smallest size: also breaks inside a word, and ends with "..." if there is still too much.</summary>
        private static List<string> Shorten(TextLine line, double size, double spacing, double width, int most, out bool isCut)
        {
            var pieces = new List<string>();
            var rest = line.Text;
            while (pieces.Count < most - 1 && LabelFont.Measure(rest, size, line.IsBold, spacing) > width)
            {
                var length = Fitting(rest, size, line.IsBold, spacing, width);
                if (length == 0) break;
                var space = rest.LastIndexOf(' ', Math.Min(length, rest.Length - 1));
                // A space far to the left would leave the line almost empty.
                if (space > length / 2 && !IsInNumber(rest, space)) length = space;
                pieces.Add(rest[..length].TrimEnd());
                rest = rest[length..].TrimStart();
            }
            isCut = LabelFont.Measure(rest, size, line.IsBold, spacing) > width + 1e-6;
            pieces.Add(isCut ? CutTo(rest, size, line.IsBold, spacing, width) : rest);
            return pieces;
        }

        private static string CutTo(string text, double size, bool isBold, double spacing, double width)
        {
            var room = width - LabelFont.Measure(Dots, size, isBold, spacing) - LabelFont.Millimetres(size * spacing);
            // Not even room for the dots.
            return room < 0 ? "" : text[..Fitting(text, size, isBold, spacing, room)].TrimEnd() + Dots;
        }

        /// <summary>How many letters from the start fit.</summary>
        private static int Fitting(string text, double size, bool isBold, double spacing, double width)
        {
            var length = 0;
            double used = 0;
            foreach (var letter in text.EnumerateRunes())
            {
                used += LabelFont.Measure(letter.ToString(), size, isBold) + (length > 0 ? LabelFont.Millimetres(size * spacing) : 0);
                if (used > width) break;
                length += letter.Utf16SequenceLength;
            }
            return length;
        }
    }
}
