# Proves that the church songs survive an update and an uninstall.
# Installs the old version in a test folder, writes a song in the real church-song folder, installs the
# new version over it, opens it once, finds the song unchanged, uninstalls, finds it again, cleans up.
#
#   pwsh tools\Installer\test-update-keeps-songs.ps1 -Old <1.0.12 setup> -New <1.0.13 setup> -Folder E:\MF_Update_Test
param(
    [Parameter(Mandatory)] [string] $Old,
    [Parameter(Mandatory)] [string] $New,
    [Parameter(Mandatory)] [string] $Folder,
    [string] $TestDll = "$PSScriptRoot\..\..\tests\MessageFlow.Tests\bin\Release\net10.0-windows\MessageFlow.Tests.dll",
    [switch] $KeepInstalled
)

$ErrorActionPreference = 'Stop'
if (Test-Path $Folder) { throw "$Folder already exists: choose an empty folder" }

function Invoke-Setup([string] $setup, [string] $what) {
    Write-Output "$(Get-Date -Format 'HH:mm:ss') installing $what"
    $run = Start-Process $setup -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/NOICONS', '/MERGETASKS=!desktopicon', "/DIR=`"$Folder`"" -PassThru -Wait
    if ($run.ExitCode -ne 0) { throw "$what setup ended with code $($run.ExitCode)" }
    "{0} installed: version {1}" -f $what, (Get-Item "$Folder\MessageFlow.App.exe").VersionInfo.ProductVersion
}

function Invoke-Step([string] $step) {
    $env:MF_SURVIVAL = $step
    try {
        dotnet vstest $TestDll --TestCaseFilter:"FullyQualifiedName~InstallerSurvivalSteps" | Select-Object -Last 4
        if ($LASTEXITCODE -ne 0) { throw "church song step '$step' failed" }
        "church song step '$step': ok"
    }
    finally { Remove-Item env:MF_SURVIVAL }
}

Invoke-Setup $Old 'old version'
Invoke-Step 'write'
Invoke-Setup $New 'new version over it'
Invoke-Step 'check'

$app = Start-Process "$Folder\MessageFlow.App.exe" -PassThru
Start-Sleep 25
if ($app.HasExited) { throw 'the new version closed by itself' }
$null = $app.CloseMainWindow()
if (-not $app.WaitForExit(15000)) { Stop-Process -Id $app.Id -Force }
Invoke-Step 'check'

if (-not $KeepInstalled) {
    Start-Process "$Folder\unins000.exe" -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART' -Wait
    Invoke-Step 'check'
    Invoke-Step 'clean'
}
'THE CHURCH SONGS SURVIVED'
