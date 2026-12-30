using System;
using System.Linq;

static class Personal4 {
 // Species growth groups agree across the three supplied Japanese games.
 const string groups="03333333330000003330000000000333333440044003330000000000005533333333333355333000000000000055333000000055000000055400000055000005555500000000005555555553333333333000044440550444400333344033334330000030400000030440035300005540045555000054000005455555555333333333300000000033333333005550022555111333224044345550055001232255220004443333311124400220011111103444454300033311154555555555555555533333333333300333333311110003300000004220043444000000430555533555500511555300500040003505040055555555555535";
 static int Growth(int group,int n){
  int cube=n*n*n;
  switch(group){
   case 1:return n<=50?cube*(100-n)/50:n<=68?cube*(150-n)/100:n<=98?cube*((1911-10*n)/3)/500:cube*(160-n)/100;
   case 2:return n<=15?cube*((n+1)/3+24)/50:n<=36?cube*(n+14)/50:cube*(n/2+32)/50;
   case 3:return 6*cube/5-15*n*n+100*n-140;
   case 4:return 4*cube/5;
   case 5:return 5*cube/4;
   default:return cube;
  }
 }
 public static int Level(int species,uint exp){
  if(species<1||species>=groups.Length)return 0;
  int low=1,high=100,group=groups[species]-'0';
  while(low<high){
   int n=(low+high+1)/2;
   if(Growth(group,n)<=exp)low=n;else high=n-1;
  }
  return low;
 }
 // Two types, common/rare item, gender threshold, two egg groups.
 static readonly byte[] data=Pilot.Resource("species4");
 public static bool HasType(int id,int type){int i=id*9;return data[i]==type||data[i+1]==type;}
 public static int Gender(int id){return data[id*9+6];}
 public static bool Compatible(int a,int b){
  int x=9*a+7,y=9*b+7;
  if(data[x]==15||data[y]==15)return false;
  if(a==132||b==132)return a!=b;
  return data[x]==data[y]||data[x]==data[y+1]||data[x+1]==data[y]||data[x+1]==data[y+1];
 }
 // Item IDs represented by the common and rare slots in species4.dat.
 static readonly string[] itemNames=ItemNames();
 static string[] ItemNames(){
  var names=new string[324];
  names[0]="无";names[33]="哞哞鲜奶";names[44]="圣灰";
  names[112]="白金宝珠";names[135]="金刚宝珠";names[136]="白玉宝珠";
  names[80]="日之石";names[81]="月之石";names[110]="浑圆之石";
  "小蘑菇 大蘑菇 珍珠 大珍珠 星星沙子 星星碎片 金珠 心之鳞片 甜甜蜜".Split(' ').CopyTo(names,86);
  "樱子果 零余果 桃桃果 莓莓果 利木果 苹野果 橙橙果 柿仔果 木子果 文柚果".Split(' ').CopyTo(names,149);
  "巧可果 千香果 烛木果 罗子果 番荔果 莲蒲果 通通果 腰木果 棱瓜果 福禄果 扁樱果 草蚕果 佛柑果 莓榴果 刺耳果 霹霹果 灯浆果".Split(' ').CopyTo(names,184);
  names[217]="先制之爪";names[221]="王者之证";names[222]="银粉";
  "深海之牙 深海鳞片 烟雾球 不变之石".Split(' ').CopyTo(names,226);
  names[231]="幸运蛋";
  "金属膜 吃剩的东西 龙之鳞片 电气球 柔软沙子 硬石头 奇迹种子".Split(' ').CopyTo(names,233);
  "神秘水滴 锐利鸟嘴 毒针 不融冰 咒术之符 弯曲的汤匙".Split(' ').CopyTo(names,243);
  names[250]="龙之牙";
  "吉利拳 金属粉 粗骨头 大葱".Split(' ').CopyTo(names,256);
  names[265]="广角镜";names[274]="速度粉";names[277]="节拍器";names[279]="后攻之尾";
  names[281]="黑色污泥";names[286]="紧缠钩爪";names[288]="附着针";names[295]="美丽空壳";
  names[296]="大根茎";names[322]="电力增幅器";names[323]="熔岩增幅器";
  return names;
 }
 public static string ItemName(int id){
  return id>=0&&id<itemNames.Length&&itemNames[id]!=null?itemNames[id]:"道具 #"+id;
 }
 public static int Item(int id,int roll,bool compound){
  int normal=BitConverter.ToUInt16(data,id*9+2),rare=BitConverter.ToUInt16(data,id*9+4);
  if(normal==rare)return normal;
  return roll<(compound?20:45)?0:roll<(compound?80:95)?normal:rare;
 }
}
static partial class Random4 {
 static int Roll(ref uint seed,int n,bool johto){int v=(int)Draw(ref seed);return johto?v%n:v/(65535/n+1);}
 public static StarterTarget Field(uint seed,int advance,int tid,int sid,int species,Area4 area,bool waterMode,int sync,bool johto,int lead,bool female){
  int slot=-1,level=0;bool noBite=false;
  if(area!=null){
   if(area.Rod>0){
    noBite=Roll(ref seed,100,johto)>=area.BiteRate(lead);
   }
   bool pull=(lead==9||lead==42)&&Roll(ref seed,2,johto)==0&&area.Favored.Length>0;
   slot=pull?area.Favored[(int)Draw(ref seed)%area.Favored.Length]:area.Slot(Roll(ref seed,area.Safari?10:100,johto),waterMode);
   species=area.Monsters[slot];level=area.Min[slot];
   if(waterMode&&!area.Safari)level+=(int)Draw(ref seed)%(1+area.Max[slot]-level);
   if((lead==46||lead==55||lead==72)&&Roll(ref seed,2,johto)!=0){
    level=area.Max[slot];
    if(!waterMode||area.Safari)for(int i=0;i<(area.Safari?10:12);i++)if(area.Monsters[i]==species)level=Math.Max(level,area.Max[i]);
   }
  }
  int threshold=Personal4.Gender(species);
  bool charm=lead==56&&threshold>0&&threshold<254&&Roll(ref seed,3,johto)!=0;
  uint pid=0,iv=0;
  int draws=area!=null&&area.Safari&&!charm?4:1;
  for(int trial=0;trial<draws;trial++){
   int nature=sync>=0&&Roll(ref seed,2,johto)==0?sync:Roll(ref seed,25,johto);
   if(charm)pid=(uint)((female?25*(1+threshold/25):0)+nature);
   else do{pid=Draw(ref seed)|(Draw(ref seed)<<16);}while(pid%25!=nature);
   iv=Iv(ref seed);
   if(draws>1){
    bool perfect=false;
    for(int part=0;part<6;part++)if(((iv>>(part*5))&31)==31){perfect=true;break;}
    if(perfect)break;
   }
  }
  var result=new StarterTarget{Advance=advance,Pid=pid,Species=species,Tid=tid,Sid=sid,Ivs=iv,NoBite=noBite,
    Item=area==null?0:Personal4.Item(species,(int)(Draw(ref seed)%100),lead==14),Level=level,Slot=slot};
  if(area!=null&&(species==201||species==422||species==423)){
   if(species==201){
    Pilot.Require(!string.IsNullOrEmpty(area.Letters),"未知图腾形态表无效。");
    char letter=area.Letters[(int)Draw(ref seed)%area.Letters.Length];
    result.Form=StarterTarget.Alphabet.IndexOf(letter);
   }else result.Form=species==422?area.ShellosForm:area.GastrodonForm;
   result.FormKnown=result.Form>=0;
  }
  return result;
 }
}
