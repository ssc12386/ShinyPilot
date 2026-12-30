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
  using(var d=Popup("筛选条件",676,581)){
   var f=criteria;int top;
   if(!int.TryParse(range.Text,out top)||top<0||top>3000000)top=f.To;
   var head=Frame(d);head.SetBounds(12,12,652,158);
   Caption(head,"闪光类型",14,9,90,30,true);
   var shine=List(head,10);shine.Name="shineMode";shine.SetBounds(110,9,510,30);
   Fill(shine,new[]{"全部（含普通）","仅闪光","■ 仅方闪  ·  XOR 0","★ 仅星闪  ·  XOR 1–7"},ForceOrdinary?0:f.Flash);shine.Enabled=!ForceOrdinary;
   Caption(head,"种类",14,48,86,27);var query=Entry(head,speciesQuery);query.Font=Skin.Font(10);query.Name="speciesSearch";query.SetBounds(110,47,176,29);
   var names=new AutoCompleteStringCollection();names.AddRange(Enumerable.Range(1,649).Select(Gen5.Name).ToArray());
   if(System.Threading.Thread.CurrentThread.GetApartmentState()==System.Threading.ApartmentState.STA){query.AutoCompleteCustomSource=names;query.AutoCompleteMode=AutoCompleteMode.SuggestAppend;query.AutoCompleteSource=AutoCompleteSource.CustomSource;}
   string lookup="输入中文、拼音、首字母或图鉴编号，留空不限。";
   tips.SetToolTip(query,lookup);
   Caption(head,"性别",338,48,85,27);var gender=List(head,10);gender.SetBounds(437,45,183,31);
   Fill(gender,new[]{"任意","雄","雌","无性别"},f.Gender+1);
   Caption(head,"特性",14,85,85,27);var ability=List(head,10);ability.SetBounds(110,81,176,30);
   Fill(ability,new[]{"任意","第一槽","第二槽","隐藏特性"}.Concat(Gen5.Abilities.Skip(1)),f.Ability+1);
   Caption(head,"形态",338,85,85,27);var form=List(head,10);form.SetBounds(437,81,183,30);
   Fill(form,new[]{"任意","0 · 通常形态"}.Concat(Enumerable.Range(1,31).Select(i=>i.ToString())),f.Form+1);
   Caption(head,"最小推进",14,119,91,30,true);var min=Limit(head,110,121,176,f.From,3000000);min.Name="minAdvance";
   Caption(head,"最大推进",338,119,91,30,true);var max=Limit(head,437,121,183,top,3000000);max.Name="maxAdvance";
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
   var type=List(iv,10);type.Name="hiddenPowerType";type.SetBounds(110,128,176,30);Fill(type,new[]{"不限属性"}.Concat(Gen5.Types),f.Type+1);
   Caption(iv,"威力范围",338,129,90,30);
   var low=Limit(iv,437,129,75,f.MinPower,70);low.Minimum=30;low.Name="hiddenPowerMin";Caption(iv,"–",522,129,17,28);
   var high=Limit(iv,545,129,75,f.MaxPower,70);high.Minimum=30;high.Name="hiddenPowerMax";
   var natures=Frame(d);natures.SetBounds(12,367,652,145);
   Caption(natures,"性格可多选   ·   留空不限",14,4,308,30,true);
   var check=new CheckBox[25];
   for(int i=0;i<25;i++){
    var cb=check[i]=new CheckBox{Text=Gen5.Natures[i],Checked=f.Natures.Contains(i),Font=Skin.Font(10),Name="nature"+i};
    natures.Controls.Add(cb);cb.SetBounds(14+(i%7)*91,34+(i/7)*26,90,26);
   }
   var hint=Caption(d,"",136,518,348,51);hint.ForeColor=Skin.Muted;
   query.TextChanged+=(s,e)=>{
    try{var ids=Filter.Lookup(query.Text);hint.Text=ids==null?lookup:string.Join("、",ids.Take(4).Select(Gen5.Name))+(ids.Count>4?" 等 "+ids.Count+" 种":"");}
    catch{hint.Text="未找到种类，请检查名称或编号。";}
   };
   query.Enter+=(s,e)=>{if(query.Text=="")hint.Text=lookup;};
   var reset=Btn(d,"",()=>{
    foreach(var v in mode)v.SelectedIndex=0;foreach(var v in lo)v.Value=0;foreach(var v in hi)v.Value=31;
    foreach(var b in check)b.Checked=false;
    query.Clear();type.SelectedIndex=gender.SelectedIndex=ability.SelectedIndex=form.SelectedIndex=0;
    low.Value=30;high.Value=70;min.Value=0;max.Value=300000;shine.SelectedIndex=ForceOrdinary?0:1;hint.Text="";
   });
   reset.Text="清空条件";reset.SetBounds(14,525,115,40);
   var ok=Btn(d,"",()=>{
    var a=Initial();a.From=(int)min.Value;a.To=(int)max.Value;a.MinPower=(int)low.Value;a.MaxPower=(int)high.Value;
    Pilot.Require(a.From<=a.To&&a.MinPower<=a.MaxPower,"最小值不能大于最大值。");
    a.Flash=ForceOrdinary?criteria.Flash:shine.SelectedIndex;a.Type=type.SelectedIndex-1;a.Ability=ability.SelectedIndex-1;a.Gender=gender.SelectedIndex-1;
    a.Form=form.SelectedIndex-1;a.Species=Filter.Lookup(query.Text);
    for(int i=0;i<6;i++){
     int k=mode[i].SelectedIndex,l=(int)lo[i].Value;
     a.Low[i]=k==3?0:l;a.High[i]=k==0?(int)hi[i].Value:k==2?31:l;Pilot.Require(a.Low[i]<=a.High[i],"个体值下限不能超过上限。");
    }
    for(int i=0;i<25;i++)if(check[i].Checked)a.Natures.Add(i);
    ivMode=mode.Select(m=>m.SelectedIndex).ToArray();criteria=a;speciesQuery=query.Text;SyncFilters();d.Close();
    if(ready)Refilter();
   },true);
   ok.Text=ready?"重新筛选":"应用";ok.SetBounds(497,525,165,40);ok.Name="applyFilters";d.AcceptButton=ok;d.ShowDialog(this);
  }
 }
}
