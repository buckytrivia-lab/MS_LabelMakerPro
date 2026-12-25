using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace LabelMakerPro
{
    /// <summary>Puts its children side by side, and goes on in the next line when a line is full.</summary>
    public sealed partial class LinesPanel : Panel
    {
        /// <summary>Between the children, in both directions.</summary>
        public double Spacing { get; set; }

        protected override Size MeasureOverride(Size availableSize)
        {
            foreach (var child in Children) child.Measure(new(availableSize.Width, double.PositiveInfinity));
            return Place(availableSize.Width, null);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            Place(finalSize.Width, (child, place) => child.Arrange(place));
            return finalSize;
        }

        private Size Place(double width, Action<UIElement, Rect>? place)
        {
            double x = 0, y = 0, lineHeight = 0, widest = 0;
            foreach (var child in Children)
            {
                var size = child.DesiredSize;
                if (x > 0 && x + size.Width > width)
                {
                    (x, y) = (0, y + lineHeight + Spacing);
                    lineHeight = 0;
                }
                place?.Invoke(child, new(new Point(x, y), size));
                widest = Math.Max(widest, x + size.Width);
                x += size.Width + Spacing;
                lineHeight = Math.Max(lineHeight, size.Height);
            }
            return new(widest, y + lineHeight);
        }
    }
}
