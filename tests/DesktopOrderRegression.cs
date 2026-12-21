namespace WinBox;

partial class Fence {
 sealed class PositionProbe:NativeWindow {
  public int Changes;
  protected override void WndProc(ref Message m){
   if(m.Msg==0x46)Changes++;
   base.WndProc(ref m);
  }
 }
 // Use real HWNDs and a stand-in desktop so the test never minimizes user apps.
 public void VerifyDesktopOrder(){
  using var desktop=new Form{ShowInTaskbar=false,Size=new(220,140)};
  using var app=new Form{ShowInTaskbar=false,Size=new(220,140)};
  using var video=new Form{ShowInTaskbar=false,TopMost=true,Size=new(220,140)};
  using var other=new Fence(new Layout{X=Left+40,Y=Top+40});
  List<Fence> boxes=[this,other];
  static bool Above(nint a,nint b){
   for(var h=GetWindow(b,3);h!=0;h=GetWindow(h,3))if(h==a)return true;
   return false;
  }
  void Check(string step){
   foreach(var box in boxes){
    if((GetWindowLongW(box.Handle,ExStyle)&8)!=0||!Above(video.Handle,box.Handle)||
       !Above(app.Handle,box.Handle)||!Above(box.Handle,desktop.Handle))
     throw new Exception("Unexpected window order "+step);
   }
   Console.WriteLine("PASS "+step);
  }
  Show();other.Show();desktop.Show();app.Show();video.Show();
  Application.DoEvents();
  ArrangeDesktop(boxes,desktop.Handle,desktop.Handle);
  Check("desktop focus leaves normal and topmost windows above boxes");
  foreach(var box in boxes)
   if(!box.ConfigureDesktopEffects())throw new Exception("DWM rejected desktop effects");
  Console.WriteLine("PASS DWM transition and peek exclusions");
  var probe=new PositionProbe();
  probe.AssignHandle(Handle);
  try{
   ArrangeDesktop(boxes,desktop.Handle,app.Handle);
   ArrangeDesktop(boxes,desktop.Handle,desktop.Handle);
   if(probe.Changes!=0)throw new Exception("Redundant positioning on focus change");
  }finally{probe.ReleaseHandle();}
  Console.WriteLine("PASS zero reposition requests for unchanged desktop stack");
  Activate();
  OnMouseDown(new(MouseButtons.Left,1,120,Height-40,0));
  OnMouseUp(new(MouseButtons.Left,1,120,Height-40,0));
  Check("blank click before timer");
  ArrangeDesktop(boxes,desktop.Handle,Handle);
  Check("blank click after timer");
  if(!boxes.All(w=>GetWindow(w.Handle,4)==desktop.Handle))throw new Exception("Missing desktop owner");
  // Move the whole owner group, as Show Desktop does.
  if(!SetWindowPos(desktop.Handle,0,0,0,0,0,0x13)||!Above(desktop.Handle,app.Handle))
   throw new Exception("Desktop did not move");
  // DWM can sample the stack before WinEvent or timer callbacks run.
  if(!boxes.All(w=>Above(w.Handle,desktop.Handle)&&Above(video.Handle,w.Handle)))
   throw new Exception("Desktop covered a box before reorder callback");
  Console.WriteLine("PASS no desktop-only interval before callback");
  ArrangeDesktop(boxes,desktop.Handle,desktop.Handle);
  if(!boxes.All(w=>Above(w.Handle,desktop.Handle)&&Above(video.Handle,w.Handle)))
   throw new Exception("Show Desktop order");
  Console.WriteLine("PASS raised desktop, video stays above boxes");
  SetWindowPos(desktop.Handle,app.Handle,0,0,0,0,0x213);
  ArrangeDesktop(boxes,desktop.Handle,desktop.Handle);
  Check("restore desktop without focus change");
  // A shell that moves independently still needs the reorder fallback.
  SetWindowPos(desktop.Handle,0,0,0,0,0,0x213);
  ArrangeDesktop(boxes,desktop.Handle,desktop.Handle);
  if(!boxes.All(w=>Above(w.Handle,desktop.Handle)&&Above(video.Handle,w.Handle)))
   throw new Exception("Independent desktop move");
  SetWindowPos(desktop.Handle,app.Handle,0,0,0,0,0x213);
  ArrangeDesktop(boxes,desktop.Handle,desktop.Handle);
  Check("independent desktop move and restore");
  mode=1;Lift();
  Check("title press without dragging");
  RaiseForDrag();
  if((GetWindowLongW(Handle,ExStyle)&8)==0)throw new Exception("Drag did not raise window");
  ReleaseLift();mode=0;
  if((GetWindowLongW(Handle,ExStyle)&8)!=0)throw new Exception("Drag release left window topmost");
  Console.WriteLine("PASS temporary drag elevation");
 }
}
