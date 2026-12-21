namespace WinBox;
sealed class DirectoryMonitor:IDisposable {
 readonly Dictionary<string,FileSystemWatcher> watchers=new(StringComparer.OrdinalIgnoreCase);
 int dirty,restart;
 readonly System.Windows.Forms.Timer timer=new(){Interval=180};
 readonly Action scan;
 long last;
 public DirectoryMonitor(Action action){
  scan=action;last=Environment.TickCount64;
  timer.Tick+=(_,_)=>{
   if(Interlocked.Exchange(ref dirty,0)==0&&Environment.TickCount64-last<30000)return;
   last=Environment.TickCount64;
   scan();
  };
  timer.Start();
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
    watcher.Error+=(_,_)=>{Interlocked.Exchange(ref restart,1);Interlocked.Exchange(ref dirty,1);};
    watcher.EnableRaisingEvents=true;watchers.Add(path,watcher);
   }catch(Exception ex) when(ex is IOException or ArgumentException or UnauthorizedAccessException){
    watcher?.Dispose();
   }
  }
 }
 void Changed(object sender,FileSystemEventArgs e)=>Interlocked.Exchange(ref dirty,1);
 public void Dispose(){
  timer.Dispose();foreach(var watcher in watchers.Values)watcher.Dispose();
 }
}
