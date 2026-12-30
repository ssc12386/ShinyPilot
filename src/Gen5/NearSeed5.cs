using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Globalization;

// A preview contains only predictions. No command is sent to the emulator
// while it is being built. Keep associations by object, not table index.
sealed partial class Hunt {
 string nearRtc;
 bool nearWaterStill;
 internal sealed class NearPage {
  internal readonly List<Target> Rows=new List<Target>();
  internal readonly Dictionary<Target,ClockChoice> Choices=new Dictionary<Target,ClockChoice>();
  internal Filter Rule;
  internal Hunt Source;
  internal Field Anchor;
  internal string Notice;
  internal bool Preferred;
  internal int MoreFrom=-1;
 }
 internal sealed class NearResult {
  internal Hunt Position;
  internal Target First;
  internal int Tries;
  internal bool ImmediateOnly;
 }
 internal sealed class NearRestoreException:IOException {
  internal NearRestoreException(Exception inner):base("无法核对原读取点，请恢复手动后重新读取。",inner){}
 }
 // Bridge shadows are bound to one overworld event and cannot follow
 // clock resets. Freeze the location separately from the saved position.
 string shadowKey5;
 Field shadowAnchor5;
 internal bool ShadowSite5 {get{return Field!=null&&shadowAnchor5==Field&&shadowKey5!=null&&
     Route!=null&&Route.Name=="桥上鸟影"&&Wild;}}
 internal bool ShadowInput5(string input){
  return ShadowSite5&&(input==Script||input==Route.InputFor(p.Code));
 }
 void BindShadow5(string input){
  string data=p.Call("SHADOW5");
  if(data=="NONE")throw new IOException("当前没有检测到桥上鸟影。等黑影出现后，站到它旁边一格再读取。");
  if(data=="FAR")throw new IOException("检测到了鸟影。请站在它的上下左右相邻一格，别踩进去，再读取。");
  if(data=="MOVING")throw new IOException("角色还在移动。请在鸟影旁停稳后再读取。");
  string[] a=data.Split(' ');
  int map,x,y,u,v;
  const string hint="请站在桥上鸟影的相邻一格，停稳后重新读取。";
  if(a.Length!=5||!int.TryParse(a[0],out map)||!int.TryParse(a[1],out x)||!int.TryParse(a[2],out y)||
     !int.TryParse(a[3],out u)||!int.TryParse(a[4],out v)||map<=0||map!=Field.LiveMap||
     x!=Field.LiveX||y!=Field.LiveY||Math.Abs(x-u)+Math.Abs(y-v)!=1)throw new IOException(hint);
  string direction=u<x?"left":u>x?"right":v<y?"up":"down";
  string action=direction+":18:0;wait:480:0";
  Pilot.Require(input==Route.InputFor(p.Code)||input==action,"自定义动作与当前鸟影不一致，请恢复默认动作再读。");
  shadowKey5=data;shadowAnchor5=Field;Script=action;
  Report("已识别相邻鸟影，正在从当前站位试遇。");
 }
 string ShadowTrial5(int n,int phase){
  try{return p.Call("TRY FOE "+n+" "+phase+" SHADOW5 "+shadowKey5+" "+Script);}
  catch(IOException e){
   if(!e.Message.Contains("SHADOW_"))throw;
   throw new IOException("推进中鸟影或站位已改变，已停止操作。请重新确认相邻鸟影。");
  }
 }
 void CheckShadow5(Target row){
  Check();
  Pilot.Require(ShadowSite5&&row.Id==Field.ID&&row.Script==Script&&row.Start==Gen5.Jump(Field.Seed,row.Advance),
                "原鸟影或选中行已改变，请重新读取。");
  try{
   var live=new Field(p.Call("BACK"));
   Check();
   Pilot.Require(live.ID==Field.ID&&live.Ver==Field.Ver&&live.Lang==Field.Lang&&
     live.Count==Field.Count&&live.Seed==Field.Seed&&live.Index==Field.Index&&
     live.Charm==Field.Charm&&live.StepSequence5==Field.StepSequence5&&live.IV.SequenceEqual(Field.IV)&&
     live.LiveMap==Field.LiveMap&&live.LiveX==Field.LiveX&&live.LiveY==Field.LiveY&&
     live.LiveEncounters!=null&&Field.LiveEncounters!=null&&live.LiveEncounters.SequenceEqual(Field.LiveEncounters)&&
     p.Call("SHADOW5")==shadowKey5,"无法核对原鸟影或现场，请恢复手动后重新读取。");
  }finally{if(p.Live&&p.Responsive&&!p.Held)p.Hold();}
  Check();
 }

