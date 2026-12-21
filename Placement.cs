namespace WinBox;
static class Placement {
 public static Rectangle Find(Rectangle area,IEnumerable<Rectangle> boxes,Point anchor,int dpi=96){
  int gap=Dpi.Px(12,dpi);
  var taken=boxes.Where(area.IntersectsWith).ToArray();
  int width=Math.Min(Dpi.Px(470,dpi),area.Width-2*gap),height=Math.Min(Dpi.Px(256,dpi),area.Height-2*gap);
  int left=area.Left+gap,top=area.Top+gap,right=area.Right-gap-width,bottom=area.Bottom-gap-height;
  var xs=new HashSet<int>{left,right,Math.Clamp(anchor.X-width/2,left,right)};
  var ys=new HashSet<int>{top,bottom,Math.Clamp(anchor.Y-height/2,top,bottom)};
  foreach(var r in taken){
   xs.UnionWith([r.Left,r.Right+gap,r.Left-gap-width,r.Right-width]);
   ys.UnionWith([r.Top,r.Bottom+gap,r.Top-gap-height,r.Bottom-height]);
  }
  int Overlap(Rectangle c,Rectangle b){
   var part=Rectangle.Intersect(c,Rectangle.Inflate(b,gap,gap));
   return part.Width*part.Height;
  }
  return (from x in xs where x>=left&&x<=right
          from y in ys where y>=top&&y<=bottom
          let c=new Rectangle(x,y,width,height)
          orderby taken.Sum(b=>Overlap(c,b)),taken.Count(b=>b.Location==c.Location),
                  Math.Abs(anchor.X-x-width/2)+Math.Abs(anchor.Y-y-height/2)
          select c).First();
 }
}
