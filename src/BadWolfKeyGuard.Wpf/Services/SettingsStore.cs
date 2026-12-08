using System.Text.Json;
using System.Security;
using BadWolfKeyGuard.Core;

namespace BadWolfKeyGuard.Wpf.Services;

internal sealed record AppSettings
{
    public bool DarkTheme { get; init; }
    public int IntervalMilliseconds { get; init; } = DebounceSettings.DefaultIntervalMilliseconds;
    public int AlphanumericIntervalMilliseconds { get; init; } = DebounceSettings.DefaultAlphanumericIntervalMilliseconds;
    public int LayoutShortcutCount { get; init; }
    public LayoutDigitSource LayoutShortcutSource { get; init; } = LayoutDigitSource.TopRow;
    public bool CloseToTray { get; init; } = true;
    public bool MinimizeToTray { get; init; } = true;
}

internal static class SettingsStore
{
    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "BadWolfKeyGuard", "settings.json");

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static AppSettings Load(out string? error)
    {
        error = null;
        try
        {
            if (!File.Exists(SettingsPath))
                return new AppSettings();

            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(SettingsPath), Options)
                ?? new AppSettings();
            return settings with
            {
                IntervalMilliseconds = Math.Clamp(settings.IntervalMilliseconds, 0,
                    DebounceSettings.MaximumIntervalMilliseconds),
                AlphanumericIntervalMilliseconds = Math.Clamp(settings.AlphanumericIntervalMilliseconds, 0,
                    DebounceSettings.MaximumIntervalMilliseconds),
                LayoutShortcutCount = Math.Clamp(settings.LayoutShortcutCount, 0, 9),
                LayoutShortcutSource = LayoutShortcutRouter.NormalizeSource(settings.LayoutShortcutSource)
            };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or SecurityException)
        {
            error = $"Settings could not be loaded: {ex.Message}";
            return new AppSettings();
        }
    }

    public static string? Save(AppSettings settings)
    {
        string temporary = SettingsPath + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
            File.WriteAllText(temporary, JsonSerializer.Serialize(settings, Options));
            File.Move(temporary, SettingsPath, overwrite: true);
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            try { File.Delete(temporary); } catch { }
            return $"Settings could not be saved: {ex.Message}";
        }
    }
}
