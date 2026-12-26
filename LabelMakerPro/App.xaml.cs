using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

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
            var window = new MainWindow();
            MainWindow = window;
            RatingPrompt.Start(window);
            // First the window with its title, so that the user sees that the app starts. Then what is in it.
            window.Activate();
            IsWindowActivated = true;
            CompositionTarget.Rendering += OnFirstFrame;

            void OnFirstFrame(object? sender, object e)
            {
                CompositionTarget.Rendering -= OnFirstFrame;
                window.DispatcherQueue.RunLater(window.ShowMainPage);
            }
        }
    }
}
