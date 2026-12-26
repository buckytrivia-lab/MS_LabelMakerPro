using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;

namespace LabelMakerPro
{
    /// <summary>The Edit step for a list: which column goes where, the rows with their ticks, and the first labels.</summary>
    public sealed partial class RowsView : UserControl
    {
        // The column of the ticks, as in ListRowView.
        private const double TickWidth = 44;

        // The bar for scrolling is over the last column otherwise.
        private const double BarWidth = 16;

        // With fewer rows on the screen, the whole page scrolls.
        private const double SmallestTable = 230;

        private const double PreviewWidth = 290;
        private const double SmallPreviewWidth = 196;
        private const double SmallestWithLargePreview = 1060;
        private const double SmallestWithButtonsBeside = 820;
        private const int FirstLabels = 3;

        private readonly List<ListRowView> _views = [];
        private readonly ListOpening _opening;
        private LabelDesign _design = LabelDesign.All[0];
        private LabelWords _words = new();
        private LabelLooks _looks = new();
        private LabelSheet _sheet = SheetLists.A4[0];
        private ListPlan? _plan;

        // The list that this page listens to.
        private LabelList? _list;
        private List<TableColumn> _columns = [];
        private ScrollViewer? _tableScroller;
        private bool _showsProblems;
        private bool _isFilling;

        // What is in the preview now.
        private (ListPlan Plan, IReadOnlyList<ListRow> Rows)? _shown;

        public RowsView()
        {
            InitializeComponent();
            KindList.ItemsSource = Enum.GetValues<BarcodeKind>().Select(Messages.BarcodeName).ToList();
            ShowParts(false);
            _opening = new(Note);
            _opening.Opened += (list, isAgain) => ListOpened?.Invoke(list, isAgain);
        }

        /// <summary>The number of labels is another one, or the user can or can't go on now.</summary>
        public event EventHandler? Changed;

        /// <summary>The user wants to type the words.</summary>
        public event EventHandler? TypeAsked;

        /// <summary>A list is read. With true if it is the same file again.</summary>
        public event Action<LabelList, bool>? ListOpened;

        /// <summary>The user wants to change the look, and sees this row meanwhile.</summary>
        public event EventHandler<ListRow>? LookAsked;

        /// <summary>How many rows are printed.</summary>
        public int Count { get; private set; }

        /// <summary>All rows are checked, and at least one is printed.</summary>
        public bool CanGoOn => Count > 0 && _plan is { HasColumn: true } && _list is { IsChecked: true };

        /// <summary>Call it when the user comes to this step, and when there is another list.</summary>
        public void Start(LabelDesign design, LabelWords words, LabelLooks looks, LabelSheet sheet, LabelSource source)
        {
            (_design, _words, _looks, _sheet) = (design, words, looks, sheet);
            Source.Show(true);
            Use(source.List);
            if (_list is not null) ShowList();
            else
            {
                (_plan, Count) = (null, 0);
                Changed?.Invoke(this, EventArgs.Empty);
            }
        }

        /// <summary>The user goes on with something else.</summary>
        public void Stop()
        {
            _opening.Stop();
            Note.Hide();
        }

        public void FocusFirst()
        {
            UpdateLayout();
            if (_list is null) OpenButton.Focus(FocusState.Programmatic);
            else if (Head.Children.OfType<StackPanel>().FirstOrDefault()?.Children[1] is ComboBox first) first.Focus(FocusState.Programmatic);
        }

        public void FocusSource()
        {
            UpdateLayout();
            Source.FocusChoice();
        }

        public void FocusLook()
        {
            UpdateLayout();
            LookButton.Focus(FocusState.Programmatic);
        }

        /// <summary>What was wrong with the columns after "Open again".</summary>
        public void ShowOpenedAgain(IReadOnlyList<ListSlot> gone)
        {
            if (gone.Count == 0) Note.ShowGood(Messages.ListOpenedAgain, "");
            else Note.ShowWrong(Messages.ListOpenedAgain, Messages.ColumnsGone(gone.Select(NameOf).ToList()));
        }

