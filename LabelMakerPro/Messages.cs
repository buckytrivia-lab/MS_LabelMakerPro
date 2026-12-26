using System.Globalization;

namespace LabelMakerPro
{
    /// <summary>
    /// The wording that the user sees, in short, plain sentences.
    /// Package.appxmanifest has the app name too: change them together.
    /// </summary>
    public static class Messages
    {
        public const string AppName = "Label Maker Pro";

        public const string Crashed =
            "Sorry, something went wrong and the app has to close.\n\nPlease open it again.";

        public const string Cancel = "Cancel";
        public const string Close = "Close";
        public const string CloseNote = "Close this message";

        // ---- The window ----

        public const string MainMenu = "Menu";
        public const string NewLabel = "New label";
        public const string Settings = "Settings";
        public const string Back = "Back";

        public static readonly string[] Steps = ["Design", "Sheet", "Edit", "Print"];

        /// <summary>What the Next button says in each step. The last step has none.</summary>
        public static readonly string?[] Next = ["Next: choose your sheet", "Next: edit your label", "Next: print", null];

        public static string StepDone(int number) => $"Step {number}, {Steps[number - 1]}, done. Go back to it.";
        public static string StepHere(int number) => $"Step {number} of {Steps.Length}, {Steps[number - 1]}, you are here";
        public static string StepLater(int number) => $"Step {number}, {Steps[number - 1]}, comes later";

        // ---- Saving a label ----

        public const string SaveLabel = "Save label";
        public const string LabelSaved = "Saved";
        public const string SaveLabelTitle = "Save your label";
        public const string LabelName = "Name of the label";
        public const string Save = "Save";
        public const string DontSave = "Don't save";
        public const string SaveFirstTitle = "Save your label first?";
        public const string LabelNotSaved = "Your label could not be saved";
        public const string LabelNotSavedWhy = "Your label is still open. Check that your disk is not full, and try again.";

        /// <param name="name">Null if the label was never saved.</param>
        public static string SaveFirstText(string? name) => name is null
            ? "If you don't save it, what you typed and changed will be lost."
            : $"“{name}” has changes that are not saved. If you don't save them, they will be lost.";

        // ---- My labels ----

        public const string MyLabels = "My labels";
        public const string LabelSearchHint = "Search by name or words";
        public const string NoLabelsYet = "Your saved labels will be here";
        public const string AboutNoLabels = "Make a label and click Save label. Then you can print it again at any time.";
        public const string MakeLabel = "Make a label";
        public const string Open = "Open";
        public const string More = "More";
        public const string Rename = "Rename";
        public const string RenameTitle = "Rename this label";
        public const string MakeCopy = "Make a copy";
        public const string CopyMade = "The copy is first in the list";
        public const string DeleteLabel = "Delete";
        public const string DeleteLabelText = "The label will be gone. You can't undo this.";
        public const string LabelDeleted = "The label is deleted";
        public const string LabelNotDeleted = "The label could not be deleted";
        public const string NotDoneWhy = "Please try again. If that doesn't help, close the app and open it again.";
        public const string NotDone = "This could not be saved";
        public const string LabelsMissing = "Some labels can't be shown";
        public const string PictureMissing = "The picture is missing";
        public const string PictureMissingText = "The picture of this label can't be found or opened. All other things are here. You can add the picture again.";

        /// <summary>For screen readers: which label a button is for.</summary>
        public static string ButtonFor(string button, string label) => $"{button}: {label}";

        public static string SheetOfLabel(LabelSheet sheet) => $"{PerSheet(sheet.Count)}, {PaperName(sheet.Paper)}";

        /// <param name="changed">In the user's own time.</param>
        public static string ChangedOn(DateTime changed, DateTime today) =>
            changed.Date == today.Date ? "Changed today"
            : changed.Date == today.Date.AddDays(-1) ? "Changed yesterday"
            : $"Changed {changed.ToString("d MMMM yyyy", CultureInfo.InvariantCulture)}";

        public static string NoLabelFound(string search) => $"No label found for “{search}”.\n\nTry only one word from its name or from the label.";

        /// <param name="number">1 for the first copy.</param>
        public static string CopyName(string name, int number) => $"{name} (copy{(number == 1 ? "" : $" {number}")})";

        public static string AboutLabelsMissing(int damaged, int newer, int locked)
        {
            List<string> parts = [];
            if (damaged > 0)
                parts.Add(damaged == 1 ? "The file of 1 label is damaged. It was put aside." : $"The files of {damaged} labels are damaged. They were put aside.");
            if (newer > 0) parts.Add($"{Labels(newer)} {(newer == 1 ? "was" : "were")} saved with a newer version of this app. Please update the app.");
            if (locked > 0) parts.Add($"{Labels(locked)} can't be read now. Please try again later.");
            return string.Join(" ", parts);
        }

        // ---- Rating and feedback ----

        public const string ThankYou = "THANK YOU";
        public const string RatingText = "Your rating helps other shops and offices find this app.";
        public const string RateApp = "Rate this app";
        public const string SendFeedback = "Send feedback";
        public const string MaybeLater = "Maybe later";
        public const string DontAskAgain = "Don't ask again";
        public const string RateAndFeedback = "Rate and feedback";
        public const string FeedbackAddress = "latheefshaik@hotmail.com";
        public const string RateOnlyFromStore = "Rating works after you install the app from the Microsoft Store.";
        public const string StoreFailed = "The Microsoft Store could not be opened. Please try again later.";
        public const string NoEmailApp = "No email app was found on this PC. You can write to this address:";
        public const string Copy = "Copy";
        public const string Copied = "Copied";

