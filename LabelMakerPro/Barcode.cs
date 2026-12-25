using ZXing;
using ZXing.OneD;
using ZXing.QrCode.Internal;

namespace LabelMakerPro
{
    public enum BarcodeKind
    {
        Ean13,
        UpcA,
        Code128,
        Qr,
    }

    public enum BarcodeProblem
    {
        None,
        Empty,
        NotOnlyDigits,
        WrongLength,
        WrongCheckDigit,

        /// <summary>Code 128 has only the letters, digits and signs of an English keyboard.</summary>
        LettersNotPossible,
        TooLong,

        /// <summary>The bars would be too thin or too low for the space. Nothing is drawn.</summary>
        DoesNotFit,

        /// <summary>It would fit without the user's picture.</summary>
        NoRoomBesidePicture,
    }

    /// <summary>A barcode at its place on the page, or the reason why there is none.</summary>
    /// <param name="Value">The full value, with the check digit.</param>
    /// <param name="BarWidth">The width of the thinnest bar in millimetres.</param>
    /// <param name="Box">The whole barcode with its empty margins.</param>
    public sealed record BarcodeResult(BarcodeProblem Problem, string Value, IReadOnlyList<PageItem> Items, double BarWidth, MmRect Box)
    {
        public bool IsGood => Problem == BarcodeProblem.None;
    }

    /// <summary>Checks barcode values and draws barcodes. A bad value is a result here, never an exception.</summary>
    public static class Barcode
    {
        // Thinnest and thickest bars in millimetres. For EAN-13 and UPC-A these are 80 % and 200 % of the normal 0.33.
        private const double MinRetailBar = 0.264;
        private const double MinCode128Bar = 0.25;
        private const double MinQrSquare = 0.4;
        private const double MaxBar = 0.66;
        private const double MaxQrSquare = 5;

        private const double MinBarHeight = 10;

        // The empty margin of a QR code on every side, in squares.
        private const int QrMargin = 4;

        // One dot of a 300 dpi printer. Bars of whole dots all get the same width on 300 and 600 dpi printers.
        private const double PrinterDot = 25.4 / 300;

        public const int MaxCode128Length = 80;

        // Under the bars, in bar widths: the room for the digits, the line they stand on and the longer bars.
        private const double TextRoom = 10;
        private const double TextLine = 9.2;
        private const double LongBars = 5;

        // The font size in bar widths: a digit has a room of 7.
        private const double TextSize = 11;

        /// <summary>Checks the value and adds the check digit if it is not there yet.</summary>
        public static BarcodeProblem Check(BarcodeKind kind, string? value, out string full)
        {
            full = value?.Trim() ?? "";
            if (full.Length == 0) return BarcodeProblem.Empty;
            switch (kind)
            {
                case BarcodeKind.Ean13:
                    return CheckDigits(ref full, 13);
                case BarcodeKind.UpcA:
                    return CheckDigits(ref full, 12);
                case BarcodeKind.Code128:
                    if (full.Any(letter => letter is < ' ' or > '~')) return BarcodeProblem.LettersNotPossible;
                    return full.Length > MaxCode128Length ? BarcodeProblem.TooLong : BarcodeProblem.None;
                default:
                    return BarcodeProblem.None;
            }
        }

        private static BarcodeProblem CheckDigits(ref string value, int length)
        {
            if (!value.All(char.IsAsciiDigit)) return BarcodeProblem.NotOnlyDigits;
            if (value.Length == length - 1)
            {
                value += GetCheckDigit(value);
                return BarcodeProblem.None;
            }
            if (value.Length != length) return BarcodeProblem.WrongLength;
            return value[^1] == GetCheckDigit(value[..^1]) ? BarcodeProblem.None : BarcodeProblem.WrongCheckDigit;
        }

