using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace NotchyReimagined;

/// <summary>One expanded calendar occurrence.</summary>
public sealed record CalendarEvent(string Uid, string Title, string Location,
    DateTimeOffset Start, DateTimeOffset End, bool AllDay);

/// <summary>
/// Minimal ICS (iCalendar) parser: line unfolding, VEVENT blocks, floating/UTC/all-day
/// dates, and RRULE expansion (DAILY/WEEKLY/MONTHLY/YEARLY with INTERVAL, COUNT,
/// UNTIL, BYDAY incl. ordinal forms like 2MO / -1FR, and EXDATE). Expansion is capped
/// so a pathological feed can't hang the parser. Pure — unit tested.
/// </summary>
public static class IcsParser
{
    private sealed class RawEvent
    {
        public string Uid = "";
        public string Summary = "";
        public string Location = "";
        public DateTimeOffset Start;
        public DateTimeOffset End;
        public bool AllDay;
        public string RRule = "";
        public readonly List<DateTimeOffset> ExDates = new();
    }

    /// <summary>Parses a feed and expands recurrences into [from, to]. Sorted by start, capped.</summary>
    public static IReadOnlyList<CalendarEvent> Parse(string? ics, DateTimeOffset from, DateTimeOffset to, int maxEvents = 200)
    {
        var result = new List<CalendarEvent>();
        if (string.IsNullOrWhiteSpace(ics)) return result;

        foreach (var raw in ParseRaw(ics))
        {
            foreach (var occ in Expand(raw, from, to))
                result.Add(new CalendarEvent(raw.Uid, raw.Summary, raw.Location, occ.start, occ.end, raw.AllDay));
            if (result.Count >= maxEvents * 4) break; // safety valve
        }

        return result
            .Where(e => e.End > from && e.Start <= to)
            .OrderBy(e => e.Start)
            .Take(maxEvents)
            .ToList();
    }

    private static IEnumerable<RawEvent> ParseRaw(string ics)
    {
        string unfolded = Regex.Replace(ics, "\r?\n[ \t]", ""); // folded lines
        RawEvent? cur = null;

        foreach (string line in unfolded.Split('\n'))
        {
            string l = line.TrimEnd('\r');
            if (l.Equals("BEGIN:VEVENT", StringComparison.OrdinalIgnoreCase)) { cur = new RawEvent(); continue; }
            if (l.Equals("END:VEVENT", StringComparison.OrdinalIgnoreCase))
            {
                if (cur != null && cur.Start != default) yield return cur;
                cur = null;
                continue;
            }
            if (cur == null) continue;

            int colon = l.IndexOf(':');
            if (colon < 0) continue;
            string namePart = l[..colon];
            string value = l[(colon + 1)..];
            string name = namePart.Split(';')[0].Trim().ToUpperInvariant();

            switch (name)
            {
                case "UID": cur.Uid = value.Trim(); break;
                case "SUMMARY": cur.Summary = Unescape(value.Trim()); break;
                case "LOCATION": cur.Location = Unescape(value.Trim()); break;
                case "RRULE": cur.RRule = value.Trim(); break;
                case "DTSTART":
                    if (TryParseDate(value, namePart, out var ds, out bool ad)) { cur.Start = ds; cur.AllDay = ad; }
                    break;
                case "DTEND":
                    if (TryParseDate(value, namePart, out var de, out _)) cur.End = de;
                    break;
                case "DURATION":
                    if (TryParseDuration(value, out var dur)) cur.End = cur.Start + dur;
                    break;
                case "EXDATE":
                    foreach (string part in value.Split(','))
                        if (TryParseDate(part.Trim(), namePart, out var dx, out _)) cur.ExDates.Add(dx);
                    break;
            }
        }
    }

    private static string Unescape(string s) => s
        .Replace("\\n", "\n").Replace("\\N", "\n")
        .Replace("\\,", ",").Replace("\\;", ";")
        .Replace("\\\\", "\\");

