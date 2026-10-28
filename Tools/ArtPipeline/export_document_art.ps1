param([string]$Root=(Get-Location).Path)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$manifest=Get-Content -LiteralPath (Join-Path $Root 'Docs/Art/document_assets_manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$sources=(Get-Content -LiteralPath (Join-Path $Root 'Docs/Art/document_asset_sources.json') -Raw -Encoding UTF8 | ConvertFrom-Json).sources
foreach($source in $sources) {
    $asset=$manifest.assets | Where-Object name -EQ $source.name | Select-Object -First 1
    if(!$asset -or !(Test-Path -LiteralPath $source.path)){throw "Missing source: $($source.name)"}
    $directory=Join-Path $Root ("Assets/Resources/Art/"+$asset.folder)
    New-Item -ItemType Directory -Path $directory -Force | Out-Null
    $target=Join-Path $directory ($asset.name+'.png')
    $exists=Test-Path -LiteralPath $target
    $refresh=$exists -and $asset.replace -and ((Get-Item -LiteralPath $source.path).LastWriteTimeUtc -gt (Get-Item -LiteralPath $target).LastWriteTimeUtc)
    if(!$exists -or $refresh) {
        if($refresh) {
            $backup=Join-Path $Root 'Docs/Art/Archive/before_document_pass'
            New-Item -ItemType Directory -Path $backup -Force | Out-Null
            $backupPath=Join-Path $backup ($asset.name+'.png')
            if(!(Test-Path -LiteralPath $backupPath)){Copy-Item -LiteralPath $target -Destination $backupPath}
        }
        $inputImage=[System.Drawing.Bitmap]::FromFile($source.path)
        $sourceRect=New-Object System.Drawing.Rectangle(0,0,$inputImage.Width,$inputImage.Height)
        if($asset.trim) {
            $rows=New-Object int[] $inputImage.Height
            $columns=New-Object int[] $inputImage.Width
            for($y=0;$y -lt $inputImage.Height;$y++) {
                for($x=0;$x -lt $inputImage.Width;$x++) {
                    if($inputImage.GetPixel($x,$y).A -gt 128){$rows[$y]++;$columns[$x]++}
                }
            }
            $rowMax=($rows | Measure-Object -Maximum).Maximum
            $columnMax=($columns | Measure-Object -Maximum).Maximum
            $ys=@(for($y=0;$y -lt $rows.Length;$y++){if($rows[$y] -ge [Math]::Max(2,$rowMax*.15)){$y}})
            $xs=@(for($x=0;$x -lt $columns.Length;$x++){if($columns[$x] -ge [Math]::Max(2,$columnMax*.12)){$x}})
            if($ys.Count -eq 0 -or $xs.Count -eq 0){throw "Empty trim mask: $($asset.name)"}
            $sourceRect=New-Object System.Drawing.Rectangle($xs[0],$ys[0],($xs[-1]-$xs[0]+1),($ys[-1]-$ys[0]+1))
        }
        $output=New-Object System.Drawing.Bitmap([int]$asset.width,[int]$asset.height,[System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $g=[System.Drawing.Graphics]::FromImage($output)
        $g.CompositingMode=[System.Drawing.Drawing2D.CompositingMode]::SourceCopy
        $g.CompositingQuality=[System.Drawing.Drawing2D.CompositingQuality]::HighQuality
        $g.InterpolationMode=[System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $g.PixelOffsetMode=[System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $g.Clear([System.Drawing.Color]::Transparent)
        if(!$asset.transparent) {
            $g.CompositingMode=[System.Drawing.Drawing2D.CompositingMode]::SourceOver
            $g.Clear([System.Drawing.Color]::FromArgb(255,23,24,31))
        }
        $destination=New-Object System.Drawing.Rectangle(0,0,[int]$asset.width,[int]$asset.height)
        $g.DrawImage($inputImage,$destination,$sourceRect,[System.Drawing.GraphicsUnit]::Pixel)
        $output.Save($target,[System.Drawing.Imaging.ImageFormat]::Png)
        $g.Dispose();$output.Dispose();$inputImage.Dispose()
        Write-Output ("Exported "+$asset.name)
    }
    $metaPath=$target+'.meta'
    if(!(Test-Path -LiteralPath $metaPath)){
        $guid=[guid]::NewGuid().ToString('N')
        $border=[int]$asset.border
        $meta="fileFormatVersion: 2\nguid: $guid\nTextureImporter:\n  externalObjects: {}\n  serializedVersion: 13\n  textureType: 8\n  spriteMode: 1\n  alphaIsTransparency: 1\n  npotScale: 0\n  mipmaps:\n    enableMipMap: 0\n  spriteBorder: {x: $border, y: $border, z: $border, w: $border}\n"
        $meta=$meta.Replace('\n',[Environment]::NewLine)
        [IO.File]::WriteAllText($metaPath,$meta,(New-Object Text.UTF8Encoding($false)))
    }
}

