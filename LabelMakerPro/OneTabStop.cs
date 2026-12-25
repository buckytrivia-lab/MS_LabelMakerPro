using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace LabelMakerPro
{
    /// <summary>Makes a row of choices one stop for the Tab key. The arrow keys go from one choice to the next.</summary>
    /// <remarks>WinUI's own arrow keys don't work together with a single Tab stop.</remarks>
    public static class OneTabStop
    {
        /// <param name="choices">Only RadioButtons.</param>
        /// <param name="columns">For choices in several rows: the up and down arrows go from row to row.</param>
        public static void Use(Panel choices, int columns = 1)
        {
            choices.TabFocusNavigation = KeyboardNavigationMode.Once;
            choices.GettingFocus += (_, e) => OnGettingFocus(choices, e);
            choices.PreviewKeyDown += (_, e) => OnKeyDown(choices, columns, e);
        }

        // With Tab always to the choice that is on, not to the first or last one.
        private static void OnGettingFocus(Panel choices, GettingFocusEventArgs e)
        {
            if (e.Direction is not (FocusNavigationDirection.Next or FocusNavigationDirection.Previous)
                || e.OldFocusedElement is RadioButton old && choices.Children.Contains(old)) return;

            var buttons = choices.Children.OfType<RadioButton>().ToList();
            var chosen = buttons.FirstOrDefault(button => button.IsChecked == true) ?? buttons[0];
            if (!ReferenceEquals(e.NewFocusedElement, chosen)) e.TrySetNewFocusedElement(chosen);
        }

        private static void OnKeyDown(Panel choices, int columns, KeyRoutedEventArgs e)
        {
            var step = e.Key switch
            {
                VirtualKey.Right => 1,
                VirtualKey.Left => -1,
                VirtualKey.Down => columns,
                VirtualKey.Up => -columns,
                _ => 0,
            };
            if (step == 0 || e.OriginalSource is not RadioButton button) return;

            e.Handled = true;
            var next = choices.Children.IndexOf(button) + step;
            if (next < 0 || next >= choices.Children.Count) return;
            var other = (RadioButton)choices.Children[next];
            other.IsChecked = true;
            other.Focus(FocusState.Keyboard);
        }
    }
}
