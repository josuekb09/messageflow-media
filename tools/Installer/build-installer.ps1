#Requires -Version 5.1
<#
.SYNOPSIS
  Publishes MessageFlow Media and compiles MessageFlowMediaSetup.exe with Inno Setup.

.NOTES
  Copyright (c) 2026 MessageFlow Media project author.
  Distributed free of charge for church use. Not for sale.
#>
[CmdletBinding()]
param(
    [string]$RepoRoot,
    [string]$Configuration = "Release",
    # Optional: read the library from this file instead of database\messageflow.db (for example a
    # copy, so the reference library is never opened), and put all build output under WorkRoot.
    [string]$DatabaseFile,
    [string]$WorkRoot,
    # 1.0.13: ffmpeg.exe for "Optimise the video" (shipped in {app}\ffmpeg with its licence).
    # Default: the ffmpeg.exe found on the PATH.
    [string]$FfmpegExe,
    # TEST installer: installs beside the normal MessageFlow instead of replacing it.
    [switch]$Beta
)

$ErrorActionPreference = "Stop"

$scriptDir = $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($scriptDir)) {
    $scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
}
if ([string]::IsNullOrWhiteSpace($RepoRoot)) {
    $RepoRoot = (Resolve-Path (Join-Path $scriptDir "..\..")).Path
}

# Publish temp state is isolated from the machine-wide caches so a release build
# cannot pick up half-restored packages. It lives beside the repository rather
# than on a fixed drive letter, because the repository is not always on D:.
# dist\ is gitignored, so nothing here reaches source control.
if ([string]::IsNullOrWhiteSpace($WorkRoot)) {
    $WorkRoot = Join-Path $RepoRoot "dist"
}
$tempRoot = Join-Path $WorkRoot "_tmp"
$env:TEMP = $tempRoot
$env:TMP = $tempRoot
$env:NUGET_PACKAGES = Join-Path $tempRoot "nuget"
$env:NUGET_HTTP_CACHE_PATH = Join-Path $tempRoot "nuget-http"
$env:DOTNET_CLI_HOME = Join-Path $tempRoot "dotnet-cli"
New-Item -ItemType Directory -Force -Path $env:NUGET_PACKAGES, $env:NUGET_HTTP_CACHE_PATH, $env:DOTNET_CLI_HOME | Out-Null

$publishDir = Join-Path $WorkRoot "publish"
$outputDir = $WorkRoot
$databaseFile = if ([string]::IsNullOrWhiteSpace($DatabaseFile)) { Join-Path $RepoRoot "database\messageflow.db" } else { $DatabaseFile }
$issFile = Join-Path $RepoRoot "messageflow.iss"
$appProject = Join-Path $RepoRoot "src\MessageFlow.App\MessageFlow.App.csproj"

if (-not (Test-Path -LiteralPath $databaseFile)) {
    throw "The production database was not found: $databaseFile"
}

New-Item -ItemType Directory -Force -Path $publishDir, $outputDir, $tempRoot | Out-Null

$snapshotDb = Join-Path $tempRoot "bundled-messageflow.db"
$snapshotScript = Join-Path $scriptDir "snapshot-sqlite.py"
$verifyScript = Join-Path $scriptDir "verify-library.py"
$integrityScript = Join-Path $scriptDir "check-snapshot-integrity.py"
if (Test-Path -LiteralPath $snapshotDb) {
    Remove-Item -LiteralPath $snapshotDb -Force
}

$pythonCmd = if (Get-Command py -ErrorAction SilentlyContinue) { "py" } else { "python" }

Write-Host "Checkpointing SQLite WAL and creating a consistent snapshot (VACUUM INTO)..."
& $pythonCmd $snapshotScript $databaseFile $snapshotDb
if ($LASTEXITCODE -ne 0) {
    throw "SQLite snapshot failed."
}

Write-Host "Removing favorites and projection history from the snapshot..."
& $pythonCmd (Join-Path $scriptDir "clear-user-state.py") $snapshotDb
if ($LASTEXITCODE -ne 0) {
    throw "Clearing user state from the snapshot failed."
}

Write-Host "Checking snapshot integrity (repairs index-only defects)..."
& $pythonCmd $integrityScript $snapshotDb
if ($LASTEXITCODE -ne 0) {
    throw "Bundled SQLite snapshot failed integrity_check."
}

