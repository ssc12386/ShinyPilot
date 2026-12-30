using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Text;
using System.Runtime.InteropServices;

static class DB {
 static readonly Assembly App=Assembly.GetExecutingAssembly();
 static readonly Dictionary<string,string> Images=ImageTable();
 static Dictionary<string,string> ImageTable(){
    var files=new Dictionary<string,string>(StringComparer.Ordinal);
    using(var input=App.GetManifestResourceStream("image-index.tsv")){
       if(input==null)return files;
       using(var reader=new StreamReader(input)){
          string line;
          while((line=reader.ReadLine())!=null){
             var parts=line.Split('\t');
             files.Add(parts[0],parts[1]);
          }
       }
    }
    return files;
 }
 public static Stream Open(string key){
    string shared;
    return App.GetManifestResourceStream(Images.TryGetValue(key,out shared)?shared:key);
 }
 public static IEnumerable<string> Optional(string key){
    using(var stream=Open(key)){
       if(stream==null)yield break;
       using(var reader=new StreamReader(stream)){
          string line;while((line=reader.ReadLine())!=null)if(!string.IsNullOrWhiteSpace(line))yield return line;
       }
    }
 }
 public static IEnumerable<string> Lines(string key){
    using(var r=new StreamReader(Open(key))){string line;while((line=r.ReadLine())!=null)yield return line;}
 }
 static string[][] ReadSpecies(){return Lines("species.tsv").Select(s=>s.Split('\t')).ToArray();}
#if SIX_DESK
 public static readonly string[][] Dex=DeskCatalog6.Species(ReadSpecies);
#else
 public static readonly string[][] Dex=ReadSpecies();
#endif
 public static string Name(int i){return Dex[i][0];}
 public static readonly string[] Natures="勤奋 怕寂寞 勇敢 固执 顽皮 大胆 坦率 悠闲 淘气 乐天 胆小 急躁 认真 爽朗 天真 内敛 慢吞吞 冷静 害羞 马虎 温和 温顺 自大 慎重 浮躁".Split();
 public static readonly string[] Games={"X","Y","AS","OR"};
 public static readonly string[] Titles={"宝可梦 X","宝可梦 Y","阿尔法蓝宝石","欧米伽红宝石"};
 public static readonly int[] TitlesId={0x55d00,0x55e00,0x11c500,0x11c400};
 public static int Version(string rom){return GameImage.Inspect(rom).Version;}
 public static string SavePath(string root,int v){
    string zero=new string('0',32);
    return Path.Combine(root,"Azahar","sdmc","Nintendo 3DS",zero,zero,"title","00040000",TitlesId[v].ToString("x8"),"data","00000001","main");
 }
 public static string Store=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ShinyPilot6");
 public static string Session(){
    string where=Store;
    try{if(new DriveInfo("D").AvailableFreeSpace>180*1024*1024)where=@"LocalData\ShinyPilot-Gen6-Lab";}catch(IOException){}catch(ArgumentException){}
    var path=Path.Combine(where,"Sessions",DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,8));
    // The Windows core uses a nested 3DS tree and Win32 ANSI paths. Leave
    // room for its temporary journal files even under a long portable root.
    if(SavePath(path,0).Length>242){
       string shortBase=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ShinyPilot6","Sessions");
       if(SavePath(Path.Combine(shortBase,Path.GetFileName(path)),0).Length>242)
          shortBase=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SP6");
       path=Path.Combine(shortBase,Path.GetFileName(path));
    }
    if(SavePath(path,0).Length>248)throw new IOException("本机游戏目录路径过长，无法安全创建新进度。");
    Directory.CreateDirectory(path);return path;
 }
 public static void Fresh(string path,byte[] bytes){
    using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write))f.Write(bytes,0,bytes.Length);
 }
}
class Profile {
 public int V,Language,Gender;
 public int ConsoleRegion,Country,Region,Pattern=-1;
 public string PatternText{get{return Pattern>=0&&Pattern<18?ConsolePlace.Patterns[Pattern]+"花纹":"未知花纹";}}
 public uint Id;
 public string OT;
 public int TID{get{return (int)(Id&65535);}}
 public int SID{get{return (int)(Id>>16);}}
 public int TSV{get{return (TID^SID)>>4;}}
 public string Name{get{return OT!=null&&OT.Any(c=>c>=0xe000&&c<=0xe0ff)&&NameKeys.Available(Language)?new NameKeys(Language).Display(OT):OT;}}
 public override string ToString(){return Name+"    表 "+TID.ToString("D5")+"   里 "+SID.ToString("D5")+"   TSV "+TSV.ToString("D4");}
 public Profile WithId(uint id){
    var result=(Profile)MemberwiseClone();result.Id=id;return result;
 }
 public string LanguageText{get{
    int index=Array.IndexOf(NameKeys.Languages,Language);
    return index<0?"语言 "+Language:NameKeys.Labels[index];
 }}
 public string ConsoleText{get{
    switch(ConsoleRegion){
      case 0:return "日区";case 1:return "美区";case 2:return "欧区";
      case 4:return "中国大陆";case 5:return "韩区";case 6:return "中国台湾";
      default:return "区域 "+ConsoleRegion;
    }
 }}
 public string CountryText{get{
    var place=ConsolePlace.Find(Country,Region);
    if(place!=null)return place.Title;
    if(Country==1)return Region==2?"日本 · 东京都":"日本 · 地区 "+Region;
    if(Country==49)return "美国 · 地区 "+Region;
    return Country==0?"未设置":"国家代码 "+Country+" · 地区 "+Region;
 }}
 public string LocaleText{get{return LanguageText+" · "+ConsoleText+"主机 · "+CountryText;}}
 public string LocaleTag{get{
    if(Language==1&&ConsoleRegion==0&&Country==1)return "JP";
    if(Language==2&&ConsoleRegion==1&&Country==49)return "US";
    return LanguageText+"-"+ConsoleText;
 }}
 public static Profile Parse(byte[] b,int i){
   var p=new Profile{ConsoleRegion=b[i+44],Country=b[i+39],Region=b[i+38],V=b[i+4]-24,Gender=b[i+5],Language=b[i+45],Id=BitConverter.ToUInt32(b,i),OT=Encoding.Unicode.GetString(b,i+72,26).Split('\0')[0]};
   if(p.V<0||p.V>3||p.Gender>1||!new[]{1,2,3,4,5,7,8}.Contains(p.Language)||p.OT.Length>12||p.OT.Any(char.IsControl))throw new InvalidDataException("训练家资料或游戏版本不匹配。");
   return p;
 }
}
sealed class PendingSaveException : IOException {
 public PendingSaveException():base("这个 main 是开场时创建的临时文件，尚未写入正式进度。请在原来的游戏窗口内保存，等保存完成后再导出并导入新文件。"){}
}
class Save {
 const int XYSize=0x65600, AOSize=0x76000, TableOffset=496;
 const uint TableTag=0x42454546;
 static void CheckLength(long n){
   if(n!=XYSize&&n!=AOSize)throw new InvalidDataException("需要 XY（415232 字节）或 ORAS（483328 字节）的游戏内 main 存档。");
 }
 static bool OpeningFile(byte[] b){
   int footer=b.Length-512,version=b[0x14004]-24;
   if(version<0||version>3||(version<2)!=(b.Length==XYSize))return false;
   if(BitConverter.ToUInt32(b,0x14000)!=0||BitConverter.ToUInt16(b,0x14048)!=0)return false;
   if(BitConverter.ToUInt64(b,footer)!=1||BitConverter.ToUInt64(b,footer+8)!=1)return false;
   for(int i=footer+16;i<b.Length;i++)if(b[i]!=0)return false;
   return true;
 }
 // Inspect only the table tag until a save appears. Never block the game's writer.
 public static bool HasTable(string path){
   using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
   using(var r=new BinaryReader(f)){
     if(f.Length!=XYSize&&f.Length!=AOSize)return false;
     f.Seek(-TableOffset,SeekOrigin.End);
     return r.ReadUInt32()==TableTag;
   }
 }
 public Profile Player;
 public byte[] Bytes;
 public int Count;
 public bool HasCharm{get{
   // Only a charm in the Key Items pocket participates in the in-game roll.
   for(int p=0xa40;p<0xbc0;p+=4)if(BitConverter.ToUInt16(Bytes,p)==632&&BitConverter.ToUInt16(Bytes,p+2)>0)return true;
   return false;
 }} 
 public bool HasItem(int item){
   int end=Player.V<2?0xf88:0xf90;
   for(int i=0x400;i<end;i+=4)if(BitConverter.ToUInt16(Bytes,i)==item&&BitConverter.ToUInt16(Bytes,i+2)>0)return true;
   return false;
 }
 public string Summary;
 public List<Monster> Party=new List<Monster>();
 public Monster[,] Parents=new Monster[2,2];
 public bool[] Eggs=new bool[2];
 public static ushort Crc(byte[] b,int off,int len){
   int crc=65535;
   for(int i=off;i<off+len;i++){crc^=b[i]<<8;for(int j=0;j<8;j++)crc=((crc<<1)^((crc&32768)>0?0x1021:0))&65535;}
   return (ushort)crc;
 }
 public static Save Read(string path){
   using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
   using(var r=new BinaryReader(f)){
     long length=f.Length;
     CheckLength(length);
     return Parse(r.ReadBytes((int)length));
   }
 }
 public static Save Parse(byte[] b){
   CheckLength(b.Length);
   bool xy=b.Length==XYSize;
   int footer=b.Length-512;
   if(BitConverter.ToUInt32(b,b.Length-TableOffset)!=TableTag){
     if(OpeningFile(b))throw new PendingSaveException();
     throw new InvalidDataException("缺少六代存档校验表。请检查文件是否完整，并选择游戏内保存完成后导出的 main。");
   }
   int id=0;
   foreach(string entry in DB.Lines(xy?"XY.txt":"AO.txt")){
      int[] f=entry.Split().Select(int.Parse).ToArray();int o=footer+20+id*8;
      if(BitConverter.ToInt32(b,o)!=f[1]||BitConverter.ToUInt16(b,o+4)!=id||BitConverter.ToUInt16(b,o+6)!=Crc(b,f[0],f[1]))throw new InvalidDataException("区块 "+id+" 校验失败。请等游戏保存完成再重新导出。");
      id++;
   }
   var s=new Save{Bytes=b,Player=Profile.Parse(b,0x14000),Count=b[0x14818]};
   s.Player.Pattern=b[s.Player.V<2?0x4250:0x4244];
   if((s.Player.V<2)!=xy||s.Count>6||s.Player.OT.Length==0)throw new InvalidDataException("游戏与存档结构不匹配，或尚未保存进度。");
   for(int i=0;i<s.Count;i++){var m=Monster.Read(b,0x14200+i*260);if(m==null)throw new InvalidDataException("队伍第 "+(i+1)+" 位校验失败。");s.Party.Add(m);}
   for(int n=0;n<(xy?1:2);n++){
     int start=(xy?0x1b200:0x1bc00)+n*496;
     for(int j=0;j<2;j++)if(b[start+j*240]==1)s.Parents[n,j]=Monster.Read(b,start+j*240+8);
     s.Eggs[n]=b[start+480]==1;
   }
   s.Summary=DB.Titles[s.Player.V]+"   "+id+" 个区块通过校验\r\n"+s.Player+"\r\n"+s.Player.LocaleText+"\r\n彩粉蝶 · "+s.Player.PatternText+"\r\n队伍    "+s.Count+" / 6   "+string.Join("、",s.Party.Select(m=>DB.Name(m.Species)));
   for(int i=0;i<(xy?1:2);i++)s.Summary+="\r\n"+(xy?"7号道路":i==0?"117号道路":"对战度假地")+"    "+string.Join(" × ",Enumerable.Range(0,2).Select(j=>s.Parents[i,j]==null?"空位":DB.Name(s.Parents[i,j].Species)))+(s.Eggs[i]?"    已有蛋":"    无待领蛋");
   return s;
 }
}
class Monster {
 public int Species,Nature,Gender,Ability,Item,Language,MetLevel,Form;
 public uint Experience;
 public bool IsEgg;
 public uint EC,PID,Owner;
 public int[] IV;
 public bool Shiny{get{return IsShiny(PID,Owner);}}
 public static bool IsShiny(uint pid,uint id){uint x=pid^id;return ((x^(x>>16))&65535)<16;}
 public string IvText{get{return string.Join(" / ",new[]{0,1,2,4,5,3}.Select(j=>IV[j]));}}
 public string Detail{get{return DB.Name(Species)+(Shiny?" ★":"")+"  "+DB.Natures[Nature]+"  "+new[]{"♂","♀","—"}[Gender]+"  "+DB.Dex[Species][4+Ability]+"  "+IvText+"  PID "+PID.ToString("X8");}}
 public static Monster Read(byte[] src,int o){
   if(o<0||src.Length<o+232||BitConverter.ToUInt16(src,o+4)!=0)return null;
   uint ec=BitConverter.ToUInt32(src,o),state=ec;
   if(ec==0&&BitConverter.ToUInt16(src,o+6)==0)return null;
   byte[] b=new byte[224];int sum=0;
   for(int i=0;i<224;i+=2){
      state=unchecked(0x41c64e6d*state+0x6073);
      int w=BitConverter.ToUInt16(src,o+8+i)^(int)(state>>16);
      b[i]=(byte)w;b[i+1]=(byte)(w>>8);sum+=w;
   }
   if((ushort)sum!=BitConverter.ToUInt16(src,o+6))return null;
   // EC selects the lexicographic permutation of the four encrypted PK6 blocks.
   int perm=(int)((ec>>13)&31)%24;
   var remaining=new List<int>{0,1,2,3};int[] offsets=new int[4];
   for(int i=0;i<4;i++){int divisor=new[]{6,2,1,1}[i];int j=perm/divisor;perm%=divisor;offsets[remaining[j]]=i*56;remaining.RemoveAt(j);}
   int a=offsets[0];uint iv=BitConverter.ToUInt32(b,offsets[1]+52);
   var p=new Monster{IsEgg=(iv&0x40000000u)!=0,MetLevel=b[offsets[3]+45]&127,Form=b[a+21]>>3,Experience=BitConverter.ToUInt32(b,a+8),EC=ec,PID=BitConverter.ToUInt32(b,a+16),Owner=BitConverter.ToUInt32(b,a+4),Species=BitConverter.ToUInt16(b,a),Nature=b[a+20],Gender=(b[a+21]>>1)&3,Ability=b[a+13]>>1,Item=BitConverter.ToUInt16(b,a+2),Language=b[offsets[3]+51],IV=Enumerable.Range(0,6).Select(j=>(int)((iv>>(5*j))&31)).ToArray()};
   return p.Species<1||p.Species>721||p.Nature>24||p.Gender>2||p.Ability>2?null:p;
 }
}
class State {
 [DllImport("libzstd.dll")]static extern long ZSTD_getFrameContentSize(IntPtr data,long len);
 [DllImport("libzstd.dll")]static extern long ZSTD_decompress(byte[] dest,long cap,IntPtr src,long len);
 public Profile Player;
 public uint[] Tiny,MT;
 public int Index;
 public int MapId=-1,Zone=-1,Rod,FavoriteCount;
 internal DayCareInfo NurseryInfo;
 internal HoennTile Ground;
 public Monster Starter,Foe;
 public readonly Monster[] Party=new Monster[6];
 public readonly Monster[] Opponents=new Monster[5];
 public string Report(int expected,int species){
   var group=Opponents.Select((m,i)=>new {Monster=m,Slot=i+1}).Where(t=>t.Monster!=null).ToList();
   string title=group.Any(x=>x.Monster.Shiny)?"发现闪光记录，保留现场！":group.Count==expected?"已读取对手记录，需核对战斗画面":"无法读全对手，保留现场。";
   if(group.Count!=expected)title+="  预期 "+expected+" 个，读到 "+group.Count+" 个。";
   return title+"\r\n"+string.Join("\r\n",group.Select(t=>t.Slot+". "+t.Monster.Detail+(t.Monster.Species==species?"   目标种类":"")))+"\r\n仅在野生战斗进行中核对。离场后可能残留上次记录，不能用来判断是否可以逃跑。";
 }
 // The decoded state keeps its own tiny arrays and fields. The unpacked
 // image can be reused on this thread, without sharing it with BootClock
 // or other callers that own a full snapshot. Allow collection under load.
 [ThreadStatic] static WeakReference scratch;
 public static State Decode(byte[] snapshot){return Read(Unpack(snapshot,true));}
 internal static byte[] Unpack(byte[] snapshot,bool transient=false){
   if(snapshot.Length<=256||snapshot[0]!=67||snapshot[1]!=83||snapshot[2]!=84)throw new Exception("未知现场格式。");
   var pinned=GCHandle.Alloc(snapshot,GCHandleType.Pinned);
   try{
      var ptr=pinned.AddrOfPinnedObject()+256;long len=snapshot.Length-256;
      long size=ZSTD_getFrameContentSize(ptr,len);
      if(size<100000000||size>320000000)throw new Exception("现场尺寸异常。");
      var bytes=transient&&scratch!=null?scratch.Target as byte[]:null;
      if(bytes==null||bytes.Length!=size){
         bytes=new byte[size];
         if(transient)scratch=new WeakReference(bytes);
      }
      if(ZSTD_decompress(bytes,size,ptr,len)!=size)throw new Exception("现场解压失败。");
      return bytes;
   }finally{pinned.Free();}
 }
 internal static unsafe int RngOffset(byte[] b){
   // Azahar snapshots, original X/Y and OR/AS. Require a unique allocation header
   // and validate the in-game version, trainer and MT cursor before using any offsets.
   int off=-1,last=b.Length-0xa2000;
   // Check eight possible header starts per word. The tail reservation
   // exceeds the longest read (16 bytes) and no offset is assumed aligned.
   fixed(byte* bytes=b){
     for(int block=0xa57000;block<last;block+=8){
       ulong word=*(ulong*)(bytes+block)^0x4444444444444444UL;
       if((unchecked(word-0x0101010101010101UL)&~word&0x8080808080808080UL)==0)continue;
       int end=Math.Min(block+8,last);
       for(int i=block;i<end;i++){
         if(bytes[i]!=0x44||bytes[i+1]!=0x55||BitConverter.ToUInt32(b,i+4)!=0x9e4)continue;
         uint prev=BitConverter.ToUInt32(b,i+8),next=BitConverter.ToUInt32(b,i+12);
         if(!(prev==0x08c55df4&&next==0x08c56828||prev==0x08c527d8&&next==0x08c5320c))continue;
         if(off!=-1)throw new Exception("发现多个乱数现场，无法唯一定位。");
         off=i-16;
       }
     }
   }
   return off;
 }
 internal static State Read(byte[] b,bool allowLoading=false){
   int off=RngOffset(b);
   if(off<0&&allowLoading)return null;
   if(off<0)throw new Exception("无法确认该版本的实时乱数结构。请使用已验证的六代原版游戏。");
   bool xy=BitConverter.ToUInt32(b,off+24)==0x08c527d8;
   // During a fresh boot, the allocator header and the first rendered
   // menu can both precede a fully initialized trainer and MT. Only the
   // opening poll can defer this read. Normal saved-game checks stay strict.
   Profile player;
   try{player=Profile.Parse(b,off+(xy?0x27424:0x2752c));}
   catch(InvalidDataException){if(allowLoading)return null;throw;}
   var s=new State{Player=player,Tiny=new uint[4],MT=new uint[624],Index=BitConverter.ToInt32(b,off+64)};
   Buffer.BlockCopy(b,off,s.Tiny,0,16);Buffer.BlockCopy(b,off+68,s.MT,0,2496);
   if((s.Player.V<2)!=xy||s.Index<0||s.Index>624||s.Tiny.All(t=>t==0)||s.MT.All(t=>t==0)){
      if(allowLoading)return null;
      throw new Exception("现场尚未准备好。");
   }
   for(int i=0;i<6;i++)s.Party[i]=Monster.Read(b,off+(xy?0x8f4e0:0xa1458)+i*484);
   s.Starter=s.Party[0];
   s.Rod=Hunt.RegisteredRod(b,off+(xy?0x158fa:0x15a12),out s.FavoriteCount);
   if(xy)s.Zone=ScentMap.KalosZone(b,off);
   s.MapId=xy?ScentMap.ReadKalos(b,off):ScentMap.Read(b,off);
   if(!xy)s.Ground=HoennTile.Read(b,off);
   if(xy?s.Zone==264:s.MapId==236||s.MapId==318)s.NurseryInfo=DayCareInfo.Observe(s,b,off);
   int enemy=off-(xy?10828904:0xa56f5c);
   s.Foe=Monster.Read(b,enemy);
   for(int i=0;i<5;i++){
     var m=i==0?s.Foe:Monster.Read(b,enemy+i*484);
     if(m==null||m.Owner!=s.Player.Id)continue;
     s.Opponents[i]=m;
   }
   return s;
 }
}
