namespace WinBox;

partial class Fence {
 internal void VerifyInteractions(Settings settings,string folder,string? output){
  void Check(bool ok,string title){
   if(!ok)throw new Exception(title);
   Console.WriteLine("PASS "+title);
  }
  void WaitForFiles(){
   var start=Environment.TickCount64;
   do{Application.DoEvents();Thread.Sleep(5);}while(loading&&Environment.TickCount64-start<4000);
   if(loading)throw new TimeoutException();
  }
  void Shot(Control control,string name){
   if(output==null)return;
   Application.DoEvents();
   using var bitmap=new Bitmap(control.Width,control.Height);
   control.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));
   bitmap.Save(Path.Combine(output,name+".png"));
  }
  void Key(Keys key){
   var msg=new Message();
   Check(ProcessCmdKey(ref msg,key),"keyboard "+key);
  }
  void ContextShot(string name,string[] items){
   CompactMenu.Show(this,items,PointToScreen(new Point(24,80)));
   try{
    Application.DoEvents();
    var field=typeof(CompactMenu).GetField("active",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static)!;
    var context=(System.Windows.Controls.ContextMenu)field.GetValue(null)!;
    context.UpdateLayout();
    Check(context.IsOpen&&context.ActualWidth>=220&&context.ActualHeight>150,"context menu "+name);
    if(output==null)return;
    var scale=System.Windows.Media.VisualTreeHelper.GetDpi(context).DpiScaleX;
    var image=new System.Windows.Media.Imaging.RenderTargetBitmap((int)Math.Ceiling(context.ActualWidth*scale),
     (int)Math.Ceiling(context.ActualHeight*scale),96*scale,96*scale,System.Windows.Media.PixelFormats.Pbgra32);
    image.Render(context);
    var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();
    encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));
    using var stream=File.Create(Path.Combine(output,name+".png"));encoder.Save(stream);
   }finally{CompactMenu.Dismiss();Application.DoEvents();}
  }
  void Click(ActionButton action){
   var rect=ActionRect(action);
   var e=new MouseEventArgs(MouseButtons.Left,1,rect.Left+rect.Width/2,rect.Top+rect.Height/2,0);
   OnMouseDown(e);OnMouseUp(e);
  }
  var area=Screen.PrimaryScreen!.WorkingArea;
  settings.Style="雾白";settings.Transparency=26;settings.Liquid=false;
  Glass.Refresh();
  foreach(string name in new[]{"产品设计","本周交付","插画素材"})Directory.CreateDirectory(Path.Combine(folder,name));
  foreach(string name in new[]{"设计草稿.md","会议纪要.txt","进度表.xlsx","设计规范.pdf","里程碑.pptx","预算.csv"})
   File.WriteAllText(Path.Combine(folder,name),"sample");
  b.Name="项目资料";b.Details=true;
  b.X=area.Left+48;b.Y=area.Top+56;b.W=650;b.H=410;b.Dpi=96;
  Show();Attach();Program.Scan();WaitForFiles();
  mouse=new(-1,-1);SelectItem(1,Keys.None);Refresh();
  Shot(this,"Details");
  Click(ActionButton.View);Check(!b.Details,"toolbar view");
  Shot(this,"Icons");
  Click(ActionButton.Search);
  Check(search!=null,"toolbar search");search!.Text="设计";
  Check(paths.Count==3&&paths.All(p=>Path.GetFileName(p).Contains("设计")),"filtered results");
  Shot(this,"Search");
  File.WriteAllText(Path.Combine(folder,"设计变更.txt"),"sample");
  RefreshHere();WaitForFiles();
  Check(paths.Count==4,"live changes while filtering");
  Key(Keys.Escape);Check(search==null&&paths.Count==10,"restore full list");
  Key(Keys.Control|Keys.D2);Check(b.Details,"keyboard details");
  Key(Keys.Control|Keys.F);search!.Text="产品";
  Key(Keys.Enter);WaitForFiles();
  Check(history.Count==1&&paths.Count==0&&search==null,"enter folder from search");
  Shot(this,"Empty");
  Key(Keys.Alt|Keys.Left);WaitForFiles();
  Check(paths.Count==10&&history.Count==0,"back");
  Key(Keys.Alt|Keys.Right);WaitForFiles();
  Check(history.Count==1&&paths.Count==0,"forward");
  Click(ActionButton.Back);WaitForFiles();
  Key(Keys.Down);Check(focus==0&&selected.Count==1,"first keyboard selection");
  Key(Keys.Shift|Keys.Down);Check(selected.Count==2,"extend keyboard selection");
  Key(Keys.PageDown);Check(focus>1,"page navigation");
  Click(ActionButton.Fold);Check(b.Closed&&Height==Header,"collapse");
  Click(ActionButton.Fold);Check(!b.Closed&&Height>Header,"expand");
  ClearItems();scroll=0;
  using(var create=new BoxDialog(Location)){
   create.Show();Application.DoEvents();
   Check(create.BoxName=="常用"&&create.Folder==null,"create defaults");
   Shot(create,"NewBox");create.Close();
  }
  using(var rename=new BoxDialog(Location,"研发项目")){
   rename.Show();Application.DoEvents();
   Check(rename.BoxName=="研发项目","rename defaults");
   Shot(rename,"Rename");rename.Close();
  }
  menu.Show(this,new Point(12,12));Application.DoEvents();
  Shot(menu,"Menu");
  foreach(string title in new[]{"外观","设置","查看","映射文件夹"}){
   var item=menu.Items.OfType<ToolStripMenuItem>().Single(t=>t.Text==title);
   item.ShowDropDown();Application.DoEvents();
   Check(item.DropDown.Visible&&area.Contains(item.DropDown.Bounds),"on-screen submenu "+title);
   Shot(item.DropDown,title);
   if(title=="外观"){
    var sliders=item.DropDownItems.OfType<ToolStripControlHost>().ToArray();
    Check(sliders.Length==3&&sliders.All(h=>h.Height==Px(58)),"three appearance sliders");
   }
   item.HideDropDown();
  }
  menu.Close();
  ContextShot("FolderMenu",[]);
  settings.Transparency=90;Refresh();Shot(this,"LightGlass");
  b.Name="产品与研发 · 设计规范、评审及交付文档";
  settings.Style="石墨灰";settings.Liquid=true;settings.Transparency=24;Theme(true);
  foreach(int width in new[]{260,331,332,333,423,424,425,650}){
   ClientSize=new(Px(width),Px(300));Refresh();
   Check(ButtonCount==(width<332?2:width<424?3:4)&&ToolbarLeft>Px(90),"toolbar "+width);
   Shot(this,"Dark-"+width);
  }
  ClientSize=new(Px(260),Px(220));FindFiles();search!.Text="预计";Refresh();
  Shot(this,"NarrowSearch");CloseSearch();
  ContextShot("FileMenu",[paths[0]]);
  ClientSize=new(Px(332),Px(200));scroll=0;
  var thumb=ScrollThumb;
  scrollGrab=thumb.Height/2;
  TrackScroll(thumb.Y+scrollGrab);
  Check(scroll==0,"scrollbar has no initial jump");
  TrackScroll(Height);Check(scroll==Max&&Max>0,"scrollbar reaches last row");
  int last=scroll;
  OnMouseWheel(new MouseEventArgs(MouseButtons.None,0,0,0,60));
  Check(scroll==last,"partial wheel delta");
  OnMouseWheel(new MouseEventArgs(MouseButtons.None,0,0,0,60));
  Check(scroll==last-1,"accumulated wheel delta");
  scroll=0;
  var tile=Tile(0);
  var drop=PointToScreen(new Point(tile.Left+Px(40),tile.Top+Px(16)));
  var drag=new DragEventArgs(new DataObject(DataFormats.FileDrop,new[]{paths[^1]}),8,drop.X,drop.Y,
   DragDropEffects.Copy|DragDropEffects.Move,DragDropEffects.None);
  DragFeedback(this,drag);
  Check(dropIndex==0&&drag.Effect==DragDropEffects.Copy,"folder drop target");
  EndDrop();
  Check(!over&&dropIndex==-1,"clear drop target");
  for(int i=0;i<12;i++){SetDetails(!b.Details);SortAt(LeftPad+Px(36));}
  b.Name="最终布局";
  Program.Save();SetDetails(false);Program.FlushSaves();
  var saved=System.Text.Json.JsonSerializer.Deserialize<Settings>(File.ReadAllText(Path.Combine(folder,"..","test.json")))!.Boxes.Single();
  Check(saved.Name==b.Name&&!saved.Details&&saved.SortColumn==b.SortColumn&&saved.Descending==b.Descending,
   "rapid settings writes preserve the latest layout and view");
  Hide();
 }
}
