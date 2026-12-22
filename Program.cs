global using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
namespace WinBox;
class Layout {
 public Dictionary<string,BoxPosition> Positions{get;set;}=new();
 public int Dpi{get;set;}
 internal (int Width,int Height,int Dpi) ReferenceSize;
 public bool Details{get;set;}
 public int SortColumn{get;set;}=-1;
 public bool Descending{get;set;}
 public int Category{get;set;}=-1;
 public int Radius{get;set;}=18;
 public string? Folder{get;set;}
 public string Name {get;set;}="";
 public int X{get;set;} public int Y{get;set;} public int W{get;set;}=470; public int H{get;set;}=256;
 public bool Closed{get;set;}
}
class Settings {
 public bool CategoriesAssigned{get;set;}
 public bool Dark {get;set;}
 public string? Style {get;set;}
 public int Blur {get;set;}=50;
 public int? Transparency {get;set;}
 public bool Liquid {get;set;}=true;
 public bool GpuAcceleration {get;set;}=true;
 public bool ModernMenu{get;set;}=true;
 public bool SnapEnabled {get;set;}=true;
 public bool HideIcons {get;set;}
 public List<Layout> Boxes{get;set;}=[];
 public Dictionary<string,int> Pins{get;set;}=new();
}
static class Program {
 static string file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WinBox","boxes.json");
 public static Palette Current=>Palette.All.FirstOrDefault(p=>p.Name==config.Style)??Palette.All[config.Dark?1:0];
 public static bool Liquid=>config.Liquid;
 public static bool UseGpu=>Liquid&&config.GpuAcceleration;
 public static bool ModernMenu=>config.ModernMenu;
 public static bool Dark=>Current.Dark;
 public static int Blur=>Math.Clamp(config.Blur,0,100);
 public static int Transparency=>Math.Clamp(config.Transparency??(Dark?38:24),0,100);
 public static void SetTransparency(int t){
  config.Transparency=t;
  foreach(var w in windows)w.Invalidate();
 }
 static DirectoryMonitor? monitor;
 static Settings config=new();
 static List<Fence> windows=[];
 static NotifyIcon tray=new();
 public static Icon AppIcon {get;}=Icon.ExtractIcon(Application.ExecutablePath,0,SystemInformation.SmallIconSize.Width)??SystemIcons.Application;
 static string desktop=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
 static Rectangle area=>Screen.PrimaryScreen!.WorkingArea;
 [STAThread] static void Main(){
 using var mutex=new Mutex(true,@"Local\WinBoxDesktop",out bool first);
 if(!first)return;
 AppContext.SetSwitch("Switch.System.Windows.Input.Stylus.DisableStylusAndTouchSupport",true);
 Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
 ApplicationConfiguration.Initialize();
 if(File.Exists(file))try{config=JsonSerializer.Deserialize<Settings>(File.ReadAllText(file))??new();}catch{MessageBox.Show("无法读取桌面布局，请检查 "+file);return;}
 if(!File.Exists(file)){
 int dpi=Dpi.For(Screen.PrimaryScreen!);
 int h=Math.Min(Dpi.Px(300,dpi),(area.Height-Dpi.Px(64,dpi))/3);
 foreach(var n in new[]{"文件夹","应用与快捷方式","桌面文件"})config.Boxes.Add(new(){Name=n,X=area.Right-Dpi.Px(496,dpi),Y=area.Top+Dpi.Px(16,dpi)+config.Boxes.Count*(h+Dpi.Px(12,dpi)),W=Dpi.Px(470,dpi),H=h,Dpi=dpi});
 }
 AssignCategories();
 ApplyDisplays(DisplayLayout.Current(),true);
 displayTimer.Tick+=(_,_)=>{
  if(windows.Any(w=>w.Interacting))return;
  displayTimer.Stop();
  ApplyDisplays(DisplayLayout.Current(),false);
  Glass.ScheduleRefresh();
 };
 tray.Icon=AppIcon;tray.Text="WinBox 桌面分区";tray.ContextMenuStrip=Menu();tray.Visible=true;
 try{
 Glass.Refresh();
 foreach(var b in config.Boxes)ShowBox(b);
 using var changes=new DirectoryMonitor(Scan);monitor=changes;
 Scan();
 if(config.HideIcons&&!DesktopIcons.Set(true))tray.ShowBalloonTip(3000,"WinBox","无法隐藏系统桌面图标",ToolTipIcon.Warning);
 using var order=new DesktopOrder();
 using var watch=new System.Windows.Forms.Timer{Interval=120};
 watch.Tick+=(_,_)=>RefreshOrder();watch.Start();
 using var timer=new System.Windows.Forms.Timer{Interval=10000};
 timer.Tick+=(_,_)=>Glass.Refresh();timer.Start();Application.Run();
 }finally{GlassGpu.Reset();CompactMenu.Dismiss();DesktopIcons.Restore();tray.Dispose();}
 }
 internal static void RefreshOrder()=>Fence.CheckDesktop(windows);
 static readonly System.Windows.Forms.Timer displayTimer=new(){Interval=250};
 static string displayKey="";
 internal static bool ScheduleDisplays(){
  if(displayKey.Length==0)return false;
  displayTimer.Stop();displayTimer.Start();
  return true;
 }
 internal static void ApplyDisplays(DisplayArea[] screens,bool startup){
  if(screens.Length==0){displayTimer.Start();return;}
  string next=DisplayLayout.Key(screens);
  if(displayKey!=next){
   DisplayLayout.Arrange(config.Boxes,screens);
   displayKey=next;
   Save();
  }
  if(!startup){
   CompactMenu.Dismiss();
   foreach(var w in windows)w.ApplyDisplay();
   RefreshOrder();
  }
 }
 static void AssignCategories(){
  if(config.CategoriesAssigned)return;
  for(int i=0;i<Math.Min(3,config.Boxes.Count);i++)config.Boxes[i].Category=i;
  config.CategoriesAssigned=true;
 }
 static void ShowBox(Layout b){
 var w=new Fence(b);windows.Add(w);w.Theme(Dark);w.Show();w.Attach();
 }
 public static Rectangle Resize(Fence current,Rectangle initial,Edge edge,int dx,int dy){
  var screen=Screen.FromRectangle(initial);
  var neighbors=windows.Where(w=>w!=current&&w.Visible&&screen.Bounds.IntersectsWith(w.Bounds)).Select(w=>w.Bounds).ToArray();
  return Snap.Resize(initial,edge,dx,dy,screen.WorkingArea,neighbors,config.SnapEnabled&&!Control.ModifierKeys.HasFlag(Keys.Alt),current.DeviceDpi);
 }
 public static Rectangle Align(Fence current,Rectangle bounds,Screen screen,int dpi){
  if(!config.SnapEnabled||Control.ModifierKeys.HasFlag(Keys.Alt))return bounds;
  Span<Rectangle> neighbors=windows.Count<=64?stackalloc Rectangle[windows.Count]:new Rectangle[windows.Count];
  int count=0;
  foreach(var w in windows){
   if(w!=current&&w.Visible&&screen.Bounds.IntersectsWith(w.Bounds))neighbors[count++]=w.Bounds;
  }
  return Snap.Align(bounds,screen.WorkingArea,neighbors[..count],dpi);
 }
 public static void Save(){
 if(displayKey.Length!=0)DisplayLayout.Remember(config.Boxes,displayKey);
 try{Directory.CreateDirectory(Path.GetDirectoryName(file)!);File.WriteAllText(file+".tmp",JsonSerializer.Serialize(config));File.Move(file+".tmp",file,true);}
 catch(Exception e){tray.ShowBalloonTip(3000,"布局保存失败",e.Message,ToolTipIcon.Warning);}
 }
 public static ContextMenuStrip Menu(Layout? box=null){
 var m=new ContextMenuStrip();
 if(box!=null){
  var view=new ToolStripMenuItem("查看");
  foreach(bool details in new[]{false,true}){
   var choice=new ToolStripMenuItem(details?"详细信息":"图标");
   view.DropDownOpening+=(_,_)=>choice.Checked=box.Details==details;
   choice.Click+=(_,_)=>windows[config.Boxes.IndexOf(box)].SetDetails(details);
   view.DropDownItems.Add(choice);
  }
  m.Items.Add(view);
 }
 var liquid=new ToolStripMenuItem("液态玻璃");
 void RefreshRendering(){
  GlassGpu.Reset();
  foreach(var w in windows)w.Invalidate();
  Save();
 }
 liquid.Click+=(_,_)=>{config.Liquid=!config.Liquid;RefreshRendering();};
 m.Opening+=(_,_)=>liquid.Checked=config.Liquid;m.Items.Add(liquid);
 var colors=new ToolStripMenuItem("分区配色");
 foreach(var palette in Palette.All){
  var option=colors.DropDownItems.Add(palette.Name,null,(_,_)=>{
   config.Style=palette.Name;config.Dark=palette.Dark;
   foreach(var w in windows)w.Theme(Dark);
   Save();
  });
  option.Tag=palette;
 }
 m.Items.Add(colors);
 void AddSlider(string label,Func<int> read,Action<int> write,int max=100){
  var slider=new PercentSlider(label,read,write,max);
  m.Items.Add(new ToolStripControlHost(slider){AutoSize=false,Margin=Padding.Empty,Padding=Padding.Empty});
  m.Opening+=(_,_)=>slider.Invalidate();
 }
 AddSlider("背景透明度",()=>Transparency,SetTransparency);
 AddSlider("高斯模糊",()=>Blur,value=>{
  config.Blur=value;
  Glass.ScheduleRefresh();
 });
 if(box!=null){
  AddSlider("盒子圆角",()=>box.Radius,v=>{
   box.Radius=v;windows[config.Boxes.IndexOf(box)].Shape();
  },40);
  var mapping=new ToolStripMenuItem("映射文件夹");
  mapping.DropDownItems.Add("选择文件夹",null,(_,_)=>{
   using var picker=new FolderBrowserDialog{Description="选择要在此盒子显示的文件夹",UseDescriptionForTitle=true,SelectedPath=box.Folder??desktop};
   if(picker.ShowDialog()==DialogResult.OK)Map(box,picker.SelectedPath);
  });
  var open=mapping.DropDownItems.Add("打开映射目录",null,(_,_)=>{if(box.Folder!=null)Open(box.Folder);});
  var clear=mapping.DropDownItems.Add("解除映射",null,(_,_)=>Map(box,null));
  mapping.DropDownOpening+=(_,_)=>{
   open.Enabled=clear.Enabled=box.Folder!=null;
   open.ToolTipText=box.Folder??"";
  };
  m.Items.Add(mapping);
 }
 var toggle=new ToolStripMenuItem("隐藏桌面图标");
 m.Items.Add(toggle);
 var align=new ToolStripMenuItem("动态对齐"){ToolTipText="按住 Alt 临时取消吸附"};
 m.Items.Add(align);
 align.Click+=(_,_)=>{config.SnapEnabled=!config.SnapEnabled;Save();};
 m.Opening+=(_,_)=>{
  align.Checked=config.SnapEnabled;
  var hidden=DesktopIcons.Hidden;
  toggle.Enabled=hidden.HasValue;
  toggle.Text=hidden==true?"显示桌面图标":"隐藏桌面图标";
 };
 toggle.Click+=(_,_)=>{
  bool hide=toggle.Text=="隐藏桌面图标";
  if(!DesktopIcons.Set(hide)){MessageBox.Show("无法切换桌面图标，请检查资源管理器。","WinBox");return;}
  config.HideIcons=hide;Save();
 };
 if(box!=null)m.Items.Add("重命名分区",null,(_,_)=>{
 var n=Microsoft.VisualBasic.Interaction.InputBox("分区名称","WinBox",box.Name).Trim();
 if(n.Length>0){box.Name=n;Save();windows[config.Boxes.IndexOf(box)].UpdateTitle();}});
 m.Items.Add("新建分区",null,(_,_)=>{
 var anchor=Cursor.Position;
 var n=Microsoft.VisualBasic.Interaction.InputBox("将文件、文件夹或快捷方式拖入新分区即可分组","WinBox","常用").Trim();
 if(n.Length==0)return;
 var rect=Placement.Find(Screen.FromPoint(anchor).WorkingArea,windows.Select(w=>w.Bounds),anchor,Dpi.At(anchor));
 var b=new Layout{Name=n,Dpi=Dpi.At(anchor),X=rect.X,Y=rect.Y,W=rect.Width,H=rect.Height};
 config.Boxes.Add(b);ShowBox(b);windows[^1].Present();Save();});
 if(box!=null)m.Items.Add("删除盒子",null,(_,_)=>{
  if(MessageBox.Show($"删除「{box.Name}」？桌面项目将恢复自动分类，磁盘上的文件和文件夹会保留。","删除盒子",MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.OK)
   RemoveBox(box);
 });
 if(box==null)m.Items.Add("打开桌面文件夹",null,(_,_)=>Open(desktop));
 var settings=new ToolStripMenuItem("设置");
 var login=new ToolStripMenuItem("开机启动");
 settings.DropDownOpening+=(_,_)=>login.Checked=LoginStart.Enabled;
 login.Click+=(_,_)=>LoginStart.Toggle();
 settings.DropDownItems.Add(login);
 var gpu=new ToolStripMenuItem("GPU 加速");
 settings.DropDownOpening+=(_,_)=>{
  gpu.Checked=config.GpuAcceleration;
  gpu.ToolTipText=!Liquid?"开启液态玻璃后生效":!gpu.Checked?"使用 CPU 绘制液态玻璃":
   GlassGpu.Failure!=null?"显卡加速不可用，已切换到 CPU。重新开启可重试。":
   GlassGpu.Adapter is string name?"液态玻璃 · Direct3D 11 · "+name:"使用显卡绘制液态玻璃";
 };
 gpu.Click+=(_,_)=>{config.GpuAcceleration=!config.GpuAcceleration;RefreshRendering();};
 settings.DropDownItems.Add(gpu);
 var iconMenu=new ToolStripMenuItem("图标右键菜单");
 foreach(bool modern in new[]{true,false}){
  var choice=new ToolStripMenuItem(modern?"Windows 11 风格":"系统原生菜单");
  choice.Click+=(_,_)=>{config.ModernMenu=modern;Save();};
  iconMenu.DropDownOpening+=(_,_)=>choice.Checked=ModernMenu==modern;
  iconMenu.DropDownItems.Add(choice);
 }
 settings.DropDownItems.Add(iconMenu);m.Items.Add(settings);
 m.Items.Add("退出 WinBox",null,(_,_)=>Application.Exit());
 Flyout.Style(m);return m;
 }
 public static void Open(string path){
 try{Process.Start(new ProcessStartInfo(path){UseShellExecute=true});}catch(Exception e){MessageBox.Show(e.Message);}
 }
 public static void Renamed(string old,string target){
  if(config.Pins.Remove(old,out int index)){config.Pins[target]=index;Save();}
 }
 public static void Pin(string[] paths,Layout b){
 foreach(var p in paths)if(Path.GetDirectoryName(p)?.Equals(desktop,StringComparison.OrdinalIgnoreCase)==true)config.Pins[p]=config.Boxes.IndexOf(b);
 Save();Scan();}
 static void RemoveBox(Layout box){
  int index=config.Boxes.IndexOf(box);
  if(index<0)return;
  foreach(var pair in config.Pins.ToArray()){
   if(pair.Value==index)config.Pins.Remove(pair.Key);
   else if(pair.Value>index)config.Pins[pair.Key]--;
  }
  var window=windows[index];
  windows.RemoveAt(index);config.Boxes.RemoveAt(index);
  if(config.HideIcons&&config.Boxes.All(b=>b.Folder!=null)){
   DesktopIcons.Restore();config.HideIcons=false;
  }
  Save();Scan();window.BeginInvoke(window.Close);
 }
 static void Map(Layout box,string? path){
  box.Folder=path;
  windows[config.Boxes.IndexOf(box)].ResetView();
  Save();Scan();
 }
 public static void Scan()=>Scan(null);
 public static void Scan(IReadOnlySet<string>? changed){
  if(changed==null)monitor?.Sync(windows.Select(w=>w.CurrentFolder??desktop));
  foreach(var w in windows)
   if(w.CurrentFolder is string folder&&(changed==null||changed.Contains(folder)))w.RefreshFolder(folder);
  if(changed!=null&&!changed.Contains(desktop)||windows.All(w=>w.CurrentFolder!=null))return;
  try{
   var groups=new Dictionary<string,Fence.Metadata>[windows.Count];
   for(int i=0;i<groups.Length;i++)groups[i]=[];
   int fallback=config.Boxes.FindIndex(b=>b.Folder==null);
   int[] categories=[config.Boxes.FindIndex(b=>b.Category==0),config.Boxes.FindIndex(b=>b.Category==1),config.Boxes.FindIndex(b=>b.Category==2)];
   foreach(var (path,info) in Fence.Entries(desktop)){
    if(Path.GetFileName(path.AsSpan()).StartsWith("~$"))continue;
    int category=info.Folder?0:info.Kind is "快捷方式" or "应用程序"?1:2;
    int k=config.Pins.TryGetValue(path,out var pin)?pin:categories[category];
    if(k<0||k>=groups.Length)k=fallback;
    if(k>=0)groups[k].Add(path,info);
   }
   for(int i=0;i<windows.Count;i++)
    if(windows[i].CurrentFolder==null)windows[i].ApplyListing(groups[i]);
  }catch(IOException){}catch(UnauthorizedAccessException){}
 }
}
