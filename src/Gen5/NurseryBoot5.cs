using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

// A normal TIME5 uses the frame-zero snapshot taken at import. That also
// contains the old battery. For a new pending egg, boot the exact verified
// working cartridge once, without running a frame or changing the source.
partial class Pilot {
 [DllImport("kernel32.dll",EntryPoint="CreateHardLinkW",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern bool NurseryLink(string link,string target,IntPtr reserved);
 internal string WithNurseryBoot(byte[] cart,Func<string> operation,Action check){
  Require(Live&&Fast&&!NewGame&&cart!=null&&cart.Length==N&&Identify(cart)==Code,"无法核对工作副本，已保留当前进度。");
  var child=Path.Combine(Dir,"egg-"+Guid.NewGuid().ToString("N"));
  string slot=PathIn(@"StateSlots\game.ds1");
  Require(!File.Exists(slot),"临时启动槽正在使用，已保留当前进度。");
  var dirs=new[]{"Battery","Lua","StateSlots"};
  bool moved=false;
  try{
   foreach(string d in dirs)Directory.CreateDirectory(Path.Combine(child,d));
   string rom=Path.Combine(child,"game.nds");
   if(!NurseryLink(rom,PathIn("game.nds"),IntPtr.Zero))File.Copy(PathIn("game.nds"),rom);
   var dsv=File.ReadAllBytes(PathIn(@"Battery\game.dsv"));
   Require(dsv.Length==N+122,"工作副本文件不完整，请重新读取。");
   using(var dst=new FileStream(Path.Combine(child,@"Battery\game.dsv"),FileMode.CreateNew,FileAccess.Write)){
    dst.Write(cart,0,N);dst.Write(dsv,N,122);
   }
   // host.quit is observed by the very first frameadvance, after the
   // unmodified frame zero was saved. The host exits before emulation.
   File.WriteAllText(Path.Combine(child,"host.quit"),"1",Encoding.ASCII);
   File.WriteAllText(Path.Combine(child,@"Lua\game.lua"),
    "assert(emu.stableBoot and emu.framecount()==0)\nsavestate.save(1)\nemu.frameadvance()\n",Encoding.ASCII);
   check();
   var info=new ProcessStartInfo(PathIn("FastDS.exe"),GameArgs()){WorkingDirectory=child,UseShellExecute=false,
     CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden};
   using(var proc=Process.Start(info)){
    var timer=Stopwatch.StartNew();
    try{
     while(!proc.WaitForExit(75)){
      check();
      if(timer.ElapsedMilliseconds>25000)throw new IOException("启动工作副本超时，已保留当前进度。");
     }
     Require(proc.ExitCode==0,"未能准备最新工作副本，已保留当前进度。");
    }finally{
     // Only this disposable, no-frame child can be terminated here.
     if(!proc.HasExited){try{proc.Kill();proc.WaitForExit(3000);}catch{}}
    }
   }
   check();
   string raw=Path.Combine(child,@"StateSlots\game.ds1");
   using(var fs=File.OpenRead(raw))
   using(var reader=new BinaryReader(fs)){
    Require(fs.Length>524288&&fs.Length<64*1024*1024&&
     Encoding.ASCII.GetString(reader.ReadBytes(12))=="SP5M0001"+Code&&reader.ReadUInt32()==0,
     "工作副本与当前版本不一致，已取消本次调时。");
   }
   File.Move(raw,slot);moved=true;
   return operation();
  }finally{
   if(moved)try{File.Delete(slot);}catch(IOException){}catch(UnauthorizedAccessException){}
   // Only files constructed in the new private directory. No recursive cleanup.
   foreach(string file in new[]{"game.nds",@"Battery\game.dsv",@"Lua\game.lua",@"StateSlots\game.ds1","host.quit","fast.log"}){
    try{File.Delete(Path.Combine(child,file));}catch(IOException){}catch(UnauthorizedAccessException){}
   }
   foreach(string dirName in dirs.Concat(new[]{""})){
    try{Directory.Delete(Path.Combine(child,dirName));}catch(IOException){}catch(UnauthorizedAccessException){}
   }
  }
 }
}
