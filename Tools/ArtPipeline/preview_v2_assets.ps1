param([string]$Root=(Get-Location).Path)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$assets=(Get-Content (Join-Path $Root 'Docs/Art/v2_prompts.json') -Raw -Encoding UTF8 | ConvertFrom-Json).assets
$out=Join-Path $Root 'Docs/Art/V2Previews'
New-Item -ItemType Directory -Force -Path $out | Out-Null
function Sheet($items,$name,$columns,$cellWidth,$cellHeight) {
    if (!$items.Count) { return }
    $rows=[int][Math]::Ceiling($items.Count/$columns)
    $canvas=New-Object Drawing.Bitmap(($columns*$cellWidth),($rows*$cellHeight))
    $g=[Drawing.Graphics]::FromImage($canvas)
    $g.Clear([Drawing.Color]::FromArgb(21,22,27))
    $g.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $font=New-Object Drawing.Font('Arial',10)
    $i=0
    foreach ($asset in $items) {
        $path=Join-Path $Root ('Assets/Resources/Art/'+$asset.name)
        if (Test-Path -LiteralPath $path) {
            $image=[Drawing.Image]::FromFile($path)
            $scale=[Math]::Min(($cellWidth-16)/$image.Width,($cellHeight-36)/$image.Height)
            $w=[int]($image.Width*$scale);$h=[int]($image.Height*$scale)
            $x=($i%$columns)*$cellWidth;$y=[int][Math]::Floor($i/$columns)*$cellHeight
            $g.DrawImage($image,[Drawing.Rectangle]::new([int]($x+($cellWidth-$w)/2),[int]$y,$w,$h))
            $label=[IO.Path]::GetFileNameWithoutExtension($asset.name)
            $g.DrawString($label,$font,[Drawing.Brushes]::White,[single]($x+8),[single]($y+$cellHeight-26))
            $image.Dispose()
        }
        $i++
    }
    $canvas.Save((Join-Path $out ($name+'.png')),[Drawing.Imaging.ImageFormat]::Png)
    $font.Dispose();$g.Dispose();$canvas.Dispose()
    Write-Output ($name+'.png')
}
$cards=@($assets | Where-Object {$_.card} | Sort-Object card)
for($page=0;$page -lt 3;$page++) { Sheet @($cards | Select-Object -Skip ($page*28) -First 28) ('cards_'+($page+1)) 7 208 196 }
Sheet @($assets | Where-Object {$_.name -like 'Enemies/*'}) 'enemies' 3 360 300
Sheet @($assets | Where-Object {$_.name -like 'Backgrounds/*'}) 'backgrounds' 2 720 440
Sheet @($assets | Where-Object {$_.name -like 'UI/*' -or $_.name -like 'Icons/icon_kind_*' -or $_.name -like 'Cards/card_frame_*'}) 'ui' 4 300 360
