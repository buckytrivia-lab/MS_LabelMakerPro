using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;

namespace LabelMakerPro
{
    /// <summary>The Print step: which labels of the sheet are used, how many to print, and then the printer or a PDF.</summary>
    public sealed partial class PrintView : UserControl
    {
        // The words beside the sheet.
        private const double WordsWidth = 204;
        private const double Room = 20;

        // With less room, the words go below the sheet.
        private const double SmallestWithWordsBeside = 460;

        // Sending fewer pages is over before anybody can read how far it is.
        private const int ManyPages = 20;

        private LabelSheet _sheet = SheetLists.A4[0];
        // One, or one for each row of a list.
        private IReadOnlyList<IReadOnlyList<PageItem>> _labels = [];
        private bool _isList;
        private string _fileName = "";
        private int _first = 1;
        private int _page = 1;

        // Of the label, or of each row of the list. Null while the text in the box is wrong.
        private int? _count;
        private SheetMove? _move;
        private bool _isFilling;

        // The correction for a printer that changes the size of the page.
        private PrintSize _size = PrintSize.Off;

        // What the user wants to print, also while the text in the box is wrong. Null for one full sheet.
        private int? _wanted;

        // Changes with everything that the user does here.
        private int _turn;

        // The print window or the save window is open, or something is being made.
        private bool _isBusy;

        public PrintView()
        {
            InitializeComponent();
            CountBox.MaxLength = 12;
            CountBox.Changed += (_, _) => Check();
            foreach (var (box, name) in new[] { (RightBox, Messages.MoveRight), (DownBox, Messages.MoveDown) })
            {
                box.Header = name;
                box.SpokenName = Messages.MoveName(name);
                box.FirstText = Numbers.WriteMove(0);
                box.MaxLength = 12;
                box.Changed += (_, _) => Check();
                // "2" becomes "2.0 mm".
                box.LostFocus += (_, _) =>
                {
                    if (ReadMove(box) is { } size) box.Text = Numbers.WriteMove(size);
                };
            }
        }

        /// <summary>Another number of labels, or the user can or can't print now.</summary>
        public event EventHandler? Changed;

        /// <summary>This step is on the screen. The main page sets it.</summary>
        public Func<bool> IsHere { get; set; } = () => false;

        /// <summary>False while a box is wrong and while something is being printed or saved.</summary>
        public bool CanPrint => Job is not null && !_isBusy;

        /// <summary>"18 labels on 1 sheet". Empty while the number is wrong.</summary>
        public string CountText => _count is { } count && MakeJob(count, default) is var job ? Messages.LabelsOnSheets(job.Count, job.PageCount) : "";

        // What would be printed now.
        private LabelJob? Job => _count is { } count && _move is { } move ? MakeJob(count, move) : null;

        private LabelJob MakeJob(int count, SheetMove move) => new(_sheet, _labels, _first, count, move, OutlinesSwitch.IsOn);

        // One full sheet, from the first empty label. With a list, one label for each row.
        private int UsualCount => _isList ? 1 : Math.Min(_sheet.Count - _first + 1, LabelJob.MostLabels);

        /// <summary>How many labels a saved label should have. Null for one full sheet, also if some labels of it are used.</summary>
        /// <param name="sheet">For another sheet than the last one, the number starts again.</param>
        public int? WantedOn(LabelSheet sheet) => sheet == _sheet ? _wanted : null;

        /// <summary>How many of each row of a list.</summary>
        public int Copies { get; private set; } = 1;

        /// <summary>For another list, the copies start again. The first empty label stays: the sheet in the printer is the same.</summary>
        public void ResetCopies() => (Copies, _page) = (1, 1);

