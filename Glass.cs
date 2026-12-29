using System.Drawing.Drawing2D;

namespace WinBox;

static class Glass {
 public static GraphicsPath Round(Rectangle r,int radius){
  int d=Math.Min(radius*2,Math.Min(r.Width,r.Height));
  var p=new GraphicsPath();
  if(d<=0){p.AddRectangle(r);return p;}
  p.AddArc(r.Left,r.Top,d,d,180,90);p.AddArc(r.Right-d,r.Top,d,d,270,90);
  p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.Left,r.Bottom-d,d,d,90,90);
  p.CloseFigure();return p;
 }
 public static void Pill(Graphics g,Rectangle r,int radius,Color c){
  using var p=Round(r,radius);using var brush=new SolidBrush(c);g.FillPath(brush,p);
 }
 public static void Text(Graphics g,string s,Font f,Rectangle r,Color c,bool left=false,bool right=false,bool contrast=false){
  if(r.Width<=0||r.Height<=0||s.Length==0)return;
  g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
  using var brush=new SolidBrush(c);
  using var format=new StringFormat(StringFormatFlags.NoWrap){
   Alignment=right?StringAlignment.Far:left?StringAlignment.Near:StringAlignment.Center,
   LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter
  };
  if(contrast&&Program.Transparency>=60){
   // A narrow halo keeps one ink color across a mixed wallpaper. File
   // labels include this in their cached bitmap, not in each drag frame.
   using var shade=new SolidBrush(c.G<128?Color.FromArgb(48,Color.White):Color.FromArgb(71,Color.Black));
   float d=Math.Max(1,f.Size/14);
   var bounds=(RectangleF)r;
   bounds.Offset(-d,0);g.DrawString(s,f,shade,bounds,format);
   bounds.Offset(2*d,0);g.DrawString(s,f,shade,bounds,format);
   bounds.Offset(-d,-d);g.DrawString(s,f,shade,bounds,format);
   bounds.Offset(0,2*d);g.DrawString(s,f,shade,bounds,format);
  }
  g.DrawString(s,f,brush,r,format);
 }
 public static int Version{get;private set;}
 static readonly Dictionary<Rectangle,(string Stamp,Bitmap Image)> walls=[];
 static readonly System.Windows.Forms.Timer pending=new(){Interval=55};
 static bool busy;
 static int revision;
 static Glass(){pending.Tick+=UpdateWallpaper;}
 public static void ScheduleRefresh(){
  revision++;
  pending.Stop();pending.Start();
 }
 static async void UpdateWallpaper(object? sender,EventArgs e){
  if(busy)return;
  pending.Stop();
  busy=true;
  try{
   int requested=revision;
   var prepared=await Prepare();
   if(requested==revision)Install(prepared);
   else if(prepared!=null)foreach(var entry in prepared.Values)entry.Image?.Dispose();
  }finally{busy=false;}
 }
 // Workers receive immutable stamps. Only the UI thread owns installed images.
 internal static Task<Dictionary<Rectangle,(string Stamp,Bitmap? Image)>?> Prepare(){
  var stamps=walls.ToDictionary(p=>p.Key,p=>p.Value.Stamp);
  int blur=Program.Blur;
  return Task.Run(()=>{
   var result=new Dictionary<Rectangle,(string Stamp,Bitmap? Image)>();
   try{
    foreach(var monitor in Wallpaper.Read()){
     var r=monitor.Bounds;
     var bounds=Rectangle.FromLTRB(r.left,r.top,r.right,r.bottom);
     if(bounds.Width<=0||bounds.Height<=0||result.ContainsKey(bounds)||!File.Exists(monitor.Path))continue;
     string id=monitor.Path+File.GetLastWriteTimeUtc(monitor.Path).Ticks+"-"+blur+"-"+monitor.Position;
     result[bounds]=(id,stamps.GetValueOrDefault(bounds)==id?null:Load(monitor.Path,bounds,monitor.Position,blur));
    }
    return result;
   }catch(Exception ex) when(ex is IOException or ArgumentException or UnauthorizedAccessException or System.Runtime.InteropServices.ExternalException or OutOfMemoryException){
    foreach(var entry in result.Values)entry.Image?.Dispose();
    return null;
   }
  });
 }
 public static void Refresh()=>Install(Prepare().GetAwaiter().GetResult());
 internal static void Install(Dictionary<Rectangle,(string Stamp,Bitmap? Image)>? prepared){
  if(prepared==null)return;
  int before=Version;
  foreach(var (bounds,entry) in prepared){
   if(entry.Image==null)continue;
   if(walls.Remove(bounds,out var old))old.Image.Dispose();
   walls[bounds]=(entry.Stamp,entry.Image);Version++;
  }
  foreach(var key in walls.Keys.Except(prepared.Keys).ToArray()){
   walls[key].Image.Dispose();walls.Remove(key);Version++;
  }
  if(before!=Version)foreach(Form f in Application.OpenForms)if(f is Fence)f.Invalidate();
 }
 static Bitmap Load(string path,Rectangle bounds,int position,int blur){
   using var stream=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
   using var src=Image.FromStream(stream);
   // Keep sigma in screen pixels. A smaller working surface bounds the
   // kernel cost at high blur while leaving sharp wallpapers at full size.
   int divisor=Math.Clamp((int)Math.Round(blur*.48/3),1,12);
   int w=Math.Max(1,bounds.Width/divisor),h=Math.Max(1,bounds.Height/divisor);
   var format=System.Drawing.Imaging.PixelFormat.Format32bppPArgb;
   var small=new Bitmap(w,h,format);
   try{
    using(var g=Graphics.FromImage(small)){
     float scale=position switch{
      0=>1f/divisor,3=>Math.Min((float)w/src.Width,(float)h/src.Height),
      _=>Math.Max((float)w/src.Width,(float)h/src.Height)};
     g.Clear(Color.Black);
     float x=src.Width*scale,y=src.Height*scale;
     g.InterpolationMode=InterpolationMode.HighQualityBicubic;
     if(position==2)g.DrawImage(src,0,0,w,h);
     else g.DrawImage(src,(w-x)/2,(h-y)/2,x,y);
    }
    if(blur>0)Gaussian(small,blur*.48/divisor);
    if(divisor==1)return small;
    var result=new Bitmap(bounds.Width,bounds.Height,format);
    try{
     using var g=Graphics.FromImage(result);
     using var attr=new System.Drawing.Imaging.ImageAttributes();
     attr.SetWrapMode(WrapMode.TileFlipXY);
     g.DrawImage(small,new(Point.Empty,bounds.Size),0,0,w,h,GraphicsUnit.Pixel,attr);
     return result;
    }catch{result.Dispose();throw;}
   }catch{if(divisor==1)small.Dispose();throw;}
   finally{if(divisor!=1)small.Dispose();}
 }
 static void Gaussian(Bitmap image,double sigma){
  int w=image.Width,h=image.Height,r=(int)Math.Ceiling(3*sigma);
  var k=Enumerable.Range(-r,2*r+1).Select(i=>Math.Exp(-i*i/(2*sigma*sigma))).ToArray();
  double sum=k.Sum();
  for(int i=0;i<k.Length;i++)k[i]/=sum;
  var data=image.LockBits(new(0,0,w,h),System.Drawing.Imaging.ImageLockMode.ReadWrite,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
  try{
   int[] pixels=new int[w*h],temp=new int[w*h];
   System.Runtime.InteropServices.Marshal.Copy(data.Scan0,pixels,0,pixels.Length);
   // Transpose each pass to keep both convolutions contiguous.
   void Pass(int[] src,int[] dst,int width,int height){
    Parallel.For(0,height,y=>{
     for(int x=0;x<width;x++){
      double red=0,green=0,blue=0;
      for(int i=-r;i<=r;i++){
       int c=src[y*width+Math.Clamp(x+i,0,width-1)];
       double weight=k[i+r];
       red+=((c>>16)&255)*weight;green+=((c>>8)&255)*weight;blue+=(c&255)*weight;
      }
      dst[x*height+y]=(-1<<24)|((int)(red+.5)<<16)|((int)(green+.5)<<8)|(int)(blue+.5);
     }
    });
   }
   Pass(pixels,temp,w,h);Pass(temp,pixels,h,w);
   System.Runtime.InteropServices.Marshal.Copy(pixels,0,data.Scan0,pixels.Length);
  }finally{image.UnlockBits(data);}
 }
 public static bool IsBright(Rectangle bounds,bool fallback){
  int opacity=Program.Transparency;
  if(opacity<60)return fallback;
  // Sample the entire box even when only a single hovered row is repainted.
  static double L(Color c)=>c.R*.213+c.G*.715+c.B*.072;
  double sum=0;
  int count=0;
  for(int y=1;y<10;y+=2)for(int x=1;x<10;x+=2){
   var point=new Point(bounds.Left+bounds.Width*x/10,bounds.Top+bounds.Height*y/10);
   foreach(var (screen,entry) in walls){
    if(!screen.Contains(point))continue;
    sum+=L(entry.Image.GetPixel(point.X-screen.X,point.Y-screen.Y));
    count++;
    break;
   }
  }
  if(count==0)return fallback;
  var palette=Program.Current;
  double tint=(L(palette.Start)+L(palette.End))/2;
  return sum/count*opacity+tint*(100-opacity)>12500;
 }
 public static bool FindWallpaper(Rectangle bounds,out Bitmap bitmap,out Point origin){
  foreach(var (screen,entry) in walls){
   if(!screen.Contains(bounds))continue;
   bitmap=entry.Image;origin=new(bounds.X-screen.X,bounds.Y-screen.Y);return true;
  }
  bitmap=null!;origin=default;return false;
 }
 public static void PaintWallpaper(Graphics g,Rectangle bounds){
  g.CompositingMode=CompositingMode.SourceCopy;
  g.InterpolationMode=InterpolationMode.NearestNeighbor;
  g.PixelOffsetMode=PixelOffsetMode.Half;
  if(!walls.Keys.Any(screen=>screen.Contains(bounds)))g.Clear(Color.SlateGray);
  foreach(var (screen,entry) in walls){
   var part=Rectangle.Intersect(bounds,screen);
   if(part.Width<=0||part.Height<=0)continue;
   var dest=part;dest.Offset(-bounds.X,-bounds.Y);
   part.Offset(-screen.X,-screen.Y);
   g.DrawImage(entry.Image,dest,part,GraphicsUnit.Pixel);
  }
 }
}
