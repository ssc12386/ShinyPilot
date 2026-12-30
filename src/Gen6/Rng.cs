using System;
using System.Linq;
using System.Collections.Generic;

sealed partial class MT {
 readonly uint[] pool;
 int k;
 public MT(uint seed){
   pool=new uint[624];pool[0]=seed;
   for(uint i=1;i<624;i++)pool[i]=unchecked((pool[i-1]^(pool[i-1]>>30))*1812433253+i);
 }
 public MT(State s){pool=(uint[])s.MT.Clone();k=s.Index%624;}
 public uint Next(){
   int right=(k+1)%624;
   uint bits=(pool[k]&0x80000000)|(pool[right]&0x7fffffff);
   uint x=pool[k]=pool[(k+397)%624]^(bits>>1)^((bits&1)==0?0:0x9908b0df);
   k=right;
   x^=x>>11;x^=(x<<7)&0x9d2c5680;x^=(x<<15)&0xefc60000;
   return x^(x>>18);
 }
 public uint[] Take(int n){var a=new uint[n];for(int i=0;i<n;i++)a[i]=Next();return a;}
 public static int Scale(uint x,int size){return (int)(((ulong)x*(uint)size)>>32);}
 // Variable-ratio Pokémon use a one-based draw. Fixed genders skip
 // this draw altogether. The callers handle those cases before advancing.
 internal static int RollGender(uint word,int threshold){
   return 1+Scale(word,252)<threshold?1:0;
 }
}
struct Tiny {
 uint a,b,c,d;
 public Tiny(uint[] state){a=state[0];b=state[1];c=state[2];d=state[3];}
 public Tiny(uint seed){
   unchecked{
     a=seed;
     b=0x8f7011ee^((a^(a>>30))*1812433253u+1);
     c=0xfc78ff1f^((b^(b>>30))*1812433253u+2);
     d=0x3793fdff^((c^(c>>30))*1812433253u+3);
     a^=(d^(d>>30))*1812433253u+4;
     b^=(a^(a>>30))*1812433253u+5;
     c^=(b^(b>>30))*1812433253u+6;
     d^=(c^(c>>30))*1812433253u+7;
   }
   Skip(8);
 }
 public void Skip(int count){for(int i=0;i<count;i++)Step();}
 [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
 void Step(){
   uint t=(a&0x7fffffff)^b^c;t^=t<<1;
   d^=(d>>1)^t;a=b;b=c;c=t^(d<<10);
   uint mask=unchecked(0u-(d&1));b^=mask&0x8f7011ee;c^=mask&0xfc78ff1f;
 }
 public uint Next(){
   Step();
   uint mix=unchecked(a+(c>>8));return d^mix^((mix&1)==1?0x3793fdffu:0);
 }
 public int Roll(int count){return MT.Scale(Next(),count);}
 public bool Same(uint[] state){return a==state[0]&&b==state[1]&&c==state[2]&&d==state[3];}
 public override string ToString(){return string.Join(" ",new[]{a,b,c,d}.Select(x=>x.ToString("X8")));}
}
class Filter {
 public bool IgnoreTid,IgnoreSid;
 public int Min=0,Max=300000,TID=-1,SID=-1,TSV=-1,Gender=-1,Type=-1,MinPerfect=0;
 public static readonly int[] DisplayOrder={0,1,2,4,5,3};
 public static readonly string[] Types={"格斗","飞行","毒","地面","岩石","虫","幽灵","钢","火","水","草","电","超能力","冰","龙","恶"};
 public HashSet<int> Natures=new HashSet<int>();
 public int[] Low=new int[6],High=Enumerable.Repeat(31,6).ToArray(),Modes=new int[6];
 public static int Hidden(Monster p){
    int bits=0;for(int i=0;i<6;i++)bits|=(p.IV[i]&1)<<i;
    return bits*15/63;
 }
 public void Validate(bool id=false){
   if(Min<0||Max<0||(!id&&Max>300000))throw new Exception("推进范围请输入 0 到 300000 的整数。");
   if(Max<Min)throw new Exception("最大推进不能小于筛选条件里的最小推进。");
   if(TID>=0&&SID>=0&&TSV>=0&&((TID^SID)>>4)!=TSV)throw new Exception("表 ID、里 ID 和 TSV 不匹配，请调整条件。");
   if(High.Count(t=>t==31)<MinPerfect)throw new Exception("个体值上限与要求的满值项数冲突。");
   if(Type<0)return;
   for(int mask=0;mask<64;mask++){
     if(mask*15/63!=Type)continue;
     bool possible=true;int maxV=0;
     for(int j=0;j<6;j++){
        int odd=(mask>>DisplayOrder[j])&1;
        if(Low[j]==High[j]&&(Low[j]&1)!=odd)possible=false;
        if(High[j]==31&&odd!=0)maxV++;
     }
     if(possible&&maxV>=MinPerfect)return;
   }
   throw new Exception("所选觉醒力量与个体值条件冲突。");
 }
 public bool OnlyShiny=true;
 public bool IdOK(uint id){return (TID<0||(id&65535)==TID)&&(SID<0||id>>16==SID)&&(TSV<0||(((id&65535)^(id>>16))>>4)==TSV);}
 public bool Matches(Monster p){
    return (!OnlyShiny||p.Shiny)&&MatchesTraits(p);
 }
 internal bool MatchesTraits(Monster p){
    if(Gender>=0&&p.Gender!=Gender||Natures.Count>0&&!Natures.Contains(p.Nature)||Type>=0&&Hidden(p)!=Type)return false;
    int perfect=0;
    for(int i=0;i<6;i++){
      int val=p.IV[DisplayOrder[i]];
      if(val<Low[i]||val>High[i])return false;
      if(val==31)perfect++;
    }
    return perfect>=MinPerfect;
 }
}
class Target {
 public ScentPoint Menu;
 internal EggChoice Egg;
 internal bool PendingPid{get{return Egg!=null&&Egg.SecondTiming&&!Egg.Resolved;}}
 public WildPath Path;
 public int Advance,Wait,Slot;
 public Monster P;
 public uint Id;
 public string Note;
 public string Label{get{return PendingPid?DB.Name(P.Species)+"  "+DB.Natures[P.Nature]+"  "+P.IvText+"  PID 待定位":P!=null?(Slot==0?"":"开战时"+Hunt.ScentSide(Slot)+"（序号 "+Slot+"）  ")+P.Detail:Note??("表 "+(Id&65535).ToString("D5")+"    里 "+(Id>>16).ToString("D5")+"    TSV "+(((Id&65535)^(Id>>16))>>4).ToString("D4"));}}
 public string Summary{get{return "+"+Advance+"    "+Label+(Path!=null?"    路线 "+Path.Index+" · 等待 "+Wait:"")+(Menu!=null?"    校准 "+(Menu.Index+1)+" · 菜单等待 "+Wait:"");}}
}
static class Search {
 public static Monster Starter(uint[] values,int n,int species,uint trainer){
   return new Monster{Species=species,EC=values[n],PID=values[n+1],Owner=trainer,
     IV=new[]{0,1,2,5,3,4}.Select(i=>(int)(values[n+2+i]>>27)).ToArray(),Ability=(int)(values[n+8]>>31),
     Nature=MT.Scale(values[n+9],25),Gender=MT.RollGender(values[n+10],31)};
 }
 public static bool Equal(Monster x,Monster y){
   return x!=null&&y!=null&&x.EC==y.EC&&x.PID==y.PID&&x.Species==y.Species&&x.Owner==y.Owner&&DB.Dex[x.Species][4+x.Ability]==DB.Dex[y.Species][4+y.Ability]&&x.IV.SequenceEqual(y.IV)&&x.Gender==y.Gender&&x.Nature==y.Nature;
 }
 public static IEnumerable<Target> Starters(State s,int species,int delay,Filter filter){
   uint[] all=new MT(s).Take(filter.Max+12);
   for(int n=delay;n<=filter.Max;n+=2){
     if(n<filter.Min||filter.OnlyShiny&&!Monster.IsShiny(all[n+1],s.Player.Id))continue;
     var m=Starter(all,n,species,s.Player.Id);
     if(filter.Matches(m))yield return new Target{Advance=n,Wait=n-delay,P=m,Id=s.Player.Id};
   }
 }
 // XY Poké Radar. Coordinates relative to the player. Geography must be checked manually.
 public static IEnumerable<Target> Radar(Tiny tiny,int party,int chain,bool music,Filter f){
   if(chain<1||party<1||party>6)throw new Exception("先完成首遇并确认队伍数量。");
   int[] rate={23,43,63,83};
   for(int n=0;n<=f.Max;n++,tiny.Next()){
     if(n<f.Min)continue;
     var t=tiny;for(int i=0;i<party*3;i++)t.Next();
     bool boost=t.Roll(100)>=50&&music;
     string shiny=null;
     for(int r=1;r<=4;r++){
       int side=t.Roll(4),offset=t.Roll(2*r+1)-r;
       if(t.Roll(100)>=rate[r-1])continue;
       t.Next();
       if(t.Roll(boost||chain>=40?100:8100-chain*200)!=0)continue;
       int x=side<2?offset:side==2?-r:r,y=side<2?(side==0?-r:r):offset;
       string where=(y==0?"":(y<0?"上":"下")+Math.Abs(y))+(x==0?"":(x<0?"左":"右")+Math.Abs(x));
       shiny=shiny==null?where:shiny+"、"+where;
     }
     if(shiny!=null)yield return new Target{Advance=n,Note="候选闪草 · "+shiny+"   请核对草地边界和实际闪光"};
   }
 }
}
