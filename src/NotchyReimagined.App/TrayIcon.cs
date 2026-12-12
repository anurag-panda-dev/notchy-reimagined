using System;
using Microsoft.Win32;
using Drawing = System.Drawing;
using WinForms = System.Windows.Forms;

namespace NotchyReimagined;

/// <summary>
/// System-tray presence via WinForms NotifyIcon (the app is WPF; WinForms is used only
/// for the tray, which has no WPF equivalent). Left-click toggles the island; the
/// context menu mirrors the main actions.
/// </summary>
internal sealed class TrayIcon : IDisposable
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunName = "NotchyReimagined";

    private readonly App _app;
    private readonly WinForms.NotifyIcon _icon;
    private bool _disposed;

    public TrayIcon(App app)
    {
        _app = app;

        var menu = new WinForms.ContextMenuStrip
        {
            Renderer = new DarkRenderer(),
            ShowImageMargin = true,
            Font = new Drawing.Font("Segoe UI", 9.5f),
        };
        menu.Items.Add(new WinForms.ToolStripMenuItem("Notchy Reimagined") { Enabled = false });
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add("Expand island", null, (_, _) => _app.ToggleIsland());
        menu.Items.Add("Settings…", null, (_, _) => _app.ShowSettings());
        menu.Items.Add(new WinForms.ToolStripSeparator());

        var startup = new WinForms.ToolStripMenuItem("Start with Windows") { Checked = IsStartupEnabled() };
        startup.Click += (_, _) =>
        {
            SetStartup(!IsStartupEnabled());
            startup.Checked = IsStartupEnabled();
            App.Settings.StartWithWindows = startup.Checked;
            App.Settings.Save();
        };
        menu.Items.Add(startup);

        var quiet = new WinForms.ToolStripMenuItem("Do Not Disturb") { Checked = App.Settings.NotifyQuiet };
        quiet.Click += (_, _) =>
        {
            App.Settings.NotifyQuiet = !App.Settings.NotifyQuiet;
            quiet.Checked = App.Settings.NotifyQuiet;
            _app.ApplySettings();
        };
        menu.Items.Add(quiet);

        var focus = new WinForms.ToolStripMenuItem("Start/Pause focus timer");
        focus.Click += (_, _) => _app.ToggleFocus();
        menu.Items.Add(focus);

        var screenshot = new WinForms.ToolStripMenuItem("Take screenshot");
        screenshot.Click += (_, _) => _app.TakeScreenshot();
        menu.Items.Add(screenshot);

        var updates = new WinForms.ToolStripMenuItem("Check for updates");
        updates.Click += async (_, _) => await _app.CheckForUpdatesManualAsync();
        menu.Items.Add(updates);

        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => _app.ExitApp());

        _icon = new WinForms.NotifyIcon
        {
            Icon = LoadIcon(),
            Text = "Notchy Reimagined",
            ContextMenuStrip = menu,
            Visible = true,
        };

        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == WinForms.MouseButtons.Left) _app.ToggleIsland();
        };
        _icon.DoubleClick += (_, _) => _app.ShowSettings();
    }

    public void Show() => _icon.Visible = true;

    private static Drawing.Icon LoadIcon()
    {
        try
        {
            string? exe = Environment.ProcessPath;
            if (exe != null)
            {
                var icon = Drawing.Icon.ExtractAssociatedIcon(exe);
                if (icon != null) return icon;
            }
        }
        catch (Exception ex) { Log.Error(ex); }
        return Drawing.SystemIcons.Application;
    }

    private static bool IsStartupEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, false);
            return key?.GetValue(RunName) != null;
        }
        catch { return false; }
    }

    private static void SetStartup(bool enable)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, true) ?? Registry.CurrentUser.CreateSubKey(RunKey);
            if (key == null) return;
            if (enable && Environment.ProcessPath != null)
                key.SetValue(RunName, "\"" + Environment.ProcessPath + "\"");
            else
                key.DeleteValue(RunName, false);
        }
        catch (Exception ex) { Log.Error(ex); }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _icon.Visible = false;
        _icon.Dispose();
    }

    // ----- dark menu, matching the island

    private sealed class DarkColors : WinForms.ProfessionalColorTable
    {
        private static readonly Drawing.Color Bg = Drawing.Color.FromArgb(30, 30, 32);
        private static readonly Drawing.Color Hover = Drawing.Color.FromArgb(52, 52, 57);
        private static readonly Drawing.Color Line = Drawing.Color.FromArgb(58, 58, 62);

        public override Drawing.Color ToolStripDropDownBackground => Bg;
        public override Drawing.Color ImageMarginGradientBegin => Bg;
        public override Drawing.Color ImageMarginGradientMiddle => Bg;
        public override Drawing.Color ImageMarginGradientEnd => Bg;
        public override Drawing.Color MenuBorder => Line;
        public override Drawing.Color MenuItemBorder => Hover;
        public override Drawing.Color MenuItemSelected => Hover;
        public override Drawing.Color MenuItemSelectedGradientBegin => Hover;
        public override Drawing.Color MenuItemSelectedGradientEnd => Hover;
        public override Drawing.Color SeparatorDark => Line;
        public override Drawing.Color SeparatorLight => Bg;
        public override Drawing.Color CheckBackground => Bg;
        public override Drawing.Color CheckPressedBackground => Hover;
    }

    private sealed class DarkRenderer : WinForms.ToolStripProfessionalRenderer
    {
        public DarkRenderer() : base(new DarkColors()) { RoundedEdges = false; }

        protected override void OnRenderItemText(WinForms.ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Drawing.Color.FromArgb(240, 240, 244) : Drawing.Color.FromArgb(140, 140, 146);
            base.OnRenderItemText(e);
        }

        protected override void OnRenderItemCheck(WinForms.ToolStripItemImageRenderEventArgs e)
        {
            var r = e.ImageRectangle;
            var g = e.Graphics;
            g.SmoothingMode = Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var pen = new Drawing.Pen(Drawing.Color.FromArgb(10, 132, 255), 2f);
            g.DrawLines(pen, new[]
            {
                new Drawing.PointF(r.Left + r.Width * 0.22f, r.Top + r.Height * 0.52f),
                new Drawing.PointF(r.Left + r.Width * 0.42f, r.Top + r.Height * 0.72f),
                new Drawing.PointF(r.Left + r.Width * 0.80f, r.Top + r.Height * 0.30f),
            });
        }
    }
}

/// <summary>HKCU Run-key registration for "start with Windows" (used by App.ApplySettings).</summary>
internal static class StartupRegistration
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "NotchyReimagined";

    public static void SetEnabled(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (key == null) return;
            if (enabled)
            {
                string exe = Environment.ProcessPath ?? "";
                if (exe.Length > 0) key.SetValue(ValueName, $"\"{exe}\"");
            }
            else
            {
                key.DeleteValue(ValueName, throwOnMissingValue: false);
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex);
        }
    }
}
