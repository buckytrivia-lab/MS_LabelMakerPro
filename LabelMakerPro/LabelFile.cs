using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Windows.UI;

namespace LabelMakerPro
{
    /// <summary>The look of one design in a label file. The picture is only the name of its copy, see <see cref="LabelImage"/>.</summary>
    public sealed record SavedLook
    {
        /// <summary>Only what the user has changed.</summary>
        public Dictionary<LabelField, WordLook> Words { get; init; } = [];
        public Color? PartColour { get; init; }
        public bool HasBorder { get; init; }
        public Color? BorderColour { get; init; }
        public string? Picture { get; init; }
        public PicturePlace Place { get; init; }
        public PictureSize PictureSize { get; init; } = PictureSize.Medium;
    }

    /// <summary>
    /// What is in the file of a saved label: everything that is needed to print it again, also the measurements of its
    /// sheet. <see cref="LabelStore"/> reads and writes the files.
    /// </summary>
    public sealed partial record LabelFile
    {
        /// <summary>Make it higher when an older app could not read the file any more, and only for the files that need it.</summary>
        public const int NewestVersion = 2;

        // An older app would open a label with a list without its rows, and lose them when it saves.
        private const int VersionWithList = 2;
        private const int VersionWithoutList = 1;

        public const int MaxNameLength = 60;

        // A label from the app can't have longer words, see EditView.
        private const int MostLetters = 5000;

        // In millimetres. Sizes in inches are rounded.
        private const double Tolerance = 0.06;

        private static readonly JsonSerializerOptions Options = new()
        {
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            // PageWidth, Count and others are calculated.
            IgnoreReadOnlyProperties = true,
            RespectNullableAnnotations = true,
            Converters = { new JsonStringEnumConverter(), new ColourConverter(), new SavedRowConverter() },
        };

        public int Version { get; init; } = VersionWithoutList;
        public required string Name { get; init; }

        /// <summary>When the label was last changed. A new name doesn't count.</summary>
        public DateTimeOffset Changed { get; init; }

        public required DesignKind Design { get; init; }
        public BarcodeKind BarcodeKind { get; init; }

        /// <summary>What was typed, also for other designs: the user may go back to one of them.</summary>
        public Dictionary<LabelField, string> Words { get; init; } = [];

        /// <summary>The looks that are changed, by design.</summary>
        public Dictionary<DesignKind, SavedLook> Looks { get; init; } = [];

        public required LabelSheet Sheet { get; init; }

        /// <summary>How many labels to print. Null for one full sheet. A list has its own number of copies.</summary>
        public int? Count { get; init; }

        /// <summary>Null if no list was open.</summary>
        public SavedList? List { get; init; }

        /// <summary>The labels are made from the list, and not from the typed words.</summary>
        [JsonIgnore]
        public bool UsesList => List is { IsUsed: true };

        public LabelDesign GetDesign() => LabelDesign.All.First(design => design.Kind == Design);

        /// <summary>The names of all pictures.</summary>
        public IEnumerable<string> Pictures() => Looks.Values.Select(look => look.Picture).OfType<string>();

        public string Write() => JsonSerializer.Serialize(this, Options);

        /// <summary>What the user would lose. Two labels with the same content differ only in name and date.</summary>
        public string Content() => (this with { Name = "", Changed = default }).Write();

        /// <exception cref="JsonException">The file is damaged.</exception>
        /// <returns>Null if the file is from a newer version of the app.</returns>
        public static LabelFile? Read(string text)
        {
            // First only the version: a newer file can have anything else in it.
            using (var all = JsonDocument.Parse(text))
            {
                if (all.RootElement.ValueKind != JsonValueKind.Object || !all.RootElement.TryGetProperty(nameof(Version), out var version)
                    || version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out var number) || number < 1) throw new JsonException();
                if (number > NewestVersion) return null;
            }
            var label = JsonSerializer.Deserialize<LabelFile>(text, Options);
            return label is { IsRight: true } ? label : throw new JsonException();
        }

        // False for what somebody has changed by hand, or what a broken disk has left.
        private bool IsRight =>
            Name.Length is > 0 and <= MaxNameLength && Enum.IsDefined(Design) && Enum.IsDefined(BarcodeKind)
            && Words.All(pair => Enum.IsDefined(pair.Key) && pair.Value is { Length: <= MostLetters })
            && Looks.All(pair => Enum.IsDefined(pair.Key) && pair.Value is not null && IsRightLook(pair.Value))
            && Count is null or (>= 1 and <= LabelJob.MostLabels) && IsRightSheet(Sheet) && List is null or { IsRight: true };

