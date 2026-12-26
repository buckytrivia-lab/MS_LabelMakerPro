namespace LabelMakerPro
{
    /// <summary>Whether the app reminds the user of the right print size before each print and PDF. One choice for all of them.</summary>
    public static class PrintReminder
    {
        /// <summary>It was turned on or off.</summary>
        public static event EventHandler? Changed;

        public static bool IsOn { get; private set; } = !AppSettings.Values.HidePrintReminder;

        public static void Choose(bool isOn)
        {
            if (isOn == IsOn) return;

            IsOn = isOn;
            AppSettings.Change(data => data.HidePrintReminder = !isOn);
            Changed?.Invoke(null, EventArgs.Empty);
        }

        /// <summary>Shows the reminder if it is on.</summary>
        /// <param name="size">With a correction the user needs other words: 100 % would be wrong then.</param>
        /// <param name="paper">Some printers ask for its width and height.</param>
        /// <returns>False if the user has cancelled. Then nothing may be printed or saved.</returns>
        public static async Task<bool> MayGoOnAsync(PrintSize size, PaperSize paper) => !IsOn || await PrintSizeDialog.AskAsync(size, paper);
    }
}
