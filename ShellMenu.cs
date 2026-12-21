using System.Runtime.InteropServices;
namespace WinBox;

sealed class ShellMenu:NativeWindow {
 [ComImport,Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Item {
  void BindToHandler(nint context,in Guid handler,in Guid iid,[MarshalAs(UnmanagedType.Interface)]out Context result);
 }
 [ComImport,Guid("000214E4-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Context {
  [PreserveSig]int QueryContextMenu(nint menu,uint index,uint first,uint last,uint flags);
  void InvokeCommand(ref Command command);
  void GetCommandString(nuint id,uint flags,nint reserved,nint buffer,uint size);
 }
 [ComImport,Guid("BCFCE0A0-EC17-11D0-8D10-00A0C90F2719"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Extended {
  void Query();void Invoke();void GetString();void Handle();
  [PreserveSig]int HandleMenuMsg2(uint msg,nint wp,nint lp,out nint result);
 }
 [StructLayout(LayoutKind.Sequential)]
 struct Command {public int size,mask;public nint owner,verb,parameters,directory;public int show,hotkey;public nint icon;}
 [DllImport("shell32",CharSet=CharSet.Unicode,PreserveSig=false)]
 static extern void SHCreateItemFromParsingName(string path,nint context,in Guid iid,[MarshalAs(UnmanagedType.Interface)]out Item item);
 [DllImport("user32")]static extern nint CreatePopupMenu();
 [DllImport("user32")]static extern bool DestroyMenu(nint menu);
 [DllImport("user32")]static extern int TrackPopupMenuEx(nint menu,uint flags,int x,int y,nint owner,nint options);
 [DllImport("user32")]static extern bool SetForegroundWindow(nint window);
 Extended? extended;
 protected override void WndProc(ref Message m){
  if(extended!=null&&m.Msg is 0x117 or 0x120 or 0x2b or 0x2c &&
     extended.HandleMenuMsg2((uint)m.Msg,m.WParam,m.LParam,out var result)==0){m.Result=result;return;}
  base.WndProc(ref m);
 }
 public void Show(Form owner,string path,Point at,string? verb=null){
  Item? item=null;Context? context=null;
  nint menu=CreatePopupMenu();
  try{
   SHCreateItemFromParsingName(path,0,typeof(Item).GUID,out item);
   item.BindToHandler(0,new Guid("3981E225-F559-11D3-8E3A-00C04F6837D5"),typeof(Context).GUID,out context);
   extended=context as Extended;
   AssignHandle(owner.Handle);
   uint flags=Control.ModifierKeys.HasFlag(Keys.Shift)?0x100u:0;
   Marshal.ThrowExceptionForHR(context.QueryContextMenu(menu,0,1,0x7fff,flags));
   SetForegroundWindow(owner.Handle);
   if(verb!=null){
    nint name=Marshal.StringToCoTaskMemAnsi(verb);
    try{
     var action=new Command{size=Marshal.SizeOf<Command>(),owner=owner.Handle,verb=name,show=1};
     context.InvokeCommand(ref action);
    }finally{Marshal.FreeCoTaskMem(name);}
    return;
   }
   int id=TrackPopupMenuEx(menu,0x102,at.X,at.Y,owner.Handle,0);
   if(id>0){
    var cmd=new Command{size=Marshal.SizeOf<Command>(),owner=owner.Handle,verb=id-1,show=1};
    context.InvokeCommand(ref cmd);
   }
  }catch(Exception e) when(e.HResult==unchecked((int)0x800704c7)){}
  catch(Exception e){MessageBox.Show(e.Message,"WinBox");}
  finally{
   if(Handle!=0)ReleaseHandle();
   DestroyMenu(menu);extended=null;
   if(context!=null)Marshal.ReleaseComObject(context);
   if(item!=null)Marshal.ReleaseComObject(item);
  }
 }
}