        /// <summary>Call it when the user comes to this step. On the same sheet, everything is still as it was.</summary>
        /// <param name="list">Its ticked rows are printed, and not the words. All of its rows must be checked. Null if there is none.</param>
        public void Start(LabelDesign design, LabelWords words, LabelLook look, LabelSheet sheet, LabelList? list)
        {
            var isSame = sheet == _sheet && _labels.Count > 0;
            var isSameBox = isSame && _isList == list is not null && (!_isList || Copies == _count);
            _wanted = WantedOn(sheet);
            (_sheet, _isList) = (sheet, list is not null);
            _fileName = list is null ? FileNames.For(design, words) : FileNames.For(list);
            _labels = list is null ? new[] { LabelLayout.Make(design, words, look, sheet, LabelView.Print).Items }
                : list.Rows.Where(row => row.IsTicked).Select(row => row.Label!.Items).ToList();
            CountBox.Header = CountBox.SpokenName = _isList ? Messages.CopiesOfEach : Messages.HowMany;
            PaperText.Text = Messages.PrinterPaper(sheet.Paper);
            ChoicesPart.ChangeView(null, 0, null, true);
            // It may be about another label.
            if (!_isBusy) Note.Hide();

            _isFilling = true;
            if (!isSame) (_first, _page) = (1, 1);
            if (!isSameBox)
            {
                CountBox.FirstText = $"{UsualCount}";
                CountBox.Text = $"{(_isList ? Copies : _wanted ?? UsualCount)}";
            }
            var move = SheetMove.Of(sheet);
            RightBox.Text = Numbers.WriteMove(move.Right);
            DownBox.Text = Numbers.WriteMove(move.Down);
            _isFilling = false;
            ShowSize();
            Check();
            PlacePreview();
        }

        /// <summary>For a new label, or for a saved one with its sheet and the number of its labels.</summary>
        public void Reset(LabelSheet? sheet = null, int? count = null, int copies = 1)
        {
            // From here to Start, nothing in the boxes counts: they still have the numbers of the label before.
            _labels = [];
            if (sheet is not null) _sheet = sheet;
            (_wanted, Copies) = (count, copies);
            OutlinesSwitch.IsOn = false;
            if (!_isBusy) Note.Hide();
        }

        // ---- The boxes ----

        private static double? ReadMove(ResetBox box) =>
            Numbers.ReadMove(box.Text) is { } size && Math.Abs(size) <= SheetMove.Most ? Math.Round(size, 2) : null;

        private void Check()
        {
            if (_isFilling || _labels.Count == 0) return;

            _turn++;
            var (read, most) = (Numbers.ReadCount(CountBox.Text), LabelJob.MostLabels / _labels.Count);
            _count = read is { } count && count >= 1 && count <= most ? count : null;
            if (_isList) Copies = _count ?? Copies;
            // A full sheet stays one when the first empty label changes, and a number stays that number.
            else if (_count is { } typed && typed != (_wanted ?? UsualCount)) _wanted = typed == UsualCount ? null : typed;
            CountBox.Error = _count is not null ? null
                : _isList && read is > 1 and <= LabelJob.MostLabels ? Messages.TooManyCopies(_labels.Count, read.Value, LabelJob.MostLabels)
                : Messages.TypeCount(most);

            var (right, down) = (ReadMove(RightBox), ReadMove(DownBox));
            _move = right is { } x && down is { } y ? new(x, y) : null;
            var isSaved = _move is not { } move || SheetMove.Save(_sheet, move);
            ShowMoveError(_move is null ? Messages.TypeMove(SheetMove.Most)
                : Job is { IsOverEdge: true } ? Messages.OverTheEdge
                : Job is { } job && job.IsTooLargeWith(_size) ? Messages.TooLargeWithSize
                : isSaved ? "" : Messages.MoveNotSaved);
            ShowPage();
        }

