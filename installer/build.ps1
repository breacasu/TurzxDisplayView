# Builds and stages TurzxDisplayView, then optionally compiles the Inno Setup installer.
#
# Usage:
#   powershell -ExecutionPolicy Bypass -File installer\build.ps1
#   powershell -ExecutionPolicy Bypass -File installer\build.ps1 -SkipInnoSetup
#   powershell -ExecutionPolicy Bypass -File installer\build.ps1 -Version 1.1.0

param(
    [string]$Configuration = "Release",
    [string]$Version = "",
    [switch]$SkipInnoSetup
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path $PSScriptRoot
$stagingDir = Join-Path $PSScriptRoot "build"
$solution = Join-Path $repoRoot "TurzxDisplayView.sln"

Write-Host "=== TurzxDisplayView Installer Build ==="
Write-Host "  Repository: $repoRoot"
Write-Host "  Configuration: $Configuration"

if (Test-Path $stagingDir) {
    Remove-Item $stagingDir -Recurse -Force
}
New-Item -ItemType Directory -Path $stagingDir -Force | Out-Null

Write-Host "=== Building solution ==="
dotnet clean $solution -c $Configuration 2>$null
$buildArgs = @($solution, "-c", $Configuration)
if (-not [string]::IsNullOrWhiteSpace($Version)) {
    $buildArgs += "-p:Version=$Version"
}
& dotnet build @buildArgs
if ($LASTEXITCODE -ne 0) {
    throw "TurzxDisplayView build failed."
}

$patchOutput = Join-Path $repoRoot "src\DisplayViewPatch\bin\$Configuration\net48"
$coreOutput = Join-Path $repoRoot "src\DisplayView.Core\bin\$Configuration\net48"
$viewerOutput = Join-Path $repoRoot "src\TurzxDisplayView\bin\x64\$Configuration\net48"

foreach ($required in @(
    (Join-Path $patchOutput "DisplayViewPatch.dll"),
    (Join-Path $coreOutput "DisplayView.Core.dll"),
    (Join-Path $viewerOutput "TurzxDisplayView.exe")
)) {
    if (-not (Test-Path $required)) {
        throw "Required build artifact not found: $required"
    }
}

$patchesDir = Join-Path $stagingDir "patches"
New-Item -ItemType Directory -Path $patchesDir -Force | Out-Null
Copy-Item (Join-Path $patchOutput "DisplayViewPatch.dll") $patchesDir -Force
Copy-Item (Join-Path $coreOutput "DisplayView.Core.dll") $patchesDir -Force
Copy-Item (Join-Path $viewerOutput "TurzxDisplayView.exe") $stagingDir -Force
Copy-Item (Join-Path $viewerOutput "TurzxDisplayView.exe.config") $stagingDir -Force -ErrorAction SilentlyContinue
# The viewer loads DisplayView.Core.dll at startup, so it must sit next to the exe.
Copy-Item (Join-Path $viewerOutput "DisplayView.Core.dll") $stagingDir -Force
Copy-Item (Join-Path $repoRoot "README.md"), (Join-Path $repoRoot "TECHNICAL.md"), (Join-Path $repoRoot "LICENSE") $stagingDir -Force
$screenshotSource = Join-Path $repoRoot "assets\screenshots\turzx-display-view.png"
if (Test-Path $screenshotSource) {
    $screenshotDestination = Join-Path $stagingDir "assets\screenshots"
    New-Item -ItemType Directory -Path $screenshotDestination -Force | Out-Null
    Copy-Item $screenshotSource $screenshotDestination -Force
}
Get-ChildItem $stagingDir -Filter "*.pdb" -Recurse | Remove-Item -Force

Write-Host "=== Staging complete ==="
Get-ChildItem $stagingDir -Recurse | ForEach-Object {
    Write-Host "  $($_.FullName.Replace($stagingDir, '.'))"
}

if ($SkipInnoSetup) {
    Write-Host "-SkipInnoSetup: skipping Inno Setup compilation"
    exit 0
}

$iscc = $null
foreach ($candidate in @(
    "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
    "C:\Program Files\Inno Setup 6\ISCC.exe",
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
)) {
    if (Test-Path $candidate) {
        $iscc = $candidate
        break
    }
}

if (-not $iscc) {
    Write-Warning "Inno Setup (ISCC.exe) not found. Staged files are in: $stagingDir"
    exit 0
}

$issFile = Join-Path $PSScriptRoot "TurzxDisplayView.iss"
$isccArgs = @($issFile)
if (-not [string]::IsNullOrWhiteSpace($Version)) {
    $isccArgs += "/DAppVersion=$Version"
}

Write-Host "=== Compiling installer ==="
& $iscc @isccArgs
if ($LASTEXITCODE -ne 0) {
    throw "Inno Setup compilation failed."
}

$outputDir = Join-Path $PSScriptRoot "output"
if (Test-Path $outputDir) {
    Get-ChildItem $outputDir -Filter "*.exe" | ForEach-Object {
        Write-Host "Installer: $($_.FullName)"
    }
}
