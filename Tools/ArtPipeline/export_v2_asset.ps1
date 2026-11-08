param([Parameter(Mandatory=$true)][string]$Record, [string]$Root=(Get-Location).Path)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$asset=Get-Content -LiteralPath $Record -Raw -Encoding UTF8 | ConvertFrom-Json
if ($asset.name -notmatch '^(Cards|Enemies|Backgrounds|Icons|UI)/[a-z0-9_]+\.png$') { throw 'Invalid asset path' }
$target=Join-Path $Root ('Assets/Resources/Art/'+$asset.name)
New-Item -ItemType Directory -Force -Path (Split-Path $target) | Out-Null
if (Test-Path -LiteralPath $target) {
    $backup=Join-Path $Root ('Docs/Art/Archive/before_v2_pass/'+$asset.name)
    if (!(Test-Path -LiteralPath $backup)) {
        New-Item -ItemType Directory -Force -Path (Split-Path $backup) | Out-Null
        Copy-Item -LiteralPath $target -Destination $backup
    }
}
$dimensions=$asset.size.Split('x'); $width=[int]$dimensions[0]; $height=[int]$dimensions[1]
$inputImage=[Drawing.Bitmap]::FromFile($asset.source)
$output=New-Object Drawing.Bitmap($width,$height,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
$graphics=[Drawing.Graphics]::FromImage($output)
try {
    if ($asset.transparent) {
        $graphics.Clear([Drawing.Color]::Transparent)
        $graphics.CompositingMode=[Drawing.Drawing2D.CompositingMode]::SourceCopy
    } else {
        $graphics.Clear([Drawing.Color]::FromArgb(255,21,22,27))
        $graphics.CompositingMode=[Drawing.Drawing2D.CompositingMode]::SourceOver
    }
    $graphics.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $graphics.PixelOffsetMode=[Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    if ($asset.mode -eq 'stretch') {
        $destination=New-Object Drawing.Rectangle(0,0,$width,$height)
    } else {
        $scale=if($asset.mode -eq 'cover'){[Math]::Max($width/$inputImage.Width,$height/$inputImage.Height)}else{[Math]::Min(($width-12)/$inputImage.Width,($height-12)/$inputImage.Height)}
        $dw=[int][Math]::Round($inputImage.Width*$scale); $dh=[int][Math]::Round($inputImage.Height*$scale)
        $dy=if($asset.card){0}else{[int](($height-$dh)/2)}
        $destination=New-Object Drawing.Rectangle([int](($width-$dw)/2),$dy,$dw,$dh)
    }
    $graphics.DrawImage($inputImage,$destination)
    $output.Save($target,[Drawing.Imaging.ImageFormat]::Png)
} finally { $graphics.Dispose(); $output.Dispose(); $inputImage.Dispose() }
$b=$asset.border
$border="{x: $($b[0]), y: $($b[1]), z: $($b[2]), w: $($b[3])}"
$metaPath=$target+'.meta'
if (Test-Path -LiteralPath $metaPath) {
    $meta=[IO.File]::ReadAllText($metaPath)
    $meta=$meta -replace '(?m)^  spriteBorder:.*$',('  spriteBorder: '+$border)
    $meta=$meta -replace '(?m)^  maxTextureSize:.*$','  maxTextureSize: 4096'
} else {
    $guid=[guid]::NewGuid().ToString('N')
    $meta=@"
fileFormatVersion: 2
guid: $guid
TextureImporter:
  externalObjects: {}
  serializedVersion: 13
  textureType: 8
  spriteMode: 1
  alphaIsTransparency: 1
  npotScale: 0
  maxTextureSize: 4096
  spriteMeshType: 0
  mipmaps:
    enableMipMap: 0
  spriteBorder: $border
"@
}
[IO.File]::WriteAllText($metaPath,$meta,(New-Object Text.UTF8Encoding($false)))
$asset | Add-Member -NotePropertyName exported -NotePropertyValue $true -Force
$asset | Add-Member -NotePropertyName exported_sha256 -NotePropertyValue ((Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash.ToLowerInvariant()) -Force
[IO.File]::WriteAllText((Join-Path $Root $Record),($asset | ConvertTo-Json -Depth 12),(New-Object Text.UTF8Encoding($false)))
Write-Output ('Exported '+$asset.name)
