using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using VirtualKey = Windows.System.VirtualKey;

namespace LabelMakerPro
{
    /// <summary>The side menu, the four steps, the buttons to go through them, and saving and opening the label in them.</summary>
    public sealed partial class MainPage : Page
    {
        private const int DesignStep = 1;
        private const int SheetStep = 2;
        private const int EditStep = 3;
        private const int PrintStep = 4;

        private static readonly TimeSpan SavedTime = TimeSpan.FromSeconds(2.5);

        private readonly StepButton[] _buttons;
        private readonly DesignView _designView = new();
        private readonly SheetView _sheetView = new() { Visibility = Visibility.Collapsed };

        private readonly EditView _editView = new() { Visibility = Visibility.Collapsed };
        private readonly RowsView _rowsView = new() { Visibility = Visibility.Collapsed };
        private readonly PrintView _printView = new() { Visibility = Visibility.Collapsed };
        private readonly LabelWords _words = new();
        private readonly LabelLooks _looks = new();
        private readonly LabelSource _source = new();
        private readonly DispatcherQueueTimer _savedTimer;
        private MyLabelsView? _myLabels;

        // The file of the label in the steps, its name and what it has in it. Null if the label was never saved.
        private (string Id, string Name, string Content)? _saved;

        // In the Edit step: the look of all labels of the list is being changed.
        private bool _isLook;

        // A question is open, or a label is being opened.
        private bool _isAsking;
        private bool _isSaving;

        // The user has answered, and the window may close.
        private bool _mayClose;

        // What was on the screen before New label in the menu was chosen. Null after that.
        private UIElement? _before;

        // 1 to 4. The steps before it are finished.
        private int _step = 1;

        public MainPage()
        {
            InitializeComponent();
            _buttons = [Step1, Step2, Step3, Step4];
            for (var index = 0; index < _buttons.Length; index++) _buttons[index].Content = Messages.Steps[index];
            StepPart.Children.Add(_designView);
            StepPart.Children.Add(_sheetView);
            StepPart.Children.Add(_editView);
            StepPart.Children.Add(_rowsView);
            StepPart.Children.Add(_printView);
            _designView.Changed += (_, _) => ShowSelected();
            _sheetView.Changed += (_, _) => ShowNext();
            _designView.ListOpened += (_, list) => UseList(list, false);
            _editView.Changed += (_, _) =>
            {
                // Another look can make a text too long, or a barcode impossible.
                if (_isLook) _rowsView.Check();
                else ShowNext();
            };
            _editView.ListAsked += (_, _) => ShowSource(true);
            _rowsView.Changed += (_, _) => ShowNext();
            _rowsView.TypeAsked += (_, _) => ShowSource(false);
            _rowsView.ListOpened += UseList;
            _rowsView.LookAsked += (_, row) => ShowLook(row);
            _printView.Changed += (_, _) => ShowPrintButtons();
            _printView.IsHere = () => _step == PrintStep && LabelPart.Visibility == Visibility.Visible;
            _savedTimer = DispatcherQueue.CreateTimer();
            (_savedTimer.Interval, _savedTimer.IsRepeating) = (SavedTime, false);
            _savedTimer.OnTick(() => ShowSaved(false));
            App.MainWindow!.AppWindow.Closing += OnClosing;
            ShowSelected();
            ShowStep();
            NewLabelItem.IsChecked = true;
            // Pictures of labels that were not saved.
            _ = Task.Run(LabelImage.RemoveOld);
        }

        private void GoTo(int step)
        {
            if (step == _step) return;

            _step = step;
            _isLook = false;
            if (step != EditStep) _rowsView.Stop();
            if (step == PrintStep) _designView.StopOpening();
            if (step == SheetStep) _sheetView.ShowRoundFirst(_designView.Design.Kind == DesignKind.RoundJar);
            if (step == EditStep) StartEdit();
            if (step == PrintStep) _printView.Start(_designView.Design, _words, _looks[_designView.Design.Kind], _sheetView.Sheet, _source.ListInUse);
            ShowStep();
            ScreenReader.Say(this, Messages.StepHere(step));

            if (step == EditStep)
            {
                if (_source.UsesList) _rowsView.FocusFirst();
                else _editView.FocusFirst();
                return;
            }
            // A button that is gone or off can't keep the keyboard.
            var button = step == 1 ? NextButton : step == PrintStep && PrintButton.IsEnabled ? PrintButton
                : step == PrintStep || !NextButton.IsEnabled ? BackButton : null;
            button?.Focus(FocusState.Programmatic);
        }

        // ---- The Edit step: typed words or a list ----

        private void StartEdit()
        {
            if (_source.UsesList) _rowsView.Start(_designView.Design, _words, _looks, _sheetView.Sheet, _source);
            else _editView.Start(_designView.Design, _words, _looks, _sheetView.Sheet);
        }

