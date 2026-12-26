using Microsoft.Windows.Storage.Pickers;
using Windows.ApplicationModel.DataTransfer;

namespace LabelMakerPro
{
    /// <summary>Lets the user choose a list and reads it, with the messages about it. Each page that opens lists has its own.</summary>
    /// <param name="note">For "Opening the list..." and for problems.</param>
    public sealed class ListOpening(NoteBar note)
    {
        private CancellationTokenSource? _cancel;
        private bool _isPicking;

        /// <summary>A list is read. With true if it is the same file again.</summary>
        public event Action<LabelList, bool>? Opened;

        /// <summary>The user chooses the file.</summary>
        public async Task PickAsync()
        {
            if (_isPicking) return;

            _isPicking = true;
            string? path = null;
            try
            {
                var picker = new FileOpenPicker(App.MainWindow!.AppWindow.Id) { SuggestedStartLocation = PickerLocationId.DocumentsLibrary };
                foreach (var type in ExcelList.FileTypes) picker.FileTypeFilter.Add(type);
                path = (await picker.PickSingleFileAsync())?.Path;
            }
            catch (Exception ex)
            {
                CrashLog.Write(ex, "List picker", withMessage: false);
                note.ShowWrong(Messages.ListNotOpened, Messages.PickerFailed);
            }
            finally
            {
                _isPicking = false;
            }
            if (path is not null) await OpenAsync(path);
        }

        /// <param name="letGo">See <see cref="DroppedFiles.ReadAsync"/>.</param>
        internal async Task DropAsync(DataPackageView data, Action letGo)
        {
            var paths = await DroppedFiles.ReadAsync(data, letGo);
            if (paths.Count == 1) await OpenAsync(paths[0]);
            else note.ShowWrong(Messages.ListNotOpened, paths.Count > 1 ? Messages.OneList : Messages.AboutList(ListProblem.WrongKind));
        }

        /// <param name="isAgain">The file of the list that is open now.</param>
        public async Task OpenAsync(string path, bool isAgain = false)
        {
            Stop();
            using var cancel = new CancellationTokenSource();
            _cancel = cancel;
            note.ShowBusy(Messages.OpeningList, cancel.Cancel);
            ListResult result;
            try
            {
                result = await ExcelList.ReadAsync(path, cancel.Token);
            }
            catch (OperationCanceledException)
            {
                // Not if another one is being opened now.
                if (_cancel == cancel) note.Hide();
                return;
            }
            finally
            {
                if (_cancel == cancel) _cancel = null;
            }
            // Cancelled in the last moment, or another one was started.
            if (cancel.IsCancellationRequested) return;

            if (result.Problem != ListProblem.None)
            {
                note.ShowWrong(isAgain ? Messages.ListNotOpenedAgain : Messages.ListNotOpened, Messages.AboutList(result.Problem));
                return;
            }
            note.Hide();
            var list = new LabelList(Path.GetFileName(path), path, result.Lines, result.Columns);
            Opened?.Invoke(list, isAgain);
            if (list.IsCut) note.ShowWrong(Messages.ListTooLongTitle, Messages.ListTooLongText);
        }

        /// <summary>What is still being read is not wanted any more.</summary>
        public void Stop()
        {
            if (_cancel is not { } cancel) return;
            _cancel = null;
            cancel.Cancel();
            note.Hide();
        }
    }
}
