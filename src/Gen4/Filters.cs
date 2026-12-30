using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Drawing;
using System.Text;

static class DisplayDex {
 static readonly string[][] labels=Encoding.UTF8.GetString(Pilot.Resource("labels.txt")).TrimEnd().Split('\n').Select(s=>s.TrimEnd().Split('|')).ToArray();
 static readonly string[] natures="Hardy Lonely Brave Adamant Naughty Bold Docile Relaxed Impish Lax Timid Hasty Serious Jolly Naive Modest Mild Quiet Bashful Rash Calm Gentle Sassy Careful Quirky".Split(' ');
 static readonly int[] first=Enumerable.Range(0,494).Select(i=>i==0?0:int.Parse(labels[123+i][1])).ToArray();
 static readonly int[] second=Enumerable.Range(0,494).Select(i=>i==0?0:int.Parse(labels[123+i][2])).ToArray();
 public static int Ability(StarterTarget t){if(t.Ability>0)return t.Ability;if(t.Species==487&&t.Form==1)return 26;return (t.Pid&1)!=0&&second[t.Species]>0?second[t.Species]:first[t.Species];}
 public static IEnumerable<int> Available(int n){yield return first[n];if(second[n]!=0)yield return second[n];}
 public static string AbilityName(int a,bool en){return labels[a][en?1:0];}
 public static string Name(int n,bool en){return en&&n>0&&n<=493?labels[123+n][0]:Dex.Name(n);}
 public static string Nature(int index,bool en){return en?natures[index]:Starter.Natures[index];}
}

