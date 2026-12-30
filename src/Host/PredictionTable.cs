using System;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

// Keep the virtual ListView as the source of keyboard focus, selection and
// accessible rows. A common drawing pass gives the two NDS engines identical
// column boundaries, including the frozen frame column and the sort hit test.
sealed partial class PredictionTable : ListView {
 readonly Control head;
 readonly Slider rail;
 readonly Font digits=new Font("Consolas",14,FontStyle.Regular,GraphicsUnit.Pixel);
 readonly Font frameFont=new Font("Consolas",14,FontStyle.Bold,GraphicsUnit.Pixel);
 readonly Font han=new Font("Microsoft YaHei UI",13,FontStyle.Regular,GraphicsUnit.Pixel);
 readonly Font bold=new Font("Microsoft YaHei UI",13,FontStyle.Bold,GraphicsUnit.Pixel);
 readonly Font symbol=new Font("Segoe UI Symbol",16,FontStyle.Bold,GraphicsUnit.Pixel);
 readonly Func<int> sort;
 readonly Func<bool> descending;
 readonly Action<int> click;
#if SHARED_TABLE
 bool longSeed;
 internal int generation;
 internal Func<int,bool> DisabledRow;
 internal int ScrollX{get{return offset;}set{ScrollTo(value);}}
 int[] natural=new int[0];
 int customHead;
 internal void GroupLines(int groups){
  // Tk's correlated IV alternatives belong on the same line across all
  // six stats. Keep one selectable row and one native ListView.
  int pixels=Math.Max(34,18*Math.Min(12,Math.Max(1,groups))+8);
  if(SmallImageList!=null&&SmallImageList.ImageSize.Height==pixels)return;
  var old=SmallImageList;
  SmallImageList=new ImageList{ImageSize=new Size(1,pixels)};
  if(old!=null)old.Dispose();
  lastHeight=-1;
 }
 internal void BindColumns(int gen,string[] names,bool id,bool large,int[] widthsIn,int headHeight){
  var sizes=widthsIn??new int[0];
  if(gen==generation&&longSeed==large&&ids==id&&labels.SequenceEqual(names)&&natural.SequenceEqual(sizes)&&customHead==headHeight)return;
  if(head.Capture)head.Capture=false;
  if(rail.Capture)rail.Capture=false;
  generation=gen;longSeed=large;ids=id;labels=(string[])names.Clone();
  natural=(int[])sizes.Clone();customHead=headHeight;
  resize=over=hot=-1;offset=0;extent=0;lastWidth=-1;
  LoadColumns();Fit();head.Invalidate();Invalidate();
 }
 bool Extended{get{return generation==7||natural.Length==labels.Length||ids&&labels.Length!=5||!ids&&labels.Length!=16&&labels.Length!=17;}}
#else
 readonly bool longSeed;
#endif
 readonly static Color ink=Skin.C(0x25272D),charcoal=Skin.C(0x30333a),gold=Skin.C(0xffcd42);
 string[] labels=new string[0];
 int[] widths=new int[0];
 int viewport,offset,extent,over=-1,hot=-1;
 bool ids;
 int lastWidth=-1,lastHeight=-1;
 public PredictionTable(Control heading,Control holder,bool largeSeed,Func<int> column,Func<bool> reverse,Action<int> sortBy){
  head=heading;sort=column;descending=reverse;click=sortBy;longSeed=largeSeed;
  DoubleBuffered=true;FullRowSelect=true;MultiSelect=false;HideSelection=false;
  BorderStyle=BorderStyle.None;View=View.Details;HeaderStyle=ColumnHeaderStyle.None;
  OwnerDraw=true;ShowItemToolTips=true;AccessibleName="预测目标";
  SmallImageList=new ImageList{ImageSize=new Size(1,34)};
  Columns.Add("预测目标",1);Font=han;
  head.BackColor=charcoal;head.Cursor=Cursors.Hand;
  head.Paint+=PaintHead;
  BindHeader();
  rail=new Slider();rail.Visible=false;rail.ScrollTo=ScrollTo;
  holder.Controls.Add(rail);
  VisibleChanged+=(s,e)=>{rail.Visible=Visible&&extent>viewport;};
  MouseMove+=(s,e)=>{var row=GetItemAt(4,e.Y);int n=row==null?-1:row.Index;if(n!=over){int old=over;over=n;RefreshItem(old);RefreshItem(n);}};
  MouseLeave+=(s,e)=>{int old=over;over=-1;RefreshItem(old);};
 }
 void RefreshItem(int i){if(IsHandleCreated&&!IsDisposed&&i>=0&&i<VirtualListSize)RedrawItems(i,i,true);}
 protected override void Dispose(bool disposing){
  if(disposing){
   if(SmallImageList!=null){var images=SmallImageList;SmallImageList=null;images.Dispose();}
   digits.Dispose();frameFont.Dispose();han.Dispose();bold.Dispose();symbol.Dispose();
  }
  base.Dispose(disposing);
 }
 public void Configure(string[] names,bool id){
  if(ids==id&&labels.SequenceEqual(names))return;
  ids=id;labels=names;over=hot=-1;offset=0;lastWidth=-1;
  LoadColumns();
  Fit();
 }
 // With a narrow viewport the rightmost position exchanges Seed and PID
 // for a group of whole trailing fields, including the PSV.
 int[] Sizes(int room){
#if SHARED_TABLE
  if(Extended){
   int[] custom=Enumerable.Range(0,labels.Length).Select(i=>Math.Max(MinSize(i),Math.Min(420,
      i<natural.Length?natural[i]:i==0?84:labels[i].Contains("PID")||labels[i].Contains("Seed")?103:
      labels[i].Length<=2?68:labels[i].Length*15+24))).ToArray();
   int slack=Math.Max(0,room-custom.Sum());
   for(int i=0;i<custom.Length&&slack>0;i++){
    int add=slack/(custom.Length-i);slack-=add;custom[i]+=add;
   }
   return custom;
  }
#endif
  int[] a;
  if(ids)a=new[]{84,longSeed?150:99,94,94,longSeed?120:160};
  else a=new[]{76,longSeed?148:90,82,56,46,54,40,40,40,40,40,40,58,80,86,48};
  if(!ids&&labels.Length==17)a=a.Concat(new[]{100}).ToArray();
  bool scroll=!ids&&a.Sum()>room;
  if(scroll){
   a=room<724?new[]{70,longSeed?139:94,longSeed?74:91,50,42,53,36,36,36,36,36,36,57,72,72,41}
             :new[]{76,longSeed?146:101,longSeed?80:97,56,46,58,44,44,44,44,44,44,57,72,72,41};
   if(labels.Length==17)a=a.Concat(new[]{100}).ToArray();
  }
  int count=scroll?12:a.Length;
  int extra=Math.Max(0,room-a.Take(count).Sum());
  if(!ids){
   int bump=extra/count;
   for(int i=6;i<12;i++)a[i]+=bump;
   extra-=bump*6;
  }
  int divide=count-(ids?0:6);
  for(int i=0;i<count;i++){
   if(!ids&&i>=6&&i<=11)continue;
   int add=extra/divide--;a[i]+=add;extra-=add;
  }
  if(scroll){
   int end=a[1]+a[2]-a.Skip(12).Sum();
   for(int i=3;end<0&&i<=5;i++)end+=a[i];
   if(end>=0){
    a[13]+=end*2/5;a[14]+=end*2/5;a[15]+=end-2*(end*2/5);
   }
  }
  return a;
 }
 public void Fit(){
  if(Parent==null||labels.Length==0||Parent.Width<80||Parent.Height<50)return;
  int width=Parent.ClientSize.Width-2,height=Parent.ClientSize.Height-2;
  if(lastWidth==width&&lastHeight==height)return;
  lastWidth=width;lastHeight=height;
  int oldMax=extent-viewport;bool atEnd=oldMax>0&&offset==oldMax;
  viewport=Math.Max(54,width-SystemInformation.VerticalScrollBarWidth);
  ApplyColumns();extent=widths.Sum();
  int top=height>=150?35:26;
#if SHARED_TABLE
  if(customHead>0)top=Math.Min(Math.Max(22,customHead),Math.Max(22,height-30));
#endif
  int footer=extent>viewport?17:0;
  head.SetBounds(1,1,width,top);
  if(Columns[0].Width!=viewport)Columns[0].Width=viewport;
  SetBounds(1,1+top,width,Math.Max(1,height-top-footer));
  rail.SetBounds(1+widths[0],1+height-footer,Math.Max(1,viewport-widths[0]),footer);
  rail.Visible=Visible&&footer>0;
  rail.Measure(viewport-widths[0],extent-widths[0]);
  ScrollTo(atEnd?extent-viewport:offset);head.Invalidate();Invalidate();
 }
 void ScrollTo(int x){
  int next=Math.Max(0,Math.Min(x,extent-viewport));
  rail.Position=next;
  if(offset==next)return;
  offset=next;Invalidate();head.Invalidate();
 }
 protected override void OnMouseWheel(MouseEventArgs e){
  if((ModifierKeys&Keys.Shift)!=0&&extent>viewport)ScrollTo(offset-e.Delta);
  else base.OnMouseWheel(e);
 }
 protected override bool ProcessCmdKey(ref Message msg,Keys keyData){
  if(extent>viewport&&(keyData==Keys.Left||keyData==Keys.Right)){
   ScrollTo(offset+(keyData==Keys.Left?-64:64));return true;
  }
  return base.ProcessCmdKey(ref msg,keyData);
 }
 int ColumnAt(int x){
  if(widths.Length==0||x<0||x>=viewport)return -1;
  if(x<widths[0])return 0;
  x+=offset;
  for(int n=0;n<widths.Length;n++){x-=widths[n];if(x<0)return visual[n];}
  return -1;
 }
 static void Fill(Graphics g,Rectangle rect,Color color){
  using(var b=new SolidBrush(color))g.FillRectangle(b,rect);
 }
 static readonly TextFormatFlags flags=TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|
   TextFormatFlags.SingleLine|TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis|TextFormatFlags.PreserveGraphicsClipping;
 void PaintHead(object sender,PaintEventArgs e){
  e.Graphics.Clear(charcoal);
  DrawCells(e.Graphics,0,head.Height,null,false,false,false);
 }
 internal bool PickingLocked {
  get{return !head.Enabled;}
  set{if(head.Enabled==value)head.Enabled=!value;}
 }
 protected override void WndProc(ref Message msg){
  if(PickingLocked&&(msg.Msg==0x201||msg.Msg==0x203||msg.Msg==0x204||msg.Msg==0x206||msg.Msg==0x100||msg.Msg==0x102))return;
  base.WndProc(ref msg);
 }
 protected override void OnDrawSubItem(DrawListViewSubItemEventArgs e){
  if(e.ColumnIndex!=0||e.Item==null||widths.Length==0)return;
  bool disabled=false;
#if SHARED_TABLE
  disabled=DisabledRow!=null&&DisabledRow(e.ItemIndex);
#endif
#if FOURTH
  var t=e.Item.Tag as StarterTarget;disabled=t!=null&&t.Unavailable!=null;
#endif
  DrawCells(e.Graphics,e.Bounds.Top,e.Bounds.Height,e.Item,e.Item.Selected,e.ItemIndex%2==1,disabled);
 }
 void DrawCells(Graphics g,int top,int height,ListViewItem item,bool selected,bool odd,bool disabled){
  if(widths.Length==0)return;
  bool isHead=item==null;
  Color row=selected?Skin.C(0xfff1bf):!isHead&&item.Index==over?Skin.C(0xfff8e3):odd?Skin.C(0xf7f8fa):Color.White;
  if(!isHead)Fill(g,new Rectangle(0,top,ClientSize.Width,height),row);
  var saved=g.Save();
  int left=widths[0]-offset;
  g.SetClip(new Rectangle(widths[0],top,Math.Max(0,viewport-widths[0]),height),System.Drawing.Drawing2D.CombineMode.Intersect);
  for(int loop=1;loop<=widths.Length;loop++){
   int pos=loop%widths.Length,i=visual[pos];
   if(i==0){g.Restore(saved);left=0;}
   int size=widths[pos],x=left;left+=size;
   if(x>=viewport||(i>0&&left<=widths[0]))continue;
   bool stat=!ids&&i>=6&&i<=11;
#if SHARED_TABLE
   if(Extended)stat=!ids&&(labels[i]=="HP"||labels[i]=="攻击"||labels[i]=="防御"||labels[i]=="特攻"||labels[i]=="特防"||labels[i]=="速度");
#endif
   string val=isHead?labels[i]:i<item.SubItems.Count?item.SubItems[i].Text:"";
   var box=new Rectangle(x,top,size,height);
   bool edge=i==0||i==1||(!ids&&(i==2||i==5||i==11));
   Color color=ink;
   Font face=han;
   var align=TextFormatFlags.HorizontalCenter;
   if(isHead){
    Fill(g,box,i==0?gold:hot==i?Skin.C(0x505664):stat?Skin.C(0x40444d):charcoal);
    color=i==0?ink:Color.White;face=bold;
    if(i==sort()){
     int arrow=x+size-7,mid=top+height/2;
     int d=descending()?1:-1;
     using(var b=new SolidBrush(i==0?ink:gold))g.FillPolygon(b,new[]{new Point(arrow-3,mid-d*2),new Point(arrow+3,mid-d*2),new Point(arrow,mid+d*2)});
     if(size<50){box.X-=3;}
    }
   }else if(i==0){
    if(selected)Fill(g,box,Skin.C(0xffde78));
    if(!disabled&&item.Name=="verified"){
     using(var b=new SolidBrush(Skin.C(0x13784e)))g.FillEllipse(b,x+4,top+height/2-3,6,6);
    }
    face=frameFont;align=TextFormatFlags.Right;
    box.Width-=Math.Max(5,(size-55)/2);
    if(val.Length>7){face=digits;box.Width=size-2;}
#if SHARED_TABLE
   }else if(Extended&&!stat){
    if(labels[i]=="性别"){face=symbol;color=val=="♂"?Skin.C(0x336dad):val=="♀"?Skin.C(0xab4868):ink;}
    else if(val=="方闪"||val=="星闪"||val=="闪光"){color=Skin.C(0x905b00);face=bold;}
    else if(val.Length!=0&&val.All(c=>c<128))face=digits;
   }else if(generation==6&&ids&&i==4){
    face=han;
#elif SIX_DESK
   }else if(ids&&i==4){
    face=han;
#endif
   }else if(i<=2||ids||stat||i==12||i==15){
    face=digits;
    if(stat&&val=="31"){face=frameFont;color=Skin.C(0x13784e);}
    else if(i<=2)color=Skin.C(0x434856);
   }else if(i==4){
    face=symbol;color=val=="♂"?Skin.C(0x336dad):val=="♀"?Skin.C(0xab4868):ink;
   }else if(i==5){
    if(val=="方闪"||val=="星闪"||val=="闪光"){color=Skin.C(0x905b00);if(val=="方闪")face=bold;}
    else color=Skin.C(0x646c77);
   }
   if(disabled)color=Skin.C(0x898d96);
   if(edge)Fill(g,new Rectangle(x+size-1,top,1,height),isHead?(i==0?gold:Skin.C(0x51555d)):Skin.C(0xe8eaec));
#if SHARED_TABLE
   if(generation==3&&!isHead&&stat&&val.IndexOf('\n')>=0){
    var lines=val.Split('\n');
    int visible=Math.Max(1,Math.Min(lines.Length,height/18));
    int y=top+(height-visible*18)/2;
    for(int k=0;k<visible;k++){
     string part=k==visible-1&&lines.Length>visible?"…":lines[k];
     bool full=part=="31"&&!disabled;
     TextRenderer.DrawText(g,part,full?frameFont:digits,
         new Rectangle(x,y+18*k,size,18),full?Skin.C(0x13784e):color,flags|align);
    }
    continue;
   }
#endif
   TextRenderer.DrawText(g,val,face,box,color,flags|align);
  }
 }
 sealed class Slider:Control {
  int start=-1,pos,room,total;
  public Action<int> ScrollTo;
  public int Position {set{pos=value;Invalidate();}}
  int Thumb {get{return Math.Min(Width,Math.Max(28,Width*room/Math.Max(1,total)));}}
  int LeftEdge {get{return (Width-Thumb)*pos/Math.Max(1,total-room);}}
  public Slider(){
   DoubleBuffered=true;Cursor=Cursors.Hand;TabStop=false;AccessibleRole=AccessibleRole.ScrollBar;AccessibleName="左右滚动预测目标";
   BackColor=Skin.C(0xf4f5f6);SetStyle(ControlStyles.ResizeRedraw,true);
  }
  public void Measure(int window,int content){room=Math.Max(0,window);total=content;Invalidate();}
  protected override void OnPaint(PaintEventArgs e){
   base.OnPaint(e);int left=LeftEdge+3,width=Thumb-6;int h=Height-8;
   if(h<=1||width<=h)return;
   e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
   using(var b=new SolidBrush(Skin.C(start>=0?0xd49a14:ClientRectangle.Contains(PointToClient(MousePosition))?0x727987:0xabb0b9))){
    e.Graphics.FillRectangle(b,left+h/2,4,width-h,h);
    e.Graphics.FillEllipse(b,left,4,h,h);e.Graphics.FillEllipse(b,left+width-h,4,h,h);
   }
  }
  protected override void OnMouseDown(MouseEventArgs e){
   if(e.Button!=MouseButtons.Left)return;
   if(e.X<LeftEdge||e.X>=LeftEdge+Thumb){ScrollTo(pos+(e.X<LeftEdge?-room:room));return;}
   start=e.X-LeftEdge;Capture=true;Invalidate();
  }
  protected override void OnMouseMove(MouseEventArgs e){
   if(start>=0)ScrollTo((int)Math.Round((e.X-start)*(double)(total-room)/Math.Max(1,Width-Thumb)));
  }
  protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture){start=-1;Invalidate();}base.OnMouseCaptureChanged(e);}
  protected override void OnMouseUp(MouseEventArgs e){Capture=false;start=-1;Invalidate();}
  protected override void OnMouseEnter(EventArgs e){Invalidate();}
  protected override void OnMouseLeave(EventArgs e){Invalidate();}
 }
}
