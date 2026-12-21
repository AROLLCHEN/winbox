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
 async void DrainMotion(int id){
  waitingForFrame=true;
  while(pendingCursor is Point next){
   pendingCursor=null;
   MoveBox(next);
   await Task.Run(WaitForDesktopFrame);
   if(id!=motionId)return;
  }
  waitingForFrame=false;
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
