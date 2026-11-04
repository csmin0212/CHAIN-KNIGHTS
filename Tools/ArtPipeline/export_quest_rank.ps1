param([string]$Root=(Get-Location).Path)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
if(-not ('QuestRankBounds' -as [type])) {
    Add-Type -ReferencedAssemblies @([Drawing.Bitmap].Assembly.Location,[Drawing.Rectangle].Assembly.Location) -TypeDefinition @'
using System.Drawing;
public static class QuestRankBounds {
    public static Rectangle Find(Bitmap image) {
        int x0=image.Width,y0=image.Height,x1=-1,y1=-1;
        for(int y=0;y<image.Height;y++)for(int x=0;x<image.Width;x++)
            if(image.GetPixel(x,y).A>0){if(x<x0)x0=x;if(x>x1)x1=x;if(y<y0)y0=y;if(y>y1)y1=y;}
        if(x1<0)throw new System.InvalidOperationException("Empty rank image");
        return Rectangle.FromLTRB(x0,y0,x1+1,y1+1);
    }
}
'@
}
$manifest=Join-Path $Root 'Docs/Art/quest_rank_delivery.json'
$data=Get-Content -LiteralPath $manifest -Raw -Encoding UTF8 | ConvertFrom-Json
foreach($asset in $data.assets) {
    if($asset.output -notmatch '^Assets/Resources/Art/(Quests/quest_[a-z0-9_]+|UI/rank_(c|b|a|s|splus))\.png$'){throw 'Invalid destination'}
    $target=Join-Path $Root $asset.output
    New-Item -ItemType Directory -Force -Path (Split-Path $target) | Out-Null
    $source=Join-Path $Root $asset.source
    $inputImage=[Drawing.Bitmap]::FromFile($source)
    $width=[int]$asset.size[0];$height=[int]$asset.size[1]
    $output=New-Object Drawing.Bitmap($width,$height,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $graphics=[Drawing.Graphics]::FromImage($output)
    try {
        $graphics.Clear($(if($asset.kind -eq 'rank'){[Drawing.Color]::Transparent}else{[Drawing.Color]::FromArgb(255,21,22,27)}))
        $graphics.CompositingMode=if($asset.kind -eq 'rank'){[Drawing.Drawing2D.CompositingMode]::SourceCopy}else{[Drawing.Drawing2D.CompositingMode]::SourceOver}
        $graphics.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $graphics.PixelOffsetMode=[Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        if($asset.kind -eq 'rank') {
            if([Math]::Abs($inputImage.Width/$inputImage.Height-1) -gt 0.02){throw 'Rank source must be square'}
            $sourceBounds=[QuestRankBounds]::Find($inputImage)
            $scale=[Math]::Min(($width-64)/$sourceBounds.Width,($height-64)/$sourceBounds.Height)
            $dw=[int][Math]::Round($sourceBounds.Width*$scale);$dh=[int][Math]::Round($sourceBounds.Height*$scale)
            $destination=New-Object Drawing.Rectangle([int](($width-$dw)/2),[int](($height-$dh)/2),$dw,$dh)
        } else {
            if([Math]::Abs($inputImage.Width/$inputImage.Height-16/9) -gt 0.02){throw 'Quest source must be 16:9'}
            $scale=[Math]::Max($width/$inputImage.Width,$height/$inputImage.Height)
            $dw=[int][Math]::Round($inputImage.Width*$scale);$dh=[int][Math]::Round($inputImage.Height*$scale)
            $destination=New-Object Drawing.Rectangle([int](($width-$dw)/2),[int](($height-$dh)/2),$dw,$dh)
        }
        if($asset.kind -eq 'rank'){$graphics.DrawImage($inputImage,$destination,$sourceBounds,[Drawing.GraphicsUnit]::Pixel)}
        else{$graphics.DrawImage($inputImage,$destination)}
        $output.Save($target,[Drawing.Imaging.ImageFormat]::Png)
    } finally {$graphics.Dispose();$output.Dispose();$inputImage.Dispose()}
    $metaPath=$target+'.meta'
    if(!(Test-Path -LiteralPath $metaPath)) {
        $guid=[guid]::NewGuid().ToString('N')
        $meta=@"
fileFormatVersion: 2
guid: $guid
TextureImporter:
  externalObjects: {}
  serializedVersion: 13
  textureType: 8
  spriteMode: 1
  spriteMeshType: 0
  alphaIsTransparency: 1
  nPOTScale: 0
  maxTextureSize: 4096
  textureCompression: 0
  mipmaps:
    enableMipMap: 0
  textureSettings:
    filterMode: 1
    wrapU: 1
    wrapV: 1
    wrapW: 1
  spriteBorder: {x: 0, y: 0, z: 0, w: 0}
"@
        [IO.File]::WriteAllText($metaPath,$meta,(New-Object Text.UTF8Encoding($false)))
    }
    $asset | Add-Member -NotePropertyName source_sha256 -NotePropertyValue ((Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash.ToLowerInvariant()) -Force
    $asset | Add-Member -NotePropertyName sha256 -NotePropertyValue ((Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash.ToLowerInvariant()) -Force
    $asset | Add-Member -NotePropertyName export_operation -NotePropertyValue 'Bicubic resolution normalization only; quest tiny center crop to exact 16:9; rank alpha bounds centered within448x448 on512x512, alpha preserved' -Force
    Write-Output ('Exported '+$asset.name+' '+$width+'x'+$height)
}
[IO.File]::WriteAllText($manifest,($data | ConvertTo-Json -Depth 20),(New-Object Text.UTF8Encoding($false)))