        private void Use(LabelList? list)
        {
            if (list == _list) return;

            if (_list is not null) _list.Checked -= OnChecked;
            _list = list;
            if (list is not null) list.Checked += OnChecked;
            (_showsProblems, _shown) = (false, null);
            // Before the new columns: the rows on the screen have the cells of the list before.
            ForgetRows();
            _isFilling = true;
            Table.ItemsSource = null;
            _isFilling = false;
            ShowParts(list is not null);
        }

        private void ShowParts(bool hasList)
        {
            ShowIf(EmptyPart, !hasList);
            foreach (var part in new UIElement[] { FilePart, TablePart, PreviewPart }) ShowIf(part, hasList);
            ShowIf(TypedText, false);
            ShowIf(ProblemPart, false);
        }

        private static void ShowIf(UIElement part, bool isShown) => part.Visibility = isShown ? Visibility.Visible : Visibility.Collapsed;

        private string NameOf(ListSlot slot) => Messages.SlotName(slot, _design.Kind, _words.KindIn(_design));

        // ---- The list ----

        private void ShowList()
        {
            var list = _list!;
            var hasLooked = list.FindColumns(_design);
            if (hasLooked && _design.HasBarcodeKind && list.FindKind(_words.BarcodeKind) is { } kind) _words.BarcodeKind = kind;

            _isFilling = true;
            FileName.Text = list.FileName;
            HeadingsSwitch.IsOn = list.HasHeadings;
            HeadingsSwitch.IsEnabled = list.AllRows.Skip(1).Any();
            ShowIf(AgainButton, list.Path is not null);
            ShowIf(KindPart, _design.HasBarcodeKind);
            KindList.SelectedIndex = (int)_words.BarcodeKind;
            _isFilling = false;
            MakeHead();
            Check();
            ShowRows();
        }

        /// <summary>Makes the labels of all rows again if something is different: the columns, the look or the sheet.</summary>
        public void Check()
        {
            if (_list is not { } list) return;

            _plan = new(list, _design, _words, _looks[_design.Kind], _sheet);
            if (_plan.HasColumn) list.Check(_plan);
            else
            {
                // Without a column, no row has anything. That is not a problem of the rows.
                list.StopChecking();
                foreach (var row in list.Rows) row.Show(RowCheck.Good, null);
            }
            Summarize();
        }

        private void OnChecked(object? sender, EventArgs e)
        {
            if (_showsProblems && _list is { IsChecked: true }) ShowRows();
            Summarize();
        }

        private void ShowRows()
        {
            var rows = _showsProblems ? _list!.Rows.Where(row => row.Check.Problem != RowProblem.None).ToList() : _list!.Rows;
            if (Table.ItemsSource is IReadOnlyList<ListRow> now && now.SequenceEqual(rows)) return;
            var chosen = Table.SelectedItem;
            ForgetRows();
            _isFilling = true;
            Table.ItemsSource = rows;
            Table.SelectedItem = rows.Contains(chosen) ? chosen : null;
            _isFilling = false;
        }

        // The table makes new ones for other rows. Kept here, the old ones would stay in the memory until the app is closed.
        private void ForgetRows()
        {
            foreach (var view in _views) view.Clear();
            _views.Clear();
        }

        /// <summary>Everything that depends on the ticks and the problems.</summary>
        private void Summarize()
        {
            if (_list is not { } list || _plan is not { } plan) return;

            var rows = list.Rows;
            Count = plan.HasColumn ? rows.Count(row => row.IsTicked) : 0;
            CountText.Text = string.Join(". ", new[]
            {
                list.IsCut ? Messages.FirstRows(ExcelList.MostRows) : Messages.Rows(rows.Count),
                list.Path is null ? Messages.SavedCopy : "",
                plan.HasColumn && !list.IsChecked ? Messages.Checking : "",
            }.Where(text => text.Length > 0));

            var good = rows.Where(row => row.Check.Problem == RowProblem.None).ToList();
            var ticked = good.Count(row => row.IsTicked);
            AllBox.IsChecked = ticked == 0 ? false : ticked == good.Count ? true : null;
            AllBox.IsEnabled = good.Count > 0;
            ShowTyped(plan);
            ShowProblems(list, plan);
            ShowPreview();
            Changed?.Invoke(this, EventArgs.Empty);
        }

