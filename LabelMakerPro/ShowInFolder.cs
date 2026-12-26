using Windows.Storage;
using Windows.System;

namespace LabelMakerPro
{
    /// <summary>
    /// Opens File Explorer with a file selected. It asks Windows. Never start explorer.exe or another program for this: the
    /// certification of the Store doesn't allow it. Call it on the UI thread; it doesn't throw.
    /// </summary>
    public static class ShowInFolder
    {
        /// <returns>False if the folder can't be opened.</returns>
        public static async Task<bool> OpenAsync(string path)
        {
            try
            {
                var folder = await StorageFolder.GetFolderFromPathAsync(Path.GetDirectoryName(path));
                var options = new FolderLauncherOptions();
                try
                {
                    options.ItemsToSelect.Add(await StorageFile.GetFileFromPathAsync(path));
                }
                catch (Exception)
                {
                    // The file was moved or deleted. The folder still opens.
                }
                RatingPrompt.OnLeaving();
                return await Launcher.LaunchFolderAsync(folder, options);
            }
            catch (Exception)
            {
                // For example a deleted folder, or a drive that is no longer connected.
                return false;
            }
        }
    }
}
