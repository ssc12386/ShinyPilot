using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;
using System.Drawing;

sealed partial class Route {
 public string Versions="",Place="",Photo="",Rule="",Evidence="",Extra="",Requirements="",State="",Key="";
 public int CatalogIndex=-1;
 public static readonly string[] Badges={"全部属性","可闪","必闪","锁闪","固定","不可捕获"};
 public string Group {
  get {
   if(Disabled)return "剧情说明";
   if(Starter)return "御三家";
   if(Kind=="ROAM")return "游走";
   if(Kind=="TRADE")return CatalogIndex>=111?"摩天轮交换":"游戏内交换";
   if(Kind=="GGEGG")return "领取蛋";
   if(Kind=="GIFT")return CatalogIndex>=88&&CatalogIndex<=96?"化石复活":"赠送与购买";
   if(CatalogIndex>=206)return "圆庆任务";
   if(CatalogIndex>=135)return "隐藏洞穴";
   return "定点战斗";
  }
 }
 public int MinLevel,MaxLevel,Form=-1;
 int[] maps,objectTile;
 public long Original=-1;
 public bool Named{get{return Versions!="";}}
 public bool Fixed{get{return State=="F";}}
 public bool Ordinary{get{return Locked||Fixed;}}
 public bool Disabled{get{return Kind=="INFO";}}
 public string Level{get{return "Lv."+MinLevel+(MinLevel==MaxLevel?"":"–"+MaxLevel);}}
 public string Badge{get{return Disabled?"不可捕获":Fixed?"固定":Locked?"锁闪":Guaranteed?"必闪":"可闪";}}
 static int[] Numbers(string a){return a==""?new int[0]:a.Split(',').Select(int.Parse).ToArray();}
 public static Route[] ForVersion(string code,int all=0){
  char game=code[2];var legacy=List(1);var items=new List<Route>();
  int index=-1;
  foreach(var line in Pilot.Lines("fixed.tsv")){
   index++;var f=line.Split('\t');
   if(f[0].IndexOf(game)<0)continue;
   int sp=int.Parse(f[1]);string flag=f[8],kind=f[7];
   string input=kind=="ROAM"?"down:30:0;A:2700:14":kind=="TRADE"?"A:3:0;wait:180:0;A:6200:14":"A:2:0;wait:11:0;A:3600:14";
   var station=Position.Fixed(game,index,f[1],f[5]);
   var r=new Route("",kind,"",input,sp){
    CatalogIndex=index,Versions=f[0],Key=line,State=flag,MinLevel=int.Parse(f[2]),MaxLevel=int.Parse(f[3]),Place=station[2],Photo=station[3],
    maps=Numbers(f[4]),objectTile=Numbers(f[10]),
    Rule=station[4],Locked=flag=="L",Guaranteed=flag=="A",Requirements=f[9],Evidence=f[11],
    Form=int.Parse(f[12]),Original=long.Parse(f[13]),Extra=f[14],Model=(flag=="S"&&(kind=="FOE"||kind=="GIFT"))
   };
   if(r.Starter)r.Input=legacy.First(x=>x.Species==sp).Input;
   if(index==57||index==58)r.Input="right:22:0;A:3000:14";
   if(index==72)r.Input="up:19:0;A:3100:14";
   string title=Gen5.Name(sp);
   string tag=r.Disabled?"剧情":r.Fixed?"固定":r.Locked?"锁闪":r.Guaranteed?"必闪":kind=="GGEGG"?"领蛋":kind=="ROAM"?"游走":kind=="GIFT"?"领取":"";
   r.Name=r.Starter?"御三家 · "+title:title+(tag==""?"":" ["+tag+"]")+" · "+r.Place+" "+r.Level;
   r.Guide=r.Disabled?r.Rule:(r.Ordinary?(r.Fixed?"固定个体，只核验。":"锁闪，临时显示普通个体。"):r.Guaranteed?"必闪。":"")+r.Rule;
   if(r.Requirements.Contains("H")&&!r.Guide.Contains("隐藏特性"))r.Guide+=" 隐藏特性。";
   items.Add(r);
  }
  PrepareTitles(items);return items.ToArray();
 }
 bool Beside(Field field){
  return objectTile.Length==2&&maps.Contains(field.LiveMap)&&
   Math.Abs(field.LiveX-objectTile[0])+Math.Abs(field.LiveY-objectTile[1])==1;
 }
 bool SameEncounter(Mon m){
  return Species==m.Species&&m.Level>=MinLevel&&m.Level<=MaxLevel&&(Form<0||Form==m.Form)
   &&(!Requirements.Contains("H")||m.Hidden)&&(!Requirements.Contains("M")||m.Gender==0)
   &&(!Requirements.Contains("F")||m.Gender==1);
 }
 // A nearby object can suggest how to start a probe, never what it produced.
 // Leave player-defined input and ambiguous locations alone.
 public Route BattleHint(string code,Field field,string steps,Route[] choices){
  if(!Named||Disabled||field.LiveMap<0||steps!=InputFor(code))return this;
  var near=choices.Where(r=>r.Kind=="FOE"&&r.Beside(field)).ToList();
  // Scripted battles without a fixed object may require a step instead of A.
  // Only substitute a map-only trigger between battle tasks, never for gifts.
  if(near.Count==0&&Kind=="FOE"&&!maps.Contains(field.LiveMap)){
   var local=choices.Where(r=>r.Kind=="FOE"&&r.maps.Contains(field.LiveMap)).ToList();
   if(local.Count==1&&local[0].objectTile.Length==0)return local[0];
  }
  if(near.Count==0||near.Any(r=>r.Key==Key))return this;
  Route first=near[0];
  if(near.Any(r=>r.Species!=first.Species||r.InputFor(code)!=first.InputFor(code)))return this;
  return first;
 }
 // Only the first trial may change the task. Execution always checks the
 // chosen target strictly, including level and shiny restrictions.
 public Route IdentifyBattle(Field field,Target t,Route[] choices){
  if(!Named||Kind!="FOE"||t.P==null)return this;
  Pilot.Require(t.Other==null,"试跑遇到了两只宝可梦。请检查定点站位后再读。");
  var matches=choices.Where(r=>r.Kind=="FOE"&&r.SameEncounter(t.P)).ToList();
  if(field.LiveMap>=0){
   var local=matches.Where(r=>r.maps.Contains(field.LiveMap)).ToList();
   var near=local.Where(r=>r.Beside(field)).ToList();
   if(near.Count==1)return near[0];
   if(local.Count>0)matches=local;
   else if(!SameEncounter(t.P))matches.Clear();
  }
  if(matches.Any(r=>r.Key==Key))return this;
  string seen="试跑遇到 Lv."+t.P.Level+" "+Gen5.Name(t.P.Species)+"。";
  Pilot.Require(matches.Count>0,seen+"没有找到相符的定点，请核对站位和任务。");
  Pilot.Require(matches.Count==1,seen+"有多个可能地点，请在「查找定点」里选择对应地点。");
  return matches[0];
 }
 public void CheckField(string code,Field f){
  Pilot.Require(!Disabled,Guide);
  if(!Named)return;
  Pilot.Require(Versions.Contains(code[2]),"该定点不属于当前版本。");
  // Map/X/Y are the last save, and column 10 is the object's tile. Neither
  // describes the player's current position. Probe from SNAP and verify the
  // actual encounter before presenting any results, including replays.
  if(Kind=="FOE"&&f.LiveMap>0&&maps.Any()&&!maps.Contains(f.LiveMap))
   throw new System.IO.InvalidDataException("当前位置与所选定点不符。请前往"+Place+"。"+Guide);
  if(Kind=="ROAM"||Kind=="FOE")return;
  Pilot.Require(Kind=="TRADE"?f.Count>0:f.Count<6,Kind=="TRADE"?"请先选好交换对象。":"队伍需要一个空位。");
 }
 public void CheckActual(Target t){
  if(!Named)return;
  Mon m=t.P;
  Pilot.Require(m!=null&&m.Species==Species,"实际种类与所选定点不符。");
  if(Kind!="ROAM"&&(m.Level<MinLevel||m.Level>MaxLevel)){
   string which=Place.EndsWith("初遇")?"通关后再遇":Place.EndsWith("通关后再遇")?"初遇":"";
   throw new InvalidDataException("已遇到 Lv."+m.Level+" "+Gen5.Name(m.Species)+"。"+
    (which!=""?"请检查是否应选「"+which+"」。":"请选择对应等级的定点。"));
  }
  Pilot.Require(Form<0||m.Form==Form,"实际形态与目标不符。");
  Pilot.Require(!Requirements.Contains("H")||m.Hidden,"未读到目标要求的隐藏特性。");
  Pilot.Require(!Requirements.Contains("M")||m.Gender==0,"目标应为雄性。");
  Pilot.Require(!Requirements.Contains("F")||m.Gender==1,"目标应为雌性。");
  Pilot.Require(!Ordinary||t.Shiny>=8,"回读与锁闪规则冲突，已停止。");
  Pilot.Require(!Guaranteed||t.Shiny<8,"未读到必闪个体。");
  if(Original>=0)Pilot.Require(m.Owner==Original,"收到的宝可梦原训练家编号与指定赠送或交换不符。");
  if(Extra.StartsWith("IV")){
   var fields=Extra.Substring(2).Split(':');
   Pilot.Require(m.IV.SequenceEqual(Numbers(fields[0]))&&m.Nature==int.Parse(fields[1]),"交换个体的性格或个体值不符。");
  }else if(Extra!="")Pilot.Require(m.Pid==Gen5.Hex(Extra)&&m.IV.All(x=>x==30)&&m.Nature==11,"与N的固定赠送记录不符。");
 }
 static string Alias(int s){
  switch(s){
   case 643:return "白龙 白色英雄 雷希拉姆 莱西拉姆 reshiram";
   case 644:return "黑龙 捷克罗姆 捷克洛姆 泽克罗姆 zekrom";
   case 646:return "冰龙 灰龙 丘雷姆 酋雷姆 kyurem";
   case 638:return "钢羊 钢鹿 钢圣剑";
   case 639:return "岩牛 岩圣剑";
   case 640:return "草鹿 草圣剑";
   case 641:return "风神";
   case 642:return "雷神";
   case 645:return "土神";
   case 590:return "蘑菇 伪装 精灵球";
   case 591:return "蘑菇 伪装 精灵球 盾菇";
   case 555:return "狒狒";
   case 637:return "火蛾";
   case 494:return "胜利星 v仔";
   case 380:return "红水都";
   case 381:return "蓝水都";
   case 488:return "美梦神";
   case 485:return "火钢";
  }
  return "";
 }
 public bool Search(string text){
  if(string.IsNullOrWhiteSpace(text))return true;
  if(!Named)return Name.Contains(text);
  string[] dex=Gen5.Dex[Species];
  string all=(Name+" "+Place+" "+dex[1]+" "+dex[2]+" "+Group+" "+Alias(Species)+" "+Badge+" "+(Guaranteed?"必闪":"")+
    (Place.Contains("化石")||Place.Contains("琥珀")?" 化石":"")+(Kind=="GGEGG"?" 赠送蛋":"")+(Kind=="GIFT"?" 赠送":"")+
    (Species==646&&Disabled?(Form==2?" 黑酋 暗黑酋雷姆":" 白酋 焰白酋雷姆"):"")).ToLowerInvariant();
  foreach(string term in text.ToLowerInvariant().Split(new[]{' ','　'},StringSplitOptions.RemoveEmptyEntries)){
   if(term=="黑白龙"&&(Species==643||Species==644))continue;
   int n;if(int.TryParse(term.TrimStart('#'),out n)){if(n!=Species)return false;}
   else if(!all.Contains(term))return false;
  }
  return true;
 }
}
partial class Window {
 ActionButton findTarget;
 bool ForceOrdinary{get{return page==1&&route!=null&&route.Ordinary;}}
 void SyncTarget(){
  if(shiny==null)return;
  bool prev=filling;filling=true;
  shiny.Enabled=!ForceOrdinary;
  shiny.Checked=!ForceOrdinary&&criteria.Flash!=0;
  shiny.Text=ForceOrdinary?(route.Fixed?" 固定个体":" 含普通"):criteria.Flash==2?" 仅方闪":criteria.Flash==3?" 仅星闪":" 仅闪光";
  filling=prev;
  tips.SetToolTip(shiny,ForceOrdinary?"本目标不可闪。切回可闪目标将恢复原有闪光筛选。":"筛选闪光个体");
  tips.SetToolTip(method,route==null?"":route.Name+"\r\n"+route.Guide);
 }
 void FindTarget(){
  if(page!=1||busy)return;
  var full=Route.ForVersion(Code,0).Where(t=>t.Named).ToArray();
  using(var d=Popup("查找定点  ·  "+Pilot.VersionName(Code),580,476)){
   d.Name="fixedSearch";
   Caption(d,"种类、地点、拼音、首字母或编号",16,10,435,28,true);
   var count=Caption(d,"",450,10,111,28);count.TextAlign=ContentAlignment.MiddleRight;
   var q=Entry(d,"");q.Font=Skin.Font(11);q.SetBounds(17,45,408,31);q.Name="query";
   var badge=List(d,10);badge.Name="badge";Fill(badge,Route.Badges);badge.SetBounds(435,45,128,31);
   var list=new ListBox{Font=Skin.Font(11),IntegralHeight=false,BorderStyle=BorderStyle.FixedSingle,Name="matches"};
   d.Controls.Add(list);TargetRows.FitList(list,17,86,546,251);
   var note=Caption(d,"",17,344,546,71);note.TextAlign=ContentAlignment.TopLeft;note.ForeColor=Skin.Muted;
   var accept=B(d,"选用目标",429,424,134,()=>{if(list.SelectedItem!=null)d.DialogResult=DialogResult.OK;},38,Skin.Blue);
   accept.Name="chooseTarget";var no=B(d,"取消",317,424,101,()=>d.DialogResult=DialogResult.Cancel,38);
   Action update=()=>{
    list.BeginUpdate();list.Items.Clear();
    list.Items.AddRange(full.Where(a=>a.Search(q.Text)&&(badge.SelectedIndex==0||badge.Text==a.Badge)).ToArray());
    if(list.Items.Count>0)list.SelectedIndex=0;
    list.EndUpdate();count.Text=list.Items.Count+" 项";accept.Enabled=list.Items.Count!=0;
    if(!accept.Enabled)note.Text="当前版本没有匹配目标，请更换名称或版本。";
   };
   list.SelectedIndexChanged+=(s,e)=>{var hit=list.SelectedItem as Route;if(hit!=null)note.Text=hit.Place+"   ·   "+hit.Level+"   ·   "+hit.Badge+"\r\n"+hit.Guide;};
   list.DoubleClick+=(s,e)=>accept.PerformClick();q.TextChanged+=(s,e)=>update();badge.SelectedIndexChanged+=(s,e)=>update();
   q.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Down&&list.Items.Count>0){list.Focus();e.SuppressKeyPress=true;}};
   d.AcceptButton=accept;d.CancelButton=no;d.ActiveControl=q;update();
   if(d.ShowDialog(this)!=DialogResult.OK)return;
   SelectFixed((Route)list.SelectedItem);
  }
 }
 void SelectFixed(Route found){
  if(route!=null&&route.Key==found.Key)return;
  special.SelectedItem=found.Group;
  method.SelectedIndex=method.Items.Cast<Route>().ToList().FindIndex(r=>r.Key==found.Key);
 }
}
