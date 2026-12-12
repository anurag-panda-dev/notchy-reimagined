using System;
using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace NotchyReimagined;

/// <summary>GitHub release payload (only the fields we need).</summary>
public sealed class GitHubRelease
{
    [JsonPropertyName("tag_name")] public string? TagName { get; set; }
    [JsonPropertyName("name")] public string? Name { get; set; }
    [JsonPropertyName("html_url")] public string? HtmlUrl { get; set; }
    [JsonPropertyName("prerelease")] public bool Prerelease { get; set; }
    [JsonPropertyName("draft")] public bool Draft { get; set; }
}

/// <summary>
/// Checks GitHub releases for a newer Notchy Reimagined. Version comparison is pure
/// and unit tested; the fetch is thin and never throws.
/// </summary>
public sealed class UpdateChecker
{
    public const string Repo = "anurag-panda-dev/notchy-reimagined";
    public const string LatestApiUrl = "https://api.github.com/repos/" + Repo + "/releases/latest";

    private static readonly HttpClient Http = CreateClient();
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    /// <summary>Raised on a thread-pool thread when a newer release exists.</summary>
    public event Action<string, string>? UpdateAvailable;

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("NotchyReimagined/1.0");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }

    /// <summary>Parses "v1.2.3" / "1.2" into (major, minor, patch); missing parts are 0. Pure.</summary>
    public static bool TryParseVersion(string? text, out (int major, int minor, int patch) version)
    {
        version = (0, 0, 0);
        if (string.IsNullOrWhiteSpace(text)) return false;
        string t = text.Trim().TrimStart('v', 'V');
        // Drop build metadata / prerelease suffix for the numeric comparison.
        int dash = t.IndexOfAny(new[] { '-', '+' });
        if (dash >= 0) t = t[..dash];
        string[] parts = t.Split('.');
        if (parts.Length == 0 || parts.Length > 3) return false;
        int[] nums = { 0, 0, 0 };
        for (int i = 0; i < parts.Length; i++)
        {
            if (!int.TryParse(parts[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out nums[i])) return false;
            if (nums[i] < 0) return false;
        }
        version = (nums[0], nums[1], nums[2]);
        return true;
    }

    /// <summary>True when <paramref name="candidate"/> is a strictly newer version than <paramref name="current"/>.</summary>
    public static bool IsNewer(string? candidate, string? current)
    {
        if (!TryParseVersion(candidate, out var c)) return false;
        if (!TryParseVersion(current, out var cur)) return true; // unknown current → offer the update
        return c.CompareTo(cur) > 0;
    }

    /// <summary>Fetches the latest release; raises <see cref="UpdateAvailable"/> when newer. Never throws.</summary>
    public async Task CheckAsync(string currentVersion)
    {
        try
        {
            using var resp = await Http.GetAsync(LatestApiUrl).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode) return;
            var release = JsonSerializer.Deserialize<GitHubRelease>(
                await resp.Content.ReadAsStringAsync().ConfigureAwait(false), JsonOptions);
            if (release == null || release.Prerelease || release.Draft) return;
            if (string.IsNullOrWhiteSpace(release.TagName) || string.IsNullOrWhiteSpace(release.HtmlUrl)) return;
            if (IsNewer(release.TagName, currentVersion))
                UpdateAvailable?.Invoke(release.TagName.Trim(), release.HtmlUrl.Trim());
        }
        catch (Exception ex)
        {
            Log.Error(ex);
        }
    }
}
