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

        private LabelDesign _design = LabelDesign.All[0];
        private LabelWords _words = new();
        private LabelSheet _sheet = SheetLists.A4[0];
        private IReadOnlyList<PageItem> _label = [];
        private int _first = 1;
        private int _page = 1;

        // Null while the text in the box is wrong.
        private int? _count;
        private SheetMove? _move;
        private bool _isFilling;

        // What the user wants to print, also while the text in the box is wrong. Null for one full sheet.
        private int? _wanted;

        // Changes with everything that the user does here.
        private int _turn;

        // The print window or the save window is open, or something is being made.
        private bool _isBusy;

        public PrintView()
        {
            InitializeComponent();
            CountBox.Header = CountBox.SpokenName = Messages.HowMany;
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
        public string CountText => _count is { } count ? Messages.LabelsOnSheets(count, MakeJob(count, default).PageCount) : "";

        // What would be printed now.
        private LabelJob? Job => _count is { } count && _move is { } move ? MakeJob(count, move) : null;

        private LabelJob MakeJob(int count, SheetMove move) => new(_sheet, _label, _first, count, move, OutlinesSwitch.IsOn);

        // One full sheet, from the first empty label.
        private int UsualCount => Math.Min(_sheet.Count - _first + 1, LabelJob.MostLabels);

        /// <summary>How many labels a saved label should have. Null for one full sheet, also if some labels of it are used.</summary>
        /// <param name="sheet">For another sheet than the last one, the number starts again.</param>
        public int? WantedOn(LabelSheet sheet) => sheet == _sheet ? _wanted : null;

        /// <summary>Call it when the user comes to this step. On the same sheet, everything is still as it was.</summary>
        public void Start(LabelDesign design, LabelWords words, LabelLook look, LabelSheet sheet)
        {
            var isSame = sheet == _sheet && _label.Count > 0;
            _wanted = WantedOn(sheet);
            (_design, _words, _sheet) = (design, words, sheet);
            _label = LabelLayout.Make(design, words, look, sheet, LabelView.Print).Items;
            PaperText.Text = Messages.PrinterPaper(sheet.Paper);
            ChoicesPart.ChangeView(null, 0, null, true);
            // It may be about another label.
            if (!_isBusy) Note.Hide();

            _isFilling = true;
            if (!isSame)
            {
                (_first, _page) = (1, 1);
                CountBox.FirstText = $"{UsualCount}";
                CountBox.Text = $"{_wanted ?? UsualCount}";
            }
            var move = SheetMove.Of(sheet);
            RightBox.Text = Numbers.WriteMove(move.Right);
            DownBox.Text = Numbers.WriteMove(move.Down);
            _isFilling = false;
            Check();
            PlacePreview();
        }

        /// <summary>For a new label, or for a saved one with its sheet and the number of its labels.</summary>
        public void Reset(LabelSheet? sheet = null, int? count = null)
        {
            _label = [];
            if (sheet is not null) _sheet = sheet;
            _wanted = count;
            OutlinesSwitch.IsOn = false;
            if (!_isBusy) Note.Hide();
        }

        // ---- The boxes ----

        private static double? ReadMove(ResetBox box) =>
            Numbers.ReadMove(box.Text) is { } size && Math.Abs(size) <= SheetMove.Most ? Math.Round(size, 2) : null;

        private void Check()
        {
            if (_isFilling) return;

            _turn++;
            _count = Numbers.ReadCount(CountBox.Text) is { } count and >= 1 and <= LabelJob.MostLabels ? count : null;
            // A full sheet stays one when the first empty label changes, and a number stays that number.
            if (_count is { } typed && typed != (_wanted ?? UsualCount)) _wanted = typed == UsualCount ? null : typed;
            CountBox.Error = _count is null ? Messages.TypeCount(LabelJob.MostLabels) : null;

            var (right, down) = (ReadMove(RightBox), ReadMove(DownBox));
            _move = right is { } x && down is { } y ? new(x, y) : null;
            var isSaved = _move is not { } move || SheetMove.Save(_sheet, move);
            ShowMoveError(_move is null ? Messages.TypeMove(SheetMove.Most)
                : Job is { IsOverEdge: true } ? Messages.OverTheEdge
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

        // ---- Printing ----

        public Task PrintAsync() => Job is { } job
            ? PrintAsync(job.Sheet, job.PageCount, job.GetPage, job)
            : Task.CompletedTask;

        /// <param name="job">Null for the test page.</param>
        private async Task PrintAsync(LabelSheet sheet, int count, Func<int, PageDrawing> getPage, LabelJob? job)
        {
            if (_isBusy) return;

            SetBusy(true);
            Note.Hide();
            PrintOutcome outcome;
            try
            {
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
                    else if (job is not null && outcome.Printable is { } printable && job.IsCutBy(printable))
                        Note.ShowWrong(Messages.Sent, Messages.EdgeCut);
                    else
                    {
                        Note.ShowGood(Messages.Sent, job is null ? Messages.AboutHolding : "");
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
                if (job is null) await SaveTestPageAsync();
                else await SaveAsync();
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
            if (_isBusy || _move is not { } move) return;

            var choice = await Dialogs.ChooseAsync(Messages.PrintTestPage, Messages.TestPageText, Messages.Print, Messages.SaveAsPdf);
            if (choice == 1)
            {
                var sheet = _sheet;
                await PrintAsync(sheet, 1, _ => TestPage.Make(sheet, move), null);
            }
            else if (choice == 2) await SaveTestPageAsync();
            // It was off for a moment, and lost the keyboard. Nothing happens if the user is on another step now.
            TestPageButton.Focus(FocusState.Programmatic);
        }

        // ---- Saving ----

        public async Task SaveAsync()
        {
            if (Job is { } job)
                await SaveAsync(FileNames.For(_design, _words), job.PageCount, Enumerable.Range(1, job.PageCount).Select(job.GetPage), job.Count);
        }

        private async Task SaveTestPageAsync()
        {
            if (_move is { } move) await SaveAsync(Messages.TestPageFileName(_sheet), 1, new List<PageDrawing> { TestPage.Make(_sheet, move) }, labels: 0);
        }

        /// <param name="pages">They are made in the background, one after the other.</param>
        /// <param name="labels">How many labels are on them. 0 for the test page.</param>
        private async Task SaveAsync(string name, int count, IEnumerable<PageDrawing> pages, int labels)
        {
            if (_isBusy) return;

            SetBusy(true);
            Note.Hide();
            try
            {
                if (await PickAsync(name) is not { } path) return;

                using var cancel = new CancellationTokenSource();
                Note.ShowBusy(Messages.Saving, cancel.Cancel);
                var progress = new Progress<int>(page =>
                {
                    // The last ones can come after the end.
                    if (_isBusy) Note.SetProgress(page, count);
                });
                await PdfFile.SaveAsync(path, pages, ((IProgress<int>)progress).Report, cancel.Token);
                Note.ShowGood(Messages.Saved, Messages.PrintPdfRight, Messages.ShowInFolder, () => _ = ShowFolderAsync(path));
                if (labels > 0)
                {
                    FinishedJobs.Add(labels);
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
            TestPageButton.IsEnabled = !isBusy;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
