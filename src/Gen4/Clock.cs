using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

// Only remember the user's starting point, never the running or restored RTC.
partial class Window {
 DateTime? lastClockChoice;
 const string ClockFormat="yyyyMMddHHmmss";
 string ClockFile{get{return Journal.PathIn("clock.ini");}}
 void LoadClockSettings(){
  try{
   if(!File.Exists(ClockFile))return;
   if(new FileInfo(ClockFile).Length>256)throw new InvalidDataException();
   var fields=File.ReadAllText(ClockFile,Encoding.UTF8).Trim().Split('|');
   int day,hour;
   if(fields.Length!=4||(fields[0]!="0"&&fields[0]!="1")||
      !int.TryParse(fields[2],NumberStyles.Integer,CultureInfo.InvariantCulture,out day)||day< -1||day>6||
      !int.TryParse(fields[3],NumberStyles.Integer,CultureInfo.InvariantCulture,out hour)||hour< -1||hour>23)
    throw new InvalidDataException();
   DateTime? choice=null;
   if(fields[1]!="-"||fields[0]=="1"){
    var date=DateTime.ParseExact(fields[1],ClockFormat,CultureInfo.InvariantCulture,DateTimeStyles.None);
    if(date.Year<2000||date.Year>Pilot.ClockYearLimit)throw new InvalidDataException();
    choice=date;
   }
   lastClockChoice=choice;
   p.RtcStart=fields[0]=="1"?choice:null;
   p.RtcDay=day;p.RtcHour=hour;
  }catch(Exception ex){Journal.Event("时钟设置","已使用系统时间。"+ex.GetType().Name);}
 }
 void SaveClockSettings(){
  try{
   string remembered=lastClockChoice.HasValue?lastClockChoice.Value.ToString(ClockFormat,CultureInfo.InvariantCulture):"-";
   Journal.Write(ClockFile,new[]{string.Format(CultureInfo.InvariantCulture,"{0}|{1}|{2}|{3}",
    p.RtcStart.HasValue?1:0,remembered,p.RtcDay,p.RtcHour)});
   Note(p.Live?"游戏时间已保存，下次打开游戏生效。当前游戏时间不变。":"游戏时间已保存，下次打开游戏生效。");
  }catch(Exception ex){
   Journal.Failure("保存时钟设置",ex);
   Note("时钟设置本次有效，未能保存到本地。",true);
  }
 }
}

