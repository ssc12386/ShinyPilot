using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;

enum ShineMode { All, Shiny, Square, Star }

sealed class StarterTarget {
 public int Advance, Tid, Sid, Species;
 public int GiftDraws,MenuLead;
 public DateTime? SeedBoot;
 public int StoneDraw,StoredSex=-1;
 public uint Pid, Ivs,OriginalPid;
 public bool Fateful;
 public int Cycles,Language,Item,Ability,Level,Form,Slot=-1;
 public bool Egg,Pending,IsId,Scent,NoBite;
 internal int ScentExtra;
 public const string Alphabet="ABCDEFGHIJKLMNOPQRSTUVWXYZ!?";
 public bool FormKnown;
 public string Variant {get{
  if(Species==201)return Form>=0&&Form<Alphabet.Length?"·"+Alphabet[Form]:"·形态待定";
  if(Species==422||Species==423)return Form==0?"·西海":Form==1?"·东海":"·形态待定";
  return "";
 }}
 public string Raw,Blocked;
 public bool FrameClock;
 public string Unavailable {get{return !FrameClock&&(IsId||Scheduled)&&At<=DateTime.Now.AddSeconds(1+MenuLead)?"预约时间已过，请刷新目标。":Blocked;}}
 public DateTime At;
 public uint? ContinueSeed;
 public bool Scheduled {get{return ContinueSeed.HasValue;}}
 public string Name {get{return IsId?"训练家":Dex.Name(Species)+Variant+(Species==487?(Form==1?"（起源）":"（别种）"):"")+(Egg?"的蛋":"");}}
 // Always use the final PID, including any breeding rerolls.
 internal static int PidXor(uint pid){return (int)(pid >> 16) ^ (int)(pid & 65535);}
 public bool ManaphyEgg {get{return Species==490&&Egg&&!Pending&&!IsId;}}
 public int Tsv {get{return (Tid ^ Sid) >> 3;}}
 public int ShinyXor {get{return PidXor(Pid) ^ Tid ^ Sid;}}
 public bool Shiny {get{return !IsId && ShinyXor<8;}}
 public bool AcceptsShine(ShineMode mode){
  if(mode==ShineMode.All)return true;
  if(!Shiny)return false;
  return mode==ShineMode.Shiny||(ShinyXor==0?mode==ShineMode.Square:mode==ShineMode.Star);
 }
 public string ShineMark {get{return !Shiny?"":ShinyXor==0?"■ ":"★ ";}}
 public string ShineName {get{return !Shiny?"普通":ShinyXor==0?"方闪":"星闪";}}
#if GEN345
 public string ShineValues {get{return (IsId?"":"PSV  "+(PidXor(Pid)>>3).ToString("D4")+"     ")+"TSV  "+Tsv.ToString("D4")+"     XOR  "+ShinyXor;}}
#else
 public string ShineValues {get{return "TSV  "+Tsv.ToString("D4")+"     XOR  "+ShinyXor;}}
#endif
 public string Gender {get{return Dex.Gender(Species,Pid);}}
 public string Nature {get{return Starter.Natures[Pid % 25];}}
 // The packed IV order is HP, Atk, Def, Spe, SpA, SpD. The visible
 // table moves Speed to the end and must not be used as the bit order.
 internal static readonly string[] PowerTypes="格斗 飞行 毒 地面 岩石 虫 幽灵 钢 火 水 草 电 超能力 冰 龙 恶".Split(' ');
 int IvBits(int bit){
  int mask=0;
  for(int i=0;i<6;i++)mask|=(int)((Ivs>>(i*5+bit))&1)<<i;
  return mask;
 }
 internal int PowerType {get{return IvBits(0)*15/63;}}
 internal int PowerValue {get{return 30+IvBits(1)*40/63;}}
 internal string PowerText {get{return IsId||Pending?"":PowerTypes[PowerType]+" "+PowerValue;}}
 internal bool AcceptsPower(int type,int min,int max){
  if(type<0&&min==30&&max==70)return true;
  if(IsId||Pending||type>=0&&PowerType!=type)return false;
  int power=PowerValue;
  return power>=min&&power<=max;
 }
 public string Stats {get{
  var values=new List<string>();
  foreach(int index in new[]{0,1,2,4,5,3})values.Add(((Ivs >> (index*5)) & 31).ToString());
  return string.Join(" / ",values.ToArray());
 }}
 public bool Matches(StarterTarget other){
  return Egg==other.Egg && Species==other.Species && ((Species!=487&&!FormKnown&&!other.FormKnown)||Form==other.Form) && Pid==other.Pid && Ivs==other.Ivs && Tid==other.Tid && Sid==other.Sid;
 }
}

