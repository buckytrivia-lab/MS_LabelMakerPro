using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace LabelMakerPro
{
    /// <summary>The Design step: the user chooses what to make.</summary>
    public sealed partial class DesignView : UserControl
    {
        private const double CardWidth = 216;
        private const double PictureHeight = 126;
        private const double NameHeight = 34;
        private const double CardGap = 10;

        private readonly List<DesignCard> _all = [.. LabelDesign.All.Select(design => new DesignCard(design))];
        private DesignCard _chosen;
        private readonly ListOpening _opening;
        private bool _isFilling;

        public DesignView()
        {
            InitializeComponent();
            _opening = new(Note);
            _opening.Opened += (list, _) => ListOpened?.Invoke(this, list);
            ShowList(null);
            _chosen = _all[0];
            foreach (var group in Enum.GetValues<DesignGroup>())
            {
                var button = new RadioButton
                {
                    Content = Messages.GroupName(group),
                    GroupName = "DesignFilter",
                    Style = (Style)Application.Current.Resources["FilterStyle"],
                };
                button.Checked += (_, _) => ShowCards(group);
                Filters.Children.Add(button);
            }
            OneTabStop.Use(Filters);
            ShowAll();
        }

        /// <summary>The user has chosen another design.</summary>
        public event EventHandler? Changed;

        /// <summary>The user has opened a list.</summary>
        public event EventHandler<LabelList>? ListOpened;

        public LabelDesign Design => _chosen.Design;

        /// <summary>The bar at the bottom, with the list that is open.</summary>
        public void ShowList(LabelList? list)
        {
            ListTitle.Text = list is null ? Messages.HaveList : Messages.ListReady(list.FileName, list.Rows.Count);
            ListText.Text = list is null ? Messages.AboutHaveList : Messages.ListIsOpen;
            OpenListButton.Content = list is null ? Messages.OpenList : Messages.OpenAnotherList;
        }

        /// <summary>The user goes on with something else.</summary>
        public void StopOpening()
        {
            _opening.Stop();
            Note.Hide();
        }

        private async void OnOpenList(object sender, RoutedEventArgs e)
        {
            await _opening.PickAsync();
            OpenListButton.Focus(FocusState.Programmatic);
        }

        private void OnDragOver(object sender, DragEventArgs e) => DroppedFiles.Accept(e, Messages.DropList);

        private async void OnDrop(object sender, DragEventArgs e)
        {
            e.Handled = true;
            await _opening.DropAsync(e.DataView, e.GetDeferral().Complete);
        }

        /// <summary>As at the start of the app.</summary>
        public void Reset() => Choose(_all[0].Design.Kind);

        /// <summary>For a saved label.</summary>
        public void Choose(DesignKind kind)
        {
            _chosen = _all.First(card => card.Design.Kind == kind);
            ShowAll();
            ShowCards(DesignGroup.All);
            Changed?.Invoke(this, EventArgs.Empty);
        }

        private void ShowAll() => ((RadioButton)Filters.Children[0]).IsChecked = true;

        private void ShowCards(DesignGroup group)
        {
            var cards = group == DesignGroup.All ? _all : [.. _all.Where(card => card.Design.Group == group)];
            _isFilling = true;
            Cards.ItemsSource = cards;
            // The chosen design stays chosen if the filter hides it. Its name is at the bottom of the window.
            Cards.SelectedItem = cards.Contains(_chosen) ? _chosen : null;
            _isFilling = false;
        }

        private void OnCardChosen(object sender, SelectionChangedEventArgs e)
        {
            if (_isFilling || Cards.SelectedItem is not DesignCard card) return;

            _chosen = card;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        private void OnCardsSizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (Cards.ItemsPanelRoot is not ItemsWrapGrid panel) return;
            var columns = Math.Max(1, (int)(e.NewSize.Width / (CardWidth * TextScale.Factor)));
            panel.ItemWidth = Math.Floor(e.NewSize.Width / columns);
            panel.ItemHeight = PictureHeight + NameHeight * TextScale.Factor + CardGap;
        }
    }
}