// DeSmuME 0.9.13 advances the DSM clock with emulated frames. A single
// neutral frame is enough. Subsequent input remains under the player's control.
partial class Pilot {
 public DateTime? RtcStart;
 public DateTime? RunningClock {get;private set;}
 public string RestoreClock;
 Guid clockId;
 public const int ClockYearLimit=2099;
 static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
 public string ClockRecord {
  get{return RunningClock.HasValue?RunningClock.Value.ToString("yyyyMMddHHmmss",Inv)+" "+clockId.ToString("D").ToUpperInvariant():"";}
 }
 public static DateTime FrameTime(DateTime start,long frame,out int phase){
  const long cycles=1120380;
  const long perSecond=(long)(cycles*59.8261);
  long ticks=frame*cycles;
  phase=(int)((ticks%perSecond)/cycles);
  return start.AddSeconds(ticks/perSecond);
 }
 void SelectClock(){
  RunningClock=RtcStart;
  clockId=Guid.NewGuid();
  if(RestoreClock!=null){
   RunningClock=null;
   if(RestoreClock.Length>0){
    var parts=RestoreClock.Split(' ');
    Require(parts.Length==2&&Guid.TryParseExact(parts[1],"D",out clockId),"历史记录的时钟标记无法识别。");
    RunningClock=DateTime.ParseExact(parts[0],"yyyyMMddHHmmss",Inv);
   }
  }
  if(!RunningClock.HasValue)return;
  var at=RunningClock.Value;
  Require(!Demo&&at.Year>=2000&&at.Year<=ClockYearLimit,"模拟器日期应在 2000 至 2099 年之间。");
  RunningClock=at.AddTicks(-(at.Ticks%TimeSpan.TicksPerSecond));
 }
 // The headless core uses its own frame-based DS clock and battery.
 // Store the epoch with each history state so replays keep the same time.
 void SelectFastClock(){
  if(RunningClock.HasValue)return;
  var t=DateTime.Now;
  if(RtcDay>=0)t=t.AddDays(RtcDay-(int)t.DayOfWeek);
  if(RtcHour>=0)t=t.AddHours(RtcHour-t.Hour);
  RunningClock=t.AddTicks(-(t.Ticks%TimeSpan.TicksPerSecond));
 }
 void PrepareClock(){
  if(FastCore)return;
  if(!RunningClock.HasValue)return;
  var at=RunningClock.Value;
  var dsm=new StringBuilder();
  // The parser expects a nonempty serial before the GUID on state reload.
  dsm.Append("version 2\nemuVersion 91300\nrerecordCount 0\nromFilename game.nds\nromSerial NTR-"+Game.Code+"-"+(Game.Jp?"JPN":"USA")+"\n");
  dsm.Append("guid "+clockId.ToString("D").ToUpperInvariant()+"\nuseExtBios 0\nuseExtFirmware 0\nfirmLanguage 1\nadvancedTiming 0\njitBlockSize "+(NewTrainer?0:75)+"\n");
  dsm.Append("rtcStart "+at.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'",Inv)+"\nsavestate 0\n");
  // Use only the independent working DSV. Never pass a user path into DSM.
  byte[] sram;
  if(File.Exists(Battery)&&new FileInfo(Battery).Length>0)sram=Dsv(ReadSave(Battery));
  else{
   Require(NewTrainer,"没有用于自定义时钟的工作副本。");
   sram=Dsv(Enumerable.Repeat((byte)255,N).ToArray());
  }
  // The Windows frontend indexes the game-named DSV before opening the DSM.
  // Keep the file it owns separate from the exportable working cartridge.
  File.WriteAllBytes(PathIn(@"Battery\game.dsv"),sram);
  dsm.Append("sram base64:"+Convert.ToBase64String(sram)+"\n|0|.............000 000 0 000|\n");
  File.WriteAllText(PathIn("clock.dsm"),dsm.ToString(),A);
 }
 // The movie backend keeps the cartridge in memory. Its DS save data is in
 // chunk 61, not in the DSM header (which always contains the starting save).
 // Extract only the complete backed-up cartridge, never party or RAM data.
 static byte[] SnapshotCartridge(string path,Guid? id){
  var info=new FileInfo(path);
  Require(info.Exists&&info.Length>=40&&info.Length<=33554432,"时钟快照不存在或过大。");
  byte[] src=File.ReadAllBytes(path);
  int size=BitConverter.ToInt32(src,24),packed=BitConverter.ToInt32(src,28);
  Require(A.GetString(src,0,14)=="DeSmuME SState"&&BitConverter.ToInt32(src,16)==12&&BitConverter.ToInt32(src,20)==91300&&
    size>2*N&&size<=33554432&&packed==src.Length-32&&src[32]==0x78,"时钟快照格式或版本不符。");
  byte[] body=new byte[size];
  using(var data=new MemoryStream(src,34,packed-6,false))
  using(var stream=new DeflateStream(data,CompressionMode.Decompress)){
   for(int read=0;read<size;){
    int n=stream.Read(body,read,size-read);Require(n>0,"时钟快照数据不完整。");read+=n;
   }
   Require(stream.ReadByte()==-1,"时钟快照长度不符。");
  }
  uint a=1,b=0;
  for(int i=0;i<size;){
   int end=Math.Min(size,i+5552);
   while(i<end){a+=body[i++];b+=a;}
   a%=65521;b%=65521;
  }
  int last=src.Length-4;
  Require((b<<16|a)==((uint)src[last]<<24|(uint)src[last+1]<<16|(uint)src[last+2]<<8|src[last+3]),"时钟快照校验失败。");
  int cart=-1;bool matched=false;
  for(int i=0;i+8<=body.Length;){
   int tag=BitConverter.ToInt32(body,i),length=BitConverter.ToInt32(body,i+4);i+=8;
   if(tag==-1)break;
   Require(length>=0&&length<=size-i,"时钟快照区块异常。");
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
 public void SyncClockBattery(string snapshot){
  if(FastCore)return;
  if(!RunningClock.HasValue)return;
  var raw=SnapshotCartridge(snapshot,clockId);
  if(NewTrainer&&!File.Exists(PathIn("before.dsv"))&&raw.All(x=>x==0xff))return;
  Require(Save4.Identify(raw).Accepts(Game),"游戏内保存校验未通过，已保留现场。");
  byte[] result=Dsv(raw);
  if(File.Exists(Battery)&&File.ReadAllBytes(Battery).SequenceEqual(result))return;
  string temp=Battery+"."+Guid.NewGuid().ToString("N")+".tmp";
  using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write))file.Write(result,0,result.Length);
  Require(ReadSave(temp).SequenceEqual(raw),"电池副本写入核对失败。");
  if(File.Exists(Battery))File.Replace(temp,Battery,null);else File.Move(temp,Battery);
 }
}