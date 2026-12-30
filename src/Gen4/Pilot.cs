using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Diagnostics;
using System.Threading;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

partial class Pilot {
 public string Rom,Save,Dir,Key,RomHash,SaveHash;
 public Process Ds;
 public bool Demo,NewTrainer,Isolated;
 internal volatile bool ClosingSession;
#if ACCEPT
 internal bool TestLateHook,TestReplay;
#endif
 public string RestoreBattery;
 internal bool FastCore,RestoreFast,Embedded;
 internal static bool IsFastState(string path){
  using(var f=File.OpenRead(path)){byte[] b=new byte[8];return f.Read(b,0,8)==8&&A.GetString(b)=="SP4M0001";}
 }
 internal string EngineFile {get{return PathIn(FastCore?"FastDS.exe":"DeSmuME.exe");}}
 public int RtcDay=-1,RtcHour=-1;
 public string GameArgs(){
  if(RunningClock.HasValue)return "game.nds --play-movie clock.dsm";
  return "game.nds"+(RtcDay<0?"":" --rtc-day "+RtcDay)+(RtcHour<0?"":" --rtc-hour "+RtcHour);
 }
 public string Snapshot {get{return Path.Combine(Dir,"StateSlots","game.ds7");}}
 public string Battery {get{return Path.Combine(Dir,"Battery",!FastCore&&RunningClock.HasValue?"clock.dsv":"game.dsv");}}
 public bool Live {get{return Ds!=null&&!Ds.HasExited;}}
 public static string Root=Environment.GetEnvironmentVariable("SHINYPILOT_QA_ROOT")??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ShinyPilotGen4","Stage1-"+Game4.Region);
 static Encoding A=Encoding.ASCII;
 public static byte[] Resource(string name){
  using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
  using(var b=new MemoryStream()){s.CopyTo(b);return b.ToArray();}
 }
 public static string Hash(string f){using(var h=new SHA256Cng())using(var s=new FileStream(f,FileMode.Open,FileAccess.Read,FileShare.Read,1048576,FileOptions.SequentialScan))return BitConverter.ToString(h.ComputeHash(s)).Replace("-","");}
 public static void Require(bool ok,string msg){if(!ok)throw new InvalidDataException(msg);}
 public static ushort CRC(byte[] d,int start,int len,bool nds=false){
  int c=65535;
  for(int i=start;i<start+len;i++){
   if(nds){c^=d[i];for(int j=0;j<8;j++)c=(c>>1)^((c&1)!=0?0xa001:0);}
   else{c^=d[i]<<8;for(int j=0;j<8;j++)c=((c<<1)^((c&32768)!=0?0x1021:0))&65535;}
  }
  return (ushort)c;
 }
 public Game4 Game=Game4.All[0];
 public int Revision;
 public static int CheckRom(string path){int rev;Game4.Read(path,out rev);return rev;}
 const int N=524288;
 public static byte[] Raw(byte[] b){
  if(b.Length!=N){
   Require(b.Length==N+122&&A.GetString(b,b.Length-16,16)=="|-DESMUME SAVE-|"&&BitConverter.ToUInt32(b,b.Length-36)==N&&BitConverter.ToUInt32(b,b.Length-20)==0,"请使用 512 KB 的第四世代 .sav 或完整的 DeSmuME .dsv。");
   b=b.Take(N).ToArray();
  }
  Save4.Identify(b);
  return b;
 }
 public static byte[] ReadSave(string f){Require(new FileInfo(f).Length<=N+122,"存档过大，请选择原始 .sav 或 .dsv。");return Raw(File.ReadAllBytes(f));}
 internal static bool IsDsv(string path){return string.Equals(Path.GetExtension(path),".dsv",StringComparison.OrdinalIgnoreCase);}
 internal static bool IsSaveFile(string path){
  return string.Equals(Path.GetExtension(path),".sav",StringComparison.OrdinalIgnoreCase)||IsDsv(path);
 }
 internal static byte[] ReadUserSave(string file){
  Require(IsSaveFile(file),"请选择游戏内保存的 .sav 或 .dsv 存档。即时存档无法导入。");
  long size=new FileInfo(file).Length;
  Require(size==N||(IsDsv(file)&&size==N+122),"请选择 512 KB 的 .sav 或完整的 DeSmuME .dsv 存档。");
  return ReadSave(file);
 }
 public void ExportSave(string path){
  Require(!Live,"请在游戏内保存，再关闭模拟器后导出。");
  WriteExport(ReadSave(Battery),path);
 }
 // Reserve slot 5 for reading the cartridge without touching the user's
 // position, the last result or the timed backup (slots 7, 8 and 9).
 byte[] LiveCartridge(){
  string shot=PathIn(@"StateSlots\game.ds5");
  Require(!File.Exists(shot),"上次导出留下的临时文件尚未清理，请关闭游戏后再导出。");
  try{
   Require(Call("EXPORT_SAVE")=="SAVED","自动操作结束后才能导出。");
   if(FastCore)return ReadSave(shot);
   return SnapshotCartridge(shot,RunningClock.HasValue?(Guid?)clockId:null);
  }finally{if(File.Exists(shot))File.Delete(shot);}
 }
 public bool CanExport {
  get{return !Demo&&Dir!=null&&(Live?!Held:File.Exists(Battery));}
 }
 internal byte[] ExportProgress(){
  Require(CanExport,"请先在游戏内保存，自动操作结束后再导出。");
  byte[] data;
  if(Live){
   data=LiveCartridge();
   if(NewTrainer&&data.All(x=>x==0xff))throw new InvalidDataException("新游戏尚未保存，请先在游戏菜单中保存。");
   // A cartridge write may span frames. Never publish a moving snapshot.
   Require(data.SequenceEqual(LiveCartridge()),"游戏正在写入存档，请等保存完成后重新导出。");
  }else data=ReadSave(Battery);
  Require(Save4.Identify(data).Accepts(Game),"存档版本与当前游戏不符，已取消导出。");
  return data;
 }
 // Read the cartridge before and after a real menu save. A stable but
 // unchanged cartridge is the previous save and must never count as success.
 internal byte[] SaveAndRead(){
  Require(Live&&!Held&&!Demo,"请先恢复游戏操作，再点「一键导出」。");
  byte[] before=LiveCartridge();
  string result=Call("FIELD_SAVE");
  if(result=="WAIT")throw new InvalidDataException("游戏仍在保存，请等待保存完成后重试。请勿关闭游戏。");
  if(result=="BUSY")throw new InvalidDataException("请先结束自动操作，再点「一键导出」。");
  if(result=="PROMPT"||result=="MENU")throw new InvalidDataException("未识别到保存选项。请关闭菜单并回到地图后重试，也可手动保存后使用「存档另存为」。");
  Require(result=="DONE","当前无法自动存档。请结束战斗或对话，关闭菜单，回到能自由走动的地图后重试。");
  Require(Live,"游戏已关闭，无法确认新存档。");
  byte[] after=ExportProgress();
  var saved=Save4.Identify(after);
  if(before.Any(x=>x!=255)){
   var old=Save4.Identify(before);
   Require(old.Sequence!=saved.Sequence&&!before.SequenceEqual(after),"没有检测到新的游戏内存档，请回到地图后重试。");
  }
  var active=Call("READ").Split(' ');
  Require(active.Length>=7&&saved.TrainerId==(uint.Parse(active[0])|(uint.Parse(active[1])<<16))&&
    saved.SavedMap==int.Parse(active[6]),"存档中的训练家或位置和当前游戏不一致。请在地图上重试。");
  return after;
 }
 // Keep the verified result on this game session, independent of the selected
 // row or tab. The export dialog is still available after closing the game.
 internal int ExportSpecies;
 int snapshotSpecies;
 internal string ExportName(DateTime at){
  string name=ExportSpecies>=1&&ExportSpecies<=493?Dex.Name(ExportSpecies):Game.Title+"-"+Game.RegionTitle;
  return name+"-"+at.ToString("yyyyMMdd-HHmmss",Inv)+(IsDsv(Save)?".dsv":".sav");
 }
 // Verify the temporary file first. Moving in the same directory publishes
 // only complete saves and fails if another process took the name.
 internal static string WriteExport(byte[] data,string path){
  Require(IsSaveFile(path)&&data.Length==N,"请选择 .sav 或 .dsv 格式导出游戏内存档。");
  byte[] encoded=IsDsv(path)?Dsv(data):data;
  string dir=Path.GetDirectoryName(Path.GetFullPath(path));
  Directory.CreateDirectory(dir);
  string tmp=Path.Combine(dir,".sp-"+Guid.NewGuid().ToString("N")+".tmp");
  var output=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None);
  try{
   using(output){output.Write(encoded,0,encoded.Length);output.Flush(true);}
   Require(new FileInfo(tmp).Length==encoded.Length&&ReadSave(tmp).SequenceEqual(data),"导出的存档校验失败，请重新导出。");
   File.Move(tmp,path);
   return path;
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 public static byte[] Dsv(byte[] raw){
  using(var m=new MemoryStream())using(var w=new BinaryWriter(m)){
   w.Write(raw);w.Write(A.GetBytes("|<--Snip above here to create a raw sav by excluding this DeSmuME savedata footer:"));
   foreach(int n in new int[]{N,N,6,3,N,0})w.Write(n);
   w.Write(A.GetBytes("|-DESMUME SAVE-|"));return m.ToArray();
  }
 }
 // DeSmuME may open the ROM and Lua successfully yet miss the
 // Battery directory if the executable path contains non-ASCII text.
 // Only the disposable emulator session moves. Journals, exports and
 // backups still use the original per-user workspace.
 string privateParent;
 static bool SafeRuntime(string dir){
  return dir.Length<213&&!dir.Contains("]==]")&&dir.All(c=>c<128);
 }
 internal bool OwnSession(string dir){
  string parent=Path.GetDirectoryName(dir);
  return parent==Root||privateParent!=null&&parent==privateParent;
 }
 string RuntimeFolder(){
  if(SafeRuntime(Path.Combine(Root,Key)))return Root;
  if(privateParent!=null)return privateParent;
  var user=System.Security.Principal.WindowsIdentity.GetCurrent().User;
  var acl=new System.Security.AccessControl.DirectorySecurity();
  acl.SetAccessRuleProtection(true,false);
  acl.SetOwner(user);
  acl.AddAccessRule(new System.Security.AccessControl.FileSystemAccessRule(user,
   System.Security.AccessControl.FileSystemRights.FullControl,
   System.Security.AccessControl.InheritanceFlags.ContainerInherit|System.Security.AccessControl.InheritanceFlags.ObjectInherit,
   System.Security.AccessControl.PropagationFlags.None,System.Security.AccessControl.AccessControlType.Allow));
  var bases=new[]{Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),Path.GetTempPath(),
                  Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData)};
#if ACCEPT
  string qa=Environment.GetEnvironmentVariable("SHINYPILOT_QA_ASCII");
  if(!string.IsNullOrEmpty(qa))bases=new[]{qa};
#endif
  foreach(string path in bases){
   if(string.IsNullOrEmpty(path)||!Directory.Exists(path)||!Path.IsPathRooted(path))continue;
   string dir=Path.Combine(path,"SP4-"+Guid.NewGuid().ToString("N"));
   if(!SafeRuntime(Path.Combine(dir,Key))||Directory.Exists(dir))continue;
   try{
    var info=Directory.CreateDirectory(dir,acl);
    var actual=info.GetAccessControl();
    if((info.Attributes&FileAttributes.ReparsePoint)!=0||!actual.AreAccessRulesProtected||
       !user.Equals(actual.GetOwner(typeof(System.Security.Principal.SecurityIdentifier))))continue;
    var rules=actual.GetAccessRules(true,true,typeof(System.Security.Principal.SecurityIdentifier));
    if(rules.Count!=1||!user.Equals(rules[0].IdentityReference))continue;
    privateParent=dir;return dir;
   }catch(IOException){}catch(UnauthorizedAccessException){}
  }
  throw new IOException("无法创建专用英文运行目录。请检查本机临时目录的权限和剩余空间。原存档未改动。");
 }
 public string PathIn(string file){return Path.Combine(Dir,file);}
 public void Prepare(){PrepareSession(null);InstallEngine();}
 void InstallEngine(){
  if(FastCore)File.WriteAllBytes(EngineFile,Resource("FastDS.exe"));
  else foreach(string name in new[]{"DeSmuME.exe","lua51.dll","desmume.ddb","COPYING","LuaLicense","AUTHORS","Sources.txt"})File.WriteAllBytes(PathIn(name),Resource(name));
 }
 void PrepareSession(bool? useFast){
  Require(!Live,"请先保存并关闭当前模拟器。");
  SelectClock();
  if(RunningClock.HasValue)Isolated=true;
  if(!Demo){Game=Game4.Read(Rom,out Revision);RomHash=Hash(Rom);}
  ExpectedRival=ExpectedHero=null;
  SaveHash=Demo||NewTrainer||Save==null?"fresh":Hash(Save);
  byte[] raw=SaveHash=="fresh"?null:ReadSave(Save);
  var profile=raw==null?null:Save4.Identify(raw);
  if(profile!=null)Require(profile.Accepts(Game),"游戏版本和存档不匹配，已取消启动。");
  FastCore=Embedded&&!Demo&&!NewTrainer&&
    (RestoreClock!=null?RestoreFast:profile!=null&&(useFast??((Game.Johto&&Game.Jp&&(profile.SavedMap==521||profile.SavedMap==522))||profile.HasRecordedChatot(raw,Game))));
  if(FastCore){Isolated=true;SelectFastClock();}
  Key=Demo?"probe":RomHash.Substring(0,16)+"-"+SaveHash.Substring(0,Math.Min(16,SaveHash.Length));
  if(NewTrainer)Key+="-ID-"+DateTime.Now.ToString("yyyyMMddHHmmssfff");
  if(Isolated)Key+="-W"+Guid.NewGuid().ToString("N").Substring(0,10);
  Directory.CreateDirectory(Root);
  Dir=Path.Combine(RuntimeFolder(),Key);
  if(Isolated&&Directory.Exists(Dir))throw new IOException("工作副本已存在，请重试。");
  foreach(string sub in new[]{"Battery","Lua","StateSlots","Backup"})Directory.CreateDirectory(PathIn(sub));
  if(Isolated)Temporary.Add(Dir);
  if(RestoreBattery!=null)File.Copy(RestoreBattery,Battery,false);
  string abs=Dir;
  // Use the bundled emulator's JIT for ordinary Platinum sessions. Keep the
  // probe and real-time trainer-ID scheduling on their original CPU mode.
  string cpu=Demo||NewTrainer?"[Sound]\r\nSoundCore2="+((Demo||FastCore)?"0":DsSound45.Driver())+"\r\n":"[Emulation]\r\nCPUmode=1\r\nJitSize=75\r\nAdvancedTiming=0\r\n[Sound]\r\nSoundCore2="+((Demo||FastCore)?"0":DsSound45.Driver())+"\r\nSPUInterpolation=0\r\nSpuAdvanced=0\r\nSynchMode=0\r\n";
  File.WriteAllText(PathIn("desmume.ini"),"[Scripting]\r\nAutoLoad=1\r\n[Focus]\r\nBackgroundPause=0\r\n[PathSettings]\r\nLua=Lua\r\n"+cpu+GameKeys.Ini(),A);
  string script=BallCapture.WithBridge(A.GetString(Resource("bridge")),A.GetString(Resource("capture"))).Replace("__GAME__",Game.Lua(Revision)).Replace("__ROOT__",abs.Replace('\\','/')).Replace("__TEST__",Demo?"true":"false").Replace("__FRAMECLOCK__",RunningClock.HasValue?"true":"false");
#if ACCEPT
  if(TestReplay){
   Require(Isolated,"replay requires isolated copy");
   script=script.Replace("local function snap(kind)","local function snap(kind) savestate.load(7)");
  }
  // In an isolated acceptance VM only, omit the first scheduled or scene reeling
  // input. The production retry then has to recover the same target.
  if(TestLateHook){
   Require(Isolated,"late hook requires an isolated game");
   script=script.Replace("job.reaction=({5,9,3,14,19})[job.retry%5+1]",
     "job.reaction=({5,9,3,14,19})[job.retry%5+1] if (labSeed or job.scene) and not missedCast then missedCast=true;job.reaction=999 end");
  }
#endif
  File.WriteAllText(PathIn(@"Lua\game.lua"),script,A);
  File.Delete(PathIn("manual-speed"));
  File.Delete(PathIn("cmd"));File.Delete(PathIn("connected"));File.Delete(PathIn("stop-hunt"));
  if(Demo)File.WriteAllBytes(PathIn("game.nds"),Resource("probe"));
  else{
   if(!File.Exists(PathIn("game.nds"))||Hash(PathIn("game.nds"))!=RomHash)File.Copy(Rom,PathIn("game.nds"),true);
   Require(Hash(PathIn("game.nds"))==RomHash,"游戏副本不一致，请重新导入。");
   if(raw!=null){
    string original=PathIn("Backup\\original"+Path.GetExtension(Save));
    if(!File.Exists(original))File.Copy(Save,original);
    Require(Hash(original)==SaveHash&&Hash(Save)==SaveHash,"源存档发生变化，请重新选择。");
    if(!File.Exists(Battery))File.WriteAllBytes(Battery,Dsv(raw));
   }
   if(File.Exists(Battery)&&new FileInfo(Battery).Length>0){
    File.Copy(Battery,PathIn("Backup\\"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".dsv"));
    File.Copy(Battery,PathIn("before.dsv"),true);
   }else File.Delete(PathIn("before.dsv"));
  }
 }
 internal readonly System.Collections.Generic.List<string> Temporary=new System.Collections.Generic.List<string>();
 public void ClearSessions(){
  if(Live)return;
  foreach(var dir in Temporary){
   try{
    if(!Directory.Exists(dir)||!OwnSession(dir)||!System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(dir),@"^[A-F0-9]{16}-(?:fresh|[A-F0-9]{16})(?:-ID-\d{17})?-W[a-f0-9]{10}$"))continue;
    if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)continue;
    var check=new System.Collections.Generic.Stack<string>();check.Push(dir);
    bool ok=true;
    while(ok&&check.Count>0)foreach(var entry in Directory.GetFileSystemEntries(check.Pop())){
     var attr=File.GetAttributes(entry);if((attr&FileAttributes.ReparsePoint)!=0){ok=false;break;}
     if((attr&FileAttributes.Directory)!=0)check.Push(entry);
     else if(Path.GetExtension(entry).Equals(".sav",StringComparison.OrdinalIgnoreCase)&&entry!=Path.Combine(dir,"Backup","original.sav")){ok=false;break;}
    }
    if(!ok)continue;
    string battery=Path.Combine(dir,"Battery",File.Exists(Path.Combine(dir,"clock.dsm"))?"clock.dsv":"game.dsv"),prior=Path.Combine(dir,"before.dsv");
    if(File.Exists(battery)&&new FileInfo(battery).Length>0&&(!File.Exists(prior)||Hash(battery)!=Hash(prior))){
     string root=Path.Combine(Root,"游戏内保存");
     Directory.CreateDirectory(root);
     byte[] content=ReadSave(battery);
     string backup=Path.Combine(root,Path.GetFileName(dir)+".sav");
     using(var f=new FileStream(backup,FileMode.CreateNew,FileAccess.Write))f.Write(content,0,content.Length);
     Require(Hash(backup)==BitConverter.ToString(SHA256.Create().ComputeHash(content)).Replace("-",""),"备份校验失败");
    }
    Directory.Delete(dir,true);
   }catch(Exception ex){Journal.Event("工作副本保留",ex.GetType().Name);}
  }
  if(privateParent!=null){
   try{Directory.Delete(privateParent,false);privateParent=null;}
   catch(IOException){}catch(UnauthorizedAccessException){}
  }
 }
 // DeSmuME and its Lua console create separate top-level windows. Give only
 // this child a private desktop so neither can appear over the embedded view.
 // The player's input desktop and our own UI thread never switch desktops.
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
 public void Start(bool hidden=false){
  // Only a validated game save can move between engines. Never reinterpret a
  // savestate, a scheduled replay or a new-game clock on another engine.
  bool? useFast=null;
  string originalSave=null,originalRom=null;
  for(int attempt=0;attempt<2;attempt++){
   ExportSpecies=snapshotSpecies=0;
   Held=false;Embedded=hidden;emulatorDesktop=null;
   PrepareSession(useFast);
   if(attempt>0)Require(SaveHash==originalSave&&RomHash==originalRom,"重试前存档或游戏文件已变化，请重新选择。");
   PrepareClock();
   bool canSwitch=hidden&&Isolated&&!Demo&&!NewTrainer&&SaveHash!="fresh"&&
     RestoreClock==null&&!RestoreFast&&RestoreBattery==null;
   try{
    LaunchAndConnect(hidden);
    if(attempt>0)Journal.Event("备用内核连接成功",Game.Code+" "+Path.GetFileName(EngineFile));
    return;
   }catch(Exception e){
    var native=e as System.ComponentModel.Win32Exception;
    if(!(e is IOException||e is InvalidDataException||native!=null||e is UnauthorizedAccessException))throw;
    string reason=native!=null?"Win32 "+native.NativeErrorCode:e.GetType().Name+" "+e.HResult.ToString("X8");
    Journal.Event("游戏启动失败",Game.Code+" "+Path.GetFileName(EngineFile)+" "+reason);
    if(Live||ClosingSession)throw;
    if(attempt!=0)throw new IOException("存档已通过校验，两种模拟器均未能启动。请从历史记录导出诊断日志。原存档未改动。",e);
    if(!canSwitch)throw;
    originalSave=SaveHash;originalRom=RomHash;
    useFast=!FastCore;
    Journal.Event("切换内核重试",useFast.Value?"FastDS":"DeSmuME");
   }
  }
 }
 void LaunchAndConnect(bool hidden){
  InstallEngine();
  string file=EngineFile;
  IntPtr desktop=IntPtr.Zero;
  try{
   if(FastCore){
    Ds=Process.Start(new ProcessStartInfo(file,Process.GetCurrentProcess().Id.ToString(Inv)+" "+RunningClock.Value.ToString("yyyyMMddHHmmss",Inv)){WorkingDirectory=Dir,UseShellExecute=false,CreateNoWindow=true});
   }else Ds=hidden?StartEmbedded(file,out desktop):Process.Start(new ProcessStartInfo(file,GameArgs()){WorkingDirectory=Dir,UseShellExecute=false});
   if(!Demo)ConnectSound45(FastCore);
   try{
    // Queue one read-only probe while the emulator loads. A matching reply
    // proves this session is live even if the optional marker was lost.
    Require(Call("PING")=="DS4","模拟器连接校验失败，请从历史记录导出诊断日志。");
   }catch{
    var child=Ds;
    string status=child==null?"no-process":child.HasExited?"exit="+child.ExitCode.ToString("X8"):"no-reply";
    Journal.Event("启动握手失败",Path.GetFileName(file)+" "+status+" marker="+File.Exists(PathIn("connected"))+" script="+File.Exists(PathIn(@"Lua\game.lua")));
    if(child!=null&&!child.HasExited){
     try{child.Kill();}catch(InvalidOperationException){if(!child.HasExited)throw;}
     if(!child.WaitForExit(3000))throw new IOException("模拟器仍在退出，已停止重试。");
    }
    throw;
   }
  }finally{
   if(desktop!=IntPtr.Zero)CloseDesktop(desktop);
  }
 }
 public void SkipIntro(CancellationToken token,Action loading){
  token.ThrowIfCancellationRequested();
  string expected=NewTrainer?"NEW":"LOADED";
  bool entered=false,finished=false;
  try{
   string status=Call(NewTrainer?"OPEN NEW":"OPEN SAVE");
   while(status=="INTRO"||status=="LOADING"){
    if(status=="LOADING"&&!entered){entered=true;loading();}
    token.WaitHandle.WaitOne(70);
    token.ThrowIfCancellationRequested();
    status=Call("OPEN_STATUS");
   }
   finished=true;
   Require(status==expected,status=="MISMATCH"?"开场与存档类型不一致，已停止自动操作。请检查模拟器中的存档。":"未确认进入游戏，已停止自动按键。请在模拟器中检查当前画面。");
  }finally{
   if(!finished&&Live)Call("STOP");
  }
 }
 public virtual string Call(string op){
  if(op=="STOP"&&ClosingSession)op="STOP_EXIT";
  if(Held)ResumeGame();
  Require(Live,"模拟器已经关闭，请重新打开。");
  string id=Guid.NewGuid().ToString("N"),tmp=PathIn(id+".new"),reply=PathIn(id+".reply");
  File.WriteAllText(tmp,id+"\n"+op+"\n",A);
  File.Move(tmp,PathIn("cmd"));
  // Initial JIT and game loading can outlast an ordinary command. Wait
  // for the original handshake only, without submitting any input twice.
  // Menu navigation and an RTC recheck can take several hundred DS
  // frames on a loaded PC. Never enqueue a second copy of the command.
  bool navigating=op=="COMMIT"||op=="AUTO_SAVE"||op=="STOP"||op=="RTC_PROBE"||op=="SNAP Grass"||op=="SNAP Surf";
  int polls=op.StartsWith("CATCH ")?3000:op=="FIELD_SAVE"?2000:navigating?1200:op=="PING"?700:300;
  for(int i=0;i<polls&&Live;i++){
   if(File.Exists(reply)){
    string s;
    try{ s=File.ReadAllText(reply); }
    catch(IOException){Thread.Sleep(20);continue;}
    try{File.Delete(reply);}catch(IOException){/* Unique response file, already consumed. */}
    if(s.StartsWith("ERR ")&&s.Contains("PHONE"))throw new PhoneAdvanceException(ErrorMessage(s),s.Contains("PHONE_OVER"));
    if(s.StartsWith("ERR ")&&s.Contains("LAB_RTC"))throw new ClockMissException(ErrorMessage(s));
    if(s.StartsWith("ERR ")&&s.Contains("ROD_OVER"))throw new RodOvershotException();
    if(s.StartsWith("ERR ")&&(s.Contains("STALE_POINT")||s.Contains("NO_ADVANCE")))throw new MissedRowException(ErrorMessage(s));
    if(s.StartsWith("ERR ")&&s.Contains("NO_FISH"))throw new NoCatchException();
    if(s.StartsWith("ERR ")&&s.Contains("SKIPPED")){
#if ACCEPT
     Console.WriteLine("QA "+s);
#endif
     throw new SkipException(s);
    }
    Require(s.StartsWith("OK "),ErrorMessage(s));
    return s.Substring(3);
   }
   Thread.Sleep(30);
  }
  if(File.Exists(PathIn("cmd"))&&File.ReadAllText(PathIn("cmd")).StartsWith(id))File.Delete(PathIn("cmd"));
  if(!Live)throw new IOException("模拟器已退出（"+Ds.ExitCode.ToString("X8")+"），操作未确认。");
  Journal.Event("模拟器未响应",op.Split(' ')[0]);
  throw new IOException(op=="PING"?"模拟器未响应连接请求。请从历史记录导出诊断日志。":"模拟器未响应，请取消暂停并重新读取。操作结果未确认。");
 }
 static string ErrorMessage(string s){
  if(s.Contains("STALE_POINT FIXED_CLOCK"))return "重试时的场景节奏发生变化，已停止按键并退回读取点。";
  if(s.Contains("STALE_POINT FIXED_CHECK"))return "快照与读取时的游戏状态不一致，已退回读取点。请重新读取当前位置。";
  if(s.Contains("STALE_POINT FIXED_RANGE"))return "校准需要更早的快照，附近没有可用快照。已退回读取点，保留原目标。";
  if(s.Contains("STALE_POINT FIXED_NONE"))return "等待期间没有记录到可用快照。已退回读取点，请站稳后重新读取。";
  if(s.Contains("STALE_POINT"))return "附近的恢复点已失效，已停止重复推进。请重新读取当前位置。";
  if(s.Contains("APPROACH"))return "未到达凤王面前，已回退。请面朝凤王后重新读取。";
  if(s.Contains("PHONE_OVER"))return "电话跳过了所选目标，已回退。请改用单次推进一帧的联系人或预约读档。";
  if(s.Contains("PHONE"))return "电话未推进或跨过选定时机，已回退。请检查联系人位置，或改用每次推进一次的联系人。";
  if(s.Contains("COIN"))return "抛硬币没有按预期推进。请把宝可表切到抛硬币并保持触屏空闲。";
  if(s.Contains("EGG_WAIT"))return "没有检测到新蛋。请确认亲代相容，站在培育屋外可向左右行走的空地上。";
  if(s.Contains("COLOR_MENU"))return "未识别到选择菜单。请退出对话并面朝赠送者或兑换柜台，再读取。";
  if(s.Contains("PHRASE"))return "暗语输入后未收到目标蛋。请关闭菜单，站在暗语赠蛋人面前再读取。";
  if(s.Contains("ALTAR"))return "未能进入三幻舞台或抵达所选法阵。场内请从所选法阵正下方一格朝上的存档重新开始。门外路线需已完成引导。";
  if(s.Contains("HARBOR"))return "请先在枯叶市的宝可梦同好会取回皮皮玩偶，站在出口内侧一格，面朝下。";
  if(s.Contains("TOWER_RELEASE"))return "请在首次放出前选择雷公或炎帝。已放出的游走目标不能在这里重刷。";
  if(s.Contains("TOWER"))return "烧焦塔地下请站在放出事件前一格。下楼后向左走两格，留在楼梯西侧。";
  if(s.Contains("NO_RELEASE"))return "未检测到新的游走记录，请检查所选种类与放出剧情。已回退。";
  if(s.Contains("PARK_ENTRY"))return "请先进入狩猎地带，在六个区域内选择草地或水面。请确认还有狩猎球。";
  if(s.Contains("MARSH_ENTRY"))return "未确认大湿地入场或狩猎球数量。请先入场，再到区域内的草地读取。";
  if(s.Contains("WRONG_ROD"))return "请先把所选钓竿登记到 Y 键，心金和魂银使用第一快捷栏。";
  if(s.Contains("NO_FISH"))return "未确认上钩。已回退，请检查面向、水域及快捷钓竿。";
  if(s.Contains("NO_BATTLE"))return "未进入新战斗，已回到读取点。定点请确认目标已出现并面对目标，甜甜香气请确认天气和招式光标。";
  if(s.Contains("LAB_ROUTE"))return "重新入馆时化石复原状态有变化，已回到领取前。请核对化石种类。";
  if(s.Contains("LAB_RTC"))return "实际读档时间与预约不一致，已回退。请刷新时间后重新选择。";
  if(s.Contains("SCENT_STILL"))return "这里没有检测到持续的自然推进。请用已录音的聒噪鸟推进，或选择当前可以直接触发的目标。";
  if(s.Contains("FIELD_GAP"))return "路人活动跳过了目标，已回到读取点，保留原目标。可直接反查其他帧。";
  if(s.Contains("LAB_DRAWS")){
#if ACCEPT
   Acceptance.Log("BOOT DRAW "+s);
#endif
   return "进图时随机数消耗发生变化，已回退，请刷新预约。";
  }
  if(s.Contains("LAB_SEED"))return "实际读档种子或位置与预约不符，已取消领取并回退。请刷新后再选。";
  if(s.Contains("ID_TIMEOUT"))return "目标时间已过或当前电脑的模拟速度不足。请刷新目标，选择更近的推进次数。";
  if(s.Contains("NO_ID"))return "没有识别到新训练家 ID。请停在取名结束后，电视画面出现白色文字的那一页。";
  if(s.Contains("NOT_READY"))return "未识别当前版本的存档，请进入地图后重试。";
  if(s.Contains("STARTER_POSITION"))return "请按所选版本的定点指南站在选择初始搭档的位置，保持队伍为空。";
  if(s.Contains("NO_ADVANCE"))return "乱数没有推进。野生请检查队首招式和地形，静止地图可带一只录好音的聒噪鸟和另一名队员，选择「自动」或「聒噪鸟」，退出菜单前选中「宝可梦」。";
  if(s.Contains("SKIPPED"))return "本次地图推进跳过了目标时机，已回到起点，请换一行目标。";
  if(s.Contains("NO_DELIVERY"))return "试领时没有宝可梦入队，已退回起点。请确认存档中有尚未领取的宝可梦配信，并面朝配送员。道具配信不能用于筛选。";
  if(s.Contains("GIFT_CYNTHIA"))return "未领到波克比的蛋。请完成百代市银河队大楼剧情，留一个空位，在可再次向竹兰领蛋时面朝她读取。";
  if(s.Contains("GIFT_RILEY"))return "未领到利欧路的蛋。请和亚玄击败银河队，留一个空位，等他可再次交蛋时面朝他读取。";
  if(s.Contains("NO_PARTY"))return "试领期间没有宝可梦入队。请确认面向领取对象、可以直接按 A 对话，且已满足领取条件。";
  if(s.Contains("SEED_CHANGED"))return "位置与预测记录不一致，请重新读取。";
  if(s.Contains("CANCELLED"))return "任务已停止。";
  return "模拟器执行失败，请检查当前游戏状态。";
 }
 public string Capture(){return Capture("SAVE");}
 public string CaptureStarter(){return Capture("STARTER_SAVE");}
 public string Capture(string op){
  var val=Call(op);
  Require(File.Exists(Snapshot)&&new FileInfo(Snapshot).Length>0,"模拟器没有写入即时存档。");
  File.WriteAllLines(PathIn("position.txt"),new[]{Key,Hash(Snapshot),val.Split('|')[0]});
  snapshotSpecies=ExportSpecies;
  return val;
 }
 public string Restore(){
  string path=PathIn("position.txt");
  Require(File.Exists(path)&&File.Exists(Snapshot),"当前存档没有可用的位置记录，请先读取当前位置。");
  var meta=File.ReadAllLines(path);
  Require(meta.Length==3&&meta[0]==Key&&meta[1]==Hash(Snapshot),"位置记录损坏，已取消恢复。");
  string v=Call(meta[2].StartsWith("ID ")? "ID_LOAD":"LOAD");
  Require(v==meta[2],"读档后的游戏状态不一致，请重新读取。");
  ExportSpecies=snapshotSpecies;return v;
 }
}

