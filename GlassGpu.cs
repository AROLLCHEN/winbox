using System.Drawing.Imaging;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.D3DCompiler;
using Vortice.DXGI;
using MapFlags=Vortice.Direct3D11.MapFlags;

namespace WinBox;

// All fences paint on the WinForms UI thread and share one immediate context.
sealed class GlassGpu:IDisposable {
 static GlassGpu? shared;
 internal static string? Failure{get;private set;}
 internal static string? Adapter=>shared?.adapter;
 internal static void Reset(){
  shared?.Dispose();shared=null;Failure=null;
 }
 internal static bool TryRender(Bitmap target,Rectangle bounds,int radius,int alpha,int[] tint){
  if(Failure!=null||target.Width<2||target.Height<2)return false;
  if(!Glass.FindWallpaper(bounds,out var image,out var origin))return false;
  try{
   if(shared==null){
    shared=new GlassGpu();
    shared.Initialize();
   }
   shared.Render(target,image,origin,radius,alpha,tint);
   return true;
  }catch(Exception ex){
   // Driver resets, missing DirectX components or shader failures must not stop
   // the desktop. Retry only after the user re-enables acceleration.
   Failure=ex.Message;
   System.Diagnostics.Trace.WriteLine("Direct3D 11: "+ex);
   shared?.Dispose();shared=null;
   return false;
  }
 }

 const Format TextureFormat=Format.R8G8B8A8_UNorm;
 ID3D11Device device=null!;
 ID3D11DeviceContext context=null!;
 ID3D11ComputeShader shader=null!;
 ID3D11Buffer constants=null!;
 string adapter="";
 int version=-1;
 readonly Dictionary<Bitmap,ID3D11ShaderResourceView> wallpapers=[];
 ID3D11ShaderResourceView? tintView;
 (Size,int,Palette) tintKey;
 ID3D11Texture2D? output,staging;
 ID3D11UnorderedAccessView? result;
 int width,height;

 void Initialize(){
  // Deliberately request hardware only. Software Direct3D is slower than our CPU path.
  device=D3D11.D3D11CreateDevice(DriverType.Hardware,DeviceCreationFlags.None,FeatureLevel.Level_11_0);
  context=device.ImmediateContext;
  using var dxgi=device.QueryInterface<IDXGIDevice>();
  using var gpu=dxgi.GetAdapter();
  adapter=gpu.Description.Description;
  using var reader=new StreamReader(typeof(GlassGpu).Assembly.GetManifestResourceStream("WinBox.Glass.hlsl")!);
  var code=Compiler.Compile(reader.ReadToEnd(),"main","Glass.hlsl","cs_5_0",ShaderFlags.OptimizationLevel3);
  shader=device.CreateComputeShader(code.Span);
  constants=device.CreateBuffer(32,BindFlags.ConstantBuffer);
  context.CSSetShader(shader);
  context.CSSetConstantBuffer(0,constants);
 }
 void ClearWallpapers(){
  foreach(var view in wallpapers.Values)view.Dispose();
  wallpapers.Clear();
 }
 ID3D11ShaderResourceView Wallpaper(Bitmap bitmap){
  if(version!=Glass.Version){ClearWallpapers();version=Glass.Version;}
  if(wallpapers.TryGetValue(bitmap,out var view))return view;
  var data=bitmap.LockBits(new(Point.Empty,bitmap.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
  try{
   var desc=new Texture2DDescription(TextureFormat,(uint)bitmap.Width,(uint)bitmap.Height,1,1);
   using var texture=device.CreateTexture2D(desc,new SubresourceData(data.Scan0,checked((uint)data.Stride),0));
   view=device.CreateShaderResourceView(texture);
   wallpapers.Add(bitmap,view);
   return view;
  }finally{bitmap.UnlockBits(data);}
 }
 void EnsureOutput(Size size){
  if(width>=size.Width&&height>=size.Height)return;
  result?.Dispose();output?.Dispose();staging?.Dispose();
  width=Math.Max(width,(size.Width+63)&~63);height=Math.Max(height,(size.Height+63)&~63);
  output=device.CreateTexture2D(new Texture2DDescription(TextureFormat,(uint)width,(uint)height,1,1,BindFlags.UnorderedAccess));
  result=device.CreateUnorderedAccessView(output);
  staging=device.CreateTexture2D(new Texture2DDescription(TextureFormat,(uint)width,(uint)height,1,1,
   BindFlags.None,ResourceUsage.Staging,CpuAccessFlags.Read));
 }
 // Same 32-byte packing as GlassParams in Glass.hlsl.
 readonly record struct Parameters(int Width,int Height,int Left,int Top,float Radius,float Weight,float PadX,float PadY);
 void Render(Bitmap target,Bitmap wallpaper,Point origin,int radius,int alpha,int[] tint){
  int w=target.Width,h=target.Height;
  EnsureOutput(target.Size);
  var background=Wallpaper(wallpaper);
  var key=(target.Size,alpha,Program.Current);
  if(alpha>0&&tintKey!=key){
   using var texture=device.CreateTexture2D(tint,TextureFormat,(uint)w,(uint)h);
   tintView?.Dispose();tintView=device.CreateShaderResourceView(texture);tintKey=key;
  }
  var args=new Parameters(w,h,origin.X,origin.Y,Math.Min(radius,h/2f),(255-alpha)/255f,0,0);
  context.UpdateSubresource(in args,constants);
  context.CSSetShaderResource(0,background);
  if(alpha>0)context.CSSetShaderResource(1,tintView!);
  context.CSSetUnorderedAccessView(0,result!);
  context.Dispatch((uint)(w+15)/16,(uint)(h+15)/16,1);
  context.CSUnsetUnorderedAccessView(0);
  context.CSUnsetShaderResource(0);context.CSUnsetShaderResource(1);
  context.CopySubresourceRegion(staging!,0,0,0,0,output!,0,new Vortice.Mathematics.Box(0,0,0,w,h,1));
  var mapped=context.Map(staging!,0,MapMode.Read,MapFlags.None);
  try{CopyRows(mapped,target);}
  finally{context.Unmap(staging!,0);}
 }
 // GPU rows have driver-specific alignment. Copy only the visible pixels into
 // the cached GDI layer, which WinForms uses to composite text and icons.
 static unsafe void CopyRows(MappedSubresource source,Bitmap target){
  int bytes=checked(target.Width*4);
  var data=target.LockBits(new(Point.Empty,target.Size),ImageLockMode.WriteOnly,PixelFormat.Format32bppPArgb);
  try{
   if(source.RowPitch<bytes||data.Stride<bytes)throw new InvalidOperationException("Invalid texture stride");
   for(int y=0;y<target.Height;y++)
    Buffer.MemoryCopy((byte*)source.DataPointer+y*source.RowPitch,(byte*)data.Scan0+y*data.Stride,data.Stride,bytes);
  }finally{target.UnlockBits(data);}
 }
 public void Dispose(){
  context?.ClearState();
  result?.Dispose();output?.Dispose();staging?.Dispose();
  tintView?.Dispose();ClearWallpapers();
  constants?.Dispose();shader?.Dispose();context?.Dispose();device?.Dispose();
 }
}
