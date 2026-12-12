using NotchyReimagined;
using Xunit;

namespace NotchyReimagined.UnitTests;

/// <summary>
/// Unit tests for the pure logic of the app (settings normalisation, title/preview
/// cleaning, relative-time labels, HSV colour conversion, grouping). These run on the
/// Windows CI runner; the test project compiles the app sources directly.
/// </summary>
public class PureLogicTests
{
    // ---------------------------------------------------------------- Settings

    [Fact]
    public void Settings_Normalize_ClampsOutOfRangeValues()
    {
        var s = new Settings
        {
            IslandWidth = 99999,
            IslandHeight = 1,
            OffsetTop = -50,
            CornerRadius = 500,
            Opacity = 3.0,
            AnimationMs = 5,
            NotificationPollMs = 1,
            HistoryMax = 2,
        };
        s.Normalize();
        Assert.Equal(900, s.IslandWidth);
        Assert.Equal(28, s.IslandHeight);
        Assert.Equal(0, s.OffsetTop);
        Assert.Equal(60, s.CornerRadius);
        Assert.Equal(1.0, s.Opacity);
        Assert.Equal(100, s.AnimationMs);
        Assert.Equal(250, s.NotificationPollMs);
        Assert.Equal(10, s.HistoryMax);
    }

    [Fact]
    public void Settings_Normalize_ResetsUnknownEnumStrings()
    {
        var s = new Settings
        {
            AnimationStyle = "bounce",
            Position = "diagonal",
            Suppression = "explode",
        };
        s.Normalize();
        Assert.Equal("spring", s.AnimationStyle);
        Assert.Equal("center", s.Position);
        Assert.Equal("delayed", s.Suppression);
    }

    [Fact]
    public void Settings_Defaults_AreSane()
    {
        var s = new Settings();
        s.Normalize();
        Assert.True(s.IslandWidth >= 200 && s.IslandWidth <= 700);
        Assert.True(s.Opacity is >= 0.25 and <= 1.0);
        Assert.False(s.IsSuppressionRemove);
    }

    [Fact]
    public void Settings_IsSuppressionRemove_OnlyForRemove()
    {
        Assert.True(new Settings { Suppression = "remove" }.IsSuppressionRemove);
        Assert.False(new Settings { Suppression = "delayed" }.IsSuppressionRemove);
        Assert.False(new Settings { Suppression = "keep" }.IsSuppressionRemove);
    }

    // ---------------------------------------------------------------- MediaService.CleanTitle

    [Fact]
    public void CleanTitle_TrimsToFirstLine()
    {
        Assert.Equal("Hello world", MediaService.CleanTitle("Hello world\nsecond line"));
        Assert.Equal("Hello", MediaService.CleanTitle("\n\n  Hello  \nfoo"));
    }

    [Fact]
    public void CleanTitle_CollapsesWhitespace()
    {
        Assert.Equal("a b c", MediaService.CleanTitle("a   b\tc"));
    }

    [Fact]
    public void CleanTitle_ShortTitlesUnchanged()
    {
        Assert.Equal("Short title", MediaService.CleanTitle("Short title"));
        Assert.Equal("", MediaService.CleanTitle(null));
        Assert.Equal("", MediaService.CleanTitle(""));
    }

    [Fact]
    public void CleanTitle_LongTitlesCutAtWordBoundaryWithEllipsis()
    {
        string long = string.Join(" ", Enumerable.Repeat("word", 40)); // 199 chars
        string result = MediaService.CleanTitle(long);
        Assert.True(result.Length <= MediaService.MaxTitle + 1, result);
        Assert.EndsWith("…", result);
        Assert.False(result.EndsWith(" …"));
    }

    // ---------------------------------------------------------------- App.Preview

    [Fact]
    public void Preview_FirstNonEmptyLine()
    {
        Assert.Equal("copied text", App.Preview("\n  copied text  \nmore"));
    }

    [Fact]
    public void Preview_TruncatesLongText()
    {
        string result = App.Preview(new string('x', 300));
        Assert.Equal(120, result.Length);
        Assert.EndsWith("…", result);
    }

    [Fact]
    public void Preview_EmptyIsEmpty()
    {
        Assert.Equal("", App.Preview(""));
        Assert.Equal("", App.Preview(null!));
    }

    // ---------------------------------------------------------------- NotificationGroup.Ago

    [Fact]
    public void Ago_RecentIsNow()
    {
        Assert.Equal("now", NotificationGroup.Ago(DateTimeOffset.Now));
        Assert.Equal("now", NotificationGroup.Ago(DateTimeOffset.Now.AddSeconds(-30)));
    }

