using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace LabelMakerPro
{
    public enum StepPlace
    {
        Later,
        Here,
        Done,
    }

    /// <summary>One of the four steps at the top of the window. Its number is in Tag. Only a finished step can be clicked.</summary>
    public sealed partial class StepButton : Button
    {
        private StepPlace _place;

        public StepButton() => DefaultStyleKey = typeof(StepButton);

        public void Show(int number, StepPlace place)
        {
            _place = place;
            IsEnabled = place == StepPlace.Done;
            AutomationProperties.SetName(this, place switch
            {
                StepPlace.Done => Messages.StepDone(number),
                StepPlace.Here => Messages.StepHere(number),
                _ => Messages.StepLater(number),
            });
            VisualStateManager.GoToState(this, place.ToString(), false);
        }

        protected override void OnApplyTemplate()
        {
            base.OnApplyTemplate();
            VisualStateManager.GoToState(this, _place.ToString(), false);
        }
    }
}
