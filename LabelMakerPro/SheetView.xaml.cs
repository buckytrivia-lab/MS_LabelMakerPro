using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace LabelMakerPro
{
    /// <summary>The Sheet step: the user chooses a label sheet or measures their own.</summary>
    public sealed partial class SheetView : UserControl
    {
        private const double CardWidth = 270;
        private const double CardHeight = 142;

        // The sheet that each of the three choices goes back to while the app is open.
        private readonly Dictionary<SheetTab, LabelSheet> _last = [];

        private SheetTab _tab;
        private LabelSheet _chosen;
        private bool _isFormOpen;
        // The boxes have something that is not saved yet, also while another list is open.
        private bool _hasDraft;
        private bool _isFilling;
        private bool _isRoundFirst;
        // The sheet of a saved label that is not in the lists any more, or has other measurements there.
        private LabelSheet? _extra;

        public SheetView()
        {
            InitializeComponent();
            Form.Changed += (_, _) => ShowChoice();
            Form.SaveAsked += (_, _) => _ = SaveFormAsync();
            Form.CancelAsked += (_, _) => CloseForm();
            Units.Changed += (_, _) =>
            {
                if (!_isFormOpen) ShowCards();
            };

            // The last sheet. On the first start the most used one of the country.
            var first = Units.IsLetterCountry ? PaperSize.Letter : PaperSize.A4;
            var saved = AppSettings.Values;
            _chosen = SheetLists.A4.Concat(SheetLists.Letter).Concat(OwnSheets).FirstOrDefault(sheet => sheet.Id == saved.Sheet)
                ?? SheetLists.Of(first)[0];
            _tab = saved.Tab switch
            {
                // An own sheet is in two lists.
                SheetTab.Own => SheetTab.Own,
                null => TabOf(first),
                _ => TabOf(_chosen.Paper),
            };
            _last[_tab] = _chosen;
            (_tab switch { SheetTab.A4 => A4Tab, SheetTab.Letter => LetterTab, _ => OwnTab }).IsChecked = true;
        }

        /// <summary>Another sheet, or the user can or can't go on now.</summary>
        public event EventHandler? Changed;

        /// <summary>The sheet that the next steps use.</summary>
        public LabelSheet Sheet => _chosen;

        /// <summary>False while the sizes in the boxes don't fit.</summary>
        public bool CanGoOn => !_isFormOpen || Form.Size is { IsRight: true };

        private static IEnumerable<LabelSheet> OwnSheets => AppSettings.Values.OwnSizes.Select(size => size.ToSheet());

        private static SheetTab TabOf(PaperSize paper) => paper == PaperSize.A4 ? SheetTab.A4 : SheetTab.Letter;

        /// <summary>For a design that is made for round labels. The chosen sheet stays the same.</summary>
        public void ShowRoundFirst(bool isRoundFirst)
        {
            if (isRoundFirst == _isRoundFirst) return;

            _isRoundFirst = isRoundFirst;
            if (!_isFormOpen) ShowCards();
        }

        /// <summary>For a saved label: chooses its sheet, with the measurements that the label has.</summary>
        public void Use(LabelSheet sheet)
        {
            _extra = SheetLists.Of(sheet.Paper).Concat(OwnSheets).Contains(sheet) ? null : sheet;
            _chosen = sheet;
            // Boxes that are open keep what is typed in them.
            HideForm();
            SearchBox.Text = "";
            var tab = TabOf(sheet.Paper);
            if (_tab == tab) ShowCards();
            else (tab == SheetTab.A4 ? A4Tab : LetterTab).IsChecked = true;
        }

        /// <summary>For a new label: only the sheets of the lists.</summary>
        public void Reset()
        {
            if (_extra is null) return;
            _extra = null;
            if (!_isFormOpen) ShowCards();
            // The boxes are open, but this must be a sheet of the lists too.
            else if (_chosen.OwnName is not null && !OwnSheets.Contains(_chosen)) _chosen = SheetLists.Of(_chosen.Paper)[0];
        }

        /// <summary>Call it when the user goes on. Saves the size that is still in the boxes, so that it can't get lost.</summary>
        public Task FinishAsync() => _isFormOpen ? SaveFormAsync() : Task.CompletedTask;

        private void OnTab(object sender, RoutedEventArgs e)
        {
            var tab = ReferenceEquals(sender, A4Tab) ? SheetTab.A4 : ReferenceEquals(sender, LetterTab) ? SheetTab.Letter : SheetTab.Own;
            if (tab != _tab) SearchBox.Text = "";
            _tab = tab;
            if (tab != AppSettings.Values.Tab) AppSettings.Change(data => data.Tab = tab);

            // The boxes keep what is typed in them while the user looks at the other lists.
            if (tab == SheetTab.Own && _hasDraft)
            {
                ShowForm();
                return;
            }
            HideForm();
            ShowCards();
        }

        // ---- The cards ----

        private void ShowCards()
        {
            var own = OwnSheets.Reverse();
            List<LabelSheet> all = _tab switch
            {
                SheetTab.A4 => [.. own.Where(sheet => sheet.Paper == PaperSize.A4), .. SheetLists.A4],
                SheetTab.Letter => [.. own.Where(sheet => sheet.Paper == PaperSize.Letter), .. SheetLists.Letter],
                _ => [.. own],
            };
            if (_extra is not null && _tab == TabOf(_extra.Paper)) all.Insert(0, _extra);

            // Keeps the order inside both groups.
            if (_isRoundFirst) all = [.. all.OrderBy(sheet => sheet.Shape != LabelShape.Round)];

            if (all.Count == 0)
            {
                StartNew();
                return;
            }

            // Always one of this list, but not another one only because the search doesn't find it.
            if (!all.Contains(_chosen))
            {
                _chosen = all.FirstOrDefault(sheet => sheet.Id == _chosen.Id)
                    ?? all.FirstOrDefault(sheet => sheet.Id == _last.GetValueOrDefault(_tab)?.Id) ?? all[0];
            }

            var found = SheetSearch.Find(all, SearchBox.Text);
            var cards = found.Select(sheet => new SheetCard(sheet, isFromLabel: sheet == _extra)).ToList();
            var card = cards.Find(card => card.Sheet == _chosen);
            _isFilling = true;
            Cards.ItemsSource = cards;
            Cards.SelectedItem = card;
            _isFilling = false;
            // Not away from the round sheets, which the user should see.
            if (_isRoundFirst && card?.Sheet.Shape != LabelShape.Round) card = cards.FirstOrDefault();
            if (card is not null) Cards.ScrollIntoView(card);
            AutomationProperties.SetName(Cards, _tab switch
            {
                SheetTab.A4 => Messages.SheetsOnA4,
                SheetTab.Letter => Messages.SheetsOnLetter,
                _ => Messages.YourSizes,
            });

            var nothing = cards.Count > 0
                ? ""
                : Messages.NothingFound(SearchBox.Text.Trim(), _tab == SheetTab.Letter ? PaperSize.Letter : PaperSize.A4);
            if (nothing.Length > 0 && nothing != NothingText.Text) ScreenReader.Say(SearchBox, nothing);
            NothingText.Text = nothing;
            NothingText.Visibility = cards.Count > 0 ? Visibility.Collapsed : Visibility.Visible;
            Cards.Visibility = cards.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

            Remember();
            ShowChoice();
        }

        private void OnCardChosen(object sender, SelectionChangedEventArgs e)
        {
            if (_isFilling || Cards.SelectedItem is not SheetCard card) return;

            _chosen = card.Sheet;
            Remember();
            ShowChoice();
        }

        private void Remember()
        {
            // It is not in the lists for the next label.
            if (_chosen == _extra) return;
            _last[_tab] = _chosen;
            if (AppSettings.Values.Sheet != _chosen.Id) AppSettings.Change(data => data.Sheet = _chosen.Id);
        }

        private void OnSearch(object? sender, EventArgs e)
        {
            if (_tab != SheetTab.Own) ShowCards();
        }

        // ---- The preview ----

        private void ShowChoice()
        {
            var size = Form.Size;
            var isWrong = _isFormOpen && size is null;
            // The paper alone while a box is wrong.
            var sheet = !_isFormOpen ? _chosen : size?.ToSheet() ?? SheetLists.Of(Form.Paper)[0];
            Preview.HasLabels = !isWrong;
            Preview.Sheet = sheet;
            PreviewTitle.Text = isWrong ? Messages.NotReady : Messages.LabelsOnPaper(sheet);
            PreviewText.Text = isWrong ? Messages.FixTheBoxes : Messages.AcrossAndDown(sheet);
            Changed?.Invoke(this, EventArgs.Empty);
        }

        // ---- My own size ----

        private void StartNew()
        {
            // As a start, the last sheet that was not an own one.
            var paper = _chosen.Paper;
            var from = _chosen.OwnName is null && _chosen.LeftMargin > 0 ? _chosen : SheetLists.Of(paper)[0];
            var names = AppSettings.Values.OwnSizes.Select(size => size.Name).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
            var number = 1;
            while (names.Contains(Messages.FirstName(number))) number++;
            OpenForm(OwnSize.From(from, Messages.FirstName(number)));
        }

        private void OpenForm(OwnSize size)
        {
            _hasDraft = true;
            _isFormOpen = true;
            Form.Start(size, canCancel: AppSettings.Values.OwnSizes.Count > 0);
            ShowForm();
        }

        private void ShowForm()
        {
            _isFormOpen = true;
            Form.Visibility = Visibility.Visible;
            Cards.Visibility = NothingText.Visibility = SearchBox.Visibility = OwnButtons.Visibility = Visibility.Collapsed;
            ShowChoice();
        }

        private void HideForm()
        {
            _isFormOpen = false;
            Form.Visibility = Visibility.Collapsed;
            var isOwn = _tab == SheetTab.Own;
            OwnButtons.Visibility = isOwn ? Visibility.Visible : Visibility.Collapsed;
            SearchBox.Visibility = isOwn ? Visibility.Collapsed : Visibility.Visible;
        }

        private void CloseForm()
        {
            _hasDraft = false;
            HideForm();
            ShowCards();
            FocusNewButton();
        }

        private async Task SaveFormAsync()
        {
            if (Form.Size is not { IsRight: true } size) return;

            var isSaved = AppSettings.Change(data =>
            {
                var place = data.OwnSizes.FindIndex(old => old.Id == size.Id);
                if (place < 0) data.OwnSizes.Add(size);
                else data.OwnSizes[place] = size;
            });
            _chosen = size.ToSheet();
            CloseForm();
            ScreenReader.Say(this, Messages.SizeSaved);
            if (!isSaved) await Dialogs.TellAsync(Messages.SizeNotSaved, Messages.SizeNotSavedWhy);
        }

        private void OnNewSize(object sender, RoutedEventArgs e)
        {
            StartNew();
            Form.FocusFirst();
        }

        private void OnChangeSize(object sender, RoutedEventArgs e)
        {
            if (FindOwn(_chosen.Id) is not { } size) return;
            OpenForm(size);
            Form.FocusFirst();
        }

        private async void OnDeleteSize(object sender, RoutedEventArgs e)
        {
            if (FindOwn(_chosen.Id) is not { } size
                || !await Dialogs.AskAsync(Messages.DeleteTitle(size.Name), Messages.DeleteText, Messages.DeleteSize)) return;

            // The move for the printer stays: a saved label can still have this size.
            AppSettings.Change(data => data.OwnSizes.RemoveAll(old => old.Id == size.Id));
            _last.Remove(SheetTab.Own);
            if (AppSettings.Values.OwnSizes.Count > 0)
            {
                ShowCards();
                FocusNewButton();
                return;
            }

            // The boxes are open now, but until they are saved the last sheet is one that is still there.
            _chosen = SheetLists.Of(size.Paper)[0];
            AppSettings.Change(data => data.Sheet = _chosen.Id);
            StartNew();
            OwnTab.Focus(FocusState.Programmatic);
        }

        private void FocusNewButton()
        {
            // It has just been hidden, and can only get the keyboard after its layout.
            UpdateLayout();
            NewButton.Focus(FocusState.Programmatic);
        }

        private static OwnSize? FindOwn(string id) => AppSettings.Values.OwnSizes.Find(size => size.Id == id);

        // ---- Room ----

        private void OnSizeChanged(object sender, SizeChangedEventArgs e)
        {
            var width = e.NewSize.Width;
            PreviewColumn.Width = new(Math.Clamp(width * 0.3, 220, 460));

            // Too narrow for the choices and the search side by side.
            var isNarrow = width * 0.7 < 620 * TextScale.Factor;
            TabsColumn.MaxWidth = isNarrow ? double.PositiveInfinity : 380;
            SearchColumn.Width = isNarrow ? new(0) : new(0.82, GridUnitType.Star);
            (Tools.ColumnSpacing, Tools.RowSpacing) = isNarrow ? (0, 10) : (10, 0);
            Grid.SetColumn(SearchBox, isNarrow ? 0 : 1);
            Grid.SetRow(SearchBox, isNarrow ? 1 : 0);
        }

        private void OnCardsSizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (Cards.ItemsPanelRoot is not ItemsWrapGrid panel) return;
            // With large text the words are higher than the picture.
            var scale = TextScale.Factor;
            var columns = Math.Max(1, (int)(e.NewSize.Width / (CardWidth * scale)));
            panel.ItemWidth = Math.Floor(e.NewSize.Width / columns);
            panel.ItemHeight = CardHeight * (1 + (scale - 1) * 0.6);
        }
    }
}
