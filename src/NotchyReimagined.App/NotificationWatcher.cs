using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Foundation.Metadata;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace NotchyReimagined;

/// <summary>
/// Reads Windows notifications via UserNotificationListener and reports new arrivals.
/// Unpacked desktop apps don't receive NotificationChanged events, so the list is
/// polled at a short interval and IDs are diffed. Images are read from the Windows
/// notification database before the toast leaves the centre (see NotificationMedia).
/// </summary>
internal sealed class NotificationWatcher
{
    private readonly UserNotificationListener _listener;
    private readonly DispatcherTimer _timer = new();
    private readonly Dictionary<string, ImageSource?> _iconCache = new();
    private readonly Dictionary<string, DateTime> _recent = new();
    private HashSet<uint> _seen = new();
    private bool _primed, _busy;

    public event Action<NotificationItem>? NotificationArrived;

    public static bool IsSupported =>
        ApiInformation.IsTypePresent("Windows.UI.Notifications.Management.UserNotificationListener");

    public NotificationWatcher()
    {
        _listener = UserNotificationListener.Current;
        _timer.Tick += async (_, _) => await PollAsync();
    }

    public async Task<bool> RequestAccessAsync() =>
        await _listener.RequestAccessAsync() == UserNotificationListenerAccessStatus.Allowed;

    public bool HasAccess()
    {
        try { return _listener.GetAccessStatus() == UserNotificationListenerAccessStatus.Allowed; }
        catch { return false; }
    }

    public void Start(Settings settings)
    {
        int ms = settings.NotificationPollMs;
        if (settings.IsSuppressionRemove) ms = Math.Min(ms, 200);
        _timer.Interval = TimeSpan.FromMilliseconds(ms);
        _primed = false; // first read only marks what already exists
        _timer.Start();
        _ = PollAsync();
    }

    public void Stop() => _timer.Stop();

    private async Task PollAsync()
    {
        if (_busy) return;
        _busy = true;
        try
        {
            var list = await _listener.GetNotificationsAsync(NotificationKinds.Toast);

            bool importing = !_primed && App.Settings.ClearCentreOnStart;

            var current = new HashSet<uint>();
            var fresh = new List<UserNotification>();
            foreach (var n in list)
            {
                current.Add(n.Id);
                if (_primed ? !_seen.Contains(n.Id) : importing) fresh.Add(n);
            }
            _seen = current;
            _primed = true;

            foreach (var n in fresh.OrderBy(x => x.CreationTime))
            {
                if (!importing && DateTimeOffset.Now - n.CreationTime > TimeSpan.FromMinutes(2)) continue;
                await HandleAsync(n, importing);
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex);
        }
        finally
        {
            _busy = false;
        }
    }

    private async Task HandleAsync(UserNotification n, bool imported)
    {
        string appName = "Notification", aumid = "";
        try
        {
            var info = n.AppInfo;
            if (info != null)
            {
                aumid = info.AppUserModelId ?? "";
                appName = info.DisplayInfo?.DisplayName ?? appName;
            }
        }
        catch { /* some Win32 apps don't expose full AppInfo */ }

        if (IsIgnored(appName, aumid)) return; // stays with Windows

        var (title, body) = ReadText(n);

        // Images: read from the Windows database BEFORE removing the toast from the
        // centre, because the app may delete its temp files once it disappears.
        string titleHint = title;
        uint id = n.Id;
        var media = await Task.Run(() => NotificationMedia.Collect(id, aumid, titleHint));

        if (App.Settings.IsSuppressionRemove || imported)
            RemoveFromCenter(n.Id);
        else if (App.Settings.Suppression == "delayed")
            RemoveFromCenterLater(n.Id); // let the native banner finish first

        if (title.Length == 0 && body.Length == 0) return;
        if (!imported && IsDuplicate(appName + "|" + title + "|" + body)) return;

        var (picture, pictureFile, avatar, avatarFile) = await NotificationMedia.FinishAsync(media);

        var item = new NotificationItem
        {
            Id = n.Id,
            AppId = aumid,
            AppName = appName,
            Title = title.Length > 0 ? title : appName,
            Body = body,
            Time = n.CreationTime,
            Icon = await GetIconAsync(n, aumid.Length > 0 ? aumid : appName),
            Imported = imported,
            Picture = picture,
            PictureFile = pictureFile,
            Avatar = avatar,
            AvatarFile = avatarFile,
        };
        NotificationArrived?.Invoke(item);
    }

    private void RemoveFromCenter(uint id)
    {
        try { _listener.RemoveNotification(id); }
        catch (Exception ex) { Log.Error(ex); }
    }

    private void RemoveFromCenterLater(uint id)
    {
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(8) };
        t.Tick += (_, _) =>
        {
            t.Stop();
            RemoveFromCenter(id);
        };
        t.Start();
    }

    private static (string title, string body) ReadText(UserNotification n)
    {
        try
        {
            var binding = n.Notification?.Visual?.GetBinding(KnownNotificationBindings.ToastGeneric);
            if (binding == null) return ("", "");
            var texts = binding.GetTextElements()
                .Select(t => (t.Text ?? "").Trim())
                .Where(t => t.Length > 0)
                .ToList();
            if (texts.Count == 0) return ("", "");
            return (texts[0], string.Join("\n", texts.Skip(1)));
        }
        catch (Exception ex)
        {
            Log.Error(ex);
            return ("", "");
        }
    }

    private async Task<ImageSource?> GetIconAsync(UserNotification n, string key)
    {
        if (_iconCache.TryGetValue(key, out var cached)) return cached;

        ImageSource? image = null;
        try
        {
            var logo = n.AppInfo?.DisplayInfo?.GetLogo(new Windows.Foundation.Size(128, 128));
            if (logo != null)
            {
                using var ras = await logo.OpenReadAsync();
                using Stream src = ras.AsStreamForRead();
                var ms = new MemoryStream();
                await src.CopyToAsync(ms);
                ms.Position = 0;

                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.DecodePixelWidth = 128;
                bmp.StreamSource = ms;
                bmp.EndInit();
                bmp.Freeze();
                image = IconTools.Normalize(bmp);
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex);
        }

        _iconCache[key] = image;
        return image;
    }

    private static bool IsIgnored(string appName, string aumid) =>
        App.Settings.IgnoredApps.Any(a =>
            !string.IsNullOrWhiteSpace(a) &&
            (appName.Contains(a.Trim(), StringComparison.OrdinalIgnoreCase) ||
             aumid.Contains(a.Trim(), StringComparison.OrdinalIgnoreCase)));

    private bool IsDuplicate(string key)
    {
        var now = DateTime.UtcNow;
        foreach (var old in _recent.Where(p => (now - p.Value).TotalSeconds > 10).Select(p => p.Key).ToList())
            _recent.Remove(old);

        if (_recent.TryGetValue(key, out var when) && (now - when).TotalSeconds < 4) return true;
        _recent[key] = now;
        return false;
    }
}
