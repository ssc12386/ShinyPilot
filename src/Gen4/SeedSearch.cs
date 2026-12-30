using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

sealed partial class HuntPosition {
 internal bool ManualSeedStream;
 const int MaxGiftDraws=48; // Kept in sync with the Lua DRAW guard.

 // The nearby NPCs keep advancing the field RNG after Continue. Look for
 // shiny starter or gift PIDs in a short window past the safe entry margin. Only build
 // a full prediction for a possible shiny, then run all normal filters.
 IEnumerable<StarterTarget> EntryShinies(uint initial,int delay,int end){
  uint s=Jump(initial,BootShift+Offset),low=Starter.Next(s);
  int limit=Math.Min(MaxGiftDraws,end-1-delay);
  for(int i=0;i<=limit;i++){
   uint high=Starter.Next(low);
   if(((low>>16)^(high>>16)^(uint)(Tid^Sid))<8){
    var row=Predict(s,delay);
    row.GiftDraws=i;
    yield return row;
   }
   s=low;low=high;
  }
 }
 // The Platinum briefcase has moving NPCs. A shiny PID lying in the
 // middle of an NPC's multiple draws cannot be selected by a delay alone.
 // Test the nearest short routes in the working copy, and keep the exact
 // party record and state for the user. Long waits always require a click.
 sealed class CaseGap:System.IO.IOException {
  internal CaseGap():base("已从开包前重试。附近人物在同一帧跳过了所选时机，已保留原目标。"){}
 }
 internal bool PlatinumChoice(StarterTarget t){return MovingCase&&t.Scheduled;}
 internal bool IsConfirmed(StarterTarget t){return PlatinumChoice(t)&&CaseKey(t)==confirmedCase;}
#if GEN345
 // Take has undone this attempt. Only lock this candidate after verifying
 // that the same checkpoint is still loaded, just as for a skipped cast.
 internal bool RecordSkippedCase(StarterTarget target,Exception failure){
  if(!(failure is CaseGap)||!PlatinumChoice(target))return false;
  skippedStarts.Add(CaseKey(target));
  return true;
 }
 internal string CaseBlock(StarterTarget t){
  if(!PlatinumChoice(t)||!skippedStarts.Contains(CaseKey(t)))return null;
  return "从开包前重试后，附近人物仍跳过了所选时机。已保留原目标。";
 }
#endif
 bool checkingCase;
 internal Pilot casePilot;
 internal Action<string> caseProgress;
 readonly HashSet<string> skippedStarts=new HashSet<string>();
 string confirmedCase;
 string CaseKey(StarterTarget t){
  return t.ContinueSeed.Value.ToString("X8")+"/"+t.GiftDraws+"/"+t.Species+"/"+t.Pid;
 }
 bool CheckPlatinumStarts(List<StarterTarget> rows,CancellationToken token){
  Pilot p=casePilot;
  if(!MovingCase||!FrameClock||p==null||!p.Live||!p.Held)return false;
  rows.RemoveAll(t=>skippedStarts.Contains(CaseKey(t)));
  var confirmed=rows.FirstOrDefault(t=>CaseKey(t)==confirmedCase);
  if(confirmed!=null){rows.Remove(confirmed);rows.Insert(0,confirmed);return true;}
  int checks=0;
  foreach(var t in rows.Where(x=>!x.SeedBoot.HasValue&&x.Advance<=LabDelay+6000).ToArray()){
   token.ThrowIfCancellationRequested();
   Check(p);
   if(caseProgress==null)caseProgress=text=>{};
   caseProgress("正在核对白金初始搭档 · 第 "+(++checks)+" 个近程时机");
   try{
    checkingCase=true;
    var actual=Take(p,0,token,caseProgress,t);
    token.ThrowIfCancellationRequested();
    if(!actual.Matches(t)||actual.Shiny!=t.Shiny){
     skippedStarts.Add(CaseKey(t));rows.Remove(t);continue;
    }
    CheckResult(t,actual);
    Pilot.Require(p.Call("CASE_KEEP")=="KEPT","未能核对搭档记录。");
    confirmedCase=CaseKey(t);
    rows.Remove(t);rows.Insert(0,t);return true;
   }catch(CaseGap){skippedStarts.Add(CaseKey(t));rows.Remove(t);}
   finally{
    checkingCase=false;
    if(p.Live){
     try{p.Call("UNDO");VerifyReturn(p);}
     finally{if(p.Live)p.Hold();}
    }
   }
  }
  return false;
 }
 internal bool AllowClock,ReturnedFromSeed;
 internal bool AutoSeedList {get{return TimedLab&&!ManualSeedStream&&prefer;}}
 bool prefer;
 internal string SeedNote;
 internal void SetSeedPreference(bool enabled,bool permission,bool shiny){
  prefer=enabled&&shiny&&!Id&&!ManaphyDelivery;
  AllowClock=prefer&&permission&&!ManualSeedStream;
 }
 internal List<StarterTarget> SearchWithSeeds(int range,bool shiny,int nature,int tid,int sid,int minIV,int wanted,
  CancellationToken token,out int count,Func<StarterTarget,bool> include,Action<int,List<StarterTarget>> publish,bool allTimings){
  SeedNote=null;
  if(!ManualSeedStream&&prefer&&shiny&&CanTimeLab){
   token.ThrowIfCancellationRequested();
   int end=Math.Min(range,65001);
   if(castCandidate)BootShift=CastBird?3:2;
   var planned=SearchLab(end,true,nature,minIV,wanted,token,out count,include);
   token.ThrowIfCancellationRequested();
   planned.RemoveAll(t=>t.Unavailable!=null);
   if(AllowClock)CompareStarts(planned,end,nature,minIV,wanted,token,include);
   token.ThrowIfCancellationRequested();
   planned=planned.Where(t=>t.Unavailable==null).OrderBy(t=>ClockCost(t)).ThenBy(t=>t.At).ThenBy(t=>t.Advance).ToList();
#if GEN345
   // A Platinum preview must not open the briefcase, change speed, or
   // try other starters behind the user's back. Validate only after selection.
   if(MovingCase)planned.RemoveAll(t=>CaseBlock(t)!=null);
   bool checkedCase=planned.Count!=0&&IsConfirmed(planned[0]);
#else
   bool checkedCase=planned.Count!=0&&!planned[0].SeedBoot.HasValue&&CheckPlatinumStarts(planned,token);
#endif
   if(planned.Count>0){
    count=planned.Count;TimedLab=true;
    SeedNote=checkedCase?"已核对的目标可直接领取，其余为预测。":planned[0].SeedBoot.HasValue?"已找到更近的启动时间，选中后自动调整游戏副本。":FrameClock?"反查成功，开始后将读档。":"反查成功，请尽快选中并开始。";
    return planned;
   }
  }
  if(!ManualSeedStream)TimedLab=false;
  var rows=Search(range,shiny,nature,tid,sid,minIV,wanted,token,out count,include,publish,allTimings);
  if(!ManualSeedStream&&prefer&&Mode!=Kind.Delivery){
   if(Mode==Kind.Egg&&rows.Count==0)SeedNote="已有蛋的闪光已定。未找到同时满足筛选的结果。";
#if GEN345 && FOURTH
   else if(LocalLake4)SeedNote=rows.Count==0?"当前读取点没有符合条件的暴鲤龙，可扩大帧数范围或放宽个体条件。":
     "已按当前读取点筛选，无需重新进档。暴鲤龙会游动，部分帧无法对话。";
#endif
   else SeedNote=(CanTimeLab?"未找到符合条件的预约":"当前站位无法重现读档")+(rows.Count==0?"，原方式也没有匹配结果。":"，已按原方式搜索。");
  }
  if(ReturnedFromSeed){
   ReturnedFromSeed=false;
   SeedNote=rows.Count==0?"预约未命中，原方式也没有匹配结果。":"预约未命中，已回到原列表。请重新选择目标。";
  }
  return rows;
 }
 bool usingRadio;
 bool directClock;
 int continueSpan;
 string TimeTag(StarterTarget t){
  if(!directClock||!t.SeedBoot.HasValue||t.SeedBoot==frameStart)return "";
  int phase;
  var at=Pilot.FrameTime(t.SeedBoot.Value,labFrameBase+LabDelay-continueSpan,out phase);
  return " TIME"+at.ToString("yyyyMMddHHmmss",System.Globalization.CultureInfo.InvariantCulture);
 }
 bool MovingCase {get{return Mode==Kind.Starter&&Game.Version==Edition.Platinum&&Map==342;}}

