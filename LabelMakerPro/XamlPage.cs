using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;

namespace LabelMakerPro
{
    /// <summary>Draws a page with XAML shapes and text, at its real size. For printing.</summary>
    public static class XamlPage
    {
        /// <summary>XAML units (1/96 inch) from millimetres.</summary>
        public static double Units(double mm) => mm * 96 / 25.4;

        /// <summary>Millimetres from XAML units.</summary>
        public static double Millimetres(double units) => units * 25.4 / 96;

        public static UIElement Make(PageDrawing drawing)
        {
            // Rounding would move the labels to whole units, which are 0.26 mm.
            var page = new Canvas
            {
                Width = Units(drawing.Width),
                Height = Units(drawing.Height),
                Background = new SolidColorBrush(Colors.White),
                FlowDirection = FlowDirection.LeftToRight,
                UseLayoutRounding = false,
            };
            foreach (var item in drawing.Items) page.Children.Add(Make(item));
            return page;
        }

        private static Rect Units(MmRect box) => new(Units(box.X), Units(box.Y), Units(box.Width), Units(box.Height));

        private static SolidColorBrush Black => new(Colors.Black);

        private static UIElement Make(PageItem item) => item switch
        {
            OutlineItem outline => MakeOutline(outline),
            LineItem line => new Line
            {
                X1 = Units(line.X1), Y1 = Units(line.Y1), X2 = Units(line.X2), Y2 = Units(line.Y2),
                Stroke = Black, StrokeThickness = Units(line.LineWidth), UseLayoutRounding = false,
            },
            TextItem text => MakeText(text),
            BarsItem bars => MakeBars(bars),
            _ => throw new NotSupportedException(item.GetType().Name),
        };

        private static Shape MakeOutline(OutlineItem outline)
        {
            // XAML draws the line inside the box, so the box is half a line larger on each side.
            var half = outline.LineWidth / 2;
            var box = new MmRect(outline.Box.X - half, outline.Box.Y - half,
                outline.Box.Width + outline.LineWidth, outline.Box.Height + outline.LineWidth);
            var radius = outline.CornerRadius > 0 ? Units(outline.CornerRadius) : 0;
            Shape shape = outline.Shape == LabelShape.Round ? new Ellipse() : new Rectangle { RadiusX = radius, RadiusY = radius };
            shape.Width = Units(box.Width);
            shape.Height = Units(box.Height);
            shape.Stroke = Black;
            shape.StrokeThickness = Units(outline.LineWidth);
            shape.UseLayoutRounding = false;
            Canvas.SetLeft(shape, Units(box.X));
            Canvas.SetTop(shape, Units(box.Y));
            return shape;
        }

        private static TextBlock MakeText(TextItem text)
        {
            var block = new TextBlock
            {
                Text = text.Text,
                FontFamily = new FontFamily(PdfPages.FontName),
                FontSize = text.Size * 96 / 72,
                FontWeight = text.IsBold ? FontWeights.Bold : FontWeights.Normal,
                Foreground = Black,
                // The text size of Windows is for the screen, not for labels.
                IsTextScaleFactorEnabled = false,
                UseLayoutRounding = false,
            };
            block.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(block, Units(text.X) - (text.IsCentred ? block.DesiredSize.Width / 2 : 0));
            Canvas.SetTop(block, Units(text.Y) - block.BaselineOffset);
            return block;
        }

        private static Microsoft.UI.Xaml.Shapes.Path MakeBars(BarsItem bars)
        {
            var shapes = new GeometryGroup { FillRule = FillRule.Nonzero };
            foreach (var bar in bars.Bars) shapes.Children.Add(new RectangleGeometry { Rect = Units(bar) });
            return new() { Data = shapes, Fill = Black, UseLayoutRounding = false };
        }
    }
}
