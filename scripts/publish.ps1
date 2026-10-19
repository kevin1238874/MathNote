param(
    [switch]$Installer,
    [switch]$SkipBuild,
    [string]$Runtime = 'win-x64'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$versionFile = [xml](Get-Content (Join-Path $root 'Directory.Build.props'))
$version = [string]$versionFile.Project.PropertyGroup.MathNoteVersion
if (-not $version -or $version -notmatch '^\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?(?:\+[0-9A-Za-z.-]+)?$') {
    throw 'Directory.Build.props does not contain a valid MathNoteVersion.'
}
$numericVersion = ($version -split '[-+]', 2)[0]
$publishDir = Join-Path $root 'artifacts/publish'

if (-not $SkipBuild) {
    $expectedPublishDir = [IO.Path]::GetFullPath((Join-Path $root 'artifacts/publish'))
    $resolvedRoot = [IO.Path]::GetFullPath($root).TrimEnd([IO.Path]::DirectorySeparatorChar) +
        [IO.Path]::DirectorySeparatorChar
    if (-not $expectedPublishDir.StartsWith($resolvedRoot, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Refusing to clean publish directory outside the repository: $expectedPublishDir"
    }
    if (Test-Path -LiteralPath $expectedPublishDir) {
        Remove-Item -LiteralPath $expectedPublishDir -Recurse -Force
    }
    New-Item -ItemType Directory -Force -Path $expectedPublishDir | Out-Null
    dotnet restore (Join-Path $root 'src/MathNote.Desktop/MathNote.Desktop.csproj') -r $Runtime
    if ($LASTEXITCODE -ne 0) { throw 'dotnet restore for publish runtime failed.' }
    dotnet publish (Join-Path $root 'src/MathNote.Desktop/MathNote.Desktop.csproj') `
        -c Release -r $Runtime --self-contained true `
        -p:PublishSingleFile=false -p:DebugType=None -p:DebugSymbols=false `
        --no-restore -o $publishDir
    if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed.' }
}
elseif (-not (Test-Path -LiteralPath (Join-Path $publishDir 'MathNote.exe'))) {
    throw 'SkipBuild was requested but artifacts/publish/MathNote.exe does not exist.'
}

$portable = Join-Path $root "artifacts/MathNote-$version-$Runtime-portable.zip"
if (Test-Path $portable) { Remove-Item -LiteralPath $portable -Force }
Compress-Archive -Path (Join-Path $publishDir '*') -DestinationPath $portable -CompressionLevel Optimal

Write-Host "Portable MathNote: $portable"

if ($Installer) {
    $iscc = Get-Command 'ISCC.exe' -ErrorAction SilentlyContinue
    if (-not $iscc) {
        $candidates = @(
            (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6/ISCC.exe'),
            (Join-Path $env:ProgramFiles 'Inno Setup 6/ISCC.exe'),
            (Join-Path $env:LOCALAPPDATA 'Programs/Inno Setup 6/ISCC.exe')
        )
        foreach ($candidate in $candidates) {
            if (Test-Path $candidate) { $iscc = $candidate; break }
        }
    }
    if (-not $iscc) { throw 'Inno Setup 6 not found. Install it or run without -Installer.' }
    & $iscc "/DMyAppVersion=$version" "/DMyAppNumericVersion=$numericVersion" `
        (Join-Path $root 'installer/MathNote.iss')
    if ($LASTEXITCODE -ne 0) { throw 'Inno Setup compilation failed.' }
    Write-Host "Installer: $root/artifacts/installer"
}

& (Join-Path $PSScriptRoot 'release-metadata.ps1') -Version $version -Runtime $Runtime
