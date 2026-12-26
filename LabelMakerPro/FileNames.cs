using System.Globalization;
using System.Text.RegularExpressions;

namespace LabelMakerPro
{
    /// <summary>Names for new files, without what Windows doesn't allow.</summary>
    public static partial class FileNames
    {
        private const int MostLetters = 40;

        /// <summary>The first words of the label, such as "Ceramic Mug". Without the extension.</summary>
        public static string For(LabelDesign design, LabelWords words) => FirstWords(design, words) ?? Messages.FileNameWithoutWords;

        /// <summary>The name of the list, such as "Shop offers" for "Shop offers.xlsx".</summary>
        public static string For(LabelList list) =>
            Clean(Path.GetFileNameWithoutExtension(list.FileName)) is { Length: > 0 } name ? name : Messages.FileNameWithoutWords;

        /// <summary>The same, also for the name of a saved label. Null if there are no words.</summary>
        public static string? FirstWords(LabelDesign design, LabelWords words)
        {
            // The words before a barcode or a web address, which says less.
            var fields = design.Fields.Where(field => words.IsTyped(field) && field is not (LabelField.OfferWord or LabelField.BeforeWord))
                .OrderBy(field => field == design.CodeField);
            return fields.Select(field => Clean(words[field])).FirstOrDefault(name => name.Length > 0);
        }

        /// <returns>Empty if nothing is left.</returns>
        internal static string Clean(string text)
        {
            var line = text.Split('\r', '\n').FirstOrDefault(part => !string.IsNullOrWhiteSpace(part)) ?? "";
            line = WebPattern().Replace(line.Trim(), "");
            var invalid = Path.GetInvalidFileNameChars();
            line = string.Concat(line.Select(letter =>
                invalid.Contains(letter) || char.IsControl(letter) || CharUnicodeInfo.GetUnicodeCategory(letter) == UnicodeCategory.Format ? ' ' : letter));
            line = SpacePattern().Replace(line, " ").Trim();
            if (line.Length > MostLetters)
            {
                var space = line.LastIndexOf(' ', MostLetters);
                var length = space > MostLetters / 2 ? space : MostLetters;
                // Not in the middle of a sign that takes two places, such as an emoji.
                line = line[..(char.IsHighSurrogate(line[length - 1]) ? length - 1 : length)];
            }
            // Windows drops these at the end of a name.
            line = line.TrimEnd('.', ' ', ',', ';', '-').TrimStart('.', ' ');
            return ReservedPattern().IsMatch(line) ? $"{line.Replace('.', ' ')} {Messages.FileNameWithoutWords}" : line;
        }

        [GeneratedRegex("^(?:https?://)?(?:www\\.)?", RegexOptions.IgnoreCase)]
        private static partial Regex WebPattern();

        [GeneratedRegex(@"\s+")]
        private static partial Regex SpacePattern();

        // Names of devices, which Windows refuses also with an extension.
        [GeneratedRegex(@"^(?:CON|PRN|AUX|NUL|CONIN\$|CONOUT\$|(?:COM|LPT)[0-9\u00b9\u00b2\u00b3])\s*(?:\.|$)", RegexOptions.IgnoreCase)]
        private static partial Regex ReservedPattern();
    }
}
