using System.Drawing.Drawing2D;
namespace WinBox;

// Layout units are 96-DPI logical pixels. Keep drawing and hit testing together.
static class Style {
 public const int Header=52,Button=32,ToolbarInset=12,Row=32,ColumnBar=30;
 public const int MenuWidth=196,MenuRow=39,MenuPad=6,SliderHeight=58;
 public const int SearchWidth=332,ViewWidth=424;
 public static Color Ink(bool bright)=>bright?Color.FromArgb(12,20,32):Color.White;
 public static Color Accent(bool dark)=>dark?Color.FromArgb(100,184,255):Color.FromArgb(0,106,219);
 public static Color Destructive(bool dark)=>dark?Color.FromArgb(255,110,101):Color.FromArgb(204,44,41);
 public static Color Panel(bool dark)=>dark?Color.FromArgb(39,40,44):Color.FromArgb(249,250,252);

 public static void Folder(Graphics g,Rectangle rect){
  var state=g.Save();
  g.TranslateTransform(rect.X,rect.Y);g.ScaleTransform(rect.Width/32f,rect.Height/32f);
  using var back=new GraphicsPath();
  back.AddArc(1,4,6,6,180,90);
  back.AddLine(4,4,12,4);back.AddLine(12,4,16,7);back.AddLine(16,7,28,7);
  back.AddArc(25,7,6,6,270,90);back.AddLine(31,10,31,22);
  back.AddLine(31,22,1,22);back.CloseFigure();
  using var baseBrush=new LinearGradientBrush(new Rectangle(0,3,32,20),Color.FromArgb(63,167,230),Color.FromArgb(6,99,189),90f);
  g.FillPath(baseBrush,back);
  Glass.Pill(g,new(3,9,26,14),2,Color.FromArgb(213,244,255));
  using var face=Glass.Round(new(1,11,30,17),3);
  using var fill=new LinearGradientBrush(new Rectangle(0,10,32,19),Color.FromArgb(130,222,255),Color.FromArgb(33,155,238),90f);
  using var rim=new Pen(Color.FromArgb(95,17,94,163),.65f);
  g.FillPath(fill,face);g.DrawPath(rim,face);
  g.Restore(state);
 }
}

