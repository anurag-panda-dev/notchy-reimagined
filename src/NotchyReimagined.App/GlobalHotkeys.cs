using System;
using System.Windows.Interop;

namespace NotchyReimagined;

/// <summary>Actions a global hotkey can trigger.</summary>
public enum HotkeyAction { ToggleIsland, PlayPause, Next, Previous, Screenshot }

/// <summary>
/// Global hotkeys via RegisterHotKey on a hidden message-only window (HwndSource).
/// Registration failures (combo already taken by another app) are logged and that
/// hotkey is skipped — the island keeps working. Actions fire on the UI thread.
/// </summary>
public sealed class GlobalHotkeys : IDisposable
{
    private const int WM_HOTKEY = 0x0312;

    private HwndSource? _source;
    private readonly int[] _registered = new int[5]; // HotkeyAction order → hotkey id (0 = none)

    /// <summary>Raised on the UI thread when a hotkey fires.</summary>
    public event Action<HotkeyAction>? Pressed;

    /// <summary>(Re)registers all hotkeys from settings. Safe to call repeatedly.</summary>
    public void Apply(Settings s)
    {
        UnregisterAll();
        if (!s.GlobalHotkeys) return;

        EnsureSource();
        Register(HotkeyAction.ToggleIsland, s.HotkeyToggleIsland);
        Register(HotkeyAction.PlayPause, s.HotkeyPlayPause);
        Register(HotkeyAction.Next, s.HotkeyNext);
        Register(HotkeyAction.Previous, s.HotkeyPrev);
        Register(HotkeyAction.Screenshot, s.ScreenshotHotkey);
    }

    private void EnsureSource()
    {
        if (_source != null) return;
        var parameters = new HwndSourceParameters("NotchyReimagined.Hotkeys")
        {
            ParentWindow = IntPtr.Zero,
            WindowStyle = 0,
            ExtendedWindowStyle = 0x00000080, // WS_EX_TOOLWINDOW
            UsesPerPixelTransparency = false,
        };
        _source = new HwndSource(parameters);
        _source.AddHook(WndProc);
    }

    private void Register(HotkeyAction action, string? combo)
    {
        if (string.IsNullOrWhiteSpace(combo)) return;
        if (!HotkeyParser.TryParse(combo, out uint mods, out byte vk))
        {
            Log.Info($"Hotkey '{combo}' for {action} is invalid — skipped.");
            return;
        }
        int id = (int)action + 1;
        IntPtr hwnd = _source!.Handle;
        if (Native.RegisterHotKey(hwnd, id, mods, vk))
        {
            _registered[(int)action] = id;
        }
        else
        {
            Log.Info($"Hotkey '{HotkeyParser.Format(combo)}' for {action} is already in use — skipped.");
        }
    }

    private void UnregisterAll()
    {
        if (_source == null) return;
        IntPtr hwnd = _source.Handle;
        foreach (int id in _registered)
            if (id != 0) Native.UnregisterHotKey(hwnd, id);
        Array.Clear(_registered, 0, _registered.Length);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY)
        {
            int id = wParam.ToInt32();
            foreach (HotkeyAction action in Enum.GetValues<HotkeyAction>())
            {
                if (_registered[(int)action] == id)
                {
                    handled = true;
                    Pressed?.Invoke(action);
                    break;
                }
            }
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        UnregisterAll();
        if (_source != null)
        {
            _source.RemoveHook(WndProc);
            _source.Dispose();
            _source = null;
        }
    }
}