        private static bool IsRightLook(SavedLook look) =>
            Enum.IsDefined(look.Place) && Enum.IsDefined(look.PictureSize) && (look.Picture is null || LabelImage.IsName(look.Picture))
            && look.Words.All(pair => Enum.IsDefined(pair.Key) && pair.Value is { Size: null or (>= 1 and <= 200) } words
                && (words.Side is not { } side || Enum.IsDefined(side)));

        private static bool IsRightSheet(LabelSheet sheet) =>
            sheet.Id.Length > 0 && Enum.IsDefined(sheet.Paper) && Enum.IsDefined(sheet.Shape)
            && sheet.Columns is > 0 and <= OwnSize.MaxLabelsInLine && sheet.Rows is > 0 and <= OwnSize.MaxLabelsInLine
            && sheet.LabelWidth >= OwnSize.SmallestLabel && sheet.LabelHeight >= OwnSize.SmallestLabel
            && sheet.LeftMargin >= 0 && sheet.TopMargin >= 0 && sheet.StepAcross > 0 && sheet.StepDown > 0 && sheet.CornerRadius >= 0
            && sheet.LeftMargin + sheet.AllWidth <= sheet.PageWidth + Tolerance && sheet.TopMargin + sheet.AllHeight <= sheet.PageHeight + Tolerance;

        // ---- From the steps and back ----

        /// <summary>What the user has in the four steps now. The pictures must have their copies: see <see cref="LabelImage.Keep"/>.</summary>
        /// <param name="copies">Of each row of the list.</param>
        public static LabelFile Make(
            string name, LabelDesign design, LabelWords words, LabelLooks looks, LabelSheet sheet, int? count, LabelSource source, int copies) => new()
        {
            Version = source.List is null ? VersionWithoutList : VersionWithList,
            Name = name,
            Changed = DateTimeOffset.UtcNow,
            Design = design.Kind,
            BarcodeKind = words.BarcodeKind,
            // Always in the same order, so that Content can be compared.
            Words = Enum.GetValues<LabelField>().Where(field => words[field] != Messages.FirstWords(field)).ToDictionary(field => field, field => words[field]),
            Looks = Enum.GetValues<DesignKind>().Where(kind => looks[kind] is var look && (!look.IsOriginal || look.Picture is not null))
                .ToDictionary(kind => kind, kind => Save(looks[kind])),
            Sheet = sheet,
            Count = count,
            List = source.List is { } list ? SavedList.Make(list, source.UsesList, copies) : null,
        };

        private static SavedLook Save(LabelLook look) => new()
        {
            Words = Enum.GetValues<LabelField>().Where(field => look[field] != WordLook.Original).ToDictionary(field => field, field => look[field]),
            PartColour = look.PartColour,
            HasBorder = look.HasBorder,
            BorderColour = look.BorderColour,
            Picture = look.Picture?.Name,
            Place = look.Place,
            PictureSize = look.PictureSize,
        };

        public LabelWords GetWords()
        {
            var words = new LabelWords();
            FillIn(words);
            return words;
        }

        /// <summary>Puts the words of this label in place of all others.</summary>
        public void FillIn(LabelWords words)
        {
            words.Clear();
            words.BarcodeKind = BarcodeKind;
            foreach (var (field, text) in Words) words[field] = text;
        }

        /// <param name="picture">Null if there is none, or if it can't be opened.</param>
        public LabelLook GetLook(DesignKind design, LabelImage? picture)
        {
            if (Looks.GetValueOrDefault(design) is not { } saved) return LabelLook.Original;
            var look = new LabelLook
            {
                PartColour = saved.PartColour, HasBorder = saved.HasBorder, BorderColour = saved.BorderColour,
                Picture = picture, Place = saved.Place, PictureSize = saved.PictureSize,
            };
            foreach (var (field, words) in saved.Words)
            {
                // The font may have been removed from this PC. Then it is the usual one.
                look = look.With(field, words.Font is null || LabelFont.Choices.Contains(words.Font) ? words : words with { Font = null });
            }
            return look;
        }

        // "#1F6B47".
        private sealed partial class ColourConverter : JsonConverter<Color>
        {
            public override Color Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
            {
                var text = reader.TokenType == JsonTokenType.String ? reader.GetString()! : "";
                if (!CodePattern().IsMatch(text)) throw new JsonException();
                var number = int.Parse(text.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                return Color.FromArgb(255, (byte)(number >> 16), (byte)(number >> 8), (byte)number);
            }

            public override void Write(Utf8JsonWriter writer, Color value, JsonSerializerOptions options) =>
                writer.WriteStringValue($"#{value.R:X2}{value.G:X2}{value.B:X2}");

            [GeneratedRegex(@"\A#[0-9A-Fa-f]{6}\z")]
            private static partial Regex CodePattern();
        }
    }
}
