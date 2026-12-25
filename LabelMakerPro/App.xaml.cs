using Microsoft.UI.Xaml;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace LabelMakerPro
{
    /// <summary>
    /// Provides application-specific behavior to supplement the default Application class.
    /// </summary>
    public partial class App : Application
    {
        /// <summary>The app's only window.</summary>
        public static Window? MainWindow { get; private set; }

        /// <summary>True once the window has been activated. Before that, a crash shows no message.</summary>
        public static bool IsWindowActivated { get; private set; }

        /// <summary>
        /// Initializes the singleton application object.  This is the first line of authored code
        /// executed, and as such is the logical equivalent of main() or WinMain().
        /// </summary>
        public App()
        {
            // First, so that errors during startup are logged too.
            CrashLog.Start(this);
            // Windows ends the app for an error in this constructor before any handler hears of it.
            CrashLog.Guard(InitializeComponent, "App start");
        }

        /// <summary>
        /// Invoked when the application is launched.
        /// </summary>
        /// <param name="args">Details about the launch request and process.</param>
        protected override void OnLaunched(LaunchActivatedEventArgs args)
        {
            MainWindow = new MainWindow();
            MainWindow.Activate();
            IsWindowActivated = true;
        }
    }
}
