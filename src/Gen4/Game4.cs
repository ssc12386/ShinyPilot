using System;
using System.IO;
using System.Text;
using System.Linq;

enum Edition { Platinum,HeartGold,SoulSilver,Diamond,Pearl }
sealed class Game4 {
 public readonly string Code;
 public readonly Edition Version;
 public bool Johto {get{return Version==Edition.HeartGold||Version==Edition.SoulSilver;}}
 public bool DP {get{return Version==Edition.Diamond||Version==Edition.Pearl;}}
 public bool Jp {get{return Code[3]=='J';}}
 public bool AutoScentMenu {get{return DP||Johto||Version==Edition.Platinum;}}
 public string Title {get{return new[]{"白金","心金","魂银","钻石","珍珠"}[(int)Version];}}
 public string Label(bool en){return en?Version.ToString()+(Jp?" JP":" US"):Title+(Jp?" · 日版":" · 美版");}
#if REGION_US
 public const string Region="US",RegionName="美版";
#else
 public const string Region="JP",RegionName="日版";
#endif
 // Region is the build default and keeps each installation's existing
 // settings folder. A running game always carries its own immutable ROM code.
 static Game4[] Catalog(bool jp){return Enum.GetValues(typeof(Edition)).Cast<Edition>().Select(v=>new Game4(v,jp)).ToArray();}
 static readonly Game4[] Japanese=Catalog(true),American=Catalog(false);
 public static Game4[] ForRegion(bool jp){return jp?Japanese:American;}
 public static readonly Game4[] All=ForRegion(Region=="JP");
 public string RegionTitle {get{return Jp?"日版":"美版";}}
 public Game4 InRegion(bool jp){return ForRegion(jp)[(int)Version];}
 public static Game4 FromCode(string code){
  if(code==null||code.Length!=4)return null;
  return Array.Find(ForRegion(code[3]=='J'),g=>g.Code==code);
 }
 Game4(Edition v,bool jp){Version=v;Code=new[]{"CPU","IPK","IPG","ADA","APA"}[(int)v]+(jp?"J":"E");}
 public static Game4 Read(string path,out int rev){
  using(var f=File.OpenRead(path)){
   byte[] h=new byte[512];
   Pilot.Require(f.Read(h,0,h.Length)==h.Length&&f.Length>=32*1024*1024&&f.Length<=134217728&&BitConverter.ToUInt32(h,128)<=f.Length&&Pilot.CRC(h,0,350,true)==BitConverter.ToUInt16(h,350),"ROM 长度或文件头校验不通过，请检查原始文件。");
   var game=FromCode(Encoding.ASCII.GetString(h,12,4));
   Pilot.Require(game!=null,"请选择日版或美版的钻石、珍珠、白金、心金或魂银。");
   rev=h[30];return game;
  }
 }
 public string Lua(int revision){
  int index,objects,delay,rng,save;
  if(Johto){
   index=Jp?0x0210ec00:0x0210f6cc;objects=Jp?0x02110dac:0x0211186c;
   delay=Jp?0x021d0678:0x021d1138;rng=delay+0x470;save=rng+0xc80;
  }else if(DP){
   int delta=Jp?(revision==0?0x1860:0x19a0):0;
   index=(Jp?(revision==0?0x02107464:0x021075a4):0x02105ba8)+(Version==Edition.Pearl?8:0);
   objects=0x02106fac+delta-(Jp?8:0);
   delay=0x021c48e4+delta;rng=delay+0x464;save=rng+(Jp?0xc8c:0xc80);
  }else{
   index=Jp?0x020ffc28:0x02100834;objects=Jp?0x0210112c:0x02101d2c;
   delay=Jp?0x021beaa8:0x021bf6a8;rng=delay+0x46c;save=rng+0xc80;
  }
  // Japanese Diamond and Pearl rev 0 initialize the professor scene at 415 before the player
  // returns to the bedroom. Only the new-game detector uses this value.
  int introMap=Johto?64:DP?413:415;
  // The U.S. revision 5 cartridges report the same home map as Japanese revision 0.
  if(DP&&(Jp&&revision==0||!Jp&&revision==5))introMap=415;
  return "{code='"+Code+"',hg="+(Johto?"true":"false")+",dp="+(DP?"true":"false")+
   ",idx="+index+",obj="+objects+",delay="+delay+",rng="+rng+",save="+save+
   ",id="+(Johto?0x84:DP?0x288:0x8c)+",count="+(Johto?0xa4:DP?0x2a8:0xb0)+
   ",chatter="+(Johto?0x4e84:DP?0x63e0:0x6500)+
   ",party="+(Johto?0xd088:DP?0xd2ac:0xd094)+",map="+(Johto?0x1244:DP?0x144c:0x1294)+
   ",enemy="+(Johto?0x5c048:DP?0x59d88:0x58e3c)+",daycare="+(Johto?0x160c:DP?0x1630:0x1668)+
   ",nursery="+(Johto?38:433)+",home="+introMap+"}";
 }
}

