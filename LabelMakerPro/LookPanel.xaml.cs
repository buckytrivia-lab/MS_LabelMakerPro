using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.Windows.Storage.Pickers;

namespace LabelMakerPro
{
    /// <summary>The right side of the Edit step: how the words look, the picture and the border.</summary>
    public sealed partial class LookPanel : UserControl
    {
        private static readonly double[] Sizes = [6, 7, 8, 9, 10, 11, 12, 13, 14, 16, 18, 20, 22, 24, 28, 32, 36, 42, 48, 60, 72, 96];

        private LabelDesign _design = LabelDesign.All[0];
        private DrawnLabel? _label;
        // What the user wants to change. Null is the coloured part.
        private LabelField? _wanted;
        private List<LabelField?> _choices = [];
        private LabelLook? _beforeOriginal;
        private bool _isFilling;
        private bool _isPicking;
        // Changes when the user goes on while a picture is still being read.
        private int _turn;

        public LookPanel()
        {
            InitializeComponent();
            foreach (var font in LabelFont.Choices)
                FontList.Items.Add(new ComboBoxItem { Content = font, Tag = font, FontFamily = new FontFamily(font), FontSize = 16 });
            SizeList.Items.Add(Messages.Automatic);
            foreach (var size in Sizes) SizeList.Items.Add(Messages.Points(size));
            AddChoices(Places, [(Messages.Left, PicturePlace.Left), (Messages.Top, PicturePlace.Top), (Messages.Right, PicturePlace.Right)],
                place => Change(Look with { Place = place }));
            AddChoices(PictureSizes, [(Messages.Small, PictureSize.Small), (Messages.Medium, PictureSize.Medium), (Messages.Large, PictureSize.Large)],
                size => Change(Look with { PictureSize = size }));
            OneTabStop.Use(Sides);
            OneTabStop.Use(Places);
            OneTabStop.Use(PictureSizes);
            Colours.Header = Messages.Colour;
            Colours.Chosen += (_, colour) => Change(Chosen is { } field
                ? Look.With(field, Look[field] with { Colour = colour })
                : Look with { PartColour = colour });
            BorderColours.Header = Messages.BorderColour;
            BorderColours.Chosen += (_, colour) => Change(Look with { BorderColour = colour });
        }

        /// <summary>The user has changed the look.</summary>
        public event EventHandler? Changed;

        /// <summary>The user has chosen other words.</summary>
        public event EventHandler? ChoiceChanged;

        public LabelLook Look { get; private set; } = LabelLook.Original;

        /// <summary>The field that is being changed. Null is the coloured part, or nothing if <see cref="HasChoice"/> is false.</summary>
        public LabelField? Chosen => _choices.Contains(_wanted) ? _wanted : _choices.FirstOrDefault();

        public bool HasChoice => _choices.Count > 0;

        /// <summary>Call it when the user comes to the Edit step, and Show after it.</summary>
        public void Start(LabelDesign design, LabelLook look)
        {
            _turn++;
            if (design != _design) _wanted = design.LookParts.First();
            (_design, Look, _beforeOriginal) = (design, look, null);
            ShowError("");
        }

        /// <summary>Shows the look of the label as it is now.</summary>
        public void Show(DrawnLabel label)
        {
            _label = label;
            _isFilling = true;
            List<LabelField?> choices = [.. _design.LookParts.Where(label.Texts.ContainsKey).Select(field => (LabelField?)field)];
            if (label.Part is not null) choices.Add(null);
            if (!choices.SequenceEqual(_choices))
            {
                _choices = choices;
                WhatList.Items.Clear();
                foreach (var choice in choices) WhatList.Items.Add(NameOf(choice));
            }
            WordsPart.Visibility = HasChoice ? Visibility.Visible : Visibility.Collapsed;
            if (HasChoice) ShowChoice(label);
            ShowPicture(label);
            BorderSwitch.IsOn = Look.HasBorder;
            BorderColours.Visibility = Look.HasBorder ? Visibility.Visible : Visibility.Collapsed;
            BorderColours.Colour = Look.BorderColour ?? LabelColours.Ink;
            OriginalText.Text = _beforeOriginal is null ? Messages.OriginalLook : Messages.UndoOriginalLook;
            AutomationProperties.SetName(OriginalButton, OriginalText.Text);
            OriginalButton.IsEnabled = _beforeOriginal is not null || !Look.IsOriginal;
            _isFilling = false;
        }

