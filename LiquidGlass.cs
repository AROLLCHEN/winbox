using System.Drawing.Imaging;
using System.Runtime.InteropServices;
namespace WinBox;

sealed class LiquidGlass:IDisposable {
 Bitmap? layer;
 (Rectangle,int,int,int,Palette) key;
 int[] pixels=[],source=[];
 public void Dispose(){layer?.Dispose();}
 public void Paint(Graphics g,Rectangle bounds,int radius){
  var next=(bounds,radius,Glass.Version,Program.Transparency,Program.Current);
  if(layer==null||key!=next){
   if(layer?.Size!=bounds.Size){
    layer?.Dispose();layer=new Bitmap(bounds.Width,bounds.Height,PixelFormat.Format32bppArgb);
    pixels=new int[bounds.Width*bounds.Height];source=new int[pixels.Length];
   }
   using(var canvas=Graphics.FromImage(layer))Glass.Paint(canvas,bounds,Program.Dark);
   Refract(layer,radius);key=next;
  }
  var state=g.Save();
  g.CompositingMode=System.Drawing.Drawing2D.CompositingMode.SourceCopy;
  g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
  g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;
  g.DrawImageUnscaled(layer,0,0);
  g.Restore(state);
 }
 // Refract only the bevel. The interior remains the cached, continuous wallpaper.
 void Refract(Bitmap image,int radius){
  int w=image.Width,h=image.Height;
  var data=image.LockBits(new(0,0,w,h),ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
  try{
   Marshal.Copy(data.Scan0,source,0,source.Length);
   Array.Copy(source,pixels,source.Length);
   float r=Math.Min(radius,h/2f);
   int band=Math.Max(19,(int)r+2);
   Parallel.For(0,h,y=>{
    float dy=y+.5f-h/2f,ay=Math.Abs(dy)-h/2f+r;
    for(int x=0;x<w;x++){
     if(y>=band&&y<h-band&&x==band&&w>band*2)x=w-band;
     float dx=x+.5f-w/2f,ax=Math.Abs(dx)-w/2f+r;
     float nx=Math.Max(0,ax),ny=Math.Max(0,ay);
     float len=MathF.Sqrt(nx*nx+ny*ny);
     float depth=Math.Max(0,r-len-Math.Min(0,Math.Max(ax,ay)));
     if(depth>=18)continue;
     if(len>0){nx/=len;ny/=len;}
     else if(ax>ay)nx=1;else ny=1;
     nx*=Math.Sign(dx);ny*=Math.Sign(dy);
     float t=1-depth/18f;
     float bend=12*t*t*(.6f+.4f*t);
     float u=Math.Clamp(x-bend*nx,0,w-1.001f);
     float v=Math.Clamp(y-bend*ny,0,h-1.001f);
     int ix=(int)u,iy=(int)v,index=iy*w+ix;
     float fx=u-ix,fy=v-iy;
     float light=nx*-.52f+ny*-.85f;
     float rim=Math.Max(0,1-depth/2.6f);
     float shine=rim*(.24f+.62f*Math.Abs(light))+.16f*t*t*Math.Max(light,0);
     float shade=(.08f+.12f*Math.Max(0,-light))*t*t*(1-rim);
     float gain=(1-shade)*(1-shine);
     int Channel(int shift){
      float a=(source[index]>>shift&255)*(1-fx)+(source[index+1]>>shift&255)*fx;
      float b=(source[index+w]>>shift&255)*(1-fx)+(source[index+w+1]>>shift&255)*fx;
      return (int)Math.Clamp((a*(1-fy)+b*fy)*gain+255*shine+.5f,0,255);
     }
     pixels[y*w+x]=(-1<<24)|(Channel(16)<<16)|(Channel(8)<<8)|Channel(0);
    }
   });
   Marshal.Copy(pixels,0,data.Scan0,pixels.Length);
  }finally{image.UnlockBits(data);}
 }
}
