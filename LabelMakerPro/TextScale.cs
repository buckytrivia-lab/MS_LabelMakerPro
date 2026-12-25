using Windows.UI.ViewManagement;

namespace LabelMakerPro
{
    /// <summary>
    /// The text size that the user has chosen in Windows. WinUI makes the text larger by itself; this is for the few
    /// sizes that the app sets.
    /// </summary>
    internal static class TextScale
    {
        private static readonly UISettings Settings = new();

        /// <summary>From 1 to 2.25.</summary>
        public static double Factor => Settings.TextScaleFactor;
    }
}