        public static string LabelsMade(int count) => $"{Labels(count)} made";

        /// <summary>What a screen reader says for the card.</summary>
        public static string RatingTitle(int count) => $"Thank you. {LabelsMade(count)}. {RatingText}";

        public static string NameAndVersion(string version) => $"{AppName} {version}";

        // ---- The Design step ----

        public const string WhatToMake = "What do you want to make?";
        public const string DesignFilter = "Kind of label";
        public const string Designs = "Designs";
        public const string Selected = "Selected:";

        public static string GroupName(DesignGroup group) => group switch
        {
            DesignGroup.Address => "Address",
            DesignGroup.PriceTags => "Price tags",
            DesignGroup.BarcodeAndQr => "Barcode and QR",
            DesignGroup.NamesAndFiles => "Names and files",
            DesignGroup.Round => "Round",
            DesignGroup.Blank => "Blank",
            _ => "All",
        };

        public static string DesignName(DesignKind kind) => kind switch
        {
            DesignKind.Address => "Address",
            DesignKind.ReturnAddress => "Return address with logo",
            DesignKind.PriceTag => "Price tag with barcode",
            DesignKind.OfferTag => "Offer price tag",
            DesignKind.Barcode => "Barcode label",
            DesignKind.QrCode => "QR code label",
            DesignKind.NameBadge => "Name badge",
            DesignKind.FileLabel => "File label",
            DesignKind.RoundJar => "Round jar label",
            _ => "Blank label",
        };

        // ---- The Edit step ----

        public const string FillIn = "Fill in your label";
        public const string LabelPreview = "Your label";
        public const string BarcodeType = "Barcode type";
        public const string TextTooLong = "This text is too long for this label";

        /// <summary>The name of a field. For a barcode it depends on the type.</summary>
        public static string FieldName(LabelField field, DesignKind design, BarcodeKind barcode) => field switch
        {
            LabelField.Address => "Name and address",
            LabelField.ProductName => "Product name",
            LabelField.Details => "Size or details",
            LabelField.Price => design == DesignKind.OfferTag ? "New price" : "Price",
            LabelField.OldPrice => "Old price",
            LabelField.OfferWord => "Word at the top",
            LabelField.BeforeWord => "Word for old price",
            LabelField.Barcode when barcode == BarcodeKind.Code128 => "Barcode letters or numbers",
            LabelField.Barcode when barcode != BarcodeKind.Qr => "Barcode number",
            LabelField.Barcode or LabelField.QrText => "QR text or web address",
            LabelField.QrLine1 => "First line",
            LabelField.QrLine2 => "Second line",
            LabelField.QrLine3 => "Third line",
            LabelField.BadgeHeading or LabelField.FileHeading or LabelField.JarHeading => "Small heading",
            LabelField.BadgeName => "Name",
            LabelField.BadgeLine => "Line below the name",
            LabelField.FileTitle => "Title",
            LabelField.FileLine => "Line below the title",
            LabelField.JarName => "Name",
            LabelField.JarLine => "Line at the bottom",
            _ => "Text",
        };

        /// <summary>What an empty field shows in grey. Our own made-up words. They are never printed.</summary>
        public static string Example(LabelField field, DesignKind design, BarcodeKind barcode) => field switch
        {
            LabelField.ProductName when design == DesignKind.Barcode => "Steel Bolt M8 × 40",
            LabelField.Barcode when design == DesignKind.Barcode && barcode == BarcodeKind.Ean13 => "5012345678900",
            LabelField.Address when design == DesignKind.ReturnAddress => "Green Valley\nFarm Shop\n4 Station Road\nOakford OX4 7TD",
            LabelField.Address => "Riverside Books\n12 Mill Lane\nOakford\nOX4 2AB",
            LabelField.ProductName => "Ceramic Mug",
            LabelField.Details => "350 ml, blue",
            LabelField.Price => "$6.40",
            LabelField.OldPrice => "$8.20",
            LabelField.OfferWord or LabelField.BeforeWord => FirstWords(field),
            LabelField.Barcode => barcode switch
            {
                BarcodeKind.Ean13 => "8901234000120",
                BarcodeKind.UpcA => "012345678905",
                BarcodeKind.Code128 => "MUG-350",
                _ => "example.com",
            },
            LabelField.QrText => "example.com",
            LabelField.QrLine1 => "Scan for our menu",
            LabelField.QrLine2 => "example.com",
            LabelField.QrLine3 => "Open every day",
            LabelField.BadgeHeading => "HELLO, I AM",
            LabelField.BadgeName => "Your name",
            LabelField.BadgeLine => "Front desk",
            LabelField.FileHeading => "ACCOUNTS",
            LabelField.FileTitle => "Invoices 2026",
            LabelField.FileLine => "January to June",
            LabelField.JarHeading => "HOMEMADE",
            LabelField.JarName => "Plum Jam",
            LabelField.JarLine => "September 2026",
            _ => "Type any words here",
        };

        /// <summary>What is in a field at the start. The user can change it.</summary>
        public static string FirstWords(LabelField field) => field switch
        {
            LabelField.OfferWord => "OFFER",
            LabelField.BeforeWord => "Before",
            _ => "",
        };

