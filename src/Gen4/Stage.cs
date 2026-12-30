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
  if(FastCore){
   var pause=PathIn("host.pause");
   File.WriteAllText(pause,"");
   for(int i=0;i<500;i++){
    if(File.Exists(PathIn("host.paused")))return;
    Thread.Sleep(4);
   }
   File.Delete(pause);throw new IOException("未能暂停游戏，请重新读取。");
  }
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
  if(File.Exists(reply)){File.Delete(reply);return true;}
  if(File.Exists(cmd)&&File.ReadAllText(cmd).StartsWith(id)){File.Delete(cmd);return false;}
  return true;
 }
 public void Hold(){
  if(Held)return;
  Call("PING");TogglePause();Held=true;
  if(!FastCore&&Running()){Held=false;throw new IOException("未能暂停游戏，请重新读取。");}
 }
 public void ResumeGame(){
  if(!Held)return;
  if(!Live){Held=false;return;}
  if(FastCore)File.Delete(PathIn("host.pause"));else if(!Running())TogglePause();
  Held=false;
  Require(Call("PING")=="DS4","未确认游戏恢复。");
 }
}

partial class Window {
 List<StarterTarget> matches=new List<StarterTarget>();
 int sortedBy=-1;
 bool descending;
 void StopTask(){
  if(cancel!=null){cancel.Cancel();stop.Enabled=false;return;}
  if(!busy&&p.Held)Run("正在恢复手动操作",()=>{p.ResumeGame();return p.Call("STOP");},s=>{ResetValues();Note("已停止，保留当前游戏位置。");});
 }
 void SetResults(List<StarterTarget> values){
  bookedEggs=null;eggSelection=new int[0];
  table.SelectedIndices.Clear();
  table.VirtualListSize=0;
  matches=values??new List<StarterTarget>();
  sortedBy=-1;descending=false;
  table.VirtualListSize=matches.Count;
  table.Invalidate();heading.Invalidate();
 }
 IComparable SortKey(StarterTarget t,int col){
#if GEN345
  return ColumnKey(t,col);
#else
  if(col==0)return t.Advance;
  if(t.IsId){
   if(col==1)return t.Tid;
   if(col==2)return t.Sid;
   if(col==3)return t.Pid;
   if(col==5)return t.Advance;
   return t.At;
  }
  switch(col){
   case 6:if(t.Scheduled)return t.At;return t.Advance;
   case 1:return DisplayDex.Name(t.Species,en);
   case 2:return t.Gender;
   case 3:return DisplayDex.Nature((int)(t.Pid%25),en);
   case 4:return DisplayDex.AbilityName(DisplayDex.Ability(t),en);
   default:
    uint key=0;
    foreach(int i in new[]{0,1,2,4,5,3})key=(key<<5)|((t.Ivs>>(5*i))&31);
    return key;
  }
#endif
 }
 void SortResults(int col){
  if(matches.Count<2)return;
  var prior=table.SelectedIndices.Cast<int>().Select(i=>matches[i]).ToArray();
  descending=sortedBy==col&&!descending;sortedBy=col;
  var ordered=descending?matches.OrderByDescending(x=>SortKey(x,col)):matches.OrderBy(x=>SortKey(x,col));
  var sorted=ordered.ThenBy(x=>x.Advance).ToList();
  table.SelectedIndices.Clear();matches=sorted;
  foreach(var target in prior){
   int i=matches.IndexOf(target);
   table.Items[i].Selected=true;table.Items[i].Focused=true;table.EnsureVisible(i);
  }
  table.Invalidate();heading.Invalidate();Sync();
 }
}