// Both main and PC blocks must have a valid copy. DP shares a save layout
// and has no reliable title byte. A save identifies the edition. The selected region determines the ROM.
sealed class Save4 {
 public readonly Game4[] Choices;
 public readonly int Language;
 public string Trainer,PlayTime,SavedSummary;
 public int SavedMap=-1;
 public uint TrainerId;
 public ulong Sequence;
 internal static string DecodeName(byte[] b,int a){
  var name=new StringBuilder();
  string kana="　ぁあぃいぅうぇえぉおかがきぎくぐけげこごさざしじすずせぜそぞただちぢっつづてでとどなにぬねのはばぱひびぴふぶぷへべぺほぼぽまみむめもゃやゅゆょよらりるれろわをんァアィイゥウェエォオカガキギクグケゲコゴサザシジスズセゼソゾタダチヂッツヅテデトドナニヌネノハバパヒビピフブプヘベペホボポマミムメモャヤュユョヨラリルレロワヲン";
  for(int i=0;i<7;i++){
   int c=BitConverter.ToUInt16(b,a+i*2);
   if(c==65535||c==0)break;
   name.Append(c>=0x12b&&c<0x145?(char)('A'+c-0x12b):c>=0x145&&c<0x15f?(char)('a'+c-0x145):
    c>=0x121&&c<0x12b?(char)('0'+c-0x121):c>=0xa2&&c<0xac?(char)('０'+c-0xa2):
    c>=0xac&&c<0xc6?(char)('Ａ'+c-0xac):c>=0xc6&&c<0xe0?(char)('ａ'+c-0xc6):
    c>=1&&c<=kana.Length?kana[c-1]:c>=0xe1&&c<=0xff?"！？、。…・／「」『』（）♂♀＋ー×÷＝～：；．，♠♣♥♦★◎"[c-0xe1]:'·');
  }
  return name.ToString();
 }
 internal int MainBlock,StorageBlock;
 internal bool HasRecordedChatot(byte[] save,Game4 game){
  int count=MainBlock+(game.Version==Edition.Platinum?0x9c:0x94);
  int recording=MainBlock+(game.Johto?0x4e74:game.DP?0x61cc:0x64ec);
  if(save[count]<2||save[count]>6||BitConverter.ToUInt32(save,recording)!=1)return false;
  try{
   for(int i=0;i<save[count];i++){
    var m=Starter.ReadParty(BitConverter.ToString(save,count+4+236*i,136).Replace("-",""));
    if(m.Species==441&&!m.Egg)return true;
   }
  }catch(InvalidDataException){return false;}
  return false;
 }
 static Save4 WithProfile(Save4 save,byte[] b,int start,int storage){
  save.MainBlock=start;save.StorageBlock=storage;
  int a=start+(save.Choices[0].Version==Edition.Platinum?0x68:0x64);
  int end=start+(save.Choices[0].Johto?0xf628:save.Choices[0].DP?0xc100:0xcf2c);
  save.Sequence=((ulong)BitConverter.ToUInt32(b,end-20)<<32)|BitConverter.ToUInt32(b,end-16);
  save.TrainerId=BitConverter.ToUInt32(b,a+16);
  string name=DecodeName(b,a);
  save.Trainer=(name.Length==0?"训练家":name.ToString())+(b[a+24]==0?" ♂":" ♀")+"  表 "+BitConverter.ToUInt16(b,a+16).ToString("D5")+"  里 "+BitConverter.ToUInt16(b,a+18).ToString("D5");
  save.SavedMap=BitConverter.ToUInt16(b,start+(save.Choices[0].Johto?0x1234:save.Choices[0].DP?0x1238:0x1280));
  int minutes=b[a+0x24],seconds=b[a+0x25];
  if(minutes<60&&seconds<60)save.PlayTime=BitConverter.ToUInt16(b,a+0x22)+":"+minutes.ToString("00")+":"+seconds.ToString("00");
  return save;
 }
 public bool Accepts(Game4 g){return g!=null&&Choices.Any(c=>c.Version==g.Version);}
 public Game4[] ChoicesFor(bool jp){return Choices.Select(c=>c.InRegion(jp)).ToArray();}
 Save4(Func<Game4,bool> match,int language){Choices=Game4.All.Where(match).ToArray();Language=language;}
 static int Valid(byte[] b,int offset,int length,int footer,int block){
  int best=-1;ulong sequence=0;
  for(int slot=0;slot<=0x40000;slot+=0x40000){
   int i=slot+offset,end=i+length;
   if(BitConverter.ToUInt32(b,end-12)!=length||BitConverter.ToUInt32(b,end-8)!=0x20060623||
      BitConverter.ToUInt16(b,end-4)!=block||Pilot.CRC(b,i,length-footer)!=BitConverter.ToUInt16(b,end-2))continue;
   ulong seq=((ulong)BitConverter.ToUInt32(b,end-20)<<32)|BitConverter.ToUInt32(b,end-16);
   if(best<0||seq>sequence){sequence=seq;best=slot;}
  }
  return best;
 }
 public static Save4 Identify(byte[] b){
  Pilot.Require(b.Length==524288,"请导入标准 512 KB 存档。");
  foreach(var layout in new[]{new[]{0xcf2c,0xcf2c,0x121e4,20},new[]{0xf628,0xf700,0x12310,16},new[]{0xc100,0xc100,0x121e0,20}}){
   int start=Valid(b,0,layout[0],layout[3],0);
   if(start<0)continue;
   int boxes=Valid(b,layout[1],layout[2],layout[3],1);
   Pilot.Require(boxes>=0,"存档的盒子数据未通过校验，请换用备份。");
   int storage=boxes+layout[1];
   if(layout[0]==0xcf2c)return WithProfile(new Save4(g=>g.Version==Edition.Platinum,b[start+0x81]),b,start,storage);
   int lang=b[start+0x7d],v=b[start+0x80];
   if(layout[0]==0xc100)return WithProfile(new Save4(g=>g.DP,lang),b,start,storage);
   return WithProfile(new Save4(g=>v==7?g.Version==Edition.HeartGold:v==8?g.Version==Edition.SoulSilver:g.Johto,lang),b,start,storage);
  }
  throw new InvalidDataException("没有检测到校验通过的第四世代主存档，请使用游戏内保存的文件。");
 }
}

static class ReleaseList {
 public static int[] For(Game4 g){
  if(g.Johto)return new[]{243,244,g.Version==Edition.HeartGold?380:381};
  return g.DP?new[]{481,488}:new[]{481,488,144,145,146};
 }
}
partial class Window {
 System.Windows.Forms.ComboBox special;
 void SetSpecial(){
  if(special==null)return;
  special.Items.Clear();special.Items.AddRange(new[]{"常规定点与赠送","神秘礼物 · 配送员试领","游走 · 自动识别"});
  foreach(int n in ReleaseList.For(p.Game))special.Items.Add("游走 · "+Dex.Name(n));
  special.SelectedIndex=0;
 }
}