        // One text for both boxes: each of them is too narrow for it.
        private void ShowMoveError(string text)
        {
            if (text.Length > 0 && text != MoveError.Text) ScreenReader.Say(this, text);
            MoveError.Text = text;
            MoveError.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void OnOutlines(object sender, RoutedEventArgs e) => Check();

        // ---- The size correction ----

        private void ShowSize()
        {
            _size = PrintSize.Saved;
            SizePart.Visibility = _size.IsOn ? Visibility.Visible : Visibility.Collapsed;
            SizeText.Text = _size.IsOn ? Messages.SizeIsCorrected(_size) : "";
            SizeToChoose.Text = Messages.SizeToChoose(_size);
        }

        private async void OnLineIsWrong(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;

            _turn++;
            if (await LineDialog.AskAsync(_size) is not { } line) return;
            if (PrintSize.IsRight(line)) Note.ShowGood(Messages.SizeRight, Messages.SizeRightText);
            else if (_size.After(line) is { } size)
                ChangeSize(size, size.IsOn ? Messages.SizeCorrected : Messages.SizeRight, size.IsOn ? Messages.SizeCorrectedText : Messages.SizeNoLongerNeeded);
        }

        private void OnSizeOff(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;

            var before = _size;
            ChangeSize(PrintSize.Off, Messages.SizeOff, Messages.SizeOffText, Messages.TurnOnAgain, () =>
            {
                if (!_isBusy) ChangeSize(before, Messages.SizeCorrected, Messages.SizeIsCorrected(before));
            });
            // The button is gone now.
            LineButton.Focus(FocusState.Programmatic);
        }

        private void ChangeSize(PrintSize size, string title, string text, string? button = null, Action? action = null)
        {
            var isSaved = PrintSize.Save(size);
            ShowSize();
            Check();
            if (isSaved) Note.ShowGood(title, text, button, action);
            else Note.ShowWrong(title, Messages.MoveNotSaved);
        }

        // ---- The sheet ----

        private void ShowPage()
        {
            // While a box is wrong, the sheet stays as it was.
            if (Job is { } job)
            {
                _page = Math.Clamp(_page, 1, job.PageCount);
                Preview.Show(job, _page);
                PageText.Text = Messages.PageOf(_page, job.PageCount);
                var hadFocus = PageButtons.Children.OfType<Button>().Any(button => button.FocusState != FocusState.Unfocused);
                PageButtons.Visibility = job.PageCount > 1 ? Visibility.Visible : Visibility.Collapsed;
                PreviousButton.IsEnabled = _page > 1;
                NextPageButton.IsEnabled = _page < job.PageCount;
                // At the first or last page a button is off, and can't keep the keyboard.
                if (hadFocus && job.PageCount > 1) (NextPageButton.IsEnabled ? NextPageButton : PreviousButton).Focus(FocusState.Programmatic);
                SideText.Visibility = job.HasColourAtSide ? Visibility.Visible : Visibility.Collapsed;
                UsedText.Visibility = _page == 1 ? Visibility.Visible : Visibility.Collapsed;
                FromFirstButton.Visibility = _page == 1 && _first > 1 ? Visibility.Visible : Visibility.Collapsed;
            }
            Changed?.Invoke(this, EventArgs.Empty);
        }

        private void OnFirstChosen(object? sender, int number) => StartAt(number);

        private void OnFromFirst(object sender, RoutedEventArgs e)
        {
            StartAt(1);
            // The button is gone now.
            Preview.Focus(FocusState.Programmatic);
        }

        private void StartAt(int number)
        {
            // A full sheet stays a full sheet. Another number is what the user wants.
            var isUsual = _count is not null && _count == UsualCount;
            _first = number;
            _isFilling = true;
            CountBox.FirstText = $"{UsualCount}";
            if (isUsual) CountBox.Text = CountBox.FirstText;
            _isFilling = false;
            Check();
            ScreenReader.Say(this, Messages.StartsAt(number));
        }

        private void OnPrevious(object sender, RoutedEventArgs e) => GoTo(_page - 1);

        private void OnNextPage(object sender, RoutedEventArgs e) => GoTo(_page + 1);

        private void GoTo(int page)
        {
            _turn++;
            _page = page;
            ShowPage();
            ScreenReader.Say(this, PageText.Text);
        }

        private void OnPreviewSizeChanged(object sender, SizeChangedEventArgs e) => PlacePreview();

        // The sheet as large as possible, and its words right beside it or below it.
        private void PlacePreview()
        {
            var (width, height) = (PreviewPart.ActualWidth - 2 * Room, PreviewPart.ActualHeight - 2 * Room);
            if (width < 10 || height < 10) return;

            var words = WordsWidth * Math.Sqrt(TextScale.Factor);
            var ratio = _sheet.PageWidth / _sheet.PageHeight;
            var isBeside = width >= SmallestWithWordsBeside * Math.Sqrt(TextScale.Factor);
            PreviewPart.ColumnDefinitions.Clear();
            PreviewPart.RowDefinitions.Clear();
            if (isBeside)
            {
                var room = Math.Min(width - words - Room, height * ratio);
                (Preview.Width, Preview.Height) = (room + 4, height);
                Preview.Margin = new(Room, 0, 0, 0);
                PreviewPart.ColumnDefinitions.Add(new());
                PreviewPart.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
                Preview.HorizontalAlignment = HorizontalAlignment.Right;
                // The two are in the middle together.
                PageWords.Width = words;
                PageWords.Margin = new(Room, 0, Room + (width - room - words - Room) / 2, 0);
                PageWords.VerticalAlignment = VerticalAlignment.Center;
            }
            else
            {
                (Preview.Width, Preview.Height) = (double.NaN, double.NaN);
                Preview.Margin = new(Room, Room * 0.6, Room, 0);
                PreviewPart.RowDefinitions.Add(new());
                PreviewPart.RowDefinitions.Add(new() { Height = GridLength.Auto });
                Preview.HorizontalAlignment = HorizontalAlignment.Stretch;
                PageWords.Width = double.NaN;
                PageWords.Margin = new(Room * 0.7, 8, Room * 0.7, 12);
                PageWords.VerticalAlignment = VerticalAlignment.Top;
            }
            Grid.SetColumn(PageWords, isBeside ? 1 : 0);
            Grid.SetRow(PageWords, isBeside ? 0 : 1);
        }

        /// <summary>What goes to the printer or into a PDF. It doesn't change any more, whatever the user does meanwhile.</summary>
        /// <param name="GetPage">A page from 1, with the size correction. The preview on the screen has it without.</param>
        /// <param name="Job">Null for the test page.</param>
        private sealed record Output(LabelSheet Sheet, PrintSize Size, int Count, Func<int, PageDrawing> GetPage, LabelJob? Job);

        private Output? LabelOutput => Job is { } job ? MakeOutput(job.Sheet, job.PageCount, job.GetPage, job) : null;

        private Output? TestOutput
        {
            get
            {
                if (_move is not { } move) return null;
                var page = TestPage.Make(_sheet, move, _size);
                return MakeOutput(_sheet, 1, _ => page, null);
            }
        }

        private Output MakeOutput(LabelSheet sheet, int count, Func<int, PageDrawing> getPage, LabelJob? job)
        {
            var size = _size;
            return new(sheet, size, count, page => size.PutOn(getPage(page)), job);
        }

        // ---- Printing ----

        public Task PrintAsync() => PrintAsync(LabelOutput);

        private async Task PrintAsync(Output? output)
        {
            if (_isBusy || output is not var (sheet, size, count, getPage, job)) return;

            SetBusy(true);
            Note.Hide();
            PrintOutcome outcome;
            try
            {
                if (!await PrintReminder.MayGoOnAsync(size, sheet.Paper)) return;
                outcome = await SheetPrinter.PrintAsync(App.MainWindow!, sheet, count, page => XamlPage.Make(getPage(page)), page =>
                {
                    if (count < ManyPages) return;
                    if (page == 1) Note.ShowBusy(Messages.Sending, null);
                    Note.SetProgress(page, count);
                });
            }
            finally
            {
                SetBusy(false);
            }

            switch (outcome.Result)
            {
                case PrintResult.Sent:
                    if (job is not null) FinishedJobs.Add(job.Count);
                    if (!outcome.IsPaperRight && outcome.Paper is { } paper)
                        Note.ShowWrong(Messages.WrongPaperTitle, Messages.WrongPaperAfter(sheet.Paper, paper));
                    else if (job is not null && outcome.Printable is { } printable && job.IsCutBy(size.OnPaper(printable, sheet)))
                        Note.ShowWrong(Messages.Sent, Messages.EdgeCut);
                    else
                    {
                        Note.ShowGood(Messages.Sent, job is null ? Messages.AboutTestPrint(size) : "");
                        if (job is not null) AskForRating();
                    }
                    break;
                case PrintResult.Failed:
                    Note.ShowWrong(Messages.PrintFailed, Messages.PrintFailedText, Messages.SaveAsPdf, SaveInstead);
                    break;
                case PrintResult.NoPrinter:
                    Note.ShowWrong(Messages.NoPrinter, Messages.NoPrinterText, Messages.SaveAsPdf, SaveInstead);
                    break;
                default:
                    Note.Hide();
                    break;
            }

            async void SaveInstead()
            {
                await SaveAsync(job is null ? TestOutput : LabelOutput);
            }
        }

        // Not after a message about a problem, and not when the user goes on with something else.
        private void AskForRating()
        {
            var turn = _turn;
            RatingPrompt.OnFinished(() => turn == _turn && !_isBusy && Note.IsGood && IsHere());
        }

        private async void OnTestPage(object sender, RoutedEventArgs e)
        {
            if (_isBusy || TestOutput is not { } output) return;

            var choice = await Dialogs.ChooseAsync(Messages.PrintTestPage, Messages.TestPageText(_size), Messages.Print, Messages.SaveAsPdf);
            if (choice == 1) await PrintAsync(output);
            else if (choice == 2) await SaveAsync(output);
            // It was off for a moment, and lost the keyboard. Nothing happens if the user is on another step now.
            TestPageButton.Focus(FocusState.Programmatic);
        }

        // ---- Saving ----

        public Task SaveAsync() => SaveAsync(LabelOutput);

        private async Task SaveAsync(Output? output)
        {
            if (_isBusy || output is not var (sheet, size, count, getPage, job)) return;

            SetBusy(true);
            Note.Hide();
            try
            {
                if (!await PrintReminder.MayGoOnAsync(size, sheet.Paper)) return;
                if (await PickAsync(job is null ? Messages.TestPageFileName(sheet) : _fileName) is not { } path) return;

                using var cancel = new CancellationTokenSource();
                Note.ShowBusy(Messages.Saving, cancel.Cancel);
                var progress = new Progress<int>(page =>
                {
                    // The last ones can come after the end.
                    if (_isBusy) Note.SetProgress(page, count);
                });
                // The pages are made in the background, one after the other.
                await PdfFile.SaveAsync(path, Enumerable.Range(1, count).Select(getPage), ((IProgress<int>)progress).Report, cancel.Token);
                Note.ShowGood(Messages.Saved, Messages.AboutPdf(size), Messages.ShowInFolder, () => _ = ShowFolderAsync(path));
                if (job is not null)
                {
                    FinishedJobs.Add(job.Count);
                    AskForRating();
                }
            }
            catch (OperationCanceledException)
            {
                Note.Hide();
            }
            catch (SaveException ex)
            {
                // The other problems are the user's to solve.
                if (ex.Problem == SaveProblem.Other) CrashLog.Write(ex, "Save PDF", withMessage: false);
                Note.ShowWrong(Messages.PdfNotSaved, Messages.AboutNotSaved(ex.Problem));
            }
            finally
            {
                SetBusy(false);
            }
        }

        /// <returns>Null if the user has cancelled.</returns>
        private async Task<string?> PickAsync(string name)
        {
            try
            {
                var picker = new FileSavePicker(App.MainWindow!.AppWindow.Id)
                {
                    SuggestedStartLocation = PickerLocationId.DocumentsLibrary, SuggestedFileName = name, DefaultFileExtension = ".pdf",
                };
                picker.FileTypeChoices.Add(Messages.PdfFiles, [".pdf"]);
                return (await picker.PickSaveFileAsync())?.Path;
            }
            catch (Exception ex)
            {
                CrashLog.Write(ex, "Save picker", withMessage: false);
                Note.ShowWrong(Messages.PdfNotSaved, Messages.PickerFailed);
                return null;
            }
        }

        private async Task ShowFolderAsync(string path)
        {
            if (!await ShowInFolder.OpenAsync(path)) Note.ShowWrong(Messages.Saved, Messages.FolderNotOpened);
        }

        private void SetBusy(bool isBusy)
        {
            _isBusy = isBusy;
            if (isBusy) _turn++;
            TestPageButton.IsEnabled = LineButton.IsEnabled = SizeOffButton.IsEnabled = !isBusy;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