static class Starter {
 public const int Turtwig=387, Route201=342;
 public static readonly string[] Natures="勤奋 怕寂寞 勇敢 固执 顽皮 大胆 坦率 悠闲 淘气 乐天 胆小 急躁 认真 爽朗 天真 内敛 慢吞吞 冷静 害羞 马虎 温和 温顺 自大 慎重 浮躁".Split(' ');
 public static uint Next(uint seed){return unchecked(seed*0x41C64E6Du+0x6073u);}
 public static StarterTarget Predict(uint seed,int advance,int tid,int sid){
  uint low=Next(seed), high=Next(low), first=Next(high), second=Next(first);
  return new StarterTarget{Advance=advance,Tid=tid,Sid=sid,Species=Turtwig,
   Pid=(high & 0xFFFF0000u) | (low >> 16),
   Ivs=((first >> 16) & 32767u) | (((second >> 16) & 32767u) << 15)};
 }
 public static List<StarterTarget> Search(uint seed,int tid,int sid,int range,int offset,bool shiny,int nature,
                                           CancellationToken token,out int total){
  var result=new List<StarterTarget>(); total=0;
  for(int i=0;i<range;i++,seed=Next(seed)){
   if((i & 1023)==0)token.ThrowIfCancellationRequested();
   if(i<offset)continue;
   var row=Predict(seed,i,tid,sid);
   if((shiny&&!row.Shiny)||(nature>=0&&row.Pid%25!=nature))continue;
   total++;
   if(result.Count<1000)result.Add(row);
  }
  return result;
 }
 // The physical order of the four blocks is selected by the personality.
 static readonly string[] BlockOrder=("ABCD ABDC ACBD ACDB ADBC ADCB BACD BADC BCAD BCDA BDAC BDCA "+
                                     "CABD CADB CBAD CBDA CDAB CDBA DABC DACB DBAC DBCA DCAB DCBA").Split(' ');
 public static StarterTarget ReadParty(string hex){
  Pilot.Require(hex.Length==272,"队伍数据不完整。");
  byte[] raw=new byte[136];
  for(int i=0;i<raw.Length;i++)raw[i]=byte.Parse(hex.Substring(i*2,2),NumberStyles.HexNumber,CultureInfo.InvariantCulture);
  uint pid=BitConverter.ToUInt32(raw,0), key=BitConverter.ToUInt16(raw,6);
  ushort flags=BitConverter.ToUInt16(raw,4);
  Pilot.Require((flags & 4)==0,"队伍数据标记为损坏。");
  int sum=0;
  for(int i=8;i<136;i+=2){
   ushort word=BitConverter.ToUInt16(raw,i);
   key=Next(key);
   if((flags & 2)==0)word^=(ushort)(key>>16);
   sum+=word; raw[i]=(byte)word; raw[i+1]=(byte)(word>>8);
  }
  Pilot.Require((ushort)sum==BitConverter.ToUInt16(raw,6),"队伍宝可梦的校验和不一致。");
  string order=BlockOrder[((pid>>13)&31)%24];
  int growth=8+32*order.IndexOf('A'), attacks=8+32*order.IndexOf('B');
  // Sinnoh lists field moves in party move order. Count only those
  // displayed above Sweet Scent, not attacks that have no field entry.
  bool scent=false;int before=0;
  for(int i=0;i<4;i++){
   int move=BitConverter.ToUInt16(raw,attacks+2*i);
   if(move==230){scent=true;break;}
   switch(move){
    case 15:case 19:case 57:case 70:case 91:case 100:case 127:case 135:
    case 148:case 208:case 249:case 431:case 432:case 448:before++;break;
   }
  }
  return new StarterTarget{Raw=hex,Scent=scent,ScentExtra=before,StoredSex=(raw[attacks+24]>>1)&3,
    Level=Personal4.Level(BitConverter.ToUInt16(raw,growth),BitConverter.ToUInt32(raw,growth+8)),Cycles=raw[growth+12],Language=raw[growth+15],Item=BitConverter.ToUInt16(raw,growth+2),Ability=raw[growth+13],
    Egg=(BitConverter.ToUInt32(raw,attacks+16)&0x40000000u)!=0,Species=BitConverter.ToUInt16(raw,growth),Pid=pid,Form=raw[attacks+24]>>3,Fateful=(raw[attacks+24]&1)!=0,
    Tid=BitConverter.ToUInt16(raw,growth+4),Sid=BitConverter.ToUInt16(raw,growth+6),
    Ivs=BitConverter.ToUInt32(raw,attacks+16)&0x3FFFFFFFu};
 }
 public static int FindOffset(uint seed,StarterTarget received,int tid,int sid,int limit){
  for(int i=0;i<=limit;i++,seed=Next(seed))
   if(Predict(seed,i,tid,sid).Matches(received))return i;
  return -1;
 }
}
