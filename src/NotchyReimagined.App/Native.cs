using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace NotchyReimagined;

/// <summary>
/// Win32 interop: multi-monitor geometry, DPI, topmost/no-activate window styles,
/// fullscreen detection and notification sound. All P/Invoke signatures follow the
/// standard Win32 ABI (verified against the public Windows SDK headers).
/// </summary>
internal static class Native
{
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left, Top, Right, Bottom;
        public int Width => Right - Left;
        public int Height => Bottom - Top;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private const uint SWP_NOSIZE = 0x0001, SWP_NOMOVE = 0x0002, SWP_NOACTIVATE = 0x0010, SWP_NOOWNERZORDER = 0x0200;
    private const int GWL_EXSTYLE = -20;
    private const long WS_EX_TOPMOST = 0x00000008, WS_EX_TOOLWINDOW = 0x00000080,
                       WS_EX_APPWINDOW = 0x00040000, WS_EX_NOACTIVATE = 0x08000000;
    private const uint MONITOR_DEFAULTTOPRIMARY = 1, MONITOR_DEFAULTTONEAREST = 2;
    private const uint SND_ASYNC = 0x0001, SND_NODEFAULT = 0x0002, SND_ALIAS = 0x00010000, SND_FILENAME = 0x00020000;

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] private static extern IntPtr GetDesktopWindow();
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT point);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hWnd, uint flags);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(POINT pt, uint flags);
    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")] private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO info);
    [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(IntPtr hMonitor, int dpiType, out uint dpiX, out uint dpiY);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int index, IntPtr value);
    [DllImport("user32.dll", EntryPoint = "GetClassNameW", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hWnd, StringBuilder name, int max);
    [DllImport("winmm.dll", EntryPoint = "PlaySoundW", CharSet = CharSet.Unicode)] private static extern bool PlaySoundApi(string? sound, IntPtr module, uint flags);
    [DllImport("shell32.dll")] private static extern int SHQueryUserNotificationState(out int state);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [DllImport("user32.dll")] private static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr hmod, WinEventProc proc, uint idProcess, uint idThread, uint flags);
    [DllImport("user32.dll")] private static extern bool UnhookWinEvent(IntPtr hook);
    [DllImport("user32.dll", SetLastError = true)] public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
    [DllImport("user32.dll", SetLastError = true)] public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    public delegate void WinEventProc(IntPtr hook, uint evt, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);

    private const uint EVENT_SYSTEM_FOREGROUND = 0x0003, WINEVENT_OUTOFCONTEXT = 0x0000, WINEVENT_SKIPOWNPROCESS = 0x0002;
    private const int QUNS_RUNNING_D3D_FULL_SCREEN = 3;

    /// <summary>Notified whenever another window gains focus. Must be called on a thread
    /// with a message pump (the UI thread). Keep the delegate alive while hooked.</summary>
    public static IntPtr HookForegroundChanges(WinEventProc proc) =>
        SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, IntPtr.Zero, proc, 0, 0,
                        WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS);

    public static void Unhook(IntPtr hook)
    {
        if (hook != IntPtr.Zero) UnhookWinEvent(hook);
    }

    /// <summary>Exclusive fullscreen Direct3D app: Windows won't let any window appear above it.</summary>
    public static bool IsExclusiveFullscreen()
    {
        try { return SHQueryUserNotificationState(out int state) == 0 && state == QUNS_RUNNING_D3D_FULL_SCREEN; }
        catch { return false; }
    }

    /// <summary>Window that never steals focus and stays out of Alt+Tab.</summary>
    public static void MakeNoActivateToolWindow(IntPtr hwnd)
    {
        long ex = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
        ex |= WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TOPMOST;
        ex &= ~WS_EX_APPWINDOW;
        SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(ex));
    }

    public static void MakeTopmost(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;
        SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
    }

    public static void PlaceTopmost(IntPtr hwnd, int x, int y, int w, int h)
    {
        SetWindowPos(hwnd, HWND_TOPMOST, x, y, w, h, SWP_NOACTIVATE | SWP_NOOWNERZORDER);
    }

    /// <summary>Physical pixel bounds of the target monitor and its DPI scale (1.0 = 96dpi).</summary>
    public static (RECT bounds, double scale) GetTargetMonitor(bool primary)
    {
        IntPtr mon;
        if (primary)
        {
            mon = MonitorFromPoint(new POINT { X = 0, Y = 0 }, MONITOR_DEFAULTTOPRIMARY);
        }
        else
        {
            IntPtr fg = GetForegroundWindow();
            if (fg != IntPtr.Zero && !IsShellWindow(fg))
            {
                mon = MonitorFromWindow(fg, MONITOR_DEFAULTTONEAREST);
            }
            else
            {
                GetCursorPos(out POINT p);
                mon = MonitorFromPoint(p, MONITOR_DEFAULTTONEAREST);
            }
        }

        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        GetMonitorInfo(mon, ref info);

        uint dpi = 96;
        try
        {
            if (GetDpiForMonitor(mon, 0, out uint dx, out _) == 0 && dx > 0) dpi = dx;
        }
        catch { /* older Windows: assume 96 */ }

        return (info.rcMonitor, dpi / 96.0);
    }

    /// <summary>Does the focused window cover the whole monitor? (game / video fullscreen)</summary>
    public static bool IsForegroundFullscreen()
    {
        IntPtr fg = GetForegroundWindow();
        if (fg == IntPtr.Zero || IsShellWindow(fg)) return false;
        if (!GetWindowRect(fg, out RECT r)) return false;

        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (!GetMonitorInfo(MonitorFromWindow(fg, MONITOR_DEFAULTTONEAREST), ref info)) return false;

        RECT m = info.rcMonitor;
        return r.Left <= m.Left && r.Top <= m.Top && r.Right >= m.Right && r.Bottom >= m.Bottom;
    }

    private static bool IsShellWindow(IntPtr hwnd)
    {
        if (hwnd == GetShellWindow() || hwnd == GetDesktopWindow()) return true;
        var sb = new StringBuilder(64);
        GetClassName(hwnd, sb, sb.Capacity);
        string cls = sb.ToString();
        return cls is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd";
    }

    public static void PlayNotificationSound(string customWav)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(customWav) && File.Exists(customWav))
                PlaySoundApi(customWav, IntPtr.Zero, SND_FILENAME | SND_ASYNC | SND_NODEFAULT);
            else
                PlaySoundApi("Notification.Default", IntPtr.Zero, SND_ALIAS | SND_ASYNC | SND_NODEFAULT);
        }
        catch (Exception ex) { Log.Error(ex); }
    }

    /// <summary>Launch the source app by its AppUserModelID (Store apps and most registered apps).</summary>
    public static void OpenApp(string aumid)
    {
        if (string.IsNullOrWhiteSpace(aumid) || aumid.StartsWith("notchy.", StringComparison.Ordinal)) return;
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", "shell:AppsFolder\\" + aumid) { UseShellExecute = true });
        }
        catch (Exception ex) { Log.Error(ex); }
    }

    public static void OpenUri(string uri)
    {
        try { Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true }); }
        catch (Exception ex) { Log.Error(ex); }
    }

    /// <summary>
    /// Copies a bitmap of the primary monitor to the clipboard (WPF Clipboard).
    /// Retries briefly when another app holds the clipboard open. Returns success.
    /// </summary>
    public static bool CaptureScreenToClipboard()
    {
        try
        {
            var (bounds, _) = GetTargetMonitor(primary: true);
            using var bmp = new System.Drawing.Bitmap(bounds.Width, bounds.Height);
            using (var g = System.Drawing.Graphics.FromImage(bmp))
                g.CopyFromScreen(bounds.Left, bounds.Top, 0, 0, bmp.Size);

            var copy = new System.Windows.Media.Imaging.BitmapImage();
            using (var ms = new MemoryStream())
            {
                bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
                ms.Position = 0;
                copy.BeginInit();
                copy.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                copy.StreamSource = ms;
                copy.EndInit();
                copy.Freeze();
            }

            for (int attempt = 0; attempt < 5; attempt++)
            {
                try
                {
                    System.Windows.Clipboard.SetImage(copy);
                    return true;
                }
                catch (System.Runtime.InteropServices.ExternalException)
                {
                    System.Threading.Thread.Sleep(120); // clipboard busy — retry
                }
            }
            return false;
        }
        catch (Exception ex)
        {
            Log.Error(ex);
            return false;
        }
    }

    /// <summary>Restore (if minimised) and bring a window to the front.</summary>
    public static void FocusWindow(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;
        try
        {
            if (IsIconic(hwnd)) ShowWindow(hwnd, 9); // SW_RESTORE
            SetForegroundWindow(hwnd);
        }
        catch (Exception ex) { Log.Error(ex); }
    }
}
