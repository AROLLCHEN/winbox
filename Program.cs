using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
namespace WinBox;
class Layout {
 public string Name {get;set;}="";
 public int X{get;set;} public int Y{get;set;} public int W{get;set;}=470; public int H{get;set;}=256;
 public bool Closed{get;set;}
}
class Settings {
 public bool Dark {get;set;}
 public List<Layout> Boxes{get;set;}=[];
 public Dictionary<string,int> Pins{get;set;}=new();
}
static class Program {
 static string file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WinBox","boxes.json");
 public static bool Dark=>config.Dark;
 static Settings config=new();
 static List<Fence> windows=[];
 static NotifyIcon tray=new();
 static string desktop=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
 static Rectangle area=>Screen.PrimaryScreen!.WorkingArea;
 [STAThread] static void Main(){
 using var mutex=new Mutex(true,@"Local\WinBoxDesktop",out bool first);
 if(!first)return;
 ApplicationConfiguration.Initialize();
 if(File.Exists(file))try{config=JsonSerializer.Deserialize<Settings>(File.ReadAllText(file))??new();}catch{MessageBox.Show("无法读取桌面布局，请检查 "+file);return;}
 if(config.Boxes.Count==0){
 int h=Math.Min(300,(area.Height-64)/3);
 foreach(var n in new[]{"文件夹","应用与快捷方式","桌面文件"})config.Boxes.Add(new(){Name=n,X=area.Right-496,Y=area.Top+16+config.Boxes.Count*(h+12),H=h});
 }
 tray.Icon=SystemIcons.Application;tray.Text="WinBox 桌面分区";tray.ContextMenuStrip=Menu();tray.Visible=true;
 try{
 Glass.Refresh();
 foreach(var b in config.Boxes)ShowBox(b);
 Scan();
 using var timer=new System.Windows.Forms.Timer{Interval=2000};
 timer.Tick+=(_,_)=>{Glass.Refresh();Scan();};timer.Start();Application.Run();
 }finally{tray.Dispose();}
 }
 static void ShowBox(Layout b){
 var w=new Fence(b);windows.Add(w);w.Theme(config.Dark);w.Show();w.Attach();
 }
 public static void Save(){
 try{Directory.CreateDirectory(Path.GetDirectoryName(file)!);File.WriteAllText(file+".tmp",JsonSerializer.Serialize(config));File.Move(file+".tmp",file,true);}
 catch(Exception e){tray.ShowBalloonTip(3000,"布局保存失败",e.Message,ToolTipIcon.Warning);}
 }
 public static ContextMenuStrip Menu(Layout? box=null){
 var m=new ContextMenuStrip();
 var colors=new ToolStripMenuItem("分区配色");
 void Choice(string name,bool dark){
 colors.DropDownItems.Add(name,null,(_,_)=>{
 config.Dark=dark;
 foreach(var w in windows)w.Theme(dark);
 Save();});}
 Choice("雾白",false);Choice("石墨灰",true);m.Items.Add(colors);
 if(box!=null)m.Items.Add("重命名分区",null,(_,_)=>{
 var n=Microsoft.VisualBasic.Interaction.InputBox("分区名称","WinBox",box.Name).Trim();
 if(n.Length>0){box.Name=n;Save();windows[config.Boxes.IndexOf(box)].UpdateTitle();}});
 m.Items.Add("新建分区",null,(_,_)=>{
 var n=Microsoft.VisualBasic.Interaction.InputBox("将图标拖入新分区即可分组","WinBox","常用").Trim();
 if(n.Length==0)return;
 var b=new Layout{Name=n,X=area.Right-990,Y=area.Top+30+config.Boxes.Count*20};
 config.Boxes.Add(b);ShowBox(b);Save();});
 m.Items.Add("打开桌面文件夹",null,(_,_)=>Open(desktop));
 m.Items.Add("退出 WinBox",null,(_,_)=>Application.Exit());
 Flyout.Style(m);return m;
 }
 public static void Open(string path){
 try{Process.Start(new ProcessStartInfo(path){UseShellExecute=true});}catch(Exception e){MessageBox.Show(e.Message);}
 }
 public static void Pin(string[] paths,Layout b){
 foreach(var p in paths)if(Path.GetDirectoryName(p)?.Equals(desktop,StringComparison.OrdinalIgnoreCase)==true)config.Pins[p]=config.Boxes.IndexOf(b);
 Save();Scan();}
 public static void Scan(){
 try{
 var groups=new List<string>[windows.Count];for(int i=0;i<groups.Length;i++)groups[i]=[];
 foreach(var f in new DirectoryInfo(desktop).EnumerateFileSystemInfos().OrderBy(f=>f.Name)){
 if((f.Attributes&(FileAttributes.Hidden|FileAttributes.System))!=0||f.Name.StartsWith("~$"))continue;
 int k=config.Pins.TryGetValue(f.FullName,out var pin)?pin:f is DirectoryInfo?0:f.Extension.ToLowerInvariant() is ".lnk" or ".url" or ".exe"?1:2;
 groups[k].Add(f.FullName);}
 for(int i=0;i<windows.Count;i++)windows[i].Fill(groups[i]);
 }catch(IOException){}catch(UnauthorizedAccessException){}
 }
}


