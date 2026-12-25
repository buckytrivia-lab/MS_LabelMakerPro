using Windows.Globalization;

namespace LabelMakerPro
{
    /// <summary>Millimetres or inches, for My own size. And which country the user is in, for the first start.</summary>
    public static class Units
    {
        /// <summary>The user has chosen other units.</summary>
        public static event EventHandler? Changed;

        /// <summary>Packets of labels have US Letter and inches there.</summary>
        public static bool IsLetterCountry { get; } = UsesLetter(FindCountry());

        public static bool AreInches { get; private set; } = AppSettings.Values.Inches ?? IsLetterCountry;

        public static void Choose(bool inches)
        {
            if (inches == AreInches) return;

            AreInches = inches;
            AppSettings.Change(data => data.Inches = inches);
            Changed?.Invoke(null, EventArgs.Empty);
        }

        /// <param name="country">Two letters, such as "US".</param>
        public static bool UsesLetter(string country) => country is "US" or "CA";

        // The country in the settings of Windows, not the one of the language.
        private static string FindCountry()
        {
            try
            {
                return new GeographicRegion().CodeTwoLetter;
            }
            catch (Exception ex)
            {
                CrashLog.Write(ex, "Country");
                return "";
            }
        }
    }
}
