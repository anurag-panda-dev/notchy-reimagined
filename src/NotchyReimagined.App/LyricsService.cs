using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace NotchyReimagined;

/// <summary>One timed lyric line. Empty text = an instrumental gap.</summary>
public sealed record LyricLine(TimeSpan Time, string Text);

/// <summary>
/// LRCLIB (lrclib.net) response. Pure model — the JSON mapping is unit tested
/// indirectly through <see cref="LrcParser"/>; network code lives in <see cref="LyricsService"/>.
/// </summary>
public sealed class LrcLibTrack
{
    [JsonPropertyName("id")] public int Id { get; set; }
    [JsonPropertyName("trackName")] public string? TrackName { get; set; }
    [JsonPropertyName("artistName")] public string? ArtistName { get; set; }
    [JsonPropertyName("albumName")] public string? AlbumName { get; set; }
    [JsonPropertyName("duration")] public double Duration { get; set; }
    [JsonPropertyName("instrumental")] public bool Instrumental { get; set; }
    [JsonPropertyName("plainLyrics")] public string? PlainLyrics { get; set; }
    [JsonPropertyName("syncedLyrics")] public string? SyncedLyrics { get; set; }
}

/// <summary>
/// LRC parser: `[mm:ss.xx]` timestamps (multiple per line allowed), an `[offset:+ms]`
/// tag that shifts every line, untimed lines ignored, empty-text lines kept as gaps.
/// Pure — unit tested.
/// </summary>
public static class LrcParser
{
    private static readonly Regex Timestamp = new(
        @"\[(\d{1,3}):(\d{2})(?:[.:](\d{1,3}))?\]", RegexOptions.Compiled);
    private static readonly Regex OffsetTag = new(
        @"\[offset:\s*([+-]?\d+)\s*\]", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static IReadOnlyList<LyricLine> Parse(string? lrc)
    {
        var lines = new List<LyricLine>();
        if (string.IsNullOrWhiteSpace(lrc)) return lines;

        long offsetMs = 0;
        var m = OffsetTag.Match(lrc);
        if (m.Success && long.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long v))
            offsetMs = v;

        foreach (string raw in lrc.Split('\n'))
        {
            var stamps = Timestamp.Matches(raw);
            if (stamps.Count == 0) continue; // untimed / metadata line
            string text = Timestamp.Replace(raw, "").Trim();
            foreach (Match s in stamps)
            {
                int min = int.Parse(s.Groups[1].Value, CultureInfo.InvariantCulture);
                int sec = int.Parse(s.Groups[2].Value, CultureInfo.InvariantCulture);
                int ms = 0;
                if (s.Groups[3].Success)
                {
                    string f = s.Groups[3].Value;
                    ms = int.Parse(f.PadRight(3, '0'), CultureInfo.InvariantCulture); // .5 → 500ms
                }
                var t = TimeSpan.FromMilliseconds(min * 60000L + sec * 1000L + ms + offsetMs);
                if (t < TimeSpan.Zero) t = TimeSpan.Zero;
                lines.Add(new LyricLine(t, text));
            }
        }
        lines.Sort((a, b) => a.Time.CompareTo(b.Time));
        return lines;
    }

    /// <summary>Index of the line active at <paramref name="position"/> (last line at or before it), or -1.</summary>
    public static int IndexAt(IReadOnlyList<LyricLine> lines, TimeSpan position)
    {
        int lo = 0, hi = lines.Count - 1, best = -1;
        while (lo <= hi)
        {
            int mid = lo + (hi - lo) / 2;
            if (lines[mid].Time <= position) { best = mid; lo = mid + 1; }
            else hi = mid - 1;
        }
        return best;
    }

    public static string LineAt(IReadOnlyList<LyricLine> lines, TimeSpan position)
    {
        int i = IndexAt(lines, position);
        return i >= 0 ? lines[i].Text : "";
    }
}

/// <summary>
/// Fetches synced lyrics for the current GSMTC track from LRCLIB (free, no key).
/// Results are cached by title|artist|duration; failures are silent (no lyrics line).
/// The fetch is debounced by the caller (App) on track change.
/// </summary>
public sealed class LyricsService
{
    private static readonly HttpClient Http = CreateClient();
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private readonly Dictionary<string, IReadOnlyList<LyricLine>> _cache = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<LyricLine> Current { get; private set; } = Array.Empty<LyricLine>();
    public string CurrentKey { get; private set; } = "";

