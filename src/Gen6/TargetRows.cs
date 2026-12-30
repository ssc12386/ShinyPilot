using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

// Shared typography for the target menu, the two search dialogs and in-game dropdowns.
static class TargetRows {
 internal static void Paint(Graphics g,Rectangle row,Font font,string label,bool selected,bool hover=false){
  var main=label;var detail="";
  int split=label.IndexOf(" · ",StringComparison.Ordinal);
  if(split>0){
   main=label.Substring(0,split);
   detail=label.Substring(split+3);
  }else if(label.EndsWith("的蛋",StringComparison.Ordinal)&&label.Length>2){
   main=label.Substring(0,label.Length-2);detail="赠送蛋";
  }
  bool contrast=SystemInformation.HighContrast;
  Color background=contrast?(selected?SystemColors.Highlight:SystemColors.Window):
    selected?Skin.C(0xfff4cf):hover?Skin.C(0xf6f6f4):Color.White;
  Color ink=contrast?(selected?SystemColors.HighlightText:SystemColors.WindowText):Skin.Ink;
  Color muted=contrast?ink:selected?Skin.C(0x775615):Skin.C(0x667182);
  using(var b=new SolidBrush(background))g.FillRectangle(b,row);
  if(selected&&!contrast)using(var b=new SolidBrush(Skin.C(0xffbf18)))g.FillRectangle(b,row.X,row.Y,3,row.Height);
  int pad=row.Width<210?8:12;
  int available=row.Width-pad*2;
  detail=detail.Replace("号道路·伪装球·","号路 · ").Replace("·隐藏洞穴","").Replace("雷文市·阿铁交换","阿铁交换 ").Replace("雷文市·琉璃交换","琉璃交换 ");
  int rw=detail==""?0:Math.Min(available*3/4,Skin.Measure(detail,font)+2);
  int required=Skin.Measure(main,font)+2;
  if(required+rw+8>available)rw=Math.Max(0,Math.Min(rw,available-8-Math.Min(available/2,required)));
  TextRenderer.DrawText(g,main,font,new Rectangle(row.Left+pad,row.Top,Math.Max(1,available-rw-(rw>0?8:0)),row.Height),ink,Skin.Flags);
  if(rw>0)TextRenderer.DrawText(g,detail,font,new Rectangle(row.Right-pad-rw,row.Top,rw,row.Height),muted,Skin.Flags|TextFormatFlags.Right);
 }
 internal static void FitList(ListBox list,int x,int y,int width,int room){
  int count=Math.Max(1,room/34);
  Style(list,room/count);
  list.BorderStyle=BorderStyle.None;
  list.SetBounds(x,y,width,list.ItemHeight*count);
  list.Parent.Paint+=(s,e)=>{
   using(var pen=new Pen(Skin.C(0xdcdedb)))e.Graphics.DrawRectangle(pen,list.Left-1,list.Top-1,list.Width+1,list.Height+1);
  };
 }
 internal static void Style(ListBox list,int height=34){
  list.DrawMode=DrawMode.OwnerDrawFixed;list.ItemHeight=height;
  list.BackColor=Color.White;list.ForeColor=Skin.Ink;
  list.HorizontalScrollbar=false;
  int hot=-1;
  list.MouseMove+=(s,e)=>{
   int i=list.IndexFromPoint(e.Location);
   if(hot==i)return;
   int prev=hot;hot=i;
   if(prev>=0&&prev<list.Items.Count)list.Invalidate(list.GetItemRectangle(prev));
   if(i>=0&&i<list.Items.Count)list.Invalidate(list.GetItemRectangle(i));
   list.Cursor=hot>=0?Cursors.Hand:Cursors.Default;
  };
  list.MouseLeave+=(s,e)=>{hot=-1;list.Invalidate();};
  list.DrawItem+=(s,e)=>{
   if(e.Index<0||e.Index>=list.Items.Count)return;
   Paint(e.Graphics,e.Bounds,list.Font,list.GetItemText(list.Items[e.Index]),(e.State&DrawItemState.Selected)!=0,hot==e.Index);
  };
 }
}

