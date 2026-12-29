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
 [DllImport("shell32")] static extern int SHGetImageList(int size,in Guid iid,out nint list);
 [DllImport("comctl32")] static extern nint ImageList_GetIcon(nint list,int index,uint flags);
 static readonly Guid ImageListId=new("46EB5926-582E-4017-9FDF-E8998DAA0950");
 [DllImport("user32")] static extern bool DestroyIcon(nint icon);
 readonly Layout b;
 readonly LiquidGlass lens=new();


 readonly Dictionary<string,Bitmap> icons=new(StringComparer.OrdinalIgnoreCase);
 readonly Dictionary<string,Bitmap> fileTypes=new(StringComparer.OrdinalIgnoreCase);
 void ClearIcons(){
  foreach(var image in icons.Values)image.Dispose();
  foreach(var image in fileTypes.Values)image.Dispose();
  icons.Clear();fileTypes.Clear();
 }
 Bitmap IconFor(string path){
  // Share only document types with a standard association. Shortcuts, apps,
  // icon files and customized folders still use the actual Shell item.
  string ext=Path.GetExtension(path);
  bool shared=metadata.TryGetValue(path,out var item)&&!item.Folder&&ext.ToLowerInvariant() is
   ".txt" or ".log" or ".md" or ".json" or ".csv" or ".pdf" or ".docx" or ".pptx" or ".xlsx" or ".zip";
  var cache=shared?fileTypes:icons;
  string cacheKey=shared?ext:path;
  if(cache.TryGetValue(cacheKey,out var bitmap))return bitmap;
  if(icons.Count>=256){
   var key=icons.Keys.First();icons[key].Dispose();icons.Remove(key);
  }
  SHGetFileInfo(path,shared?0x80u:0,out var info,(uint)Marshal.SizeOf<Info>(),shared?0x110u:0x100u);
  // SHIL_EXTRALARGE supplies a 48px source even on a 96 DPI primary display.
  if(uiDpi>96&&info.icon!=0&&SHGetImageList(2,in ImageListId,out var list)==0){
   try{
    var large=ImageList_GetIcon(list,info.index,1);
    if(large!=0){DestroyIcon(info.icon);info.icon=large;}
   }finally{Marshal.Release(list);}
  }
  try{
   using var icon=info.icon==0?(Icon)SystemIcons.Application.Clone():Icon.FromHandle(info.icon);
   bitmap=icon.ToBitmap();
   cache[cacheKey]=bitmap;
   return bitmap;
  }finally{if(info.icon!=0)DestroyIcon(info.icon);}
 }
 List<string> paths=[];
 readonly ToolTip tip=new();
 ContextMenuStrip? boxMenu;
 ContextMenuStrip menu=>boxMenu??=Program.Menu(b);
 Font heading=Dpi.Font("Microsoft YaHei UI",11,96,FontStyle.Bold);
 Font small=Dpi.Font("Segoe UI",9,96,FontStyle.Bold);
 Font symbol=Dpi.Font("Segoe Fluent Icons",11,96);
 Font body=Dpi.Font("Microsoft YaHei UI",9,96);
 bool dark,over;
 int scroll,mode,pressed=-1;
 Point start,mouse=new(-1,-1);
 int dragDpi;
 Rectangle initial;
 Edge resizing;
 int Header=>Px(Style.Header);
 int ContentTop=>Header+(b.Details?Px(Style.ColumnBar):0);
 int Columns=>b.Details?1:Math.Max(2,(Width-Px(24))/Px(82));
 int Rows=>(paths.Count+Columns-1)/Columns;
 int Step=>b.Details?Px(Style.Row):Math.Clamp((Height-Px(64))/Math.Max(1,(Height-Px(64))/Px(76)),Px(76),Px(88));
 int Page=>Math.Max(1,(Height-ContentTop-Px(12))/Step);
 int Max=>Math.Max(0,Rows-Page);
 int Cell=>Math.Max(1,(Width-Px(24))/Columns);
 int LeftPad=>(Width-Cell*Columns)/2;
 Rectangle Tile(int i)=>new(LeftPad+i%Columns*Cell,ContentTop+(i/Columns-scroll)*Step,Cell,Step);
 int Hit(Point p){
  if(p.Y<ContentTop||p.X<LeftPad||p.X>=LeftPad+Columns*Cell||p.Y>=ContentTop+Page*Step)return -1;
  int i=((p.Y-ContentTop)/Step+scroll)*Columns+(p.X-LeftPad)/Cell;
  return i<paths.Count&&Rectangle.Inflate(Tile(i),-Px(5),b.Details?-Px(1):-Px(5)).Contains(p)?i:-1;
 }
 public Fence(Layout model){
  b=model;AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;Icon=Program.AppIcon;
  StartPosition=FormStartPosition.Manual;Bounds=new(b.X,b.Y,b.W,b.H);
  Font=body;DoubleBuffered=true;ResizeRedraw=true;
  AllowDrop=true;
  DragEnter+=DragFeedback;DragOver+=DragFeedback;DragDrop+=DropFiles;
  DragLeave+=(_,_)=>EndDrop();
  FormClosed+=(_,_)=>{DisposeFrame();lens.Dispose();if(front==this)front=null;ClearIcons();boxMenu?.Dispose();heading.Dispose();small.Dispose();symbol.Dispose();body.Dispose();captionFont.Dispose();columnFont.Dispose();tip.Dispose();};
  UpdateTitle();
 }
 public void Theme(bool value){dark=value;Invalidate();}
 public void UpdateTitle(){Text="WinBox · "+b.Name;Invalidate();}
 protected override bool ShowWithoutActivation=>true;
 protected override CreateParams CreateParams{get{var cp=base.CreateParams;cp.ExStyle|=0x80;return cp;}}
 [DllImport("user32")] static extern nint GetForegroundWindow();
 [DllImport("user32")] static extern nint GetShellWindow();
 [DllImport("user32")] static extern bool ShowWindow(nint h,int command);
 static bool reorder=true;
 static nint previousForeground,previousShell,previousNeighbor;
 [DllImport("user32")]static extern int GetWindowLongW(nint h,int index);
 [DllImport("user32")]static extern nint GetWindow(nint h,int command);
 [DllImport("user32",EntryPoint="SetWindowLongPtrW")]static extern nint SetDesktopOwner(nint hwnd,int index,nint owner);
 [DllImport("user32")]static extern bool IsIconic(nint h);
 [DllImport("user32")]static extern nint BeginDeferWindowPos(int count);
 [DllImport("user32")]static extern nint DeferWindowPos(nint batch,nint window,nint after,int x,int y,int w,int height,uint flags);
 [DllImport("user32")]static extern bool EndDeferWindowPos(nint batch);
 [DllImport("dwmapi")]static extern int DwmSetWindowAttribute(nint window,int attribute,in int value,int size);
 const int TransitionsForcedDisabled=3,ExcludedFromPeek=12;
 bool ConfigureDesktopEffects(){
  int enabled=1;
  int transitions=DwmSetWindowAttribute(Handle,TransitionsForcedDisabled,in enabled,sizeof(int));
  int peek=DwmSetWindowAttribute(Handle,ExcludedFromPeek,in enabled,sizeof(int));
  return transitions==0&&peek==0;
 }
 protected override void OnHandleCreated(EventArgs e){
  base.OnHandleCreated(e);
  // The desktop surface should not fade independently of the wallpaper.
  ConfigureDesktopEffects();
 }
 protected override void OnActivated(EventArgs e){
  base.OnActivated(e);front=this;reorder=true;
 }
 static Fence? front;
 bool lifting,raised;
 void Lift(){
  lifting=true;front=this;useNormalMove=false;
  if(mode==1)dragBright=scene?.Bright??Glass.IsBright(Bounds,!dark);
 }
 void RaiseForDrag(){
  if(raised)return;
  raised=true;
  SetWindowPos(Handle,-1,0,0,0,0,0x213);
 }
 void ReleaseLift(){
  if(!lifting)return;
  if(mode==1){
   FinishMotion();
   dragBright=null;
   EndPresentation();
   Invalidate();Update();
  }
  lifting=raised=false;reorder=true;
  Program.RefreshOrder();
 }
 protected override void OnMouseCaptureChanged(EventArgs e){
  base.OnMouseCaptureChanged(e);
  if(!Capture&&mode is 3 or 4){mode=0;marquee=Rectangle.Empty;Invalidate();}
  if(!Capture&&lifting){
   ReleaseLift();mode=0;Program.Save();
  }
 }
 public static void CheckDesktop(List<Fence> boxes)=>ArrangeDesktop(boxes,GetShellWindow(),GetForegroundWindow());
 static void ArrangeDesktop(List<Fence> boxes,nint shell,nint fg){
  const int previous=3; // GW_HWNDPREV
  var neighbor=shell==0?0:GetWindow(shell,previous);
  if(!reorder&&fg==previousForeground&&shell==previousShell&&neighbor==previousNeighbor)return;
  previousForeground=fg;previousShell=shell;reorder=false;
  bool IsBox(nint h)=>boxes.Any(w=>w.IsHandleCreated&&w.Handle==h);
  if(fg!=0&&fg!=shell&&CompactMenu.IsActive&&!IsBox(fg)&&!CompactMenu.Owns(fg))CompactMenu.Dismiss();
  var ordered=boxes.Where(w=>w.IsHandleCreated&&!w.raised).OrderByDescending(w=>w==front).ToArray();
  // Keep each top-level box above the desktop in the shell's own Z-order
  // transaction. Waiting for EVENT_OBJECT_REORDER alone can miss a frame.
  // Ownership leaves coordinates, DPI and rendering under WinBox control.
  const int owner=4,ownerIndex=-8; // GW_OWNER, GWLP_HWNDPARENT
  if(shell!=0){
   foreach(var box in ordered){
    if(GetWindow(box.Handle,owner)==shell)continue;
    if(IntPtr.Size==8)SetDesktopOwner(box.Handle,ownerIndex,shell);
    else SetWindowLongW(box.Handle,ownerIndex,(int)shell);
   }
   neighbor=GetWindow(shell,previous);
  }
  // A foreground change often leaves the entire stack intact. Don't submit
  // another Z-order transaction while DWM is already showing the right frame.
  bool InPlace(){
   nint cursor=shell;
   for(int i=ordered.Length-1;i>=0;i--){
    var hwnd=ordered[i].Handle;
    if(cursor==0||GetWindow(cursor,previous)!=hwnd||IsIconic(hwnd)||(GetWindowLongW(hwnd,ExStyle)&8)!=0)return false;
    cursor=hwnd;
   }
   return true;
  }
  if(!InPlace()){
   // Follow the shell through Win+D without raising boxes over other apps.
   while(neighbor!=0&&IsBox(neighbor))neighbor=GetWindow(neighbor,previous);
   nint after=shell==0?1:neighbor;
   if(after!=0&&after!=1&&(GetWindowLongW(after,ExStyle)&8)!=0&&(GetWindowLongW(shell,ExStyle)&8)==0)
    after=0; // HWND_TOP stays in the ordinary window band.
   var batch=BeginDeferWindowPos(ordered.Length);
   foreach(var box in ordered){
    if(IsIconic(box.Handle))ShowWindow(box.Handle,4);
    if((GetWindowLongW(box.Handle,ExStyle)&8)!=0)SetWindowPos(box.Handle,-2,0,0,0,0,0x213);
    if(batch==0)break;
    batch=DeferWindowPos(batch,box.Handle,after,0,0,0,0,0x213);
    if(shell!=0)after=box.Handle;
   }
   if(batch==0||!EndDeferWindowPos(batch))reorder=true;
  }
  previousNeighbor=shell==0?0:GetWindow(shell,previous);
  Flyout.RaiseMenus();
  CompactMenu.Raise();
 }
 public void Present(){
  front=this;reorder=true;Program.RefreshOrder();
 }
 public void Attach(){Place();Program.RefreshOrder();}
 internal bool Interacting=>lifting;
 internal void ApplyDisplay(){
  dragScreen=null;boxMenu?.Close();Place();
  if(editor!=null){editor.Font=body;PositionEditor();}
 }
 protected override void WndProc(ref Message m){
  // Keep keyboard focus and selection, but suppress the automatic raise on
  // activation. Explicit positioning uses SWP_NOACTIVATE and passes through.
  if(m.Msg==0x46&&!raised&&m.LParam!=0){
   int offset=2*IntPtr.Size+4*sizeof(int); // WINDOWPOS.flags
   int flags=Marshal.ReadInt32(m.LParam,offset);
   if((flags&0x10)==0)Marshal.WriteInt32(m.LParam,offset,flags|4);
  }
  base.WndProc(ref m);
  if((m.Msg==0x7e||m.Msg==0x1a&&m.WParam==0x2f)&&IsHandleCreated&&!IsDisposed){
   dragScreen=null;
   Program.ScheduleDisplays();
  }
 }
 protected override void OnResize(EventArgs e){
  base.OnResize(e);
  if(WindowState==FormWindowState.Minimized){BeginInvoke(()=>{WindowState=FormWindowState.Normal;Place();});return;}
  if(Width<40||Height<40)return;
  Shape();
  PositionSearch();
  if(paths!=null)scroll=Math.Min(scroll,Max);
 }
 public void Shape(){
  using var outline=Glass.Round(ClientRectangle,Px(b.Radius));Region=new Region(outline);Invalidate();
 }
 void Place(Screen? destination=null){
  var screen=destination??Screen.FromRectangle(new Rectangle(b.X,b.Y,b.W,b.H));
  var a=screen.WorkingArea;
  int dpi=destination==null?Dpi.For(screen):b.Dpi;
  ScaleBox(b,dpi);ApplyDpi(dpi);
  // The automatic grid may need smaller cells on a crowded display.
  int Minimum(int normal,int reference,int limit)=>Math.Clamp(
   Math.Min(Px(normal),(int)Math.Round(reference*(double)dpi/b.ReferenceSize.Dpi)),1,limit);
  b.W=Math.Clamp(b.W,Minimum(260,b.ReferenceSize.Width,a.Width),a.Width);
  b.H=Math.Clamp(b.H,Minimum(152,b.ReferenceSize.Height,a.Height),a.Height);
  b.X=Math.Clamp(b.X,a.Left,a.Right-b.W);b.Y=Math.Clamp(b.Y,a.Top,a.Bottom-b.H);
  var target=new Rectangle(b.X,b.Y,b.W,b.Closed?Math.Min(Header,b.H):b.H);
  if(mode==1&&lifting&&target.Size==ClientSize&&PresentDrag(target))return;
  EndPresentation();
  // Resizing and DPI/layout refreshes must not send an existing box behind
  // the shell for one frame. Attach and drag release own its Z position.
  SetWindowPos(Handle,0,b.X,b.Y,target.Width,target.Height,0x234);
  if(!lifting)reorder=true;
  Invalidate();
  if(lifting)Update();
 }
 bool loading,unavailable,refreshAgain;
 public void ResetView(){CloseSearch();history.Clear();offsets.Clear();forward.Clear();pendingScroll=0;ClearItems();scroll=0;unavailable=false;Fill([]);Invalidate();}
 public async void RefreshFolder(string path){
  if(loading){refreshAgain=true;return;}
  refreshAgain=false;
  loading=true;
  try{
   var files=await Task.Run(()=>new Dictionary<string,Metadata>(Entries(path)));
   if(IsDisposed||path!=current)return;
   if(unavailable){unavailable=false;Invalidate();}
   ApplyListing(files);
  }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){
   if(!IsDisposed&&path==current){unavailable=true;Fill([]);Invalidate();}
  }finally{
   loading=false;
   if(!IsDisposed&&paths.Count==0)Invalidate();
   if(!IsDisposed&&current is string latest&&(refreshAgain||latest!=path))RefreshFolder(latest);
  }
 }
 public void Fill(List<string> next){
  if(editor!=null&&!finishing)return;
  if(next.Count==0){
   metadata.Clear();
   foreach(var icon in icons.Values)icon.Dispose();
   icons.Clear();
  }
  next=Sorted(next);
  if(search!=null){unfiltered=next;next=Filter(next);}
  if(paths.SequenceEqual(next))return;
  string? focused=focus>=0&&focus<paths.Count?paths[focus]:null;
  string? anchored=anchor>=0&&anchor<paths.Count?paths[anchor]:null;
  paths=next;selected.IntersectWith(paths);pressed=-1;
  focus=focused==null?-1:paths.IndexOf(focused);
  anchor=anchored==null?-1:paths.IndexOf(anchored);
  scroll=Math.Min(pendingScroll>0?pendingScroll:scroll,Max);
  if(next.Count>0)pendingScroll=0;
  Invalidate();
 }
 void PaintSelection(Graphics g,Rectangle cell,bool bright){
  var rect=Rectangle.Inflate(cell,-Px(2),-Px(1));
  int radius=Px(b.Details?8:14);
  var tint=bright?Color.FromArgb(34,50,67,90):Color.FromArgb(66,160,188,218);
  Glass.Pill(g,rect,radius,tint);
  using var shape=Glass.Round(rect,radius);
  using var pen=new Pen(bright?Color.FromArgb(73,52,71,98):Color.FromArgb(98,185,207,226),Math.Max(1,uiDpi/96f));
  g.DrawPath(pen,shape);
 }
 void DrawBox(Graphics g,Rectangle clip,bool bright,Rectangle target){
  lens.Paint(g,target,Px(b.Radius));
  g.SmoothingMode=SmoothingMode.AntiAlias;
  DrawContent(g,clip,bright);
 }
 void DrawContent(Graphics g,Rectangle clip,bool bright){
  Color ink=Style.Ink(bright);
  Color wash=Color.FromArgb(bright?16:25,ink);
  using var edge=new Pen(over?Style.Accent(!bright):Color.FromArgb(84,Color.White),Px(over?3:1));
  using var outline=Glass.Round(new(0,0,Width-1,Height-1),Px(b.Radius));g.DrawPath(edge,outline);
  if(clip.Top<Header)DrawHeader(g,ink,bright);
  if(b.Closed)return;
  if(b.Details&&clip.Top<ContentTop)DrawDetails(g,null,new Rectangle(LeftPad,Header,Cell,Px(28)),ink);
  if(paths.Count==0){
   int y=ContentTop+(Height-ContentTop)/2;
   bool filtered=search!=null&&search.TextLength>0;
   if(Height-ContentTop>=Px(84))Style.Folder(g,new((Width-Px(38))/2,y-Px(36),Px(38),Px(38)));
   string message=unavailable?"无法访问文件夹 · F5 重试":filtered?"没有匹配的文件":loading?"正在读取…":current==null?"将文件或文件夹拖到这里":"文件夹为空";
   Glass.Text(g,message,body,new(Px(6),y+(Height-ContentTop>=Px(84)?Px(5):-Px(12)),Width-Px(12),Px(24)),Color.FromArgb(209,ink));
  }
  for(int j=0;j<slots.Length;j++){
   var r=Tile(scroll*Columns+j);
   if(!clip.IntersectsWith(r))continue;
   var slot=slots[j];
   if(slot.Drop)Glass.Pill(g,Rectangle.Inflate(r,-Px(2),-Px(1)),Px(9),Color.FromArgb(75,Style.Accent(!bright)));
   else if(slot.Selected)PaintSelection(g,r,bright);
   else if(slot.Hover)Glass.Pill(g,Rectangle.Inflate(r,-Px(2),-Px(2)),Px(12),wash);
   DrawFile(g,slot.Path,r,ink);
  }
  if(mode==4&&!marquee.IsEmpty){
   using var fill=new SolidBrush(Color.FromArgb(42,116,124,131));
   g.FillRectangle(fill,marquee);g.DrawRectangle(Pens.SlateGray,marquee);
  }
  if(Max>0)Glass.Pill(g,ScrollThumb,Px(2),Color.FromArgb(99,ink));
 }
 void Fold(){CloseSearch();b.Closed=!b.Closed;Place();Program.Save();}
 int wheelRemainder,scrollGrab;
 Rectangle ScrollThumb{
  get{
   int track=Math.Max(1,Height-ContentTop-Px(12));
   int len=Math.Min(track,Math.Max(Px(18),track*Page/Math.Max(1,Rows)));
   int y=ContentTop+(int)((long)scroll*(track-len)/Math.Max(1,Max));
   return new(Width-Px(10),y,Px(4),len);
  }
 }
 void ScrollTo(int value){
  int next=Math.Clamp(value,0,Max);
  if(next==scroll)return;
  scroll=next;tip.SetToolTip(this,Hint(mouse,Hit(mouse)));
  Invalidate(new Rectangle(0,ContentTop,Width,Height-ContentTop));
 }
 void TrackScroll(int y){
  int span=Math.Max(1,Height-ContentTop-Px(12)-ScrollThumb.Height);
  ScrollTo((int)Math.Round((y-ContentTop-scrollGrab)*(double)Max/span));
 }
 protected override void OnMouseWheel(MouseEventArgs e){
  if(editor!=null||b.Closed)return;
  wheelRemainder+=e.Delta;
  int ticks=wheelRemainder/SystemInformation.MouseWheelScrollDelta;
  wheelRemainder%=SystemInformation.MouseWheelScrollDelta;
  if(ticks!=0)ScrollTo(scroll-ticks);
 }
 protected override void OnMouseLeave(EventArgs e){mouse=new(-1,-1);tip.SetToolTip(this,null);Invalidate();}
 protected override void OnDeactivate(EventArgs e){
  base.OnDeactivate(e);
  reorder=true;
  if(editor==null&&!CompactMenu.IsActive&&selected.Count!=0)ClearItems();
 }
 protected override void OnMouseDown(MouseEventArgs e){
  if(e.Y<Header&&selected.Count!=0)ClearItems();

  pendingAction=ActionButton.None;
  if(editor!=null){FinishRename(true);if(editor!=null)return;}
  if(e.Button==MouseButtons.XButton1){Navigate(null);return;}
  if(e.Button==MouseButtons.XButton2){Forward();return;}
  if(e.Button!=MouseButtons.Left)return;
  Focus();start=Cursor.Position;initial=Bounds;pressed=Hit(e.Location);
  resizing=ActionAt(e.Location)==ActionButton.None?Snap.Hit(e.Location,ClientSize,b.Closed,uiDpi):Edge.None;
  if(resizing!=Edge.None){pressed=-1;mode=2;Capture=true;Lift();return;}
  if(b.Details&&e.Y>=Header&&e.Y<ContentTop){SortAt(e.X);return;}
  if(e.Y<Header){
   pendingAction=ActionAt(e.Location);
   if(pendingAction!=ActionButton.None)return;
   if(search!=null)return;
   if(e.Clicks==2){Fold();return;}
   mode=1;dragDpi=uiDpi;Lift();
  }
  else if(e.X>=Width-Px(14)&&Max>0){
   mode=3;var thumb=ScrollThumb;
   scrollGrab=e.Y>=thumb.Top&&e.Y<thumb.Bottom?e.Y-thumb.Top:thumb.Height/2;
   TrackScroll(e.Y);
  }
  else BeginSelection(e);
 }
 ActionButton pendingAction;
 void ShowBoxMenu(Point point){
  Capture=false;CompactMenu.Dismiss();
  Flyout.ResizeFor(menu,Dpi.At(point),Screen.FromPoint(point).WorkingArea.Height);
  var pos=CompactMenu.Fit(point,menu.Size,Screen.FromPoint(point).WorkingArea);
  menu.Show(this,PointToClient(pos));
 }
 protected override void OnMouseUp(MouseEventArgs e){
  if(pendingAction!=ActionButton.None){
   var action=pendingAction;pendingAction=ActionButton.None;
   if(e.Button!=MouseButtons.Left||ActionAt(e.Location)!=action)return;
   tip.Hide(this);
   switch(action){
    case ActionButton.Back:Navigate(null);break;
    case ActionButton.Folder:Program.Open(Destination);break;
    case ActionButton.View:SetDetails(!b.Details);break;
    case ActionButton.Search:FindFiles();break;
    case ActionButton.Clear:CloseSearch();break;
    case ActionButton.Fold:Fold();break;
    case ActionButton.Menu:
     var button=ActionRect(action);
     ShowBoxMenu(PointToScreen(new Point(button.Left,button.Bottom+Px(4))));break;
   }
   return;
  }
  if(e.Button==MouseButtons.Right){
   Capture=false;
   ShellMenu.SetForegroundWindow(Handle);
   if(e.Y<Header){ShowBoxMenu(PointToScreen(e.Location));return;}
   int hit=Hit(e.Location);
   if(hit<0){
    ClearItems();
    boxMenu?.Close();
    var at=PointToScreen(e.Location);
    BeginInvoke(()=>CompactMenu.Show(this,[],at));
   }
   else{
    boxMenu?.Close();tip.Hide(this);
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
  if(mode==1&&hasMotion)pendingCursor=PointToScreen(e.Location);
  if(mode is 1 or 2){ReleaseLift();if(Bounds!=initial)Program.Save();}
  mode=0;pressed=-1;
 }
 protected override void OnMouseMove(MouseEventArgs e){
  if(mode==1&&lifting&&e.Button==MouseButtons.Left){
   QueueMotion(Cursor.Position);
   return;
  }
  var previous=mouse;
  int old=Hit(mouse);mouse=e.Location;int index=Hit(mouse);
  bool actionChanged=ActionAt(previous)!=ActionAt(mouse);
  if(old!=index||actionChanged||(previous.Y<Header)!=(mouse.Y<Header))tip.SetToolTip(this,Hint(mouse,index));
  var edge=mode==2?resizing:ActionAt(mouse)==ActionButton.None?Snap.Hit(e.Location,ClientSize,b.Closed,uiDpi):Edge.None;
  Cursor=edge switch{
   Edge.Left or Edge.Right=>Cursors.SizeWE,
   Edge.Top or Edge.Bottom=>Cursors.SizeNS,
   (Edge.Left|Edge.Top) or (Edge.Right|Edge.Bottom)=>Cursors.SizeNWSE,
   (Edge.Left|Edge.Bottom) or (Edge.Right|Edge.Top)=>Cursors.SizeNESW,
   _=>b.Details&&e.Y>=Header&&e.Y<ContentTop?Cursors.Hand:e.Y<Header?(ActionAt(mouse)!=ActionButton.None?Cursors.Hand:Cursors.SizeAll):index>=0?Cursors.Hand:Cursors.Default
  };
  if(e.Button!=MouseButtons.Left){
   if(old!=index||actionChanged){
    if(old>=0)Invalidate(Tile(old));
    if(index>=0)Invalidate(Tile(index));
    if(actionChanged)Invalidate(new Rectangle(0,0,Width,Header));
   }
   return;
  }
  Invalidate();
  int dx=Cursor.Position.X-start.X,dy=Cursor.Position.Y-start.Y;
  if(mode==2){
   if(dx==0&&dy==0&&!raised)return;
   RaiseForDrag();
   var r=Program.Resize(this,initial,resizing,dx,dy);
   b.W=r.Width;if(!b.Closed)b.H=r.Height;
   b.ReferenceSize=(b.W,b.H,uiDpi);
   b.X=r.X;b.Y=r.Y;
   Place();
  }
  else if(mode==4)Marquee(e.Location);
  else if(mode==3)TrackScroll(e.Y);
  else if(pressed>=0&&pressed<paths.Count&&Math.Abs(dx)+Math.Abs(dy)>Px(6)){
   pressed=-1;collapse=false;
   var files=Selection();
   if(files.Length>0)DoDragDrop(new DataObject(DataFormats.FileDrop,files),DragDropEffects.Link|DragDropEffects.Copy|DragDropEffects.Move);
  }
 }
}
