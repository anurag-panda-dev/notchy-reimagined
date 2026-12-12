using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace NotchyReimagined;

/// <summary>bool → Visibility converter used by the notification card template.</summary>
public sealed class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is Visibility.Visible;
}

/// <summary>
/// The Dynamic Island window: a borderless, topmost, no-activate pill anchored to the
/// top of the target monitor. It has two faces — compact (one-line status) and expanded
/// (notification cards + media player) — and animates between them by resizing the
/// window itself, so the pill grows/shrinks from its anchor like the iOS original.
/// </summary>
public partial class IslandWindow : Window
{
    private readonly MediaService _media;
    private readonly DispatcherTimer _mediaTick = new();
    private readonly DispatcherTimer _autoHide = new();
    private readonly DispatcherTimer _fullscreenWatch = new();
    private readonly List<NotificationGroup> _groups = new();
    private readonly Dictionary<string, Border> _cardHosts = new();
    private readonly DispatcherTimer _volumeHide = new();
    private bool _volumePeekActive;
    private bool _clipboardPaused;
    private bool _volumeDragging;
    private string? _pendingOpenUrl;

    private bool _expanded;
    private bool _hovering;
    private bool _seeking;
    private bool _hiddenByFullscreen;
    private Native.WinEventProc? _fgProc;
    private IntPtr _fgHook;

    public IslandWindow(MediaService media)
    {
        InitializeComponent();
        _media = media;

        _mediaTick.Interval = TimeSpan.FromMilliseconds(400);
        _mediaTick.Tick += (_, _) => RefreshMediaProgress();
        _autoHide.Tick += (_, _) => Collapse();
        _fullscreenWatch.Interval = TimeSpan.FromSeconds(2);
        _fullscreenWatch.Tick += (_, _) => CheckFullscreen();

        _media.MediaChanged += RefreshMedia;
        _media.PlaybackChanged += RefreshPlayback;

        _volumeHide.Tick += (_, _) =>
        {
            _volumePeekActive = false;
            VolumeCard.Visibility = Visibility.Collapsed;
            if (_expanded) RefreshExpandedHeight();
        };

        VolumeBar.PreviewMouseDown += (_, _) => _volumeDragging = true;
        VolumeBar.PreviewMouseUp += (_, _) =>
        {
            _volumeDragging = false;
            ArmVolumeHide();
        };
        VolumeBar.ValueChanged += (_, _) =>
        {
            if (!_volumeDragging) return;
            float level = (float)(VolumeBar.Value / 100.0);
            _media.SetVolume(level);
            VolumeIcon.Text = VolumeLogic.Icon(level, muted: false);
            VolumeText.Text = $"{VolumeLogic.Percent(level)}%";
            ArmVolumeHide();
        };

        FocusToggleButton.Click += (_, _) => (Application.Current as App)?.ToggleFocus();
        FocusResetButton.Click += (_, _) =>
        {
            var app = Application.Current as App;
            app?.Focus?.Reset();
            RefreshFocusCard();
        };
        FocusSkipButton.Click += (_, _) =>
        {
            var app = Application.Current as App;
            app?.Focus?.Skip();
            RefreshFocusCard();
            RefreshCompact();
        };

        ClipboardClearButton.Click += (_, _) => (Application.Current as App)?.Clipboard?.Clear();
        ClipboardPauseButton.Click += (_, _) =>
        {
            _clipboardPaused = !_clipboardPaused;
            ClipboardPauseButton.Content = _clipboardPaused ? "Resume" : "Pause";
            RefreshClipboardCard();
        };

        PlayPauseButton.Click += async (_, _) => await _media.TogglePlayPauseAsync();
        NextButton.Click += async (_, _) => await _media.NextAsync();
        PrevButton.Click += async (_, _) => await _media.PreviousAsync();
        MediaSeek.PreviewMouseDown += (_, _) => _seeking = true;
        MediaSeek.PreviewMouseUp += async (_, _) =>
        {
            _seeking = false;
            if (_media.Duration > TimeSpan.Zero)
                await _media.SeekAsync(TimeSpan.FromSeconds(MediaSeek.Value * _media.Duration.TotalSeconds));
        };

        MouseEnter += (_, _) => { _hovering = true; _autoHide.Stop(); };
        MouseLeave += (_, _) =>
        {
            _hovering = false;
            if (_expanded) ArmAutoHide();
        };
        MouseLeftButtonUp += OnPillClicked;

        ApplySettings(App.Settings);
    }

