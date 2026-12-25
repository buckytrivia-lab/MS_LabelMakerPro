using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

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
        private bool _isFilling;

        public DesignView()
        {
            InitializeComponent();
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
            ShowAll();
        }

        /// <summary>The user has chosen another design.</summary>
        public event EventHandler? Changed;

        public LabelDesign Design => _chosen.Design;

        /// <summary>As at the start of the app.</summary>
        public void Reset()
        {
            _chosen = _all[0];
            ShowAll();
            ShowCards(DesignGroup.All);
            Changed?.Invoke(this, EventArgs.Empty);
        }

        private void ShowAll() => ((RadioButton)Filters.Children[0]).IsChecked = true;

        // With Tab always to the filter that is on, not to the first or last one.
        private void OnFiltersGettingFocus(UIElement sender, GettingFocusEventArgs e)
        {
            if (e.Direction is not (FocusNavigationDirection.Next or FocusNavigationDirection.Previous)
                || e.OldFocusedElement is RadioButton old && Filters.Children.Contains(old)) return;

            var chosen = Filters.Children.OfType<RadioButton>().First(button => button.IsChecked == true);
            if (!ReferenceEquals(e.NewFocusedElement, chosen)) e.TrySetNewFocusedElement(chosen);
        }

        // WinUI's own arrow keys don't work together with a single Tab stop.
        private void OnFiltersKeyDown(object sender, KeyRoutedEventArgs e)
        {
            var step = e.Key switch
            {
                VirtualKey.Right or VirtualKey.Down => 1,
                VirtualKey.Left or VirtualKey.Up => -1,
                _ => 0,
            };
            if (step == 0 || e.OriginalSource is not RadioButton button) return;

            e.Handled = true;
            var next = Filters.Children.IndexOf(button) + step;
            if (next < 0 || next >= Filters.Children.Count) return;
            var other = (RadioButton)Filters.Children[next];
            other.IsChecked = true;
            other.Focus(FocusState.Keyboard);
        }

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
