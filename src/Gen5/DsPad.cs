using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// The twelve indices are shared with both emulators' keyboard mappings.
partial class Window {
 DsPad dsPad;
 void CreateDsPad(){
  dsPad=new DsPad(press=>{
   padBits=!busy&&p.Live&&!p.Held?press:0;
   if(!p.Live||IsDisposed||Disposing)return;
#if FOURTH
   PumpDisplay();
#else
   Tick();
#endif
  },()=>{if(ds.Enabled&&ds.Visible&&!busy)ds.Focus();},tips);
  pad.Controls.Add(dsPad);dsPad.Dock=DockStyle.Fill;
  Deactivate+=(s,e)=>dsPad.CancelPress();
 }
 void SizeDsPad(){
  if(ds.Parent!=stage||!pad.Visible||!stage.Visible)return;
  if(preview){
   int wide=Math.Max(194,Math.Min(290,stage.Width/3));
   int tall=Math.Min(140,stage.Height-44);
   ds.SetBounds(3,37,stage.Width-wide-15,stage.Height-40);
   pad.SetBounds(ds.Right+6,37+(stage.Height-40-tall)/2,wide,tall);
  }else{
   int tall=Math.Max(106,Math.Min(158,Math.Min((stage.Width+36)/3,stage.Height/3)));
   int dsHeight=Math.Max(100,stage.Height-87-tall);
   ds.SetBounds(3,34,stage.Width-6,dsHeight);
   pad.SetBounds(5,ds.Bottom,stage.Width-10,tall);
  }
  dsPad.BringToFront();
 }
}

