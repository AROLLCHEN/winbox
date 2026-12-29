using Microsoft.Win32;
using System.Diagnostics;
using System.Security.Principal;
namespace WinBox;

static class LoginStart {
 const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
 const string ApprovalKey=@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
 const string Argument="--startup";
 static readonly string Sid=WindowsIdentity.GetCurrent().User!.Value;
 static string TaskName=>"WinBox Logon "+Sid;
 static string Command=>"\""+Application.ExecutablePath+"\"";
 static bool Registered{
  get{
   using var run=Registry.CurrentUser.OpenSubKey(RunKey);
   var value=run?.GetValue("WinBox") as string;
   return string.Equals(value,Command,StringComparison.OrdinalIgnoreCase)||
    string.Equals(value,Command+" "+Argument,StringComparison.OrdinalIgnoreCase);
  }
 }
 internal static void Boost(bool starting){
  try{
   using var process=Process.GetCurrentProcess();
   process.PriorityClass=starting?ProcessPriorityClass.AboveNormal:ProcessPriorityClass.Normal;
  }catch(System.ComponentModel.Win32Exception){ }
 }
 static dynamic Root(){
  dynamic service=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service",true)!)!;
  service.Connect();
  return service.GetFolder(@"\");
 }
 static dynamic? Find(dynamic root){
  try{return root.GetTask(TaskName);}
  catch(Exception e) when(e.HResult==unchecked((int)0x80070002)){return null;}
 }
 static bool Matches(dynamic task){
  dynamic action=task.Definition.Actions[1];
  return string.Equals((string)action.Path,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase)
   &&action.Arguments==Argument;
 }
 static bool Scheduled(){
  try{
   var task=Find(Root());
   return task is not null&&task.Enabled&&Matches(task);
  }catch(Exception){return false;}
 }
 static bool EnableTask(){
  try{
   dynamic root=Root();
   var old=Find(root);
   if(old is not null&&(!Matches(old)||!old.Enabled))return false;
   // Interactive token only. Windows launches this user's instance without
   // a logon delay, a stored password or an elevation prompt.
   string path=System.Security.SecurityElement.Escape(Application.ExecutablePath)!;
   string xml=$"""
    <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
     <RegistrationInfo><Description>WinBox 桌面分区 · 登录时启动</Description></RegistrationInfo>
     <Triggers><LogonTrigger><UserId>{Sid}</UserId></LogonTrigger></Triggers>
     <Principals><Principal id="User"><UserId>{Sid}</UserId><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal></Principals>
     <Settings>
      <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
      <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
      <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
      <ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>3</Priority>
     </Settings>
     <Actions Context="User"><Exec><Command>{path}</Command><Arguments>{Argument}</Arguments></Exec></Actions>
    </Task>
    """;
   var task=root.RegisterTask(TaskName,xml,6,Sid,null,3,null);
   return task.Enabled&&Matches(task);
  }catch(Exception ex){Trace.WriteLine(ex);return false;}
 }
 static void Enable(){
  using var run=Registry.CurrentUser.CreateSubKey(RunKey);
  if(EnableTask()){
   if(Registered)run.DeleteValue("WinBox",false);
  }else run.SetValue("WinBox",Command+" "+Argument);
 }
 public static void Upgrade(){
  try{
   if(!Registered)return;
   using var approval=Registry.CurrentUser.OpenSubKey(ApprovalKey);
   if(approval?.GetValue("WinBox") is byte[] {Length:>0} state&&state[0]!=2)return;
   Enable();
  }catch(Exception e){Trace.WriteLine(e);}
 }
 public static bool Enabled=>Registered||Scheduled();
 public static void Toggle(){
  try{
   if(!Enabled){Enable();return;}
   if(Scheduled())Root().DeleteTask(TaskName,0);
   if(Registered){
    using var run=Registry.CurrentUser.CreateSubKey(RunKey);
    run.DeleteValue("WinBox",false);
   }
  }catch(Exception e){MessageBox.Show(e.Message,"开机启动");}
 }
}