    /// <summary>Parses an ICS date(-time): DATE (all-day), DATE-TIME floating, or UTC (...Z).</summary>
    public static bool TryParseDate(string value, string? namePart, out DateTimeOffset result, out bool allDay)
    {
        result = default;
        allDay = false;
        value = value.Trim();
        if (value.Length == 0) return false;

        bool isDate = value.Length == 8 && value.All(char.IsDigit)
                      || (namePart?.Contains("VALUE=DATE", StringComparison.OrdinalIgnoreCase) == true && !value.Contains('T'));
        if (isDate)
        {
            if (DateTime.TryParseExact(value, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
            {
                result = new DateTimeOffset(d, TimeSpan.Zero).ToLocalTime();
                // Keep all-day at local midnight of that calendar day.
                result = new DateTimeOffset(d.Year, d.Month, d.Day, 0, 0, 0, TimeZoneInfo.Local.GetUtcOffset(d));
                allDay = true;
                return true;
            }
            return false;
        }

        bool utc = value.EndsWith("Z", StringComparison.OrdinalIgnoreCase);
        string core = utc ? value[..^1] : value;
        string fmt = core.Contains('T') ? "yyyyMMddTHHmmss" : "yyyyMMddHHmmss";
        if (core.Length == 15 && core[8] == 'T') core = core[..8] + core[9..]; // tolerate separators? no-op safeguard
        if (!DateTime.TryParseExact(core, "yyyyMMddTHHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt)
            && !DateTime.TryParseExact(core, fmt, CultureInfo.InvariantCulture, DateTimeStyles.None, out dt))
            return false;

        result = utc
            ? new DateTimeOffset(DateTime.SpecifyKind(dt, DateTimeKind.Utc))
            : new DateTimeOffset(dt, TimeZoneInfo.Local.GetUtcOffset(dt));
        return true;
    }

    private static bool TryParseDuration(string value, out TimeSpan duration)
    {
        duration = TimeSpan.Zero;
        var m = Regex.Match(value.Trim(), @"^([+-])?P(?:(\d+)W)?(?:(\d+)D)?(?:T(?:(\d+)H)?(?:(\d+)M)?(?:(\d+)S)?)?$");
        if (!m.Success) return false;
        int sign = m.Groups[1].Value == "-" ? -1 : 1;
        int weeks = GroupInt(m, 2), days = GroupInt(m, 3), hours = GroupInt(m, 4), mins = GroupInt(m, 5), secs = GroupInt(m, 6);
        duration = sign * new TimeSpan(weeks * 7 + days, hours, mins, secs);
        return true;
    }

    private static int GroupInt(Match m, int i) =>
        m.Groups[i].Success && int.TryParse(m.Groups[i].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : 0;

    // ------------------------------------------------------------ expansion

    private static IEnumerable<(DateTimeOffset start, DateTimeOffset end)> Expand(RawEvent raw, DateTimeOffset from, DateTimeOffset to)
    {
        var duration = raw.End > raw.Start ? raw.End - raw.Start
            : raw.AllDay ? TimeSpan.FromDays(1) : TimeSpan.Zero;
        var excluded = new HashSet<DateTimeOffset>(raw.ExDates.Select(d => TruncateToSecond(d)));

        var starts = new List<DateTimeOffset>();
        if (string.IsNullOrWhiteSpace(raw.RRule))
        {
            starts.Add(raw.Start);
        }
        else
        {
            foreach (var s in ExpandRule(raw.Start, ParseRule(raw.RRule), from, to))
                starts.Add(s);
        }

        foreach (var s in starts)
        {
            if (excluded.Contains(TruncateToSecond(s))) continue;
            yield return (s, s + duration);
        }
    }

    private static DateTimeOffset TruncateToSecond(DateTimeOffset t) =>
        new(t.Year, t.Month, t.Day, t.Hour, t.Minute, t.Second, t.Offset);

    private sealed class Rule
    {
        public string Freq = "";
        public int Interval = 1;
        public int? Count;
        public DateTimeOffset? Until;
        public readonly List<(int? ordinal, DayOfWeek day)> ByDay = new();
    }

    private static Rule ParseRule(string rrule)
    {
        var rule = new Rule();
        foreach (string part in rrule.Split(';'))
        {
            int eq = part.IndexOf('=');
            if (eq < 0) continue;
            string key = part[..eq].Trim().ToUpperInvariant();
            string val = part[(eq + 1)..].Trim();
            switch (key)
            {
                case "FREQ": rule.Freq = val.ToUpperInvariant(); break;
                case "INTERVAL":
                    if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out int iv) && iv > 0) rule.Interval = iv;
                    break;
                case "COUNT":
                    if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out int c)) rule.Count = c;
                    break;
                case "UNTIL":
                    if (TryParseDate(val, null, out var u, out _)) rule.Until = u;
                    break;
                case "BYDAY":
                    foreach (string token in val.Split(','))
                    {
                        var m = Regex.Match(token.Trim(), @"^([+-]?\d+)?(MO|TU|WE|TH|FR|SA|SU)$", RegexOptions.IgnoreCase);
                        if (!m.Success) continue;
                        int? ord = m.Groups[1].Success ? int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : null;
                        rule.ByDay.Add((ord, ParseWeekday(m.Groups[2].Value)));
                    }
                    break;
            }
        }
        return rule;
    }

