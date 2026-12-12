using System;
using System.Collections.Generic;
using System.Globalization;

namespace NotchyReimagined;

/// <summary>
/// Parses "Ctrl+Alt+N"-style hotkey strings into a Win32 modifier mask + virtual-key
/// code, and formats them back. Pure — unit tested. Supported keys: A–Z, 0–9,
/// F1–F12, Space, arrows, Home/End/PgUp/PgDn, Insert/Delete, Tab, Esc, and common
/// punctuation ( , . / ; ' [ ] \ - = ` ). At least one modifier is required.
/// </summary>
public static class HotkeyParser
{
    // Win32 modifier bits (RegisterHotKey MOD_*).
    public const uint ModAlt = 0x0001;
    public const uint ModControl = 0x0002;
    public const uint ModShift = 0x0004;
    public const uint ModWin = 0x0008;

    private static readonly Dictionary<string, byte> KeyCodes = BuildKeyCodes();

    private static Dictionary<string, byte> BuildKeyCodes()
    {
        var d = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase);
        for (byte c = (byte)'A'; c <= (byte)'Z'; c++) d[c.ToString()] = c;
        for (byte c = (byte)'0'; c <= (byte)'9'; c++) d[c.ToString()] = c;
        for (int i = 1; i <= 12; i++) d["F" + i] = (byte)(0x70 + i - 1); // VK_F1..VK_F12
        d["Space"] = 0x20; d["SPACEBAR"] = 0x20;
        d["Left"] = 0x25; d["Up"] = 0x26; d["Right"] = 0x27; d["Down"] = 0x28;
        d["Home"] = 0x24; d["End"] = 0x23;
        d["PageUp"] = 0x21; d["PgUp"] = 0x21;
        d["PageDown"] = 0x22; d["PgDn"] = 0x22;
        d["Insert"] = 0x2D; d["Ins"] = 0x2D;
        d["Delete"] = 0x2E; d["Del"] = 0x2E;
        d["Tab"] = 0x09;
        d["Escape"] = 0x1B; d["Esc"] = 0x1B;
        d["Return"] = 0x0D; d["Enter"] = 0x0D;
        d["Backspace"] = 0x08; d["Back"] = 0x08;
        d[","] = 0xBC; d["."] = 0xBE; d["/"] = 0xBF;
        d[";"] = 0xBA; d["'"] = 0xDE;
        d["["] = 0xDB; d["]"] = 0xDD; d["\\"] = 0xDC;
        d["-"] = 0xBD; d["="] = 0xBB; d["`"] = 0xC0;
        return d;
    }

    /// <summary>Parses a combo; returns false (mods/vk zeroed) when invalid.</summary>
    public static bool TryParse(string? text, out uint mods, out byte vk)
    {
        mods = 0;
        vk = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;

        string[] parts = text.Split('+');
        byte key = 0;
        bool haveKey = false;
        foreach (string raw in parts)
        {
            string p = raw.Trim();
            if (p.Length == 0) return false;
            switch (p.ToLowerInvariant())
            {
                case "ctrl": case "control": mods |= ModControl; break;
                case "alt": mods |= ModAlt; break;
                case "shift": mods |= ModShift; break;
                case "win": case "windows": case "meta": mods |= ModWin; break;
                default:
                    if (haveKey) return false; // two keys
                    if (!KeyCodes.TryGetValue(p, out key)) return false;
                    haveKey = true;
                    break;
            }
        }
        if (!haveKey || mods == 0) return false;
        vk = key;
        return true;
    }

    public static bool IsValid(string? text) => TryParse(text, out _, out _);

    /// <summary>Canonical display form, or null when the combo is invalid.</summary>
    public static string? Format(string? text)
    {
        if (!TryParse(text, out uint mods, out byte vk)) return null;
        var parts = new List<string>(4);
        if ((mods & ModControl) != 0) parts.Add("Ctrl");
        if ((mods & ModAlt) != 0) parts.Add("Alt");
        if ((mods & ModShift) != 0) parts.Add("Shift");
        if ((mods & ModWin) != 0) parts.Add("Win");
        parts.Add(KeyName(vk));
        return string.Join("+", parts);
    }

    private static string KeyName(byte vk) => vk switch
    {
        >= (byte)'A' and <= (byte)'Z' => ((char)vk).ToString(),
        >= (byte)'0' and <= (byte)'9' => ((char)vk).ToString(),
        0x20 => "Space",
        0x25 => "Left", 0x26 => "Up", 0x27 => "Right", 0x28 => "Down",
        0x24 => "Home", 0x23 => "End",
        0x21 => "PageUp", 0x22 => "PageDown",
        0x2D => "Insert", 0x2E => "Delete",
        0x09 => "Tab", 0x1B => "Esc", 0x0D => "Enter", 0x08 => "Backspace",
        0xBC => ",", 0xBE => ".", 0xBF => "/",
        0xBA => ";", 0xDE => "'",
        0xDB => "[", 0xDD => "]", 0xDC => "\\",
        0xBD => "-", 0xBB => "=", 0xC0 => "`",
        >= 0x70 and <= 0x7B => "F" + (vk - 0x70 + 1).ToString(CultureInfo.InvariantCulture),
        _ => "Key" + vk.ToString(CultureInfo.InvariantCulture),
    };
}
