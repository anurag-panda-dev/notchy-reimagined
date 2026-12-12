using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace NotchyReimagined;

/// <summary>
/// Application object: owns settings, services, the island, the tray icon and the
/// settings window. Notifications flow watcher → history → island.
/// </summary>
public partial class App : Application
{
    public static Settings Settings { get; private set; } = new();

    private IslandWindow? _island;
    private TrayIcon? _tray;
    private SettingsWindow? _settingsWindow;
    private NotificationWatcher? _watcher;
    private SystemMonitor? _monitor;
    private MediaService? _media;
    private WeatherService? _weather;
    private FocusTimer? _focus;
    private ClipboardHistory? _clipboard;
    private LyricsService? _lyrics;
    private CalendarService? _calendar;
    private UpdateChecker? _updates;
    private GlobalHotkeys? _hotkeys;
    private DispatcherTimer? _focusTick;
    private DispatcherTimer? _weatherTick;
    private DispatcherTimer? _calendarTick;
    private int? _lastBatteryPercent;
    private bool _lastBatteryCharging;
    private string _ownClipboardCopy = "";
    private string _lyricsForKey = "";
    private readonly HashSet<string> _alertedEvents = new(StringComparer.OrdinalIgnoreCase);
    private bool _updateNotified;
    private EventWaitHandle? _expandSignal;
    private Thread? _signalThread;
    private volatile bool _signalRunning = true;

    /// <summary>Recent notifications, newest first (bound by the settings/history UI).</summary>
    public ObservableCollection<NotificationItem> History { get; } = new();

    public App()
    {
        Settings = Settings.Load();
        Settings.Normalize();
        DispatcherUnhandledException += (_, e) =>
        {
            Log.Error(e.Exception);
            e.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception ex) Log.Error(ex);
        };
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        _expandSignal = Program.CreateExpandSignal();
        _signalThread = new Thread(() =>
        {
            while (_signalRunning)
            {
                try
                {
                    if (_expandSignal.WaitOne(500)) Dispatcher.Invoke(() => _island?.Expand());
                }
                catch { break; }
            }
        }) { IsBackground = true, Name = "ExpandSignal" };
        _signalThread.Start();

        _media = new MediaService(Dispatcher);
        _island = new IslandWindow(_media);
        _island.Show();

        _clipboard = new ClipboardHistory(maxItems: Settings.ClipboardMaxItems);
        _clipboard.Load();
        _clipboard.Changed += () => _island?.RefreshClipboardCard();

        _focus = new FocusTimer(focusMinutes: Settings.FocusMinutes, breakMinutes: Settings.BreakMinutes);
        _focus.Finished += mode =>
        {
            SyncQuietMode();
            _island?.RefreshFocusCard();
            _island?.RefreshCompact();
            if (mode == FocusMode.Focus)
            {
                var item = NotificationItem.Internal("Focus session complete", "Time for a break.");
                AddToHistory(item);
                if (!Settings.NotifyQuiet)
                {
                    if (Settings.PlaySound) Native.PlayNotificationSound(Settings.SoundFile);
                    _island?.ShowNotification(item);
                }
            }
        };
        _focusTick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _focusTick.Tick += (_, _) =>
        {
            _focus?.Tick();
            _island?.RefreshFocusCard();
            if (_focus is { Running: true }) _island?.RefreshCompact();
        };
        _focusTick.Start();

        _weather = new WeatherService();
        _weather.Changed += () => Dispatcher.InvokeAsync(() =>
        {
            _island?.RefreshWeatherCard();
            _island?.RefreshCompact();
        });
        _weatherTick = new DispatcherTimer { Interval = TimeSpan.FromMinutes(30) };
        _weatherTick.Tick += async (_, _) =>
        {
            if (Settings.ShowWeather) await RefreshWeatherAsync();
        };
        _weatherTick.Start();
        if (Settings.ShowWeather) _ = RefreshWeatherAsync();

        _lyrics = new LyricsService();
        _lyrics.Changed += () => Dispatcher.InvokeAsync(() => _island?.RefreshLyrics());
        _media.MediaChanged += OnMediaChangedForLyrics;

