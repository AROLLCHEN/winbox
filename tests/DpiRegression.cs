namespace WinBox;
partial class Fence {
 void VerifyDpi(Action<bool,string> check,string? output){
  Console.WriteLine($"DPI mode {Application.HighDpiMode}");
  check(Application.HighDpiMode==HighDpiMode.PerMonitorV2,"per-monitor v2");
  foreach(var display in Screen.AllScreens){
   int dpi=Dpi.For(display);
   var area=display.WorkingArea;
   Console.WriteLine($"Monitor {display.Bounds} dpi={dpi}");
   var rect=Placement.Find(area,[],new Point(area.Left+10,area.Top+10),dpi);
   check(area.Contains(rect)&&rect.Width==Dpi.Px(470,dpi),"new box on "+display.DeviceName);
  }
  var original=Bounds;
  var temp=new Layout{W=470,H=256,Dpi=96};
  foreach(int dpi in new[]{120,144,168,192,240,96}){
   int P(int n)=>Dpi.Px(n,dpi);
   ApplyDpi(dpi);ClientSize=new(P(650),P(350));
   ScaleBox(temp,dpi);
   check(temp.W==P(470)&&temp.H==P(256),"box scale "+dpi);
   check(Snap.Hit(new(P(5),P(100)),Size,false,dpi)==Edge.Left,"resize handle "+dpi);
   foreach(bool details in new[]{true,false}){
    SetDetails(details);ClearItems();
    using var image=new Bitmap(Width,Height);
    using var g=Graphics.FromImage(image);
    OnPaint(new PaintEventArgs(g,ClientRectangle));
    var r=Tile(1);
    check(Hit(new(r.Left+r.Width/2,r.Top+r.Height/2))==1&&Hit(new(P(80),P(20)))==-1,"item hit "+details+" "+dpi);
    check(Header==P(52)&&Step>=P(32)&&Columns==(details?1:7),"grid "+details+" "+dpi);
    if(details){
     check(NameWidth+DateWidth+TypeWidth+SizeWidth==Cell&&DateWidth==P(148),"columns "+dpi);
     SortAt(LeftPad+NameWidth+DateWidth+P(10));check(b.SortColumn==2,"type header "+dpi);
    }
    if(output!=null&&dpi is 144 or 192)image.Save(Path.Combine(output,$"WinBox-{dpi}-{details}.png"));
   }
   Flyout.ResizeFor(menu,dpi,P(900));
   using var popup=new Bitmap(menu.Width,menu.Height);
   menu.DrawToBitmap(popup,menu.ClientRectangle);
   foreach(var host in menu.Items.OfType<ToolStripControlHost>())
    host.Control.DrawToBitmap(popup,host.Bounds);
   check(menu.Items[0].Height==P(39)&&menu.Items.OfType<ToolStripControlHost>().All(h=>h.Bounds.Height==P(58)),"menu scale "+dpi);
   if(output!=null&&dpi is 144 or 192)popup.Save(Path.Combine(output,$"WinBox-menu-{dpi}.png"));
  }
  Bounds=original;
  foreach(var display in Screen.AllScreens.OrderBy(x=>x.Primary)){
   var area=display.WorkingArea;
   var model=new Layout{X=area.Left+30,Y=area.Top+20,W=470,H=256,Dpi=96};
   using var w=new Fence(model);
   _=w.Handle;w.Attach();Application.DoEvents();
   int dpi=Dpi.For(display);
   Console.WriteLine($"Window {w.Bounds}, dpi {w.DeviceDpi}, layout dpi {w.uiDpi}");
   check(w.Width==Dpi.Px(470,dpi)&&w.uiDpi==dpi&&w.DeviceDpi==dpi,"window monitor DPI "+dpi);
   void CheckPopup(int scale){
    var popup=w.menu;
    Flyout.ResizeFor(popup,scale,Screen.FromControl(w).WorkingArea.Height);
    popup.Show(w,new Point(15,20));Application.DoEvents();
    try{
     Console.WriteLine($"Popup {popup.Bounds} DPI {popup.DeviceDpi}, row {popup.Items[0].Bounds}");
     check(popup.Items[0].Height==Dpi.Px(39,scale)&&popup.Width==Dpi.Px(196,scale)+2*Dpi.Px(6,scale),"popup DPI "+scale);
    }finally{popup.Close();}
    var monitor=Screen.FromControl(w).WorkingArea;
    CompactMenu.Show(w,[],new Point(monitor.Right-10,monitor.Bottom-10));Application.DoEvents();
    try{
     var menuField=typeof(CompactMenu).GetField("active",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic)!;
     var context=(System.Windows.Controls.ContextMenu)menuField.GetValue(null)!;
     var pos=context.PointToScreen(new System.Windows.Point(0,0));
     var end=context.PointToScreen(new System.Windows.Point(context.ActualWidth,context.ActualHeight));
     var factor=(end.X-pos.X)/context.ActualWidth;
     Console.WriteLine($"Context menu at {pos} scale {factor}");
     check(Math.Abs(factor-scale/96d)<.01&&monitor.Contains((int)pos.X,(int)pos.Y)
      &&pos.X+context.ActualWidth*factor<=monitor.Right+1&&pos.Y+context.ActualHeight*factor<=monitor.Bottom+1,"context menu bounds "+scale);
    }finally{CompactMenu.Dismiss();Application.DoEvents();}
   }
   CheckPopup(dpi);
   foreach(var target in Screen.AllScreens.Where(s=>s.DeviceName!=display.DeviceName)){
    model.X=target.WorkingArea.Left+50;model.Y=target.WorkingArea.Top+40;
    w.Attach();Application.DoEvents();
    int expected=Dpi.For(target);
    Console.WriteLine($"Moved {w.Bounds}, dpi {w.DeviceDpi}, layout dpi {w.uiDpi}");
    check(w.DeviceDpi==expected&&w.uiDpi==expected&&w.Width==Dpi.Px(470,expected),"cross monitor "+dpi+" to "+expected);
    CheckPopup(expected);
   }
   w.Close();
  }
 }
}