        private void ShowTyped(ListPlan plan)
        {
            var words = plan.TypedWords.ToList();
            TypedText.Text = words.Count > 0 ? Messages.TypedOnAll(words) : "";
            ShowIf(TypedText, words.Count > 0);
        }

        private void ShowProblems(LabelList list, ListPlan plan)
        {
            var problems = list.Rows.Where(row => row.Check.Problem != RowProblem.None).ToList();
            var leftOut = problems.Where(row => row.IsLeftOut).ToList();
            ShowIf(ProblemPart, problems.Count > 0 || _showsProblems);
            ProblemButton.Content = _showsProblems ? Messages.ShowAllRows : Messages.ShowProblems(problems.Count);
            var before = ProblemTitle.Text;
            if (leftOut.Count > 0)
            {
                var first = Messages.RowTitle(leftOut[0].Number, plan.TitleOf(leftOut[0]));
                ProblemTitle.Text = Messages.LeftOut(leftOut.Count, first);
                ProblemText.Text = Messages.WhyLeftOut(leftOut.Count, first, leftOut[0].Check.Text, list.Path is not null);
            }
            else (ProblemTitle.Text, ProblemText.Text) = (problems.Count > 0 ? Messages.PrintedWithProblem(problems.Count) : "", "");
            if (list.IsChecked && ProblemTitle.Text.Length > 0 && ProblemTitle.Text != before) ScreenReader.Say(this, ProblemTitle.Text);
        }

        private void OnShowProblems(object sender, RoutedEventArgs e)
        {
            _showsProblems = !_showsProblems;
            ShowRows();
            Summarize();
        }

        // ---- The columns ----

        private void MakeHead()
        {
            var list = _list!;
            Head.Children.Clear();
            Head.ColumnDefinitions.Clear();
            Head.ColumnDefinitions.Add(new() { Width = new(TickWidth) });
            var headings = list.Columns.Select(list.HeadingOf).ToList();
            foreach (var slot in ListSlot.Of(_design))
            {
                // "Leave empty", the words from "Type it" if there are any, and then the columns.
                List<(SlotSource Source, string Name)> choices = [(SlotSource.Empty, Messages.LeaveEmpty)];
                if (slot.Line == 0 && _words.IsTyped(slot.Field)) choices.Add((SlotSource.Typed, Messages.SameOnAll(_words[slot.Field])));
                foreach (var column in list.Columns)
                {
                    var heading = list.HeadingOf(column);
                    choices.Add((new(SourceKind.Column, column), Messages.ColumnName(column, heading, list.FirstWordsIn(column),
                        headings.Count(other => other.Equals(heading, StringComparison.CurrentCultureIgnoreCase)) == 1)));
                }

                var source = list.SourceOf(slot, _words);
                var box = new ComboBox
                {
                    Style = (Style)Application.Current.Resources["ListStyle"],
                    ItemTemplate = (DataTemplate)Application.Current.Resources["TrimmedTemplate"],
                    ItemsSource = choices.Select(choice => choice.Name).ToList(),
                    SelectedIndex = Math.Max(0, choices.FindIndex(choice => choice.Source == source)),
                    Tag = slot,
                    Padding = new(10, 5, 0, 7),
                };
                AutomationProperties.SetName(box, Messages.ColumnFor(NameOf(slot)));
                box.SelectionChanged += (_, _) =>
                {
                    if (box.SelectedIndex < 0 || _list != list) return;
                    var chosen = choices[box.SelectedIndex].Source;
                    if (chosen == list.SourceOf(slot, _words)) return;
                    list.Choose(slot, chosen);
                    if (slot.Field == LabelField.Barcode && list.FindKind(_words.BarcodeKind) is { } kind)
                    {
                        _words.BarcodeKind = kind;
                        KindList.SelectedIndex = (int)kind;
                    }
                    PlaceColumns();
                    Check();
                };
                box.GotFocus += (_, _) => BringColumnIntoView(box);
                var header = new TextBlock
                {
                    Text = NameOf(slot), Style = (Style)Application.Current.Resources["LabelStyle"], TextTrimming = TextTrimming.CharacterEllipsis,
                };
                var part = new StackPanel { Margin = new(0, 8, 8, 10), Spacing = 5, Children = { header, box } };
                Grid.SetColumn(part, Head.ColumnDefinitions.Count);
                Head.ColumnDefinitions.Add(new());
                Head.Children.Add(part);
            }
            PlaceColumns();
        }

