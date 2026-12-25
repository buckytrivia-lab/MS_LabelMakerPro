using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Graphics;
using WinRT.Interop;

namespace LabelMakerPro
{
    /// <summary>
    /// The size and place of the window: the smallest size, and the last ones for the next launch. All
    /// numbers in AppWindow are physical pixels.
    /// </summary>
    internal sealed class WindowPlacement
    {
        private const int FirstWidth = 1280;
        private const int FirstHeight = 720;

        // Below this, controls would be cut off.
        private const int MinimumWidth = 900;
        private const int MinimumHeight = 600;

        private readonly Window _window;
        private readonly AppWindow _appWindow;

        // The place while the window is neither maximized nor minimized.
        private RectInt32 _normal;

        /// <summary>Puts the window in its place. Call it before the window shows.</summary>
        public WindowPlacement(Window window)
        {
            _window = window;
            _appWindow = window.AppWindow;
            SetMinimum();
            Restore();
            _normal = Current;
            _appWindow.Changed += (_, args) =>
            {
                if ((args.DidSizeChange || args.DidPositionChange) && State == OverlappedPresenterState.Restored)
                    _normal = Current;
            };
            window.Closed += (_, _) => Save();
        }

        /// <summary>Sets the smallest size for the scale of the screen, but never more than the screen has.</summary>
        public void SetMinimum()
        {
            if (_appWindow.Presenter is not OverlappedPresenter presenter) return;

            var screen = DisplayArea.GetFromWindowId(_appWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
            var scale = Scale;
            var width = Math.Min((int)Math.Ceiling(MinimumWidth * scale), screen.Width);
            var height = Math.Min((int)Math.Ceiling(MinimumHeight * scale), screen.Height);
            if (presenter.PreferredMinimumWidth != width) presenter.PreferredMinimumWidth = width;
            if (presenter.PreferredMinimumHeight != height) presenter.PreferredMinimumHeight = height;
        }

        private RectInt32 Current => new(
            _appWindow.Position.X, _appWindow.Position.Y, _appWindow.Size.Width, _appWindow.Size.Height);

        private OverlappedPresenterState? State => (_appWindow.Presenter as OverlappedPresenter)?.State;

        private double Scale => GetDpiForWindow(WindowNative.GetWindowHandle(_window)) / 96.0;

        private void Restore()
        {
            var saved = Read(AppSettings.Values.Window);
            // Null if the screen it was on is gone.
            if (saved is { } last && DisplayArea.GetFromRect(last.Place, DisplayAreaFallback.None) is { } area)
            {
                Place(last.Place, area.WorkArea);
                if (last.IsMaximized) (_appWindow.Presenter as OverlappedPresenter)?.Maximize();
                return;
            }

            // In the middle of the main screen, in the last size if there is one.
            var screen = DisplayArea.Primary.WorkArea;
            var (width, height) = saved is { } old
                ? (old.Place.Width, old.Place.Height)
                : ((int)(FirstWidth * Scale), (int)(FirstHeight * Scale));
            Place(new(screen.X + (screen.Width - width) / 2, screen.Y + (screen.Height - height) / 2, width, height), screen);
        }

        // All of it on the screen, also if the screen has become smaller.
        private void Place(RectInt32 place, RectInt32 screen)
        {
            var width = Math.Min(place.Width, screen.Width);
            var height = Math.Min(place.Height, screen.Height);
            // Two steps: on a screen with another scale, Windows changes the size after the move.
            _appWindow.Move(new(
                Math.Clamp(place.X, screen.X, screen.X + screen.Width - width),
                Math.Clamp(place.Y, screen.Y, screen.Y + screen.Height - height)));
            _appWindow.Resize(new(width, height));
        }

        private void Save()
        {
            var isMaximized = State == OverlappedPresenterState.Maximized;
            var place = string.Create(CultureInfo.InvariantCulture,
                $"{_normal.X},{_normal.Y},{_normal.Width},{_normal.Height},{(isMaximized ? 1 : 0)}");
            AppSettings.Change(data => data.Window = place);
        }

        private static (RectInt32 Place, bool IsMaximized)? Read(string? text)
        {
            var numbers = new List<int>();
            foreach (var part in (text ?? "").Split(','))
            {
                if (!int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)) return null;
                numbers.Add(number);
            }
            return numbers is [var x, var y, > 0 and var width, > 0 and var height, var maximized]
                ? (new(x, y, width, height), maximized == 1)
                : null;
        }

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr hwnd);
    }
}
