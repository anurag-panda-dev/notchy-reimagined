# Notchy Reimagined - Feature Roadmap

## Features Currently Implemented in src/NotchyReimagined.App (v1.0.0)

### Dynamic Island Core
- ✅ Pill-shaped, borderless, no-activate topmost window
- ✅ Expand/collapse with spring or smooth ease animations
- ✅ Adaptive sizing: compact (1-line) and expanded (cards + media)
- ✅ Three states: Hidden, Compact, Expanded
- ✅ Configurable rounded corners (8–24px)
- ✅ Dark translucent acrylic-style appearance
- ✅ Always-on-top with intelligent auto-hide
- ✅ Hover interactions (pause auto-hide; resume on mouse leave)
- ✅ Click-to-expand/collapse on the pill
- ✅ Click-outside-to-dismiss
- ✅ Multi-monitor positioning (primary or follow-active-window)
- ✅ Per-monitor DPI scaling respected
- ✅ Auto-hide over fullscreen apps/games, return when fullscreen ends
- ✅ Edge positioning & boundary detection (left, center, right)

### Notification System
- ✅ Windows notification integration via `UserNotificationListener`
- ✅ Application-specific identification with icons from `wpndatabase.db`
- ✅ Grouped notifications by app in the expanded island
- ✅ In-memory notification history (browsable, capped by setting)
- ✅ Do Not Disturb mode: Windows alarms-only profile via COM, marker-file restore
- ✅ Click notification to open source app (via `explorer.exe shell:AppsFolder`)
- ✅ × dismiss from the island
- ✅ Customizable handling: delayed (let banner finish), immediate (take over), keep (leave in centre)
- ✅ Per-app ignore list (substring match on app name or AUMID)
- ✅ Notification preview timeout configuration
- ✅ Notification sound (custom WAV or Windows default)
- ✅ Import pre-existing centre notifications into history on start
- ✅ Delayed removal from centre (let native banner finish first)

### Audio & Media Controls
- ✅ Global System Media Transport Controls (GSMTC) integration
- ✅ Album artwork display (128×128px) with dominant colour accent
- ✅ Track title, artist, and album name display
- ✅ Play/pause, previous track, next track controls
- ✅ Playback progress bar with seek functionality
- ✅ Volume peek card with draggable slider (Core Audio master volume)
- ✅ Synced lyrics display on media card (LRCLIB, current + previous line dimmed)
- ✅ Media session switching between apps
- ✅ Works with browsers (YouTube, YT Music, Deezer web) and Spotify

### System Information & Status
- ✅ Battery percentage and charging state (Win32 power API)
- ✅ Master volume and mute state (Core Audio COM)
- ✅ Date and time display
- ✅ Network connectivity status
- ✅ CPU and RAM utilization (performance counters)
- ✅ Clipboard text watcher with peek into the island (toggleable)
- ✅ Clipboard history: text-only JSON persistence in `%AppData%\NotchyReimagined\clipboard.json`
- ✅ Re-copy: moves item to front instead of duplicating
- ✅ Pause/clear clipboard history
- ✅ Low-battery and charging alerts (transition-only, no repeats)
- ✅ Charging state change alerts
- ✅ Full-charge alert
- ✅ Volume changes peek as transient card (yields to notification previews)
- ✅ Network availability status

### Quick Actions & Features
- ✅ Screenshot shortcut (copies primary monitor to clipboard via `Native.CaptureScreenToClipboard()`)
- ✅ Calendar event previews from public ICS feeds (RRULE expansion, 15-min heads-up alerts)
- ✅ Focus timer (Pomodoro) with focus/break sessions, countdown in compact face
- ✅ Quiet mode (Do Not Disturb) via Windows COM (`Microsoft.QuietHoursProfile.AlarmsOnly`)
- ✅ Battery alerts on threshold crossings
- ✅ Volume peek card on volume/mute change
- ✅ Notification history browsing
- ✅ Tray icon with context menu (dark-styled WinForms)
- ✅ Start with Windows registration (HKCU Run key)
- ✅ System tray integration
- ✅ Settings persistence as JSON in `%AppData%\NotchyReimagined\settings.json` (live apply)
- ✅ Single-instance behavior (second launch expands existing island)
- ✅ Graceful shutdown (tray Exit, settings save, watcher stop)
- ✅ File logging with rotation (`notchy.log`)
- ✅ Live settings updates (no restart required for most changes)

