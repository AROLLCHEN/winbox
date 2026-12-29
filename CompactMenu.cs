using System.Diagnostics;

using W=System.Windows;
using UI=System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;

using System.Runtime.InteropServices;
using Media=System.Windows.Media;
namespace WinBox;

static class CompactMenu {
 [DllImport("user32")]static extern bool SetWindowPos(nint h,nint after,int x,int y,int w,int height,uint flags);
 [DllImport("user32",EntryPoint="SetWindowLongPtrW")]static extern nint SetOwner(nint window,int index,nint owner);
 sealed class EscapeFilter:IMessageFilter{
  public bool PreFilterMessage(ref Message m){
   if(m.Msg!=0x100||m.WParam!=(int)Keys.Escape||active==null)return false;
   Dismiss();return true;
  }
 }
 static UI.ContextMenu? active;
 static W.ResourceDictionary? theme;
 public static void Raise(){
  if(active is {IsOpen:true} menu&&W.PresentationSource.FromVisual(menu) is HwndSource source&&!source.IsDisposed)
   SetWindowPos(source.Handle,-1,0,0,0,0,0x213);
 }
 public static bool Owns(nint handle)=>active!=null&&W.PresentationSource.FromVisual(active) is HwndSource source&&source.Handle==handle;
 public static bool IsActive=>active!=null;
 public static void Dismiss(){if(active!=null)active.IsOpen=false;}
 internal static Point Fit(Point point,Size size,Rectangle area){
  int Axis(int p,int length,int start,int end){
   int high=Math.Max(start,end-length);
   return Math.Clamp(p+length<=end?p:p-length,start,high);
  }
  return new(Axis(point.X,size.Width,area.Left,area.Right),Axis(point.Y,size.Height,area.Top,area.Bottom));
 }
 public static void Show(Fence owner,string[] items,Point point){
  var folder=owner.CurrentFolder??Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
  Dismiss();
  var area=Screen.FromPoint(point).WorkingArea;
  int targetDpi=Dpi.At(point);
  var menu=new UI.ContextMenu{
   MaxHeight=area.Height*96d/targetDpi,
   Placement=PlacementMode.AbsolutePoint,MinWidth=232,
   HorizontalOffset=point.X*96d/targetDpi,
   VerticalOffset=point.Y*96d/targetDpi,
   StaysOpen=false,FontSize=14
  };
  active=menu;
  menu.Resources.MergedDictionaries.Add(theme??=new W.ResourceDictionary{
   Source=new Uri("pack://application:,,,/PresentationFramework.Fluent;component/Themes/Fluent.xaml")
  });
  Media.Brush Brush(byte r,byte g,byte b)=>new Media.SolidColorBrush(Media.Color.FromRgb(r,g,b));
  var bg=Brush(Flyout.Surface.R,Flyout.Surface.G,Flyout.Surface.B);
  var ink=Brush(Flyout.Ink.R,Flyout.Ink.G,Flyout.Ink.B);
  var line=Program.Dark?Brush(73,76,82):Brush(213,216,222);
  menu.Background=bg;menu.Foreground=ink;
  var border=new W.FrameworkElementFactory(typeof(UI.Border));
  border.SetValue(UI.Border.BackgroundProperty,bg);
  border.SetValue(UI.Border.BorderBrushProperty,line);
  border.SetValue(UI.Border.BorderThicknessProperty,new W.Thickness(1));
  border.SetValue(UI.Border.CornerRadiusProperty,new W.CornerRadius(10));
  border.SetValue(UI.Border.PaddingProperty,new W.Thickness(5));
  var scroller=new W.FrameworkElementFactory(typeof(UI.ScrollViewer));
  scroller.SetValue(UI.ScrollViewer.VerticalScrollBarVisibilityProperty,UI.ScrollBarVisibility.Auto);
  scroller.AppendChild(new W.FrameworkElementFactory(typeof(UI.ItemsPresenter)));
  border.AppendChild(scroller);
  menu.Template=new UI.ControlTemplate(typeof(UI.ContextMenu)){VisualTree=border};
  menu.Opened+=(_,_)=>{
   menu.UpdateLayout();
   if(W.PresentationSource.FromVisual(menu) is HwndSource source){
    SetOwner(source.Handle,-8,owner.Handle);
    void Position(){
     if(!menu.IsOpen||source.IsDisposed)return;
     // An unparented WPF popup can inherit the primary display DPI in a WinForms host.
     // Compensate only for the difference from the actual WPF pixel density.
     var native=Media.VisualTreeHelper.GetDpi(menu);
     double scale=targetDpi/96d;
     double zoom=scale/native.DpiScaleX;
     if(Math.Abs(menu.LayoutTransform.Value.M11-zoom)>.001){
      menu.LayoutTransform=new Media.ScaleTransform(zoom,zoom);
      menu.UpdateLayout();
     }
     var size=new Size((int)Math.Ceiling(menu.ActualWidth*scale),(int)Math.Ceiling(menu.ActualHeight*scale));
     var pos=Fit(point,size,area);
     SetWindowPos(source.Handle,-1,pos.X,pos.Y,0,0,0x211);
    }
    Position();
    menu.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ContextIdle,new Action(Position));
   }
  };
  void Run(Action action){
   menu.IsOpen=false;
   owner.BeginInvoke(()=>{
    try{action();}
    catch(Exception e){MessageBox.Show(e.Message,"WinBox");}
   });
  }
  UI.TextBlock Icon(string code)=>new(){Text=code,Foreground=ink,FontFamily=new System.Windows.Media.FontFamily("Segoe Fluent Icons"),FontSize=16,VerticalAlignment=W.VerticalAlignment.Center};
  void Row(string title,string code,Action action,bool enabled=true){
   var row=new UI.MenuItem{Header=title,IsEnabled=enabled,Opacity=enabled?1:.5,Foreground=ink,Icon=Icon(code),MinHeight=36};
   row.Click+=(_,_)=>Run(action);
   menu.Items.Add(row);
  }
  if(items.Length==0){
   Row("打开当前文件夹","\uE8B7",()=>Program.Open(folder));
   Row(owner.Details?"切换为图标":"切换为详细信息","\uE8FD",()=>owner.SetDetails(!owner.Details));
   Row("查找文件","\uE721",owner.FindFiles);
   Row("刷新","\uE72C",owner.RefreshHere);
   menu.Items.Add(new UI.Separator{Background=line,Height=1,Margin=new W.Thickness(6,4,6,4)});
   bool paste=false;
   try{paste=Clipboard.ContainsFileDropList();}catch(ExternalException){}
   Row("粘贴","\uE77F",owner.Paste,paste);
   Row("新建文件夹","\uE8F4",owner.CreateFolder);
   Row("复制当前路径","\uE71B",()=>Clipboard.SetText(folder));
  }else{
  string path=items[0];
  void Shell(string? verb)=>new ShellMenu().Show(owner,items,point,verb);

  var bar=new UI.StackPanel{Orientation=UI.Orientation.Horizontal,HorizontalAlignment=W.HorizontalAlignment.Center,Margin=new W.Thickness(4,3,4,3)};
  void Tool(string title,string code,Action action){
   var button=new UI.Button{Content=Icon(code),ToolTip=title,Width=48,Height=36,
    Background=System.Windows.Media.Brushes.Transparent,BorderThickness=new W.Thickness(0),Margin=new W.Thickness(2,0,2,0)};
   System.Windows.Automation.AutomationProperties.SetName(button,title);
   button.Click+=(_,e)=>{e.Handled=true;Run(action);};
   bar.Children.Add(button);
  }
  Tool("剪切","\uE8C6",()=>Shell("cut"));
  Tool("复制","\uE8C8",()=>Shell("copy"));
  Tool("复制路径","\uE71B",()=>Clipboard.SetText(string.Join(Environment.NewLine,items)));
  Tool("删除","\uE74D",()=>Shell("delete"));
  var header=new UI.MenuItem{Header=bar,Focusable=false,StaysOpenOnClick=true};
  var presenter=new W.FrameworkElementFactory(typeof(UI.ContentPresenter));
  presenter.SetValue(UI.ContentPresenter.ContentSourceProperty,"Header");
  header.Template=new UI.ControlTemplate(typeof(UI.MenuItem)){VisualTree=presenter};
  menu.Items.Add(header);
  menu.Items.Add(new UI.Separator{Background=line,Height=1,Margin=new W.Thickness(6,4,6,4)});
  Row("打开","\uE8E5",()=>owner.OpenItems(items));
  if(items.Length==1)Row("重命名","\uE8AC",()=>owner.RenameItem(path));
  Row("打开当前文件夹","\uE8B7",()=>Program.Open(folder));
  Row("打开所在位置","\uE8DA",()=>Process.Start("explorer.exe","/select,\""+path+"\""));
  Row("属性","\uE946",()=>Shell("properties"));
  menu.Items.Add(new UI.Separator{Background=line,Height=1,Margin=new W.Thickness(6,4,6,4)});
  Row("显示更多选项","\uE712",()=>Shell(null));
  }
  var filter=new EscapeFilter();
  Application.AddMessageFilter(filter);
  menu.Closed+=(_,_)=>{Application.RemoveMessageFilter(filter);if(active==menu)active=null;};
  menu.IsOpen=true;
 }
}
