using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

enum Kind { Starter, Gift, Fixed, Grass, Surf, Egg, Id, Generate, OldRod, GoodRod, SuperRod, Roamer, Delivery }

static class Dex {
 static readonly string[] names=new string[494];
 static readonly int[] rates=new int[494],parent=new int[494];
 static readonly Dictionary<int,int> areas=new Dictionary<int,int>();
 static Dex(){
  foreach(string line in Encoding.UTF8.GetString(Pilot.Resource("catalog")).Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries)){
   string[] a=line.Trim().Split(' ');int i=int.Parse(a[0]);
   if(a.Length==2)areas.Add(i,int.Parse(a[1]));
   else {names[i]=a[1];rates[i]=int.Parse(a[2]);parent[i]=int.Parse(a[3]);}
  }
 }
 public static string Name(int id){return id>0&&id<494?names[id]:"未知种类";}
 public static string Gender(int id,uint pid){
  if(id<1||id>493||rates[id]<0)return "—";
  return rates[id]==8||(pid&255)<rates[id]*32-1?"雌":"雄";
 }
 public static bool HasArea(int map){return areas.ContainsKey(map);}
 public static int Area(int map){
  int index;
  Pilot.Require(areas.TryGetValue(map,out index),"本地图没有支持的常规遭遇，请换到普通草丛或水面。");
  return index;
 }
 public static int Baby(StarterTarget a,StarterTarget b,uint originalPid){
  var mother=a.Species==132?b:b.Species==132?a:a.Gender=="雌"?a:b;
  int n=mother.Species;
  Pilot.Require(n>0&&n<494&&n!=132,"无法判断子代，请检查亲代。");
  while(parent[n]!=0)n=parent[n];
  if(n==490)n=489;
  if(n==29||n==32)n=(originalPid&0x8000)!=0?32:29;
  if(n==313||n==314)n=(originalPid&0x8000)!=0?313:314;
  // Babies that require an incense in Platinum.
  int[] babies={298,360,406,433,438,439,440,446,458};
  int[] adult={183,202,315,358,185,122,113,143,226};
  int[] incense={254,255,318,320,315,314,319,316,317};
  int i=Array.IndexOf(babies,n);
  return i>=0&&a.Item!=incense[i]&&b.Item!=incense[i]?adult[i]:n;
 }
}