### Application Management
- ✅ System tray icon with dark context menu
- ✅ Left-click toggles island; double-click opens Settings
- ✅ Startup registration (HKCU Run key, shared by tray + Settings)
- ✅ Settings window with live apply (geometry, watcher restart, startup registration)
- ✅ Theme selection (dark/light) with accent color customization
- ✅ Font size and opacity controls
- ✅ Auto-hide duration and animation timing controls
- ✅ Per-feature toggles (media, battery, clock, clipboard, sound, weather, focus, etc.)
- ✅ Notification handling mode (delayed/immediate/keep)
- ✅ Ignored apps list (one per line, case-insensitive substring)
- ✅ Clear centre on start option
- ✅ Poll interval for notification centre diffing
- ✅ Update checker: GitHub releases on startup and on demand
- ✅ Update notification opens release page
- ✅ Screenshot hotkey (configurable, default `Ctrl+Alt+S`)
- ✅ Global hotkeys (configurable: toggle island, play/pause, next, prev; default `Ctrl+Alt+N/Space/Arrows`)
- ✅ Expand signal via manual-reset event (second-launch expand)
- ✅ Program entry point with single-instance mutex + expand signal

### Testing & Quality
- ✅ Unit tests for pure logic (settings clamping, title/preview cleaning, grouping, HSV, friendly names, WMO→Sky mapping, focus ticking, clipboard store, battery/volume helpers, LRC parsing, ICS parsing/recurrence expansion, version comparison, hotkey parsing)
- ✅ Windows CI build verification (restore → build → test → publish self-contained `win-x64` artifact)
- ✅ Smoke test checklist for Windows runtime verification
- ✅ Performance monitoring for idle CPU/RAM
- ✅ Pure logic free of WPF calls so unit tests stay runnable on non-Windows

## Features in research/extracted/Notchy-main (Reference Implementations)

The research implementations (Svelte/Tauri hybrid) include these feature areas, some of which overlap with src/ and some that differ:

### Shared Feature Areas
- ✅ Dynamic Island pill concept (compact + expanded states)
- ✅ Notification centre integration (Windows-specific APIs)
- ✅ Media controls (GSMTC equivalent)
- ✅ Weather service (Open-Meteo, manual city/lat/lon)
- ✅ Focus timer / Pomodoro
- ✅ Quiet mode / Do Not Disturb
- ✅ Clipboard history (text-only JSON)
- ✅ Volume peek card
- ✅ Battery alerts
- ✅ Lyrics service (LRCLIB)
- ✅ Calendar service (ICS feeds, RRULE expansion)
- ✅ Global hotkeys
- ✅ Update checker (GitHub releases)
- ✅ Screenshot capture
- ✅ System monitoring (battery, volume, network, CPU/RAM)
- ✅ Core notification handling (arrive, group, dismiss)

### Research-Specific Differences
- The research Svelte implementation uses a web-based UI (Svelte 5 + Vite + Tauri backend)
- Tauri Rust backend for system integrations (notifications, tray, clipboard)
- Svelte pages for each island face (Island.svelte, Player.svelte, ClockPage.svelte, etc.)
- Different architecture: web frontend + Rust system services vs WPF + .NET
- Reference implementations study original Notchy behaviour for verification
- Not directly reusable in the .NET WPF project but inform feature completeness

## Features Missing / Not Yet Implemented

### High-Priority Gaps (src/ vs parity)
- ❌ **AI Chat Integration**: Claude/Gemini conversation support (Milestone 10 noted as deferred)
- ❌ **Spotify Web API**: Full Spotify integration beyond GSMTC
- ❌ **Advanced Weather**: Hourly forecast strip, 10-day forecast, precipitation/humidity/wind details
- ❌ **Media Queue**: Playlist support and upcoming tracks preview
- ❌ **Per-Monitor Independent Settings**: Each monitor can have independent island position/size (currently shared config)
- ❌ **Enhanced Notification Handling**: Snooze, prioritization, advanced filtering by type/priority

### UI/UX Gaps
- ❌ **Dark Mode**: Full dark theme support (currently light theme with dark pill; dark UI deferred)
- ❌ **Custom Island Shapes**: Beyond pill shape (rounded rectangle, circle options)
- ❌ **Animation Styles**: More options beyond spring/ease-in-out
- ❌ **Accessibility Features**: High contrast mode, larger fonts, screen reader support
- ❌ **Preview Truncation Visuals**: Ellipsis styling on long titles

### Platform Gaps
- ❌ **Linux/macOS Support**: Windows-only deep OS integration (WPF + WinRT)
- ❌ **macOS Menu Bar Integration**: Swift-based alternative
- ❌ **Linux GTK Integration**: Alternative desktop integration

### Experimental / Future
- ❌ **3D Island**: 3D pill with depth effects (requires GPU compositing)
- ❌ **Ambient Mode**: Island displays ambient content when not in use
- ❌ **Predictive Notifications**: AI predicts important notifications based on patterns
- ❌ **Focus Analytics**: Detailed productivity statistics and insights
- ❌ **Screen Recording**: Built-in screen recording with instant island overlay
- ❌ **Web Integration**: Web app version with browser notifications and webhooks
- ❌ **Mobile Companion**: Companion mobile app for remote control