        /// <summary>Chooses words, or with null the coloured part.</summary>
        public void Choose(LabelField? field)
        {
            if (_label is null || !_choices.Contains(field)) return;
            _wanted = field;
            Show(_label);
            ScreenReader.Say(this, TitleText.Text);
            ChoiceChanged?.Invoke(this, EventArgs.Empty);
        }

        private string NameOf(LabelField? field) => field is { } words
            ? Messages.LookPartName(words, _design.Kind)
            : Messages.PartName(_design.Kind);

        private void ShowChoice(DrawnLabel label)
        {
            var chosen = Chosen;
            TitleText.Text = Messages.LookOf(NameOf(chosen));
            WhatList.SelectedIndex = _choices.IndexOf(chosen);
            LettersPart.Visibility = chosen is null ? Visibility.Collapsed : Visibility.Visible;
            if (chosen is not { } field)
            {
                Colours.Colour = label.PartColour;
                return;
            }

            var text = label.Texts[field];
            var look = Look[field];
            FontList.SelectedItem = FontList.Items.OfType<ComboBoxItem>().FirstOrDefault(item => (string)item.Tag == text.Face.Name);
            FontList.FontFamily = new FontFamily(text.Face.Name);
            ShowNote(FontNote, text.OtherFont is { } font ? Messages.OtherFont(font) : "");
            SizeList.SelectedIndex = look.Size is { } size ? Array.IndexOf(Sizes, size) + 1 : 0;
            ShowNote(SizeNote, text.IsSmaller ? Messages.SizeIsSmaller(text.Size) : "");
            BoldButton.IsChecked = text.Face.IsBold;
            ItalicButton.IsChecked = text.Face.IsItalic;
            (text.Side switch { TextSide.Left => LeftButton, TextSide.Right => RightButton, _ => CentreButton }).IsChecked = true;
            Colours.Colour = text.Colour;
        }

