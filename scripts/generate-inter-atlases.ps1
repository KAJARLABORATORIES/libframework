param(
    [Parameter(Mandatory = $true)]
    [string]$InterTtfDir,

    [string]$MsdfAtlasGen = "msdf-atlas-gen",

    [string]$OutputDir = "libs/framework/Resources/Fonts/Inter",

    [int]$GlyphSize = 32,

    [int]$PxRange = 4
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

# Basic Latin (U+0020-U+007E), Latin-1 Supplement (U+00A0-U+00FF),
# and common typography punctuation (en-dash, em-dash, bullet, ellipsis).
# Glyph index 0 (.notdef) is added via a second input and flattened into the standard single-font JSON schema.
$charsetSpec = "[0x0020, 0x007E] [0x00A0, 0x00FF] 0x2013 0x2014 0x2022 0x2026"

$faces = @(
    "Inter-Thin",
    "Inter-ThinItalic",
    "Inter-ExtraLight",
    "Inter-ExtraLightItalic",
    "Inter-Light",
    "Inter-LightItalic",
    "Inter-Regular",
    "Inter-Italic",
    "Inter-Medium",
    "Inter-MediumItalic",
    "Inter-SemiBold",
    "Inter-SemiBoldItalic",
    "Inter-Bold",
    "Inter-BoldItalic",
    "Inter-ExtraBold",
    "Inter-ExtraBoldItalic",
    "Inter-Black",
    "Inter-BlackItalic"
)

if (-not (Test-Path $OutputDir)) {
    New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null
}

$totalBytes = 0L

foreach ($face in $faces) {
    $ttfPath = Join-Path $InterTtfDir "$face.ttf"
    if (-not (Test-Path $ttfPath)) {
        throw "Missing Inter TTF file: $ttfPath"
    }

    $pngPath = Join-Path $OutputDir "$face.png"
    $rawJsonPath = Join-Path $OutputDir "$face.raw.json"
    $jsonPath = Join-Path $OutputDir "$face.json"

    Write-Host "==> Generating $face..." -ForegroundColor Cyan

    & $MsdfAtlasGen `
        -font $ttfPath `
        -chars $charsetSpec `
        -and `
        -font $ttfPath `
        -glyphs "0" `
        -type msdf `
        -size $GlyphSize `
        -pxrange $PxRange `
        -square4 `
        -yorigin bottom `
        -imageout $pngPath `
        -json $rawJsonPath

    if ($LASTEXITCODE -ne 0) {
        throw "msdf-atlas-gen failed for $face with exit code $LASTEXITCODE"
    }

    # Flatten the two variants ([0]=unicode glyphs, [1]=.notdef index 0) into the standard single-font msdf-atlas-gen JSON schema.
    $raw = Get-Content -Path $rawJsonPath -Raw | ConvertFrom-Json
    $unicodeVariant = $raw.variants[0]
    $notdefVariant = $raw.variants[1]

    $mergedGlyphs = New-Object System.Collections.ArrayList
    foreach ($g in $notdefVariant.glyphs) {
        [void]$mergedGlyphs.Add($g)
    }
    foreach ($g in $unicodeVariant.glyphs) {
        [void]$mergedGlyphs.Add($g)
    }

    $flattened = [ordered]@{
        atlas   = $raw.atlas
        metrics = $unicodeVariant.metrics
        glyphs  = $mergedGlyphs
        kerning = $unicodeVariant.kerning
    }

    $jsonText = $flattened | ConvertTo-Json -Depth 10 -Compress
    [System.IO.File]::WriteAllText($jsonPath, $jsonText, (New-Object System.Text.UTF8Encoding($false)))
    Remove-Item -Path $rawJsonPath -Force

    $pngLen = (Get-Item $pngPath).Length
    $jsonLen = (Get-Item $jsonPath).Length
    $totalBytes += $pngLen + $jsonLen
    Write-Host ("    {0}x{1} | PNG: {2:N1} KB | JSON: {3:N1} KB | Glyphs: {4}" -f $raw.atlas.width, $raw.atlas.height, ($pngLen / 1KB), ($jsonLen / 1KB), $mergedGlyphs.Count)
}

Write-Host ("Generated {0} Inter MSDF faces ({1:N2} MB total)." -f $faces.Count, ($totalBytes / 1MB)) -ForegroundColor Green
