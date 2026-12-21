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
 // Ease into each guide and taper to zero at the midpoint between competing
 // guides. A one-pixel pointer step can then move the box by at most two.
 struct Guides(int range,int strength){
  int before=range*2,after=range*2;
  void Pick(int delta){
   if(delta<=0)before=Math.Min(before,-delta);
   if(delta>=0)after=Math.Min(after,delta);
  }
  public void Add(int start,int length,int low,int high,int gap=0){
   Pick(low-start);
   Pick(low+(high-low-length)/2-start);
   Pick(high-length-start);
   if(gap==0)return;
   Pick(high+gap-start);
   Pick(low-gap-length-start);
  }
  public readonly int Shift(){
   int d=Math.Min(before,after);
   if(d>=range)return 0;
   int pull=Math.Min(Math.Min(d,strength),Math.Min(range-d,Math.Abs(before-after)/2));
   return before<after?-pull:pull;
  }
 }
 public static Rectangle Align(Rectangle r,Rectangle area,ReadOnlySpan<Rectangle> neighbors,int dpi=96){
  int gap=Dpi.Px(12,dpi);
  var x=new Guides(Dpi.Px(10,dpi),Dpi.Px(3,dpi));
  var y=x;
  x.Add(r.Left,r.Width,area.Left,area.Right);
  y.Add(r.Top,r.Height,area.Top,area.Bottom);
  foreach(var n in neighbors){
   x.Add(r.Left,r.Width,n.Left,n.Right,gap);
   y.Add(r.Top,r.Height,n.Top,n.Bottom,gap);
  }
  r.Offset(x.Shift(),y.Shift());return r;
 }
}
