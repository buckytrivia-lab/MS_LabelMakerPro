using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace LabelMakerPro
{
    /// <summary>
    /// A label as it will be printed, as large as there is room for. What is on it comes from <see cref="XamlPage"/>, like
    /// the printed page. The label is white in every theme.
    /// </summary>
    public sealed partial class LabelPicture : UserControl
    {
        public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(
            nameof(Label), typeof(DrawnLabel), typeof(LabelPicture),
            new PropertyMetadata(null, (sender, _) => ((LabelPicture)sender).Draw()));

        // Around the chosen words, in units of the screen.
        private const double FrameRoom = 4;

        private readonly Border _shadow = new();
        private readonly Border _paper = new() { BorderThickness = new(1) };
        private readonly Canvas _canvas = new();
        private MmRect? _frame;
        private double _scale;
        private MmPoint _corner;

        public LabelPicture()
        {
            IsTabStop = false;
            // A place on the label is a place from the left, also for users who read from the right.
            FlowDirection = FlowDirection.LeftToRight;
            var colours = Application.Current.Resources;
            _shadow.Background = (Brush)colours["PaperShadowBrush"];
            _paper.Background = (Brush)colours["PaperBrush"];
            _paper.BorderBrush = (Brush)colours["PaperEdgeBrush"];
            Content = _canvas;
            SizeChanged += (_, _) => Draw();
            Tapped += (_, e) =>
            {
                if (_scale == 0) return;
                var place = e.GetPosition(this);
                Clicked?.Invoke(this, new((place.X - _corner.X) / _scale, (place.Y - _corner.Y) / _scale));
            };
        }

        /// <summary>The user has clicked somewhere. In millimetres from the corner of the label.</summary>
        public event EventHandler<MmPoint>? Clicked;

        /// <summary>A frame around the chosen words, in millimetres. It is never printed.</summary>
        public MmRect? Frame
        {
            get => _frame;
            set
            {
                if (_frame == value) return;
                _frame = value;
                Draw();
            }
        }

        public DrawnLabel? Label
        {
            get => (DrawnLabel?)GetValue(LabelProperty);
            set => SetValue(LabelProperty, value);
        }

        protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

        private void Draw()
        {
            _canvas.Children.Clear();
            _scale = 0;
            if (Label is not { } label || ActualWidth < 10 || ActualHeight < 10) return;

            // One unit on each side for the edge, and a little for the shadow.
            var sheet = label.Sheet;
            var scale = Math.Min((ActualWidth - 4) / sheet.LabelWidth, (ActualHeight - 4) / sheet.LabelHeight);
            var (width, height) = (sheet.LabelWidth * scale, sheet.LabelHeight * scale);
            var (left, top) = ((ActualWidth - width) / 2, (ActualHeight - height) / 2);
            var corner = sheet.Shape == LabelShape.Round ? width / 2 : sheet.CornerRadius * scale;
            (_scale, _corner) = (scale, new(left, top));
            Place(_shadow, left, top + 1, width + 2, height + 2, corner + 1);
            Place(_paper, left - 1, top - 1, width + 2, height + 2, corner + 1);

            var zoom = scale / XamlPage.Units(1);
            var words = XamlPage.Make(new(sheet.LabelWidth, sheet.LabelHeight, label.Items), hasPaper: false, zoom);
            words.RenderTransform = new ScaleTransform { ScaleX = zoom, ScaleY = zoom };
            Canvas.SetLeft(words, left);
            Canvas.SetTop(words, top);
            _canvas.Children.Add(words);
            if (_frame is { } frame) DrawFrame(frame);
        }

        // A white line on each side, so that it can also be seen on a coloured panel.
        private void DrawFrame(MmRect frame)
        {
            var colours = Application.Current.Resources;
            foreach (var (brush, line, room) in new[] { ("PaperBrush", 4.0, FrameRoom + 1), ("FrameBrush", 2.0, FrameRoom) })
            {
                // Never outside the picture.
                var left = Math.Max(0, _corner.X + frame.X * _scale - room);
                var top = Math.Max(0, _corner.Y + frame.Y * _scale - room);
                var right = Math.Min(ActualWidth, _corner.X + frame.Right * _scale + room);
                var bottom = Math.Min(ActualHeight, _corner.Y + frame.Bottom * _scale + room);
                if (right <= left || bottom <= top) return;
                var border = new Border { BorderThickness = new(line), BorderBrush = (Brush)colours[brush] };
                Place(border, left, top, right - left, bottom - top, 3);
            }
        }

        private void Place(Border border, double left, double top, double width, double height, double corner)
        {
            Canvas.SetLeft(border, left);
            Canvas.SetTop(border, top);
            (border.Width, border.Height, border.CornerRadius) = (width, height, new(corner));
            _canvas.Children.Add(border);
        }

        // For screen readers it is one picture with a name, and not a heap of words and single digits.
        private sealed partial class Peer(LabelPicture owner) : FrameworkElementAutomationPeer(owner)
        {
            protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Image;
            protected override string GetClassNameCore() => nameof(LabelPicture);
            protected override IList<AutomationPeer> GetChildrenCore() => [];
        }
    }
}
