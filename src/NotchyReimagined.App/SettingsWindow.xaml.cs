using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace NotchyReimagined;

/// <summary>
/// Settings UI. Edits a working copy of <see cref="Settings"/>; Save writes it back
/// through <see cref="App.ApplySettings"/> so the island, watcher and startup
/// registration update live.
/// </summary>
public partial class SettingsWindow : Window
{
    private readonly App _app;
    private readonly Settings _draft;

    public SettingsWindow(App app)
    {
        InitializeComponent();
        _app = app;
        _draft = Clone(App.Settings);

        WidthSlider.Value = _draft.IslandWidth;
        HeightSlider.Value = _draft.IslandHeight;
        RadiusSlider.Value = _draft.CornerRadius;
        OpacitySlider.Value = _draft.Opacity;
        OffsetSlider.Value = _draft.OffsetTop;
        AnimationSlider.Value = _draft.AnimationMs;
        SelectByTag(AnimationStyleCombo, _draft.AnimationStyle);
        SelectByTag(PositionCombo, _draft.Position);
        PrimaryOnlyCheck.IsChecked = _draft.PrimaryMonitorOnly;
        HideFullscreenCheck.IsChecked = _draft.HideOnFullscreen;

        AutoHideSlider.Value = _draft.AutoHideSeconds;
        PreviewSlider.Value = _draft.NotificationPreviewSeconds;
        StartWithWindowsCheck.IsChecked = _draft.StartWithWindows;
        MinimizeToTrayCheck.IsChecked = _draft.MinimizeToTray;

        ShowMediaCheck.IsChecked = _draft.ShowMedia;
        ShowBatteryCheck.IsChecked = _draft.ShowBattery;
        ShowClockCheck.IsChecked = _draft.ShowClock;
        ShowClipboardCheck.IsChecked = _draft.ShowClipboard;
        PlaySoundCheck.IsChecked = _draft.PlaySound;

        ShowWeatherCheck.IsChecked = _draft.ShowWeather;
        WeatherAutoCheck.IsChecked = _draft.WeatherAuto;
        WeatherCityBox.Text = _draft.WeatherCity;
        WeatherLatBox.Text = _draft.WeatherLat.ToString(System.Globalization.CultureInfo.InvariantCulture);
        WeatherLonBox.Text = _draft.WeatherLon.ToString(System.Globalization.CultureInfo.InvariantCulture);

        FocusMinutesSlider.Value = _draft.FocusMinutes;
        BreakMinutesSlider.Value = _draft.BreakMinutes;
        FocusQuietCheck.IsChecked = _draft.FocusQuiet;

        ClipboardHistoryCheck.IsChecked = _draft.ClipboardHistoryEnabled;
        ClipboardMaxSlider.Value = _draft.ClipboardMaxItems;

        BatteryAlertsCheck.IsChecked = _draft.BatteryAlerts;
        BatteryLowSlider.Value = _draft.BatteryLowPercent;
        VolumePeekCheck.IsChecked = _draft.VolumePeek;
        NotifyQuietCheck.IsChecked = _draft.NotifyQuiet;

        ShowLyricsCheck.IsChecked = _draft.ShowLyrics;
        ShowCalendarCheck.IsChecked = _draft.ShowCalendar;
        CalendarRefreshSlider.Value = _draft.CalendarRefreshMinutes;
        CalendarUrlsBox.Text = string.Join(Environment.NewLine, _draft.CalendarUrls);
        GlobalHotkeysCheck.IsChecked = _draft.GlobalHotkeys;
        HotkeyToggleBox.Text = _draft.HotkeyToggleIsland;
        HotkeyPlayPauseBox.Text = _draft.HotkeyPlayPause;
        HotkeyNextBox.Text = _draft.HotkeyNext;
        HotkeyPrevBox.Text = _draft.HotkeyPrev;
        CheckUpdatesCheck.IsChecked = _draft.CheckUpdates;
        ScreenshotHotkeyBox.Text = _draft.ScreenshotHotkey;

        SelectByTag(SuppressionCombo, _draft.Suppression);
        ClearCentreCheck.IsChecked = _draft.ClearCentreOnStart;
        PollSlider.Value = _draft.NotificationPollMs;
        IgnoredAppsBox.Text = string.Join(Environment.NewLine, _draft.IgnoredApps);

        HistoryList.ItemsSource = _app.History;
        ClearHistoryButton.Click += (_, _) => _app.History.Clear();

        CancelButton.Click += (_, _) => Close();
        SaveButton.Click += (_, _) =>
        {
            ReadBack();
            App.Settings.IslandWidth = _draft.IslandWidth;
            App.Settings.IslandHeight = _draft.IslandHeight;
            App.Settings.CornerRadius = _draft.CornerRadius;
            App.Settings.Opacity = _draft.Opacity;
            App.Settings.OffsetTop = _draft.OffsetTop;
            App.Settings.AnimationMs = _draft.AnimationMs;
            App.Settings.AnimationStyle = _draft.AnimationStyle;
            App.Settings.Position = _draft.Position;
            App.Settings.PrimaryMonitorOnly = _draft.PrimaryMonitorOnly;
            App.Settings.HideOnFullscreen = _draft.HideOnFullscreen;
            App.Settings.AutoHideSeconds = _draft.AutoHideSeconds;
            App.Settings.NotificationPreviewSeconds = _draft.NotificationPreviewSeconds;
            App.Settings.StartWithWindows = _draft.StartWithWindows;
            App.Settings.MinimizeToTray = _draft.MinimizeToTray;
            App.Settings.ShowMedia = _draft.ShowMedia;
            App.Settings.ShowBattery = _draft.ShowBattery;
            App.Settings.ShowClock = _draft.ShowClock;
            App.Settings.ShowClipboard = _draft.ShowClipboard;
            App.Settings.PlaySound = _draft.PlaySound;
            App.Settings.ShowWeather = _draft.ShowWeather;
            App.Settings.WeatherAuto = _draft.WeatherAuto;
            App.Settings.WeatherCity = _draft.WeatherCity;
            App.Settings.WeatherLat = _draft.WeatherLat;
            App.Settings.WeatherLon = _draft.WeatherLon;
            App.Settings.FocusMinutes = _draft.FocusMinutes;
            App.Settings.BreakMinutes = _draft.BreakMinutes;
            App.Settings.FocusQuiet = _draft.FocusQuiet;
            App.Settings.ClipboardHistoryEnabled = _draft.ClipboardHistoryEnabled;
            App.Settings.ClipboardMaxItems = _draft.ClipboardMaxItems;
            App.Settings.BatteryAlerts = _draft.BatteryAlerts;
            App.Settings.BatteryLowPercent = _draft.BatteryLowPercent;
            App.Settings.VolumePeek = _draft.VolumePeek;
            App.Settings.NotifyQuiet = _draft.NotifyQuiet;
            App.Settings.ShowLyrics = _draft.ShowLyrics;
            App.Settings.ShowCalendar = _draft.ShowCalendar;
            App.Settings.CalendarRefreshMinutes = _draft.CalendarRefreshMinutes;
            App.Settings.CalendarUrls = _draft.CalendarUrls;
            App.Settings.GlobalHotkeys = _draft.GlobalHotkeys;
            App.Settings.HotkeyToggleIsland = _draft.HotkeyToggleIsland;
            App.Settings.HotkeyPlayPause = _draft.HotkeyPlayPause;
            App.Settings.HotkeyNext = _draft.HotkeyNext;
            App.Settings.HotkeyPrev = _draft.HotkeyPrev;
            App.Settings.CheckUpdates = _draft.CheckUpdates;
            App.Settings.ScreenshotHotkey = _draft.ScreenshotHotkey;
            App.Settings.Suppression = _draft.Suppression;
            App.Settings.ClearCentreOnStart = _draft.ClearCentreOnStart;
            App.Settings.NotificationPollMs = _draft.NotificationPollMs;
            App.Settings.IgnoredApps = _draft.IgnoredApps;
            _app.ApplySettings();
            Close();
        };
    }