// Read the ordinary encounter NARC via the NitroFS allocation table. No ROM data
// is bundled. Identify by structure and validate the complete table before use.
sealed class Area4 {
 public readonly int[] Monsters=new int[12],Min=new int[12],Max=new int[12];
 static readonly int[] land={20,40,50,60,70,80,85,90,94,98,99,100},water={60,90,95,99,100};
 static readonly int[] fineRod={40,80,95,99,100},johtoRod={40,70,85,95,100};
 public int Rod,Rate,ShellosForm,GastrodonForm,MarshSpecies;
 readonly int[] station=new int[4];
 public string Music;
 public void Radio(DateTime time){
  bool hoenn=time.DayOfWeek==DayOfWeek.Wednesday;
  Pilot.Require(HG&&Rod==0&&!Safari&&(hoenn||time.DayOfWeek==DayOfWeek.Thursday),"丰缘之声在周三播出，神奥之声在周四播出。请检查游戏时间。");
  int k=hoenn?0:2;
  Pilot.Require(station[k]>=1&&station[k]<=493&&station[k+1]>=1&&station[k+1]<=493,"此处没有对应的广播遭遇。");
  Monsters[2]=Monsters[3]=station[k];Monsters[4]=Monsters[5]=station[k+1];
  Music=hoenn?"丰缘之声":"神奥之声";
 }
 bool platinum;
 public int BiteRate(int lead){
  // Platinum evaluates the attraction multiplier without storing it.
  // Keep the underlying table rate intact for both prediction and display.
  int multiplier=!platinum&&(lead==21||lead==60)?2:1;
  return Math.Max(0,Math.Min(100,Rate*multiplier));
 }
 public void Marsh(string file,int map,string record){
  var parts=record.Split(' ');
  Pilot.Require(map>=504&&map<=509&&parts.Length==4&&parts[0]=="MARSH"&&(parts[1]=="1"||parts[1]=="0")&&(parts[2]=="1"||parts[2]=="0"),"未确认大湿地入场状态。");
  if(parts[1]=="0")return;
  int choice=(int)(Convert.ToUInt32(parts[3],16)>>(5*(map-504)))&31;
  int entry=parts[2]=="1"?9:10;
  // Platinum encdata_ex, read from this ROM rather than assuming today's species.
  using(var r=new BinaryReader(File.OpenRead(file))){
   long n=r.BaseStream.Length,fat=Word(r,72);
   Pilot.Require(fat>=512&&fat+143*8<=n&&Word(r,76)>=143*8,"大湿地资源目录无效。");
   long start=Word(r,fat+142*8),end=Word(r,fat+142*8+4);
   Pilot.Require(start+128<end&&end<=n&&Word(r,start)==0x4352414E&&Word(r,start+24)==12,"大湿地遭遇表版本不符。");
   long names=start+16+Word(r,start+20),data=names+Word(r,names+4);
   long pos=start+28+entry*8,offset=Word(r,pos);
   Pilot.Require(names<end&&Word(r,data)==0x46494D47&&Word(r,pos+4)==offset+128&&data+8+offset+128<=end,"每日遭遇数据损坏。");
   int id=(int)Word(r,data+8+offset+choice*4);
   Pilot.Require(id>=1&&id<=493,"未读到有效的每日种类。");
   Monsters[6]=Monsters[7]=MarshSpecies=id;
  }
 }
 public string Letters;
 public void Alph(int map,string state){
  int bits;
  Pilot.Require(state.StartsWith("ALPH ",StringComparison.Ordinal),"未能读取遗迹拼图。");
  Pilot.Require(int.TryParse(state.Substring(5),out bits)&&bits>=0&&bits<16,"遗迹拼图数据无效。");
  if(map==491){Letters="!?";return;}
  Pilot.Require(map==315||map==490||map==492,"请在遗迹的地下大厅读取。");
  string[] groups={"ABCDEFGHIJ","RSTUV","KLMNOPQ","WXYZ"};
  Letters="";
  for(int i=0;i<4;i++)if((bits&(1<<i))!=0)Letters+=groups[i];
  Pilot.Require(Letters.Length>0,"请先解开至少一块拼图，再到阿露福遗迹地下大厅读取。");
 }
 static readonly string[] sets={"ABCGHJKLMOPQSTUVWXYZ","F","R","I","N","E","D","!?"};
 public bool HG;
 public int[] Favored=new int[0];
 public int SafariArea=-1,SafariDays;
 public static readonly int[] WetParks={1,4,5,7,8};
 public bool Safari {get{return SafariArea>=0;}}
 public static readonly string[] Parks={"草原","花田","稀树草原","山顶","岩场","湿地","森林","沼泽","泥沼","荒地","山地","沙漠"};
 public static int Power(int type,int age){
  if(age>=250)return 7;
  int rest=age-(type-1)*10;
  return rest<10?1:rest<50?2:2+rest/50;
 }
 public static Area4 ReadPark(string path,int hour,bool surf,int rod,string marker){
  string[] a=marker.Split(' ');
  const string error="狩猎地带数据无效。请确认已入场，站在区域内再读取。";
  Pilot.Require(a.Length==7&&a[0]=="PARK",error);
  int no=int.Parse(a[1]),days=int.Parse(a[2]),objects=0;
  Pilot.Require(no>=0&&no<Parks.Length&&days>=0&&days<=255&&rod>=0&&rod<=3,error);
  Pilot.Require(!surf&&rod==0||Array.IndexOf(WetParks,no)>=0,"该区域没有可用的水面，请在可冲浪或钓鱼的区域读取。");
  int[] points=new int[5];
  for(int j=1;j<=4;j++){
   int count=int.Parse(a[j+2]);
   Pilot.Require(count>=0&&count<=30,error);
   objects+=count;points[j]=count*Power(j,days);
  }
  Pilot.Require(objects<=30,error);
  var area=new Area4{HG=true,Rod=rod,SafariArea=no,SafariDays=days,Rate=rod>0?25*rod:0};
  // The Safari NARC contains one complete 912-byte table per habitat.
  using(var r=new BinaryReader(File.OpenRead(path))){
   long n=r.BaseStream.Length,fat=Word(r,72);
   Pilot.Require(fat>=512&&fat+359*8<=n&&Word(r,76)>=359*8,error);
   long start=Word(r,fat+358*8),end=Word(r,fat+358*8+4);
   Pilot.Require(end<=n&&start+12*912<=end&&Word(r,start)==0x4352414E&&Word(r,start+24)==12,error);
   long names=start+16+Word(r,start+20),data=names+Word(r,names+4);
   long rec=start+28+8*no,offset=Word(r,rec);
   Pilot.Require(Word(r,rec+4)==offset+912&&data+8+offset+912<=end&&Word(r,data)==0x46494D47,error);
   r.BaseStream.Position=data+8+offset;
   byte[] b=r.ReadBytes(912);
   int part=rod>0?rod+1:surf?1:0;
   int table=new[]{8,288,456,608,760}[part],size=b[part];
   Pilot.Require(size==(part==0?10:part==1?3:2),error);
   int time=hour>=4&&hour<10?0:hour>=10&&hour<20?1:2;
   int special=table+120,rules=special+12*size;
   int next=0;
   for(int slot=0;slot<10;slot++){
    int pos=table+4*(time*10+slot);
    while(next<size){
     int index=next++,q=rules+4*index;
     Pilot.Require(b[q]<=4&&b[q+2]<=4,error);
     if(points[b[q]]<b[q+1]||points[b[q+2]]<b[q+3])continue;
     pos=special+4*(time*size+index);break;
    }
    int dex=BitConverter.ToUInt16(b,pos),level=BitConverter.ToUInt16(b,pos+2);
    Pilot.Require(dex>=1&&dex<=493&&level>=1&&level<=100,error);
    area.Monsters[slot]=dex;area.Min[slot]=area.Max[slot]=level;
   }
  }
  return area;
 }
 public int Slot(int roll,bool surf){if(Safari)return roll%10;var bounds=Rod>0?(HG?johtoRod:Rod==1?water:fineRod):surf?water:land;int i=0;while(roll>=bounds[i])i++;return i;}
 static uint Word(BinaryReader r,long p){r.BaseStream.Position=p;return r.ReadUInt32();}
 static byte[] Entry(string file,int index,Game4 game){
  bool johto=game!=null&&game.Johto;
  int entries=johto?142:183,stride=johto?196:424,skip=johto?(game.Version==Edition.SoulSilver?1:0):game==null||game.Version==Edition.Platinum?2:game.Version==Edition.Pearl?1:0;
  using(var r=new BinaryReader(File.OpenRead(file))){
   long n=r.BaseStream.Length,fat=Word(r,0x48),size=Word(r,0x4c);
   Pilot.Require(fat>=512&&size<=0x100000&&size%8==0&&fat+size<=n,"游戏文件目录损坏。");
   for(long f=fat;f<fat+size;f+=8){
    long start=Word(r,f),end=Word(r,f+4);
    if(end>n||end-start<entries*stride||end-start>0x30000||Word(r,start)!=0x4352414E)continue;
    long b=start+16;
    if(Word(r,b)!=0x46415442||Word(r,b+8)!=entries||Word(r,b+4)<12+entries*8)continue;
    long names=b+Word(r,b+4);
    if(names+8>end||Word(r,names)!=0x464E5442)continue;
    long data=names+Word(r,names+4);
    if(data+8>end||Word(r,data)!=0x46494D47)continue;
    long rec=b+12+8*index,off=Word(r,rec);
    if(Word(r,rec+4)!=off+stride||data+8+off+stride>end)continue;
    if(skip-->0)continue;
    r.BaseStream.Position=data+8+off;return r.ReadBytes(stride);
   }
  }
  throw new InvalidDataException("无法读取当前游戏的遭遇表，请检查游戏版本。");
 }
 // Indices in the two Johto encounter archives, keyed by map header.
 static readonly Dictionary<int,int> johtoMaps=new Dictionary<int,int>{
  {7,28},{9,111},{10,112},{11,113},{12,114},{13,115},{14,116},{15,117},{16,118},{17,119},
  {18,120},{19,121},{20,92},{21,122},{22,123},{23,124},{25,126},{26,127},{27,129},{28,130},
  {29,131},{30,103},{31,104},{32,105},{33,1},{34,3},{35,4},{36,8},{37,17},{38,21},
  {39,22},{40,25},{41,26},{42,38},{43,39},{44,52},{45,57},{46,59},{47,67},{48,68},
  {49,95},{50,96},{52,97},{54,98},{55,99},{56,100},{57,101},{60,0},{67,2},{73,5},
  {75,51},{77,40},{78,27},{88,58},{89,65},{90,85},{91,93},{92,94},{93,128},{94,41},
  {95,42},{96,23},{99,14},{106,133},{107,106},{108,108},{113,9},{117,20},{119,53},{120,60},
  {121,43},{122,86},{123,70},{124,110},{126,132},{145,139},{146,74},{147,137},{151,71},{152,102},
  {153,15},{154,16},{155,6},{156,7},{176,69},{177,18},{178,134},{179,135},{181,19},{217,29},
  {237,61},{238,62},{239,63},{242,44},{243,46},{250,54},{251,55},{252,56},{253,66},{279,82},
  {315,10},{332,30},{333,31},{334,32},{335,33},{336,34},{337,35},{338,36},{339,37},{341,84},
  {342,83},{357,91},{414,136},{422,125},{448,107},{449,72},{450,140},{451,141},{452,109},{453,75},
  {454,76},{455,77},{456,78},{459,89},{460,87},{461,88},{462,79},{463,80},{464,81},{486,48},
  {487,24},{490,11},{491,13},{492,12},{513,73}
 };
 static Area4 Johto(string path,Game4 game,int map,int hour,bool surf,int rod){
  int index;
  Pilot.Require(johtoMaps.TryGetValue(map,out index),"当前地图没有可用的普通草丛或冲浪遭遇表。");
  var d=Entry(path,index,game);
  int rate=d[rod>0?2+rod:surf?1:0];Pilot.Require(rate!=0,"当前地图没有这种遭遇，请检查所在位置。");
  var area=new Area4{Rod=rod,HG=true,Rate=rate};
  if(!surf)for(int n=0;n<4;n++)area.station[n]=BitConverter.ToUInt16(d,92+2*n);
  int period=hour>=4&&hour<10?0:hour>=10&&hour<20?1:2;
  for(int i=0;i<(surf?5:12);i++){
   int start=rod>0?128+20*(rod-1)+4*i:surf?100+4*i:20+period*24+i*2;
   area.Min[i]=surf?d[start]:d[8+i];area.Max[i]=surf?d[start+1]:d[8+i];
   area.Monsters[i]=BitConverter.ToUInt16(d,surf?start+2:start);
   Pilot.Require(area.Monsters[i]>=1&&area.Monsters[i]<=493&&area.Min[i]>0&&area.Min[i]<=area.Max[i]&&area.Max[i]<=100,"城都遭遇数据异常。");
  }
  return area;
 }
 public static Area4 Read(string path,int map,int hour,bool surf,Game4 game=null,int rod=0){
  if(rod>0)surf=true;
  if(game!=null&&game.Johto)return Johto(path,game,map,hour,surf,rod);
  var data=Entry(path,Dex.Area(map),game);var a=new Area4();int start=rod>0?292+(rod-1)*44:surf?204:0;
  int rate=BitConverter.ToInt32(data,start);a.Rod=rod;a.Rate=rate;
  a.platinum=game==null||game.Version==Edition.Platinum;
  a.ShellosForm=BitConverter.ToInt32(data,140)==0?0:1;
  a.GastrodonForm=BitConverter.ToInt32(data,144)==0?0:1;
  int group=BitConverter.ToInt32(data,160);
  if(group>=0&&group<=sets.Length)a.Letters=sets[Math.Max(0,group-1)];
  Pilot.Require(rate>0&&rate<=100,"该地图没有对应遭遇。请确认选择了陆地或冲浪。");
  for(int i=0;i<(surf?5:12);i++){
   int p=start+4+8*i;
   a.Max[i]=data[p];a.Min[i]=surf?data[p+1]:data[p];
   int id=BitConverter.ToInt32(data,p+4);
   if(!surf&&(i==2||i==3)&&(hour<4||hour>=10)){
    int overrideId=BitConverter.ToInt32(data,(hour>=10&&hour<20?108:116)+4*(i-2));
    if(overrideId!=0)id=overrideId;
   }
   Pilot.Require(id>=1&&id<=493&&a.Min[i]>=1&&a.Max[i]<=100&&a.Min[i]<=a.Max[i],"遭遇数据异常，已取消搜索。");
   a.Monsters[i]=id;
  }
  return a;
 }
}

