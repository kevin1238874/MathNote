param(
    [string]$InputDirectory = (Join-Path $PSScriptRoot "..\src\MathNote.Desktop\Assets\Icons\Toolbar\Source"),
    [string]$OutputDirectory = (Join-Path $PSScriptRoot "..\src\MathNote.Desktop\Assets\Icons\Toolbar"),
    [ValidateRange(24, 256)]
    [int]$Size = 64
)

$ErrorActionPreference = "Stop"
$sourceRoot = [IO.Path]::GetFullPath($InputDirectory)
$targetRoot = [IO.Path]::GetFullPath($OutputDirectory)

if (-not (Test-Path -LiteralPath $sourceRoot -PathType Container)) {
    throw "SVG input directory was not found: $sourceRoot"
}

$browserCandidates = @(
    "$env:ProgramFiles(x86)\Microsoft\Edge\Application\msedge.exe",
    "$env:ProgramFiles\Microsoft\Edge\Application\msedge.exe",
    "$env:ProgramFiles\Google\Chrome\Application\chrome.exe",
    "$env:ProgramFiles(x86)\Google\Chrome\Application\chrome.exe"
)
$browser = $browserCandidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (-not $browser) {
    throw "Microsoft Edge or Google Chrome is required to render the toolbar SVG files."
}

$icons = @(Get-ChildItem -LiteralPath $sourceRoot -Filter "*.svg" -File | Sort-Object Name)
if ($icons.Count -eq 0) {
    throw "No SVG icons were found in $sourceRoot"
}

New-Item -ItemType Directory -Force -Path $targetRoot | Out-Null
$temporaryRoot = Join-Path ([IO.Path]::GetTempPath()) ("mathnote-toolbar-icons-" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $temporaryRoot | Out-Null

try {
    $columns = 16
    $rows = [Math]::Ceiling($icons.Count / $columns)
    $sheetWidth = $columns * $Size
    $sheetHeight = $rows * $Size
    $htmlPath = Join-Path $temporaryRoot "icons.html"
    $sheetPath = Join-Path $temporaryRoot "icons.png"

    $tiles = foreach ($icon in $icons) {
        $uriPath = $icon.FullName.Replace('\', '/')
        "<div class='tile'><img src='file:///$uriPath' alt=''/></div>"
    }
    $html = @"
<!doctype html>
<html>
<head>
<meta charset="utf-8"/>
<style>
html, body { margin: 0; width: ${sheetWidth}px; height: ${sheetHeight}px; overflow: hidden; background: transparent; }
body { display: grid; grid-template-columns: repeat($columns, ${Size}px); grid-auto-rows: ${Size}px; }
.tile { width: ${Size}px; height: ${Size}px; display: grid; place-items: center; }
.tile img { width: ${Size}px; height: ${Size}px; display: block; object-fit: contain; }
</style>
</head>
<body>
$($tiles -join "`n")
</body>
</html>
"@
    Set-Content -LiteralPath $htmlPath -Value $html -Encoding UTF8

    $htmlUri = "file:///" + $htmlPath.Replace('\', '/')
    & $browser --headless --no-sandbox --disable-gpu --hide-scrollbars `
        --force-device-scale-factor=1 --default-background-color=00000000 `
        "--window-size=$sheetWidth,$sheetHeight" "--screenshot=$sheetPath" $htmlUri | Out-Null
    if (-not (Test-Path -LiteralPath $sheetPath)) {
        throw "The browser did not produce the toolbar icon sprite sheet."
    }

    Add-Type -AssemblyName System.Drawing
    $sheet = [Drawing.Bitmap]::FromFile($sheetPath)
    try {
        for ($index = 0; $index -lt $icons.Count; $index++) {
            $x = ($index % $columns) * $Size
            $y = [Math]::Floor($index / $columns) * $Size
            $output = Join-Path $targetRoot ($icons[$index].BaseName + ".png")
            $bitmap = [Drawing.Bitmap]::new($Size, $Size, [Drawing.Imaging.PixelFormat]::Format32bppArgb)
            try {
                $graphics = [Drawing.Graphics]::FromImage($bitmap)
                try {
                    $graphics.Clear([Drawing.Color]::Transparent)
                    $source = [Drawing.Rectangle]::new($x, $y, $Size, $Size)
                    $destination = [Drawing.Rectangle]::new(0, 0, $Size, $Size)
                    $graphics.DrawImage($sheet, $destination, $source, [Drawing.GraphicsUnit]::Pixel)
                }
                finally {
                    $graphics.Dispose()
                }
                $bitmap.Save($output, [Drawing.Imaging.ImageFormat]::Png)
            }
            finally {
                $bitmap.Dispose()
            }
        }
    }
    finally {
        $sheet.Dispose()
    }

    Write-Host "Rendered $($icons.Count) toolbar icons to $targetRoot"
}
finally {
    $resolvedTemporaryRoot = [IO.Path]::GetFullPath($temporaryRoot)
    if ($resolvedTemporaryRoot.StartsWith([IO.Path]::GetFullPath([IO.Path]::GetTempPath()), [StringComparison]::OrdinalIgnoreCase)) {
        Remove-Item -LiteralPath $resolvedTemporaryRoot -Recurse -Force -ErrorAction SilentlyContinue
    }
}
