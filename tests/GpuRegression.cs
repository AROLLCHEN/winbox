using System.Diagnostics;
using System.Drawing.Imaging;
using System.Reflection;
using System.Runtime.InteropServices;

namespace WinBox;

// Run explicitly on a Windows machine with a hardware Direct3D 11 adapter.
static class GpuRegression {
 public static void Run(Settings settings){
  var walls=(Dictionary<Rectangle,(string,Bitmap)>)typeof(Glass).GetField("walls",BindingFlags.Static|BindingFlags.NonPublic)!.GetValue(null)!;
  var screen=new Rectangle(-1800,-520,1800,1200);
  using var image=new Bitmap(screen.Width,screen.Height,PixelFormat.Format32bppPArgb);
  var random=new Random(17);
  var colors=new int[image.Width*image.Height];
  for(int i=0;i<colors.Length;i++)colors[i]=random.Next(1<<24)|unchecked((int)0xff000000);
  var data=image.LockBits(new(Point.Empty,image.Size),ImageLockMode.WriteOnly,image.PixelFormat);
  Marshal.Copy(colors,0,data.Scan0,colors.Length);image.UnlockBits(data);
  walls[screen]=("noise",image);
  using var lens=new LiquidGlass();
  byte[] Render(Rectangle bounds,int radius,bool gpu){
   settings.GpuAcceleration=gpu;
   using var target=new Bitmap(bounds.Width,bounds.Height,PixelFormat.Format32bppPArgb);
   using(var g=Graphics.FromImage(target))lens.Paint(g,bounds,radius);
   if(lens.UsedGpu!=(settings.Liquid&&gpu&&screen.Contains(bounds)))
    throw new Exception("Unexpected backend: "+GlassGpu.Failure);
   var bytes=new byte[bounds.Width*bounds.Height*4];
   var bits=target.LockBits(new(Point.Empty,target.Size),ImageLockMode.ReadOnly,target.PixelFormat);
   Marshal.Copy(bits.Scan0,bytes,0,bytes.Length);target.UnlockBits(bits);
   return bytes;
  }
  foreach(var (w,h,r,t) in new[]{(539,353,18,100),(720,626,40,35),(705,384,27,90),(260,52,0,0),(937,753,60,62)}){
   settings.Transparency=t;
   var bounds=new Rectangle(screen.Left+113,screen.Top+62,w,h);
   var cpu=Render(bounds,r,false);var gpu=Render(bounds,r,true);
   int worst=0,different=0;
   for(int i=0;i<cpu.Length;i++){
    int delta=Math.Abs((int)cpu[i]-gpu[i]);
    worst=Math.Max(worst,delta);if(delta!=0)different++;
   }
   Console.WriteLine($"{GlassGpu.Adapter} {w}x{h}, radius={r}, transparency={t}%: max channel delta={worst}, different={different}/{cpu.Length}");
   if(worst>2)throw new Exception("Glass rendering diverged");
   var moved=bounds;moved.Offset(39,20);Render(moved,r,true);
   if(!gpu.SequenceEqual(Render(bounds,r,true)))throw new Exception("Drag left residue");
  }
  var box=new Rectangle(screen.Left+120,screen.Top+96,720,626);
  settings.Transparency=100;
  settings.Liquid=false;
  Render(box,18,true);
  settings.Liquid=true;
  Render(new Rectangle(-30,40,260,152),18,true);
  Render(box,18,true);
  Console.WriteLine("PASS normal mode, fallback across screen boundary, GPU re-entry");
  using var menu=Program.Menu();
  var options=menu.Items.OfType<ToolStripMenuItem>().Single(item=>item.Text=="设置");
  var toggle=options.DropDownItems.OfType<ToolStripMenuItem>().Single(item=>item.Text=="GPU 加速");
  toggle.PerformClick();
  if(Program.UseGpu||GlassGpu.Adapter!=null)throw new Exception("GPU toggle did not release the device");
  Render(box,18,false);
  toggle.PerformClick();
  if(!Program.UseGpu)throw new Exception("GPU toggle did not re-enable rendering");
  Render(box,18,true);
  Console.WriteLine("PASS menu toggle off/on, resource release and reinitialization");
  foreach(var size in new[]{new Size(720,626),new Size(1080,939)}){
   using var target=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppPArgb);
   using var g=Graphics.FromImage(target);
   foreach(bool gpu in new[]{false,true}){
    settings.GpuAcceleration=gpu;
    var times=new double[80];
    for(int i=-15;i<times.Length;i++){
     var bounds=new Rectangle(screen.Left+100+i*2,screen.Top+100+i,size.Width,size.Height);
     long start=Stopwatch.GetTimestamp();
     lens.Paint(g,bounds,18);
     if(i>=0)times[i]=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
     if(lens.UsedGpu!=gpu)throw new Exception("Wrong benchmark backend: "+GlassGpu.Failure);
    }
    Array.Sort(times);
    Console.WriteLine($"{size.Width}x{size.Height} glass drag {(gpu?"GPU":"CPU")} p50={times[40]:F3} ms p95={times[76]:F3} ms");
   }
  }
  walls.Clear();
 }
}