 bool SameShadowDraw5(Target goal,Target seen){
  int offset=Offset(Field,seen);
  return offset>=0&&seen.Advance+offset==goal.Advance+goal.Offset;
 }
 Target NearMatch(Filter f,bool immediate){
  if(RoamList)return RoamTargets(f.From,f.To,f.Flash).FirstOrDefault(f.Allow);
  if(Sample!=null&&Sample.Advance==0&&f.Allow(Sample))return Sample;
  if(immediate||Still||!Model)return null;
  if(WildList||SupportsAutoClock)return FirstMatch(f,f.From,f.To);
  if(RoamList)return RoamTargets(f.From,f.To,f.Flash).FirstOrDefault(f.Allow);
  return Predictions(f.From,f.To).FirstOrDefault(f.Allow);
 }
 string NearObstacle(Filter f){
  if(p.NewGame||Route.Kind=="ID")return "请使用已经保存的游戏进度反查。";
  if(Route.Fixed||Route.Locked||Route.Guaranteed||Route.Ordinary||Route.Kind=="TRADE"||Route.Kind=="GGEGG")
    return "这项任务的个体或闪光规则固定，无法通过更换启动种子反查。";
  if(Wild&&!WildList)return "此处没有校准出可复现的遇敌表，请在原地重新读取。";
  if(Field.RippleDirection!=null)return "重新读档后波纹位置会改变，无法保留这次站位。";
  if(!WorkingField5&&(!p.FreshForSearch||Field.LiveMap<=0||Field.LiveMap!=Field.Map||Field.LiveX!=Field.X||Field.LiveY!=Field.Y))
    return "当前站位和存档不同。请在这里用「一键导出」保存，再打开新存档并读取。";
  if(WildList&&f.Species!=null&&!Area.Species.Any(f.Species.Contains))return "当前地点没有选定的种类。";
  if(!Wild&&Sample!=null&&Sample.P!=null&&f.Species!=null&&!f.Species.Contains(Sample.P.Species))
    return "所选种类和当前任务不一致。";
  if(!Model&&!Still)return "当前任务没有可复现的预测结果，请保留原读取点。";
  return null;
 }
 static Filter KeepRule(Filter source){
  var f=source.Copy();
  if(f.Species!=null)f.Species=new HashSet<int>(source.Species);
  if(f.Natures!=null)f.Natures=new HashSet<int>(source.Natures);
  f.Low=(int[])source.Low.Clone();f.High=(int[])source.High.Clone();
  return f;
 }
 internal NearPage PreviewNear(Filter filter,Func<bool> cancel){
  return PlanNear(filter,cancel,false);
 }
 // The preference is a quick comparison. When there's nothing closer the
 // caller keeps the normal full-range table and its existing controls.
 internal NearPage PreviewPreferred(Filter filter,Func<bool> cancel){
  if(clockReplayRow5!=null&&clockReplayRow5.Advance>=filter.From&&
     clockReplayRow5.Advance<=filter.To&&filter.Allow(clockReplayRow5))return null;
  if(ShadowSite5||RippleSite5)return LocalRipple5(filter,cancel,true);
  if(EggMode)return EggClocks(filter,cancel,true);
  if((!p.FreshForSearch&&!WorkingField5)||!SupportsAutoClock||filter.Flash==0||Cal<0||
     filter.From>3072||NearObstacle(filter)!=null)return null;
  var f=KeepRule(filter);f.To=Math.Min(3072,f.To);
  if(f.From>f.To)return null;
  var result=PlanNear(f,cancel,true);
  return result.Choices.Count==0?null:result;
 }
 NearPage PlanNear(Filter filter,Func<bool> cancel,bool preferred){
  if(ShadowSite5||RippleSite5)return LocalRipple5(filter,cancel,preferred);
  if(EggMode)return EggClocks(filter,cancel,preferred);
  Stopped=false;ClockGroup=0;ClockCheck(cancel);
  var f=KeepRule(filter);
  Pilot.Require(p.Held&&Field!=null&&Sample!=null&&f.From>=0&&f.From<=f.To&&f.To<=3000000,
    "请先读取当前位置，检查反查上限和最小推进帧数。");
  var page=new NearPage{Source=this,Anchor=Field,Rule=f,Preferred=preferred};
  if(!PossibleClockTarget(f)){page.Notice="未搜索到";return page;}
  bool still=CanBootBox5||BirdSlot==0&&(Still||nearWaterStill||waterStopped);
  Target local=NearMatch(f,still);
  ClockCheck(cancel);
  if(local!=null&&preferred){
   if(local.Advance<=f.From+192)return page;
   f.To=local.Advance-64;
  }else if(local!=null){
   if(still||!Model)page.Rows.Add(local);
   else if(WildList)page.Rows.AddRange(WildRows(f,f.From,f.To).Take(501));
   else if(RoamList)page.Rows.AddRange(RoamTargets(f.From,f.To,f.Flash).Where(f.Allow).Take(501));
   else page.Rows.AddRange(Predictions(f.From,f.To).Where(f.Allow).Take(501));
   if(page.Rows.Count==0||page.Rows[0].Advance>local.Advance)page.Rows.Insert(0,local);
   if(page.Rows.Count>500){
    page.MoreFrom=page.Rows[500].Advance;
    page.Rows.RemoveRange(500,page.Rows.Count-500);
   }
   ClockCheck(cancel);return page;
  }
  page.Notice=NearObstacle(f);
  if(page.Notice!=null)return page;
  if(still&&f.From>0){page.Notice="此处不能原地推进，请允许从 0 帧开始，或用聒噪鸟重读。";return page;}
  DateTime now;
  if(!SupportsAutoClock||!DateTime.TryParseExact("20"+nearRtc,"yyyyMMddHHmmss",
       CultureInfo.InvariantCulture,DateTimeStyles.None,out now)||now.Year<2000||now.Year>2099){
   page.Notice="此处不能预计算启动时间，已保留当前列表。";return page;
  }
  if(still&&!StaticClock5&&(!WildList||(!Route.Scent&&!Route.Rod&&!NormalSteps))){
   page.Notice="这里不能原地推进，也无法预测读档后的第一只。";return page;
  }
  if(StormClock5&&f.To<Cal){page.Notice="未搜索到";return page;}
  int group=0;
  foreach(int keys in TimeModel5.Combinations()){
   ClockCheck(cancel);
   if(preferred&&group>0&&!still&&!(StaticClock5&&Route.Starter&&f.To==0))break;
   ClockGroup=++group;
   // The desktop samples SearchGauge. Avoid queueing one UI dispatch and
   // synchronous log write per input combination on a slow disk.
   if(SearchGauge==null)Report("正在反查 "+f.To.ToString("N0")+" 帧以内的种子 · 第 "+group+" 组");
   var options=new List<ClockChoice>();
   if(f.From==0&&(still||turnScent||stepGrace||BirdStill||f.To<64))
    options.AddRange(ImmediateBatch(f,now,cancel,new int[]{keys}));
   // A measured walking trial can have zero idle advances and a
   // nonzero path cost. Try it after the first-input plan at this cap.
   if(!still&&(f.To>0||!WildList||NormalSteps&&Area.Kind==0&&options.Count==0))
    options.AddRange(PlanClockBatch(f,now,f.To,cancel,keys,true));
   ClockCheck(cancel);
   var seen=new HashSet<ulong>();
   foreach(var plan in options.OrderBy(x=>x.Cost)){
    var row=plan.Preview;
    if(row==null||!f.Allow(row)||!seen.Add(plan.Seed))continue;
    if(row.WildPlan&&NormalSteps&&plan.First==null){
     int gate=Area.Percent(StepGate(Gen5.Jump(row.Start,row.WildBase-3)));
     if(gate>moveRate)continue;
    }
    row.Note="启动时间 "+plan.Start.ToString("yyyy-MM-dd HH:mm:ss")+"，启动种子 "+plan.Seed.ToString("X16")+"。";
    page.Choices.Add(row,plan);page.Rows.Add(row);
   }
   if(page.Rows.Count!=0)break;
  }
  ClockCheck(cancel);
  if(NormalSteps)p.RememberPreview5(page);
  return page;
 }

