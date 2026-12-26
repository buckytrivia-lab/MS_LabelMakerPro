using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Windows.ApplicationModel;
using Windows.Storage;
using WinRT.Interop;

namespace LabelMakerPro
{
    /// <summary>
    /// The last stop for errors that nothing else has caught: writes "crash.log" in the app's local
    /// data folder, tells the user if the window is there, and ends the app. Nothing in here throws.
    /// </summary>
    public static partial class CrashLog
    {
        // Above MaxSize the oldest entries are dropped until about KeepSize is left (in characters).
        private const int MaxSize = 100_000;
        private const int KeepSize = 50_000;

        private const int MaxMessageLength = 300;
        private const int MaxStackLines = 60;

        // How every entry starts. Nothing else in the log can start a line with this.
        private const string EntryStart = "Time: ";

        // The thread that is handling a crash, or 0. A second crash must not start over.
        private static int _handlingThread;

        // Write can be called from any thread.
        private static readonly object WriteLock = new();

        /// <summary>The log file. The packaged app has its own data folder.</summary>
        public static string FilePath { get; private set; } = "";

        /// <summary>The version of the app, such as 1.0.0.0.</summary>
        public static string Version { get; private set; } = "unknown";

        /// <summary>Call this first thing in the app, so that errors while it starts count too.</summary>
        public static void Start(Application app)
        {
            // Now, not at the first crash: asking Windows for these while a page is being laid out ends the
            // app at once, and nothing would be logged.
            FilePath = Path.Combine(GetFolder(), "crash.log");
            Version = GetVersion();

            // Errors on the UI thread. Handled, so that Windows doesn't end the app before the message.
            app.UnhandledException += (_, e) =>
            {
                e.Handled = true;
                Handle(e.Exception, "Application.UnhandledException");
            };

            // Errors in async methods on the UI thread. Windows ends the app for these without the event above.
            if (SynchronizationContext.Current is { } context)
                SynchronizationContext.SetSynchronizationContext(new GuardedContext(context));

            // Errors on other threads. The app can't be kept alive after these.
            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
                Handle(e.ExceptionObject as Exception, "AppDomain.UnhandledException");

            // Errors in tasks that nobody waited for. The app can go on after these, so they are only logged.
            TaskScheduler.UnobservedTaskException += (_, e) =>
                Write(e.Exception, "TaskScheduler.UnobservedTaskException", withMessage: false);
        }

        /// <summary>
        /// Like TryEnqueue. Use this instead, because Windows ends the app for an error in there before
        /// anything of the above hears of it.
        /// </summary>
        public static void RunLater(this DispatcherQueue queue, Action action, DispatcherQueuePriority priority = DispatcherQueuePriority.Normal) =>
            queue.TryEnqueue(priority, () => Guard(action, "RunLater"));

        /// <summary>Like adding to Tick. Use this instead, for the same reason as RunLater.</summary>
        public static void OnTick(this DispatcherQueueTimer timer, Action action) =>
            timer.Tick += (_, _) => Guard(action, "Timer");

