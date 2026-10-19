param(
    [Parameter(Mandatory = $true)][string]$Version,
    [string]$Runtime = 'win-x64'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$artifacts = Join-Path $root 'artifacts'
$portablePath = Join-Path $artifacts "MathNote-$Version-$Runtime-portable.zip"
$installerPath = Join-Path $artifacts "installer/MathNote_Setup_$Version.exe"
if (-not (Test-Path -LiteralPath $portablePath -PathType Leaf)) {
    throw "The expected portable artifact was not found: $portablePath"
}
$files = @((Get-Item -LiteralPath $portablePath))
if (Test-Path -LiteralPath $installerPath -PathType Leaf) {
    $files += Get-Item -LiteralPath $installerPath
}

$checksumPath = Join-Path $artifacts "MathNote-$Version-SHA256SUMS.txt"
$checksumLines = foreach ($file in $files) {
    $hash = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $($file.Name)"
}
[IO.File]::WriteAllLines($checksumPath, $checksumLines, [Text.UTF8Encoding]::new($false))

$packageJson = dotnet list (Join-Path $root 'MathNote.slnx') package --include-transitive --format json
if ($LASTEXITCODE -ne 0) { throw 'Unable to inventory NuGet dependencies.' }
$inventory = $packageJson | ConvertFrom-Json
$components = @{}
foreach ($project in $inventory.projects) {
    foreach ($framework in $project.frameworks) {
        foreach ($package in @($framework.topLevelPackages) + @($framework.transitivePackages)) {
            if ($package.id -and $package.resolvedVersion) {
                $key = "$($package.id)@$($package.resolvedVersion)"
                $components[$key] = [ordered]@{
                    type = 'library'
                    name = $package.id
                    version = $package.resolvedVersion
                    'bom-ref' = "pkg:nuget/$($package.id)@$($package.resolvedVersion)"
                    purl = "pkg:nuget/$($package.id)@$($package.resolvedVersion)"
                }
            }
        }
    }
}
$sbom = [ordered]@{
    bomFormat = 'CycloneDX'
    specVersion = '1.5'
    serialNumber = "urn:uuid:$([guid]::NewGuid())"
    version = 1
    metadata = [ordered]@{
        timestamp = [DateTimeOffset]::UtcNow.ToString('O')
        component = [ordered]@{ type = 'application'; name = 'MathNote'; version = $Version }
    }
    components = @($components.Values | Sort-Object name, version)
}
$sbomPath = Join-Path $artifacts "MathNote-$Version-sbom.cdx.json"
[IO.File]::WriteAllText(
    $sbomPath,
    ($sbom | ConvertTo-Json -Depth 8),
    [Text.UTF8Encoding]::new($false))
Write-Host "Checksums: $checksumPath"
Write-Host "SBOM: $sbomPath"