sealed class Mt4 {
 readonly uint[] state=new uint[624];int cursor;
 public Mt4(string hex,int index){
  Pilot.Require(hex.Length==4992&&index>=0&&index<=624,"生蛋乱数状态无效。");
  for(int i=0;i<624;i++)state[i]=Convert.ToUInt32(hex.Substring(i*8,8),16);
  cursor=index;
 }
 public Mt4(uint seed){Reset(seed);}
 public void Reset(uint seed){
  state[0]=seed;for(uint i=1;i<624;i++)state[i]=Expand(state[i-1],i);cursor=624;
 }
 static uint Expand(uint x,uint i){return unchecked(1812433253u*(x^(x>>30))+i);}
 static uint Mix(uint left,uint right,uint far){
  uint y=(left&0x80000000u)|(right&0x7fffffffu);
  return far^(y>>1)^((y&1)!=0?0x9908b0dfu:0);
 }
 static uint Temper(uint v){
  v^=v>>11;v^=(v<<7)&0x9d2c5680u;v^=(v<<15)&0xefc60000u;return v^(v>>18);
 }
 public uint Next(){
  if(cursor==624){
   for(int i=0;i<624;i++)state[i]=Mix(state[i],state[(i+1)%624],state[(i+397)%624]);
   cursor=0;
  }
  return Temper(state[cursor++]);
 }
 public static uint First(uint seed){
  uint second=Expand(seed,1),far=second;
  for(uint i=2;i<=397;i++)far=Expand(far,i);
  return Temper(Mix(seed,second,far));
 }
 public static uint Id(uint seed){
  uint a=Expand(seed,1),b=Expand(a,2),c=b;
  for(uint i=3;i<=398;i++)c=Expand(c,i);
  return Temper(Mix(a,b,c));
 }
 public static uint Seed(DateTime time,uint delay){
  return unchecked((uint)((time.Month*time.Day+time.Minute+time.Second)<<24)+(uint)(time.Hour<<16)+(uint)(time.Year-2000)+delay);
 }
}