        // How much room a place needs: the first is the smallest, the second its part of the room that is left.
        private static (double Smallest, double Part) RoomFor(ListSlot slot) => slot.Field switch
        {
            LabelField.Price or LabelField.OldPrice => (128, 1.3),
            LabelField.ProductName or LabelField.JarName or LabelField.BadgeName or LabelField.FileTitle or LabelField.BlankText or LabelField.QrText => (156, 2.4),
            LabelField.Barcode => (140, 2),
            _ => (128, 1.6),
        };

        private void PlaceColumns()
        {
            if (_list is not { } list || TablePart.ActualWidth < 100) return;

            var slots = ListSlot.Of(_design);
            var scale = Math.Sqrt(TextScale.Factor);
            var smallest = slots.Sum(slot => RoomFor(slot).Smallest * scale);
            var more = Math.Max(0, TablePart.ActualWidth - 2 - TickWidth - BarWidth - smallest);
            var parts = slots.Sum(slot => RoomFor(slot).Part);
            _columns =
            [
                .. slots.Select(slot =>
                {
                    var source = list.SourceOf(slot, _words);
                    return new TableColumn(slot, source.Kind == SourceKind.Column ? list.IndexOf(source.Column) : -1,
                        source.Kind == SourceKind.Typed ? Messages.OneLine(_words[slot.Field]) : "", slot.Field == _design.CodeField && slot.Field == LabelField.Barcode,
                        Math.Floor(RoomFor(slot).Smallest * scale + more * RoomFor(slot).Part / parts));
                }),
            ];
            for (var index = 0; index < _columns.Count; index++) Head.ColumnDefinitions[index + 1].Width = new(_columns[index].Width);
            Head.Width = TickWidth + _columns.Sum(column => column.Width);
            foreach (var view in _views) view.Change(_columns);
        }

        private void OnHeadings(object sender, RoutedEventArgs e)
        {
            if (_isFilling || _list is not { } list || HeadingsSwitch.IsOn == list.HasHeadings) return;
            list.HasHeadings = HeadingsSwitch.IsOn;
            ShowList();
        }

        private void OnKind(object sender, SelectionChangedEventArgs e)
        {
            if (_isFilling || KindList.SelectedIndex < 0 || KindList.SelectedIndex == (int)_words.BarcodeKind) return;
            _words.BarcodeKind = (BarcodeKind)KindList.SelectedIndex;
            // A QR code has another name above its column.
            MakeHead();
            Check();
        }

        // ---- The table ----

        private void OnRowShown(ListViewBase sender, ContainerContentChangingEventArgs args)
        {
            args.Handled = true;
            if (args.ItemContainer.ContentTemplateRoot is not ListRowView view) return;
            if (args.InRecycleQueue)
            {
                view.Clear();
                return;
            }
            if (!_views.Contains(view))
            {
                _views.Add(view);
                // The table can use one again that was forgotten. Two answers to one click would undo each other.
                view.TickAsked -= OnTickAsked;
                view.TickAsked += OnTickAsked;
            }
            view.Show((ListRow)args.Item, _columns, args.ItemContainer);
        }

        private void OnTickAsked(object? sender, ListRow row) => Tick(row);

        private void Tick(ListRow row)
        {
            if (row.Check.IsBlocked)
            {
                ScreenReader.Say(Table, row.Check.Text);
                return;
            }
            row.Choose(!row.IsTicked);
            Summarize();
        }

