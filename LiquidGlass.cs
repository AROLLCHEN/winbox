using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
namespace WinBox;

sealed class LiquidGlass:IDisposable {
 Bitmap? layer;
 bool layerValid;
 (Rectangle Bounds,int Radius,int Version,int Transparency,Palette Style,bool Liquid,bool Gpu) key;
 internal bool UsedGpu{get;private set;}
 int[] tint=[];
 public void Dispose(){layer?.Dispose();}
 public void Paint(Graphics g,Rectangle bounds,int radius){
  if(layer?.Size!=bounds.Size){
   layer?.Dispose();layer=new Bitmap(bounds.Width,bounds.Height,PixelFormat.Format32bppPArgb);
   layerValid=false;
  }
  RenderBackground(layer,bounds,radius);
  var state=g.Save();
  g.CompositingMode=CompositingMode.SourceCopy;
  g.DrawImageUnscaled(layer,0,0);
  g.Restore(state);
 }
 public void RenderBackground(Bitmap image,Rectangle bounds,int radius){
  var next=(bounds,radius,Glass.Version,Program.Transparency,Program.Current,Program.Liquid,Program.UseGpu);
  if(image==layer&&layerValid&&key==next)return;
  layerValid=false;
  bool resize=key.Bounds.Size!=bounds.Size;
  int alpha=(int)Math.Round(255*(100-Program.Transparency)/100d);
  if(resize||key.Transparency!=Program.Transparency||key.Style!=Program.Current)BuildTint(image,alpha);
  UsedGpu=Program.UseGpu&&GlassGpu.TryRender(image,bounds,radius,alpha,tint);
  if(UsedGpu){bevel=[];edge=[];}
  else PaintCpu(image,bounds,radius,alpha,resize);
  key=next;
  layerValid=image==layer;
 }
 unsafe void PaintCpu(Bitmap image,Rectangle bounds,int radius,int alpha,bool resize){
  bool direct=Glass.FindWallpaper(bounds,out var wall,out var origin);
  if(!direct){
   using var canvas=Graphics.FromImage(image);
   Glass.PaintWallpaper(canvas,bounds);
  }
  var data=image.LockBits(new(Point.Empty,bounds.Size),ImageLockMode.ReadWrite,PixelFormat.Format32bppPArgb);
  try{
   // The layer and the drag DIB are both tightly packed top-down 32-bit images.
   if(data.Stride!=bounds.Width*4)throw new InvalidOperationException("Unexpected glass stride");
   var pixels=new Span<int>((void*)data.Scan0,bounds.Width*bounds.Height);
   if(direct){
    // Read the visible rows directly. The cached wallpaper has a wider stride.
    var source=wall.LockBits(new(origin,bounds.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
    try{
     for(int y=0;y<bounds.Height;y++){
      int offset=y*bounds.Width;
      var row=new ReadOnlySpan<int>((byte*)source.Scan0+y*source.Stride,bounds.Width);
      var output=pixels.Slice(offset,bounds.Width);
      if(alpha==0)row.CopyTo(output);
      else Blend(output,row,tint.AsSpan(offset,bounds.Width),255-alpha);
     }
    }finally{wall.UnlockBits(source);}
   }else if(alpha>0)Blend(pixels,pixels,tint,255-alpha);
   if(Program.Liquid){
    if(resize||bevel.Length==0||key.Radius!=radius)BuildBevel(bounds.Width,bounds.Height,radius);
    Refract(pixels,bounds.Width);
   }else{bevel=[];edge=[];}
  }finally{image.UnlockBits(data);}
 }
 // Tint is anchored to the window. Moving it only changes the wallpaper beneath.
 void BuildTint(Bitmap image,int alpha){
  if(alpha==0){tint=[];return;}
  int count=image.Width*image.Height;
  if(tint.Length!=count)tint=new int[count];
  var rect=new Rectangle(Point.Empty,image.Size);
  using(var canvas=Graphics.FromImage(image)){
   canvas.CompositingMode=CompositingMode.SourceCopy;
   using var brush=new LinearGradientBrush(rect,Color.FromArgb(alpha,Program.Current.Start),
    Color.FromArgb(alpha,Program.Current.End),75f);
   canvas.FillRectangle(brush,rect);
  }
  var data=image.LockBits(rect,ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
  try{Marshal.Copy(data.Scan0,tint,0,tint.Length);}
  finally{image.UnlockBits(data);}
 }
 // Premultiplied channels: tint + round(wallpaper * weight / 255).
 // This runs once per row. Avoid the slow tier-0 loop on the first drag.
 [MethodImpl(MethodImplOptions.AggressiveOptimization)]
 static void Blend(Span<int> image,ReadOnlySpan<int> wallpaper,ReadOnlySpan<int> overlay,int weight){
  var dst=MemoryMarshal.AsBytes(image);
  var bg=MemoryMarshal.AsBytes(wallpaper);
  var src=MemoryMarshal.AsBytes(overlay);
  var factor=new Vector<ushort>((ushort)weight);
  var half=new Vector<ushort>(128);
  Vector<ushort> Scale(Vector<ushort> v){
   var product=v*factor+half;
   return (product+(product>>8))>>8;
  }
  int i=0;
  for(;i<=dst.Length-Vector<byte>.Count;i+=Vector<byte>.Count){
   Vector.Widen(new Vector<byte>(bg[i..]),out var lo,out var hi);
   (Vector.Narrow(Scale(lo),Scale(hi))+new Vector<byte>(src[i..])).CopyTo(dst[i..]);
  }
  for(;i<dst.Length;i++)dst[i]=(byte)(src[i]+(bg[i]*weight+127)/255);
 }
 readonly record struct Sample(int Dest,int Index,float Fx,float Fy,float Gain,float Shine);
 Sample[] bevel=[];
 int[] edge=[];
 void BuildBevel(int w,int h,int radius){
   var samples=new List<Sample>((w+h)*36);
   float r=Math.Min(radius,h/2f);
   int band=Math.Max(19,(int)r+2);
   for(int y=0;y<h;y++){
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
     samples.Add(new(y*w+x,index,fx,fy,gain,255*shine+.5f));
    }
   }
   bevel=samples.ToArray();edge=new int[bevel.Length];
 }
 [MethodImpl(MethodImplOptions.AggressiveOptimization)]
 void Refract(Span<int> pixels,int w){
  // Interpolate the four channels together. Most straight edges need only
  // two source pixels. Only the corners require the full bilinear sample.
  static Vector128<float> ColorAt(int pixel){
   var bytes=Vector128.CreateScalar(pixel).AsByte();
   return Vector128.ConvertToSingle(Vector128.WidenLower(Vector128.WidenLower(bytes)).AsInt32());
  }
  // Compute all outputs before writing any source pixels, including at corners.
  for(int i=0;i<bevel.Length;i++){
   var s=bevel[i];int index=s.Index;
   var color=ColorAt(pixels[index]);
   if(s.Fx!=0)color+=(ColorAt(pixels[index+1])-color)*s.Fx;
   if(s.Fy!=0){
    var row=ColorAt(pixels[index+w]);
    if(s.Fx!=0)row+=(ColorAt(pixels[index+w+1])-row)*s.Fx;
    color+=(row-color)*s.Fy;
   }
   var channels=Vector128.ConvertToInt32(Vector128.Min(color*s.Gain+Vector128.Create(s.Shine),Vector128.Create(255f)));
   var shorts=Vector128.Narrow(channels,default);
   edge[i]=(-1<<24)|Vector128.Narrow(shorts,default).AsInt32().ToScalar();
  }
  for(int i=0;i<bevel.Length;i++)pixels[bevel[i].Dest]=edge[i];
 }
}
