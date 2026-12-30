using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

static class Skin {
 public static Color C(int rgb){return Color.FromArgb(255,(rgb>>16)&255,(rgb>>8)&255,rgb&255);}
 public static Color Navy=C(0x24262b),Ink=C(0x1f2633),Page=C(0xf6f6f5),Head=C(0xf5f5f4),
  Line=C(0xe4e4e1),Blue=C(0x1764e8),Muted=C(0x6b7280),Inactive=C(0xa3a9b7),Sub=C(0xe5e9f2),
  Edge=C(0xc4cad6),Green=C(0x16a34a),Orange=C(0xf59e0b),Error=C(0xd9534f),Select=C(0xfff3cb);
 public static Font Font(float size,bool bold=false){return new Font("Microsoft YaHei UI",(float)Math.Round(size*4/3),bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);}
 public static readonly TextFormatFlags Flags=TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis;
 public static int Measure(string s,Font f){return TextRenderer.MeasureText(s,f,new Size(32000,200),TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding).Width;}
 public static void EdgeBox(Graphics g,Rectangle r,Color c){using(var p=new Pen(c))g.DrawRectangle(p,r.X,r.Y,r.Width-1,r.Height-1);}
 public static void Arrow(Graphics g,int x,int y,Color color,int dir){
  var points=dir==0?new[]{new Point(x-4,y-2),new Point(x+4,y-2),new Point(x,y+2)}:
   dir==1?new[]{new Point(x-2,y-4),new Point(x-2,y+4),new Point(x+2,y)}:
   new[]{new Point(x-4,y+2),new Point(x+4,y+2),new Point(x,y-2)};
  using(var b=new SolidBrush(color))g.FillPolygon(b,points);
 }
 public static void Surface(Graphics g,Rectangle rect,Color fill,Color border,int radius,int stroke=1){
  float b=stroke/2f,x=rect.X+b,y=rect.Y+b,w=rect.Width-stroke,h=rect.Height-stroke;
  float d=Math.Min(2*radius,Math.Min(w,h));
  if(d<1)return;
  var old=g.SmoothingMode;g.SmoothingMode=SmoothingMode.AntiAlias;
  using(var path=new GraphicsPath()){
   path.AddArc(x,y,d,d,180,90);path.AddArc(x+w-d,y,d,d,270,90);
   path.AddArc(x+w-d,y+h-d,d,d,0,90);path.AddArc(x,y+h-d,d,d,90,90);path.CloseFigure();
   using(var brush=new SolidBrush(fill))g.FillPath(brush,path);
   using(var p=new Pen(border,stroke))g.DrawPath(p,path);
  }
  g.SmoothingMode=old;
 }
 public static void Symbol(Graphics g,string name,int x,int y,Color color){
  var st=g.Save();g.TranslateTransform(x,y);g.SmoothingMode=SmoothingMode.AntiAlias;
  using(var p=new Pen(color,1.35f))using(var b=new SolidBrush(color)){
   switch(name){
    case "egg":g.DrawClosedCurve(p,new[]{new Point(0,-8),new Point(-6,2),new Point(0,7),new Point(6,2)},.65f,FillMode.Winding);g.FillEllipse(b,-3,-1,3,3);g.FillEllipse(b,1,2,2,2);break;
    case "leaf":g.DrawBezier(p,-5,5,-9,-4,-1,-4,7,-7);g.DrawBezier(p,7,-7,7,1,5,8,-5,5);g.DrawLine(p,-7,7,2,-2);break;
    case "pin":g.DrawArc(p,-6,-8,12,12,140,260);g.DrawLines(p,new[]{new Point(-5,2),new Point(0,8),new Point(5,2)});g.DrawEllipse(p,-2,-4,4,4);break;
    case "id":g.DrawRectangle(p,-8,-6,16,12);g.DrawEllipse(p,-5,-3,4,4);g.DrawArc(p,-6,2,6,5,180,180);g.DrawLine(p,2,-2,5,-2);g.DrawLine(p,2,2,5,2);break;
    case "clock":g.DrawEllipse(p,-7,-7,14,14);g.DrawLines(p,new[]{new Point(0,-4),new Point(0,0),new Point(4,2)});break;
    case "history":g.DrawArc(p,-7,-7,14,14,188,334);g.DrawLines(p,new[]{new Point(-8,-5),new Point(-7,0),new Point(-3,-2)});g.DrawLines(p,new[]{new Point(0,-4),new Point(0,0),new Point(4,2)});break;
    case "keys":g.DrawRectangle(p,-8,-5,16,10);for(int i=-5;i<=5;i+=3)g.FillRectangle(b,i,-2,1,2);g.DrawLine(p,-4,2,4,2);break;
    case "▶":g.FillPolygon(b,new[]{new Point(-4,-5),new Point(-4,5),new Point(5,0)});break;
    case "■":g.FillRectangle(b,-3,-3,7,7);break;
    case "⤒":g.DrawLine(p,0,5,0,-3);g.DrawLines(p,new[]{new Point(-3,0),new Point(0,-3),new Point(3,0)});g.DrawLine(p,-4,-5,4,-5);break;
    case "◎":g.DrawEllipse(p,-3,-3,6,6);g.FillEllipse(b,-1,-1,2,2);break;
    case "🔍":g.DrawEllipse(p,-7,-7,10,10);p.Width=3;g.DrawLine(p,2,2,7,7);break;
    case "📋":g.DrawRectangle(p,-4,-5,9,11);g.FillRectangle(b,-2,-6,5,3);g.DrawLine(p,-2,0,3,0);g.DrawLine(p,-2,3,2,3);break;
    case "🎮":
     g.DrawClosedCurve(p,new[]{new Point(-5,-3),new Point(5,-3),new Point(7,4),new Point(3,2),new Point(-3,2),new Point(-7,4)},.45f,FillMode.Winding);
     g.DrawLine(p,-5,0,-1,0);g.DrawLine(p,-3,-2,-3,2);g.FillEllipse(b,2,0,2,2);g.FillEllipse(b,4,-2,2,2);break;
    case "🌐":g.DrawEllipse(p,-7,-7,14,14);g.DrawEllipse(p,-3,-7,6,14);g.DrawLine(p,-7,0,7,0);g.DrawLine(p,-6,-4,6,-4);g.DrawLine(p,-6,4,6,4);break;
    case "🌸":for(int i=0;i<6;i++){g.DrawEllipse(p,-3,-8,6,6);g.RotateTransform(60);}g.FillEllipse(b,-2,-2,4,4);break;
    case "wave":for(int i=-4;i<=4;i+=4)g.DrawCurve(p,new[]{new Point(-7,i+1),new Point(-3,i-1),new Point(3,i+1),new Point(7,i-1)});break;
    case "⚙":g.DrawEllipse(p,-6,-6,12,12);g.DrawEllipse(p,-2.5f,-2.5f,5,5);p.Width=2;for(int i=0;i<8;i++){g.DrawLine(p,0,-6,0,-8);g.RotateTransform(45);}break;
    case "↻":g.DrawArc(p,-5,-5,10,10,-70,300);g.DrawLines(p,new[]{new Point(2,-6),new Point(2,-3),new Point(5,-4)});break;
    case "up":Arrow(g,0,0,color,2);break;
    case "▾":case "▸":Arrow(g,0,0,color,name=="▸"?1:0);break;
   }
  }g.Restore(st);
 }
}

