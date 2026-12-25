using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Printing;
using Windows.Graphics.Printing;
using WinRT.Interop;

namespace LabelMakerPro
{
    public enum PrintResult
    {
        /// <summary>Windows has taken the pages. It doesn't say if the paper came out.</summary>
        Sent,
        Cancelled,
        Failed,

        /// <summary>This PC can't print at all.</summary>
        NotSupported,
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
        /// <param name="title">The name of the print job. The user can see it in the printer's list.</param>
        /// <param name="pages">Every page with the full size of the paper, such as from XamlPage.</param>
        public static async Task<PrintOutcome> PrintAsync(Window window, string title, LabelSheet sheet, IReadOnlyList<UIElement> pages)
        {
            if (!PrintManager.IsSupported()) return new(PrintResult.NotSupported);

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
                document.SetPreviewPageCount(pages.Count, PreviewPageCountType.Final);
            }, "Print pages");
            document.GetPreviewPage += (_, e) =>
                CrashLog.Guard(() => document.SetPreviewPage(e.PageNumber, pages[e.PageNumber - 1]), "Print preview");
            document.AddPages += (_, _) => CrashLog.Guard(() =>
            {
                foreach (var page in pages) document.AddPage(page);
                document.AddPagesComplete();
            }, "Print");

            void OnRequested(PrintManager sender, PrintTaskRequestedEventArgs e) => CrashLog.Guard(() =>
            {
                var task = e.Request.CreatePrintTask(title, args => CrashLog.Guard(() => args.SetSource(source), "Print source"));
                task.Options.MediaSize = GetMediaSize(sheet);
                task.Options.Orientation = PrintOrientation.Portrait;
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

        private static bool IsRight(MmRect paper, LabelSheet sheet) =>
            Math.Abs(paper.Width - sheet.PageWidth) <= PaperTolerance && Math.Abs(paper.Height - sheet.PageHeight) <= PaperTolerance;

        private static PrintMediaSize GetMediaSize(LabelSheet sheet) => (sheet.PageWidth, sheet.PageHeight) switch
        {
            (210, 297) => PrintMediaSize.IsoA4,
            (215.9, 279.4) => PrintMediaSize.NorthAmericaLetter,
            _ => PrintMediaSize.Default,
        };
    }
}
