using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.IO;
using System.IO.Pipes;
using System.Threading;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Linq;

// The emulator stays hidden. Its Lua script sends the two native screens
// to one local reader. Keep only the most recent frame, even when minimized.
sealed class ScreenFeed:IDisposable {
 readonly NamedPipeServerStream pipe;
 public readonly string Name="SP4_"+Guid.NewGuid().ToString("N");
 byte[] latest,spare;
 public volatile bool Closed;
 public int Frames;
 public ScreenFeed(){
  pipe=new NamedPipeServerStream(Name,PipeDirection.In,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous,1048576,0);
  new Thread(Read){IsBackground=true,Name="Gen4 DS display"}.Start();
 }
 void Read(){
  try{
   pipe.WaitForConnection();
   while(!Closed){
    var next=Interlocked.Exchange(ref spare,null)??new byte[11+256*384*4];
    int i=0;
    while(i<next.Length){int k=pipe.Read(next,i,next.Length-i);if(k<=0)return;i+=k;}
    if(next[0]!=255||next[1]!=254||next[2]!=1||next[3]!=0||next[4]!=1||next[5]!=128)return;
    var prior=Interlocked.Exchange(ref latest,next);
    if(prior!=null)Interlocked.Exchange(ref spare,prior);
    Interlocked.Increment(ref Frames);
   }
  }catch(IOException){}catch(ObjectDisposedException){}catch(InvalidOperationException){}
  finally{Closed=true;}
 }
 public bool CopyTo(Bitmap image){
  var frame=Interlocked.Exchange(ref latest,null);
  if(frame==null)return false;
  // GD is big-endian ARGB, DIB is little-endian BGRX.
  for(int i=11;i<frame.Length;i+=4){
   byte red=frame[i+1];frame[i]=frame[i+3];frame[i+1]=frame[i+2];frame[i+2]=red;
  }
  var data=image.LockBits(new Rectangle(0,0,256,384),ImageLockMode.WriteOnly,PixelFormat.Format32bppRgb);
  try{Marshal.Copy(frame,11,data.Scan0,256*384*4);}finally{image.UnlockBits(data);}
  Interlocked.Exchange(ref spare,frame);return true;
 }
 public void Dispose(){Closed=true;pipe.Dispose();}
}
sealed class DSView:Control {
 readonly Bitmap picture=new Bitmap(256,384,PixelFormat.Format32bppRgb);
 bool ready;
 public int TouchX=-1,TouchY=-1;
 public DSView(){
  DoubleBuffered=true;BackColor=Skin.C(0x121d30);TabStop=true;
  SetStyle(ControlStyles.Selectable|ControlStyles.ResizeRedraw,true);
  MouseDown+=(s,e)=>{Focus();Capture=true;Touch(e);};
  MouseMove+=(s,e)=>{if(Capture)Touch(e);};
  MouseUp+=(s,e)=>{Capture=false;ClearPen();};
  MouseCaptureChanged+=(s,e)=>ClearPen();
  LostFocus+=(s,e)=>{ClearPen();Invalidate();};GotFocus+=(s,e)=>Invalidate();
 }
 protected override bool IsInputKey(Keys k){return k!=Keys.Tab||base.IsInputKey(k);}
 void ClearPen(){TouchX=TouchY=-1;}
 void Touch(MouseEventArgs e){
  var pt=ScreenPoint(e.Location);
  if(e.Button!=MouseButtons.Left||pt.X<0){ClearPen();return;}
  TouchX=pt.X;TouchY=pt.Y;
 }
 protected override void OnResize(EventArgs e){ClearPen();base.OnResize(e);}
 // Use the same rectangles for painting and touch. The second screen
 // is always the touch screen, including in landscape mode.
 internal Rectangle ScreenRect(bool lower){
  int w=Math.Max(8,Width-6),h=Math.Max(8,Height-6);
  bool horizontal=w*3>h*4;
  int unit=Math.Max(1,horizontal?Math.Min((w-2)/8,h/3):Math.Min(w/4,(h-2)/6));
  int dx=horizontal?4*unit+2:0,dy=horizontal?0:3*unit+2;
  return new Rectangle((Width-dx-4*unit)/2+(lower?dx:0),
                       (Height-dy-3*unit)/2+(lower?dy:0),4*unit,3*unit);
 }
 internal Point ScreenPoint(Point at){
  var r=ScreenRect(true);
  return r.Contains(at)?new Point((at.X-r.X)*256/r.Width,(at.Y-r.Y)*192/r.Height):new Point(-1,-1);
 }
 public void UpdateFrame(ScreenFeed feed){
  if(feed==null){if(ready){ready=false;Invalidate();}return;}
  if(feed.CopyTo(picture)){ready=true;Invalidate();}
 }
 protected override void OnPaint(PaintEventArgs e){
  e.Graphics.InterpolationMode=InterpolationMode.NearestNeighbor;
  e.Graphics.PixelOffsetMode=PixelOffsetMode.Half;
  for(int i=0;i<2;i++){
   var rect=ScreenRect(i==1);
   if(ready)e.Graphics.DrawImage(picture,rect,0,i*192,256,192,GraphicsUnit.Pixel);
   else{
    using(var brush=new SolidBrush(Skin.C(0x1c2d46)))e.Graphics.FillRectangle(brush,rect);
    TextRenderer.DrawText(e.Graphics,i==0?"打开游戏后显示上屏":"下屏支持鼠标触控",Font,rect,Skin.C(0xb7c6da),Skin.Flags|TextFormatFlags.HorizontalCenter);
   }
  }
  if(ready&&Focused)Skin.EdgeBox(e.Graphics,Rectangle.Inflate(Rectangle.Union(ScreenRect(false),ScreenRect(true)),2,2),Skin.Blue);
 }
 protected override void Dispose(bool disposing){if(disposing)picture.Dispose();base.Dispose(disposing);}
}
partial class Pilot {
 internal ScreenFeed Feed;
 public void ConnectDisplay(){
  if(Feed!=null)Feed.Dispose();
  Feed=new ScreenFeed();
  try{Require(Call("VIEW "+Feed.Name)=="VIEW","无法连接双屏。");}
  catch{Feed.Dispose();Feed=null;throw;}
 }
 public bool Pad(int mask,int x,int y){
  try{
   string temp=PathIn("pad.next"),path=PathIn("pad.in");
   if(File.Exists(path))return false;
   File.WriteAllText(temp,mask+" "+x+" "+y,System.Text.Encoding.ASCII);
   File.Move(temp,path);return true;
  }catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
 }
 [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
 public void CloseGame(){
  ResumeGame();
  if(!FastCore&&RunningClock.HasValue){
   Require(Call("AUTO_SAVE")=="SAVED","请在自动任务结束后关闭游戏。");
   SyncClockBattery(PathIn(@"StateSlots\game.ds9"));
  }
  if(FastCore)File.WriteAllText(PathIn("host.quit"),"");
  else Require(WithGameWindow(hwnd=>hwnd!=IntPtr.Zero&&PostMessage(hwnd,16,IntPtr.Zero,IntPtr.Zero)),"未能正常关闭游戏，请重试。");
  Require(Ds.WaitForExit(8000),"游戏仍在运行，工作副本保留。");
  Detach();
 }
 public void ForceCloseGame(){
  var child=Ds;
  if(child==null||child.HasExited)return;
  // Only the emulator owned by this session. Keep its files for recovery
  // if the normal clock sync or window shutdown could not finish.
  Require(Dir!=null&&string.Equals(child.MainModule.FileName,EngineFile,StringComparison.OrdinalIgnoreCase),
    "无法核对当前模拟器的路径。");
  Temporary.Remove(Dir);
  try{child.Kill();}catch(InvalidOperationException){if(!child.HasExited)throw;}
  Require(child.WaitForExit(4000),"模拟器仍在退出，请稍后重试。");
  Held=false;Detach();
 }
 public void Detach(){if(Feed!=null){Feed.Dispose();Feed=null;}}
}
