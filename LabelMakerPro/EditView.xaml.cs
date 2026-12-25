using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace LabelMakerPro
{
    /// <summary>The Edit step: the fields of the design on the left, and the label as it will be printed.</summary>
    public sealed partial class EditView : UserControl
    {
        private const int MaxLetters = 200;
        private const int MaxLettersInLines = 1000;

        // A QR code can hold more than a line of text.
        private const int MaxLettersInCode = 2400;

        private readonly Dictionary<LabelField, WordBox> _boxes = [];
        private LabelDesign _design = LabelDesign.All[0];
        private LabelWords _words = new();
        private LabelSheet _sheet = SheetLists.A4[0];

        public EditView() => InitializeComponent();

        /// <summary>The user can or can't go on now.</summary>
        public event EventHandler? Changed;

        /// <summary>False while there is nothing to print, or while the barcode is not right.</summary>
        public bool CanGoOn { get; private set; }

        /// <summary>Call it when the user comes to this step.</summary>
        public void Start(LabelDesign design, LabelWords words, LabelSheet sheet)
        {
            (_design, _words, _sheet) = (design, words, sheet);
            MakeBoxes();
            FieldsPart.ChangeView(null, 0, null, true);
            SizeText.Text = Messages.LabelSize(sheet);
            AutomationProperties.SetName(Preview, $"{Messages.LabelPreview}, {SizeText.Text}");
            PlacePreview();
            ShowLabel();
        }

        public void FocusFirst()
        {
            // The boxes are new, and can only get the keyboard after their layout.
            UpdateLayout();
            _boxes[_design.Fields[0]].FocusBox();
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
            var label = LabelLayout.Make(_design, _words, _sheet, LabelView.Preview);
            Preview.Label = label;
            foreach (var (field, box) in _boxes)
            {
                if (field == _design.CodeField) ShowCodeNote(box, field, label.BarcodeProblem);
                else box.ShowNote(NoteKind.Wrong, label.TooLong.Contains(field) ? Messages.TextTooLong : "");
            }

            CanGoOn = _words.IsFilledIn(_design)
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

        private void OnPreviewSizeChanged(object sender, SizeChangedEventArgs e) => PlacePreview();

        // As large as possible, with the size of the label right below it.
        private void PlacePreview()
        {
            var room = 68.0;
            var (width, height) = (PreviewPart.ActualWidth - room, PreviewPart.ActualHeight - room - 34 * TextScale.Factor);
            if (width < 10 || height < 10) return;

            var scale = Math.Min(width / _sheet.LabelWidth, height / _sheet.LabelHeight);
            (Preview.Width, Preview.Height) = (_sheet.LabelWidth * scale + 4, _sheet.LabelHeight * scale + 4);
        }
    }
}
