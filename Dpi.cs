using System.Runtime.InteropServices;

namespace WinBox;

// Positions on the virtual desktop are physical pixels. Only local dimensions scale.
static class Dpi {
 [DllImport("user32")] static extern nint MonitorFromPoint(Point point,uint flags);
 [DllImport("shcore")] static extern int GetDpiForMonitor(nint monitor,int type,out uint x,out uint y);
 public static int At(Point point)=>GetDpiForMonitor(MonitorFromPoint(point,2),0,out var x,out _)==0&&x>0?(int)x:96;
 public static int For(Screen screen)=>At(new Point(screen.Bounds.Left,screen.Bounds.Top));
 public static int Px(int value,int dpi)=>(int)Math.Round(value*dpi/96d,MidpointRounding.AwayFromZero);
 public static Font Font(string name,float points,int dpi,FontStyle style=FontStyle.Regular)=>
  new(name,points*dpi/72f,style,GraphicsUnit.Pixel);
}

partial class Fence {
 int uiDpi=96;
 int Px(int value)=>Dpi.Px(value,uiDpi);
 Rectangle ButtonRect(int x)=>new(x,Px(10),Px(Style.Button),Px(Style.Button));
 void ApplyDpi(int dpi){
  if(dpi==uiDpi)return;
  int first=scroll*Columns;
  uiDpi=dpi;
  heading.Dispose();small.Dispose();symbol.Dispose();body.Dispose();
  captionFont.Dispose();columnFont.Dispose();
  captionFont=Dpi.Font("Microsoft YaHei UI",8.25f,dpi);
  columnFont=Dpi.Font("Microsoft YaHei UI",8.5f,dpi);
  heading=Dpi.Font("Microsoft YaHei UI",11,dpi,FontStyle.Bold);
  small=Dpi.Font("Segoe UI",9,dpi,FontStyle.Bold);
  symbol=Dpi.Font("Segoe Fluent Icons",11,dpi);
  Font=body=Dpi.Font("Microsoft YaHei UI",9,dpi);
  PositionSearch();
  ClearIcons();ClearLabels();scene=null;
  scroll=Math.Min(first/Columns,Max);
  if(Width>0&&Height>0)Shape();
 }
 protected override void OnDpiChanged(DpiChangedEventArgs e){
  // Place owns the window dimensions, including the expanded height of a folded box.
  e.Cancel=true;
  base.OnDpiChanged(e);
  if(b==null)return;
  // Windows suggests each window independently during hot-plug. Keep the
  // saved model intact until all boxes have been placed together.
  if(!lifting&&Program.ScheduleDisplays())return;
  ApplyDpi(e.DeviceDpiNew);
  if(!IsHandleCreated||IsDisposed)return;
  if(!lifting){b.X=e.SuggestedRectangle.X;b.Y=e.SuggestedRectangle.Y;}
  BeginInvoke(()=>{
   if(IsDisposed)return;
   CompactMenu.Dismiss();boxMenu?.Close();
   Place();
   if(editor!=null){editor.Font=body;PositionEditor();}
  });
 }
 static void ScaleBox(Layout box,int dpi){
  if(box.ReferenceSize.Dpi==0)box.ReferenceSize=(box.W,box.H,box.Dpi>0?box.Dpi:dpi);
  var basis=box.ReferenceSize;
  if(box.Dpi!=dpi){
   box.W=(int)Math.Round((double)basis.Width*dpi/basis.Dpi,MidpointRounding.AwayFromZero);
   box.H=(int)Math.Round((double)basis.Height*dpi/basis.Dpi,MidpointRounding.AwayFromZero);
  }
  box.Dpi=dpi;
 }
}
