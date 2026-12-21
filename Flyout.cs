using System.Drawing.Drawing2D;
namespace WinBox;
class Flyout:ToolStripRenderer {
 static readonly Font glyph=new("Segoe Fluent Icons",11);
 static readonly Font label=new("Microsoft YaHei UI",10);
 public static void Style(ToolStripDropDownMenu menu){
  menu.AutoSize=false;menu.ShowImageMargin=false;menu.Padding=new Padding(6);menu.Renderer=new Flyout();
  
  menu.SizeChanged+=(_,_)=>{
   if(menu.Width<26||menu.Height<26)return;
   using var p=Glass.Round(menu.ClientRectangle,12);menu.Region=new Region(p);
  };
  menu.Size=new Size(208,menu.Items.Count*39+12);
  foreach(ToolStripItem item in menu.Items){
   item.AutoSize=false;item.Size=new Size(196,39);
   if(item is ToolStripMenuItem {HasDropDownItems:true} sub)Style((ToolStripDropDownMenu)sub.DropDown);
  }
 }
 static Color Ink=>Program.Dark?Color.WhiteSmoke:Color.FromArgb(31,43,56);
 protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)=>e.Graphics.Clear(Program.Dark?Color.FromArgb(38,46,60):Color.FromArgb(247,249,253));
 protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e){
  e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
  using var p=Glass.Round(new(0,0,e.ToolStrip.Width-1,e.ToolStrip.Height-1),12);
  using var pen=new Pen(Color.FromArgb(48,Ink));e.Graphics.DrawPath(pen,p);
 }
 protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
  var g=e.Graphics;var item=e.Item;g.SmoothingMode=SmoothingMode.AntiAlias;
  if(item.Selected||item.Pressed)Glass.Pill(g,new(0,1,item.Width,item.Height-2),8,Color.FromArgb(30,Ink));
  string icon=item.Text switch{
   "分区配色"=>"\uE790","新建分区"=>"\uE710","重命名分区"=>"\uE8AC","打开桌面文件夹"=>"\uE8B7","退出 WinBox"=>"\uE7E8",
   _=>((item.Text=="石墨灰")==Program.Dark)?"\uE73E":"\uEA3A"};
  Glass.Text(g,icon,glyph,new(4,0,34,item.Height),Ink);
  Glass.Text(g,item.Text??"",label,new(43,0,item.Width-72,item.Height),Ink,true);
  if(item is ToolStripMenuItem {HasDropDownItems:true})Glass.Text(g,"\uE76C",glyph,new(item.Width-32,0,28,item.Height),Ink);
 }
 protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){}
 protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e){}
}

