namespace LabelMakerPro
{
    /// <summary>
    /// How many prints and PDFs of labels the user has finished, on this PC, and how many labels were on them. The only
    /// place that counts them; test pages don't count. For the rating card.
    /// </summary>
    public static class FinishedJobs
    {
        // Enough for everybody, and a damaged settings file can't make it go over the edge.
        private const int Most = 1_000_000_000;

        public static int Count => Math.Clamp(AppSettings.Values.FinishedJobs, 0, Most);

        /// <summary>All labels of these jobs together.</summary>
        public static int Labels => Math.Clamp(AppSettings.Values.LabelsMade, 0, Most);

        /// <param name="labels">How many labels were printed or are in the PDF.</param>
        public static void Add(int labels) => AppSettings.Change(data =>
        {
            data.FinishedJobs = Math.Clamp(data.FinishedJobs, 0, Most - 1) + 1;
            data.LabelsMade = Math.Clamp(data.LabelsMade, 0, Most - labels) + labels;
        });
    }
}