    [Fact]
    public void Ago_Minutes()
    {
        Assert.Equal("5 min ago", NotificationGroup.Ago(DateTimeOffset.Now.AddMinutes(-5)));
    }

    [Fact]
    public void Ago_OlderShowsClockTime()
    {
        var t = DateTimeOffset.Now.AddHours(-3);
        Assert.Equal(t.LocalDateTime.ToString("HH:mm"), NotificationGroup.Ago(t));
    }

    // ---------------------------------------------------------------- NotificationGroup stacking

    [Fact]
    public void Group_StacksItemsFromSameApp()
    {
        var g = new NotificationGroup(new NotificationItem { AppId = "a", AppName = "App", Title = "one" });
        g.Add(new NotificationItem { AppId = "a", AppName = "App", Title = "two" });
        Assert.Equal(2, g.Count);
        Assert.Equal("two", g.Latest.Title);
        Assert.Single(g.Older);
        Assert.Equal("one", g.Older[0].Title);
        Assert.True(g.ShowCount);
        Assert.Equal("2", g.CountText);
    }

    [Fact]
    public void Group_FallsBackToAppNameKey()
    {
        var item = new NotificationItem { AppId = "", AppName = "PlainApp", Title = "t" };
        Assert.Equal("PlainApp", item.GroupKey);
    }

    [Fact]
    public void Group_MoreTextWhenCollapsed()
    {
        var g = new NotificationGroup(new NotificationItem { AppId = "a", AppName = "App", Title = "1" });
        g.Add(new NotificationItem { AppId = "a", AppName = "App", Title = "2" });
        g.Add(new NotificationItem { AppId = "a", AppName = "App", Title = "3" });
        Assert.Contains("2 earlier", g.MoreText);
        g.IsExpanded = true;
        Assert.Equal("", g.MoreText); // only 2 older, both shown
    }

    // ---------------------------------------------------------------- ColorUtil HSV round-trip

    [Fact]
    public void Hsv_RoundTrip()
    {
        var original = System.Windows.Media.Color.FromRgb(200, 80, 40);
        var (h, s, v) = ColorUtil.ToHsv(original);
        var back = ColorUtil.FromHsv(h, s, v);
        Assert.Equal(original.R, back.R);
        Assert.Equal(original.G, back.G);
        Assert.Equal(original.B, back.B);
    }

    [Fact]
    public void Hsv_GreyHasZeroSaturation()
    {
        var (_, s, _) = ColorUtil.ToHsv(System.Windows.Media.Color.FromRgb(128, 128, 128));
        Assert.Equal(0, s);
    }

    // ---------------------------------------------------------------- Settings (new fields)

    [Fact]
    public void Settings_Normalize_ClampsNewFields()
    {
        var s = new Settings
        {
            FocusMinutes = 999,
            BreakMinutes = 0,
            ClipboardMaxItems = -5,
            BatteryLowPercent = 500,
            WeatherLat = 123,
            WeatherLon = -999,
        };
        s.Normalize();
        Assert.Equal(180, s.FocusMinutes);
        Assert.Equal(1, s.BreakMinutes);
        Assert.Equal(0, s.ClipboardMaxItems);
        Assert.Equal(99, s.BatteryLowPercent);
        Assert.Equal(90, s.WeatherLat);
        Assert.Equal(-180, s.WeatherLon);
    }

    [Fact]
    public void Settings_HasManualWeatherPlace()
    {
        Assert.False(new Settings().HasManualWeatherPlace);
        Assert.False(new Settings { WeatherCity = "  " }.HasManualWeatherPlace);
        Assert.True(new Settings { WeatherCity = "Lisbon" }.HasManualWeatherPlace);
    }

    // ---------------------------------------------------------------- WeatherService.SkyOf (WMO)

    [Theory]
    [InlineData(0, Sky.Clear)]
    [InlineData(1, Sky.PartlyCloudy)]
    [InlineData(2, Sky.PartlyCloudy)]
    [InlineData(3, Sky.Cloudy)]
    [InlineData(45, Sky.Fog)]
    [InlineData(48, Sky.Fog)]
    [InlineData(51, Sky.Rain)]
    [InlineData(67, Sky.Rain)]
    [InlineData(80, Sky.Rain)]
    [InlineData(82, Sky.Rain)]
    [InlineData(71, Sky.Snow)]
    [InlineData(77, Sky.Snow)]
    [InlineData(85, Sky.Snow)]
    [InlineData(86, Sky.Snow)]
    [InlineData(95, Sky.Storm)]
    [InlineData(99, Sky.Storm)]
    [InlineData(-1, Sky.Cloudy)]
    public void SkyOf_MapsWmoCodes(int code, Sky expected) => Assert.Equal(expected, WeatherService.SkyOf(code));

