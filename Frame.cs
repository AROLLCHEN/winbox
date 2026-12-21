using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
namespace WinBox;

partial class Fence {
 // A retained opaque frame handles expose events. Compare interaction state only
 // for visible slots so multi-select and moving the pointer never scan the folder.
 readonly record struct Scene(Rectangle Bounds,int Dpi,int Version,Palette Style,int Alpha,bool Liquid,
  bool Gpu,int Radius,bool Bright,string Title,string? Folder,bool Back,bool Closed,bool Details,int Sort,bool Descending,
  int Scroll,int Count,int Button,bool Drop,bool Unavailable,Rectangle Marquee,string? Edit);
 Scene? scene;
 Bitmap? frame;
 readonly record struct Slot(string Path,Metadata Info,bool Selected,bool Hover);
 Slot[] slots=[];
 readonly Dictionary<string,(Metadata Info,Bitmap Image)> labels=[];
 readonly Queue<string> labelOrder=[];
 (Size,int,bool,Color) labelStyle;
 void ClearLabels(){
  foreach(var label in labels.Values)label.Image.Dispose();
  labels.Clear();labelOrder.Clear();
 }
 void DisposeFrame(){
  frame?.Dispose();frame=null;ClearLabels();
 }
 protected override void OnPaintBackground(PaintEventArgs e){} // The frame covers the entire clip.
 protected override void OnPaint(PaintEventArgs e){
  if(Width<=0||Height<=0||dragSurface!=null)return;
  if(frame?.Size!=ClientSize){
   frame?.Dispose();frame=new Bitmap(Width,Height,PixelFormat.Format32bppPArgb);scene=null;
  }
  RenderFrame(frame,Bounds);
  var canvas=e.Graphics;
  var state=canvas.Save();
  canvas.CompositingMode=CompositingMode.SourceCopy;
  canvas.DrawImageUnscaled(frame,0,0);
  canvas.Restore(state);
 }
 void RenderFrame(Bitmap destination,Rectangle target){
  bool bright=dragBright??Glass.IsBright(target,!dark);
  int button=ButtonRect(Px(10)).Contains(mouse)?1:ButtonRect(Width-Px(82)).Contains(mouse)?2:
   ButtonRect(Width-Px(45)).Contains(mouse)?3:0;
  var next=new Scene(target,uiDpi,Glass.Version,Program.Current,Program.Transparency,Program.Liquid,Program.UseGpu,
   b.Radius,bright,b.Name,current,history.Count>0,b.Closed,b.Details,b.SortColumn,b.Descending,scroll,
   paths.Count,button,over,unavailable,mode==4?marquee:Rectangle.Empty,editingPath);
  bool full=scene!=next;
  bool rebuild=scene is not Scene last||last.Bounds.Size!=target.Size||(last with { Bounds=target })!=next;
  int first=scroll*Columns,count=b.Closed?0:Math.Clamp(paths.Count-first,0,Page*Columns);
  if(slots.Length!=count){slots=new Slot[count];full=rebuild=true;}
  var dirty=full?ClientRectangle:Rectangle.Empty;
  // Match OnMouseMove's invalidation at the gaps between rows and icons.
  int hovered=Hit(mouse);
  for(int j=0;j<count;j++){
   string path=paths[first+j];
   var slot=new Slot(path,metadata.GetValueOrDefault(path),selected.Contains(path),first+j==hovered);
   if(slots[j]==slot)continue;
   rebuild=true;
   slots[j]=slot;
   if(!full){
    var tile=Tile(first+j);
    dirty=dirty.IsEmpty?tile:Rectangle.Union(dirty,tile);
   }
  }
  if(!dirty.IsEmpty){
   if(dragSurface!=null){
    if(rebuild){
     using(var content=Graphics.FromImage(destination)){
      content.Clear(Color.Transparent);content.SmoothingMode=SmoothingMode.AntiAlias;
      DrawContent(content,ClientRectangle,bright);
     }
     dragSurface.CacheContent();
    }
    lens.RenderBackground(destination,target,Px(b.Radius));
    dragSurface.Composite();
    scene=next;return;
   }
   using var g=Graphics.FromImage(destination);
   if(!full)g.SetClip(dirty);
   DrawBox(g,dirty,bright,target);scene=next;
  }
 }
 void DrawFile(Graphics g,string path,Rectangle r,Color ink){
  var style=(r.Size,uiDpi,b.Details,ink);
  if(labelStyle!=style){ClearLabels();labelStyle=style;}
  bool editing=editingPath==path;
  var info=metadata.GetValueOrDefault(path);
  if(!editing&&labels.TryGetValue(path,out var cached)&&cached.Info==info){
   g.DrawImageUnscaled(cached.Image,r.Location);return;
  }
  var image=new Bitmap(r.Width,r.Height,PixelFormat.Format32bppPArgb);
  using(var canvas=Graphics.FromImage(image)){
   canvas.SmoothingMode=SmoothingMode.AntiAlias;
   if(b.Details)DrawDetails(canvas,path,new(Point.Empty,r.Size),ink);
   else{
    int y=(r.Height-Px(58))/2;
    canvas.DrawImage(IconFor(path),(r.Width-Px(32))/2,y,Px(32),Px(32));
    string name=Path.GetFileName(path);
    if(name.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)||name.EndsWith(".url",StringComparison.OrdinalIgnoreCase))name=Path.GetFileNameWithoutExtension(name);
    if(!editing)Glass.Text(canvas,name,body,new(Px(4),y+Px(37),r.Width-Px(8),Px(21)),ink);
   }
  }
  g.DrawImageUnscaled(image,r.Location);
  if(editing){image.Dispose();return;}
  if(labels.TryGetValue(path,out var prior))prior.Image.Dispose();
  else labelOrder.Enqueue(path);
  labels[path]=(info,image);
  // Cap the cache at three pages or 8 MiB. Dictionary slots can be reused
  // immediately, so enumeration order isn't a valid eviction order.
  int limit=Math.Clamp(3*Page*Columns,1,Math.Max(1,2048*1024/(r.Width*r.Height)));
  while(labels.Count>limit){
   var key=labelOrder.Dequeue();
   labels[key].Image.Dispose();labels.Remove(key);
  }
 }
}