    private static DayOfWeek ParseWeekday(string s) => s.ToUpperInvariant() switch
    {
        "SU" => DayOfWeek.Sunday, "MO" => DayOfWeek.Monday, "TU" => DayOfWeek.Tuesday,
        "WE" => DayOfWeek.Wednesday, "TH" => DayOfWeek.Thursday, "FR" => DayOfWeek.Friday,
        _ => DayOfWeek.Saturday,
    };

    private static IEnumerable<DateTimeOffset> ExpandRule(DateTimeOffset start, Rule rule, DateTimeOffset from, DateTimeOffset to)
    {
        const int maxIter = 500;
        int produced = 0;

        bool Beyond(DateTimeOffset t) =>
            (rule.Count is { } c && produced >= c) ||
            (rule.Until is { } u && t > u) ||
            t > to;

        switch (rule.Freq)
        {
            case "DAILY":
                for (int i = 0; i < maxIter; i++)
                {
                    var t = start.AddDays(i * rule.Interval);
                    if (Beyond(t)) yield break;
                    produced++;
                    if (t + TimeSpan.FromDays(1) > from) yield return t;
                }
                break;

            case "WEEKLY":
            {
                var days = rule.ByDay.Count > 0
                    ? rule.ByDay.Select(b => b.day).Distinct().OrderBy(d => ((int)d + 6) % 7).ToList() // Mon..Sun
                    : new List<DayOfWeek> { start.DayOfWeek };
                var timeOfDay = start.TimeOfDay;
                var firstMonday = start.Date.AddDays(-(((int)start.DayOfWeek + 6) % 7));
                for (int w = 0; w < maxIter && produced < (rule.Count ?? int.MaxValue); w++)
                {
                    var weekStart = firstMonday.AddDays(w * 7 * rule.Interval);
                    if (weekStart > to) yield break;
                    foreach (var day in days)
                    {
                        var t = new DateTimeOffset(weekStart.AddDays(((int)day + 6) % 7).Date + timeOfDay, start.Offset);
                        if (t < start) continue;
                        if (Beyond(t)) yield break;
                        produced++;
                        if (t + TimeSpan.FromDays(1) > from) yield return t;
                    }
                }
                break;
            }

            case "MONTHLY":
                for (int i = 0; i < maxIter; i++)
                {
                    var month = new DateTime(start.Year, start.Month, 1).AddMonths(i * rule.Interval);
                    if (month > to.DateTime) yield break;
                    foreach (var t in MonthlyOccurrences(month, start, rule))
                    {
                        if (Beyond(t)) yield break;
                        produced++;
                        if (t + TimeSpan.FromDays(1) > from) yield return t;
                    }
                }
                break;

            case "YEARLY":
                for (int i = 0; i < maxIter; i++)
                {
                    int year = start.Year + i * rule.Interval;
                    if (year > to.Year) yield break;
                    // BYDAY with ordinals applies per month of DTSTART; otherwise same month/day.
                    var candidates = new List<DateTimeOffset>();
                    if (rule.ByDay.Count > 0)
                    {
                        var month = new DateTime(year, start.Month, 1);
                        candidates.AddRange(MonthlyOccurrences(month, start, rule));
                    }
                    else
                    {
                        int day = Math.Min(start.Day, DateTime.DaysInMonth(year, start.Month));
                        candidates.Add(new DateTimeOffset(year, start.Month, day, start.Hour, start.Minute, start.Second, start.Offset));
                    }
                    foreach (var t in candidates)
                    {
                        if (Beyond(t)) yield break;
                        produced++;
                        if (t + TimeSpan.FromDays(1) > from) yield return t;
                    }
                }
                break;

            default:
                yield return start;
                break;
        }
    }

