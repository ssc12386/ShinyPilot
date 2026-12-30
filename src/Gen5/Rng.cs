using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Globalization;

static class Gen5 {
 public static readonly string[] Natures="勤奋 怕寂寞 勇敢 固执 顽皮 大胆 坦率 悠闲 淘气 乐天 胆小 急躁 认真 爽朗 天真 内敛 慢吞吞 冷静 害羞 马虎 温和 温顺 自大 慎重 浮躁".Split();
 public static readonly string[] Types="格斗 飞行 毒 地面 岩石 虫 幽灵 钢 火 水 草 电 超能力 冰 龙 恶".Split();
 public static readonly string[][] Dex=Pilot.Lines("species.tsv").Select(x=>x.Split('\t')).ToArray();
 public static readonly string[] Abilities=Pilot.Lines("abilities.txt");
 public static readonly string[] Sex={"雄","雌","无性别"};
 public static uint Hex(string s){return Convert.ToUInt32(s,16);}
 public static ulong Next(ulong s){return unchecked(s*0x5D588B656C078965UL+0x269EC3UL);}
 public static ulong Jump(ulong s,int n){
  ulong m=0x5D588B656C078965UL,b=0x269EC3UL;
  unchecked{for(;n>0;n>>=1){if((n&1)!=0)s=s*m+b;b*=m+1;m*=m;}}return s;
 }
 public static int X(uint p,uint id){return (int)((p^(p>>16)^id^(id>>16))&65535);}
 public static uint Scale(uint r,uint n){return (uint)(((ulong)r*n)>>32);}
 public static uint Make(uint r,uint id,bool wild){
  uint p=r^65536;
  if(wild)p=(p&0x7fffffff)|((p^id^(id>>16))<<31);
  return p;
 }
 public static int Gender(int species,uint p){
  int g=int.Parse(Dex[species][3]);return g==255?2:g==254||(p&255)<g?1:0;
 }
 public static string Name(int n){return Dex[n][0];}
 public static int[] IV(uint u){return new[]{0,5,10,20,25,15}.Select(k=>(int)(u>>k)&31).ToArray();}
 public static int Power(int[] iv,int bit){
  int v=0;for(int i=0;i<6;i++)v|=((iv[i]>>bit)&1)<<(i==5?3:i>=3?i+1:i);
  return bit==0?v*15/63:30+v*40/63;
 }
 public static int Temper(uint y){
  y^=y>>11;y^=(y<<7)&0x9D2C5680;y^=(y<<15)&0xEFC60000;y^=y>>18;
  return (int)(y>>27);
 }
 public static int[] FromMT(string s,int index){return StepIV5(s,index,0);}
 internal static int[] StepIV5(string s,int index,int skip){
  var mt=new uint[624];
  for(int i=0;i<624;i++)mt[i]=Hex(s.Substring(i*8,8));
  int[] iv=new int[6];
  for(int i=-skip;i<6;i++){
   if(index==624){
    for(int j=0;j<624;j++){
     uint t=(mt[j]&0x80000000)|(mt[(j+1)%624]&0x7fffffff);
     mt[j]=mt[(j+397)%624]^(t>>1)^((t&1)==1?0x9908b0df:0);
    }index=0;
   }
   if(i>=0)iv[i]=Temper(mt[index]);
   index++;
  }
  return iv;
 }
 public static byte[] Bytes(string h){
  var b=new byte[h.Length/2];for(int i=0;i<b.Length;i++)b[i]=Convert.ToByte(h.Substring(i*2,2),16);return b;
 }
}
sealed class Mon {
 public uint Pid,Owner;
 public int Species,Nature,Gender,Ability,Form,Language,Item,Level,HatchCycles;
 public bool Hidden,Egg,HasChatter;
 public int[] IV;
 public int Slot{get{return Hidden?2:(int)((Pid>>16)&1);}}
 public string Summary{get{return Gen5.Name(Species)+" #"+Species+" · 形态 "+Form+" · "+Gen5.Sex[Gender]+" · "+Gen5.Natures[Nature]+" · "+Gen5.Abilities[Ability]+" · "+string.Join("/",IV);}}
 public bool Match(Mon b){return b!=null&&Pid==b.Pid&&Species==b.Species&&Nature==b.Nature&&Gender==b.Gender&&Ability==b.Ability&&Hidden==b.Hidden&&Form==b.Form&&Egg==b.Egg&&IV.SequenceEqual(b.IV)&&Owner==b.Owner;}
 static readonly string[] Order="0123 0132 0213 0312 0231 0321 1023 1032 2013 3012 2031 3021 1203 1302 2103 3102 2301 3201 1230 1320 2130 3120 2310 3210".Split();
 public bool SweetScent;
 internal bool CanSurf5;
 public static Mon Parse(string hex){
  if(hex=="-")return null;
  var b=Gen5.Bytes(hex);
  Pilot.Require((b.Length==136||b.Length==220),"个体长度错误。");
  uint pid=BitConverter.ToUInt32(b,0),sum=BitConverter.ToUInt16(b,6),s=sum;
  string order=Order[((pid>>13)&31)%24];int total=0;
  byte[] data=new byte[136];
  for(int i=0;i<64;i++){
   s=unchecked(s*0x41c64e6d+0x6073);
   int x=BitConverter.ToUInt16(b,8+2*i)^(int)(s>>16);
   total+=x;
   int k=8+32*order.IndexOf((char)('0'+i/16))+2*(i%16);
   data[k]=(byte)x;data[k+1]=(byte)(x>>8);
  }
  Pilot.Require((total&65535)==sum,"个体校验失败，可能仍在生成。");
  uint v=BitConverter.ToUInt32(data,56);
  var m=new Mon{Pid=pid,Species=BitConverter.ToUInt16(data,8),Owner=BitConverter.ToUInt32(data,12),Item=BitConverter.ToUInt16(data,10),
    IV=Gen5.IV(v),Nature=data[65],Form=data[64]>>3,Gender=(data[64]>>1)&3,Ability=data[21],Language=data[23],Hidden=(data[66]&1)!=0,Egg=(v&0x40000000)!=0};
  m.HatchCycles=m.Egg?data[20]:0;
  m.CanSurf5=!m.Egg&&Enumerable.Range(0,4).Any(i=>BitConverter.ToUInt16(data,40+2*i)==57);
  m.HasChatter=Enumerable.Range(0,4).Any(i=>BitConverter.ToUInt16(data,40+2*i)==448);
  m.SweetScent=Enumerable.Range(0,4).Any(i=>BitConverter.ToUInt16(data,40+2*i)==230);
  if(b.Length==220){
   uint v2=pid;for(int i=0;i<3;i++)v2=unchecked(v2*0x41c64e6d+0x6073);
   m.Level=(byte)(b[140]^(v2>>16));
  }
  Pilot.Require(m.Species>0&&m.Species<=649&&m.Nature<25&&m.Gender<3&&m.Ability>0&&m.Ability<Gen5.Abilities.Length,"读取的个体结构无效。");
  return m;
 }
 public static Mon Roamer(string hex,uint id){
  var d=Gen5.Bytes(hex);int n=BitConverter.ToUInt16(d,12);
  Pilot.Require((n==641||n==642)&&d[2]<25&&d[18]==1,"未读到有效游走记录。");
  return new Mon{Species=n,Gender=0,Owner=id,Pid=BitConverter.ToUInt32(d,8),Nature=d[2],IV=Gen5.IV(BitConverter.ToUInt32(d,4)),Ability=int.Parse(Gen5.Dex[n][4])};
 }
}
sealed class Field {
 internal Field ForClock(){return (Field)MemberwiseClone();}
 internal ulong BootSeed,LoadedSeed;
 // Only alternate boots use the Continue sample. The current position
 // must keep its own index and current IVs, including after a battle.
 internal int LoadedIndex=-1;
 internal int ClockIndex {get{return LoadedIndex>=0?LoadedIndex:Index;}}
 public ulong Seed;public uint ID;
 public int Count,Index,Map,X,Y,Ver,Lang;
 public int LiveMap=-1,LiveX=-1,LiveY=-1;
 public int RippleX=-1,RippleY=-1;
 public byte[] LiveEncounters;
 public string RippleDirection{
  get{
   if(LiveMap<=0||RippleX<0||RippleY<0)return null;
   int dx=RippleX-LiveX,dy=RippleY-LiveY;
   if(Math.Abs(dx)+Math.Abs(dy)!=1)return null;
   return dx<0?"left":dx>0?"right":dy<0?"up":"down";
  }
 }
 public bool Charm,Ready;
 public Mon Mother,Father;
 public int[] IV;
 public string EggSeed;
 internal readonly string StepSequence5;
 public Field(string data){
  var a=data.Split(' ');Seed=Convert.ToUInt64(a[0],16);ID=Gen5.Hex(a[1]);Count=int.Parse(a[2]);Index=int.Parse(a[3]);Charm=a[4]=="1";
  Map=int.Parse(a[5]);X=int.Parse(a[6]);Y=int.Parse(a[7]);StepSequence5=a[8];IV=Gen5.FromMT(StepSequence5,Index);
  Ready=(int.Parse(a[11])&1)==1;EggSeed=a[12];Ver=int.Parse(a[13]);Lang=int.Parse(a[14]);
  if(a.Length>=18){
   int map=int.Parse(a[15]),x=int.Parse(a[16]),y=int.Parse(a[17]);
   if(map>0&&map<1024&&x>=0&&y>=0&&x<4096&&y<4096){LiveMap=map;LiveX=x;LiveY=y;}
  }
  if(LiveMap>0&&a.Length>=20){
   int x=int.Parse(a[18]),y=int.Parse(a[19]);
   if(x>=0&&y>=0&&x<4096&&y<4096){RippleX=x;RippleY=y;}
  }
  if(LiveMap>0&&a.Length>=21&&a[20].Length==464)LiveEncounters=Gen5.Bytes(a[20]);
  if(a.Length>=23){
   ulong.TryParse(a[21],System.Globalization.NumberStyles.HexNumber,null,out BootSeed);
   ulong.TryParse(a[22],System.Globalization.NumberStyles.HexNumber,null,out LoadedSeed);
   int entered;
   if(a.Length>=24&&int.TryParse(a[23],out entered)&&entered>=0&&entered<=624)LoadedIndex=entered;
  }
  try{Mother=Mon.Parse(a[9]);Father=Mon.Parse(a[10]);}catch(InvalidDataException){Mother=Father=null;}
 }
 public string Describe(){return Seed.ToString("X16")+"   MT "+Index+"   护符"+(Charm?"有":"无");}
 public string Parents(Mon egg){
  Pilot.Require(Mother!=null&&Father!=null&&Ready,"没有读到完整双亲或待领蛋，请到培育屋外再读。");
  var l=new List<string>();
  for(int i=0;i<6;i++){
   string source=(Mother.IV[i]==egg.IV[i]?"甲":"")+(Father.IV[i]==egg.IV[i]?"乙":"");
   if(source!="")l.Add(new[]{"HP","攻击","防御","特攻","特防","速度"}[i]+source);
  }
  Pilot.Require(l.Count>=3,"少于三项可能遗传，停止预测。");
  return "亲代甲  "+Mother.Summary+"  语言 "+Mother.Language+"\r\n亲代乙  "+Father.Summary+"  语言 "+Father.Language+"\r\n"+(Mother.Language==Father.Language?"同语言":"国际孵化")+"，PID 最多 "+(1+(Charm?2:0)+(Mother.Language==Father.Language?0:5))+" 次。相同数值可能来自随机生成，可能遗传项为 "+string.Join("、",l)+"。"+(Ver>=22?"\r\n黑白２待领蛋状态 "+EggSeed:"");
 }
}
sealed class Target {
 public int Advance,Phase,Frames,Offset,Side;
 public bool RoamPlan,WildPlan;
 public int WildBase;
 public uint Id;
 public ulong Start;
 public Mon P,Other;
 public string Kind,Script,Note;
 public int Shiny{get{return P==null?-1:Gen5.X(P.Pid,Id);}}
 public string Flash{get{return Shiny<0?"—":Shiny==0?"方闪":Shiny<8?"星闪":"普通";}}
 public string[] Values(){
  return new[]{Advance.ToString(),Flash,P==null?"表里 ID":Gen5.Name(P.Species)+(P.Form>0?"·"+P.Form:""),P==null?"":Gen5.Natures[P.Nature],P==null?"":Gen5.Sex[P.Gender],P==null?"":Gen5.Abilities[P.Ability],P==null?"":string.Join("/",P.IV),P==null?"":Gen5.Types[Gen5.Power(P.IV,0)]+" "+Gen5.Power(P.IV,1),P==null?"":P.Pid.ToString("X8"),P==null?"":Shiny.ToString(),(Id&65535).ToString(),(Id>>16).ToString(),Start.ToString("X16")};
 }
 public string Details(){return string.Join("   ",Values())+"\r\n"+(P==null?"":P.Summary+"\r\n")+(Other==null?"":"同行个体  "+Other.Summary+"  PID "+Other.Pid.ToString("X8")+"\r\n")+Note+"\r\n按键  "+Script;}
 public static Target Read(Field f,string kind,string script,int n,int phase,string data,Route route=null,ulong? triggerSeed=null){
  var a=data.Split(' ');var t=new Target{Kind=kind,Script=script,Advance=n,Phase=phase,Start=Convert.ToUInt64(a[0],16),Frames=int.Parse(a[1]),Id=f.ID,Note="现场试跑，已回退。触发耗时 "+a[1]+" 帧。"};
  Pilot.Require(t.Start==Gen5.Jump(triggerSeed??f.Seed,n),"现场状态不匹配，停止。");
  if(kind=="ID"){t.Id=Gen5.Hex(a[2]);return t;}
  t.P=kind=="ROAM"?Mon.Roamer(a[2],t.Id):Mon.Parse(a[2]);
  if(a.Length>4)t.Other=Mon.Parse(a[4]);
  if(route!=null&&route.Original>=0){
   Pilot.Require(t.P.Owner==route.Original,"不符指定原训练家，已停止。");t.Id=t.P.Owner;
  }
  Pilot.Require(t.P.Owner==t.Id,"生成个体的原训练家与玩家不一致，无法可靠预测。");
  Pilot.Require((kind=="EGG"||kind=="GGEGG")==t.P.Egg,"请检查目标类型及领取位置。");
  if(route!=null&&route.Named)t.Note+="\r\n"+route.Name+(route.Starter?" · "+route.Level:"")+" · "+route.Badge;
  if(t.Kind=="EGG")t.Note+="\r\n"+f.Parents(t.P);
  return t;
 }
 bool SameMon(Mon expected,Mon actual){
  if(expected==null)return actual==null;
  if(!expected.Match(actual))return false;
  return !(WildPlan||Kind=="FOE"&&expected.Level>0)||expected.Level==actual.Level;
 }
 public bool Matches(Target b){
  return b!=null&&Id==b.Id&&SameMon(P,b.P)&&SameMon(Other,b.Other);
 }
 public Target Reverse(){var t=(Target)MemberwiseClone();t.P=Other;t.Other=P;t.Side=1;return t;}
}