sealed class PhoneAdvanceException:IOException {
 public readonly bool Overshot;
 public PhoneAdvanceException(string message,bool overshot=false):base(message){Overshot=overshot;}
}
sealed class ClockMissException:IOException {
 public ClockMissException(string message):base(message){}
}
sealed class SkipException:IOException {
 public readonly int From=-1,To=-1,Reachable;
 public readonly bool FieldBurst;
 public readonly int FixedJumpFrame;
 public SkipException(string reply=""):base("地图推进跳过目标时机，已回到起点。"){
  FieldBurst=reply.Contains("FIELD_BURST");
  var tick=System.Text.RegularExpressions.Regex.Match(reply,@"FIXED_EDGE (\d+) SKIPPED");
  if(tick.Success)int.TryParse(tick.Groups[1].Value,out FixedJumpFrame);
  var reach=System.Text.RegularExpressions.Regex.Match(reply,@"REACH (\d+) SKIPPED");
  if(reach.Success)Reachable=int.Parse(reach.Groups[1].Value);
  var m=System.Text.RegularExpressions.Regex.Match(reply,@"SKIPPED (\d+) (\d+)\s*$");
  if(m.Success){From=int.Parse(m.Groups[1].Value);To=int.Parse(m.Groups[2].Value);}
 }
}

sealed class RodOvershotException:IOException {
 public RodOvershotException():base("进图时已超过所选的钓鱼时机一次，已回退。重新筛选时会标记这个预约。"){}
}
sealed class NoCatchException:IOException {
 public NoCatchException():base("已试钓并回退，仍未确认上钩。请正对可钓鱼的水格，关闭菜单后重新读取。"){}
}