        public static string BarcodeName(BarcodeKind kind) => kind switch
        {
            BarcodeKind.Ean13 => "EAN-13 (shop products)",
            BarcodeKind.UpcA => "UPC-A (US and Canada)",
            BarcodeKind.Code128 => "Code 128 (letters and numbers)",
            _ => "QR code",
        };

        /// <summary>The line under the number.</summary>
        /// <param name="typed">What the user has typed.</param>
        public static string AboutBarcode(BarcodeKind kind, BarcodeProblem problem, string typed) => problem switch
        {
            BarcodeProblem.None when kind == BarcodeKind.Code128 => "This barcode is ready",
            BarcodeProblem.None when kind == BarcodeKind.Qr => "This QR code is ready",
            BarcodeProblem.None when Barcode.IsLastDigitAdded(kind, typed, out var digit) => $"The last digit was added: {digit}",
            BarcodeProblem.None => "This number is correct",
            BarcodeProblem.NotOnlyDigits => "Type only digits, without spaces or letters",
            BarcodeProblem.WrongLength => $"This number needs {(kind == BarcodeKind.UpcA ? "11 or 12" : "12 or 13")} digits",
            BarcodeProblem.WrongCheckDigit => $"The last digit should be {Barcode.GetRightLastDigit(typed.Trim())}",
            BarcodeProblem.LettersNotPossible => "Use only English letters, digits and signs",
            BarcodeProblem.TooLong when kind == BarcodeKind.Qr => "This text is too long for a QR code",
            BarcodeProblem.TooLong => $"This is too long. Use up to {Barcode.MaxCode128Length} letters and digits",
            BarcodeProblem.DoesNotFit =>
                "This label is too small for this barcode. Choose a bigger sheet, or use a shorter code.",
            BarcodeProblem.NoRoomBesidePicture =>
                "There is no room for this barcode beside your picture. Put the picture at another place, or remove it.",
            _ => "",
        };

        public const string ClickWords = "Click any words on the label to change how they look.";
        public const string LettersMissing =
            "This PC has no font for some of these letters. They would be printed as empty boxes. Please use other letters.";

        // ---- A list from Excel ----

        public const string TypeIt = "Type it";
        public const string UseList = "Use a list";
        public const string WordsFrom = "Where the words come from";
        public const string HaveList = "Have a list in Excel?";
        public const string AboutHaveList = "Make one label for every row, all at once.";
        public const string OpenList = "Open a list";
        public const string OpenAnotherList = "Open another list";
        public const string OpenAgain = "Open again";
        public const string AboutOpenAgain = "Reads the same file again, after you have changed it in Excel";
        public const string ListIsOpen = "Now choose a design and a sheet. Your list is waiting in step 3.";
        public const string OneForEveryRow = "One label for every row";
        public const string NoListYet = "Make one label for every row of your list";
        public const string AboutNoList =
            "Open a list from Excel (.xlsx) or a .csv file. You can also drop the file here.\n\n"
            + "It helps if the first row has headings, such as Product, Price and Barcode. Your file is never changed.";
        public const string OpeningList = "Opening the list...";
        public const string ListFiles = "Excel lists";
        public const string DropList = "Open this list";
        public const string OneList = "Drop only one file.";
        public const string ListNotOpened = "This list can't be opened";
        public const string ListNotOpenedAgain = "The list could not be opened again. Your rows are still here.";
        public const string ListOpenedAgain = "The list is up to date";
        public static string ColumnsGone(IReadOnlyList<string> places) =>
            $"The column for {string.Join(", ", places.Select(place => $"“{place}”"))} is not in the list any more. Choose another one above the table.";
        public const string SavedCopy = "Copy saved with your label";

        public static string AboutList(ListProblem problem) => problem switch
        {
            ListProblem.NotFound => "The file is not there any more. It may have been moved, renamed or deleted.",
            ListProblem.CannotOpen => "Another program is using this file, or you may not open it. Close it there and try again.",
            ListProblem.OldOrPassword => "It is an old Excel file (.xls), or it has a password. Open it in Excel, choose Save As, and save it as .xlsx without a password.",
            ListProblem.Empty => "There is nothing in it. The app reads the first sheet of the file.",
            ListProblem.WrongKind => "Choose an Excel file (.xlsx) or a .csv file.",
            ListProblem.TooLarge => "This file is too large. Copy the rows that you need into a new Excel file, and open that one.",
            _ => "The file is damaged, or it is not an Excel list. Open it in Excel and save it again as .xlsx.",
        };

        public static string Rows(int count) => $"{WholeNumber(count)} {(count == 1 ? "row" : "rows")}";
        public static string FirstRows(int count) => $"Only the first {Rows(count)}";
        public static readonly string ListTooLongTitle = $"This list has more than {Rows(ExcelList.MostRows)}";
        public static readonly string ListTooLongText =
            $"Only the first {Rows(ExcelList.MostRows)} are used. Put the others into a second file, and print them after these.";

        public const string RowsOfList = "Rows of your list";
        public const string TickAll = "Tick all";
        public const string PrintRow = "Print this row";
        public const string FirstRowIsHeadings = "First row has headings";
        public const string LeaveEmpty = "Leave empty";
        public const string ChooseColumns = "Choose above the table which column goes where. Then your labels show here.";
        public const string RowIsTicked = "ticked";
        public const string RowIsNotTicked = "not ticked";
        public const string Checking = "Checking the rows...";
        public const string NoBarcode = "No barcode";
        public const string ErrorInExcel = "Error in Excel";

