using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;

namespace LabelMakerPro
{
    /// <summary>The Edit step: the fields of the design on the left, the label as it will be printed, and how it looks on the right.</summary>
    public sealed partial class EditView : UserControl
    {
        private const int MaxLetters = 200;
        private const int MaxLettersInLines = 1000;

        // A QR code can hold more than a line of text.
        private const int MaxLettersInCode = 2400;

        // With less room, the Look panel goes below the fields.
        private const double SmallestWithThreeParts = 980;

        // How far beside the words a click still counts, in millimetres.
        private const double ClickRoom = 1;

        private readonly Dictionary<LabelField, WordBox> _boxes = [];
        private LabelDesign _design = LabelDesign.All[0];
        private LabelWords _words = new();
        private LabelLooks _looks = new();
        private LabelSheet _sheet = SheetLists.A4[0];

        // Only while the look of a list is changed: the label shows one of its rows.
        private LabelList? _list;
        private ListRow? _row;
        private LabelWords _typed = new();

        public EditView()
        {
            InitializeComponent();
            Source.Chosen += (_, usesList) =>
            {
                if (usesList) ListAsked?.Invoke(this, EventArgs.Empty);
            };
        }

        /// <summary>The user wants to use a list, or to go back to it.</summary>
        public event EventHandler? ListAsked;

        /// <summary>The user can or can't go on now.</summary>
        public event EventHandler? Changed;

        /// <summary>False while there is nothing to print, or while the barcode is not right.</summary>
        public bool CanGoOn { get; private set; }

        /// <summary>Call it when the user comes to this step.</summary>
        public void Start(LabelDesign design, LabelWords words, LabelLooks looks, LabelSheet sheet)
        {
            (_words, _list, _row) = (words, null, null);
            Source.Show(false);
            Show(design, looks, sheet);
        }

        /// <summary>For the look of all labels of a list. Nothing can be typed then.</summary>
        /// <param name="words">What is in "Type it".</param>
        /// <param name="row">The one to begin with.</param>
        public void StartLook(LabelDesign design, LabelWords words, LabelLooks looks, LabelSheet sheet, LabelList list, ListRow row)
        {
            (_design, _sheet, _typed, _list) = (design, sheet, words, list);
            UseRow(row);
            Show(design, looks, sheet);
        }

        private void UseRow(ListRow row)
        {
            // The words are the same for every look.
            var plan = new ListPlan(_list!, _design, _typed, LabelLook.Original, _sheet);
            (_row, _words) = (row, plan.WordsOf(row));
            RowText.Text = Messages.RowOf(row.Number, plan.TitleOf(row));
            var index = _list!.PlaceOf(row);
            PreviousRowButton.IsEnabled = index > 0;
            NextRowButton.IsEnabled = index < _list.Rows.Count - 1;
        }

        private void OnPreviousRow(object sender, RoutedEventArgs e) => GoToRow(-1);

        private void OnNextRow(object sender, RoutedEventArgs e) => GoToRow(1);

        private void GoToRow(int step)
        {
            if (_list is null || _row is null) return;
            UseRow(_list.Rows[_list.PlaceOf(_row) + step]);
            ShowLabel();
            ScreenReader.Say(this, RowText.Text);
            // At the first or last row a button is off, and can't keep the keyboard.
            var (button, other) = step > 0 ? (NextRowButton, PreviousRowButton) : (PreviousRowButton, NextRowButton);
            if (!button.IsEnabled) other.Focus(FocusState.Programmatic);
        }

        public void FocusSource()
        {
            UpdateLayout();
            Source.FocusChoice();
        }

        private void OnBackToList(object sender, RoutedEventArgs e) => ListAsked?.Invoke(this, EventArgs.Empty);

        private void Show(LabelDesign design, LabelLooks looks, LabelSheet sheet)
        {
            (_design, _looks, _sheet) = (design, looks, sheet);
            var isLook = _list is not null;
            Heading.Text = isLook ? Messages.LookOfAll : Messages.FillIn;
            Source.Visibility = Fields.Visibility = isLook ? Visibility.Collapsed : Visibility.Visible;
            RowPart.Visibility = isLook ? Visibility.Visible : Visibility.Collapsed;
            if (isLook)
            {
                Fields.Children.Clear();
                _boxes.Clear();
            }
            else MakeBoxes();
            Look.Start(design, looks[design.Kind]);
            LookPart.ChangeView(null, 0, null, true);
            FieldsPart.ChangeView(null, 0, null, true);
            var size = Messages.LabelSize(sheet);
            SizeText.Text = $"{size}. {Messages.ClickWords}";
            AutomationProperties.SetName(Preview, $"{Messages.LabelPreview}, {size}");
            PlacePreview();
            ShowLabel();
        }

