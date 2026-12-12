using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;

namespace NotchyReimagined;

/// <summary>Snapshot of everything the compact island shows at a glance.</summary>
internal sealed class SystemStatus
{
    public int? BatteryPercent;
    public bool BatteryCharging;
    public bool HasBattery;
    public float Volume;      // 0..1
    public bool Muted;
    public bool Online;
    public double CpuPercent; // 0..100, -1 unknown
    public double RamPercent; // 0..100, -1 unknown
    public DateTimeOffset Time = DateTimeOffset.Now;
}

/// <summary>
/// Polls (lightly) battery, volume, network and performance counters, and watches the
/// clipboard. Raises <see cref="Changed"/> on the UI thread whenever something visible
/// changes; the clipboard event fires separately so the island can peek it.
/// </summary>
internal sealed class SystemMonitor
{
    private readonly Dispatcher _ui;
    private readonly DispatcherTimer _timer = new();
    private readonly PerformanceCounter? _cpu;
    private readonly PerformanceCounter? _ram;
    private string _lastClipboard = "";
    private SystemStatus _status = new();

    public event Action<SystemStatus>? Changed;
    public event Action<string>? ClipboardChanged;

    /// <summary>The master volume or mute state changed (for the volume peek).</summary>
    public event Action<float, bool>? VolumeChanged;

    /// <summary>Battery percent or charging state changed (for battery alerts).</summary>
    public event Action<int?, bool>? BatteryChanged;

    public SystemStatus Status => _status;

    public SystemMonitor(Dispatcher ui)
    {
        _ui = ui;
        _timer.Interval = TimeSpan.FromSeconds(2);
        _timer.Tick += (_, _) => Refresh();
        try
        {
            _cpu = new PerformanceCounter("Processor", "% Processor Time", "_Total");
            _cpu.NextValue(); // prime
            _ram = new PerformanceCounter("Memory", "% Committed Bytes In Use");
            _ram.NextValue();
        }
        catch (Exception ex)
        {
            Log.Error(ex);
        }
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        SystemEvents.SessionSwitch += OnSessionSwitch;
    }

    public void Start()
    {
        Refresh();
        _timer.Start();
    }

    public void Stop()
    {
        _timer.Stop();
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        _cpu?.Dispose();
        _ram?.Dispose();
    }

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e) => _ui.InvokeAsync(Refresh);
    private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        if (e.Reason is SessionSwitchReason.SessionLock or SessionSwitchReason.SessionUnlock
            or SessionSwitchReason.ConsoleConnect or SessionSwitchReason.ConsoleDisconnect)
            _ui.InvokeAsync(Refresh);
    }

    private void Refresh()
    {
        var s = new SystemStatus { Time = DateTimeOffset.Now };

        // Battery via the Win32 power API.
        try
        {
            if (GetSystemPowerStatus(out var ps))
            {
                s.HasBattery = ps.BatteryFlag != 128; // 128 = no battery
                if (ps.ACLineStatus == 1) s.BatteryCharging = true;
                if (ps.BatteryLifePercent != 255)
                    s.BatteryPercent = ps.BatteryLifePercent;
            }
        }
        catch (Exception ex) { Log.Error(ex); }

        // Volume via Core Audio.
        try
        {
            var (vol, mute) = AudioEndpoint.GetMasterVolume();
            s.Volume = vol;
            s.Muted = mute;
        }
        catch (Exception ex) { Log.Error(ex); }

        // Network: any adapter up?
        try
        {
            s.Online = System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable();
        }
        catch { s.Online = false; }

        // CPU / RAM via performance counters.
        try { s.CpuPercent = _cpu != null ? Math.Clamp(_cpu.NextValue(), 0, 100) : -1; }
        catch { s.CpuPercent = -1; }
        try { s.RamPercent = _ram != null ? Math.Clamp(_ram.NextValue(), 0, 100) : -1; }
        catch { s.RamPercent = -1; }

        var prev = _status;
        _status = s;

        bool visibleChange =
            prev.BatteryPercent != s.BatteryPercent ||
            prev.BatteryCharging != s.BatteryCharging ||
            prev.HasBattery != s.HasBattery ||
            Math.Abs(prev.Volume - s.Volume) > 0.001 ||
            prev.Muted != s.Muted ||
            prev.Online != s.Online ||
            Math.Abs(prev.CpuPercent - s.CpuPercent) > 0.5 ||
            Math.Abs(prev.RamPercent - s.RamPercent) > 0.5;

        if (visibleChange) Changed?.Invoke(s);

        if (Math.Abs(prev.Volume - s.Volume) > 0.001 || prev.Muted != s.Muted)
            VolumeChanged?.Invoke(s.Volume, s.Muted);
        if (prev.BatteryPercent != s.BatteryPercent || prev.BatteryCharging != s.BatteryCharging)
            BatteryChanged?.Invoke(s.BatteryPercent, s.BatteryCharging);

        // Clipboard (text only, capped) — watched on the same tick.
        try
        {
            if (Clipboard.ContainsText())
            {
                string text = Clipboard.GetText() ?? "";
                if (text.Length > 0 && text != _lastClipboard)
                {
                    _lastClipboard = text.Length > 4096 ? text[..4096] : text;
                    ClipboardChanged?.Invoke(_lastClipboard);
                }
            }
        }
        catch { /* clipboard busy (another app holds it open) — retry next tick */ }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public int BatteryLifeTime;
        public int BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll")] private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS status);
}

