using System;
using System.Runtime.InteropServices;
namespace WinBox {
[ComImport,Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDesktopWallpaper {
 void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor,[MarshalAs(UnmanagedType.LPWStr)] string path);
 [return:MarshalAs(UnmanagedType.LPWStr)] string GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor);
 [return:MarshalAs(UnmanagedType.LPWStr)] string GetMonitorDevicePathAt(uint i);
 uint GetMonitorDevicePathCount();
 void GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string monitor,out Rect rect);
 void SetBackgroundColor(uint color);
 uint GetBackgroundColor();
 void SetPosition(int position);
 int GetPosition();
}
[StructLayout(LayoutKind.Sequential)]
public struct Rect {public int left,top,right,bottom;}
public class Wallpaper {
 public string Path="";
 public Rect Bounds;
 public int Position;
 public static Wallpaper[] Read(){
  var api=(IDesktopWallpaper)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD"))!)!;
  try{
   var result=new System.Collections.Generic.List<Wallpaper>();
   for(uint i=0;i<api.GetMonitorDevicePathCount();i++)try{
    var id=api.GetMonitorDevicePathAt(i);
    api.GetMonitorRECT(id,out var bounds);
    result.Add(new Wallpaper{Path=api.GetWallpaper(id),Bounds=bounds,Position=api.GetPosition()});
   }catch(COMException){ }
   return result.ToArray();
  }finally{Marshal.ReleaseComObject(api);}
 }
}
}
