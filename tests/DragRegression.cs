using System.Drawing.Imaging;
using System.Reflection;
using System.Runtime.InteropServices;

namespace WinBox;

partial class Fence {
 [DllImport("dwmapi")] static extern int DwmFlush();
 [DllImport("user32")] static extern nint WindowFromPoint(Point point);
 [DllImport("user32")] static extern nint GetDC(nint window);
 [DllImport("user32")] static extern int ReleaseDC(nint window,nint dc);
 [DllImport("gdi32")] static extern bool BitBlt(nint dst,int x,int y,int w,int h,nint src,int sx,int sy,int flags);
 static void CaptureStrip(Bitmap sample,int x,int y){
  using var g=Graphics.FromImage(sample);
  nint dest=g.GetHdc(),screen=GetDC(0);
  try{
   if(!BitBlt(dest,0,0,1,sample.Height,screen,x,y,0x40cc0020))throw new Exception("Capture failed");
  }finally{ReleaseDC(0,screen);g.ReleaseHdc(dest);}
 }

 // Interactive Windows test. Move only this temporary box, without moving the
 // user's pointer or pumping queued WM_PAINT between consecutive positions.
 public void VerifyDrag(Settings settings){
  var screen=Screen.AllScreens.MaxBy(Dpi.For)!;
  var area=screen.WorkingArea;
  int dpi=Dpi.For(screen);
  var walls=(Dictionary<Rectangle,(string,Bitmap)>)typeof(Glass).GetField("walls",BindingFlags.Static|BindingFlags.NonPublic)!.GetValue(null)!;
  using var wall=new Bitmap(area.Width,area.Height,PixelFormat.Format32bppPArgb);
  using(var canvas=Graphics.FromImage(wall)){
   canvas.Clear(Color.FromArgb(38,82,158));
   for(int x=0;x<area.Width;x+=64)canvas.FillRectangle(Brushes.Orange,x,0,32,area.Height);
  }
  walls[area]=("stripes",wall);
  settings.Transparency=100;settings.SnapEnabled=false;
  b.W=Dpi.Px(340,dpi);b.H=Dpi.Px(220,dpi);b.Dpi=dpi;
  b.X=area.Left+50;b.Y=area.Top+75;
  Show();Attach();Update();Application.DoEvents();
  var origin=Location;
  int failures=0;
  void StartMove(){
   initial=Bounds;dragDpi=uiDpi;start=new(Left+Px(90),Top+Px(25));
   mouse=PointToClient(start);mode=1;Lift();
  }
  void CheckReleased(){
   if(lifting||mode!=0||dragSurface!=null||(GetWindowLongW(Handle,ExStyle)&Layered)!=0||
      scene?.Bounds!=Bounds||Location!=new Point(b.X,b.Y))throw new Exception("Release failed");
  }
  try{
   foreach(var (liquid,gpu) in new[]{(true,true),(true,false),(false,false)}){
    settings.Liquid=liquid;settings.GpuAcceleration=gpu;
    Refresh();StartMove();
    int wrongPos=0,wrongFrame=0,wrongScreen=0;
    for(int i=0;i<12;i++){
     var target=new Point(origin.X+32*((i+1)%6),origin.Y+9*((i+1)%6));
     MoveBox(new(target.X+Px(90),target.Y+Px(25)));
     if(Location!=target||PointToScreen(Point.Empty)!=target)wrongPos++;
     if(dragSurface==null||lens.UsedGpu!=gpu)throw new Exception("Missing drag surface or wrong renderer");
     if(scene?.Bounds!=Bounds)wrongFrame++;
     DwmFlush();
     if(WindowFromPoint(new(Left+1,Top+1))==Handle)throw new Exception("Square corners during drag");
     using var sample=new Bitmap(1,Height-2*Px(28));
     int x=Px(73),y=Px(28);
     CaptureStrip(sample,Left+x,Top+y);
     var expected=wall.GetPixel(Left+x-area.Left,0);
     // A stripe spans the entire height. Avoid controls and text.
     for(int row=Px(35);row<sample.Height;row+=5){
      if(Math.Abs(sample.GetPixel(0,row).R-expected.R)>35){wrongScreen++;break;}
     }
    }
    Console.WriteLine($"liquid={liquid} GPU={gpu} adapter={GlassGpu.Adapter} wrong positions={wrongPos}, stale frames={wrongFrame}, stale screen={wrongScreen}/12");
    failures+=wrongFrame+wrongPos+wrongScreen;
    OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,mouse.X,mouse.Y,0));
    CheckReleased();
    Application.DoEvents();
   }
   StartMove();
   MoveBox(new(start.X+32,start.Y+10));
   OnMouseCaptureChanged(EventArgs.Empty);
   CheckReleased();
   Console.WriteLine("PASS release and lost capture");
   StartMove();useNormalMove=true;
   MoveBox(new(start.X+17,start.Y+21));
   if(scene?.Bounds!=Bounds||dragSurface!=null)throw new Exception("Fallback did not paint synchronously");
   OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,mouse.X,mouse.Y,0));
   CheckReleased();
   Console.WriteLine("PASS synchronous fallback");
   // Drag a real label between two solid backgrounds. Check the rendered ink
   // for both title and filename, as well as reuse of the cached label.
   using var split=new Bitmap(area.Width,area.Height,PixelFormat.Format32bppPArgb);
   using(var g=Graphics.FromImage(split)){
    g.Clear(Color.FromArgb(40,40,40));
    g.FillRectangle(Brushes.Gainsboro,area.Width/2,0,area.Width,area.Height);
   }
   walls[area]=("contrast",split);
   var file=Path.Combine(b.Folder!,"拖动字色测试.txt");
   File.WriteAllText(file,"test");ApplyListing(new(Entries(b.Folder!)));
   var left=new Point(area.Left+30,area.Top+60);
   var right=new Point(area.Right-Width-30,left.Y);
   Point FindInk(Bitmap image,Rectangle rect,Color color){
    for(int y=rect.Top;y<rect.Bottom;y++)
     for(int x=rect.Left;x<rect.Right;x++)
      if(image.GetPixel(x,y).ToArgb()==color.ToArgb())return new(x,y);
    throw new Exception("Missing opaque text "+rect);
   }
   foreach(var (liquid,gpu,details) in new[]{(true,true,false),(true,false,true),(false,false,false)}){
    settings.Liquid=liquid;settings.GpuAcceleration=gpu;b.Details=details;
    b.X=left.X;b.Y=left.Y;Attach();Refresh();
    foreach(bool bright in new[]{false,true}){
     var ink=bright?Color.FromArgb(12,20,32):Color.White;
     var title=FindInk(frame!,new(Px(20),Px(12),Px(62),Px(30)),ink);
     var tile=Tile(0);
     var name=FindInk(frame!,details?new(tile.Left+Px(31),tile.Top,Px(65),tile.Height):
      new(tile.Left,tile.Bottom-Px(31),tile.Width,Px(28)),ink);
     var label=labels[file].Image;
     var from=Location;
     var to=bright?left:right;
     StartMove();
     for(int i=1;i<=12;i++){
      MoveBox(new(from.X+(to.X-from.X)*i/12+Px(90),to.Y+Px(25)));
      var image=dragSurface!.Image;
      if(scene?.Bright!=bright||labels[file].Image!=label||
         image.GetPixel(title.X,title.Y).ToArgb()!=ink.ToArgb()||
         image.GetPixel(name.X,name.Y).ToArgb()!=ink.ToArgb())
       throw new Exception($"Changed text during drag at {Bounds}");
     }
     if(Glass.IsBright(Bounds,!dark)==bright)throw new Exception("Expected contrasting destination");
     OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,mouse.X,mouse.Y,0));
     CheckReleased();
     if(scene?.Bright!=!bright||labels[file].Image==label)throw new Exception("Stale text after release");
    }
    Console.WriteLine($"PASS locked title and file ink across contrast changes, release refresh, liquid={liquid} GPU={gpu} details={details}");
   }
   foreach(var other in Screen.AllScreens.Where(s=>s.DeviceName!=screen.DeviceName)){
    StartMove();
    bool? initialBright=scene?.Bright;
    foreach(var next in new[]{other,screen}){
     int expected=Dpi.For(next);
     var p=new Point(next.WorkingArea.Left+300,next.WorkingArea.Top+130);
     MoveBox(p);Application.DoEvents();
     MoveBox(new(p.X+20,p.Y+20));
     if(dragSurface==null||uiDpi!=expected||DeviceDpi!=expected||scene?.Bounds!=Bounds||scene?.Bright!=initialBright||
        !next.WorkingArea.Contains(Bounds))throw new Exception($"Cross-monitor drag failed {Bounds} {uiDpi}/{expected}");
     Console.WriteLine($"PASS drag to {expected} DPI {Bounds}");
    }
    OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,mouse.X,mouse.Y,0));
    CheckReleased();
   }
  }finally{ReleaseLift();mode=0;Hide();walls.Clear();}
  if(failures!=0)throw new Exception("Drag presentation mismatch");
 }
}
