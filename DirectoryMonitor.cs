namespace WinBox;
sealed class DirectoryMonitor:IDisposable {
 readonly Dictionary<string,FileSystemWatcher> watchers=new(StringComparer.OrdinalIgnoreCase);
 readonly WindowsFormsSynchronizationContext ui=new();
 readonly System.Windows.Forms.Timer fallback=new(){Interval=30000},burst=new(){Interval=12};
 readonly Action<IReadOnlySet<string>?> scan;
 readonly object gate=new();
 HashSet<string> pending=new(StringComparer.OrdinalIgnoreCase);
 int restart;
 bool scheduled,disposed;
 long last;
 public DirectoryMonitor(Action<IReadOnlySet<string>?> action){
  scan=action;
  fallback.Tick+=(_,_)=>scan(null);
  burst.Tick+=(_,_)=>{burst.Stop();Flush();};
  fallback.Start();
 }
 void Queue(string folder){
  lock(gate){
   if(disposed)return;
   pending.Add(folder);
   if(scheduled)return;
   scheduled=true;
   ui.Post(_=>{
    if(disposed)return;
    // Dispatch isolated changes immediately. Coalesce bursts to keep the UI responsive.
    long elapsed=Environment.TickCount64-last;
    if(elapsed>=12)Flush();
    else{burst.Interval=(int)(12-elapsed);burst.Start();}
   },null);
  }
 }
 void Flush(){
  HashSet<string> folders;
  lock(gate){
   if(disposed)return;
   folders=pending;pending=new(StringComparer.OrdinalIgnoreCase);scheduled=false;
  }
  last=Environment.TickCount64;
  scan(Volatile.Read(ref restart)!=0?null:folders);
 }
 public void Sync(IEnumerable<string> folders){
  if(Interlocked.Exchange(ref restart,0)!=0){
   foreach(var w in watchers.Values)w.Dispose();
   watchers.Clear();
  }
  var active=folders.ToHashSet(StringComparer.OrdinalIgnoreCase);
  foreach(var key in watchers.Keys.Except(active,StringComparer.OrdinalIgnoreCase).ToArray()){
   watchers[key].Dispose();watchers.Remove(key);
  }
  foreach(var path in active){
   if(watchers.ContainsKey(path))continue;
   FileSystemWatcher? watcher=null;
   try{
    watcher=new FileSystemWatcher(path){NotifyFilter=NotifyFilters.DirectoryName|NotifyFilters.FileName|NotifyFilters.Attributes|NotifyFilters.Size|NotifyFilters.LastWrite};
    watcher.Created+=Changed;watcher.Renamed+=Changed;watcher.Deleted+=Changed;watcher.Changed+=Changed;
    watcher.Error+=(_,_)=>{Interlocked.Exchange(ref restart,1);Queue(path);};
    watcher.EnableRaisingEvents=true;watchers.Add(path,watcher);
   }catch(Exception ex) when(ex is IOException or ArgumentException or UnauthorizedAccessException){
    watcher?.Dispose();
   }
  }
 }
 void Changed(object sender,FileSystemEventArgs e)=>Queue(((FileSystemWatcher)sender).Path);
 public void Dispose(){
  lock(gate)disposed=true;
  ui.Dispose();fallback.Dispose();burst.Dispose();foreach(var watcher in watchers.Values)watcher.Dispose();
 }
}
