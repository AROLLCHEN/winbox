using System.Runtime.InteropServices;
namespace WinBox;

record Palette(string Name,bool Dark,int Top,int Bottom){
 public Color Start=>Color.FromArgb(Top>>16,Top>>8&255,Top&255);
 public Color End=>Color.FromArgb(Bottom>>16,Bottom>>8&255,Bottom&255);
 public static readonly Palette[] All=[
  new("雾白",false,0xffffff,0xe9f1fc),
  new("石墨灰",true,0x182030,0x131923),
  new("海盐蓝",false,0xe0f6ff,0x9ac8fa),
  new("薄荷绿",false,0xe2fff4,0x9cdac9),
  new("杏仁奶",false,0xfff5e6,0xebcbab),
  new("樱花粉",false,0xffe9f2,0xf3bcd4),
  new("暮光紫",true,0x503c77,0x211c40),
  new("深海蓝",true,0x174971,0x071e39),
  new("松林绿",true,0x25594d,0x0e2928),
  new("黑曜石",true,0x202020,0x050505)
 ];
}

class PercentSlider:Control {
 readonly Func<int> read;
 readonly Action<int> write;
 readonly int max;
 public PercentSlider(string label,Func<int> read,Action<int> write,int max){
  this.max=max;
  this.read=read;this.write=write;
  DoubleBuffered=true;TabStop=true;Cursor=Cursors.Hand;

  AccessibleName=label;
 }
 static readonly Font labelFont=Dpi.Font("Microsoft YaHei UI",10,96);
 internal int MenuDpi=96;
 int Pad=>Dpi.Px(16,MenuDpi);
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
  g.Clear(Flyout.Surface);
  var ink=Flyout.Ink;
  int t=read();
  float scale=MenuDpi/96f;
  int width=(int)Math.Round(Width/scale);
  g.ScaleTransform(scale,scale);
  Glass.Text(g,AccessibleName!,labelFont,new(16,1,120,28),ink,true);
  Glass.Text(g,t+(max==100?"%":" px"),labelFont,new(width-60,1,52,28),ink);
  int x=16+(width-32)*t/max;
  Glass.Pill(g,new(16,37,width-32,4),2,Color.FromArgb(48,ink));
  if(x-16>=4)Glass.Pill(g,new(16,37,x-16,4),2,Style.Accent(Program.Dark));
  using var shadow=new SolidBrush(Color.FromArgb(44,Color.Black));
  using var brush=new SolidBrush(Color.White);
  using var rim=new Pen(Focused?Style.Accent(Program.Dark):Color.FromArgb(48,Color.Black),Focused?1.6f:1f);
  g.FillEllipse(shadow,x-8,32,16,16);
  g.FillEllipse(brush,x-7,32,14,14);
  g.DrawEllipse(rim,x-7,32,14,14);
 }
 void Change(int value){
  value=Math.Clamp(value,0,max);
  if(read()==value)return;
  write(value);Invalidate();
 }
 void Slide(int x)=>Change((int)Math.Round((x-Pad)*(double)max/Math.Max(1,Width-2*Pad)));
 protected override void OnMouseDown(MouseEventArgs e){if(e.Button==MouseButtons.Left){Focus();Capture=true;Slide(e.X);}}
 protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
 protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
 protected override void OnMouseMove(MouseEventArgs e){if(Capture&&e.Button==MouseButtons.Left)Slide(e.X);}
 protected override void OnMouseUp(MouseEventArgs e){Capture=false;Program.Save();}
 protected override void OnMouseWheel(MouseEventArgs e){Change(read()+Math.Sign(e.Delta));Program.Save();}
 protected override bool IsInputKey(Keys key)=>key is Keys.Left or Keys.Right||base.IsInputKey(key);
 protected override void OnKeyDown(KeyEventArgs e){
  if(e.KeyCode is Keys.Left or Keys.Right){Change(read()+(e.KeyCode==Keys.Right?1:-1));Program.Save();}
 }
}

static class DesktopIcons {
 delegate bool Callback(nint window,nint data);
 [DllImport("user32")] static extern bool EnumWindows(Callback callback,nint data);
 [DllImport("user32",CharSet=CharSet.Unicode)] static extern nint FindWindowEx(nint parent,nint after,string cls,string? text);
 [DllImport("user32")] static extern bool IsWindowVisible(nint window);
 [DllImport("user32")] static extern nint SendMessageTimeoutW(nint window,uint message,nint command,nint data,uint flags,uint timeout,out nint result);
 static (nint view,nint list) Find(){
  nint view=0,list=0;
  EnumWindows((h,_)=>{
   view=FindWindowEx(h,0,"SHELLDLL_DefView",null);
   if(view!=0)list=FindWindowEx(view,0,"SysListView32","FolderView");
   return list==0;
  },0);
  return (view,list);
 }
 static bool changed;
 public static bool? Hidden{
  get{var list=Find().list;return list==0?null:!IsWindowVisible(list);}
 }
 public static bool Set(bool hide){
  var (view,list)=Find();
  if(list==0)return false;
  if(IsWindowVisible(list)==hide){
   // Explorer's View > Show desktop icons command.
   if(SendMessageTimeoutW(view,0x111,0x7402,0,2,1200,out _)==0)return false;
   if(IsWindowVisible(list)==hide)return false;
  }
  changed=hide;
  return true;
 }
 public static void Restore(){if(changed&&Hidden==true)Set(false);}
}
