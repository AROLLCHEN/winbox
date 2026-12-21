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
 public static void Text(Graphics g,string s,Font f,Rectangle r,Color c,bool left=false){
  g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
  using var brush=new SolidBrush(c);
  using var format=new StringFormat(StringFormatFlags.NoWrap){
   Alignment=left?StringAlignment.Near:StringAlignment.Center,
   LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter
  };
  g.DrawString(s,f,brush,r,format);
 }
 public static int Version{get;private set;}
 static readonly Dictionary<Rectangle,(string Stamp,Bitmap Image)> walls=[];
 static readonly System.Windows.Forms.Timer pending=new(){Interval=55};
 static Glass(){pending.Tick+=(_,_)=>{pending.Stop();Refresh();};}
 public static void ScheduleRefresh()=>pending.Start();
 public static void Refresh(){
  try{
   var monitors=Wallpaper.Read();
   var active=new HashSet<Rectangle>();
   foreach(var monitor in monitors){
    var r=monitor.Bounds;
    var bounds=Rectangle.FromLTRB(r.left,r.top,r.right,r.bottom);
    if(bounds.Width<=0||bounds.Height<=0||!File.Exists(monitor.Path))continue;
    active.Add(bounds);
    Load(monitor.Path,bounds,monitor.Position);
   }
   foreach(var key in walls.Keys.Except(active).ToArray()){
    walls[key].Image.Dispose();walls.Remove(key);Version++;
   }
  }catch(Exception e) when(e is IOException or ArgumentException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException){ }
 }
 static void Load(string path,Rectangle bounds,int position){
   string id=path+File.GetLastWriteTimeUtc(path).Ticks+"-"+Program.Blur+"-"+position;
   if(walls.TryGetValue(bounds,out var old)&&id==old.Stamp)return;   using var stream=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
   using var src=Image.FromStream(stream);
   int divisor=Math.Clamp(Program.Blur/8,1,8);
   int w=bounds.Width/divisor,h=bounds.Height/divisor;
   using var small=new Bitmap(w,h);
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
   // Keep the original 24 px sigma at 50%. Zero bypasses downsampling and convolution.
   if(Program.Blur>0)Gaussian(small,Program.Blur*0.48/divisor);
   var result=new Bitmap(bounds.Width,bounds.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
   using(var g=Graphics.FromImage(result)){
    g.Clear(Color.Black);
    g.DrawImage(small,0,0,bounds.Width,bounds.Height);
   }
   old.Image?.Dispose();walls[bounds]=(id,result);Version++;
   foreach(Form f in Application.OpenForms)f.Invalidate();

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
