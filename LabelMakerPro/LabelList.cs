using System.ComponentModel;
using System.Text.RegularExpressions;

namespace LabelMakerPro
{
    /// <summary>One row of the list: its cells, its label, and whether it is printed. Use it on the UI thread.</summary>
    public sealed partial class ListRow(ListLine line) : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        public ListLine Line => line;
        public IReadOnlyList<ListCell> Cells => line.Cells;

        /// <summary>As Excel counts it.</summary>
        public int Number => line.Number;

        /// <summary>What the user has chosen. Null: rows without a problem are printed.</summary>
        public bool? Choice { get; private set; }

        public RowCheck Check { get; private set; } = RowCheck.Good;

        /// <summary>Null until it is made.</summary>
        public DrawnLabel? Label { get; private set; }

        /// <summary>It is printed.</summary>
        public bool IsTicked => !Check.IsBlocked && (Choice ?? Check.Problem == RowProblem.None);

        /// <summary>It has a problem and is not printed.</summary>
        public bool IsLeftOut => Check.Problem != RowProblem.None && !IsTicked;

        public void Choose(bool? choice)
        {
            Choice = choice;
            PropertyChanged?.Invoke(this, new(null));
        }

        /// <param name="label">Null: the one that is there stays.</param>
        public void Show(RowCheck check, DrawnLabel? label)
        {
            if (label is not null) Label = label;
            if (check == Check) return;
            Check = check;
            PropertyChanged?.Invoke(this, new(null));
        }
    }

    /// <summary>
    /// The user's list: a copy of its rows, which column goes where, and which rows are ticked. The file itself is never
    /// changed. Use it on the UI thread.
    /// </summary>
    public sealed partial class LabelList
    {
        // After this many milliseconds the table shows what is known.
        private const int PartTime = 150;

        private readonly List<ListRow> _all;
        // Only what the user has chosen, or what the app has found by the headings.
        private readonly Dictionary<ListSlot, SlotSource> _sources = [];

        // Those that the app has found. For another design it looks again.
        private readonly HashSet<ListSlot> _found = [];
        private (DesignKind Design, bool HasHeadings)? _foundFor;

        /// <param name="path">Null for the copy in a saved label.</param>
        /// <param name="columns">See <see cref="ListResult"/>.</param>
        public LabelList(string fileName, string? path, IReadOnlyList<ListLine> lines, IReadOnlyList<int> columns)
        {
            (FileName, Path, Columns) = (fileName, path, columns);
            _all = [.. lines.Select(line => new ListRow(line))];
            HasHeadings = LooksLikeHeadings();
        }

        public string FileName { get; }

        /// <summary>To open the file again. Null if it is not known: a saved label has only the name.</summary>
        public string? Path { get; }

        /// <summary>Their numbers in the file, from 1 for A.</summary>
        public IReadOnlyList<int> Columns { get; }

        /// <summary>The first row says what is in the columns.</summary>
        public bool HasHeadings
        {
            get;
            set
            {
                field = value;
                Rows = _all.Skip(value ? 1 : 0).Take(ExcelList.MostRows).ToList();
            }
        }

        /// <summary>Without the headings.</summary>
        public IReadOnlyList<ListRow> Rows { get; private set; } = [];

        /// <summary>The file has more rows than the app uses.</summary>
        public bool IsCut => _all.Count - (HasHeadings ? 1 : 0) > ExcelList.MostRows;

        public IReadOnlyDictionary<ListSlot, SlotSource> Sources => _sources;

        /// <summary>For a saved label, also with the headings.</summary>
        public IEnumerable<ListRow> AllRows => _all;

        /// <returns>-1 if there is no such column.</returns>
        public int IndexOf(int column)
        {
            for (var index = 0; index < Columns.Count; index++)
            {
                if (Columns[index] == column) return index;
            }
            return -1;
        }

        /// <summary>The place of a row in <see cref="Rows"/>, from 0.</summary>
        public int PlaceOf(ListRow row) => _all.IndexOf(row) - (HasHeadings ? 1 : 0);

        /// <summary>The heading of a column. Empty if there is none.</summary>
        public string HeadingOf(int column) => HasHeadings ? Messages.OneLine(_all[0].Cells[IndexOf(column)].Text) : "";

        /// <summary>The first words in a column below the headings.</summary>
        public string FirstWordsIn(int column)
        {
            var index = IndexOf(column);
            return Messages.OneLine(Rows.Select(row => row.Cells[index].Text).FirstOrDefault(text => !string.IsNullOrWhiteSpace(text)) ?? "");
        }

        // ---- The columns ----

        /// <param name="words">What is in "Type it".</param>
        public SlotSource SourceOf(ListSlot slot, LabelWords words)
        {
            var source = _sources.GetValueOrDefault(slot);
            if (source is null) return ListSlot.IsUsuallyTyped(slot.Field) && words.IsTyped(slot.Field) ? SlotSource.Typed : SlotSource.Empty;
            // It was typed once, and is empty now.
            return source.Kind == SourceKind.Typed && !words.IsTyped(slot.Field) ? SlotSource.Empty : source;
        }

        /// <summary>The user has chosen it.</summary>
        public void Choose(ListSlot slot, SlotSource source)
        {
            _sources[slot] = source;
            _found.Remove(slot);
        }

        /// <summary>Everything is chosen already for this design, in a saved label.</summary>
        internal void KeepColumns(DesignKind design) => _foundFor = (design, HasHeadings);

        /// <summary>
        /// Looks for the columns of a design by their headings, where nothing is chosen yet. Never takes the same column
        /// twice, and leaves out what is not sure. Does nothing if that is done already.
        /// </summary>
        /// <returns>True if it has looked.</returns>
        public bool FindColumns(LabelDesign design)
        {
            if (_foundFor == (design.Kind, HasHeadings)) return false;

            _foundFor = (design.Kind, HasHeadings);
            foreach (var slot in _found) _sources.Remove(slot);
            _found.Clear();
            if (!HasHeadings) return true;

            var slots = ListSlot.Of(design);
            var used = slots.Select(slot => _sources.GetValueOrDefault(slot)).OfType<SlotSource>().Select(source => source.Column).ToHashSet();
            var headings = Columns.Where(column => !used.Contains(column)).Select(column => (Column: column, Words: Simplify(HeadingOf(column))))
                .Where(heading => heading.Words.Length > 0).ToList();
            foreach (var slot in slots.Where(slot => !_sources.ContainsKey(slot)))
            {
                foreach (var word in HeadingsFor(slot, design.Kind))
                {
                    var found = headings.Where(heading => heading.Words == word).ToList();
                    if (found.Count == 0) continue;
                    // Two columns with the same heading: only the user knows which one.
                    if (found.Count == 1)
                    {
                        _sources[slot] = new(SourceKind.Column, found[0].Column);
                        _found.Add(slot);
                        headings.Remove(found[0]);
                    }
                    break;
                }
            }
            return true;
        }

        /// <summary>The kind of barcode that the chosen column has, if the kind now is right for none of its rows.</summary>
        /// <returns>Null if nothing should change.</returns>
        public BarcodeKind? FindKind(BarcodeKind now)
        {
            if (_sources.GetValueOrDefault(new(LabelField.Barcode)) is not { Kind: SourceKind.Column, Column: var column }) return null;

            var index = IndexOf(column);
            var cells = Rows.Select(row => row.Cells[index]).Where(cell => !cell.IsBlank && !cell.IsError).ToList();
            if (cells.Count == 0 || cells.Any(cell => IsGood(cell, now))) return null;
            foreach (var kind in new[] { BarcodeKind.Ean13, BarcodeKind.UpcA })
            {
                if (cells.Count(cell => IsGood(cell, kind)) > cells.Count / 2) return kind;
            }
            // With letters in them. Only digits are more likely a shop number with a mistake.
            return cells.All(cell => cell.Digits is null && cell.Text.Any(char.IsAsciiLetter) && IsGood(cell, BarcodeKind.Code128)) ? BarcodeKind.Code128 : null;

            static bool IsGood(ListCell cell, BarcodeKind kind) => cell.GetBarcode(kind, out var value) == CellProblem.None
                && Barcode.Check(kind, value, out _) == BarcodeProblem.None;
        }

        // ---- The labels ----

        private ListPlan? _plan;
        private IReadOnlyList<ListRow>? _planned;
        private CancellationTokenSource? _stop;

        /// <summary>Some more rows have their label now, or all of them.</summary>
        public event EventHandler? Checked;

        /// <summary>All rows have their label, and what is wrong with them is known.</summary>
        public bool IsChecked { get; private set; }

        /// <summary>Ends when all rows are checked, or when others have to be checked first.</summary>
        public Task Checking { get; private set; } = Task.CompletedTask;

        /// <summary>
        /// Makes the label of every row in the background, one part after the other, so that the window can be used. Does
        /// nothing if that is done already.
        /// </summary>
        public void Check(ListPlan plan)
        {
            if (plan.IsSame(_plan) && ReferenceEquals(_planned, Rows)) return;

            _stop?.Cancel();
            _stop = new();
            // What the cells say is known at once. Not after a change of the look: the rows would blink.
            if (!plan.HasSameWords(_plan) || !ReferenceEquals(_planned, Rows))
            {
                foreach (var row in Rows) row.Show(plan.CheckCells(row), null);
            }
            (_plan, _planned, IsChecked) = (plan, Rows, false);
            Checking = CheckAsync(plan, Rows, _stop.Token);
        }

        /// <summary>The list is not used any more.</summary>
        public void StopChecking()
        {
            _stop?.Cancel();
            if (!IsChecked) (_plan, _planned) = (null, null);
        }

        private async Task CheckAsync(ListPlan plan, IReadOnlyList<ListRow> rows, CancellationToken stop)
        {
            for (var start = 0; start < rows.Count;)
            {
                var from = start;
                var made = await Task.Run(() =>
                {
                    var labels = new List<(DrawnLabel Label, RowCheck Check)>();
                    var began = Environment.TickCount64;
                    while (from + labels.Count < rows.Count && !stop.IsCancellationRequested && Environment.TickCount64 - began < PartTime)
                        labels.Add(plan.Make(rows[from + labels.Count]));
                    return labels;
                });
                if (stop.IsCancellationRequested) return;
                foreach (var (label, check) in made) rows[start++].Show(check, label);
                IsChecked = start == rows.Count;
                Checked?.Invoke(this, EventArgs.Empty);
            }
        }

        // ---- The headings ----

        // From the best word to the last one. Small letters, without signs.
        private static string[] HeadingsFor(ListSlot slot, DesignKind design) => slot.Field switch
        {
            LabelField.Address => slot.Line switch
            {
                0 => ["name and address", "name", "full name", "customer name", "customer", "company name", "company", "recipient", "contact name", "contact", "first line", "line 1"],
                1 => ["address", "street address", "street", "address line 1", "address 1", "address1", "road", "second line", "line 2"],
                2 => ["city", "town", "town city", "city town", "place", "village", "third line", "line 3"],
                _ => ["postcode", "post code", "postal code", "postalcode", "zip", "zip code", "zipcode", "pin", "pin code", "pincode", "fourth line", "line 4"],
            },
            LabelField.ProductName => ["product name", "product", "item name", "item", "name", "article", "article name", "title", "products", "items", "description"],
            LabelField.Details =>
            [
                "size or details", "details", "detail", "size", "size details", "variant", "description", "product description", "pack size", "pack", "colour", "color",
                "weight", "info", "information",
            ],
            // MRP is the printed price in India. Beside an offer it is the old one.
            LabelField.Price => design == DesignKind.OfferTag
                ? ["new price", "now", "offer price", "sale price", "special price", "price now", "now price", "discount price", "discounted price", "offer", "selling price", "our price", "price"]
                : ["price", "selling price", "sale price", "our price", "unit price", "retail price", "new price", "now", "mrp", "rate"],
            LabelField.OldPrice =>
                ["old price", "was", "before", "price before", "was price", "price was", "regular price", "original price", "usual price", "normal price", "list price", "full price", "rrp", "msrp", "mrp"],
            LabelField.Barcode =>
            [
                "barcode", "bar code", "barcode number", "ean", "ean13", "ean 13", "ean code", "ean number", "upc", "upc a", "upca", "upc code", "upc number", "gtin", "gtin 13", "gtin 12",
                "ean upc", "upc ean",
            ],
            LabelField.QrText => ["qr text or web address", "qr text", "qr code", "qr", "web address", "website", "url", "link", "web", "web site"],
            LabelField.QrLine1 => ["first line", "line 1", "title", "name", "heading", "text"],
            LabelField.QrLine2 => ["second line", "line 2"],
            LabelField.QrLine3 => ["third line", "line 3"],
            LabelField.BadgeHeading => ["small heading", "heading"],
            LabelField.BadgeName => ["name", "full name", "guest", "guest name", "visitor", "visitor name", "employee", "employee name", "person", "participant"],
            LabelField.BadgeLine => ["line below the name", "job title", "job", "role", "position", "department", "team", "company", "company name", "organisation", "organization"],
            LabelField.FileHeading => ["small heading", "heading", "department", "category"],
            LabelField.FileTitle => ["title", "file title", "file name", "file", "folder", "name", "subject"],
            LabelField.FileLine => ["line below the title", "period", "dates", "date", "year", "details", "description"],
            LabelField.JarHeading => ["small heading", "heading"],
            LabelField.JarName => ["name", "product name", "product", "item", "title"],
            LabelField.JarLine => ["line at the bottom", "date", "made on", "best before", "details", "description"],
            LabelField.BlankText => ["text", "words", "label", "label text", "name", "product name", "product", "item", "title", "description"],
            _ => [],
        };

        private static readonly Lazy<HashSet<string>> Known = new(() =>
        [
            .. LabelDesign.All.SelectMany(design => ListSlot.Of(design).SelectMany(slot => HeadingsFor(slot, design.Kind))),
            "sku", "code", "item number", "item code", "article number", "product code", "quantity", "qty", "stock", "number", "no", "id", "country", "state", "county",
            "phone", "email", "first name", "last name", "surname", "brand", "category",
        ]);

        // "Price (USD)" is "price".
        private static string Simplify(string heading)
        {
            var words = NotLetterPattern().Replace(heading.ToLowerInvariant().Replace("'", ""), " ").Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
            if (words.Count > 1) words.RemoveAll(word => word is "usd" or "gbp" or "eur" or "inr" or "rs" or "aud" or "cad" or "the" or "of" or "in");
            return string.Join(" ", words);
        }

        [GeneratedRegex(@"[^\p{L}\p{M}\p{Nd}]+")]
        private static partial Regex NotLetterPattern();

        // One of the usual words, or words above numbers.
        private bool LooksLikeHeadings()
        {
            if (_all.Count < 2) return false;
            var first = _all[0].Cells;
            var known = first.Count(cell => Known.Value.Contains(Simplify(cell.Text)));
            // Such as $2.00 or a barcode. "Price 2026" can be a heading.
            var hasNumbers = first.Any(cell => cell.IsError || cell.Text.Any(char.IsDigit) && !cell.Text.Any(char.IsLetter));
            // A product can have a name such as "Folder". Then there is a price or a barcode beside it.
            if (known > (hasNumbers ? 1 : 0)) return true;
            if (hasNumbers) return false;
            var others = _all.Skip(1).Take(50).ToList();
            return Enumerable.Range(0, first.Count).Any(index => !first[index].IsBlank && !first[index].Text.Any(char.IsDigit)
                && others.Count(row => row.Cells[index].Text.Any(char.IsDigit)) > others.Count / 2);
        }

        // ---- The same file again, or the next one ----

        /// <summary>Takes the columns from the list before, where this one has the same.</summary>
        /// <param name="isSameFile">Also whether the first row has headings, and the ticks as well as possible.</param>
        /// <returns>The places whose column is not there any more.</returns>
        public IReadOnlyList<ListSlot> TakeOver(LabelList before, bool isSameFile)
        {
            if (isSameFile && _all.Count > 1) HasHeadings = before.HasHeadings;
            var gone = new List<ListSlot>();
            foreach (var (slot, source) in before._sources)
            {
                // Another file can have a column for what was left empty.
                if (source.Kind == SourceKind.Empty && !isSameFile) continue;
                if (source.Kind != SourceKind.Column) _sources[slot] = source;
                else if (Find(before, source.Column) is { } column) _sources[slot] = source with { Column = column };
                else gone.Add(slot);
                // What the app has found may be found again for another design.
                if (_sources.ContainsKey(slot) && before._found.Contains(slot)) _found.Add(slot);
            }
            if (isSameFile) TakeTicks(before);
            return gone;
        }

        // By its heading. Without headings by its place.
        private int? Find(LabelList before, int column)
        {
            if (HasHeadings != before.HasHeadings) return null;
            var heading = Simplify(before.HeadingOf(column));
            if (heading.Length == 0) return Columns.Contains(column) && HeadingOf(column).Length == 0 ? column : null;
            var found = Columns.Where(other => Simplify(HeadingOf(other)) == heading).ToList();
            return found.Contains(column) ? column : found.Count == 1 ? found[0] : null;
        }

        // Rows can be new, gone, changed or at another place. First the rows that are the same, then those with the same
        // words in a column, and then those at the same place.
        private void TakeTicks(LabelList before)
        {
            var left = before.Rows.Where(row => row.Choice is not null).ToList();
            var free = Rows.ToHashSet();
            Match(row => string.Join('\u001f', row.Cells.Select(cell => cell.Text)), before, true);
            // Many products can have the same price or size. A barcode says most.
            foreach (var (slot, source) in _sources.Where(pair => pair.Key.Field is not (LabelField.Price or LabelField.OldPrice or LabelField.Details))
                .OrderByDescending(pair => pair.Key.Field == LabelField.Barcode).ToList())
            {
                if (source.Kind != SourceKind.Column || before._sources.GetValueOrDefault(slot) is not { Kind: SourceKind.Column } old) continue;
                // Its place in the older list can be another one.
                var (index, oldIndex) = (IndexOf(source.Column), before.IndexOf(old.Column));
                Match(row => row.Cells[free.Contains(row) ? index : oldIndex].Text, before, false);
            }
            if (Rows.Count != before.Rows.Count) return;
            foreach (var row in left.ToList())
            {
                if (free.FirstOrDefault(other => other.Number == row.Number) is { } same) Take(row, same);
            }

            // Only words that are in one row, or the wrong row could lose its tick.
            void Match(Func<ListRow, string> wordsOf, LabelList from, bool canRepeat)
            {
                if (left.Count == 0) return;
                var now = free.OrderBy(row => row.Number).GroupBy(wordsOf).ToDictionary(group => group.Key, group => group.ToList());
                var then = from.Rows.GroupBy(wordsOf).ToDictionary(group => group.Key, group => group.ToList());
                foreach (var row in left.ToList())
                {
                    var words = wordsOf(row);
                    if (string.IsNullOrWhiteSpace(words) || !now.TryGetValue(words, out var same)) continue;
                    var place = then[words].IndexOf(row);
                    if (canRepeat ? place < same.Count : same.Count == 1 && then[words].Count == 1) Take(row, same[place]);
                }
            }

            void Take(ListRow from, ListRow to)
            {
                to.Choose(from.Choice);
                left.Remove(from);
                free.Remove(to);
            }
        }
    }

    /// <summary>Whether the labels in the steps are typed or come from a list. A list stays while the user types.</summary>
    public sealed class LabelSource
    {
        /// <summary>Null if none is open.</summary>
        public LabelList? List { get; set; }

        /// <summary>The user has chosen "Use a list", also if none is open yet.</summary>
        public bool UsesList { get; set; }

        /// <summary>The rows are printed, and not what is typed.</summary>
        public LabelList? ListInUse => UsesList ? List : null;

        public void Clear() => (List, UsesList) = (null, false);
    }
}
