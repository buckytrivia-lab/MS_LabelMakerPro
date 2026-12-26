namespace LabelMakerPro
{
    /// <param name="Id">The name of its file, without the extension.</param>
    public sealed record SavedLabel(string Id, LabelFile File);

    /// <param name="Damaged">How many files were damaged and are now kept aside.</param>
    /// <param name="Newer">How many files are from a newer version of the app.</param>
    /// <param name="Locked">How many files Windows didn't let us read now.</param>
    public sealed record SavedLabels(IReadOnlyList<SavedLabel> Labels, int Damaged, int Newer, int Locked);

    /// <summary>
    /// The saved labels: one file for each in the folder "Labels" beside the crash log. Damaged files go to "Labels\Damaged",
    /// so that they never stop the app and nothing is lost. Nothing here throws. The work is done in the background.
    /// </summary>
    public static class LabelStore
    {
        private const string Extension = ".json";

        private static string Folder => Path.Combine(Path.GetDirectoryName(CrashLog.FilePath)!, "Labels");
        private static string DamagedFolder => Path.Combine(Folder, "Damaged");

        public static string NewId() => Guid.NewGuid().ToString("N");

        private static string PathOf(string id) => Path.Combine(Folder, id + Extension);

        /// <summary>All saved labels, the newest first.</summary>
        public static Task<SavedLabels> LoadAsync() => Task.Run(() =>
        {
            var labels = new List<SavedLabel>();
            int damaged = 0, newer = 0, locked = 0;
            try
            {
                foreach (var path in Files())
                {
                    try
                    {
                        if (LabelFile.Read(File.ReadAllText(path)) is { } file) labels.Add(new(Path.GetFileNameWithoutExtension(path), file));
                        else newer++;
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        // Another window of the app can have deleted it just now.
                        if (!File.Exists(path)) continue;
                        CrashLog.Write(ex, "Read label", withMessage: false);
                        locked++;
                    }
                    catch (Exception)
                    {
                        // Not in the crash log: the app deals with it, and the file says more.
                        PutAside(path);
                        damaged++;
                    }
                }
            }
            catch (Exception ex)
            {
                CrashLog.Write(ex, "List labels", withMessage: false);
            }
            return new SavedLabels(labels.OrderByDescending(label => label.File.Changed).ToList(), damaged, newer, locked);
        });

        /// <returns>False if it could not be saved. Then the old file is still whole.</returns>
        public static Task<bool> SaveAsync(string id, LabelFile label) => Task.Run(() =>
        {
            var path = PathOf(id);
            var half = path + ".new";
            try
            {
                Directory.CreateDirectory(Folder);
                // First beside it, and really on the disk: if the PC stops now, the old file is still whole.
                using (var file = new FileStream(half, FileMode.Create, FileAccess.Write))
                {
                    using (var writer = new StreamWriter(file, leaveOpen: true)) writer.Write(label.Write());
                    file.Flush(flushToDisk: true);
                }
                File.Move(half, path, overwrite: true);
                return true;
            }
            catch (Exception ex)
            {
                CrashLog.Write(ex, "Save label", withMessage: false);
                TryDelete(half);
                return false;
            }
        });

        /// <summary>Deletes the file. Its picture stays until the next start: another label can have the same one.</summary>
        public static Task<bool> DeleteAsync(string id) => Task.Run(() => TryDelete(PathOf(id)));

        /// <summary>The names of the pictures that saved labels have.</summary>
        /// <returns>Null if that is not sure, because a file can't be read. Then no picture may be deleted.</returns>
        public static HashSet<string>? PicturesInUse()
        {
            try
            {
                if (Directory.Exists(DamagedFolder) && Directory.EnumerateFiles(DamagedFolder).Any()) return null;

                var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var path in Files())
                {
                    if (LabelFile.Read(File.ReadAllText(path)) is not { } label) return null;
                    names.UnionWith(label.Pictures());
                }
                return names;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static string[] Files() => Directory.Exists(Folder) ? Directory.GetFiles(Folder, "*" + Extension) : [];

        private static void PutAside(string path)
        {
            try
            {
                Directory.CreateDirectory(DamagedFolder);
                File.Move(path, Path.Combine(DamagedFolder, Path.GetFileName(path)), overwrite: true);
            }
            catch (Exception ex)
            {
                CrashLog.Write(ex, "Damaged label", withMessage: false);
            }
        }

        private static bool TryDelete(string path)
        {
            try
            {
                File.Delete(path);
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                CrashLog.Write(ex, "Delete label", withMessage: false);
                return false;
            }
        }
    }
}