partial class Fence {
 enum ActionButton { None,Folder,Back,View,Search,Menu,Fold,Clear }
 Font captionFont=Dpi.Font("Microsoft YaHei UI",8.25f,96);
 Font columnFont=Dpi.Font("Microsoft YaHei UI",8.5f,96);
 int ButtonCount=>b.Closed||search!=null?2:Width>=Px(Style.ViewWidth)?4:Width>=Px(Style.SearchWidth)?3:2;
 int ToolbarLeft=>Width-Px(Style.ToolbarInset+Style.Button*ButtonCount);
 Rectangle ActionRect(ActionButton action)=>action switch{
  ActionButton.Back or ActionButton.Folder=>ButtonRect(Px(12)),
  ActionButton.Clear=>ButtonRect(SearchField.Right-Px(32)),
  _=>ButtonRect(Width-Px(Style.ToolbarInset+Style.Button*((int)ActionButton.Fold-(int)action+1)))
 };
 ActionButton ActionAt(Point p){
  if(p.Y<0||p.Y>=Header)return ActionButton.None;
  if(search!=null&&ActionRect(ActionButton.Clear).Contains(p))return ActionButton.Clear;
  if(search==null&&ActionRect(ActionButton.Folder).Contains(p))
   return history.Count>0?ActionButton.Back:ActionButton.Folder;
  for(int i=0;i<ButtonCount;i++){
   var action=ActionButton.Fold-i;
   if(ActionRect(action).Contains(p))return action;
  }
  return ActionButton.None;
 }
 string? Hint(Point p,int index){
  if(index>=0)return Path.GetFileName(paths[index]);
  return ActionAt(p) switch{
   ActionButton.Back=>"返回上一级  (Alt + ←)",
   ActionButton.Folder=>"打开当前文件夹  (Ctrl + Enter)",
   ActionButton.Search=>"在此盒子中查找  (Ctrl + F)",
   ActionButton.View=>b.Details?"图标视图  (Ctrl + 1)":"详细信息  (Ctrl + 2)",
   ActionButton.Menu=>"更多操作",
   ActionButton.Fold=>b.Closed?"展开":"折叠",
   ActionButton.Clear=>"结束查找  (Esc)",
   _=>p.Y>=0&&p.Y<Header?b.Name+(current==null?"":Environment.NewLine+current):null
  };
 }
 void DrawHeader(Graphics g,Color ink,bool bright){
  var hot=ActionAt(mouse);
  void Glyph(ActionButton action,string code){
   var r=ActionRect(action);
   if(hot==action)Glass.Pill(g,Rectangle.Inflate(r,-Px(1),-Px(2)),Px(14),Color.FromArgb(bright?26:40,ink));
   Glass.Text(g,code,symbol,r,ink);
  }
  if(Width>=Px(210)){
   var pill=new Rectangle(ToolbarLeft-Px(2),Px(10),Width-ToolbarLeft-Px(10),Px(32));
   Glass.Pill(g,pill,Px(16),Color.FromArgb(bright?106:52,bright?Color.White:Color.Black));
   using var edge=Glass.Round(pill,Px(16));
   using var stroke=new Pen(Color.FromArgb(bright?21:42,ink));
   g.DrawPath(stroke,edge);
  }
  Glyph(ActionButton.Fold,b.Closed?"\uE70D":"\uE70E");
  Glyph(ActionButton.Menu,"\uE712");
  if(search!=null){
   var field=SearchField;
   Glass.Pill(g,field,Px(16),Style.Panel(!bright));
   Glass.Text(g,"\uE721",symbol,new(field.Left,field.Top,Px(32),field.Height),Style.Accent(!bright));
   Glass.Text(g,"\uE894",symbol,ActionRect(ActionButton.Clear),Style.Ink(bright));
   return;
  }
  if(ButtonCount>=3)Glyph(ActionButton.Search,"\uE721");
  if(ButtonCount>=4)Glyph(ActionButton.View,b.Details?"\uE80A":"\uE8FD");
  if(history.Count>0)Glyph(ActionButton.Back,"\uE72B");
  else Style.Folder(g,new(Px(16),Px(12),Px(28),Px(28)));
  int x=Px(52),available=ToolbarLeft-x-Px(10);
  string count=paths.Count.ToString();
  int chip=Math.Max(Px(24),(int)Math.Ceiling(g.MeasureString(count,small).Width)+Px(10));
  bool badge=available>=chip+Px(78);
  int titleWidth=Math.Max(1,available-(badge?chip+Px(6):0));
  bool twoLines=current!=null&&!b.Closed;
  string folder=Path.GetFileName(Path.TrimEndingDirectorySeparator(current??""));
  if(folder.Length==0)folder=current??"";
  string title=history.Count>0?folder:b.Name;
  string subtitle=history.Count>0?b.Name:folder;
  if(title==subtitle)twoLines=false;
  var text=new Rectangle(x,twoLines?Px(5):0,titleWidth,twoLines?Px(24):Header);
  Glass.Text(g,title,heading,text,ink,true,contrast:true);
  if(twoLines)Glass.Text(g,subtitle,captionFont,new(x,Px(26),Math.Max(1,available),Px(19)),Color.FromArgb(bright?183:205,ink),true,contrast:true);
  if(badge){
   int end=x+Math.Min((int)Math.Ceiling(g.MeasureString(title,heading).Width),titleWidth);
   var badgeRect=new Rectangle(end+Px(5),text.Y+(text.Height-Px(18))/2,chip,Px(18));
   Glass.Pill(g,badgeRect,Px(9),Color.FromArgb(bright?19:33,ink));
   Glass.Text(g,count,small,badgeRect,Color.FromArgb(218,ink));
  }
 }
}
