param([string]$Tag)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$props = [xml](Get-Content (Join-Path $root 'Directory.Build.props'))
$version = [string]$props.Project.PropertyGroup.MathNoteVersion
if ($version -notmatch '^\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?(?:\+[0-9A-Za-z.-]+)?$') {
    throw "Invalid MathNoteVersion '$version'."
}
if ($Tag -and $Tag -ne "v$version") {
    throw "Tag '$Tag' does not match Directory.Build.props version 'v$version'."
}
$duplicates = Get-ChildItem (Join-Path $root 'src') -Filter *.csproj -Recurse |
    Select-String -Pattern '<(Version|AssemblyVersion|FileVersion)>(?!\$\()'
if ($duplicates) {
    throw "Project-level product version declarations are forbidden:`n$duplicates"
}
Write-Host "MathNote version contract is consistent: $version"