partial class Window {
 readonly Picker[] rules=new Picker[6];
 readonly StatBox[] values=new StatBox[6];
 readonly Label[] stats=new Label[6];
 readonly int[] fieldOrder={0,1,2,4,5,3};
 readonly string[] statNames={"HP","攻击","防御","特攻","特防","速度"},shortNames={"HP","Atk","Def","SpA","SpD","Spe"};
 Picker gender,ability,species;
 Label genderLabel,abilityLabel,speciesLabel,leftTitle;
 Panel left,ivTop,ivEnd;
 Card card;
 ActionButton ivToggle,clearIV,guide;
 bool unfolded=true,filling;
 int[] abilityKeys={0},speciesKeys={0};
 int abilityId{get{return ability.SelectedIndex>0?abilityKeys[ability.SelectedIndex]:0;}}
 int speciesId{get{return species.SelectedIndex>0?speciesKeys[species.SelectedIndex]:0;}}
 void ScrollFilters(int d){
  if(left.VerticalScroll.Visible)left.AutoScrollPosition=new Point(0,Math.Max(0,-left.AutoScrollPosition.Y-48*Math.Sign(d)));
 }
 void BuildFilters(){
  left=Box(this,Skin.Page);left.AutoScroll=true;
  card=Frame(left);leftTitle=LabelOn(card,13,true);
  choiceTitle=LabelOn(card);choice=List(card);
  choice.DropDownWidth=292;
  choice.SelectedIndexChanged+=(s,e)=>{
   if(busy||filling||page>1||choice.SelectedIndex<0)return;
#if GEN345
   if(page==0){choices[0]=choice.SelectedIndex;WildMethodChanged();return;}
   ClearTaskFilters();
#endif
   choices[page]=choice.SelectedIndex;ResetValues();SetAvailable(false);PaintMethod();Arrange();Sync();
  };
  guide=Btn(card,"📋",Guide);guide.ForeColor=Skin.Blue;guide.LeftAligned=true;
  shiny=new CheckBox{Checked=true,Font=Skin.Font(11),ForeColor=Skin.Ink,BackColor=Color.White};card.Controls.Add(shiny);
  shiny.Click+=(s,e)=>{
   if(!busy&&page!=3&&position!=null&&p.Live){
    try{Search(false);}catch(Exception ex){Note(ex.Message,true);}
   }
  };
  rangeLabel=LabelOn(card);range=Entry(card,"300000");
  natureLabel=LabelOn(card);nature=List(card);genderLabel=LabelOn(card);gender=List(card);
  abilityLabel=LabelOn(card);ability=List(card);speciesLabel=LabelOn(card);species=List(card);
#if GEN345
  species.SelectionChangeCommitted+=(s,e)=>{if(!filling)TryAction(ChooseLocal4);};
#endif
  species.SelectedIndexChanged+=(s,e)=>{if(!filling)SetAbilities(abilityId);};
  ivTop=Box(card,Skin.Line);ivEnd=Box(card,Skin.Line);
  ivToggle=Btn(card,"▾",()=>{unfolded=!unfolded;LayoutFilters();});ivToggle.LeftAligned=true;
  for(int i=0;i<6;i++){
   stats[i]=LabelOn(card,10);stats[i].ForeColor=Skin.C(0x374151);
   rules[i]=List(card,9,29);
   var v=new StatBox{Maximum=31,Minimum=0,Value=31,Font=new Font("Consolas",11),BorderStyle=BorderStyle.FixedSingle,ForeColor=Skin.Ink,ScrollFilter=ScrollFilters};
   card.Controls.Add(v);values[i]=v;
  }
  clearIV=Btn(card,"",()=>{foreach(var c in rules)c.SelectedIndex=0;ivCount.SelectedIndex=0;});
  clearIV.BackColor=Skin.Head;clearIV.Font=Skin.Font(9);
  filter=Btn(card,"🔍",()=>Search(false));filter.ForeColor=Skin.Blue;
  ivCount=List(null);
  foreach(var b in card.Controls.OfType<Picker>())b.ScrollFilter=ScrollFilters;
 }
 void LayoutFilters(){
  if(page==3)return;
  int height=left.ClientSize.Height,old=-left.AutoScrollPosition.Y;
  left.SuspendLayout();card.SuspendLayout();
  int y=page==1?123:86;
  int sep=y+199+(page==0?40:0);
  int end=sep+(unfolded?177:42);
  int w=end+68>height?357:370;
  left.Width=w+(end+68>height?SystemInformation.VerticalScrollBarWidth:0);
  int x=en?159:140,cw=w-x-17;
  left.AutoScrollPosition=Point.Empty;
  card.SetBounds(0,0,w,end+68);
  leftTitle.SetBounds(17,13,270,30);
  choice.Visible=choiceTitle.Visible=page==1;
  choiceTitle.SetBounds(17,57,x-17,32);choice.SetBounds(x,57,cw,32);
  guide.Visible=true;
  guide.SetBounds(page==1?x:17,page==1?91:53,page==1?cw:w-34,26);
  guide.Font=Skin.Font(page==1?9:10,page==2);guide.Symbol=page==1?"📋":"";
  guide.Text=page==1?T("定点站位图与刷法","Positions & how-to"):page==0?T("查看草丛和水面站位图","Land and water positions"):T("查看孵蛋站位图与刷法","Breeding guide & positions");
  shiny.SetBounds(22,y,258,31);
  rangeLabel.SetBounds(17,y+39,x-17,26);range.SetBounds(x,y+40,cw,24);
  genderLabel.SetBounds(17,y+73,x-17,32);gender.SetBounds(x,y+73,cw,32);
  natureLabel.SetBounds(17,y+113,x-17,32);nature.SetBounds(x,y+113,cw,32);
  abilityLabel.SetBounds(17,y+153,x-17,32);ability.SetBounds(x,y+153,cw,32);
  species.Visible=speciesLabel.Visible=page==0;
  speciesLabel.SetBounds(17,y+193,x-17,32);species.SetBounds(x,y+193,cw,32);
  ivTop.SetBounds(17,sep,w-34,1);ivToggle.Symbol=unfolded?"▾":"▸";
  ivToggle.SetBounds(17,sep+9,w-34,25);ivToggle.Invalidate();
  for(int i=0;i<6;i++){
   int cx=17+147*(i%2),cy=sep+43+(i/2)*31;
   stats[i].SetBounds(cx-1,cy,31,29);rules[i].SetBounds(cx+30,cy,62,29);
   values[i].SetBounds(cx+94,cy+2,47,26);
   stats[i].Visible=rules[i].Visible=values[i].Visible=unfolded;
  }
  clearIV.Visible=unfolded;clearIV.SetBounds(240,sep+139,71,30);
  ivEnd.SetBounds(17,end,w-34,1);filter.SetBounds(17,end+15,w-34,41);
  card.ResumeLayout();left.ResumeLayout(true);left.AutoScrollPosition=new Point(0,old);
 }
 void SetAvailable(bool keep){
  int old=keep?speciesId:0,ab=keep?abilityId:0;
  filling=true;
  speciesKeys=new[]{0}.Concat(position!=null&&position.Area!=null?position.Area.Monsters.Where(i=>i>0).Distinct():Enumerable.Empty<int>()).ToArray();
  Fill(species,speciesKeys.Select(i=>i==0?Any:DisplayDex.Name(i,en)),Array.IndexOf(speciesKeys,old));
  SetAbilities(ab);
  filling=false;
 }
 void SetAbilities(int keep){
  IEnumerable<int> ids=Enumerable.Empty<int>();
  if(page==0)ids=speciesId==0?speciesKeys.Skip(1):new[]{speciesId};
  else if(page==1&&SelectedEncounter!=null&&!SelectedEncounter.Auto)ids=new[]{SelectedEncounter.Species};
  else if(position!=null&&position.Species>0){
   int id=position.Species;
   ids=position.Mode==Kind.Generate&&(id==29||id==32)?new[]{29,32}:position.Mode==Kind.Generate&&(id==313||id==314)?new[]{313,314}:new[]{id};
  }
  var current=page==1?(position!=null?position.Encounter:SelectedEncounter):null;
  abilityKeys=current!=null&&current.Origin?new[]{0,26}:new[]{0}.Concat(ids.SelectMany(i=>DisplayDex.Available(i)).Distinct()).ToArray();
  Fill(ability,abilityKeys.Select(i=>i==0?Any:DisplayDex.AbilityName(i,en)),Array.IndexOf(abilityKeys,keep));
 }
 ShineMode shinyChoice=ShineMode.Shiny;
 ShineMode ActiveShine {get{return shiny.Checked?shinyChoice:ShineMode.All;}}
 string ShineLabel {get{return shinyChoice==ShineMode.Square?T("仅方闪","Square"):shinyChoice==ShineMode.Star?T("仅星闪","Star"):T("仅闪光","Shiny only");}}
 void SetShineMode(ShineMode mode){
  shinyChoice=mode==ShineMode.All?ShineMode.Shiny:mode;
  shiny.Checked=mode!=ShineMode.All;
  shiny.Text=" "+ShineLabel;
 }
 void FilterLabels(){
  leftTitle.Text=T("筛选条件","Filters");choiceTitle.Text=T("宝可梦","Pokémon");shiny.Text=" "+ShineLabel;
  rangeLabel.Text=T("最大帧数","Max frames");genderLabel.Text=T("性别","Gender");
  natureLabel.Text=T("性格","Nature");abilityLabel.Text=T("特性","Ability");speciesLabel.Text=T("种类","Species");
  ivToggle.Text=T("个体值条件","IV conditions");clearIV.Text=T("全部不指定","Clear all");
  filter.Text=T("按条件重新筛选","Filter again");
  Fill(gender,new[]{Any,T("公 ♂","Male ♂"),T("母 ♀","Female ♀")},gender.SelectedIndex);
  Fill(nature,new[]{Any}.Concat(Enumerable.Range(0,25).Select(i=>DisplayDex.Nature(i,en))),nature.SelectedIndex);
  Fill(ivCount,new[]{Any}.Concat(Enumerable.Range(1,6).Select(i=>T("至少 "+i+" 项",i+" or more"))),ivCount.SelectedIndex);
  for(int i=0;i<6;i++){
   stats[i].Text=(en?shortNames:statNames)[i];
   Fill(rules[i],en?new[]{"Any","=","≥","≤"}:new[]{"不指定","等于","至少","至多"},rules[i].SelectedIndex);
  }
 }
 // Snapshot both filters on the UI thread. The IVs of a pending egg
 // cannot be tested until its pickup time is known.
 Func<StarterTarget,bool> IvFilter(){
  int[] rule=rules.Select(c=>c.SelectedIndex).ToArray(),limit=values.Select(v=>(int)v.Value).ToArray();
  int[] lo=low.ToArray(),hi=high.ToArray();
  int type=powerType,min=powerMin,max=powerMax;
  return t=>{
   for(int i=0;i<6;i++){
    int v=(int)(t.Ivs>>(fieldOrder[i]*5))&31;
    if(v<lo[i]||v>hi[i])return false;
    if(rule[i]==1&&v!=limit[i]||rule[i]==2&&v<limit[i]||rule[i]==3&&v>limit[i])return false;
   }
   return t.AcceptsPower(type,min,max);
  };
 }
 Func<StarterTarget,bool> Conditions(bool following=false,bool ignoreShine=false){
  if(page==3)return null;
  int start=following?0:minFrame,form=wantedForm;
  var set=allowedNature;
  int sex=gender.SelectedIndex,ab=abilityId,sp=speciesId;
  var checkIV=IvFilter();
  // The follow-up egg dialog has its own shiny checkbox, independent of inherited filters.
  var shine=following||ignoreShine?ShineMode.All:ActiveShine;
  return t=>{
   if(shine!=ShineMode.All&&!t.AcceptsShine(shine))return false;
   if(t.Advance<start||(set.Length>0&&Array.IndexOf(set,(int)(t.Pid%25))<0)||form==1&&t.Form!=0||form==2&&(t.Form!=1||t.Species!=487))return false;
    if((form==3||form==4)&&(!t.FormKnown||(t.Species!=422&&t.Species!=423)||t.Form!=form-3))return false;
    if(form>=5&&(!t.FormKnown||t.Species!=201||t.Form!=form-5))return false;
   if(sp>0&&t.Species!=sp||sex==1&&t.Gender!="雄"||sex==2&&t.Gender!="雌"||ab!=0&&DisplayDex.Ability(t)!=ab)return false;
   return t.Pending||checkIV(t);
  };
 }
}
