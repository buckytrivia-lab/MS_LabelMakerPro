using System.Globalization;
using System.Text.RegularExpressions;

namespace LabelMakerPro
{
    /// <summary>Finds sheets by the number of labels, by the size ("63.5", "63.5 x 38.1", "2 5/8 x 1") or by the user's own name.</summary>
    public static partial class SheetSearch
    {
        // In mm. A little more than what is lost by rounding.
        private const double Same = 0.06;

        public static List<LabelSheet> Find(List<LabelSheet> sheets, string search)
        {
            search = SpacePattern().Replace(search.Trim(), " ");
            if (search.Length == 0) return sheets;

            var named = sheets.Where(sheet => sheet.OwnName?.Contains(search, StringComparison.CurrentCultureIgnoreCase) == true);
            return [.. named.Union(FindNumbers(sheets, WordPattern().Replace(search, " ").Trim()))
                .OrderBy(sheet => sheet.OwnName is null)];
        }

        private static IEnumerable<LabelSheet> FindNumbers(List<LabelSheet> sheets, string search)
        {
            var parts = TimesPattern().Split(search);
            if (parts.Length == 1)
            {
                // "21" is the sheet of 21, not also the one with labels of 21.2 mm.
                var counts = sheets.Where(sheet => sheet.Count.ToString(CultureInfo.InvariantCulture) == search).ToList();
                if (counts.Count > 0) return counts;
            }
            // While the user is still typing: "63.5 x".
            if (parts is [_, ""]) parts = parts[..1];
            if (parts.Length is not (1 or 2) || parts.Any(part => Numbers.Read(part) is null)) return [];

            // "4 x 1" is not also 4 x 1 1/3, but "63" finds 63.5.
            var same = sheets.Where(sheet => Fits(sheet, parts, IsSame)).ToList();
            return same.Count > 0 ? same : sheets.Where(sheet => Fits(sheet, parts, StartsWith));
        }

        // Also the other way round: some packets say the height first.
        private static bool Fits(LabelSheet sheet, string[] parts, Func<double, string, bool, bool> fits)
        {
            // Own sizes on US Letter can be in either unit.
            return sheet.Paper == PaperSize.Letter && Try(true) || (sheet.Paper == PaperSize.A4 || sheet.OwnName is not null) && Try(false);

            bool Try(bool inches)
            {
                var (width, height) = (sheet.LabelWidth, sheet.LabelHeight);
                return parts is [var one]
                    ? fits(width, one, inches) || fits(height, one, inches)
                    : fits(width, parts[0], inches) && fits(height, parts[1], inches)
                        || fits(height, parts[0], inches) && fits(width, parts[1], inches);
            }
        }

        private static bool IsSame(double mm, string text, bool inches) =>
            Math.Abs(mm - Numbers.Read(text)!.Value * (inches ? Numbers.Inch : 1)) < Same;

        private static bool StartsWith(double mm, string text, bool inches) =>
            Numbers.Write(mm, inches).StartsWith(text.Replace(',', '.'), StringComparison.Ordinal);

        [GeneratedRegex(@"\s+")]
        private static partial Regex SpacePattern();

        // What people type around the numbers.
        [GeneratedRegex(@"\b(?:per sheet|labels?|round)\b|(?<=[0-9\s])(?:mm|inch(?:es)?|in)\b|""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex WordPattern();

        [GeneratedRegex(@"\s*(?:[x×*]|\bby\b)\s*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex TimesPattern();
    }
}