        private static void ShowNote(TextBlock block, string text)
        {
            if (text.Length > 0 && text != block.Text) ScreenReader.Say(block, text);
            block.Text = text;
            block.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void Change(LabelLook look)
        {
            if (_isFilling) return;
            _beforeOriginal = null;
            Look = look;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        private void ChangeWords(Func<WordLook, WordLook> change)
        {
            if (!_isFilling && Chosen is { } field) Change(Look.With(field, change(Look[field])));
        }

        // ---- The words ----

        private void OnWhat(object sender, SelectionChangedEventArgs e)
        {
            if (!_isFilling && WhatList.SelectedIndex >= 0) Choose(_choices[WhatList.SelectedIndex]);
        }

        private void OnFont(object sender, SelectionChangedEventArgs e)
        {
            if (FontList.SelectedItem is ComboBoxItem { Tag: string font }) ChangeWords(look => look with { Font = font });
        }

        private void OnSize(object sender, SelectionChangedEventArgs e)
        {
            var index = SizeList.SelectedIndex;
            if (index >= 0) ChangeWords(look => look with { Size = index == 0 ? null : Sizes[index - 1] });
        }

        private void OnBold(object sender, RoutedEventArgs e) => ChangeWords(look => look with { IsBold = BoldButton.IsChecked == true });

        private void OnItalic(object sender, RoutedEventArgs e) => ChangeWords(look => look with { IsItalic = ItalicButton.IsChecked == true });

        private void OnSide(object sender, RoutedEventArgs e)
        {
            var side = ReferenceEquals(sender, LeftButton) ? TextSide.Left : ReferenceEquals(sender, RightButton) ? TextSide.Right : TextSide.Centre;
            ChangeWords(look => look with { Side = side });
        }

        // ---- The border and the original look ----

        private void OnBorder(object sender, RoutedEventArgs e) => Change(Look with { HasBorder = BorderSwitch.IsOn });

        private void OnOriginal(object sender, RoutedEventArgs e)
        {
            if (_beforeOriginal is { } before)
            {
                Change(before with { Picture = Look.Picture, Place = Look.Place, PictureSize = Look.PictureSize });
                return;
            }
            before = Look;
            Look = Look.ToOriginal();
            _beforeOriginal = before;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        // ---- The picture ----

        private void AddChoices<T>(Grid grid, (string Name, T Value)[] choices, Action<T> choose)
        {
            foreach (var (name, value) in choices)
            {
                var button = new RadioButton
                {
                    Content = name, Tag = value, GroupName = grid.Name, Style = (Style)Application.Current.Resources["SegmentStyle"],
                };
                button.Checked += (_, _) => choose(value);
                Grid.SetColumn(button, grid.ColumnDefinitions.Count);
                grid.ColumnDefinitions.Add(new());
                grid.Children.Add(button);
            }
        }

        private void ShowPicture(DrawnLabel label)
        {
            var hasPicture = Look.Picture is not null;
            AddPictureButton.Visibility = hasPicture ? Visibility.Collapsed : Visibility.Visible;
            PicturePart.Visibility = hasPicture ? Visibility.Visible : Visibility.Collapsed;
            foreach (var button in Places.Children.OfType<RadioButton>()) button.IsChecked = (PicturePlace)button.Tag == Look.Place;
            foreach (var button in PictureSizes.Children.OfType<RadioButton>()) button.IsChecked = (PictureSize)button.Tag == Look.PictureSize;
            PictureNote.Visibility = hasPicture && label.IsPictureSmaller ? Visibility.Visible : Visibility.Collapsed;
        }

        private async void OnPickPicture(object sender, RoutedEventArgs e)
        {
            if (_isPicking) return;

            _isPicking = true;
            string? path = null;
            try
            {
                var picker = new FileOpenPicker(App.MainWindow!.AppWindow.Id) { SuggestedStartLocation = PickerLocationId.PicturesLibrary };
                foreach (var type in LabelImage.FileTypes) picker.FileTypeFilter.Add(type);
                path = (await picker.PickSingleFileAsync())?.Path;
            }
            catch (Exception ex)
            {
                CrashLog.Write(ex, "Picture picker", withMessage: false);
                ShowError(Messages.PickerFailed);
            }
            finally
            {
                _isPicking = false;
            }
            if (path is not null) await UsePictureAsync(path);
        }

        /// <summary>Puts a picture on the label, instead of the one that is there. If it can't be used, the panel says why.</summary>
        public async Task UsePictureAsync(string path)
        {
            var turn = ++_turn;
            LabelImage picture;
            try
            {
                picture = await LabelImage.LoadAsync(path);
            }
            catch (PictureException ex)
            {
                if (turn != _turn) return;
                ShowError(ex.Problem switch
                {
                    PictureProblem.WrongKind => Messages.PictureWrongKind,
                    PictureProblem.TooLarge => Messages.PictureTooLarge,
                    _ => Messages.PictureDamaged,
                });
                return;
            }
            if (turn != _turn)
            {
                picture.Remove();
                return;
            }

            var hadFocus = AddPictureButton.FocusState != FocusState.Unfocused;
            SetPicture(picture);
            // The button is gone now.
            if (hadFocus) ChangePictureButton.Focus(FocusState.Programmatic);
        }

        /// <param name="text">Empty for none.</param>
        public void ShowError(string text)
        {
            PictureError.Text = text;
            PictureError.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (text.Length == 0) return;
            ScreenReader.Say(this, text);
            PictureError.StartBringIntoView();
        }

        private void OnRemovePicture(object sender, RoutedEventArgs e)
        {
            _turn++;
            SetPicture(null);
            AddPictureButton.Focus(FocusState.Programmatic);
        }

        private void SetPicture(LabelImage? picture)
        {
            var old = Look.Picture;
            ShowError("");
            // The original look has no picture of its own, so its undo stays.
            Look = Look with { Picture = picture };
            Changed?.Invoke(this, EventArgs.Empty);
            old?.Remove();
        }
    }
}
