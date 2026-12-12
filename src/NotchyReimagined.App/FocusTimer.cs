using System;

namespace NotchyReimagined;

public enum FocusMode { Focus, Break }

/// <summary>
/// Simple Pomodoro timer (adapted from the reference Notchy's FocusTimer, minus its
/// stats persistence). The clock is injectable so the countdown is unit-testable;
/// call <see cref="Tick"/> regularly (the app ticks it once a second).
/// </summary>
public sealed class FocusTimer
{
    private readonly Func<DateTime> _now;
    private int _focusMinutes;
    private int _breakMinutes;
    private DateTime _endsAt;
    private TimeSpan _remaining;
    private DateTime _completedDay;
    private int _completedToday;

    public FocusTimer(Func<DateTime>? clock = null, int focusMinutes = 25, int breakMinutes = 5)
    {
        _now = clock ?? (() => DateTime.Now);
        _completedDay = _now().Date;
        _focusMinutes = Math.Clamp(focusMinutes, 1, 180);
        _breakMinutes = Math.Clamp(breakMinutes, 1, 60);
        _remaining = Total;
    }

    public FocusMode Mode { get; private set; } = FocusMode.Focus;
    public bool Running { get; private set; }
    public bool Started { get; private set; }

    /// <summary>Focus sessions completed today (in-memory; resets when the day rolls over).</summary>
    public int CompletedToday
    {
        get { EnsureToday(); return _completedToday; }
    }

    /// <summary>Raised when a session runs out, with the mode that just finished.</summary>
    public event Action<FocusMode>? Finished;

    public TimeSpan Total => TimeSpan.FromMinutes(Mode == FocusMode.Focus ? _focusMinutes : _breakMinutes);

    public TimeSpan Remaining => Running ? Max0(_endsAt - _now()) : _remaining;

    public double Progress => Total.TotalSeconds <= 0 ? 0 : 1 - Remaining.TotalSeconds / Total.TotalSeconds;

    /// <summary>True while a focus session is actively counting down.</summary>
    public bool IsFocusing => Running && Mode == FocusMode.Focus;

    private static TimeSpan Max0(TimeSpan t) => t < TimeSpan.Zero ? TimeSpan.Zero : t;

    private void EnsureToday()
    {
        var today = _now().Date;
        if (_completedDay != today) { _completedDay = today; _completedToday = 0; }
    }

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
            EnsureToday();
            _completedToday++;
        }
        Mode = finished == FocusMode.Focus ? FocusMode.Break : FocusMode.Focus;
        _remaining = Total;
        Finished?.Invoke(finished);
    }
}