    private static IEnumerable<DateTimeOffset> MonthlyOccurrences(DateTime monthStart, DateTimeOffset start, Rule rule)
    {
        var timeOfDay = start.TimeOfDay;
        if (rule.ByDay.Count == 0)
        {
            int day = Math.Min(start.Day, DateTime.DaysInMonth(monthStart.Year, monthStart.Month));
            yield return new DateTimeOffset(monthStart.Year, monthStart.Month, day, 0, 0, 0, start.Offset) + timeOfDay;
            yield break;
        }

        foreach (var (ordinal, weekday) in rule.ByDay)
        {
            var dates = new List<DateTime>();
            int daysInMonth = DateTime.DaysInMonth(monthStart.Year, monthStart.Month);
            for (int d = 1; d <= daysInMonth; d++)
            {
                var dt = new DateTime(monthStart.Year, monthStart.Month, d);
                if (dt.DayOfWeek == weekday) dates.Add(dt);
            }
            DateTime? pick = ordinal switch
            {
                null => dates.FirstOrDefault(),
                > 0 => ordinal.Value <= dates.Count ? dates[ordinal.Value - 1] : null,
                < 0 => -ordinal.Value <= dates.Count ? dates[^ordinal.Value] : null,
                _ => null,
            };
            if (pick is { } p)
                yield return new DateTimeOffset(p.Date + timeOfDay, start.Offset);
        }
    }

    /// <summary>Human label: "now", "in 12 min", "in 2 h", "all day", past → clock time.</summary>
    public static string StartsIn(CalendarEvent e, DateTimeOffset now)
    {
        if (e.AllDay) return "all day";
        var d = e.Start - now;
        if (d <= TimeSpan.Zero) return e.End > now ? "now" : e.Start.ToString("HH:mm");
        if (d.TotalMinutes < 1) return "now";
        if (d.TotalMinutes < 60) return $"in {(int)d.TotalMinutes} min";
        if (d.TotalHours < 24) return $"in {(int)d.TotalHours} h";
        return e.Start.ToString("ddd HH:mm");
    }
}

/// <summary>
/// Fetches public ICS feeds (https only, size-capped), merges them, and keeps the
/// next 7 days of events. Failures degrade to an empty list. <see cref="Changed"/>
/// is raised on a thread-pool thread; marshal to the UI in the handler.
/// </summary>
public sealed class CalendarService
{
    private static readonly HttpClient Http = CreateClient();
    private const int MaxFeedBytes = 2 * 1024 * 1024;

    public IReadOnlyList<CalendarEvent> Upcoming { get; private set; } = Array.Empty<CalendarEvent>();
    public DateTime LastRefresh { get; private set; } = DateTime.MinValue;

    public event Action? Changed;

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("NotchyReimagined/1.0");
        return client;
    }

    public async Task RefreshAsync(Settings settings, bool force = false)
    {
        if (!settings.ShowCalendar || settings.CalendarUrls.Count == 0)
        {
            if (Upcoming.Count > 0) { Upcoming = Array.Empty<CalendarEvent>(); Changed?.Invoke(); }
            return;
        }
        if (!force && LastRefresh != DateTime.MinValue &&
            DateTime.Now - LastRefresh < TimeSpan.FromMinutes(settings.CalendarRefreshMinutes))
            return;

        var from = DateTimeOffset.Now.AddMinutes(-15);
        var to = DateTimeOffset.Now.AddDays(7);
        var merged = new List<CalendarEvent>();

        foreach (string url in settings.CalendarUrls)
        {
            try
            {
                using var resp = await Http.GetAsync(url).ConfigureAwait(false);
                if (!resp.IsSuccessStatusCode) continue;
                string text = await ReadCappedAsync(resp).ConfigureAwait(false);
                merged.AddRange(IcsParser.Parse(text, from, to));
            }
            catch (Exception ex)
            {
                Log.Error(ex);
            }
        }

        Upcoming = merged
            .GroupBy(e => e.Uid + "|" + e.Start.ToUnixTimeSeconds())
            .Select(g => g.First())
            .OrderBy(e => e.Start)
            .Take(200)
            .ToList();
        LastRefresh = DateTime.Now;
        Changed?.Invoke();
    }

    private static async Task<string> ReadCappedAsync(HttpResponseMessage resp)
    {
        using var stream = await resp.Content.ReadAsStreamAsync().ConfigureAwait(false);
        using var ms = new MemoryStream();
        var buffer = new byte[8192];
        int read;
        while ((read = await stream.ReadAsync(buffer).ConfigureAwait(false)) > 0)
        {
            ms.Write(buffer, 0, read);
            if (ms.Length > MaxFeedBytes) break;
        }
        return Encoding.UTF8.GetString(ms.ToArray());
    }
}