    // ------------------------------------------------------------------ setup

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        Native.MakeNoActivateToolWindow(hwnd);
        Native.MakeTopmost(hwnd);

        _fgProc = (_, _, _, _, _, _, _) => Dispatcher.InvokeAsync(CheckFullscreen);
        _fgHook = Native.HookForegroundChanges(_fgProc);
        _fullscreenWatch.Start();

        Reposition();
    }

    protected override void OnClosed(EventArgs e)
    {
        Native.Unhook(_fgHook);
        _mediaTick.Stop();
        _autoHide.Stop();
        _fullscreenWatch.Stop();
        _volumeHide.Stop();
        base.OnClosed(e);
    }

    /// <summary>Re-apply island geometry/appearance from settings. Called on start and after settings change.</summary>
    public void ApplySettings(Settings s)
    {
        Pill.CornerRadius = new CornerRadius(s.CornerRadius);
        Shadow.CornerRadius = new CornerRadius(s.CornerRadius + 4);
        if (Pill.Background is SolidColorBrush brush)
        {
            var c = brush.Color;
            Pill.Background = new SolidColorBrush(Color.FromArgb((byte)Math.Round(s.Opacity * 255), c.R, c.G, c.B));
        }
        if (!_expanded) Reposition();
    }

    // ------------------------------------------------------------------ positioning

    /// <summary>Places the window on the target monitor according to settings. Physical pixels → DIPs via the monitor scale.</summary>
    public void Reposition()
    {
        var (bounds, scale) = Native.GetTargetMonitor(App.Settings.PrimaryMonitorOnly);
        double w = _expanded ? ExpandedWidth : App.Settings.IslandWidth;
        double h = _expanded ? ExpandedHeight : App.Settings.IslandHeight;

        double x;
        switch (App.Settings.Position)
        {
            case "left": x = bounds.Left + 16 * scale; break;
            case "right": x = bounds.Right - w * scale - 16 * scale; break;
            default: x = bounds.Left + (bounds.Width - w * scale) / 2.0; break;
        }
        double y = bounds.Top + App.Settings.OffsetTop * scale;

        Native.PlaceTopmost(new System.Windows.Interop.WindowInteropHelper(this).Handle,
            (int)Math.Round(x), (int)Math.Round(y),
            (int)Math.Round(w * scale), (int)Math.Round(h * scale));

        // WPF window size in DIPs (for layout), physical size handled above.
        Width = w;
        Height = h;
    }

    private void CheckFullscreen()
    {
        if (!App.Settings.HideOnFullscreen) return;
        bool fs = Native.IsExclusiveFullscreen() || Native.IsForegroundFullscreen();
        if (fs && !_hiddenByFullscreen)
        {
            _hiddenByFullscreen = true;
            Hide();
        }
        else if (!fs && _hiddenByFullscreen)
        {
            _hiddenByFullscreen = false;
            Show();
            Reposition();
        }
    }

    // ------------------------------------------------------------------ sizing / animation

    private double ExpandedWidth => Math.Max(App.Settings.IslandWidth, 420);

    private double ExpandedHeight
    {
        get
        {
            double h = 44 + _groups.Count * 96;
            if (_media.HasSession && App.Settings.ShowMedia) h += 118 + LyricsExtraHeight;
            if (_volumePeekActive) h += 52;
            if (FocusCard.Visibility == Visibility.Visible) h += 104;
            if (WeatherCard.Visibility == Visibility.Visible) h += 150;
            if (ClipboardCard.Visibility == Visibility.Visible) h += 44 + ClipboardHost.Children.Count * 34;
            if (CalendarCard.Visibility == Visibility.Visible) h += 40 + CalendarHost.Children.Count * 30;
            return h;
        }
    }

    /// <summary>Extra media-card height when lyric lines are showing (prev 16 + current 18).</summary>
    private double LyricsExtraHeight =>
        (MediaLyrics.Visibility == Visibility.Visible ? 18 : 0) +
        (MediaLyricsPrev.Visibility == Visibility.Visible ? 16 : 0);

    private IEasingFunction Easing =>
        App.Settings.AnimationStyle == "smooth"
            ? (IEasingFunction)new CubicEase { EasingMode = EasingMode.EaseInOut }
            : new SpringEase();

    private void AnimateTo(double targetW, double targetH)
    {
        var dur = TimeSpan.FromMilliseconds(App.Settings.AnimationMs);
        var (bounds, scale) = Native.GetTargetMonitor(App.Settings.PrimaryMonitorOnly);
        double toY = bounds.Top + App.Settings.OffsetTop * scale;
        var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;

        var widthAnim = new DoubleAnimation(Width, targetW, dur) { EasingFunction = Easing };
        var heightAnim = new DoubleAnimation(Height, targetH, dur) { EasingFunction = Easing };

        // Keep the physical window centred on its anchor while the DIP size animates.
        var tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        tick.Tick += (_, _) =>
        {
            double cw = Width, ch = Height;
            int px = (int)Math.Round(AnchorX(bounds, scale, cw));
            int py = (int)Math.Round(toY);
            Native.PlaceTopmost(hwnd, px, py, (int)Math.Round(cw * scale), (int)Math.Round(ch * scale));
        };
        tick.Start();

        widthAnim.Completed += (_, _) =>
        {
            tick.Stop();
            Width = targetW;
            Height = targetH;
            Reposition();
        };
        BeginAnimation(WidthProperty, widthAnim);
        BeginAnimation(HeightProperty, heightAnim);
    }

    private double AnchorX(Native.RECT bounds, double scale, double dipWidth)
    {
        double wPx = dipWidth * scale;
        return App.Settings.Position switch
        {
            "left" => bounds.Left + 16 * scale,
            "right" => bounds.Right - wPx - 16 * scale,
            _ => bounds.Left + (bounds.Width - wPx) / 2.0,
        };
    }

    // ------------------------------------------------------------------ expand / collapse

    public void Expand()
    {
        if (_expanded) { ArmAutoHide(); return; }
        _expanded = true;
        CompactFace.Visibility = Visibility.Collapsed;
        ExpandedFace.Visibility = Visibility.Visible;
        RefreshExpanded();
        AnimateTo(ExpandedWidth, ExpandedHeight);
        ArmAutoHide();
    }

    public void Collapse()
    {
        if (!_expanded) return;
        _expanded = false;
        _autoHide.Stop();
        CompactFace.Visibility = Visibility.Visible;
        ExpandedFace.Visibility = Visibility.Collapsed;
        RefreshCompact();
        AnimateTo(App.Settings.IslandWidth, App.Settings.IslandHeight);
    }

    private void ArmAutoHide()
    {
        int secs = _hovering ? 0 : App.Settings.AutoHideSeconds;
        _autoHide.Stop();
        if (secs > 0)
        {
            _autoHide.Interval = TimeSpan.FromSeconds(secs);
            _autoHide.Start();
        }
    }

    private void OnPillClicked(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is FrameworkElement fe &&
            (IsDescendantOf(fe, MediaCard) || IsDescendantOf(fe, FocusCard) ||
             IsDescendantOf(fe, ClipboardCard) || IsDescendantOf(fe, WeatherCard) ||
             IsDescendantOf(fe, VolumeCard) || IsDescendantOf(fe, CalendarCard) ||
             IsDescendantOf(fe, NotificationsHost)))
            return;
        if (_expanded) Collapse();
        else Expand();
    }

    private static bool IsDescendantOf(DependencyObject obj, DependencyObject ancestor)
    {
        while (obj != null)
        {
            if (ReferenceEquals(obj, ancestor)) return true;
            obj = VisualTreeHelper.GetParent(obj);
        }
        return false;
    }

    // ------------------------------------------------------------------ notifications

    /// <summary>Adds (or stacks into) a notification group and peeks it expanded.</summary>
    public void ShowNotification(NotificationItem item)
    {
        var group = _groups.FirstOrDefault(g => g.Key == item.GroupKey);
        if (group == null)
        {
            group = new NotificationGroup(item);
            _groups.Insert(0, group);
            while (_groups.Count > 6)
            {
                var last = _groups[^1];
                _groups.Remove(last);
                if (_cardHosts.TryGetValue(last.Key, out var host)) NotificationsHost.Children.Remove(host);
                _cardHosts.Remove(last.Key);
            }
            group.IsMulti = _groups.Count > 1;
            foreach (var g in _groups) g.IsMulti = _groups.Count > 1;
            AddCard(group);
        }
        else
        {
            group.Add(item);
        }

        RefreshCompact();
        Expand();
        int secs = App.Settings.NotificationPreviewSeconds > 0
            ? App.Settings.NotificationPreviewSeconds
            : App.Settings.AutoHideSeconds;
        if (secs > 0 && !_hovering)
        {
            _autoHide.Interval = TimeSpan.FromSeconds(secs);
            _autoHide.Start();
        }
    }

    private void AddCard(NotificationGroup group)
    {
        var template = (DataTemplate)FindResource("NotificationCardTemplate");
        var content = (FrameworkElement)template.LoadContent();
        content.DataContext = group;
        content.MouseLeftButtonUp += OnCardClicked;
        var host = new Border { Child = content, Background = Brushes.Transparent };
        _cardHosts[group.Key] = host;
        NotificationsHost.Children.Insert(0, host);
        group.PropertyChanged += (_, _) => RefreshExpandedHeight();
    }

    private void RefreshExpandedHeight()
    {
        if (_expanded) AnimateTo(ExpandedWidth, ExpandedHeight);
    }

    private void RefreshExpanded()
    {
        MediaCard.Visibility = _media.HasSession && App.Settings.ShowMedia ? Visibility.Visible : Visibility.Collapsed;
        RefreshMedia();
        RefreshFocusCard();
        RefreshWeatherCard();
        RefreshClipboardCard();
        RefreshCalendarCard();
    }

    /// <summary>URL opened when the next notification card is clicked (update notifications).</summary>
    public void SetPendingOpenUrl(string url) => _pendingOpenUrl = url;

    // ------------------------------------------------------------------ notification actions

    private void OnDismissClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is NotificationGroup group)
            DismissGroup(group);
    }

    /// <summary>Removes a group from the island (the history entry stays).</summary>
    public void DismissGroup(NotificationGroup group)
    {
        _groups.Remove(group);
        if (_cardHosts.TryGetValue(group.Key, out var host))
        {
            NotificationsHost.Children.Remove(host);
            _cardHosts.Remove(group.Key);
        }
        foreach (var g in _groups) g.IsMulti = _groups.Count > 1;
        RefreshCompact();
        if (_expanded) RefreshExpandedHeight();
    }

    private void OnCardClicked(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is NotificationGroup group)
        {
            if (_pendingOpenUrl != null)
            {
                Native.OpenUri(_pendingOpenUrl);
                _pendingOpenUrl = null;
            }
            else
            {
                Native.OpenApp(group.AppId);
            }
            DismissGroup(group);
        }
    }

    // ------------------------------------------------------------------ volume peek

    /// <summary>Shows the transient volume card; yields to an active notification preview.</summary>
    public void ShowVolume(float volume, bool muted)
    {
        if (_groups.Count > 0 && _expanded) return; // don't fight a notification peek
        _volumePeekActive = true;
        VolumeIcon.Text = VolumeLogic.Icon(volume, muted);
        VolumeBar.Value = VolumeLogic.Percent(volume);
        VolumeText.Text = muted ? "Muted" : $"{VolumeLogic.Percent(volume)}%";
        VolumeCard.Visibility = Visibility.Visible;
        if (!_expanded) Expand();
        else RefreshExpandedHeight();
        ArmVolumeHide();
    }

    private void ArmVolumeHide()
    {
        _volumeHide.Stop();
        _volumeHide.Interval = TimeSpan.FromSeconds(2);
        _volumeHide.Start();
    }

    // ------------------------------------------------------------------ focus card

    public void RefreshFocusCard()
    {
        var app = Application.Current as App;
        var focus = app?.Focus;
        if (focus == null) { FocusCard.Visibility = Visibility.Collapsed; return; }

        FocusCard.Visibility = Visibility.Visible;
        FocusModeText.Text = focus.Mode == FocusMode.Focus ? "Focus" : "Break";
        var r = focus.Remaining;
        FocusTimeText.Text = $"{(int)r.TotalMinutes:00}:{r.Seconds:00}";
        FocusBar.Value = focus.Progress * 100;
        FocusToggleButton.Content = focus.Running ? "\uE769" : "\uE768";
        var done = new List<string>();
        if (focus.CompletedToday > 0)
            done.Add($"{focus.CompletedToday} session{(focus.CompletedToday == 1 ? "" : "s")} done today");
        if (focus.StreakDays > 1)
            done.Add($"{focus.StreakDays}-day streak");
        FocusDoneText.Text = string.Join(" · ", done);
    }

    // ------------------------------------------------------------------ calendar card

    public void RefreshCalendarCard()
    {
        var app = Application.Current as App;
        var calendar = app?.Calendar;
        if (calendar == null || !App.Settings.ShowCalendar || calendar.Upcoming.Count == 0)
        {
            CalendarCard.Visibility = Visibility.Collapsed;
            if (_expanded) RefreshExpandedHeight();
            return;
        }

        CalendarHost.Children.Clear();
        var now = DateTimeOffset.Now;
        foreach (var e in calendar.Upcoming.Take(3))
        {
            var row = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var when = new TextBlock
            {
                Text = e.AllDay ? e.Start.ToString("ddd") : e.Start.ToString("HH:mm"),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = (Brush)FindResource("TextPrimary"),
                VerticalAlignment = VerticalAlignment.Center,
            };
            var title = new TextBlock
            {
                Text = string.IsNullOrEmpty(e.Location) ? e.Title : $"{e.Title} · {e.Location}",
                FontSize = 12.5,
                Foreground = (Brush)FindResource("TextPrimary"),
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 0, 8, 0),
            };
            Grid.SetColumn(title, 1);
            var eta = new TextBlock
            {
                Text = IcsParser.StartsIn(e, now),
                FontSize = 11,
                Foreground = (Brush)FindResource("TextTertiary"),
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(eta, 2);
            row.Children.Add(when);
            row.Children.Add(title);
            row.Children.Add(eta);
            CalendarHost.Children.Add(row);
        }

        CalendarCard.Visibility = Visibility.Visible;
        if (_expanded) RefreshExpandedHeight();
    }

    // ------------------------------------------------------------------ lyrics

    /// <summary>Updates the lyric lines from the current playback position (called on the media tick).</summary>
    public void RefreshLyrics()
    {
        var app = Application.Current as App;
        var lyrics = app?.Lyrics;
        if (lyrics == null || !App.Settings.ShowLyrics || lyrics.Current.Count == 0 || !_media.HasSession)
        {
            MediaLyrics.Visibility = Visibility.Collapsed;
            MediaLyricsPrev.Visibility = Visibility.Collapsed;
            return;
        }

        var pos = _media.Position;
        string current = lyrics.LineAt(pos);
        string prev = lyrics.PreviousLineAt(pos);

        MediaLyrics.Text = current;
        MediaLyrics.Visibility = string.IsNullOrEmpty(current) ? Visibility.Collapsed : Visibility.Visible;
        MediaLyricsPrev.Text = prev;
        MediaLyricsPrev.Visibility = string.IsNullOrEmpty(prev) ? Visibility.Collapsed : Visibility.Visible;
    }

    // ------------------------------------------------------------------ weather card

    public void RefreshWeatherCard()
    {
        var app = Application.Current as App;
        var weather = app?.Weather?.Current;
        if (!App.Settings.ShowWeather || weather == null)
        {
            WeatherCard.Visibility = Visibility.Collapsed;
            return;
        }

        WeatherCard.Visibility = Visibility.Visible;
        WeatherGlyph.Text = WeatherService.Glyph(weather.Sky, weather.Day);
        WeatherTemp.Text = WeatherService.FormatTemp(weather.Temp);
        WeatherDetail.Text = $"{WeatherService.Label(weather.Sky)} · feels {WeatherService.FormatTemp(weather.Feels)} · H {WeatherService.FormatTemp(weather.TodayMax)} L {WeatherService.FormatTemp(weather.TodayMin)}";
        WeatherCity.Text = weather.City;

        WeatherHours.Children.Clear();
        foreach (var hour in weather.Hours.Take(6))
        {
            var cell = new StackPanel { Margin = new Thickness(0, 0, 14, 0) };
            cell.Children.Add(new TextBlock
            {
                Text = hour.Time.ToString("HH"),
                FontSize = 10.5,
                Foreground = (Brush)FindResource("TextTertiary"),
                HorizontalAlignment = HorizontalAlignment.Center,
            });
            cell.Children.Add(new TextBlock
            {
                Text = WeatherService.Glyph(hour.Sky, hour.Day),
                FontSize = 15,
                Foreground = (Brush)FindResource("TextPrimary"),
                HorizontalAlignment = HorizontalAlignment.Center,
            });
            cell.Children.Add(new TextBlock
            {
                Text = WeatherService.FormatTemp(hour.Temp),
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = (Brush)FindResource("TextPrimary"),
                HorizontalAlignment = HorizontalAlignment.Center,
            });
            WeatherHours.Children.Add(cell);
        }

        WeatherDays.Children.Clear();
        foreach (var day in weather.Days.Take(3))
        {
            var row = new Grid { Margin = new Thickness(0, 1, 0, 1) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var name = new TextBlock
            {
                Text = day.Date.Date == DateTime.Today ? "Today" : day.Date.ToString("ddd"),
                FontSize = 12,
                Foreground = (Brush)FindResource("TextSecondary"),
            };
            var range = new TextBlock
            {
                Text = $"{WeatherService.FormatTemp(day.Min)} – {WeatherService.FormatTemp(day.Max)}",
                FontSize = 12,
                Foreground = (Brush)FindResource("TextPrimary"),
                Margin = new Thickness(10, 0, 0, 0),
            };
            Grid.SetColumn(range, 1);
            var glyph = new TextBlock
            {
                Text = WeatherService.Glyph(day.Sky, true),
                FontSize = 13,
                Foreground = (Brush)FindResource("TextPrimary"),
                Margin = new Thickness(8, 0, 0, 0),
            };
            Grid.SetColumn(glyph, 2);
            row.Children.Add(name);
            row.Children.Add(range);
            row.Children.Add(glyph);
            WeatherDays.Children.Add(row);
        }
    }

    // ------------------------------------------------------------------ clipboard card

    public void RefreshClipboardCard()
    {
        var app = Application.Current as App;
        var history = app?.Clipboard;
        if (history == null || !App.Settings.ClipboardHistoryEnabled || _clipboardPaused)
        {
            ClipboardCard.Visibility = Visibility.Collapsed;
            return;
        }

        ClipboardHost.Children.Clear();
        foreach (var item in history.Items.Take(5))
        {
            var button = new Button
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(4, 3, 4, 3),
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Cursor = System.Windows.Input.Cursors.Hand,
                Tag = item.Text,
            };
            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var label = new TextBlock
            {
                Text = item.Preview,
                FontSize = 12.5,
                Foreground = (Brush)FindResource("TextPrimary"),
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
            };
            var meta = new TextBlock
            {
                Text = $"{ClipboardHistory.KindLabel(item.Text)} · {NotificationGroup.Ago(item.Time)}",
                FontSize = 10.5,
                Foreground = (Brush)FindResource("TextTertiary"),
                Margin = new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(meta, 1);
            row.Children.Add(label);
            row.Children.Add(meta);
            button.Content = row;
            var text = item.Text;
            button.Click += (_, _) => (Application.Current as App)?.CopyFromHistory(text);
            ClipboardHost.Children.Add(button);
        }

        ClipboardCard.Visibility = ClipboardHost.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (_expanded) RefreshExpandedHeight();
    }

    // ------------------------------------------------------------------ compact face

    /// <summary>Updates the one-line compact face from the latest group / media / system state.</summary>
    public void RefreshCompact()
    {
        if (_expanded) return;

        var latest = _groups.FirstOrDefault();
        if (latest != null)
        {
            CompactArt.Visibility = Visibility.Collapsed;
            CompactIcon.Visibility = Visibility.Collapsed;
            CompactTitle.Text = latest.Latest.Title;
            CompactRight.Text = latest.TimeText;
            return;
        }

        if (_media.HasSession && App.Settings.ShowMedia && !string.IsNullOrEmpty(_media.Title))
        {
            CompactTitle.Text = _media.Title;
            CompactRight.Text = _media.IsPlaying ? "♪" : "❚❚";
            if (_media.Art != null)
            {
                CompactArt.Source = _media.Art;
                CompactArt.Visibility = Visibility.Visible;
                CompactIcon.Visibility = Visibility.Collapsed;
            }
            else
            {
                CompactArt.Visibility = Visibility.Collapsed;
                CompactIcon.Visibility = Visibility.Visible;
                CompactIcon.Text = ""; // media glyph
            }
            return;
        }

        CompactArt.Visibility = Visibility.Collapsed;
        CompactIcon.Visibility = Visibility.Collapsed;
        CompactTitle.Text = App.StatusLine();

        var app = Application.Current as App;
        var focus = app?.Focus;
        if (focus is { Running: true })
        {
            var r = focus.Remaining;
            CompactRight.Text = $"{(focus.Mode == FocusMode.Focus ? "Focus" : "Break")} {(int)r.TotalMinutes:00}:{r.Seconds:00}";
            return;
        }

        var weather = app?.Weather?.Current;
        if (App.Settings.ShowWeather && weather != null)
        {
            CompactRight.Text = $"{WeatherService.Glyph(weather.Sky, weather.Day)} {WeatherService.FormatTemp(weather.Temp)}";
            return;
        }

        var calendar = app?.Calendar;
        if (App.Settings.ShowCalendar && calendar is { Upcoming.Count: > 0 })
        {
            var next = calendar.Upcoming[0];
            CompactRight.Text = next.AllDay
                ? $"📅 {next.Title}"
                : $"📅 {next.Start:HH:mm} {next.Title}";
            return;
        }

        CompactRight.Text = DateTime.Now.ToString("HH:mm");
    }

    // ------------------------------------------------------------------ media face

    private void RefreshMedia()
    {
        if (!_expanded) { RefreshCompact(); return; }
        MediaCard.Visibility = _media.HasSession && App.Settings.ShowMedia ? Visibility.Visible : Visibility.Collapsed;
        MediaTitle.Text = _media.Title;
        MediaArtist.Text = _media.Artist;
        MediaSource.Text = _media.SourceName;
        MediaArt.Source = _media.Art;
        MediaArtFallback.Visibility = _media.Art == null ? Visibility.Visible : Visibility.Collapsed;
        if (_media.ArtColor is { } c)
        {
            var (h, s, v) = ColorUtil.ToHsv(c);
            var accent = ColorUtil.FromHsv(h, Math.Min(1, s * 1.2), Math.Clamp(v, 0.35, 0.75));
            MediaSeek.Foreground = new SolidColorBrush(accent);
        }
        RefreshPlayback();
        RefreshMediaProgress();
        RefreshLyrics();
        if (_media.HasSession) _mediaTick.Start(); else _mediaTick.Stop();
    }

    private void RefreshPlayback()
    {
        PlayPauseButton.Content = _media.IsPlaying ? "" : ""; // pause / play glyphs
        if (!_expanded) RefreshCompact();
    }

    private void RefreshMediaProgress()
    {
        if (!_media.HasSession) return;
        var dur = _media.Duration;
        MediaSeek.Maximum = dur.TotalSeconds > 0 ? dur.TotalSeconds : 1;
        if (!_seeking) MediaSeek.Value = Math.Clamp(_media.Position.TotalSeconds, 0, MediaSeek.Maximum);
        MediaPosition.Text = FormatTime(_media.Position);
        MediaDuration.Text = dur > TimeSpan.Zero ? FormatTime(dur) : "--:--";
        RefreshLyrics();
    }

    private static string FormatTime(TimeSpan t)
    {
        if (t < TimeSpan.Zero) t = TimeSpan.Zero;
        return t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss");
    }
}
