using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

namespace LabelMakerPro
{
    /// <summary>Shows the scroll bar as soon as there is something to scroll. Styles.xaml turns it on for every ScrollViewer.</summary>
    /// <remarks>WinUI doesn't draw the bar when a smaller window or more content makes it necessary, only after the first scrolling.</remarks>
    public static class ScrollBars
    {
        public static readonly DependencyProperty StayVisibleProperty = DependencyProperty.RegisterAttached(
            "StayVisible", typeof(bool), typeof(ScrollBars), new PropertyMetadata(false, OnStayVisible));

        public static bool GetStayVisible(DependencyObject viewer) => (bool)viewer.GetValue(StayVisibleProperty);

        public static void SetStayVisible(DependencyObject viewer, bool value) => viewer.SetValue(StayVisibleProperty, value);

        private static void OnStayVisible(DependencyObject sender, DependencyPropertyChangedEventArgs e)
        {
            if (sender is not ScrollViewer viewer || e.NewValue is not true) return;
            viewer.RegisterPropertyChangedCallback(ScrollViewer.ScrollableHeightProperty, (_, _) => Show(viewer));
            viewer.RegisterPropertyChangedCallback(ScrollViewer.ScrollableWidthProperty, (_, _) => Show(viewer));
        }

        // Later, because the viewer is still being laid out.
        private static void Show(ScrollViewer viewer) => viewer.DispatcherQueue.RunLater(() =>
        {
            // The template of the style in Styles.xaml: a border, a grid, and in it a grid for each bar.
            if (VisualTreeHelper.GetChildrenCount(viewer) == 0 || VisualTreeHelper.GetChild(viewer, 0) is not Border { Child: Grid parts }) return;
            foreach (var bar in parts.Children.OfType<Grid>().SelectMany(part => part.Children.OfType<ScrollBar>()))
                VisualStateManager.GoToState(bar, "MouseIndicator", false);
        });
    }
}
