using System.Runtime.InteropServices;
namespace WinBox;

partial class Fence {
 readonly HashSet<string> selected=new(StringComparer.OrdinalIgnoreCase);
 readonly Stack<string> history=new();
 readonly Stack<int> offsets=new();
 int pendingScroll;
 string? current=>history.Count>0?history.Peek():b.Folder;
 public string? CurrentFolder=>current;
 string Destination=>current??Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
 int anchor=-1,focus=-1;
 Rectangle marquee;
 HashSet<string> baseline=[];
 bool collapse;
 string[] Selection()=>paths.Where(selected.Contains).ToArray();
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
 void Navigate(string? path){
  if(path==null){
   if(!history.TryPop(out _))return;
   pendingScroll=offsets.Pop();
  }else{offsets.Push(scroll);history.Push(path);pendingScroll=0;}
  ClearItems();scroll=0;unavailable=false;Fill([]);Invalidate();Program.Scan();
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
  marquee=Rectangle.Intersect(new Rectangle(0,Header,Width,Height-Header),
   Rectangle.FromLTRB(Math.Min(p.X,origin.X),Math.Min(p.Y,origin.Y),Math.Max(p.X,origin.X),Math.Max(p.Y,origin.Y)));
  selected.Clear();selected.UnionWith(baseline);
  for(int i=scroll*Columns;i<Math.Min(paths.Count,(scroll+Page)*Columns);i++)
   if(Rectangle.Inflate(Tile(i),-9,-6).IntersectsWith(marquee))selected.Add(paths[i]);
  Invalidate();
 }
 void ContextFor(int i,Point pos){
  if(!selected.Contains(paths[i]))SelectItem(i,Keys.None);
  var items=Selection();
  if(Program.ModernMenu&&!ModifierKeys.HasFlag(Keys.Shift))CompactMenu.Show(this,items,pos);
  else new ShellMenu().Show(this,items,pos);
 }
 protected override bool ProcessCmdKey(ref Message msg,Keys key){
  if(CompactMenu.IsActive){
   if(key==Keys.Escape){CompactMenu.Dismiss();return true;}
   return base.ProcessCmdKey(ref msg,key);
  }
  if(b.Closed)return base.ProcessCmdKey(ref msg,key);
  int step=(key&Keys.KeyCode) switch{Keys.Left=>-1,Keys.Right=>1,Keys.Up=>-Columns,Keys.Down=>Columns,Keys.Home=>-paths.Count,Keys.End=>paths.Count,_=>0};
  if(step!=0&&!key.HasFlag(Keys.Alt)&&paths.Count>0){
   SelectItem(Math.Clamp(focus+step,0,paths.Count-1),key&Keys.Shift);return true;
  }
  var list=Selection();
  try{
   switch(key){
    case Keys.Control|Keys.A:selected.UnionWith(paths);Invalidate();break;
    case Keys.Escape:ClearItems();break;
    case Keys.Back:case Keys.Alt|Keys.Left:case Keys.Alt|Keys.Up:Navigate(null);break;
    case Keys.Enter:OpenItems(list);break;
    case Keys.Control|Keys.C:case Keys.Control|Keys.X:
     if(list.Length>0)new ShellMenu().Show(this,list,Cursor.Position,key.HasFlag(Keys.X)?"cut":"copy");break;
    case Keys.Control|Keys.V:Paste();break;
    case Keys.Delete:if(list.Length>0)new ShellMenu().Show(this,list,Cursor.Position,"delete");break;
    case Keys.F2:if(list.Length==1)RenameItem(list[0]);break;
    case Keys.Control|Keys.Shift|Keys.N:CreateFolder();break;
    case Keys.F5:Program.Scan();break;
    case Keys.Apps:case Keys.Shift|Keys.F10:
     if(list.Length>0)ContextFor(paths.IndexOf(list[0]),PointToScreen(Tile(paths.IndexOf(list[0])).Location));break;
    default:return base.ProcessCmdKey(ref msg,key);
   }
  }catch(Exception ex){MessageBox.Show(ex.Message,"WinBox");}
  return true;
 }
 internal void RenameItem(string path){
  string old=Path.GetFileName(path);
  string name=Microsoft.VisualBasic.Interaction.InputBox("输入新名称","重命名",old);
  if(name==old||!Valid(name))return;
  ApplyName(path,name);
 }
 void ApplyName(string path,string name){
  string target=Path.Combine(Path.GetDirectoryName(path)!,name);
  if(Directory.Exists(path))Directory.Move(path,target);else File.Move(path,target);
  Program.Renamed(path,target);Program.Scan();
 }
 static bool Valid(string name)=>!string.IsNullOrWhiteSpace(name)&&name.IndexOfAny(Path.GetInvalidFileNameChars())<0&&!name.EndsWith('.')&&!name.EndsWith(' ');
 internal void CreateFolder(){
  var name=Microsoft.VisualBasic.Interaction.InputBox("文件夹名称","新建文件夹","新建文件夹");
  if(!Valid(name))return;
  string target=Path.Combine(Destination,name);
  if(Directory.Exists(target))throw new IOException("文件夹已存在");
  Directory.CreateDirectory(target);
  if(current==null)Program.Pin([target],b);
  Program.Scan();
 }
 internal void Paste(){
  var data=Clipboard.GetDataObject();
  if(data?.GetData(DataFormats.FileDrop) is not string[] files)return;
  bool cut=data.GetData("Preferred DropEffect") is MemoryStream ms&&ms.Length>=4&&BitConverter.ToInt32(ms.ToArray())==2;
  if(Transfer(files,Destination,cut)&&cut&&Clipboard.GetFileDropList().Cast<string>().SequenceEqual(files))Clipboard.Clear();
 }
 string DropTarget(DragEventArgs e){
  int i=Hit(PointToClient(new Point(e.X,e.Y)));
  return i>=0&&Directory.Exists(paths[i])?paths[i]:Destination;
 }
 void DragFeedback(object? sender,DragEventArgs e){
  e.Effect=DragDropEffects.None;
  if(e.Data?.GetData(DataFormats.FileDrop) is not string[] files||files.Length==0)return;
  var target=DropTarget(e);
  bool grouping=current==null&&target==Destination&&files.All(f=>string.Equals(Path.GetDirectoryName(f),Destination,StringComparison.OrdinalIgnoreCase));
  bool copy=(e.KeyState&8)!=0||((e.KeyState&4)==0&&files.Any(f=>Path.GetPathRoot(f)!=Path.GetPathRoot(target)));
  e.Effect=e.AllowedEffect&(grouping?DragDropEffects.Link:copy?DragDropEffects.Copy:DragDropEffects.Move);
  over=e.Effect!=DragDropEffects.None;Invalidate();
 }
 void DropFiles(object? sender,DragEventArgs e){
  try{
   DragFeedback(sender,e);
   if(e.Data?.GetData(DataFormats.FileDrop) is not string[] files)return;
   if(e.Effect==DragDropEffects.Link)Program.Pin(files,b);
   else if(e.Effect!=DragDropEffects.None&&!Transfer(files,DropTarget(e),e.Effect==DragDropEffects.Move))e.Effect=DragDropEffects.None;
  }finally{over=false;Invalidate();}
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
