using System;
using System.IO;
using System.Collections.Generic;
using System.Text;
using System.Security.Cryptography;

// Remember a game file independently of the per-save emulator sessions.
static class LocalGame {
#if SHARED_GAMES
 public static bool Contains(Game4 game){return SharedGames.Games.ContainsKey(game.Code);}
 public static readonly bool Packaged=true;
#else
 static readonly HashSet<string> Resources=new HashSet<string>(typeof(LocalGame).Assembly.GetManifestResourceNames());
 public static bool Contains(Game4 game){return Resources.Contains(game.Code+".nds");}
 public static readonly bool Packaged=Array.Exists(Game4.ForRegion(true),Contains)||Array.Exists(Game4.ForRegion(false),Contains);
#endif
 static string Setting(Game4 game){return Path.Combine(Pilot.Root,game.Code=="CPUJ"?"platinum-jp.path":game.Code+".path");}

 static bool Usable(string file,Game4 wanted){
  if(string.IsNullOrEmpty(file))return false;
  // A confirmed local game may have a nonstandard extension. Do not
  // widen sibling discovery. The cartridge reader still checks its header.
  if(!file.EndsWith(".nds",StringComparison.OrdinalIgnoreCase)&&
     !string.Equals(file,AppDomain.CurrentDomain.GetData("ShinyPilot.Local."+wanted.Code) as string,StringComparison.OrdinalIgnoreCase))return false;
  try{
   if(!File.Exists(file))return false;
   int rev;return Game4.Read(file,out rev)==wanted;
  }catch(IOException){return false;}
   catch(InvalidDataException){return false;}
   catch(UnauthorizedAccessException){return false;}
   catch(ArgumentException){return false;}
 }
 static string LastGame(Game4 game){
  var setting=Setting(game);
  try{
   if(!File.Exists(setting)||new FileInfo(setting).Length>8192)return null;
   string path=File.ReadAllText(setting,Encoding.UTF8).Trim();
   if(path.Length<4||path[1]!=':'||path[2]!='\\')return null;
   return path;
  }catch(IOException){return null;}
   catch(UnauthorizedAccessException){return null;}
 }
 public static bool Remember(string path,Game4 game){
  try{
   if(string.Equals(path,LastGame(game),StringComparison.OrdinalIgnoreCase))return true;
   Directory.CreateDirectory(Pilot.Root);
   File.WriteAllText(Setting(game),path,Encoding.UTF8);
   return true;
  }catch(IOException){return false;}
   catch(UnauthorizedAccessException){return false;}
 }
 static string InFolder(string folder,Game4 game){
  if(string.IsNullOrEmpty(folder)||!Directory.Exists(folder))return null;
  try{
   var standard=Path.Combine(folder,game.Title+".nds");
   if(Usable(standard,game))return standard;
   foreach(var file in Directory.EnumerateFiles(folder,"*.nds",SearchOption.TopDirectoryOnly))
    if(Usable(file,game))return file;
  }catch(IOException){}
   catch(UnauthorizedAccessException){}
  return null;
 }
 static string Cache(Game4 game){return Path.Combine(Pilot.Root,"游戏",game.Code+".nds");}
 static bool IsCache(string file,Game4 game){
  return string.Equals(file,Cache(game),StringComparison.OrdinalIgnoreCase);
 }
 // Header validation alone misses damage in the body of the extracted ROM.
 // Validate only our private cache against the embedded bytes, never a user's ROM.
 static bool Intact(string file,long size,string expected){
  return File.Exists(file)&&new FileInfo(file).Length==size&&Pilot.Hash(file)==expected;
 }
 static string Bundled(Game4 game){
#if SHARED_GAMES
  SharedGames.Info info;
  if(!SharedGames.Games.TryGetValue(game.Code,out info))return null;
  long size=info.Size;
  string expected=info.Hash;
  using(var stream=SharedGames.Open(game.Code)){
#else
  using(var stream=typeof(LocalGame).Assembly.GetManifestResourceStream(game.Code+".nds")){
   if(stream==null)return null;
   long size=stream.Length;
   string expected;
   using(var sha=new SHA256Cng())expected=BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");
   stream.Position=0;
#endif
   string path=Cache(game);
   Directory.CreateDirectory(Path.GetDirectoryName(path));
   if(Intact(path,size,expected))return path;
   string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
   try{
    using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,1048576)){
#if SHARED_GAMES
     using(var expanded=new System.IO.Compression.DeflateStream(stream,System.IO.Compression.CompressionMode.Decompress)){
      byte[] buffer=new byte[1048576];int n;
      while((n=expanded.Read(buffer,0,buffer.Length))>0){
       Pilot.Require(f.Position+n<=size,"内置游戏长度异常。");f.Write(buffer,0,n);
      }
     }
#else
     stream.CopyTo(f,1048576);
#endif
    }
    int rev;
    Pilot.Require(Intact(temp,size,expected)&&Game4.Read(temp,out rev)==game,"内置游戏校验未通过，原缓存已保留。");
    try{
     if(File.Exists(path))File.Replace(temp,path,temp+".bak");
     else File.Move(temp,path);
    }catch(IOException){
     // Another process may have just finished installing the same game.
     if(!Intact(path,size,expected))throw;
    }
    return path;
   }finally{if(File.Exists(temp))File.Delete(temp);}
  }
 }
 public static string Find(string current,string save,string app,string desktop,Game4 game){
  // The bundled edition must never silently fall back to a nearby game,
  // an old path or a different region when a cartridge is absent.
  if(Packaged){
   string added=AppDomain.CurrentDomain.GetData("ShinyPilot.Local."+game.Code) as string;
   if(Usable(added,game))return added;
   return Bundled(game);
  }
  if(!IsCache(current,game)&&Usable(current,game))return current;
  var last=LastGame(game);
  if(!IsCache(last,game)&&Usable(last,game))return last;
  Exception cacheError=null;
  try{
   var bundled=Bundled(game);if(bundled!=null)return bundled;
   // A build without embedded games may still have a manually chosen ROM.
   if(IsCache(current,game)&&Usable(current,game))return current;
   if(IsCache(last,game)&&Usable(last,game))return last;
  }catch(IOException e){cacheError=e;}
   catch(UnauthorizedAccessException e){cacheError=e;}
  if(save!=null){
   var sibling=Path.ChangeExtension(save,".nds");
   if(Usable(sibling,game))return sibling;
  }
  var folders=new List<string>{app,Path.Combine(app,"roms"),Path.Combine(app,"rom"),Path.Combine(app,"游戏")};
  if(save!=null)folders.Add(Path.GetDirectoryName(save));
  // Support both the original desktop export and moving the complete toolkit.
  for(var dir=new DirectoryInfo(app);dir!=null;dir=dir.Parent){
   if(dir.Name=="ShinyPilot-Gen4-Project"||File.Exists(Path.Combine(dir.FullName,"ShinyPilot-Gen4.code-workspace"))){
    folders.Add(Path.Combine(dir.FullName,"ShinyPilot Gen4","AYN Thor 导出","游戏"));break;
   }
   if(!dir.Name.Equals("ShinyPilot Gen4",StringComparison.OrdinalIgnoreCase))continue;
   folders.Add(Path.Combine(dir.FullName,"AYN Thor 导出","游戏"));break;
  }
  if(!string.IsNullOrEmpty(desktop))folders.Add(Path.Combine(desktop,"ShinyPilot Gen4","AYN Thor 导出","游戏"));
  var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(string folder in folders){
   if(!seen.Add(folder))continue;
   var found=InFolder(folder,game);
   if(found!=null)return found;
  }
  if(cacheError!=null)throw new IOException("无法修复内置游戏缓存，请检查磁盘空间和文件权限，或在版本菜单选择自己的 .nds。",cacheError);
  return null;
 }
}
