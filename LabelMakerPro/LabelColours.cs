using Microsoft.UI.Xaml;
using Windows.UI;

namespace LabelMakerPro
{
    /// <summary>
    /// The colours that are printed on labels. They are in Theme.xaml with all others, and the same in every theme.
    /// Use them on the UI thread.
    /// </summary>
    internal static class LabelColours
    {
        public static Color Ink { get; } = Get("LabelInkColor");
        public static Color Paper { get; } = Get("LabelPaperColor");
        public static Color Details { get; } = Get("LabelDetailsColor");
        public static Color Heading { get; } = Get("LabelHeadingColor");
        public static Color Offer { get; } = Get("LabelOfferColor");
        public static Color OnOffer { get; } = Get("LabelOnOfferColor");
        public static Color OfferPrice { get; } = Get("LabelOfferPriceColor");
        public static Color Band { get; } = Get("LabelBandColor");
        public static Color OnBand { get; } = Get("LabelOnBandColor");
        public static Color Strip { get; } = Get("LabelStripColor");
        public static Color Company { get; } = Get("LabelGreenColor");

        /// <summary>The line to cut along.</summary>
        public static Color Outline { get; } = Get("LabelDarkGreyColor");

        /// <summary>The examples in the preview: on white, on the yellow panel and on the blue band.</summary>
        public static Color Example { get; } = Get("LabelExampleColor");
        public static Color ExampleOnOffer { get; } = Get("LabelExampleOnOfferColor");
        public static Color ExampleOnBand { get; } = Get("LabelExampleOnBandColor");

        /// <summary>The place of a picture that is not there yet.</summary>
        public static Color Placeholder { get; } = Get("LabelPlaceholderColor");

        /// <summary>The colours beside each other in the Look panel, with their names.</summary>
        public static IReadOnlyList<(string Name, Color Colour)> Usual { get; } = GetAll(["Ink", "Red", "Blue", "Green", "Amber"]);

        /// <summary>Those under "More colours".</summary>
        public static IReadOnlyList<(string Name, Color Colour)> More { get; } = GetAll(
        [
            "Ink", "DarkGrey", "Grey", "LightGrey", "Paper", "Brown",
            "DarkRed", "Red", "Coral", "Pink", "Rose", "Orange",
            "Amber", "Yellow", "Cream", "Olive", "Lime", "Green",
            "DarkGreen", "Mint", "Teal", "SkyBlue", "LightBlue", "Blue",
            "DarkBlue", "Violet", "Purple", "Lilac", "Plum", "Sand",
        ]);

        /// <summary>Dark or white, whatever is easier to read on this colour.</summary>
        public static Color ReadableOn(Color colour) => Contrast(Ink, colour) >= Contrast(Paper, colour) ? Ink : Paper;

        /// <summary>Half of each.</summary>
        public static Color Between(Color one, Color other) =>
            Color.FromArgb(255, (byte)((one.R + other.R) / 2), (byte)((one.G + other.G) / 2), (byte)((one.B + other.B) / 2));

        /// <summary>From 1 to 21. Text needs 4.5.</summary>
        internal static double Contrast(Color one, Color other)
        {
            var (light, dark) = (Light(one), Light(other));
            if (light < dark) (light, dark) = (dark, light);
            return (light + 0.05) / (dark + 0.05);

            static double Light(Color colour) => 0.2126 * Part(colour.R) + 0.7152 * Part(colour.G) + 0.0722 * Part(colour.B);
            static double Part(byte value) => value <= 10 ? value / 3294.6 : Math.Pow((value / 255.0 + 0.055) / 1.055, 2.4);
        }

        private static List<(string, Color)> GetAll(string[] keys) => [.. keys.Select(key => (Messages.ColourName(key), Get($"Label{key}Color")))];

        private static Color Get(string key) => (Color)Application.Current.Resources[key];
    }
}
