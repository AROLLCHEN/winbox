using System.IO.Enumeration;
namespace WinBox;

partial class Fence {
 internal readonly record struct Metadata(DateTime Modified,string Kind,long Bytes){
  public bool Folder=>Bytes<0;
  public static Metadata From(string path,bool folder,DateTime modified,long bytes){
   if(folder)return new(modified,"文件夹",-1);
   string ext=Path.GetExtension(path);
   string kind=ext.ToUpperInvariant() switch{
    ".LNK" or ".URL"=>"快捷方式",".EXE"=>"应用程序",""=>"文件",var type=>type[1..]+" 文件"
   };
   return new(modified,kind,bytes);
  }
 }
 Dictionary<string,Metadata> metadata=[];
 internal static IEnumerable<KeyValuePair<string,Metadata>> Entries(string path){
  // Windows supplies size, attributes and write time in the directory listing.
  // Avoid a separate file query (and a second race with deletion) for every row.
  return new FileSystemEnumerable<KeyValuePair<string,Metadata>>(path,(ref FileSystemEntry entry)=>{
   string full=entry.ToFullPath();
   return new(full,Metadata.From(full,entry.IsDirectory,entry.LastWriteTimeUtc.LocalDateTime,entry.Length));
  },new EnumerationOptions{IgnoreInaccessible=false,AttributesToSkip=FileAttributes.Hidden|FileAttributes.System,BufferSize=65536});
 }
 Metadata ReadInfo(string path){
  if(metadata.TryGetValue(path,out var existing))return existing;
  try{
   var info=new FileInfo(path);
   bool folder=(info.Attributes&FileAttributes.Directory)!=0;
   return metadata[path]=Metadata.From(path,folder,info.LastWriteTime,folder?-1:info.Length);
  }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){
   return new(DateTime.MinValue,"",-1);
  }
 }
 internal void ApplyListing(Dictionary<string,Metadata> next){
  if(editor!=null&&!finishing)return;
  bool sameNames=paths.Count==next.Count;
  bool changed=false;
  if(sameNames){
   foreach(string path in paths){
    if(!next.TryGetValue(path,out var item)){sameNames=false;break;}
    if(!metadata.TryGetValue(path,out var old)||item!=old)changed=true;
   }
   if(sameNames&&!changed)return;
  }
  foreach(var path in icons.Keys.ToArray()){
   if(next.TryGetValue(path,out var item)&&metadata.TryGetValue(path,out var old)&&item==old)continue;
   icons[path].Dispose();icons.Remove(path);
  }
  metadata=next;
  if(!sameNames){
   var names=next.Keys;
   var list=b.SortColumn>=0?names.ToList():current==null?
    names.OrderBy(p=>Path.GetFileName(p)).ToList():
    names.OrderByDescending(p=>next[p].Folder).ThenBy(p=>Path.GetFileName(p)).ToList();
   Fill(list);
  }else{
   if(b.SortColumn>0)paths=Sorted(paths);
   Invalidate();
  }
 }
}