Write-Host "Verifying bundled library counts..."
& $pythonCmd $verifyScript $snapshotDb
if ($LASTEXITCODE -ne 0) {
    throw "Bundled SQLite snapshot failed library verification."
}

Write-Host "Publishing self-contained win-x64 Release..."
$env:TEMP = $tempRoot
$env:TMP = $tempRoot
$env:NUGET_PACKAGES = Join-Path $tempRoot "nuget"
$env:NUGET_HTTP_CACHE_PATH = Join-Path $tempRoot "nuget-http"
$env:DOTNET_CLI_HOME = Join-Path $tempRoot "dotnet-cli"
dotnet publish $appProject `
    -c $Configuration `
    -r win-x64 `
    --self-contained true `
    -p:DebugType=None `
    -p:DebugSymbols=false `
    -o $publishDir
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed."
}

# 1.0.13 phase 7: LibVLC (x64) comes with the publish; ffmpeg converts difficult videos.
if (-not (Test-Path -LiteralPath (Join-Path $publishDir "libvlc\win-x64\libvlc.dll"))) {
    throw "LibVLC (libvlc\win-x64) is missing from the publish folder."
}
if ([string]::IsNullOrWhiteSpace($FfmpegExe)) {
    $found = Get-Command ffmpeg.exe -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($found) { $FfmpegExe = $found.Source }
}
if ([string]::IsNullOrWhiteSpace($FfmpegExe) -or -not (Test-Path -LiteralPath $FfmpegExe)) {
    throw "ffmpeg.exe was not found: pass -FfmpegExe <path to ffmpeg.exe>."
}
$ffmpegDir = Join-Path $publishDir "ffmpeg"
New-Item -ItemType Directory -Force -Path $ffmpegDir | Out-Null
Copy-Item -LiteralPath $FfmpegExe -Destination (Join-Path $ffmpegDir "ffmpeg.exe") -Force
$ffmpegLicense = Join-Path (Split-Path -Parent (Split-Path -Parent $FfmpegExe)) "LICENSE"
if (Test-Path -LiteralPath $ffmpegLicense) {
    Copy-Item -LiteralPath $ffmpegLicense -Destination (Join-Path $ffmpegDir "LICENSE.txt") -Force
}
Set-Content -LiteralPath (Join-Path $ffmpegDir "README.txt") -Encoding UTF8 -Value @(
    "ffmpeg.exe is a separate program (FFmpeg, https://ffmpeg.org, GPL; build from $FfmpegExe).",
    "MessageFlow runs it only for 'Optimise the video', to make an H.264 1080p 30 fps copy.",
    "Source code: https://ffmpeg.org/download.html"
)

$publishDatabaseDir = Join-Path $publishDir "database"
New-Item -ItemType Directory -Force -Path $publishDatabaseDir | Out-Null
Copy-Item -LiteralPath $snapshotDb -Destination (Join-Path $publishDatabaseDir "messageflow.db") -Force

$isccCandidates = @(
    (Join-Path $RepoRoot "Inno Setup 6\ISCC.exe"),
    (Join-Path ${env:ProgramFiles(x86)} "Inno Setup 6\ISCC.exe"),
    (Join-Path $env:ProgramFiles "Inno Setup 6\ISCC.exe")
)
$iscc = $isccCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) {
    throw "Inno Setup Compiler (ISCC.exe) was not found. Install Inno Setup 6, then run: ISCC.exe `"$issFile`""
}

Write-Host "Compiling installer with $iscc..."
$isccArguments = @("/DDatabaseFile=$snapshotDb", "/DPublishDir=$publishDir", "/DOutputDir=$outputDir")
if ($Beta) { $isccArguments += "/DBeta" }
& $iscc @isccArguments $issFile
if ($LASTEXITCODE -ne 0) {
    throw "ISCC failed."
}

$setup = Join-Path $outputDir "MessageFlowMediaSetup.exe"
if (-not (Test-Path -LiteralPath $setup)) {
    throw "Installer was not created: $setup"
}

Get-Item -LiteralPath $setup | Format-List FullName, Length, LastWriteTime
Write-Host "Installer ready: $setup"
