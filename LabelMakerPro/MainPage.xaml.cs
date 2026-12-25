using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace LabelMakerPro
{
    /// <summary>The side menu, the four steps and the buttons to go through them.</summary>
    public sealed partial class MainPage : Page
    {
        private const int SheetStep = 2;

        private readonly StepButton[] _buttons;
        private readonly SheetView _sheetView = new() { Visibility = Visibility.Collapsed };

        // 1 to 4. The steps before it are finished.
        private int _step = 1;

        public MainPage()
        {
            InitializeComponent();
            _buttons = [Step1, Step2, Step3, Step4];
            for (var index = 0; index < _buttons.Length; index++) _buttons[index].Content = Messages.Steps[index];
            StepPart.Children.Add(_sheetView);
            _sheetView.Changed += (_, _) => ShowNext();
            ShowStep();
        }

        private void GoTo(int step)
        {
            if (step == _step) return;

            _step = step;
            ShowStep();
            ScreenReader.Say(this, Messages.StepHere(step));

            // A button that is gone or off can't keep the keyboard.
            var button = step == 1 ? NextButton : step == _buttons.Length || !NextButton.IsEnabled ? BackButton : null;
            button?.Focus(FocusState.Programmatic);
        }

        private void ShowStep()
        {
            for (var index = 0; index < _buttons.Length; index++)
            {
                var number = index + 1;
                _buttons[index].Show(number, number < _step ? StepPlace.Done : number == _step ? StepPlace.Here : StepPlace.Later);
            }
            _sheetView.Visibility = _step == SheetStep ? Visibility.Visible : Visibility.Collapsed;
            NotBuiltText.Visibility = _step == SheetStep ? Visibility.Collapsed : Visibility.Visible;
            NotBuiltText.Text = Messages.NotBuiltYet(_step);
            BackButton.Visibility = _step > 1 ? Visibility.Visible : Visibility.Collapsed;
            ShowNext();
        }

        private void ShowNext()
        {
            var words = Messages.Next[_step - 1];
            NextText.Text = words ?? "";
            AutomationProperties.SetName(NextButton, words ?? "");
            NextButton.Visibility = words is null ? Visibility.Collapsed : Visibility.Visible;
            NextButton.IsEnabled = _step != SheetStep || _sheetView.CanGoOn;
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
        private void OnNewLabel(object sender, RoutedEventArgs e)
        {
            if (SettingsPart.Visibility == Visibility.Collapsed)
            {
                GoTo(1);
                return;
            }
            SettingsPart.Visibility = Visibility.Collapsed;
            LabelPart.Visibility = Visibility.Visible;
        }

        private void OnSettings(object sender, RoutedEventArgs e)
        {
            SettingsPart.Content ??= new SettingsView();
            SettingsPart.Visibility = Visibility.Visible;
            LabelPart.Visibility = Visibility.Collapsed;
        }
    }
}
