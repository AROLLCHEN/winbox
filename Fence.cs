using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
namespace WinBox;
class Fence:Form { [DllImport("user32")] static extern bool SetWindowPos(nint h,nint z,int x,int y,int w,int height,int flags);

 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct Info{
 public nint icon; public int index; public uint attrs;
 [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string name;
 [MarshalAs(UnmanagedType.ByValTStr,SizeConst=80)] public string type;
 }
 [DllImport("shell32",CharSet=CharSet.Unicode)] static extern nint SHGetFileInfo(string path,uint attr,out Info info,uint size,uint flags);
 [DllImport("user32")] static extern bool DestroyIcon(nint icon);
 readonly Layout b;


 readonly List<Icon> icons=[];
 List<string> paths=[];
 readonly ToolTip tip=new();
 readonly ContextMenuStrip menu;
 readonly Font heading=new("Microsoft YaHei UI",11,FontStyle.Bold);
 readonly Font small=new("Segoe UI",9,FontStyle.Bold);
 readonly Font symbol=new("Segoe Fluent Icons",11);
 bool dark,over;
 int scroll,mode,pressed=-1;
 Point start,mouse=new(-1,-1);
 Rectangle initial;
 const int Header=52;
 int Columns=>Math.Max(2,(Width-24)/82);
 int Rows=>(paths.Count+Columns-1)/Columns;
 int Step=>Math.Clamp((Height-64)/Math.Max(1,(Height-64)/76),76,88);
 int Page=>Math.Max(1,(Height-64)/Step);
 int Max=>Math.Max(0,Rows-Page);
 int Cell=>(Width-22)/Columns;
 int LeftPad=>(Width-Cell*Columns)/2;
 Rectangle Tile(int i)=>new(LeftPad+i%Columns*Cell,Header+(i/Columns-scroll)*Step,Cell,Step);
 int Hit(Point p){
  if(p.Y<Header||p.X<LeftPad||p.X>=LeftPad+Columns*Cell||p.Y>=Header+Page*Step)return -1;
  int i=((p.Y-Header)/Step+scroll)*Columns+(p.X-LeftPad)/Cell;
  return i<paths.Count?i:-1;
 }
 public Fence(Layout model){
  b=model;FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;
  StartPosition=FormStartPosition.Manual;Bounds=new(b.X,b.Y,b.W,b.H);
  Font=new Font("Microsoft YaHei UI",9);DoubleBuffered=true;ResizeRedraw=true;
  menu=Program.Menu(b);AllowDrop=true;
  DragEnter+=(_,e)=>{if(b.Folder==null&&e.Data?.GetDataPresent(DataFormats.FileDrop)==true){e.Effect=e.AllowedEffect&DragDropEffects.Link;over=true;Invalidate();}};
  DragLeave+=(_,_)=>{over=false;Invalidate();};
  DragDrop+=(_,e)=>{over=false;Invalidate();if(b.Folder==null&&e.Data?.GetData(DataFormats.FileDrop) is string[] files)Program.Pin(files,b);};
  FormClosed+=(_,_)=>{foreach(var i in icons)i.Dispose();menu.Dispose();heading.Dispose();small.Dispose();symbol.Dispose();tip.Dispose();};
  UpdateTitle();
 }
 public void Theme(bool value){dark=value;Invalidate();}
 public void UpdateTitle(){Text="WinBox · "+b.Name;Invalidate();}
 protected override bool ShowWithoutActivation=>true;
 protected override CreateParams CreateParams{get{var cp=base.CreateParams;cp.ExStyle|=0x08000080;return cp;}}
 [DllImport("user32")] static extern nint GetForegroundWindow();
 [DllImport("user32")] static extern nint GetShellWindow();
 [DllImport("user32")] static extern bool ShowWindow(nint h,int command);
 static bool desktopActive;
 public static void CheckDesktop(List<Fence> boxes){
  var fg=GetForegroundWindow();
  if(fg==0)return;
  bool active=fg==GetShellWindow()||(desktopActive&&boxes.Any(w=>w.Handle==fg));
  if(active==desktopActive)return;
  desktopActive=active;
  foreach(var box in boxes){
   if(box.IsDisposed)continue;
   if(active)ShowWindow(box.Handle,4);
   SetWindowPos(box.Handle,active?-1:-2,0,0,0,0,0x13);
   if(!active)SetWindowPos(box.Handle,1,0,0,0,0,0x13);
  }
  Flyout.RaiseMenus();
 }
 public void Attach()=>Place();
 protected override void OnResize(EventArgs e){
  base.OnResize(e);
  if(WindowState==FormWindowState.Minimized){BeginInvoke(()=>{WindowState=FormWindowState.Normal;Place();});return;}
  if(Width<40||Height<40)return;
  Shape();
  if(paths!=null)scroll=Math.Min(scroll,Max);
 }
 public void Shape(){
  using var outline=Glass.Round(ClientRectangle,b.Radius);Region=new Region(outline);Invalidate();
 }
 void Place(){
  var a=Screen.FromRectangle(new Rectangle(b.X,b.Y,b.W,b.H)).WorkingArea;
  b.W=Math.Clamp(b.W,260,a.Width);b.H=Math.Clamp(b.H,152,a.Height);
  b.X=Math.Clamp(b.X,a.Left,a.Right-b.W);b.Y=Math.Clamp(b.Y,a.Top,a.Bottom-b.H);
  SetWindowPos(Handle,desktopActive?-1:1,b.X,b.Y,b.W,b.Closed?Header:b.H,0x30);Invalidate();
 }
 bool loading,unavailable;
 public void ResetView(){scroll=0;unavailable=false;Fill([]);Invalidate();}
 public async void RefreshFolder(string path){
  if(loading)return;
  loading=true;
  try{
   var files=await Task.Run(()=>new DirectoryInfo(path).EnumerateFileSystemInfos()
    .Where(x=>(x.Attributes&(FileAttributes.Hidden|FileAttributes.System))==0)
    .OrderByDescending(x=>x is DirectoryInfo).ThenBy(x=>x.Name).Select(x=>x.FullName).ToList());
   if(IsDisposed||path!=b.Folder)return;
   if(unavailable){unavailable=false;Invalidate();}
   Fill(files);
  }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){
   if(!IsDisposed&&path==b.Folder){unavailable=true;Fill([]);Invalidate();}
  }finally{loading=false;}
 }
 public void Fill(List<string> next){
  if(paths.SequenceEqual(next))return;
  foreach(var icon in icons)icon.Dispose();icons.Clear();paths=next;
  foreach(var p in next){
   SHGetFileInfo(p,0,out var info,(uint)Marshal.SizeOf<Info>(),0x100);
   icons.Add(info.icon==0?(Icon)SystemIcons.Application.Clone():(Icon)Icon.FromHandle(info.icon).Clone());
   if(info.icon!=0)DestroyIcon(info.icon);
  }
  scroll=Math.Min(scroll,Max);Invalidate();
 }
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
  Glass.Paint(g,Bounds,dark);
  void LabelText(Graphics canvas,string s,Font font,Rectangle rect,Color color,bool left=false){
   if(Program.Transparency>=60){
    var p=new Point(Left+rect.Left+rect.Width/2,Top+rect.Top+rect.Height/2);
    if(Glass.IsBright(p) is bool bright)color=bright?Color.FromArgb(12,20,32):Color.White;
   }
   Glass.Text(canvas,s,font,rect,color,left);
  }
  Color ink=dark?Color.White:Color.FromArgb(26,39,57);
  Color muted=dark?Color.FromArgb(216,228,242):Color.FromArgb(74,91,110);
  Color wash=Color.FromArgb(dark?32:20,ink);
  using var edge=new Pen(Color.FromArgb(over?230:84,Color.White),over?3:1);
  using var outline=Glass.Round(new(0,0,Width-1,Height-1),b.Radius);g.DrawPath(edge,outline);
  string caption=b.Folder==null?b.Name:b.Name+"  ·  "+(Path.GetFileName(b.Folder) is {Length:>0} namePart?namePart:b.Folder);
  int w=Math.Min(Width-170,TextRenderer.MeasureText(caption,heading).Width);
  LabelText(g,caption,heading,new(19,0,w,Header),ink,true);
  Glass.Pill(g,new(25+w,15,32,22),11,wash);
  LabelText(g,paths.Count.ToString(),small,new(25+w,15,32,22),muted);
  void Button(int x,string glyph){
   Rectangle r=new(x,10,32,32);
   if(r.Contains(mouse))Glass.Pill(g,r,10,wash);
   LabelText(g,glyph,symbol,r,ink);
  }
  Button(Width-82,"\uE712");Button(Width-45,b.Closed?"\uE70D":"\uE70E");
  if(b.Closed)return;
  if(paths.Count==0){
   int y=Header+(Height-Header)/2;
   LabelText(g,"\uE8B7",symbol,new(0,y-32,Width,26),muted);
   LabelText(g,b.Folder==null?"拖入桌面图标":unavailable?"无法访问映射目录":"文件夹为空",Font,new(0,y-3,Width,24),muted);
  }
  for(int i=scroll*Columns;i<Math.Min(paths.Count,(scroll+Page)*Columns);i++){
   var r=Tile(i);
   if(r.Contains(mouse))Glass.Pill(g,Rectangle.Inflate(r,-2,-2),12,wash);
   int y=r.Y+(r.Height-58)/2;
   g.DrawIcon(icons[i],new Rectangle(r.X+(Cell-32)/2,y,32,32));
   string name=Path.GetFileName(paths[i]);
   if(name.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)||name.EndsWith(".url",StringComparison.OrdinalIgnoreCase))name=Path.GetFileNameWithoutExtension(name);
   LabelText(g,name,Font,new(r.X+3,y+37,Cell-6,21),ink);
  }
  if(Max>0){
   int track=Height-Header-22,len=Math.Max(15,track*Page/Rows);
   Glass.Pill(g,new(Width-9,Header+scroll*(track-len)/Max,4,len),2,Color.FromArgb(120,ink));
  }
  using var pen=new Pen(Color.FromArgb(110,ink),1.5f);
  for(int d=5;d<=10;d+=5)g.DrawLine(pen,Width-10-d,Height-10,Width-10,Height-10-d);
 }
 void Fold(){b.Closed=!b.Closed;Place();Program.Save();}
 protected override void OnMouseWheel(MouseEventArgs e){scroll=Math.Clamp(scroll-Math.Sign(e.Delta),0,Max);Invalidate();}
 protected override void OnMouseLeave(EventArgs e){mouse=new(-1,-1);tip.SetToolTip(this,null);Invalidate();}
 protected override void OnMouseDown(MouseEventArgs e){

  if(e.Button!=MouseButtons.Left)return;
  start=Cursor.Position;initial=Bounds;pressed=Hit(e.Location);
  if(e.Y<Header){
   if(e.X>=Width-49){Fold();return;}
   if(e.X>=Width-86){menu.Show(this,new Point(Width-85,45));return;}
   if(e.Clicks==2){Fold();return;}
   mode=1;
  }else if(e.X>Width-24&&e.Y>Height-24)mode=2;
  else if(e.X>Width-13&&Max>0)mode=3;
  else if(pressed>=0&&e.Clicks==2){Program.Open(paths[pressed]);pressed=-1;}
 }
 protected override void OnMouseUp(MouseEventArgs e){
  if(e.Button==MouseButtons.Right){
   int hit=Hit(e.Location);
   if(hit<0)menu.Show(Cursor.Position);
   else{
    tip.Hide(this);
    var point=PointToScreen(e.Location);
    if(Program.ModernMenu&&!ModifierKeys.HasFlag(Keys.Shift))CompactMenu.Show(this,paths[hit],point);
    else new ShellMenu().Show(this,paths[hit],point);
    Program.Scan();
   }
   return;
  }
  if(mode!=0)Program.Save();
  mode=0;pressed=-1;
 }
 protected override void OnMouseMove(MouseEventArgs e){
  int old=Hit(mouse);mouse=e.Location;int index=Hit(mouse);
  if(old!=index)tip.SetToolTip(this,index<0?null:Path.GetFileName(paths[index]));
  Cursor=e.Y<Header?(e.X>Width-86?Cursors.Hand:Cursors.SizeAll):e.X>Width-24&&e.Y>Height-24?Cursors.SizeNWSE:index>=0?Cursors.Hand:Cursors.Default;
  Invalidate();
  if(e.Button!=MouseButtons.Left)return;
  int dx=Cursor.Position.X-start.X,dy=Cursor.Position.Y-start.Y;
  if(mode is 1 or 2){
   var r=initial;
   if(mode==1)r.Offset(dx,dy);
   else r.Size=new Size(Math.Clamp(initial.Width+dx,260,Math.Max(260,Screen.FromRectangle(initial).WorkingArea.Right-initial.Left)),Math.Clamp(initial.Height+dy,152,Math.Max(152,Screen.FromRectangle(initial).WorkingArea.Bottom-initial.Top)));
   r=Program.Align(this,r,mode==2);
   if(mode==1){b.X=r.X;b.Y=r.Y;}
   else{b.W=r.Width;b.H=r.Height;}
   Place();
  }
  else if(mode==3)scroll=Math.Clamp((e.Y-Header)*Rows/(Height-Header-22)-Page/2,0,Max);
  else if(pressed>=0&&pressed<paths.Count&&Math.Abs(dx)+Math.Abs(dy)>6){
   string path=paths[pressed];pressed=-1;
   DoDragDrop(new DataObject(DataFormats.FileDrop,new[]{path}),DragDropEffects.Link|DragDropEffects.Copy);
  }
 }
}