    /// <summary>Raised on a thread-pool thread when <see cref="Current"/> changes; marshal to UI in the handler.</summary>
    public event Action? Changed;

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("NotchyReimagined/1.0 (https://github.com/anurag-panda-dev/notchy-reimagined)");
        return client;
    }

    public static string KeyFor(string title, string artist, TimeSpan duration) =>
        $"{title?.Trim()}|{artist?.Trim()}|{(int)duration.TotalSeconds}";

    /// <summary>Returns cached lines for the key, or null when not fetched yet.</summary>
    public IReadOnlyList<LyricLine>? Cached(string key) =>
        _cache.TryGetValue(key, out var lines) ? lines : null;

    /// <summary>
    /// Ensures lyrics for the track are loaded (cache first, then LRCLIB /api/get,
    /// falling back to /api/search). Sets <see cref="Current"/> and raises <see cref="Changed"/>
    /// when the track's lyrics arrive. Never throws.
    /// </summary>
    public async Task EnsureAsync(string title, string artist, string album, TimeSpan duration)
    {
        string key = KeyFor(title, artist, duration);
        if (key == CurrentKey) return;
        CurrentKey = key;

        if (_cache.TryGetValue(key, out var cached))
        {
            Current = cached;
            Changed?.Invoke();
            return;
        }

        var lines = await FetchAsync(title, artist, album, duration).ConfigureAwait(false);
        if (key != CurrentKey) return; // track moved on meanwhile
        _cache[key] = lines;
        Current = lines;
        Changed?.Invoke();
    }

    private async Task<IReadOnlyList<LyricLine>> FetchAsync(string title, string artist, string album, TimeSpan duration)
    {
        try
        {
            string url = "https://lrclib.net/api/get?track_name=" + Uri.EscapeDataString(title)
                       + "&artist_name=" + Uri.EscapeDataString(artist);
            if (!string.IsNullOrWhiteSpace(album)) url += "&album_name=" + Uri.EscapeDataString(album);
            if (duration > TimeSpan.Zero) url += "&duration=" + ((int)duration.TotalSeconds).ToString(CultureInfo.InvariantCulture);

            using var resp = await Http.GetAsync(url).ConfigureAwait(false);
            if (resp.IsSuccessStatusCode)
            {
                var track = JsonSerializer.Deserialize<LrcLibTrack>(
                    await resp.Content.ReadAsStringAsync().ConfigureAwait(false), JsonOptions);
                var parsed = ParseTrack(track);
                if (parsed.Count > 0) return parsed;
            }

            // Fallback: search and take the first hit with synced lyrics.
            string search = "https://lrclib.net/api/search?track_name=" + Uri.EscapeDataString(title)
                          + "&artist_name=" + Uri.EscapeDataString(artist);
            using var resp2 = await Http.GetAsync(search).ConfigureAwait(false);
            if (resp2.IsSuccessStatusCode)
            {
                var hits = JsonSerializer.Deserialize<List<LrcLibTrack>>(
                    await resp2.Content.ReadAsStringAsync().ConfigureAwait(false), JsonOptions);
                if (hits != null)
                    foreach (var hit in hits)
                    {
                        var parsed = ParseTrack(hit);
                        if (parsed.Count > 0) return parsed;
                    }
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex);
        }
        return Array.Empty<LyricLine>();
    }

    private static IReadOnlyList<LyricLine> ParseTrack(LrcLibTrack? track)
    {
        if (track == null || track.Instrumental) return Array.Empty<LyricLine>();
        if (!string.IsNullOrWhiteSpace(track.SyncedLyrics)) return LrcParser.Parse(track.SyncedLyrics);
        return Array.Empty<LyricLine>(); // plain lyrics have no timing — the island shows nothing
    }

    /// <summary>The lyric line at a playback position (empty when none/instrumental gap).</summary>
    public string LineAt(TimeSpan position) => LrcParser.LineAt(Current, position);

    /// <summary>Previous line (for the dimmed line above), or "".</summary>
    public string PreviousLineAt(TimeSpan position)
    {
        int i = LrcParser.IndexAt(Current, position);
        return i > 0 ? Current[i - 1].Text : "";
    }
}
