$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
public static class LobbyLineIcons {
 static void Line(Graphics g,Pen p,params float[] points){for(int i=2;i<points.Length;i+=2)g.DrawLine(p,points[i-2],points[i-1],points[i],points[i+1]);}
 public static void Draw(string key,string target,int size){
  using(var image=new Bitmap(size*4,size*4,PixelFormat.Format32bppArgb))using(var g=Graphics.FromImage(image))using(var pen=new Pen(Color.FromArgb(224,182,74),2.8f)){
   g.Clear(Color.Transparent);g.SmoothingMode=SmoothingMode.AntiAlias;g.ScaleTransform(size*4/64f,size*4/64f);
   pen.StartCap=pen.EndCap=LineCap.Round;pen.LineJoin=LineJoin.Round;
   switch(key){
    case "cat_region": Line(g,pen,16,54,16,10,48,10,40,22,48,34,16,34);break;
    case "cat_boss": Line(g,pen,16,51,44,23,49,10,36,15,8,43);Line(g,pen,10,35,24,49);Line(g,pen,13,48,8,53);Line(g,pen,40,43,52,55);Line(g,pen,42,50,50,42);break;
    case "cat_dungeon": Line(g,pen,32,7,48,19,53,38,32,57,11,38,16,19,32,7,32,57);Line(g,pen,16,19,32,25,48,19);Line(g,pen,11,38,32,25,53,38);break;
    case "cat_raid": for(int a=0;a<6;a++){double t=a*Math.PI/3;float x=(float)Math.Cos(t),y=(float)Math.Sin(t);Line(g,pen,32,32,32+x*24,32+y*24);float sx=32+x*15,sy=32+y*15;double ta=t+2.35,tb=t-2.35;Line(g,pen,sx+(float)Math.Cos(ta)*9,sy+(float)Math.Sin(ta)*9,sx,sy,sx+(float)Math.Cos(tb)*9,sy+(float)Math.Sin(tb)*9);}break;
    case "poi_guild": Line(g,pen,10,55,10,25,32,8,54,25,54,55,10,55);Line(g,pen,24,55,24,28,40,28,40,55);g.DrawEllipse(pen,34,40,2,2);Line(g,pen,27,17,37,17);break;
    case "poi_board": g.DrawRectangle(pen,9,13,46,34);Line(g,pen,18,47,18,57);Line(g,pen,46,47,46,57);g.DrawRectangle(pen,17,20,12,18);Line(g,pen,36,22,47,22);Line(g,pen,36,29,47,29);Line(g,pen,36,36,43,36);break;
    case "poi_supply": Line(g,pen,10,27,32,16,54,27,54,51,10,51,10,27,54,27);Line(g,pen,10,27,15,13,49,13,54,27);g.DrawRectangle(pen,27,24,10,14);Line(g,pen,15,44,23,44);Line(g,pen,41,44,49,44);break;
    case "poi_inn": Line(g,pen,9,16,9,54);Line(g,pen,55,31,55,54);Line(g,pen,9,45,55,45);Line(g,pen,9,31,55,31);g.DrawRectangle(pen,14,22,13,9);Line(g,pen,30,24,50,24,55,31);break;
   }
   using(var output=new Bitmap(size,size,PixelFormat.Format32bppArgb))using(var og=Graphics.FromImage(output)){og.CompositingMode=CompositingMode.SourceCopy;og.InterpolationMode=InterpolationMode.HighQualityBicubic;og.DrawImage(image,0,0,size,size);output.Save(target,ImageFormat.Png);}
  }
 }
}
'@
$keys=@('cat_region','cat_boss','cat_dungeon','cat_raid','poi_guild','poi_board','poi_supply','poi_inn')
$records=@()
foreach($key in $keys){
 $size=if($key.StartsWith('cat_')){64}else{48}
 $name='icon_'+$key+'.png';$target=Join-Path (Get-Location) ('Assets/Resources/Art/Icons/'+$name)
 [LobbyLineIcons]::Draw($key,$target,$size)
 if(!(Test-Path ($target+'.meta'))){$guid=[guid]::NewGuid().ToString('N');[IO.File]::WriteAllText($target+'.meta',"fileFormatVersion: 2`nguid: $guid`nTextureImporter:`n  textureType: 8`n  spriteMode: 1`n  mipmaps:`n    enableMipMap: 0`n  alphaIsTransparency: 1`n  npotScale: 0`n")}
 $records+=@{name=('Icons/'+$name);size=$size;sha256=(Get-FileHash $target).Hash.ToLowerInvariant()}
 Write-Output $name
}
@{method='Original deterministic gold line vector primitives, rasterized at 4x';assets=$records}|ConvertTo-Json -Depth 6|Set-Content -Encoding utf8 Docs/Art/v2_lobby_icons_delivery.json
