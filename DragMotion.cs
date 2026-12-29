using System.Runtime.InteropServices;

namespace WinBox;

partial class Fence {
 [DllImport("dwmapi",EntryPoint="DwmFlush")] static extern int WaitForDesktopFrame();
 Point? pendingCursor;
 Screen? dragScreen;
 int motionId;
 bool waitingForFrame,hasMotion;

 // Only the UI thread reads/writes the drag state or touches the HWND. While
 // DWM is presenting a frame, replace the pending sample instead of queuing work.
 void QueueMotion(Point cursor){
  hasMotion=true;
  pendingCursor=cursor;
  if(!waitingForFrame)DrainMotion(motionId);
 }
 void DrainMotion(int id){
  if(id!=motionId)return;
  if(pendingCursor is not Point next){waitingForFrame=false;return;}
  waitingForFrame=true;
  pendingCursor=null;
  MoveBox(next);
  // A nested message loop can leave SynchronizationContext.Current null.
  // Marshal via this HWND so a queued frame never races release/disposal.
  ThreadPool.QueueUserWorkItem(_=>{
   WaitForDesktopFrame();
   try{BeginInvoke(()=>DrainMotion(id));}
   catch(InvalidOperationException){/* Handle was destroyed during DwmFlush. */}
  });
 }
 void CancelMotion(){
  motionId++;
  dragScreen=null;
  pendingCursor=null;
  waitingForFrame=hasMotion=false;
 }
 void FinishMotion(){
  if(pendingCursor is Point cursor)MoveBox(cursor);
  CancelMotion();
 }
}
