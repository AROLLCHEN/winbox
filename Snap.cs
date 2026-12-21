namespace WinBox;

[Flags] enum Edge {None=0,Left=1,Right=2,Top=4,Bottom=8}
static class Snap {
 public static Edge Hit(Point p,Size size,bool closed,int dpi=96){
  int margin=Dpi.Px(7,dpi),grip=Dpi.Px(19,dpi);
  bool corner=(p.X<grip||p.X>=size.Width-grip)&&(p.Y<grip||p.Y>=size.Height-grip);
  if(corner&&!closed)margin=grip;
  var x=p.X<margin?Edge.Left:p.X>=size.Width-margin?Edge.Right:Edge.None;
  var y=closed?Edge.None:p.Y<margin?Edge.Top:p.Y>=size.Height-margin?Edge.Bottom:Edge.None;
  return x|y;
 }
 public static Rectangle Resize(Rectangle r,Edge edge,int dx,int dy,Rectangle area,IEnumerable<Rectangle> neighbors,bool snap,int dpi=96){
  int gap=Dpi.Px(12,dpi),threshold=Dpi.Px(10,dpi);
  int minW=Math.Min(area.Width,Dpi.Px(260,dpi)),minH=Math.Min(area.Height,Dpi.Px(152,dpi));
  int l=r.Left,t=r.Top,right=r.Right,bottom=r.Bottom;
  int Adjust(int value,int limit,bool leading,bool horizontal){
   if(!snap)return value;
   int best=threshold+1;
   void Pick(int target){if(Math.Abs(target-value)<Math.Abs(best))best=target-value;}
   Pick(limit);
   foreach(var n in neighbors){
    int low=horizontal?n.Left:n.Top,high=horizontal?n.Right:n.Bottom;
    Pick(leading?low:high);Pick(leading?high+gap:low-gap);
   }
   return Math.Abs(best)<=threshold?value+best:value;
  }
  if(edge.HasFlag(Edge.Left))l=Math.Clamp(Adjust(l+dx,area.Left,true,true),Math.Min(area.Left,right-minW),right-minW);
  if(edge.HasFlag(Edge.Right))right=Math.Clamp(Adjust(right+dx,area.Right,false,true),l+minW,Math.Max(l+minW,area.Right));
  if(edge.HasFlag(Edge.Top))t=Math.Clamp(Adjust(t+dy,area.Top,true,false),Math.Min(area.Top,bottom-minH),bottom-minH);
  if(edge.HasFlag(Edge.Bottom))bottom=Math.Clamp(Adjust(bottom+dy,area.Bottom,false,false),t+minH,Math.Max(t+minH,area.Bottom));
  return Rectangle.FromLTRB(l,t,right,bottom);
 }
 public static Rectangle Align(Rectangle r,Rectangle area,IEnumerable<Rectangle> neighbors,bool resize,int dpi=96){
  int gap=Dpi.Px(12,dpi),threshold=Dpi.Px(10,dpi);
  int dx=threshold+1,dy=threshold+1;
  static void Pick(ref int best,int delta){
   if(Math.Abs(delta)<Math.Abs(best))best=delta;
  }
  void Axis(ref int shift,int start,int end,int low,int high,bool desktop){
   if(!resize){
    Pick(ref shift,low-start);
    Pick(ref shift,(low+high-start-end)/2);
    if(!desktop)Pick(ref shift,high+gap-start);
   }
   Pick(ref shift,high-end);
   if(!desktop)Pick(ref shift,low-gap-end);
  }
  Axis(ref dx,r.Left,r.Right,area.Left,area.Right,true);
  Axis(ref dy,r.Top,r.Bottom,area.Top,area.Bottom,true);
  foreach(var n in neighbors){
   Axis(ref dx,r.Left,r.Right,n.Left,n.Right,false);
   Axis(ref dy,r.Top,r.Bottom,n.Top,n.Bottom,false);
  }
  if(Math.Abs(dx)>threshold)dx=0;
  if(Math.Abs(dy)>threshold)dy=0;
  if(resize)return new(r.X,r.Y,r.Width+dx,r.Height+dy);
  r.Offset(dx,dy);return r;
 }
}
