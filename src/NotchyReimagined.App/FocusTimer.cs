using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;

namespace NotchyReimagined;

public enum FocusMode { Focus, Break }

/// <summary>
/// Simple Pomodoro timer (adapted from the reference Notchy's FocusTimer). The clock
/// is injectable so the countdown is unit-testable; call <see cref="Tick"/> regularly
/// (the app ticks it once a second). Completed-focus counts per day persist to
/// <c>focus-stats.json</c> next to the settings (atomic write, like Settings.Save).
/// </summary>
public sealed class FocusTimer
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private readonly Func<DateTime> _now;
    private readonly string _statsPath;
    private readonly Dictionary<string, int> _byDay = new();
    private int _focusMinutes;
    private int _breakMinutes;
    private DateTime _endsAt;
    private TimeSpan _remaining;

    public FocusTimer(Func<DateTime>? clock = null, int focusMinutes = 25, int breakMinutes = 5, string? statsPath = null)
    {
        _now = clock ?? (() => DateTime.Now);
        _statsPath = statsPath ?? Path.Combine(Settings.Folder, "focus-stats.json");
        _focusMinutes = Math.Clamp(focusMinutes, 1, 180);
        _breakMinutes = Math.Clamp(breakMinutes, 1, 60);
        _remaining = Total;
        LoadStats();
    }

    private static string DayKey(DateTime d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private void LoadStats()
    {
        try
        {
            if (File.Exists(_statsPath))
            {
                var loaded = JsonSerializer.Deserialize<Dictionary<string, int>>(File.ReadAllText(_statsPath));
                if (loaded != null)
                    foreach (var kv in loaded)
                        if (kv.Value > 0) _byDay[kv.Key] = kv.Value;
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex);
        }
    }

    private void SaveStats()
    {
        try
        {
            string? dir = Path.GetDirectoryName(_statsPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string tmp = _statsPath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(_byDay, JsonOptions));
            File.Move(tmp, _statsPath, overwrite: true);
        }
        catch (Exception ex)
        {
            Log.Error(ex);
        }
    }

    public FocusMode Mode { get; private set; } = FocusMode.Focus;
    public bool Running { get; private set; }
    public bool Started { get; private set; }

    /// <summary>Focus sessions completed today.</summary>
    public int CompletedToday => CompletedOn(_now().Date);

    /// <summary>Focus sessions completed on a given day (0 when none recorded).</summary>
    public int CompletedOn(DateTime date) =>
        _byDay.TryGetValue(DayKey(date.Date), out int n) ? n : 0;

    /// <summary>All-time completed focus sessions.</summary>
    public int TotalCompleted
    {
        get
        {
            int total = 0;
            foreach (int n in _byDay.Values) total += n;
            return total;
        }
    }

    /// <summary>
    /// Consecutive days with at least one completed focus session, counting back from
    /// today (or yesterday, so an unfinished today doesn't break the streak yet).
    /// </summary>
    public int StreakDays
    {
        get
        {
            var day = _now().Date;
            if (CompletedOn(day) == 0) day = day.AddDays(-1);
            int streak = 0;
            while (CompletedOn(day) > 0)
            {
                streak++;
                day = day.AddDays(-1);
            }
            return streak;
        }
    }

    /// <summary>Raised when a session runs out, with the mode that just finished.</summary>
    public event Action<FocusMode>? Finished;

    public TimeSpan Total => TimeSpan.FromMinutes(Mode == FocusMode.Focus ? _focusMinutes : _breakMinutes);

    public TimeSpan Remaining => Running ? Max0(_endsAt - _now()) : _remaining;

    public double Progress => Total.TotalSeconds <= 0 ? 0 : 1 - Remaining.TotalSeconds / Total.TotalSeconds;

    /// <summary>True while a focus session is actively counting down.</summary>
    public bool IsFocusing => Running && Mode == FocusMode.Focus;

    private static TimeSpan Max0(TimeSpan t) => t < TimeSpan.Zero ? TimeSpan.Zero : t;

    public void Toggle()
    {
        if (Running) Pause();
        else Start();
    }

    public void Start()
    {
        if (Running) return;
        if (_remaining <= TimeSpan.Zero) _remaining = Total;
        _endsAt = _now() + _remaining;
        Running = true;
        Started = true;
    }

    public void Pause()
    {
        if (!Running) return;
        _remaining = Remaining;
        Running = false;
    }

    public void Reset()
    {
        Running = false;
        Started = false;
        _remaining = Total;
    }

    /// <summary>Switches between focus and break, idle.</summary>
    public void Skip()
    {
        Running = false;
        Mode = Mode == FocusMode.Focus ? FocusMode.Break : FocusMode.Focus;
        Reset();
    }

    /// <summary>Updates session lengths; applies immediately when idle.</summary>
    public void SetLengths(int focusMinutes, int breakMinutes)
    {
        _focusMinutes = Math.Clamp(focusMinutes, 1, 180);
        _breakMinutes = Math.Clamp(breakMinutes, 1, 60);
        if (!Started) _remaining = Total;
    }

    public void Tick()
    {
        if (!Running || _now() < _endsAt) return;
        Running = false;
        Started = false;
        var finished = Mode;
        if (finished == FocusMode.Focus)
        {
            string key = DayKey(_now().Date);
            _byDay[key] = _byDay.TryGetValue(key, out int n) ? n + 1 : 1;
            SaveStats();
        }
        Mode = finished == FocusMode.Focus ? FocusMode.Break : FocusMode.Focus;
        _remaining = Total;
        Finished?.Invoke(finished);
    }
}
