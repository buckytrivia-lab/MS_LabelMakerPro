using System.ComponentModel;
using System.Text.RegularExpressions;
using Microsoft.UI.Dispatching;

namespace LabelMakerPro
{
    /// <summary>
    /// A saved label in the list of My labels. Its picture is made when the card comes on the screen for the first time, one
    /// after the other, so that the list can be used at once. Use it on the UI thread.
    /// </summary>
    public sealed partial class LabelCard : INotifyPropertyChanged
    {
        // The picture on a card, in dots: enough for a card on a screen with a scale of 200 %.
        private const int PictureSide = 600;

        private readonly Lazy<string> _words;
        private DrawnLabel? _label;
        private bool _isDrawing;

        public LabelCard(SavedLabel saved)
        {
            Saved = saved;
            // Only for a search: a list can have many rows.
            _words = new(() => Clean(string.Join(" ", WordsOf(saved.File))));
        }

        private static IEnumerable<string> WordsOf(LabelFile file)
        {
            if (file is { UsesList: true, List: { } list }) return list.Rows.SelectMany(row => row.Cells).Select(cell => cell.Text).Prepend(list.FileName);
            var words = file.GetWords();
            return file.GetDesign().Fields.Select(field => words[field]);
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        public SavedLabel Saved { get; private set; }

        public string Name => Saved.File.Name;

        /// <summary>For a list also its rows. In one line, because all cards must have the same height.</summary>
        public string SheetText => Saved.File is { UsesList: true, List: { } list }
            ? $"{Messages.ListWithRows(list.Count)}. {Messages.SheetOfLabel(Saved.File.Sheet)}" : Messages.SheetOfLabel(Saved.File.Sheet);

        public string ChangedText => Messages.ChangedOn(Saved.File.Changed.LocalDateTime, DateTime.Now);

        // What a screen reader says for the buttons.
        public string OpenName => Messages.ButtonFor(Messages.Open, Name);
        public string PrintName => Messages.ButtonFor(Messages.Print, Name);
        public string MoreName => Messages.ButtonFor(Messages.More, Name);

        /// <summary>Null until it is drawn.</summary>
        public DrawnLabel? Label
        {
            get
            {
                if (_label is null && !_isDrawing && DispatcherQueue.GetForCurrentThread() is { } queue)
                {
                    _isDrawing = true;
                    // Not now: this is asked while the list is being laid out.
                    queue.RunLater(() => _ = DrawAsync());
                }
                return _label;
            }
        }

        /// <summary>The same label, with another name or on another day.</summary>
        public void Update(SavedLabel saved)
        {
            Saved = saved;
            // Everything.
            PropertyChanged?.Invoke(this, new(null));
        }

        /// <summary>All words of the search are in the name or on the label.</summary>
        public bool Fits(string search) => Clean(search).Split(' ').All(word =>
            Name.Contains(word, StringComparison.CurrentCultureIgnoreCase) || _words.Value.Contains(word, StringComparison.CurrentCultureIgnoreCase));

        private static string Clean(string text) => SpacePattern().Replace(text, " ").Trim();

        private async Task DrawAsync()
        {
            try
            {
                var file = Saved.File;
                var name = file.Looks.GetValueOrDefault(file.Design)?.Picture;
                var picture = name is null ? null : await LabelImage.OpenAsync(name, PictureSide);
                var (design, words, look) = (file.GetDesign(), file.GetWords(), file.GetLook(file.Design, picture));
                if (file is { UsesList: true, List: { } saved } && saved.Open(file.Design) is { Rows.Count: > 0 } list)
                    words = new ListPlan(list, design, words, look, file.Sheet).WordsOf(list.Rows[0]);
                _label = LabelLayout.Make(design, words, look, file.Sheet, LabelView.Print);
                PropertyChanged?.Invoke(this, new(nameof(Label)));
            }
            catch (Exception ex)
            {
                // The card has no picture then, but the label can still be opened, renamed or deleted.
                CrashLog.Write(ex, "Draw saved label", withMessage: false);
            }
        }

        [GeneratedRegex(@"\s+")]
        private static partial Regex SpacePattern();
    }
}
