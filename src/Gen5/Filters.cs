using System;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;
using System.Collections.Generic;

partial class Window {
 static NumericUpDown Limit(Control owner,int x,int y,int w,int v,int max){
  var a=new NumericUpDown{Maximum=max,Minimum=0,Value=v,Font=Skin.Font(11)};
  owner.Controls.Add(a);a.SetBounds(x,y,w,28);return a;
 }

 static Filter Initial(){
  return new Filter{Flash=1,From=0,To=300000,Form=-1,Gender=-1,Ability=-1,Type=-1,MinPower=30,MaxPower=70,
   TID=-1,SID=-1,Natures=new HashSet<int>(),Low=new int[6],High=Enumerable.Repeat(31,6).ToArray()};
 }
 Filter criteria=Initial();
 string speciesQuery="";
 int[] ivMode=new int[6];
 Filter Criteria(){
  int max;Pilot.Require(int.TryParse(range.Text,out max)&&max>=0&&max<=3000000,"最大推进请输入 0 到 3000000 的整数。");
  if(page==3){
   var id=Initial();id.IdPage=true;id.To=max;
   if(!anyTid.Checked){id.TID=Filter.Optional(tid.Text,65535);Pilot.Require(id.TID>=0,"请填写表 ID 或勾选不限。");}
   if(!anySid.Checked){id.SID=Filter.Optional(sid.Text,65535);Pilot.Require(id.SID>=0,"请填写里 ID 或勾选不限。");}
   return id;
  }
  Pilot.Require(max>=criteria.From,"最大推进不能小于筛选条件里的最小推进。");criteria.To=max;if(ForceOrdinary){var f=criteria.Copy();f.Flash=0;return f;}return criteria;
 }
 void ResetFilters(){
  criteria=Initial();speciesQuery="";ivMode=new int[6];SyncFilters();
 }
 void SyncFilters(){
  filling=true;
  range.Text=criteria.To.ToString();shiny.Checked=criteria.Flash!=0;
  shiny.Text=criteria.Flash==2?" 仅方闪":criteria.Flash==3?" 仅星闪":" 仅闪光";filling=false;SyncTarget();
 }
 void MoreFilters(){
  if(page==3||busy)return;
  var f=criteria;int top;
  if(!int.TryParse(range.Text,out top)||top<0||top>3000000)top=f.To;
  var abilityNames=new[]{"任意","第一槽","第二槽","隐藏特性"}.Concat(Gen5.Abilities.Skip(1)).ToArray();
  var spec=new UnifiedFilterForm.Spec{
   OnlyShiny=!ForceOrdinary&&f.Flash!=0,
   ShinyLocked=ForceOrdinary,
   ShowShinyMode=true,
   ShinyMode=ForceOrdinary?0:f.Flash,
   MinAdvance=f.From,
   MaxAdvance=top,
   ShowSpecies=false,
   ShowGender=true,
   GenderOptions=new[]{"不限","雄性 ♂","雌性 ♀","无性别"},
   GenderIndex=Math.Max(0,f.Gender+1),
   ShowAbility=true,
   AbilityOptions=abilityNames,
   AbilityIndex=Math.Max(0,f.Ability+1),
   ShowHiddenPower=true,
   HiddenPowerOptions=new[]{"不限"}.Concat(Gen5.Types).ToArray(),
   HiddenPowerIndex=Math.Max(0,f.Type+1)
  };
  for(int i=0;i<6;i++){spec.IvMin[i]=f.Low[i];spec.IvMax[i]=f.High[i];}
  foreach(int n in f.Natures)if(n>=0&&n<25)spec.Natures[n]=true;
  using(var d=new UnifiedFilterForm(spec,"筛选条件 · 第五世代")){
   if(d.ShowDialog(this)!=DialogResult.OK)return;
   var a=Initial();
   a.From=spec.MinAdvance;a.To=spec.MaxAdvance;
   a.MinPower=f.MinPower;a.MaxPower=f.MaxPower;
   a.Flash=ForceOrdinary?0:(spec.OnlyShiny?(spec.ShinyMode==0?1:spec.ShinyMode):0);
   a.Type=spec.HiddenPowerIndex-1;
   a.Ability=spec.AbilityIndex-1;
   a.Gender=spec.GenderIndex-1;
   a.Form=f.Form;a.Species=f.Species;
   for(int i=0;i<6;i++){a.Low[i]=spec.IvMin[i];a.High[i]=spec.IvMax[i];}
   for(int i=0;i<25;i++)if(spec.Natures[i])a.Natures.Add(i);
   criteria=a;SyncFilters();
   if(ready)Refilter();
  }
 }
}
