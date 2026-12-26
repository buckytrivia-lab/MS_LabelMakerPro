using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.System;
using DispatcherQueuePriority = Microsoft.UI.Dispatching.DispatcherQueuePriority;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace LabelMakerPro
{
    /// <summary>
    /// One page of a <see cref="LabelJob"/>, true to scale and as large as there is room for. The user chooses the first empty
    /// label here, with the mouse or the arrow keys. The edges of the labels, the pattern and the word on the used ones and
    /// the frame are only here: they are not in the page that is printed.
    /// </summary>
    /// <remarks>
    /// A sheet with very many labels is drawn in parts, so that the window can be used meanwhile. The next change drops
    /// what is not drawn yet.
    /// </remarks>
    public sealed partial class SheetPreview : UserControl
    {
        // How many labels are drawn at once. More than on every sheet of SheetLists.
        private const int LabelsInPart = 100;

        private readonly Border _shadow = new();
        private readonly Border _paper = new() { BorderThickness = new(1) };
        private readonly Canvas _used = new();
        private readonly Canvas _edges = new();
        private readonly Path _frame = new() { StrokeThickness = 3 };
        private readonly Canvas _print = new();
        private readonly Canvas _words = new();
        private readonly Canvas _canvas = new();
        private LabelJob? _job;
        private int _page = 1;
        private double _scale;
        private Point _corner;
        // Changes with each new picture.
        private int _turn;
        // The label under the mouse. 0 for none.
        private int _pointed;

        public SheetPreview()
        {
            UseSystemFocusVisuals = true;
            // A place on the paper is a place from the left, also for users who read from the right.
            FlowDirection = FlowDirection.LeftToRight;
            // The same in the light and the dark theme, so they don't have to follow it.
            var colours = Application.Current.Resources;
            _shadow.Background = (Brush)colours["PaperShadowBrush"];
            _paper.Background = (Brush)colours["PaperBrush"];
            _paper.BorderBrush = (Brush)colours["PaperEdgeBrush"];
            _frame.Stroke = (Brush)colours["FrameBrush"];
            foreach (var layer in new UIElement[] { _shadow, _paper, _used, _print, _edges, _words, _frame }) _canvas.Children.Add(layer);
            Content = _canvas;

            SizeChanged += (_, _) => Draw();
            GotFocus += (_, _) => DrawFrame();
            LostFocus += (_, _) => DrawFrame();
            Tapped += (_, e) => Choose(LabelAt(e.GetPosition(this)));
            PointerMoved += (_, e) => Hover(LabelAt(e.GetCurrentPoint(this).Position));
            PointerExited += (_, _) => Hover(0);
            KeyDown += (_, e) => e.Handled = OnKey(e.Key);
        }

        /// <summary>The user has chosen the first empty label.</summary>
        public event EventHandler<int>? FirstChosen;

        // Only the first sheet can be a used one.
        private bool CanChoose => _job is not null && _page == 1;

        public void Show(LabelJob job, int page)
        {
            if (job == _job && page == _page) return;
            (_job, _page) = (job, page);
            IsTabStop = CanChoose;
            Draw();
        }

        protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

        // ---- The picture ----

        private void Draw()
        {
            _turn++;
            foreach (var layer in new[] { _used, _print, _edges, _words }) layer.Children.Clear();
            _canvas.Visibility = Visibility.Collapsed;
            _scale = 0;
            if (_job is not { } job || ActualWidth < 10 || ActualHeight < 10) return;

            _canvas.Visibility = Visibility.Visible;
            var sheet = job.Sheet;
            // One unit on each side for the edge, and a little for the shadow.
            _scale = Math.Min((ActualWidth - 4) / sheet.PageWidth, (ActualHeight - 4) / sheet.PageHeight);
            var (width, height) = (sheet.PageWidth * _scale, sheet.PageHeight * _scale);
            // On whole units, or the edge of the paper is not sharp.
            _corner = new(Math.Round((ActualWidth - width) / 2), Math.Round((ActualHeight - height) / 2));
            Place(_shadow, _corner.X, _corner.Y + 1);
            Place(_paper, _corner.X - 1, _corner.Y - 1);
            foreach (var border in new[] { _shadow, _paper }) (border.Width, border.Height) = (Math.Round(width) + 2, Math.Round(height) + 2);
            foreach (var layer in new UIElement[] { _used, _print, _edges, _words, _frame }) Place(layer, _corner.X, _corner.Y);

            // The page as it is printed. What is moved off the paper is not on it.
            var zoom = _scale / XamlPage.Units(1);
            var page = job.GetPage(_page);
            var print = XamlPage.Make(page with { Items = [] }, hasPaper: false, zoom);
            print.Clip = new() { Rect = new(0, 0, print.Width, print.Height) };
            print.RenderTransform = new ScaleTransform { ScaleX = zoom, ScaleY = zoom };
            _print.Children.Add(print);

            DrawFrame();
            var parts = (sheet.Count + LabelsInPart - 1) / LabelsInPart;
            DrawPart(0, parts, print, page.Items.Chunk(Math.Max(1, (page.Items.Count + parts - 1) / parts)).ToList(), zoom, _turn);
        }

        private void DrawPart(int part, int parts, Canvas print, List<PageItem[]> items, double zoom, int turn)
        {
            if (turn != _turn) return;

            if (part < items.Count) XamlPage.Add(print, items[part], zoom);
            var used = CanChoose ? _job!.First - 1 : 0;
            var edges = new GeometryGroup();
            for (var number = part * LabelsInPart + 1; number <= Math.Min(_job!.Sheet.Count, (part + 1) * LabelsInPart); number++)
            {
                edges.Children.Add(Shape(number));
                if (number > used) continue;
                AddStripes(number);
                AddUsedWord(number);
            }
            _edges.Children.Add(new Path { Data = edges, Stroke = (Brush)Application.Current.Resources["LabelEdgeBrush"], StrokeThickness = 1 });
            // After the keys and clicks of the user.
            if (part + 1 < parts) DispatcherQueue.RunLater(() => DrawPart(part + 1, parts, print, items, zoom, turn), DispatcherQueuePriority.Low);
        }

        private static void Place(UIElement part, double left, double top)
        {
            Canvas.SetLeft(part, left);
            Canvas.SetTop(part, top);
        }

        private Geometry Shape(int number) => SheetPicture.MakeShape(_job!.Sheet, number, _scale);

        // Lines and not a brush with a gradient: that one makes WinUI draw the colours beside it too dark.
        private void AddStripes(int number)
        {
            const double step = 10;
            var sheet = _job!.Sheet;
            var place = sheet.GetLabel(number);
            var (width, height) = (place.Width * _scale, place.Height * _scale);
            var lines = new GeometryGroup();
            for (var x = step / 2; x < width + height; x += step)
                lines.Children.Add(new LineGeometry { StartPoint = new(x, 0), EndPoint = new(x - height, height) });
            var label = new Grid
            {
                Width = width, Height = height, CornerRadius = new(sheet.Shape == LabelShape.Round ? width / 2 : sheet.CornerRadius * _scale),
                Children =
                {
                    new Path
                    {
                        Data = lines, Stroke = (Brush)Application.Current.Resources["UsedStripeBrush"], StrokeThickness = step * 0.35,
                        Clip = new() { Rect = new(0, 0, width, height) },
                    },
                },
            };
            Place(label, place.X * _scale, place.Y * _scale);
            _used.Children.Add(label);
        }

        private void AddUsedWord(int number)
        {
            var colours = Application.Current.Resources;
            var place = _job!.Sheet.GetLabel(number);
            var (width, height) = (place.Width * _scale, place.Height * _scale);
            var size = Math.Min(13, Math.Min(height * 0.55, width * 0.27));
            // Nobody could read it. The pattern says it too.
            if (size < 6) return;

            var word = new Border
            {
                Padding = new(size * 0.4, 0, size * 0.4, 1), Background = (Brush)colours["PaperBrush"], CornerRadius = new(2),
                Child = new TextBlock
                {
                    Text = Messages.Used, FontSize = size, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                    Foreground = (Brush)colours["UsedTextBrush"], IsTextScaleFactorEnabled = false,
                },
            };
            word.Measure(new(double.PositiveInfinity, double.PositiveInfinity));
            Place(word, place.X * _scale + (width - word.DesiredSize.Width) / 2, place.Y * _scale + (height - word.DesiredSize.Height) / 2);
            _words.Children.Add(word);
        }

        // Around the label under the mouse, or around the first one while the arrow keys can move it.
        private void DrawFrame()
        {
            var number = _pointed > 0 ? _pointed : FocusState == FocusState.Keyboard ? _job?.First ?? 0 : 0;
            _frame.Data = CanChoose && _scale > 0 && number > 0 ? Shape(number) : null;
        }

        // ---- Choosing ----

        private int LabelAt(Point point)
        {
            if (!CanChoose || _scale == 0) return 0;
            var place = new MmPoint((point.X - _corner.X) / _scale, (point.Y - _corner.Y) / _scale);
            return Enumerable.Range(1, _job!.Sheet.Count).FirstOrDefault(number =>
            {
                var box = _job.Sheet.GetLabel(number);
                return place.X >= box.X && place.X < box.Right && place.Y >= box.Y && place.Y < box.Bottom;
            });
        }

        private void Hover(int number)
        {
            if (number == _pointed) return;
            _pointed = number;
            ProtectedCursor = number > 0 ? InputSystemCursor.Create(InputSystemCursorShape.Hand) : null;
            DrawFrame();
        }

        private void Choose(int number)
        {
            if (!CanChoose || number < 1 || number > _job!.Sheet.Count || number == _job.First) return;
            var before = _job.First;
            FirstChosen?.Invoke(this, number);
            if (FrameworkElementAutomationPeer.FromElement(this) is { } peer)
                peer.RaisePropertyChangedEvent(RangeValuePatternIdentifiers.ValueProperty, (double)before, (double)number);
        }

        private bool OnKey(VirtualKey key)
        {
            if (!CanChoose) return false;
            var (first, sheet) = (_job!.First, _job.Sheet);
            var next = key switch
            {
                VirtualKey.Right => first + 1,
                VirtualKey.Left => first - 1,
                VirtualKey.Down => first + sheet.Columns,
                VirtualKey.Up => first - sheet.Columns,
                VirtualKey.Home => 1,
                VirtualKey.End => sheet.Count,
                _ => 0,
            };
            if (next == 0 && key != VirtualKey.Left && key != VirtualKey.Up) return false;
            Choose(next);
            return true;
        }

        // For screen readers it is a number from 1 to the last label.
        private sealed partial class Peer(SheetPreview owner) : FrameworkElementAutomationPeer(owner), IRangeValueProvider
        {
            public bool IsReadOnly => !owner.CanChoose;
            public double LargeChange => owner._job?.Sheet.Columns ?? 1;
            public double SmallChange => 1;
            public double Minimum => 1;
            public double Maximum => owner._job?.Sheet.Count ?? 1;
            public double Value => owner._job?.First ?? 1;

            public void SetValue(double value) => owner.Choose((int)Math.Round(value));

            protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Slider;
            protected override string GetClassNameCore() => nameof(SheetPreview);
            protected override string GetNameCore() => Messages.FirstEmptyLabel;
            // Not every word and digit of every label.
            protected override IList<AutomationPeer> GetChildrenCore() => [];
            protected override object GetPatternCore(PatternInterface pattern) =>
                pattern == PatternInterface.RangeValue ? this : base.GetPatternCore(pattern);
        }
    }
}
