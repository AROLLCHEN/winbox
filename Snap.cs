namespace WinBox;

static class Snap {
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
