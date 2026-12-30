using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Collections.Generic;
using System.Linq;

partial class Pilot {
 const string Prefix="内置 · ";
 static readonly Dictionary<string,string> localHashes=new Dictionary<string,string> {
  {"IRAJ","4C1532045E17A62B9BD36A2E99D51260145F7CF95B59774885131EB95DE52C14"},
  {"IRBJ","D5BAE786128A6915F125E76A8A4E80E90A0A365D2613F6C366CFBAB0DE4D9030"},
  {"IREJ","D7A1568368305C0606F77EF834B4E3B959B8D95F1735585AA94E2A025ABF7D98"},
  {"IRDJ","29292CC6A5B8F75C047F7365D496C02B79D58FFBE2509FB0DD438D84AC21D6ED"}
 };
#if !SHARED_GAMES
 static readonly string[] resources=Assembly.GetExecutingAssembly().GetManifestResourceNames();
#endif
 public static string Bundled(string code){
#if SHARED_GAMES
  return localHashes.ContainsKey(code)?Prefix+code:"";
#else
  return localHashes.ContainsKey(code)&&resources.Contains("local."+code)?Prefix+code:"";
#endif
 }
 public static bool Internal(string path){return path!=null&&path.StartsWith(Prefix,StringComparison.Ordinal);}
 public static bool Available(string path){return Internal(path)||File.Exists(path);}
 public static string Description(string code){
  return VersionName(code)+"  "+code+"  Rev "+("AB".Contains(code[2])?0:1);
 }
#if SHARED_GAMES && GEN345
 [System.Runtime.InteropServices.DllImport("kernel32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode,SetLastError=true)]
 static extern bool CreateHardLink(string newPath,string existingPath,IntPtr security);

 // Only verified, bundled cartridges are shared. The working battery, Lua
 // scripts, states and clocks always stay in the session's private directory.
 string CartridgeCache(){
   var qa=Environment.GetEnvironmentVariable("SHINYPILOT_QA_ROOT");
   var folder=Path.Combine(String.IsNullOrEmpty(qa)?Path.GetDirectoryName(Dir):qa,"Cartridges");
   return Path.Combine(folder,Code+"-"+RomHash.Substring(0,20)+".nds");
 }
 bool ReuseCartridge(string dest){
   string source=CartridgeCache();
   bool linked=false,valid=false;
   try{
      var item=new FileInfo(source);
      if(!item.Exists||item.Length<134217728||item.Length>536870912||
         (item.Attributes&FileAttributes.ReparsePoint)!=0)return false;
      if(!CreateHardLink(dest,source,IntPtr.Zero))return false;
      linked=true;
      string title;
      if(Header(dest,out title)!=Code||ReadGameHash(dest)!=RomHash)return false;
      Title=title;valid=true;return true;
   }catch(InvalidDataException){return false;}
   catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
   finally{if(linked&&!valid)File.Delete(dest);}
 }
 void KeepCartridge(string dest){
   try{
     var cached=CartridgeCache();
     var folder=Path.GetDirectoryName(cached);
     if(!File.Exists(cached)){
        Directory.CreateDirectory(folder);
        CreateHardLink(cached,dest,IntPtr.Zero);
     }
   }catch(IOException){}catch(UnauthorizedAccessException){}
 }
#endif
 internal volatile string Preparing="";
 internal Func<bool> CancelPreparation;
 void PreparingFile(string phase,long position,long length){
  if(CancelPreparation!=null&&CancelPreparation())throw new OperationCanceledException();
  Preparing=phase+" · "+(position>>20)+" / "+(length>>20)+" MB";
 }
 string ReadGameHash(string path,Stream copy=null){
  // Keep the source read-only. Report actual bytes even on slow or busy drives.
  using(var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,1048576,FileOptions.SequentialScan))
  using(var sha=new System.Security.Cryptography.SHA256CryptoServiceProvider()){
   byte[] block=new byte[1048576];int n;
   string phase=copy==null?"正在核对游戏文件":"正在准备游戏副本";
   PreparingFile(phase,0,input.Length);
   while((n=input.Read(block,0,block.Length))>0){
    if(copy!=null)copy.Write(block,0,n);
    sha.TransformBlock(block,0,n,null,0);
    PreparingFile(phase,input.Position,input.Length);
   }
   sha.TransformFinalBlock(new byte[0],0,0);
   return BitConverter.ToString(sha.Hash).Replace("-","");
  }
 }
 void CopyCartridge(string path){
  string dest=PathIn("game.nds");
  if(Internal(path)){
   RomHash=localHashes[Code];
   long expected=("AB".Contains(Code[2])?256L:512L)<<20;
   PreparingFile("正在准备游戏副本",0,expected);
#if SHARED_GAMES && GEN345
   if(ReuseCartridge(dest))return;
#endif
#if SHARED_GAMES
   using(var stream=SharedGames.Open(Code))
#else
   using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("local."+Code))
#endif
   using(var decoder=new DeflateStream(stream,CompressionMode.Decompress))
   using(var output=new FileStream(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None,1048576)){
    byte[] buffer=new byte[1048576];int n;
    while((n=decoder.Read(buffer,0,buffer.Length))>0){
     Require(output.Position+n<=536870912,"内置游戏长度异常。");output.Write(buffer,0,n);
     PreparingFile("正在准备游戏副本",output.Position,expected);
    }
   }
  }else{
   using(var output=new FileStream(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None,1048576))
    RomHash=ReadGameHash(path,output);
  }
  string description;
  Require(Header(dest,out description)==Code&&ReadGameHash(dest)==RomHash,"游戏工作副本校验失败。");
  Title=description;
#if SHARED_GAMES && GEN345
  if(Internal(path))KeepCartridge(dest);
#endif
 }
}
partial class Window {
 static string Collection(string code){
  var title=code=="IRBJ"?"01 宝可梦 黑（日版）.nds":code=="IRAJ"?"02 宝可梦 白（日版）.nds":
   code=="IREJ"?"03 宝可梦 黑2（日版·修订版1）.nds":code=="IRDJ"?"04 宝可梦 白2（日版·修订版1）.nds":
   code=="IRBO"?"01 宝可梦 黑（美版）.nds":code=="IRAO"?"02 宝可梦 白（美版）.nds":
   code=="IREO"?"03 宝可梦 黑2（美版）.nds":code=="IRDO"?"04 宝可梦 白2（美版）.nds":"";
  return title==""?"":Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
    "宝可梦游戏合集（第三至第五世代）","第五世代（NDS）",title);
 }
 string ResolveGame(){
  string added=AppDomain.CurrentDomain.GetData("ShinyPilot.Local."+Code) as string;
  if(!string.IsNullOrEmpty(added)&&File.Exists(added)){
   string title;
   Pilot.Require(Pilot.Header(added,out title)==Code,"所选游戏已变化，请重新添加对应版本。");
   return added;
  }
  string path;library.TryGetValue(Code,out path);
  string included=Pilot.Bundled(Code);
  if(included!=""&&(string.IsNullOrEmpty(path)||path==LocalBlack2||path==LocalGame||path==Collection(Code)))return included;
  return path??"";
 }
}
