using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Input;

namespace LabelMakerPro
{
    /// <summary>Tells screen readers what a user who can see would notice without help.</summary>
    internal static class ScreenReader
    {
        /// <param name="from">Any element that is on the screen.</param>
        public static void Say(UIElement from, string text)
        {
            // Pages and UserControls are nothing for a screen reader, so nobody would hear it from them. The element with the
            // focus always is something.
            var peer = FrameworkElementAutomationPeer.CreatePeerForElement(from);
            if (peer is null && from.XamlRoot is { } root && FocusManager.GetFocusedElement(root) is UIElement focused)
                peer = FrameworkElementAutomationPeer.CreatePeerForElement(focused);
            peer?.RaiseNotificationEvent(
                AutomationNotificationKind.ActionCompleted, AutomationNotificationProcessing.MostRecent, text, "LabelMakerPro");
        }
    }
}
