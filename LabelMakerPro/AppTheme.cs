using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace LabelMakerPro
{
    /// <summary>The light or dark theme of the whole app, and the user's choice of it.</summary>
    public static class AppTheme
    {
        private static Window? _window;

        /// <summary>The user's choice; light on the first run. Default means the theme of Windows.</summary>
        public static ElementTheme Choice { get; private set; } =
            AppSettings.Values.Theme is { } saved && Enum.IsDefined(saved) ? saved : ElementTheme.Light;

        /// <summary>Gives the window the saved theme. Call it before the window shows.</summary>
        public static void Start(Window window)
        {
            _window = window;
            Apply();
        }

        /// <summary>Changes the theme at once, and keeps it for the next launch.</summary>
        public static void Choose(ElementTheme theme)
        {
            if (theme == Choice) return;

            Choice = theme;
            AppSettings.Change(data => data.Theme = theme);
            Apply();
        }

        /// <summary>Dialogs don't get the theme of the window by themselves. <see cref="Dialogs"/> calls this.</summary>
        public static void Follow(ContentDialog dialog)
        {
            if (_window?.Content is not FrameworkElement root) return;

            TypedEventHandler<FrameworkElement, object> update = (_, _) => dialog.RequestedTheme = root.ActualTheme;
            dialog.RequestedTheme = root.ActualTheme;
            // As in MainWindow.xaml: a dialog is not inside the window.
            dialog.HighContrastAdjustment = ElementHighContrastAdjustment.None;
            dialog.Opened += (_, _) => root.ActualThemeChanged += update;
            dialog.Closed += (_, _) => root.ActualThemeChanged -= update;
        }

        private static void Apply()
        {
            if (_window?.Content is not FrameworkElement root) return;

            root.RequestedTheme = Choice;

            // The minimize, maximize and close buttons, and the window's menu. Windows draws them.
            _window.AppWindow.TitleBar.PreferredTheme = Choice switch
            {
                ElementTheme.Light => TitleBarTheme.Light,
                ElementTheme.Dark => TitleBarTheme.Dark,
                _ => TitleBarTheme.UseDefaultAppMode,
            };
        }
    }
}
