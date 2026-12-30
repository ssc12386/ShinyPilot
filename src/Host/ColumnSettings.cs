using System;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.IO;
using System.Windows.Forms;

// Cells and sort keys always use the logical field number. Only the view
// and header hit tests use the configured order. Column 0 stays anchored.
sealed partial class PredictionTable {
 int[] visual=new int[0],order=new int[0],preferred=new int[0];
 bool[] shown=new bool[0];
 int resize=-1,firstX,firstWidth;
 bool skipClick;
 string PrefFile {
  get{
   string root=Environment.GetEnvironmentVariable("SHINYPILOT_QA_ROOT");
   if(String.IsNullOrWhiteSpace(root))root=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
#if SHARED_TABLE
   return Path.Combine(root,"ShinyPilot","Columns","gen"+generation+(ids?"-id":"")+(Extended?"-"+labels.Length:"")+".txt");
#elif SIX_DESK
   return Path.Combine(root,"ShinyPilot","Columns","gen6"+(ids?"-id":"")+".txt");
#else
   return Path.Combine(root,"ShinyPilot","Columns","gen"+(longSeed?"5":"4")+(ids?"-id":"")+".txt");
#endif
  }
 }
 int MinSize(int i){
#if SHARED_TABLE
  if(Extended)return i==0?61:36;
#endif
  if(ids)return new[]{70,longSeed?140:85,70,70,longSeed?95:138}[i];
  return new[]{70,longSeed?139:80,74,48,42,50,36,36,36,36,36,36,48,58,60,41,80}[i];
 }
 void LoadColumns(){
  int n=ids?5:17;
#if SHARED_TABLE
  if(Extended)n=labels.Length;
#endif
  order=Enumerable.Range(0,n).ToArray();shown=Enumerable.Repeat(true,n).ToArray();preferred=new int[n];
  try{
   if(!File.Exists(PrefFile)||new FileInfo(PrefFile).Length>2048)return;
   var lines=File.ReadAllLines(PrefFile);
   if(lines.Length!=n)return;
   var rows=lines.Select(r=>r.Split(',').Select(s=>Int32.Parse(s,CultureInfo.InvariantCulture)).ToArray()).ToArray();
   if(rows.Any(r=>r.Length!=3||r[0]<0||r[0]>=n||r[1]<0||r[1]>1||r[2]<0||r[2]>420)||
      rows[0][0]!=0||rows[0][1]!=1||rows.Select(r=>r[0]).Distinct().Count()!=n)return;
   order=rows.Select(r=>r[0]).ToArray();
   foreach(var r in rows){shown[r[0]]=r[1]!=0;preferred[r[0]]=r[2]==0?0:Math.Max(MinSize(r[0]),r[2]);}
  }catch(IOException){}catch(UnauthorizedAccessException){}catch(FormatException){}catch(OverflowException){}
 }
 void SaveColumns(){
  try{
   string file=PrefFile;
   Directory.CreateDirectory(Path.GetDirectoryName(file));
   string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
   try{
    File.WriteAllLines(tmp,order.Select(i=>String.Format(CultureInfo.InvariantCulture,"{0},{1},{2}",i,shown[i]?1:0,preferred[i])));
    if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
   }finally{if(File.Exists(tmp))File.Delete(tmp);}
  }catch(Exception e){
   if(!(e is IOException||e is UnauthorizedAccessException))throw;
   MessageBox.Show(FindForm(),"表格已调整，未能保存下次使用的设置。","表格设置");
  }
 }
 void ApplyColumns(){
  visual=order.Where(i=>i<labels.Length&&shown[i]).ToArray();
  int[] sizes=Sizes(viewport);
  widths=visual.Select(i=>preferred[i]>0?preferred[i]:sizes[i]).ToArray();
  Columns[0].Text=String.Join("  ",visual.Select(i=>labels[i]));
 }
 int BorderAt(int x){
  if(widths.Length==0||x<0||x>viewport)return -1;
  if(Math.Abs(x-widths[0])<=3)return 0;
  if(x<widths[0])return -1;
  int edge=widths[0]-offset;
  for(int j=1;j<visual.Length;j++){
   edge+=widths[j];if(Math.Abs(x-edge)<=3)return j;
  }
  return -1;
 }
 void BindHeader(){
  head.MouseMove+=(s,e)=>{
   if(resize>=0){
    preferred[resize]=Math.Max(MinSize(resize),Math.Min(420,firstWidth+e.X-firstX));
    lastWidth=-1;Fit();return;
   }
   int n=ColumnAt(e.X);
   head.Cursor=BorderAt(e.X)>=0?Cursors.VSplit:Cursors.Hand;
   if(n!=hot){hot=n;head.Invalidate();}
  };
  head.MouseLeave+=(s,e)=>{hot=-1;head.Invalidate();};
  head.MouseDown+=(s,e)=>{
   skipClick=false;
   if(e.Button!=MouseButtons.Left)return;
   int at=BorderAt(e.X);if(at<0)return;
   resize=visual[at];firstX=e.X;firstWidth=widths[at];skipClick=true;head.Capture=true;
  };
  head.MouseCaptureChanged+=(s,e)=>{if(!head.Capture&&resize>=0){resize=-1;SaveColumns();}};
  head.MouseUp+=(s,e)=>{if(resize>=0)head.Capture=false;};
  head.MouseClick+=(s,e)=>{
   if(skipClick)return;
   if(e.Button==MouseButtons.Right){ChooseColumns();return;}
   int n=ColumnAt(e.X);if(n>=0&&e.Button==MouseButtons.Left)click(n);
  };
 }
 public void ChooseColumns(){
  if(labels.Length<2||PickingLocked)return;
  var layout=order.Where(i=>i>0&&i<labels.Length).ToList();
  var show=(bool[])shown.Clone();var size=(int[])preferred.Clone();int[] defaults=Sizes(viewport);
  using(var d=new Form{Text="表格设置",Name="columnPreferences",ClientSize=new Size(490,515),StartPosition=FormStartPosition.CenterParent,
    Font=Skin.Font(10),FormBorderStyle=FormBorderStyle.FixedDialog,ShowInTaskbar=false,MaximizeBox=false,MinimizeBox=false,BackColor=Color.White}){
   var top=new Label{Bounds=new Rectangle(20,12,450,36),Text="勾选要显示的列。首列固定，拖动表头边缘也能调列宽。",TextAlign=ContentAlignment.MiddleLeft};
   var list=new CheckedListBox{Name="columnOrder",Bounds=new Rectangle(20,57,253,383),CheckOnClick=false,IntegralHeight=false,BorderStyle=BorderStyle.FixedSingle};
   var up=new Button{Name="moveLeft",Text="↑   向前移",Bounds=new Rectangle(292,57,176,39)};
   var down=new Button{Name="moveRight",Text="↓   向后移",Bounds=new Rectangle(292,106,176,39)};
   var title=new Label{Text="列宽（像素）",Bounds=new Rectangle(294,169,174,26)};
   var width=new NumericUpDown{Name="columnWidth",Bounds=new Rectangle(295,200,170,35),Maximum=420};
   var auto=new Button{Text="自动宽度",Bounds=new Rectangle(292,245,176,39)};
   var reset=new Button{Name="resetColumns",Text="恢复默认",Bounds=new Rectangle(20,452,114,40)};
   var cancel=new Button{Text="取消",DialogResult=DialogResult.Cancel,Bounds=new Rectangle(230,452,110,40)};
   var save=new Button{Name="applyColumns",Text="保存",DialogResult=DialogResult.OK,Bounds=new Rectangle(355,452,114,40),BackColor=gold,FlatStyle=FlatStyle.Flat};
   save.FlatAppearance.BorderSize=0;
   d.Controls.AddRange(new Control[]{top,list,up,down,title,width,auto,reset,cancel,save});d.AcceptButton=save;d.CancelButton=cancel;
   bool syncing=false;
   Action update=()=>{
    int k=list.SelectedIndex;if(k<0)return;
    int i=layout[k];syncing=true;
    title.Text=labels[i]+" 列宽（像素）";width.Minimum=MinSize(i);
    width.Value=Math.Max(MinSize(i),Math.Min(420,size[i]>0?size[i]:defaults[i]));
    up.Enabled=k>0;down.Enabled=k+1<layout.Count;syncing=false;
   };
   Action<int> fill=k=>{
    syncing=true;list.BeginUpdate();list.Items.Clear();
    foreach(int i in layout)list.Items.Add(labels[i],show[i]);
    list.SelectedIndex=k;list.EndUpdate();syncing=false;update();
   };
   Action<int> move=delta=>{
    int k=list.SelectedIndex,j=k+delta;if(k<0||j<0||j>=layout.Count)return;
    int n=layout[k];layout.RemoveAt(k);layout.Insert(j,n);fill(j);
   };
   list.SelectedIndexChanged+=(s,e)=>{if(!syncing)update();};
   list.ItemCheck+=(s,e)=>{if(!syncing)show[layout[e.Index]]=e.NewValue==CheckState.Checked;};
   width.ValueChanged+=(s,e)=>{if(!syncing&&list.SelectedIndex>=0)size[layout[list.SelectedIndex]]=(int)width.Value;};
   up.Click+=(s,e)=>move(-1);down.Click+=(s,e)=>move(1);
   auto.Click+=(s,e)=>{if(list.SelectedIndex>=0)size[layout[list.SelectedIndex]]=0;update();};
   reset.Click+=(s,e)=>{layout.Sort();Array.Clear(size,0,size.Length);show=Enumerable.Repeat(true,show.Length).ToArray();fill(0);};
   fill(0);
   if(d.ShowDialog(FindForm())!=DialogResult.OK)return;
   int at=0;
   for(int k=1;k<order.Length;k++)if(order[k]<labels.Length)order[k]=layout[at++];
   preferred=size;shown=show;offset=0;lastWidth=-1;hot=-1;Fit();SaveColumns();
  }
 }
}
