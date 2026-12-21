using System.Drawing.Drawing2D;
using Microsoft.Win32;
namespace WinBox;

static class Glass {
 public static GraphicsPath Round(Rectangle r,int radius){
  int d=radius*2;
  var p=new GraphicsPath();
  p.AddArc(r.Left,r.Top,d,d,180,90);p.AddArc(r.Right-d,r.Top,d,d,270,90);
  p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.Left,r.Bottom-d,d,d,90,90);
  p.CloseFigure();return p;
 }
 public static void Pill(Graphics g,Rectangle r,int radius,Color c){
  using var p=Round(r,radius);using var brush=new SolidBrush(c);g.FillPath(brush,p);
 }
 public static void Text(Graphics g,string s,Font f,Rectangle r,Color c,bool left=false){
  TextRenderer.DrawText(g,s,f,r,c,TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|(left?TextFormatFlags.Left:TextFormatFlags.HorizontalCenter));
 }
 static Bitmap? wall;
 static string stamp="";
 public static void Refresh(){
  try{
   var path=Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop","WallPaper","") as string;
   if(!File.Exists(path))return;
   var bounds=Screen.PrimaryScreen!.Bounds;
   string id=path+File.GetLastWriteTimeUtc(path).Ticks+bounds.Size;
   if(id==stamp)return;
   using var stream=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
   using var src=Image.FromStream(stream);
   int w=bounds.Width/6,h=bounds.Height/6;
   using var small=new Bitmap(w,h);
   using(var g=Graphics.FromImage(small)){
    float scale=Math.Max((float)w/src.Width,(float)h/src.Height);
    float x=src.Width*scale,y=src.Height*scale;
    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
    g.DrawImage(src,(w-x)/2,(h-y)/2,x,y);
   }
   // Separable Gaussian, sigma 24 desktop pixels.
   var kernel=Enumerable.Range(-12,25).Select(i=>Math.Exp(-i*i/32d)).ToArray();
   double total=kernel.Sum();
   Bitmap Pass(Bitmap input,bool horizontal){
    var output=new Bitmap(w,h);
    for(int y=0;y<h;y++)for(int x=0;x<w;x++){
     double r=0,g=0,b=0;
     for(int i=-12;i<=12;i++){
      var c=input.GetPixel(horizontal?Math.Clamp(x+i,0,w-1):x,horizontal?y:Math.Clamp(y+i,0,h-1));
      double k=kernel[i+12]/total;r+=c.R*k;g+=c.G*k;b+=c.B*k;
     }
     output.SetPixel(x,y,Color.FromArgb((int)r,(int)g,(int)b));
    }
    return output;
   }
   using var first=Pass(small,true);using var second=Pass(first,false);
   var result=new Bitmap(second,bounds.Size);
   wall?.Dispose();wall=result;stamp=id;
   foreach(Form f in Application.OpenForms)f.Invalidate();
  }catch(Exception e) when(e is IOException or ArgumentException or UnauthorizedAccessException){ }
 }
 public static void Paint(Graphics g,Rectangle bounds,bool dark){
  g.Clear(Color.SlateGray);
  if(wall!=null)g.DrawImage(wall,new Rectangle(Point.Empty,bounds.Size),bounds,GraphicsUnit.Pixel);
  int alpha=(int)Math.Round(255*(100-Program.Transparency)/100d);
  using var tint=new LinearGradientBrush(new Rectangle(Point.Empty,bounds.Size),
   Color.FromArgb(alpha,Program.Current.Start),
   Color.FromArgb(alpha,Program.Current.End),75f);
  g.FillRectangle(tint,0,0,bounds.Width,bounds.Height);
 }
}

