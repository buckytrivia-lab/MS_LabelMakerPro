using System.Globalization;
using System.IO.Compression;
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

        /// <summary>Neither .xlsx nor .csv.</summary>
        WrongKind,
        TooLarge,
    }

    public enum CellProblem
    {
        None,

        /// <summary>
        /// The barcode needs more digits. Excel drops zeros at the start of a number, so digits can be missing. They must
        /// not be guessed, and neither must the last one.
        /// </summary>
        DigitsMissing,

        /// <summary>Excel keeps only 15 digits of a number. The others are lost.</summary>
        DigitsLost,
    }

    /// <summary>One cell of the list.</summary>
    /// <param name="Text">What Excel shows, but always with all digits, never like 8.9E+12.</param>
    /// <param name="Digits">For a number without a fraction: its digits, without separators. Otherwise null.</param>
    /// <param name="IsCutOff">The number is too long for Excel, so its last digits are wrong.</param>
    /// <param name="IsError">Excel shows an error such as #N/A. It is no text for a label.</param>
    public sealed partial record ListCell(string Text, string? Digits = null, bool IsCutOff = false, bool IsError = false)
    {
        public static readonly ListCell Blank = new("");

        public bool IsBlank => !IsError && string.IsNullOrWhiteSpace(Text);

        /// <summary>The value for a barcode. Check it with Barcode.Check afterwards.</summary>
        public CellProblem GetBarcode(BarcodeKind kind, out string value)
        {
            value = (Digits ?? Text).Trim();
            if (IsCutOff) return CellProblem.DigitsLost;
            // In a .csv file, Excel writes a long number like this.
            if (kind != BarcodeKind.Qr && ShortenedPattern().IsMatch(value)) return CellProblem.DigitsLost;
            // The user has told Excel to show zeros at the start, so these are known.
            if (Digits is not null && Text.Length > value.Length && Text.All(char.IsAsciiDigit)) value = Text;
            var length = GetLength(kind);
            return value.Length > 0 && value.Length < length && value.All(char.IsAsciiDigit) ? CellProblem.DigitsMissing : CellProblem.None;
        }

        /// <summary>How many digits a barcode in a list needs, with the last one. 0 if it can have any length.</summary>
        public static int GetLength(BarcodeKind kind) => kind switch { BarcodeKind.Ean13 => 13, BarcodeKind.UpcA => 12, _ => 0 };

        [System.Text.RegularExpressions.GeneratedRegex(@"\A[0-9](?:[.,][0-9]+)?[Ee]\+[0-9]{2,3}\z")]
        private static partial System.Text.RegularExpressions.Regex ShortenedPattern();
    }

    /// <param name="Number">The number of the row in the file, as Excel shows it.</param>
    public sealed record ListLine(int Number, IReadOnlyList<ListCell> Cells);

    /// <param name="Lines">The rows with something in them, from the first one, which is often the headings.</param>
    /// <param name="Columns">The columns with something in them, from 1 for A. Every line has a cell for each.</param>
    public sealed record ListResult(ListProblem Problem, IReadOnlyList<ListLine> Lines, IReadOnlyList<int> Columns)
    {
        public static ListResult Bad(ListProblem problem) => new(problem, [], []);
    }

    /// <summary>
    /// Reads a list: the first sheet of an Excel file (.xlsx) here, and a .csv file with <see cref="CsvList"/>. Problems with
    /// the file are a result, never an exception. The file is only read.
    /// </summary>
    public static class ExcelList
    {
        /// <summary>How many rows are used, without the headings.</summary>
        public const int MostRows = 2000;

        /// <summary>The headings, and one more to know that there are more.</summary>
        internal const int MostLines = MostRows + 2;

        internal const int MostColumns = 100;

        /// <summary>As much as a cell of Excel can have.</summary>
        internal const int MostLetters = 32767;

        // A larger file would need too much memory: ClosedXML reads all of it, and unpacked it is much larger.
        private const long LargestFile = 20_000_000;
        private const long LargestUnpacked = 100_000_000;

        // Above this a double can't tell all whole numbers apart, and Excel has already dropped digits.
        private const double MaxExact = 1e15;

        // How files of the old Office begin. A new file with a password is packed in one of these.
        private static readonly byte[] OldOffice = [0xD0, 0xCF, 0x11, 0xE0];
        private static readonly byte[] Packed = [(byte)'P', (byte)'K', 3, 4];

        /// <summary>The kinds of files for the window where the user chooses one.</summary>
        public static readonly string[] FileTypes = [".xlsx", ".xlsm", ".csv", ".xls", ".txt"];

        /// <summary>Reads in the background.</summary>
        /// <exception cref="OperationCanceledException">The user has cancelled.</exception>
        public static Task<ListResult> ReadAsync(string path, CancellationToken cancel) =>
            // ClosedXML can't stop in the middle. Then it goes on for a moment, and nobody waits for it.
            // With the token, stopping is no error that nobody has looked at.
            Task.Run(() => Read(path, cancel), cancel).WaitAsync(cancel);

        private static ListResult Read(string path, CancellationToken cancel)
        {
            try
            {
                // ReadWrite: Excel keeps an open file for itself, but lets others read what was last saved.
                using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                if (file.Length == 0) return ListResult.Bad(ListProblem.Empty);
                var start = new byte[4];
                var length = file.ReadAtLeast(start, start.Length, throwOnEndOfStream: false);
                file.Position = 0;
                var type = Path.GetExtension(path).ToLowerInvariant();
                if (start.SequenceEqual(OldOffice) || type == ".xls") return ListResult.Bad(ListProblem.OldOrPassword);
                var isPacked = length == start.Length && start.SequenceEqual(Packed);
                if (!isPacked && type is not (".csv" or ".txt"))
                    return ListResult.Bad(type is ".xlsx" or ".xlsm" ? ListProblem.Damaged : ListProblem.WrongKind);
                if (file.Length > LargestFile) return ListResult.Bad(ListProblem.TooLarge);
                if (!isPacked) return CsvList.Read(file, cancel);
                if (!IsWorkbook(file, out var unpacked)) return ListResult.Bad(type is ".xlsx" or ".xlsm" ? ListProblem.Damaged : ListProblem.WrongKind);
                return unpacked > LargestUnpacked ? ListResult.Bad(ListProblem.TooLarge) : ReadLines(file, cancel);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
            {
                return ListResult.Bad(ListProblem.NotFound);
            }
            catch (Exception ex) when (ex is IOException { HResult: SharingViolation or LockViolation } or UnauthorizedAccessException)
            {
                CrashLog.Write(ex, "Open list", withMessage: false);
                return ListResult.Bad(ListProblem.CannotOpen);
            }
            catch (Exception ex)
            {
                // ClosedXML has many kinds of errors for a damaged file.
                CrashLog.Write(ex, "Read list", withMessage: false);
                return ListResult.Bad(ListProblem.Damaged);
            }
        }

        private const int SharingViolation = unchecked((int)0x80070020);
        private const int LockViolation = unchecked((int)0x80070021);

        private static bool IsWorkbook(Stream file, out long unpacked)
        {
            using var parts = new ZipArchive(file, ZipArchiveMode.Read, leaveOpen: true);
            unpacked = parts.Entries.Sum(part => part.Length);
            var isWorkbook = parts.Entries.Any(part => part.FullName.EndsWith("workbook.xml", StringComparison.OrdinalIgnoreCase));
            file.Position = 0;
            return isWorkbook;
        }

        private static ListResult ReadLines(Stream file, CancellationToken cancel)
        {
            using var book = new XLWorkbook(file);
            cancel.ThrowIfCancellationRequested();
            var sheet = book.Worksheets.FirstOrDefault(sheet => sheet.Visibility == XLWorksheetVisibility.Visible);
            if (sheet is null) return ListResult.Bad(ListProblem.Empty);

            // Row by row, and only the cells that have something: a list can have a single word far to the right.
            var rows = new List<(int Number, Dictionary<int, ListCell> Cells)>();
            foreach (var cell in sheet.CellsUsed(XLCellsUsedOptions.Contents))
            {
                var read = ReadCell(cell);
                if (read.IsBlank) continue;
                var address = cell.Address;
                if (rows.Count == 0 || rows[^1].Number != address.RowNumber)
                {
                    if (rows.Count == MostLines) break;
                    cancel.ThrowIfCancellationRequested();
                    rows.Add((address.RowNumber, []));
                }
                rows[^1].Cells[address.ColumnNumber] = read;
            }
            return Arrange(rows);
        }

        /// <summary>Lines of the same length, without the columns that have nothing in them.</summary>
        internal static ListResult Arrange(List<(int Number, Dictionary<int, ListCell> Cells)> rows)
        {
            if (rows.Count == 0) return ListResult.Bad(ListProblem.Empty);
            int[] columns = [.. rows.SelectMany(row => row.Cells.Keys).Distinct().Order().Take(MostColumns)];
            return new(ListProblem.None,
                rows.Select(row => new ListLine(row.Number, columns.Select(column => row.Cells.GetValueOrDefault(column) ?? ListCell.Blank).ToArray())).ToList(),
                columns);
        }

        // Excel shows some dates as Windows does in this region. ClosedXML always puts the month first.
        private static string? GetRegionFormat(IXLNumberFormat format) => format.NumberFormatId switch
        {
            14 => "d",
            22 => "g",
            _ when format.Format.StartsWith("[$-F800]", StringComparison.OrdinalIgnoreCase) => "D",
            _ when format.Format.StartsWith("[$-F400]", StringComparison.OrdinalIgnoreCase) => "T",
            _ => null,
        };

        private static ListCell ReadCell(IXLCell cell)
        {
            // The value that Excel saved. Formulas are not worked out again.
            var value = cell.CachedValue;
            if (value.IsBlank) return ListCell.Blank;
            if (value.IsText) return new(value.GetText());
            if (value.IsError) return new("", IsError: true);
            if (value.IsDateTime && GetRegionFormat(cell.Style.NumberFormat) is { } region)
                return new(value.GetDateTime().ToString(region, CultureInfo.CurrentCulture));
            if (!value.IsNumber) return new(cell.GetFormattedString(CultureInfo.CurrentCulture).Trim());

            var number = value.GetNumber();
            var isCutOff = Math.Abs(number) >= MaxExact;
            var isWhole = number == Math.Floor(number);
            // As a decimal it has no E+12, and small errors such as 0.30000000000000004 are gone.
            var plain = isCutOff ? number.ToString("F0", CultureInfo.CurrentCulture)
                : ((decimal)number).ToString(CultureInfo.CurrentCulture);
            var digits = isWhole && number >= 0 ? number.ToString("F0", CultureInfo.InvariantCulture) : null;

            var format = cell.Style.NumberFormat;
            var isGeneral = format.NumberFormatId == 0 || format.Format.Equals("General", StringComparison.OrdinalIgnoreCase);
            // Some formats have spaces around the number, to put prices below each other.
            var shown = isGeneral ? plain : cell.GetFormattedString(CultureInfo.CurrentCulture).Trim();
            return new(shown.Contains("E+") || shown.Contains("E-") ? plain : shown, digits, isCutOff);
        }
    }
}