sealed class CaptionLabel:Label {
 protected override void OnPaint(PaintEventArgs e){
  if(TextAlign!=ContentAlignment.MiddleLeft||Text.Length==0){base.OnPaint(e);return;}
  TextRenderer.DrawText(e.Graphics,Text,Font,new Rectangle(2,1,Width-2,Height-1),ForeColor,Skin.Flags);
 }
}
sealed class Card:Panel {
 public Color Edge=Skin.Line;
 public Card(){DoubleBuffered=true;ResizeRedraw=true;BackColor=Color.White;}
 protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);Skin.EdgeBox(e.Graphics,ClientRectangle,Edge);}
}

sealed class ActionButton:Button {
 internal void InvokeFromMenu(){if(Enabled)OnClick(EventArgs.Empty);}
 public string Symbol="";
 public bool Primary,LeftAligned,Tab,Soft;
 public int Inset=4;
 bool hover,pressed;
 public ActionButton(){
  FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;Cursor=Cursors.Hand;
  SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
 }
 protected override void OnMouseEnter(EventArgs e){hover=true;base.OnMouseEnter(e);Invalidate();}
 protected override void OnMouseLeave(EventArgs e){hover=pressed=false;base.OnMouseLeave(e);Invalidate();}
 protected override void OnMouseDown(MouseEventArgs e){pressed=true;base.OnMouseDown(e);Invalidate();}
 protected override void OnMouseUp(MouseEventArgs e){pressed=false;base.OnMouseUp(e);Invalidate();}
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;bool dark=BackColor==Skin.Blue||BackColor==Skin.Navy;
  Color bg=!Enabled&&Primary?Skin.Sub:BackColor,fg=Enabled||Tab?ForeColor:Skin.Inactive;if(Enabled&&bg==Skin.Blue&&fg==Color.White){bg=Skin.C(0xffcf42);fg=Skin.Ink;}
  if(hover&&Enabled)bg=dark?(pressed?Skin.C(0x1250c0):bg):(pressed?Skin.Select:Skin.Head);
  if(Soft||Tab){
   g.Clear(Parent==null?Skin.Page:Parent.BackColor);
   if(hover&&Enabled&&dark)bg=ControlPaint.Light(BackColor,.13f);
   if(bg.GetBrightness()<.55f&&Enabled&&ForeColor==Color.White)fg=Color.White;
   if(hover&&Enabled&&ForeColor==Color.White&&!dark)bg=ControlPaint.Light(BackColor,.1f);
   if(Enabled&&BackColor==Skin.Blue&&ForeColor==Color.White){bg=Skin.C(pressed?0xffbf13:hover?0xffc832:0xffcf42);fg=Skin.Ink;}Skin.Surface(g,ClientRectangle,bg,bg==Color.White?Skin.Line:bg,Tab?8:6);
  }else using(var brush=new SolidBrush(bg))g.FillRectangle(brush,ClientRectangle);
  int pad=Symbol==""?0:Symbol=="📋"?16:Symbol=="▾"||Symbol=="▸"?18:Symbol=="◎"||Symbol=="■"?16:24;
  int x=LeftAligned?Inset:Math.Max(2,(Width-Skin.Measure(Text,Font)-pad)/2);
  if(Symbol=="up"||Text==""&&Symbol=="▾"){Skin.Symbol(g,Symbol,Width/2,Height/2,fg);return;}
  if(pad!=0)Skin.Symbol(g,Symbol,x+(pad==24?8:6),Height/2,fg);
  TextRenderer.DrawText(g,Text,Font,new Rectangle(x+pad,1,Width-x-pad,Height-1),fg,Skin.Flags);
  if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,new Rectangle(2,2,Width-5,Height-5),fg,bg);
 }
}

