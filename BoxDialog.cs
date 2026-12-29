using System.Drawing.Drawing2D;

namespace WinBox;

// A box can group desktop items or show an existing folder from the outset.
sealed class BoxDialog:Form {
 readonly TextBox input=new(){BorderStyle=BorderStyle.None,AccessibleName="盒子名称",MaxLength=120};
 readonly Button accept=new(),cancel=new(),choose=new(),clear=new();
 readonly bool create;
 readonly int dpi;
 readonly Font titleFont;
 readonly Color ink=Flyout.Ink;
 readonly bool dark=Program.Dark;
 readonly ToolTip hint=new();
 public string? Folder{get;private set;}
 public string BoxName=>input.Text.Trim();
 int P(int value)=>Dpi.Px(value,dpi);
 Rectangle Box(int x,int y,int w,int h)=>new(P(x),P(y),P(w),P(h));
 Color Field=>dark?Color.FromArgb(60,61,66):Color.White;
 public BoxDialog(Point anchor,string? name=null){
  create=name==null;dpi=Dpi.At(anchor);
  Text=create?"新建盒子":"重命名盒子";Icon=Program.AppIcon;
  AutoScaleMode=AutoScaleMode.None;StartPosition=FormStartPosition.Manual;
  FormBorderStyle=FormBorderStyle.None;MinimizeBox=MaximizeBox=ShowInTaskbar=false;
  Font=Dpi.Font("Microsoft YaHei UI",10,dpi);titleFont=Dpi.Font("Microsoft YaHei UI",12,dpi,FontStyle.Bold);
  DoubleBuffered=true;BackColor=Flyout.Surface;ForeColor=ink;
  ClientSize=new(P(376),P(create?242:172));
  using(var outline=Glass.Round(ClientRectangle,P(18)))Region=new Region(outline);
  var area=Screen.FromPoint(anchor).WorkingArea;
  Location=new(area.Left+(area.Width-Width)/2,area.Top+(area.Height-Height)/2);
  input.BackColor=Field;input.ForeColor=ink;input.Text=name??"常用";input.PlaceholderText="盒子名称";
  input.SetBounds(P(32),P(66)+(P(36)-input.PreferredHeight)/2,P(312),input.PreferredHeight);
  input.TextChanged+=(_,_)=>accept.Enabled=BoxName.Length!=0;
  input.GotFocus+=(_,_)=>Invalidate();input.LostFocus+=(_,_)=>Invalidate();
  Controls.Add(input);
  void Add(Button button,string label,Rectangle bounds){
   button.Text=button.AccessibleName=label;button.Bounds=bounds;
   button.FlatStyle=FlatStyle.Flat;button.FlatAppearance.BorderSize=0;
   button.FlatAppearance.MouseOverBackColor=button.FlatAppearance.MouseDownBackColor=BackColor;
   button.Cursor=Cursors.Hand;
   button.Paint+=PaintButton;
   Controls.Add(button);
  }
  if(create){
   Add(choose,"选择文件夹…",Box(20,141,336,34));
   Add(clear,"×",Box(324,141,32,34));
   clear.AccessibleName="取消映射";clear.Visible=false;hint.SetToolTip(clear,"取消映射");
   choose.Click+=(_,_)=>{
    using var picker=new FolderBrowserDialog{SelectedPath=Folder??Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
     Description="选择要显示在盒子里的文件夹",UseDescriptionForTitle=true};
    if(picker.ShowDialog(this)!=DialogResult.OK)return;
    if(BoxName is "" or "常用"||BoxName==Path.GetFileName(Folder))input.Text=new DirectoryInfo(picker.SelectedPath).Name;
    Folder=picker.SelectedPath;choose.Width=P(300);choose.Text=Folder;clear.Visible=true;hint.SetToolTip(choose,Folder);
   };
   clear.Click+=(_,_)=>{Folder=null;choose.Text="选择文件夹…";clear.Visible=false;choose.Width=P(336);hint.SetToolTip(choose,null);};
  }
  int y=create?192:122;
  Add(cancel,"取消",Box(180,y,84,32));
  Add(accept,create?"创建":"保存",Box(272,y,84,32));
  cancel.DialogResult=DialogResult.Cancel;accept.DialogResult=DialogResult.OK;
  AcceptButton=accept;CancelButton=cancel;
  Shown+=(_,_)=>{input.Focus();input.SelectAll();};
 }
 protected override void WndProc(ref Message m){
  base.WndProc(ref m);
  if(m.Msg==0x84&&m.Result==1&&PointToClient(Cursor.Position).Y<P(56))m.Result=2;
 }
 void PaintButton(object? sender,PaintEventArgs e){
  var button=(Button)sender!;
  var g=e.Graphics;g.Clear(BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;
  var r=Rectangle.Inflate(button.ClientRectangle,-1,-1);
  var accent=Style.Accent(dark);
  Glass.Pill(g,r,P(9),button==accept&&button.Enabled?accent:Color.FromArgb(19,ink));
  if(button.ClientRectangle.Contains(button.PointToClient(Cursor.Position))&&button.Enabled)
   Glass.Pill(g,r,P(9),Color.FromArgb(18,ink));
  if(button.Focused){
   using var path=Glass.Round(r,P(9));
   using var pen=new Pen(accent,P(2));g.DrawPath(pen,path);
  }
  var color=button==accept&&button.Enabled?dark?Color.Black:Color.White:button.Enabled?ink:SystemColors.GrayText;
  Glass.Text(g,button.Text,Font,Rectangle.Inflate(r,-P(8),0),color,button==choose);
 }
 protected override void OnPaint(PaintEventArgs e){
  base.OnPaint(e);
  var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
  Style.Folder(g,Box(20,16,36,36));
  using var outline=Glass.Round(new Rectangle(0,0,Width-1,Height-1),P(18));
  using var rim=new Pen(Color.FromArgb(55,ink));
  g.DrawPath(rim,outline);
  Glass.Text(g,Text,titleFont,Box(64,14,282,40),ink,true);
  var field=Box(20,66,336,36);
  Glass.Pill(g,field,P(9),Field);
  using var line=new Pen(input.Focused?Style.Accent(dark):Color.FromArgb(42,ink),input.Focused?P(2):1);
  using var path=Glass.Round(field,P(9));g.DrawPath(line,path);
  if(create)Glass.Text(g,"映射文件夹（可选）",Font,Box(20,112,336,25),Color.FromArgb(207,ink),true);
 }
 protected override void Dispose(bool disposing){
  if(disposing){hint.Dispose();titleFont.Dispose();Font.Dispose();}
  base.Dispose(disposing);
 }
}
