# Notchy Reimagined — project notes

## What this is
- Native Windows "Dynamic Island" pill (WPF, .NET 10, `net10.0-windows10.0.19041.0`). Repo: `anurag-panda-dev/notchy-reimagined` (branch `main`).
- Solution: `NotchyReimagined.slnx` → `src/NotchyReimagined.App` (WPF app) + `tests/NotchyReimagined.UnitTests` (xUnit, compiles app sources directly).
- Read `README.md`, `TODO.md`, and `docs/` (ARCHITECTURE / FEATURE_MATRIX / BUILD_GUIDE / REVERSE_ENGINEERING) before changing behaviour.

## Build / run (Windows only — WPF cannot run on Linux/macOS)
- Prerequisites: Windows 10 1809+ / 11, .NET 10 SDK. `global.json` pins SDK 10.0.100 (`rollForward: latestMajor`).
- `dotnet restore NotchyReimagined.slnx`
- `dotnet build NotchyReimagined.slnx --configuration Release`
- `dotnet test NotchyReimagined.slnx --configuration Release`
- Run: `dotnet run --project src/NotchyReimagined.App/NotchyReimagined.App.csproj`
- Publish single-file exe: `dotnet publish src/NotchyReimagined.App/NotchyReimagined.App.csproj --configuration Release --runtime win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true --output artifacts/publish`
- Or use `.\build.ps1` (add `-Publish` / `-Run`).
- CI: `.github/workflows/build.yml` on `windows-latest` — restore → build → test → publish artifact `NotchyReimagined-win-x64`.

## Pitfalls / conventions
- `Directory.Build.props` sets `EnableWindowsTargeting=true`, so the app can be *compiled* on non-Windows for verification, but WPF/WinForms + WinRT (GSMTC, UserNotificationListener) only *run* on Windows.
- Custom entry point: `Program.Main` (single-instance mutex + expand signal); `EnableDefaultApplicationDefinition=false` in the app csproj — don't re-enable the default WPF `App` generation.
- Settings persist as JSON in `%AppData%\NotchyReimagined\settings.json` and apply live via `App.ApplySettings()`; logs in `notchy.log` next to it.
- Keep pure logic (settings clamping, title/preview cleaning, grouping, HSV, WMO→Sky, focus ticking, clipboard classification, battery/volume helpers) free of WPF calls so unit tests stay runnable; Windows-only integrations need a manual Windows smoke test (see `TODO.md` Milestones 7/9).
- New services (Milestone 9, adapted from `research/extracted/Notchy-main`): `WeatherService` (Open-Meteo + BigDataCloud, optional `Geolocator`), `QuietMode` (alarms-only DND via COM, marker file `quiet-mode.txt`), `FocusTimer` (injectable clock), `ClipboardHistory` (text-only JSON in `%AppData%\NotchyReimagined\clipboard.json`). No new NuGet deps.
- Milestone 10 services: `LyricsService` (LRCLIB synced lyrics + `LrcParser`), `CalendarService` + `IcsParser` (public ICS feeds, RRULE expansion), `UpdateChecker` (GitHub releases), `GlobalHotkeys` (`RegisterHotKey` via hidden `HwndSource`, combos parsed by pure `HotkeyParser`). Focus stats persist to `focus-stats.json`. Screenshot via `Native.CaptureScreenToClipboard()`.
- `research/` holds reference Notchy implementations and is git-ignored — never commit it.
- This sandbox is Alpine Linux aarch64 with no `dotnet`/`git`; installing the .NET 10 SDK there was OOM-killed (~2.3 GB free RAM), so compile verification must happen on Windows/CI.

## PiPPy brand assets (`assets/svg/`, `assets/png/`)
- Regenerate all with `python3 scripts/make_svg_assets.py` (traces wordmarks with potrace, exports 1024px transparent PNGs via cairosvg). Sources: `/tmp/pippy2/PiPPy/*.png` screenshots + references in `website/assets/pippy/`.
- Reference variants differ — don't mix them up: **tile** (`icon-tile.png`) is a dark `#111317` rounded square (r230) with capsule + star knocked out as transparent holes (stencil); **lockups** (`lockup-dark.png`, `lockup-dark-pill.png`) use a white pill with transparent capsule hole + blue sparkle star (`#4F76F2` / `#577CF5`); **standalone icon** + **wordmark** (`wordmark-180410.png`) use the dark pill `#101216` with white capsule + pale sparkle `#D5DBE9`.
- Star is a 4-point sparkle (`sparkle_path()`, waist 0.07), not a teardrop/blob.
