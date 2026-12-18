# Proves that an update keeps the church's work: church songs, favourites (paragraph and verse),
# and settings. Installs the old version in a test folder, marks a song, two favourites and a
# setting, installs the new version over it, opens it once (it takes the favourites from the old
# library), finds everything unchanged, uninstalls, finds the song again, cleans up.
#
#   pwsh tools\Installer\test-update-keeps-songs.ps1 -Old <1.0.12 setup> -New <1.0.13 setup> -Folder E:\MF_Update_Test [-UserFolder E:\x]
#
# -UserFolder keeps the test away from the church songs of this PC (MESSAGEFLOW_USER_DIR).
param(
    [Parameter(Mandatory)] [string] $Old,
    [Parameter(Mandatory)] [string] $New,
    [Parameter(Mandatory)] [string] $Folder,
    [string] $UserFolder,
    [string] $TestDll = "$PSScriptRoot\..\..\tests\MessageFlow.Tests\bin\Release\net10.0-windows\MessageFlow.Tests.dll",
    [switch] $KeepInstalled
)

$ErrorActionPreference = 'Stop'
if (Test-Path "$Folder\MessageFlow.App.exe") { throw "$Folder already holds MessageFlow: choose an empty folder" }
if ($UserFolder) { $env:MESSAGEFLOW_USER_DIR = $UserFolder }
$env:MF_SURVIVAL_APP = $Folder

function Invoke-Setup([string] $setup, [string] $what) {
    Write-Output "$(Get-Date -Format 'HH:mm:ss') installing $what"
    $run = Start-Process $setup -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/CURRENTUSER', '/NOICONS', '/TASKS=""', "/DIR=`"$Folder`"" -PassThru -Wait
    if ($run.ExitCode -ne 0) { throw "$what setup ended with code $($run.ExitCode)" }
    "{0} installed: version {1}" -f $what, (Get-Item "$Folder\MessageFlow.App.exe").VersionInfo.ProductVersion
}

function Invoke-Step([string] $step) {
    $env:MF_SURVIVAL = $step
    try {
        $out = dotnet test $TestDll --filter "FullyQualifiedName~InstallerSurvivalSteps"
        if ($LASTEXITCODE -ne 0) { $out | Select-Object -Last 15; throw "step '$step' failed" }
        "step '$step': ok"
    }
    finally { Remove-Item env:MF_SURVIVAL }
}

Invoke-Setup $Old 'old version'
Invoke-Step 'write'
Invoke-Setup $New 'new version over it'
"old library put aside by the setup: " + (Test-Path "$Folder\database\messageflow-previous.db")

$log = "$Folder\logs\app-startup.log"
if (Test-Path $log) { Clear-Content $log }
$app = Start-Process "$Folder\MessageFlow.App.exe" -WorkingDirectory $Folder -PassThru
for ($i = 0; $i -lt 90; $i++) { Start-Sleep 1; if ((Test-Path $log) -and (Select-String -Path $log -Pattern 'UI interactive' -Quiet)) { break } }
Start-Sleep 5
if ($app.HasExited) { throw 'the new version closed by itself' }
"opened in about $i s; " + ((Select-String -Path $log -Pattern 'brought back|previous library' | ForEach-Object Line) -join ' / ')
$null = $app.CloseMainWindow()
if (-not $app.WaitForExit(20000)) { Stop-Process -Id $app.Id -Force; throw 'the new version did not close' }
"old library removed after the first start: " + (-not (Test-Path "$Folder\database\messageflow-previous.db"))
Invoke-Step 'check'

if (-not $KeepInstalled) {
    Start-Process "$Folder\unins000.exe" -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART' -Wait
    Start-Sleep 3
    "uninstalled: " + (-not (Test-Path "$Folder\MessageFlow.App.exe"))
    $env:MF_SURVIVAL_APP = ''
    Invoke-Step 'check'
    Invoke-Step 'clean'
}
'THE CHURCH SONGS, FAVOURITES AND SETTINGS SURVIVED'
