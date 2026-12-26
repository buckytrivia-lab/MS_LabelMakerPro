using Microsoft.UI.Xaml;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;

namespace LabelMakerPro
{
    /// <summary>Files that the user drops on a part of the window: a picture or a list.</summary>
    internal static class DroppedFiles
    {
        /// <summary>For DragOver. Accepts everything: without that there is no Drop to explain a refusal in.</summary>
        public static void Accept(DragEventArgs e, string caption)
        {
            e.Handled = true;
            e.AcceptedOperation = DataPackageOperation.Copy;
            if (e.DragUIOverride is { } hint) hint.Caption = caption;
        }

        /// <param name="letGo">Called as soon as the data is not needed any more: the other app waits for it.</param>
        /// <returns>The paths. Empty if they are no files.</returns>
        public static async Task<IReadOnlyList<string>> ReadAsync(DataPackageView data, Action letGo)
        {
            try
            {
                if (!data.Contains(StandardDataFormats.StorageItems)) return [];
                var items = await data.GetStorageItemsAsync();
                // Things from other apps, such as pictures in a mail, can have no path.
                return items.OfType<StorageFile>().Select(file => file.Path).Where(path => path.Length > 0).ToList();
            }
            catch (Exception ex)
            {
                CrashLog.Write(ex, "Drop file", withMessage: false);
                return [];
            }
            finally
            {
                letGo();
            }
        }
    }
}
