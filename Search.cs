namespace WinBox;

partial class Fence {
 TextBox? search;
 List<string>? unfiltered;
 int beforeSearch;
 Rectangle SearchField=>new(Px(12),Px(10),Math.Max(Px(68),ToolbarLeft-Px(22)),Px(32));
 void PositionSearch(){
  if(search==null)return;
  bool bright=Glass.IsBright(Bounds,!dark);
  search.Font=body;search.BackColor=Style.Panel(!bright);search.ForeColor=Style.Ink(bright);
  var field=SearchField;
  search.SetBounds(field.Left+Px(32),field.Top+(field.Height-search.PreferredHeight)/2,
   Math.Max(1,field.Width-Px(64)),search.PreferredHeight);
 }
 internal void FindFiles(){
  if(editor!=null)return;
  if(b.Closed)Fold();
  if(search==null){
   beforeSearch=scroll;
   unfiltered=paths;
   search=new TextBox{BorderStyle=BorderStyle.None,PlaceholderText="查找文件",AccessibleName="在当前盒子中查找"};
   search.KeyDown+=(_,e)=>{if(SearchKey(e.KeyData))e.SuppressKeyPress=true;};
   search.TextChanged+=(_,_)=>{
    ClearItems();scroll=0;pressed=-1;
    paths=Filter(unfiltered!);
    Invalidate();
   };
   Controls.Add(search);
   PositionSearch();Invalidate();
  }
  Activate();search.Focus();search.SelectAll();
 }
 List<string> Filter(List<string> source){
  var query=search?.Text.Trim();
  return string.IsNullOrEmpty(query)?source:source.Where(p=>Path.GetFileName(p).Contains(query,StringComparison.CurrentCultureIgnoreCase)).ToList();
 }
 void CloseSearch(){
  if(search==null)return;
  var input=search;
  search=null;paths=unfiltered!;unfiltered=null;
  Controls.Remove(input);input.Dispose();
  ClearItems();scroll=Math.Min(beforeSearch,Max);pressed=-1;
  if(ContainsFocus||Form.ActiveForm==this)Focus();
  Invalidate();
 }
 bool SearchKey(Keys key){
  if(search==null)return false;
  if(key==Keys.Escape){CloseSearch();return true;}
  if(!search.Focused)return false;
  if(key is Keys.Down or Keys.Up or Keys.Enter){
   if(paths.Count!=0){
    if(key==Keys.Enter)OpenItems([paths[0]]);
    else{Focus();SelectItem(key==Keys.Down?0:paths.Count-1,Keys.None);}
   }
   return true;
  }
  return false;
 }
}
