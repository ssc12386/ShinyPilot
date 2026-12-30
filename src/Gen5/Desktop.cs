using System.Diagnostics;
using System.IO.Compression;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Linq;
using System;
using System.IO;
using System.Threading;
using System.Runtime.InteropServices;
using System.Text;
partial class Pilot {
 [DllImport("user32.dll")] static extern IntPtr GetMenu(IntPtr h);
 [DllImport("user32.dll")] static extern IntPtr GetSubMenu(IntPtr m,int i);
 [DllImport("user32.dll")] static extern int GetMenuItemCount(IntPtr m);
 [DllImport("user32.dll")] static extern uint GetMenuItemID(IntPtr m,int i);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetMenuString(IntPtr m,uint i,StringBuilder s,int n,uint flags);
 delegate bool Handler(IntPtr win,IntPtr l);
 [DllImport("user32.dll")] static extern bool EnumThreadWindows(uint id,Handler cb,IntPtr l);
 [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h,int msg,IntPtr w,IntPtr l,uint flags,uint ms,out IntPtr result);
 // Only target the Pause command on the bundled DeSmuME 0.9.13 window.
 public volatile bool Held;
 internal IntPtr GameWindow(){
  Ds.Refresh();
  IntPtr window=IntPtr.Zero;
  foreach(System.Diagnostics.ProcessThread thread in Ds.Threads){
   EnumThreadWindows((uint)thread.Id,delegate(IntPtr hw,IntPtr unused){
    var menu=GetMenu(hw);
    for(int i=0;i<GetMenuItemCount(menu);i++){
     var sub=GetSubMenu(menu,i);
     for(int j=0;j<GetMenuItemCount(sub);j++){
      if(GetMenuItemID(sub,j)!=113)continue;
      var label=new StringBuilder(128);
      GetMenuString(sub,(uint)j,label,128,1024);
      if(label.ToString().Replace("&","").Split('\t')[0]=="Pause"){window=hw;return false;}
     }
    }
    return true;
   },IntPtr.Zero);
   if(window!=IntPtr.Zero)break;
  }
  return window;
 }
 [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern IntPtr OpenDesktop(string name,uint flags,bool inherit,uint access);
 [DllImport("user32.dll",SetLastError=true)]static extern bool SetThreadDesktop(IntPtr desktop);
 // DeSmuME's Pause menu and WM_CLOSE must be addressed on the desktop
 // that owns the windows. Never move an application or thread-pool thread.
 bool WithGameWindow(Func<IntPtr,bool> action){
  string name=emulatorDesktop;
  if(name==null)return action(GameWindow());
  IntPtr handle=IntPtr.Zero;
  bool sent=false;
  Exception error=null;
  var worker=new Thread(()=>{
   try{
    handle=OpenDesktop(name,0,false,desktopUse);
    if(handle==IntPtr.Zero)throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
    if(!SetThreadDesktop(handle))throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
    sent=action(GameWindow());
   }catch(Exception ex){error=ex;}
  }){IsBackground=true,Name="Shiny Pilot emulator controls"};
  worker.Start();worker.Join();
  if(handle!=IntPtr.Zero)CloseDesktop(handle);
  if(error!=null)throw new IOException("无法操作内嵌游戏窗口。",error);
  return sent;
 }
 void TogglePause(){
  Require(WithGameWindow(window=>{
   IntPtr result;
   return window!=IntPtr.Zero&&SendMessageTimeout(window,273,(IntPtr)113,IntPtr.Zero,2,1500,out result)!=IntPtr.Zero;
  }),"无法切换游戏暂停状态，请重试。");
 }
 // A paused Lua bridge cannot acknowledge PING. Check before toggling to avoid
 // pausing again after the player already resumed with a keyboard shortcut.
 bool Running(){
  string id=Guid.NewGuid().ToString("N");
  string tmp=PathIn(id+".new"),cmd=PathIn("cmd"),reply=PathIn(id+".reply");
  File.WriteAllText(tmp,id+"\nPING\n",A);File.Move(tmp,cmd);
  for(int i=0;i<30&&!File.Exists(reply);i++)Thread.Sleep(10);
  if(File.Exists(reply)){RetireReply(reply);return true;}
  if(File.Exists(cmd)&&File.ReadAllText(cmd).StartsWith(id)){File.Delete(cmd);return false;}
  return true;
 }
 public void Hold(){
  if(Held)return;
  if(Fast){
   File.WriteAllText(PathIn("host.pause"),"1");
   for(int i=0;i<300&&Live;i++){
    if(File.Exists(PathIn("host.paused"))){Held=true;return;}
    Thread.Sleep(10);
   }
   File.Delete(PathIn("host.pause"));
   throw new IOException("未能暂停游戏，请重新读取。");
  }
  Call("PING");TogglePause();Held=true;
  if(Running()){Held=false;throw new IOException("未能暂停游戏，请重新读取。");}
 }
 public void ResumeGame(){
  if(!Held)return;
  if(!Live){Held=false;return;}
  if(Fast)File.Delete(PathIn("host.pause"));
  else if(!Running())TogglePause();
  Held=false;
  Require(Call("PING")=="DS5","未确认游戏恢复。");
 }
}

partial class Pilot {
[StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 struct StartupInfo {
  public int size;
  public string reserved,desktop,title;
  public int x,y,width,height,columns,rows,fill,flags;
  public short show,reservedLength;
  public IntPtr data,input,output,error;
 }
 [StructLayout(LayoutKind.Sequential)]
 struct ProcessInfo {public IntPtr process,thread;public int pid,tid;}
 [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern IntPtr CreateDesktop(string name,IntPtr device,IntPtr mode,uint flags,uint access,IntPtr security);
 [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr desktop);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern bool CreateProcess(string path,StringBuilder args,IntPtr processAttrs,IntPtr threadAttrs,
   bool inherit,uint flags,IntPtr env,string cwd,ref StartupInfo startup,out ProcessInfo child);
 [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
 string emulatorDesktop;
 const uint desktopUse=0x0001|0x0002|0x0004|0x0040|0x0080;
 Process StartEmbedded(string file,out IntPtr desktop){
  string name=emulatorDesktop="ShinyPilot_"+Guid.NewGuid().ToString("N");
  desktop=CreateDesktop(name,IntPtr.Zero,IntPtr.Zero,0,desktopUse,IntPtr.Zero);
  if(desktop==IntPtr.Zero)throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
  var info=new StartupInfo{size=Marshal.SizeOf(typeof(StartupInfo)),desktop=name,flags=1,show=0};
  var args=new StringBuilder("\""+file+"\" "+GameArgs());
  ProcessInfo child;
  const uint noConsole=0x08000000;
  if(!CreateProcess(file,args,IntPtr.Zero,IntPtr.Zero,false,noConsole,IntPtr.Zero,Dir,ref info,out child))
   throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
  try{
   var process=Process.GetProcessById(child.pid);
   // Keep a process handle even if startup fails immediately.
   var handle=process.Handle;
   return process;
  }finally{CloseHandle(child.thread);CloseHandle(child.process);}
 }
 static byte[] SnapshotCartridge(string path,Guid? id){
  var info=new FileInfo(path);
  Require(info.Exists&&info.Length>=40&&info.Length<=33554432,"即时存档不存在或过大。");
  byte[] src=File.ReadAllBytes(path);
  int size=BitConverter.ToInt32(src,24),packed=BitConverter.ToInt32(src,28);
  Require(A.GetString(src,0,14)=="DeSmuME SState"&&BitConverter.ToInt32(src,16)==12&&BitConverter.ToInt32(src,20)==91300&&
    size>2*N&&size<=33554432&&packed==src.Length-32&&src[32]==0x78,"即时存档格式或版本不符。");
  byte[] body=new byte[size];
  using(var data=new MemoryStream(src,34,packed-6,false))
  using(var stream=new DeflateStream(data,CompressionMode.Decompress)){
   for(int read=0;read<size;){
    int n=stream.Read(body,read,size-read);Require(n>0,"即时存档数据不完整。");read+=n;
   }
   Require(stream.ReadByte()==-1,"即时存档长度不符。");
  }
  uint a=1,b=0;
  for(int i=0;i<size;){
   int end=Math.Min(size,i+5552);
   while(i<end){a+=body[i++];b+=a;}
   a%=65521;b%=65521;
  }
  int last=src.Length-4;
  Require((b<<16|a)==((uint)src[last]<<24|(uint)src[last+1]<<16|(uint)src[last+2]<<8|src[last+3]),"即时存档校验失败。");
  int cart=-1;bool matched=false;
  for(int i=0;i+8<=body.Length;){
   int tag=BitConverter.ToInt32(body,i),length=BitConverter.ToInt32(body,i+4);i+=8;
   if(tag==-1)break;
   Require(length>=0&&length<=size-i,"即时存档区块异常。");
   if(tag==61){
    Require(cart<0&&length>=32+N&&BitConverter.ToInt32(body,i)==8&&BitConverter.ToInt32(body,i+4)==5&&
      BitConverter.ToInt32(body,i+28)==N,"快照内没有完整的 512 KB 电池存档。");
    cart=i+32;
   }
   if(tag==101&&id.HasValue){
    string header=A.GetString(body,i,Math.Min(length,448));
    matched=header.StartsWith("MOVIversion 2",StringComparison.Ordinal)&&
      header.IndexOf("\nguid "+id.Value.ToString("D")+"\n",StringComparison.OrdinalIgnoreCase)>=0;
   }
   i+=length;
  }
  Require(cart>=0&&(!id.HasValue||matched),"存档快照不属于当前会话。已保留工作副本。");
  var raw=new byte[N];Buffer.BlockCopy(body,cart,raw,0,N);return raw;
 }
}