    private void ReadBack()
    {
        _draft.IslandWidth = WidthSlider.Value;
        _draft.IslandHeight = HeightSlider.Value;
        _draft.CornerRadius = RadiusSlider.Value;
        _draft.Opacity = OpacitySlider.Value;
        _draft.OffsetTop = OffsetSlider.Value;
        _draft.AnimationMs = (int)Math.Round(AnimationSlider.Value);
        _draft.AnimationStyle = SelectedTag(AnimationStyleCombo) ?? "spring";
        _draft.Position = SelectedTag(PositionCombo) ?? "center";
        _draft.PrimaryMonitorOnly = PrimaryOnlyCheck.IsChecked == true;
        _draft.HideOnFullscreen = HideFullscreenCheck.IsChecked == true;

        _draft.AutoHideSeconds = (int)Math.Round(AutoHideSlider.Value);
        _draft.NotificationPreviewSeconds = (int)Math.Round(PreviewSlider.Value);
        _draft.StartWithWindows = StartWithWindowsCheck.IsChecked == true;
        _draft.MinimizeToTray = MinimizeToTrayCheck.IsChecked == true;

        _draft.ShowMedia = ShowMediaCheck.IsChecked == true;
        _draft.ShowBattery = ShowBatteryCheck.IsChecked == true;
        _draft.ShowClock = ShowClockCheck.IsChecked == true;
        _draft.ShowClipboard = ShowClipboardCheck.IsChecked == true;
        _draft.PlaySound = PlaySoundCheck.IsChecked == true;

        _draft.ShowWeather = ShowWeatherCheck.IsChecked == true;
        _draft.WeatherAuto = WeatherAutoCheck.IsChecked == true;
        _draft.WeatherCity = WeatherCityBox.Text.Trim();
        _draft.WeatherLat = ParseDouble(WeatherLatBox.Text);
        _draft.WeatherLon = ParseDouble(WeatherLonBox.Text);

        _draft.FocusMinutes = (int)Math.Round(FocusMinutesSlider.Value);
        _draft.BreakMinutes = (int)Math.Round(BreakMinutesSlider.Value);
        _draft.FocusQuiet = FocusQuietCheck.IsChecked == true;

        _draft.ClipboardHistoryEnabled = ClipboardHistoryCheck.IsChecked == true;
        _draft.ClipboardMaxItems = (int)Math.Round(ClipboardMaxSlider.Value);

        _draft.BatteryAlerts = BatteryAlertsCheck.IsChecked == true;
        _draft.BatteryLowPercent = (int)Math.Round(BatteryLowSlider.Value);
        _draft.VolumePeek = VolumePeekCheck.IsChecked == true;
        _draft.NotifyQuiet = NotifyQuietCheck.IsChecked == true;

        _draft.ShowLyrics = ShowLyricsCheck.IsChecked == true;
        _draft.ShowCalendar = ShowCalendarCheck.IsChecked == true;
        _draft.CalendarRefreshMinutes = (int)Math.Round(CalendarRefreshSlider.Value);
        _draft.CalendarUrls = CalendarUrlsBox.Text
            .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(s => s.Trim())
            .Where(s => s.Length > 0)
            .ToList();
        _draft.GlobalHotkeys = GlobalHotkeysCheck.IsChecked == true;
        _draft.HotkeyToggleIsland = HotkeyToggleBox.Text.Trim();
        _draft.HotkeyPlayPause = HotkeyPlayPauseBox.Text.Trim();
        _draft.HotkeyNext = HotkeyNextBox.Text.Trim();
        _draft.HotkeyPrev = HotkeyPrevBox.Text.Trim();
        _draft.CheckUpdates = CheckUpdatesCheck.IsChecked == true;
        _draft.ScreenshotHotkey = ScreenshotHotkeyBox.Text.Trim();

        _draft.Suppression = SelectedTag(SuppressionCombo) ?? "delayed";
        _draft.ClearCentreOnStart = ClearCentreCheck.IsChecked == true;
        _draft.NotificationPollMs = (int)Math.Round(PollSlider.Value);
        _draft.IgnoredApps = IgnoredAppsBox.Text
            .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(s => s.Trim())
            .Where(s => s.Length > 0)
            .ToList();
    }

    private static double ParseDouble(string text) =>
        double.TryParse(text, System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : 0;

    private static string? SelectedTag(ComboBox combo) =>
        (combo.SelectedItem as ComboBoxItem)?.Tag as string;

    private static void SelectByTag(ComboBox combo, string tag)
    {
        foreach (var item in combo.Items.OfType<ComboBoxItem>())
            if ((item.Tag as string) == tag) { combo.SelectedItem = item; return; }
        if (combo.Items.Count > 0) combo.SelectedIndex = 0;
    }

    /// <summary>Deep copy via JSON round-trip (Settings is a plain data type).</summary>
    private static Settings Clone(Settings s)
    {
        var json = System.Text.Json.JsonSerializer.Serialize(s);
        return System.Text.Json.JsonSerializer.Deserialize<Settings>(json) ?? new Settings();
    }
}