 // The exact field entry can differ from the clock model. Locate the same
 // encounter draw in the observed stream and verify the entire encounter,
 // including form, nature, ability, level and every IV. No nearest-PID fallback.
 Target LocateSelected(Target selected,Filter f,bool immediate,Func<bool> cancel){
  if(!selected.RoamPlan&&Sample!=null&&Sample.Advance==0&&f.Allow(Sample)&&selected.Matches(Sample))return Sample;
  if(selected.RoamPlan)return LocateStorm5(selected,f,cancel);
  if(immediate||Still||!Model||Cal<0)return null;
  int offset=selected.WildPlan?selected.WildBase:selected.Offset;
  if(offset<0)return null;
  ulong wanted=Gen5.Jump(selected.Start,offset);
  ulong cursor=Gen5.Jump(Field.Seed,f.From+Cal);
  for(int i=f.From;i<=f.To;i++,cursor=Gen5.Next(cursor)){
   if((i&2047)==0)ClockCheck(cancel);
   if(cursor!=wanted)continue;
   var candidate=WildList?WildRows(f,i,i).FirstOrDefault():Predictions(i,i).FirstOrDefault(f.Allow);
   return candidate!=null&&selected.Matches(candidate)?candidate:null;
  }
  return null;
 }
 internal NearResult ArmNear(NearPage page,Target selected,Func<bool> cancel){
  ClockChoice plan;
  Pilot.Require(page!=null&&page.Source==this&&page.Anchor==Field&&p.Held&&page.Rows.Contains(selected)
    &&page.Rule.Allow(selected),"当前读取点或筛选条件已改变，请重新反查。");
  if(!page.Choices.TryGetValue(selected,out plan)){
   Pilot.Require(page.Choices.Count==0,"所选目标没有对应的种子，请重新反查。");
   return new NearResult{Position=this,First=selected,ImmediateOnly=Still||nearWaterStill};
  }
  if(EggMode)return ArmEggClock(page,selected,plan,cancel);
  Pilot.Require(plan.Preview==selected&&(selected.RoamPlan?StormSpread5(plan,selected):plan.IV.SequenceEqual(selected.P.IV))&&SupportsAutoClock,
     "该目标与启动计划不一致，请重新反查。");
  Begin();ClockCheck(cancel);
  bool kept=false,committed=false;
  try{
   p.Call("KEEP5");kept=true;
   ClockCheck(cancel);
   Pilot.Require(p.Call("CAN_CLOCK5")=="YES","当前内核无法使用所选游戏时间。");
   ClockCheck(cancel);
   Report("正在核对游戏时钟和存档位置 · "+plan.Start.ToString("HH:mm:ss"));
   string key=plan.Seed.ToString("X16");
   string loaded=StartCurrent5(plan,cancel,page.Rule.To);
   ClockCheck(cancel);
   Pilot.Require(loaded.StartsWith(key+" ",StringComparison.Ordinal),"实际启动种子与所选目标不符。");
   var state=new Field(loaded.Substring(17));
   Pilot.Require(SamePlace(state),"读档后站位与读取点不一致。请在目标位置保存，再打开新存档。");
   Pilot.Require(state.IV.SequenceEqual(plan.IV),
      "读档后的个体值与选中目标不符。已保留原目标，请重新打开存档后反查。");
   var next=new Hunt(p){Report=Report,AdvanceStyle=AdvanceStyle,PermitRestart=PermitRestart};
   next.Capture(Route,Route.InputFor(p.Code));ClockCheck(cancel);
   Pilot.Require(SamePlace(next.Field)&&next.Route.Key==Route.Key&&next.Script==Script&&next.Field.Charm==Field.Charm,
      "读档后站位或遇敌条件有变化。");
   Pilot.Require(next.Field.IV.SequenceEqual(plan.IV),"进图后个体值序列发生变化。已保留原目标，请重新读档后反查。");
   Pilot.Require(!WildList||next.WildList&&next.Area.Kind==Area.Kind&&next.Area.Season==Area.Season,
      "读档后当地遇敌表已改变。");
   Pilot.Require(BirdSlot==0||next.BirdSlot==BirdSlot,"读档后聒噪鸟的位置有变化。");
   // A single encounter only proves the rate was AT LEAST its observed roll.
   // A lower roll after re-entry must not veto an already selected draw.
   // Transfer that bound only on the same terrain with the same lead.
   if(NormalSteps&&next.NormalSteps&&stepCalls==next.stepCalls&&Area.Kind==0&&Area.Rate==next.Area.Rate&&
      LeaderAbility==next.LeaderAbility&&next.stepGrace==stepGrace)
    next.moveRate=Math.Max(next.moveRate,moveRate);
   bool immediate=plan.First!=null||next.Still||next.nearWaterStill;
   Target exact;
   if(NormalSteps&&WildList&&Area.Kind==0&&selected.WildPlan){
    Pilot.Require(next.NormalSteps&&next.Area.Rate==Area.Rate&&next.LeaderAbility==LeaderAbility&&
       next.LeaderNature==LeaderNature,"进图后队首或走动条件改变，已保留原目标。");
    string reason;
    exact=next.AlignClockWalk5(plan,selected,page.Rule,out reason);
    Pilot.Require(exact!=null,reason+"已保留列表，没有换目标。");
    immediate=exact==next.Sample;
    if(!immediate)Report("已按本次进图和实测步态校准，原目标生成位置 "+(exact.Advance+exact.WildBase)+"，准备走动。");
   }else exact=next.LocateSelected(selected,page.Rule,immediate,cancel);
   Pilot.Require(exact!=null&&page.Rule.Allow(exact)&&selected.Matches(exact),
     "实际进图后，上限内没有选中的个体。已保留列表，没有换目标。");
   ClockCheck(cancel);
   if(next.nearWaterStill&&Route.Rod)next.waterStopped=true;
   next.FromReset=true;next.SeedInfo="已核对所选目标。";
   Pilot.Require(p.Call("ACCEPT5")=="OK","无法保留已核对的起点。");
   committed=true;p.Hold();
   return new NearResult{Position=next,First=exact,Tries=1,ImmediateOnly=immediate};
  }catch(IOException){ClockCheck(cancel);throw;}
   catch(InvalidDataException){ClockCheck(cancel);throw;}
  finally{
   if(!committed&&kept){
    try{
     var saved=new Field(p.Call("RETURN5"));p.Hold();
     Pilot.Require(saved.Seed==Field.Seed&&SamePlace(saved)&&saved.Index==Field.Index&&saved.IV.SequenceEqual(Field.IV),
        "原读取点与快照不符。");
    }catch(Exception ex){throw new NearRestoreException(ex);}
   }
   if(!committed)Stopped=false;
  }
 }
}

