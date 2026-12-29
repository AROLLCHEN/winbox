using System.Runtime.InteropServices;
namespace WinBox;

partial class Fence {
 readonly HashSet<string> selected=new(StringComparer.OrdinalIgnoreCase);
 readonly Stack<string> history=new();
 readonly Stack<int> offsets=new();
 readonly Stack<(string Folder,int Offset)> forward=new();
 int pendingScroll;
 string? current=>history.Count>0?history.Peek():b.Folder;
 public string? CurrentFolder=>current;
 string Destination=>current??Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
 int anchor=-1,focus=-1;
 Rectangle marquee;
 HashSet<string> baseline=[];
 bool collapse;
 string[] Selection()=>selected.Count==0?[]:paths.Where(selected.Contains).ToArray();
 void SelectItem(int i,Keys mods){
  if(i<0||i>=paths.Count)return;
  if(!mods.HasFlag(Keys.Control))selected.Clear();
  if(mods.HasFlag(Keys.Shift)&&anchor>=0&&anchor<paths.Count){
   for(int j=Math.Min(anchor,i);j<=Math.Max(anchor,i);j++)selected.Add(paths[j]);
  }else{
   if(!selected.Add(paths[i]))selected.Remove(paths[i]);
   anchor=i;
  }
  focus=i;
  scroll=Math.Clamp(scroll,Math.Max(0,i/Columns-Page+1),i/Columns);
  Invalidate();
 }
 void ClearItems(){selected.Clear();anchor=focus=-1;Invalidate();}
 void Navigate(string? path,bool fromForward=false){
  if(path==null&&history.Count==0)return;
  CloseSearch();
  if(path==null){
   forward.Push((history.Pop(),scroll));
   pendingScroll=offsets.Pop();
  }else{
   if(!fromForward)forward.Clear();
   offsets.Push(scroll);history.Push(path);
   if(!fromForward)pendingScroll=0;
  }
  ClearItems();scroll=0;unavailable=false;Fill([]);Invalidate();Program.SyncFolders();RefreshHere();
 }
 void Forward(){
  if(!forward.TryPop(out var item))return;
  pendingScroll=item.Offset;Navigate(item.Folder,true);
 }
 internal void OpenItems(string[] items){
  if(items.Length==1&&Directory.Exists(items[0]))Navigate(items[0]);
  else foreach(var file in items)Program.Open(file);
 }
 void BeginSelection(MouseEventArgs e){
  collapse=false;
  if(pressed>=0){
   if(e.Clicks==2){var p=paths[pressed];pressed=-1;OpenItems([p]);return;}
   if(ModifierKeys==Keys.None&&selected.Contains(paths[pressed]))collapse=true;
   else SelectItem(pressed,ModifierKeys);
  }else{
   mode=4;baseline=ModifierKeys.HasFlag(Keys.Control)?new(selected):[];
   if(baseline.Count==0)ClearItems();
  }
 }
 void Marquee(Point p){
  var origin=PointToClient(start);
  marquee=Rectangle.Intersect(new Rectangle(0,ContentTop,Width,Height-ContentTop),
   Rectangle.FromLTRB(Math.Min(p.X,origin.X),Math.Min(p.Y,origin.Y),Math.Max(p.X,origin.X),Math.Max(p.Y,origin.Y)));
  selected.Clear();selected.UnionWith(baseline);
  for(int i=scroll*Columns;i<Math.Min(paths.Count,(scroll+Page)*Columns);i++){
   if(Rectangle.Inflate(Tile(i),-Px(9),-Px(6)).IntersectsWith(marquee))selected.Add(paths[i]);
  }
  Invalidate();
 }
 internal void RefreshHere()=>Program.Scan(new HashSet<string>(StringComparer.OrdinalIgnoreCase){Destination});
 void ContextFor(int i,Point pos){
  if(!selected.Contains(paths[i]))SelectItem(i,Keys.None);
  var items=Selection();
  if(Program.ModernMenu&&!ModifierKeys.HasFlag(Keys.Shift))CompactMenu.Show(this,items,pos);
  else new ShellMenu().Show(this,items,pos);
 }
 protected override bool ProcessCmdKey(ref Message msg,Keys key){
  if(editor!=null){
   if(key is Keys.Enter or Keys.Escape){FinishRename(key==Keys.Enter);return true;}
   return base.ProcessCmdKey(ref msg,key);
  }
  if(CompactMenu.IsActive){
   if(key==Keys.Escape){CompactMenu.Dismiss();return true;}
   return base.ProcessCmdKey(ref msg,key);
  }
  if(key==(Keys.Control|Keys.F)){FindFiles();return true;}
  if(SearchKey(key))return true;
  if(search?.Focused==true)return base.ProcessCmdKey(ref msg,key);
  if(key==(Keys.Control|Keys.Enter)){Program.Open(Destination);return true;}
  if(b.Closed)return base.ProcessCmdKey(ref msg,key);
  int step=(key&Keys.KeyCode) switch{Keys.Left=>-1,Keys.Right=>1,Keys.Up=>-Columns,Keys.Down=>Columns,
   Keys.PageUp=>-Page*Columns,Keys.PageDown=>Page*Columns,Keys.Home=>-paths.Count,Keys.End=>paths.Count,_=>0};
  if(step!=0&&!key.HasFlag(Keys.Alt)&&paths.Count>0){
   int next=focus<0&&(key&Keys.KeyCode)!=Keys.End?0:Math.Clamp(focus+step,0,paths.Count-1);
   SelectItem(next,key&Keys.Shift);return true;
  }
  var list=Selection();
  try{
   switch(key){
    case Keys.Control|Keys.D1:SetDetails(false);break;
    case Keys.Control|Keys.D2:SetDetails(true);break;
    case Keys.Control|Keys.A:selected.UnionWith(paths);if(focus<0&&paths.Count>0)focus=anchor=0;Invalidate();break;
    case Keys.Escape:ClearItems();break;
    case Keys.Back:case Keys.Alt|Keys.Left:case Keys.Alt|Keys.Up:Navigate(null);break;
    case Keys.Alt|Keys.Right:Forward();break;
    case Keys.Enter:OpenItems(list);break;
    case Keys.Control|Keys.C:case Keys.Control|Keys.X:
     if(list.Length>0)new ShellMenu().Show(this,list,Cursor.Position,key.HasFlag(Keys.X)?"cut":"copy");break;
    case Keys.Control|Keys.V:Paste();break;
    case Keys.Delete:if(list.Length>0)new ShellMenu().Show(this,list,Cursor.Position,"delete");break;
    case Keys.F2:if(list.Length==1)RenameItem(list[0]);break;
    case Keys.Control|Keys.Shift|Keys.N:CreateFolder();break;
    case Keys.F5:RefreshHere();break;
    case Keys.Apps:case Keys.Shift|Keys.F10:
     if(list.Length>0)ContextFor(paths.IndexOf(list[0]),PointToScreen(Tile(paths.IndexOf(list[0])).Location));
     else CompactMenu.Show(this,[],PointToScreen(new Point(Px(20),ContentTop)));break;
    default:return base.ProcessCmdKey(ref msg,key);
   }
  }catch(Exception ex){MessageBox.Show(ex.Message,"WinBox");}
  return true;
 }
 TextBox? editor;
 string? editingPath;
 bool finishing;
 internal void RenameItem(string path){
  int i=paths.IndexOf(path);
  if(i<0||editor!=null||b.Closed)return;
  SelectItem(i,Keys.None);
  string filename=Path.GetFileName(path);
  bool folder=Directory.Exists(path);
  string ext=folder?"":Path.GetExtension(filename);
  bool shortcut=ext.Equals(".lnk",StringComparison.OrdinalIgnoreCase)||ext.Equals(".url",StringComparison.OrdinalIgnoreCase);
  string text=shortcut?Path.GetFileNameWithoutExtension(filename):filename;
  int length=folder||shortcut?text.Length:text.Length-ext.Length;
  editingPath=path;
  var edit=new TextBox{Text=text,Font=body,BorderStyle=BorderStyle.FixedSingle,TextAlign=HorizontalAlignment.Center,
   MaxLength=255,AccessibleName="重命名",ShortcutsEnabled=true};
  editor=edit;
  edit.KeyDown+=(_,e)=>{
   if(e.KeyCode is Keys.Enter or Keys.Escape){
    e.SuppressKeyPress=true;FinishRename(e.KeyCode==Keys.Enter);
   }
  };
  edit.TextChanged+=(_,_)=>PositionEditor();
  edit.LostFocus+=(_,_)=>{if(editor==edit&&!finishing&&!Disposing)FinishRename(true);};
  Controls.Add(edit);PositionEditor();edit.BringToFront();
  Activate();edit.Focus();edit.Select(0,length>0?length:text.Length);
  Invalidate();
 }
 void PositionEditor(){
  if(editor is not TextBox edit||editingPath==null)return;
  int i=paths.IndexOf(editingPath);
  if(i<0)return;
  scroll=Math.Clamp(scroll,Math.Max(0,i/Columns-Page+1),Math.Min(Max,i/Columns));
  var cell=Tile(i);
  if(b.Details){
   edit.TextAlign=HorizontalAlignment.Left;
   edit.SetBounds(cell.Left+Px(30),cell.Top+(cell.Height-edit.Height)/2,Math.Max(1,NameWidth-Px(32)),edit.Height);
  }else{
   int width=Math.Clamp(TextRenderer.MeasureText(edit.Text+"  ",body).Width+Px(14),Cell-Px(6),Width-Px(12));
   edit.Width=width;
   edit.Left=Math.Clamp(cell.Left+(cell.Width-width)/2,Px(6),Width-width-Px(6));
   edit.Top=Math.Min(Height-edit.Height-Px(4),cell.Top+(Step-Px(58))/2+Px(36));
  }
 }
 void FinishRename(bool save){
  if(finishing||editor==null||editingPath==null)return;
  finishing=true;
  var edit=editor;var path=editingPath;
  try{
   if(save){
    string name=edit.Text;
    string old=Path.GetFileName(path);
    string ext=Directory.Exists(path)?"":Path.GetExtension(old);
    if(ext.Equals(".lnk",StringComparison.OrdinalIgnoreCase)||ext.Equals(".url",StringComparison.OrdinalIgnoreCase)){
     if(!Valid(name))throw new IOException("请输入有效名称。");
     name+=ext;
    }
    if(name!=old){
     if(!Valid(name))throw new IOException("名称不能为空或包含无效字符，也不能以句点或空格结尾。");
     if(!Directory.Exists(path)&&!string.Equals(ext,Path.GetExtension(name),StringComparison.OrdinalIgnoreCase)
       &&MessageBox.Show(this,"更改扩展名可能导致文件无法使用。确定更改吗？","重命名",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes){
      edit.Focus();return;
     }
     ApplyName(path,name);
     selected.Clear();selected.Add(Path.Combine(Path.GetDirectoryName(path)!,name));
    }
   }
   editingPath=null;editor=null;
   RefreshHere();
   Controls.Remove(edit);edit.Dispose();Invalidate();
  }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException){
   MessageBox.Show(this,ex.Message,"无法重命名",MessageBoxButtons.OK,MessageBoxIcon.Warning);
   edit.Focus();edit.SelectAll();
  }finally{finishing=false;}
 }
 void ApplyName(string path,string name){
  string target=Path.Combine(Path.GetDirectoryName(path)!,name);
  if(Directory.Exists(path))Directory.Move(path,target);else File.Move(path,target);
  Program.Renamed(path,target);
 }
 static bool Valid(string name)=>!string.IsNullOrWhiteSpace(name)&&name.IndexOfAny(Path.GetInvalidFileNameChars())<0&&!name.EndsWith('.')&&!name.EndsWith(' ');
 [DllImport("kernel32",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern bool CreateDirectoryW(string path,nint security);
 internal void CreateFolder(){
  CloseSearch();
  for(int i=1;;i++){
   var name=i==1?"新建文件夹":$"新建文件夹 ({i})";
   var target=Path.Combine(Destination,name);
   if(!CreateDirectoryW(target,0)){
    int error=Marshal.GetLastWin32Error();
    if(error is 183 or 80)continue;
    throw new System.ComponentModel.Win32Exception(error);
   }
   if(current==null)Program.Pin([target],b);
   if(!paths.Contains(target))Fill([..paths,target]);
   RenameItem(target);
   return;
  }
 }
 internal void Paste(){
  var data=Clipboard.GetDataObject();
  if(data?.GetData(DataFormats.FileDrop) is not string[] files)return;
  bool cut=data.GetData("Preferred DropEffect") is MemoryStream ms&&ms.Length>=4&&BitConverter.ToInt32(ms.ToArray())==2;
  if(Transfer(files,Destination,cut)&&cut&&Clipboard.GetFileDropList().Cast<string>().SequenceEqual(files))Clipboard.Clear();
 }
 int dropIndex=-1;
 string DropTarget(DragEventArgs e){
  int i=Hit(PointToClient(new Point(e.X,e.Y)));
  return i>=0&&ReadInfo(paths[i]).Folder?paths[i]:Destination;
 }
 void DragFeedback(object? sender,DragEventArgs e){
  e.Effect=DragDropEffects.None;
  if(e.Data?.GetData(DataFormats.FileDrop) is not string[] files||files.Length==0){EndDrop();return;}
  var target=DropTarget(e);
  bool grouping=current==null&&target==Destination&&files.All(f=>string.Equals(Path.GetDirectoryName(f),Destination,StringComparison.OrdinalIgnoreCase));
  bool copy=(e.KeyState&8)!=0||((e.KeyState&4)==0&&files.Any(f=>Path.GetPathRoot(f)!=Path.GetPathRoot(target)));
  if(!files.Any(f=>target.Equals(f,StringComparison.OrdinalIgnoreCase)||target.StartsWith(f+"\\",StringComparison.OrdinalIgnoreCase)))
   e.Effect=e.AllowedEffect&(grouping?DragDropEffects.Link:copy?DragDropEffects.Copy:DragDropEffects.Move);
  bool active=e.Effect!=DragDropEffects.None;
  int next=active&&target!=Destination?Hit(PointToClient(new Point(e.X,e.Y))):-1;
  if(active!=over||dropIndex!=next){over=active;dropIndex=next;Invalidate();}
 }
 void EndDrop(){over=false;dropIndex=-1;Invalidate();}
 void DropFiles(object? sender,DragEventArgs e){
  try{
   DragFeedback(sender,e);
   if(e.Data?.GetData(DataFormats.FileDrop) is not string[] files)return;
   if(e.Effect==DragDropEffects.Link)Program.Pin(files,b);
   else if(e.Effect!=DragDropEffects.None&&!Transfer(files,DropTarget(e),e.Effect==DragDropEffects.Move))e.Effect=DragDropEffects.None;
  }finally{EndDrop();}
 }
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 struct Operation{
  public nint owner;public uint action;
  public string from,to;public ushort flags;
  public int aborted;public nint mapping,title;
 }
 [DllImport("shell32",CharSet=CharSet.Unicode)]
 static extern int SHFileOperationW(ref Operation op);
 bool Transfer(string[] files,string target,bool move){
  if(files.Length==0||files.Any(x=>string.Equals(x,target,StringComparison.OrdinalIgnoreCase)||target.StartsWith(x+"\\",StringComparison.OrdinalIgnoreCase)))return false;
  if(move&&files.All(x=>Path.GetDirectoryName(x)==target)){
   if(current==null)Program.Pin(files,b);
   return false;
  }
  var op=new Operation{owner=Handle,action=move?1u:2u,from=string.Join("\0",files)+"\0\0",to=target+"\0\0",flags=0x48};
  int status=SHFileOperationW(ref op);
  if(status!=0||op.aborted!=0)return false;
  if(current==null&&target==Destination)
   Program.Pin(files.Where(f=>!string.Equals(Path.GetDirectoryName(f),target,StringComparison.OrdinalIgnoreCase)).Select(f=>Path.Combine(target,Path.GetFileName(f))).Where(f=>File.Exists(f)||Directory.Exists(f)).ToArray(),b);
  Program.Scan();return true;
 }
}
