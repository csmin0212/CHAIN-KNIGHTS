param([string]$Manifest='Docs/Art/v2_lobby_delivery.json')
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
public static class LobbyPixelExport {
 public static void Export(string source,string target) {
  using(var raw=new Bitmap(source)) using(var output=new Bitmap(128,192,PixelFormat.Format32bppArgb)) {
   var boxes=new Rectangle[16]; double scale=100;
   for(int row=0;row<4;row++) for(int col=0;col<4;col++) {
    int x0=col*raw.Width/4,y0=row*raw.Height/4,x1=(col+1)*raw.Width/4,y1=(row+1)*raw.Height/4;
    int l=x1,t=y1,r=x0,b=y0;
    for(int y=y0;y<y1;y++) for(int x=x0;x<x1;x++) if(raw.GetPixel(x,y).A>=160) {l=Math.Min(l,x);t=Math.Min(t,y);r=Math.Max(r,x);b=Math.Max(b,y);}
    if(r<l || b<t) throw new Exception("Empty frame "+row+","+col);
    boxes[row*4+col]=new Rectangle(l,t,r-l+1,b-t+1);
    scale=Math.Min(scale,Math.Min(28.0/(r-l+1),42.0/(b-t+1)));
   }
   for(int row=0;row<4;row++) for(int col=0;col<4;col++) {
    var box=boxes[row*4+col]; int w=Math.Max(1,(int)Math.Round(box.Width*scale)),h=Math.Max(1,(int)Math.Round(box.Height*scale));
    int dx=col*32+(32-w)/2,dy=row*48+46-h;
    for(int y=0;y<h;y++) for(int x=0;x<w;x++) {
     int sx=box.X+Math.Min(box.Width-1,(int)((x+.5)*box.Width/w)),sy=box.Y+Math.Min(box.Height-1,(int)((y+.5)*box.Height/h));
     Color c=raw.GetPixel(sx,sy); if(c.A>=160) output.SetPixel(dx+x,dy+y,Color.FromArgb(255,c.R,c.G,c.B));
    }
   }
   // Sampling can miss the last sparse boot pixel; align actual opaque bounds.
   for(int row=0;row<4;row++) for(int col=0;col<4;col++) {
    int bottom=-1;var pixels=new Color[32,48];
    for(int y=0;y<48;y++)for(int x=0;x<32;x++){var c=output.GetPixel(col*32+x,row*48+y);pixels[x,y]=c;if(c.A>0)bottom=Math.Max(bottom,y);output.SetPixel(col*32+x,row*48+y,Color.Transparent);}
    int shift=45-bottom;
    for(int y=0;y<48;y++)for(int x=0;x<32;x++)if(pixels[x,y].A>0 && y+shift>=0 && y+shift<48)output.SetPixel(col*32+x,row*48+y+shift,pixels[x,y]);
   }
   // Weighted palette clustering on native pixels: 23 opaque colors + transparency.
   var hist=new Dictionary<int,int>();
   for(int y=0;y<192;y++) for(int x=0;x<128;x++){var c=output.GetPixel(x,y);if(c.A==0)continue;int k=c.ToArgb();if(!hist.ContainsKey(k))hist[k]=0;hist[k]++;}
   var colors=new List<int>(hist.Keys); colors.Sort((a,b)=>hist[b].CompareTo(hist[a]));
   var centers=new double[23,3]; centers[0,0]=34;centers[0,1]=28;centers[0,2]=30;
   for(int i=1;i<23;i++) {int chosen=colors[0];double best=-1;foreach(int k in colors){Color c=Color.FromArgb(k);double near=1e12;for(int j=0;j<i;j++){double d=Dist(c,centers,j);near=Math.Min(near,d);}double score=near*Math.Sqrt(hist[k]);if(score>best){best=score;chosen=k;}}var q=Color.FromArgb(chosen);centers[i,0]=q.R;centers[i,1]=q.G;centers[i,2]=q.B;}
   for(int iteration=0;iteration<14;iteration++) {
    var sums=new double[23,4];foreach(int k in colors){var c=Color.FromArgb(k);int n=Nearest(c,centers);int count=hist[k];sums[n,0]+=c.R*count;sums[n,1]+=c.G*count;sums[n,2]+=c.B*count;sums[n,3]+=count;}
    for(int j=1;j<23;j++)if(sums[j,3]>0)for(int n=0;n<3;n++)centers[j,n]=sums[j,n]/sums[j,3];
   }
   for(int y=0;y<192;y++) for(int x=0;x<128;x++){Color c=output.GetPixel(x,y);if(c.A==0)continue;int n=Nearest(c,centers);output.SetPixel(x,y,Color.FromArgb(255,(int)Math.Round(centers[n,0]),(int)Math.Round(centers[n,1]),(int)Math.Round(centers[n,2])));}
   output.Save(target,ImageFormat.Png);
  }
 }
 static double Dist(Color c,double[,] p,int j){double r=c.R-p[j,0],g=c.G-p[j,1],b=c.B-p[j,2];return r*r+g*g+b*b;}
 static int Nearest(Color c,double[,] p){int n=0;double best=1e12;for(int i=0;i<23;i++){double d=Dist(c,p,i);if(d<best){best=d;n=i;}}return n;}
}
'@
$delivery=Get-Content -Raw -Encoding utf8 $Manifest | ConvertFrom-Json
$root=(Get-Location).Path
foreach($asset in $delivery.assets) {
 if(!$asset.source){continue}
 $suffix=if($asset.motion -eq 'run'){'_run'}else{''}
 $name='lobby_sprite_'+$asset.key+$suffix+'.png'
 $target=Join-Path $root ('Assets/Resources/Art/Lobby/'+$name)
 $backup=Join-Path $root ('Docs/Art/Archive/before_v2_lobby/'+$name)
 if((Test-Path $target) -and !(Test-Path $backup)){New-Item -ItemType Directory -Force (Split-Path $backup)|Out-Null;Copy-Item -LiteralPath $target -Destination $backup}
 [LobbyPixelExport]::Export($asset.source,$target)
 if(!(Test-Path ($target+'.meta'))){$guid=[guid]::NewGuid().ToString('N');[IO.File]::WriteAllText($target+'.meta',"fileFormatVersion: 2`nguid: $guid`nTextureImporter:`n  textureType: 8`n  spriteMode: 1`n  mipmaps:`n    enableMipMap: 0`n  textureSettings:`n    filterMode: 0`n  alphaIsTransparency: 1`n  npotScale: 0`n")}
 $asset|Add-Member -Force -NotePropertyName name -NotePropertyValue ('Lobby/'+$name)
 $asset|Add-Member -Force -NotePropertyName sha256 -NotePropertyValue ((Get-FileHash $target).Hash.ToLowerInvariant())
 Write-Output $name
}
[IO.File]::WriteAllText((Join-Path $root $Manifest),($delivery|ConvertTo-Json -Depth 12),(New-Object Text.UTF8Encoding($false)))
