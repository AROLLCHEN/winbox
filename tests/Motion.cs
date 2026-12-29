using System.Diagnostics;
namespace WinBox;
partial class Fence {
 public void MeasureMotion(Settings settings,string folder){
  var area=Screen.PrimaryScreen!.WorkingArea;
  settings.Transparency=95;settings.Blur=15;settings.Liquid=true;settings.GpuAcceleration=false;
  Glass.Refresh();
  b.Dpi=96;b.W=720;b.H=626;b.X=area.Left+56;b.Y=area.Top+80;b.Details=true;
  for(int i=0;i<24;i++)File.WriteAllText(Path.Combine(folder,$"文件 {i}.txt"),"motion");
  ApplyListing(new(Entries(folder)));
  Show();Attach();Application.DoEvents();
  var first=Location;
  void Begin(){
   initial=Bounds;dragDpi=uiDpi;start=new(Left+Px(95),Top+Px(25));
   mouse=PointToClient(start);Refresh();mode=1;Lift();
  }
  void End(){ReleaseLift();mode=0;Application.DoEvents();}
  void MoveTo(int x,int y)=>MoveBox(new(first.X+x+Px(95),first.Y+y+Px(25)));
  foreach(bool gpu in new[]{false,true}){
   settings.GpuAcceleration=gpu;settings.SnapEnabled=false;
   Begin();
   var times=new double[160];
   int bad=0;
   long bytes=0;
   for(int i=-24;i<times.Length;i++){
    int x=2*i,y=i;
    if(i==0)bytes=GC.GetAllocatedBytesForCurrentThread();
    var tick=Stopwatch.GetTimestamp();
    MoveTo(x,y);
    if(i>=0)times[i]=Stopwatch.GetElapsedTime(tick).TotalMilliseconds;
    // At 125% scaling the last two samples can reach the taskbar.
    int expectedX=Math.Clamp(first.X+x,area.Left,area.Right-Width);
    int expectedY=Math.Clamp(first.Y+y,area.Top,area.Bottom-Height);
    if(Left!=expectedX||Top!=expectedY||scene?.Bounds!=Bounds||!area.Contains(Bounds))bad++;
   }
   bytes=(GC.GetAllocatedBytesForCurrentThread()-bytes)/times.Length;
   Array.Sort(times);
   Console.WriteLine($"MoveBox {Size} GPU={lens.UsedGpu} p50={times[80]:F4} p95={times[152]:F4} p99={times[158]:F4} ms, >6ms={times.Count(t=>t>6)}, {bytes}B/move, position errors={bad}");
   for(int i=0;i<times.Length;i++){
    var dest=new Point(first.X+2*i,first.Y+i);
    long tick=Stopwatch.GetTimestamp();
    if(!dragSurface!.Present(Handle,dest))throw new Exception();
    UpdateBounds();
    times[i]=Stopwatch.GetElapsedTime(tick).TotalMilliseconds;
   }
   Array.Sort(times);
   Console.WriteLine($"Present only p50={times[80]:F4} p95={times[152]:F4} ms");
   if(bad!=0)throw new Exception("Wrong position");
   End();
  }
  settings.SnapEnabled=true;
  Begin();
  int center=area.Left+(area.Width-Width)/2;
  int maxJump=0;
  bool alt=ModifierKeys.HasFlag(Keys.Alt);
  var trajectory=new List<int>();
  for(int dx=-Px(25);dx<=Px(25);dx++){
   if(ModifierKeys.HasFlag(Keys.Alt)!=alt)throw new Exception("Alt changed during snap test");
   MoveTo(center-first.X+dx,15);
   if(trajectory.Count>0)maxJump=Math.Max(maxJump,Math.Abs(Left-center-trajectory[^1]));
   trajectory.Add(Left-center);
  }
  Console.WriteLine($"Snap 1px steps, Alt={alt}: largest jump {maxJump}px; {string.Join(',',trajectory)}");
  if(maxJump>2||trajectory[Px(25)+1]!=(alt?1:0))throw new Exception("Snap transition");
  End();
  foreach(int dpi in new[]{96,144,192}){
   Rectangle desktop=new(-2000,-800,2000,1600);
   Rectangle[] guides=[new(-1340,-410,400,320),new(-1332,-404,400,320)];
   if(Snap.Align(new(-1201,-159,400,320),desktop,[],dpi).Location!=new Point(-1200,-160))
    throw new Exception("Missed desktop center");
   int last=-1;
   for(int i=-40;i<=40;i++){
    var rect=Snap.Align(new(-1340+i,-410+i,400,320),desktop,guides,dpi);
    if(i>-40&&(rect.X-last is <0 or >2))throw new Exception("Jump between competing guides");
    if((i==0||i==8)&&rect.X!=-1340+i)throw new Exception("Missed snap");
    last=rect.X;
   }
  }
  Console.WriteLine("PASS competing snap guides, negative coordinates, 96/144/192 DPI");
  settings.SnapEnabled=false;
  Begin();
  var timer=Stopwatch.StartNew();
  var commits=new List<double>();
  var previous=Location;
  int inputs=0;
  while(timer.ElapsedMilliseconds<650){
   int dx=(int)timer.ElapsedMilliseconds/2;
   QueueMotion(new(first.X+dx+Px(95),first.Y+Px(25)));
   inputs++;
   Application.DoEvents();
   if(Location!=previous){
    commits.Add(timer.Elapsed.TotalMilliseconds);
    if(commits.Count>1&&Left<previous.X)throw new Exception("Backward movement");
    previous=Location;
   }
   Thread.SpinWait(5000);
  }
  var intervals=commits.Zip(commits.Skip(1),(a,b)=>b-a).Order().ToArray();
  if(intervals.Length<3)throw new Exception("No continuous movement");
  Console.WriteLine($"Queued {inputs} samples, {commits.Count} moves in {timer.ElapsedMilliseconds} ms, interval p50={intervals[intervals.Length/2]:F2} p95={intervals[intervals.Length*95/100]:F2} ms");
  var final=new Point(first.X+330,first.Y+2);
  QueueMotion(new(first.X+329+Px(95),first.Y+Px(25)));
  var up=PointToClient(new Point(final.X+Px(95),final.Y+Px(25)));
  OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,up.X,up.Y,0));
  void CheckEnd(Point expected){
   var timeout=Stopwatch.StartNew();
   do{
    Application.DoEvents();
    if(Location!=expected||scene?.Bounds!=Bounds||lifting||waitingForFrame||pendingCursor!=null)
     throw new Exception($"Unexpected post-release move {Bounds}, expected {expected}");
    Thread.Sleep(1);
   }while(timeout.ElapsedMilliseconds<70);
  }
  CheckEnd(final);
  Begin();
  QueueMotion(new(start.X+5,start.Y+6));
  QueueMotion(new(start.X+10,start.Y+12));
  OnMouseCaptureChanged(EventArgs.Empty);
  CheckEnd(new(final.X+10,final.Y+12));
  Console.WriteLine("PASS latest cursor on release and capture loss, no late movement");
  Begin();
  var sync=SynchronizationContext.Current;
  var ownerThread=Environment.CurrentManagedThreadId;
  bool wrongThread=false;
  void Moved(object? sender,EventArgs args)=>wrongThread|=Environment.CurrentManagedThreadId!=ownerThread;
  LocationChanged+=Moved;
  try{
   SynchronizationContext.SetSynchronizationContext(null);
   QueueMotion(new(start.X-10,start.Y));
   QueueMotion(new(start.X-20,start.Y));
   Thread.Sleep(65);
   if(Left!=initial.Left-10||wrongThread)throw new Exception("Queued frame bypassed the UI thread");
  }finally{SynchronizationContext.SetSynchronizationContext(sync);LocationChanged-=Moved;}
  var wait=Stopwatch.StartNew();
  while(wait.ElapsedMilliseconds<1000&&Left!=initial.Left-20){Application.DoEvents();Thread.Sleep(1);}
  if(Left!=initial.Left-20)throw new Exception("Missing queued frame");
  End();
  Console.WriteLine("PASS pending frames stay on UI thread without ambient context");
  Hide();
 }
}
