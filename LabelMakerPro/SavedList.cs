using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LabelMakerPro
{
    /// <summary>Where the words for a place on the label come from, see <see cref="SlotSource"/>.</summary>
    public sealed record SavedSource(LabelField Field, int Line, SourceKind Kind, int Column);

    /// <param name="Choice">What the user has chosen for its tick. Null if nothing.</param>
    public sealed record SavedRow(int Number, bool? Choice, IReadOnlyList<ListCell> Cells);

    /// <summary>
    /// The list in the file of a saved label, with a copy of its rows: the label can be printed again without the Excel file.
    /// Only the name of that file is saved, not where it is.
    /// </summary>
    public sealed record SavedList
    {
        public required string FileName { get; init; }

        /// <summary>False if the user has gone back to "Type it".</summary>
        public bool IsUsed { get; init; } = true;

        public bool HasHeadings { get; init; }
        public int Copies { get; init; } = 1;

        /// <summary>The numbers of the columns in the Excel file, from 1.</summary>
        public required List<int> Columns { get; init; }
        public List<SavedSource> Sources { get; init; } = [];

        /// <summary>Also the row with the headings.</summary>
        public required List<SavedRow> Rows { get; init; }

        /// <summary>How many rows are used, without the headings.</summary>
        [JsonIgnore]
        public int Count => Math.Min(Rows.Count - (HasHeadings ? 1 : 0), ExcelList.MostRows);

        internal bool IsRight =>
            FileName.Length > 0 && Copies is >= 1 and <= LabelJob.MostLabels
            && Columns.Count is > 0 and <= ExcelList.MostColumns && Columns.All(column => column > 0) && Columns.Distinct().Count() == Columns.Count
            && Rows.Count > (HasHeadings ? 1 : 0) && Rows.Count <= ExcelList.MostLines && Rows.All(row => row is not null && row.Cells.Count == Columns.Count)
            && Sources.All(source => source is not null && Enum.IsDefined(source.Field) && Enum.IsDefined(source.Kind) && source.Line is >= 0 and <= 3
                && (source.Kind != SourceKind.Column || Columns.Contains(source.Column)))
            && Sources.DistinctBy(source => (source.Field, source.Line)).Count() == Sources.Count;

        public static SavedList Make(LabelList list, bool isUsed, int copies) => new()
        {
            FileName = list.FileName,
            IsUsed = isUsed,
            HasHeadings = list.HasHeadings,
            Copies = copies,
            Columns = [.. list.Columns],
            // Always in the same order, so that two files can be compared.
            Sources =
            [
                .. list.Sources.OrderBy(pair => pair.Key.Field).ThenBy(pair => pair.Key.Line)
                    .Select(pair => new SavedSource(pair.Key.Field, pair.Key.Line, pair.Value.Kind, pair.Value.Column)),
            ],
            Rows = [.. list.AllRows.Select(row => new SavedRow(row.Number, row.Choice, row.Cells))],
        };

        /// <param name="design">The one of the saved label. For it, no more columns are looked for.</param>
        public LabelList Open(DesignKind design)
        {
            var list = new LabelList(FileName, null, Rows.Select(row => new ListLine(row.Number, row.Cells)).ToList(), Columns) { HasHeadings = HasHeadings };
            foreach (var source in Sources) list.Choose(new(source.Field, source.Line), new(source.Kind, source.Column));
            foreach (var (row, saved) in list.AllRows.Zip(Rows)) row.Choose(saved.Choice);
            list.KeepColumns(design);
            return list;
        }
    }

    /// <summary>
    /// Each row in one line of the file: its number, its tick (true, false or null) and its cells. A cell is its text, or for
    /// a whole number also its digits: ["$6", "6"], ["8.9E+15", "8901234000120999", "cut"], ["", "", "error"].
    /// </summary>
    internal sealed class SavedRowConverter : JsonConverter<SavedRow>
    {
        private const string CutOff = "cut";
        private const string Error = "error";

        // Letters of all languages stay as they are. The file is never part of a web page.
        private static readonly JsonSerializerOptions Compact = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

        public override SavedRow Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
        {
            using var row = JsonDocument.ParseValue(ref reader);
            if (row.RootElement.ValueKind != JsonValueKind.Array || row.RootElement.GetArrayLength() < 2) throw new JsonException();
            if (row.RootElement[0].ValueKind != JsonValueKind.Number || !row.RootElement[0].TryGetInt32(out var number)) throw new JsonException();
            bool? choice = row.RootElement[1].ValueKind switch
            {
                JsonValueKind.True => true, JsonValueKind.False => false, JsonValueKind.Null => null, _ => throw new JsonException(),
            };
            return new(number, choice, row.RootElement.EnumerateArray().Skip(2).Select(ReadCell).ToArray());
        }

        private static ListCell ReadCell(JsonElement cell)
        {
            if (cell.ValueKind == JsonValueKind.String) return cell.GetString() is { Length: > 0 } text ? new(text) : ListCell.Blank;
            if (cell.ValueKind != JsonValueKind.Array || cell.GetArrayLength() is < 2 or > 3
                || cell.EnumerateArray().Any(part => part.ValueKind != JsonValueKind.String)) throw new JsonException();
            var digits = cell[1].GetString()!;
            var mark = cell.GetArrayLength() == 3 ? cell[2].GetString() : "";
            if (!digits.All(char.IsAsciiDigit)) throw new JsonException();
            return new(cell[0].GetString()!, digits.Length > 0 ? digits : null, mark == CutOff, mark == Error);
        }

        public override void Write(Utf8JsonWriter writer, SavedRow value, JsonSerializerOptions options)
        {
            object?[] row = [value.Number, value.Choice, .. value.Cells.Select(WriteCell)];
            writer.WriteRawValue(JsonSerializer.Serialize(row, Compact));
        }

        private static object WriteCell(ListCell cell) =>
            cell.IsError ? new[] { "", "", Error }
            : cell.IsCutOff ? new[] { cell.Text, cell.Digits ?? "", CutOff }
            : cell.Digits is not null ? new[] { cell.Text, cell.Digits }
            : cell.Text;
    }
}
