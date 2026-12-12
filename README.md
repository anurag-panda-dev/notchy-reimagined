# Notchy Reimagined

<div align="center">

**A native Windows Dynamic Island for Windows 10 & 11**

Notifications, media controls, and system status in one elegant pill at the top of your screen — with real Windows integrations, smooth spring animations, and a settings window that applies instantly.

![Platform](https://img.shields.io/badge/Windows-10%201809%2B%20%7C%2011-0078D4?logo=windows)
![.NET](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet)
![UI](https://img.shields.io/badge/UI-WPF-5C2D91)
![Status](https://img.shields.io/badge/status-first%20Windows%20CI%20verification%20pending-yellow)

</div>

> **Status:** The first release candidate is implemented in source and ready for its first Windows compile/test on GitHub Actions. Treat Windows runtime behaviour as unverified until that CI run and a manual Windows smoke test pass.

---

## Screenshots

Screenshots will be added after the first Windows smoke test. The interface consists of:

- **Compact island:** a dark rounded pill at the top edge of the screen showing live status such as battery, volume, network, clock, and media state.
- **Expanded island:** notification cards grouped by app, plus a media card with artwork, title/artist, progress, and transport controls.
- **Settings:** a native window for appearance, behaviour, feature toggles, notification handling, ignored apps, and history.

---

## Features

### Dynamic Island

- Borderless, always-on-top, **no-activate** pill — it never steals focus from the app you are using.
- Two faces: **compact** one-line status and **expanded** notification/media cards.
- Click the pill to expand or collapse it.
- Hovering pauses auto-collapse; moving the mouse away resumes the timer.
- Spring (damped overshoot) or smooth ease-in-out animations.
- Content-based expanded height: the island grows with notification cards and the media player.
- Position at the top **centre, left, or right**, with adjustable width, height, corner radius, opacity, and distance from the top edge.
- Multi-monitor aware: stay on the primary monitor or follow the active window, with per-monitor DPI scaling respected.
- Automatically hides over fullscreen apps and games, then returns when fullscreen ends.

### Notifications

- Real Windows notifications from the notification centre via `UserNotificationListener`.
- App icons, hero images, and avatars extracted from Windows' own `wpndatabase.db`.
- Grouped by app in the expanded island; kept in a browsable in-memory history.
- Optional notification sound (Windows default or a custom WAV).
- Handling modes:
  - **Delayed takeover (default)** — let the native Windows banner finish, then take the notification over.
  - **Immediate takeover** — remove from the Windows centre right away.
  - **Keep** — leave notifications in the Windows centre.
- Per-app ignore list (substring match on app name or AUMID).

### Media

- Windows Global System Media Transport Controls (GSMTC) integration.
- Album artwork, track title, artist, playback progress, and seek.
- Play/pause, previous, and next controls.
- Accent colour derived from the artwork.
- Works with browsers and media apps that publish a GSMTC session.

### System status & clipboard

- Battery percentage and charging state.
- Master volume and mute state (Core Audio), with a volume setter.
- Network availability, CPU/RAM usage, and clock.
- Clipboard text copies peek into the island (toggleable), with a persistent text history — click an item to re-copy it, or pause/clear it.
- Volume changes peek as a transient volume card — drag its slider to change the volume; it yields to an active notification preview.
- Low-battery, charging, and full-charge alerts fire once on threshold crossings.

### Weather & focus

- **Weather** via [Open-Meteo](https://open-meteo.com/) (no API key): current temperature and sky, feels-like, today's hi/lo, next-hours strip, and a 3-day mini-forecast. Uses a manual city/latitude/longitude from Settings, or Windows location when **Auto location** is enabled. The compact face shows the temperature when idle.
- **Focus (Pomodoro) timer:** focus/break sessions with a countdown in the compact face, progress bar, and Start/Pause, Reset, and Skip controls. Optionally enables Windows quiet mode while focusing.

### Lyrics, calendar, hotkeys & updates

- **Synced lyrics:** the media card shows the current LRCLIB lyric line (previous line dimmed), fetched by track/artist/duration and cached.
- **Calendar:** add public ICS feed URLs in Settings to see the next events on the island, with a 15-minute heads-up alert. Recurring events (RRULE) are expanded.
- **Global hotkeys:** toggle the island, play/pause, next/previous, and screenshot — all configurable in Settings (e.g. `Ctrl+Alt+N`).
- **Screenshot:** the hotkey (or tray menu) copies the primary monitor to the clipboard.
- **Updates:** checks GitHub releases on startup (and on demand from the tray); clicking the notification opens the release page.

### Quiet mode (Do Not Disturb)

- Sets Windows' alarms-only profile so native banners and sounds stop, while the island still receives notifications (history only — no peek or sound).
- Toggle from Settings or the tray menu; the previous profile is restored on disable or exit, even after a crash.

### App behaviour

- System tray icon with a dark context menu.
- Left-click the tray icon to toggle the island; double-click to open Settings.
- Optional **Start with Windows** registration (per-user, no admin rights needed).
- Single-instance: launching again expands the existing island instead of opening a second copy.
- Settings persist as JSON in `%AppData%\NotchyReimagined\settings.json` and apply live.
- File logging with rotation for diagnostics.

---

## Quick install & use guide

### Option A — Prebuilt download (recommended for users)

1. Push this repository to GitHub and open the **Actions** tab.
2. Open the latest successful **Build and Test** run on the `main` branch.
3. Download the **`NotchyReimagined-win-x64`** artifact.
4. Extract the ZIP anywhere (for example, `%LOCALAPPDATA%\Programs\NotchyReimagined`).
5. Run **`NotchyReimagined.exe`**.
6. When Windows asks for notification access, click **Allow**. This lets the island read the notification centre.
7. Look at the top of your screen — the pill is your island. Click it to expand.

> The artifact is a self-contained single-file build: it bundles the .NET runtime, so end users do **not** need to install .NET separately. Windows SmartScreen may warn about an unsigned binary on first run — choose **More info → Run anyway** only if you trust the source of the download.

### Option B — Build from source (developers)

Prerequisites:

- Windows 10 version 1809 or later, or Windows 11.
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).
- Git.

```powershell
git clone https://github.com/anurag-panda-dev/notchy-reimagined.git
cd notchy-reimagined

dotnet restore NotchyReimagined.slnx
dotnet build NotchyReimagined.slnx --configuration Release
dotnet test NotchyReimagined.slnx --configuration Release

dotnet run --project src/NotchyReimagined.App/NotchyReimagined.App.csproj
```

To produce the same self-contained executable CI publishes:

```powershell
dotnet publish src/NotchyReimagined.App/NotchyReimagined.App.csproj `
  --configuration Release --runtime win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  --output artifacts/publish
```

Then run `artifacts\publish\NotchyReimagined.exe`.

### First launch checklist

1. **Grant notification access** when prompted. Without it, media/system features still work, but notifications cannot be read.
2. **Generate a test notification** (for example, send yourself an email, use Teams/Discord, or trigger a Windows notification) and confirm the island expands.
3. **Play media** in a browser or media app, click the island, and test play/pause, next/previous, and the seek bar.
4. **Open Settings** from the tray icon (double-click) or the tray menu → **Settings…**.
5. Optional: enable **Start with Windows** in Settings or the tray menu.
6. Optional: add noisy apps to **Ignored apps** so they stay with Windows instead of the island.

### Everyday use

| Action | How |
| --- | --- |
| Expand / collapse the island | Click the pill |
| Keep the island open | Hover over it (auto-collapse pauses) |
| Toggle the island from the tray | Left-click the tray icon |
| Open Settings | Double-click the tray icon, or tray menu → **Settings…** |
| Enable/disable auto-start | Tray menu → **Start with Windows**, or Settings → Behaviour |
| Quit | Tray menu → **Exit** |

There is currently **no global keyboard shortcut**; use the pill click or tray icon.

### Settings at a glance

Settings are grouped in the Settings window:

- **Appearance** — island width/height, corner radius, opacity, top offset, animation style/duration, position, primary-monitor-only, hide-on-fullscreen.
- **Behaviour** — auto-collapse delay, notification preview duration, start with Windows, keep running in tray.
- **Features** — media card, battery, clock, clipboard peek, notification sound, weather, focus timer, clipboard history, battery alerts, volume peek, do-not-disturb, lyrics, calendar, global hotkeys, updates, screenshot.
- **Notifications** — handling mode (delayed / immediate / keep), clear centre on start, poll interval, ignored apps (one per line).
- **History** — notifications seen during this session; can be cleared.

All settings save to `%AppData%\NotchyReimagined\settings.json` and take effect immediately — no restart required for most changes.

### Uninstall

1. Right-click the tray icon → **Exit**.
2. Disable **Start with Windows** first if it was enabled (Settings or tray menu), so the Run-key entry is removed cleanly.
3. Delete the folder containing `NotchyReimagined.exe`.
4. Optional: delete `%AppData%\NotchyReimagined` to remove settings, logs, and cached images.

---

## Troubleshooting

### The island shows no notifications

- Confirm notification access was granted: **Settings → Privacy & security → Notifications** in Windows, and check that Notchy Reimagined is allowed.
- Make sure the sending app is not listed under **Ignored apps** in Notchy Settings.
- Try the **Keep** handling mode temporarily to confirm notifications are arriving in the Windows centre.
- Check `%AppData%\NotchyReimagined\notchy.log` for errors.

### Media controls do nothing

- Not every app publishes a GSMTC session. Browsers (Edge, Chrome, Firefox) and most modern media apps do; some older players do not.
- Click the island to expand it — transport controls live on the expanded media card.

### The island disappears

- It hides automatically over fullscreen apps/games when **Hide on fullscreen** is enabled. Exit fullscreen or disable that setting to bring it back.
- Check the system tray (including the overflow `^` menu) — the app may be running there with the island collapsed.

### Settings did not save

- Settings are written to `%AppData%\NotchyReimagined\settings.json`. If the folder is not writable, the app logs the failure instead of crashing — check the log file.

### SmartScreen warning

- The CI artifact is unsigned. Only run builds you produced or downloaded from a source you trust.

---

## Project structure

```text
NotchyReimagined/
├── src/
│   └── NotchyReimagined.App/        WPF application
│       ├── IslandWindow              Dynamic Island window + animations
│       ├── NotificationWatcher       UserNotificationListener integration
│       ├── NotificationMedia         Notification images from wpndatabase.db
│       ├── MediaService              GSMTC media sessions + artwork colour
│       ├── SystemMonitor             Battery, volume, network, CPU/RAM, clipboard
│       ├── WeatherService            Open-Meteo forecast (+ optional Windows location)
│       ├── FocusTimer                Pomodoro focus/break state machine
│       ├── ClipboardHistory          Text clipboard history (JSON, dedupe/cap)
│       ├── QuietMode                 Windows alarms-only DND profile (COM)
│       ├── Settings / SettingsWindow JSON settings + live-apply UI
│       ├── TrayIcon                  Tray menu + Start-with-Windows registration
│       ├── Native / Models / Log     Win32 interop, data models, logging
│       └── Program / App             Entry point, single-instance, wiring
├── tests/
│   └── NotchyReimagined.UnitTests/  xUnit tests for pure logic
├── docs/                            Research, architecture, feature matrix, build guide
├── .github/workflows/build.yml      Windows CI: build → test → publish artifact
├── NotchyReimagined.slnx            Solution file
└── TODO.md                          Milestone progress log
```

---

## Documentation

- [`docs/REVERSE_ENGINEERING.md`](docs/REVERSE_ENGINEERING.md) — feature inventory from the public Notchy implementations, with verified vs. inferred features separated.
- [`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md) — system design and module responsibilities.
- [`docs/FEATURE_MATRIX.md`](docs/FEATURE_MATRIX.md) — verified, implemented, and deferred features.
- [`docs/BUILD_GUIDE.md`](docs/BUILD_GUIDE.md) — detailed build instructions.
- [`TODO.md`](TODO.md) — milestone progress and known next steps.

---

## Development notes

### Technology choices

- **WPF (.NET 10) instead of WinUI 3:** WPF is more reliable for a borderless, topmost, no-activate island and does not require a packaged-app identity for the notification listener API. A WinUI 3 port remains a possible future direction.
- **JSON settings instead of SQLite:** single-user settings do not need a database. SQLite is still used where it matters — reading Windows' own `wpndatabase.db` via `winsqlite3.dll`, with no extra NuGet dependency.
- **No DI container:** the service graph is small and owned by `App`; constructor injection is used where it helps testability.
- **Event-driven first:** GSMTC events, power/session events, foreground-window hooks, and Core Audio callbacks drive updates; polling is only a fallback where Windows offers no event (notification centre diffing, fullscreen watch).

### Testing

```powershell
dotnet test NotchyReimagined.slnx --configuration Release
```

Unit tests cover the pure logic: settings clamping, notification title/preview cleaning, grouping and time labels, HSV colour conversion, friendly app names, WMO weather-code mapping, focus-timer ticking (fake clock) and persistent stats/streaks, clipboard classification/dedupe, battery/volume alert helpers, LRC lyric parsing, ICS parsing/recurrence expansion, version comparison, and hotkey parsing. Windows-only behaviour (notification listener, GSMTC, tray, fullscreen detection, weather/lyrics/calendar/update fetches, quiet mode, global hotkeys) requires a manual smoke test on Windows — see the checklist in `TODO.md`.

### CI

Every push to `main` runs on a `windows-latest` GitHub Actions runner: restore → build → test → publish a self-contained single-file `win-x64` artifact named `NotchyReimagined-win-x64`.

---

## Roadmap

- [ ] First Windows CI build green; fix any compile errors.
- [ ] Manual Windows smoke test (notifications permission flow, media, tray, fullscreen).
- [ ] Performance pass: idle CPU/RAM check.
- [ ] Installer (WiX or MSIX) and GitHub Release packaging.
- [ ] Screenshots and a short demo GIF in this README.
- [ ] Optional: global keyboard shortcut, light theme, per-app volume, screen-recording peek — only if verified against the original or clearly labelled as enhancements.

See [`TODO.md`](TODO.md) for the full milestone list.

---

## Honest limitations

- This is an independent reimplementation based on publicly observable behaviour of Notchy. It does not copy original source code or assets, and it does not bypass any licensing, DRM, or security controls.
- Temperature monitoring and screen recording were **not** verified in the original implementations and are therefore not included.
- Notification images depend on Windows' internal `wpndatabase.db` schema; if a future Windows update changes that schema, image extraction degrades gracefully to app icons.
- Targets `net10.0-windows10.0.19041.0` (Windows 10 version 2004 / SDK 19041 or later; Windows 11 recommended).

## License

No license file has been added yet. All rights reserved until a `LICENSE` file is published.