        // Only the rows without a problem. The user decides about each of the others.
        private void OnTickAll(object sender, RoutedEventArgs e)
        {
            if (_list is not { } list) return;

            var good = list.Rows.Where(row => row.Check.Problem == RowProblem.None).ToList();
            if (good.All(row => row.IsTicked)) foreach (var row in list.Rows) row.Choose(false);
            else foreach (var row in good) row.Choose(null);
            Summarize();
        }

        // The space bar sets the tick. The arrow keys, Home, End and Page Down are the table's own.
        private void OnTableKey(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key != VirtualKey.Space || e.OriginalSource is not ListViewItem item || Table.ItemFromContainer(item) is not ListRow row) return;
            e.Handled = true;
            // Not again and again while the key is held down.
            if (e.KeyStatus.WasKeyDown) return;
            Tick(row);
            ScreenReader.Say(Table, row.IsTicked ? Messages.RowIsTicked : Messages.RowIsNotTicked);
        }

        private void OnRowChosen(object sender, SelectionChangedEventArgs e)
        {
            if (!_isFilling) ShowPreview();
        }

        private void OnTableLoaded(object sender, RoutedEventArgs e)
        {
            if (_tableScroller is not null || Find(Table) is not { } scroller) return;
            _tableScroller = scroller;
            scroller.ViewChanged += (_, _) => HeadPlace.X = -scroller.HorizontalOffset;

            static ScrollViewer? Find(DependencyObject parent)
            {
                for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
                {
                    var child = VisualTreeHelper.GetChild(parent, index);
                    if ((child as ScrollViewer ?? Find(child)) is { } found) return found;
                }
                return null;
            }
        }

        private void BringColumnIntoView(ComboBox box)
        {
            if (_tableScroller is not { } scroller) return;
            var index = Grid.GetColumn((FrameworkElement)box.Parent) - 1;
            var left = TickWidth + _columns.Take(index).Sum(column => column.Width);
            var right = left + _columns[index].Width;
            if (left - TickWidth < scroller.HorizontalOffset) scroller.ChangeView(left - TickWidth, null, null);
            else if (right > scroller.HorizontalOffset + scroller.ViewportWidth) scroller.ChangeView(right - scroller.ViewportWidth, null, null);
        }

        // ---- The preview ----

        private void ShowPreview()
        {
            if (_list is not { } list || _plan is not { } plan) return;

            var chosen = plan.HasColumn ? Table.SelectedItem as ListRow : null;
            var rows = !plan.HasColumn ? new() : chosen is not null ? new List<ListRow> { chosen } : list.Rows.Where(row => row.IsTicked).Take(FirstLabels).ToList();
            ShowIf(PreviewHint, !plan.HasColumn);
            ShowIf(FirstButton, chosen is not null);
            LookButton.IsEnabled = plan.HasColumn && list.Rows.Count > 0;
            PreviewTitle.Text = chosen is null ? Messages.Preview : Messages.RowOf(chosen.Number, plan.TitleOf(chosen));
            if (_shown is { } shown && shown.Plan.IsSame(plan) && shown.Rows.SequenceEqual(rows)) return;

            _shown = (plan, rows);
            Pictures.Children.Clear();
            foreach (var row in rows)
            {
                // Now, and not when its turn comes in the background.
                var picture = new LabelPicture { Label = plan.Make(row).Label };
                AutomationProperties.SetName(picture, $"{Messages.LabelPreview}, {Messages.RowOf(row.Number, plan.TitleOf(row))}");
                Pictures.Children.Add(picture);
            }
            PlacePictures();
        }

        // All of the same size, and as large as there is room for three.
        private void PlacePictures()
        {
            var (width, height) = (PreviewRoom.ActualWidth, PreviewRoom.ActualHeight);
            if (width < 20 || height < 20) return;

            var count = Table.SelectedItem is null ? FirstLabels : 1;
            var room = (height - (count - 1) * Pictures.Spacing) / count;
            var scale = Math.Min((width - 4) / _sheet.LabelWidth, (room - 4) / _sheet.LabelHeight);
            foreach (var picture in Pictures.Children.OfType<LabelPicture>())
                (picture.Width, picture.Height) = (Math.Max(10, _sheet.LabelWidth * scale + 4), Math.Max(10, _sheet.LabelHeight * scale + 4));
        }

