using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;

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

        public EditView() => InitializeComponent();

        /// <summary>The user can or can't go on now.</summary>
        public event EventHandler? Changed;

        /// <summary>False while there is nothing to print, or while the barcode is not right.</summary>
        public bool CanGoOn { get; private set; }

        /// <summary>Call it when the user comes to this step.</summary>
        public void Start(LabelDesign design, LabelWords words, LabelLooks looks, LabelSheet sheet)
        {
            (_design, _words, _looks, _sheet) = (design, words, looks, sheet);
            MakeBoxes();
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
            var look = _looks[_design.Kind];
            var label = LabelLayout.Make(_design, _words, look, _sheet, LabelView.Preview);
            Preview.Label = label;
            Look.Show(label);
            ShowFrame();
            foreach (var (field, box) in _boxes)
            {
                if (field == _design.CodeField) ShowCodeNote(box, field, label.BarcodeProblem);
                else box.ShowNote(NoteKind.Wrong, IsMissing(label, field) ? Messages.LettersMissing : LabelDesign.PartsOf(field).Any(label.TooLong.Contains) ? Messages.TextTooLong : "");
            }

            CanGoOn = LabelLayout.HasContent(_design, _words, look)
                && (_design.CodeField is null || label.BarcodeProblem is BarcodeProblem.None or BarcodeProblem.Empty);
            Changed?.Invoke(this, EventArgs.Empty);
        }

        // The word before the old price is drawn together with it.
        private bool IsMissing(DrawnLabel label, LabelField field) =>
            !_words.IsEmpty(field) && LabelDesign.PartsOf(field == LabelField.BeforeWord ? LabelField.OldPrice : field)
                .Any(part => label.Texts.GetValueOrDefault(part) is { IsMissing: true });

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

        // Accepts everything: without that there is no Drop to explain a refusal in.
        private void OnDragOver(object sender, DragEventArgs e)
        {
            e.Handled = true;
            e.AcceptedOperation = DataPackageOperation.Copy;
            if (e.DragUIOverride is { } hint) hint.Caption = Messages.DropPicture;
        }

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
            string[] paths = [];
            try
            {
                if (data.Contains(StandardDataFormats.StorageItems))
                {
                    var items = await data.GetStorageItemsAsync();
                    // Things from other apps, such as pictures in a mail, can have no path.
                    paths = [.. items.OfType<StorageFile>().Select(file => file.Path).Where(path => path.Length > 0)];
                }
            }
            catch (Exception ex)
            {
                CrashLog.Write(ex, "Drop picture", withMessage: false);
            }
            finally
            {
                letGo();
            }

            if (paths.Length == 1) await Look.UsePictureAsync(paths[0]);
            else Look.ShowError(paths.Length > 1 ? Messages.OnePicture : Messages.PictureWrongKind);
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