// The chosen action belongs to the catalog entry; search, scrolling and filtering
// never convert the visible row number into a game target.
sealed class TargetPicker : Form {
 internal sealed class Entry {
  public string Title,Group,ChoiceKey;
  public Func<string,bool> Matches;
  public Action Select;
  public bool Current;
  public override string ToString(){return Title;}
 }
 readonly List<Entry> catalog;
 readonly TextBox search=new TextBox{Name="query",BorderStyle=BorderStyle.None,AccessibleName="搜索名称或图鉴编号"};
 readonly ComboBox category=new ComboBox{Name="category",DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat,IntegralHeight=true,MaxDropDownItems=12,AccessibleName="定点分类"};
 readonly ListBox rows=new ListBox{Name="targets",BorderStyle=BorderStyle.None,IntegralHeight=true,AccessibleName="定点目标"};
 readonly Label empty=new Label{Text="没有匹配的目标",ForeColor=Skin.Muted,TextAlign=ContentAlignment.MiddleCenter};
 [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
 static extern IntPtr SendMessage(IntPtr handle,int message,IntPtr parameter,string text);
 readonly Action<Action> submit;
 bool leaving;
 public TargetPicker(List<Entry> data,Rectangle anchor,Action<Action> run,string all="全部分类",string hint="名称或图鉴编号"){
  catalog=data;submit=run;Name="targetMenu";Text="选择定点目标";
  StartPosition=FormStartPosition.Manual;FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;
  AutoScaleMode=AutoScaleMode.None;DoubleBuffered=true;KeyPreview=true;BackColor=Color.White;ForeColor=Skin.Ink;
  Font=Skin.Font(11);
  var work=Screen.FromRectangle(anchor).WorkingArea;
  int width=Math.Min(work.Width-12,Math.Max(316,anchor.Width));
  int maxRoom=Math.Max(work.Bottom-anchor.Bottom-4,anchor.Top-work.Top-4);
  int count=Math.Min(10,Math.Max(4,(maxRoom-61)/34));
  int height=60+count*34;
  int top=anchor.Bottom+4+height<=work.Bottom?anchor.Bottom+4:anchor.Top-4-height;
  Location=new Point(Math.Max(work.Left,Math.Min(anchor.Left,work.Right-width)),Math.Max(work.Top,Math.Min(top,work.Bottom-height)));
  ClientSize=new Size(width,height);
  category.Font=Skin.Font(10);category.DropDownWidth=145;
  category.Items.Add(all);
  foreach(string group in data.Select(r=>r.Group).Distinct())category.Items.Add(group);
  category.SelectedIndex=0;category.SetBounds(9,14,111,28);
  search.Font=Skin.Font(10);
  search.BackColor=Skin.C(0xf5f5f3);
  search.SetBounds(159,17,width-177,22);
  search.HandleCreated+=(s,e)=>SendMessage(search.Handle,0x1501,(IntPtr)1,hint);
  TargetRows.Style(rows);rows.SetBounds(4,54,width-8,count*34);
  empty.SetBounds(5,57,width-10,66);
  Controls.AddRange(new Control[]{category,search,rows,empty});
  MouseDown+=(s,e)=>{if(e.Y<51&&e.X>=126)search.Focus();};
  search.TextChanged+=(s,e)=>RefreshTargets();
  category.SelectedIndexChanged+=(s,e)=>RefreshTargets();
  rows.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left&&rows.IndexFromPoint(e.Location)>=0)Accept();};
  Shown+=(s,e)=>{RefreshTargets();search.Focus();};
  Deactivate+=(s,e)=>{if(!leaving){leaving=true;Close();}};
 }
 void RefreshTargets(){
  string q=search.Text.Normalize(System.Text.NormalizationForm.FormKC).Trim();
  var filtered=catalog.Where(r=>(category.SelectedIndex==0||r.Group==category.Text)&&(q.Length==0||r.Matches(q)));
  // Region choices offer the nearest matching place for each pattern. Filter
  // by hardware and query first so every supported zone remains selectable.
  if(catalog.Count>0&&catalog[0].ChoiceKey!=null)
      filtered=filtered.GroupBy(entry=>entry.ChoiceKey).Select(g=>g.First());
  var matches=filtered.ToArray();
  rows.BeginUpdate();
  try{
   rows.Items.Clear();rows.Items.AddRange(matches);
   if(matches.Length>0){
    int active=q.Length==0?Array.FindIndex(matches,r=>r.Current):-1;
    rows.SelectedIndex=Math.Max(0,active);rows.TopIndex=Math.Max(0,active-3);
   }
   empty.Visible=matches.Length==0;
  }finally{rows.EndUpdate();}
 }
 void Accept(){
  if(leaving||rows.SelectedIndex<0)return;
  var found=(Entry)rows.SelectedItem;
  leaving=true;Close();submit(found.Select);
 }
 protected override bool ProcessCmdKey(ref Message m,Keys key){
  if(category.DroppedDown)return base.ProcessCmdKey(ref m,key);
  if(key==Keys.Escape){leaving=true;Close();return true;}
  if(key==Keys.Enter){Accept();return true;}
  if((key==Keys.Down||key==Keys.Up)&&!category.Focused){
   if(rows.Items.Count>0)rows.SelectedIndex=Math.Min(rows.Items.Count-1,Math.Max(0,rows.SelectedIndex+(key==Keys.Down?1:-1)));
   return true;
  }
  return base.ProcessCmdKey(ref m,key);
 }
 protected override void OnPaint(PaintEventArgs e){
  base.OnPaint(e);Skin.EdgeBox(e.Graphics,ClientRectangle,Skin.C(0xdcdedb));
  e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
  Skin.Surface(e.Graphics,new Rectangle(127,9,ClientSize.Width-137,34),search.BackColor,search.BackColor,7);
  using(var pen=new Pen(Skin.Muted,1.45f)){
   e.Graphics.DrawEllipse(pen,138,19,10,10);
   e.Graphics.DrawLine(pen,147,28,152,33);
  }
  using(var pen=new Pen(Skin.C(0xe6e6e3)))e.Graphics.DrawLine(pen,1,51,ClientSize.Width-2,51);
 }
}

