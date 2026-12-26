using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace LabelMakerPro
{
    /// <summary>Theme, units, the print size reminder, rating and feedback, version and licences. Every choice counts at once.</summary>
    public sealed partial class SettingsView : UserControl
    {
        public SettingsView()
        {
            InitializeComponent();
            VersionText.Text = Messages.Version(CrashLog.Version);
            (AppTheme.Choice switch
            {
                ElementTheme.Light => LightButton,
                ElementTheme.Dark => DarkButton,
                _ => WindowsButton,
            }).IsChecked = true;
            ShowUnits();
            // They can also be changed beside the boxes of My own size.
            Units.Changed += (_, _) => ShowUnits();
            ShowReminder();
            // The reminder itself has a box for it.
            PrintReminder.Changed += (_, _) => ShowReminder();
            _ = ShowLicencesAsync();
        }

        private void ShowUnits() => (Units.AreInches ? InchesButton : MillimetresButton).IsChecked = true;

        private void ShowReminder() => ReminderSwitch.IsOn = PrintReminder.IsOn;

        private void OnReminder(object sender, RoutedEventArgs e) => PrintReminder.Choose(ReminderSwitch.IsOn);

        private void OnTheme(object sender, RoutedEventArgs e) => AppTheme.Choose(
            ReferenceEquals(sender, LightButton) ? ElementTheme.Light : ReferenceEquals(sender, DarkButton) ? ElementTheme.Dark : ElementTheme.Default);

        private void OnUnits(object sender, RoutedEventArgs e) => Units.Choose(ReferenceEquals(sender, InchesButton));

        private async void OnRate(object sender, RoutedEventArgs e) => await Feedback.RateAsync();

        private async void OnFeedback(object sender, RoutedEventArgs e) => await Feedback.WriteAsync();

        // The licences ask for these texts in every copy of the app. Never change their wording.
        private async Task ShowLicencesAsync()
        {
            try
            {
                var text = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Assets", "Notices.txt"));
                // In a few large parts: one for each paragraph would be too many for screen readers.
                foreach (var part in text.ReplaceLineEndings("\n").Split("\n\n").Chunk(20))
                {
                    LicencePart.Children.Add(new TextBlock
                    {
                        Style = (Style)Application.Current.Resources["QuietTextStyle"],
                        Text = string.Join("\n\n", part).Trim(),
                    });
                }
            }
            catch (Exception ex)
            {
                CrashLog.Write(ex, "Licences");
            }
        }
    }
}
