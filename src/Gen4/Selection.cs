using System;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.IO;
using System.Text;

partial class Window {
 int minFrame;
 int[] allowedNature=new int[0],low=new int[6],high=Enumerable.Repeat(31,6).ToArray();
 int wantedForm;
 int powerType=-1,powerMin=30,powerMax=70;
 string SavedSummary(){
  if(imported==null||page==3||!imported.Accepts(p.Game))return "";
  if(imported.SavedSummary!=null)return imported.SavedSummary;
  string where="";
  if(imported.SavedMap>=0){
   var item=StaticEncounter.GuideFor(p.Game).FirstOrDefault(e=>!e.Auto&&e.Map==imported.SavedMap);
   string name;
   if(!mapNames.TryGetValue((p.Game.Johto?"J":"P")+imported.SavedMap,out name))
    name=item==null?"地图 "+imported.SavedMap:item.Place(false);
   where="存档位置 "+name+(name.StartsWith("地图 ")?"":" (#"+imported.SavedMap+")");
  }
  return imported.SavedSummary=(where+(imported.PlayTime==null?"":"   已玩 "+imported.PlayTime)).Trim();
 }
 string Profile(){
  string text=imported==null||page==3?p.Game.Label(false):imported.Trainer;
  if(position!=null&&!position.Id)text+="   "+AreaLabel(position)+"  "+position.Clock.ToString(position.FrameClock?"yyyy-MM-dd HH:mm:ss":"HH:mm");
  return text;
 }
 string BookingEstimate(StarterTarget t){
  var seconds=position.EstimateContinue(t);
  return seconds<=0?"耗时待测":(position.Mode==Kind.Generate?"首检约 ":"约 ")+Math.Ceiling(seconds)+" 秒";
 }
 string Eta(StarterTarget t){
  if(t.Scheduled){
   string time=t.At.ToString("HH:mm:ss");
   if(position==null||t.Unavailable!=null)return time;
   double duration=position.EstimateContinue(t);
   if(duration<=0)return time;
   return time+" "+(duration<1000?Math.Ceiling(duration)+"s":Math.Ceiling(duration/60)+"m");
  }
  if(position!=null&&position.Mode==Kind.Delivery)return "已试领";
  if(position==null||t.Unavailable!=null)return "—";
  double seconds=position.TargetSeconds(p,t,advanceChoice==1,phoneRow);
  if(seconds<0)return "待测速";
  if(position.Id&&!position.FrameClock)seconds=Math.Max(0,(t.At-DateTime.Now).TotalSeconds);
  string prefix=position.Mode==Kind.Generate?"首检约 ":position.Scent&&phoneRow>0&&t.Advance>position.Offset?"基础 ":"约 ";
  if(seconds<60)return prefix+Math.Max(1,Math.Ceiling(seconds))+" 秒";
  if(seconds<3600)return prefix+Math.Ceiling(seconds/60)+" 分";
  if(seconds<86400)return prefix+(seconds/3600).ToString("0.0")+" 时";
  return prefix+Math.Ceiling(seconds/86400)+" 天";
 }
 internal static string TargetRoute(HuntPosition h){
  if(h.Id)return "新游戏 · 表里 ID";
  string method;
  switch(h.Mode){
   case Kind.Generate:method="生蛋";break;
   case Kind.Egg:method="领取培育屋的蛋";break;
   case Kind.Delivery:method="配送员领取";break;
   case Kind.Roamer:method="游走放出";break;
   case Kind.Fixed:method="定点战斗";break;
   case Kind.Starter:method="选择初始搭档";break;
   case Kind.Gift:method=h.Encounter!=null&&h.Encounter.Group=="fossil"?"化石复活":
    h.Encounter!=null&&h.Encounter.Group=="prize"?"兑换奖品":
    h.Encounter!=null&&h.Encounter.Egg?"领取赠蛋":"领取赠送";break;
   default:method=h.Label;break;
  }
  return AreaLabel(h)+" · "+method;
 }
 static string ItemDetail(HuntPosition h,StarterTarget t){
  if(t.Egg)return "蛋不能携带道具";
  if(h.KnownItem)return "携带道具　"+Personal4.ItemName(t.Item);
  if(h.SampleItem.HasValue)return "试跑携带　"+Personal4.ItemName(h.SampleItem.Value)+"（以命中结果为准）";
  return "放出记录中没有携带道具信息";
 }
 string Details(StarterTarget t){
#if GEN345
  if(t.IsId&&manaphyFilter.HasValue)return "玛纳霏跨档孵闪    表 ID  "+t.Tid.ToString("D5")+"    里 ID  "+t.Sid.ToString("D5");
#else
  if(t.IsId&&manaphyFilter.HasValue)return "玛纳霏跨档孵闪    表 ID  "+t.Tid.ToString("D5")+"    里 ID  "+t.Sid.ToString("D5")+"    "+Eta(t);
#endif
#if GEN345
  if(t.IsId)return (t.FrameClock?"游戏时间  ":"目标时间  ")+t.At.ToString("MM-dd HH:mm:ss")+"    表 "+t.Tid.ToString("D5")+"    里 "+t.Sid.ToString("D5");
#else
  if(t.IsId)return (t.FrameClock?"游戏时间  ":"目标时间  ")+t.At.ToString("MM-dd HH:mm:ss")+"    表 "+t.Tid.ToString("D5")+"    里 "+t.Sid.ToString("D5")+"    "+Eta(t);
#endif
  string when=t.Scheduled?(t.FrameClock?"游戏时间 ":"预约 ")+t.At.ToString("HH:mm:ss"):
    position.Mode==Kind.Delivery?"第 "+(t.Advance+1)+" 次试领":"第 "+t.Advance.ToString("N0")+" 帧";
  if(t.ManaphyEgg&&position.Mode==Kind.Delivery)return "玛纳霏蛋    "+when+"    查看跨档孵闪 ID ›";
  var quicker=position.FastCaseTime(p,t,advanceChoice==1);
  if(quicker.HasValue)when+="    同日加速";
  string hint=t.Pending?(t.StoneDraw>0&&position.DirectStone(t)?"持石首轮候选":"领蛋时确定个体值"):
    (powerType>=0||powerMin>30||powerMax<70)?"觉醒力量 "+t.PowerText:
    position.KnownItem&&!t.Egg?ItemDetail(position,t):"";
  return (t.Shiny?t.ShineMark+t.ShineName+"  ":"")+t.Name+"    "+when+"    "+(hint.Length==0?"":hint+"    ")+"查看详情 ›";
 }
 string[] TargetLines(StarterTarget t){
#if GEN345
  string timing=t.Scheduled?(t.FrameClock?"游戏时钟　":"预约读档　")+t.At.ToString(t.FrameClock?"yyyy-MM-dd HH:mm:ss":"MM-dd HH:mm:ss")+"　延迟 "+t.Advance+" 帧":
#else
  string timing=t.Scheduled?(t.FrameClock?"游戏时钟　":"预约读档　")+t.At.ToString(t.FrameClock?"yyyy-MM-dd HH:mm:ss":"MM-dd HH:mm:ss")+"　延迟 "+t.Advance+" 帧　"+BookingEstimate(t):
#endif
#if GEN345
   position.Mode==Kind.Delivery?"第 "+(t.Advance+1)+" 次试领　已完成预览": "目标 "+t.Advance.ToString("N0")+" 帧";
#else
   position.Mode==Kind.Delivery?"第 "+(t.Advance+1)+" 次试领　已完成预览": "目标 "+t.Advance.ToString("N0")+" 帧　"+Eta(t);
#endif
  var quicker=position.FastCaseTime(p,t,advanceChoice==1);
  if(quicker.HasValue)timing+="　副本读档时间 "+quicker.Value.ToString("HH:mm:ss");
  return new[]{
   t.Name+"　"+t.ShineMark+t.ShineName+(t.Level>0?"　Lv. "+t.Level:""),
   TargetRoute(position),timing,
   "性格　"+t.Nature+"　　 特性　"+DisplayDex.AbilityName(DisplayDex.Ability(t),false)+"　　 性别　"+t.Gender,
   t.Pending?(t.StoneDraw>0?(position.DirectStone(t)?"持石首轮候选":"不变之石候选")+" · 第 "+t.StoneDraw+" 次抽取，领蛋时确定个体值":"个体值在领蛋时确定"):
    "体力 / 攻击 / 防御 / 特攻 / 特防 / 速度　　 "+t.Stats,
   t.ManaphyEgg&&position.Mode==Kind.Delivery?
    "跨档孵闪示例　表 ID　"+ExampleTid().ToString("D5")+"　　 里 ID　"+Manaphy.Sids(t.Pid,ExampleTid())[0].ToString("D5"):
    ItemDetail(position,t),
   "PID　"+t.Pid.ToString("X8")+(t.Scheduled?"　　 初始种子　"+t.ContinueSeed.Value.ToString("X8"):""),
   t.ShineValues+(t.Pending?"":"　　 觉醒力量　"+t.PowerText)
  };
 }
 Form TargetDialog(StarterTarget t){
  var rows=TargetLines(t);
  var d=Popup("目标详情",580,403);
  for(int i=0;i<rows.Length;i++){
   var line=Caption(d,rows[i],20,12+i*39,540,38,i==0);
   if(i==0)line.ForeColor=Skin.Ink;
  }
  if(t.ManaphyEgg&&position.Mode==Kind.Delivery){
   var show=Btn(d,"",()=>{using(var lookup=ManaphyDialog(null,t.Pid,false))lookup.ShowDialog(d);},true);
   show.Text="跨档孵闪 ID";show.SetBounds(20,345,170,40);
  }
  var close=Btn(d,"",()=>d.Close(),!t.ManaphyEgg);close.Text="关闭";close.SetBounds(438,345,122,40);
  d.CancelButton=close;return d;
 }
 void Parents(HuntPosition h){
  using(var d=Popup("双亲与遗传 · "+Dex.Name(h.Species)+"的蛋",506,430)){
   Caption(d,"个体值顺序为体力、攻击、防御、特攻、特防、速度",18,9,466,33);
   for(int i=0;i<2;i++){
    var parent=h.Parent(i);int y=45+i*95;
    string item=parent.Item==0?"未携带道具":Personal4.ItemName(parent.Item);
    string language=parent.Language==1?"日语":parent.Language==2?"英语":"语言 #"+parent.Language;
    Caption(d,"亲代 "+(i+1)+"    "+parent.Name+"    "+parent.Gender+"    "+parent.Nature+"    "+language+"    "+item,18,y,470,34);
    Caption(d,"个体值    "+parent.Stats+"       PID  "+parent.Pid.ToString("X8"),18,y+36,470,32);
   }
   Caption(d,h.ParentSummary(),18,226,465,138);
   var close=Btn(d,"知道了",()=>d.Close(),true);close.Text="关闭";close.SetBounds(347,368,132,38);
   d.ShowDialog(this);
  }
 }
 void AreaInfo(){
  if(position!=null&&position.Parent(0)!=null){Parents(position);return;}
  if(position==null||position.Area==null)return;
  var a=position.Area;
  var chances=Enumerable.Range(0,100).Select(i=>a.Slot(i,position.Mode==Kind.Surf||position.Rod)).ToArray();
  bool favored=(position.LeadAbility==9||position.LeadAbility==42)&&a.Favored.Length>0;
  string ability=position.LeadAbility==9?"静电":"磁力";
  int bite=a.BiteRate(position.LeadAbility);
  using(var d=Popup(AreaLabel(position)+" · "+position.Label+" · "+position.Clock.ToString("HH:mm"),528,516))
  using(var images=new ImageList{ImageSize=new Size(32,32),ColorDepth=ColorDepth.Depth32Bit}){
   var list=new ListView{View=View.Details,FullRowSelect=true,MultiSelect=false,HideSelection=false,GridLines=false,BorderStyle=BorderStyle.None,HeaderStyle=ColumnHeaderStyle.Nonclickable};
   var find=Entry(d,"");Caption(d,"搜索名称或编号",15,10,137,30);find.SetBounds(153,12,353,30);
   list.Name="encounterTable";
   list.Columns.Add("宝可梦",favored?179:218);
   list.Columns.Add("基础概率",favored?87:99);
   if(favored)list.Columns.Add(ability+"修正",96);
   list.Columns.Add("等级范围",favored?113:139);
   list.SetBounds(12,53,504,382);d.Controls.Add(list);
   var ids=chances.Select(k=>a.Monsters[k]).Distinct().ToArray();
   var bitmaps=new List<Bitmap>();
   try{
    var source=new AreaIcons(p);
    foreach(int id in ids){var img=source.ImageOf(id);bitmaps.Add(img);images.Images.Add(id.ToString(),img);}
    list.SmallImageList=images;var handle=images.Handle;
   }catch(Exception ex){Journal.Event("图标",ex.GetType().Name);}
   finally{foreach(var img in bitmaps)img.Dispose();}
   var use=Btn(d,"",()=>{if(list.SelectedItems.Count==1){species.SelectedIndex=Array.IndexOf(speciesKeys,(int)list.SelectedItems[0].Tag);d.DialogResult=DialogResult.OK;}},true);
   use.Text="按所选种类筛选";use.SetBounds(335,453,171,42);use.Enabled=false;
   list.SelectedIndexChanged+=(sender,e)=>use.Enabled=list.SelectedItems.Count==1;
   list.DoubleClick+=(sender,e)=>use.PerformClick();
   var info=new Label{Name="encounterNote",Font=Skin.Font(10),AutoSize=false,TextAlign=ContentAlignment.MiddleLeft,
    ForeColor=Skin.Ink,BackColor=Color.Transparent,UseMnemonic=false};
   info.SetBounds(14,441,312,68);d.Controls.Add(info);
   Action refill=()=>{
    list.BeginUpdate();list.Items.Clear();
    foreach(int id in ids.Where(v=>SearchSpecies(v,find.Text))){
     var slots=chances.Where(k=>a.Monsters[k]==id).ToArray();
     int lo=slots.Min(k=>a.Min[k]),hi=slots.Max(k=>a.Max[k]);
     var cells=new List<string>{"#"+id.ToString("D3")+"  "+Dex.Name(id),slots.Length+"%"};
     // Use slot frequencies, not a uniform draw over distinct species.
     // The attraction branch in Random4.Field draws from all favored slots.
     if(favored){
      int count=a.Favored.Count(k=>a.Monsters[k]==id);
      double rate=slots.Length*0.5+50.0*count/a.Favored.Length;
      cells.Add(rate.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture)+"%");
     }
     cells.Add("Lv. "+lo+(lo==hi?"":" – "+hi));
     list.Items.Add(new ListViewItem(cells.ToArray()){Tag=id,ImageKey=id.ToString()});
    }
    list.EndUpdate();use.Enabled=false;
    string context=a.Music!=null?a.Music:a.HG&&a.Letters!=null?"形态 "+a.Letters:a.Safari?"区域 "+a.SafariDays+" 天 · 已计区块":a.MarshSpecies!=0?"今日 "+Dex.Name(a.MarshSpecies):"";
    string effect=favored?"已计队首"+ability:position.LeadAbility==9||position.LeadAbility==42?ability+"无匹配种类":"基础遭遇表";
    info.Text="显示 "+list.Items.Count+" / "+ids.Length+" 种"+(context==""?"":" · "+context)+"\r\n"+
      (position.Rod?"咬钩约 "+bite+"% · 表内为咬钩后占比":"种类占比 · "+effect);
    tips.SetToolTip(list,"按读取时的遭遇表估算。"+(favored?"修正列按一半基础抽取、一半从符合特性的槽位抽取计算。":"")+
      (position.Rod?(position.Game.Version==Edition.Platinum?"白金的吸盘和黏着不会提高咬钩率。":"咬钩率已计入适用的队首特性和亲密度。"):"")+"各行单独取舍，合计可能略有偏差。");
   };
   find.TextChanged+=(sender,e)=>refill();refill();
   if(d.ShowDialog(this)==DialogResult.OK)Search(false);
  }
 }
 static NumericUpDown Limit(Control owner,int x,int y,int w,int v,int max){
  var a=new NumericUpDown{Maximum=max,Minimum=0,Value=v,Font=Skin.Font(11)};
  owner.Controls.Add(a);a.SetBounds(x,y,w,28);return a;
 }
 // Keep the original index across search changes. Filtering alone must
 // never select a different species or silently clear a previous choice.
 internal static Func<int> BindSpeciesSearch(TextBox query,ComboBox options,int[] dex,Label hint){
  int[] visible=Enumerable.Range(0,dex.Length).ToArray();
  var names=options.Items.Cast<object>().ToArray();
  int selected=options.SelectedIndex;
  bool updating=false;
  options.SelectedIndexChanged+=(s,e)=>{
   if(!updating&&options.SelectedIndex>=0)selected=visible[options.SelectedIndex];
  };
  query.TextChanged+=(s,e)=>{
   string q=query.Text.Trim();
   visible=Enumerable.Range(0,dex.Length).Where(i=>q.Length==0||(i>0&&SearchSpecies(dex[i],q))).ToArray();
   updating=true;options.BeginUpdate();
   try{
    options.Items.Clear();
    options.Items.AddRange(visible.Select(i=>names[i]).ToArray());
    options.SelectedIndex=Array.IndexOf(visible,selected);
    options.Enabled=visible.Length!=0;
    hint.Text=q.Length==0?"输入名称、拼音、首字母或图鉴编号":visible.Length==0?"当前地图无匹配种类":"匹配 "+visible.Length+" 种，请在下方选择";
   }finally{updating=false;options.EndUpdate();}
  };
  return ()=>options.SelectedIndex<0?-1:visible[options.SelectedIndex];
 }
 void MoreFilters(){
  bool eggRun=page==2&&position!=null&&position.Mode==Kind.Generate;
  bool keepSelection=false;
  int speciesHeight=page==0&&species.Items.Count>1?38:0,extra=speciesHeight+36;
  using(var d=Popup("筛选条件",676,545+extra)){
   var head=Frame(d);head.SetBounds(12,12,652,122+extra);
   Caption(head,"最小帧数",14,11,93,34,true);var start=Limit(head,110,14,176,minFrame,int.MaxValue-1);
   Caption(head,"最大帧数",338,11,91,34,true);int top;
   if(!int.TryParse(range.Text,out top)||top<0||top==int.MaxValue)top=300000;
   var end=Limit(head,437,14,183,top,int.MaxValue-1);
   Caption(head,"种类",14,53,85,27);var sp=List(head,10);sp.SetBounds(110,51,176,31);
   foreach(var k in species.Items)sp.Items.Add(k);
   sp.SelectedIndex=species.SelectedIndex;sp.Enabled=page==0&&sp.Items.Count>1;
   Caption(head,"性别",338,53,85,27);var sex=List(head,10);sex.SetBounds(437,51,183,31);
   foreach(var k in gender.Items)sex.Items.Add(k);sex.SelectedIndex=gender.SelectedIndex;
   Caption(head,"特性",14,87,85,27);var ab=List(head,10);ab.SetBounds(110,85,176,30);
   Caption(head,"形态",338,87,85,27);var form=List(head,10);form.SetBounds(437,85,183,30);
   Func<int> originalIndex=()=>sp.SelectedIndex;
   TextBox query=null;
   if(speciesHeight>0){
    foreach(Control control in head.Controls)if(control.Top>45)control.Top+=speciesHeight;
    Caption(head,"查找种类",14,50,92,32);
    query=Entry(head,"");query.Name="speciesSearch";query.Font=Skin.Font(10);query.SetBounds(110,52,176,29);
    var hint=Caption(head,"输入名称、拼音、首字母或图鉴编号",338,50,290,32);
    hint.ForeColor=Skin.Muted;
    originalIndex=BindSpeciesSearch(query,sp,speciesKeys,hint);
   }
   int shineY=121+speciesHeight;
   Caption(head,"闪光类型",14,shineY,90,30);
   var shine=List(head,10);shine.Name="shineMode";shine.SetBounds(110,shineY,176,30);
   Fill(shine,new[]{"全部（含普通）","仅闪光","■ 仅方闪  ·  XOR 0","★ 仅星闪  ·  XOR 1–7"},(int)ActiveShine);
   Caption(head,"四代闪光动画相同",338,shineY,282,30).ForeColor=Skin.Muted;
   var variants=new[]{"任意","通常 / 别种","起源（骑拉帝纳）"};
   if(!p.Game.Johto)variants=variants.Concat(new[]{"西海（海兔）","东海（海兔）"}).ToArray();
   string letters=position!=null&&position.Area!=null&&position.Area.Letters!=null?position.Area.Letters:StarterTarget.Alphabet;
   var keysForm=Enumerable.Range(0,variants.Length).Concat(letters.Select(letter=>5+StarterTarget.Alphabet.IndexOf(letter))).ToArray();
   variants=variants.Concat(letters.Select(letter=>"未知图腾 · "+letter)).ToArray();
   Fill(form,variants,Math.Max(0,Array.IndexOf(keysForm,wantedForm)));
   var keys=new int[0];
   Action reload=()=>{
    int keep=ab.SelectedIndex<0?abilityId:keys[ab.SelectedIndex];
    keys=page==0?new[]{0}.Concat(speciesKeys.Skip(1).Where(id=>originalIndex()<=0||speciesKeys[originalIndex()]==id).SelectMany(DisplayDex.Available).Distinct()).ToArray():abilityKeys;
    Fill(ab,keys.Select(k=>k==0?"任意":DisplayDex.AbilityName(k,false)),Array.IndexOf(keys,keep));
   };
   sp.SelectedIndexChanged+=(s,e)=>reload();reload();
   var iv=Frame(d);iv.SetBounds(12,144+extra,652,177);
   Caption(iv,eggRun?"领蛋条件   ·   只调整本栏会保留已选目标":"个体值范围   ·   含上下限",14,6,610,30,true);
   var lo=new NumericUpDown[6];var hi=new NumericUpDown[6];
   for(int i=0;i<6;i++){
    int x=14+(i%3)*213,y=48+i/3*39;
    Caption(iv,statNames[i],x,y,55,27);
    lo[i]=Limit(iv,x+55,y,58,low[i],31);Caption(iv,"–",x+118,y,16,27);
    hi[i]=Limit(iv,x+136,y,58,high[i],31);
    lo[i].Name="ivMin"+i;hi[i].Name="ivMax"+i;
   }
   Caption(iv,"觉醒力量",14,129,92,30,true);
   var type=List(iv,10);type.Name="hiddenPowerType";type.SetBounds(110,128,176,30);
   Fill(type,new[]{"不限属性"}.Concat(StarterTarget.PowerTypes),powerType+1);
   Caption(iv,"威力范围",338,129,90,30);
   var minPower=Limit(iv,437,129,75,powerMin,70);minPower.Name="hiddenPowerMin";minPower.Minimum=30;
   Caption(iv,"–",522,129,17,28);
   var maxPower=Limit(iv,545,129,75,powerMax,70);maxPower.Name="hiddenPowerMax";maxPower.Minimum=30;
   extra+=41;
   var natures=Frame(d);natures.SetBounds(12,290+extra,652,145);
   Caption(natures,"性格可多选   ·   留空不限",14,4,308,30,true);
   var check=new CheckBox[25];
   for(int i=0;i<25;i++){
    var cb=check[i]=new CheckBox{Text=Starter.Natures[i],Checked=allowedNature.Contains(i),Font=Skin.Font(10)};
    natures.Controls.Add(cb);cb.SetBounds(14+(i%7)*91,34+(i/7)*26,90,26);
   }
   var reset=Btn(d,"",()=>{
    foreach(var v in lo)v.Value=0;foreach(var v in hi)v.Value=31;foreach(var b in check)b.Checked=false;
    if(query!=null)query.Clear();
    type.SelectedIndex=0;minPower.Value=30;maxPower.Value=70;
    shine.SelectedIndex=(int)ShineMode.All;
    sp.SelectedIndex=sex.SelectedIndex=ab.SelectedIndex=form.SelectedIndex=0;start.Value=0;
   });
   reset.Text="清空条件";reset.SetBounds(14,448+extra,115,40);
   var errorText=Caption(d,"",145,447+extra,350,42);errorText.ForeColor=Skin.Error;
   EventHandler refreshPowerError=(s,e)=>{
    if(errorText.Text.StartsWith("觉醒力量")&&minPower.Value<=maxPower.Value)errorText.Text="";
   };
   minPower.ValueChanged+=refreshPowerError;maxPower.ValueChanged+=refreshPowerError;
   var ok=Btn(d,"",()=>{
    if(query!=null&&originalIndex()<0){errorText.Text="请从匹配结果中选择种类，或清空查找框。";return;}
    if((Mode==Kind.Delivery&&(position==null||!position.TimedLab)?start.Value>=end.Value:start.Value>end.Value)||Enumerable.Range(0,6).Any(i=>lo[i].Value>hi[i].Value)){errorText.Text="请检查帧数与个体值上下限。";return;}
    if(minPower.Value>maxPower.Value){errorText.Text="觉醒力量的最低威力不能高于最高威力。";return;}
    var selectedNatures=Enumerable.Range(0,25).Where(i=>check[i].Checked).ToArray();
    // The pending list has no IVs. A different pickup range doesn't
    // invalidate either the first egg or the later choices.
    keepSelection=eggRun&&shine.SelectedIndex==(int)ActiveShine&&start.Value==minFrame&&end.Value==top&&
     sex.SelectedIndex==gender.SelectedIndex&&keys[ab.SelectedIndex]==abilityId&&
     keysForm[Math.Max(0,form.SelectedIndex)]==wantedForm&&allowedNature.SequenceEqual(selectedNatures);
    powerType=type.SelectedIndex-1;powerMin=(int)minPower.Value;powerMax=(int)maxPower.Value;
    minFrame=(int)start.Value;range.Text=end.Value.ToString();
    SetShineMode((ShineMode)shine.SelectedIndex);
    allowedNature=selectedNatures;
    for(int i=0;i<6;i++){low[i]=(int)lo[i].Value;high[i]=(int)hi[i].Value;}
    wantedForm=keysForm[Math.Max(0,form.SelectedIndex)];
    species.SelectedIndex=originalIndex();gender.SelectedIndex=sex.SelectedIndex;
    ability.SelectedIndex=Math.Max(0,Array.IndexOf(abilityKeys,keys[ab.SelectedIndex]));
    d.DialogResult=DialogResult.OK;
   },true);
   d.Name="searchFilters";ok.Name="applyFilters";
   ok.Text=position==null||eggRun?"应用":"应用并重新筛选";ok.SetBounds(497,448+extra,165,40);
   if(d.ShowDialog(this)==DialogResult.OK&&position!=null){
    if(keepSelection){Sync();Note("已应用领蛋条件，保留当前生蛋目标。");}
    else Search(false);
   }
  }
 }
}

