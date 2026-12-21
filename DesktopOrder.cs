using System.Runtime.InteropServices;

namespace WinBox;

// Win+D can move the shell after the foreground event. Follow the actual
// desktop reorder on the UI thread, without waiting for the fallback timer.
sealed class DesktopOrder:IDisposable {
 delegate void Callback(nint hook,uint evt,nint window,int obj,int child,uint thread,uint time);
 [DllImport("user32")] static extern nint SetWinEventHook(uint first,uint last,nint module,Callback callback,uint process,uint thread,uint flags);
 [DllImport("user32")] static extern bool UnhookWinEvent(nint hook);
 [DllImport("user32")] static extern nint GetDesktopWindow();
 const uint Reorder=0x8004,SkipOwnProcess=2;
 readonly nint desktop=GetDesktopWindow();
 readonly Callback callback;
 readonly nint hook;
 public DesktopOrder(){
  callback=OnReorder;
  hook=SetWinEventHook(Reorder,Reorder,0,callback,0,0,SkipOwnProcess);
  Program.RefreshOrder();
 }
 void OnReorder(nint hook,uint evt,nint window,int obj,int child,uint thread,uint time){
  if(window==desktop)Program.RefreshOrder();
 }
 public void Dispose(){
  if(hook!=0)UnhookWinEvent(hook);
  GC.KeepAlive(callback);
 }
}
