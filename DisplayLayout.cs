namespace WinBox;

readonly record struct BoxPosition(int X,int Y,int W,int H,int Dpi){
 [System.Text.Json.Serialization.JsonIgnore]
 public Rectangle Bounds=>new(X,Y,W,H);
 public static BoxPosition Read(Layout b)=>new(b.X,b.Y,b.W,b.H,b.Dpi);
 public void Apply(Layout b){
  (b.X,b.Y,b.W,b.H,b.Dpi)=(X,Y,W,H,Dpi);
  b.ReferenceSize=(W,H,Dpi);
 }
}

readonly record struct DisplayArea(Rectangle Area,int Scale){
 public int Px(int value)=>Dpi.Px(value,Scale);
 public int Capacity=>Math.Max(1,Area.Width/Px(260)*(Area.Height/Px(152)));
}

static class DisplayLayout {
 public static DisplayArea[] Current()=>Screen.AllScreens
  .Select(s=>new DisplayArea(s.WorkingArea,Dpi.For(s)))
  .Where(s=>s.Area.Width>0&&s.Area.Height>0).Distinct()
  .OrderBy(s=>s.Area.X).ThenBy(s=>s.Area.Y).ToArray();
 public static string Key(DisplayArea[] screens)=>string.Join("|",screens.Select(s=>
  $"{s.Area.X},{s.Area.Y},{s.Area.Width},{s.Area.Height},{s.Scale}"));
 public static void Remember(IEnumerable<Layout> boxes,string key){
  foreach(var b in boxes)b.Positions[key]=BoxPosition.Read(b);
 }
 static long Area(Rectangle r)=>(long)r.Width*r.Height;
 public static void Arrange(List<Layout> boxes,DisplayArea[] screens){
  if(screens.Length==0)return;
  string key=Key(screens);
  var groups=screens.ToDictionary(s=>s,_=>new List<(Layout Box,BoxPosition Want)>());
  // Reserve saved positions first. A newly created box must not displace
  // a box that is returning to its original monitor.
  foreach(var b in boxes.OrderByDescending(b=>b.Positions.ContainsKey(key))){
   var want=b.Positions.GetValueOrDefault(key,BoxPosition.Read(b));
   var display=screens.OrderByDescending(s=>Area(Rectangle.Intersect(want.Bounds,s.Area)))
    .ThenBy(s=>groups[s].Count/(double)s.Capacity).First();
   groups[display].Add((b,want));
  }
  foreach(var (display,items) in groups){
   while(items.Count>display.Capacity){
    var spare=screens.MaxBy(s=>s.Capacity-groups[s].Count);
    if(groups[spare].Count>=spare.Capacity)break;
    groups[spare].Add(items[^1]);items.RemoveAt(items.Count-1);
   }
  }
  foreach(var (display,items) in groups)Pack(display,items);
 }
 static void Pack(DisplayArea d,List<(Layout Box,BoxPosition Want)> items){
  var a=d.Area;
  int minW=Math.Min(a.Width,d.Px(260)),minH=Math.Min(a.Height,d.Px(152)),gap=d.Px(12);
  var fixedBoxes=new List<Rectangle>();
  var pending=new List<(Layout Box,Rectangle Rect)>();
  // Reserve the expanded height even for a folded box.
  foreach(var (box,pos) in items){
   double factor=pos.Dpi>0?(double)d.Scale/pos.Dpi:1;
   var r=new Rectangle(pos.X,pos.Y,Math.Clamp((int)Math.Round(pos.W*factor),minW,a.Width),
    Math.Clamp((int)Math.Round(pos.H*factor),minH,a.Height));
   if(a.Contains(r)&&!fixedBoxes.Any(r.IntersectsWith)){
    fixedBoxes.Add(r);Assign(box,r);
   }else pending.Add((box,r));
  }
  void Assign(Layout box,Rectangle r)=>new BoxPosition(r.X,r.Y,r.Width,r.Height,d.Scale).Apply(box);
  if(pending.Count==0)return;
  // A free side strip can hold a neat column without narrowing every box
  // just because we need less height. Keep the old left-to-right order.
  bool FillStrip(){
   if(fixedBoxes.Count==0||pending.Count<2)return false;
   int left=fixedBoxes.Max(r=>r.Right)+gap,right=fixedBoxes.Min(r=>r.Left)-gap;
   int width=Math.Max(a.Right-left,right-a.Left)-gap;
   int height=(a.Height-gap)/pending.Count-gap;
   if(width<minW||height<minH)return false;
   int x=a.Right-left>=right-a.Left?left:a.Left+gap;
   int y=a.Top+gap;
   foreach(var (box,r) in pending.OrderBy(t=>t.Rect.Y).ThenBy(t=>t.Rect.X)){
    Assign(box,new(x,y,Math.Min(width,r.Width),Math.Min(height,r.Height)));
    y+=height+gap;
   }
   return true;
  }
  pending.Sort((x,y)=>Area(y.Rect).CompareTo(Area(x.Rect)));
  // Try the original sizes first, then shrink only the displaced boxes.
  for(int percent=100;percent>=0&&items.Count<=d.Capacity;percent-=5){
   if(percent==95&&FillStrip())return;
   var used=new List<Rectangle>(fixedBoxes);
   foreach(var (_,r) in pending){
    int w=Math.Max(minW,r.Width*percent/100),h=Math.Max(minH,r.Height*percent/100);
    int x=Math.Clamp(r.X,a.Left,a.Right-w),y=Math.Clamp(r.Y,a.Top,a.Bottom-h);
    var xs=new HashSet<int>{x,a.Left,a.Right-w};
    var ys=new HashSet<int>{y,a.Top,a.Bottom-h};
    foreach(var u in used){
     xs.Add(u.Right+gap);xs.Add(u.Left-gap-w);
     ys.Add(u.Bottom+gap);ys.Add(u.Top-gap-h);
    }
    var best=(from left in xs where left>=a.Left&&left+w<=a.Right
              from top in ys where top>=a.Top&&top+h<=a.Bottom
              let rect=new Rectangle(left,top,w,h)
              let padded=Rectangle.Inflate(rect,gap,gap)
              where !used.Any(padded.IntersectsWith)
              orderby Math.Abs(left-x)+Math.Abs(top-y)
              select rect).FirstOrDefault();
    if(best.IsEmpty)break;
    used.Add(best);
   }
   if(used.Count!=items.Count)continue;
   for(int i=0;i<pending.Count;i++)Assign(pending[i].Box,used[fixedBoxes.Count+i]);
   return;
  }
  // A full screen needs a new grid. Prefer cells close to the 260:152
  // minimum aspect ratio and remove gutters before reducing minimum sizes.
  int n=items.Count;
  int Rows(int cols)=>(n+cols-1)/cols;
  int columns=Enumerable.Range(1,n).MaxBy(c=>Math.Min(a.Width/c/(double)minW,a.Height/Rows(c)/(double)minH));
  int rows=Rows(columns);
  int gx=Math.Clamp((a.Width-columns*minW)/Math.Max(1,columns-1),0,gap);
  int gy=Math.Clamp((a.Height-rows*minH)/Math.Max(1,rows-1),0,gap);
  int cellWidth=(a.Width+gx)/columns-gx,cellHeight=(a.Height+gy)/rows-gy;
  int index=0;
  foreach(var (box,_) in items.OrderBy(t=>t.Want.Y).ThenBy(t=>t.Want.X)){
   Assign(box,new(a.X+index%columns*(cellWidth+gx),a.Y+index/columns*(cellHeight+gy),cellWidth,cellHeight));
   index++;
  }
 }
}
