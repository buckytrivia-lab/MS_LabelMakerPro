using System.Globalization;
using ClosedXML.Excel;

namespace LabelMakerPro
{
    public enum ListProblem
    {
        None,
        NotFound,

        /// <summary>Another program has locked the file, or the user may not read it.</summary>
        CannotOpen,
        Damaged,

        /// <summary>An old .xls file, or one with a password.</summary>
        OldOrPassword,
        Empty,
    }

    public enum CellProblem
    {
        None,

        /// <summary>
        /// The cell is a number and too short for the barcode. Excel drops zeros at the start of a number, so digits
        /// can be missing. They must not be guessed.
        /// </summary>
        DigitsMissing,

        /// <summary>Excel keeps only 15 digits of a number. The others are lost.</summary>
        DigitsLost,
    }

    /// <summary>One cell of the list.</summary>
    /// <param name="Text">What Excel shows, but always with all digits, never like 8.9E+12.</param>
    /// <param name="Digits">For a number without a fraction: its digits, without separators. Otherwise null.</param>
    /// <param name="IsCutOff">The number is too long for Excel, so its last digits are wrong.</param>
    public sealed record ListCell(string Text, string? Digits = null, bool IsCutOff = false)
    {
        public static readonly ListCell Blank = new("");

        /// <summary>The value for a barcode. Check it with Barcode.Check afterwards.</summary>
        public CellProblem GetBarcode(BarcodeKind kind, out string value)
        {
            value = (Digits ?? Text).Trim();
            if (Digits is null) return CellProblem.None;
            if (IsCutOff) return CellProblem.DigitsLost;
            // The user has told Excel to show zeros at the start, so these are known.
            if (Text.Length > value.Length && Text.All(char.IsAsciiDigit)) value = Text;
            var length = kind switch { BarcodeKind.Ean13 => 13, BarcodeKind.UpcA => 12, _ => 0 };
            return value.Length < length ? CellProblem.DigitsMissing : CellProblem.None;
        }
    }

    /// <param name="Rows">All rows with something in them, from the first one, which is often the headings. All have the same length.</param>
    public sealed record ListResult(ListProblem Problem, IReadOnlyList<IReadOnlyList<ListCell>> Rows);

    /// <summary>Reads the first sheet of an Excel file (.xlsx). Problems with the file are a result, never an exception.</summary>
    public static class ExcelList
    {
        // Above this a double can't tell all whole numbers apart, and Excel has already dropped digits.
        private const double MaxExact = 1e15;

        // How files of the old Office begin. A new file with a password is packed in one of these.
        private static readonly byte[] OldOffice = [0xD0, 0xCF, 0x11, 0xE0];

        /// <summary>Reads in the background.</summary>
        public static Task<ListResult> ReadAsync(string path) => Task.Run(() => Read(path));

        private static ListResult Read(string path)
        {
            try
            {
                // ReadWrite: Excel keeps an open file for itself, but lets others read what was last saved.
                using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                if (file.Length == 0) return Bad(ListProblem.Empty);
                var start = new byte[OldOffice.Length];
                if (file.ReadAtLeast(start, start.Length, throwOnEndOfStream: false) == start.Length && start.SequenceEqual(OldOffice))
                    return Bad(ListProblem.OldOrPassword);
                file.Position = 0;
                return ReadRows(file);
            }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
            {
                return Bad(ListProblem.NotFound);
            }
            catch (Exception ex) when (ex is IOException { HResult: SharingViolation or LockViolation } or UnauthorizedAccessException)
            {
                CrashLog.Write(ex, "Open Excel file", withMessage: false);
                return Bad(ListProblem.CannotOpen);
            }
            catch (Exception ex)
            {
                // ClosedXML has many kinds of errors for a damaged file.
                CrashLog.Write(ex, "Read Excel file", withMessage: false);
                return Bad(ListProblem.Damaged);
            }
        }

        private const int SharingViolation = unchecked((int)0x80070020);
        private const int LockViolation = unchecked((int)0x80070021);

        private static ListResult Bad(ListProblem problem) => new(problem, []);

        private static ListResult ReadRows(Stream file)
        {
            using var book = new XLWorkbook(file);
            var sheet = book.Worksheets.FirstOrDefault(sheet => sheet.Visibility == XLWorksheetVisibility.Visible);
            if (sheet?.RangeUsed() is not { } used) return Bad(ListProblem.Empty);

            var rows = new List<IReadOnlyList<ListCell>>();
            foreach (var row in used.Rows())
            {
                var cells = row.Cells().Select(ReadCell).ToArray();
                if (cells.Any(cell => cell.Text.Length > 0)) rows.Add(cells);
            }
            return rows.Count == 0 ? Bad(ListProblem.Empty) : new(ListProblem.None, rows);
        }

        private static ListCell ReadCell(IXLCell cell)
        {
            // The value that Excel saved. Formulas are not worked out again.
            var value = cell.CachedValue;
            if (value.IsBlank) return ListCell.Blank;
            if (value.IsText) return new(value.GetText());
            // An error such as #N/A is no text for a label.
            if (value.IsError) return ListCell.Blank;
            if (!value.IsNumber) return new(cell.GetFormattedString(CultureInfo.CurrentCulture));

            var number = value.GetNumber();
            var isCutOff = Math.Abs(number) >= MaxExact;
            var isWhole = number == Math.Floor(number);
            // As a decimal it has no E+12, and small errors such as 0.30000000000000004 are gone.
            var plain = isCutOff ? number.ToString("F0", CultureInfo.CurrentCulture)
                : ((decimal)number).ToString(CultureInfo.CurrentCulture);
            var digits = isWhole && number >= 0 ? number.ToString("F0", CultureInfo.InvariantCulture) : null;

            var format = cell.Style.NumberFormat;
            var isGeneral = format.NumberFormatId == 0 || format.Format.Equals("General", StringComparison.OrdinalIgnoreCase);
            var shown = isGeneral ? plain : cell.GetFormattedString(CultureInfo.CurrentCulture);
            return new(shown.Contains("E+") || shown.Contains("E-") ? plain : shown, digits, isCutOff);
        }
    }
}
