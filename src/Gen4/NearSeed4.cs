using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading;

// Gen IV can enumerate distinct attainable Continue seeds without restarting
// the emulator thousands of times. Only the selected plan is played out.
sealed partial class HuntPosition {
 bool explicitNear;
 // A wild location may be readable even though Continue would put the
 // player somewhere else. Keep the measured field stream in that case.
 internal bool LocalWild4 {get{return Wild&&!CanTimeLab&&!usingRadio;}}
 // The UI must report the same effective bound as the trigger builder.
 internal int ShownWildCap4=-1;
 // This is the measured, paused reading. A moving lake encounter can still
 // be filtered when Continue cannot put the player back on this tile.
 internal bool LocalLake4 {get{return Mode==Kind.Fixed&&Game!=null&&Game.Johto&&Species==130&&Map==88&&
     !usingRadio&&!CanTimeLab&&!TimedLab&&!ManualSeedStream;}}
 internal bool NearFromHere4 {get{return LocalWild4||LocalLake4;}}
 internal bool SingleGrass4 {get{return StepGrass&&!movingField&&(!PredictableGrass||!Birds&&secondsPerAdvance<=0);}}
 internal string FieldLimit4(int cap,bool scheduled){
  if(!Wild||cap<0)return null;
  if(scheduled){
   if(StepGrass&&!movingField&&!PredictableGrass)
    return "走草实测消耗与预测不符，暂不能预约。可改用甜甜香气再读取。";
   if(cap>65000)return "读档延迟最多核对到 65,000 帧。可放宽条件，或按原读取点重新筛选。";
   return null;
  }
  int lower=StepGrass&&!SingleGrass4?Math.Min(Offset,movingField?TurnReserve+3:2):Offset;
  if(cap<lower)return "当前上限低于最短操作时间，请把上限提高到至少 "+lower.ToString("N0")+" 帧。";
  if(QuietScent&&!Birds)return "未测到持续的自然推进，仅核对了甜甜香气第 "+Offset.ToString("N0")+
    " 帧。"+(HasBirds?"可改用聒噪鸟推进。":CanTimeLab?"可用一键反查预约。":"可带已录音的聒噪鸟再读取。");
  if(SingleGrass4)return (!PredictableGrass?"走草消耗与预测不符":"未测到可用的推进")+
    "，仅核对了实测第 "+Offset.ToString("N0")+" 帧。可改用甜甜香气再读取。";
  if(Natural&&Scent&&Game!=null&&!Game.Johto&&firstFieldBattle>=0&&firstFieldBattle<cap-Offset)
   return "转身会提前遇敌，仅查到第 "+(firstFieldBattle+Offset).ToString("N0")+" 帧。可改用录音聒噪鸟。";
  return null;
 }
 internal string WildEmpty4(){
  return FieldLimit4(ShownWildCap4,TimedLab)??"当前条件下没有目标，可扩大范围或放宽筛选";
 }
 internal string NearObstacle(int limit){
  if(Id)return "表里 ID 请使用原有的 ID 搜索。";
  if(ManaphyDelivery)return "原档领到的玛纳霏蛋锁闪，请使用跨档孵闪。";
  if(Mode==Kind.Egg)return "已有蛋的闪光已确定。请用生蛋前的存档反查。";
  if(usingRadio)return "广播遇敌无法从读档还原，请关闭电台再读取。";
  if(NearFromHere4)return null;
  if(!CanTimeLab)return "读档后无法回到当前站位。请在这里用「一键导出」保存，再打开新存档并读取。";
  if(Wild&&StepGrass&&!movingField&&!PredictableGrass)return FieldLimit4(limit,true);
  if(limit<LabDelay+64)return "此处读档至少需要 "+(LabDelay+64).ToString("N0")+" 帧，请提高反查上限。";
  return null;
 }
 internal HuntPosition NearCopy(bool natural){
  var h=(HuntPosition)MemberwiseClone();
  h.Natural=natural;h.SeedNote=null;h.ReturnedFromSeed=false;
  // Search rebuilds the per-frame turn table. Never clear the original
  // while its rows can still be used after a cancellation or empty query.
  h.turnInputs=new Dictionary<int,int>();
  h.ManualSeedStream=false;h.prefer=h.TimedLab=h.AllowClock=h.explicitNear=!NearFromHere4;
  if(NearFromHere4)return h;
  if(h.castCandidate)h.BootShift=h.CastBird?3:2;
  return h;
 }
 internal List<StarterTarget> FindUnderLimit(int cap,bool shiny,int nature,int minIV,int wanted,
      Func<StarterTarget,bool> accept,CancellationToken token,Action<string> report){
  if(NearFromHere4){
   if(TimedLab||AllowClock||cap<0||cap>3000000)throw new InvalidOperationException("当前读取点的查询设置已改变，请重新读取。");
   token.ThrowIfCancellationRequested();
   report("正在从当前读取点查找，不读档、不调时");
   int total;
   var listHere=Search(cap+1,shiny,nature,-1,-1,minIV,wanted,token,out total,accept,null,false);
   // StepGrass builds its trigger lookup after the prediction workers finish.
   // Do this check here instead of inside the per-row worker.
   int keep=0;
   for(int i=0;i<listHere.Count;i++){
    if((i&511)==0)token.ThrowIfCancellationRequested();
    var row=listHere[i];
    if(row.Scheduled||row.NoBite||row.Unavailable!=null||row.Advance>cap||
      DispatchAt(row.Advance)<0||MissedRow(row,Natural,PhoneRow)!=null||WalkBlock(row.Advance,Natural,PhoneRow)!=null)continue;
    listHere[keep++]=row;
   }
   if(keep<listHere.Count)listHere.RemoveRange(keep,listHere.Count-keep);
   token.ThrowIfCancellationRequested();
   return listHere;
  }
  // The visible bound is inclusive. The menu takes 16-bit delay values
  // and the normal replay path only accepts the safe part through 65000.
  int end=Math.Min(cap,65000)+1,count;
  token.ThrowIfCancellationRequested();
  report("正在核对存档和读档延迟");
  Func<StarterTarget,bool> allowed=t=>t.Advance<=cap&&t.GiftDraws<=cap-t.Advance&&
    t.Unavailable==null&&CaseBlock(t)==null&&BookingBlock(t,Natural)==null&&(accept==null||accept(t));
  var list=SearchLab(end,shiny,nature,minIV,wanted,token,out count,allowed);
  token.ThrowIfCancellationRequested();
  // Keep the day, encounter slot, season and party unchanged. A successful
  // appointment is not allowed to fall through to the original long search.
  if(FrameClock&&ClockOffset==0&&labFrameBase>=0){
   report("正在反查 "+cap.ToString("N0")+" 帧内的启动种子");
   CompareStarts(list,end,nature,minIV,wanted,token,allowed,shiny);
  }
  token.ThrowIfCancellationRequested();
  return list.Where(t=>t.Unavailable==null&&t.Advance<=cap)
    .OrderBy(t=>t.Advance).ThenBy(t=>t.GiftDraws).ThenBy(t=>t.SeedBoot.HasValue).ToList();
 }
}
partial class Window {
 void BeginNearSeed(int cap,int want){
  if(busy||!p.Live||!p.Held||page==3||position==null)return;
  if(bookedEggs!=null){Note("已有多枚目标蛋，请先取消批量选择。",true);return;}
  if(cap<minFrame||cap<0||cap>3000000){Note("反查上限不能小于筛选的最小帧数。",true);return;}
  var anchor=position;
  bool here=anchor.NearFromHere4;
  if(anchor.LocalLake4&&(page!=1||anchor.Mode!=Mode||SelectedEncounter==null||SelectedEncounter.Species!=130||
      (want!=0&&want!=130)||p.Game!=anchor.Game)){
   Note("定点目标已改变，请重新读取当前位置。",true);return;
  }
  if(anchor.LocalWild4&&(page!=0||anchor.StepGrass!=FieldGrass||anchor.Mode!=Mode)){
   Note("遇敌方式已改变，请重新读取当前位置。",true);return;
  }
  if(here&&advanceChoice==2&&!anchor.HasBirds){Note("未找到录好音的聒噪鸟，请切换到读内存推进后重新读取。",true);return;}
  bool only=shiny.Checked;
  int natureIndex=nature.SelectedIndex-1,minIv=ivCount.SelectedIndex;
  var rule=Conditions();
  Func<StarterTarget,bool> accept=t=>(want==0||t.Species==want)&&!t.NoBite&&(!only||t.Shiny)
    &&(natureIndex<0||t.Pid%25==natureIndex)&&(minIv<=0||t.Pending||Enumerable.Range(0,6).Count(i=>((t.Ivs>>(5*i))&31)==31)>=minIv)&&rule(t);
  var current=here?null:matches.Where(t=>t.Advance<=cap&&t.GiftDraws<=cap-t.Advance&&
    t.Unavailable==null&&accept(t)).OrderBy(t=>t.Advance).ToList();
  if(current!=null&&current.Count!=0){
   localPool=null;SetResults(current);RefreshTargets();SelectNearRow(0);
   Note(NearMessage(current[0].Advance,cap)+(current[0].Scheduled?" 刷取时按所选种子读档。":" 当前起点可用。"));return;
  }
  string reason=anchor.NearObstacle(cap);
  if(reason!=null){Note(reason,true);return;}
  int farther=-1;
  if(here){
   // We may already have a matching, reachable row above the new cap.
   // Never claim this is the earliest possible result or change selection.
   foreach(var row in matches.Take(2048)){
    if(row.Advance<=cap||row.Scheduled||row.Unavailable!=null||row.Blocked!=null||!accept(row))continue;
    if(anchor.DispatchAt(row.Advance)<0||anchor.WalkBlock(row.Advance,anchor.Natural,anchor.PhoneRow)!=null)continue;
    farther=row.Advance;break;
   }
  }
  var candidate=anchor.NearCopy(advanceChoice==1);
  if(here)candidate.PhoneRow=candidate.SupportsPhone?phoneRow:0;
  List<StarterTarget> found=null;
  cancel=new CancellationTokenSource();var token=cancel.Token;
  Run((here?"正在从当前读取点查找 ":"正在反查 ")+cap.ToString("N0")+" 帧以内的目标",()=>{
   try{
    anchor.Check(p);
    found=candidate.FindUnderLimit(cap,only,natureIndex,minIv,want,accept,token,Progress);
    token.ThrowIfCancellationRequested();anchor.Check(p);
    return "";
   }catch(OperationCanceledException){return "已停止反查，保留原目标。";}
  },notice=>{
   if(notice.Length!=0||token.IsCancellationRequested){Note("已停止反查，保留原目标。");return;}
   if(!ReferenceEquals(position,anchor)||!p.Live||!p.Held||anchor.Session!=p.Key)return;
   if(found==null||found.Count==0){
    string reason4=candidate.FieldLimit4(cap,!here);
    if(reason4!=null)Note(reason4+" 已保留列表。");
    else if(here&&farther>=0)Note(cap.ToString("N0")+" 帧内没有目标。已保留列表，可把上限提高到 "+farther.ToString("N0")+" 帧。");
    else Note(here?"当前读取点在 "+cap.ToString("N0")+" 帧内无可用目标。已保留列表，可提高上限或重新筛选。":"未搜索到，已保留原目标。");return;
   }
   candidate.ShownWildCap4=cap;
   position=candidate;localPool=null;table.MultiSelect=false;
   SetResults(found);RefreshTargets();SelectNearRow(0);
   if(here){
    if(candidate.LocalLake4){
     Note("已从当前读取点找到 "+found.Count.ToString("N0")+" 个预测个体。暴鲤龙会游动，结果以实际遇敌为准。");
     Journal.Event("原地查找","红色暴鲤龙 上限 "+cap+" 结果 "+found.Count+" 最近 "+found[0].Advance);
     return;
    }
    string method=candidate.StepGrass?"草丛走动":candidate.Scent?"甜甜香气":"钓鱼";
    Note(candidate.FieldLimit4(cap,false)??(method+" · 从当前读取点找到 "+found.Count.ToString("N0")+" 个目标，不读档、不调时。"));
    Journal.Event("原地查找",method+" 上限 "+cap+" 结果 "+found.Count+" 最近 "+found[0].Advance);
    return;
   }
   Note(NearMessage(found[0].Advance,cap)+" 刷取时按所选种子读档。");
   Journal.Event("一键反查","上限 "+cap+" 结果 "+found.Count+" 最近 "+found[0].Advance+" 种子 "+found[0].ContinueSeed.Value.ToString("X8"));
  });
 }
 void SelectNearRow(int index){
  if(index<0||index>=matches.Count)return;
  table.SelectedIndices.Clear();table.Items[index].Selected=true;table.Items[index].Focused=true;
  table.EnsureVisible(index);Sync();
 }
}
