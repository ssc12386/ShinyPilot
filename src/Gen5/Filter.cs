using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;

sealed class Filter {
 public int Flash,Gender,Ability,Form,Type,MinPower,MaxPower,From,To,TID,SID;
 public Filter Copy(){return (Filter)MemberwiseClone();}
 public bool IdPage;
 public HashSet<int> Natures,Species;
 public int[] Low,High;
 public static int Optional(string text,int max){
  if(string.IsNullOrWhiteSpace(text)||text=="不限")return -1;
  int i;Pilot.Require(int.TryParse(text,out i)&&i>=0&&i<=max,"请填 0 至 "+max+" 的整数，或留空。");return i;
 }
 public static HashSet<int> Lookup(string text){
  string q=text.Trim().ToLowerInvariant().Replace(" ","").TrimStart('#');
  if(q==""||q=="不限")return null;
  int n;
  if(int.TryParse(q,out n)&&n>=1&&n<=649)return new HashSet<int>{n};
  var a=new HashSet<int>();
  for(int i=1;i<=649;i++){
   var d=Gen5.Dex[i];
   if(d[0].Contains(q)||d[1].StartsWith(q)||d[2].StartsWith(q))a.Add(i);
  }
  Pilot.Require(a.Count!=0,"没有匹配的种类，请输入中文、拼音、首字母或 1 至 649 编号。");return a;
 }
 public bool Allow(Target t){
  if(t.Advance<From||t.Advance>To)return false;
  if(IdPage)return (TID<0||(t.Id&65535)==TID)&&(SID<0||(t.Id>>16)==SID);
  var m=t.P;if(m==null)return false;
  if(Flash>=1&&t.Shiny>=8||Flash==2&&t.Shiny!=0||Flash==3&&t.Shiny==0)return false;
  if(Species!=null&&!Species.Contains(m.Species)||Form>=0&&m.Form!=Form)return false;
  if(Natures.Count!=0&&!Natures.Contains(m.Nature)||Gender>=0&&m.Gender!=Gender)return false;
  if(Ability>=0&&(Ability<3?m.Slot!=Ability:m.Ability!=Ability-2))return false;
  return AcceptIV(m.IV);
 }
 // Hidden Power only uses two bits of each stat. Test one representative
 // of each reachable residue before starting a search across many clocks.
 internal bool PossibleSpread(){
  if(Type<0&&MinPower<=30&&MaxPower>=70)return true;
  int[] iv=new int[6];
  for(int code=0;code<4096;code++){
   bool valid=true;
   for(int i=0;i<6;i++){
    iv[i]=Low[i]+((code>>(i*2))&3);
    if(iv[i]>High[i]){valid=false;break;}
   }
   if(valid&&AcceptIV(iv))return true;
  }
  return false;
 }
 // Used only by the regular PID-based models, never by breeding or gifts
 // with a fixed ability. Consider both ordinary slots and all PID genders.
 internal bool PossibleEncounter(int species,int form,bool sequelWild){
  if(Species!=null&&!Species.Contains(species)||Form>=0&&Form!=form)return false;
  if(Gender>=0&&Gen5.Gender(species,0)!=Gender&&Gen5.Gender(species,255)!=Gender)return false;
  if(Ability==2)return false;
  if(Ability<3)return true;
  for(int slot=4;slot<=5;slot++){
   int ability=int.Parse(Gen5.Dex[species][slot]);
   if(sequelWild&&species==550&&form==1&&ability==120)ability=69;
   if(ability==Ability-2)return true;
  }
  return false;
 }
 internal bool AcceptIV(int[] iv){
  for(int i=0;i<6;i++)if(iv[i]<Low[i]||iv[i]>High[i])return false;
  int power=Gen5.Power(iv,1);
  return (Type<0||Gen5.Power(iv,0)==Type)&&power>=MinPower&&power<=MaxPower;
 }
}