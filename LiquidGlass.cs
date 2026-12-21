using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
namespace WinBox;

sealed class LiquidGlass:IDisposable {
 Bitmap? layer;
 (Rectangle,int,int,int,Palette) key;
 int[] pixels=[],source=[];
 public void Dispose(){layer?.Dispose();}
 public void Paint(Graphics g,Rectangle bounds,int radius,Point mouse){
  var next=(bounds,radius,Glass.Version,Program.Transparency,Program.Current);
  if(layer==null||key!=next){
   if(layer?.Size!=bounds.Size){
    layer?.Dispose();layer=new Bitmap(bounds.Width,bounds.Height,PixelFormat.Format32bppArgb);
    pixels=new int[bounds.Width*bounds.Height];source=new int[pixels.Length];
   }
   using(var canvas=Graphics.FromImage(layer))Glass.Paint(canvas,bounds,Program.Dark);
   Refract(layer,radius);key=next;
  }
  g.DrawImageUnscaled(layer,0,0);
  if(mouse.X<0||mouse.Y<0)return;
  using var spot=new GraphicsPath();
  spot.AddEllipse(mouse.X-155,mouse.Y-155,310,310);
  using var light=new PathGradientBrush(spot){CenterColor=Color.FromArgb(32,Color.White),SurroundColors=[Color.Transparent]};
  g.FillPath(light,spot);
 }
 void Refract(Bitmap image,int radius){
  int w=image.Width,h=image.Height;
  var data=image.LockBits(new(0,0,w,h),ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
  try{
   Marshal.Copy(data.Scan0,source,0,source.Length);
   float r=Math.Min(radius,h/2f);
   Parallel.For(0,h,y=>{
    float dy=y+.5f-h/2f,ay=Math.Abs(dy)-h/2f+r;
    float sheen=Program.Dark?0.035f:0.085f;
    for(int x=0;x<w;x++){
     float dx=x+.5f-w/2f,ax=Math.Abs(dx)-w/2f+r;
     float nx=Math.Max(0,ax),ny=Math.Max(0,ay);
     float len=MathF.Sqrt(nx*nx+ny*ny);
     float depth=Math.Max(0,r-len-Math.Min(0,Math.Max(ax,ay)));
     float shine=sheen*(1-y/(float)h),shade=.025f;
     int sample=y*w+x;
     if(depth<23){
      if(len>0){nx/=len;ny/=len;}
      else if(ax>ay)nx=1;else ny=1;
      nx*=Math.Sign(dx);ny*=Math.Sign(dy);
      float t=1-depth/23f;
      float bend=18*t*t;
      int sx=Math.Clamp((int)MathF.Round(x-bend*nx),0,w-1);
      int sy=Math.Clamp((int)MathF.Round(y-bend*ny),0,h-1);
      sample=sy*w+sx;
      float spec=Math.Abs(nx*.64f+ny*.77f);
      shine+=t*t*(.085f+.15f*spec)+Math.Max(0,1-depth/2.1f)*(.42f+.35f*spec);
      shade+=.16f*t*t*(1+ny*.5f);
     }
     int c=source[sample];
     float k=(1-shade)*(1-shine),v=255*shine;
     int Channel(int n)=>(int)Math.Clamp((n&255)*k+v,0,255);
     pixels[y*w+x]=(-1<<24)|(Channel(c>>16)<<16)|(Channel(c>>8)<<8)|Channel(c);
    }
   });
   Marshal.Copy(pixels,0,data.Scan0,pixels.Length);
  }finally{image.UnlockBits(data);}
 }
}
