using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NotchyReimagined;

/// <summary>
/// Application settings, persisted as JSON in %AppData%\NotchyReimagined\settings.json.
/// All properties are plain data so the type is unit-testable without WPF beyond
/// the few helpers that need it (they are kept pure where possible).
/// </summary>
public sealed class Settings
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    /// <summary>Folder holding settings, logs and cached notification images.</summary>
    public static string Folder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "NotchyReimagined");

    public static string FilePath => Path.Combine(Folder, "settings.json");

    // ---- Island behaviour -------------------------------------------------

    /// <summary>Base compact width (DIPs) of the island pill.</summary>
    public double IslandWidth { get; set; } = 340;

    /// <summary>Compact height (DIPs) of the island pill.</summary>
    public double IslandHeight { get; set; } = 44;

    /// <summary>Distance (DIPs) from the top edge of the screen.</summary>
    public double OffsetTop { get; set; } = 10;

    /// <summary>Corner radius (DIPs) of the pill.</summary>
    public double CornerRadius { get; set; } = 22;

    /// <summary>Background opacity 0..1.</summary>
    public double Opacity { get; set; } = 0.92;

    /// <summary>Animation duration (ms) for expand/collapse.</summary>
    public int AnimationMs { get; set; } = 380;

    /// <summary>"spring" (damped overshoot) or "smooth" (ease in-out).</summary>
    public string AnimationStyle { get; set; } = "spring";

    /// <summary>Seconds the expanded island stays before auto-collapsing (0 = never).</summary>
    public int AutoHideSeconds { get; set; } = 8;

    /// <summary>Seconds a notification preview stays expanded (0 = use AutoHideSeconds).</summary>
    public int NotificationPreviewSeconds { get; set; } = 12;

    /// <summary>Horizontal anchor: "center", "left" or "right".</summary>
    public string Position { get; set; } = "center";

    /// <summary>True = always on the primary monitor; false = follow the active window.</summary>
    public bool PrimaryMonitorOnly { get; set; } = true;

    /// <summary>Hide the island while a fullscreen app covers the target monitor.</summary>
    public bool HideOnFullscreen { get; set; } = true;

    // ---- Features ----------------------------------------------------------

    public bool ShowMedia { get; set; } = true;
    public bool ShowBattery { get; set; } = true;
    public bool ShowClock { get; set; } = true;
    public bool ShowClipboard { get; set; } = true;

    // ---- Weather -----------------------------------------------------------

    public bool ShowWeather { get; set; }
    public bool WeatherAuto { get; set; } = true;
    public string WeatherCity { get; set; } = "";
    public double WeatherLat { get; set; }
    public double WeatherLon { get; set; }

    // ---- Focus timer -------------------------------------------------------

    public int FocusMinutes { get; set; } = 25;
    public int BreakMinutes { get; set; } = 5;

    /// <summary>Turn on Do Not Disturb while a focus session is running.</summary>
    public bool FocusQuiet { get; set; } = true;

    // ---- Clipboard history -------------------------------------------------

    public bool ClipboardHistoryEnabled { get; set; } = true;
    public int ClipboardMaxItems { get; set; } = 50;

    // ---- Alerts / quiet ----------------------------------------------------

    public bool BatteryAlerts { get; set; } = true;
    public int BatteryLowPercent { get; set; } = 20;

    /// <summary>Do Not Disturb: notifications go to history only (no peek, no sound) and Windows banners are silenced.</summary>
    public bool NotifyQuiet { get; set; }

    /// <summary>Peek a volume card on the island when the volume changes.</summary>
    public bool VolumePeek { get; set; } = true;

    /// <summary>Poll interval (ms) for the notification centre. Unpacked apps don't
    /// raise NotificationChanged, so we diff the list instead.</summary>
    public int NotificationPollMs { get; set; } = 1500;

    /// <summary>How notifications are handled: "keep" (leave in the Windows centre),
    /// "remove" (take over immediately), "delayed" (let the native banner finish, then remove).</summary>
    public string Suppression { get; set; } = "delayed";

    /// <summary>Import pre-existing centre notifications into history on start.</summary>
    public bool ClearCentreOnStart { get; set; }

    /// <summary>App names / AUMIDs to leave with Windows (substring, case-insensitive).</summary>
    public List<string> IgnoredApps { get; set; } = new();

    /// <summary>Maximum entries kept in the in-memory notification history.</summary>
    public int HistoryMax { get; set; } = 200;

    /// <summary>Play a sound when a notification arrives.</summary>
    public bool PlaySound { get; set; } = true;

    /// <summary>Custom WAV path for the notification sound (empty = Windows default).</summary>
    public string SoundFile { get; set; } = "";

    // ---- Lyrics / calendar / hotkeys / updates (Milestone 10) -------------

    /// <summary>Show the current synced lyric line on the media card (LRCLIB).</summary>
    public bool ShowLyrics { get; set; } = true;

    /// <summary>Show upcoming calendar events (public ICS feeds) on the island.</summary>
    public bool ShowCalendar { get; set; }

    /// <summary>Public ICS feed URLs (https only).</summary>
    public List<string> CalendarUrls { get; set; } = new();

    /// <summary>Minutes between calendar feed refreshes.</summary>
    public int CalendarRefreshMinutes { get; set; } = 60;

    /// <summary>Register the global hotkeys below.</summary>
    public bool GlobalHotkeys { get; set; } = true;
    public string HotkeyToggleIsland { get; set; } = "Ctrl+Alt+N";
    public string HotkeyPlayPause { get; set; } = "Ctrl+Alt+Space";
    public string HotkeyNext { get; set; } = "Ctrl+Alt+Right";
    public string HotkeyPrev { get; set; } = "Ctrl+Alt+Left";

    /// <summary>Check GitHub releases for a newer version on startup.</summary>
    public bool CheckUpdates { get; set; } = true;

    /// <summary>Hotkey that copies a screenshot of the primary monitor to the clipboard (empty = off).</summary>
    public string ScreenshotHotkey { get; set; } = "Ctrl+Alt+S";

    /// <summary>Start with Windows (HKCU Run key).</summary>
    public bool StartWithWindows { get; set; }

    /// <summary>Keep the process alive in the tray when the island is hidden.</summary>
    public bool MinimizeToTray { get; set; } = true;

    // ---- JSON --------------------------------------------------------------

    [JsonIgnore]
    public bool IsSuppressionRemove => Suppression == "remove";

    /// <summary>True when the user picked a weather place by hand (city name + coordinates).</summary>
    [JsonIgnore]
    public bool HasManualWeatherPlace => !string.IsNullOrWhiteSpace(WeatherCity);

    public static Settings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var json = File.ReadAllText(FilePath);
                if (!string.IsNullOrWhiteSpace(json))
                {
                    var loaded = JsonSerializer.Deserialize<Settings>(json, JsonOptions);
                    if (loaded != null) return loaded;
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex);
        }
        return new Settings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(this, JsonOptions));
            File.Move(tmp, FilePath, overwrite: true);
        }
        catch (Exception ex)
        {
            Log.Error(ex);
        }
    }

    /// <summary>Clamp every value into its sane range. Pure — unit tested.</summary>
    public void Normalize()
    {
        IslandWidth = Math.Clamp(IslandWidth, 160, 900);
        IslandHeight = Math.Clamp(IslandHeight, 28, 160);
        OffsetTop = Math.Clamp(OffsetTop, 0, 120);
        CornerRadius = Math.Clamp(CornerRadius, 4, 60);
        Opacity = Math.Clamp(Opacity, 0.25, 1.0);
        AnimationMs = Math.Clamp(AnimationMs, 100, 1500);
        AutoHideSeconds = Math.Clamp(AutoHideSeconds, 0, 120);
        NotificationPreviewSeconds = Math.Clamp(NotificationPreviewSeconds, 0, 120);
        NotificationPollMs = Math.Clamp(NotificationPollMs, 250, 10000);
        HistoryMax = Math.Clamp(HistoryMax, 10, 5000);
        if (AnimationStyle is not ("spring" or "smooth")) AnimationStyle = "spring";
        if (Position is not ("center" or "left" or "right")) Position = "center";
        if (Suppression is not ("keep" or "remove" or "delayed")) Suppression = "delayed";
        IgnoredApps ??= new List<string>();
        FocusMinutes = Math.Clamp(FocusMinutes, 1, 180);
        BreakMinutes = Math.Clamp(BreakMinutes, 1, 60);
        ClipboardMaxItems = Math.Clamp(ClipboardMaxItems, 0, 500);
        BatteryLowPercent = Math.Clamp(BatteryLowPercent, 1, 99);
        WeatherLat = Math.Clamp(WeatherLat, -90, 90);
        WeatherLon = Math.Clamp(WeatherLon, -180, 180);
        WeatherCity ??= "";
        CalendarRefreshMinutes = Math.Clamp(CalendarRefreshMinutes, 5, 1440);
        CalendarUrls ??= new List<string>();
        CalendarUrls = CalendarUrls
            .Where(u => !string.IsNullOrWhiteSpace(u) && u.Trim().StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            .Select(u => u.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(10)
            .ToList();
        HotkeyToggleIsland = HotkeyParser.IsValid(HotkeyToggleIsland) ? HotkeyToggleIsland : "Ctrl+Alt+N";
        HotkeyPlayPause = HotkeyParser.IsValid(HotkeyPlayPause) ? HotkeyPlayPause : "Ctrl+Alt+Space";
        HotkeyNext = HotkeyParser.IsValid(HotkeyNext) ? HotkeyNext : "Ctrl+Alt+Right";
        HotkeyPrev = HotkeyParser.IsValid(HotkeyPrev) ? HotkeyPrev : "Ctrl+Alt+Left";
        ScreenshotHotkey = string.IsNullOrWhiteSpace(ScreenshotHotkey) || HotkeyParser.IsValid(ScreenshotHotkey)
            ? ScreenshotHotkey?.Trim() ?? ""
            : "Ctrl+Alt+S";
    }
}
