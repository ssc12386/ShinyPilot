using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

// The UI and the generated DeSmuME settings share one mapping.
static class GameKeys {
 internal static readonly string[] Buttons={"Up","Down","Left","Right","A","B","X","Y","L","R","Start","Select"};
 internal static readonly Keys[] Keyboard={Keys.Up,Keys.Down,Keys.Left,Keys.Right,Keys.X,Keys.Z,Keys.S,Keys.A,Keys.Q,Keys.W,Keys.Enter,Keys.RShiftKey};
 internal const Keys Boost=Keys.Space;
 internal static void SyncFromUnified(){
  var map=UnifiedSettings.Current.GameKeys;
  for(int i=0;i<Buttons.Length;i++){
   string val;
   if(!map.TryGetValue(Buttons[i],out val)||string.IsNullOrWhiteSpace(val))continue;
   string norm=val.Trim();
   if(norm.Equals("RShift",StringComparison.OrdinalIgnoreCase))Keyboard[i]=Keys.RShiftKey;
   else if(norm.Equals("LShift",StringComparison.OrdinalIgnoreCase))Keyboard[i]=Keys.LShiftKey;
   else if(norm.Equals("Enter",StringComparison.OrdinalIgnoreCase)||norm.Equals("Return",StringComparison.OrdinalIgnoreCase))Keyboard[i]=Keys.Enter;
   else{
    Keys k=UnifiedSettings.ParseHotkey(norm,Keyboard[i]);
    if(k!=Keys.None)Keyboard[i]=k;
   }
  }
 }
 internal static string Caption(Keys key){
  switch(key){
   case Keys.Up:return "↑";
   case Keys.Down:return "↓";
   case Keys.Left:return "←";
   case Keys.Right:return "→";
   case Keys.RShiftKey:return "右 Shift";
   case Keys.Enter:return "Enter";
   case Keys.Space:return "空格";
   default:return key.ToString();
  }
 }
 internal static string Ini(){
  SyncFromUnified();
  var s=new StringBuilder("[Controls]\r\nAllowBackgroundInput=0\r\n");
  for(int i=0;i<Buttons.Length;i++)s.AppendLine(Buttons[i]+"="+(int)Keyboard[i]);
  // The Lua bridge handles Space. Do not combine native frame skipping with JIT.
  s.AppendLine("[Hotkeys]").AppendLine("FastForward=0");
  return s.ToString();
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
  ClientSize=new Size(236,386);Text="模拟器键位对照";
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
 // An independent, expiring request cannot block hunt commands or keep the game
 // accelerated after the UI is closed or loses focus.
 internal void ManualSpeed(bool held){
  try{System.IO.File.WriteAllText(PathIn("manual-speed"),held?"1":"0");}
  catch(System.IO.IOException){} // Retried on the next pulse. Missing pulses expire.
  catch(UnauthorizedAccessException){}
 }
 internal void SyncSpeedSettings(){
  try{
   var cfg=UnifiedSettings.Current;
   System.IO.File.WriteAllText(PathIn("manual-speed-mult"),cfg.ManualSpeed.ToString());
   System.IO.File.WriteAllText(PathIn("auto-speed-mult"),cfg.AutoSpeed.ToString());
  }catch(System.IO.IOException){}catch(UnauthorizedAccessException){}
 }
}
partial class Window {
 [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
 bool requestingSpeed;
 void UpdateManualSpeed(){
  bool down=false;
  if(!busy&&!p.Held&&!hiddenEmulator&&p.Live){
   if(ds!=null&&Enabled&&ds.Focused&&GetForegroundWindow()==Handle)
    down=(GetAsyncKeyState((int)GameKeys.Boost)&0x8000)!=0;
  }
  if(down||requestingSpeed)p.ManualSpeed(down);
  requestingSpeed=down;
 }

 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr w,out uint pid);
 [DllImport("user32.dll")] static extern IntPtr GetMenu(IntPtr w);
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr w,out NativeRect rect);
 [StructLayout(LayoutKind.Sequential)] struct NativeRect{public int Left,Top,Right,Bottom;}
 Label boostHint;
 ActionButton keyButton;
 KeyGuide keyGuide;
 bool showOnTool,hideAtGame;
 void BuildKeyGuide(){
  keyGuide=new KeyGuide(()=>{hideAtGame=true;showOnTool=false;keyGuide.Hide();});
  keyButton=Btn(this,"",()=>{
   showOnTool=!showOnTool;hideAtGame=false;PlaceKeyGuide();
  });
  keyButton.Text="键位对照";keyButton.ForeColor=Skin.Blue;
  boostHint=LabelOn(this,10,true);
  boostHint.Text="按住"+GameKeys.Caption(GameKeys.Boost)+"加速，松开恢复";
  boostHint.ForeColor=Skin.Muted;
  tips.SetToolTip(keyButton,"查看或收起键位表。点击游戏画面后可用键盘操作。");
  tips.SetToolTip(boostHint,"点击内嵌游戏画面后按住空格，实际速度取决于电脑性能。");
  var follow=new Timer{Interval=150};
  follow.Tick+=(s,e)=>PlaceKeyGuide();follow.Start();
  var speedTimer=new Timer{Interval=50};
  speedTimer.Tick+=(s,e)=>UpdateManualSpeed();speedTimer.Start();
  FormClosed+=(s,e)=>{speedTimer.Dispose();follow.Dispose();keyGuide.Dispose();};
 }
 void PlaceKeyGuide(){
  if(IsDisposed||Disposing||!layoutReady||keyGuide.IsDisposed)return;
  var h=GetForegroundWindow();
  Point? at=null;
  if(h==Handle&&showOnTool&&WindowState!=FormWindowState.Minimized){
   var pt=PointToScreen(new Point(compact?ClientSize.Width-keyGuide.Width-6:rail.Right+5,compact?rail.Bottom:Math.Min(Height-keyGuide.Height-55,rail.Top+80)));
   var work=Screen.FromHandle(Handle).WorkingArea;
   at=new Point(Math.Max(work.Left,Math.Min(pt.X,work.Right-keyGuide.Width)),Math.Max(work.Top,Math.Min(pt.Y,work.Bottom-keyGuide.Height)));
  }else if(h!=Handle){
   showOnTool=false;
   uint pid;NativeRect r;
   if(!hiddenEmulator&&!hideAtGame&&h!=IntPtr.Zero&&p.Live&&GetWindowThreadProcessId(h,out pid)!=0&&pid==p.Ds.Id&&GetMenu(h)!=IntPtr.Zero&&GetWindowRect(h,out r)){
    var gameRect=Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom);
    at=KeyGuide.Beside(gameRect,Screen.FromHandle(h).WorkingArea,keyGuide.Size);
   }
  }
  if(!at.HasValue){if(keyGuide.Visible)keyGuide.Hide();return;}
  if(keyGuide.Location!=at.Value)keyGuide.Location=at.Value;
  if(!keyGuide.Visible)keyGuide.Show();
 }
}
