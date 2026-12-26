namespace LabelMakerPro
{
    /// <summary>One place on the label that gets its words from the list.</summary>
    /// <param name="Line">Only for an address, which can have a column for each of its lines: 0 to 3.</param>
    public readonly record struct ListSlot(LabelField Field, int Line = 0)
    {
        private const int AddressLines = 4;

        /// <summary>The places of a design, in the order of the table. The words of an offer are not among them: they are the same on all labels.</summary>
        public static IReadOnlyList<ListSlot> Of(LabelDesign design) =>
            design.Fields.Where(field => !IsAlwaysTyped(field)).SelectMany(field =>
                Enumerable.Range(0, field == LabelField.Address ? AddressLines : 1).Select(line => new ListSlot(field, line))).ToList();

        /// <summary>"OFFER" and "Before" always come from "Type it".</summary>
        public static bool IsAlwaysTyped(LabelField field) => field is LabelField.OfferWord or LabelField.BeforeWord;

        /// <summary>What is typed in this field is on all labels, unless the user chooses something else.</summary>
        public static bool IsUsuallyTyped(LabelField field) =>
            IsAlwaysTyped(field) || field is LabelField.BadgeHeading or LabelField.FileHeading or LabelField.JarHeading;
    }

    public enum SourceKind
    {
        /// <summary>A column of the list.</summary>
        Column,
        Empty,

        /// <summary>The words from "Type it", the same on all labels.</summary>
        Typed,
    }

    /// <summary>Where the words for a place on the label come from.</summary>
    /// <param name="Column">The number of the column in the file, from 1 for A. 0 if it is no column.</param>
    public sealed record SlotSource(SourceKind Kind, int Column = 0)
    {
        public static SlotSource Empty { get; } = new(SourceKind.Empty);
        public static SlotSource Typed { get; } = new(SourceKind.Typed);
    }

    public enum RowProblem
    {
        None,

        // With these a row can't be printed.
        Nothing,
        DigitsMissing,
        DigitsLost,
        BadBarcode,

        // These are for the user to decide.
        TooLong,
        LettersMissing,
        CellError,
    }

    /// <summary>What is wrong with a row.</summary>
    /// <param name="Text">For the user.</param>
    /// <param name="Field">Where it is wrong. Null if it is the whole row.</param>
    public sealed record RowCheck(RowProblem Problem, string Text = "", LabelField? Field = null)
    {
        public static RowCheck Good { get; } = new(RowProblem.None);

        /// <summary>The row can't be printed, whatever the user wants.</summary>
        public bool IsBlocked => Problem is RowProblem.Nothing or RowProblem.DigitsMissing or RowProblem.DigitsLost or RowProblem.BadBarcode;
    }

    /// <summary>
    /// How the rows of a list become labels: the design, the look, the sheet and where the words come from. Nothing in it
    /// changes, so it can be used in the background.
    /// </summary>
    public sealed class ListPlan
    {
        // Longer text has no room on any label, and measuring it would take long.
        private const int MostLetters = 1000;

        private readonly LabelDesign _design;
        private readonly LabelLook _look;
        private readonly LabelSheet _sheet;
        private readonly BarcodeKind _kind;
        // Only what is on the labels.
        private readonly Dictionary<LabelField, string> _typed;
        private readonly (ListSlot Slot, SlotSource Source, int Index)[] _sources;

        /// <param name="words">What is in "Type it".</param>
        public ListPlan(LabelList list, LabelDesign design, LabelWords words, LabelLook look, LabelSheet sheet)
        {
            (_design, _look, _sheet, _kind) = (design, look, sheet, words.KindIn(design));
            _sources =
            [
                .. ListSlot.Of(design).Select(slot => (slot, list.SourceOf(slot, words)))
                    .Select(pair => (pair.slot, pair.Item2, pair.Item2.Kind == SourceKind.Column ? list.IndexOf(pair.Item2.Column) : -1)),
            ];
            _typed = design.Fields.Where(ListSlot.IsAlwaysTyped)
                .Concat(_sources.Where(source => source.Source.Kind == SourceKind.Typed).Select(source => source.Slot.Field))
                .Distinct().ToDictionary(field => field, field => words[field]);
        }

        /// <summary>The same rows give the same labels.</summary>
        public bool IsSame(ListPlan? other) => HasSameWords(other) && _look == other!._look && _sheet == other._sheet;

        /// <summary>Only the look or the sheet can be different.</summary>
        public bool HasSameWords(ListPlan? other) => other is not null && _design == other._design && _kind == other._kind && _sources.SequenceEqual(other._sources)
            && _typed.Count == other._typed.Count && _typed.All(pair => other._typed.GetValueOrDefault(pair.Key) == pair.Value);

        /// <summary>The words from "Type it" that are on every label.</summary>
        public IEnumerable<string> TypedWords => _typed
            // "Before" is only there together with an old price.
            .Where(pair => !string.IsNullOrWhiteSpace(pair.Value) && (pair.Key != LabelField.BeforeWord
                || _sources.Any(source => source.Slot.Field == LabelField.OldPrice && source.Source.Kind != SourceKind.Empty)))
            .Select(pair => pair.Value);

        /// <summary>At least one column is on the label.</summary>
        public bool HasColumn => _sources.Any(source => source.Index >= 0);

        private static ListCell CellAt(ListRow row, int index) => index < 0 ? ListCell.Blank : row.Cells[index];

        /// <summary>The words of one row, as they are printed.</summary>
        public LabelWords WordsOf(ListRow row)
        {
            var words = new LabelWords { BarcodeKind = _kind };
            foreach (var field in _design.Fields) words[field] = _typed.GetValueOrDefault(field) ?? "";
            foreach (var (slot, _, index) in _sources.Where(source => source.Index >= 0))
            {
                var cell = CellAt(row, index);
                if (slot.Field == _design.CodeField)
                {
                    // The table says what is wrong. The label is shown without a barcode then.
                    words[slot.Field] = cell.GetBarcode(_kind, out var value) == CellProblem.None ? value : "";
                    continue;
                }
                if (cell.IsBlank || cell.IsError) continue;
                var text = cell.Text.Length > MostLetters ? cell.Text[..MostLetters] : cell.Text;
                // An address: its lines below each other, without the empty ones.
                words[slot.Field] = slot.Line > 0 && words[slot.Field].Length > 0 ? $"{words[slot.Field]}\n{text}" : text;
            }
            return words;
        }

        /// <summary>What can be seen from the cells alone. It is quick.</summary>
        public RowCheck CheckCells(ListRow row)
        {
            var isNothing = true;
            RowCheck? error = null;
            foreach (var (slot, _, index) in _sources)
            {
                var cell = CellAt(row, index);
                if (cell.IsBlank) continue;
                isNothing = false;
                if (cell.IsError)
                {
                    error ??= new(RowProblem.CellError, Messages.CellHasError(NameOf(slot.Field)), slot.Field);
                    continue;
                }
                if (slot.Field != _design.CodeField) continue;

                var problem = cell.GetBarcode(_kind, out var value);
                if (problem == CellProblem.DigitsMissing)
                    return new(RowProblem.DigitsMissing, Messages.DigitsMissing(value.Length, ListCell.GetLength(_kind), cell.Digits is not null), slot.Field);
                if (problem == CellProblem.DigitsLost) return new(RowProblem.DigitsLost, Messages.DigitsLost, slot.Field);
                var wrong = Barcode.Check(_kind, value, out _);
                if (wrong != BarcodeProblem.None) return new(RowProblem.BadBarcode, Messages.BarcodeInList(_kind, wrong, value.Length), slot.Field);
            }
            return isNothing ? new(RowProblem.Nothing, Messages.NothingInRow) : error ?? RowCheck.Good;
        }

        /// <summary>The label of a row, and everything that is wrong with it.</summary>
        public (DrawnLabel Label, RowCheck Check) Make(ListRow row)
        {
            var words = WordsOf(row);
            var label = LabelLayout.Make(_design, words, _look, _sheet, LabelView.Print);
            var check = CheckCells(row);
            if (check.IsBlocked) return (label, check);
            if (_design.CodeField is { } code && label.BarcodeProblem is not (BarcodeProblem.None or BarcodeProblem.Empty))
                return (label, new(RowProblem.BadBarcode, Messages.BarcodeInList(_kind, label.BarcodeProblem, words[code].Length), code));
            if (check.Problem != RowProblem.None) return (label, check);

            foreach (var (slot, _, index) in _sources)
            {
                if (slot.Field != _design.CodeField && CellAt(row, index).Text.Length > MostLetters || IsTooLong(label, slot.Field))
                    return (label, new(RowProblem.TooLong, Messages.TooLongInList(NameOf(slot.Field)), slot.Field));
            }
            foreach (var field in _design.Fields)
            {
                if (label.IsMissing(words, field)) return (label, new(RowProblem.LettersMissing, Messages.LettersMissingInList(NameOf(field)), field));
            }
            return (label, check);
        }

        private static bool IsTooLong(DrawnLabel label, LabelField field) => LabelDesign.PartsOf(field).Any(label.TooLong.Contains);

        private string NameOf(LabelField field) => Messages.FieldName(field, _design.Kind, _kind);

        /// <summary>What a row is called in a message: its first words. Empty if there are none.</summary>
        public string TitleOf(ListRow row) => _sources.Where(source => source.Slot.Field != _design.CodeField)
            .Select(source => CellAt(row, source.Index)).Where(cell => !cell.IsBlank && !cell.IsError)
            .Select(cell => Messages.OneLine(cell.Text)).FirstOrDefault() ?? "";
    }
}
