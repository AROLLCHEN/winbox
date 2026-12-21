using System.Diagnostics;
namespace WinBox;

static class CompactMenu {
 public static void Show(Fence owner,string path,Point point){
  var menu=new ContextMenuStrip();
  var bar=new FlowLayoutPanel{BackColor=Flyout.Surface,WrapContents=false,Padding=new Padding(0,5,0,0)};
  var glyph=new Font("Segoe Fluent Icons",12);
  var tips=new ToolTip{InitialDelay=250};
  void Run(Action action){
   menu.Close();
   owner.BeginInvoke(()=>{
    try{action();}
    catch(Exception e){MessageBox.Show(e.Message,"WinBox");}
    Program.Scan();
   });
  }
  void Shell(string? verb)=>new ShellMenu().Show(owner,path,point,verb);
  void Button(string text,string icon,Action action){
   var b=new Button{AccessibleName=text,Text=icon,Font=glyph,FlatStyle=FlatStyle.Flat,ForeColor=Flyout.Ink,
    Size=new(44,40),Margin=new Padding(2,1,2,1),Cursor=Cursors.Hand};
   b.FlatAppearance.BorderSize=0;
   b.FlatAppearance.MouseOverBackColor=ControlPaint.Light(Flyout.Surface,.2f);
   tips.SetToolTip(b,text);b.Click+=(_,_)=>Run(action);
   bar.Controls.Add(b);
  }
  Button("剪切","\uE8C6",()=>Shell("cut"));
  Button("复制","\uE8C8",()=>Shell("copy"));
  Button("复制路径","\uE71B",()=>Clipboard.SetText(path));
  Button("删除","\uE74D",()=>Shell("delete"));
  menu.Items.Add(new ToolStripControlHost(bar){Margin=Padding.Empty,Padding=Padding.Empty});
  void Row(string title,Action action)=>menu.Items.Add(title,null,(_,_)=>Run(action));
  Row("打开",()=>Program.Open(path));
  Row("打开所在位置",()=>Process.Start("explorer.exe","/select,\""+path+"\""));
  Row("属性",()=>Shell("properties"));
  Row("显示更多选项",()=>Shell(null));
  menu.Closed+=(_,_)=>owner.BeginInvoke(()=>{menu.Dispose();tips.Dispose();glyph.Dispose();});
  Flyout.Style(menu);
  menu.Show(owner,owner.PointToClient(point));
 }
}