        public void FocusFirst()
        {
            // The boxes are new, and can only get the keyboard after their layout.
            UpdateLayout();
            if (_list is not null) BackToListButton.Focus(FocusState.Programmatic);
            else _boxes[_design.Fields[0]].FocusBox();
        }

        // ---- The fields ----

        private void MakeBoxes()
        {
            Fields.Children.Clear();
            _boxes.Clear();
            for (var index = 0; index < _design.Fields.Length; index++)
            {
                var field = _design.Fields[index];
                var box = MakeBox(field);
                if (field is LabelField.OldPrice or LabelField.OfferWord)
                {
                    // These are short, so the next one is beside it.
                    var pair = new Grid { ColumnSpacing = 12, ColumnDefinitions = { new(), new() } };
                    var second = MakeBox(_design.Fields[++index]);
                    Grid.SetColumn(second, 1);
                    pair.Children.Add(box);
                    pair.Children.Add(second);
                    Fields.Children.Add(pair);
                    continue;
                }
                if (field == LabelField.Barcode) Fields.Children.Add(MakeTypeList());
                Fields.Children.Add(box);
            }
        }

        private WordBox MakeBox(LabelField field)
        {
            var hasLines = LabelDesign.HasLines(field);
            var box = new WordBox
            {
                HasLines = hasLines,
                MaxLength = field == _design.CodeField ? MaxLettersInCode : hasLines ? MaxLettersInLines : MaxLetters,
                Text = _words[field],
            };
            _boxes[field] = box;
            NameBox(field);
            box.Changed += (_, _) =>
            {
                // It also comes once for the text that was there from the start.
                if (_words[field] == box.Text) return;
                _words[field] = box.Text;
                ShowLabel();
            };
            return box;
        }

        private void NameBox(LabelField field)
        {
            var kind = _words.KindIn(_design);
            _boxes[field].Header = Messages.FieldName(field, _design.Kind, kind);
            _boxes[field].Example = Messages.Example(field, _design.Kind, kind);
        }

        private StackPanel MakeTypeList()
        {
            var list = new ComboBox
            {
                Style = (Style)Application.Current.Resources["ListStyle"],
                ItemsSource = Enum.GetValues<BarcodeKind>().Select(Messages.BarcodeName).ToList(),
                SelectedIndex = (int)_words.BarcodeKind,
            };
            AutomationProperties.SetName(list, Messages.BarcodeType);
            list.SelectionChanged += (_, _) =>
            {
                if (list.SelectedIndex < 0 || list.SelectedIndex == (int)_words.BarcodeKind) return;
                _words.BarcodeKind = (BarcodeKind)list.SelectedIndex;
                NameBox(LabelField.Barcode);
                ShowLabel();
            };
            var header = new TextBlock { Text = Messages.BarcodeType, Style = (Style)Application.Current.Resources["LabelStyle"] };
            return new() { Spacing = 5, Children = { header, list } };
        }

        // ---- The label ----

        private void ShowLabel()
        {
            var look = _looks[_design.Kind];
            var label = LabelLayout.Make(_design, _words, look, _sheet, LabelView.Preview);
            Preview.Label = label;
            Look.Show(label);
            ShowFrame();
            foreach (var (field, box) in _boxes)
            {
                if (field == _design.CodeField) ShowCodeNote(box, field, label.BarcodeProblem);
                else box.ShowNote(NoteKind.Wrong, label.IsMissing(_words, field) ? Messages.LettersMissing : LabelDesign.PartsOf(field).Any(label.TooLong.Contains) ? Messages.TextTooLong : "");
            }

            CanGoOn = LabelLayout.HasContent(_design, _words, look)
                && (_design.CodeField is null || label.BarcodeProblem is BarcodeProblem.None or BarcodeProblem.Empty);
            Changed?.Invoke(this, EventArgs.Empty);
        }