        /// <summary>The user has typed a number without its check digit, and the app has added it.</summary>
        public static bool IsLastDigitAdded(BarcodeKind kind, string typed, out char digit)
        {
            digit = ' ';
            if (kind is not (BarcodeKind.Ean13 or BarcodeKind.UpcA) || Check(kind, typed, out var full) != BarcodeProblem.None) return false;
            digit = full[^1];
            return full.Length > typed.Trim().Length;
        }

        /// <summary>What the last digit of a full number has to be.</summary>
        public static char GetRightLastDigit(string full) => GetCheckDigit(full[..^1]);

        // From the right, the digits count 3, 1, 3, 1 and so on.
        private static char GetCheckDigit(string digits)
        {
            var sum = 0;
            for (var i = 0; i < digits.Length; i++) sum += (digits[^(i + 1)] - '0') * (i % 2 == 0 ? 3 : 1);
            return (char)('0' + (10 - sum % 10) % 10);
        }

        /// <summary>The smallest space that the barcode fits in, with its empty margins.</summary>
        /// <returns>Null if the value is not good.</returns>
        public static (double Width, double Height)? GetSmallest(BarcodeKind kind, string? value)
        {
            if (Check(kind, value, out var full) != BarcodeProblem.None) return null;
            try
            {
                if (kind == BarcodeKind.Qr)
                {
                    var side = (EncodeQr(full).Width + 2 * QrMargin) * MinQrSquare;
                    return (side, side);
                }
                var bar = GetThinnest(kind);
                var (left, right) = GetMargins(kind);
                return ((left + EncodeBars(kind, full).Length + right) * bar, MinBarHeight + TextRoom * bar);
            }
            catch (WriterException)
            {
                return null;
            }
        }

        /// <summary>Draws the barcode as large as possible in the middle of the space, with its empty margins inside.</summary>
        public static BarcodeResult Make(BarcodeKind kind, string? value, MmRect space)
        {
            var problem = Check(kind, value, out var full);
            if (problem != BarcodeProblem.None) return Bad(problem, full);
            try
            {
                return kind == BarcodeKind.Qr ? MakeQr(full, space) : MakeBars(kind, full, space);
            }
            catch (WriterException)
            {
                // The text is longer than the largest QR code. Not logged: it is no fault of the app.
                return Bad(BarcodeProblem.TooLong, full);
            }
        }

        private static BarcodeResult Bad(BarcodeProblem problem, string value) => new(problem, value, Array.Empty<PageItem>(), 0, default);

        // 0 if even the thinnest allowed bar is too wide.
        private static double GetBarWidth(double space, double count, double min, double max)
        {
            var width = Math.Min(space / count, max);
            if (width < min) return 0;
            var whole = Math.Floor(width / PrinterDot + 1e-9) * PrinterDot;
            return whole >= min ? whole : width;
        }

        private static double GetThinnest(BarcodeKind kind) => kind == BarcodeKind.Code128 ? MinCode128Bar : MinRetailBar;

        // The empty margins that each kind needs, in bar widths.
        private static (int Left, int Right) GetMargins(BarcodeKind kind) => kind switch
        {
            BarcodeKind.Ean13 => (11, 7),
            BarcodeKind.UpcA => (9, 9),
            _ => (10, 10),
        };

        // UPC-A is the EAN-13 with a 0 in front.
        private static bool[] EncodeBars(BarcodeKind kind, string value) => kind == BarcodeKind.Code128
            ? new Code128Writer().encode(value)
            : new EAN13Writer().encode(kind == BarcodeKind.UpcA ? "0" + value : value);

        private static ByteMatrix EncodeQr(string value)
        {
            // UTF-8 only where it is needed: some older scanners don't know it.
            var hints = new Dictionary<EncodeHintType, object>();
            if (value.Any(letter => letter > '\u007e')) hints[EncodeHintType.CHARACTER_SET] = "UTF-8";
            return Encoder.encode(value, ErrorCorrectionLevel.M, hints).Matrix;
        }

