using System.Globalization;
using System.Text.RegularExpressions;

namespace LabelMakerPro
{
    /// <summary>Reads and writes sizes. The same in every country: the user can type "38.1" or "38,1" and the app shows "38.1".</summary>
    public static partial class Numbers
    {
        public const double Inch = 25.4;

        /// <summary>Reads "38", "38.1", "38,1" and, as on packets of US labels, "5/8" and "2 5/8". Also with mm or in after it.</summary>
        /// <returns>Null if it is something else, also if it is less than 0.</returns>
        public static double? Read(string text)
        {
            text = UnitPattern().Replace(text.Trim(), "").Trim();
            if (DecimalPattern().IsMatch(text))
                return double.Parse(text.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
            if (FractionPattern().Match(text) is not { Success: true } match) return null;
            var whole = match.Groups[1].Success ? Whole(match.Groups[1]) : 0;
            var below = Whole(match.Groups[3]);
            return below == 0 ? null : whole + Whole(match.Groups[2]) / below;

            static double Whole(Group digits) => double.Parse(digits.Value, CultureInfo.InvariantCulture);
        }

        /// <summary>Reads a whole number of labels: "40", and also "2,000", "2.000" or "2 000".</summary>
        /// <returns>Null if it is something else.</returns>
        public static int? ReadCount(string text)
        {
            text = text.Trim();
            return CountPattern().IsMatch(text) ? int.Parse(string.Concat(text.Where(char.IsAsciiDigit)), CultureInfo.InvariantCulture) : null;
        }

        /// <summary>Like Read, but it can also be less than 0. Every kind of minus is all right.</summary>
        public static double? ReadMove(string text)
        {
            text = text.Trim();
            var isMinus = text.Length > 0 && text[0] is '-' or '\u2212' or '\u2010' or '\u2011' or '\u2013' or '\u2014';
            if (isMinus || text.StartsWith('+')) text = text[1..];
            // "- 0" is 0, not -0.
            return Read(text) is { } size ? isMinus && size > 0 ? -size : size : null;
        }

        /// <summary>A correction: "0.0 mm", "-1.25 mm".</summary>
        public static string WriteMove(double mm) => $"{mm.ToString("0.0#", CultureInfo.InvariantCulture)} mm";

        /// <summary>A size for a box where the user types: "38.1", or in inches "1.5".</summary>
        public static string Write(double mm, bool inches) =>
            inches ? (mm / Inch).ToString("0.####", CultureInfo.InvariantCulture) : mm.ToString("0.###", CultureInfo.InvariantCulture);

        /// <summary>A size to read, without its unit: "38.1", or in inches "2 5/8" where that is right.</summary>
        public static string Show(double mm, bool inches)
        {
            if (!inches) return mm.ToString("0.##", CultureInfo.InvariantCulture);

            var size = mm / Inch;
            foreach (var below in (int[])[1, 2, 3, 4, 8, 16])
            {
                var parts = Math.Round(size * below);
                if (parts == 0 || Math.Abs(size - parts / below) > 0.0006) continue;
                var (whole, above) = Math.DivRem((int)parts, below);
                return above == 0 ? $"{whole}" : whole == 0 ? $"{above}/{below}" : $"{whole} {above}/{below}";
            }
            return size.ToString("0.###", CultureInfo.InvariantCulture);
        }

        [GeneratedRegex(@"\s*(?:mm|in|inch|inches|"")\.?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex UnitPattern();

        [GeneratedRegex(@"^(?:[0-9]{1,5}(?:[.,][0-9]{0,6})?|[.,][0-9]{1,6})$")]
        private static partial Regex DecimalPattern();

        // With or without a sign between the thousands.
        [GeneratedRegex(@"^(?:[0-9]{1,6}|[0-9]{1,3}[.,\s'\u2019][0-9]{3})$")]
        private static partial Regex CountPattern();

        [GeneratedRegex(@"^(?:([0-9]{1,4})\s+)?([0-9]{1,4})\s?/\s?([0-9]{1,4})$")]
        private static partial Regex FractionPattern();
    }
}
