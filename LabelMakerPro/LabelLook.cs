using System.Collections.Immutable;
using Windows.UI;

namespace LabelMakerPro
{
    /// <summary>How the user wants the words of a field to look. Null: as in the design.</summary>
    /// <param name="Size">In points. Null for automatic.</param>
    public sealed record WordLook(
        string? Font = null, double? Size = null, bool? IsBold = null, bool? IsItalic = null, TextSide? Side = null, Color? Colour = null)
    {
        public static WordLook Original { get; } = new();
    }

    public enum PicturePlace
    {
        Left,
        Top,
        Right,
    }

    public enum PictureSize
    {
        Small,
        Medium,
        Large,
    }

    /// <summary>What the user has changed on one design, and the picture on it.</summary>
    public sealed record LabelLook
    {
        public static LabelLook Original { get; } = new();

        private ImmutableDictionary<LabelField, WordLook> Words { get; init; } = ImmutableDictionary<LabelField, WordLook>.Empty;

        /// <summary>The colour of the coloured part, if the design has one. Null: as in the design.</summary>
        public Color? PartColour { get; init; }

        public bool HasBorder { get; init; }
        public Color? BorderColour { get; init; }

        public LabelImage? Picture { get; init; }
        public PicturePlace Place { get; init; }
        public PictureSize PictureSize { get; init; } = PictureSize.Medium;

        public WordLook this[LabelField field] => Words.GetValueOrDefault(field) ?? WordLook.Original;

        /// <summary>Nothing is changed. The picture doesn't count: it is not in the design.</summary>
        public bool IsOriginal =>
            Words.Values.All(look => look == WordLook.Original) && PartColour is null && !HasBorder && BorderColour is null;

        public LabelLook With(LabelField field, WordLook look) => this with { Words = Words.SetItem(field, look) };

        /// <summary>As in the design. The picture stays where it is.</summary>
        public LabelLook ToOriginal() => Original with { Picture = Picture, Place = Place, PictureSize = PictureSize };
    }

    /// <summary>The looks of all designs. They live until the user starts a new label, opens a saved one or closes the app.</summary>
    public sealed class LabelLooks
    {
        private readonly Dictionary<DesignKind, LabelLook> _looks = [];

        public LabelLook this[DesignKind design]
        {
            get => _looks.GetValueOrDefault(design) ?? LabelLook.Original;
            set => _looks[design] = value;
        }

        /// <summary>Something would be lost.</summary>
        public bool IsAnythingChanged => _looks.Values.Any(look => !look.IsOriginal || look.Picture is not null);

        /// <summary>The pictures of all designs.</summary>
        public IEnumerable<LabelImage> Pictures => _looks.Values.Select(look => look.Picture).OfType<LabelImage>();

        public void Clear()
        {
            foreach (var look in _looks.Values) look.Picture?.Remove();
            _looks.Clear();
        }
    }
}