        _calendar = new CalendarService();
        _calendar.Changed += () => Dispatcher.InvokeAsync(() =>
        {
            _island?.RefreshCalendarCard();
            _island?.RefreshCompact();
            AlertUpcomingEvents();
        });
        _calendarTick = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        _calendarTick.Tick += async (_, _) =>
        {
            if (Settings.ShowCalendar) await RefreshCalendarAsync();
            AlertUpcomingEvents();
        };
        _calendarTick.Start();
        if (Settings.ShowCalendar) _ = RefreshCalendarAsync();

        _updates = new UpdateChecker();
        _updates.UpdateAvailable += (version, url) => Dispatcher.InvokeAsync(() =>
        {
            if (_updateNotified) return;
            _updateNotified = true;
            var item = NotificationItem.Internal($"Notchy Reimagined {version} is available",
                "Click to open the release page.");
            item = new NotificationItem
            {
                AppId = item.AppId, AppName = item.AppName, Title = item.Title, Body = item.Body,
                Time = item.Time,
            };
            AddToHistory(item);
            if (!Settings.NotifyQuiet)
            {
                if (Settings.PlaySound) Native.PlayNotificationSound(Settings.SoundFile);
                _island?.ShowNotification(item);
                _island?.SetPendingOpenUrl(url);
            }
        });
        if (Settings.CheckUpdates) _ = CheckForUpdatesAsync();

        _hotkeys = new GlobalHotkeys();
        _hotkeys.Pressed += OnHotkeyPressed;
        _hotkeys.Apply(Settings);

        _monitor = new SystemMonitor(Dispatcher);
        _monitor.Changed += _ => _island.RefreshCompact();
        _monitor.ClipboardChanged += OnClipboardCopied;
        _monitor.VolumeChanged += (vol, muted) =>
        {
            if (Settings.VolumePeek) _island?.ShowVolume(vol, muted);
        };
        _monitor.BatteryChanged += OnBatteryChanged;
        _monitor.Start();

        _tray = new TrayIcon(this);
        _tray.Show();

