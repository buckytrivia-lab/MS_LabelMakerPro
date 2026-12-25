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

        /// <summary>Only while the app is being made. See FUTURE.md.</summary>
        public static string NotBuiltYet(int step) => $"This step is built in {(step == 4 ? "M4" : "M3")}.";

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
        public static string PutBack(string value) => $"Put back {value}";
        public static string BoxName(string header, bool inches) => $"{header}, in {(inches ? "inches" : "millimetres")}";

        public static string DeleteTitle(string name) => $"Delete “{name}”?";
        public const string DeleteText = "The size will be gone from your list. You can't undo this.";

        public static string TypeCount(int most) => $"Type a whole number from 1 to {most}.";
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

        // ---- Settings ----

        public const string Theme = "Theme";
        public const string ThemeLight = "Light";
        public const string ThemeDark = "Dark";
        public const string ThemeWindows = "Same as Windows";
        public const string UnitsForOwnSize = "Units for My own size";
        public const string About = "About";
        public const string Licences = "Licences of the libraries used";

        public static string Version(string version) => $"Version {version}";
    }
}
