# Notchy Reimagined — Development TODO

## Project Status: Milestones 1–6 implemented (source complete); awaiting first Windows CI build to verify compilation.

## Milestone 1: Project Initialization & Documentation ✅
- [x] Research original Notchy application (3 public implementations studied)
- [x] Create reverse engineering report (`docs/REVERSE_ENGINEERING.md`)
- [x] Create architecture documentation (`docs/ARCHITECTURE.md`)
- [x] Create feature matrix (`docs/FEATURE_MATRIX.md`)
- [x] Create build guide (`docs/BUILD_GUIDE.md`)
- [x] Initialize solution structure (`NotchyReimagined.slnx`, `global.json`, `Directory.Build.props`)
- [x] Configure GitHub Actions for Windows builds (`.github/workflows/build.yml`)
- [x] Create initial project files

## Milestone 2: Core Infrastructure ✅
- [x] Solution file (`.slnx`)
- [x] Main app project (WPF, .NET 10, `net10.0-windows10.0.19041.0`)
- [x] MVVM-style layering: Settings/Models/services + code-behind views (kept lean, no DI container)
- [x] Settings persistence (JSON in `%AppData%\NotchyReimagined\settings.json`, atomic write)
- [x] File logger with rotation (`Log.cs`)
- [x] Single-instance mutex + second-launch expand signal (`Program.cs`)

## Milestone 3: Dynamic Island Core ✅ (needs Windows runtime verification)
- [x] `IslandWindow` (pill-shaped, top-center, no-activate tool window, always-on-top)
- [x] State machine: compact ↔ expanded (hidden state = fullscreen auto-hide)
- [x] Expand/collapse animations (spring overshoot or smooth ease, physical-rect tracking)
- [x] Adaptive sizing (content-based expanded height)
- [x] Hover (pause auto-hide) and click-to-expand/collapse
- [x] Multi-monitor positioning (primary or follow-active-window, per-monitor DPI)
- [x] Fullscreen detection (exclusive D3D + foreground-cover) with auto hide/show

## Milestone 4: Windows Integrations ✅ (needs Windows runtime verification)
- [x] Notification service (`UserNotificationListener` polling + diff, access request)
- [x] Notification images via `wpndatabase.db` (winsqlite3, no extra package) + icon normalisation
- [x] Media service (GSMTC: sessions, artwork, dominant colour, play/pause/next/prev/seek)
- [x] Battery monitor (`GetSystemPowerStatus`) + power/session events
- [x] Audio volume/mute (Core Audio COM) + setter
- [x] Network availability, CPU/RAM performance counters
- [x] Clipboard text watcher with peek

## Milestone 5: Settings & Customization ✅
- [x] Settings window UI (appearance, behaviour, features, notifications, history)
- [x] Live apply (island geometry, watcher restart, startup registration)
- [x] Theme: dark acrylic-style pill (light theme deferred)
- [x] Feature toggles (media, battery, clock, clipboard, sound)

## Milestone 6: Tray & Startup ✅
- [x] System tray icon (dark WinForms menu, left-click expand, double-click settings)
- [x] Startup registration (HKCU Run key, shared by tray + settings)
- [x] Graceful shutdown (tray Exit, settings save, watcher/monitor stop)

## Milestone 7: Testing & Polish 🔄
- [x] Unit tests for pure logic (settings clamping, title/preview cleaning, grouping, HSV, friendly names)
- [ ] First Windows CI run: fix any compile errors
- [ ] Runtime smoke test on Windows (island, notifications permission flow, media, tray)
- [ ] Performance check (idle CPU/RAM)
- [ ] Integration tests (Windows-only)

## Milestone 9: Features from reference Notchy ✅ (needs Windows runtime verification)
- [x] Weather card (Open-Meteo, optional Windows location, manual city/lat/lon) + compact-face temp
- [x] Focus (Pomodoro) timer card + compact countdown; optional quiet-while-focusing
- [x] Clipboard history (text, dedupe/cap, JSON in %AppData%, click to re-copy, pause/clear)
- [x] Volume peek card on volume/mute change (yields to notification previews)
- [x] Quiet / Do Not Disturb mode (Windows alarms-only profile via COM, marker-file restore on exit)
- [x] Battery alerts (low threshold crossing, charging, full) — transition-only, no repeats
- [x] Notification click-to-open source app + dismiss (×) from the island
- [x] Settings sections (Weather / Focus / Clipboard / Alerts) + tray toggles (DND, focus)
- [x] Unit tests for new pure logic (WMO mapping, focus ticking, clipboard store, battery/volume helpers)
- [ ] Deferred from the reference: AI chat (Claude/Gemini), Spotify Web API, screenshot capture,
      file shelf/transfers, lyrics, eye/face animations, home widgets, ICS calendars, Bluetooth earbuds, auto-updater

[Earlier new_content for TODO.md (1415 chars, already written to disk). The module surface below may not show every signature you need — re-read with read_file before editing this file again, OR before importing/calling anything from it in another file. Do not recreate it from scratch and do not guess a function's parameters from memory.]
- [ ] WiX installer project (or MSIX)
- [ ] Release packaging + GitHub release workflow (artifact upload already in CI)
- [ ] Documentation updates

## Deliberate deviations from the original brief
- **WPF instead of WinUI 3**: WPF is far more reliable for a borderless topmost
  no-activate island and needs no packaged-app identity for the notification
  listener API. WinUI 3 remains a possible future port.
- **JSON settings instead of SQLite**: single-user settings don't need a database;
  SQLite is still used where it matters — reading Windows' own `wpndatabase.db`.
- **No DI container**: services are few and owned by `App`; constructor injection
  is used where it helps testability.

## Next Steps
1. Push to GitHub → Windows Actions build → fix compile errors if any.
2. Download the published artifact, run on Windows 10/11, smoke-test.
3. Installer (Milestone 8).