static partial class Random4 {
 static uint Draw(ref uint s){s=Starter.Next(s);return s>>16;}
 public static uint GiftIV(uint seed){return Iv(ref seed);}
 static uint Iv(ref uint s){return (Draw(ref s)&32767u)|((Draw(ref s)&32767u)<<15);}
 public static StarterTarget RedGyarados(uint seed,int advance,int tid,int sid){
  uint low=Draw(ref seed)&7,high=Draw(ref seed)&7;
  for(int bit=3;bit<16;bit++)low|=(Draw(ref seed)&1)<<bit;
  high|=(low^(uint)(tid^sid))&0xfff8u;
  return new StarterTarget{Advance=advance,Tid=tid,Sid=sid,Species=130,Pid=(high<<16)|low,Ivs=Iv(ref seed),Level=30};
 }
 public static StarterTarget MethodK(uint seed,int advance,int tid,int sid,int species,Area4 area,bool surf,int sync){
  int slot=-1,level=0;
  if(area!=null){
   slot=area.Slot((int)(Draw(ref seed)%100),surf);species=area.Monsters[slot];level=area.Min[slot];
   if(surf)level+=(int)Draw(ref seed)%(area.Max[slot]-level+1);
  }
  int nature=sync>=0&&(Draw(ref seed)&1)==0?sync:(int)(Draw(ref seed)%25);
  uint pid;
  do{pid=Draw(ref seed)|(Draw(ref seed)<<16);}while(pid%25!=nature);
  return new StarterTarget{Advance=advance,Tid=tid,Sid=sid,Species=species,Pid=pid,Ivs=Iv(ref seed),Slot=slot,Level=level};
 }
 public static StarterTarget MethodJ(uint seed,int advance,int tid,int sid,int species,Area4 area,bool surf,int sync){
  int slot=-1,level=0;
  if(area!=null){
   slot=area.Slot((int)Draw(ref seed)/656,surf);species=area.Monsters[slot];level=area.Min[slot];
   if(surf)level+=(int)Draw(ref seed)%(area.Max[slot]-level+1);
  }
  int nature=sync>=0&&Draw(ref seed)<32768?sync:(int)Draw(ref seed)/2622;
  uint pid;
  do {pid=Draw(ref seed)|(Draw(ref seed)<<16);}while(pid%25!=nature);
  return new StarterTarget{Advance=advance,Tid=tid,Sid=sid,Species=species,Pid=pid,Ivs=Iv(ref seed),Slot=slot,Level=level};
 }
 static readonly int[] last={1,3,4,5};
 public static uint Inherit(uint seed,uint parent1,uint parent2,bool johto=false){
  uint iv=Iv(ref seed);
  int i=(int)(Draw(ref seed)%6),j=(int)(Draw(ref seed)%5),k=(int)(Draw(ref seed)%4);
  if(johto){
   if(j>=i)j++;
   if(k>=Math.Min(i,j))k++;
   if(k>=Math.Max(i,j))k++;
  }else{j++;k=last[k];}
  iv=Insert(iv,i,(Draw(ref seed)&1)==0?parent1:parent2);
  iv=Insert(iv,j,(Draw(ref seed)&1)==0?parent1:parent2);
  return Insert(iv,k,(Draw(ref seed)&1)==0?parent1:parent2);
 }
 static uint Insert(uint iv,int stat,uint parent){uint mask=31u<<(stat*5);return (iv&~mask)|(parent&mask);}
 public static uint EggPid(uint pid,bool foreign,int tid,int sid){
  if(foreign)for(int i=0;i<4&&((uint)(tid^sid)^(pid>>16)^(pid&65535))>=8;i++)pid=unchecked(pid*0x6c078965u+1);
  return pid;
 }
}
// Primo's two pairs are a function of the visible trainer number. Read the
// numbered word bank and the five Japanese display orders from this ROM.
// The output contains only menu positions (category byte, zero-based item).
static class Primo4 {
 static void Check(bool ok){Pilot.Require(ok,"未能识别本日版的暗语词库，请确认是项目支持的心金或魂银。");}
 static uint U32(BinaryReader r,long address){r.BaseStream.Position=address;return r.ReadUInt32();}
 static byte[] MenuData(BinaryReader r){
  // Backwards LZ data. Validate both indices on every reference, including
  // overlapping copies and the uncompressed prefix.
  int offset=(int)U32(r,32),size=(int)U32(r,44);
  Check(offset>=512&&size>8&&size<=4194304&&(long)offset+size<=r.BaseStream.Length);
  r.BaseStream.Position=offset;
  var packed=r.ReadBytes(size);
  int footer=BitConverter.ToInt32(packed,size-8),extra=BitConverter.ToInt32(packed,size-4);
  int first=size-(footer&0xffffff),source=size-(footer>>24);
  Check(first>=0&&source>first&&source<=size-8&&extra>=0&&extra<=4194304);
  int dest=size+extra;
  var bytes=new byte[dest];
  Buffer.BlockCopy(packed,0,bytes,0,first);
  while(source>first){
   int mask=packed[--source];
   for(int bit=128;bit>0&&source>first;bit>>=1){
    if((mask&bit)==0){Check(dest>first);bytes[--dest]=packed[--source];continue;}
    source-=2;Check(source>=first);
    int pair=BitConverter.ToUInt16(packed,source);
    int length=(pair>>12)+3,stride=(pair&4095)+3;
    Check(dest-length>=first&&dest+stride<=bytes.Length);
    while(length-->0){dest--;bytes[dest]=bytes[dest+stride];}
   }
  }
  Check(dest==first);return bytes;
 }
 static void Category(byte[] data,int[] menu,int id,int size,int a,int b,int c){
  for(int start=0;start+2*size+2<=data.Length;start+=2){
   if(BitConverter.ToUInt16(data,start)!=a||BitConverter.ToUInt16(data,start+2)!=b||
      BitConverter.ToUInt16(data,start+4)!=c||BitConverter.ToUInt16(data,start+size*2)!=65535)continue;
   for(int i=0;i<size;i++){
    int word=BitConverter.ToUInt16(data,start+i*2);
    Check(word>=964&&word<menu.Length&&menu[word]==0);
    menu[word]=id*256+i;
   }
   return;
  }
  Check(false);
 }
 public static int[] Read(string file){
  using(var r=new BinaryReader(File.OpenRead(file))){
   var data=MenuData(r);
   int[] menu=new int[1440];
   Category(data,menu,4,138,1097,981,983);
   Category(data,menu,5,38,1106,1107,1108);
   Category(data,menu,6,38,1144,1145,1146);
   Category(data,menu,8,104,1289,1290,1291);
   Category(data,menu,9,47,1393,1394,1395);
   long fat=U32(r,72),n=r.BaseStream.Length;
   Check(fat>=512&&fat+341*8<=n&&U32(r,76)>=341*8);
   long start=U32(r,fat+340*8),end=U32(r,fat+340*8+4);
   Check(start+1456<end&&end<=n&&U32(r,start)==0x4352414e&&U32(r,start+24)==1);
   long names=start+16+U32(r,start+20);
   Check(names+8<end);
   long image=names+U32(r,names+4);
   Check(image+8<=end&&U32(r,image)==0x46494d47);
   long words=image+8+U32(r,start+28);
   Check(words+1440<=end&&image+8+U32(r,start+32)==words+1440);
   int[] order=new int[360];
   var used=new HashSet<int>();
   for(int i=0;i<order.Length;i++){
    int index=(int)U32(r,words+4*i);
    Check(index>=0&&index<menu.Length&&menu[index]!=0&&used.Add(index));
    order[i]=menu[index];
   }
   return order;
  }
 }
 public static string Buttons(int[] bank,int tid,int species){
  uint key=species==179?104u:species==194?105u:106u;
  uint hi=(uint)tid>>8,lo=(uint)tid&255;
  uint check=((key+hi)*lo)&255;
  int spin=(int)check&15;
  uint value=(key<<16)|((key^hi)<<8)|(key^lo);
  value=((value<<spin)|(value>>(24-spin)))&0xffffff;
  uint code=((value^((check>>4)*0x111111))<<8)|check;
  code=(code<<5)|(code>>27);
  var text=new StringBuilder();
  int pos=0;
  for(int i=24;i>=0;i-=8){
   pos=(pos+(int)(code>>i&255))%bank.Length;
   text.Append(bank[pos].ToString("X4"));
  }
  return text.ToString();
 }
}
