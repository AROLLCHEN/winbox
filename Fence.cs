using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
namespace WinBox;
partial class Fence:Form { [DllImport("user32")] static extern bool SetWindowPos(nint h,nint z,int x,int y,int w,int height,int flags);

 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct Info{
 public nint icon; public int index; public uint attrs;
 [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string name;
 [MarshalAs(UnmanagedType.ByValTStr,SizeConst=80)] public string type;
 }
 [DllImport("shell32",CharSet=CharSet.Unicode)] static extern nint SHGetFileInfo(string path,uint attr,out Info info,uint size,uint flags);
 [DllImport("user32")] static extern bool DestroyIcon(nint icon);
 readonly Layout b;
 readonly LiquidGlass lens=new();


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
 Edge resizing;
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
  return i<paths.Count&&Rectangle.Inflate(Tile(i),-5,-5).Contains(p)?i:-1;
 }
 public Fence(Layout model){
  b=model;FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;
  StartPosition=FormStartPosition.Manual;Bounds=new(b.X,b.Y,b.W,b.H);
  Font=new Font("Microsoft YaHei UI",9);DoubleBuffered=true;ResizeRedraw=true;
  menu=Program.Menu(b);AllowDrop=true;
  DragEnter+=DragFeedback;DragOver+=DragFeedback;DragDrop+=DropFiles;
  DragLeave+=(_,_)=>{over=false;Invalidate();};
  FormClosed+=(_,_)=>{lens.Dispose();if(front==this)front=null;foreach(var i in icons)i.Dispose();menu.Dispose();heading.Dispose();small.Dispose();symbol.Dispose();tip.Dispose();};
  UpdateTitle();
 }
 public void Theme(bool value){dark=value;Invalidate();}
 public void UpdateTitle(){Text="WinBox · "+b.Name;Invalidate();}
 protected override bool ShowWithoutActivation=>true;
 protected override CreateParams CreateParams{get{var cp=base.CreateParams;cp.ExStyle|=0x80;return cp;}}
 [DllImport("user32")] static extern nint GetForegroundWindow();
 [DllImport("user32")] static extern nint GetShellWindow();
 [DllImport("user32")] static extern bool ShowWindow(nint h,int command);
 static bool desktopActive;
 static Fence? front;
 bool lifting;
 void Lift(){
  lifting=true;front=this;
  SetWindowPos(Handle,-1,0,0,0,0,0x213);
 }
 void ReleaseLift(){
  if(!lifting)return;
  lifting=false;
  if(!desktopActive)SetWindowPos(Handle,-2,0,0,0,0,0x213);
 }
 protected override void OnMouseCaptureChanged(EventArgs e){
  base.OnMouseCaptureChanged(e);
  if(!Capture&&lifting){
   ReleaseLift();mode=0;Program.Save();
  }
 }
 public static void CheckDesktop(List<Fence> boxes){
  var fg=GetForegroundWindow();
  if(fg==0)return;
  bool active=fg==GetShellWindow()||(desktopActive&&boxes.Any(w=>w.Handle==fg));
  if(active==desktopActive)return;
  desktopActive=active;
  foreach(var box in boxes.OrderBy(w=>w==front?active?1:-1:0)){
   if(box.IsDisposed||box.lifting)continue;
   if(active)ShowWindow(box.Handle,4);
   SetWindowPos(box.Handle,active?-1:-2,0,0,0,0,0x13);
   if(!active)SetWindowPos(box.Handle,1,0,0,0,0,0x13);
  }
  Flyout.RaiseMenus();
 }
 public void Present(){
  front=this;Activate();
  SetWindowPos(Handle,desktopActive?-1:0,0,0,0,0,0x13);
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
  SetWindowPos(Handle,desktopActive||lifting?-1:front==this?0:1,b.X,b.Y,b.W,b.Closed?Header:b.H,0x30);Invalidate();
 }
 bool loading,unavailable;
 public void ResetView(){history.Clear();offsets.Clear();pendingScroll=0;ClearItems();scroll=0;unavailable=false;Fill([]);Invalidate();}
 public async void RefreshFolder(string path){
  if(loading)return;
  loading=true;
  try{
   var files=await Task.Run(()=>new DirectoryInfo(path).EnumerateFileSystemInfos()
    .Where(x=>(x.Attributes&(FileAttributes.Hidden|FileAttributes.System))==0)
    .OrderByDescending(x=>x is DirectoryInfo).ThenBy(x=>x.Name).Select(x=>x.FullName).ToList());
   if(IsDisposed||path!=current)return;
   if(unavailable){unavailable=false;Invalidate();}
   Fill(files);
  }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){
   if(!IsDisposed&&path==current){unavailable=true;Fill([]);Invalidate();}
  }finally{
   loading=false;
   if(!IsDisposed&&current is string latest&&latest!=path)RefreshFolder(latest);
  }
 }
 public void Fill(List<string> next){
  if(paths.SequenceEqual(next)||editor!=null&&!finishing)return;
  foreach(var icon in icons)icon.Dispose();icons.Clear();paths=next;selected.IntersectWith(paths);pressed=-1;
  foreach(var p in next){
   SHGetFileInfo(p,0,out var info,(uint)Marshal.SizeOf<Info>(),0x100);
   icons.Add(info.icon==0?(Icon)SystemIcons.Application.Clone():(Icon)Icon.FromHandle(info.icon).Clone());
   if(info.icon!=0)DestroyIcon(info.icon);
  }
  scroll=Math.Min(pendingScroll>0?pendingScroll:scroll,Max);pendingScroll=0;Invalidate();
 }
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
  if(Program.Liquid)lens.Paint(g,Bounds,b.Radius,mouse);
  else Glass.Paint(g,Bounds,dark);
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
  int offset=history.Count>0?36:0;
  string caption=current==null?b.Name:b.Name+"  ·  "+(Path.GetFileName(current) is {Length:>0} namePart?namePart:current);
  int w=Math.Min(Width-170-offset,TextRenderer.MeasureText(caption,heading).Width);
  LabelText(g,caption,heading,new(19+offset,0,w,Header),ink,true);
  Glass.Pill(g,new(25+offset+w,15,32,22),11,wash);
  LabelText(g,paths.Count.ToString(),small,new(25+offset+w,15,32,22),muted);
  void Button(int x,string glyph){
   Rectangle r=new(x,10,32,32);
   if(r.Contains(mouse))Glass.Pill(g,r,10,wash);
   LabelText(g,glyph,symbol,r,ink);
  }
  if(offset>0)Button(10,"\uE72B");
  Button(Width-82,"\uE712");Button(Width-45,b.Closed?"\uE70D":"\uE70E");
  if(b.Closed)return;
  if(paths.Count==0){
   int y=Header+(Height-Header)/2;
   LabelText(g,"\uE8B7",symbol,new(0,y-32,Width,26),muted);
   LabelText(g,current==null?"拖入桌面图标":unavailable?"无法访问映射目录":"文件夹为空",Font,new(0,y-3,Width,24),muted);
  }
  for(int i=scroll*Columns;i<Math.Min(paths.Count,(scroll+Page)*Columns);i++){
   var r=Tile(i);
   if(selected.Contains(paths[i]))Glass.Pill(g,Rectangle.Inflate(r,-2,-2),12,Color.FromArgb(90,62,150,245));
   else if(r.Contains(mouse))Glass.Pill(g,Rectangle.Inflate(r,-2,-2),12,wash);
   int y=r.Y+(r.Height-58)/2;
   g.DrawIcon(icons[i],new Rectangle(r.X+(Cell-32)/2,y,32,32));
   string name=Path.GetFileName(paths[i]);
   if(name.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)||name.EndsWith(".url",StringComparison.OrdinalIgnoreCase))name=Path.GetFileNameWithoutExtension(name);
   if(editingPath!=paths[i])LabelText(g,name,Font,new(r.X+3,y+37,Cell-6,21),ink);
  }
  if(mode==4&&!marquee.IsEmpty){
   using var fill=new SolidBrush(Color.FromArgb(45,0,120,215));
   g.FillRectangle(fill,marquee);g.DrawRectangle(Pens.DodgerBlue,marquee);
  }
  if(Max>0){
   int track=Height-Header-22,len=Math.Max(15,track*Page/Rows);
   Glass.Pill(g,new(Width-12,Header+scroll*(track-len)/Max,4,len),2,Color.FromArgb(120,ink));
  }
  using var pen=new Pen(Color.FromArgb(110,ink),1.5f);
  for(int d=5;d<=10;d+=5)g.DrawLine(pen,Width-10-d,Height-10,Width-10,Height-10-d);
 }
 void Fold(){b.Closed=!b.Closed;Place();Program.Save();}
 protected override void OnMouseWheel(MouseEventArgs e){if(editor!=null)return;scroll=Math.Clamp(scroll-Math.Sign(e.Delta),0,Max);Invalidate();}
 protected override void OnMouseLeave(EventArgs e){mouse=new(-1,-1);tip.SetToolTip(this,null);Invalidate();}
 protected override void OnMouseDown(MouseEventArgs e){

  if(editor!=null){FinishRename(true);if(editor!=null)return;}
  if(e.Button!=MouseButtons.Left)return;
  Focus();start=Cursor.Position;initial=Bounds;pressed=Hit(e.Location);
  resizing=Snap.Hit(e.Location,ClientSize,b.Closed);
  if(resizing!=Edge.None){pressed=-1;mode=2;Capture=true;Lift();return;}
  if(e.Y<Header){
   if(history.Count>0&&e.X<48){Navigate(null);return;}
   if(e.X>=Width-49){Fold();return;}
   if(e.X>=Width-86){menu.Show(this,new Point(Width-85,45));return;}
   if(e.Clicks==2){Fold();return;}
   mode=1;Lift();
  }
  else if(e.X>Width-13&&Max>0)mode=3;
  else BeginSelection(e);
 }
 protected override void OnMouseUp(MouseEventArgs e){
  if(e.Button==MouseButtons.Right){
   Capture=false;
   ShellMenu.SetForegroundWindow(Handle);
   int hit=Hit(e.Location);
   if(hit<0){
    ClearItems();
    var at=PointToScreen(e.Location);
    BeginInvoke(()=>CompactMenu.Show(this,[],at));
   }
   else{
    tip.Hide(this);
    var point=PointToScreen(e.Location);
    var clicked=paths[hit];
    BeginInvoke(()=>{
     int index=paths.IndexOf(clicked);
     if(index>=0)ContextFor(index,point);
    });
   }
   return;
  }
  if(collapse&&pressed>=0&&pressed==Hit(e.Location))SelectItem(pressed,Keys.None);
  collapse=false;
  if(mode==4){marquee=Rectangle.Empty;Invalidate();}
  if(mode is 1 or 2){ReleaseLift();Program.Save();}
  mode=0;pressed=-1;
 }
 protected override void OnMouseMove(MouseEventArgs e){
  int old=Hit(mouse);mouse=e.Location;int index=Hit(mouse);
  if(old!=index)tip.SetToolTip(this,index<0?null:Path.GetFileName(paths[index]));
  var edge=mode==2?resizing:Snap.Hit(e.Location,ClientSize,b.Closed);
  Cursor=edge switch{
   Edge.Left or Edge.Right=>Cursors.SizeWE,
   Edge.Top or Edge.Bottom=>Cursors.SizeNS,
   (Edge.Left|Edge.Top) or (Edge.Right|Edge.Bottom)=>Cursors.SizeNWSE,
   (Edge.Left|Edge.Bottom) or (Edge.Right|Edge.Top)=>Cursors.SizeNESW,
   _=>e.Y<Header?(e.X>Width-86?Cursors.Hand:Cursors.SizeAll):index>=0?Cursors.Hand:Cursors.Default
  };
  Invalidate();

  if(e.Button!=MouseButtons.Left)return;
  int dx=Cursor.Position.X-start.X,dy=Cursor.Position.Y-start.Y;
  if(mode is 1 or 2){
   var r=initial;
   if(mode==1){
    r.Offset(dx,dy);r=Program.Align(this,r,false);
   }else{
    r=Program.Resize(this,initial,resizing,dx,dy);
    b.W=r.Width;if(!b.Closed)b.H=r.Height;
   }
   b.X=r.X;b.Y=r.Y;
   Place();
  }
  else if(mode==4)Marquee(e.Location);
  else if(mode==3)scroll=Math.Clamp((e.Y-Header)*Rows/(Height-Header-22)-Page/2,0,Max);
  else if(pressed>=0&&pressed<paths.Count&&Math.Abs(dx)+Math.Abs(dy)>6){
   pressed=-1;collapse=false;
   var files=Selection();
   if(files.Length>0)DoDragDrop(new DataObject(DataFormats.FileDrop,files),DragDropEffects.Link|DragDropEffects.Copy|DragDropEffects.Move);
  }
 }
}
