using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.UI.Xaml;

namespace LabelMakerPro
{
    public enum SheetTab
    {
        A4,
        Letter,
        Own,
    }

    /// <summary>What the settings file has in it. Null: the user has not chosen yet.</summary>
    public sealed record SettingsData
    {
        /// <summary>Default is the theme of Windows.</summary>
        public ElementTheme? Theme { get; set; }

        /// <summary>For My own size.</summary>
        public bool? Inches { get; set; }

        /// <summary>Which of the three choices was open in the Sheet step.</summary>
        public SheetTab? Tab { get; set; }

        /// <summary>The Id of the last sheet.</summary>
        public string? Sheet { get; set; }

        /// <summary>See WindowPlacement.</summary>
        public string? Window { get; set; }

        public List<OwnSize> OwnSizes { get; set; } = [];

        /// <summary>The corrections for the printer, by the Id of the sheet. Use <see cref="SheetMove"/>.</summary>
        public Dictionary<string, SheetMove>? Moves { get; set; }

        /// <summary>The size correction for the printer. Null: it is off. Use <see cref="LabelMakerPro.PrintSize"/>.</summary>
        public double? PrintSize { get; set; }

        /// <summary>The user has chosen "Don't show this again". Use <see cref="PrintReminder"/>.</summary>
        public bool HidePrintReminder { get; set; }

        /// <summary>See <see cref="LabelMakerPro.FinishedJobs"/>.</summary>
        public int FinishedJobs { get; set; }

        /// <summary>All labels of the finished jobs.</summary>
        public int LabelsMade { get; set; }

        /// <summary>Null until the rating card was shown. Use <see cref="RatingRules"/>.</summary>
        public RatingData? Rating { get; set; }
    }

    /// <summary>
    /// The settings file, "settings.json" beside the crash log. Nothing here throws. If the file is damaged, it is kept
    /// as "settings.damaged.json" and the app starts without settings.
    /// </summary>
    public static class AppSettings
    {
        private static readonly JsonSerializerOptions Options = new()
        {
            WriteIndented = true,
            Converters = { new JsonStringEnumConverter() },
        };

        private static string FilePath => Path.Combine(Path.GetDirectoryName(CrashLog.FilePath)!, "settings.json");

        public static SettingsData Values { get; private set; } = Load() ?? new();

        /// <summary>Changes something and saves it at once.</summary>
        /// <param name="change">Gets the newest settings: the app can be open twice, and one must not undo the other.</param>
        /// <returns>False if it could not be saved. Then it counts until the app closes.</returns>
        public static bool Change(Action<SettingsData> change)
        {
            if (Load() is not { } newest)
            {
                change(Values);
                return false;
            }

            change(newest);
            Values = newest;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                // First beside it: if the PC stops now, the old file is still whole.
                var half = FilePath + ".new";
                File.WriteAllText(half, JsonSerializer.Serialize(newest, Options));
                File.Move(half, FilePath, overwrite: true);
                return true;
            }
            catch (Exception ex)
            {
                CrashLog.Write(ex, "Save settings", withMessage: false);
                return false;
            }
        }

        /// <returns>Null if there is a file that Windows doesn't let us read now. Then it must not be overwritten.</returns>
        private static SettingsData? Load()
        {
            string text;
            try
            {
                if (!File.Exists(FilePath)) return new();
                text = File.ReadAllText(FilePath);
            }
            catch (Exception ex)
            {
                CrashLog.Write(ex, "Read settings", withMessage: false);
                return null;
            }

            try
            {
                var data = JsonSerializer.Deserialize<SettingsData>(text, Options) ?? throw new JsonException();
                if (data.OwnSizes is null || data.OwnSizes.Any(size => size is not { IsRight: true })
                    || data.OwnSizes.DistinctBy(size => size.Id).Count() < data.OwnSizes.Count)
                {
                    if (!KeepCopy()) return null;
                    data.OwnSizes = [.. (data.OwnSizes ?? []).Where(size => size is { IsRight: true }).DistinctBy(size => size.Id)];
                    // Otherwise every start would make the copy again, over the first one.
                    File.WriteAllText(FilePath, JsonSerializer.Serialize(data, Options));
                }
                return data;
            }
            catch (Exception)
            {
                // Not in the crash log: the app deals with it, and the copy says more.
                if (!KeepCopy()) return null;
                try
                {
                    File.Delete(FilePath);
                }
                catch (Exception ex)
                {
                    CrashLog.Write(ex, "Damaged settings", withMessage: false);
                }
                return new();
            }
        }

        private static bool KeepCopy()
        {
            try
            {
                File.Copy(FilePath, Path.ChangeExtension(FilePath, ".damaged.json"), overwrite: true);
                return true;
            }
            catch (Exception ex)
            {
                CrashLog.Write(ex, "Copy damaged settings", withMessage: false);
                return false;
            }
        }
    }
}