sealed class DsPad:Control {
 readonly Action<int> send;
 readonly Action focus;
 readonly ToolTip tips;
 readonly Rectangle[] keys=new Rectangle[12];
 int pressed,hover,hardware;
 bool tracking;
 Point center;
 int unit;
 static Color PaintColor(int rgb){return Color.FromArgb(255,(rgb>>16)&255,(rgb>>8)&255,rgb&255);}
 static readonly Color Dark=PaintColor(0x151f30), Face=PaintColor(0x344154), Border=PaintColor(0x58677e);
 static readonly Color Ink=PaintColor(0x171e2b), Gold=PaintColor(0xffcd48), Letter=PaintColor(0xf5f7fb);
 public DsPad(Action<int> changed,Action focus,ToolTip tips){
  send=changed;this.focus=focus;this.tips=tips;
  SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
  SetStyle(ControlStyles.Selectable,false);
  TabStop=false;Name="dsController";AccessibleName="虚拟按键";
  BackColor=Dark;
 }
 protected override void OnResize(EventArgs e){
  base.OnResize(e);
  if(keys==null||Width<150||Height<70)return;
  if(tracking)CancelPress();
  int w=Width,h=Height;
  int shoulder=Math.Max(19,Math.Min(26,h/6));
  int sw=Math.Max(54,Math.Min(91,w/4));
  keys[8]=new Rectangle(7,4,sw,shoulder);
  keys[9]=new Rectangle(w-7-sw,4,sw,shoulder);
  int ch=h-shoulder-11;
  int area=Math.Min(ch,(w-Math.Min(98,w/4)-14)/2);
  unit=Math.Max(12,Math.Min(34,area/3));
  int cy=shoulder+5+ch/2;
  int cx=Math.Max(area/2+4,w*21/100);
  cx=Math.Min(cx,(w-Math.Min(95,w/4)-area)/2);
  center=new Point(cx,cy);
  int rx=w-cx;
  keys[0]=Around(cx,cy-unit,unit+1);keys[1]=Around(cx,cy+unit,unit+1);
  keys[2]=Around(cx-unit,cy,unit+1);keys[3]=Around(cx+unit,cy,unit+1);
  int sep=Math.Max(14,(int)Math.Round(area*.323));
  int dia=Math.Max(17,(int)Math.Round(area*.355));
  keys[4]=Around(rx+sep,cy,dia);keys[5]=Around(rx,cy+sep,dia);
  keys[6]=Around(rx,cy-sep,dia);keys[7]=Around(rx-sep,cy,dia);
  int middle=Math.Max(48,Math.Min(86,w-2*(cx+area/2)-10));
  int sh=Math.Max(18,Math.Min(25,ch/4));
  keys[10]=new Rectangle((w-middle)/2,cy-sh-4,middle,sh);
  keys[11]=new Rectangle((w-middle)/2,cy+5,middle,sh);
 }
 static Rectangle Around(int x,int y,int size){return new Rectangle(x-size/2,y-size/2,size,size);}
 static int AtBit(int mask){for(int i=0;i<12;i++)if((mask&(1<<i))!=0)return i;return -1;}
 internal int Hit(Point p){
  if(!ClientRectangle.Contains(p)||unit==0)return 0;
  for(int i=8;i<12;i++)if(keys[i].Contains(p))return 1<<i;
  int dx=p.X-center.X,dy=p.Y-center.Y;
  int ax=Math.Abs(dx),ay=Math.Abs(dy);
  if(Math.Max(ax,ay)<=unit*3/2+1&&Math.Min(ax,ay)<unit){
   if(Math.Max(ax,ay)<Math.Max(3,unit/4))return 0;
   return ax>ay?(dx<0?4:8):(dy<0?1:2);
  }
  int key=-1,nearest=int.MaxValue;
  for(int i=4;i<=7;i++){
   var r=keys[i];int x=p.X-(r.Left+r.Width/2),y=p.Y-(r.Top+r.Height/2);
   int radius=r.Width/2+3;
   if(x*x+y*y<=radius*radius&&x*x+y*y<nearest){nearest=x*x+y*y;key=i;}
  }
  return key<0?0:1<<key;
 }
 void Press(int value){
  if(pressed==value)return;
  pressed=value;Invalidate();send(value);
 }
 internal void Feedback(int mask){
  mask&=4095;
  if(mask!=hardware){hardware=mask;if(Visible)Invalidate();}
 }
 internal void CancelPress(){
  tracking=false;hover=0;hardware=0;
  if(Capture)Capture=false;
  Press(0);Invalidate();
 }
 protected override void OnMouseDown(MouseEventArgs e){
  base.OnMouseDown(e);
  if(e.Button!=MouseButtons.Left||!Enabled)return;
  int mask=Hit(e.Location);if(mask==0)return;
  tracking=true;Capture=true;Press(mask);
 }
 protected override void OnMouseMove(MouseEventArgs e){
  base.OnMouseMove(e);
  int mask=Hit(e.Location);
  if(tracking){
   if((e.Button&MouseButtons.Left)==0){CancelPress();return;}
   Press(mask);
  }
  if(mask==hover)return;
  hover=mask;Cursor=mask==0?Cursors.Default:Cursors.Hand;Invalidate();
  int k=AtBit(mask);
  if(!tracking&&tips!=null)tips.SetToolTip(this,k<0?null:GameKeys.Buttons[k]+"  ·  "+GameKeys.Caption(GameKeys.Keyboard[k]));
 }
 protected override void OnMouseLeave(EventArgs e){
  base.OnMouseLeave(e);
  hover=0;if(tracking)Press(0);Invalidate();
 }
 protected override void OnMouseCaptureChanged(EventArgs e){
  base.OnMouseCaptureChanged(e);if(!Capture&&tracking)CancelPress();
 }
 protected override void OnMouseUp(MouseEventArgs e){
  base.OnMouseUp(e);if(e.Button!=MouseButtons.Left)return;
  CancelPress();focus();
 }
 protected override void OnEnabledChanged(EventArgs e){base.OnEnabledChanged(e);if(!Enabled)CancelPress();}
 protected override void OnVisibleChanged(EventArgs e){base.OnVisibleChanged(e);if(!Visible)CancelPress();}
 static GraphicsPath Round(Rectangle r,int curve){
  int d=Math.Max(2,Math.Min(Math.Min(r.Width,r.Height),curve*2));
  var path=new GraphicsPath();
  path.AddArc(r.Left,r.Top,d,d,180,90);path.AddArc(r.Right-d,r.Top,d,d,270,90);
  path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.Left,r.Bottom-d,d,d,90,90);
  path.CloseFigure();return path;
 }
 void Key(Graphics g,Rectangle r,int radius,Color face,Color edge,bool down){
  if(r.Width<3||r.Height<3)return;
  if(!down){
   var s=r;s.Y+=2;
   using(var p=Round(s,radius))using(var shadow=new SolidBrush(PaintColor(0x090f19)))g.FillPath(shadow,p);
  }else r.Y++;
  using(var p=Round(r,radius))using(var body=new SolidBrush(face))using(var rim=new Pen(edge,1)){
   g.FillPath(body,p);g.DrawPath(rim,p);
  }
 }
 protected override void OnPaint(PaintEventArgs e){
  base.OnPaint(e);
  var g=e.Graphics;g.Clear(Dark);g.SmoothingMode=SmoothingMode.AntiAlias;
  if(unit<1)return;
  int down=Enabled?(pressed|hardware):0;
  var text=Enabled?Letter:PaintColor(0x91a0b4);
  var edge=Enabled?Border:PaintColor(0x3b4758);
  int x=center.X,y=center.Y,a=unit/2;
  // One continuous cross with distinct tactile directions.
  using(var path=new GraphicsPath()){
   path.AddPolygon(new[]{new Point(x-a,y-unit-a),new Point(x+a,y-unit-a),new Point(x+a,y-a),
    new Point(x+unit+a,y-a),new Point(x+unit+a,y+a),new Point(x+a,y+a),new Point(x+a,y+unit+a),
    new Point(x-a,y+unit+a),new Point(x-a,y+a),new Point(x-unit-a,y+a),new Point(x-unit-a,y-a),new Point(x-a,y-a)});
   using(var shade=new Pen(PaintColor(0x0b111b),5){LineJoin=LineJoin.Round})g.DrawPath(shade,path);
   using(var fill=new SolidBrush(Face))g.FillPath(fill,path);
   using(var line=new Pen(edge,1){LineJoin=LineJoin.Round})g.DrawPath(line,path);
  }
  using(var dimple=new SolidBrush(PaintColor(0x202d40)))g.FillEllipse(dimple,x-a/2,y-a/2,a,a);
  using(var letters=new Font("Segoe UI",Math.Max(11,Math.Min(18,keys[4].Height*.53f)),FontStyle.Bold,GraphicsUnit.Pixel))
  using(var small=new Font("Segoe UI",Math.Max(9,Math.Min(12,keys[10].Width*.178f)),FontStyle.Bold,GraphicsUnit.Pixel))
  for(int i=0;i<12;i++){
   Rectangle r=keys[i];bool on=(down&(1<<i))!=0,hot=(hover&(1<<i))!=0;
   var cap=on?Gold:hot?PaintColor(0x4c6078):Face;
   var rim=on||hot?Gold:edge;
   if(i<4){
    var t=r;t.Inflate(-1,-1);
    if(on||hot)Key(g,t,4,cap,rim,on);
    int cx=r.Left+r.Width/2,cy=r.Top+r.Height/2;
    int dx=i==2?-1:i==3?1:0,dy=i==0?-1:i==1?1:0;
    int z=Math.Max(3,r.Width/5);
    using(var b=new SolidBrush(on?Ink:text))g.FillPolygon(b,new[]{
     new Point(cx+dx*z,cy+dy*z),new Point(cx-dx*z/2+dy*z,cy-dy*z/2-dx*z),new Point(cx-dx*z/2-dy*z,cy-dy*z/2+dx*z)});
   }else{
    Key(g,r,i<8||i>9?r.Height/2:7,cap,rim,on);
    if(on)r.Y++;
    TextRenderer.DrawText(g,GameKeys.Buttons[i].ToUpperInvariant(),i<8?letters:small,r,on?Ink:text,
     TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix);
   }
  }
 }
}