        /// <summary>For a drop-down above the table. For screen readers.</summary>
        public static string ColumnFor(string place) => $"Column for {char.ToLowerInvariant(place[0])}{place[1..]}";

        /// <summary>What is above a column of the table.</summary>
        public static string SlotName(ListSlot slot, DesignKind design, BarcodeKind barcode) => slot.Field switch
        {
            LabelField.Address => slot.Line switch { 0 => "First line", 1 => "Second line", 2 => "Third line", _ => "Fourth line" },
            LabelField.Details => "Details",
            LabelField.Barcode when barcode != BarcodeKind.Qr => "Barcode",
            LabelField.Barcode or LabelField.QrText => "QR text",
            _ => FieldName(slot.Field, design, barcode),
        };

        /// <summary>A column in a drop-down: its heading, or its letter and its first words.</summary>
        /// <param name="number">From 1 for A.</param>
        public static string ColumnName(int number, string heading, string firstWords, bool isOnlyOne)
        {
            var letter = "";
            for (var rest = number; rest > 0; rest = (rest - 1) / 26) letter = (char)('A' + (rest - 1) % 26) + letter;
            return heading.Length == 0 ? firstWords.Length == 0 ? $"Column {letter}" : $"{letter}: {Shorten(firstWords)}"
                : isOnlyOne ? heading : $"{heading} ({letter})";
        }

        /// <summary>The choice in a drop-down for words from "Type it".</summary>
        public static string SameOnAll(string words) => $"On all labels: “{Shorten(OneLine(words))}”";

        /// <summary>The line below the table.</summary>
        public static string TypedOnAll(IReadOnlyList<string> words)
        {
            var quoted = words.Select(word => $"“{Shorten(OneLine(word))}”").ToList();
            var all = quoted.Count == 1 ? quoted[0] : $"{string.Join(", ", quoted[..^1])} and {quoted[^1]}";
            return $"{all} {(quoted.Count == 1 ? "is" : "are")} on all labels. You can change {(quoted.Count == 1 ? "it" : "them")} in {TypeIt}.";
        }

        private static string Shorten(string words) => words.Length <= 40 ? words : words[..(char.IsHighSurrogate(words[38]) ? 38 : 39)].TrimEnd() + "...";

