using System;
using System.Linq;

// An egg is never extrapolated until an actual pickup has reproduced the
// entire individual. BW draws inheritance on pickup. In B2/W2 it is already
// tied to the independent nursery seed; only the PID rolls use the field.
sealed class Breeding {
 internal int[] Origin=new int[6],Stats=new int[6];
 internal int Nature,Slot,Rolls,Delay;
 internal string Evidence;
 internal bool Sequel;
 internal int[] BaseIV;
 Mon[] pair;
 int[] labels;
 int stone,forced,forced2;
 bool ditto,hidden;
 int sexSpecies;
 struct Roll {
  internal ulong State;
  internal int Nature,Slot,Flags,Species;
  internal uint Pid;
  internal uint Next(){State=Gen5.Next(State);return (uint)(State>>32);}
  internal int Rand(int n){return (int)Gen5.Scale(Next(),(uint)n);}
  internal int Source(int i){return (Flags>>(2*i))&3;}
  internal void Put(int i,int parent){Flags|=(parent+1)<<(i*2);}
 }
 Roll fixedEgg;
 static int PowerItem(int item){return item==294?0:item>=289&&item<=293?item-288:-1;}
 // Six MT values starting seven draws after the current position. Apply the
 // twist lazily at the end of any block, including the initial index 624.
 internal static int[] InitialIV(string mt,int index){
  if(mt==null||mt.Length!=4992||index<0||index>624)return null;
  if(index+7<=624)return Gen5.FromMT(mt,index+7);
  var a=new uint[624];
  for(int j=0;j<624;j++)a[j]=Gen5.Hex(mt.Substring(j*8,8));
  int at=index+7-624;
  var result=new int[6];
  for(int i=0;i<6;i++){
   int j=at+i;uint v=(a[j]&0x80000000u)|(a[j+1]&0x7fffffffu);
   result[i]=Gen5.Temper(a[j+397]^(v>>1)^((v&1)!=0?0x9908b0dfu:0u));
  }
  return result;
 }
 internal static uint Whole(uint y){
  y^=y>>11;y^=(y<<7)&0x9d2c5680U;y^=(y<<15)&0xefc60000U;
  return y^(y>>18);
 }
 internal static ulong NextEgg(string mt,int index){
  if(mt==null||mt.Length!=4992||index<0||index>624)throw new System.IO.InvalidDataException("无法读取育成序列。");
  // The next nursery seed uses the two full-width MT draws immediately
  // following this pickup's thirteen ordinary draws. It is NOT a PID roll.
  ulong seed=0;
  for(int i=13;i<=14;i++){
   int j=index+i;
   Func<int,uint> word=k=>Gen5.Hex(mt.Substring(k*8,8));
   uint value;
   if(j<624)value=word(j);
   else{
    j-=624;
    uint u=(word(j)&0x80000000u)|(word(j+1)&0x7fffffffu);
    value=word(j+397)^(u>>1)^((u&1)!=0?0x9908b0dfu:0);
   }
   seed=(seed<<32)|Whole(value);
  }
  return seed;
 }
 internal Breeding Future(ulong seed,Mon sample){
  // Only used to prepare a queue. Capture on the real next egg must
  // independently confirm the parents, seed, timing and chosen individual.
  if(!Sequel)return this;
  var future=(Breeding)MemberwiseClone();
  future.Stats=new int[6];future.Origin=new int[6];
  future.fixedEgg=new Roll{State=seed,Species=sample.Species};
  future.Build(ref future.fixedEgg);
  for(int i=0;i<6;i++){
   int from=future.fixedEgg.Source(i);
   future.Origin[i]=labels[from];
   future.Stats[i]=from==0?future.fixedEgg.Rand(32):pair[from-1].IV[i];
  }
  future.Nature=future.fixedEgg.Nature;future.Slot=future.fixedEgg.Slot;
  return future;
 }
 internal bool Learn(Field f,Mon sample){return Learn(f,sample,null);}
 internal bool Learn(Field f,Mon sample,int[] mt){
  if(f==null||sample==null||!f.Ready||f.Mother==null||f.Father==null||!sample.Egg)return false;
  Sequel=f.Ver>=22;BaseIV=mt;
  if(!Sequel&&(mt==null||mt.Length!=6))return false;
  ulong nursery=Sequel?Convert.ToUInt64(f.EggSeed,16):0;
  if(Sequel&&(nursery==0||nursery==ulong.MaxValue))return false;
  var parents=new[]{f.Mother,f.Father};
  ditto=parents.Any(t=>t.Species==132);
  if(parents.All(t=>t.Species==132))return false;
  int mother=Array.FindIndex(parents,t=>t.Species!=132&&t.Gender==1);
  if(!ditto&&mother<0)return false;
  if(mother<0)mother=Array.FindIndex(parents,t=>t.Species==132);
  hidden=!ditto&&parents[mother].Hidden;
  Rolls=1+(f.Mother.Language!=f.Father.Language?5:0)+(f.Charm?2:0);
  sexSpecies=sample.Species==29||sample.Species==32?1:sample.Species==313||sample.Species==314?2:0;
  // Parent zero in the game is normally the male, not the first deposit.
  // In a Ditto pair require the physical pickup to confirm the mapping.
  for(int pass=0;pass<(ditto?2:1);pass++){
   int m=mother^pass;
   pair=new[]{parents[1-m],parents[m]};
   labels=new[]{0,2-m,1+m};
   stone=(pair[0].Item==229?1:0)+(pair[1].Item==229?2:0);
   forced=PowerItem(pair[0].Item);forced2=PowerItem(pair[1].Item);
   fixedEgg=new Roll{State=nursery,Species=sample.Species};
   if(Sequel){
    Build(ref fixedEgg);
    for(int j=0;j<6;j++){
     int s=fixedEgg.Source(j);
     Stats[j]=s==0?fixedEgg.Rand(32):pair[s-1].IV[j];
    }
    if(!Stats.SequenceEqual(sample.IV)||sample.Nature!=fixedEgg.Nature||sample.Slot!=fixedEgg.Slot)continue;
   }
   var start=f.Seed;
   for(int k=0;k<=32;k++,start=Gen5.Next(start)){
    Roll state=PID(sample.Species,start,f.ID);
    if(state.Pid!=sample.Pid)continue;
    var predicted=Individual(state,sample,f.ID,mt);
    if(!sample.Match(predicted))continue;
    for(int j=0;j<6;j++)Origin[j]=labels[state.Source(j)];
    Nature=state.Nature;Slot=state.Slot;Delay=k;Stats=predicted.IV;
    Evidence="遗传来源（HP / 攻 / 防 / 特攻 / 特防 / 速）  "+string.Join(" / ",Origin.Select(i=>new[]{"随机","甲","乙"}[i]));
    return true;
   }
  }
  return false;
 }
 void Build(ref Roll r){
  if(sexSpecies==1)r.Species=r.Rand(2)==1?32:29;
  if(sexSpecies==2)r.Species=r.Rand(2)==1?314:313;
  r.Nature=r.Rand(25);
  if(stone!=0&&(Sequel||r.Rand(2)!=0))r.Nature=pair[stone==3?r.Rand(2):stone-1].Nature;
  if(ditto){r.Next();r.Slot=r.Rand(2);}
  else{
   int chance=r.Rand(100);
   if(Sequel){
    int maternal=pair[1].Slot;
    r.Slot=maternal==2?(chance<20?0:chance<40?1:2):chance<(maternal==1?20:80)?0:1;
   }else r.Slot=hidden&&chance>=40?2:0;
  }
  int count=0;
  if(forced>=0||forced2>=0){
   int first=forced<0?1:forced2<0?0:r.Rand(2);
   r.Put(first==0?forced:forced2,first);count=1;
  }
  while(count<3){
   int j=r.Rand(6),p=r.Rand(2);
   if(r.Source(j)==0){r.Put(j,p);count++;}
  }
 }
 Roll PID(int species,ulong start,uint trainer){
  Roll r=Sequel?fixedEgg:new Roll{Species=species};
  r.State=start;
  r.Next();r.Next();
  if(!Sequel)Build(ref r);
  for(int i=0;i<Rolls;i++){
   uint raw=r.Next();
   r.Pid=Sequel?(raw&0xfffeffffu)|(r.Slot==1?65536u:0u):Gen5.Scale(raw,uint.MaxValue);
   if(Gen5.X(r.Pid,trainer)<8)break;
  }
  if(!Sequel&&r.Slot!=2)r.Slot=(int)((r.Pid>>16)&1);
  return r;
 }
 Mon Individual(Roll r,Mon sample,uint trainer,int[] mt){
  int[] iv=Stats;
  if(!Sequel){
   iv=new int[6];
   for(int j=0;j<6;j++){
    int from=r.Source(j);iv[j]=from==0?mt[j]:pair[from-1].IV[j];
   }
  }
  int ability=r.Species==sample.Species&&r.Slot==sample.Slot?sample.Ability:int.Parse(Gen5.Dex[r.Species][4+r.Slot]);
  return new Mon{Pid=r.Pid,Owner=trainer,Species=r.Species,Gender=Gen5.Gender(r.Species,r.Pid),
   Nature=r.Nature,Hidden=r.Slot==2,Egg=true,Form=sample.Form,IV=iv,Ability=ability,Level=sample.Level};
 }
 internal Mon Predict(Mon sample,uint trainer,ulong start,int[] mt=null,bool shiny=false){
  var r=PID(sample.Species,start,trainer);
  if(shiny&&Gen5.X(r.Pid,trainer)>=8)return null;
  return Individual(r,sample,trainer,mt??BaseIV);
 }
 internal bool Shiny(Mon sample,ulong start,uint id){return Gen5.X(PID(sample.Species,start,id).Pid,id)<8;}
}
