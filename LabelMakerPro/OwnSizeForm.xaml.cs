using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace LabelMakerPro
{
    /// <summary>The boxes for a sheet that the user measures. Checks them while the user types; saving is up to SheetView.</summary>
    public sealed partial class OwnSizeForm : UserControl
    {
        private enum Kind
        {
            Count,
            Label,
            Margin,
        }

        /// <summary>
        /// A box with a number. The value is kept beside the text, because the text is rounded: changing the units back and
        /// forth must not change the size.
        /// </summary>
        private sealed class Field(ResetBox box, string header, Kind kind)
        {
            private double _first;

            public ResetBox Box => box;

            /// <summary>In millimetres, or a count. Null if the text is wrong.</summary>
            public double? Value { get; private set; }

            public void Start(double first)
            {
                _first = first;
                Value = first;
                ShowUnits();
            }

            public void Set(double value)
            {
                Value = value;
                box.Text = Write(value);
                box.Error = null;
            }

            /// <summary>After the units have changed. A wrong text stays.</summary>
            public void ShowUnits()
            {
                box.Header = header;
                box.SpokenName = kind == Kind.Count ? header : Messages.BoxName(header, Units.AreInches);
                box.FirstText = Write(_first);
                if (Value is { } value) Set(value);
                else Read();
            }

            public void Read()
            {
                var text = box.Text.Trim();
                if (text == box.FirstText) Value = _first;
                else if (Value is not { } old || text != Write(old))
                    Value = Numbers.Read(text) is { } number ? number * (kind != Kind.Count && Units.AreInches ? Numbers.Inch : 1) : null;

                string? error = null;
                if (kind == Kind.Count)
                {
                    if (Value is not (>= 1 and <= OwnSize.MaxLabelsInLine) || Value % 1 != 0)
                        error = Messages.TypeCount(OwnSize.MaxLabelsInLine);
                }
                else if (Value is not { } size)
                    error = kind == Kind.Label ? Messages.TypeSize(Units.AreInches) : Messages.TypeMargin(Units.AreInches);
                else if (kind == Kind.Label && size < OwnSize.SmallestLabel)
                    error = Messages.TooSmall(Units.AreInches ? 0.125 * Numbers.Inch : OwnSize.SmallestLabel, Units.AreInches);

                box.Error = error;
                if (error is not null) Value = null;
            }

            private string Write(double value) => kind == Kind.Count ? $"{value:0}" : Numbers.Write(value, Units.AreInches);
        }

        // With less room than this the boxes are in two columns.
        private const double RoomForFour = 560;

        private readonly Field _across, _down, _width, _height, _left, _top, _gapAcross, _gapDown;
        private readonly Field[] _fields;

        private OwnSize _first = new();
        private bool _isFilling = true;
        private int _columns;

        public OwnSizeForm()
        {
            InitializeComponent();
            _across = new(AcrossBox, Messages.Across, Kind.Count);
            _down = new(DownBox, Messages.Down, Kind.Count);
            _width = new(WidthBox, Messages.LabelWidth, Kind.Label);
            _height = new(HeightBox, Messages.LabelHeight, Kind.Label);
            _left = new(LeftBox, Messages.LeftMargin, Kind.Margin);
            _top = new(TopBox, Messages.TopMargin, Kind.Margin);
            _gapAcross = new(GapAcrossBox, Messages.GapColumns, Kind.Margin);
            _gapDown = new(GapDownBox, Messages.GapRows, Kind.Margin);
            _fields = [_across, _down, _width, _height, _left, _top, _gapAcross, _gapDown];

            NameBox.Header = NameBox.SpokenName = Messages.SizeName;
            NameBox.MaxLength = OwnSize.MaxNameLength;
            NameBox.Changed += (_, _) => Check();
            foreach (var field in _fields)
            {
                field.Box.MaxLength = 12;
                field.Box.Changed += (_, _) =>
                {
                    field.Read();
                    Check();
                };
            }

            Units.Changed += (_, _) => ShowUnits();
        }

        /// <summary>Something changed. <see cref="Size"/> is new.</summary>
        public event EventHandler? Changed;

        public event EventHandler? SaveAsked;

        public event EventHandler? CancelAsked;

        /// <summary>What the boxes say. Null if a box is wrong. The labels may still be too large for the page: see OwnSize.IsRight.</summary>
        public OwnSize? Size { get; private set; }

        public PaperSize Paper => LetterButton.IsChecked == true ? PaperSize.Letter : PaperSize.A4;

        /// <param name="first">What the X in each box puts back. Saving keeps its Id.</param>
        /// <param name="canCancel">There is a list to go back to.</param>
        public void Start(OwnSize first, bool canCancel)
        {
            _isFilling = true;
            _first = first;
            NameBox.FirstText = NameBox.Text = first.Name;
            (first.Paper == PaperSize.Letter ? LetterButton : A4Button).IsChecked = true;
            (first.Shape == LabelShape.Round ? RoundButton : RectangleButton).IsChecked = true;
            (Units.AreInches ? InchesButton : MillimetresButton).IsChecked = true;
            _across.Start(first.Across);
            _down.Start(first.Down);
            _width.Start(first.Width);
            _height.Start(first.Height >= OwnSize.SmallestLabel ? first.Height : first.Width);
            _left.Start(first.Left);
            _top.Start(first.Top);
            _gapAcross.Start(first.GapAcross);
            _gapDown.Start(first.GapDown);
            CancelButton.Visibility = canCancel ? Visibility.Visible : Visibility.Collapsed;
            _isFilling = false;
            Check();
        }

        public void FocusFirst()
        {
            // What has just been hidden can only get the keyboard after its layout.
            UpdateLayout();
            NameBox.FocusBox();
        }

        private void ShowUnits()
        {
            var was = _isFilling;
            _isFilling = true;
            (Units.AreInches ? InchesButton : MillimetresButton).IsChecked = true;
            foreach (var field in _fields) field.ShowUnits();
            _isFilling = was;
            Check();
        }

        private void Check()
        {
            if (_isFilling) return;

            var isRound = RoundButton.IsChecked == true;
            HeightBox.Visibility = isRound ? Visibility.Collapsed : Visibility.Visible;
            WidthBox.Header = isRound ? Messages.LabelAcrossRound : Messages.LabelWidth;

            var name = NameBox.Text.Trim();
            Size = _fields.All(field => field.Value is not null || (isRound && field == _height))
                ? _first with
                {
                    Name = name.Length > 0 ? name : _first.Name,
                    Paper = Paper,
                    Shape = isRound ? LabelShape.Round : LabelShape.Rectangle,
                    Across = (int)_across.Value!,
                    Down = (int)_down.Value!,
                    Width = _width.Value!.Value,
                    Height = (isRound ? _width : _height).Value!.Value,
                    Left = _left.Value!.Value,
                    Top = _top.Value!.Value,
                    GapAcross = _gapAcross.Value!.Value,
                    GapDown = _gapDown.Value!.Value,
                }
                : null;

            var problem = FindProblem(Size);
            if (problem.Length > 0 && problem != FitText.Text) ScreenReader.Say(this, problem);
            FitText.Text = problem;
            FitPart.Visibility = problem.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            SaveButton.IsEnabled = Size is { IsRight: true };
            CentreButton.IsEnabled = Size?.Centred() is not null;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        private static string FindProblem(OwnSize? size)
        {
            if (size is null) return "";

            var sheet = size.ToSheet();
            var problems = new List<string>();
            if (size.TooWide > 0)
                problems.Add(Messages.TooWide(size.TooWide, Units.AreInches, sheet.AllWidth <= sheet.PageWidth));
            if (size.TooHigh > 0)
                problems.Add(Messages.TooHigh(size.TooHigh, Units.AreInches, sheet.AllHeight <= sheet.PageHeight));
            return string.Join("\n", problems);
        }

        private void OnChoice(object sender, RoutedEventArgs e) => Check();

        private void OnUnits(object sender, RoutedEventArgs e)
        {
            if (!_isFilling) Units.Choose(ReferenceEquals(sender, InchesButton));
        }

        private void OnSave(object sender, RoutedEventArgs e) => SaveAsked?.Invoke(this, EventArgs.Empty);

        private void OnCancel(object sender, RoutedEventArgs e) => CancelAsked?.Invoke(this, EventArgs.Empty);

        private void OnCentre(object sender, RoutedEventArgs e)
        {
            if (Size?.Centred() is not { } centred) return;

            _left.Set(centred.Left);
            _top.Set(centred.Top);
            Check();
        }

        private void OnSizeChanged(object sender, SizeChangedEventArgs e)
        {
            var columns = e.NewSize.Width >= RoomForFour * TextScale.Factor ? 4 : 2;
            if (columns == _columns) return;

            _columns = columns;
            Buttons.Orientation = columns == 4 ? Orientation.Horizontal : Orientation.Vertical;
            Fields.ColumnDefinitions.Clear();
            Fields.RowDefinitions.Clear();
            for (var column = 0; column < columns; column++) Fields.ColumnDefinitions.Add(new());
            var place = 0;
            foreach (var part in Fields.Children.Cast<FrameworkElement>())
            {
                // The first four are two columns wide.
                var isWide = part == NameBox || part == PaperPart || part == ShapePart || part == UnitsPart;
                Grid.SetRow(part, place / columns);
                Grid.SetColumn(part, place % columns);
                Grid.SetColumnSpan(part, isWide ? 2 : 1);
                place += isWide ? 2 : 1;
            }
            for (var row = 0; row < (place + columns - 1) / columns; row++)
                Fields.RowDefinitions.Add(new() { Height = GridLength.Auto });
        }
    }
}
