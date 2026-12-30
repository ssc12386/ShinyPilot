using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Threading;
using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Globalization;
using System.Collections.Generic;

sealed class SkippedFrameException:IOException {
 public readonly int After;
 public readonly int Before,Idle;
 public SkippedFrameException(int after,int before=-1,int idle=-1):base("本次乱数推进跳过了该目标。"){
  After=after;Before=before;Idle=idle;
 }
}
sealed class NoAdvanceException:IOException {
 public NoAdvanceException(string text):base(text){}
}
sealed class NoEncounterException:IOException {
 public readonly bool MissedBite;
 public NoEncounterException(string text,bool missed=false):base(text){MissedBite=missed;}
}
partial class Pilot : IDisposable {
 public const int N=524288;
 static readonly Encoding A=Encoding.ASCII;
 public string Dir, Code, Title, SaveLabel, RomHash;
 public bool NewGame,UseFast,Fast;
 public Process Ds;
 string Engine{get{return Fast?"FastDS.exe":"DeSmuME.exe";}}
 public string GameArgs(){
  if(!Fast)return clockId.HasValue?"game.nds --play-movie clock.dsm":"game.nds";
  using(var proc=Process.GetCurrentProcess())return proc.Id+" "+(RtcStart??DateTime.Now).ToString("yyyyMMddHHmmss",CultureInfo.InvariantCulture);
 }
 public bool Live {get{return Ds!=null&&!Ds.HasExited;}}
 public string PathIn(string s){return Path.Combine(Dir,s);}
 public static void Require(bool ok,string why){if(!ok)throw new InvalidDataException(why);}
 public static byte[] Resource(string name){
  using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
  using(var o=new MemoryStream()){if(s==null)throw new Exception(name);s.CopyTo(o);return o.ToArray();}
 }
 public static string[] Lines(string s){return Encoding.UTF8.GetString(Resource(s)).Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);}
 public static string Hash(string path){
  using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,1048576,FileOptions.SequentialScan))
  using(var sha=new SHA256CryptoServiceProvider())return BitConverter.ToString(sha.ComputeHash(file)).Replace("-","");
 }
 public static string VersionName(string code){
  int i=Array.IndexOf(new[]{"IRA","IRB","IRD","IRE"},code.Substring(0,3));
  Require(i>=0&&(code[3]=='J'||code[3]=='O'),"仅支持《黑》《白》《黑２》《白２》日版或美版原版 NDS。");
  return new[]{"白","黑","白２","黑２"}[i]+(code[3]=='J'?" · 日版":" · 美版");
 }
 public static string Header(string path,out string title){
  byte[] b=new byte[352];
  using(var f=File.OpenRead(path)){
   Require(f.Read(b,0,b.Length)==b.Length&&b[20]>=10&&b[20]<=12&&f.Length>=(long)BitConverter.ToUInt32(b,128)&&f.Length>=128*1024*1024,"游戏文件不完整，请选已解压的 .nds。");
  }
  int crc=65535;
  for(int i=0;i<350;i++){crc^=b[i];for(int j=0;j<8;j++)crc=(crc>>1)^((crc&1)==1?40961:0);}
  Require(crc==BitConverter.ToUInt16(b,350),"NDS 文件头 CRC 无效。");
  string c=A.GetString(b,12,4);
  title=VersionName(c)+"  "+c+"  Rev "+b[30];return c;
 }
 public static string Identify(byte[] b){
  Require(b.Length==N,"存档必须为 512 KiB。");
  int id=b[0x1941f]-20,lang=b[0x1941e];
  Require(id>=0&&id<4,"未检测到五代训练家资料，请检查存档。");
  string code=new[]{"IRA","IRB","IRD","IRE"}[id]+(lang==1?"J":lang==2?"O":"?");
  VersionName(code);
  foreach(string s in Lines(id>=2?"b2.txt":"bw.txt")){
   int[] a=s.Split(' ').Select(int.Parse).ToArray();
   int crc=65535;
   for(int i=a[0];i<a[0]+a[1];i++){
    crc^=b[i]<<8;
    for(int t=0;t<8;t++)crc=((crc<<1)^((crc&32768)!=0?4129:0))&65535;
   }
   Require(crc==BitConverter.ToUInt16(b,a[2])&&crc==BitConverter.ToUInt16(b,a[3]),"存档主区校验失败，区块 "+a[0].ToString("X")+"。请在游戏内重新完整保存。");
  }
  return code;
 }
 public static byte[] ReadSave(string path){
  long len=new FileInfo(path).Length;
  Require(len==N||len==N+122,"请选择原始 512 KiB SAV 或 DeSmuME DSV。");
  var b=File.ReadAllBytes(path);
  if(len!=N){
   Require(A.GetString(b,b.Length-16,16)=="|-DESMUME SAVE-|"&&BitConverter.ToUInt32(b,b.Length-36)==N,"DSV 尾部校验失败。");
   Array.Resize(ref b,N);
  }
  Identify(b);return b;
 }
 public static byte[] Dsv(byte[] b){
  using(var m=new MemoryStream())using(var w=new BinaryWriter(m)){
   w.Write(b);w.Write(A.GetBytes("|<--Snip above here to create a raw sav by excluding this DeSmuME savedata footer:"));
   foreach(int n in new int[]{N,N,6,3,N,0})w.Write(n);
   w.Write(A.GetBytes("|-DESMUME SAVE-|"));return m.ToArray();
  }
 }
 public static string Work(){
  foreach(var s in new[]{@"LocalData\Gen5PilotLab\Sessions",@"LocalData\Gen5PilotLab\Sessions",Path.Combine(Path.GetTempPath(),"Pilot5")}){
   try{if(s.All(c=>c<128)&&new DriveInfo(Path.GetPathRoot(s)).AvailableFreeSpace>1100L*1024*1024){Directory.CreateDirectory(s);return s;}}catch{}
  }
  throw new IOException("需要至少 1.1 GB 可用空间及英文工作路径。");
 }
 // Report both extraction and cartridge verification. Copy in chunks so the
 // worker observes Stop even when the first uncached module is slow to read.
 void PrepareRuntime(){
  var files=Fast?new[]{Engine,"FastDS-source.zip"}:new[]{Engine,"desmume.ddb","lua51.dll","COPYING","AUTHORS","LuaLicense","Sources.txt"};
  var assembly=Assembly.GetExecutingAssembly();
  const string phase="正在准备模拟器";
  long total=0,done=0;
  foreach(var name in files){
   using(var s=assembly.GetManifestResourceStream(name)){
    Require(s!=null,"缺少模拟器组件 "+name+"。");
    total+=s.Length;
   }
  }
  byte[] block=new byte[1024*1024];
  PreparingFile(phase,0,total);
  foreach(var name in files){
   using(var s=assembly.GetManifestResourceStream(name))
   using(var dest=new FileStream(PathIn(name),FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,FileOptions.SequentialScan)){
    int n;
    while((n=s.Read(block,0,block.Length))>0){
     dest.Write(block,0,n);
     done+=n;PreparingFile(phase,done,total);
    }
   }
  }
  Require(done==total,"模拟器组件准备不完整，请重新打开游戏。");
 }
 public void Start(string rom,string save){
  Require(!Live,"请先关闭当前游戏。");
  if(Internal(rom)){
   Code=rom.Substring(rom.Length-4);
   Require(Bundled(Code)==rom,"本版本没有内置所选游戏。");
   Title=Description(Code);
  }else Code=Header(rom,out Title);
  NewGame=string.IsNullOrEmpty(save);NameExpected=null;GenderExpected=null;
  Fast=UseFast&&!NewGame&&TimeModel5.FastSupported(Code);
  byte[] b=NewGame?null:ReadSave(save);
  if(b!=null)Require(Identify(b)==Code,"存档与游戏版本或语言不一致。");
  SaveLabel=b==null?"新游戏":VersionName(Code)+"  "+BitConverter.ToUInt16(b,0x19414)+" / "+BitConverter.ToUInt16(b,0x19416);
  Dir=Path.Combine(Work(),DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,8));
  foreach(string sub in new[]{"Battery","Lua","StateSlots"})Directory.CreateDirectory(PathIn(sub));
  try{
   PrepareRuntime();
   string soundDriver="0";
#if GEN345
   if(!Fast)soundDriver=DsSound45.Driver();
#endif
   if(!Fast)File.WriteAllText(PathIn("desmume.ini"),"[Scripting]\r\nAutoLoad=1\r\n[Focus]\r\nBackgroundPause=0\r\n[PathSettings]\r\nLua=Lua\r\n[Emulation]\r\nCPUmode=1\r\nJitSize=75\r\nAdvancedTiming=0\r\n[Sound]\r\nSoundCore2="+soundDriver+"\r\n[Controls]\r\nAllowBackgroundInput=0\r\n[Hotkeys]\r\nFastForward=0\r\n",A);
   File.WriteAllText(PathIn(@"Lua\game.lua"),WithTimePlan(WithSaveCommand(BallCapture.WithBridge(A.GetString(Resource("bridge")),A.GetString(Resource("capture"))))).Replace("__ROOT__",Dir.Replace('\\','/')).Replace("__CODE__",Code).Replace("__FRESH5__",NewGame?"1":"0"),A);
   CopyCartridge(rom);
  }catch{Dispose();throw;}
  finally{Preparing="";CancelPreparation=null;}
  PrepareClockAndBattery(b);
  Held=false;unanswered=lateReply=null;currentStep=liveBeat="";
  IntPtr desk=IntPtr.Zero;
  try{
   Ds=StartEmbedded(PathIn(Engine),out desk);
#if GEN345
   ConnectSound45(Fast);
#endif
   for(int i=0;i<600&&Live&&!File.Exists(PathIn("ready"));i++)Thread.Sleep(50);
   Require(File.Exists(PathIn("ready"))&&Call("PING")=="DS5","未能连接模拟器。");
   ConnectDisplay();
  }catch{if(Live)Ds.Kill();throw;}
  finally{if(desk!=IntPtr.Zero)CloseDesktop(desk);}
 }
 // Lua publishes each response by renaming a closed temporary file. A
 // transient sharing violation must not reissue a command or discard a hit.
 internal static string ReadReply(string path){
  for(int attempt=0;;attempt++){
   try{
    using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
    using(var reader=new StreamReader(stream,A))return reader.ReadToEnd();
   }catch(IOException e){
    int error=e.HResult&65535;
    if((error!=32&&error!=33)||attempt>=75)throw;
    Thread.Sleep(20);
   }
  }
 }
 internal static void RetireReply(string path){
  // The unique token cannot be consumed by any other request.
  try{File.Delete(path);}catch(IOException){}catch(UnauthorizedAccessException){}
 }
 // Lua briefly removes the old progress file while publishing a new
 // one. An absent sample is not evidence of a hung emulator. Measure
 // inactivity with a monotonic clock and remember all previous samples.
 internal sealed class ReplyWatch {
  long stamp,lastProgress;
  int late;
  internal ReplyWatch(long initial){stamp=initial;}
  internal bool Stalled(long elapsed,long observed){
   if(observed>stamp){
    stamp=observed;lastProgress=elapsed;late=0;
   }
   if(elapsed-lastProgress<60000)return false;
   return ++late>=3;
  }
 }
 // Only the worker reads bridge files. Publish an immutable snapshot to the
 // WinForms timer. A previous command must not mask a later CPU-only stage.
 volatile string currentStep="",liveBeat="";
 volatile string unanswered,lateReply;
 internal bool Responsive {get{var pending=unanswered;return pending==null||lateReply==pending;}}
 // Never retire a late response here. Only the next request may do that.
 // Looking for this command's exact reply avoids waking up on stale progress.
 internal bool ObserveReply(){
  var pending=unanswered;
  if(pending==null||!File.Exists(pending)||pending!=unanswered)return false;
  lateReply=pending;
  return pending==unanswered;
 }
 internal string CurrentStep {get{return currentStep;}}
 internal string LiveBeat {get{return liveBeat;}}
 // One stop budget for the whole operation, including BACK, RETURN5 and
 // resume/hold probes. Frame pulses never extend a user-requested stop.
 internal const int StopWaitMs=5000;
 Stopwatch stopClock;
 internal void ResetStop(){Interlocked.Exchange(ref stopClock,null);}
 internal Func<bool> UserStopped;
 internal static string VisibleBeat(string detail){
  if(detail.StartsWith("WALK ")||detail.StartsWith("WAIT ")){
   int end=detail.IndexOf("  ",StringComparison.Ordinal);
   if(end>0)return detail.Substring(0,end);
  }
  return detail;
 }
 // A frame displayed by the DS is useful evidence on slow PCs, but is
 // neither an RNG advance nor an acknowledgement of a particular request.
 // Never reset ReplyWatch from a frame or from the unscoped beat file.
 internal volatile string TrialWait5="";
 int SeenFrames5(){
  var feed=Feed;return feed==null?0:Volatile.Read(ref feed.Frames);
 }
 internal static long Pulse(string raw,string token){
  long frames;
  return raw!=null&&raw.StartsWith(token+" ",StringComparison.Ordinal)&&
   long.TryParse(raw.Substring(token.Length+1),out frames)&&frames>0?frames:0;
 }
 static string Stage(string op){
  switch(op){
   case "ENTERFAST":case "ENTERBW":return "正在跳过片头、读取游戏存档";
   case "TIME5":return "正在按所选时间重新进游戏";
   case "WALK5":return "正在核对走草遇敌";
   case "MOTION":case "STEP_STYLE":return "正在检查原地能否推进";
   case "ROD_PATH":case "ROD_CHECK":return "正在检查抛竿时机";
   case "SCENT_LEAD":return "正在检查队首和甜甜香气";
   case "SNAP":return "正在记录当前位置";
   case "BACK":case "RESTORE5":return "正在恢复读取点";
   case "TRY":return "正在验证游戏内结果";
   case "INTRO5":return "正在输入主角名字";
   default:return "";
  }
 }
 public string Call(string command){
  Require(Live,"请先打开游戏。");
  if(unanswered!=null){
   // A finally block (e.g. Hunt.Back) must not race a late reply and
   // publish a new request before the UI has observed the timeout.
   Require(Responsive&&File.Exists(unanswered),"模拟器停止响应，请等待恢复或关闭游戏。");
   RetireReply(unanswered);unanswered=lateReply=null;
  }
  if(Held)ResumeGame();
  currentStep=Stage(command.Split(' ')[0]);liveBeat="";
  try{
#if GEN345
   if(command=="ENTERFAST")return ResumeClock5()??CallCore(command);
#endif
   return CallCore(command);
  }
  finally{currentStep="";liveBeat="";if(UserStopped==null)ResetStop();}
 }
 string CallCore(string command){
  string id=Guid.NewGuid().ToString("N"),tmp=PathIn(id+".new"),reply=PathIn(id+".reply");
  string progress=PathIn("beat");
  var watch=new ReplyWatch(0);
  // Clear before publishing, not afterwards. Very short commands may finish
  // while this thread is descheduled.
  RetireReply(progress);
  File.WriteAllText(tmp,id+"\n"+command+"\n",A);File.Move(tmp,PathIn("cmd"));
  var elapsed=Stopwatch.StartNew();long nextCheck=120,lastPulse=0,lastChange=0,detailChanged=0;string detail="";
  bool cancelSent=false;
  bool trial=Fast&&command.StartsWith("TRY FOE ",StringComparison.Ordinal);
  int screen=trial?SeenFrames5():0;
  long lastScreen=0,cancelAt=-1;
  while(Live){
   if(File.Exists(reply)){
    string s=ReadReply(reply);RetireReply(reply);
    if(s.StartsWith("OK "))return s.Substring(3);
    if(s.Contains("BIRD_RETURN"))throw new NoAdvanceException("聒噪鸟推进与预计帧数不符，已回退。可改选「读内存推进」后重新读取。");
    if(s.Contains("BIRD_STILL"))throw new NoAdvanceException("未检测到稳定的聒噪鸟推进，已回退。请关闭菜单后重新读取。");
    if(s.Contains("CAST_CHANGED_IV"))throw new NoAdvanceException("这里原地乱数不动，试抛会改变个体值。已回到读取点，可改用聒噪鸟推进。");
    if(s.Contains("STILL"))throw new NoAdvanceException(Explain(s));
    int at=s.LastIndexOf("OVER@",StringComparison.Ordinal),after;
    if(at>=0&&int.TryParse(s.Substring(at+5).Trim(),out after)){
     int gap=s.LastIndexOf("GAP@",StringComparison.Ordinal),before,idle;
     if(gap>=0&&gap+4<at){
      var parts=s.Substring(gap+4,at-gap-4).Trim().Split('+');
      if(parts.Length==2&&int.TryParse(parts[0],out before)&&int.TryParse(parts[1],out idle)&&
         before>=0&&before<after&&idle>=0&&idle<1300)
       throw new SkippedFrameException(after,before,idle);
     }
     throw new SkippedFrameException(after);
    }
    if(s.Contains("EMPTY"))throw new NoEncounterException(Explain(s),s.Contains("EMPTY_BITE"));
    throw new IOException(Explain(s));
   }
   long ms=elapsed.ElapsedMilliseconds;
   if(ms>=nextCheck){
    nextCheck=ms+180;
    long pulse=Pulse(ReadMarker("pulse"),id);
    if(pulse>lastPulse){lastPulse=pulse;lastChange=ms;}
    string marker=VisibleBeat(Progress());
    if(marker.Length!=0&&marker!=detail){detail=marker;detailChanged=ms;}
    var stopping=Volatile.Read(ref stopClock);
    string state=null;
    if(trial){
     int now=SeenFrames5();
     if(now!=screen){screen=now;lastScreen=ms;}
     if(ms-lastChange>=5000||cancelAt>=0){
      bool pending=File.Exists(PathIn("cmd"));
      bool drawing=ms-lastScreen<5000;
      state=pending?"QUEUED":File.Exists(PathIn("host.paused"))?"PAUSED":drawing?"DISPLAY":"QUIET";
      // Allow a full slow 96-frame interval; do not send a second input,
      // remove a pause file, or terminate the emulator. Only the owner
      // of this exact request will observe the stop.
      if(cancelAt<0&&stopping==null&&ms-Math.Max(lastChange,lastScreen)>=15000&&!File.Exists(reply))
       cancelAt=ms;
      if(cancelAt>=0)state="STOPPING";
      TrialWait5="试遇等待 "+((ms-lastChange)/1000)+" 秒  "+(pending?"指令待取":"指令已取")+
       "  pulse="+lastPulse+"  screen="+screen+"  无新画面 "+((ms-lastScreen)/1000)+" 秒  "+state;
     }
    }
    if((stopping!=null||cancelAt>=0)&&!cancelSent)cancelSent=SignalStop(id);
    if((watch.Stalled(ms,lastPulse)||stopping!=null&&stopping.ElapsedMilliseconds>=StopWaitMs||
        cancelAt>=0&&ms-cancelAt>=StopWaitMs)&&!File.Exists(reply)){
     unanswered=reply;
     if(!cancelSent)SignalStop(id);
     throw new IOException("模拟器停止响应，已请求停止。请等待游戏恢复后重新读取。");
    }
    if(state!=null)liveBeat="IDLE "+((ms-lastChange)/1000)+" "+state;
    else if(ms-lastChange>=5000)liveBeat="IDLE "+((ms-lastChange)/1000);
    else if(detail.Length>0&&lastPulse>0&&ms-detailChanged>=2400)
     liveBeat="TICK "+lastPulse+" "+detail;
    else if(detail.Length>0)liveBeat=detail;
    else if(currentStep.Length!=0&&lastPulse>0)liveBeat="STAGE "+lastPulse+" "+currentStep;
   }
   Thread.Sleep(10);
  }
  throw new IOException("模拟器已退出。"+Ds.ExitCode.ToString("X8"));
 }
 static string Explain(string s){
  if(s.Contains("INTRO_IMAGE"))return "起名画面读取失败，已停止按键，请手动继续。";
  if(s.Contains("NO_ROD"))return "背包里没有钓竿。请先取得钓竿，再登记到 Y 键。";
  if(s.Contains("ROD_KEY"))return "背包里有钓竿，但还没登记到 Y 键。请在重要物品里勾选钓竿。";
  if(s.Contains("ROD_MENU"))return "已登记钓竿，但未能在 Y 键菜单中确认选项。请关闭菜单，面对水面重试。";
  if(s.Contains("ROD_REGION"))return "此语言版本暂不支持自动选择快捷项。请只把钓竿登记到 Y 键。";
  if(s.Contains("SCENT_MENU"))return "没有识别到队首招式菜单。请关闭菜单再读，或手动将光标移到「甜甜香气」再读取，先不要按 A。";
  if(s.Contains("EMPTY_BITE"))return "未生成钓鱼遭遇，本次未咬钩，已回退。";
  if(s.Contains("EMPTY_FISH"))return "未识别到抛竿。请关闭菜单，站在水边并正对可以钓鱼的水格。";
  string[] err={"STOP","STILL","DESYNC","EMPTY","FULL","BADGAME","NOID","OVER","NOTREADY","SAVED","NOMOVE"};
  string[] zh={"已停止，已回到本次读取点。","等待期间乱数没有变化。请移至对话前、附近有行人的位置。","乱数状态变化过大，已取消。","未生成可校验的新个体，请核对站位、按键与队伍容量。","队伍已满，请先留出空位。","游戏版本不符。","请在新游戏确认名字之前读取。","多次推进跳过了该目标。","未读取到有效状态，请进入游戏后重试。","游戏已在试跑中保存，已中断。","尚未建立读取点。"};
  for(int i=0;i<err.Length;i++)if(s.Contains(err[i]))return zh[i];return s;
 }
 public void Stop(){
  Interlocked.CompareExchange(ref stopClock,Stopwatch.StartNew(),null);
 }
 // Only the worker touches the command channel. A delayed stop must not
 // cancel a later command or be lost when the bridge is reading the flag.
 bool SignalStop(string id){
  try{File.WriteAllText(PathIn("cancel"),id,A);return true;}
  catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
 }
 public string Progress(){return ReadMarker("beat");}
 string ReadMarker(string file){
  try{
   using(var stream=new FileStream(PathIn(file),FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
   using(var reader=new StreamReader(stream,A))return reader.ReadToEnd();
  }catch(IOException){return "";}catch(UnauthorizedAccessException){return "";}
 }
 byte[] CartBytes(){
  Call("CART");string path=PathIn(@"StateSlots\game.ds5");
  return Fast?File.ReadAllBytes(path):SnapshotCartridge(path,clockId);
 }
 public byte[] Cartridge(){
  var b=CheckedCartridge5();
#if GEN345
  BindRestart5(b);
#endif
  return b;
 }
 byte[] CheckedCartridge5(){
  var b=CartBytes();
  Require(Identify(b)==Code,"存档与工作游戏不符。");return b;
 }
 public void Export(string file){
  Require(!File.Exists(file)&&!Directory.Exists(file),"只允许导出为新文件。");
  var data=SaveAndRead();
  PublishSave(data,file);
 }
 public void Dispose(){
  if(Feed!=null){Feed.Dispose();Feed=null;}
  if(Live){
   try{
    if(Fast)File.WriteAllText(PathIn("host.quit"),"1");
    // WM_CLOSE works on a paused window too. Do not wait for a bridge
    // PING to resume a game the user already confirmed should close.
    else WithGameWindow(h=>h!=IntPtr.Zero&&PostMessage(h,16,IntPtr.Zero,IntPtr.Zero));
    Ds.WaitForExit(5000);
   }catch{}
   if(Live&&string.Equals(Ds.MainModule.FileName,PathIn(Engine),StringComparison.OrdinalIgnoreCase)){Ds.Kill();Ds.WaitForExit(3000);}
  }
  if(Dir!=null&&!Live){
   Held=false;unanswered=lateReply=null;
   // Keep the session's battery, states and log. Remove only our disposable copies.
   foreach(string name in new[]{"game.nds",Engine,"lua51.dll","desmume.ddb"})try{File.Delete(PathIn(name));}catch{}
  }
 }
}