        _ = InitMediaAsync();
        _ = InitNotificationsAsync();
    }

    private async Task InitMediaAsync()
    {
        if (_media != null) await _media.InitAsync();
        _island?.RefreshCompact();
    }

    private async Task InitNotificationsAsync()
    {
        if (!NotificationWatcher.IsSupported)
        {
            Log.Info("UserNotificationListener API not present on this Windows version.");
            return;
        }
        _watcher = new NotificationWatcher();
        _watcher.NotificationArrived += OnNotificationArrived;
        bool allowed = _watcher.HasAccess() || await _watcher.RequestAccessAsync();
        if (!allowed)
        {
            Log.Info("Notification access denied by the user; island still runs for media/system info.");
            return;
        }
        _watcher.Start(Settings);
    }

    private void OnNotificationArrived(NotificationItem item)
    {
        AddToHistory(item);
        if (item.Imported) return; // history only
        if (Settings.NotifyQuiet) return; // DND: history only, no peek, no sound
        if (Settings.PlaySound) Native.PlayNotificationSound(Settings.SoundFile);
        _island?.ShowNotification(item);
    }

    private void OnClipboardCopied(string text)
    {
        if (text == _ownClipboardCopy) { _ownClipboardCopy = ""; return; } // re-copy from our own history
        if (Settings.ClipboardHistoryEnabled)
            _clipboard?.Add(text);
        if (!Settings.ShowClipboard || Settings.NotifyQuiet) return;
        var item = NotificationItem.Internal("Copied to clipboard", Preview(text));
        AddToHistory(item);
        _island?.ShowNotification(item);
    }

    private void OnBatteryChanged(int? percent, bool charging)
    {
        var prevPercent = _lastBatteryPercent;
        var prevCharging = _lastBatteryCharging;
        _lastBatteryPercent = percent;
        _lastBatteryCharging = charging;
        if (!Settings.BatteryAlerts || percent == null) return;

        string? message = null;
        if (BatteryAlertLogic.CrossedLow(prevPercent, percent, charging, Settings.BatteryLowPercent))
            message = $"Battery is at {percent}% — plug in soon.";
        else if (BatteryAlertLogic.BecameCharging(prevCharging, charging))
            message = $"Charging — {percent}%.";
        else if (BatteryAlertLogic.BecameFull(charging, prevPercent, percent))
            message = "Battery fully charged.";

        if (message == null) return;
        var item = NotificationItem.Internal("Battery", message);
        AddToHistory(item);
        if (Settings.NotifyQuiet) return;
        if (Settings.PlaySound) Native.PlayNotificationSound(Settings.SoundFile);
        _island?.ShowNotification(item);
    }

    private async Task RefreshWeatherAsync()
    {
        if (_weather == null) return;
        await _weather.RefreshAsync(Settings);
    }

    private async Task RefreshCalendarAsync(bool force = false)
    {
        if (_calendar == null) return;
        await _calendar.RefreshAsync(Settings, force);
    }

    private async Task CheckForUpdatesAsync()
    {
        if (_updates == null) return;
        string version = typeof(App).Assembly.GetName().Version?.ToString() ?? "1.0.0";
        await _updates.CheckAsync(version);
    }

    /// <summary>Manual update check from the tray (always notifies when a newer release exists).</summary>
    public async Task CheckForUpdatesManualAsync()
    {
        _updateNotified = false;
        await CheckForUpdatesAsync();
        if (!_updateNotified)
        {
            var item = NotificationItem.Internal("Notchy Reimagined", "You're up to date.");
            AddToHistory(item);
            _island?.ShowNotification(item);
        }
    }

    private void OnMediaChangedForLyrics()
    {
        if (_media == null || _lyrics == null) return;
        if (!Settings.ShowLyrics || string.IsNullOrWhiteSpace(_media.Title))
        {
            _island?.RefreshLyrics();
            return;
        }
        string key = LyricsService.KeyFor(_media.Title, _media.Artist, _media.Duration);
        if (key == _lyricsForKey) return;
        _lyricsForKey = key;
        string title = _media.Title, artist = _media.Artist, album = _media.Album;
        var duration = _media.Duration;
        _ = _lyrics.EnsureAsync(title, artist, album, duration);
    }

    /// <summary>Alerts once for each event starting within the next 15 minutes.</summary>
    private void AlertUpcomingEvents()
    {
        if (_calendar == null || !Settings.ShowCalendar) return;
        var now = DateTimeOffset.Now;
        // Forget alerts for events that have passed, so the set stays small.
        _alertedEvents.RemoveWhere(k => !k.Contains("|", StringComparison.Ordinal) ||
            !long.TryParse(k.Split('|')[^1], out long ts) || DateTimeOffset.FromUnixTimeSeconds(ts) < now.AddMinutes(-5));

        foreach (var e in _calendar.Upcoming)
        {
            if (e.AllDay) continue;
            var inSpan = e.Start - now;
            if (inSpan < TimeSpan.Zero || inSpan > TimeSpan.FromMinutes(15)) continue;
            string key = $"{e.Uid}|{e.Start.ToUnixTimeSeconds()}";
            if (!_alertedEvents.Add(key)) continue;

            string when = inSpan.TotalMinutes < 1 ? "starting now" : $"in {(int)inSpan.TotalMinutes} min";
            string body = string.IsNullOrEmpty(e.Location) ? when : $"{when} · {e.Location}";
            var item = NotificationItem.Internal(e.Title, body);
            AddToHistory(item);
            if (Settings.NotifyQuiet) continue;
            if (Settings.PlaySound) Native.PlayNotificationSound(Settings.SoundFile);
            _island?.ShowNotification(item);
        }
    }

    private void OnHotkeyPressed(HotkeyAction action)
    {
        switch (action)
        {
            case HotkeyAction.ToggleIsland:
                ToggleIsland();
                break;
            case HotkeyAction.PlayPause:
                _ = _media?.TogglePlayPauseAsync();
                break;
            case HotkeyAction.Next:
                _ = _media?.NextAsync();
                break;
            case HotkeyAction.Previous:
                _ = _media?.PreviousAsync();
                break;
            case HotkeyAction.Screenshot:
                TakeScreenshot();
                break;
        }
    }

    /// <summary>Copies a screenshot of the primary monitor to the clipboard and peeks it.</summary>
    public void TakeScreenshot()
    {
        if (!Native.CaptureScreenToClipboard()) return;
        var item = NotificationItem.Internal("Screenshot copied", "The screen is on your clipboard.");
        AddToHistory(item);
        if (Settings.NotifyQuiet) return;
        _island?.ShowNotification(item);
    }

    /// <summary>Do Not Disturb is on when the user enabled it, or while focusing (if that option is on).</summary>
    private void SyncQuietMode()
    {
        bool want = Settings.NotifyQuiet || (Settings.FocusQuiet && _focus?.IsFocusing == true);
        QuietMode.Sync(want);
    }

    /// <summary>Copies a history item back to the clipboard (its own echo is ignored by the monitor handler).</summary>
    public void CopyFromHistory(string text)
    {
        _ownClipboardCopy = text;
        try { System.Windows.Clipboard.SetText(text); }
        catch { _ownClipboardCopy = ""; }
    }

    /// <summary>Starts/pauses the focus timer (tray + island share this).</summary>
    public void ToggleFocus()
    {
        if (_focus == null) return;
        _focus.Toggle();
        SyncQuietMode();
        _island?.RefreshFocusCard();
        _island?.RefreshCompact();
    }

    public FocusTimer? Focus => _focus;
    public ClipboardHistory? Clipboard => _clipboard;
    public WeatherService? Weather => _weather;
    public LyricsService? Lyrics => _lyrics;
    public CalendarService? Calendar => _calendar;

    /// <summary>One-line clipboard preview. Pure — unit tested.</summary>
    public static string Preview(string text)
    {
        string t = (text ?? "").Replace("\r\n", "\n").Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0) ?? "";
        t = System.Text.RegularExpressions.Regex.Replace(t, @"\s+", " ");
        return t.Length <= 120 ? t : t[..117] + "…";
    }

    private void AddToHistory(NotificationItem item)
    {
        History.Insert(0, item);
        while (History.Count > Settings.HistoryMax)
        {
            var last = History[^1];
            History.RemoveAt(History.Count - 1);
            NotificationMedia.Delete(last.PictureFile);
            NotificationMedia.Delete(last.AvatarFile);
        }
    }

    /// <summary>One-line compact status from the system monitor (battery/volume/network/clock).</summary>
    public static string StatusLine()
    {
        var s = CurrentAppMonitor?.Status;
        if (s == null) return "Notchy Reimagined";
        var parts = new List<string>();
        if (Settings.ShowBattery && s.HasBattery && s.BatteryPercent is { } pct)
            parts.Add(s.BatteryCharging ? $"⚡ {pct}%" : $"🔋 {pct}%");
        parts.Add(s.Muted ? "🔇 muted" : $"🔊 {(int)Math.Round(s.Volume * 100)}%");
        if (!s.Online) parts.Add("offline");
        if (Settings.ShowClock) parts.Add(DateTime.Now.ToString("HH:mm"));
        return string.Join("  ·  ", parts);
    }

    private static SystemMonitor? CurrentAppMonitor =>
        (Current as App)?._monitor;

    public void ToggleIsland()
    {
        if (_island == null) return;
        // Expanded state is internal; toggling via Expand/Collapse is idempotent enough:
        // Expand() re-arms the auto-hide, Collapse() hides the expanded face.
        _island.Expand();
    }

    public void ShowSettings()
    {
        if (_settingsWindow == null)
        {
            _settingsWindow = new SettingsWindow(this);
            _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        }
        _settingsWindow.Show();
        _settingsWindow.Activate();
    }

    /// <summary>Applies settings live: island geometry, watcher poll rate, startup registration.</summary>
    public void ApplySettings()
    {
        Settings.Normalize();
        Settings.Save();
        _island?.ApplySettings(Settings);
        _watcher?.Start(Settings);
        StartupRegistration.SetEnabled(Settings.StartWithWindows);
        _focus?.SetLengths(Settings.FocusMinutes, Settings.BreakMinutes);
        SyncQuietMode();
        _island?.RefreshFocusCard();
        if (Settings.ShowWeather) _ = RefreshWeatherAsync();
        if (Settings.ShowCalendar) _ = RefreshCalendarAsync(force: true);
        _hotkeys?.Apply(Settings);
        _lyricsForKey = ""; // re-evaluate lyrics on the next track change
        _island?.RefreshLyrics();
        _island?.RefreshCalendarCard();
        _island?.RefreshCompact();
    }

    public void ExitApp()
    {
        _signalRunning = false;
        Settings.Save();
        _watcher?.Stop();
        _monitor?.Stop();
        _focusTick?.Stop();
        _weatherTick?.Stop();
        _calendarTick?.Stop();
        _hotkeys?.Dispose();
        QuietMode.OnAppExit();
        _tray?.Dispose();
        _island?.Close();
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _signalRunning = false;
        base.OnExit(e);
    }
}