    [Fact]
    public void Sky_GlyphsAndLabels()
    {
        Assert.Equal("☀", WeatherService.Glyph(Sky.Clear, true));
        Assert.Equal("☾", WeatherService.Glyph(Sky.Clear, false));
        Assert.Equal("🌧", WeatherService.Glyph(Sky.Rain, true));
        Assert.Equal("Clear", WeatherService.Label(Sky.Clear));
        Assert.Equal("Partly cloudy", WeatherService.Label(Sky.PartlyCloudy));
    }

    [Fact]
    public void FormatTemp_RoundsAndSigns()
    {
        Assert.Equal("21°", WeatherService.FormatTemp(21.4));
        Assert.Equal("-3°", WeatherService.FormatTemp(-3.6));
        Assert.Equal("0°", WeatherService.FormatTemp(0.2));
    }

    // ---------------------------------------------------------------- FocusTimer

    [Fact]
    public void Focus_CountsDownAndFinishesIntoBreak()
    {
        var now = new DateTime(2026, 1, 1, 9, 0, 0);
        var timer = new FocusTimer(() => now, focusMinutes: 25, breakMinutes: 5);
        FocusMode? finished = null;
        timer.Finished += m => finished = m;

        timer.Start();
        now = now.AddMinutes(10);
        timer.Tick();
        Assert.Equal(TimeSpan.FromMinutes(15), timer.Remaining);
        Assert.Null(finished);

        now = now.AddMinutes(15);
        timer.Tick();
        Assert.Equal(FocusMode.Focus, finished);
        Assert.Equal(FocusMode.Break, timer.Mode);
        Assert.False(timer.Running);
        Assert.Equal(TimeSpan.FromMinutes(5), timer.Remaining);
        Assert.Equal(1, timer.CompletedToday);
    }

    [Fact]
    public void Focus_PauseFreezesRemaining()
    {
        var now = new DateTime(2026, 1, 1, 9, 0, 0);
        var timer = new FocusTimer(() => now, focusMinutes: 25, breakMinutes: 5);
        timer.Start();
        now = now.AddMinutes(5);
        timer.Pause();
        Assert.Equal(TimeSpan.FromMinutes(20), timer.Remaining);
        now = now.AddHours(2);
        timer.Tick();
        Assert.Equal(TimeSpan.FromMinutes(20), timer.Remaining);
        Assert.False(timer.Running);
    }

    [Fact]
    public void Focus_SkipAndReset()
    {
        var now = new DateTime(2026, 1, 1, 9, 0, 0);
        var timer = new FocusTimer(() => now, focusMinutes: 25, breakMinutes: 5);
        timer.Skip();
        Assert.Equal(FocusMode.Break, timer.Mode);
        Assert.Equal(TimeSpan.FromMinutes(5), timer.Remaining);
        timer.Skip();
        Assert.Equal(FocusMode.Focus, timer.Mode);

        timer.Start();
        now = now.AddMinutes(3);
        timer.Reset();
        Assert.False(timer.Started);
        Assert.Equal(TimeSpan.FromMinutes(25), timer.Remaining);
    }

    [Fact]
    public void Focus_SetLengthsAppliesWhenIdle()
    {
        var now = new DateTime(2026, 1, 1, 9, 0, 0);
        var timer = new FocusTimer(() => now, focusMinutes: 25, breakMinutes: 5);
        timer.SetLengths(50, 10);
        Assert.Equal(TimeSpan.FromMinutes(50), timer.Total);
        timer.Start();
        timer.SetLengths(30, 10); // running: total changes, remaining keeps counting to the old end
        Assert.Equal(TimeSpan.FromMinutes(30), timer.Total);
    }

    // ---------------------------------------------------------------- ClipboardHistory

    [Fact]
    public void Clipboard_AddDedupesAndMovesToFront()
    {
        var h = new ClipboardHistory(Path.GetTempFileName(), maxItems: 10);
        Assert.True(h.Add("alpha"));
        Assert.True(h.Add("beta"));
        Assert.True(h.Add("alpha"));
        Assert.Equal(2, h.Items.Count);
        Assert.Equal("alpha", h.Items[0].Text);
        Assert.Equal("beta", h.Items[1].Text);
    }

    [Fact]
    public void Clipboard_CapsCountAndRejectsEmpty()
    {
        var h = new ClipboardHistory(Path.GetTempFileName(), maxItems: 2);
        Assert.False(h.Add(""));
        Assert.False(h.Add("   "));
        Assert.False(h.Add(null));
        h.Add("one"); h.Add("two"); h.Add("three");
        Assert.Equal(2, h.Items.Count);
        Assert.Equal("three", h.Items[0].Text);
        Assert.Equal("two", h.Items[1].Text);
    }

