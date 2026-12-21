namespace WinBox;
partial class Fence {
 internal bool Details=>b.Details;
 internal void SetDetails(bool value){
  if(b.Details==value)return;
  int first=scroll*Columns;
  b.Details=value;
  scroll=Math.Min(first/Columns,Max);
  if(focus>=0&&focus<paths.Count)scroll=Math.Clamp(scroll,Math.Max(0,focus/Columns-Page+1),Math.Min(Max,focus/Columns));
  metadata.Clear();if(value)paths=Sorted(paths);Invalidate();Program.Save();
 }
 readonly record struct Metadata(DateTime Modified,string Kind,long Bytes);
 readonly Dictionary<string,Metadata> metadata=[];
 Metadata ReadInfo(string path){
  if(metadata.TryGetValue(path,out var existing))return existing;
  try{
   var info=new FileInfo(path);
   bool folder=info.Attributes.HasFlag(FileAttributes.Directory);
   string ext=info.Extension.ToLowerInvariant();
   string kind=folder?"文件夹":ext switch{".lnk" or ".url"=>"快捷方式",".exe"=>"应用程序",""=>"文件",_=>ext[1..].ToUpperInvariant()+" 文件"};
   return metadata[path]=new(info.LastWriteTime,kind,folder?-1:info.Length);
  }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){
   return metadata[path]=new(DateTime.MinValue,"",-1);
  }
 }
 [System.Runtime.InteropServices.DllImport("shlwapi",CharSet=System.Runtime.InteropServices.CharSet.Unicode,ExactSpelling=true)]
 static extern int StrCmpLogicalW(string a,string b);
 static readonly IComparer<string> Natural=Comparer<string>.Create((a,b)=>StrCmpLogicalW(Path.GetFileName(a),Path.GetFileName(b)));
 List<string> Sorted(List<string> files){
  if(b.SortColumn<0)return files;
  IOrderedEnumerable<string> Order<T>(Func<string,T> key,IComparer<T>? comparer=null)=>
   b.Descending?files.OrderByDescending(key,comparer):files.OrderBy(key,comparer);
  var ordered=b.SortColumn switch{
   1=>Order(p=>ReadInfo(p).Modified),
   2=>Order(p=>ReadInfo(p).Kind),
   3=>Order(p=>ReadInfo(p).Bytes),
   _=>Order(p=>p,Natural)
  };
  return ordered.ThenBy(p=>p,Natural).ToList();
 }
 void SortAt(int x){
  int local=x-LeftPad;
  if(local<0||local>=Cell)return;
  int column=local<NameWidth?0:local<NameWidth+DateWidth?1:local<Cell-SizeWidth?2:3;
  b.Descending=b.SortColumn==column?!b.Descending:column is 1 or 3;
  b.SortColumn=column;
  string? focused=focus>=0&&focus<paths.Count?paths[focus]:null;
  paths=Sorted(paths);scroll=0;pressed=-1;focus=anchor=focused==null?-1:paths.IndexOf(focused);
  Program.Save();Invalidate();
 }
 int DateWidth=>Cell>=500?148:Cell>=370?100:0;
 int TypeWidth=>Cell>=470?96:0;
 int SizeWidth=>82;
 int NameWidth=>Cell-DateWidth-TypeWidth-SizeWidth;
 void DrawDetails(Graphics g,string? path,Rectangle r,Color ink,Color muted,bool chosen=false){
  if(Program.Transparency>=60&&Glass.IsBright(new(Left+r.Left+60,Top+r.Top+r.Height/2)) is bool light)
   ink=muted=light?Color.FromArgb(16,26,40):Color.White;
  if(chosen)muted=ink;
  string name="名称",date="修改日期",type="类型",size="大小";
  if(path==null){
   string mark=b.Descending?"  ↓":"  ↑";
   switch(b.SortColumn){case 0:name+=mark;break;case 1:date+=mark;break;case 2:type+=mark;break;case 3:size+=mark;break;}
   Glass.Pill(g,r,7,Color.FromArgb(17,ink));
  }
  else{
   g.DrawImage(IconFor(path),r.X+6,r.Y+6,20,20);
   name=Path.GetFileName(path);
   var data=ReadInfo(path);
   date=data.Modified==DateTime.MinValue?"":data.Modified.ToString("yyyy-MM-dd HH:mm");
   type=data.Kind;
   size=data.Bytes<0?"":Math.Ceiling(data.Bytes/1024d).ToString("N0")+" KB";
   if(type=="快捷方式")name=Path.GetFileNameWithoutExtension(name);
   if(DateWidth==100&&date.Length>10)date=date[..10];
  }
  void TextAt(string text,int x,int width,Color color){
   if(width<=0||text.Length==0)return;
   var cell=new Rectangle(r.Left+x,r.Top,width-6,r.Height);
   if(Program.Transparency>=60&&Glass.IsBright(new(Left+cell.Left+Math.Min(42,width/2),Top+cell.Top+cell.Height/2)) is bool bright)
    color=bright?Color.FromArgb(14,23,32):Color.White;
   Glass.Text(g,text,Font,cell,color,true);
  }
  if(path==null||path!=editingPath)TextAt(name,30,NameWidth-30,ink);
  TextAt(date,NameWidth,DateWidth,muted);
  TextAt(type,NameWidth+DateWidth,TypeWidth,muted);
  TextAt(size,Cell-SizeWidth,SizeWidth,muted);
 }
}
