namespace LabelMakerPro
{
    /// <summary>
    /// How many prints and PDFs of labels the user has finished, on this PC. The only place that counts them; test pages
    /// don't count. For the rating card.
    /// </summary>
    public static class FinishedJobs
    {
        public static int Count => AppSettings.Values.FinishedJobs;

        public static void Add() => AppSettings.Change(data => data.FinishedJobs = Math.Min(int.MaxValue - 1, data.FinishedJobs) + 1);
    }
}
