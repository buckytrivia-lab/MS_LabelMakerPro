namespace LabelMakerPro
{
    /// <summary>What the settings file knows about the rating card.</summary>
    /// <param name="Times">How often the card was shown.</param>
    /// <param name="LastJobs">The number of finished jobs when it was shown the last time.</param>
    /// <param name="LastTime">When that was.</param>
    /// <param name="IsOver">The user has rated, or doesn't want to be asked any more.</param>
    public sealed record RatingData(int Times = 0, int LastJobs = 0, DateTimeOffset LastTime = default, bool IsOver = false);

    /// <summary>
    /// Decides whether it is time to ask for a rating. <see cref="FinishedJobs"/> counts, and <see cref="RatingPrompt"/>
    /// waits for a good moment.
    /// </summary>
    internal static class RatingRules
    {
        private const int FirstAfter = 3;
        private const int AgainAfter = 10;
        private const int MostTimes = 3;

        private static readonly TimeSpan AgainAfterTime = TimeSpan.FromDays(14);

        private static RatingData Data => AppSettings.Values.Rating ?? new();

        /// <summary>The card may be shown now, as far as the jobs and the date go.</summary>
        public static bool IsDue => Data switch
        {
            { IsOver: true } or { Times: >= MostTimes } => false,
            { Times: <= 0 } => FinishedJobs.Count >= FirstAfter,
            var data => FinishedJobs.Count - data.LastJobs >= AgainAfter && DateTimeOffset.UtcNow - data.LastTime >= AgainAfterTime,
        };

        /// <summary>Call it when the card is on the screen. Whatever closes it then counts as "Maybe later".</summary>
        public static void MarkShown() => AppSettings.Change(data => data.Rating = (data.Rating ?? new()) with
        {
            Times = Math.Clamp(data.Rating?.Times ?? 0, 0, MostTimes) + 1,
            LastJobs = data.FinishedJobs,
            LastTime = DateTimeOffset.UtcNow,
        });

        /// <summary>The card never comes again.</summary>
        public static void NeverAgain() => AppSettings.Change(data => data.Rating = (data.Rating ?? new()) with { IsOver = true });
    }
}
