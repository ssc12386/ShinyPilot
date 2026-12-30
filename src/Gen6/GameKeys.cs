using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

static class GameKeys {
 internal static readonly string[] Buttons={"Up","Down","Left","Right","A","B","X","Y","L","R","Start","Select"};
 internal static readonly Keys[] Keyboard={Keys.Up,Keys.Down,Keys.Left,Keys.Right,Keys.X,Keys.Z,Keys.S,Keys.A,Keys.Q,Keys.W,Keys.Enter,Keys.Back};
 internal const Keys Boost=Keys.Space;
 internal static string Caption(Keys key){
  switch(key){
   case Keys.Up:return "↑";
   case Keys.Down:return "↓";
   case Keys.Left:return "←";
   case Keys.Right:return "→";
   case Keys.Back:return "退格";
   case Keys.Enter:return "Enter";
   case Keys.Space:return "空格";
   default:return key.ToString();
  }
 }
}

// A non-activating guide stays outside the game and never receives key presses.
sealed class KeyGuide:Form {
 readonly Font titleFont=Skin.Font(12,true),normalFont=Skin.Font(10),keyFont=Skin.Font(10,true);
 readonly Rectangle closeBox=new Rectangle(201,5,30,31);
 readonly Action dismiss;
 protected override bool ShowWithoutActivation{get{return true;}}
 protected override CreateParams CreateParams{
  get{var cp=base.CreateParams;cp.ExStyle|=0x08000000|0x80;return cp;}
 }
 internal KeyGuide(Action onDismiss){
  dismiss=onDismiss;AutoScaleMode=AutoScaleMode.None;
  FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;
  ShowInTaskbar=false;DoubleBuffered=true;BackColor=Color.White;
  ClientSize=new Size(236,437);Text="模拟器键位对照";
 }
 protected override void Dispose(bool disposing){
  if(disposing){titleFont.Dispose();normalFont.Dispose();keyFont.Dispose();}
  base.Dispose(disposing);
 }
 protected override void OnMouseMove(MouseEventArgs e){
  Cursor=closeBox.Contains(e.Location)?Cursors.Hand:Cursors.Default;
  base.OnMouseMove(e);
 }
 protected override void OnMouseClick(MouseEventArgs e){
  if(e.Button==MouseButtons.Left&&closeBox.Contains(e.Location))dismiss();
  base.OnMouseClick(e);
 }
 static void Draw(Graphics g,string text,Font font,Color color,int x,int y,int w,int h,bool center=false){
  TextRenderer.DrawText(g,text,font,new Rectangle(x,y,w,h),color,Skin.Flags|(center?TextFormatFlags.HorizontalCenter:TextFormatFlags.Left));
 }
 void Key(Graphics g,string text,int x,int y,int width,bool blue=false){
  var box=new Rectangle(x,y,width,25);
  using(var b=new SolidBrush(blue?Skin.Blue:Skin.Page))g.FillRectangle(b,box);
  if(!blue)Skin.EdgeBox(g,box,Skin.Line);
  Draw(g,text,keyFont,blue?Color.White:Skin.Navy,x,y,width,25,true);
 }
 protected override void OnPaint(PaintEventArgs e){
  base.OnPaint(e);var g=e.Graphics;
  using(var b=new SolidBrush(Skin.Navy))g.FillRectangle(b,0,0,Width,42);
  Draw(g,"掌机按键  →  键盘",titleFont,Color.White,15,0,176,42);
  Draw(g,"×",titleFont,Color.White,closeBox.X,closeBox.Y,closeBox.Width,closeBox.Height,true);
  Draw(g,"方向",keyFont,Skin.Ink,15,55,53,25);
  for(int i=0;i<4;i++)Key(g,GameKeys.Caption(GameKeys.Keyboard[i]),74+38*i,55,33);
  using(var pen=new Pen(Skin.Line)){
   g.DrawLine(pen,15,92,221,92);
   g.DrawLine(pen,15,207,221,207);
   g.DrawLine(pen,15,287,221,287);
  }
  for(int i=4;i<=9;i++){
   int x=15+111*(i%2),y=103+34*((i-4)/2);
   Draw(g,GameKeys.Buttons[i],keyFont,Skin.Ink,x,y,35,25);
   Key(g,GameKeys.Caption(GameKeys.Keyboard[i]),x+35,y,60);
  }
  for(int i=10;i<12;i++){
   int y=218+(i-10)*33;
   Draw(g,GameKeys.Buttons[i],keyFont,Skin.Ink,15,y,100,25);
   Key(g,GameKeys.Caption(GameKeys.Keyboard[i]),134,y,87);
  }
  Draw(g,"下屏触控",normalFont,Skin.Ink,15,295,102,25);
  Draw(g,"鼠标左键",normalFont,Skin.Muted,134,295,87,25,true);
  using(var b=new SolidBrush(Skin.Select))g.FillRectangle(b,1,329,Width-2,56);
  Key(g,GameKeys.Caption(GameKeys.Boost),15,344,57,true);
  Draw(g,"按住加速，松开恢复",keyFont,Skin.Blue,82,343,147,27);
  Draw(g,"I J K L 摇杆   Shift 轻推",normalFont,Skin.Ink,12,387,212,22,true);
  Draw(g,"F6 暂停 / 恢复",normalFont,Skin.Muted,12,409,212,22,true);
  Skin.EdgeBox(g,ClientRectangle,Skin.Edge);
 }
 internal static Point? Beside(Rectangle game,Rectangle work,Size size){
  if(work.Height<size.Height)return null;
  int y=Math.Max(work.Top,Math.Min(game.Top,work.Bottom-size.Height));
  if(game.Right+size.Width+6<=work.Right)return new Point(game.Right+6,y);
  if(game.Left-size.Width-6>=work.Left)return new Point(game.Left-size.Width-6,y);
  return null;
 }
}

