using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace LabelMakerPro
{
    /// <summary>The side menu, the four steps and the buttons to go through them.</summary>
    public sealed partial class MainPage : Page
    {
        private const int DesignStep = 1;
        private const int SheetStep = 2;
        private const int EditStep = 3;
        private const int PrintStep = 4;

        private readonly StepButton[] _buttons;
        private readonly DesignView _designView = new();
        private readonly SheetView _sheetView = new() { Visibility = Visibility.Collapsed };

        private readonly EditView _editView = new() { Visibility = Visibility.Collapsed };
        private readonly PrintView _printView = new() { Visibility = Visibility.Collapsed };
        private readonly LabelWords _words = new();
        private readonly LabelLooks _looks = new();
        private bool _isAsking;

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
            StepPart.Children.Add(_printView);
            _designView.Changed += (_, _) => ShowSelected();
            _sheetView.Changed += (_, _) => ShowNext();
            _editView.Changed += (_, _) => ShowNext();
            _printView.Changed += (_, _) => ShowPrintButtons();
            ShowSelected();
            ShowStep();
            // Pictures of labels that were not saved.
            _ = Task.Run(LabelImage.RemoveOld);
        }

        private void GoTo(int step)
        {
            if (step == _step) return;

            _step = step;
            if (step == SheetStep) _sheetView.ShowRoundFirst(_designView.Design.Kind == DesignKind.RoundJar);
            if (step == EditStep) _editView.Start(_designView.Design, _words, _looks, _sheetView.Sheet);
            if (step == PrintStep) _printView.Start(_designView.Design, _words, _looks[_designView.Design.Kind], _sheetView.Sheet);
            ShowStep();
            ScreenReader.Say(this, Messages.StepHere(step));

            if (step == EditStep)
            {
                _editView.FocusFirst();
                return;
            }
            // A button that is gone or off can't keep the keyboard.
            var button = step == 1 ? NextButton : step == PrintStep && PrintButton.IsEnabled ? PrintButton
                : step == PrintStep || !NextButton.IsEnabled ? BackButton : null;
            button?.Focus(FocusState.Programmatic);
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
            ShowIn(_printView, PrintStep);
            ShowIn(PrintButtons, PrintStep);
            ShowIn(SelectedPart, DesignStep);
            BackButton.Visibility = _step > 1 ? Visibility.Visible : Visibility.Collapsed;
            ShowNext();
        }

        private void ShowIn(UIElement part, int step) => part.Visibility = _step == step ? Visibility.Visible : Visibility.Collapsed;

        private void ShowSelected() => SelectedText.Text = _designView.Design.Name;

        private void ShowNext()
        {
            var words = Messages.Next[_step - 1];
            NextText.Text = words ?? "";
            AutomationProperties.SetName(NextButton, words ?? "");
            NextButton.Visibility = words is null ? Visibility.Collapsed : Visibility.Visible;
            NextButton.IsEnabled = _step switch
            {
                SheetStep => _sheetView.CanGoOn,
                EditStep => _editView.CanGoOn,
                _ => true,
            };
        }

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

        // From the settings back to where the user was. In the steps it starts again.
        private async void OnNewLabel(object sender, RoutedEventArgs e)
        {
            if (SettingsPart.Visibility == Visibility.Collapsed)
            {
                await StartNewAsync();
                return;
            }
            SettingsPart.Visibility = Visibility.Collapsed;
            LabelPart.Visibility = Visibility.Visible;
        }

        private async Task StartNewAsync()
        {
            if (_isAsking) return;

            if (_words.IsAnythingTyped || _looks.IsAnythingChanged)
            {
                _isAsking = true;
                var isSure = await Dialogs.AskAsync(Messages.StartNewTitle, Messages.StartNewText, Messages.StartNew);
                _isAsking = false;
                if (!isSure) return;
            }
            _words.Clear();
            _looks.Clear();
            _printView.Reset();
            _designView.Reset();
            GoTo(DesignStep);
        }

        private void OnSettings(object sender, RoutedEventArgs e)
        {
            SettingsPart.Content ??= new SettingsView();
            SettingsPart.Visibility = Visibility.Visible;
            LabelPart.Visibility = Visibility.Collapsed;
        }
    }
}
