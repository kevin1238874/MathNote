param(
    [Parameter(Mandatory = $true)][string]$Installer,
    [string]$PreviousInstaller
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$temporaryRoot = if ($env:RUNNER_TEMP) { $env:RUNNER_TEMP } else { [IO.Path]::GetTempPath() }
$testRoot = Join-Path $temporaryRoot "MathNote-Install-$([guid]::NewGuid().ToString('N'))"
$installDir = Join-Path $testRoot 'App'
$dataDir = Join-Path $testRoot 'UserData'
New-Item -ItemType Directory -Force $installDir, $dataDir | Out-Null
$sentinel = Join-Path $dataDir 'must-survive-uninstall.txt'
[IO.File]::WriteAllText($sentinel, 'user-notebook-data', [Text.UTF8Encoding]::new($false))

function Install-MathNote([string]$setup) {
    $arguments = @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/DIR=$installDir")
    $process = Start-Process -FilePath (Resolve-Path $setup) -ArgumentList $arguments -Wait -PassThru
    if ($process.ExitCode -ne 0) { throw "Installer failed with exit code $($process.ExitCode)." }
    if (-not (Test-Path (Join-Path $installDir 'MathNote.exe'))) { throw 'Installed executable is missing.' }
}

try {
    if ($PreviousInstaller -and (Test-Path $PreviousInstaller)) { Install-MathNote $PreviousInstaller }
    Install-MathNote $Installer
    & (Join-Path $root 'tests/MathNote.UITests/bin/Release/net10.0-windows10.0.19041.0/MathNote.UITests.exe') `
        (Join-Path $installDir 'MathNote.exe')
    if ($LASTEXITCODE -ne 0) { throw 'Installed application UI smoke test failed.' }
    $uninstaller = Join-Path $installDir 'unins000.exe'
    if (-not (Test-Path $uninstaller)) { throw 'Uninstaller is missing.' }
    $uninstall = Start-Process -FilePath $uninstaller `
        -ArgumentList @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART') -Wait -PassThru
    if ($uninstall.ExitCode -ne 0) { throw "Uninstall failed with exit code $($uninstall.ExitCode)." }
    if (-not (Test-Path $sentinel)) { throw 'Uninstall removed user data.' }
    Write-Host 'Clean install, optional upgrade, startup and uninstall checks passed.'
}
finally {
    if (Test-Path $testRoot) { Remove-Item -LiteralPath $testRoot -Recurse -Force }
}
