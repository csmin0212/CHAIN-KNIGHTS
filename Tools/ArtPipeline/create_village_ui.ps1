$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$records=@()
foreach($key in @('quest','talk','chat','dialog')) {
 $isDialog=$key -eq 'dialog'
 $w=if($isDialog){256}else{24}; $h=if($isDialog){128}else{24}
 $bitmap=[Drawing.Bitmap]::new($w*4,$h*4)
 $g=[Drawing.Graphics]::FromImage($bitmap)
 $g.Clear([Drawing.Color]::Transparent)
 $g.SmoothingMode=[Drawing.Drawing2D.SmoothingMode]::AntiAlias
 $g.ScaleTransform(4,4)
 $gold=[Drawing.Color]::FromArgb(224,182,74)
 $pen=[Drawing.Pen]::new($gold,1)
 $brush=[Drawing.SolidBrush]::new($gold)
 $dark=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(242,32,33,39))
 if($isDialog) {
  $g.FillRectangle($dark,2,2,252,124)
  $g.DrawRectangle($pen,2,2,251,123)
  $pen.Color=[Drawing.Color]::FromArgb(72,224,182,74)
  $g.DrawRectangle($pen,6,6,243,115)
 } else {
  $g.FillEllipse($dark,1,1,22,22); $g.DrawEllipse($pen,1,1,22,22)
  if($key -eq 'quest') {$g.FillRectangle($brush,10.5,5,3,9);$g.FillEllipse($brush,10.5,16,3,3)}
  if($key -eq 'talk') {
   $pen.Width=2.4; $g.DrawArc($pen,7,5,9,8,185,275)
   $g.DrawLine($pen,12,12,12,14);$g.FillEllipse($brush,10.7,17,2.6,2.6)
  }
  if($key -eq 'chat') {foreach($x in @(5,10.5,16)){$g.FillEllipse($brush,[single]$x,10.5,3,3)}}
 }
 $out=[Drawing.Bitmap]::new($w,$h);$og=[Drawing.Graphics]::FromImage($out)
 $og.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
 $og.DrawImage($bitmap,0,0,$w,$h)
 $name=if($isDialog){'UI/ui_dialog_box.png'}else{'Icons/mark_'+$key+'.png'}
 $target=Join-Path (Get-Location) ('Assets/Resources/Art/'+$name)
 $out.Save($target,[Drawing.Imaging.ImageFormat]::Png)
 $og.Dispose();$out.Dispose();$g.Dispose();$bitmap.Dispose();$pen.Dispose();$brush.Dispose();$dark.Dispose()
 $border=if($isDialog){16}else{0}
 if(!(Test-Path ($target+'.meta'))) {
  $guid=[guid]::NewGuid().ToString('N')
  [IO.File]::WriteAllText($target+'.meta',"fileFormatVersion: 2`nguid: $guid`nTextureImporter:`n  textureType: 8`n  spriteMode: 1`n  mipmaps:`n    enableMipMap: 0`n  alphaIsTransparency: 1`n  npotScale: 0`n  spriteBorder: {x: $border, y: $border, z: $border, w: $border}`n")
 }
 $records+=@{name=$name;size=@($w,$h);border=$border;sha256=(Get-FileHash $target).Hash.ToLowerInvariant()}
}
@{method='Original vector primitives rasterized at 4x, matching existing lobby UI';assets=$records}|ConvertTo-Json -Depth 6|Set-Content -Encoding utf8 Docs/Art/village_ui_delivery.json
