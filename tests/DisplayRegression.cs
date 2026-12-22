using System.Text.Json;

namespace WinBox;

static class DisplayRegression {
 public static void Run(Settings settings,List<Fence> windows,string file){
  DisplayArea primary=new(new(0,0,1920,1032),96);
  DisplayArea secondary=new(new(1920,-520,2560,1528),144);
  DisplayArea[] dual=[primary,secondary];
  DisplayArea[] single=[primary];
  BoxPosition[] original=[new(13,352,877,663,96),new(13,18,873,322,96),
   new(2798,-491,774,848,144),new(3590,-491,869,848,144),new(1951,-491,830,848,144),new(902,19,550,996,96)];
  List<Layout> Make()=>original.Select(p=>{var b=new Layout();p.Apply(b);return b;}).ToList();
  var boxes=Make();
  BoxPosition[] Switch(DisplayArea[] screens){
   DisplayLayout.Arrange(boxes,screens);
   var positions=boxes.Select(BoxPosition.Read).ToArray();
   for(int i=0;i<positions.Length;i++){
    var p=positions[i];
    if(p.W<=0||p.H<=0||!screens.Any(d=>d.Area.Contains(p.Bounds)&&p.Dpi==d.Scale))
     throw new Exception($"Outside work area {p}");
    for(int j=0;j<i;j++)
     if(p.Bounds.IntersectsWith(positions[j].Bounds))throw new Exception($"Overlap {p} {positions[j]}");
   }
   DisplayLayout.Remember(boxes,DisplayLayout.Key(screens));
   return positions;
  }
  if(!Switch(dual).SequenceEqual(original))throw new Exception("Initial layout changed");
  var compact=Switch(single);
  Console.WriteLine("Single screen "+string.Join(" ",compact.Select(p=>p.Bounds)));
  foreach(var i in new[]{0,1,5})if(compact[i]!=original[i])throw new Exception("Unnecessary move");
  boxes[2].Closed=true;
  (boxes[2].Y,boxes[3].Y)=(boxes[3].Y,boxes[2].Y);
  var edited=Switch(single);
  boxes=JsonSerializer.Deserialize<List<Layout>>(JsonSerializer.Serialize(boxes))!;
  for(int i=0;i<10;i++){
   if(!Switch(dual).SequenceEqual(original)||!Switch(single).SequenceEqual(edited))
    throw new Exception("Profile drift");
  }
  Console.WriteLine("PASS retained positions, folded height, independent edits and restart, 10 round trips");
  boxes.RemoveAt(1);boxes.Add(new Layout{X=13,Y=352,Dpi=96});
  Switch(dual);Switch(single);
  Console.WriteLine("PASS create and remove between switches");
  foreach(int n in new[]{1,6,12,20}){
   boxes=Enumerable.Range(0,n).Select(i=>new Layout{X=3100,Y=130,W=850,H=660,Dpi=144,Closed=i%3==0}).ToList();
   Switch([new(new(0,0,1280,680),144)]);
   Switch([new(new(-1920,42,1920,988),96),new(new(0,0,2560,1520),192)]);
   Switch([new(new(50,0,1316,768),120)]);
   Switch([new(new(0,0,1080,1880),144)]);
  }
  Console.WriteLine("PASS crowded displays, scaled grid, left display, taskbar offsets and portrait");
  var actual=DisplayLayout.Current();
  if(actual.Length<2)return;
  var main=actual.Single(s=>s.Area==Screen.PrimaryScreen!.WorkingArea);
  settings.Boxes=Make();
  windows.Clear();
  Program.ApplyDisplays(actual,true);
  var initial=settings.Boxes.Select(BoxPosition.Read).ToArray();
  try{
   foreach(var box in settings.Boxes){
    var window=new Fence(box);windows.Add(window);window.Show();window.Attach();
   }
   foreach(var screens in new[]{new[]{main},actual}){
    Program.ApplyDisplays(screens,false);
    Application.DoEvents();
    var saved=JsonSerializer.Deserialize<Settings>(File.ReadAllText(file))!;
    for(int i=0;i<windows.Count;i++){
     var rect=windows[i].Bounds;
     if(rect!=BoxPosition.Read(saved.Boxes[i]).Bounds||windows[i].DeviceDpi!=saved.Boxes[i].Dpi||
        !screens.Any(s=>s.Area.Contains(rect))||windows.Take(i).Any(w=>w.Bounds.IntersectsWith(rect)))
      throw new Exception($"Window {i} differs from saved layout {rect} {BoxPosition.Read(saved.Boxes[i])}");
    }
    Console.WriteLine($"PASS {screens.Length} display layout, six HWNDs, geometry, DPI and saved positions");
   }
   if(!settings.Boxes.Select(BoxPosition.Read).SequenceEqual(initial))throw new Exception("Window layout drift");
  }finally{foreach(var window in windows)window.Close();}
 }
}
