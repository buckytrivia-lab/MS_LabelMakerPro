using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
namespace LabelMakerPro
{
    /// <summary>
    /// Thanks the user and offers to rate the app or to write to us. Both are always there: never ask first whether the
    /// user is happy, and offer nothing for a rating. <see cref="RatingPrompt"/> decides when.
    /// </summary>
    internal sealed partial class RatingCard : ContentDialog
    {
        private enum Answer
        {
            /// <summary>Also Esc and everything else that closes the card.</summary>
            Later,
            Never,
            Rate,
            Feedback,
        }
        // In seconds from the start: when the last star is lit.
        private const double End = 1;
        private readonly bool _isAnimated = Animations.AreOn;
        private Answer _answer = Answer.Later;
        private bool _hasFocus;
        private RatingCard()
        {
            InitializeComponent();
            MadeText.Text = Messages.LabelsMade(FinishedJobs.Labels);
            AutomationProperties.SetName(this, Messages.RatingTitle(FinishedJobs.Labels));
            Opened += (_, _) =>
            {
                RatingRules.MarkShown();
                if (_isAnimated) Animate();
            };
            // Not on a button that does something for good: a key that was meant for the window can still come. Windows
            // chooses the first button, sometimes before Opened and sometimes after it, so change what it has chosen.
            GettingFocus += (_, args) => _hasFocus = _hasFocus || args.NewFocusedElement == LaterButton || args.TrySetNewFocusedElement(LaterButton);
        }
        /// <summary>Shows the card, and does what the user chooses.</summary>
        public static async Task AskAsync()
        {
            var card = new RatingCard();
            await Dialogs.ShowAsync(card);
            switch (card._answer)
            {
                case Answer.Never:
                    RatingRules.NeverAgain();
                    break;
                case Answer.Rate:
                    await Feedback.RateAsync();
                    break;
                case Answer.Feedback:
                    await Feedback.WriteAsync();
                    break;
            }
        }
        protected override void OnApplyTemplate()
        {
            base.OnApplyTemplate();
            // Until the animation starts. Otherwise the finished card would flash.
            if (_isAnimated) ((UIElement)GetTemplateChild("LayoutRoot")).Opacity = 0;
        }
        private void OnLater(object sender, RoutedEventArgs e) => Close(Answer.Later);
        private void OnNever(object sender, RoutedEventArgs e) => Close(Answer.Never);
        private void OnRate(object sender, RoutedEventArgs e) => Close(Answer.Rate);
        private void OnFeedback(object sender, RoutedEventArgs e) => Close(Answer.Feedback);
        private void Close(Answer answer)
        {
            _answer = answer;
            Hide();
        }
        // Every animation ends at what the XAML says. The buttons work from the start.
        private void Animate()
        {
            var story = new Storyboard();
            Add(GetTemplateChild("LayoutRoot"), "Opacity", 0, 1, 0, 0.2);
            Add(GetTemplateChild("Rise"), "Y", 16, 0, 0, 0.3);
            Add(TagDrawing.RenderTransform, "Angle", -9, 0, 0.1, 0.55, new BackEase { Amplitude = 0.9, EasingMode = EasingMode.EaseOut });
            const double lighting = 0.2, apart = 0.07;
            var bounce = new BackEase { Amplitude = 0.6, EasingMode = EasingMode.EaseOut };
            var first = End - lighting - apart * (Stars.Children.Count - 1);
            for (var index = 0; index < Stars.Children.Count; index++)
            {
                var star = Stars.Children[index];
                var size = new ScaleTransform();
                star.RenderTransform = size;
                Add(star, "Opacity", 0, 1, first + index * apart, lighting);
                Add(size, "ScaleX", 0.5, 1, first + index * apart, lighting, bounce);
                Add(size, "ScaleY", 0.5, 1, first + index * apart, lighting, bounce);
            }
            Add(UnlitStars, "Opacity", 1, 0, End - 0.05, 0.05);
            story.Begin();
            // Times in seconds. Before its start the element already has the first value.
            void Add(DependencyObject target, string property, double from, double to, double start, double length, EasingFunctionBase? ease = null)
            {
                var frames = new DoubleAnimationUsingKeyFrames();
                frames.KeyFrames.Add(new DiscreteDoubleKeyFrame { KeyTime = TimeSpan.Zero, Value = from });
                frames.KeyFrames.Add(new DiscreteDoubleKeyFrame { KeyTime = TimeSpan.FromSeconds(start), Value = from });
                frames.KeyFrames.Add(new EasingDoubleKeyFrame
                {
                    KeyTime = TimeSpan.FromSeconds(start + length),
                    Value = to,
                    EasingFunction = ease ?? new CubicEase { EasingMode = EasingMode.EaseOut },
                });
                Storyboard.SetTarget(frames, target);
                Storyboard.SetTargetProperty(frames, property);
                story.Children.Add(frames);
            }
        }
    }
}