        /// <summary>The user has chosen "Type it" or "Use a list", or goes back from the look to the list.</summary>
        private void ShowSource(bool usesList)
        {
            var wasLook = _isLook;
            (_source.UsesList, _isLook) = (usesList, false);
            if (!usesList) _rowsView.Stop();
            StartEdit();
            ShowStep();
            // The keyboard stays where the user is: on the switch, which the other page has too.
            if (wasLook) _rowsView.FocusLook();
            else if (usesList) _rowsView.FocusSource();
            else _editView.FocusSource();
        }

        private void ShowLook(ListRow row)
        {
            if (_source.ListInUse is not { } list) return;

            _isLook = true;
            _editView.StartLook(_designView.Design, _words, _looks, _sheetView.Sheet, list, row);
            ShowStep();
            _editView.FocusFirst();
        }

        /// <summary>The user has opened a list, or the same one again.</summary>
        private void UseList(LabelList list, bool isAgain)
        {
            IReadOnlyList<ListSlot> gone = [];
            if (_source.List is { } before)
            {
                before.StopChecking();
                // A saved label doesn't know where its file is.
                isAgain |= before.Path is null && before.FileName.Equals(list.FileName, StringComparison.OrdinalIgnoreCase);
                gone = list.TakeOver(before, isAgain);
            }
            if (!isAgain) _printView.ResetCopies();
            (_source.List, _source.UsesList) = (list, true);
            _designView.ShowList(list);
            if (_step == EditStep)
            {
                _isLook = false;
                StartEdit();
                ShowStep();
                if (isAgain) _rowsView.ShowOpenedAgain(gone);
            }
            else ShowNext();
        }

        private void ShowStep()
        {
            for (var index = 0; index < _buttons.Length; index++)
            {
                var number = index + 1;
                _buttons[index].Show(number, number < _step ? StepPlace.Done : number == _step ? StepPlace.Here : StepPlace.Later);
            }
            ShowIn(_designView, DesignStep);
            ShowIn(_sheetView, SheetStep);
            ShowIn(_editView, EditStep);
            ShowIn(_rowsView, EditStep);
            if (_source.UsesList && !_isLook) _editView.Visibility = Visibility.Collapsed;
            else _rowsView.Visibility = Visibility.Collapsed;
            ShowIn(_printView, PrintStep);
            ShowIn(PrintButtons, PrintStep);
            ShowIn(CountText, PrintStep);
            ShowIn(SelectedPart, DesignStep);
            SaveLabelButton.Visibility = _step >= EditStep ? Visibility.Visible : Visibility.Collapsed;
            BackButton.Visibility = _step > 1 ? Visibility.Visible : Visibility.Collapsed;
            ShowNext();
        }

        private void ShowIn(UIElement part, int step) => part.Visibility = _step == step ? Visibility.Visible : Visibility.Collapsed;

        private void ShowSelected() => SelectedText.Text = _designView.Design.Name;

        private void ShowNext()
        {
            var isList = _step == EditStep && _source.UsesList;
            var words = isList && _rowsView.Count > 0 ? Messages.PrintLabels(_rowsView.Count) : Messages.Next[_step - 1];
            NextText.Text = words ?? "";
            AutomationProperties.SetName(NextButton, words ?? "");
            NextButton.Visibility = words is null ? Visibility.Collapsed : Visibility.Visible;
            NextButton.IsEnabled = _step switch
            {
                SheetStep => _sheetView.CanGoOn,
                EditStep => isList ? _rowsView.CanGoOn : _editView.CanGoOn,
                _ => true,
            };
            SaveLabelButton.IsEnabled = _saved is not null || HasWork;
        }

        /// <summary>Something is typed or changed.</summary>
        private bool HasWork => _words.IsAnythingTyped || _looks.IsAnythingChanged || _source.List is not null;

        private void ShowPrintButtons()
        {
            CountText.Text = _printView.CountText;
            PrintButton.IsEnabled = SaveButton.IsEnabled = _printView.CanPrint;
        }

        private async void OnPrint(object sender, RoutedEventArgs e)
        {
            await _printView.PrintAsync();
            FocusAgain(PrintButton);
        }

        private async void OnSave(object sender, RoutedEventArgs e)
        {
            await _printView.SaveAsync();
            FocusAgain(SaveButton);
        }

        // It was off for a moment, and lost the keyboard.
        private void FocusAgain(Button button)
        {
            if (_step == PrintStep && button.IsEnabled) button.Focus(FocusState.Programmatic);
        }

        private void OnStep(object sender, RoutedEventArgs e)
        {
            var step = Array.IndexOf(_buttons, sender) + 1;
            if (step < _step) GoTo(step);
        }