partial class Window {
 Hunt.NearPage nearPage;
 volatile bool planningNear;
 Hunt.NearPage PreferredPage(Hunt source,Filter f){
  planningNear=true;
  try{return source.PreviewPreferred(f,()=>stopRequested);}
  finally{planningNear=false;source.Stopped=false;}
 }
 void PresentNearPage(Hunt.NearPage found,int originalMax){
  if(HasTable)FillLocal(found.Rule);
  shownWildMax=originalMax;
  nearPage=found;
  InstallNearRows(found.Rows);
  if(found.MoreFrom>=0){moreWild=true;nextAdvance=found.MoreFrom;Sync();}
  Log("反查预测  上限 "+found.Rule.To+"  列表 "+rows.Count+"  新种子 "+found.Choices.Count);
  if(found.Source.ShadowSite5)Note("已在原鸟影找到 "+rows.Count+" 个目标，没有重启游戏或调时。"+(moreWild?"可继续加载。":""));
  else if(found.Source.RippleSite5)Note("已在原波纹找到 "+rows.Count+" 个目标，未读档或调时。"+(moreWild?"可继续加载。":""));
  else if(found.Choices.Count!=0)Note("已列出 "+rows.Count+" 个近帧目标，游戏保持暂停。");
  else if(found.MoreFrom>=0)Note("已列出前 "+rows.Count+" 个目标。"+(moreWild?"可继续加载。":""));
  else Note(NearMessage(rows[0].Advance,found.Rule.To)+" 当前起点可用。");
 }
 void ComparePreferred(Filter f){
  var source=h;
  Hunt.NearPage found=null;
  Work(source.ShadowSite5?"正在原鸟影搜索目标":source.RippleSite5?"正在原波纹搜索目标":"正在反查近程目标",()=>found=PreferredPage(source,f),()=>{
   if(stopRequested){Note("已停止反查，保留原目标。");return;}
   if(found==null){
    WithRows(f,()=>Note(rows.Count==0?"未搜索到":"已沿用当前读取点，找到 "+rows.Count.ToString("N0")+" 个目标。"));
    return;
   }
   PresentNearPage(found,f.To);
  },true);
 }
 void BeginNearSeed(int cap,int want){
  if(busy||!ready||!p.Live||!p.Held||h==null||page==3)return;
  var f=Criteria().Copy();int oldLimit=f.To;
  if(cap<f.From||cap>3000000){Note("请检查反查上限和最小推进帧数。",true);return;}
  if(script!=route.InputFor(p.Code)&&!h.RippleInput5(script)&&!h.ShadowInput5(script)){Note("自定义操作无法在读档后重现，请改回默认操作再读取。",true);return;}
  if(want>0){
   if(f.Species!=null&&!f.Species.Contains(want)){Note("种类条件已改变，请重新筛选。",true);return;}
   f.Species=new HashSet<int>{want};
  }
  f.To=cap;
  var source=h;
  Hunt.NearPage found=null;
  string error=null;
  planningNear=true;
  Work(source.ShadowSite5?"正在原鸟影搜索目标":source.RippleSite5?"正在原波纹搜索目标":"正在反查 "+cap.ToString("N0")+" 帧以内的目标",()=>{
   try{
    found=source.PreviewNear(f,()=>stopRequested);
    if(source.ShadowSite5&&found!=null&&found.Rows.Count==0)
     found.Notice=source.ShadowRangeNote5(f,oldLimit,()=>stopRequested);
   }
   catch(OperationCanceledException){error="已停止反查，保留原目标。";}
   catch(Exception ex){error=stopRequested?"已停止反查，保留原目标。":ex.Message;}
   finally{source.Stopped=false;}
  },()=>{
   planningNear=false;
   if(!p.Held||h!=source){Clear();Note("读取点已改变，请重新读取。",true);return;}
   if(error!=null||stopRequested){Note(error??"已停止反查，保留原目标。",!stopRequested);return;}
   if(found==null||found.Rows.Count==0){
    Note(found!=null&&found.Notice!=null?found.Notice:"未搜索到，已保留原目标。");return;
   }
   if(HasTable&&want!=0){criteria.Species=f.Species;speciesQuery=Gen5.Name(want);}
   PresentNearPage(found,oldLimit);
  },true);
 }
 void InstallNearRows(List<Target> source){
  moreWild=false;
  table.BeginUpdate();
  try{
   table.SelectedIndices.Clear();table.VirtualListSize=0;sort=-1;
   rows=new List<Target>(source);table.VirtualListSize=rows.Count;
   LayoutColumns();table.Invalidate();
  }finally{table.EndUpdate();}
  SelectRow(0);if(rows.Count>0)table.EnsureVisible(0);Sync();
 }
 void ExecuteNearSelection(Target selected){
  var preview=nearPage;var anchor=h;
  var now=Criteria().Copy();
  if(HasWild&&!CurrentWildRange(now)){Note("搜索范围已改变，请重新反查。",true);return;}
  now.To=preview.Rule.To;
  if(!now.Allow(selected)){Note("筛选条件已改变，请重新反查。",true);return;}
  // Confirmations pump messages. Only the same selection and working save
  // may be used after control returns to this window.
  int ticket=workId;var session=p;bool saveHere=anchor.WorkingField5;
  if(saveHere||preview.Preferred){
   bool agreed=saveHere?ConfirmField5():ConfirmSeedChange(true);
   if(IsDisposed||Disposing||suiteAway||closing||confirmingClose||busy||!ready||
      ticket!=workId||session!=p||anchor!=h||preview!=nearPage)return;
   if(!p.Live||!p.Held||!p.Responsive||anchor.Field!=preview.Anchor||
      saveHere!=anchor.WorkingField5||Selected()!=selected){
    Note("读取点或选中目标已改变，本次操作已取消。请核对当前列表。",true);return;
   }
   if(!agreed){Note("已取消读档，保留原读取点和所选目标。");return;}
   var check=Criteria().Copy();
   if(HasWild&&!CurrentWildRange(check)){Note("搜索范围已改变，请重新反查。",true);return;}
   check.To=preview.Rule.To;
   if(!check.Allow(selected)){Note("筛选条件已改变，请重新反查。",true);return;}
  }
  Hunt.NearResult armed=null;Target got=null;Exception error=null;
  Log("反查选定  "+route.Name+"  "+selected.Details());
  Work("正在刷取"+Gen5.Name(selected.P.Species),()=>{
   try{
    armed=anchor.ArmNear(preview,selected,()=>stopRequested);
    h=armed.Position;
    if(stopRequested)throw new OperationCanceledException();
    if(armed.First.Advance!=selected.Advance)Report("已核对同一个体，实际需推进 "+armed.First.Advance.ToString("N0")+" 帧。");
    got=h.Execute(armed.First);
   }catch(Exception ex){error=ex;}
   finally{anchor.Stopped=false;h.Stopped=false;}
  },()=>{
   // A verified different shiny has already been handed to the player.
   // Let Finish clear stale controls before any row or stop callback runs.
   if(error is WildKept)throw error;
   if(armed!=null){
    nearPage=null;actuals.Clear();actuals.Add(h.Sample);
    // A walking route can trigger on a different input frame after
    // recalibration. The last-result table must agree with the hit log.
    InstallNearRows(new List<Target>{got??armed.First});
   }
   if(error!=null){
    bool lost=error is Hunt.NearRestoreException||!p.Held;
    if(lost)Clear();
    if(error is Hunt.NearRestoreException){Note(error.Message,true);return;}
    if(stopRequested||error is OperationCanceledException)
     Note(lost?"已停止，已交还手动操作。":"已停止，保留所选目标。");
    else Note(error.Message,true);
    Log("反查未执行完成  "+error.Message);return;
   }
   CompletedTarget(got);
  },true);
 }
}
