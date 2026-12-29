using System.Diagnostics;
using System.Reflection;

namespace WinBox;

// Release only. All I/O, including settings and the watched desktop, is isolated.
static class Performance {
 public static void Run(){
  string root=Directory.CreateTempSubdirectory("WinBox-perf-").FullName;
  var windows=new List<Fence>();
  try{
   string Sample(string name){
    var dir=Directory.CreateDirectory(Path.Combine(root,name)).FullName;
    for(int i=0;i<500;i++){
     var path=Path.Combine(dir,"项目资料 "+i+(i%4==0?".log":".txt"));
     File.WriteAllText(path,"sample");
     File.SetLastWriteTimeUtc(path,new DateTime(2025,1,1,0,0,0,DateTimeKind.Utc).AddMinutes(i%97));
    }
    return dir;
   }
   var desktop=Sample("desktop");
   var config=new Settings{Style="深海蓝",Blur=29,Transparency=35,Liquid=false,Boxes=[
    new(){Name="文件夹",W=720,H=626,Category=2,Details=true,SortColumn=1,Descending=true},
    new(){Name="图标",Y=640,W=720,H=353,Category=1},
    new(){Name="映射一",X=740,W=625,H=626,Folder=Sample("one"),Details=true,SortColumn=1,Descending=true},
    new(){Name="映射二",X=740,Y=640,W=625,H=353,Folder=Sample("two"),Details=true}
   ]};
   foreach(var pin in Directory.EnumerateFiles(desktop,"*.log"))config.Pins[pin]=1;
   void Set(string name,object value)=>typeof(Program).GetField(name,BindingFlags.Static|BindingFlags.NonPublic)!.SetValue(null,value);
   Set("file",Path.Combine(root,"test.json"));Set("desktop",desktop);Set("windows",windows);Set("config",config);
   var timer=Stopwatch.StartNew();
   Glass.Refresh();
   foreach(var b in config.Boxes){
    var w=new Fence(b);windows.Add(w);w.Theme(Program.Dark);_=w.Handle;
   }
   void Pump(Func<bool> done){
    long start=Environment.TickCount64;
    while(!done()){
     Application.DoEvents();Thread.Yield();
     if(Environment.TickCount64-start>10000)throw new TimeoutException();
    }
   }
   void Scan(){
    Program.Scan();Pump(()=>windows.All(w=>w.Ready));
   }
   Scan();
   using var image=new Bitmap(720,626);
   using var canvas=Graphics.FromImage(image);
   foreach(var w in windows)w.Frame(canvas);
   Console.WriteLine($"first 4 boxes (ms) {timer.Elapsed.TotalMilliseconds:F3}");
   var details=windows[0];var icons=windows[1];var mapped=windows[2];
   if(details.Count!=375||icons.Count!=125||mapped.Count!=500||windows[3].Count!=500)throw new Exception("incomplete scan");
   void Measure(string name,Action<int> action,int count=31){
    for(int i=0;i<6;i++)action(i);
    var times=new double[count];
    long bytes=GC.GetAllocatedBytesForCurrentThread();
    for(int i=0;i<count;i++){
     timer.Restart();action(i);times[i]=timer.Elapsed.TotalMilliseconds;
    }
    long alloc=(GC.GetAllocatedBytesForCurrentThread()-bytes)/count;
    Array.Sort(times);
    Console.WriteLine($"{name,-24} p50 {times[count/2],9:F4} ms  p95 {times[(int)(count*.95)],9:F4} ms  UI {alloc,9} B");
   }
   var file=Path.Combine(config.Boxes[2].Folder!,"项目资料 1.txt");
   void Modify(int i)=>File.WriteAllText(file,i%2==0?"a":"changed");
   Measure("scan unchanged",i=>Scan());
   Measure("edit + scan + paint",i=>{Modify(i);Scan();mapped.Frame(canvas);});
   Measure("details paint",i=>details.Frame(canvas));
   Measure("icon paint",i=>icons.Frame(canvas));
   Measure("hover two rows",i=>details.Hover(canvas,i));
   Measure("scroll details",i=>details.ScrollFrame(canvas,i));
   Measure("scroll icons",i=>icons.ScrollFrame(canvas,i));
   Measure("select row",i=>details.SelectFrame(canvas,i));
   Measure("sort by name",i=>{details.ToggleSort();details.Frame(canvas);});
   Measure("drag",i=>details.MoveFrame(canvas,i));
   config.Liquid=true;
   Measure("glass drag",i=>details.MoveFrame(canvas,i));
   Measure("glass hover",i=>details.Hover(canvas,i));
   config.Liquid=false;
   // One user session, elapsed time includes actual file I/O, async scans and settings writes.
   Measure("mixed session",i=>{
    Modify(i);Scan();foreach(var w in windows)w.Frame(canvas);
    details.ToggleSort();details.Frame(canvas);
    for(int n=0;n<10;n++)details.Hover(canvas,n);
    for(int n=0;n<4;n++){details.ScrollFrame(canvas,n);icons.ScrollFrame(canvas,n);}
    for(int n=0;n<3;n++)details.SelectFrame(canvas,n);
    for(int n=0;n<5;n++)details.MoveFrame(canvas,n);
    config.Liquid=true;
    for(int n=0;n<5;n++)details.MoveFrame(canvas,n);
    config.Liquid=false;
   },15);
   using var watcher=new DirectoryMonitor(Program.Scan);Set("monitor",watcher);Scan();
   string added=Path.Combine(config.Boxes[2].Folder!,"added.txt");
   Measure("watch add/remove",i=>{
    if(i%2==0)File.WriteAllText(added,"x");else File.Delete(added);
    Pump(()=>mapped.Ready&&mapped.Count==500+(i%2==0?1:0));
    mapped.Frame(canvas);
   },11);
  }finally{
   Program.FlushSaves();
   foreach(var w in windows)w.Close();
   Directory.Delete(root,true);
  }
 }
}
partial class Fence {
 internal bool Ready=>!loading;
 internal int Count=>paths.Count;
 internal void Frame(Graphics g,Rectangle? clip=null){
  var area=clip??ClientRectangle;
  g.SetClip(area);OnPaint(new PaintEventArgs(g,area));g.ResetClip();
 }
 internal void ToggleSort()=>SortAt(LeftPad+35);
 internal void Hover(Graphics g,int i){
  var a=Tile(scroll*Columns+i%10);var c=Tile(scroll*Columns+(i+1)%10);
  mouse=new(c.Left+40,c.Top+10);
  Frame(g,Program.Liquid?null:Rectangle.Union(a,c));
 }
 internal void ScrollFrame(Graphics g,int i){
  OnMouseWheel(new MouseEventArgs(MouseButtons.None,0,0,0,i%6<3?-120:120));Frame(g);
 }
 internal void SelectFrame(Graphics g,int i){SelectItem(scroll*Columns+i%8,Keys.None);Frame(g);}
 internal void MoveFrame(Graphics g,int i){Location=new Point(20+i%31*3,30+i%31);Frame(g);}
}
