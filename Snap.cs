namespace WinBox;

[Flags] enum Edge {None=0,Left=1,Right=2,Top=4,Bottom=8}
static class Snap {
 public static Edge Hit(Point p,Size size,bool closed){
  int margin=7;
  bool corner=(p.X<19||p.X>=size.Width-19)&&(p.Y<19||p.Y>=size.Height-19);
  if(corner&&!closed)margin=19;
  var x=p.X<margin?Edge.Left:p.X>=size.Width-margin?Edge.Right:Edge.None;
  var y=closed?Edge.None:p.Y<margin?Edge.Top:p.Y>=size.Height-margin?Edge.Bottom:Edge.None;
  return x|y;
 }
 public static Rectangle Resize(Rectangle r,Edge edge,int dx,int dy,Rectangle area,IEnumerable<Rectangle> neighbors,bool snap){
  int l=r.Left,t=r.Top,right=r.Right,bottom=r.Bottom;
  int Adjust(int value,int limit,bool leading,bool horizontal){
   if(!snap)return value;
   int best=Threshold+1;
   void Pick(int target){if(Math.Abs(target-value)<Math.Abs(best))best=target-value;}
   Pick(limit);
   foreach(var n in neighbors){
    int low=horizontal?n.Left:n.Top,high=horizontal?n.Right:n.Bottom;
    Pick(leading?low:high);Pick(leading?high+Gap:low-Gap);
   }
   return Math.Abs(best)<=Threshold?value+best:value;
  }
  if(edge.HasFlag(Edge.Left))l=Math.Clamp(Adjust(l+dx,area.Left,true,true),Math.Min(area.Left,right-260),right-260);
  if(edge.HasFlag(Edge.Right))right=Math.Clamp(Adjust(right+dx,area.Right,false,true),l+260,Math.Max(l+260,area.Right));
  if(edge.HasFlag(Edge.Top))t=Math.Clamp(Adjust(t+dy,area.Top,true,false),Math.Min(area.Top,bottom-152),bottom-152);
  if(edge.HasFlag(Edge.Bottom))bottom=Math.Clamp(Adjust(bottom+dy,area.Bottom,false,false),t+152,Math.Max(t+152,area.Bottom));
  return Rectangle.FromLTRB(l,t,right,bottom);
 }
 const int Gap=12,Threshold=10;
 public static Rectangle Align(Rectangle r,Rectangle area,IEnumerable<Rectangle> neighbors,bool resize){
  int dx=Threshold+1,dy=Threshold+1;
  static void Pick(ref int best,int delta){
   if(Math.Abs(delta)<Math.Abs(best))best=delta;
  }
  void Axis(ref int shift,int start,int end,int low,int high,bool desktop){
   if(!resize){
    Pick(ref shift,low-start);
    Pick(ref shift,(low+high-start-end)/2);
    if(!desktop)Pick(ref shift,high+Gap-start);
   }
   Pick(ref shift,high-end);
   if(!desktop)Pick(ref shift,low-Gap-end);
  }
  Axis(ref dx,r.Left,r.Right,area.Left,area.Right,true);
  Axis(ref dy,r.Top,r.Bottom,area.Top,area.Bottom,true);
  foreach(var n in neighbors){
   Axis(ref dx,r.Left,r.Right,n.Left,n.Right,false);
   Axis(ref dy,r.Top,r.Bottom,n.Top,n.Bottom,false);
  }
  if(Math.Abs(dx)>Threshold)dx=0;
  if(Math.Abs(dy)>Threshold)dy=0;
  if(resize)return new(r.X,r.Y,r.Width+dx,r.Height+dy);
  r.Offset(dx,dy);return r;
 }
}
