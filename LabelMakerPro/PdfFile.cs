namespace LabelMakerPro
{
    public enum SaveProblem
    {
        /// <summary>Another program has the file open.</summary>
        InUse,

        /// <summary>Windows doesn't let the user write there.</summary>
        NoRights,
        DiskFull,
        Other,
    }

    /// <summary>The file could not be saved. Nothing of it is left, and an older file is as it was.</summary>
    public sealed class SaveException(SaveProblem problem, Exception inner) : Exception(problem.ToString(), inner)
    {
        public SaveProblem Problem => problem;
    }

    /// <summary>Saves pages as a PDF file, in the background. There is never half a file.</summary>
    public static class PdfFile
    {
        private const int SharingViolation = unchecked((int)0x80070020);
        private const int LockViolation = unchecked((int)0x80070021);
        private const int DiskFull = unchecked((int)0x80070070);
        private const int DiskFullToo = unchecked((int)0x80070027);

        /// <param name="onPage">Called after each page, on another thread.</param>
        /// <exception cref="SaveException">The problem says what to tell the user.</exception>
        /// <exception cref="OperationCanceledException">The user has cancelled.</exception>
        public static Task SaveAsync(string path, IEnumerable<PageDrawing> pages, Action<int> onPage, CancellationToken cancel) => Task.Run(() =>
        {
            try
            {
                // Before the work, not after it.
                CheckFree(path);
                using var file = new MemoryStream();
                PdfPages.Save(pages, file, onPage, cancel);
                cancel.ThrowIfCancellationRequested();
                Write(path, file);
            }
            catch (Exception ex)
            {
                RemoveEmpty(path);
                if (ex is OperationCanceledException) throw;
                throw new SaveException(ex switch
                {
                    { HResult: SharingViolation or LockViolation } => SaveProblem.InUse,
                    { HResult: DiskFull or DiskFullToo } => SaveProblem.DiskFull,
                    UnauthorizedAccessException or System.Security.SecurityException => SaveProblem.NoRights,
                    _ => SaveProblem.Other,
                }, ex);
            }
        }, CancellationToken.None);

        // Windows would call a file that is in use "no rights" when it is replaced.
        private static void CheckFree(string path)
        {
            if (!File.Exists(path)) return;
            using var file = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        }

        // First beside it: if the disk is full or the PC stops now, there is no half file with the right name.
        private static void Write(string path, MemoryStream file)
        {
            CheckFree(path);
            var half = Path.Combine(Path.GetDirectoryName(path)!, $"{Guid.NewGuid():N}.tmp");
            try
            {
                using (var stream = new FileStream(half, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    file.Position = 0;
                    file.CopyTo(stream);
                }
                File.Move(half, path, overwrite: true);
            }
            catch (Exception)
            {
                Delete(half);
                throw;
            }
        }

        // The save window of Windows makes an empty file with the new name.
        private static void RemoveEmpty(string path)
        {
            try
            {
                if (new FileInfo(path) is { Exists: true, Length: 0 }) Delete(path);
            }
            catch (Exception)
            {
                // The message to the user matters more.
            }
        }

        private static void Delete(string path)
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception ex)
            {
                CrashLog.Write(ex, "Delete half PDF", withMessage: false);
            }
        }
    }
}
