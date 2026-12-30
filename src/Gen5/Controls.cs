using System;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Linq;
using System.IO;
partial class Window {
 readonly Keys[] defaults=(Keys[])GameKeys.Keyboard.Clone();
 internal static Rectangle FitWindow(Rectangle saved,Rectangle work,Size minimum){
  int width=Math.Min(work.Width,Math.Max(minimum.Width,saved.Width));
  int height=Math.Min(work.Height,Math.Max(minimum.Height,saved.Height));
  int x=Math.Max(work.Left,Math.Min(saved.Left,work.Right-width));
  int y=Math.Max(work.Top,Math.Min(saved.Top,work.Bottom-height));
  return new Rectangle(x,y,width,height);
 }
 void KeySettings(){
  using(var d=Popup("键盘映射",428,414)){
   var local=(Keys[])GameKeys.Keyboard.Clone();
   var fields=new TextBox[12];
   Caption(d,"点选按键后按新键。空格用于加速，手柄支持 XInput。",18,10,402,36);
   for(int i=0;i<12;i++){
    int j=i,x=15+(i/6)*205,y=54+(i%6)*43;
    Caption(d,GameKeys.Buttons[i],x,y,65,30,true);
    var b=fields[i]=Entry(d,GameKeys.Caption(local[i]));b.ReadOnly=true;b.SetBounds(x+65,y,118,29);
    b.PreviewKeyDown+=(s,e)=>{if(e.KeyCode!=Keys.Tab)e.IsInputKey=true;};
    b.KeyDown+=(s,e)=>{
     e.SuppressKeyPress=true;
     if(e.KeyCode==Keys.Space||e.KeyCode==Keys.Tab||e.KeyCode==Keys.Escape||e.Alt||e.Control)return;
     local[j]=e.KeyCode;b.Text=GameKeys.Caption(local[j]);
    };
   }
   var info=Caption(d,"手柄肩键对应 L / R。Back 对应 Select。",17,311,393,34);
   var reset=Btn(d,"",()=>{for(int i=0;i<12;i++)fields[i].Text=GameKeys.Caption(local[i]=defaults[i]);});
   reset.Text="恢复默认";reset.SetBounds(16,358,120,38);
   var ok=Btn(d,"",()=>{
    if(local.Distinct().Count()!=12){info.Text="存在重复键位，请修改。";info.ForeColor=Skin.Error;return;}
    Array.Copy(local,GameKeys.Keyboard,12);SaveSettings();keyGuide.Invalidate();d.Close();
   },true);
   ok.Text="保存键位";ok.SetBounds(285,358,125,38);d.ShowDialog(this);
  }
 }
 [StructLayout(LayoutKind.Sequential)] struct XState{public uint Packet;public ushort Keys;public byte LT,RT;public short X,Y,RX,RY;}
 [DllImport("xinput1_4.dll")] static extern int XInputGetState(int user,out XState st);
 bool hasPad=true;
 static readonly int[] joyButtons={1,2,4,8,4096,8192,16384,32768,256,512,16,32};
 internal static int PadInput(ushort keys,short x,short y){
  int bits=0;
  for(int k=0;k<joyButtons.Length;k++)if((joyButtons[k]&keys)!=0)bits|=1<<k;
  if(x>18000)bits|=8;if(x< -18000)bits|=4;
  if(y>18000)bits|=1;if(y< -18000)bits|=2;
  return bits;
 }
 int padSlot=-1;
 DateTime probePadAfter;
 int ReadPad(){
  if(!hasPad)return 0;
  try{
   XState st;
   if(padSlot>=0){
    if(XInputGetState(padSlot,out st)==0)return PadInput(st.Keys,st.X,st.Y);
    padSlot=-1;
   }
   if(DateTime.UtcNow<probePadAfter)return 0;
   probePadAfter=DateTime.UtcNow.AddMilliseconds(750);
   for(int slot=0;slot<4;slot++)if(XInputGetState(slot,out st)==0){
    padSlot=slot;
    return PadInput(st.Keys,st.X,st.Y);
   }
   return 0;
  }catch(DllNotFoundException){hasPad=false;return 0;}catch(EntryPointNotFoundException){hasPad=false;return 0;}
 }
 Form Popup(string caption,int w,int h){
  var dialog=new Form{Text=caption,ClientSize=new Size(w,h),StartPosition=FormStartPosition.CenterParent,
   AutoScaleMode=AutoScaleMode.None,BackColor=Skin.Page,ForeColor=Skin.Ink,Font=Font,ShowInTaskbar=false,
   FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false};
  dialog.Load+=(s,e)=>{if(hiddenEmulator&&Left< -2000)dialog.Location=new Point(-6000,-3000);else FitPopup(dialog,Screen.FromControl(this).WorkingArea);};
  return dialog;
 }
 internal static void FitPopup(Form d,Rectangle area){
  // Use the requested size for layout first, then clamp the containing window.
  if(d.Width<=area.Width&&d.Height<=area.Height){
   d.Bounds=FitWindow(d.Bounds,area,Size.Empty);return;
  }
  var content=d.ClientSize;
  d.AutoScroll=true;d.AutoScrollMinSize=content;
  d.Size=new Size(Math.Min(area.Width,d.Width+SystemInformation.VerticalScrollBarWidth),
                  Math.Min(area.Height,d.Height+SystemInformation.HorizontalScrollBarHeight));
  d.Location=new Point(area.Left+(area.Width-d.Width)/2,area.Top+(area.Height-d.Height)/2);
 }
 Label Caption(Control c,string value,int x,int y,int w,int h,bool bold=false){
  var b=LabelOn(c,10,bold);b.Text=value;b.SetBounds(x,y,w,h);return b;
 }
}

