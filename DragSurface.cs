using System.Drawing.Imaging;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace WinBox;

partial class Fence {
 const int ExStyle=-20,Layered=0x80000;
 [DllImport("user32")] static extern int SetWindowLongW(nint hwnd,int index,int value);
 DragSurface? dragSurface;
 bool? dragBright;
 bool useNormalMove;

 void MoveBox(Point cursor){
  if(!raised&&cursor==start)return;
  RaiseForDrag();
  if(dragScreen==null||!dragScreen.Bounds.Contains(cursor))dragScreen=Screen.FromPoint(cursor);
  var screen=dragScreen;
  int dpi=Dpi.For(screen);
  ScaleBox(b,dpi);
  var target=new Rectangle(cursor.X-(int)Math.Round((start.X-initial.X)*(double)dpi/dragDpi),
   cursor.Y-(int)Math.Round((start.Y-initial.Y)*(double)dpi/dragDpi),b.W,b.Closed?Dpi.Px(52,dpi):b.H);
  target=Program.Align(this,target,screen,dpi);
  b.X=target.X;b.Y=target.Y;
  Place(screen);
 }

 // UpdateLayeredWindow lets DWM consume the new screen coordinates and all
 // corresponding pixels together, even when WM_PAINT is delayed by mouse input.
 bool PresentDrag(Rectangle target){
  if(useNormalMove)return false;
  if(dragSurface!=null&&Bounds==target&&scene?.Bounds==target)return true;
  if(dragSurface==null){
   dragSurface=DragSurface.Create(target.Size);
   if(dragSurface==null){useNormalMove=true;return false;}
   scene=null;
  }
  RenderFrame(dragSurface.Image,target);
  int style=GetWindowLongW(Handle,ExStyle);
  if((style&Layered)==0)SetWindowLongW(Handle,ExStyle,style|Layered);
  if(dragSurface.Present(Handle,target.Location)){
   // This API can move the HWND without sending WM_WINDOWPOSCHANGED.
   if(Location!=target.Location)UpdateBounds();
   return true;
  }
  useNormalMove=true;
  return false;
 }
 void EndPresentation(){
  if(dragSurface==null)return;
  var surface=dragSurface;
  dragSurface=null;scene=null;
  int style=GetWindowLongW(Handle,ExStyle);
  if((style&Layered)!=0)SetWindowLongW(Handle,ExStyle,style&~Layered);
  surface.Dispose();
 }
 protected override void OnHandleDestroyed(EventArgs e){
  CancelMotion();
  dragSurface?.Dispose();dragSurface=null;scene=null;
  base.OnHandleDestroyed(e);
 }
}

// A single top-down DIB per drag, selected into a memory DC. GDI+ draws
// directly into its storage without allocating another bitmap on every move.
sealed class DragSurface:IDisposable {
 [StructLayout(LayoutKind.Sequential)]
 struct Header {
  public uint Size;
  public int Width,Height;
  public ushort Planes,Bits;
  public uint Compression,Bytes;
  public int DpiX,DpiY;
  public uint Colors,Important;
 }
 [DllImport("gdi32")] static extern nint CreateCompatibleDC(nint source);
 [DllImport("gdi32")] static extern nint CreateDIBSection(nint dc,in Header header,uint usage,out nint bits,nint section,uint offset);
 [DllImport("gdi32")] static extern nint SelectObject(nint dc,nint obj);
 [DllImport("gdi32")] static extern bool DeleteObject(nint obj);
 [DllImport("gdi32")] static extern bool DeleteDC(nint dc);
 [DllImport("user32")] static extern bool UpdateLayeredWindow(nint hwnd,nint screen,in Point dest,in Size size,nint dc,in Point source,uint key,nint blend,uint flags);
 readonly nint dc,bitmap,previous,bits;
 public Bitmap Image{get;}
 readonly record struct Pixel(int Index,uint Color);
 readonly List<Pixel> content=[];
 DragSurface(nint dc,nint bitmap,nint previous,nint bits,Bitmap image){
  this.dc=dc;this.bitmap=bitmap;this.previous=previous;this.bits=bits;Image=image;
 }
 // After GDI+ has finished drawing into the DIB, retain just the pixels
 // occupied by text, icons and controls. The rest is bare wallpaper.
 unsafe Span<uint> Pixels=>new((void*)bits,Image.Width*Image.Height);
 public void CacheContent(){
  content.Clear();
  var pixels=Pixels;
  for(int i=0;i<pixels.Length;i++){
   if(pixels[i]!=0)content.Add(new(i,pixels[i]));
  }
 }
 [MethodImpl(MethodImplOptions.AggressiveOptimization)]
 public void Composite(){
  // Premultiplied source over opaque glass, two channels per multiply.
  static uint Scale(uint pair,uint weight){
   const uint mask=0x00ff00ff;
   uint v=(pair&mask)*weight+0x00800080;
   return ((v+((v>>8)&mask))>>8)&mask;
  }
  var pixels=Pixels;
  foreach(var p in CollectionsMarshal.AsSpan(content)){
   uint bg=pixels[p.Index],weight=255-(p.Color>>24);
   pixels[p.Index]=p.Color+Scale(bg,weight)+(Scale(bg>>8,weight)<<8);
  }
 }
 public static DragSurface? Create(Size size){
  var header=new Header{Size=(uint)Marshal.SizeOf<Header>(),Width=size.Width,Height=-size.Height,Planes=1,Bits=32};
  nint dc=CreateCompatibleDC(0);
  if(dc==0)return null;
  nint bitmap=CreateDIBSection(dc,header,0,out var bits,0,0);
  nint previous=bitmap!=0?SelectObject(dc,bitmap):0;
  if(previous!=0&&previous!=-1){
   try{
    var image=new Bitmap(size.Width,size.Height,size.Width*4,PixelFormat.Format32bppPArgb,bits);
    return new(dc,bitmap,previous,bits,image);
   }catch(Exception ex) when(ex is ArgumentException or OutOfMemoryException){
    SelectObject(dc,previous);
   }
  }
  if(bitmap!=0)DeleteObject(bitmap);
  DeleteDC(dc);return null;
 }
 public bool Present(nint window,Point position)=>
  UpdateLayeredWindow(window,0,position,Image.Size,dc,Point.Empty,0,0,4); // ULW_OPAQUE, clipped by the existing window region
 public void Dispose(){
  Image.Dispose();SelectObject(dc,previous);DeleteObject(bitmap);DeleteDC(dc);
 }
}