 // A Continue redraws each active roamer's route. A rejected route draws
 // again, so the count measured under one seed cannot be reused verbatim.
 int[] arrivalMaps;
 int previousField,observedPaths;
 static int KantoMap(int index){
  if(index<18)return 9+index;
  if(index<21)return 91+index-18;
  return index==21?27:index==22?28:index==23?30:32;
 }
 int RouteCalls(uint seed){
  bool overlap;
  return RouteCalls(seed,out overlap);
 }
 // A roamer on the player's route adds a separate encounter check.
 // Don't advertise a normal wild spread for such a continuation.
 bool RoamerHere(uint seed){
  if(arrivalMaps==null||!Wild||Rod)return false;
  bool overlap;
  return RouteCalls(seed,out overlap)<0||overlap;
 }
 int RouteCalls(uint seed,out bool overlap){
  overlap=false;
  int used=0;
  for(int i=0;i<arrivalMaps.Length;i++){
   if(arrivalMaps[i]==0)continue;
   int map;
   do{
    seed=Starter.Next(seed);
    map=i<2?33+(int)((seed>>16)&15):KantoMap((int)((seed>>16)%25));
    if(++used>64)return -1;
   }while(map==arrivalMaps[i]||map==previousField);
   if(map==Map)overlap=true;
  }
  return used;
 }
 void CaptureRoutes(Pilot p){
  if(!Game.Johto||LakeRed||(!Wild&&Mode!=Kind.Fixed&&!RingDialog))return;
  // LAB_RING measures all draws to the prompt. Only the verified HGSS
  // roamer draws on Continue change with the seed. Keep the walk intact.
  if(RingDialog&&Species!=483&&Species!=484&&Species!=487)return;
  var parts=p.Call("LAB_PATHS").Split(' ');
  if(parts.Length!=8||parts[0]!="PATHS")return;
  int measured=int.Parse(parts[2]);
  previousField=int.Parse(parts[3]);
  arrivalMaps=parts.Skip(4).Select(int.Parse).ToArray();
  observedPaths=RouteCalls(Convert.ToUInt32(parts[1],16));
  // Keep the existing independent NPC calibration on moving maps.
  if(observedPaths<=0||observedPaths!=measured||(RingDialog&&BootShift<measured)){arrivalMaps=null;observedPaths=0;}
 }
 int Arrival(uint initial){
  if(arrivalMaps==null)return BootShift;
  int n=RouteCalls(initial);
  if(n<0)return BootShift;
  if(Rod&&Map==38)return BookWithBird?Math.Max(3,n):n;
  return BootShift-observedPaths+n;
 }
 string EntryToken(uint initial){
  if(arrivalMaps==null)return "";
  int n=RouteCalls(initial);
  return n<0?"":" ENTRY"+n.ToString(System.Globalization.CultureInfo.InvariantCulture);
 }
 // In Gen IV the high byte depends on month * day + minute + second.
 // At any given delay there are at most 119 different sums in this hour.
 // Visit each attainable sum once, nearest delay first. No emulation here.
 double ClockCost(StarterTarget t){
  double estimate=EstimateContinue(t);
  if(directClock&&t.SeedBoot.HasValue&&estimate>=0){
   // No extra emulator process or second field calibration is needed.
   estimate=Math.Max(0,estimate-8-Math.Max(0,trialSeconds));
  }
  if(estimate>=0)return estimate;
  double per=secondsOnMenu>0?secondsOnMenu:0.00075;
  return Math.Max(0,t.Advance-LabDelay)*per+(t.SeedBoot.HasValue&&!directClock?8+Math.Max(0,trialSeconds):0);
 }
 void CompareStarts(List<StarterTarget> planned,int end,int nature,int minIV,int wanted,
    CancellationToken token,Func<StarterTarget,bool> include,bool shiny=true){
  if(!AllowClock||Clock==DateTime.MinValue||labFrameBase<0||end<=LabDelay+64||
     Mode==Kind.Generate||Mode==Kind.Delivery||Mode==Kind.Egg||RingDialog&&!(directClock&&FrameClock&&ClockOffset==0)||usingRadio||
     Encounter!=null&&Encounter.Group=="fossil")return;
  DateTime hour=Clock.Date.AddHours(Clock.Hour);
  // The independent game must boot within this same hour. Hold the date,
  // daylight slot, weekday and encounter table fixed.
  var known=new HashSet<uint>(planned.Select(t=>t.ContinueSeed.Value));
  var stone=InheritedNatures();
  var mt=stone.Length==0?null:new Mt4(0);
  int initial=planned.Count;
  double best=initial==0?Double.PositiveInfinity:planned.Min(t=>ClockCost(t));
  double firstPossible=(directClock?0:8+Math.Max(0,trialSeconds))+Math.Max(0,trialSeconds)+310*secondsPerFrame;
  double unitCost=secondsOnMenu>0?secondsOnMenu:0.0006;
  if(initial>0&&FrameClock&&best<=firstPossible)return;
  for(int d=LabDelay+64;d<end;d+=2){
   if((d&31)<2)token.ThrowIfCancellationRequested();
   int phase;
   var shifted=Pilot.FrameTime(hour,labFrameBase+d,out phase);
   if(phase<26||phase>=58)continue;
   int elapsed=(int)(shifted-hour).TotalSeconds;
   if(elapsed<0||elapsed>=3600)break;
   if(initial>0&&FrameClock&&firstPossible+(d-LabDelay)*unitCost>=best)break;
   // Prefer the minute closest to this game clock, leaving enough time
   // to load without crossing the hour or changing the encounter table.
   for(int sum=0;sum<=118;sum++){
    int mm=Math.Max(Math.Max(0,sum-59),Math.Min(Clock.Minute,sum));
    mm=Math.Max(mm,(elapsed-sum+58)/59);
    if(mm>59||mm>sum)continue;
    int ss=sum-mm;
    if(Wild&&mm==59&&ss>40)continue;
    var at=hour.AddSeconds(mm*60+ss);
    uint seed=Mt4.Seed(at,(uint)d);
    if(known.Contains(seed))continue;
    foreach(var t in (MovingTogepi||MovingCase)&&shiny?EntryShinies(seed,d,end):Booking(seed,d,stone,mt)){
     if(t.NoBite||shiny&&!t.Shiny||nature>=0&&t.Pid%25!=nature||wanted>0&&t.Species!=wanted)continue;
     if(minIV>0&&!t.Pending){
      int perfect=0;
      for(int k=0;k<6;k++)if(((t.Ivs>>(5*k))&31)==31)perfect++;
      if(perfect<minIV)continue;
     }
     t.At=at;t.ContinueSeed=seed;t.FrameClock=true;t.SeedBoot=at.AddSeconds(-elapsed);
     if(Rod&&skippedCasts.Count>0)t.Blocked=BookingBlock(t,Natural);
     if(t.Unavailable!=null||include!=null&&!include(t))continue;
     if(initial>0&&ClockCost(t)>=best)continue;
     known.Add(seed);planned.Add(t);
    }
   }
   if(planned.Count-initial>=8)break;
  }
 }
 // The two field calibrations can consume a different number of draws
 // before the player regains control. Keep the absolute PID/IV draw and
 // use only the remaining part of the measured 12-draw field margin.
 StarterTarget CalibratedGift(HuntPosition other, StarterTarget selected){
  if(!MovingTogepi||!other.MovingTogepi||!selected.Scheduled||other.Booked(selected))return selected;
  uint seed=selected.ContinueSeed.Value;
  int absolute=Arrival(seed)+BookingOffset(seed)+selected.GiftDraws;
  int remaining=absolute-other.Arrival(seed)-other.BookingOffset(seed);
  if(remaining < -12||remaining>MaxGiftDraws)return selected;
  var exact=other.Predict(Jump(seed,absolute),selected.Advance);
  if(!exact.Matches(selected))return selected;
  exact.At=selected.At;exact.ContinueSeed=seed;exact.SeedBoot=selected.SeedBoot;
  exact.FrameClock=selected.FrameClock;exact.GiftDraws=remaining;
  return exact;
 }
 Pilot HitAlternate(Pilot source,StarterTarget selected,CancellationToken token,Action<string> report,Action<Pilot> display){
  Pilot.Require(AllowClock&&TimedLab&&selected.Scheduled&&
#if GEN345
   (selected.Shiny||explicitNear)&&
#else
   selected.Shiny&&
#endif
   selected.FrameClock&&
   selected.SeedBoot.HasValue&&selected.SeedBoot.Value.Date==Clock.Date&&selected.At.Date==Clock.Date&&
   selected.At.Hour==Clock.Hour&&Mt4.Seed(selected.At,(uint)selected.Advance)==selected.ContinueSeed&&
   !source.NewTrainer&&source.Isolated&&Booked(selected),"反查条件变化，请重新筛选。");
  VerifyReturn(source);
  var battery=source.PathIn("before.dsv");
  var saved=source.PathIn("Backup\\original"+System.IO.Path.GetExtension(source.Save));
  Pilot.Require(System.IO.File.Exists(saved)&&Pilot.Hash(saved)==source.SaveHash&&System.IO.File.Exists(battery)
    &&SameBattery(source,battery),"起始存档已变化，已保留原位置。请重新打开保存后的存档。");
  if(directClock&&source.FastCore&&FrameClock&&ClockOffset==0){
    token.ThrowIfCancellationRequested();
    report("已选游戏时间 "+selected.At.ToString("HH:mm:ss")+"，正在核对读档起点");
    Hit(source,selected,token,report);
    source.UseSessionClock(selected.SeedBoot.Value);
    if(HasWildHandoff)return source;
    StarterRecovery="已按 "+selected.At.ToString("HH:mm:ss")+" 读档命中，电脑时间未变。";
    return source;
   }
   var copy=new Pilot{Rom=source.Rom,Isolated=true,StepGrass=StepGrass,Save=saved,RtcStart=selected.SeedBoot,Embedded=source.Embedded};
  bool keep=false;
  source.Hold();
  try{
   token.ThrowIfCancellationRequested();
   report("正在用副本核对反查时间和站位");
   copy.Start(true);
   Pilot.Require(copy.RomHash==source.RomHash&&copy.RunningClock==selected.SeedBoot&&
     copy.FastCore==source.FastCore&&SameBattery(copy,battery),"游戏、内核或副本不符，已保留原位置。");
   copy.ConnectDisplay();if(display!=null)display(copy);
   copy.SkipIntro(token,delegate{});
   token.ThrowIfCancellationRequested();
   var other=Calibrate(copy,Mode,Wild?0:Species,token,report,Encounter,1,false,Natural,!Natural&&HasBirds);
   other.Natural=Natural;other.PhoneRow=PhoneRow;other.TimedLab=true;
   if(other.castCandidate)other.BootShift=other.CastBird?3:2;
   DateTime actualTime;
   Pilot.Require(other.CanTimeLab&&other.Session==copy.Key&&other.Map==Map&&other.Mode==Mode&&other.StepGrass==StepGrass&&other.Tid==Tid&&
      other.Sid==Sid&&other.Team==Team&&other.FrameClock&&other.labFrameBase>=0&&
      other.FrameAt(other.labFrameBase+selected.Advance,out actualTime)&&actualTime==selected.At,
      "读档后时间或站位与原位置不符。已保留原目标。");
   var replay=CalibratedGift(other,selected);
   Pilot.Require(other.Booked(replay)&&replay.Matches(selected),"进图时机与所选目标不符，已保留原位置和目标。");
   other.Hit(copy,replay,token,report);
   if(other.HasWildHandoff){
    // Hand off even if cancellation raced DONE. Keep the source held until
    // explicit close. Never resume, snapshot or journal it on this path.
    keep=true;
    OtherWild=other.OtherWild;WildManual=other.WildManual;
    WildInterrupted=other.WildInterrupted;WildExact=other.WildExact;
    Received=null;MeasuredAdvance=-1;Proof=ProofError=StarterRecovery=null;
    copy.ParkedWild=source;
    copy.Save=source.Save;copy.SaveHash=source.SaveHash;
    copy.RtcStart=source.RtcStart;copy.RtcDay=source.RtcDay;copy.RtcHour=source.RtcHour;
    return copy;
   }
   CheckResult(selected,other.Received);
   token.ThrowIfCancellationRequested();
   source.ResumeGame();VerifyReturn(source);
   Pilot.Require(source.Call("AUTO_SAVE")=="SAVED","原位置快照失败，已取消切换。");
   Journal.Save(source,null,null,"",0,TimeSpan.Zero);
   token.ThrowIfCancellationRequested();
   source.CloseGame();keep=true;
   copy.ParkedWild=source.ParkedWild;source.ParkedWild=null;
   copy.Save=source.Save;copy.SaveHash=source.SaveHash;
   copy.RtcStart=source.RtcStart;copy.RtcDay=source.RtcDay;copy.RtcHour=source.RtcHour;
   Received=other.Received;MeasuredAdvance=other.MeasuredAdvance;Proof=other.Proof;ProofError=other.ProofError;
   StarterRecovery="已在副本命中目标。游戏读档时间 "+selected.At.ToString("yyyy-MM-dd HH:mm:ss")+"，电脑时间未变。";
   try{source.ClearSessions();}catch(System.IO.IOException ex){Journal.Failure("工作副本保留",ex);}
   return copy;
  }finally{
   if(!keep){
    if(display!=null)display(null);
    try{if(copy.Live)copy.CloseGame();}catch(Exception ex){Journal.Failure("关闭反查副本",ex);}
    if(copy.Live){
     // Never drop a live child on a close error. It is not the player feed.
     copy.ParkedWild=source.ParkedWild;source.ParkedWild=copy;
     try{copy.Hold();}catch(Exception ex){Journal.Failure("暂停反查副本",ex);}
    }else try{copy.Detach();copy.ClearSessions();}catch(Exception ex){Journal.Failure("保留反查副本",ex);}
    if(source.Live)source.ResumeGame();
    if(source.Live)VerifyReturn(source);
   }
  }
 }


}
partial class Pilot {
 internal Pilot ParkedWild;
 internal void UseSessionClock(DateTime value){RunningClock=value;}
}
partial class Window {
 bool preferSeeds=true,allowSeedClock=true;
 string SeedFile {get{return System.IO.Path.Combine(Pilot.Root,"seed-search.ini");}}
 void LoadSeedOptions(){
  try{
   if(!System.IO.File.Exists(SeedFile))return;
   var lines=System.IO.File.ReadLines(SeedFile).Take(2).ToArray();
   preferSeeds=lines.Length==0||lines[0]!="current";
   allowSeedClock=preferSeeds&&(lines.Length<2||lines[1]=="allow");
  }catch(Exception ex){Journal.Failure("读取反查设置",ex);}
 }
 Action SeedPanel(System.Windows.Forms.Form d,int y){
  var box=Frame(d);box.SetBounds(12,y,520,76);
  var enabled=new System.Windows.Forms.CheckBox{Name="preferSeeds",Text="优先反查 Seed",Font=Skin.Font(10,true),ForeColor=Skin.Ink,Checked=preferSeeds};
  var shift=new System.Windows.Forms.CheckBox{Name="allowSeedClock",Text="允许调整模拟器时间",Font=Skin.Font(10),ForeColor=Skin.Ink,Checked=allowSeedClock};
  enabled.SetBounds(16,6,190,31);shift.SetBounds(235,6,258,31);
  box.Controls.Add(enabled);box.Controls.Add(shift);
  var line=Caption(box,"",16,39,495,29);
  Action update=()=>{
   shift.Enabled=enabled.Checked;
   if(!enabled.Checked)shift.Checked=false;
   line.Text=!enabled.Checked?"仅用当前进度刷闪。仍可手动选择预约读档。":
     shift.Checked?"必要时用副本调整游戏时间。不会更改电脑时间。":"刷闪优先预约读档，找不到时按原方式推进。保持当前时钟。";
  };
  enabled.CheckedChanged+=(sender,args)=>update();shift.CheckedChanged+=(sender,args)=>update();update();
  return ()=>UseSeedOptions(enabled.Checked,shift.Checked);
 }
 void UseSeedOptions(bool prefer,bool clock){
   if(prefer==preferSeeds&&clock==allowSeedClock)return;
   preferSeeds=prefer;allowSeedClock=preferSeeds&&clock;
   try{System.IO.Directory.CreateDirectory(Pilot.Root);Journal.Write(SeedFile,new[]{preferSeeds?"prefer":"current",allowSeedClock?"allow":"keep"});}
   catch(Exception ex){Journal.Failure("反查设置",ex);Note("本次设置已生效，未能保存到电脑。",true);}
   if(position!=null&&!position.Id&&!busy){
    position.ManualSeedStream=false;
    if(p.Live&&p.Held){SetResults(null);TryAction(()=>Search(false));}
    else ResetValues();
   }
 }
}
