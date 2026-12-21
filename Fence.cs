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


 readonly Dictionary<string,Bitmap> icons=new(StringComparer.OrdinalIgnoreCase);
 Bitmap IconFor(string path){
  if(icons.TryGetValue(path,out var bitmap))return bitmap;
  if(icons.Count>=256){
   var key=icons.Keys.First();icons[key].Dispose();icons.Remove(key);
  }
  SHGetFileInfo(path,0,out var info,(uint)Marshal.SizeOf<Info>(),0x100);
  try{
   using var icon=info.icon==0?(Icon)SystemIcons.Application.Clone():Icon.FromHandle(info.icon);
   using var original=icon.ToBitmap();
   bitmap=new Bitmap(original,32,32);
   icons[path]=bitmap;
   return bitmap;
  }finally{if(info.icon!=0)DestroyIcon(info.icon);}
 }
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
 int ContentTop=>Header+(b.Details?30:0);
 int Columns=>b.Details?1:Math.Max(2,(Width-24)/82);
 int Rows=>(paths.Count+Columns-1)/Columns;
 int Step=>b.Details?32:Math.Clamp((Height-64)/Math.Max(1,(Height-64)/76),76,88);
 int Page=>Math.Max(1,(Height-ContentTop-12)/Step);
 int Max=>Math.Max(0,Rows-Page);
 int Cell=>(Width-22)/Columns;
 int LeftPad=>(Width-Cell*Columns)/2;
 Rectangle Tile(int i)=>new(LeftPad+i%Columns*Cell,ContentTop+(i/Columns-scroll)*Step,Cell,Step);
 int Hit(Point p){
  if(p.Y<ContentTop||p.X<LeftPad||p.X>=LeftPad+Columns*Cell||p.Y>=ContentTop+Page*Step)return -1;
  int i=((p.Y-ContentTop)/Step+scroll)*Columns+(p.X-LeftPad)/Cell;
  return i<paths.Count&&Rectangle.Inflate(Tile(i),-5,b.Details?-1:-5).Contains(p)?i:-1;
 }
 public Fence(Layout model){
  b=model;FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;
  StartPosition=FormStartPosition.Manual;Bounds=new(b.X,b.Y,b.W,b.H);
  Font=new Font("Microsoft YaHei UI",9);DoubleBuffered=true;ResizeRedraw=true;
  menu=Program.Menu(b);AllowDrop=true;
  DragEnter+=DragFeedback;DragOver+=DragFeedback;DragDrop+=DropFiles;
  DragLeave+=(_,_)=>{over=false;Invalidate();};
  FormClosed+=(_,_)=>{lens.Dispose();if(front==this)front=null;foreach(var i in icons.Values)i.Dispose();menu.Dispose();heading.Dispose();small.Dispose();symbol.Dispose();tip.Dispose();};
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
 static bool reorder=true;
 static nint previousForeground;
 [DllImport("user32")]static extern int GetWindowLongW(nint h,int index);
 [DllImport("user32")]static extern nint GetWindow(nint h,int command);
 [DllImport("user32")]static extern bool IsWindowVisible(nint h);
 [DllImport("user32")]static extern bool IsIconic(nint h);
 protected override void OnActivated(EventArgs e){
  base.OnActivated(e);front=this;reorder=true;
 }
 static Fence? front;
 bool lifting;
 void Lift(){
  lifting=true;front=this;
  SetWindowPos(Handle,-1,0,0,0,0,0x213);
 }
 void ReleaseLift(){
  if(!lifting)return;
  lifting=false;reorder=true;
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
  var shell=GetShellWindow();
  bool active=fg==shell||(desktopActive&&boxes.Any(w=>w.Handle==fg));
  // Show Desktop raises Progman above ordinary windows. Recheck after the shell animation.
  if(active&&fg!=shell&&(fg!=previousForeground||reorder)){
   bool underneath=false;
   for(var h=GetWindow(shell,2);h!=0;h=GetWindow(h,2)){
    if(IsWindowVisible(h)&&!IsIconic(h)&&!boxes.Any(w=>w.Handle==h)){underneath=true;break;}
   }
   active=underneath;
  }
  bool changed=reorder||previousForeground!=fg||active!=desktopActive;
  previousForeground=fg;desktopActive=active;reorder=false;
  if(!active&&changed&&CompactMenu.IsActive&&!boxes.Any(w=>w.Handle==fg)&&!CompactMenu.Owns(fg))CompactMenu.Dismiss();
  if(!changed&&!boxes.Any(w=>!w.lifting&&((GetWindowLongW(w.Handle,-20)&8)!=0)!=active))return;
  foreach(var box in boxes.OrderBy(w=>w==front?active?1:-1:0)){
   if(box.IsDisposed||box.lifting)continue;
   if(active){
    if(IsIconic(box.Handle))ShowWindow(box.Handle,4);
    SetWindowPos(box.Handle,-1,0,0,0,0,0x213);
   }else{
    // HWND_BOTTOM also clears WS_EX_TOPMOST without bringing the box forward first.
    SetWindowPos(box.Handle,1,0,0,0,0,0x213);
   }
  }
  Flyout.RaiseMenus();
  CompactMenu.Raise();
 }
 public void Present(){
  front=this;reorder=true;Activate();
  SetWindowPos(Handle,desktopActive?-1:0,0,0,0,0,0x13);
 }
 public void Attach()=>Place();
 protected override void WndProc(ref Message m){
  base.WndProc(ref m);
  if(m.Msg==0x7e&&IsHandleCreated&&!IsDisposed){
   BeginInvoke(()=>{
    if(IsDisposed)return;
    CompactMenu.Dismiss();menu.Close();
    Place();Glass.Refresh();
   });
  }
 }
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
  SetWindowPos(Handle,lifting||desktopActive?-1:1,b.X,b.Y,b.W,b.Closed?Header:b.H,0x230);
  if(!lifting)reorder=true;
  Invalidate();
 }
 bool loading,unavailable,refreshAgain;
 public void ResetView(){history.Clear();offsets.Clear();pendingScroll=0;ClearItems();scroll=0;unavailable=false;Fill([]);Invalidate();}
 public async void RefreshFolder(string path){
  if(loading){refreshAgain=true;return;}
  refreshAgain=false;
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
   if(!IsDisposed&&current is string latest&&(refreshAgain||latest!=path))RefreshFolder(latest);
  }
 }
 public void Fill(List<string> next){
  if(editor!=null&&!finishing)return;
  if(b.Details||b.SortColumn>=0){metadata.Clear();next=Sorted(next);Invalidate();}
  if(paths.SequenceEqual(next))return;
  paths=next;selected.IntersectWith(paths);pressed=-1;
  var live=next.ToHashSet(StringComparer.OrdinalIgnoreCase);
  foreach(var stale in icons.Keys.Where(p=>!live.Contains(p)).ToArray()){
   icons[stale].Dispose();icons.Remove(stale);
  }
  scroll=Math.Min(pendingScroll>0?pendingScroll:scroll,Max);pendingScroll=0;Invalidate();
 }
 void PaintSelection(Graphics g,Rectangle cell){
  var rect=Rectangle.Inflate(cell,-3,-2);
  int radius=b.Details?9:15;
  using var shape=Glass.Round(rect,radius);
  bool bright=Glass.IsBright(PointToScreen(new Point(cell.Left+cell.Width/2,cell.Top+cell.Height/2)))??!dark;
  using var shadow=new Pen(Color.FromArgb(bright?58:32,18,29,42),2.4f);
  g.DrawPath(shadow,shape);
  using var tint=new LinearGradientBrush(rect,Color.Transparent,Color.Transparent,75f);
  tint.InterpolationColors=new ColorBlend{
   Positions=[0f,.12f,.52f,.88f,1f],
   Colors=[Color.FromArgb(86,235,246,255),Color.FromArgb(50,206,224,237),
    bright?Color.FromArgb(40,31,50,70):Color.FromArgb(42,189,204,218),
    Color.FromArgb(34,92,114,140),Color.FromArgb(68,225,245,255)]
  };
  g.FillPath(tint,shape);
  using var rim=new LinearGradientBrush(rect,Color.Transparent,Color.Transparent,53f);
  rim.InterpolationColors=new ColorBlend{Positions=[0,.32f,.72f,1],Colors=[
   Color.FromArgb(220,255,255,255),Color.FromArgb(70,226,240,255),
   Color.FromArgb(80,91,110,127),Color.FromArgb(192,239,252,255)]};
  using var stroke=new Pen(rim,1.35f);
  g.DrawPath(stroke,shape);
 }
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
  g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
  if(Program.Liquid)lens.Paint(g,Bounds,b.Radius);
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
  if(b.Details)DrawDetails(g,null,new Rectangle(LeftPad,Header,Cell,28),ink,muted);
  if(paths.Count==0){
   int y=ContentTop+(Height-ContentTop)/2;
   LabelText(g,"\uE8B7",symbol,new(0,y-32,Width,26),muted);
   LabelText(g,current==null?"拖入桌面图标":unavailable?"无法访问映射目录":"文件夹为空",Font,new(0,y-3,Width,24),muted);
  }
  for(int i=scroll*Columns;i<Math.Min(paths.Count,(scroll+Page)*Columns);i++){
   var r=Tile(i);
   if(!e.ClipRectangle.IntersectsWith(r))continue;
   bool chosen=selected.Contains(paths[i]);
   if(chosen)PaintSelection(g,r);
   else if(r.Contains(mouse))Glass.Pill(g,Rectangle.Inflate(r,-2,-2),12,wash);
   if(b.Details){DrawDetails(g,paths[i],r,ink,muted,chosen);continue;}
   int y=r.Y+(r.Height-58)/2;
   g.DrawImageUnscaled(IconFor(paths[i]),r.X+(Cell-32)/2,y);
   string name=Path.GetFileName(paths[i]);
   if(name.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)||name.EndsWith(".url",StringComparison.OrdinalIgnoreCase))name=Path.GetFileNameWithoutExtension(name);
   if(editingPath!=paths[i]){
    Rectangle captionRect=new(r.X+4,y+37,Cell-8,21);

    LabelText(g,name,Font,captionRect,ink);
   }
  }
  if(mode==4&&!marquee.IsEmpty){
   using var fill=new SolidBrush(Color.FromArgb(42,116,124,131));
   g.FillRectangle(fill,marquee);g.DrawRectangle(Pens.SlateGray,marquee);
  }
  if(Max>0){
   int track=Height-ContentTop-22,len=Math.Max(15,track*Page/Rows);
   Glass.Pill(g,new(Width-12,ContentTop+scroll*(track-len)/Max,4,len),2,Color.FromArgb(120,ink));
  }
  using var pen=new Pen(Color.FromArgb(110,ink),1.5f);
  for(int d=5;d<=10;d+=5)g.DrawLine(pen,Width-10-d,Height-10,Width-10,Height-10-d);
 }
 void Fold(){b.Closed=!b.Closed;Place();Program.Save();}
 protected override void OnMouseWheel(MouseEventArgs e){if(editor!=null)return;scroll=Math.Clamp(scroll-Math.Sign(e.Delta),0,Max);Invalidate();}
 protected override void OnMouseLeave(EventArgs e){mouse=new(-1,-1);tip.SetToolTip(this,null);Invalidate();}
 protected override void OnDeactivate(EventArgs e){
  base.OnDeactivate(e);
  reorder=true;
  if(editor==null&&!CompactMenu.IsActive&&selected.Count!=0)ClearItems();
 }
 protected override void OnMouseDown(MouseEventArgs e){
  if(e.Y<Header&&selected.Count!=0)ClearItems();

  menuPending=false;
  if(editor!=null){FinishRename(true);if(editor!=null)return;}
  if(e.Button!=MouseButtons.Left)return;
  Focus();start=Cursor.Position;initial=Bounds;pressed=Hit(e.Location);
  resizing=Snap.Hit(e.Location,ClientSize,b.Closed);
  if(resizing!=Edge.None){pressed=-1;mode=2;Capture=true;Lift();return;}
  if(b.Details&&e.Y>=Header&&e.Y<ContentTop){SortAt(e.X);return;}
  if(e.Y<Header){
   if(history.Count>0&&e.X<48){Navigate(null);return;}
   if(e.X>=Width-49){Fold();return;}
   if(e.X>=Width-86){menuPending=true;return;}
   if(e.Clicks==2){Fold();return;}
   mode=1;Lift();
  }
  else if(e.X>Width-13&&Max>0)mode=3;
  else BeginSelection(e);
 }
 bool menuPending;
 protected override void OnMouseUp(MouseEventArgs e){
  if(menuPending){
   menuPending=false;
   if(e.Button==MouseButtons.Left&&e.Y<Header&&e.X>=Width-86&&e.X<Width-49){
    Capture=false;CompactMenu.Dismiss();
    var point=PointToScreen(new Point(Width-85,45));
    var pos=CompactMenu.Fit(point,menu.Size,Screen.FromPoint(point).WorkingArea);
    menu.Show(this,PointToClient(pos));
   }
   return;
  }
  if(e.Button==MouseButtons.Right){
   Capture=false;
   ShellMenu.SetForegroundWindow(Handle);
   int hit=Hit(e.Location);
   if(hit<0){
    ClearItems();
    menu.Close();
    var at=PointToScreen(e.Location);
    BeginInvoke(()=>CompactMenu.Show(this,[],at));
   }
   else{
    menu.Close();tip.Hide(this);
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
  var previous=mouse;
  int old=Hit(mouse);mouse=e.Location;int index=Hit(mouse);
  if(old!=index)tip.SetToolTip(this,index<0?null:Path.GetFileName(paths[index]));
  var edge=mode==2?resizing:Snap.Hit(e.Location,ClientSize,b.Closed);
  Cursor=edge switch{
   Edge.Left or Edge.Right=>Cursors.SizeWE,
   Edge.Top or Edge.Bottom=>Cursors.SizeNS,
   (Edge.Left|Edge.Top) or (Edge.Right|Edge.Bottom)=>Cursors.SizeNWSE,
   (Edge.Left|Edge.Bottom) or (Edge.Right|Edge.Top)=>Cursors.SizeNESW,
   _=>b.Details&&e.Y>=Header&&e.Y<ContentTop?Cursors.Hand:e.Y<Header?(e.X>Width-86?Cursors.Hand:Cursors.SizeAll):index>=0?Cursors.Hand:Cursors.Default
  };
  if(e.Button!=MouseButtons.Left){
   if(Program.Liquid){
    if(old!=index||previous.Y<Header||mouse.Y<Header)Invalidate();
   }else if(old!=index||previous.Y<Header||mouse.Y<Header){
    if(old>=0)Invalidate(Tile(old));
    if(index>=0)Invalidate(Tile(index));
    if(previous.Y<Header||mouse.Y<Header)Invalidate(new Rectangle(0,0,Width,Header));
   }
   return;
  }
  Invalidate();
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
  else if(mode==3)scroll=Math.Clamp((e.Y-ContentTop)*Rows/(Height-ContentTop-22)-Page/2,0,Max);
  else if(pressed>=0&&pressed<paths.Count&&Math.Abs(dx)+Math.Abs(dy)>6){
   pressed=-1;collapse=false;
   var files=Selection();
   if(files.Length>0)DoDragDrop(new DataObject(DataFormats.FileDrop,files),DragDropEffects.Link|DragDropEffects.Copy|DragDropEffects.Move);
  }
 }
}
