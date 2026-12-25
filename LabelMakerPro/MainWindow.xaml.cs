using Microsoft.UI.Xaml;

namespace LabelMakerPro
{
    /// <summary>The application window with its title bar. What is in it is in MainPage.</summary>
    public sealed partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();

            Title = TitleText.Text = Messages.AppName;
            AppTheme.Start(this);

            ExtendsContentIntoTitleBar = true;
            SetTitleBar(TitleRow);

            // The taskbar icon. A full path, because a relative one depends on the folder the app was started from.
            AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico"));

            var placement = new WindowPlacement(this);
            // The smallest size is in physical pixels, so it changes with the screen's scale.
            RootFrame.Loaded += (_, _) => RootFrame.XamlRoot.Changed += (_, _) => placement.SetMinimum();
        }

        /// <summary>Opens the main page. Call it when the window is on the screen.</summary>
        public void ShowMainPage() => RootFrame.Navigate(typeof(MainPage));
    }
}
