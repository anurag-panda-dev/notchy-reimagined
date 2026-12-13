# PiPPy — Build Guide

## Prerequisites

- Windows 10 version 1809 or later (Windows 11 recommended)
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- Git
- Optional: Visual Studio 2022+ with the **.NET desktop development** workload

The app targets `net10.0-windows10.0.19041.0` and uses WPF. It does **not** require the
Windows App SDK or an MSIX package.

## Build from source

```powershell
git clone https://github.com/<your-account>/pippy.git
cd pippy

dotnet restore PiPPy.slnx
dotnet build PiPPy.slnx --configuration Release
dotnet test PiPPy.slnx --configuration Release
```

Run the app:

```powershell
dotnet run --project src/PiPPy.App/PiPPy.App.csproj
```

## Publish a self-contained executable

This is the same publish step CI runs. End users do not need .NET installed:

```powershell
dotnet publish src/PiPPy.App/PiPPy.App.csproj `
  --configuration Release --runtime win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  --output artifacts/publish
```

Run `artifacts\publish\PiPPy.exe`.

## CI/CD (GitHub Actions)

`.github/workflows/build.yml` runs on `windows-latest` for pushes and pull requests to
`main`:

1. `actions/checkout@v4`
2. `actions/setup-dotnet@v4` with .NET `10.0.x`
3. `dotnet restore PiPPy.slnx`
4. `dotnet build PiPPy.slnx --configuration Release --no-restore`
5. `dotnet test PiPPy.slnx --configuration Release --no-build`
6. On push only: publish the self-contained single-file build and upload it as the
   `PiPPy-win-x64` artifact.

## Project structure

```text
PiPPy/
├── src/
│   └── PiPPy.App/       WPF app (island, services, settings, tray)
├── tests/
│   └── PiPPy.UnitTests/ xUnit tests for pure logic
├── docs/                           Research, architecture, feature matrix, build guide
├── .github/workflows/build.yml     Windows CI
├── PiPPy.slnx           Solution
└── TODO.md                         Milestone progress log
```

## Testing

```powershell
# All tests
dotnet test PiPPy.slnx --configuration Release

# Test project only
dotnet test tests/PiPPy.UnitTests/PiPPy.UnitTests.csproj --configuration Release
```

Unit tests cover pure logic (settings clamping, text cleaning, grouping, HSV conversion,
friendly app names). Windows-only integrations — notification listener, GSMTC media, tray,
fullscreen detection — need a manual smoke test on Windows; see the checklist in `TODO.md`.

## Troubleshooting

- **Missing .NET 10 SDK** — install from Microsoft's website; `global.json` pins the SDK
  band with `rollForward: latestMajor`.
- **Restore failures** — check network access to nuget.org, then re-run `dotnet restore`.
- **No notifications in the island** — grant notification access in Windows Settings →
  Privacy & security → Notifications, and check `%AppData%\PiPPy\pippy.log`.
- **Island hidden** — it auto-hides over fullscreen apps when that setting is enabled;
  the app keeps running in the tray (check the `^` overflow menu).
- **SmartScreen warning** — CI builds are unsigned; only run artifacts from sources you trust.

## Installer

Not built yet — see Milestone 8 in `TODO.md` (WiX or MSIX). Until then, distribute the
self-contained single-file publish output from CI.
