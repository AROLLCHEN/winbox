using Microsoft.Win32;
namespace WinBox;
static class LoginStart {
 const string Key=@"Software\Microsoft\Windows\CurrentVersion\Run";
 static string Command=>"\""+Application.ExecutablePath+"\"";
 public static bool Enabled{
  get{
   using var run=Registry.CurrentUser.OpenSubKey(Key);
   return string.Equals(run?.GetValue("WinBox") as string,Command,StringComparison.OrdinalIgnoreCase);
  }
 }
 public static void Toggle(){
  try{
   using var run=Registry.CurrentUser.CreateSubKey(Key);
   if(Enabled)run.DeleteValue("WinBox",false);
   else run.SetValue("WinBox",Command);
  }catch(Exception e){MessageBox.Show(e.Message,"开机启动");}
 }
}