partial class Pilot {
 [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr w,out uint pid);
 [DllImport("user32.dll")] static extern IntPtr GetMenu(IntPtr w);
 ActionButton keyButton;
 KeyGuide keyGuide;
 bool showOnTool;
 void BuildKeyGuide(){
  keyGuide=new KeyGuide(()=>{showOnTool=false;keyGuide.Hide();});
  keyButton=Btn(this,"",()=>{
   showOnTool=!showOnTool;PlaceKeyGuide();
  });
  keyButton.Text="键位对照";keyButton.ForeColor=Skin.Blue;
  tips.SetToolTip(keyButton,"查看键位表。游戏画面中按住 "+GameKeys.Caption(GameKeys.Boost)+" 加速，松开恢复。");
  LocationChanged+=(s,e)=>{if(showOnTool)PlaceKeyGuide();};
  SizeChanged+=(s,e)=>{if(showOnTool)PlaceKeyGuide();};
  Deactivate+=(s,e)=>{showOnTool=false;keyGuide.Hide();};
  FormClosed+=(s,e)=>keyGuide.Dispose();
 }
 void PlaceKeyGuide(){
  if(IsDisposed||Disposing||!layoutReady||keyGuide.IsDisposed)return;
  var h=GetForegroundWindow();
  Point? at=null;
#if SIX_DESK
  if(workspace!=null){
    var owner=TopLevelControl as Form;
    if(owner==null||!showOnTool||suiteAway||owner.WindowState==FormWindowState.Minimized){keyGuide.Hide();return;}
    var desk=Screen.FromControl(owner).WorkingArea;
    var corner=workspace.PointToScreen(new Point(workspace.Width-24,workspace.Height-50));
    keyGuide.Location=new Point(Math.Max(desk.Left,Math.Min(corner.X-keyGuide.Width,desk.Right-keyGuide.Width)),Math.Max(desk.Top,Math.Min(corner.Y-keyGuide.Height,desk.Bottom-keyGuide.Height)));
    if(!keyGuide.Visible)keyGuide.Show(owner);return;
  }
#endif
  if(h==Handle&&showOnTool&&WindowState!=FormWindowState.Minimized){
   var pt=PointToScreen(new Point(compact?ClientSize.Width-keyGuide.Width-6:rail.Right+5,compact?rail.Bottom:Math.Min(Height-keyGuide.Height-55,rail.Top+80)));
   var work=Screen.FromHandle(Handle).WorkingArea;
   at=new Point(Math.Max(work.Left,Math.Min(pt.X,work.Right-keyGuide.Width)),Math.Max(work.Top,Math.Min(pt.Y,work.Bottom-keyGuide.Height)));
  }else if(h!=Handle){
   showOnTool=false;
  }
  if(!at.HasValue){if(keyGuide.Visible)keyGuide.Hide();return;}
  if(keyGuide.Location!=at.Value)keyGuide.Location=at.Value;
  if(!keyGuide.Visible)keyGuide.Show();
 }
}

