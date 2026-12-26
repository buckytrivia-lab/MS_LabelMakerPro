using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;

namespace LabelMakerPro
{
    /// <summary>The saved labels, the newest first: to open, print, rename, copy and delete them.</summary>
    public sealed partial class MyLabelsView : UserControl
    {
        private const double CardWidth = 250;

        // What is on the screen now: all, or those that the search has found.
        private readonly ObservableCollection<LabelCard> _shown = [];
        private List<LabelCard> _all = [];

        // The card whose menu is open.
        private LabelCard? _chosen;
        private Button? _chosenButton;
        private int _turn;

        public MyLabelsView()
        {
            InitializeComponent();
            CardsLayout.MinItemWidth = CardWidth * TextScale.Factor;
            SearchBox.Width = 300 * Math.Sqrt(TextScale.Factor);
            Cards.ItemsSource = _shown;
        }

        /// <summary>The user wants to work on a label, or with true to print it.</summary>
        public event Action<SavedLabel, bool>? OpenAsked;

        public event EventHandler? NewAsked;

        /// <summary>A label has another name now.</summary>
        public event Action<SavedLabel>? Renamed;

        /// <summary>A label is gone. With its Id.</summary>
        public event Action<string>? Deleted;

        /// <summary>Reads the labels again. Call it when the user comes to this page.</summary>
        public async Task RefreshAsync()
        {
            var turn = ++_turn;
            var found = await LabelStore.LoadAsync();
            // Something newer is on its way.
            if (turn != _turn) return;

            var old = _all.ToDictionary(card => card.Saved.Id);
            _all = [.. found.Labels.Select(saved =>
            {
                // The same content: its picture is there already.
                if (!old.TryGetValue(saved.Id, out var card) || card.Saved.File.Changed != saved.File.Changed) return new(saved);
                card.Update(saved);
                return card;
            })];
            Show();
            if (found.Damaged + found.Newer + found.Locked > 0)
                Note.ShowWrong(Messages.LabelsMissing, Messages.AboutLabelsMissing(found.Damaged, found.Newer, found.Locked));
        }

        private void Show()
        {
            var search = SearchBox.Text.Trim();
            var cards = search.Length == 0 ? _all : [.. _all.Where(card => card.Fits(search))];
            // Only what is different, so that the list doesn't jump.
            foreach (var card in _shown.Except(cards).ToList()) _shown.Remove(card);
            for (var index = 0; index < cards.Count; index++)
            {
                if (index < _shown.Count && _shown[index] == cards[index]) continue;
                _shown.Remove(cards[index]);
                _shown.Insert(index, cards[index]);
            }

            ShowIf(EmptyPart, _all.Count == 0);
            ShowIf(SearchBox, _all.Count > 0);
            ShowIf(Scroller, cards.Count > 0);
            var nothing = _all.Count > 0 && cards.Count == 0 ? Messages.NoLabelFound(search) : "";
            if (nothing.Length > 0 && nothing != NothingText.Text) ScreenReader.Say(SearchBox, nothing);
            NothingText.Text = nothing;
            ShowIf(NothingText, nothing.Length > 0);
        }

        private static void ShowIf(UIElement part, bool isShown) => part.Visibility = isShown ? Visibility.Visible : Visibility.Collapsed;

        private void OnSearch(object? sender, EventArgs e)
        {
            Show();
            Scroller.ChangeView(null, 0, null, true);
        }

        private void OnMake(object sender, RoutedEventArgs e) => NewAsked?.Invoke(this, EventArgs.Empty);

        // ---- One label ----

        private static LabelCard CardOf(object sender) => (LabelCard)((FrameworkElement)sender).Tag;

        private void OnOpen(object sender, RoutedEventArgs e) => OpenAsked?.Invoke(CardOf(sender).Saved, false);

        private void OnPictureTapped(object sender, TappedRoutedEventArgs e) => OpenAsked?.Invoke(CardOf(sender).Saved, false);

        private void OnPrint(object sender, RoutedEventArgs e) => OpenAsked?.Invoke(CardOf(sender).Saved, true);

        private void OnMore(object sender, RoutedEventArgs e)
        {
            _chosenButton = (Button)sender;
            _chosen = CardOf(sender);
            FlyoutBase.GetAttachedFlyout(Cards).ShowAt(_chosenButton);
        }

        private async void OnRename(object sender, RoutedEventArgs e)
        {
            if (_chosen is not { } card) return;

            var button = _chosenButton;
            var name = await Dialogs.AskNameAsync(Messages.RenameTitle, card.Name, Messages.Rename);
            // The list can have been read again behind the dialog. Never write older words back.
            card = _all.Find(now => now.Saved.Id == card.Saved.Id) ?? card;
            if (name is not null && name != card.Name)
            {
                var saved = card.Saved with { File = card.Saved.File with { Name = name } };
                if (await LabelStore.SaveAsync(saved.Id, saved.File))
                {
                    Note.Hide();
                    card.Update(saved);
                    Renamed?.Invoke(saved);
                }
                else Note.ShowWrong(Messages.NotDone, Messages.NotDoneWhy);
            }
            button?.Focus(FocusState.Programmatic);
        }

        private async void OnCopy(object sender, RoutedEventArgs e)
        {
            if (_chosen is not { } card) return;

            var copy = card.Saved.File with { Name = NameOfCopy(card.Name), Changed = DateTimeOffset.UtcNow };
            if (!await LabelStore.SaveAsync(LabelStore.NewId(), copy))
            {
                Note.ShowWrong(Messages.NotDone, Messages.NotDoneWhy);
                return;
            }
            Note.Hide();
            await RefreshAsync();
            Scroller.ChangeView(null, 0, null);
            ScreenReader.Say(this, Messages.CopyMade);
        }

        // "Plum Jam (copy)", and "Plum Jam (copy 2)" if there is one already.
        private string NameOfCopy(string name)
        {
            var names = _all.Select(card => card.Name).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
            for (var number = 1; ; number++)
            {
                var end = Messages.CopyName("", number);
                var room = LabelFile.MaxNameLength - end.Length;
                var start = name.Length <= room ? name : name[..(char.IsHighSurrogate(name[room - 1]) ? room - 1 : room)];
                if (!names.Contains(start + end)) return start + end;
            }
        }

        private async void OnDelete(object sender, RoutedEventArgs e)
        {
            if (_chosen is not { } card) return;

            var button = _chosenButton;
            if (!await Dialogs.AskAsync(Messages.DeleteTitle(card.Name), Messages.DeleteLabelText, Messages.DeleteLabel))
            {
                button?.Focus(FocusState.Programmatic);
                return;
            }
            if (!await LabelStore.DeleteAsync(card.Saved.Id))
            {
                Note.ShowWrong(Messages.LabelNotDeleted, Messages.NotDoneWhy);
                return;
            }
            Note.Hide();
            Deleted?.Invoke(card.Saved.Id);
            await RefreshAsync();
            ScreenReader.Say(this, Messages.LabelDeleted);
            // Its buttons are gone.
            if (_all.Count == 0)
            {
                UpdateLayout();
                MakeButton.Focus(FocusState.Programmatic);
            }
            else SearchBox.FocusBox();
        }
    }
}
