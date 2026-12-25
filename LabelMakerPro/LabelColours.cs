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
        public static Color Details { get; } = Get("LabelDetailsColor");
        public static Color Heading { get; } = Get("LabelHeadingColor");
        public static Color Offer { get; } = Get("LabelOfferColor");
        public static Color OnOffer { get; } = Get("LabelOnOfferColor");
        public static Color OfferPrice { get; } = Get("LabelOfferPriceColor");
        public static Color Band { get; } = Get("LabelBandColor");
        public static Color OnBand { get; } = Get("LabelOnBandColor");
        public static Color Strip { get; } = Get("LabelStripColor");

        /// <summary>The examples in the preview: on white, on the yellow panel and on the blue band.</summary>
        public static Color Example { get; } = Get("LabelExampleColor");
        public static Color ExampleOnOffer { get; } = Get("LabelExampleOnOfferColor");
        public static Color ExampleOnBand { get; } = Get("LabelExampleOnBandColor");

        private static Color Get(string key) => (Color)Application.Current.Resources[key];
    }
}