        private void OnFirstLabels(object sender, RoutedEventArgs e)
        {
            Table.SelectedItem = null;
            // The button is gone now.
            LookButton.Focus(FocusState.Programmatic);
        }

        private void OnLook(object sender, RoutedEventArgs e)
        {
            if (_list is not { Rows.Count: > 0 } list) return;
            LookAsked?.Invoke(this, Table.SelectedItem as ListRow ?? list.Rows.FirstOrDefault(row => row.IsTicked) ?? list.Rows[0]);
        }

        // ---- Opening ----

        private async void OnOpen(object sender, RoutedEventArgs e)
        {
            await _opening.PickAsync();
            // The large button is gone if there is a list now.
            if (Visibility == Visibility.Visible && ReferenceEquals(sender, OpenButton) && _list is not null) FocusFirst();
        }

        private async void OnOpenAgain(object sender, RoutedEventArgs e)
        {
            if (_list?.Path is { } path) await _opening.OpenAsync(path, isAgain: true);
        }

        private void OnSource(object? sender, bool usesList)
        {
            if (!usesList) TypeAsked?.Invoke(this, EventArgs.Empty);
        }

        private void OnDragOver(object sender, DragEventArgs e) => DroppedFiles.Accept(e, Messages.DropList);

        private async void OnDrop(object sender, DragEventArgs e)
        {
            e.Handled = true;
            await DropAsync(e.DataView, e.GetDeferral().Complete);
        }

        /// <summary>The same without the drag events of Windows, so that tests never need a real drag.</summary>
        internal Task DropAsync(DataPackageView data, Action letGo) => _opening.DropAsync(data, letGo);

        // ---- The room on the screen ----

        private void OnSizeChanged(object sender, SizeChangedEventArgs e)
        {
            var isSmall = e.NewSize.Width < SmallestWithLargePreview * Math.Sqrt(TextScale.Factor);
            PreviewPart.Width = (isSmall ? SmallPreviewWidth : PreviewWidth) * Math.Sqrt(TextScale.Factor);
            var isNarrow = e.NewSize.Width < SmallestWithButtonsBeside * Math.Sqrt(TextScale.Factor);
            Grid.SetRow(FileButtons, isNarrow ? 1 : 0);
            Grid.SetColumn(FileButtons, isNarrow ? 0 : 2);
            Grid.SetColumnSpan(FileButtons, isNarrow ? 3 : 1);
            PlaceParts();
        }

        private void OnPartSizeChanged(object sender, SizeChangedEventArgs e) => PlaceParts();

        // The table has all the room that is left, but always enough for a few rows.
        private void PlaceParts()
        {
            var others = new[] { TopPart, FilePart, (FrameworkElement)BelowPart }.Where(part => part.Visibility == Visibility.Visible)
                .Sum(part => part.ActualHeight + part.Margin.Top + part.Margin.Bottom);
            var room = ActualHeight - Scroller.Padding.Top - Scroller.Padding.Bottom;
            if (room > 0) Parts.Height = Math.Max(room, others + SmallestTable * TextScale.Factor);
        }

        private void OnTableSizeChanged(object sender, SizeChangedEventArgs e) => PlaceColumns();

        // A canvas has no height of its own, and shows what is outside of it.
        private void OnHeadSizeChanged(object sender, SizeChangedEventArgs e) => HeadPart.Height = e.NewSize.Height;

        private void OnHeadPartSizeChanged(object sender, SizeChangedEventArgs e) =>
            HeadPart.Clip = new() { Rect = new(0, 0, e.NewSize.Width, e.NewSize.Height) };

        private void OnPreviewSizeChanged(object sender, SizeChangedEventArgs e) => DispatcherQueue.RunLater(PlacePictures);
    }
}
