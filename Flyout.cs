using System.Drawing.Drawing2D;
namespace WinBox;
class Flyout:ToolStripRenderer {
 [System.Runtime.InteropServices.DllImport("user32")]
 static extern bool SetWindowPos(nint h,nint after,int x,int y,int width,int height,uint flags);
 static readonly List<ToolStripDropDown> stack=[];
 public static void RaiseMenus(){
  foreach(var popup in stack.ToArray()){
   if(!popup.IsDisposed&&popup.Visible&&popup.IsHandleCreated)
    SetWindowPos(popup.Handle,-1,0,0,0,0,0x213);
  }
 }
 static void Track(ToolStripDropDown popup){
  popup.Opened+=(_,_)=>{
   stack.Remove(popup);stack.Add(popup);
   RaiseMenus();popup.BeginInvoke(RaiseMenus);
  };
  popup.Closed+=(_,_)=>stack.Remove(popup);
  popup.Disposed+=(_,_)=>stack.Remove(popup);
 }
 static readonly Font glyph=Dpi.Font("Segoe Fluent Icons",11,96);
 static readonly Font label=Dpi.Font("Microsoft YaHei UI",10,96);
 int dpi=96;
 public static void Style(ToolStripDropDownMenu menu){
  Track(menu);
  menu.AutoSize=false;menu.ShowImageMargin=false;menu.Renderer=new Flyout();
  foreach(ToolStripItem item in menu.Items){
   item.AutoSize=false;
   if(item is ToolStripMenuItem {HasDropDownItems:true} sub)Style((ToolStripDropDownMenu)sub.DropDown);
  }
  menu.Opening+=(_,_)=>{
   var point=menu is ContextMenuStrip {SourceControl:Fence owner}
    ?owner.PointToScreen(Point.Empty):menu.OwnerItem?.Owner?.PointToScreen(Point.Empty)??Cursor.Position;
   ResizeFor(menu,Dpi.At(point),Screen.FromPoint(point).WorkingArea.Height);
  };
  ResizeFor(menu,menu.DeviceDpi,Screen.PrimaryScreen!.WorkingArea.Height);
 }
 public static void ResizeFor(ToolStripDropDownMenu menu,int dpi,int available){
  if(menu.Renderer is not Flyout renderer)return;
  renderer.dpi=dpi;
  int P(int n)=>Dpi.Px(n,dpi);
  menu.SuspendLayout();
  menu.Padding=new Padding(P(6));
  int height=menu.Padding.Vertical;
  foreach(ToolStripItem item in menu.Items){
   int h=P(item is ToolStripControlHost?58:39);
   item.Size=new Size(P(196),h);
   if(item is ToolStripControlHost {Control:PercentSlider slider})slider.MenuDpi=dpi;
   height+=h;
  }
  menu.Size=new Size(P(196)+menu.Padding.Horizontal,Math.Min(height,available));
  menu.ResumeLayout(true);
  using var outline=Glass.Round(menu.ClientRectangle,P(12));menu.Region=new Region(outline);
 }
 public static Color Ink=>Program.Dark?Color.WhiteSmoke:Color.FromArgb(31,43,56);
 public static Color Surface=>Program.Current.End;
 protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)=>e.Graphics.Clear(Surface);
 protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e){
  e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
  using var p=Glass.Round(new(0,0,e.ToolStrip.Width-1,e.ToolStrip.Height-1),Dpi.Px(12,dpi));
  using var pen=new Pen(Color.FromArgb(48,Ink));e.Graphics.DrawPath(pen,p);
 }
 protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
  var g=e.Graphics;var item=e.Item;g.SmoothingMode=SmoothingMode.AntiAlias;
  var state=g.Save();
  float scale=dpi/96f;
  g.ScaleTransform(scale,scale);
  int width=(int)Math.Round(item.Width/scale),height=(int)Math.Round(item.Height/scale);
  if(item.Selected||item.Pressed)Glass.Pill(g,new(0,1,width,height-2),8,Color.FromArgb(30,Ink));
  string icon=item.Text switch{
   "GPU 加速"=>"\uE7F4",
   "查看"=>"\uE890","详细信息"=>"\uE8FD","图标"=>"\uE80A","开机启动"=>"\uE7E8",
   "设置"=>"\uE713","图标右键菜单"=>"\uE8FD","Windows 11 风格"=>"\uECA5","系统原生菜单"=>"\uE8BC",
   "打开"=>"\uE8E5","打开所在位置"=>"\uE8DA","复制文件地址"=>"\uE71B","属性"=>"\uE946","显示更多选项"=>"\uE712",
   "打开当前文件夹"=>"\uE8B7","液态玻璃"=>"\uE81E","分区配色"=>"\uE790","新建分区"=>"\uE710","重命名分区"=>"\uE8AC","打开桌面文件夹"=>"\uE8B7","退出 WinBox"=>"\uE7E8",
   "删除盒子"=>"\uE74D","映射文件夹"=>"\uE8B7","选择文件夹"=>"\uE8E5","打开映射目录"=>"\uE8DA","解除映射"=>"\uE71B",
   "动态对齐"=>"\uE809","隐藏桌面图标"=>"\uED1A","显示桌面图标"=>"\uE7B3",_=>""};
  if(item is ToolStripMenuItem {Checked:true})Glass.Text(g,"\uE73E",glyph,new(width-32,0,28,height),Ink);
  if(item.Tag is Palette palette){
   using var swatch=new LinearGradientBrush(new Rectangle(11,10,20,20),palette.Start,palette.End,65f);
   using var border=new Pen(Color.FromArgb(85,Ink));
   g.FillEllipse(swatch,11,10,19,19);g.DrawEllipse(border,11,10,19,19);
   if(palette==Program.Current)Glass.Text(g,"\uE73E",glyph,new(width-32,0,28,height),Ink);
  }
  var textColor=item.Enabled?Ink:SystemColors.GrayText;
  Glass.Text(g,icon,glyph,new(4,0,34,height),textColor);
  Glass.Text(g,item.Text??"",label,new(43,0,width-72,height),textColor,true);
  if(item is ToolStripMenuItem {HasDropDownItems:true})Glass.Text(g,"\uE76C",glyph,new(width-32,0,28,height),Ink);
  g.Restore(state);
 }
 protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){}
 protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e){}
}
