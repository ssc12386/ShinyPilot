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
   if(!selected.CanRead||selected.Locked)return;
   using(var d=new UI{Text="筛选条件",ClientSize=new Size(676,581),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,BackColor=Skin.Page}){
#if SIX_DESK
     d.MinimizeBox=false;d.ShowInTaskbar=false;d.StartPosition=FormStartPosition.CenterParent;
#endif
     var f=filter;var ivMode=f.Modes;int top=Number(range.Text,300000,"最大推进");
   var head=Frame(d);head.SetBounds(12,12,652,158);
   Caption(head,"闪光类型",14,9,90,30,true);
   var shine=List(head,10);shine.Name="shineMode";shine.SetBounds(110,9,176,30);

   Fill(shine,new[]{"全部（含普通）","仅闪光"},shiny.Checked?1:0);
   Caption(head,"满值项数",338,9,94,30,true);
   var perfect=List(head,10);perfect.Name="minPerfect";perfect.SetBounds(437,9,183,30);
   Fill(perfect,new[]{"不限","至少 1V","至少 2V","至少 3V","至少 4V","至少 5V","6V"},f.MinPerfect);
   Caption(head,"种类",14,48,86,27,true);
   var choices=LocatedScent?new[]{0}.Concat(LocalSpecies()).ToArray():WildList?new[]{0}.Concat(hunt.LocalWild).ToArray():null;
   Picker speciesBox=null;
   if(choices!=null){
     speciesBox=List(head,10);speciesBox.Name="scentSpecies";speciesBox.SetBounds(110,45,176,31);
     Fill(speciesBox,choices.Select(i=>i==0?"全部种类":DB.Name(i)+((WildList?hunt.Measured(i):hunt.VerifiedSpecies.Contains(i))?"":"（未校准）")),Math.Max(0,Array.IndexOf(choices,WildList?hunt.Wanted:selected.Number)));
   }else Caption(head,selected.Scent||selected.FromField||selected.Smash||selected.Berry||selected.WaterScent?(ready?DB.Name(hunt.Species):"请先读取当前位置"):selected.Title,110,47,176,29);
   Caption(head,"性别",338,48,85,27);var gender=List(head,10);gender.Name="gender";gender.SetBounds(437,45,183,31);
   Fill(gender,selected.Scent||selected.Calibrate||selected.Task==2?new[]{"任意","雄","雌","无性别"}:new[]{"任意","雄","雌"},f.Gender+1);
   if(speciesBox!=null){
     Action syncGender=()=>{
       int id=choices[speciesBox.SelectedIndex];
       int ratio=id==0?-1:int.Parse(DB.Dex[id][3]);
       int fixedGender=ratio==255?3:ratio==254?2:ratio==0?1:0;
       int keep=gender.Enabled?gender.SelectedIndex:0;
       gender.Enabled=fixedGender==0;
       Fill(gender,id==0||fixedGender==3?new[]{"任意","雄","雌","无性别"}:new[]{"任意","雄","雌"},fixedGender==0?keep:fixedGender);
     };
     syncGender();speciesBox.SelectedIndexChanged+=(s,e)=>syncGender();
   }
   Caption(head,"特性",14,85,85,27);Caption(head,selected.Task==2?"根据双亲推算":selected.Scent?"按群战结果显示":selected.Calibrate?"按实测结果显示":DB.Dex[selected.Number][4]+"（固定）",110,81,176,30);
   Caption(head,"形态",338,85,85,27);Caption(head,selected.Task==2?"以实际孵化为准":"通常形态",437,81,183,30);
   Caption(head,"最小推进",14,119,91,30,true);var min=Limit(head,110,121,176,f.Min,300000);min.Name="minAdvance";
   Caption(head,"最大推进",338,119,91,30,true);var max=Limit(head,437,121,183,top,300000);max.Name="maxAdvance";
   var iv=Frame(d);iv.SetBounds(12,180,652,177);
   Caption(iv,"个体值范围   ·   含上下限",14,6,610,30,true);
   var lo=new NumericUpDown[6];var hi=new NumericUpDown[6];var mode=new Picker[6];
   for(int i=0;i<6;i++){
    int j=i,x=14+(i%3)*213,y=48+i/3*39;
    Caption(iv,new[]{"HP","攻击","防御","特攻","特防","速度"}[i],x,y,36,27);
    mode[i]=List(iv,9,27);mode[i].SetBounds(x+36,y,57,27);mode[i].Name="ivMode"+i;
    Fill(mode[i],new[]{"区间","等于","至少","至多"},ivMode[i]);
    lo[i]=Limit(iv,x+96,y,46,ivMode[i]==3?f.High[i]:f.Low[i],31);
    Caption(iv,"–",x+142,y,13,27);
    hi[i]=Limit(iv,x+155,y,46,f.High[i],31);
    lo[i].Name="ivMin"+i;hi[i].Name="ivMax"+i;hi[i].Enabled=ivMode[i]==0;
    mode[i].SelectedIndexChanged+=(s,e)=>{hi[j].Enabled=mode[j].SelectedIndex==0;};
   }
   Caption(iv,"觉醒力量",14,129,92,30,true);
   var type=List(iv,10);type.Name="hiddenPowerType";type.SetBounds(110,128,176,30);Fill(type,new[]{"不限属性"}.Concat(Filter.Types),f.Type+1);

   Caption(iv,"威力",338,129,90,30);Caption(iv,"60（固定）",437,129,170,30);
   var natures=Frame(d);natures.SetBounds(12,367,652,145);
   Caption(natures,"性格可多选   ·   留空不限",14,4,308,30,true);
   var check=new CheckBox[25];
   for(int i=0;i<25;i++){
    var cb=check[i]=new CheckBox{Text=DB.Natures[i],Checked=f.Natures.Contains(i),Font=Skin.Font(10),Name="nature"+i};
    natures.Controls.Add(cb);cb.SetBounds(14+(i%7)*91,34+(i/7)*26,90,26);
   }

   var note=Caption(d,"六代闪光判定为 XOR 0–15。",136,518,348,51);note.ForeColor=Skin.Muted;
   string fixedTraits=FixedTraitNote(selected);if(fixedTraits.Length!=0)note.Text=fixedTraits;
   if(speciesBox!=null){
     Action explain=()=>{
       if(WildList){
          int species=choices[speciesBox.SelectedIndex];
          note.Text=species!=0&&!hunt.Measured(species)?selected.SeekSpecies?"应用后从当前读取点自动试测，遇到闪光即停。":"尚未实测到此种类。应用后可继续试测。":"仅列出已核实路线，游戏保持暂停。";
          return;
       }
       var zone=ScentMap.LocationHint(v,hunt.ScentPlace,choices[speciesBox.SelectedIndex]);
       note.Text=ScentMap.Short(hunt.ScentPlace)+" · "+(zone.Length>0?zone:"仅筛选目标表，游戏保持暂停。");
     };
     explain();speciesBox.SelectedIndexChanged+=(s,e)=>explain();
   }
   var reset=Btn(d,"",()=>{
     foreach(var v in mode)v.SelectedIndex=0;foreach(var v in lo)v.Value=0;foreach(var v in hi)v.Value=31;
     foreach(var b in check)b.Checked=false;
     if(speciesBox!=null)speciesBox.SelectedIndex=0;
     type.SelectedIndex=perfect.SelectedIndex=0;if(gender.Enabled)gender.SelectedIndex=0;
     min.Value=0;max.Value=300000;shine.SelectedIndex=1;
   });
   reset.Text="清空条件";reset.SetBounds(14,525,115,40);
   var ok=Btn(d,"",()=>{
     var a=new Filter{Min=(int)min.Value,Max=(int)max.Value,OnlyShiny=shine.SelectedIndex==1,Type=type.SelectedIndex-1,Gender=gender.Enabled?gender.SelectedIndex-1:-1,MinPerfect=perfect.SelectedIndex};
     for(int i=0;i<6;i++){
       int k=mode[i].SelectedIndex,l=(int)lo[i].Value;
       a.Modes[i]=k;a.Low[i]=k==3?0:l;a.High[i]=k==0?(int)hi[i].Value:k==2?31:l;
       if(a.Low[i]>a.High[i])throw new Exception("个体值下限不能超过上限。");
     }
     for(int i=0;i<25;i++)if(check[i].Checked)a.Natures.Add(i);
     int id=speciesBox==null?0:choices[speciesBox.SelectedIndex];
     a.Validate();CheckFixedTraits(selected,a);filter=a;DisplayFilter();d.Close();
     if(WildList){hunt.Wanted=id;RefreshRows();if(id!=0&&selected.SeekSpecies&&!hunt.Measured(id)&&hunt.CanSample)AnotherWild();}
     else if(choices!=null)ApplySpecies(id);else RefreshRows();
   },true);
   ok.Text="应用";ok.SetBounds(497,525,165,40);ok.Name="applyFilters";d.AcceptButton=ok;d.ShowDialog(this);
   }
 }
}