        /// <summary>A cell can have several lines.</summary>
        public static string OneLine(string text) => string.Join(" ", text.Split(['\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

        // What is wrong with a row.
        public const string NothingInRow = "This row has nothing for the label.";
        public const string DigitsLost = "Excel has lost some digits of this barcode. In Excel, format the column as Text and type the number again.";

        /// <param name="wasNumber">The cell is a number and not a text.</param>
        public static string DigitsMissing(int digits, int needed, bool wasNumber) =>
            $"The barcode has only {digits} {(digits == 1 ? "digit" : "digits")}, but needs {needed}.{(wasNumber ? " Excel may have dropped a zero at the start." : "")}";

        /// <param name="length">Of what is in the cell.</param>
        public static string BarcodeInList(BarcodeKind kind, BarcodeProblem problem, int length) => problem switch
        {
            BarcodeProblem.NotOnlyDigits => "The barcode must have only digits, without spaces, letters or signs.",
            BarcodeProblem.WrongLength => $"The barcode has {length} digits, but needs {ListCell.GetLength(kind)}.",
            BarcodeProblem.WrongCheckDigit => "The last digit of the barcode doesn't match the others. Look for a mistake in the number.",
            BarcodeProblem.LettersNotPossible => "The barcode has letters or signs that are not possible in Code 128.",
            BarcodeProblem.TooLong when kind == BarcodeKind.Qr => "The text is too long for a QR code.",
            BarcodeProblem.TooLong => $"The barcode is too long. It can have up to {Barcode.MaxCode128Length} letters and digits.",
            BarcodeProblem.NoRoomBesidePicture => "There is no room for this barcode beside your picture.",
            _ => "This label is too small for this barcode.",
        };

        public static string TooLongInList(string field) => $"“{field}” is too long for this label. Tick the row to print it shortened, with “...” at the end.";
        public static string LettersMissingInList(string field) => $"This PC has no font for some letters in “{field}”. Tick the row to print empty boxes in their place.";
        public static string CellHasError(string field) => $"Excel shows an error in “{field}”. Tick the row to print the label without it.";

        public static string RowTitle(int number, string words) => words.Length > 0 ? Shorten(words) : $"Row {WholeNumber(number)}";

        /// <summary>What a screen reader says for a row of the table.</summary>
        public static string RowForReader(bool isTicked, IEnumerable<string> cells, string problem) =>
            string.Join(", ", cells.Where(cell => cell.Length > 0).Prepend(isTicked ? RowIsTicked : RowIsNotTicked)) + (problem.Length > 0 ? $". {problem}" : "");

        // The bar below the table.
        public static string LeftOut(int count, string first) => count == 1 ? $"{first} was left out." : $"{Rows(count)} were left out.";

        /// <param name="first">What the first row is called.</param>
        public static string WhyLeftOut(int count, string first, string why, bool canOpenAgain)
        {
            var help = canOpenAgain ? $" You can correct it in Excel and then click {OpenAgain}." : "";
            return count == 1 ? why + help : $"The first one is {first}: {why}{help}";
        }

        public static string PrintedWithProblem(int count) => $"{Rows(count)} {(count == 1 ? "has" : "have")} a problem, but will be printed.";
        public static string ShowProblems(int count) => count == 1 ? "Show only this row" : "Show only these rows";
        public const string ShowAllRows = "Show all rows";

        // Beside the table.
        public const string Preview = "Preview";
        public const string FirstLabels = "Show the first labels";
        public const string ChangeLook = "Change the look";
        public const string LookOfAll = "The look of all labels";
        public const string AboutLookOfAll = "Font, size, colours, picture and border are the same for every row. Here you see one of them.";
        public const string BackToList = "Back to the list";
        public const string PreviousRow = "Previous row";
        public const string NextRow = "Next row";
        public static string PrintLabels(int count) => $"Next: print {Labels(count)}";
        public static string RowOf(int number, string words) => words.Length > 0 ? $"Row {WholeNumber(number)}: {Shorten(words)}" : $"Row {WholeNumber(number)}";

        /// <summary>On the card of a saved label.</summary>
        public static string ListWithRows(int rows) => $"List, {Rows(rows)}";

        /// <summary>The bar in the Design step while a list is open.</summary>
        public static string ListReady(string fileName, int rows) => $"{fileName}, {Rows(rows)}";

        // ---- The Look panel ----

        public const string WhatToChange = "What do you want to change?";
        public const string Look = "Look";
        public const string Font = "Font";
        public const string TextSize = "Size";
        public const string Automatic = "Automatic";
        public const string Bold = "Bold";
        public const string Italic = "Italic";
        public const string PlaceOfWords = "Place of the words";
        public const string Left = "Left";
        public const string Centre = "Centre";
        public const string Right = "Right";
        public const string Top = "Top";
        public const string Colour = "Colour";
        public const string MoreColours = "More colours";
        public const string ColourCode = "Or type a colour code";
        public const string ColourCodeExample = "#1F6B47";
        public const string UseColour = "Use this colour";
        public const string WrongColourCode = "Type # and 6 letters or digits, such as #1F6B47.";
        public const string Border = "Border around label";
        public const string BorderColour = "Colour of the border";
        public const string OriginalLook = "Back to the original look";
        public const string UndoOriginalLook = "Undo: bring my changes back";

        /// <param name="what">The name of a field or of a coloured part.</param>
        public static string LookOf(string what) => $"{Look}: {char.ToLowerInvariant(what[0])}{what[1..]}";

        /// <summary>Words that have a look of their own.</summary>
        public static string LookPartName(LabelField field, DesignKind design) => field switch
        {
            LabelField.AddressFirstLine => "First line",
            LabelField.Address => "Other lines",
            _ => FieldName(field, design, default),
        };

        /// <summary>The part of a design whose colour can be changed.</summary>
        public static string PartName(DesignKind design) => design switch
        {
            DesignKind.OfferTag => "Coloured panel",
            DesignKind.NameBadge => "Coloured band",
            DesignKind.FileLabel => "Coloured strip",
            _ => "Ring",
        };

        public static string Points(double size) => $"{size.ToString("0.#", CultureInfo.InvariantCulture)} pt";
        public static string SizeIsSmaller(double size) => $"There is only room for {Points(size)}, so this size is used.";
        public static string OtherFont(string font) => $"Letters that this font doesn't have are in {font}.";

        /// <summary>For screen readers and tooltips.</summary>
        /// <param name="key">From Theme.xaml, without "Label" and "Color".</param>
        public static string ColourName(string key) => key switch
        {
            "Ink" => "Black",
            "Paper" => "White",
            // "DarkGrey" is "Dark grey".
            _ => key[0] + string.Concat(key[1..].Select(letter => char.IsUpper(letter) ? $" {char.ToLowerInvariant(letter)}" : $"{letter}")),
        };

        public const string AddPicture = "Add logo or picture";
        public const string YourPicture = "Your picture";
        public const string PlaceOfPicture = "Place of the picture";
        public const string SizeOfPicture = "Size of the picture";
        public const string Small = "Small";
        public const string Medium = "Medium";
        public const string Large = "Large";
        public const string ChangePicture = "Change";
        public const string RemovePicture = "Remove";
        public const string ChangePictureLong = "Change the picture";
        public const string RemovePictureLong = "Remove the picture";
        public const string DropPicture = "Put this picture on the label";
        public const string PictureIsSmaller = "There is no room for a larger picture, so it is a little smaller.";
        public const string PictureWrongKind = "This file can't be used. Choose a picture of the type PNG, JPG or BMP.";
        public const string PictureDamaged = "This picture can't be opened. The file may be damaged. Try another one.";
        public const string PictureTooLarge = "This picture is too large. Choose a smaller one.";
        public const string OnePicture = "A label can have one picture. Drop only one file.";
        public const string PickerFailed = "Windows can't show its window for choosing files now. Please try again.";

        // ---- The Sheet step ----

        public const string WhichSheet = "Which label sheet do you have?";
        public const string LookOnPacket = "Look on the packet for the number of labels and their size.";
        public const string A4 = "A4";
        public const string Letter = "US Letter";
        public const string MyOwnSize = "My own size";
        public const string PaperChoice = "Paper";
        public const string SearchHint = "Search by size or number per sheet";
        public const string ClearSearch = "Clear the search";
        public const string SheetsOnA4 = "Label sheets on A4";
        public const string SheetsOnLetter = "Label sheets on US Letter";
        public const string YourSizes = "Your own sizes";
        public const string YourSize = "Your size";

        /// <summary>A size that only the open label has.</summary>
        public const string SizeOfLabel = "From this label";

        public static string PaperName(PaperSize paper) => paper == PaperSize.A4 ? A4 : Letter;

        public static string NothingFound(string search, PaperSize paper) =>
            $"No {PaperName(paper)} sheet found for “{search}”.\n\n"
            + "Try only the number of labels, such as 21, or only the width. If your sheet is not here, choose My own size.";

        public static string PerSheet(int count) => $"{count} per sheet";

        /// <summary>The size of the labels: "63.5 × 38.1 mm", "2 5/8 × 1 in" or "Round, 40 mm".</summary>
        public static string LabelSize(LabelSheet sheet, bool inches)
        {
            var unit = inches ? "in" : "mm";
            var width = Numbers.Show(sheet.LabelWidth, inches);
            return sheet.Shape == LabelShape.Round
                ? $"Round, {width} {unit}"
                : $"{width} × {Numbers.Show(sheet.LabelHeight, inches)} {unit}";
        }

        /// <summary>The size in the units on the packet, and for the user's own sizes in the units that they have chosen.</summary>
        public static string LabelSize(LabelSheet sheet) =>
            LabelSize(sheet, sheet.OwnName is null ? sheet.Paper == PaperSize.Letter : Units.AreInches);

        public static string LabelsOnPaper(LabelSheet sheet) =>
            $"{sheet.Count} {(sheet.Count == 1 ? "label" : "labels")} on {PaperName(sheet.Paper)}";

        public static string AcrossAndDown(LabelSheet sheet) => $"{sheet.Columns} across, {sheet.Rows} down";

        // ---- My own size ----

        public const string MakeNewSize = "Make a new size";
        public const string ChangeSize = "Change";
        public const string DeleteSize = "Delete";
        public const string SaveSize = "Save this size";
        public const string CentreOnPage = "Centre on the page";
        public const string SizeSaved = "Your size is saved.";
        public const string SizeNotSaved = "Your size could not be saved";
        public const string SizeNotSavedWhy =
            "You can use it now, but it will be gone when the app closes. Check that your disk is not full.";

        public const string SizeName = "Name";
        public const string Shape = "Shape";
        public const string Rectangle = "Rectangle";
        public const string Round = "Round";
        public const string UnitsChoice = "Sizes in";
        public const string Millimetres = "Millimetres";
        public const string Inches = "Inches";
        public const string Across = "Labels across";
        public const string Down = "Labels down";
        public const string LabelWidth = "Label width";
        public const string LabelHeight = "Label height";
        public const string LabelAcrossRound = "Label width (round)";
        public const string LeftMargin = "Left margin";
        public const string TopMargin = "Top margin";
        public const string GapColumns = "Gap between columns";
        public const string GapRows = "Gap between rows";

        public const string NotReady = "Not ready yet";
        public const string FixTheBoxes = "Please correct the boxes with a red text.";

        public static string FirstName(int number) => $"My size {number}";
        public static string PutBack(string value) => value.Length > 0 ? $"Put back {value}" : "Empty this box";
        public static string BoxName(string header, bool inches) => $"{header}, in {(inches ? "inches" : "millimetres")}";

        public static string DeleteTitle(string name) => $"Delete “{name}”?";
        public const string DeleteText = "The size will be gone from your list. You can't undo this. Saved labels keep their size.";

        public static string TypeCount(int most) => $"Type a whole number from 1 to {WholeNumber(most)}.";
        public static string TypeSize(bool inches) => $"Type a number, such as {(inches ? "2.5 or 2 1/2" : "38.1")}.";
        public static string TypeMargin(bool inches) => $"Type 0 or a number, such as {(inches ? "0.5" : "7.5")}.";
        public static string TooSmall(double mm, bool inches) => $"Type {Numbers.Show(mm, inches)} or more.";

        /// <param name="mm">How much too wide.</param>
        /// <param name="marginHelps">The labels would fit with a smaller margin.</param>
        public static string TooWide(double mm, bool inches, bool marginHelps) =>
            $"The labels are {Excess(mm, inches)} too wide for this page.{(marginHelps ? " Make the left margin smaller." : "")}";

        public static string TooHigh(double mm, bool inches, bool marginHelps) =>
            $"The labels are {Excess(mm, inches)} too high for this page.{(marginHelps ? " Make the top margin smaller." : "")}";

        // Rounded up: "0 mm too wide" would help nobody.
        private static string Excess(double mm, bool inches)
        {
            var (size, digits) = inches ? (mm / Numbers.Inch, 2) : (mm, 1);
            var step = Math.Pow(10, digits);
            var up = Math.Ceiling(Math.Round(size * step, 3)) / step;
            return $"{up.ToString("0.##", CultureInfo.InvariantCulture)} {(inches ? "in" : "mm")}";
        }

        // ---- The Print step ----

        public const string Print = "Print";
        public const string SaveAsPdf = "Save as PDF";
        public const string HowMany = "How many labels?";
        public const string CopiesOfEach = "Copies of each label";

        /// <summary>Too many labels from a list.</summary>
        public static string TooManyCopies(int rows, int copies, int most) =>
            $"{WholeNumber(rows)} {(rows == 1 ? "row" : "rows")} × {WholeNumber(copies)} copies are {WholeNumber(rows * copies)} labels. "
            + $"The app can print {WholeNumber(most)} at once. Type {(most / rows == 1 ? "1" : $"a number up to {WholeNumber(most / rows)}")}, or untick some rows.";

        public const string PrintOutlines = "Print outlines around labels";
        public const string NotLiningUp = "Labels not lining up?";
        public const string AboutTestPage = "Print a test page on plain paper and hold it behind your label sheet.";
        public const string PrintTestPage = "Print a test page";
        public const string MoveRight = "Move right";
        public const string MoveDown = "Move down";
        public const string AboutMove = "Saved for this sheet. Use a minus to move left or up.";
        public const string MoveNotSaved = "This could not be saved. It will be gone when the app closes. Check that your disk is not full.";
        public const string OverTheEdge = "This moves a part of the labels off the paper. That part will not be printed.";

        public const string FirstEmptyLabel = "First empty label";
        public const string Used = "Used";
        public const string AboutUsed = "Already used some labels on this sheet? Click the first empty label and printing starts there.";
        public const string StartFromFirst = "Start from the first label";
        public const string PreviousPage = "Previous page";
        public const string NextPage = "Next page";

        // The note about the print window has its important words in bold.
        public const string InPrintWindow = "In the print window, choose";
        public const string And = "and";
        public static string SizeToChoose(PrintSize size) => size.IsOn ? "the same settings as for your test page" : "100% size";

        public static string PageOf(int page, int count) => $"Page {WholeNumber(page)} of {WholeNumber(count)}";
        public static string StartsAt(int label) => $"Printing starts at label {label}";

        public static string LabelsOnSheets(int labels, int sheets) =>
            $"{Labels(labels)} on {WholeNumber(sheets)} {(sheets == 1 ? "sheet" : "sheets")}";

        private static string Labels(int count) => $"{WholeNumber(count)} {(count == 1 ? "label" : "labels")}";

        public const string SideStaysWhite = "Many printers leave the outer 5 mm of the paper white. A thin white strip may show at the side.";

        /// <summary>The paper as the print window calls it.</summary>
        public static string PrinterPaper(PaperSize paper) => paper == PaperSize.A4 ? "A4" : "Letter";

        public static string TypeMove(double most) => $"Type a number from -{most:0} to {most:0}, such as 1.5 or -0.5.";
        public static string MoveName(string header) => $"{header}, in millimetres";

        // The test page.
        private const string AboutHolding =
            "Hold it behind your label sheet against the light. If the line is not exactly 100 mm, the page was made smaller: "
            + "choose Actual size or 100% and print again.";

        private const string AboutHoldingCorrected =
            "Hold it behind your label sheet against the light. If the line is not exactly 100 mm, click “" + LineIsWrong + "”.";

        public static string AboutTestPrint(PrintSize size) => size.IsOn ? AboutHoldingCorrected : AboutHolding;

        public static string TestPageText(PrintSize size) =>
            $"Use plain paper for the test page. It shows the outlines of all labels and a line of 100 mm.\n\n{AboutTestPrint(size)}";

        public static string TestPageTitle(LabelSheet sheet) => $"Test page: {LabelsOnPaper(sheet)}, {LabelSize(sheet)}";

        /// <summary>The lines below the 100 mm line.</summary>
        public static string[] OnTestPage(SheetMove move, PrintSize size)
        {
            string[] lines = size.IsOn
                ?
                [
                    "This line must be exactly 100 mm long.",
                    "Hold this page behind your label sheet against the light.",
                    SizeIsCorrected(size),
                    "If the line is not exactly 100 mm, type its length in the app.",
                ]
                :
                [
                    "This line must be exactly 100 mm long.",
                    "Hold this page behind your label sheet against the light.",
                    "If the line is not exactly 100 mm, the page was made smaller:",
                    "choose Actual size or 100% and print again.",
                ];
            return move == default ? lines : [.. lines, $"Move right: {Numbers.WriteMove(move.Right)}. Move down: {Numbers.WriteMove(move.Down)}."];
        }

        // The reminder before a print and a PDF.
        public const string PrintSizeTitle = "Print at the real size";
        public const string ChooseRealSize = "Choose Actual size, 100% or Normal-size.";

        /// <summary>Some printers ask for a percentage under Custom, others for a width and a height.</summary>
        public static string OnlyCustom(PaperSize paper) =>
            $"Only Custom? Type 100%, or the full paper size: {(paper == PaperSize.A4 ? "210 x 297 mm" : "8.5 x 11 in")}.";

        public const string DontFit = "Don't choose Fit to page or Fit to width. They make the labels smaller.";
        public const string ActualSize = "Actual size";
        public const string FitToPage = "Fit to page";
        public const string DontShowAgain = "Don't show this again";
        public const string Continue = "Continue";
        public const string SameSettings = "Use the same printer settings as for your test page.";
        public const string OtherSettings = "With other settings, the labels will have the wrong size.";

        // The size correction.
        public const string LineIsWrong = "The line is not 100 mm";
        public const string LineTitle = "How long is the line on your test page?";
        public const string LineLength = "Length in mm";
        public const string AboutLine =
            "First try Actual size or 100% in your printer settings. Use this only if your printer does not have it.";
        public const string CorrectSize = "Correct the size";
        public const string TurnOff = "Turn off";
        public const string TurnOnAgain = "Turn on again";
        public const string SizeRight = "Your printer prints at the right size";
        public const string SizeRightText = "Nothing needs to change.";
        public const string SizeNoLongerNeeded = "The size correction is off now. Your printer doesn't need it any more.";
        public const string SizeCorrected = "The size is corrected";
        public const string SizeCorrectedText = "Print the test page again with the same printer settings. The line should now be 100 mm.";
        public const string SizeOff = "The size correction is off";
        public const string SizeOffText = "Choose Actual size or 100% when you print.";
        public const string TooLargeWithSize =
            "With the size correction, the outer labels go over the edge of the page. That part will not be printed.";
        public const string TooMuchToCorrect =
            "This is more than the app can correct. Measure the line again, or look for another size in your printer settings.";

        public static readonly string TypeLine = $"Type a number from {PrintSize.ShortestLine:0} to {PrintSize.LongestLine:0}, such as 97 or 97.5.";

        /// <summary>"3.1% larger".</summary>
        private static string Change(PrintSize size) =>
            $"{(Math.Abs(size.Factor - 1) * 100).ToString("0.0", CultureInfo.InvariantCulture)}% {(size.Factor > 1 ? "larger" : "smaller")}";

        public static string SizeIsCorrected(PrintSize size) =>
            $"Everything is printed {Change(size)}, because your printer makes pages {(size.Factor > 1 ? "smaller" : "larger")}.";

        /// <summary>The number is about the last test page, and the user may have an older one in the hand.</summary>
        public static string LineWithCorrection(PrintSize size) =>
            $"A correction is on: {Change(size)}. Measure a test page that you printed with it. The page says so below its line.";

        // Printing.
        public const string Sent = "Sent to the printer";
        public const string Sending = "Sending the pages to the printer";
        public const string WrongPaperTitle = "Sent to the printer, but on the wrong paper";
        public const string EdgeCut =
            "This printer can't print up to the edge of the paper. Some words, barcodes or pictures near the edge can be cut off. "
            + "Look at the printed sheet before you use it.";
        public const string PrintFailed = "The labels could not be printed";
        public const string PrintFailedText = "Check that your printer is on and has paper, and try again. You can also save the labels as a PDF.";
        public const string NoPrinter = "No printer found";
        public const string NoPrinterText =
            "There is no printer on this PC. Add one in the settings of Windows, or save the labels as a PDF and print them on another PC.";

        /// <summary>In the print window.</summary>
        public static string WrongPaperBefore(PaperSize sheet) =>
            $"Your labels are for {PrinterPaper(sheet)} paper. Choose {PrinterPaper(sheet)}, or they will not line up.";

        public const string SidewaysBefore = "Your labels need upright paper. Choose Portrait, or they will not line up.";

        public static string WrongPaperAfter(PaperSize sheet, MmRect paper)
        {
            var (width, height) = (Math.Round(paper.Width), Math.Round(paper.Height));
            var name = (Math.Min(width, height), Math.Max(width, height)) switch
            {
                (210, 297) => "A4 paper",
                (216, 279) => "Letter paper",
                (216, 356) => "Legal paper",
                (148, 210) => "A5 paper",
                (297, 420) => "A3 paper",
                _ => $"paper of {width} × {height} mm",
            };
            var isSideways = width > height ? " sideways" : "";
            return $"These labels are for {PrinterPaper(sheet)}, but the printer used {name}{isSideways}. They will not line up.";
        }

        // Saving as a PDF.
        public const string PdfFiles = "PDF file";
        public const string FileNameWithoutWords = "Labels";
        public const string Saved = "Saved";
        private const string PrintPdfRight = "When you print this PDF, choose Actual size, 100% or Normal-size, not Fit to page.";

        public static string AboutPdf(PrintSize size) =>
            size.IsOn ? $"This PDF is {Change(size)}. {SameSettingsForPdf}" : PrintPdfRight;

        private const string SameSettingsForPdf = "Print it with the same printer settings as your test page.";
        public const string ShowInFolder = "Show in folder";
        public const string FolderNotOpened = "The folder can't be opened. It may have been moved or deleted.";
        public const string Saving = "Making your PDF";
        public const string PdfNotSaved = "The PDF could not be saved";

        public static string TestPageFileName(LabelSheet sheet) => $"Test page {LabelsOnPaper(sheet)}";

        public static string AboutNotSaved(SaveProblem problem) => problem switch
        {
            SaveProblem.InUse => "This file is open in another program. Close it there and try again, or use another name.",
            SaveProblem.NoRights => "Windows doesn't let you save here. Choose another folder, such as Documents, or another name.",
            SaveProblem.DiskFull => "There is not enough room on the disk. Choose another one, or delete files that you don't need.",
            _ => "Please try again, or choose another folder.",
        };

        private static string WholeNumber(int number) => number.ToString("#,0", CultureInfo.InvariantCulture);

        // ---- Settings ----

        public const string Theme = "Theme";
        public const string ThemeLight = "Light";
        public const string ThemeDark = "Dark";
        public const string ThemeWindows = "Same as Windows";
        public const string UnitsForOwnSize = "Units for My own size";
        public const string Printing = "Printing";
        public const string ShowSizeReminder = "Show the print size reminder";
        public const string About = "About";
        public const string Licences = "Licences of the libraries used";

        public static string Version(string version) => $"Version {version}";
    }
}