        private static BarcodeResult MakeBars(BarcodeKind kind, string value, MmRect space)
        {
            var bars = EncodeBars(kind, value);
            var (left, right) = GetMargins(kind);
            var count = left + bars.Length + right;
            // Wider bars also need more height for their digits.
            var room = Math.Min(space.Width, (space.Height - MinBarHeight) / TextRoom * count);
            var bar = GetBarWidth(room, count, GetThinnest(kind), MaxBar);
            var height = space.Height - TextRoom * bar;
            if (bar == 0) return Bad(BarcodeProblem.DoesNotFit, value);

            var box = new MmRect(space.X + (space.Width - count * bar) / 2, space.Y, count * bar, space.Height);
            var start = box.X + left * bar;
            var boxes = new List<MmRect>();
            for (var i = 0; i < bars.Length; i++)
            {
                if (!bars[i]) continue;
                var first = i;
                while (i + 1 < bars.Length && bars[i + 1]) i++;
                var isLong = kind != BarcodeKind.Code128 && IsLongBar(kind, first);
                boxes.Add(new(start + first * bar, box.Y, (i + 1 - first) * bar, height + (isLong ? LongBars * bar : 0)));
            }

            var items = new List<PageItem> { new BarsItem(boxes) };
            var line = box.Y + height + TextLine * bar;
            var size = TextSize * bar * 72 / 25.4;
            if (kind == BarcodeKind.Code128)
            {
                // Two digits share one pattern, so a long number can be wider than its bars.
                size = Math.Min(Math.Min(size, 9), size * box.Width / LabelFont.Measure(value, size, default));
                items.Add(new TextItem(value, box.X + box.Width / 2, line, size, Side: TextSide.Centre));
            }
            else
            {
                for (var i = 0; i < value.Length; i++)
                    items.Add(new TextItem(value[i].ToString(), start + GetDigitMiddle(kind, i) * bar, line, size, Side: TextSide.Centre));
            }
            return new(BarcodeProblem.None, value, items, bar, box);
        }

        // The bars at both ends and in the middle, and for UPC-A also those of the first and last digit.
        private static bool IsLongBar(BarcodeKind kind, int at) =>
            at is < 3 or (>= 45 and < 50) or >= 92 || (kind == BarcodeKind.UpcA && at is < 10 or >= 85);

        // Under the 7 bar widths of the digit. The first digit, and the last one of UPC-A, are beside the bars.
        private static double GetDigitMiddle(BarcodeKind kind, int digit)
        {
            if (digit == 0) return -5;
            if (kind == BarcodeKind.UpcA && digit == 11) return 95 + 5;
            var place = kind == BarcodeKind.UpcA ? digit : digit - 1;
            return (place < 6 ? 3 : 8) + place * 7 + 3.5;
        }

        private static BarcodeResult MakeQr(string value, MmRect space)
        {
            var squares = EncodeQr(value);
            var count = squares.Width + 2 * QrMargin;
            var square = GetBarWidth(Math.Min(space.Width, space.Height), count, MinQrSquare, MaxQrSquare);
            if (square == 0) return Bad(BarcodeProblem.DoesNotFit, value);

            var side = count * square;
            var box = new MmRect(space.X + (space.Width - side) / 2, space.Y + (space.Height - side) / 2, side, side);
            var boxes = new List<MmRect>();
            for (var row = 0; row < squares.Height; row++)
            {
                for (var i = 0; i < squares.Width; i++)
                {
                    if (squares[i, row] != 1) continue;
                    var first = i;
                    while (i + 1 < squares.Width && squares[i + 1, row] == 1) i++;
                    boxes.Add(new(box.X + (QrMargin + first) * square, box.Y + (QrMargin + row) * square, (i + 1 - first) * square, square));
                }
            }
            return new(BarcodeProblem.None, value, new PageItem[] { new BarsItem(boxes) }, square, box);
        }
    }
}
