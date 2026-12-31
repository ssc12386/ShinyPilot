using System;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;
using System.Collections.Generic;

partial class Pilot {
 static NumericUpDown Limit(Control owner,int x,int y,int w,int v,int max){
  var a=new NumericUpDown{Maximum=max,Minimum=0,Value=v,Font=Skin.Font(11)};
  owner.Controls.Add(a);a.SetBounds(x,y,w,28);return a;
 }


 void DirtyEvent(object sender,EventArgs e){Changed();}
 void Changed(){
   if(syncing||building||selected==null)return;
   dirty=true;
   if(DirectTid)return;
   if(page==3&&!ready&&!busy&&v>=2&&!verifiedID.HasValue&&save==null)Status("表里 ID 仅在新游戏生成。");
   if(ready){idPages.Enabled=false;UpdateDetail();RefreshFixedPhase();Status("条件已修改，请点「重新筛选」。");}
 }
 void DisplayFilter(){
   syncing=true;
   try{
     range.Text=filter.Max.ToString();shiny.Checked=!selected.Locked&&filter.OnlyShiny;
     anyTid.Checked=filter.IgnoreTid;anySid.Checked=filter.IgnoreSid;
     if(!anyTid.Checked)tid.Text=filter.TID<0?"":filter.TID.ToString("D5");
     if(!anySid.Checked)sid.Text=filter.SID<0?"":filter.SID.ToString("D5");
     idHeader.Text=filter.TSV<0?"目标 ID":"目标 ID · "+filter.TSV.ToString("D4");
     dirty=false;
   }finally{syncing=false;}
 }
 static int Number(string s,int max,string field){
    int n;if(!int.TryParse(s.Trim(),System.Globalization.NumberStyles.None,null,out n)||n>max)
      throw new Exception(field+" 请输入 0 到 "+max+" 的整数。");
    return n;
 }
 // Scripted gifts can skip several RNG draws. Their locked traits will
 // never change on a reload. Leave the user's saved filters untouched.
 internal static string FixedTraitNote(Route r){
    if(r==null||r.Task!=1||r.Locked)return "";
    if(r.Number==352&&r.Place=="釜炎镇")return "釜炎镇的变隐龙固定为雌性。";
    if(!r.Gift)return "";
    switch(r.Number){
       case 131:return "赠送的拉普拉斯固定坦率，HP 31，其余五项 20，觉醒力量为格斗。";
       case 319:return "赠送的巨牙鲨固定为雌性，性格固执。";
       case 323:return "赠送的喷火驼固定为雌性，性格冷静。";
       case 351:return "赠送的飘浮泡泡固定为雌性，性格乐天，特攻 31。";
       case 374:return "赠送的铁哑铃无性别，防御和特防固定为 31。";
    }
    return "";
 }
 internal static void CheckFixedTraits(Route r,Filter f){
    var note=FixedTraitNote(r);if(note=="")return;
    bool possible=true;
    switch(r.Number){
       case 131:
         var fixedLapras=new Monster{Nature=6,Gender=f.Gender==1?1:0,IV=new[]{31,20,20,20,20,20}};
         possible=f.MatchesTraits(fixedLapras);break;
       case 374:possible=(f.Gender<0||f.Gender==2)&&f.High[2]>=31&&f.High[4]>=31;break;
       default:
         int nature=r.Number==319?3:r.Number==323?17:r.Number==351?9:-1;
         possible=(f.Gender<0||f.Gender==1)&&(nature<0||f.Natures.Count==0||f.Natures.Contains(nature))&&
            (r.Number!=351||f.High[3]>=31);break;
    }
    if(!possible)throw new InvalidOperationException(note+"\r\n当前条件无法命中。请在「筛选条件」中调整或清空条件，无需重启游戏。");
 }
 void ReadCriteria(){
    int max=DirectTid?filter.Max:Number(range.Text,page==3?int.MaxValue:300000,page==3&&v>=2?"最大重选次数":"最大推进");
    if(page==3){
      var f=new Filter{Min=filter.Min,Max=max,TSV=filter.TSV,IgnoreTid=anyTid.Checked,IgnoreSid=anySid.Checked,
         TID=HasTid?Number(tid.Text,65535,"表 ID"):-1,SID=HasSid?Number(sid.Text,65535,"里 ID"):-1};
      f.Validate(true);filter=f;
    }else{
      if(max<filter.Min)throw new Exception("最大推进不能小于筛选条件里的最小推进。");
      filter.Max=max;filter.OnlyShiny=shiny.Checked;filter.Validate();
      CheckFixedTraits(selected,filter);
    }
 }
 Label Caption(Control owner,string s,int x,int y,int w,int h,bool strong=false){
    var l=LabelOn(owner,10,strong);l.SetBounds(x,y,w,h);l.Text=s;return l;
 }
 void Settings(){
   if(busy||!ActionsOpen)return;
   if(page==3){
     using(var d=new IdConditions(filter,range.Text,anyTid.Checked?"":tid.Text,anySid.Checked?"":sid.Text,v<2))
        if(d.ShowDialog(this)==DialogResult.OK){filter=d.Result;DisplayFilter();RefreshRows();NameChanged();}
     return;
   }
   if(!selected.CanRead&&!selected.Locked)return;
   var f=filter;
   int top=Number(range.Text,300000,"搜索范围");
   var choices=LocatedScent?new[]{0}.Concat(LocalSpecies()).ToArray():WildList?new[]{0}.Concat(hunt.LocalWild).ToArray():null;
   var spec=new UnifiedFilterForm.Spec{
     OnlyShiny=!selected.Locked&&shiny.Checked,
     ShinyLocked=selected.Locked,
     MinAdvance=f.Min,
     MaxAdvance=top,
     ShowGender=true,
     GenderOptions=selected.Scent||selected.Calibrate||selected.Task==2?new[]{"不限","雄性 ♂","雌性 ♀","无性别"}:new[]{"不限","雄性 ♂","雌性 ♀"},
     GenderIndex=Math.Max(0,f.Gender+1),
     ShowAbility=false,
     ShowHiddenPower=true,
     HiddenPowerOptions=new[]{"不限"}.Concat(Filter.Types).ToArray(),
     HiddenPowerIndex=Math.Max(0,f.Type+1),
     ShowSpecies=choices!=null,
     SpeciesOptions=choices==null?new[]{"不限"}:choices.Select(i=>i==0?"全部种类":DB.Name(i)+((WildList?hunt.Measured(i):hunt.VerifiedSpecies.Contains(i))?"":"（未校准）")).ToArray(),
     SpeciesIndex=choices==null?0:Math.Max(0,Array.IndexOf(choices,WildList?hunt.Wanted:selected.Number))
   };
   for(int i=0;i<6;i++){spec.IvMin[i]=f.Low[i];spec.IvMax[i]=f.High[i];}
   foreach(int n in f.Natures)if(n>=0&&n<25)spec.Natures[n]=true;
   using(var d=new UnifiedFilterForm(spec,"筛选条件 · 第六世代")){
     if(d.ShowDialog(this)!=DialogResult.OK)return;
     var a=new Filter{
       Min=spec.MinAdvance,Max=Math.Min(300000,spec.MaxAdvance),
       OnlyShiny=!selected.Locked&&spec.OnlyShiny,
       Type=spec.HiddenPowerIndex-1,Gender=spec.GenderIndex-1,MinPerfect=f.MinPerfect
     };
     for(int i=0;i<6;i++){
       a.Modes[i]=0;a.Low[i]=spec.IvMin[i];a.High[i]=spec.IvMax[i];
     }
     for(int i=0;i<25;i++)if(spec.Natures[i])a.Natures.Add(i);
     int id=choices==null||spec.SpeciesIndex<0||spec.SpeciesIndex>=choices.Length?0:choices[spec.SpeciesIndex];
     a.Validate();CheckFixedTraits(selected,a);filter=a;DisplayFilter();
     if(WildList){hunt.Wanted=id;RefreshRows();if(id!=0&&selected.SeekSpecies&&!hunt.Measured(id)&&hunt.CanSample)AnotherWild();}
     else if(choices!=null)ApplySpecies(id);else RefreshRows();
   }
 }
}
