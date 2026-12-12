using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace NotchyReimagined;

/// <summary>One copied text kept in the clipboard history.</summary>
public sealed class ClipboardItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Text { get; set; } = "";
    public string App { get; set; } = "";
    public DateTime Time { get; set; } = DateTime.Now;

    /// <summary>One-line preview for lists/cards.</summary>
    public string Preview => App.Preview(Text);
}

/// <summary>
/// Text clipboard history (adapted from the reference Notchy's ClipboardService,
/// text-only): newest first, re-copying an item moves it back to the front instead
/// of duplicating it, capped by count and per-item length, persisted as JSON in
/// %AppData%\NotchyReimagined\clipboard.json (atomic write, like Settings).
/// </summary>
public sealed class ClipboardHistory
{
    /// <summary>Very long texts are kept cut at this size.</summary>
    public const int MaxTextLength = 100_000;

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private static readonly Regex HexColor = new(
        "^#(?:[0-9a-fA-F]{3}|[0-9a-fA-F]{6}|[0-9a-fA-F]{8})$", RegexOptions.Compiled);
    private static readonly Regex RgbColor = new(
        "^rgb\\(\\s*\\d{1,3}\\s*,\\s*\\d{1,3}\\s*,\\s*\\d{1,3}\\s*\\)$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private readonly List<ClipboardItem> _items = new();
    private readonly string _filePath;
    private readonly int _maxItems;

    public ClipboardHistory(string? filePath = null, int maxItems = 50)
    {
        _filePath = filePath ?? Path.Combine(Settings.Folder, "clipboard.json");
        _maxItems = Math.Clamp(maxItems, 0, 500);
    }

    /// <summary>Kept items, newest first.</summary>
    public IReadOnlyList<ClipboardItem> Items => _items;

    public int MaxItems => _maxItems;

    /// <summary>The history changed (added, removed, cleared, loaded).</summary>
    public event Action? Changed;

    /// <summary>Adds a copied text. Returns false when nothing was kept (empty text or history disabled).</summary>
    public bool Add(string? text, string app = "", DateTime? time = null)
    {
        if (_maxItems <= 0) return false;
        string value = (text ?? "").Trim();
        if (value.Length == 0) return false;
        if (value.Length > MaxTextLength) value = value[..MaxTextLength];

        _items.RemoveAll(i => i.Text == value);
        _items.Insert(0, new ClipboardItem
        {
            Text = value,
            App = app ?? "",
            Time = time ?? DateTime.Now,
        });
        while (_items.Count > _maxItems) _items.RemoveAt(_items.Count - 1);
        Save();
        Changed?.Invoke();
        return true;
    }

    public void Remove(Guid id)
    {
        if (_items.RemoveAll(i => i.Id == id) == 0) return;
        Save();
        Changed?.Invoke();
    }

    public void Clear()
    {
        if (_items.Count == 0) return;
        _items.Clear();
        Save();
        Changed?.Invoke();
    }

    public void Load()
    {
        try
        {
            if (!File.Exists(_filePath)) return;
            var loaded = JsonSerializer.Deserialize<List<ClipboardItem>>(File.ReadAllText(_filePath), JsonOptions);
            if (loaded == null) return;
            _items.Clear();
            _items.AddRange(loaded.Where(i => !string.IsNullOrWhiteSpace(i.Text)).Take(_maxItems));
            Changed?.Invoke();
        }
        catch (Exception ex) { Log.Error(ex); }
    }

    public void Save()
    {
        try
        {
            string dir = Path.GetDirectoryName(_filePath) ?? "";
            if (dir.Length > 0) Directory.CreateDirectory(dir);
            var tmp = _filePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(_items, JsonOptions));
            File.Move(tmp, _filePath, overwrite: true);
        }
        catch (Exception ex) { Log.Error(ex); }
    }

    // ---- classification (pure — unit tested) --------------------------------

    public static bool IsLink(string? text)
    {
        string t = (text ?? "").Trim();
        if (t.Length == 0 || t.Any(char.IsWhiteSpace)) return false;
        return t.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || t.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            || t.StartsWith("www.", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsColor(string? text)
    {
        string t = (text ?? "").Trim();
        return HexColor.IsMatch(t) || RgbColor.IsMatch(t);
    }

    public static string KindLabel(string? text) =>
        IsLink(text) ? "Link" : IsColor(text) ? "Colour" : "Text";
}
