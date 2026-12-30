using System;
using System.Linq;
using System.Collections.Generic;
sealed partial class MT {
 // MT19937 init_by_array for the two stored daycare words, low word first.
 static readonly uint[] NurseryStart=new MT(19650218u).pool;
 public MT(uint low,uint high):this(19650218){ResetEgg(low,high);}
 internal void ResetEgg(uint low,uint high){
   Array.Copy(NurseryStart,pool,624);k=0;
   int pos=1;
   for(int round=0;round<2;round++){
     uint factor=round==0?1664525u:1566083941u;
     for(int j=0;j<624-round;j++){
       uint p=pool[pos-1];
       uint add=round==1?unchecked((uint)-pos):((j&1)==0?low:unchecked(high+1));
       pool[pos]=unchecked((pool[pos]^((p^(p>>30))*factor))+add);
       if(++pos==624){pool[0]=pool[623];pos=1;}
     }
   }
   pool[0]=0x80000000;
 }
}
static partial class Nursery {
 // Incense keys indexed by the baby, mapping to the non-incense hatch species.
 static readonly Dictionary<int,int[]> Incense=new Dictionary<int,int[]>{
    {298,new[]{183,254}},{360,new[]{202,255}},{439,new[]{122,314}},{438,new[]{185,315}},
    {446,new[]{143,316}},{458,new[]{226,317}},{406,new[]{315,318}},{440,new[]{113,319}},{433,new[]{358,320}}
 };
 public static int Base(int id){return id==490?489:int.Parse(DB.Dex[id][9]);}
 public static IEnumerable<int> Hatches(){
    return Enumerable.Range(1,721).Where(n=>DB.Dex[n][7]!="15"&&n!=132).Select(Base).Concat(Incense.Values.Select(x=>x[0])).Distinct().OrderBy(x=>x);
 }
 public static bool NeedsIncense(int id){return Incense.ContainsKey(id);}
 static int[] order={0,1,2,4,5,3};
 public static Monster Predict(uint low,uint high,int species,uint owner,Monster male,Monster female,bool charm){
   return Predict(new MT(low,high),species,owner,male,female,charm);
 }
 internal static Monster Predict(MT mt,int species,uint owner,Monster male,Monster female,bool charm){
   // The two split families consume a sex draw even though each species
   // separately has a fixed sex. They share one slot, never two rolls.
   if(species==29||species==32)species=mt.Next()<0x80000000?32:29;
   if(species==313||species==314)species=mt.Next()<0x80000000?313:314;
   int ratio=int.Parse(DB.Dex[species][3]);
   int gender=ratio==255?2:ratio==0?0:ratio==254?1:MT.RollGender(mt.Next(),ratio);
   int nature=MT.Scale(mt.Next(),25);
   if(male.Item==229&&female.Item==229)nature=(mt.Next()<0x80000000?male:female).Nature;
   else if(male.Item==229||female.Item==229)nature=male.Item==229?male.Nature:female.Nature;
   int a=female.Species==132?male.Ability:female.Ability;
   int roll=MT.Scale(mt.Next(),100);
   int ability=a==0?(roll<80?0:1):a==1?(roll<20?0:1):(roll<20?0:roll<40?1:2);
   Monster[] slots=new Monster[6];
   int k=male.Item==280||female.Item==280?5:3;
   bool x=PowerIndex(male)>=0,y=PowerIndex(female)>=0;
   if(x||y){var parent=x&&(!y||mt.Next()<0x80000000)?male:female;slots[PowerIndex(parent)]=parent;k--;}
   while(k!=0){int j=MT.Scale(mt.Next(),6);if(slots[j]!=null)continue;slots[j]=mt.Next()<0x80000000?male:female;k--;}
   int[] iv=new int[6];
   for(int j=0;j<6;j++){int p=order[j];int raw=(int)(mt.Next()>>27);iv[p]=slots[j]==null?raw:slots[j].IV[p];}
   var m=new Monster{Species=species,IsEgg=true,Owner=owner,Gender=gender,Nature=nature,Ability=ability,IV=iv,EC=mt.Next()};
   int tries=(charm?2:0)+(male.Language!=female.Language?6:0);
   for(int j=0;j<tries;j++){m.PID=mt.Next();if(m.Shiny)break;}
   return m;
 }
 public static string Check(Save save,Route route,State live=null){
   if(save==null)return "请先导入在寄放屋附近保存的 main。";
   int n=route.Place=="对战度假地"?1:0;
   var d=live==null?null:live.NurseryInfo;
   int start=(save.Player.V<2?0x1b200:0x1bc00)+496*n+488;
   string top=route.Place+" · "+(d==null?"导入存档中的双亲":"本次读取的双亲")+"\r\n";
   var p=d==null?save.Parents[n,0]:d.First;
   var q=d==null?save.Parents[n,1]:d.Second;
   if(p==null||q==null)return top+"未读到两只亲本。放好双亲后，站到领蛋人正下方读取。";
   try{
      var pair=new Pair(p,q,save.HasCharm);
      string text=top+pair.Title+"\r\n"+p.Detail+"\r\n"+q.Detail+"\r\n\r\n";
      if(!pair.CanProduce(route.Number))return text+"寄放组合的子代是"+DB.Name(pair.Species)+"。请核对目标和携带的薰香。";
      if(!(d==null?save.Eggs[n]:d.Ready))return text+"此时没有待领蛋。点「读取当前位置」可自动走步等蛋。";
      uint low=d==null?BitConverter.ToUInt32(save.Bytes,start):d.Low;
      uint high=d==null?BitConverter.ToUInt32(save.Bytes,start+4):d.High;
      if((low|high)==0)return text+"待领蛋的种子为空。";
      var m=Predict(low,high,pair.Species,save.Player.Id,pair.Male,pair.Female,pair.Charm);
      return text+"当前蛋\r\n"+(pair.FixedPid?m.Detail:DB.Name(m.Species)+"   "+DB.Natures[m.Nature]+"   "+m.IvText+
          "\r\n领取时机决定 PID 和闪光，请读取当前位置。")+"\r\n蛋种子 "+high.ToString("X8")+low.ToString("X8")+"   EC "+m.EC.ToString("X8")+
          (pair.FixedPid&&!m.Shiny?"\r\n下一颗可以选帧，两颗都会保留，请留两个空位。":"");
   }catch(InvalidOperationException e){return top+e.Message;}
 }
}
