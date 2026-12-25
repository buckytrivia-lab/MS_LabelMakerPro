using Microsoft.UI.Xaml;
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

        private readonly Border _shadow = new();
        private readonly Border _paper = new() { BorderThickness = new(1) };
        private readonly Canvas _canvas = new();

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
        }

        public DrawnLabel? Label
        {
            get => (DrawnLabel?)GetValue(LabelProperty);
            set => SetValue(LabelProperty, value);
        }

        private void Draw()
        {
            _canvas.Children.Clear();
            if (Label is not { } label || ActualWidth < 10 || ActualHeight < 10) return;

            // One unit on each side for the edge, and a little for the shadow.
            var sheet = label.Sheet;
            var scale = Math.Min((ActualWidth - 4) / sheet.LabelWidth, (ActualHeight - 4) / sheet.LabelHeight);
            var (width, height) = (sheet.LabelWidth * scale, sheet.LabelHeight * scale);
            var (left, top) = ((ActualWidth - width) / 2, (ActualHeight - height) / 2);
            var corner = sheet.Shape == LabelShape.Round ? width / 2 : sheet.CornerRadius * scale;
            Place(_shadow, left, top + 1, width + 2, height + 2, corner + 1);
            Place(_paper, left - 1, top - 1, width + 2, height + 2, corner + 1);

            var words = XamlPage.Make(new(sheet.LabelWidth, sheet.LabelHeight, label.Items), hasPaper: false);
            var zoom = scale / XamlPage.Units(1);
            words.RenderTransform = new ScaleTransform { ScaleX = zoom, ScaleY = zoom };
            Canvas.SetLeft(words, left);
            Canvas.SetTop(words, top);
            _canvas.Children.Add(words);
        }

        private void Place(Border border, double left, double top, double width, double height, double corner)
        {
            Canvas.SetLeft(border, left);
            Canvas.SetTop(border, top);
            (border.Width, border.Height, border.CornerRadius) = (width, height, new(corner));
            _canvas.Children.Add(border);
        }
    }
}