/// <summary>
/// Master volume/mute through Core Audio (IMMDeviceEnumerator + IAudioEndpointVolume).
/// COM interfaces are declared by hand — no extra NuGet dependency.
/// </summary>
internal static class AudioEndpoint
{
    private const int CLSCTX_ALL = 0x17;
    private const int DEVICE_STATE_ACTIVE = 0x1;

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private interface IMMDeviceEnumerator
    {
        int EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr devices);
        int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice endpoint);
        int GetDevice(string id, out IMMDevice device);
        int RegisterEndpointNotificationCallback(IntPtr client);
        int UnregisterEndpointNotificationCallback(IntPtr client);
    }

    [ComImport, Guid("D666063F-1587-4E43-83FA-247532FE3A50")]
    private interface IMMDevice
    {
        int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
        int OpenPropertyStore(int access, out IntPtr props);
        int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        int GetState(out int state);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A")]
    private interface IAudioEndpointVolume
    {
        int RegisterControlChangeNotify(IntPtr notify);
        int UnregisterControlChangeNotify(IntPtr notify);
        int GetChannelCount(out uint count);
        int SetMasterVolumeLevel(float levelDb, Guid context);
        int SetMasterVolumeLevelScalar(float level, Guid context);
        int GetMasterVolumeLevel(out float levelDb);
        int GetMasterVolumeLevelScalar(out float level);
        int SetChannelVolumeLevel(uint channel, float levelDb, Guid context);
        int SetChannelVolumeLevelScalar(uint channel, float level, Guid context);
        int GetChannelVolumeLevel(uint channel, out float levelDb);
        int GetChannelVolumeLevelScalar(uint channel, out float level);
        int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, Guid context);
        int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
        int GetVolumeStepInfo(out uint step, out uint count);
        int VolumeStepUp(Guid context);
        int VolumeStepDown(Guid context);
        int QueryHardwareSupport(out uint mask);
        int GetVolumeRange(out float minDb, out float maxDb, out float stepDb);
    }

    private static readonly Guid IID_IAudioEndpointVolume = new("5CDF2C82-841E-4546-9722-0CF74078229A");

    public static (float volume, bool muted) GetMasterVolume()
    {
        var enumeratorType = Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"))!;
        object? enumeratorObj = Activator.CreateInstance(enumeratorType);
        if (enumeratorObj is not IMMDeviceEnumerator enumerator) return (0, false);
        try
        {
            // eRender = 0, eMultimedia = 2
            int hr = enumerator.GetDefaultAudioEndpoint(0, 2, out var device);
            if (hr != 0 || device == null) return (0, false);
            try
            {
                hr = device.Activate(ref IID_IAudioEndpointVolume, CLSCTX_ALL, IntPtr.Zero, out object iface);
                if (hr != 0) return (0, false);
                var vol = (IAudioEndpointVolume)iface;
                vol.GetMasterVolumeLevelScalar(out float level);
                vol.GetMute(out bool mute);
                return (Math.Clamp(level, 0f, 1f), mute);
            }
            finally
            {
                Marshal.ReleaseComObject(device);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(enumerator);
        }
    }

    public static void SetMasterVolume(float level)
    {
        var enumeratorType = Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"))!;
        object? enumeratorObj = Activator.CreateInstance(enumeratorType);
        if (enumeratorObj is not IMMDeviceEnumerator enumerator) return;
        try
        {
            int hr = enumerator.GetDefaultAudioEndpoint(0, 2, out var device);
            if (hr != 0 || device == null) return;
            try
            {
                hr = device.Activate(ref IID_IAudioEndpointVolume, CLSCTX_ALL, IntPtr.Zero, out object iface);
                if (hr != 0) return;
                var vol = (IAudioEndpointVolume)iface;
                vol.SetMasterVolumeLevelScalar(Math.Clamp(level, 0f, 1f), Guid.Empty);
            }
            finally
            {
                Marshal.ReleaseComObject(device);
            }
        }
        catch (Exception ex) { Log.Error(ex); }
        finally
        {
            Marshal.ReleaseComObject(enumerator);
        }
    }
}