        /// <summary>Runs the action; an error in it is handled as a crash. For callbacks from Windows.</summary>
        public static void Guard(Action action, string context)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                Handle(ex, context);
            }
        }

        private static void Handle(Exception? exception, string context)
        {
            var thread = Environment.CurrentManagedThreadId;
            var handling = Interlocked.CompareExchange(ref _handlingThread, thread, 0);

            // The thread with the message still gets events, and they can fail too.
            if (handling == thread) return;

            // On another thread, returning would end the app before the user has read the message.
            if (handling != 0) Thread.Sleep(Timeout.Infinite);

            // Without the message: nobody knows where the error comes from, so it may have the user's text in it.
            Write(exception, context, withMessage: false);
            // While the app is still starting there is no window to show the message over, so it just closes.
            if (App.IsWindowActivated) ShowMessage();
            Environment.Exit(1);
        }

        // Runs everything as the given context does, but sends errors to the crash log.
        private sealed class GuardedContext(SynchronizationContext inner) : SynchronizationContext
        {
            public override void Post(SendOrPostCallback callback, object? state) =>
                inner.Post(_ => Guard(() => callback(state), "Async method"), null);

            public override void Send(SendOrPostCallback callback, object? state) => inner.Send(callback, state);

            public override SynchronizationContext CreateCopy() => new GuardedContext(inner.CreateCopy());
        }

        /// <summary>Only logs; the app goes on. For errors that the calling code has caught and dealt with.</summary>
        /// <param name="context">Where it happened, e.g. "Print". Never put a file name or label text in here.</param>
        /// <param name="withMessage">
        /// False where the message of the error may have the user's text in it, e.g. when reading a list or
        /// making a barcode. Then only its type, code and stack trace are logged.
        /// </param>
        public static void Write(Exception? exception, string context, bool withMessage = true)
        {
            try
            {
                lock (WriteLock)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                    DropOldEntries();
                    File.AppendAllText(FilePath, Describe(exception, context, withMessage));
                }
            }
            catch (Exception)
            {
                // The message to the user matters more than the log.
            }
        }

        // Keeps the newest entries, and only whole ones.
        private static void DropOldEntries()
        {
            var file = new FileInfo(FilePath);
            if (!file.Exists || file.Length <= MaxSize) return;

            var text = File.ReadAllText(FilePath);
            var start = text.IndexOf("\n" + EntryStart, Math.Max(0, text.Length - KeepSize), StringComparison.Ordinal);
            File.WriteAllText(FilePath, start < 0 ? "" : text[(start + 1)..]);
        }

        private static string Describe(Exception? exception, string context, bool withMessage)
        {
            var text = new StringBuilder();
            text.AppendLine(CultureInfo.InvariantCulture, $"{EntryStart}{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}");
            text.AppendLine($"App: {Messages.AppName}, version {Version}");
            text.AppendLine($"Windows: {Environment.OSVersion.Version}, {RuntimeInformation.ProcessArchitecture}");
            text.AppendLine($"Context: {RemovePrivate(context)}");
            if (exception is null) text.AppendLine("Type: unknown");
            for (var error = exception; error is not null; error = error.InnerException)
            {
                text.AppendLine($"{(error == exception ? "Type" : "Caused by")}: {error.GetType().FullName}");
                text.AppendLine($"Code: 0x{error.HResult:X8}");
                text.AppendLine($"Message: {(withMessage ? CleanMessage(error.Message) : "<left out>")}");
                text.AppendLine(CleanStack(error.StackTrace));
            }
            return text.AppendLine().ToString();
        }

        // Cut off only after cleaning: a cut could take away the closing quote that the filter looks for.
        private static string CleanMessage(string? message)
        {
            var text = RemovePrivate(message ?? "");
            return text.Length > MaxMessageLength ? text[..MaxMessageLength] + "..." : text;
        }

        // Only the lines with names of methods, without " in C:\...\File.cs": those are paths of the PC that built the app.
        private static string CleanStack(string? stack)
        {
            var lines = (stack ?? "").Split('\n').Select(line => line.TrimEnd())
                .Where(line => line.StartsWith("   at ", StringComparison.Ordinal)).Take(MaxStackLines);
            var text = string.Join(Environment.NewLine, lines.Select(line => RemoveUserName(SourcePattern().Replace(line, ""))));
            return text.Length > 0 ? text : "No stack trace";
        }

        [GeneratedRegex(@" in \S.*$")]
        private static partial Regex SourcePattern();

        /// <summary>
        /// Takes out what can be the user's: everything in quotes (.NET puts the text it could not use in
        /// quotes), paths, file names and the Windows user name. The result is one line.
        /// </summary>
        internal static string RemovePrivate(string text)
        {
            // One line first: label text in quotes can have several lines.
            text = LineBreakPattern().Replace(text, " ");
            return RemoveUserName(PathPattern().Replace(QuotedPattern().Replace(text, "<removed>"), "<removed>"));
        }

        // Only as a whole word. Must come after the paths: a user name like "C" would break up "C:\".
        private static string RemoveUserName(string text)
        {
            var name = Environment.UserName;
            return string.IsNullOrWhiteSpace(name)
                ? text
                : Regex.Replace(text, $@"(?<!\w){Regex.Escape(name)}(?!\w)", "<removed>",
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        [GeneratedRegex(@"[\r\n\u0085\u2028\u2029]+")]
        private static partial Regex LineBreakPattern();

        // From the first quote to the last one, because the text in between can have quotes in it too.
        // Not an apostrophe inside a word, as in "can't".
        [GeneratedRegex("""(?<!\w)'.*'(?!\w)|".*"|“.*”""")]
        private static partial Regex QuotedPattern();

        // A path goes to the end of the text and a file name from its start, because names can have
        // spaces and any other sign in them. Better too much than a part of a name left over.
        [GeneratedRegex("""(?:file:|\b[A-Za-z]:[\\/]|\\\\).*|.*\.(?:xlsx?|xlsm|csv|tsv|txt|json|pdf|jpe?g|jfif|png|bmp|gif|tiff?|webp|heic|heif|svg)\b""", RegexOptions.IgnoreCase)]
        private static partial Regex PathPattern();

        // A plain Windows message box. The app's own dialogs may be what has failed.
        private static void ShowMessage()
        {
            try
            {
                var owner = App.MainWindow is { } window && window.DispatcherQueue.HasThreadAccess
                    ? WindowNative.GetWindowHandle(window)
                    : 0;
                _ = MessageBox(owner, Messages.Crashed, Messages.AppName, IconError | SetForeground);
            }
            catch (Exception)
            {
                // Then the app closes without it.
            }
        }

        private static string GetFolder()
        {
            try
            {
                return ApplicationData.Current.LocalFolder.Path;
            }
            catch (Exception)
            {
                // Not packaged.
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LabelMakerPro");
            }
        }

        private static string GetVersion()
        {
            try
            {
                var version = Package.Current.Id.Version;
                return $"{version.Major}.{version.Minor}.{version.Build}.{version.Revision}";
            }
            catch (Exception)
            {
                // Not packaged.
                return Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "unknown";
            }
        }

        private const uint IconError = 0x10;
        private const uint SetForeground = 0x10000;

        [DllImport("user32.dll", EntryPoint = "MessageBoxW", CharSet = CharSet.Unicode)]
        private static extern int MessageBox(nint owner, string text, string caption, uint type);
    }
}
