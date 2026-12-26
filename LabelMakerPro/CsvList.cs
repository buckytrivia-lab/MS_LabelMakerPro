using System.Globalization;
using System.Text;

namespace LabelMakerPro
{
    /// <summary>
    /// Reads a .csv file. It finds by itself how the letters are written and what is between the columns. Everything is text,
    /// so zeros at the start stay.
    /// </summary>
    public static class CsvList
    {
        // How much is looked at to find the sign between the columns.
        private const int TestLines = 30;

        // How much is looked at to find out about UTF-16 without a mark at the start.
        private const int TestBytes = 4000;

        /// <exception cref="OperationCanceledException">The user has cancelled.</exception>
        public static ListResult Read(Stream file, CancellationToken cancel)
        {
            var data = new byte[file.Length];
            file.ReadExactly(data);
            var text = Decode(data);
            // Not a text, whatever its name says.
            if (text.Contains('\0')) return ListResult.Bad(ListProblem.Damaged);

            var start = 0;
            char? named = null;
            // Excel understands a first line that names the sign.
            if (text.StartsWith("sep=", StringComparison.OrdinalIgnoreCase) && text.Length > 4 && (text.Length == 5 || text[5] is '\r' or '\n'))
                (named, start) = (text[4], 5);

            var sign = named ?? FindSign(text, cancel);
            var rows = new List<(int Number, Dictionary<int, ListCell> Cells)>();
            // As Excel counts: a cell with several lines is one row, and the line with the name of the sign is none.
            var number = 0;
            foreach (var line in Lines(text, start, sign, cancel))
            {
                number++;
                var cells = new Dictionary<int, ListCell>();
                for (var index = 0; index < line.Count; index++)
                {
                    if (!string.IsNullOrWhiteSpace(line[index])) cells[index + 1] = new(line[index]);
                }
                if (cells.Count == 0) continue;
                rows.Add((number, cells));
                if (rows.Count == ExcelList.MostLines) break;
            }
            return ExcelList.Arrange(rows);
        }

        private static string Decode(byte[] data)
        {
            if (data.AsSpan().StartsWith((byte[])[0xef, 0xbb, 0xbf])) return Encoding.UTF8.GetString(data, 3, data.Length - 3);
            if (data.AsSpan().StartsWith((byte[])[0xff, 0xfe])) return Encoding.Unicode.GetString(data, 2, data.Length - 2);
            if (data.AsSpan().StartsWith((byte[])[0xfe, 0xff])) return Encoding.BigEndianUnicode.GetString(data, 2, data.Length - 2);

            // Without a mark: digits, commas and line ends have a zero as one of their two bytes.
            var length = Math.Min(data.Length, TestBytes) / 2 * 2;
            int first = 0, second = 0;
            for (var i = 0; i < length; i += 2)
            {
                if (data[i] == 0) first++;
                if (data[i + 1] == 0) second++;
            }
            if (second > length / 20 && first == 0) return Encoding.Unicode.GetString(data);
            if (first > length / 20 && second == 0) return Encoding.BigEndianUnicode.GetString(data);

            try
            {
                return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(data);
            }
            catch (DecoderFallbackException)
            {
                // The old encoding of this Windows, which is another one in each part of the world.
                var page = CultureInfo.CurrentCulture.TextInfo.ANSICodePage;
                var old = page > 0 ? CodePagesEncodingProvider.Instance.GetEncoding(page) : null;
                return (old ?? CodePagesEncodingProvider.Instance.GetEncoding(1252)!).GetString(data);
            }
        }

        // The one that gives nearly all lines the same number of columns. A comma is last: it can be in prices such as 6,40.
        private static char FindSign(string text, CancellationToken cancel)
        {
            const string signs = "\t;,";
            var most = (Sign: ',', Count: 0);
            foreach (var sign in signs)
            {
                var counts = Lines(text, 0, sign, cancel).Where(line => line.Any(cell => cell.Length > 0)).Take(TestLines)
                    .Select(line => line.Count).ToList();
                if (counts.Count == 0) continue;
                var usual = counts.GroupBy(count => count).MaxBy(group => group.Count())!;
                if (usual.Key > 1 && usual.Count() >= counts.Count * 0.9) return sign;
                if (counts.Sum() - counts.Count > most.Count) most = (sign, counts.Sum() - counts.Count);
            }
            return most.Sign;
        }

        private static IEnumerable<List<string>> Lines(string text, int start, char sign, CancellationToken cancel)
        {
            var at = start;
            if (start > 0) at = SkipLineEnd(text, at);
            var isEveryQuoteClosed = true;
            while (at < text.Length)
            {
                cancel.ThrowIfCancellationRequested();
                var line = new List<string>();
                while (true)
                {
                    line.Add(ReadCell(text, ref at, sign, ref isEveryQuoteClosed));
                    if (at >= text.Length || text[at] != sign) break;
                    at++;
                    // The file ends after a sign: one more empty cell.
                    if (at < text.Length) continue;
                    line.Add("");
                    break;
                }
                at = SkipLineEnd(text, at);
                yield return line;
            }
        }

        private static int SkipLineEnd(string text, int at)
        {
            if (at < text.Length && text[at] == '\r') at++;
            if (at < text.Length && text[at] == '\n') at++;
            return at;
        }

        // Stops at the sign, at the end of the line or at the end of the text.
        private static string ReadCell(string text, ref int at, char sign, ref bool isEveryQuoteClosed)
        {
            var start = at;
            while (at < text.Length && text[at] == ' ') at++;
            // Some programs write ="0123" so that Excel keeps the zeros.
            var isFormula = at + 1 < text.Length && text[at] == '=' && text[at + 1] == '"';
            if (isFormula) at++;
            if (isEveryQuoteClosed && at < text.Length && text[at] == '"' && ReadQuoted(text, ref at, sign, ref isEveryQuoteClosed) is { } quoted)
                return Cut(quoted);

            at = start;
            while (at < text.Length && text[at] != sign && text[at] is not ('\r' or '\n')) at++;
            return Cut(text[start..at]);
        }

        // Null if the quote is never closed: then it is only a sign, such as in 5" pipe.
        private static string? ReadQuoted(string text, ref int at, char sign, ref bool isEveryQuoteClosed)
        {
            var words = new StringBuilder();
            for (var i = at + 1; i < text.Length; i++)
            {
                if (text[i] != '"')
                {
                    words.Append(text[i]);
                    continue;
                }
                if (i + 1 < text.Length && text[i + 1] == '"')
                {
                    words.Append('"');
                    i++;
                    continue;
                }

                // What is between the quote and the sign belongs to the cell too.
                var end = i + 1;
                while (end < text.Length && text[end] != sign && text[end] is not ('\r' or '\n')) end++;
                words.Append(text.AsSpan(i + 1, end - i - 1).TrimEnd(' '));
                at = end;
                return words.ToString();
            }
            isEveryQuoteClosed = false;
            return null;
        }

        private static string Cut(string text) => text.Length > ExcelList.MostLetters ? text[..ExcelList.MostLetters] : text;
    }
}
