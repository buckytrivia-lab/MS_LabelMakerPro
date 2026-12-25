using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;

namespace LabelMakerPro
{
    /// <summary>Tells screen readers what a user who can see would notice without help.</summary>
    internal static class ScreenReader
    {
        /// <param name="from">Any element that is on the screen.</param>
        public static void Say(UIElement from, string text) =>
            FrameworkElementAutomationPeer.CreatePeerForElement(from)?.RaiseNotificationEvent(
                AutomationNotificationKind.ActionCompleted, AutomationNotificationProcessing.MostRecent, text, "LabelMakerPro");
    }
}