## Features Planned for v2.0.0

### Advanced Features
- 🔄 **AI Chat Integration**: Claude/Gemini support with synced conversation history
- 🔄 **Spotify Web API**: Full Spotify integration for music controls and artist information
- 🔄 **File Transfer Notifications**: Download progress and file transfer status cards
- 🔄 **Advanced Clipboard**: Support for images, files, and rich text (beyond text-only)
- 🔄 **Enhanced Weather**: Precipitation forecasts, humidity, wind speed, and severe weather alerts
- 🔄 **Media Queue**: Playlist support and upcoming tracks preview
- 🔄 **Advanced System Monitoring**: Disk I/O, network speed, temperature sensors
- 🔄 **Per-Monitor Settings**: Independent island settings for each monitor

### UI/UX Enhancements
- 🔄 **Dark Mode**: Full dark theme support with configurable appearance
- 🔄 **Per-Monitor Independent Settings**: Each monitor can have its own island position and size
- 🔄 **Custom Island Shapes**: Beyond pill shape (rounded rectangle, circle options)
- 🔄 **Animation Styles**: More animation options beyond spring/ease-in-out
- 🔄 **Accessibility Features**: High contrast mode, larger fonts, screen reader support
- 🔄 **Clipboard History Enhancements**: Rich text support, file attachments, image previews

### Feature Improvements
- 🔄 **Enhanced Notification Handling**: Better filtering, snooze functionality, priority levels
- 🔄 **Advanced Focus Features**: Multiple concurrent timers, custom durations, multiple focus modes
- 🔄 **Weather Improvements**: Hourly forecast strip, 10-day forecast, severe weather alerts
- 🔄 **Media Controls**: Playlist support, queue management, repeat mode

## New Inventive Features for Future Versions (Not in research)

### Emerging Technologies
- 🌐 **Web Integration**: Web app version with browser notifications and webhooks
- 🤖 **AI Assistant**: Context-aware assistant that can read notifications and suggest actions
- 🌈 **Dynamic Themes**: Themes that adapt to system appearance, time of day, or user mood
- 🎮 **Gaming Integration**: Game notifications and overlays (e.g., game stats, kill feed)
- 📱 **Mobile Companion**: Companion mobile app for remote control and notifications

### Experimental Features
- 🖥️ **3D Island**: 3D pill with depth effects (requires GPU compositing)
- 🌈 **Ambient Mode**: Island displays ambient content when not in use (weather, time, quotes)
- 🤖 **Predictive Notifications**: AI predicts important notifications based on usage patterns
- 📊 **Focus Analytics**: Detailed focus session statistics and productivity insights
- 🎥 **Screen Recording**: Built-in screen recording with instant island overlay

### Platform Extensions
- 🍎 **macOS Support**: Native macOS menu bar integration (using Swift)
- 🐧 **Linux Support**: GTK-based integration for Linux desktop environments
- 📺 **TV Mode**: Island extends to TV screens with larger, more readable content
- 🚗 **Vehicle Mode**: Integration with car displays and driving modes

## Known Limitations & Future Work

### Current Limitations
- ❌ **Screen Recording**: Not yet implemented (tied to screenshot capture feature)
- ❌ **AI Chat**: Claude/Gemini integration pending
- ❌ **Spotify**: Full Spotify API integration pending
- ❌ **Linux/macOS**: Only Windows support currently (WPF + WinRT deep integration)
- ❌ **Advanced Weather**: More detailed weather data (precipitation, humidity, wind)
- ❌ **Dark Theme**: Full dark UI mode deferred

### Technical Constraints
- ❌ **GPU Requirements**: 3D features and advanced animations require modern GPU
- ❌ **Windows Only**: Deep OS integration limits cross-platform support
- ❌ **Notification Permissions**: Requires Windows notification access grant on first run
- ❌ **Single Monitor Config**: Per-monitor settings currently shared (planned for v2.0.0)

## Roadmap Summary

**v1.0.0 (Current)**: Core island, notifications, media, system status, clipboard, weather, focus, quiet mode, settings, tray, updates

**v2.0.0 (Planned)**: AI chat, Spotify, file transfers, enhanced clipboard, advanced weather, per-monitor settings, dark mode, custom shapes, animation improvements

**Future (v3.0+)**: Web integration, AI assistant, platform extensions (macOS/Linux), experimental features (3D, ambient, predictive), mobile companion

*All features are being developed with performance, accessibility, and Windows integration in mind.*