        private void ShowCodeNote(WordBox box, LabelField field, BarcodeProblem problem)
        {
            var kind = _words.KindIn(_design);
            var typed = _words[field];
            var isTyping = problem == BarcodeProblem.WrongLength && typed.Trim().Length < (kind == BarcodeKind.UpcA ? 11 : 12);
            box.ShowNote(problem == BarcodeProblem.None ? NoteKind.Good : isTyping ? NoteKind.Hint : NoteKind.Wrong,
                Messages.AboutBarcode(kind, problem, typed));
        }

        // ---- The look ----

        private void OnLookChanged(object? sender, EventArgs e)
        {
            _looks[_design.Kind] = Look.Look;
            ShowLabel();
        }

        private void OnChoiceChanged(object? sender, EventArgs e) => ShowFrame();

        private void ShowFrame()
        {
            var label = Preview.Label;
            Preview.Frame = !Look.HasChoice || label is null ? null : Look.Chosen is { } field ? label.Texts[field].Box : label.Part;
        }

        private void OnPreviewClicked(object? sender, MmPoint place)
        {
            if (Preview.Label is not { } label) return;

            var near = label.Texts.Select(text => (Field: (LabelField?)text.Key, Distance: Distance(text.Value.Box, place)))
                .Where(text => text.Distance <= ClickRoom).OrderBy(text => text.Distance).ToList();
            if (near.Count > 0) Look.Choose(near[0].Field);
            else if (label.Part is { } part && IsOn(part, place)) Look.Choose(null);
            else return;
            // In a small window it can be further down.
            Look.StartBringIntoView(new() { VerticalAlignmentRatio = 0 });
        }

        private bool IsOn(MmRect part, MmPoint place)
        {
            if (_design.Kind != DesignKind.RoundJar) return Distance(part, place) == 0;
            var fromMiddle = Math.Sqrt(Math.Pow(place.X - part.X - part.Width / 2, 2) + Math.Pow(place.Y - part.Y - part.Height / 2, 2));
            return Math.Abs(fromMiddle - part.Width / 2) <= ClickRoom;
        }

        // 0 inside the box.
        private static double Distance(MmRect box, MmPoint place) =>
            Math.Max(Math.Max(box.X - place.X, place.X - box.Right), Math.Max(0, Math.Max(box.Y - place.Y, place.Y - box.Bottom)));

        private void OnDragOver(object sender, DragEventArgs e) => DroppedFiles.Accept(e, Messages.DropPicture);

        private async void OnDrop(object sender, DragEventArgs e)
        {
            e.Handled = true;
            var deferral = e.GetDeferral();
            await DropAsync(e.DataView, deferral.Complete);
        }

        /// <summary>The same without the drag events of Windows, so that tests never need a real drag.</summary>
        /// <param name="letGo">Called as soon as the data is not needed any more: the other app waits for it.</param>
        internal async Task DropAsync(DataPackageView data, Action letGo)
        {
            var paths = await DroppedFiles.ReadAsync(data, letGo);
            if (paths.Count == 1) await Look.UsePictureAsync(paths[0]);
            else Look.ShowError(paths.Count > 1 ? Messages.OnePicture : Messages.PictureWrongKind);
        }

        // ---- The room on the screen ----

        private void OnSizeChanged(object sender, SizeChangedEventArgs e)
        {
            var isSmall = e.NewSize.Width < SmallestWithThreeParts * Math.Sqrt(TextScale.Factor);
            if (isSmall == (LookBelow.Child is not null)) return;

            LookPart.Content = null;
            LookBelow.Child = null;
            if (isSmall) LookBelow.Child = Look;
            else LookPart.Content = Look;
            LookBelow.Visibility = isSmall ? Visibility.Visible : Visibility.Collapsed;
            LookPart.Visibility = isSmall ? Visibility.Collapsed : Visibility.Visible;
            LookColumn.Width = new(isSmall ? 0 : 282);
        }

        private void OnPreviewSizeChanged(object sender, SizeChangedEventArgs e) => PlacePreview();

        // As large as possible, with the size of the label right below it.
        private void PlacePreview()
        {
            var room = 68.0;
            var (width, height) = (PreviewPart.ActualWidth - room, PreviewPart.ActualHeight - room - 54 * TextScale.Factor);
            if (width < 10 || height < 10) return;

            var scale = Math.Min(width / _sheet.LabelWidth, height / _sheet.LabelHeight);
            (Preview.Width, Preview.Height) = (_sheet.LabelWidth * scale + 4, _sheet.LabelHeight * scale + 4);
        }
    }
}
