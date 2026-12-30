using System;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Runtime.InteropServices;

sealed partial class Results {
 [DllImport("user32.dll")] static extern int GetScrollPos(IntPtr handle,int bar);
 internal int Offset {get{return IsHandleCreated?GetScrollPos(Handle,0):0;}}
#if !SIX_DESK
 internal Action ScrollChanged;
 int oldOffset;
 protected override void WndProc(ref Message m){
  base.WndProc(ref m);
  if(ScrollChanged!=null&&(m.Msg==0x114||m.Msg==0x20e||m.Msg==0x100||m.Msg==0x101||m.Msg==0xf||m.Msg==0x1014)){
   int off=Offset;
   if(oldOffset!=off){oldOffset=off;ScrollChanged();}
  }
 }
#endif
 internal void DrawSuiteCell(DrawListViewSubItemEventArgs e){
  var r=e.Bounds;
  int k=e.ColumnIndex;if(k==0)r.Width=Columns[0].Width;
  if(r.Width<=0)return;
  bool on=e.Item.Selected;
  var val=e.SubItem.Text;
  var ink=k==4&&val.Contains("★")?Skin.C(0xb36504):
   k>=5&&k<=10&&val=="31"?Skin.C(0x00765e):k==3&&val=="♀"?Skin.C(0xc62b56):
   k==3&&val=="♂"?Skin.C(0x2765b0):Skin.Ink;
  Color fill=on?(k==0?Skin.C(0xffdf78):Skin.C(0xfff0bc)):
    k==0?Skin.C(0xf4f7fa):e.ItemIndex%2==0?Color.White:Skin.C(0xf9fafc);
  using(var b=new SolidBrush(fill))e.Graphics.FillRectangle(b,r);
  using(var p=new Pen(Skin.C(0xe6e9ef))){
   e.Graphics.DrawLine(p,r.Right-1,r.Top,r.Right-1,r.Bottom);
   e.Graphics.DrawLine(p,r.Left,r.Bottom-1,r.Right-1,r.Bottom-1);
  }
  TextRenderer.DrawText(e.Graphics,val,Font,r,ink,Skin.Flags|TextFormatFlags.HorizontalCenter);
 }
}
partial class Pilot {
 readonly int[] suiteWidths={76,94,68,49,66,42,44,44,45,45,45,58,87,105,74,55,91};
 readonly int[] suiteIV={0,1,2,4,5,3};
 readonly HashSet<int> suiteHidden=new HashSet<int>(new[]{15,16});
#if !SIX_DESK
 int resizing=-1,resizeX,wasWidth;
 ActionButton suiteCols;
#endif
 string[] SuiteColumns(){
  return new[]{"帧数","PID","性格","性别","闪光","HP","攻击","防御","特攻","特防","速度","PSV","特性","种类",selected.FromField?"路/等":"等待","觉醒","EC"};
 }
 string[] SuiteCells(Target t){
  var p=t.P;var cells=new string[suiteWidths.Length];
  cells[0]=t.Advance.ToString("N0");cells[1]=p.PID.ToString("X8");cells[2]=DB.Natures[p.Nature];
  cells[3]=p.Gender==2?"—":p.Gender==0?"♂":"♀";cells[4]=p.Shiny?"★ 闪光":"普通";
  for(int j=0;j<6;j++)cells[5+j]=p.IV[suiteIV[j]].ToString();
  cells[11]=(((p.PID>>16)^(p.PID&65535))>>4).ToString("D4");
  cells[12]=DB.Dex[p.Species][4+p.Ability];
  cells[13]=DB.Name(p.Species)+(t.Slot>0?"①②③④⑤"[t.Slot-1].ToString():"");
  cells[14]=(t.Path==null?"":t.Path.Index+"/")+t.Wait;
  cells[15]=Filter.Types[Filter.Hidden(p)];cells[16]=p.EC.ToString("X8");
  if(t.PendingPid){cells[1]="待定位";cells[4]=t.Egg.OnlyShiny?"待闪光":"待领取";cells[11]="—";}
  return cells;
 }
 string SuiteSummary(Target t,string limit){
  var c=SuiteCells(t);
  string top=(t.P.Shiny?"★ ":"")+c[13]+"    +"+c[0]+"    PID "+c[1]+"    "+c[2]+" "+c[3]+"    "+c[12]+"    PSV "+c[11];
  if(t.Egg!=null)top=t.Egg.Which+"    "+top;
  string stats="HP "+c[5]+"   攻击 "+c[6]+"   防御 "+c[7]+"   特攻 "+c[8]+"   特防 "+c[9]+"   速度 "+c[10];
  if(t.Slot>0)stats+="   开战时"+Hunt.ScentSide(t.Slot);
  if(t.Path!=null)stats+="   路线 "+t.Path.Index;
  if(t.Menu!=null)stats+="   校准 "+(t.Menu.Index+1);
  if(!String.IsNullOrEmpty(limit))return top+"   "+t.P.IvText+"\r\n"+limit;
  return top+"\r\n"+stats;
 }
#if SIX_DESK
 int deskSort=-1;
 bool deskReverse;
 string[] DeskColumns(){return new[]{"帧数","EC","PID","性格","性别","异色","HP","攻击","防御","特攻","特防","速度","PSV","特性","种类",selected.FromField?"路/等":"等待","觉醒"};}
 string[] DeskCells(Target t){
   var c=SuiteCells(t);
   return new[]{c[0],c[16],c[1],c[2],c[3],t.PendingPid?c[4]:t.P.Shiny?"闪光":"普通",c[5],c[6],c[7],c[8],c[9],c[10],c[11],c[12],c[13],c[14],c[15]};
 }
 void DeskSort(int column){
   if(busy||rows.Count==0)return;
   if(rows is IdResults||rows is ScentRows||WildList||rows.Count>20000){
     Status("当前按推进顺序分页显示。请使用左侧条件筛选目标。");return;
   }
   var keep=Current;bool unsaved=dirty;
   deskReverse=deskSort==column&&!deskReverse;deskSort=column;
   Func<Target,IComparable> value=t=>{
     if(t.P==null){
       switch(column){case 1:return t.Id&65535;case 2:return t.Id>>16;case 3:return ((t.Id>>16)^(t.Id&65535))>>4;default:return t.Wait;}
     }
     if(column==0)return t.Advance;if(column==1)return t.P.EC;if(column==2)return t.P.PID;
     if(column>=6&&column<=11)return t.P.IV[suiteIV[column-6]];
     if(column==15)return t.Wait;
     return DeskCells(t)[column];
   };
   var sorted=(deskReverse?rows.OrderByDescending(value):rows.OrderBy(value)).ToArray();
   rendering=true;table.BeginUpdate();
   try{
     table.SelectedIndices.Clear();rows=sorted;
     int i=keep==null?-1:Array.IndexOf(sorted,keep);
     if(i>=0){table.Items[i].Selected=true;table.Items[i].Focused=true;table.EnsureVisible(i);}
   }finally{dirty=unsaved;table.EndUpdate();rendering=false;}
   table.Invalidate();heading.Invalidate();UpdateDetail();
 }
 void InitSuiteTable(){}
 void UpdateSuiteTable(){}
#else
 void InitSuiteTable(){
  suiteCols=Btn(right,"",SuiteColumnMenu);
  suiteCols.Name="suite.white";suiteCols.Text="表格设置";suiteCols.Font=smallRow;
  table.ScrollChanged=()=>{if(!heading.IsDisposed)heading.Invalidate();};
  heading.BackColor=Skin.C(0x30353f);
  heading.MouseDown+=(s,e)=>{
    if(table.Columns.Count<=5)return;
    if(e.Button==MouseButtons.Right){SuiteColumnMenu();return;}
    if(e.Button!=MouseButtons.Left)return;
    resizing=SuiteBoundary(e.X);
    if(resizing>=0){resizeX=e.X;wasWidth=table.Columns[resizing].Width;heading.Capture=true;}
  };
  heading.MouseMove+=(s,e)=>{
    if(resizing>=0&&resizing<table.Columns.Count&&table.Columns.Count>5){
      suiteWidths[resizing]=Math.Max(40,Math.Min(360,wasWidth+e.X-resizeX));
      MeasureSuiteColumns();
    }
    heading.Cursor=resizing>=0||SuiteBoundary(e.X)>=0?Cursors.VSplit:Cursors.Default;
  };
  heading.MouseUp+=(s,e)=>{heading.Capture=false;resizing=-1;};
  heading.MouseCaptureChanged+=(s,e)=>{if(!heading.Capture)resizing=-1;};
  tips.SetToolTip(heading,"拖动表头分隔线调整列宽，右键选择显示的列。");
 }
 int SuiteBoundary(int x){
  if(table.Columns.Count<=5)return -1;
  int edge=-table.Offset;
  for(int i=0;i<table.Columns.Count;i++){
    int w=table.Columns[i].Width;
    edge+=w;if(w>0&&Math.Abs(x-edge)<=4)return i;
  }
  return -1;
 }
 void MeasureSuiteColumns(){
  if(table.Columns.Count!=suiteWidths.Length)return;
  int w=table.Width-SystemInformation.VerticalScrollBarWidth-3;
  int used=0,last=0;
  for(int i=0;i<suiteWidths.Length;i++)if(!suiteHidden.Contains(i)){used+=suiteWidths[i];last=i;}
  for(int i=0;i<suiteWidths.Length;i++){
   int n=suiteHidden.Contains(i)?0:suiteWidths[i]+(i==last?Math.Max(0,w-used):0);
   if(table.Columns[i].Width!=n)table.Columns[i].Width=n;
  }
  heading.Invalidate();
 }
 void DrawSuiteHeader(Graphics g){
  int x=-table.Offset;g.Clear(Skin.C(0x30353f));
  foreach(ColumnHeader col in table.Columns){
   if(col.Width<=0)continue;
   var r=new Rectangle(x,0,col.Width,heading.Height);
   if(col.Index==0)using(var b=new SolidBrush(SuiteArt.Gold))g.FillRectangle(b,r);
   TextRenderer.DrawText(g,col.Text,smallRow,r,col.Index==0?Skin.Ink:Color.White,Skin.Flags|TextFormatFlags.HorizontalCenter);
   x+=col.Width;using(var p=new Pen(Skin.C(0x50545e)))g.DrawLine(p,x-1,0,x-1,r.Bottom);
  }
 }
 void SuiteColumnMenu(){
  if(table.Columns.Count!=suiteWidths.Length)return;
  var m=new ContextMenuStrip{Font=regularRow,ShowImageMargin=false,ShowCheckMargin=true};
  for(int k=0;k<table.Columns.Count;k++){
   int n=k;
   var item=new ToolStripMenuItem(table.Columns[k].Text){Checked=!suiteHidden.Contains(k),Enabled=k>0};
   item.Click+=(s,e)=>{if(!suiteHidden.Add(n))suiteHidden.Remove(n);MeasureSuiteColumns();};
   m.Items.Add(item);
  }
  m.Items.Add(new ToolStripSeparator());
  m.Items.Add("恢复默认列",null,(s,e)=>{
   suiteHidden.Clear();suiteHidden.Add(15);suiteHidden.Add(16);
   new[]{76,94,68,49,66,42,44,44,45,45,45,58,87,105,74,55,91}.CopyTo(suiteWidths,0);
   MeasureSuiteColumns();
  });
  ShowMenu(m,compact?heading:(Control)suiteCols);
 }
 void UpdateSuiteTable(){
  suiteCols.Visible=!compact&&page!=3&&right.Visible&&!busy&&right.Width>=572&&table.Columns.Count==suiteWidths.Length;
  if(suiteCols.Visible){
   suiteCols.SetBounds(right.Width-342,5,86,32);
   resultsTitle.Width=suiteCols.Left-18;
   suiteCols.BringToFront();
  }
 }
#endif
}
