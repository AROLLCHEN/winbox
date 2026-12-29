using System.Reflection;
using System.Diagnostics;
namespace WinBox;
static class Regression {
 [STAThread] static void Main(string[] args){
  Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
  ApplicationConfiguration.Initialize();
  if(args.FirstOrDefault()=="--bench"){Performance.Run();return;}
  var root=Directory.CreateTempSubdirectory("WinBox-tests-").FullName;
  try{
   void Set(string name,object value)=>typeof(Program).GetField(name,BindingFlags.Static|BindingFlags.NonPublic)!.SetValue(null,value);
   Set("file",Path.Combine(root,"test.json"));Set("desktop",root);
   var sample=Directory.CreateDirectory(Path.Combine(root,"sample")).FullName;
   var layout=new Layout{Folder=sample,W=650,H=350,Name="视图测试"};
   var settings=new Settings{Boxes=[layout],Transparency=32,Blur=0,Liquid=true};
   Set("config",settings);
   using var w=new Fence(layout);
   var windows=new List<Fence>{w};Set("windows",windows);_=w.Handle;
   using var watcher=new DirectoryMonitor(Program.Scan);Set("monitor",watcher);
   if(args.FirstOrDefault()=="--displays")DisplayRegression.Run(settings,windows,Path.Combine(root,"test.json"));
   else if(args.FirstOrDefault()=="--interactions")w.VerifyInteractions(settings,sample,args.ElementAtOrDefault(1));
   else if(args.FirstOrDefault()=="--gpu")GpuRegression.Run(settings);
   else if(args.FirstOrDefault()=="--order")w.VerifyDesktopOrder();
   else if(args.FirstOrDefault()=="--drag")w.VerifyDrag(settings);
   else if(args.FirstOrDefault()=="--motion")w.MeasureMotion(settings,sample);
   else w.Verify(sample,args.FirstOrDefault(),settings);
   w.Close();
  }finally{Program.FlushSaves();GlassGpu.Reset();Directory.Delete(root,true);}
 }
}
partial class Fence {
 public void Verify(string root,string? output,Settings settings){
  void Assert(bool ok,string label){
   if(!ok)throw new Exception(label);
   Console.WriteLine("PASS "+label);
  }
  void Wait(Func<bool> condition,string label){
   var sw=Stopwatch.StartNew();
   while(!condition()&&sw.ElapsedMilliseconds<4000){Application.DoEvents();Thread.Sleep(15);}
   Assert(condition(),label);
  }
  string FileAt(string name)=>Path.Combine(root,name);
  string one=FileAt("项目资料");
  Directory.CreateDirectory(one);
  File.WriteAllText(FileAt("说明.txt"),"sample");
  Program.Scan();Wait(()=>paths.Count==2,"initial");
  File.WriteAllText(FileAt("新文件.txt"),"sample");
  Wait(()=>paths.Count==3,"watch create");
  File.Move(FileAt("新文件.txt"),FileAt("例子.txt"));
  Wait(()=>paths.Contains(FileAt("例子.txt")),"watch rename");
  File.Delete(FileAt("例子.txt"));
  Wait(()=>paths.Count==2,"watch delete");
  string note=FileAt("说明.txt");
  File.AppendAllText(note,"1234");
  Wait(()=>!loading&&ReadInfo(note).Bytes==10,"watch size without name change");
  File.SetAttributes(note,FileAttributes.Hidden);
  Wait(()=>!paths.Contains(note),"hidden excluded");
  File.SetAttributes(note,FileAttributes.Normal);
  Wait(()=>paths.Contains(note),"visible again");
  var unchanged=paths;
  Program.Scan();Wait(()=>!loading,"rescan complete");
  Assert(ReferenceEquals(paths,unchanged),"unchanged list reused");
  using var img=new Bitmap(Width,Height);
  using var g=Graphics.FromImage(img);
  Glass.Refresh();
  using(var popup=new Bitmap(menu.Width,menu.Height)){
   menu.DrawToBitmap(popup,menu.ClientRectangle);
   foreach(var host in menu.Items.OfType<ToolStripControlHost>())
    host.Control.DrawToBitmap(popup,host.Bounds);
   if(output!=null)popup.Save(Path.Combine(output,"WinBox-menu.png"));
   var shades=new HashSet<int>();
   for(int y=12;y<34;y++)for(int x=45;x<88;x++)shades.Add(popup.GetPixel(x,y).R);
   Assert(shades.Count>8,"antialiased menu text");
  }
  foreach(bool details in new[]{true,false}){
   SetDetails(details);
   ClearItems();
   OnPaint(new PaintEventArgs(g,ClientRectangle));
   var sample=new Point(Tile(0).Left+35,Tile(0).Top+7);
   var before=img.GetPixel(sample.X,sample.Y);
   SelectItem(0,Keys.None);
   Assert(Hit(new Point(Tile(0).Left+25,Tile(0).Top+15))==0,"hit "+details);
   OnPaint(new PaintEventArgs(g,ClientRectangle));
   if(output!=null)img.Save(Path.Combine(output,details?"details.png":"icons.png"));
   var after=img.GetPixel(sample.X,sample.Y);
   Assert(after!=before&&Math.Abs(after.R-before.R)<90&&after!=Color.FromArgb(246,246,246),"translucent selection");
   OnDeactivate(EventArgs.Empty);Assert(selected.Count==0,"deactivate");
   SelectItem(0,Keys.None);SelectItem(1,Keys.Control);Assert(selected.Count==2,"multi");
   OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,120,Height-40,0));
   OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,120,Height-40,0));
   Assert(selected.Count==0,"blank");
  }
  SetDetails(true);
  CreateFolder();
  Assert(editor?.SelectedText=="新建文件夹","inline create");
  FinishRename(false);
  Wait(()=>!loading,"refresh");
  CreateFolder();
  Assert(editor?.SelectedText=="新建文件夹 (2)","unique name");
  editor!.Text="归档";FinishRename(true);
  Wait(()=>paths.Contains(FileAt("归档"))&&Directory.Exists(FileAt("归档")),"rename");
  Assert(Directory.Exists(FileAt("新建文件夹")),"escape preserves folder");
  Wait(()=>!loading,"ready for sort");
  File.WriteAllText(FileAt("file10.txt"),new string('a',2345));
  File.WriteAllText(FileAt("file2.bin"),"ab");
  File.SetLastWriteTime(FileAt("file2.bin"),new DateTime(2000,1,1));
  Program.Scan();Wait(()=>paths.Contains(FileAt("file10.txt"))&&paths.Contains(FileAt("file2.bin"))&&!loading,"sort sample");
  SortAt(LeftPad+20);
  Assert(paths.IndexOf(FileAt("file2.bin"))<paths.IndexOf(FileAt("file10.txt")),"natural name");
  SortAt(LeftPad+20);
  Assert(paths.IndexOf(FileAt("file2.bin"))>paths.IndexOf(FileAt("file10.txt")),"reverse");
  SortAt(LeftPad+NameWidth+2);
  Assert(paths.Last()==FileAt("file2.bin"),"date");
  SortAt(LeftPad+NameWidth+DateWidth+2);
  Assert(paths.Select(p=>ReadInfo(p).Kind).SequenceEqual(paths.Select(p=>ReadInfo(p).Kind).Order()),"type");
  SortAt(Width-45);
  Assert(paths.First()==FileAt("file10.txt"),"size");
  File.WriteAllText(note,new string('x',5000));
  Wait(()=>!loading&&paths.First()==note&&ReadInfo(note).Bytes==5000,"live size reorder");
  Assert(paths.SequenceEqual(Sorted(paths)),"incremental order matches full sort");
  File.WriteAllText(note,"sample");
  Wait(()=>!loading&&paths.First()==FileAt("file10.txt"),"live reverse reorder");
  ClearItems();mouse=new(-1,-1);
  OnPaint(new PaintEventArgs(g,ClientRectangle));
  using var clean=(Bitmap)img.Clone();
  mouse=new(70,100);OnPaint(new PaintEventArgs(g,ClientRectangle));
  mouse=new(-1,-1);OnPaint(new PaintEventArgs(g,ClientRectangle));
  bool same=true;int diffs=0;
  for(int y=0;y<Height;y++)for(int x=0;x<Width;x++)if(clean.GetPixel(x,y)!=img.GetPixel(x,y)){if(diffs++<4)Console.WriteLine($"{x},{y} {clean.GetPixel(x,y)} {img.GetPixel(x,y)}");same=false;}
  Console.WriteLine(diffs);
  Assert(same,"no hover residue");
  using(var original=(Bitmap)img.Clone()){
   var old=Location;Location=new Point(Left+32,Top+46);
   OnPaint(new PaintEventArgs(g,ClientRectangle));
   Location=old;OnPaint(new PaintEventArgs(g,ClientRectangle));
   Assert(original.GetPixel(0,8).A==255,"opaque first background column");
   Assert(Enumerable.Range(0,Width).All(x=>original.GetPixel(x,8)==img.GetPixel(x,8)),"drag back restores bevel");
  }
  if(output!=null)img.Save(Path.Combine(output,"WinBox-Sort.png"));
  Program.FlushSaves();
  var saved=System.Text.Json.JsonSerializer.Deserialize<Settings>(File.ReadAllText(Path.Combine(root,"..","test.json")))!;
  Assert(saved.Boxes[0].SortColumn==3&&saved.Boxes[0].Descending,"saved sort");
  Assert(saved.Boxes[0].Details,"saved mode");
  Assert(CompactMenu.Fit(new(4440,-500),new(290,320),new(1920,-520,2560,1552))==new Point(4150,-500),"secondary screen");
  Assert(CompactMenu.Fit(new(1880,1000),new(232,280),new(0,0,1920,1032))==new Point(1648,720),"bottom right");
  VerifyDpi(Assert,output);
  VerifyHover(settings,Assert);
  var walls=(Dictionary<Rectangle,(string,Bitmap)>)typeof(Glass).GetField("walls",BindingFlags.Static|BindingFlags.NonPublic)!.GetValue(null)!;
  foreach(var wall in walls.Values)wall.Item2.Dispose();
  walls.Clear();
  using var split=new Bitmap(Width,Height);
  walls[Bounds]=("test",split);
  using var shade=new SolidBrush(Color.FromArgb(85,85,85));
  foreach(bool bright in new[]{true,false}){
   GlassGpu.Reset(); // The synthetic wallpaper below is changed in place.
   Program.SetTransparency(bright?100:99);
   using(var bg=Graphics.FromImage(split)){
    bg.Clear(bright?Color.LightGray:shade.Color);
    bg.FillRectangle(bright?shade:Brushes.LightGray,Width/4,0,Width,Height);
   }
   // The larger right side determines the foreground on both sides.
   bool HasInk(Rectangle area){
    for(int y=area.Top;y<area.Bottom;y++)for(int x=area.Left;x<area.Right;x++){
     int value=img.GetPixel(x,y).R;
     if(bright?value>235:value<60)return true;
    }
    return false;
   }
   SetDetails(true);
   OnPaint(new PaintEventArgs(g,ClientRectangle));
   Assert(HasInk(new(20,10,110,32))&&HasInk(new(Width-82,10,64,32)),"uniform title and buttons "+bright);
   Assert(HasInk(new(42,Tile(0).Top,112,32))&&HasInk(new(LeftPad+NameWidth,Tile(0).Top,DateWidth,32)),"uniform details "+bright);
   SetDetails(false);
   OnPaint(new PaintEventArgs(g,ClientRectangle));
   Rectangle Label(int i)=>new(Tile(i).Left+4,Tile(i).Top+(Step-58)/2+37,Cell-8,21);
   Assert(HasInk(Label(0))&&HasInk(Label(3)),"uniform icon labels "+bright);
  }
  walls.Clear();
  ResetView();b.Folder=null;SetDetails(false);Program.SetTransparency(35);
  OnPaint(new PaintEventArgs(g,ClientRectangle));
  if(output!=null)img.Save(Path.Combine(output,"WinBox-empty.png"));
 }
}
