namespace WinBox;
partial class Fence {
 internal bool Details=>b.Details;
 internal void SetDetails(bool value){
  if(b.Details==value)return;
  int first=scroll*Columns;
  b.Details=value;
  scroll=Math.Min(first/Columns,Max);
  if(focus>=0&&focus<paths.Count)scroll=Math.Clamp(scroll,Math.Max(0,focus/Columns-Page+1),Math.Min(Max,focus/Columns));
  Invalidate();Program.Save(background:true);
 }
 [System.Runtime.InteropServices.DllImport("shlwapi",CharSet=System.Runtime.InteropServices.CharSet.Unicode,ExactSpelling=true)]
 static extern int StrCmpLogicalW(string a,string b);
 static readonly IComparer<string> Natural=Comparer<string>.Create(StrCmpLogicalW);
 List<string> Sorted(List<string> files){
  if(b.SortColumn<0)return files;
  IOrderedEnumerable<string> Order<T>(Func<string,T> key,IComparer<T>? comparer=null)=>
   b.Descending?files.OrderByDescending(key,comparer):files.OrderBy(key,comparer);
  var ordered=b.SortColumn switch{
   1=>Order(p=>ReadInfo(p).Modified),
   2=>Order(p=>ReadInfo(p).Kind),
   3=>Order(p=>ReadInfo(p).Bytes),
   _=>Order(p=>Path.GetFileName(p),Natural)
  };
  return b.SortColumn==0?ordered.ToList():ordered.ThenBy(p=>Path.GetFileName(p),Natural).ToList();
 }
 void SortAt(int x){
  int local=x-LeftPad;
  if(local<0||local>=Cell)return;
  int column=local<NameWidth?0:local<NameWidth+DateWidth?1:local<Cell-SizeWidth?2:3;
  bool reverseNames=column==0&&b.SortColumn==0;
  b.Descending=b.SortColumn==column?!b.Descending:column is 1 or 3;
  b.SortColumn=column;
  string? focused=focus>=0&&focus<paths.Count?paths[focus]:null;
  var source=unfiltered??paths;
  if(reverseNames)source.Reverse();else source=Sorted(source);
  if(search!=null)unfiltered=source;
  paths=Filter(source);
  scroll=0;pressed=-1;focus=anchor=focused==null?-1:paths.IndexOf(focused);
  Program.Save(background:true);Invalidate();
 }
 int DateWidth=>Cell>=Px(500)?Px(148):Cell>=Px(370)?Px(100):0;
 int TypeWidth=>Cell>=Px(470)?Px(96):0;
 int SizeWidth=>Cell>=Px(220)?Px(82):0;
 int NameWidth=>Cell-DateWidth-TypeWidth-SizeWidth;
 void DrawDetails(Graphics g,string? path,Rectangle r,Color ink){
  string name="名称",date="修改日期",type="类型",size="大小";
  if(path==null){
   string mark=b.Descending?"  ↓":"  ↑";
   switch(b.SortColumn){case 0:name+=mark;break;case 1:date+=mark;break;case 2:type+=mark;break;case 3:size+=mark;break;}
   using var line=new Pen(Color.FromArgb(39,ink));
   g.DrawLine(line,r.Left,r.Bottom-1,r.Right,r.Bottom-1);
  }
  else{
   g.DrawImage(IconFor(path),r.X+Px(6),r.Y+Px(6),Px(20),Px(20));
   name=Path.GetFileName(path);
   var data=ReadInfo(path);
   date=data.Modified==DateTime.MinValue?"":data.Modified.ToString("yyyy-MM-dd HH:mm");
   type=data.Kind;
   size=data.Bytes<0?"":Math.Ceiling(data.Bytes/1024d).ToString("N0")+" KB";
   if(type=="快捷方式")name=Path.GetFileNameWithoutExtension(name);
   if(DateWidth==Px(100)&&date.Length>10)date=date[..10];
  }
  void TextAt(string text,int x,int width,bool right=false,bool primary=false){
   if(width<=0||text.Length==0)return;
   var cell=new Rectangle(r.Left+x,r.Top,width-Px(6),r.Height);
   Color color=path==null?Color.FromArgb(202,ink):primary||Program.Transparency>=60?ink:Color.FromArgb(215,ink);
   Glass.Text(g,text,path==null?columnFont:body,cell,color,!right,right,true);
  }
  if(path==null||path!=editingPath)TextAt(name,Px(30),NameWidth-Px(30),primary:true);
  TextAt(date,NameWidth,DateWidth);
  TextAt(type,NameWidth+DateWidth,TypeWidth);
  TextAt(size,Cell-SizeWidth,SizeWidth,true);
 }
}