        private void OnBack(object sender, RoutedEventArgs e) => GoTo(_step - 1);

        private async void OnNext(object sender, RoutedEventArgs e)
        {
            var step = _step;
            if (step == SheetStep) await _sheetView.FinishAsync();
            // Not twice for two quick clicks.
            if (step == _step) GoTo(step + 1);
        }

        // ---- The side menu ----

        // Comes before the click, and also for the arrow keys and when a label is opened.
        private void OnLabelPart(object sender, RoutedEventArgs e)
        {
            _before = new UIElement[] { MyLabelsPart, SettingsPart }.FirstOrDefault(part => part.Visibility == Visibility.Visible);
            DispatcherQueue.RunLater(() => _before = null);
            Show(LabelPart);
        }

        // From the settings, and from My labels to a label with unsaved work, only back to where the user was. Otherwise it
        // starts a new label.
        // By itself, a RadioButton only takes the space bar.
        private void OnMenuKeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key != VirtualKey.Enter || e.OriginalSource is not RadioButton item) return;

            e.Handled = true;
            item.IsChecked = true;
            if (item == NewLabelItem) OnNewLabel(item, new());
        }

        private async void OnNewLabel(object sender, RoutedEventArgs e)
        {
            var isBack = _before == SettingsPart || _before == MyLabelsPart && IsUnsaved;
            _before = null;
            if (!isBack) await StartNewAsync();
        }

        private void OnMyLabels(object sender, RoutedEventArgs e)
        {
            if (_myLabels is null)
            {
                _myLabels = new();
                _myLabels.OpenAsked += async (saved, toPrint) => await OpenAsync(saved, toPrint);
                _myLabels.NewAsked += (_, _) =>
                {
                    NewLabelItem.IsChecked = true;
                    OnNewLabel(NewLabelItem, new());
                    NewLabelItem.Focus(FocusState.Programmatic);
                };
                _myLabels.Renamed += renamed =>
                {
                    if (_saved is { } now && now.Id == renamed.Id) _saved = now with { Name = renamed.File.Name };
                };
                // What is still in the steps is a label that was never saved.
                _myLabels.Deleted += id =>
                {
                    if (_saved?.Id == id) _saved = null;
                    ShowNext();
                };
                MyLabelsPart.Content = _myLabels;
            }
            Show(MyLabelsPart);
            _ = _myLabels.RefreshAsync();
        }

        private void OnSettings(object sender, RoutedEventArgs e)
        {
            SettingsPart.Content ??= new SettingsView();
            Show(SettingsPart);
        }

        private void Show(UIElement shown)
        {
            foreach (var part in new UIElement[] { LabelPart, MyLabelsPart, SettingsPart })
                part.Visibility = part == shown ? Visibility.Visible : Visibility.Collapsed;
        }

        private async void OnRate(object sender, RoutedEventArgs e) => await Feedback.RateAsync();

        // ---- A new label, and a saved one ----

        private async Task StartNewAsync()
        {
            if (!await MayLeaveAsync()) return;

            _saved = null;
            _words.Clear();
            _looks.Clear();
            ClearList();
            _printView.Reset();
            _designView.Reset();
            _sheetView.Reset();
            ShowSaved(false);
            GoTo(DesignStep);
            ShowNext();
        }

        private void ClearList()
        {
            _source.List?.StopChecking();
            _source.Clear();
            _isLook = false;
            _designView.StopOpening();
            _designView.ShowList(null);
            _rowsView.Stop();
        }

        private async Task OpenAsync(SavedLabel saved, bool toPrint)
        {
            // The one that is in the steps already: the user goes on with it, also if it has unsaved work.
            if (_saved?.Id != saved.Id)
            {
                if (!await MayLeaveAsync()) return;

                var file = saved.File;
                var isPictureMissing = false;
                var looks = new Dictionary<DesignKind, LabelLook>();
                _isAsking = true;
                try
                {
                    foreach (var (kind, look) in file.Looks)
                    {
                        var picture = look.Picture is null ? null : await LabelImage.OpenAsync(look.Picture);
                        looks[kind] = file.GetLook(kind, picture);
                        if (kind == file.Design && look.Picture is not null && picture is null) isPictureMissing = true;
                    }
                }
                finally
                {
                    _isAsking = false;
                }

                file.FillIn(_words);
                _looks.Clear();
                foreach (var (kind, look) in looks) _looks[kind] = look;
                _designView.Choose(file.Design);
                _sheetView.Use(file.Sheet);
                ClearList();
                if (file.List is { } list)
                {
                    (_source.List, _source.UsesList) = (list.Open(file.Design), list.IsUsed);
                    _designView.ShowList(_source.List);
                }
                _printView.Reset(file.Sheet, file.Count, file.List?.Copies ?? 1);
                // Not the content of the file: a missing picture or font is not something that the user has changed.
                _saved = (saved.Id, file.Name, MakeFile("").Content());
                ShowSaved(false);
                // The steps have the last label. This one starts them again.
                _step = DesignStep;
                if (isPictureMissing) _ = Dialogs.TellAsync(Messages.PictureMissing, Messages.PictureMissingText);
            }

            NewLabelItem.IsChecked = true;
            if (toPrint && _step == PrintStep) return;
            GoTo(EditStep);
            // Not if there is nothing to print, or if the barcode is wrong: then the user sees that here.
            if (!toPrint) return;
            if (_source.ListInUse is { } rows)
            {
                // All rows are checked first. The user may do something else meanwhile.
                for (Task? checking = null; checking != rows.Checking;) await (checking = rows.Checking);
                if (_step == EditStep && !_isLook && _source.ListInUse == rows && LabelPart.Visibility == Visibility.Visible && _rowsView.CanGoOn) GoTo(PrintStep);
            }
            else if (_editView.CanGoOn) GoTo(PrintStep);
        }

        // ---- Saving ----

        private LabelFile MakeFile(string name) =>
            LabelFile.Make(name, _designView.Design, _words, _looks, _sheetView.Sheet, _printView.WantedOn(_sheetView.Sheet), _source, _printView.Copies);

        /// <summary>The user would lose something.</summary>
        private bool IsUnsaved => _saved is { } saved ? MakeFile("").Content() != saved.Content : HasWork;

        private async void OnSaveLabel(object sender, RoutedEventArgs e) => await SaveLabelAsync();

        /// <returns>False if the user has cancelled, or if it could not be saved.</returns>
        private async Task<bool> SaveLabelAsync()
        {
            if (_isSaving) return false;

            _isSaving = true;
            try
            {
                var name = _saved?.Name;
                if (name is null)
                {
                    var words = _source.ListInUse is { } list ? FileNames.For(list) : FileNames.FirstWords(_designView.Design, _words) ?? _designView.Design.Name;
                    name = await Dialogs.AskNameAsync(Messages.SaveLabelTitle, words, Messages.Save);
                    if (name is null) return false;
                }

                var isSaved = false;
                var id = _saved?.Id ?? LabelStore.NewId();
                var file = MakeFile(name);
                try
                {
                    foreach (var picture in _looks.Pictures) picture.Keep();
                    isSaved = await LabelStore.SaveAsync(id, file);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    CrashLog.Write(ex, "Keep picture", withMessage: false);
                }
                if (!isSaved)
                {
                    await Dialogs.TellAsync(Messages.LabelNotSaved, Messages.LabelNotSavedWhy);
                    return false;
                }

                _saved = (id, name, file.Content());
                ShowSaved(true);
                ScreenReader.Say(this, Messages.LabelSaved);
                return true;
            }
            finally
            {
                _isSaving = false;
            }
        }

        // On the button itself: in a small window there is no room beside it.
        private void ShowSaved(bool isSaved)
        {
            (SaveLabelWords.Opacity, LabelSavedWords.Opacity) = isSaved ? (0, 1) : (1, 0);
            if (isSaved) _savedTimer.Start();
            else _savedTimer.Stop();
        }

        /// <summary>Asks if there is unsaved work.</summary>
        /// <returns>Whether the label in the steps may go now.</returns>
        private async Task<bool> MayLeaveAsync()
        {
            if (_isAsking || _isSaving) return false;
            if (!IsUnsaved) return true;

            _isAsking = true;
            try
            {
                return await Dialogs.ChooseAsync(Messages.SaveFirstTitle, Messages.SaveFirstText(_saved?.Name), Messages.Save, Messages.DontSave) switch
                {
                    1 => await SaveLabelAsync(),
                    2 => true,
                    _ => false,
                };
            }
            finally
            {
                _isAsking = false;
            }
        }

        private async void OnClosing(AppWindow sender, AppWindowClosingEventArgs args)
        {
            if (_mayClose) return;
            // The question is there already, or a file is just being written.
            if (_isAsking || _isSaving && !Dialogs.IsOpen)
            {
                args.Cancel = true;
                return;
            }
            if (!IsUnsaved) return;

            args.Cancel = true;
            // From the taskbar, a window can be closed while it is not on the screen.
            if (sender.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } presenter) presenter.Restore();
            if (Dialogs.IsOpen)
            {
                Dialogs.CancelOpen();
                // What waited for that dialog ends first.
                for (var tries = 0; tries == 0 || _isSaving && tries < 40; tries++) await Task.Delay(50);
            }
            if (!await MayLeaveAsync()) return;
            _mayClose = true;
            App.MainWindow!.Close();
        }
    }
}
