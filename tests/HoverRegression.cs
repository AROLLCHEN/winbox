namespace WinBox;

partial class Fence {
 void VerifyHover(Settings settings,Action<bool,string> check){
  var originalSize=ClientSize;
  var originalLiquid=settings.Liquid;
  var originalTransparency=settings.Transparency;
  settings.Transparency=90;
  foreach(bool liquid in new[]{false,true})
  foreach(int dpi in new[]{96,144})
  foreach(bool details in new[]{true,false}){
   settings.Liquid=liquid;
   ApplyDpi(dpi);ClientSize=new(Px(538),Px(626));SetDetails(details);
   mouse=new(-1,-1);ClearItems();SelectItem(0,Keys.None);
   using var surface=new Bitmap(Width,Height);
   using var g=Graphics.FromImage(surface);
   Frame(g);
   using var clean=(Bitmap)surface.Clone();
   var pending=new List<Rectangle>();
   void Collect(object? sender,InvalidateEventArgs e)=>pending.Add(e.InvalidRect);
   void Move(Point point){
    OnMouseMove(new MouseEventArgs(MouseButtons.None,0,point.X,point.Y,0));
    // Only present the areas Windows was asked to repaint.
    foreach(var rect in pending)Frame(g,rect);
    pending.Clear();
   }
   int Difference(Rectangle r){
    int count=0;
    for(int y=r.Top;y<r.Bottom;y++)for(int x=r.Left;x<r.Right;x++)
     if(surface.GetPixel(x,y)!=clean.GetPixel(x,y))count++;
    return count;
   }
   var a=Tile(1);var b=Tile(4);
   string label=$"liquid={liquid}, details={details}, dpi={dpi}";
   Invalidated+=Collect;
   try{
    Move(new(a.Left+Px(40),a.Top+Px(16)));
    check(Difference(a)>0,"visible hover "+label);
    Move(new(a.Left+Px(40),a.Bottom-1));
    Move(new(b.Left+Px(40),b.Top+Px(16)));
    int stale=Difference(a);
    check(stale==0&&Difference(b)>0,$"cross gap, stale pixels={stale} "+label);
    Move(new(b.Right-1,b.Top+Px(16)));
    Move(new(Width-1,b.Top+Px(16)));
    check(Difference(b)==0&&Difference(Tile(0))==0,"clear at edge and keep selection "+label);
   }finally{Invalidated-=Collect;}
  }
  settings.Liquid=originalLiquid;settings.Transparency=originalTransparency;
  ApplyDpi(96);ClientSize=originalSize;ClearItems();mouse=new(-1,-1);
 }
}
