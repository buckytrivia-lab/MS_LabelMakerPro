using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace LabelMakerPro
{
    /// <summary>
    /// A small picture of a label sheet, true to scale and as large as there is room for. Only for the screen: what is
    /// printed comes from <see cref="PageDrawing"/>. Paper and labels are white in every theme.
    /// </summary>
    public sealed partial class SheetPicture : UserControl
    {
        public static readonly DependencyProperty SheetProperty = DependencyProperty.Register(
            nameof(Sheet), typeof(LabelSheet), typeof(SheetPicture),
            new PropertyMetadata(null, (sender, _) => ((SheetPicture)sender).Draw()));

        // More than on every sheet of SheetLists.
        private const int ManyLabels = 100;

        private readonly Border _shadow = new();
        private readonly Border _paper = new() { BorderThickness = new(1) };
        private readonly Path _labels = new() { StrokeThickness = 1 };
        private readonly Canvas _canvas = new();

        public SheetPicture()
        {
            IsTabStop = false;
            // A place on the paper is a place from the left, also for users who read from the right.
            FlowDirection = FlowDirection.LeftToRight;
            _canvas.Children.Add(_shadow);
            _canvas.Children.Add(_paper);
            _canvas.Children.Add(_labels);
            Content = _canvas;
            UseColours();
            SizeChanged += (_, _) => Draw();
        }

        public LabelSheet? Sheet
        {
            get => (LabelSheet?)GetValue(SheetProperty);
            set => SetValue(SheetProperty, value);
        }

        /// <summary>The paper is at the top of the room and not in its middle.</summary>
        public bool IsAtTop { get; set; }

        /// <summary>False draws only the paper, while the user is still typing the sizes.</summary>
        public bool HasLabels
        {
            get;
            set
            {
                field = value;
                Draw();
            }
        } = true;

        // The same in the light and the dark theme, so they don't have to follow it.
        private void UseColours()
        {
            var colours = Application.Current.Resources;
            _shadow.Background = (Brush)colours["PaperShadowBrush"];
            _paper.Background = (Brush)colours["PaperBrush"];
            _paper.BorderBrush = (Brush)colours["PaperEdgeBrush"];
            _labels.Stroke = (Brush)colours["LabelEdgeBrush"];
        }

        private void Draw()
        {
            if (Sheet is not { } sheet || ActualWidth < 10 || ActualHeight < 10)
            {
                _canvas.Visibility = Visibility.Collapsed;
                return;
            }

            _canvas.Visibility = Visibility.Visible;
            // One unit on each side for the edge, and a little for the shadow.
            var scale = Math.Min((ActualWidth - 4) / sheet.PageWidth, (ActualHeight - 4) / sheet.PageHeight);
            var (width, height) = (sheet.PageWidth * scale, sheet.PageHeight * scale);
            var (left, top) = ((ActualWidth - width) / 2, IsAtTop ? 1 : (ActualHeight - height) / 2);
            Place(_shadow, left, top + 1, width + 2, height + 2);
            Place(_paper, left - 1, top - 1, width + 2, height + 2);

            var shapes = new GeometryGroup();
            if (HasLabels)
            {
                for (var number = 1; number <= sheet.Count; number++) shapes.Children.Add(MakeShape(sheet, number, scale));
            }
            _labels.Data = shapes;
            Canvas.SetLeft(_labels, left);
            Canvas.SetTop(_labels, top);
        }

        private static void Place(Border border, double left, double top, double width, double height)
        {
            Canvas.SetLeft(border, left);
            Canvas.SetTop(border, top);
            (border.Width, border.Height) = (width, height);
        }

        /// <summary>The edge of one label, from the corner of the paper, for a line of one unit.</summary>
        internal static Geometry MakeShape(LabelSheet sheet, int number, double scale)
        {
            var label = sheet.GetLabel(number);
            // Half a line inside its place: so labels without a gap have two lines between them.
            var box = new Rect(label.X * scale + 0.5, label.Y * scale + 0.5,
                Math.Max(1, label.Width * scale - 1), Math.Max(1, label.Height * scale - 1));
            var radius = sheet.CornerRadius * scale;
            if (sheet.Shape == LabelShape.Round)
                return new EllipseGeometry
                {
                    Center = new(box.X + box.Width / 2, box.Y + box.Height / 2), RadiusX = box.Width / 2, RadiusY = box.Height / 2,
                };
            // Smaller corners can't be seen, and the cards have many labels. With very many, every corner takes time.
            if (radius < (sheet.Count > ManyLabels ? 3 : 1)) return new RectangleGeometry { Rect = box };

            radius = Math.Min(radius, Math.Min(box.Width, box.Height) / 2);
            var figure = new PathFigure { StartPoint = new(box.Left + radius, box.Top), IsClosed = true };
            Side(box.Right - radius, box.Top, box.Right, box.Top + radius);
            Side(box.Right, box.Bottom - radius, box.Right - radius, box.Bottom);
            Side(box.Left + radius, box.Bottom, box.Left, box.Bottom - radius);
            Side(box.Left, box.Top + radius, box.Left + radius, box.Top);
            return new PathGeometry { Figures = { figure } };

            void Side(double lineX, double lineY, double cornerX, double cornerY)
            {
                figure.Segments.Add(new LineSegment { Point = new(lineX, lineY) });
                figure.Segments.Add(new ArcSegment
                {
                    Point = new(cornerX, cornerY), Size = new(radius, radius), SweepDirection = SweepDirection.Clockwise,
                });
            }
        }
    }
}
