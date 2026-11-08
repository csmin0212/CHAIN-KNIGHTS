param([string]$Root = (Get-Location).Path)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$manifestPath = Join-Path $Root 'Docs/Art/v2_character_delivery.json'
$manifest = Get-Content -LiteralPath $manifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
foreach ($asset in $manifest.assets) {
    if (!$asset.source -or !(Test-Path -LiteralPath $asset.source)) { throw "Missing source: $($asset.name)" }
    $target = Join-Path $Root ('Assets/Resources/Art/' + $asset.name)
    New-Item -ItemType Directory -Force -Path (Split-Path $target) | Out-Null
    $dimensions = $asset.size.Split('x')
    $width = [int]$dimensions[0]; $height = [int]$dimensions[1]
    $inputImage = [System.Drawing.Bitmap]::FromFile($asset.source)
    $output = New-Object System.Drawing.Bitmap($width, $height, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $graphics = [System.Drawing.Graphics]::FromImage($output)
    try {
        $graphics.Clear([System.Drawing.Color]::Transparent)
        $graphics.CompositingMode = [System.Drawing.Drawing2D.CompositingMode]::SourceCopy
        $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $padding = if ($asset.name -like 'Arthurs/*') { 0 } else { 16 }
        $scale = [Math]::Min(($width - 2 * $padding) / $inputImage.Width, ($height - 2 * $padding) / $inputImage.Height)
        $drawWidth = [int][Math]::Round($inputImage.Width * $scale)
        $drawHeight = [int][Math]::Round($inputImage.Height * $scale)
        $destination = New-Object System.Drawing.Rectangle([int](($width - $drawWidth) / 2), [int](($height - $drawHeight) / 2), $drawWidth, $drawHeight)
        $graphics.DrawImage($inputImage, $destination)
        $output.Save($target, [System.Drawing.Imaging.ImageFormat]::Png)
    } finally { $graphics.Dispose(); $output.Dispose(); $inputImage.Dispose() }
    # Keep existing portrait GUIDs; new resources are single UI sprites without mipmaps.
    if (!(Test-Path -LiteralPath ($target + '.meta'))) {
        $guid = [guid]::NewGuid().ToString('N')
        $meta = @"
fileFormatVersion: 2
guid: $guid
TextureImporter:
  externalObjects: {}
  serializedVersion: 13
  textureType: 8
  spriteMode: 1
  alphaIsTransparency: 1
  npotScale: 0
  maxTextureSize: 2048
  mipmaps:
    enableMipMap: 0
  spriteBorder: {x: 0, y: 0, z: 0, w: 0}
"@
        [IO.File]::WriteAllText(($target + '.meta'), $meta, (New-Object Text.UTF8Encoding($false)))
    }
    Write-Output ('Exported ' + $asset.name)
}