    [Fact]
    public void Clipboard_DisabledWhenMaxZero()
    {
        var h = new ClipboardHistory(Path.GetTempFileName(), maxItems: 0);
        Assert.False(h.Add("text"));
        Assert.Empty(h.Items);
    }

    [Fact]
    public void Clipboard_ClassifiesLinksAndColours()
    {
        Assert.True(ClipboardHistory.IsLink("https://example.com/page"));
        Assert.True(ClipboardHistory.IsLink("www.example.com"));
        Assert.False(ClipboardHistory.IsLink("https://example.com/a b"));
        Assert.False(ClipboardHistory.IsLink("plain text"));
        Assert.True(ClipboardHistory.IsColor("#FF0A84"));
        Assert.True(ClipboardHistory.IsColor("#FFF"));
        Assert.True(ClipboardHistory.IsColor("rgb(10, 20, 30)"));
        Assert.False(ClipboardHistory.IsColor("#GGGGGG"));
        Assert.Equal("Link", ClipboardHistory.KindLabel("https://x.dev"));
        Assert.Equal("Colour", ClipboardHistory.KindLabel("#123456"));
        Assert.Equal("Text", ClipboardHistory.KindLabel("hello"));
    }

    [Fact]
    public void Clipboard_RemoveAndClear()
    {
        var h = new ClipboardHistory(Path.GetTempFileName(), maxItems: 10);
        h.Add("one"); h.Add("two");
        var id = h.Items[0].Id;
        h.Remove(id);
        Assert.Single(h.Items);
        h.Clear();
        Assert.Empty(h.Items);
    }

    // ---------------------------------------------------------------- Battery / volume helpers

    [Fact]
    public void Battery_CrossedLow_FiresOnceOnTheWayDown()
    {
        Assert.True(BatteryAlertLogic.CrossedLow(25, 20, charging: false, lowPercent: 20));
        Assert.True(BatteryAlertLogic.CrossedLow(21, 19, charging: false, lowPercent: 20));
        Assert.False(BatteryAlertLogic.CrossedLow(20, 19, charging: false, lowPercent: 20)); // already below: no repeat
        Assert.False(BatteryAlertLogic.CrossedLow(25, 20, charging: true, lowPercent: 20));  // charging: no alert
        Assert.False(BatteryAlertLogic.CrossedLow(null, 20, charging: false, lowPercent: 20));
        Assert.False(BatteryAlertLogic.CrossedLow(25, null, charging: false, lowPercent: 20));
    }

    [Fact]
    public void Battery_ChargingAndFullTransitions()
    {
        Assert.True(BatteryAlertLogic.BecameCharging(prevCharging: false, charging: true));
        Assert.False(BatteryAlertLogic.BecameCharging(prevCharging: true, charging: true));
        Assert.True(BatteryAlertLogic.BecameFull(charging: true, prevPercent: 99, percent: 100));
        Assert.False(BatteryAlertLogic.BecameFull(charging: true, prevPercent: 100, percent: 100));
        Assert.False(BatteryAlertLogic.BecameFull(charging: false, prevPercent: 99, percent: 100));
    }

    [Fact]
    public void Volume_PercentAndIcon()
    {
        Assert.Equal(0, VolumeLogic.Percent(0f));
        Assert.Equal(50, VolumeLogic.Percent(0.5f));
        Assert.Equal(100, VolumeLogic.Percent(1.4f));
        Assert.Equal("\uE74F", VolumeLogic.Icon(0.5f, muted: true));
        Assert.Equal("\uE74F", VolumeLogic.Icon(0f, muted: false));
        Assert.Equal("\uE74E", VolumeLogic.Icon(0.2f, muted: false));
        Assert.Equal("\uE74D", VolumeLogic.Icon(0.5f, muted: false));
        Assert.Equal("\uE74C", VolumeLogic.Icon(0.9f, muted: false));
    }

[Earlier new_content for tests/NotchyReimagined.UnitTests/Tests.cs (12098 chars, already written to disk). The module surface below may not show every signature you need — re-read with read_file before editing this file again, OR before importing/calling anything from it in another file. Do not recreate it from scratch and do not guess a function's parameters from memory.]

    [Fact]
    public void FriendlyName_KnownApps()
    {
        Assert.Equal("Spotify", MediaService.FriendlyName("SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify"));
        Assert.Equal("Edge", MediaService.FriendlyName("MSEdge!App"));
        Assert.Equal("Chrome", MediaService.FriendlyName("Chrome!App"));
        Assert.Equal("", MediaService.FriendlyName(""));
    }
}