// The dropdown remains a native accessible ComboBox, with the same flat edit surface as ttk clam.
sealed class Picker:ComboBox { public bool TargetLayout;
 [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern int SaveDC(IntPtr hdc);
 [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern bool RestoreDC(IntPtr hdc,int state);
 public Action<int> ScrollFilter;
 public Picker(){
  DropDownStyle=ComboBoxStyle.DropDownList;DrawMode=DrawMode.OwnerDrawFixed;FlatStyle=FlatStyle.Flat;
  BackColor=Color.White;ForeColor=Skin.Ink;MaxDropDownItems=14;IntegralHeight=true;Cursor=Cursors.Hand;
 }
 protected override void OnMouseWheel(MouseEventArgs e){
  if(DroppedDown)base.OnMouseWheel(e);
  else{if(ScrollFilter!=null)ScrollFilter(e.Delta);var a=e as HandledMouseEventArgs;if(a!=null)a.Handled=true;}
 }
 protected override void OnDrawItem(DrawItemEventArgs e){
  if(e.Index<0||e.Index>=Items.Count)return; if(TargetLayout){TargetRows.Paint(e.Graphics,e.Bounds,Font,GetItemText(Items[e.Index]),(e.State&DrawItemState.Selected)!=0);return;}
  using(var bg=new SolidBrush((e.State&DrawItemState.Selected)!=0?Skin.Select:Color.White))e.Graphics.FillRectangle(bg,e.Bounds);
  var r=e.Bounds;r.Inflate(-5,0);TextRenderer.DrawText(e.Graphics,GetItemText(Items[e.Index]),Font,r,Skin.Ink,Skin.Flags);
 }
 void Display(Graphics g){
  g.FillRectangle(Brushes.White,ClientRectangle);var color=Enabled?Skin.Ink:Skin.Inactive;
  Skin.EdgeBox(g,ClientRectangle,Focused?Skin.Blue:Skin.Edge);
  using(var p=new Pen(Skin.Edge))g.DrawLine(p,Width-15,0,Width-15,Height-1);
  Skin.Arrow(g,Width-8,Height/2,color,0);
  TextRenderer.DrawText(g,Text,Font,new Rectangle(6,0,Width-22,Height),color,Skin.Flags);
 }
 protected override void WndProc(ref Message m){
  if((m.Msg==792||m.Msg==791)&&m.WParam!=IntPtr.Zero){
   int state=SaveDC(m.WParam);
   try{using(var g=Graphics.FromHdc(m.WParam)){g.SetClip(ClientRectangle);Display(g);}}
   finally{RestoreDC(m.WParam,state);}
   return;
  }
  base.WndProc(ref m);
  if(IsDisposed||!IsHandleCreated)return;
  if(m.Msg==15){using(var g=CreateGraphics())Display(g);}
 }
}
sealed class StatBox:NumericUpDown {
 public Action<int> ScrollFilter;
 protected override void OnMouseWheel(MouseEventArgs e){if(ScrollFilter!=null)ScrollFilter(e.Delta);var a=e as HandledMouseEventArgs;if(a!=null)a.Handled=true;}
}
sealed class Results:ListView {
 public Results(){
  DoubleBuffered=true;FullRowSelect=true;MultiSelect=false;HideSelection=false;View=View.Details;
  HeaderStyle=ColumnHeaderStyle.None;BorderStyle=BorderStyle.None;OwnerDraw=true;ShowItemToolTips=true;
  SmallImageList=new ImageList{ImageSize=new Size(1,35)};
 }
 protected override void Dispose(bool disposing){if(disposing&&SmallImageList!=null){var a=SmallImageList;SmallImageList=null;a.Dispose();}base.Dispose(disposing);}
 protected override void OnDrawSubItem(DrawListViewSubItemEventArgs e){
  var r=e.Bounds;if(e.ColumnIndex==0)r.Width=Columns[0].Width;
  using(var bg=new SolidBrush(e.Item.Selected?Skin.Select:e.ItemIndex%2==0?Color.White:Skin.C(0xfafbfd)))e.Graphics.FillRectangle(bg,r);
  r.X+=5;r.Width-=7;
  var target=e.Item.Tag as StarterTarget;
  if(target!=null&&target.Unavailable!=null){
   TextRenderer.DrawText(e.Graphics,e.SubItem.Text,Font,r,Color.Gray,Skin.Flags);
  }else if(e.ColumnIndex==5&&target!=null&&!target.IsId&&!target.Pending){
   string[] stats=e.SubItem.Text.Split('/');
   int width=r.Width/6;
   for(int i=0;i<stats.Length;i++){
    string value=stats[i].Trim();
    var color=value=="31"?Color.Firebrick:value=="0"?Color.RoyalBlue:Skin.Ink;
    TextRenderer.DrawText(e.Graphics,value,Font,new Rectangle(r.X+i*width,r.Y,width,r.Height),color,TextFormatFlags.NoPadding|TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
   }
  }else TextRenderer.DrawText(e.Graphics,e.SubItem.Text,Font,r,target!=null&&target.Shiny?Skin.C(0xa54509):Skin.Ink,Skin.Flags);
 }
}
