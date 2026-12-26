using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Printing;
using Windows.Graphics.Printing;
using Windows.Graphics.Printing.OptionDetails;
using WinRT.Interop;

namespace LabelMakerPro
{
    public enum PrintResult
    {
        /// <summary>Windows has taken the pages. It doesn't say if the paper came out.</summary>
        Sent,
        Cancelled,
        Failed,

        /// <summary>This PC has no printer, or can't print at all.</summary>
        NoPrinter,
    }

    /// <param name="Paper">The paper that the printer used, in millimetres. Null if Windows never asked for a page.</param>
    /// <param name="Printable">The part of the paper that the printer can reach.</param>
    /// <param name="IsPaperRight">False if the paper has another size than the sheet: then the labels are in the wrong places.</param>
    public sealed record PrintOutcome(PrintResult Result, MmRect? Paper = null, MmRect? Printable = null, bool IsPaperRight = false);

    /// <summary>Prints pages through the print window of Windows. Never makes a page smaller or larger to fit.</summary>
    public static class SheetPrinter
    {
        // Printers round their paper sizes a little.
        private const double PaperTolerance = 0.5;

        /// <summary>
        /// Shows the print window, and ends when the pages are sent or the user has cancelled. Call it on the UI thread,
        /// and not again before it has ended.
        /// </summary>
        /// <param name="count">How many pages.</param>
        /// <param name="makePage">Makes a page, from 1, with the full size of the paper, such as from XamlPage.</param>
        /// <param name="onPage">Called after each page that is sent, with its number.</param>
        public static async Task<PrintOutcome> PrintAsync(
            Window window, LabelSheet sheet, int count, Func<int, UIElement> makePage, Action<int> onPage)
        {
            if (!PrintManager.IsSupported() || !HasPrinter()) return new(PrintResult.NoPrinter);

            var ended = new TaskCompletionSource<PrintResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            MmRect? paper = null, printable = null;

            var document = new PrintDocument();
            var source = document.DocumentSource;
            document.Paginate += (_, e) => CrashLog.Guard(() =>
            {
                var description = e.PrintTaskOptions.GetPageDescription(0);
                var (size, area) = (description.PageSize, description.ImageableRect);
                paper = new(0, 0, XamlPage.Millimetres(size.Width), XamlPage.Millimetres(size.Height));
                printable = new(XamlPage.Millimetres(area.X), XamlPage.Millimetres(area.Y),
                    XamlPage.Millimetres(area.Width), XamlPage.Millimetres(area.Height));
                Warn(e.PrintTaskOptions, sheet, paper.Value);
                document.SetPreviewPageCount(count, PreviewPageCountType.Final);
            }, "Print pages");
            document.GetPreviewPage += (_, e) =>
                CrashLog.Guard(() => document.SetPreviewPage(e.PageNumber, makePage(e.PageNumber)), "Print preview");
            document.AddPages += (_, _) => CrashLog.Guard(() => AddPage(1), "Print");

            // One after the other, so that the window can be used while there are many.
            void AddPage(int page)
            {
                if (page > count)
                {
                    document.AddPagesComplete();
                    return;
                }
                document.AddPage(makePage(page));
                onPage(page);
                window.DispatcherQueue.RunLater(() => AddPage(page + 1));
            }

            void OnRequested(PrintManager sender, PrintTaskRequestedEventArgs e) => CrashLog.Guard(() =>
            {
                var task = e.Request.CreatePrintTask(Messages.AppName, args => CrashLog.Guard(() => args.SetSource(source), "Print source"));
                task.Options.MediaSize = GetMediaSize(sheet);
                task.Options.Orientation = PrintOrientation.Portrait;
                // Otherwise the user could not see which paper is used.
                var shown = PrintTaskOptionDetails.GetFromPrintTaskOptions(task.Options).DisplayedOptions;
                if (!shown.Contains(StandardPrintTaskOptions.MediaSize)) shown.Add(StandardPrintTaskOptions.MediaSize);
                task.Completed += (_, args) => ended.TrySetResult(args.Completion switch
                {
                    PrintTaskCompletion.Submitted => PrintResult.Sent,
                    PrintTaskCompletion.Failed => PrintResult.Failed,
                    _ => PrintResult.Cancelled,
                });
            }, "Print request");

            var handle = WindowNative.GetWindowHandle(window);
            var manager = PrintManagerInterop.GetForWindow(handle);
            manager.PrintTaskRequested += OnRequested;
            try
            {
                if (!await PrintManagerInterop.ShowPrintUIForWindowAsync(handle)) return new(PrintResult.Failed);
                var result = await ended.Task;
                return new(result, paper, printable, paper is { } used && IsRight(used, sheet));
            }
            catch (Exception ex)
            {
                // Windows throws if it can't show its print window at the moment.
                CrashLog.Write(ex, "Print window");
                return new(PrintResult.Failed);
            }
            finally
            {
                manager.PrintTaskRequested -= OnRequested;
            }
        }

        // The warning is in the print window, below the paper size or the direction. An error text there would turn its Print
        // button off, also for a printer that only says its paper wrong.
        private static void Warn(PrintTaskOptions options, LabelSheet sheet, MmRect paper)
        {
            var all = PrintTaskOptionDetails.GetFromPrintTaskOptions(options).Options;
            var isSideways = IsRight(new(0, 0, paper.Height, paper.Width), sheet);
            if (all.TryGetValue(StandardPrintTaskOptions.MediaSize, out var option) && option is PrintMediaSizeOptionDetails size)
                size.WarningText = IsRight(paper, sheet) || isSideways ? "" : Messages.WrongPaperBefore(sheet.Paper);
            if (all.TryGetValue(StandardPrintTaskOptions.Orientation, out option) && option is PrintOrientationOptionDetails direction)
                direction.WarningText = isSideways ? Messages.SidewaysBefore : "";
        }

        private static bool IsRight(MmRect paper, LabelSheet sheet) =>
            Math.Abs(paper.Width - sheet.PageWidth) <= PaperTolerance && Math.Abs(paper.Height - sheet.PageHeight) <= PaperTolerance;

        private static PrintMediaSize GetMediaSize(LabelSheet sheet) =>
            sheet.Paper == PaperSize.A4 ? PrintMediaSize.IsoA4 : PrintMediaSize.NorthAmericaLetter;

        /// <summary>Windows knows a printer, also one in the network or one that makes files.</summary>
        private static bool HasPrinter()
        {
            const uint localAndConnected = 2 | 4;
            // With no room for the answer it fails, and says how much it needs. 0 is for no printer.
            EnumPrinters(localAndConnected, null, 4, 0, 0, out var needed, out _);
            return needed > 0;
        }

        [DllImport("winspool.drv", EntryPoint = "EnumPrintersW", CharSet = CharSet.Unicode)]
        private static extern bool EnumPrinters(uint flags, string? name, uint level, nint buffer, uint size, out uint needed, out uint count);
    }
}
