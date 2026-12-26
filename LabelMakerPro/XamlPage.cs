using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI.Text;

namespace LabelMakerPro
{
    /// <summary>Draws a page with XAML shapes and text, at its real size. For printing, and for the pictures of labels.</summary>
    public static class XamlPage
    {
        /// <summary>XAML units (1/96 inch) from millimetres.</summary>
        public static double Units(double mm) => mm * 96 / 25.4;

        /// <summary>Millimetres from XAML units.</summary>
        public static double Millimetres(double units) => units * 25.4 / 96;

        /// <param name="hasPaper">False leaves the page without its white background: for a label that is drawn on something else.</param>
        /// <param name="zoom">How much larger the page is shown on the screen. 0 for printing: then pictures have all their dots.</param>
        public static Canvas Make(PageDrawing drawing, bool hasPaper = true, double zoom = 0)
        {
            // Rounding would move the labels to whole units, which are 0.26 mm.
            var page = new Canvas
            {
                // Without it, a page printed in high contrast would have dark boxes behind the words.
                HighContrastAdjustment = ElementHighContrastAdjustment.None,
                Width = Units(drawing.Width),
                Height = Units(drawing.Height),
                Background = hasPaper ? new SolidColorBrush(Colors.White) : null,
                FlowDirection = FlowDirection.LeftToRight,
                UseLayoutRounding = false,
            };
            Add(page, drawing.Items, zoom);
            return page;
        }

        /// <summary>For a page that is drawn in parts: more of its items.</summary>
        public static void Add(Canvas page, IEnumerable<PageItem> items, double zoom)
        {
            foreach (var item in items) page.Children.Add(Make(item, zoom));
        }

        private static Rect Units(MmRect box) => new(Units(box.X), Units(box.Y), Units(box.Width), Units(box.Height));

        private static SolidColorBrush Brush(PageItem item) => new(item.Colour);

        private static UIElement Make(PageItem item, double zoom) => item switch
        {
            OutlineItem outline => MakeOutline(outline),
            LineItem line => new Line
            {
                X1 = Units(line.X1), Y1 = Units(line.Y1), X2 = Units(line.X2), Y2 = Units(line.Y2),
                Stroke = Brush(line), StrokeThickness = Units(line.LineWidth), UseLayoutRounding = false,
            },
            ShapeItem shape => MakeShape(shape),
            TextItem { Shape: { } letters } text => MakeLetters(text, letters),
            TextItem text => MakeText(text),
            PictureItem picture => MakePicture(picture, zoom),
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
            shape.Stroke = Brush(outline);
            shape.StrokeThickness = Units(outline.LineWidth);
            shape.UseLayoutRounding = false;
            Canvas.SetLeft(shape, Units(box.X));
            Canvas.SetTop(shape, Units(box.Y));
            return shape;
        }

        private static Polygon MakeShape(ShapeItem shape)
        {
            var points = new PointCollection();
            foreach (var point in shape.Points) points.Add(new(Units(point.X), Units(point.Y)));
            return new() { Points = points, Fill = Brush(shape), FillRule = FillRule.Nonzero, UseLayoutRounding = false };
        }

        private static TextBlock MakeText(TextItem text)
        {
            var block = new TextBlock
            {
                Text = text.Text,
                FontFamily = new FontFamily(text.Face.Name),
                FontSize = text.Size * 96 / 72,
                FontWeight = text.Face.IsBold ? FontWeights.Bold : FontWeights.Normal,
                FontStyle = text.Face.IsItalic ? FontStyle.Italic : FontStyle.Normal,
                Foreground = Brush(text),
                CharacterSpacing = (int)Math.Round(text.Spacing * 1000),
                // The text size of Windows is for the screen, not for labels.
                IsTextScaleFactorEnabled = false,
                UseLayoutRounding = false,
            };
            // LabelFont doesn't have these, and PDFsharp can't draw them.
            Typography.SetKerning(block, false);
            Typography.SetStandardLigatures(block, false);
            Typography.SetContextualLigatures(block, false);
            Typography.SetContextualAlternates(block, false);
            block.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(block, Units(text.Left));
            Canvas.SetTop(block, Units(text.Y) - block.BaselineOffset);
            return block;
        }

        // The same outlines as in the PDF.
        private static Microsoft.UI.Xaml.Shapes.Path MakeLetters(TextItem text, ShapedText shape)
        {
            var (left, line, size) = (Units(text.Left), Units(text.Y), text.Size * 96 / 72);
            var letters = new PathGeometry { FillRule = FillRule.Nonzero };
            foreach (var figure in shape.Figures)
            {
                var points = new PointCollection();
                foreach (var point in figure.Curves) points.Add(Place(point));
                letters.Figures.Add(new()
                {
                    StartPoint = Place(figure.Start), IsClosed = true, Segments = { new PolyBezierSegment { Points = points } },
                });
            }
            return new() { Data = letters, Fill = Brush(text), UseLayoutRounding = false };

            Point Place(MmPoint point) => new(left + point.X * size, line + point.Y * size);
        }

        private static Image MakePicture(PictureItem picture, double zoom)
        {
            var box = Units(picture.Box);
            var image = new Image
            {
                Source = picture.Image.GetSource(zoom > 0 ? box.Width * zoom : double.MaxValue),
                Width = box.Width, Height = box.Height, Stretch = Stretch.Fill, UseLayoutRounding = false,
            };
            Canvas.SetLeft(image, box.X);
            Canvas.SetTop(image, box.Y);
            return image;
        }

        private static Microsoft.UI.Xaml.Shapes.Path MakeBars(BarsItem bars)
        {
            var shapes = new GeometryGroup { FillRule = FillRule.Nonzero };
            foreach (var bar in bars.Bars) shapes.Children.Add(new RectangleGeometry { Rect = Units(bar) });
            return new() { Data = shapes, Fill = Brush(bars), UseLayoutRounding = false };
        }
    }
}
