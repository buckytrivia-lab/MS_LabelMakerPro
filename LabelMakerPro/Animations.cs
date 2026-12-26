using Windows.UI.ViewManagement;

namespace LabelMakerPro
{
    /// <summary>Whether things may move. The user can turn that off in Windows. WinUI's own controls follow it by themselves.</summary>
    internal static class Animations
    {
        private static readonly UISettings Settings = new();

        public static bool AreOn => Settings.AnimationsEnabled;
    }
}
