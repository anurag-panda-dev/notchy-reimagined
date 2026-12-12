# Notchy Reimagined — one-shot Windows build / test / publish script.
# Run from the repo root in PowerShell:  .\build.ps1            (build + test)
#                                         .\build.ps1 -Publish  (also produce the single-file exe)
param(
    [switch]$Publish,
    [switch]$Run
)

$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

function Invoke-Step([string]$Name, [string[]]$DotnetArgs) {
    Write-Host "`n==> $Name" -ForegroundColor Cyan
    Write-Host "    dotnet $($DotnetArgs -join ' ')"
    & dotnet @DotnetArgs
    if ($LASTEXITCODE -ne 0) { throw "Step failed: $Name (exit $LASTEXITCODE)" }
}

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw ".NET SDK not found. Install the .NET 10 SDK from https://dotnet.microsoft.com/download/dotnet/10.0"
}

Invoke-Step 'Restore' @('restore', 'NotchyReimagined.slnx')
Invoke-Step 'Build (Release)' @('build', 'NotchyReimagined.slnx', '--configuration', 'Release', '--no-restore')
Invoke-Step 'Test (Release)' @('test', 'NotchyReimagined.slnx', '--configuration', 'Release', '--no-build', '--verbosity', 'normal')

if ($Publish) {
    Invoke-Step 'Publish (self-contained single file, win-x64)' @(
        'publish', 'src/NotchyReimagined.App/NotchyReimagined.App.csproj',
        '--configuration', 'Release', '--runtime', 'win-x64', '--self-contained', 'true',
        '-p:PublishSingleFile=true', '-p:IncludeNativeLibrariesForSelfExtract=true',
        '--output', 'artifacts/publish'
    )
    Write-Host "`nBuilt: artifacts\publish\NotchyReimagined.exe" -ForegroundColor Green
}

if ($Run) {
    Write-Host "`n==> Run" -ForegroundColor Cyan
    & dotnet run --project src/NotchyReimagined.App/NotchyReimagined.App.csproj
}

Write-Host "`nDone." -ForegroundColor Green
