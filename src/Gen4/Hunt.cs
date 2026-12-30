using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;

sealed partial class HuntPosition {
 public uint Seed,Delay,EggSeed;
 string phrase="";
 public int Tid,Sid,Offset,Species,SyncNature=-1,MtIndex;
 public string Hash,Session,MtState,Proof,ProofError;
 public Kind Mode;
 public Game4 Game=Game4.All[0];
 int latestSummaryAdvance;
 public int PhoneRow,Map=-1,MeasuredAdvance=-1;
 public int? SampleItem {get;private set;}
 public int? SampleLevel {get;private set;}
 public bool KnownItem {get{return Wild||StageGift||Mode==Kind.Delivery||
   (Mode==Kind.Fixed&&Game.Jp&&!Game.DP&&(Species==250||Species==492||Species==143));}}
 internal void CheckResult(StarterTarget expected,StarterTarget actual){
  Pilot.Require(actual.Matches(expected)&&actual.Shiny==expected.Shiny,"实测种类、形态、PID、闪光或个体值不符，已回退。");
  if(Id)return;
  if(expected.Pending){
   Pilot.Require(actual.OriginalPid==expected.OriginalPid,"实际待领蛋与所选 PID 不符，已回退。");return;
  }
  if(actual.StoredSex>=0){
   int sex=expected.Gender=="雄"?0:expected.Gender=="雌"?1:2;
   Pilot.Require(actual.StoredSex==sex,"实际性别与预测不符，已回退。");
  }
  if(actual.Raw!=null)Pilot.Require(actual.Ability==DisplayDex.Ability(expected),"实际特性与预测不一致，已回退。");
  if(expected.Level>0&&actual.Level>0)
   Pilot.Require(expected.Level==actual.Level,"实际等级 "+actual.Level+" 与预测 "+expected.Level+" 不符，已回退。");
  if(KnownItem||actual.Egg)Pilot.Require(actual.Item==expected.Item,"实际携带道具与预测不符，已回退。");
 }
 public StarterTarget Received;
 // This encounter is kept for manual play, never as proof of a match.
 internal StarterTarget OtherWild;
 internal bool WildManual,WildInterrupted,WildExact;
 internal bool HasWildHandoff {get{return OtherWild!=null||WildInterrupted;}}
 StarterTarget InterruptedWild(StarterTarget expected,string reply){
  // The bridge releases the inputs first. An unverified reply is not
  // authorization to commit, undo, or destroy an alternate session.
  WildInterrupted=true;WildExact=false;OtherWild=null;WildManual=false;
  Received=null;MeasuredAdvance=-1;Proof=ProofError=StarterRecovery=null;
  if(reply==null||!reply.StartsWith("KEPT_WILD ",StringComparison.Ordinal)||reply.Length!=282)return null;
  StarterTarget seen;
  try{seen=Starter.ReadParty(reply.Substring(10));}
  catch(InvalidDataException){return null;}
  catch(FormatException){return null;}
  if(seen.Egg||seen.Species<1||seen.Species>493||seen.Tid!=Tid||seen.Sid!=Sid||!seen.Shiny)return null;
  OtherWild=seen;WildManual=true;
  try{CheckResult(expected,seen);WildExact=true;}catch(InvalidDataException){}
  return seen;
 }
 string EndWild(Pilot p,bool cancel){
  if(!cancel)try{File.WriteAllText(p.PathIn("stop-hunt"),"stop");}catch(IOException){}catch(UnauthorizedAccessException){}
  try{return p.Call(cancel?(p.ClosingSession?"CANCEL_WILD_EXIT":"CANCEL_WILD"):"ABORT_WILD");}
  catch(Exception){return null;}
 }
 bool KeepOtherWild(Pilot p,StarterTarget expected,StarterTarget actual){
  if(WildInterrupted)return true;
  if(Mode!=Kind.Grass||Game.Code!="CPUJ"||actual==null||actual.Egg||
     actual.Raw==null||!actual.Shiny)return false;
  try{CheckResult(expected,actual);return false;}
  catch(InvalidDataException){
   OtherWild=actual;Received=null;MeasuredAdvance=-1;Proof=ProofError=StarterRecovery=null;
   // Take already obtained a fresh, validated raw encounter. With raw set,
   // STOP only releases the controls. Never UNDO or COMMIT this battle.
   try{WildManual=p.Call("STOP")=="MANUAL";}catch(Exception){WildManual=false;}
   return true;
  }
 }
 public StaticEncounter Encounter;
 public Area4 Area;
 public DateTime Clock;
 public int ClockOffset;
 DateTime? frameStart;
 int labFrameBase=-1,idFirstFrame=-1;
 public bool FrameClock {get{return frameStart.HasValue;}}
 // The DS periodically polls the RTC. Keep the part of each second where
 // even the previous poll has already switched to the new value.
 bool FrameAt(long frame,out DateTime at){
  int phase;at=Pilot.FrameTime(frameStart.Value,frame,out phase);
  return phase>=26&&phase<58&&at.Year<=Pilot.ClockYearLimit;
 }
 int HourShift(DateTime clock){return FrameClock?(labFrameBase>=0?0:999):(int)Math.Round((clock-DateTime.Now).TotalHours);}
 StarterTarget first,second;
 bool foreign,chatter;
 internal int LowerSlot {get;private set;}
 internal int BirdSlot {get;private set;}
 bool adjacent;
 public string BirdSlots {get;private set;}
 public string ActiveBirdSlots {get{return !chatter?"":adjacent?BirdSlot+"、"+(BirdSlot+1):BirdSlot.ToString();}}
 public bool HasBirds {get{return chatter;}}
 public bool PairWithoutCry {get;private set;}
 public string MissingBirds {get{
  if(PairWithoutCry)return "队伍中有聒噪鸟，但没有录音。请在游戏中使用「喋喋不休」录音后重新读取。";
  if(Team<2)return "切换能力页需要至少两名队员，其中一只是有录音的聒噪鸟。也可选择自然推进。";
  return "队伍中需要一只有录音的聒噪鸟，位置不限。也可选择自然推进。";
 }}
 internal void PlanBirds(bool[] slots,bool recorded){
  // Prefer two consecutive cries. With a gap, going to the adjacent
  // summary and back costs two switches, independent of the gap length.
  var found=Enumerable.Range(1,slots.Length).Where(i=>slots[i-1]).ToArray();
  BirdSlots=string.Join("、",found);
  PairWithoutCry=found.Length>0&&!recorded;
  chatter=recorded&&slots.Length>=2&&found.Length>0;
  int pair=found.FirstOrDefault(i=>i<slots.Length&&slots[i]);
  adjacent=pair>0;
  BirdSlot=adjacent?pair:found.FirstOrDefault();
  LowerSlot=adjacent?pair:Math.Max(1,BirdSlot-1);
 }
 void CheckBirds(string lead,string others,bool recorded){
  var members=(lead+","+others).Split(',');
  Pilot.Require(members.Length==Team,"队伍数量已变化，请重新读取当前位置。");
  PlanBirds(members.Select(raw=>Starter.ReadParty(raw)).Select(m=>m.Species==441&&!m.Egg).ToArray(),recorded);
 }
 string ChatCommand {get{return " CHAT"+LowerSlot+BirdSlot;}}
 public bool Natural;
 internal bool Birds {get{return chatter&&!Natural;}}
 bool castCandidate,eggBird,eggFollower;
 bool FollowEgg {get{return Mode==Kind.Generate&&eggFollower&&Everstone&&!foreign;}}
 public bool CanTuneEgg {get{return Mode==Kind.Generate&&eggBird&&Everstone&&!foreign;}}
 bool CastBird {get{return castCandidate&&!Natural;}}
 public bool BookWithBird {get{return castCandidate&&BootShift==3;}}
 public bool CastChoiceChanged(bool natural){return TimedLab&&castCandidate&&BookWithBird==natural;}
 readonly HashSet<uint> skippedCasts=new HashSet<uint>();
 public string BookingBlock(StarterTarget target,bool natural){
  if(CastChoiceChanged(natural))return "钓鱼预约推进方式已改变，请重新筛选。";
  return Rod&&BootShift==2&&target.ContinueSeed.HasValue&&skippedCasts.Contains(target.ContinueSeed.Value)?
    "实测进图时已越过这次抛竿的时机。":null;
 }
 public bool Id {get{return Mode==Kind.Id;}}
 public bool Rod {get{return Mode==Kind.OldRod||Mode==Kind.GoodRod||Mode==Kind.SuperRod;}}
 public bool Scent {get{return Mode==Kind.Grass&&!StepGrass||Mode==Kind.Surf;}}
 public bool SupportsPhone {get{return Game.Johto&&!RingDialog&&(Area==null||!Area.Safari)&&(Mode==Kind.Fixed||Mode==Kind.Gift||Mode==Kind.Generate||Scent);}}
 public int VerifiedCast=-1;
 double trialSeconds,secondsPerFrame,secondsPerAdvance,secondsOnMenu;
 int eggSteps;
 double FirstEggCheck(int advance){
  if(secondsPerFrame<=0||eggSteps<=0)return -1;
  return (eggSteps*16.0+Math.Max(0,advance)*(Game.Johto?1539.0:60))*secondsPerFrame;
 }
 public double EstimateContinue(StarterTarget t){
  double finish=Mode==Kind.Generate?FirstEggCheck(0):trialSeconds;
  if(finish<=0)return -1;
  if(MovingCase)finish+=(33+t.GiftDraws)*(secondsPerAdvance>0?secondsPerAdvance:8*secondsPerFrame);
  if(MovingTogepi)finish+=(12+t.GiftDraws)*(secondsPerAdvance>0?secondsPerAdvance:24*secondsPerFrame)+(!FrameClock?310*secondsPerFrame:0);
  if(t.SeedBoot.HasValue)return 8+2*finish+310*secondsPerFrame+Math.Max(0,t.Advance-LabDelay)*(secondsOnMenu>0?secondsOnMenu:0.0006);
  if(!FrameClock)return Math.Max(0,(t.At-DateTime.Now).TotalSeconds)+finish;
  return secondsOnMenu>0?finish+310*secondsPerFrame+Math.Max(0,t.Advance-LabDelay)*secondsOnMenu:-1;
 }
 public double Estimate(int advance,bool natural,int phone){
  int n=DispatchAt(advance);
  if(n<0||Mode==Kind.Delivery)return -1;
  if(Mode==Kind.Generate)return FirstEggCheck(n);
  if(trialSeconds<=0)return -1;
  if(Id)return FrameClock?trialSeconds*(1+n/(double)Math.Max(1,Offset)):trialSeconds+n/60.0;
  bool turning=Mode==Kind.Grass||Mode==Kind.Surf;
  if(Rod&&advance==VerifiedCast)return trialSeconds;
  if(n==0)return VerifiedCast>Offset?-1:trialSeconds;
  if(secondsPerFrame<=0)return -1;
  double finish=VerifiedCast>Offset?0:trialSeconds;
  if(phone>0&&Game.Johto&&(Mode==Kind.Fixed||Mode==Kind.Gift))
   return finish+1539.0*n*secondsPerFrame;
  if(phone>0&&SupportsPhone&&turning){
   // Baseline only. Optional detours depend on the particular route.
   int calls=n>=100?2:1;
   int turns=Math.Max(0,n-OpeningAdvance-2*calls);
   if(turns>0&&secondsPerAdvance<=0)return -1;
   return finish+(248+335+1564*calls)*secondsPerFrame+turns*secondsPerAdvance;
  }
  if(HasBirds&&!natural){
   int spacing=Game.Johto?12:Game.DP?10:8;
   int switches=(Mode==Kind.Egg?0:BirdSlot-1)+Math.Max(0,n-1)*(adjacent?1:2);
   // The faster tab has an entry cost. Short hunts stay on the first tab.
   // During a live run the UI replaces this estimate with observed progress.
   int warmup=BirdSlot+(adjacent?3:7);
   int fast=n>=64?Math.Max(0,switches-warmup):0;
   int tabs=fast>0?(Game.Johto?44:88):0;
   return finish+((turning?1028:860)+tabs+spacing*(double)(switches-fast)+(Game.Johto?8:6)*(double)fast)*secondsPerFrame;
  }
  if(secondsPerAdvance<=0)return -1;
  return finish+(turning?583*secondsPerFrame:0)+Math.Max(0,n-OpeningAdvance)*secondsPerAdvance;
 }
 void Measure(Pilot p,CancellationToken token){
  token.ThrowIfCancellationRequested();
  bool walk=Scent;
  var timer=System.Diagnostics.Stopwatch.StartNew();
  // A trial encounter already confirmed the move. Sample the menu exit
  // and ambient draws without turning into a second wild encounter.
  var detail=p.Call(StandardField?(walk?"PACE SCENT":"PACE LAND"):(walk?"PACE WALK":"PACE IDLE")).Split(' ');
  timer.Stop();
  token.ThrowIfCancellationRequested();
  Pilot.Require(Convert.ToUInt32(detail[5],16)==Seed,"测速后未能恢复本次起点，已停止。");
  if((Game.Johto&&Mode==Kind.Starter&&Team==0&&Map==61||RingDialog)&&detail[1]==detail[2]){
   // Confirm a stationary lab over a longer replay before blocking waits.
   var longer=p.Call("PACE LAB").Split(' ');
   token.ThrowIfCancellationRequested();
   Pilot.Require(Convert.ToUInt32(longer[5],16)==Seed,"研究所复测后起点发生变化，请重新读取。");
   StillLab=longer[1]==longer[2]&&longer[2]==longer[5];
  }
  movingCynthia=Mode==Kind.Gift&&Species==175&&Game.Version==Edition.Platinum&&Map==65&&detail[1]!=detail[2];
  if(StandardField)ReadFieldPace(detail);
  if(!p.NewTrainer&&!usingRadio&&(Wild||Mode==Kind.Egg||Mode==Kind.Starter||Mode==Kind.Roamer||Mode==Kind.Fixed||Mode==Kind.Gift&&Encounter!=null)){
   var boot=p.Call(Rod&&Game.Johto&&Map==38?"LAB_ROD":RingDialog?"LAB_RING":LakeRed?"LAB_LAKE":Scent?"LAB_SCENT":MovingCase||MovingTogepi?"LAB_FIELD":(Mode==Kind.Fixed||MovingGift)&&Game.Johto&&(detail[1]!=detail[2]||Mode==Kind.Gift&&(Map==158||MovingTogepi))?"LAB_FIELD":"LAB").Split(' ');
   if(boot.Length==4&&boot[0]=="LAB"&&Clock!=DateTime.MinValue){
    int offset=HourShift(Clock);
    if(Math.Abs(offset)<169){
     ClockOffset=offset;LabDelay=int.Parse(boot[1]);BootShift=int.Parse(boot[3]);
     // Use the optional summary only for the observed Route 34 two/three-draw case.
     castCandidate=castCandidate&&BootShift==2;
     if(CastBird)BootShift=3;
     CaptureRoutes(p);
     if(StandardField&&Scent)movingField=ambientField&&BootShift>0;
     directClock=FrameClock&&p.FastCore&&p.Call("LAB_CLOCK")=="YES";
     continueSpan=int.Parse(boot[2]);
    }
   }
  }
  if(!Game.Johto&&!StandardField&&walk&&Natural&&detail.Length>6){
   // In a stationary patch of grass, two opposite turns can both
   // cause the same battle. Do not offer a prediction beyond that
   // barrier unless passive NPC movement was also actually observed.
   var second=p.Call("PACE CHECK").Split(' ');
   token.ThrowIfCancellationRequested();
   Pilot.Require(Convert.ToUInt32(second[5],16)==Seed,"转身复测后无法恢复读取点。");
   var common=detail.Skip(6).Intersect(second.Skip(6)).ToArray();
   if(common.Length>0){
    var idle=p.Call("PACE REST").Split(' ');
    token.ThrowIfCancellationRequested();
    Pilot.Require(Convert.ToUInt32(idle[5],16)==Seed,"静止复测后无法恢复读取点。");
    if(idle[1]==idle[2]&&idle[1]==detail[1]&&idle[1]==second[1]){
     foreach(string interval in common){
      var edges=interval.Split(':');
      int low=int.Parse(edges[0]);
      if(edges.Length==1)turnGaps[low]="两次转身都跳过了该帧。";
      else if(int.Parse(edges[1])-low>8)firstFieldBattle=Math.Min(firstFieldBattle,low);
     }
    }
   }
  }
  if(Game.Johto&&walk&&detail.Length>6){
   // Compare the standard and reverse-first turn sequences from slot 7.
   // Only mark a gap if both real replays passed over the same advance.
   token.ThrowIfCancellationRequested();
   var secondPass=p.Call("PACE CHECK").Split(' ');
   token.ThrowIfCancellationRequested();
   Pilot.Require(Convert.ToUInt32(secondPass[5],16)==Seed,"复测后未能恢复本次起点，已停止。");
   for(int i=6;i<detail.Length;i++)if(Array.IndexOf(secondPass,detail[i],6)>=6){
    var endpoints=detail[i].Split(':');
    int left=int.Parse(endpoints[0])-(endpoints.Length==1?1:0);
    int right=endpoints.Length==1?left+2:int.Parse(endpoints[1]);
    Pilot.Require(left>=0&&right>left&&right-left<=128,"转向复测区间异常。");
    string note="转向复测均从 "+left+" 到 "+right+"。可在选项中指定宝可齿轮电话行，或用聒噪鸟推进。";
    for(int n=left+1;n<right;n++)turnGaps[n]=note;
    if(right-left>2)battleGaps.Add(Tuple.Create(left,right));
   }
  }
  int frames=int.Parse(detail[3]);
  secondsPerFrame=timer.Elapsed.TotalSeconds/(frames+int.Parse(detail[4]));
  // Loading the snapshot twice costs about as much as a short idle probe.
  // Only the time spent actually advancing scales with the target distance.
  int fieldMs;
  if(Mode==Kind.Starter&&Game.Code=="CPUJ"&&detail.Length==7&&int.TryParse(detail[6],out fieldMs)&&fieldMs>0)
   secondsPerFrame=fieldMs/(1000.0*frames);
  if(FrameClock&&CanTimeLab){
   token.ThrowIfCancellationRequested();
   int ms=int.Parse(p.Call("PACE CLOCK"));
   if(ms>0)secondsOnMenu=ms/1024000.0;
   token.ThrowIfCancellationRequested();
  }
  uint firstValue=Convert.ToUInt32(detail[0],16),test=Seed;
  if(walk)for(int i=0;i<=128;i++,test=Starter.Next(test))if(test==firstValue){OpeningAdvance=i;break;}
  test=Convert.ToUInt32(detail[1],16);
  uint end=Convert.ToUInt32(detail[2],16);
  // One pending field update alone does not establish a sustained rate.
  for(int i=0;i<=4096;i++,test=Starter.Next(test))if(test==end){
   if(i>=2)secondsPerAdvance=secondsPerFrame*frames/i;
   break;
  }
 }
 public int Team,LeadAbility,OpeningAdvance;
 readonly List<Tuple<int,int>> battleGaps=new List<Tuple<int,int>>();
 readonly Dictionary<int,string> turnGaps=new Dictionary<int,string>();
 public bool StillLab {get;private set;}
 public bool TimedLab;
 public int LabDelay {get;private set;}
 public int BootShift {get;private set;}
 public bool CanTimeLab {get{return LabDelay>0;}}
 StarterTarget lastLab;
 // A timed row is measured from Continue, not from the live field LCG.
 // Each additional second affords more preparation time for late delays.
 // Use at most one real minute and a bounded number of rows for plain searches.
 int[] InheritedNatures(){
  var eligible=new List<int>();
  if(Mode==Kind.Generate&&Everstone&&!foreign){
   var source=first.Species==132?first:second.Species==132?second:first.Gender=="雌"?first:second;
   foreach(var parent in new[]{first,second}){
    int nature=(int)(parent.Pid%25);
    if(parent.Item==229&&(Game.Johto||parent==source)&&!eligible.Contains(nature))eligible.Add(nature);
   }
  }
  return eligible.ToArray();
 }
 // NPCs and other roamers can consume additional draws for a specific
 // Continue seed. Keep measurements strictly local to this read and target.
 readonly Dictionary<uint,int> releaseOffsets=new Dictionary<uint,int>();
 public bool StageGift {get{return Mode==Kind.Gift&&Game.Johto&&Game.Jp&&(Map==521||Map==522)&&(Species==483||Species==484||Species==487);}}
 bool RingDialog {get{return Mode==Kind.Gift&&Map==522&&Game.Johto&&Game.Jp;}}
 bool LakeRed {get{return Mode==Kind.Fixed&&Species==130&&Map==88&&Game.Johto&&Game.Jp;}}
 // Raikou is created first in the Burned Tower. Its four personality/IV
 // draws are followed by one or more route draws before Entei is created.
 // The game's sixteen Johto route indices correspond to map IDs 33..48.
 int excludedRoutes;
 internal bool TowerEntei {get{return Mode==Kind.Roamer&&Game.Johto&&Map==217&&Species==244;}}
 internal void SetTowerRoutes(int current,int previousMap){
  Pilot.Require(current>=0&&current<16,"雷公的游走位置无效，请确认使用的是烧焦塔首次放出前的存档。");
  excludedRoutes=1<<current;
  if(previousMap>=33&&previousMap<=48)excludedRoutes|=1<<(previousMap-33);
 }
 bool RouteRejected(uint draw){
  return (excludedRoutes&(1<<(int)((draw>>16)&15)))!=0;
 }
 int EnteiOffset(uint beforeRaikou){
  uint route=Jump(beforeRaikou,5);
  int consumed=5;
  while(RouteRejected(route)){route=Starter.Next(route);consumed++;}
  return consumed;
 }
 // For an ordinary field target the displayed frame is the PID start.
 // A zero-wait release retains the full route reroll chain at calibration.
 internal int DispatchAt(int frame){
  if(StepGrass)return GrassTrigger(frame);
  if(TowerEntei&&frame>Offset)return frame-5;
  return frame-Offset;
 }
 internal int BookingOffset(uint initial){
  if(movingField)return FieldOffset(initial);
  if(StepGrass)return GrassRolls(Jump(initial,Arrival(initial)));
  if(LakeRed)return 0;
  int measured;
  if(Mode==Kind.Delivery)return deliveryShift;
  if(Mode==Kind.Roamer&&releaseOffsets.TryGetValue(initial,out measured))return measured;
  return TowerEntei?EnteiOffset(Jump(initial,BootShift)):Offset;
 }
 IEnumerable<StarterTarget> Booking(uint initial,int delay,int[] stone,Mt4 mt){
  if(Mode==Kind.Delivery){
   var entry=DeliveryAt(Jump(initial,deliveryShift+BootShift),delay);
   if(!RangerEgg||!entry.Shiny)yield return entry;
   yield break;
  }
  if(RoamerHere(initial))yield break;
  if(StepGrass&&((!PredictableGrass&&!movingField)||BookingOffset(initial)<0))yield break;
  if(Mode!=Kind.Generate){yield return Predict(Jump(initial,BookingOffset(initial)+Arrival(initial)),delay);yield break;}
  if(stone.Length==0){yield return Predict(Mt4.First(initial),delay);yield break;}
  // The field RNG decides whether a nature is inherited. The inheritance
  // branch stops at the first matching MT output for the chosen parent.
  mt.Reset(initial);
  int remaining=(1<<stone[0])|(stone.Length==2?1<<stone[1]:0);
  for(int draw=1;remaining!=0&&draw<=624;draw++){
   uint pid=mt.Next();
   int mask=1<<(int)(pid%25);
   if(draw==1)yield return Predict(pid,delay);
   if((remaining&mask)==0)continue;
   remaining&=~mask;
   if(draw>1){
    var result=Predict(pid,delay);
    result.StoneDraw=draw;yield return result;
   }
  }
 }
 // The selected first egg consumes at least one MT value. StoneDraw is
 // one-based and includes values rejected during inheritance. Do not load
 // a second Continue seed or earlier pickups would be lost.
 internal IEnumerable<StarterTarget> FollowingEggs(StarterTarget firstEgg,int range){
  Pilot.Require(Mode==Kind.Generate&&TimedLab&&CanTimeLab&&firstEgg!=null&&firstEgg.Pending&&
    firstEgg.Scheduled&&Booked(firstEgg),"请先选择本次预约的第一颗蛋。");
  var stream=new Mt4(firstEgg.ContinueSeed.Value);
  for(int n=0;n<Math.Max(1,firstEgg.StoneDraw);n++)stream.Next();
  for(int n=0;n<range;n++)yield return Predict(stream.Next(),n);
 }
 internal void CheckEggQueue(StarterTarget[] eggs,int range,CancellationToken token,bool validateStream=true){
  Pilot.Require(Mode==Kind.Generate&&range>0&&eggs.Length>0&&eggs.Length<=6-Team,"请检查生蛋模式、搜索范围和队伍空位。");
  Pilot.Require(eggs.All(e=>e!=null&&e.Pending&&e.Egg&&e.Tid==Tid&&e.Sid==Sid)&&
    eggs[0].Scheduled==TimedLab&&eggs.Skip(1).All(e=>!e.Scheduled),"多颗蛋须在同一次游戏进度中领取，不能混用不同预约。");
  int previous=-1;
  for(int n=TimedLab?1:0;n<eggs.Length;n++){
   Pilot.Require(eggs[n].Advance>previous&&eggs[n].Advance<range,"目标蛋顺序或最大帧数已变更，请重新选择。");
   if(Game.Johto&&eggs[n].Advance>previous+1)
    Pilot.Require(PhoneRow>=0&&PhoneRow<=6,"请使用自动电话推进或选择第 1 至 6 行联系人。");
   previous=eggs[n].Advance;
  }
  if(!validateStream||!TimedLab||eggs.Length==1)return;
  int next=1;
  foreach(var candidate in FollowingEggs(eggs[0],range)){
   if((candidate.Advance&511)==0)token.ThrowIfCancellationRequested();
   if(candidate.Advance!=eggs[next].Advance)continue;
   Pilot.Require(candidate.Matches(eggs[next])&&candidate.OriginalPid==eggs[next].OriginalPid,"后续蛋和首颗预约不对应，请重新选择。");
   if(++next==eggs.Length)return;
  }
  throw new InvalidDataException("未找到后续蛋，请重新筛选。");
 }
 // A collection queue only needs the earliest matching pickup. Stop
 // scanning there instead of materializing every valid IV combination.
 internal StarterTarget EarliestPickup(StarterTarget wanted,int max,Func<StarterTarget,bool> accepts,CancellationToken token){
  Pilot.Require(Mode==Kind.Egg&&EggSeed==wanted.OriginalPid&&wanted.Pending,"待领的蛋与选定的目标不符。");
  uint seed=Jump(Seed,Offset);
  for(int n=Offset;n<max;n++,seed=Starter.Next(seed)){
   if(((n-Offset)&511)==0)token.ThrowIfCancellationRequested();
   var t=Predict(seed,n);
   Pilot.Require(t.Pid==wanted.Pid&&t.Species==wanted.Species&&t.Shiny==wanted.Shiny,"实际待领目标已改变。");
   if(accepts(t))return t;
  }
  throw new InvalidDataException("当前没有满足个体值范围的领取时机，已保留待领蛋。");
 }
 internal bool SameBreeders(HuntPosition other){
  return Session==other.Session&&Tid==other.Tid&&Sid==other.Sid&&Map==other.Map&&
   new[]{0,1}.All(n=>Parent(n)!=null&&other.Parent(n)!=null&&Parent(n).Matches(other.Parent(n))&&
     Parent(n).Item==other.Parent(n).Item&&Parent(n).Language==other.Parent(n).Language);
 }
 // A hint for the first check only. NPCs and failed checks can move the
 // field RNG without advancing MT. Never exclude a different branch.
 internal bool DirectStone(StarterTarget t){
  if(Mode!=Kind.Generate||!Game.Johto||foreign||first.Item!=229||second.Item!=229||
     !t.Scheduled||t.StoneDraw==0)return false;
  uint field=Jump(t.ContinueSeed.Value,BootShift+1);
  // The same-species fixtures use the conservative first 50% band.
  if(first.Species!=second.Species||(field>>16)>=32767)return false;
  uint parent=Jump(field,1);
  return (Jump(parent,1)>>16)<32767&&t.Pid%25==(((parent>>16)&1)==1?first:second).Pid%25;
 }
 bool Booked(StarterTarget target){
  if(target.GiftDraws!=0){
   if(!(MovingTogepi||MovingCase)||target.GiftDraws<(MovingTogepi?-12:0)||target.GiftDraws>MaxGiftDraws||target.StoneDraw!=0||BootShift+target.GiftDraws<0)return false;
   return Predict(Jump(target.ContinueSeed.Value,BootShift+Offset+target.GiftDraws),target.Advance).Matches(target);
  }
  int[] stone=InheritedNatures();
  foreach(var t in Booking(target.ContinueSeed.Value,target.Advance,stone,stone.Length>0?new Mt4(0):null)){
   if(t.StoneDraw==target.StoneDraw&&t.Matches(target)&&(Mode!=Kind.Generate||t.OriginalPid==target.OriginalPid))return true;
  }
  return false;
 }
 List<StarterTarget> SearchLab(int max,bool shiny,int nature,int minIV,int wanted,CancellationToken token,out int count,Func<StarterTarget,bool> include){
  if(MovingCase&&explicitNear)caseCap=Math.Min(65000,max-1);
  Pilot.Require(CanTimeLab,"请在触发位置用游戏菜单保存，使用这个存档重新打开游戏。");
  var list=new List<StarterTarget>();
  var start=DateTime.Now.AddSeconds(Mode==Kind.Generate?20:16);
  start=start.AddTicks(-(start.Ticks%TimeSpan.TicksPerSecond));
  var seen=new HashSet<uint>();
  var stone=InheritedNatures();var mt=stone.Length>0?new Mt4(0):null;
  for(int s=0;s<(FrameClock?1:60);s++){
   var at=start.AddSeconds(s);
   int end=Math.Min(Math.Min(max,65001),FrameClock?65001:LabDelay+(s+7)*240);
   for(int d=LabDelay+64;d<end;d+=2){
    if((d&511)<2)token.ThrowIfCancellationRequested();
    if(FrameClock&&!FrameAt(labFrameBase+d,out at))continue;
    if(Wild&&(at.AddHours(ClockOffset).Date!=Clock.Date||at.AddHours(ClockOffset).Hour!=Clock.Hour))continue;
    uint seed=Mt4.Seed(at.AddHours(ClockOffset),(uint)d);
    if(!seen.Add(seed))continue;
    foreach(var t in (MovingTogepi||MovingCase)&&shiny?EntryShinies(seed,d,max):Booking(seed,d,stone,mt)){
     if(!FrameClock)t.MenuLead=(d-LabDelay+239)/240;
     t.At=at;t.ContinueSeed=seed;t.FrameClock=FrameClock;
     if(Rod&&skippedCasts.Count>0)t.Blocked=BookingBlock(t,Natural);
     if(t.NoBite||shiny&&!t.Shiny||nature>=0&&t.Pid%25!=nature||wanted>0&&t.Species!=wanted)continue;
     if(minIV>0&&!t.Pending){
      int perfect=0;for(int k=0;k<6;k++)if(((t.Ivs>>(5*k))&31)==31)perfect++;
      if(perfect<minIV)continue;
     }
     if(include==null||include(t))list.Add(t);
    }
   }
  }
  count=list.Count;return list;
 }
 // Store only gaps confirmed by repeated identical skips in this snapshot.
 readonly Dictionary<string,string> missedRows=new Dictionary<string,string>();
 string RouteKey(StarterTarget target,bool natural,int phone){
  return target.Advance+"/"+target.Pid+"/"+(SupportsPhone?phone:0)+"/"+(!natural&&HasBirds);
 }
 internal bool HasMissedRows {get{return missedRows.Count>0;}}
 public string MissedRow(StarterTarget target,bool natural,int phone){
  string text;
  return missedRows.Count!=0&&missedRows.TryGetValue(RouteKey(target,natural,phone),out text)?text:null;
 }
 int firstFieldBattle=int.MaxValue;
 public bool HasTurnGaps {get{return firstFieldBattle<int.MaxValue||turnGaps.Count!=0||missedRows.Count!=0;}}
 public string WalkBlock(int n,bool natural,int phone=0){
  if(StepGrass)return GrassTrigger(n)<0?"这个位置无法通过草丛走动触发该目标。":null;
  if(n<=Offset)return null;
  if(TowerEntei&&RouteRejected(Jump(Seed,n)))return "雷公会重选路线，炎帝无法在这一帧生成。";
  if(StillLab&&RingDialog)return "法阵确认时不会自然推进。请开启优先反查，从法阵正下方一格的存档重新打开后读取。";
  if(StillLab)return "两次实测均未检测到研究所的自然推进。当前只能领取第 "+Offset+" 帧的结果。可在游戏内保存后重新打开游戏，再读取。";
  bool calling=Scent&&Game.Johto&&phone>=1&&phone<=6;
  if(!calling&&!natural&&HasBirds)return null;
  if(QuietScent)return "未测到持续的自然推进。请改用已录音的聒噪鸟或选择当前可直接触发的目标。";
  if(!calling&&n-Offset>firstFieldBattle)return "转身会提前遇敌，当前站位无法推进到这一帧。";
  if(n-Offset<OpeningAdvance)
   return "实测退出菜单时直接推进 "+OpeningAdvance+" 次，已越过目标。请用聒噪鸟或重新读取。";
  string reason;
  return !calling&&turnGaps.TryGetValue(n-Offset,out reason)?reason:null;
 }
 public StarterTarget Parent(int n){return n==0?first:second;}
 public bool Everstone {get{return first!=null&&(first.Item==229||second.Item==229);}}
 public string ParentSummary(){
  if(first==null)return "";
  string a=foreign?"双亲语言不同，按异国孵蛋核对最终 PID。":"双亲语言相同。";
  if(Everstone){
   if(Mode==Kind.Egg)a+="\n待领蛋的性格已经确定，持石不会在领取时重新抽取。"+(HasBirds?"可用聒噪鸟推进个体值。":"");
   else if(foreign)a+="\n异国亲代按实际待领 PID 核对。";
   else if(Game.Johto)a+="\n不变之石候选性格为"+string.Join("、",Array.ConvertAll(InheritedNatures(),v=>Starter.Natures[v]))+"。是否生效以游戏实际生成结果为准。";
   else{
    var source=first.Species==132?first:second.Species==132?second:first.Gender=="雌"?first:second;
    a+=source.Item==229?"\n不变之石生效时，筛选「"+source.Nature+"」性格的候选 PID。":"\n不变之石未交给可遗传性格的亲代。";
   }
   if(Game.Johto&&Mode==Kind.Generate&&!foreign&&first.Item==229&&second.Item==229&&first.Species==second.Species)
    a+="\n「首轮候选」按无额外场地消耗估算。";
  }
  return a+"\n"+(Mode==Kind.Generate?"生蛋后核对待领 PID。领蛋时再核对六项个体值。":"蛋已生成，领取时核对下表所选的六项个体值。");
 }
 internal readonly List<StarterTarget> Deliveries=new List<StarterTarget>();
 internal string DeliveryNote="按本次试领的实际数据筛选。";
 int deliveryShift;
 internal bool RangerEgg {get;private set;}
 // Multiple queued gifts may not identify a single card. A verified trial
 // can enable the ID helper without enabling Ranger time predictions.
 internal bool ManaphyDelivery {get{return Mode==Kind.Delivery&&(RangerEgg||
  Deliveries.Count>0&&Deliveries.All(t=>t.ManaphyEgg));}}
 internal string RangerHint(bool onlyShiny){
  if(onlyShiny)return "玛纳霏蛋在领取存档孵化不会闪光。请将闪光类型选为「全部」，再按性格和个体值筛选。";
  if(TimedLab)return "玛纳霏的性格和个体值在领取时确定。开始后会重新读档，领取后暂停。";
  return CanTimeLab?"原档不闪。双击目标查看跨档孵闪 ID，或点「预约读档」挑选个体值。":
   "已试领玛纳霏蛋。想换个体值，请在配送员面前保存，重新打开游戏后直接读取。";
 }
 // Ranger eggs use four consecutive Method 1 calls. A normal wonder
 // card with a fixed personality uses two calls only for the IVs.
 internal static StarterTarget RangerAt(uint seed,int n,int tid,int sid){
  var egg=Starter.Predict(seed,n,tid,sid);
  egg.Species=490;egg.Egg=true;egg.Ability=93;egg.Level=1;egg.FormKnown=true;
  return egg;
 }
 internal void CalibrateRanger(Pilot p){
  RangerEgg=true;
  if(p.NewTrainer||Clock==DateTime.MinValue)return;
  var sample=Deliveries[0];
  // Require the real trial egg and its IVs to match the same field stream.
  // Never present a provisional shiny PID as a hatchable shiny for this OT.
  uint probe=Seed;
  for(int i=0;i<=64;i++,probe=Starter.Next(probe)){
   if(!RangerAt(probe,0,Tid,Sid).Matches(sample))continue;
   SetDeliveryClock(p,i);return;
  }
 }
 void SetDeliveryClock(Pilot p,int shift){
  var boot=p.Call(MovingCourier?"LAB_FIELD":"LAB").Split(' ');
  if(boot.Length!=4||boot[0]!="LAB")return;
  int delta=HourShift(Clock);
  if(Math.Abs(delta)>=169)return;
  ClockOffset=delta;deliveryShift=shift;
  LabDelay=int.Parse(boot[1]);BootShift=int.Parse(boot[3]);
  DeliveryNote+="可预约读档筛选个体值。";
 }
 bool MovingCourier {get{return Mode==Kind.Delivery&&Game.Jp&&Game.Johto&&Map==157;}}
 void CheckDeliveryClock(Pilot p,string[] snapshot){
  if(snapshot.Length<4)return;
  if(snapshot[3]=="RANGER"){
   CalibrateRanger(p);return;
  }
  if(p.NewTrainer||snapshot[3].Length!=272)return;
  StarterTarget card;
  try{card=Starter.ReadParty(snapshot[3]);}
  catch(InvalidDataException){return;}
  var gift=Deliveries[0];
  if(card.Species!=gift.Species||gift.Egg||card.Egg)return;
  if(card.Pid<=1){
   DeliveryNote=card.Pid==1?"此类配信按游戏规则排除闪光，可筛选实测性格和个体值。":"该配信使用特殊 PID 规则，只列实测结果。";return;
  }
  if(card.Pid!=gift.Pid||Deliveries.Exists(t=>t.Pid!=gift.Pid||t.Tid!=gift.Tid||t.Sid!=gift.Sid))return;
  DeliveryNote=gift.Shiny?"礼物 PID 固定，实测为闪光。":"礼物 PID 固定，实测为普通。仅闪光不会有结果。";
  if(card.Ivs!=0){
   if(card.Ivs==gift.Ivs)DeliveryNote+="个体值已固定。";
   return;
  }
  uint probe=Seed;
  for(int i=0;i<=64;i++,probe=Starter.Next(probe)){
   if(Random4.GiftIV(probe)!=gift.Ivs)continue;
   if(Clock==DateTime.MinValue)return;
   SetDeliveryClock(p,i);return;
  }
 }
 StarterTarget DeliveryAt(uint seed,int n){
  if(RangerEgg)return RangerAt(seed,n,Tid,Sid);
  var gift=Deliveries[0];
  return new StarterTarget{Advance=n,Species=gift.Species,Tid=gift.Tid,Sid=gift.Sid,Pid=gift.Pid,
   Ability=gift.Ability,Form=gift.Form,FormKnown=true,Item=gift.Item,Level=gift.Level,
   Ivs=Random4.GiftIV(seed)};
 }
 bool movingCynthia;
 bool MovingTogepi {get{return Mode==Kind.Gift&&Species==175&&(Game.Johto&&Map==157||movingCynthia);}}
 bool MovingGift {get{return MovingTogepi||Mode==Kind.Gift&&Game.Johto&&(Map==203&&Species==133||Map==505||Game.Jp&&(Map==158||Map==183||Map==382));}}
 public bool FemaleLead;
 public bool Battle {get{return Mode==Kind.Fixed||Wild;}}
 public bool Wild {get{return Mode==Kind.Grass||Mode==Kind.Surf||Rod;}}
 public string Label {get{
  if(Mode==Kind.Roamer)return "游走放出 · "+Dex.Name(Species);
  if(Mode==Kind.Delivery)return "配送员 · "+Dex.Name(Species);
  if(Id)return "表里 ID";
  if(Rod)return Mode==Kind.OldRod?"破旧钓竿":Mode==Kind.GoodRod?"好钓竿":"厉害钓竿";
  if(Area!=null&&Area.Music!=null)return Area.Music+" · 甜甜香气";
  if(StepGrass)return "草丛走动";
  if(Wild)return Mode==Kind.Grass?"陆地 · 甜甜香气":"水面 · 甜甜香气";
  if(Mode==Kind.Generate)return "生蛋 · "+Dex.Name(Species);
  return Dex.Name(Species)+(Mode==Kind.Egg?"的蛋":"");
 }}
 static DateTime Date(string s){DateTime t;return DateTime.TryParseExact("20"+s,"yyyyMMddHHmmss",CultureInfo.InvariantCulture,DateTimeStyles.None,out t)?t:DateTime.MinValue;}
 // Pair every DS timestamp with its own movie frame. Do not compare a
 // saved location against the time of a later pipe request.
 static DateTime AtFrame(DateTime start,long frame){
  int phase;
  return Pilot.FrameTime(start,frame,out phase);
 }
 internal static bool ClockRecovered(DateTime start,string reply){
  var parts=reply.Split(' ');
  if(parts.Length!=6)return false;
  DateTime previous=DateTime.MinValue;
  long last=-1;
  for(int i=0;i<6;i+=2){
   long frame;
   if(!long.TryParse(parts[i],out frame)||frame<0||frame<=last||frame>int.MaxValue)return false;
   DateTime stamp=Date(parts[i+1]);
   if(stamp==DateTime.MinValue||Math.Abs((AtFrame(start,frame)-stamp).TotalSeconds)>2)continue;
   if(last>=0&&frame-last>=60&&stamp>previous&&Math.Abs((stamp-previous).TotalSeconds-(frame-last)/59.8261)<1.1)return true;
   last=frame;previous=stamp;
  }
  return false;
 }
 static bool ClockMatches(Pilot p,DateTime start,DateTime observed,DateTime expected){
  if(observed!=DateTime.MinValue&&Math.Abs((expected-observed).TotalSeconds)<=2)return true;
  return ClockRecovered(start,p.Call("RTC_PROBE"));
 }
 public static HuntPosition Calibrate(Pilot p,Kind mode,int species,CancellationToken token,Action<string> report,StaticEncounter choice=null,int samples=1,bool radio=false,bool avoidBirds=false,bool requireBird=false){
  if(choice!=null)Pilot.Require(choice.Mode==mode&&choice.Species==species,"目标类型已变化，请重新选择。");
  var pos=new HuntPosition{Game=p.Game,Mode=mode,Species=species,Session=p.Key,usingRadio=radio,casePilot=mode==Kind.Starter?p:null,caseProgress=report};
  pos.Natural=avoidBirds;pos.StepGrass=mode==Kind.Grass&&p.StepGrass;
  int map=-1;
  token.ThrowIfCancellationRequested();
  // Check the live map before a starter-specific snapshot or a museum trial.
  // A stationary field can legitimately have an untouched RNG after loading.
  if(choice!=null&&!choice.Auto&&(mode==Kind.Starter||mode==Kind.Gift||mode==Kind.Fixed)){
   var live=p.Call("READ").Split(' ');
   if(mode==Kind.Gift&&p.Game.Jp&&p.Game.Johto&&(species==483||species==484||species==487)){
    if(live[6]=="522"&&choice.Map==521)throw new InvalidDataException("当前在三幻舞台内。请选择同一只宝可梦的场内法阵，站在法阵正下方一格朝上保存，重新读档。");
    if(live[6]=="521"&&choice.Map==522)throw new InvalidDataException("当前在门外。完成竹兰的引导后，在所选法阵正下方一格朝上保存并重新读档。已有可用门外存档时，可选「门外出发」。");
    if(live[6]=="522"||live[6]=="521"){
     Pilot.Require(live[2]=="1","神都遗迹要求队伍里只带能触发剧情的阿尔宙斯。首次也需要。");
     var partner=Starter.ReadParty(p.Call("MEMBER 0"));
     Pilot.Require(partner.Species==493&&!partner.Egg,"首次也要带能触发剧情的阿尔宙斯。请先从阿露福遗迹触发剧情。");
    }
    if(live[6]=="522"){
     var story=p.Call("ALTAR").Split(' ');
     Pilot.Require(story.Length==3&&story[0]=="OK","先让竹兰完成引导。站到所选法阵正下方一格朝上，游戏内保存并重新读档。");
     Pilot.Require(int.Parse(story[2])!=(species==483?1:species==484?2:3),"之前已选过这个法阵，请选择其他种类。");
     token.ThrowIfCancellationRequested();
     report("正在核对法阵，等待「はい／いいえ」完整显示，先不要按键。");
     string status=p.Call("RING_PANEL "+species);
     token.ThrowIfCancellationRequested();
     Pilot.Require(status!="SAVE","请在对应法阵正下方一格朝上，用游戏内保存并重新打开这份进度，再点「读取当前位置」。无需退回门外。");
     Pilot.Require(status!="WRONG","脚下对应另一只宝可梦。请核对目标，未向前移动。");
     Pilot.Require(status!="FIELD","请先关掉菜单，在场内法阵正下方一格朝上站好。");
     Pilot.Require(status!="SITE","请在对应法阵正下方一格朝上保存并重新读档。蓝色为帝牙卢卡，紫色为帕路奇亚，红色为骑拉帝纳。");
     Pilot.Require(status=="READY","尚未看到对应法阵的完整确认选项，未确认领取。请等到下屏出现「はい／いいえ」，选中「はい」，先别按 A。若已取消，请重新读档。");
    }
   }
   choice.RequireMap(int.Parse(live[6]));
   if(mode==Kind.Starter)Pilot.Require(live[2]=="0","所选目标是"+choice.Name(false)+"。请在领取初始搭档前保持队伍为空，或改选当前定点目标。");
  }
  if((p.Game.Version==Edition.Platinum||p.Game.Johto&&p.Game.Jp)&&mode==Kind.Gift&&choice!=null&&(choice.Group=="fossil"||choice.Auto))
   p.Museum(choice.Species,token,report);
  string[] snapshot=p.Capture("SNAP "+mode).Split('|');
  pos.Hash=Pilot.Hash(p.Snapshot);
  var f=snapshot[0].Split(' ');
  pos.Clock=Date(snapshot[1]);
  pos.frameStart=p.RunningClock;
  if(pos.FrameClock){
   string[] rtc=p.Call("RTC_SNAPSHOT").Split(' ');
   pos.labFrameBase=int.Parse(rtc[0]);
   DateTime current=AtFrame(pos.frameStart.Value,long.Parse(rtc[1]));
   Pilot.Require(ClockMatches(p,pos.frameStart.Value,pos.Clock,current),"多次核对后，游戏时钟仍与设定不符。请先保存进度，再重新打开游戏。");
   pos.Clock=current;
  }
  if(!pos.FrameClock&&!p.NewTrainer)pos.labFrameBase=int.Parse(p.Call("SEED_BASE"));
  if(pos.Id){
   Pilot.Require(pos.Clock!=DateTime.MinValue&&f[0]=="ID","模拟器时钟尚未就绪，请进入新游戏最后一页对话。");
   pos.Delay=uint.Parse(f[1]);
   if(!pos.FrameClock){
    pos.ClockOffset=(int)Math.Round((pos.Clock-DateTime.Now).TotalHours);
   Pilot.Require(Math.Abs((pos.Clock-DateTime.Now.AddHours(pos.ClockOffset)).TotalSeconds)<6&&Math.Abs(pos.ClockOffset)<169,"模拟器时钟与电脑不一致，请重新打开游戏并关闭录像回放。");
    pos.Clock=pos.Clock.AddHours(-pos.ClockOffset);
   }
  }else{
   pos.Tid=int.Parse(f[0]);pos.Sid=int.Parse(f[1]);pos.Seed=Convert.ToUInt32(f[3],16);
   int count=pos.Team=int.Parse(f[2]);pos.Map=map=int.Parse(f[6]);pos.MtIndex=int.Parse(f[4]);pos.MtState=f[7];
   if(mode==Kind.Starter||mode==Kind.Fixed||mode==Kind.Gift){
    pos.Encounter=choice??StaticEncounter.Find(mode,species,map,p.Game);
    Pilot.Require(pos.Encounter!=null,"当前地图与所选目标不符，请核对站位。");
    pos.Encounter.RequireMap(map);
    if(pos.Encounter.Auto){
     var known=Array.FindAll(StaticEncounter.For(p.Game),x=>x.Mode==mode&&!x.Auto&&x.Map==map);
     Pilot.Require(known.Length!=0,mode==Kind.Fixed?"当前地图没有固定战斗，请按定点指南到达目标所在区域。游走目标需要在放出时生成。":"当前地图没有支持的赠送，请按定点指南到达领取地点。");
     // At the museum only a trial can identify which fossil was revived.
     // Johto hideout tiles share a one-step trigger. Probe the tile in
     // front of the player, then resolve the species from the actual battle.
     if(known.Length==1){pos.Encounter=known[0];pos.Species=known[0].Species;}
    }
   }
   if(mode==Kind.Fixed&&pos.Species==485&&map==265&&p.Game.Version==Edition.Platinum)
    Pilot.Require(p.Call("HEATRAN_STAGE")!="0","严酷山的剧情尚未完成。请先完成严酷山事件和归还火山镇石的剧情，返回最深处，看到席多蓝恩后再面对它读取。");
   if(mode==Kind.Fixed&&pos.Species==479&&!p.Game.Johto&&!p.Game.DP&&map==300&&pos.Clock!=DateTime.MinValue)
    Pilot.Require(pos.Clock.Hour>=20||pos.Clock.Hour<4,"洛托姆只在游戏内夜间出现。请在选项里把游戏时间设为 20:00 至次日 03:59，重新打开游戏后面向电视读取。");
   if(mode==Kind.Gift)Pilot.Require(count<6,"请先在队伍里留一个空位。");
   if((mode==Kind.Fixed||mode==Kind.Gift||mode==Kind.Roamer||pos.Rod)&&count>=2 &&snapshot.Length>=5){
    if(!avoidBirds)pos.CheckBirds(snapshot[2],snapshot[3],snapshot[4]=="1");
    pos.castCandidate=pos.Rod&&p.Game.Jp&&p.Game.Johto&&map==38&&pos.HasBirds;
   }
   if(requireBird&&(mode==Kind.Fixed||mode==Kind.Gift||mode==Kind.Roamer||pos.Rod))
    Pilot.Require(pos.HasBirds,pos.MissingBirds);
   if(mode==Kind.Roamer&&p.Game.Jp&&!p.Game.DP){
    var entries=StaticEncounter.GuideFor(p.Game).Where(e=>e.Mode==Kind.Roamer&&e.Map==map).ToArray();
    Pilot.Require(entries.Length>0,"请先按游走站位图到首次放出前的剧情位置。");
    Pilot.Require(species==0||entries.Any(e=>e.Species==species),"该地点不会放出所选的游走目标。请按站位图到对应位置。");
    var active=p.Call("FREE_ROAM").Split(' ');
    Pilot.Require(active[0]=="ACTIVE","未能确认当前游走记录。");
    var missing=entries.Where(e=>!active.Contains(e.Species.ToString())).ToArray();
    Pilot.Require(missing.Length>0&&(species==0||missing.Any(e=>e.Species==species)),"目标已在游走，请载入首次放出前的存档。");
    if(species==0&&missing.Length==1)pos.Species=missing[0].Species;
   }
   if(pos.TowerEntei){
    string[] route=p.Call("TOWER_ROUTE").Split(' ');
    Pilot.Require(route.Length==3&&route[0]=="ROUTE","未能读取烧焦塔游走路线，请重新读取当前位置。");
    pos.SetTowerRoutes(int.Parse(route[1]),int.Parse(route[2]));
   }
   if(mode==Kind.Fixed&&p.Game.Code=="CPUJ"&&new[]{321,274,510,283,588,590,592}.Contains(map)){
    string[] check;
    for(int probeTeam=0;;probeTeam++){
     token.ThrowIfCancellationRequested();
     check=p.Call("TEMPLE").Split(' ');
     if(check[0]!="BUSY")break;
     Pilot.Require(probeTeam<4,"当前队伍数据尚未稳定，请退出菜单后再读取。");
     token.WaitHandle.WaitOne(45);
    }
    if(check[0]=="TITANS"||check[0]=="FATEFUL")Pilot.Require(check.Length==count+1,"队伍已改变，请重新读取。");
    switch(check[0]){
     case "EVENT":throw new InvalidDataException(map==321?"缺少会员卡活动记录，请先完成新月岛前置剧情。":map==274?"缺少大木的信活动记录，请先完成花之乐园前置剧情。":"缺少天界之笛活动记录。原版未正式配信，只能用于已有剧情的独立样本。");
     case "STAIRS":throw new InvalidDataException("初始之间的登场事件尚未就绪，请返回触发前的站位。");
     case "LEAGUE":throw new InvalidDataException("请先进入名人堂，再到遗迹读取。");
     case "ENDED":throw new InvalidDataException("当前遗迹的石像已经停止响应，请检查捕获或再战条件。");
     case "DOTS":throw new InvalidDataException("请先踩亮遗迹地板上的所有圆点，再面朝石像读取。");
     case "TITANS":case "FATEFUL":
      var party=check.Skip(1).Select(Starter.ReadParty).Where(m=>!m.Egg).ToArray();
      if(check[0]=="FATEFUL")Pilot.Require(party.Any(m=>m.Species==486&&m.Fateful),"队伍中需要有命运般相遇的雷吉奇卡斯。");
      else Pilot.Require(new[]{377,378,379}.All(n=>party.Any(m=>m.Species==n)),"请把雷吉洛克、雷吉艾斯和雷吉斯奇鲁同时放入队伍。");
      break;
     case "READY":break;
     default:throw new InvalidDataException("无法确认神殿或遗迹的事件进度。");
    }
   }
   if(mode==Kind.Gift&&p.Game.Jp&&p.Game.Johto&&map==158){
    string state=snapshot[snapshot.Length-1];
    Pilot.Require(state!="SPOT","请站在桔梗市宝可梦中心的暗语赠蛋人正下方，面朝他，先不要对话。");
    Pilot.Require(state.Length==3&&state.All(bit=>bit=='0'||bit=='1'),"暗语领取状态读取失败，请重新读取。");
    int[] gifts={179,194,218};
    if(species==0){
     var left=gifts.Where((n,index)=>state[index]=='0').ToArray();
     Pilot.Require(left.Length>0,"这里的三颗暗语蛋都已经领取。");
     Pilot.Require(left.Length==1,"这里还可领取"+string.Join("、",left.Select(n=>DisplayDex.Name(n,false)))+"的蛋。请在定点列表中选择一只后读取。");
     pos.Species=species=left[0];
     pos.Encounter=StaticEncounter.Find(mode,species,map,p.Game);
    }
    int slot=Array.IndexOf(gifts,species);
    Pilot.Require(slot>=0&&state[slot]=='0',"这颗暗语蛋已经领取。请载入领取前的存档。");
    pos.phrase=" WORDS"+Primo4.Buttons(Primo4.Read(p.PathIn("game.nds")),pos.Tid,species);
   }
   if(mode==Kind.Gift&&p.Game.Jp&&p.Game.Johto&&(map==521||map==522)){
    var altar=p.Call("ALTAR").Split(' ');
    Pilot.Require(altar[0]!="STORY","请先与竹兰完成对话，等法阵可以选择后再读取。");
    Pilot.Require(altar[0]!="DOOR","请在神都遗迹入口外一格朝上站好。");
    Pilot.Require(altar.Length==3&&altar[0]=="OK","未能确认神都遗迹的剧情进度。");
    Pilot.Require(count==1,"队伍里只能带触发剧情的阿尔宙斯。");
    var lead=Starter.ReadParty(p.Call("MEMBER 0"));
    Pilot.Require(lead.Species==493&&!lead.Egg,"请带上触发剧情的阿尔宙斯。");
    if(map==522){
     int ring=int.Parse(altar[1]);
     Pilot.Require((ring==483||ring==484||ring==487)&&(species==0||species==ring),"请在对应法阵正下方一格朝上保存后重读，或等到法阵下屏显示「はい／いいえ」。");
     pos.Species=species=ring;
     pos.Encounter=StaticEncounter.Find(mode,species,map,p.Game);
    }
    Pilot.Require(species==483||species==484||species==487,"请先在神都遗迹门外入口中选择要领取的种类。");
    Pilot.Require(int.Parse(altar[2])!=(species==483?1:species==484?2:3),"之前已选过这个法阵，请选择其他种类。");
   }
   if(mode==Kind.Gift&&p.Game.Jp&&p.Game.Johto&&(map==183||map==382)){
    int price=map==183?(species==147?2100:species==23||species==27?700:200):(species==137?9999:species==133?6666:3333);
    int coins;
    Pilot.Require(int.TryParse(p.Call("COINS"),out coins),"请先取得代币盒，再到游戏城兑换柜台。");
    Pilot.Require(coins>=price,"代币不足。当前 "+coins+" 枚，需要 "+price+" 枚。");
    report("正在核对游戏城奖品，需要 "+price+" 枚代币。");
   }
   if(p.Game.Jp&&p.Game.Johto&&((mode==Kind.Fixed&&map==51)||
      (mode==Kind.Gift&&(map==203||map==252||map==402||map==505)))){
    string story=p.Call("STORY");
    Pilot.Require(story!="EON","尚未满足谜之水晶活动条件。请先在深灰市博物馆完成相关剧情，再面朝馆外的目标。");
    Pilot.Require(story!="KIYO","请先击败空手道王，预留一个队伍空位，再在领取无畏小子前读取。");
    Pilot.Require(story!="OAK","请先在击败赤红后和大木博士对话，等他让你选择精灵球。");
    Pilot.Require(story!="TAKEN","这份赠送已经领取。请导入领取前的存档。");
    Pilot.Require(story=="READY","未能确认剧情进度，请重新读取。");
   }
   if(mode==Kind.Fixed&&pos.Species==143&&map==19&&p.Game.Jp&&p.Game.Johto){
    string access=p.Call("FLUTE");
    Pilot.Require(access!="RADIO","请先取得宝可齿轮的收音机卡，再到 11 号道路。");
    Pilot.Require(access!="POWER","请先完成关都发电厂恢复供电的剧情。");
    Pilot.Require(access=="READY","请在紫苑镇的广播塔领取扩充卡。");
    report("正在调到宝可梦之笛频道并试战卡比兽。");
   }
   if(mode==Kind.Fixed&&pos.Species==442&&map==356&&p.Game.Jp&&p.Game.Version==Edition.Platinum){
    var progress=p.Call("TOWER").Split(' ');
    Pilot.Require(progress.Length==2&&progress[0]=="1","尚未检测到放入灵魂之塔的楔石。请先在 209 号道路放入楔石。");
    int interactions=int.Parse(progress[1]);
    Pilot.Require(interactions>=32,"灵魂之塔当前交谈计数 "+interactions+" / 32，还差 "+(32-interactions)+" 次。请完成地下通道玩家交谈后再读取。");
   }
   if(mode==Kind.Starter)Pilot.Require(count==0&&map==pos.Encounter.Map,"请在初次选择搭档前保持队伍为空，并按指南站好。");
   if(!pos.Battle&&mode!=Kind.Roamer)Pilot.Require(count<6,"请先在队伍里留一个空位。");
   if(pos.Battle){
    Pilot.Require(count>0,"请先准备能战斗的宝可梦。");
    var lead=Starter.ReadParty(snapshot[2]);
    if(lead.Ability==28)pos.SyncNature=(int)(lead.Pid%25);
    pos.LeadAbility=lead.Ability;pos.FemaleLead=lead.Gender=="雌";
    if(pos.Wild){
     if(!avoidBirds&&!pos.Rod&&count>=2&&snapshot.Length>=5)pos.CheckBirds(snapshot[2],snapshot[3],snapshot[4]=="1");
     var missingConditions=new List<string>();
     if(pos.Scent&&(!lead.Scent||lead.Egg))missingConditions.Add("队首需要会「甜甜香气」。");
     if(requireBird&&!pos.HasBirds)missingConditions.Add(pos.MissingBirds);
     Pilot.Require(missingConditions.Count==0,string.Join("\n",missingConditions));
     Pilot.Require(pos.Clock!=DateTime.MinValue,"未读到游戏时钟，无法确定遭遇表。");
     int pole=pos.Rod?1+(int)mode-(int)Kind.OldRod:0;
     pos.Area=p.Game.Johto&&map==357?Area4.ReadPark(p.PathIn("game.nds"),pos.Clock.Hour,mode==Kind.Surf,pole,snapshot[snapshot.Length-1]):
      Area4.Read(p.PathIn("game.nds"),map,pos.Clock.Hour,mode==Kind.Surf,p.Game,pole);
     if(p.Game.Johto&&mode==Kind.Grass&&pos.Area.Monsters[0]==201)
      pos.Area.Alph(map,snapshot[snapshot.Length-1]);
     if(pos.Rod&&p.Game.Johto&&!lead.Egg){
      int friendship=lead.Cycles;
      pos.Area.Rate+=friendship>=250?50:friendship>=200?40:friendship>=150?30:friendship>=100?20:0;
     }
     if(mode==Kind.Grass&&p.Game.Version==Edition.Platinum&&map>=504&&map<=509)
      pos.Area.Marsh(p.PathIn("game.nds"),map,snapshot[snapshot.Length-1]);
     if(radio){
      Pilot.Require(mode==Kind.Grass&&p.Game.Johto&&p.Game.Jp&&map!=357,"仅日版心金、魂银的普通陆地遭遇支持广播。");
      pos.Area.Radio(pos.Clock);
      token.ThrowIfCancellationRequested();
      // The isolated failure fixture is already tuned and on Sweet Scent.
#if ACCEPT
      string station=p.TestReplay?"READY":p.Call("MUSIC_MENU");
#else
      string station=p.Call("MUSIC_MENU");
#endif
      token.ThrowIfCancellationRequested();
      Pilot.Require(station=="READY",station=="DEX"?"广播遭遇需要先取得全国图鉴。":station=="RADIO"?"尚未取得收音机卡。":"调台期间站位改变，请重新读取。");
     }
     string scentRequest=pos.Scent&&!p.Game.Johto&&(pos.StandardField||p.Game.Code=="CPUJ")&&lead.ScentExtra>0
       ?"SCENT_MENU "+lead.ScentExtra:"SCENT_MENU";
     if(radio||pos.Scent&&p.Game.AutoScentMenu&&!p.NewTrainer&&p.Call(scentRequest)=="READY"){
      token.ThrowIfCancellationRequested();
      var opened=p.Capture("SNAP "+mode).Split('|');
      if(radio)Pilot.Require(Date(opened[1]).Date==pos.Clock.Date,"调台期间日期改变，请重新读取。");
      var info=opened[0].Split(' ');
      Pilot.Require(info[0]==f[0]&&info[1]==f[1]&&info[2]==f[2]&&info[6]==f[6]&&snapshot[2]==opened[2],"打开队伍时位置或队首变化，请重新读取。");
      pos.Seed=Convert.ToUInt32(info[3],16);pos.Hash=Pilot.Hash(p.Snapshot);
     }
     if(lead.Ability==9||lead.Ability==42){
      int type=lead.Ability==9?13:8;
      pos.Area.Favored=System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Where(System.Linq.Enumerable.Range(0,pos.Area.Safari?10:mode==Kind.Grass?12:5),i=>Personal4.HasType(pos.Area.Monsters[i],type)));
     }
    }
   }
   if(mode==Kind.Egg){
    Pilot.Require(count>0,"孵蛋需要至少一只宝可梦。领取御三家请切到「定点刷闪」，选好搭档后再读取。");
    Pilot.Require(map==(p.Game.Johto?38:433),p.Game.Johto?"请到 34 号道路培育屋外。":"请到随意镇培育屋外。");
    pos.first=Starter.ReadParty(snapshot[3]);pos.second=Starter.ReadParty(snapshot[4]);
    Pilot.Require(pos.first.Species>0&&pos.first.Species<=493&&pos.second.Species>0&&pos.second.Species<=493,"请先寄放两只相容的宝可梦。");
    Pilot.Require(pos.first.Species!=132||pos.second.Species!=132,"两只百变怪不能互相生蛋。请换入一只能与百变怪生蛋的亲代。");
    Pilot.Require(!pos.first.Egg&&!pos.second.Egg&&((pos.first.Species==132)!=(pos.second.Species==132)||pos.first.Gender+pos.second.Gender=="雄雌"||pos.first.Gender+pos.second.Gender=="雌雄"),"寄放的两只宝可梦不能生蛋，请检查亲代。");
    Pilot.Require(Personal4.Compatible(pos.first.Species,pos.second.Species),"亲代蛋群不相容或属于未发现群。");
    pos.foreign=pos.first.Language!=pos.second.Language;
    pos.EggSeed=Convert.ToUInt32(snapshot[5],16);
    pos.Species=Dex.Baby(pos.first,pos.second,pos.EggSeed);
    if(p.Game.Jp&&p.Game.Johto&&snapshot.Length>6&&count>=2&&snapshot[6]!="-"){
     if(!avoidBirds)pos.CheckBirds(snapshot[2],snapshot[6],true);
     pos.eggBird=pos.HasBirds;
     if(pos.EggSeed==0)pos.chatter=false;
    }
    if(requireBird&&pos.EggSeed!=0)Pilot.Require(pos.HasBirds,pos.MissingBirds);
    if(pos.EggSeed==0){
     pos.Mode=Kind.Generate;
     pos.eggFollower=p.Game.Jp&&p.Game.Johto&&snapshot.Length>7&&snapshot[7]=="FOLLOW";
     if(!p.NewTrainer&&pos.MtIndex==624&&pos.Clock!=DateTime.MinValue){
      var boot=p.Call("LAB").Split(' ');
      int delta=pos.HourShift(pos.Clock);
      if(boot.Length==4&&boot[0]=="LAB"&&Math.Abs(delta)<169){
       pos.LabDelay=int.Parse(boot[1]);pos.ClockOffset=delta;
      }
     }
     pos.eggSteps=int.Parse(p.Call("DAY_STEPS"));
     pos.Measure(p,token);
     return pos;
    }
   }
  }
  if(mode==Kind.Delivery){
   Pilot.Require(samples>0,"试领次数应大于零。");
   if((p.Game.Jp||p.Game.DP)&&snapshot.Length>=4){
    Pilot.Require(snapshot[3]!="-","当前没有尚未领取的宝可梦配信。请检查存档中的神秘礼物，未尝试对话。");
    Pilot.Require(snapshot[3]!="OTHER","待领列表中只有道具或其他非宝可梦配信。请在游戏中自行处理，未尝试对话。");
   }
   for(int i=0;i<Math.Min(8,samples);i++){
    report("正在试领神秘礼物，第 "+(i+1)+" 次");
    var gift=pos.Take(p,i,token,report);
    try{
     Pilot.Require(pos.Species==0||pos.Species==gift.Species,"配送员的礼物种类改变，已停止。");
     pos.Species=gift.Species;gift.Advance=i;
     if(snapshot.Length>=4&&snapshot[3]=="RANGER"){
      Pilot.Require(gift.Species==490&&gift.Egg&&gift.Tid==pos.Tid&&gift.Sid==pos.Sid,
       "试领结果不是当前训练家的玛纳霏蛋。已退回，请确认面朝配送员。");
     }
     if(snapshot.Length>=4&&snapshot[3].Length==272&&(p.Game.Jp||p.Game.DP)){
      var source=Starter.ReadParty(snapshot[3]);
      Pilot.Require(source.Species==gift.Species&&(source.Pid<=1||source.Pid==gift.Pid),
        "试领结果与待领配信不对应。已退回原位置，请确认面前是配送员。");
     }
     Pilot.Require(p.Call("DELIVERY_SAVE "+(i+1))=="OK","试领快照未通过验证。");
     pos.Deliveries.Add(gift);
    }finally{p.Call(token.IsCancellationRequested?"STOP":"UNDO");}
    if(i==0&&snapshot.Length>=4&&snapshot[3]=="RANGER"){
     pos.CheckDeliveryClock(p,snapshot);
     if(pos.CanTimeLab)return pos;
    }
   }
   if(!pos.RangerEgg)pos.CheckDeliveryClock(p,snapshot);
   return pos;
  }
  int probe=0,tries=0;StarterTarget sample;
  for(;;){
   try{
    var timer=System.Diagnostics.Stopwatch.StartNew();
    sample=pos.Take(p,probe,token,report);
    pos.trialSeconds=timer.Elapsed.TotalSeconds;break;
   }
   catch(InvalidDataException ex){
    if(!ex.Message.StartsWith("未进入新战斗"))throw;
    if(pos.StepGrass)throw new InvalidDataException("在这里转身没有遇敌。请站在普通草丛里，关掉菜单和喷雾。",ex);
    if(pos.Scent)throw new InvalidDataException("甜甜香气没有触发战斗，已回退。请确认当前区域和天气可遇敌，手动把队首光标停在「甜甜香气」上，不按 A，再读取。",ex);
    if(pos.Rod)throw new InvalidDataException("没有进入钓鱼战斗，已回退。请在地图上正对水面，确认 Y 键可直接抛竿。",ex);
    throw;
   }
   catch(NoCatchException){
    if(!pos.Rod||++tries>=10||probe>=64)throw;
    // A missed bite consumes one draw. Skip consecutive misses when looking
    // for calibration candidates. The bridge still counts real game draws.
    do{probe++;}while(probe<64&&pos.Predict(Jump(pos.Seed,probe),probe).NoBite);
    report("正在回退并重新试钓，第 "+(tries+1)+" 次");
   }
   catch(SkipException){
    if(!pos.Rod||++tries>=10||probe>=64)throw;
    probe++;
   }
  }
  try{
   if(pos.Encounter!=null){
    if(pos.Encounter.Auto){
     pos.Encounter=StaticEncounter.Find(mode,sample.Species,map,p.Game);
     Pilot.Require(pos.Encounter!=null,mode==Kind.Fixed?"试遇种类与当前地图的定点列表不符，已回到起点。":"此处的赠送不在支持列表内，已回到起点。");
     pos.Species=sample.Species;
    }
    pos.Encounter.RequireMatch(sample);
   }
   if(mode==Kind.Roamer){pos.Species=sample.Species;pos.SampleLevel=sample.Level;}
   if(mode==Kind.Fixed||mode==Kind.Gift||mode==Kind.Starter)pos.SampleItem=sample.Item;
   if(pos.Mode==Kind.Egg)Pilot.Require(sample.Egg&&sample.Species==pos.Species,"未识别出预期的蛋，已回到起点。");
   int offset=pos.OffsetOf(sample,probe);
#if ACCEPT
   Console.WriteLine("QA calibrated "+sample.Name+" "+sample.Pid.ToString("X8")+" "+sample.Stats+" seed "+pos.Seed.ToString("X8")+" offset="+offset+" lead="+pos.LeadAbility);
#endif
   Pilot.Require(offset>=0,"试运行结果未能匹配预测，已回到起点。请确认站位、首发特性和游戏版本。");
   if(pos.TowerEntei)Pilot.Require(pos.excludedRoutes!=0&&offset==pos.EnteiOffset(pos.Seed),"炎帝生成时机与烧焦塔路线不符，已回退。请在首次放出前重新读取。");
   pos.Offset=offset;
   if(pos.Rod)pos.VerifiedCast=offset+probe;
  }finally{p.Call(token.IsCancellationRequested?"STOP":"UNDO");}
  token.ThrowIfCancellationRequested();
  if(!pos.Id)pos.Measure(p,token);
  if(pos.StepGrass)pos.CalibrateTurns();
  return pos;
 }
 StarterTarget Predict(uint seed,int n){
  if(Id){
   var time=Clock.AddSeconds(n/240);
   if(FrameClock)FrameAt((long)idFirstFrame+n-Offset,out time);
   var init=Mt4.Seed(time.AddHours(ClockOffset),Delay+(uint)n);
   var id=Mt4.Id(init);
   return new StarterTarget{Advance=n,Tid=(int)(id&65535),Sid=(int)(id>>16),Pid=init,IsId=true,At=time,FrameClock=FrameClock};
  }
  if(Battle){
   if(Game.Johto&&Mode==Kind.Fixed&&Species==130)return Random4.RedGyarados(seed,n,Tid,Sid);
   var battle=Random4.Field(seed,n,Tid,Sid,Species,Area,Mode==Kind.Surf||Rod,SyncNature,Game.Johto,LeadAbility,FemaleLead);
   if(Encounter!=null){battle.Level=Encounter.Level;battle.Form=Encounter.Origin?1:0;}
   if(Mode==Kind.Fixed&&KnownItem)battle.Item=Species==250?44:Species==492?157:234;
   return battle;
  }
  if(Mode==Kind.Egg||Mode==Kind.Generate){
   uint basePid=Mode==Kind.Generate?seed:EggSeed;
   return new StarterTarget{Advance=n,Tid=Tid,Sid=Sid,Species=Dex.Baby(first,second,basePid),Egg=true,
    OriginalPid=basePid,Pid=Random4.EggPid(basePid,foreign,Tid,Sid),Pending=Mode==Kind.Generate,
    Ivs=Mode==Kind.Generate?0:Random4.Inherit(seed,first.Ivs,second.Ivs,Game.Johto)};
  }
  var target=Starter.Predict(seed,n,Tid,Sid);target.Species=Species;
  if(Mode==Kind.Roamer&&SampleLevel.HasValue)target.Level=SampleLevel.Value;
  if(StageGift)target.Item=Species==483?135:Species==484?136:112;
  if(Encounter!=null){target.Egg=Encounter.Egg;target.Level=Encounter.Level;target.Form=Encounter.Origin?1:0;}
  return target;
 }
 int OffsetOf(StarterTarget actual,int dispatch){
  if(Id){
   if(Mt4.Id(actual.Pid)!=((uint)actual.Sid<<16|(uint)actual.Tid))return -1;
   var stamp=Clock.AddHours(ClockOffset);
   if(FrameClock)FrameAt((long)idFirstFrame+dispatch,out stamp);
   int off=(int)((actual.Pid-Delay-(uint)dispatch-(uint)(stamp.Year-2000))&65535);
   return off<=(Game.Version==Edition.Platinum?1800:360)?off:-1;
  }
  uint local=Jump(Seed,dispatch);
  // Nature rerolls can make several earlier starts produce the very
  // same enemy. Check the full turn sequence first, before the fallback.
  if(StepGrass&&StandardField){
   int turns=GrassRolls(local);
   if(turns>=0&&Predict(Jump(local,turns),dispatch+turns).Matches(actual))return turns;
  }
  for(int i=0;i<=512;i++,local=Starter.Next(local))
    if(Predict(local,dispatch+i).Matches(actual))return i;
  return -1;
 }
 // Advance the DS linear congruential generator by composing powers of its affine step.
 internal static uint Jump(uint seed,int distance){
  unchecked{
   uint a=0x41C64E6D,b=0x6073;
   for(int n=distance;n>0;n>>=1){
    if((n&1)!=0)seed=a*seed+b;
    b*=a+1;a*=a;
   }
   return seed;
  }
 }
 public List<StarterTarget> Search(int range,bool shiny,int nature,int tid,int sid,int minIV,int wanted,CancellationToken token,out int count,Func<StarterTarget,bool> include=null,Action<int,List<StarterTarget>> publish=null,bool allTimings=false){
  if(TimedLab){
   if(castCandidate)BootShift=CastBird?3:2;
   return SearchLab(range,shiny,nature,minIV,wanted,token,out count,include);
  }
  if(Id&&!FrameClock&&Clock<DateTime.Now.AddSeconds(9))Clock=DateTime.Now.AddSeconds(24);
  var result=new List<StarterTarget>();
  if(Mode==Kind.Delivery){
   foreach(var t in Deliveries){
    token.ThrowIfCancellationRequested();
    if(t.Species==490&&t.Egg&&t.Shiny)continue;
    if(t.Advance>=range||shiny&&!t.Shiny||nature>=0&&t.Pid%25!=nature||wanted!=0&&t.Species!=wanted)continue;
    if(minIV>0){
     int perfect=0;for(int i=0;i<6;i++)if(((t.Ivs>>(i*5))&31)==31)perfect++;
     if(perfect<minIV)continue;
    }
    if(include==null||include(t))result.Add(t);
   }
   count=result.Count;return result;
  }
  if(QuietScent&&!Birds&&!allTimings)range=Math.Min(range,Offset+1);
  if(StepGrass){turnInputs.Clear();if(!movingField&&(!PredictableGrass||!Birds&&secondsPerAdvance<=0))range=Math.Min(range,Offset+1);}
  var mt=Mode==Kind.Generate?new Mt4(MtState,MtIndex):null;
  // Egg PID prediction consumes one continuous MT stream. Other modes have independent blocks.
  int workers=mt!=null?1:Math.Max(1,Math.Min(8,Environment.ProcessorCount-1));
  var options=new System.Threading.Tasks.ParallelOptions{CancellationToken=token,MaxDegreeOfParallelism=workers};
  const int chunk=16384;
  for(int start=0;start<range;){
   int end=start+Math.Min(range-start,workers*chunk);
   var blocks=new List<StarterTarget>[1+(end-start-1)/chunk];
   int batchStart=start;
   int[] triggers=null;
   if(StepGrass)PrepareGrassTriggers(start,end,token,out triggers);
   System.Threading.Tasks.Parallel.For(0,blocks.Length,options,i=>{
    int lo=batchStart+i*chunk,hi=lo+Math.Min(chunk,end-lo);
    uint s=Jump(Seed,lo);
    var found=new List<StarterTarget>();
    for(int n=lo;n<hi;n++,s=Starter.Next(s)){
     if((n&511)==0)token.ThrowIfCancellationRequested();
     if(!StepGrass&&(!allTimings||Id||mt!=null)&&n<Offset||Id&&((n-Offset)&1)!=0)continue;
     if(StepGrass&&triggers[n-batchStart]==0)continue;
     if(Natural&&Scent&&!Game.Johto&&n>Offset&&
       (n-Offset>firstFieldBattle||turnGaps.ContainsKey(n-Offset)))continue;
     DateTime sample;
     if(Id&&FrameClock&&!FrameAt((long)idFirstFrame+n-Offset,out sample))continue;
     var t=Predict(mt==null?s:mt.Next(),n);
     if(Id){if((tid>=0&&t.Tid!=tid)||(sid>=0&&t.Sid!=sid))continue;}
     else {
      if((t.NoBite&&n!=VerifiedCast)||(shiny&&!t.Shiny)||(nature>=0&&t.Pid%25!=nature)||(wanted!=0&&t.Species!=wanted))continue;
      if(minIV>0&&!t.Pending){
       int x=0;for(int j=0;j<6;j++)if(((t.Ivs>>(5*j))&31)==31)x++;
       if(x<minIV)continue;
      }
     }
     if(include!=null&&!include(t))continue;
     if(!StepGrass&&n<Offset)t.Blocked="早于本次校准的最短操作时间。";
     found.Add(t);
    }
    blocks[i]=found;
   });
   foreach(var block in blocks){
    if(StepGrass)foreach(var row in block)turnInputs[row.Advance]=triggers[row.Advance-batchStart]-1;
    result.AddRange(block);
   }
   start=end;
   if(publish!=null)publish(end,result);
  }
  count=result.Count;
  return result;
 }
 public void VerifyReturn(Pilot p){
  Check(p);
  var snapshot=p.Call("VERIFY_RETURN").Split(' ');
  Pilot.Require(snapshot.Length>=7&&int.Parse(snapshot[0])==Tid&&int.Parse(snapshot[1])==Sid&&
   int.Parse(snapshot[2])==Team&&Convert.ToUInt32(snapshot[3],16)==Seed&&int.Parse(snapshot[6])==Map,
   "未确认回退，请重新读取当前位置。");
  if(Mode==Kind.Generate)Pilot.Require(snapshot.Length>=8&&int.Parse(snapshot[4])==MtIndex&&snapshot[7]==MtState,"生蛋乱数未恢复，请重新读取当前位置。");
 }
 public void Check(Pilot p){
  Pilot.Require(p.Key==Session&&File.Exists(p.Snapshot)&&Pilot.Hash(p.Snapshot)==Hash,"位置记录已变更，请重新读取当前位置。");
 }
 // Several adjacent starts can produce the same PID and IVs. Only an
 // unambiguous full prediction in this local window can direct a replay.
 int FieldDrift(StarterTarget expected,StarterTarget actual){
  bool book=expected.Scheduled;
  if(book&&!expected.ContinueSeed.HasValue)return 0;
  uint origin=book?expected.ContinueSeed.Value:Seed;
  int goal=book?Arrival(origin)+BookingOffset(origin):expected.Advance;
  int found=0;
  for(int d=-4;d<=4;d++){
   if(goal+d<0)continue;
   if(StepGrass&&movingField){
    if(goal+d<2)continue;
    uint roll=Jump(origin,goal+d-2);
    if(Percent(ref roll)>=40||Percent(ref roll)>=Area.Rate)continue;
   }
   var row=Predict(Jump(origin,goal+d),book?expected.Advance:goal+d);
   if(!row.Matches(actual))continue;
   try{CheckResult(row,actual);}catch(InvalidDataException){continue;}
   if(d==0||found!=0)return 0;
   found=d;
  }
  return found;
 }
 StarterTarget Take(Pilot p,int dispatch,CancellationToken token,Action<string> report,StarterTarget expected=null,string run="",bool preMenu=false,int retry=0){
  Check(p);token.ThrowIfCancellationRequested();
  bool guardWild=expected!=null&&Mode==Kind.Grass&&Game.Code=="CPUJ";
  try{
   int tunes=retry>0&&expected!=null&&expected.Scheduled&&CanTuneEgg&&!Natural?retry:0;
   bool follow=retry>0&&expected!=null&&expected.Scheduled&&FollowEgg&&!Natural&&tunes==0;
   bool alignCast=BookWithBird&&expected!=null&&expected.Scheduled;
   latestSummaryAdvance=0;
   if(StandardField&&Scent&&expected!=null&&!expected.Scheduled&&dispatch>0&&!Birds){
    report("正在原地等待乱数推进，随后使用甜甜香气。");
    run=" STILL"+run;
   }
   if(StepGrass&&movingField&&expected!=null&&!expected.Scheduled&&dispatch>0){
    int left=expected.Advance-2-dispatch;
    Pilot.Require(left>=8&&left<=128,"目标已过近，已保留读取点。请重新筛选。");
    run=" TRACK"+left.ToString(CultureInfo.InvariantCulture)+run;
   }
   string begin=p.Call("BEGIN "+(StepGrass?"GrassTurn":Mode.ToString())+" "+Seed.ToString("X8")+" "+dispatch+" "+((uint)Tid|((uint)Sid<<16)).ToString("X8")+" "+Species+(PhoneRow>0&&dispatch>0?" PHONE"+PhoneRow:alignCast?ChatCommand:Birds&&dispatch>0?ChatCommand+(preMenu?" PREMENU":""):"")+(expected!=null&&(Id||expected.Scheduled)?" AT"+expected.At.ToString("yyyyMMddHHmmss",CultureInfo.InvariantCulture)+(expected.Scheduled?" LAB"+expected.ContinueSeed.Value.ToString("X8")+":"+expected.Advance+TimeTag(expected)+EntryToken(expected.ContinueSeed.Value)+FieldToken(expected.ContinueSeed.Value)+(expected.GiftDraws!=0?" DRAW"+expected.GiftDraws:"")+(MovingCase&&checkingCase?" LOOK":""):""):"")+run+(retry>0&&(run.Length>0||Rod||Scent||Mode==Kind.Generate)?" TRY"+retry:"")+(Mode==Kind.Generate&&expected!=null?" EGG"+expected.OriginalPid.ToString("X8"):"")+(tunes>0?" TUNE"+tunes+BirdSlot:follow?" FOLLOW"+retry:"")+phrase+(guardWild?" KEEP4":""));
   if(begin.StartsWith("RESUMED ")){
    string point=begin.Substring(8);
    Journal.Event("局部重试",Mode+" "+point+"/"+dispatch+" PID="+expected.Pid.ToString("X8"));
    report(Rod&&point==dispatch.ToString()?"正在原抛竿点调整收竿时机":"已从第 "+point+" 帧附近恢复，继续对准原目标");
   }
   string last="";
   int correction=0,attempts=0,priorRelease=-1,lakeStart=0,lakeEnd=128,lakePoint=128;
   var elapsed=System.Diagnostics.Stopwatch.StartNew();
   bool entering=run.Contains(" AFTER");
   for(;;){
    token.ThrowIfCancellationRequested();
    string reply=p.Call("STATUS");
    if(MovingCase&&reply=="CASE_GAP")throw new CaseGap();
    if(MovingCase&&expected!=null&&expected.Scheduled&&reply.StartsWith("CASE_TURN ")){
     int shift=int.Parse(reply.Substring(10),CultureInfo.InvariantCulture);
     if(attempts++<8&&p.Call("LAB_ADJUST "+shift+" 0")=="RETRY"){
      report("正在从开包前的快照核对原目标");continue;
     }
     throw new CaseGap();
    }
    if(guardWild&&reply.StartsWith("KEPT_WILD",StringComparison.Ordinal))return InterruptedWild(expected,reply);
    if(reply.StartsWith("DONE ")){
     string raw=reply.Substring(5);
     if(Id){
      string[] pair=raw.Split(' ');uint id=Convert.ToUInt32(pair[0],16);
      if(FrameClock&&expected==null)idFirstFrame=int.Parse(pair[2]);
      return new StarterTarget{IsId=true,Pid=Convert.ToUInt32(pair[1],16),Tid=(int)(id&65535),Sid=(int)(id>>16),Raw=pair[0]+" "+pair[1]};
     }
     if(Mode==Kind.Roamer){
      var parts=raw.Split(' ');
      int mon=int.Parse(parts[0]);
      Pilot.Require(Array.IndexOf(ReleaseList.For(Game),mon)>=0&&(Species==0||Species==mon),"游走记录与版本或目标不符。");
      Pilot.Require(parts.Length==5&&parts[4].Length==40,"游走数据长度不正确。");
      var actual=new StarterTarget{Raw=parts[4],Species=mon,Tid=Tid,Sid=Sid,Pid=Convert.ToUInt32(parts[1],16),Ivs=Convert.ToUInt32(parts[2],16)&0x3fffffffu,Level=int.Parse(parts[3])};
      actual.Ability=DisplayDex.Ability(actual);
      if(expected!=null&&expected.Scheduled&&!actual.Matches(expected)){
       uint initial=expected.ContinueSeed.Value;
       int observed=-1;
       for(int i=0;i<=128;i++){
        if(Predict(Jump(initial,BootShift+i),expected.Advance).Matches(actual)){observed=i;break;}
       }
       if(Game.Johto&&Map==362&&attempts++<3&&(priorRelease<0||observed!=priorRelease)&&p.Call("HARBOR_RETRY")=="RETRY"){
        priorRelease=observed;
        report("RETRY "+attempts);report("正在从同一预约站位调整出门与对话时机，第 "+attempts+" 次重试。");continue;
       }
       if(observed>=0){
        releaseOffsets[initial]=observed;
        throw new InvalidDataException("本次游走生成前实际消耗 "+observed+" 次。已记录该种子的偏移并回退，请重新筛选。");
       }
      }
      return actual;
     }
     if(Mode==Kind.Generate){
      var held=Predict(Convert.ToUInt32(raw,16),dispatch);held.Raw=raw;return held;
     }
     var received=Starter.ReadParty(raw);
     Pilot.Require(received.Species>=1&&received.Species<=493,"没有读到有效的宝可梦。");
     if(movingField&&expected!=null&&!received.Shiny&&!received.Matches(expected)&&
        (expected.Scheduled||StepGrass&&dispatch>0)&&attempts<6){
      token.ThrowIfCancellationRequested();
      int drift=FieldDrift(expected,received);
      token.ThrowIfCancellationRequested();
      if(p.Call("FIELD_RETRY"+(drift==0?"":" "+drift.ToString(CultureInfo.InvariantCulture)))=="RETRY"){
       if(drift!=0)report("实遇比目标"+(drift>0?"晚":"早")+"了 "+Math.Abs(drift)+" 次乱数推进，正在复测原目标。");
       attempts++;report("路人活动改变了遇敌时机，正在从附近重试原目标。");continue;
      }
     }
     if(!(MovingCase&&run.StartsWith(" AFTER",StringComparison.Ordinal))&&expected!=null&&expected.Scheduled&&!received.Matches(expected)&&received.Species==expected.Species&&
        (Mode==Kind.Fixed||MovingCase||MovingGift||MovingCourier||Mode==Kind.Gift&&Encounter!=null&&(Encounter.Group=="fossil"||Encounter.Auto))){
      int delta=0,baseDraw=Arrival(expected.ContinueSeed.Value)+BookingOffset(expected.ContinueSeed.Value)+expected.GiftDraws;
      for(int i=-Math.Min(4,baseDraw);i<=4;i++){
       if(i==0)continue;
       uint seedAt=Jump(expected.ContinueSeed.Value,baseDraw+i);
       if((MovingCourier?DeliveryAt(seedAt,expected.Advance):Predict(seedAt,expected.Advance)).Matches(received)){
        delta=i;break;
       }
      }
#if ACCEPT
      Acceptance.Log("ADJUST "+expected.Pid.ToString("X8")+" got="+received.Pid.ToString("X8")+" draw="+baseDraw+" delta="+delta+" previous="+correction);
#endif
      // Bracket the desired draw using actual encounter results on either side.
      // Never replace the selected seed, delay or target PID.
      if(LakeRed&&delta!=0&&attempts<7){
       if(delta>0)lakeEnd=lakePoint;else lakeStart=lakePoint;
       lakePoint=(lakeStart+lakeEnd)/2;
       attempts++;
       if(lakePoint>lakeStart&&p.Call("LAB_ADJUST 0 "+lakePoint)=="RETRY"){
        report("RETRY "+attempts);report("正在从同一预约起点调整湖畔对话，重试所选目标。");continue;
       }
      }
      if(MovingCase&&delta!=0&&attempts<6){
       attempts++;
       if(p.Call("LAB_ADJUST "+delta+" 0")=="RETRY"){
        report("RETRY "+attempts);report("进图时机有偏差，正在重试同一只初始搭档。");continue;
       }
       return received;
      }
      correction-=delta;
      if(delta!=0&&Math.Abs(correction)<=4&&attempts++<5&&
         p.Call("LAB_ADJUST "+correction+" "+(attempts/2*3))=="RETRY"){
       report("RETRY "+attempts);report(Mode==Kind.Fixed||MovingGift||MovingCourier?"触发时机发生变化，已回退重试所选目标。":"研究员对话消耗改变，已回到柜台重试所选目标。");continue;
      }
     }
     return received;
    }
    Pilot.Require(reply.StartsWith("WORK "),"任务已结束，请重新读取当前位置。");
    if(last!=reply){
     var detail=reply.Substring(5);
     int slash=detail.IndexOf('/'),amount;
     if(slash>0&&int.TryParse(detail.Substring(0,slash),out amount))
      latestSummaryAdvance=Math.Max(latestSummaryAdvance,amount);
     if(entering&&detail.Contains(" FAST ")){elapsed.Restart();entering=false;}
     if(detail.Contains(" FAST")||detail.Contains(" FINE"))
      detail+=" "+elapsed.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture);
     report(detail);last=reply;
    }
    token.WaitHandle.WaitOne(reply.Contains(" FAST")?140:40);
   }
  }catch(OperationCanceledException){
   if(guardWild&&p.Live){
    string reply=EndWild(p,true);
    if(reply!="MANUAL")return InterruptedWild(expected,reply);
   }else if(p.Live)p.Call("STOP");
   throw;
  }catch{
   if(guardWild&&p.Live){
    string reply=EndWild(p,false);
    if(reply!="MANUAL")return InterruptedWild(expected,reply);
   }else if(p.Live){
    File.WriteAllText(p.PathIn("stop-hunt"),"stop");
    try{p.Call("UNDO");}catch{throw new IOException("未确认回退。请取消暂停，点击「恢复位置」。");}
   }
   throw;
  }
 }
 // Rewind the Gen IV LCG analytically, never the cartridge. Each plan
 // reaches the original four Method 1 draws via a different Continue.
 sealed class StarterRoute {
  internal DateTime Start,At;
  internal int Delay,After,Cost;
  internal uint Seed;
 }
 IEnumerable<StarterRoute> StarterRoutes(StarterTarget target,bool todayOnly=false){
  uint initial=Jump(Seed,target.Advance);
  if(!Predict(initial,target.Advance).Matches(target))yield break;
  // Rank short routes on the current game date first. The computer clock is never changed.
  var day=Clock.Year>=2000&&Clock.Year<=2099?Clock.Date:DateTime.Today;
  for(int draws=1;draws<=2200;draws++){
   initial=unchecked((initial-0x6073u)*0xeeb9eb65u);
   int hour=(int)(initial>>16)&255;
   if(draws<55||hour>=24)continue;
   // Japanese Platinum's Continue is sampled on odd delays. On the
   // bundled frame clock delay zero is at movie frame 127. Check again
   // in the new session before pressing A, and verify the actual seed.
   int year=day.Year;
   if((((int)(initial&65535)-year+2000)&1)==0)year+=year==2099?-1:1;
   if(todayOnly&&year!=day.Year)continue;
   int delay=(int)(initial&65535)-(year-2000);
   if(delay<700||delay>26000)continue;
   int phase;
   var sameDay=day.AddYears(year-day.Year);
   long seconds=(long)(Pilot.FrameTime(sameDay,127+delay,out phase)-sameDay).TotalSeconds;
   if(phase>10&&(phase<26||phase>=58))continue;
   // Immediately after a second boundary the RTC poll still reflects
   // the preceding second. The bridge rejects any different result.
   if(phase<=10)seconds--;
   for(int distance=0;distance<=(todayOnly?0:366);distance++){
    int delta=(distance+1)/2*(distance%2==1?1:-1);
    var date=sameDay.AddDays(delta);
    if(date.Year!=year)continue;
    int sum=((int)(initial>>24)-date.Month*date.Day)&255;
    if(sum>118)continue;
    var at=date.AddHours(hour).AddMinutes(sum/2).AddSeconds((sum+1)/2);
    var start=at.AddSeconds(-seconds);
    if(start.Year<2000||(todayOnly&&start.Date!=day)||Mt4.Seed(at,(uint)delay)!=initial)continue;
    yield return new StarterRoute{Seed=initial,At=at,Start=start,Delay=delay,After=draws,
     Cost=delay+draws*8+(date==day?0:8000)+Math.Min(14000,Math.Abs((date-day).Days)*12)};
    break;
   }
  }
 }
 static bool SameBattery(Pilot p,string backup){
  if(!File.Exists(p.Battery))return false;
  using(var input=new FileStream(p.Battery,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
  using(var sha=System.Security.Cryptography.SHA256.Create())
   return BitConverter.ToString(sha.ComputeHash(input)).Replace("-","")==Pilot.Hash(backup);
 }
 internal string StarterRecovery;
 // Clocked Continue is cheap compared to a long wait for moving NPCs.
 // Only offer it from the matching cartridge, never for a requested time.
 bool CanUseCase(Pilot p,StarterTarget t){
  return AllowClock&&Mode==Kind.Starter&&Game.Code=="CPUJ"&&Map==Starter.Route201&&Team==0&&
   !t.Scheduled&&!p.NewTrainer&&p.Isolated&&p.Dir!=null&&File.Exists(p.PathIn("before.dsv"));
 }
 readonly Dictionary<int,StarterRoute[]> fastCases=new Dictionary<int,StarterRoute[]>();
 double RouteSeconds(StarterRoute r){
  // Include boot, re-verifying the position, pickup and the two snapshots.
  double frame=secondsPerFrame>0?secondsPerFrame:0.0036;
  double draw=secondsPerAdvance>0?secondsPerAdvance:frame*7;
  return 3+trialSeconds+frame*1200+Math.Max(0,r.Delay-600)*frame*0.20+draw*r.After;
 }
 StarterRoute[] FastCases(Pilot p,StarterTarget target,bool natural){
  if(natural||target.Advance-Offset<1800||!CanUseCase(p,target)||p.RunningClock.HasValue||
     p.RtcStart.HasValue||p.RtcHour>=0||p.RtcDay>=0||target.Unavailable!=null||target.Species!=Species)return null;
  StarterRoute[] routes;
  lock(fastCases)if(fastCases.TryGetValue(target.Advance,out routes))return routes;
  double direct=Estimate(target.Advance,false,0);
  if(direct<=0)direct=(target.Advance-Offset)*0.022;
  double budget=direct*0.65;
  var shortlist=new List<StarterRoute>();
  foreach(var r in StarterRoutes(target,true).OrderBy(RouteSeconds)){
   double cost=RouteSeconds(r);
   if(cost>budget||shortlist.Count==2)break;
   shortlist.Add(r);budget-=cost;
  }
  lock(fastCases){
   if(fastCases.Count>=512)fastCases.Clear();
   return fastCases[target.Advance]=shortlist.Count>0?shortlist.ToArray():null;
  }
 }
 // The source trial already proved the dialogue, species and input script.
 // Recheck the fresh game's site, clock, cartridge and trainer and save a
 // rollback point, without issuing a second, unrelated starter as a probe.
 HuntPosition ContinueAtCase(Pilot copy,string origin,StarterRoute route){
  if(copy.Call("CASE_SITE")!=origin||copy.RunningClock!=route.Start)return null;
  string[] info=copy.CaptureStarter().Split(' ');
  if(info.Length<7||int.Parse(info[0])!=Tid||int.Parse(info[1])!=Sid||
    info[2]!="0"||int.Parse(info[6])!=Map)return null;
  string[] rtc=copy.Call("RTC_BASE").Split(' '),lab=copy.Call("LAB").Split(' ');
  if(rtc.Length!=3||rtc[0]!="127"||lab.Length!=4||lab[0]!="LAB"||int.Parse(lab[1])+64>route.Delay)return null;
  var now=AtFrame(route.Start,long.Parse(rtc[1]));
  if(!ClockMatches(copy,route.Start,Date(rtc[2]),now))return null;
  return new HuntPosition{Game=copy.Game,Mode=Kind.Starter,Species=Species,Encounter=Encounter,
   Session=copy.Key,Seed=Convert.ToUInt32(info[3],16),Tid=Tid,Sid=Sid,Team=0,Map=Map,
   Hash=Pilot.Hash(copy.Snapshot),frameStart=copy.RunningClock};
 }
 internal DateTime? FastCaseTime(Pilot p,StarterTarget t,bool natural){
  var routes=FastCases(p,t,natural);
  return routes==null?(DateTime?)null:routes[0].At;
 }
 internal double TargetSeconds(Pilot p,StarterTarget t,bool natural,int phone){
  var routes=FastCases(p,t,natural);
  return routes==null?Estimate(t.Advance,natural,phone):RouteSeconds(routes[0]);
 }
 // Only replace the active session after the game has actually issued
 // the selected starter. The held source survives cancellation or a miss.
 internal Pilot HitSelected(Pilot source,StarterTarget target,CancellationToken token,Action<string> report,Action<Pilot> display){
  OtherWild=null;WildManual=WildInterrupted=WildExact=false;
  if(target.SeedBoot.HasValue)return HitAlternate(source,target,token,report,display);
  bool eligible=CanUseCase(source,target);
  StarterRecovery=null;
  var fast=FastCases(source,target,Natural);
  var attempted=new HashSet<uint>();
  if(fast!=null){
   token.ThrowIfCancellationRequested();
   if(Encounter!=null)Encounter.RequireMatch(target);
   Check(source);
   Received=null;Proof=ProofError=null;
   var quick=TryCase(source,target,token,report,display,fast,attempted,true);
   if(quick!=null)return quick;
   token.ThrowIfCancellationRequested();
   report("正在从原位置推进到所选目标");
  }
  try{Hit(source,target,token,report,eligible);return source;}
  catch(MissedRowException){
   if(!eligible)throw;
   token.ThrowIfCancellationRequested();
   var remaining=StarterRoutes(target).Where(r=>!attempted.Contains(r.Seed)).OrderBy(r=>r.Cost).Take(4);
   var recovered=TryCase(source,target,token,report,display,remaining,attempted,false);
   if(recovered!=null)return recovered;
   throw;
  }
 }
 Pilot TryCase(Pilot source,StarterTarget target,CancellationToken token,Action<string> report,
  Action<Pilot> display,IEnumerable<StarterRoute> routes,HashSet<uint> attempted,bool quick){
   VerifyReturn(source);
   var origin=source.Call("CASE_SITE");
   var battery=source.PathIn("before.dsv");
   if(source.RunningClock.HasValue){
    if(source.Call("AUTO_SAVE")!="SAVED")return null;
    source.SyncClockBattery(source.PathIn(@"StateSlots\game.ds9"));
   }
   if(origin=="NONE"||!SameBattery(source,battery))return null;
   source.Hold();
   bool adopted=false;
   try{
    foreach(var route in routes){
     token.ThrowIfCancellationRequested();
     if(!attempted.Add(route.Seed))continue;
     if(!quick||attempted.Count>1)report("RETRY "+(attempted.Count+(quick?0:1)));
     report(quick?"正在加速领取"+target.Name:"正在用存档副本重新对准同一只"+target.Name+"。");
     var copy=new Pilot{Rom=source.Rom,Isolated=true,RestoreBattery=battery,RtcStart=route.Start};
     bool keep=false;
     try{
      copy.Start(true);copy.RestoreBattery=null;
      Pilot.Require(copy.RomHash==source.RomHash&&SameBattery(copy,battery),"游戏或副本校验失败，已保留原位置。");
      copy.ConnectDisplay();display(copy);
      copy.SkipIntro(token,delegate{});
      token.ThrowIfCancellationRequested();
      var other=ContinueAtCase(copy,origin,route);
      if(other==null)break;
      var predicted=other.Predict(Jump(route.Seed,route.After),target.Advance);
      Pilot.Require(predicted.Matches(target)&&predicted.Shiny==target.Shiny,"读档预测与原目标不一致，已保留原位置。");
      string command=" AT"+route.At.ToString("yyyyMMddHHmmss",CultureInfo.InvariantCulture)+" LAB"+route.Seed.ToString("X8")+":"+route.Delay+" AFTER"+route.After;
      StarterTarget actual;
      try{actual=other.Take(copy,0,token,detail=>{
       report(detail.Contains(" FASTCLOCK ")?(quick?"正在加速读档":"正在重新读档"):detail);
      },target,command);}
      catch(SkipException){continue;}
      catch(ClockMissException){continue;}
      catch(InvalidDataException ex){
       if(!quick)throw;
       // If the saved game cannot repeat the dialogue, keep the untouched
       // live position and use its ordinary route instead.
       Journal.Failure("加速读档未通过",ex);
       break;
      }
      token.ThrowIfCancellationRequested();
      if(!actual.Matches(target))continue;
      CheckResult(target,actual);
      copy.Call("COMMIT");
      token.ThrowIfCancellationRequested();
      // Keep a restorable snapshot of the original field, including
      // unsaved gameplay, before retiring the first emulator.
      source.ResumeGame();VerifyReturn(source);
      Pilot.Require(source.Call("AUTO_SAVE")=="SAVED","未能备份原位置，已取消切换。");
      Journal.Save(source,null,null,"",0,TimeSpan.Zero);
      token.ThrowIfCancellationRequested();
      source.CloseGame();
      adopted=keep=true;
      copy.ParkedWild=source.ParkedWild;source.ParkedWild=null;
      copy.RtcStart=source.RtcStart;copy.RtcDay=source.RtcDay;copy.RtcHour=source.RtcHour;
      copy.Save=source.Save;copy.SaveHash=source.SaveHash;
      Received=actual;MeasuredAdvance=-1;target.Blocked=null;
      missedRows.Remove(RouteKey(target,Natural,PhoneRow));
      StarterRecovery=(quick?"已用同日读档加速命中所选目标。":"已用副本读档命中同一目标。")+"游戏时间 "+route.At.ToString("yyyy-MM-dd HH:mm:ss")+
       "，读档后推进 "+route.After+" 次，原目标帧 "+target.Advance+"。";
      try{Proof=Evidence.Write(copy,target,actual,Mode,StarterRecovery);}catch(Exception ex){ProofError=ex.Message;}
      try{source.ClearSessions();}catch(IOException ex){Journal.Failure("工作副本保留",ex);}
      return copy;
     }finally{
      if(!keep){
       display(null);copy.Detach();
       if(copy.Live){copy.Ds.Kill();copy.Ds.WaitForExit(4000);}
       copy.ClearSessions();
      }
     }
    }
   }finally{
    if(!adopted&&source.Live){source.ResumeGame();VerifyReturn(source);}
   }
   return null;
 }
 // Probe the visible phone rows only when generating a Johto egg. A failed
 // call must roll back to the verified snapshot before trying another row.
 // Keep the original PID, offset and selected target for every attempt.
 StarterTarget TakeEggByPhone(Pilot p,int dispatch,CancellationToken token,Action<string> report,StarterTarget target,int retry,string run,ref int chosen){
  bool overshot=false;
  // Row four is a useful first probe on the tested saves, never a fixed assignment.
  foreach(int row in chosen>0?new[]{chosen}:new[]{4,5,1,2,3,6}){
   token.ThrowIfCancellationRequested();
   report("正在自动选择生蛋电话联系人，第 "+row+" 行");
   PhoneRow=row;
   try{
     var result=Take(p,dispatch,token,report,target,run,false,retry);
     chosen=row;return result;
    }
   catch(PhoneAdvanceException e){
    token.ThrowIfCancellationRequested();
    overshot|=e.Overshot;
    VerifyReturn(p);
   }finally{PhoneRow=0;}
  }
  if(overshot)throw new PhoneAdvanceException("电话跳过第 "+target.Advance+" 帧，已回退。可换单帧联系人或预约读档。",true);
  throw new PhoneAdvanceException("未找到能推进的联系人，已回退。请检查电话列表或预约读档。");
 }
 int caseCap;
 // Reuse the same Continue snapshot after the adjacent button frames
 // straddle the desired draw. The encounter RNG state must be identical.
 IEnumerable<StarterRoute> CaseTimes(StarterTarget chosen,CancellationToken token){
  DateTime day=chosen.At.Date;
  uint goal=Jump(chosen.ContinueSeed.Value,BootShift+Offset+chosen.GiftDraws);
  var exact=Predict(goal,chosen.Advance);
  if(!exact.Matches(chosen)||exact.Shiny!=chosen.Shiny||day!=Clock.Date)yield break;
  uint seed=goal;
  for(int n=1;n<=1800;n++){
   seed=unchecked((seed-0x6073u)*0xeeb9eb65u);
   if((n&63)==0)token.ThrowIfCancellationRequested();
   int hour=(int)(seed>>16)&255, sum=((int)(seed>>24)-day.Month*day.Day)&255;
   int d=(int)(seed&65535)-(day.Year-2000);
   if(n<BootShift||hour>=24||sum>118||d<LabDelay+64||d+n>caseCap||((d-LabDelay)&1)!=0||seed==chosen.ContinueSeed.Value)continue;
   int phase;
   var elapsed=Pilot.FrameTime(day,labFrameBase+d,out phase)-day;
   if(phase<26||phase>=58)continue;
   var at=day.AddHours(hour).AddMinutes(Math.Min(sum,59)).AddSeconds(Math.Max(0,sum-59));
   var start=at-elapsed;
   if(start.Date!=day||Mt4.Seed(at,(uint)d)!=seed||Jump(seed,n)!=goal)continue;
   yield return new StarterRoute{Seed=seed,At=at,Start=start,Delay=d,After=n,Cost=d+n*10};
  }
 }
 StarterTarget RetryBriefcase(Pilot p,StarterTarget chosen,CancellationToken token,Action<string> report,out StarterRoute via){
  via=null;
  token.ThrowIfCancellationRequested();
  if(!MovingCase||Game.Code!="CPUJ"||Team!=0||!chosen.Shiny||!chosen.Scheduled||chosen.SeedBoot.HasValue||
     !explicitNear||!AllowClock||ManualSeedStream||!FrameClock||!directClock||ClockOffset!=0||
     labFrameBase<0||!p.FastCore||p.NewTrainer||!p.Isolated||!p.RunningClock.HasValue||checkingCase)return null;
  foreach(var route in CaseTimes(chosen,token).OrderBy(x=>x.Cost).Take(3)){
   token.ThrowIfCancellationRequested();
   VerifyReturn(p);
   var plan=Predict(Jump(route.Seed,route.After),route.Delay);
   plan.ContinueSeed=route.Seed;plan.At=route.At;plan.FrameClock=true;plan.SeedBoot=route.Start;
   if(!plan.Matches(chosen)||plan.Shiny!=chosen.Shiny)continue;
   report("开包时机被跳过，正在按同日游戏时间 "+route.At.ToString("HH:mm:ss")+" 重试原目标。");
   StarterTarget got;
   try{got=Take(p,0,token,report,plan," AFTER"+route.After.ToString(CultureInfo.InvariantCulture));}
   catch(SkipException){VerifyReturn(p);continue;}
   catch(ClockMissException){VerifyReturn(p);continue;}
   if(got.Matches(chosen)&&got.Shiny==chosen.Shiny){via=route;return got;}
   p.Call("UNDO");VerifyReturn(p);
   token.ThrowIfCancellationRequested();
  }
  token.ThrowIfCancellationRequested();
  return null;
 }
 public void Hit(Pilot p,StarterTarget target,CancellationToken token,Action<string> report,bool recoverCase=false){
  OtherWild=null;WildManual=WildInterrupted=WildExact=false;
  Received=null;
  if(Encounter!=null)Encounter.RequireMatch(target);
  if(target.Scheduled){
   string blocked=BookingBlock(target,Natural);
   Pilot.Require(blocked==null,blocked);
   Pilot.Require(TimedLab&&CanTimeLab&&target.Advance>=LabDelay+64&&target.Advance<=65000&&(Wild||Mode==Kind.Generate||target.Species==Species)&&!target.NoBite&&
    Mt4.Seed(target.At.AddHours(ClockOffset),(uint)target.Advance)==target.ContinueSeed.Value&&
    Booked(target),"读档条件已变更，请重新筛选。");
   Pilot.Require(lastLab==target||target.Unavailable==null,"预约时间已过，请刷新目标。");
   Proof=ProofError=null;
   StarterTarget actual;
   StarterRoute viaCase=null;
   for(int attempt=0;;attempt++){
    try{
     try{actual=Take(p,0,token,report,target,"",false,attempt);}
     catch(CaseGap){
      actual=RetryBriefcase(p,target,token,report,out viaCase);
      if(actual==null)throw;
     }
     if(KeepOtherWild(p,target,actual))return;
     if(Scent&&Game.Johto&&!actual.Matches(target)&&attempt<2){
      p.Call("UNDO");VerifyReturn(p);
      token.ThrowIfCancellationRequested();
      report("正在从开菜单前调整时机，保留原目标 · "+(attempt+1));
      continue;
     }
     break;
    }catch(RodOvershotException ex){
     skippedCasts.Add(target.ContinueSeed.Value);
     target.Blocked=ex.Message;
     throw;
    }catch(NoCatchException){
     if(!Rod||attempt>=4)throw;
     token.ThrowIfCancellationRequested();
     report("RETRY "+(attempt+1));
     report("未确认上钩。正在从同一次读档调整收竿时机，第 "+(attempt+2)+" 次。");
    }
   }
   // Revisit only this reservation. Walking direction, pace and the
   // field draw before the daycare check can affect inheritance.
   for(int retry=1;Mode==Kind.Generate&&Everstone&&actual.OriginalPid!=target.OriginalPid&&retry<(((CanTuneEgg||FollowEgg)&&!Natural)?10:4);retry++){
    if(token.IsCancellationRequested){p.Call("STOP");token.ThrowIfCancellationRequested();}
    p.Call("UNDO");
    report("RETRY "+retry);
    report(CanTuneEgg&&!Natural?"正在用聒噪鸟调整遗传判定，保留所选预约，第 "+retry+" 次重试。":FollowEgg&&!Natural?"正在与跟随宝可梦对话，保留所选预约，第 "+retry+" 次重试。":"正在从同一预约调整生蛋步速，第 "+retry+" 次重试。");
    actual=Take(p,0,token,report,target,"",false,retry);
   }
   try{
    token.ThrowIfCancellationRequested();
    if(Mode==Kind.Generate&&Everstone)Pilot.Require(actual.OriginalPid==target.OriginalPid,"不变之石的实际遗传结果与所选蛋不符。已返回原位置，未领蛋。");
    CheckResult(target,actual);
    p.Call("COMMIT");Received=actual;MeasuredAdvance=viaCase==null?target.Advance:-1;lastLab=target;
    if(viaCase!=null)p.UseSessionClock(viaCase.Start);
   }catch{if(p.Live)p.Call(token.IsCancellationRequested?"STOP":"UNDO");throw;}
   try{Proof=Evidence.Write(p,target,actual,Mode,"预约读档  "+target.At.ToString("yyyy-MM-dd HH:mm:ss")+"  初始种子 "+target.ContinueSeed.Value.ToString("X8")+"  读档延迟 "+target.Advance+"  进图消耗 "+(Arrival(target.ContinueSeed.Value)+target.GiftDraws)+(arrivalMaps!=null&&BootShift!=Arrival(target.ContinueSeed.Value)?"  校准消耗 "+BootShift:"")+"  生成偏移 "+BookingOffset(target.ContinueSeed.Value)+"  时差 "+ClockOffset+(target.StoneDraw>0?"  不变之石 MT 序号 "+target.StoneDraw:""));}catch(Exception ex){ProofError=ex.Message;}
   return;
  }
  string gap=WalkBlock(target.Advance,Natural,PhoneRow);
  Pilot.Require(gap==null,gap);
  Pilot.Require(target.Unavailable==null,target.Unavailable);
  int dispatch=DispatchAt(target.Advance);
  Pilot.Require(dispatch>=0,"该目标早于可操作的时机，请重新读取。");
  if(Id&&!FrameClock)Pilot.Require(target.At>DateTime.Now.AddSeconds(1),"该行的预约时间已过，请刷新目标再选择。");
  if(Mode==Kind.Delivery){
   Check(p);token.ThrowIfCancellationRequested();
   Pilot.Require(Deliveries.Contains(target)&&!(target.Species==490&&target.Egg&&target.Shiny),"请从当前礼物实测结果中选择。");
   Proof=ProofError=null;
   var gift=Take(p,target.Advance,token,report,target);
   bool restored=false;
   try{
    token.ThrowIfCancellationRequested();
    if(gift.Raw!=target.Raw){
     p.Call("UNDO");token.ThrowIfCancellationRequested();
     gift=Starter.ReadParty(p.Call("DELIVERY_RESTORE "+(target.Advance+1)));
     restored=true;
    }
    Pilot.Require(gift.Raw==target.Raw&&gift.Matches(target)&&gift.Ability==target.Ability,"礼物属性与所选记录不一致。");
    token.ThrowIfCancellationRequested();CheckResult(target,gift);p.Call("COMMIT");MeasuredAdvance=target.Advance;Received=gift;
   }catch{if(p.Live)p.Call(token.IsCancellationRequested?"STOP":"UNDO");throw;}
   try{Proof=Evidence.Write(p,target,Received,Mode,restored?"恢复所选试领现场并核对":"重新领取并核对");}catch(Exception ex){ProofError=ex.Message;}
   return;
  }
  bool passive=PhoneRow==0&&!Birds&&(StepGrass||Mode==Kind.Starter||Mode==Kind.Fixed||Mode==Kind.Gift||Mode==Kind.Roamer||Mode==Kind.Egg);
  bool usingSummary=Birds&&PhoneRow==0&&dispatch>0;
  bool tooClose=false,adjustedOpening=false;
  bool scene=PhoneRow==0&&!usingSummary&&(Rod||Scent||passive);
  bool fishing=scene&&Rod;
  var history=new AdvanceHistory();
  string stopped=null;
  string run=(dispatch>=12&&usingSummary)||(dispatch>0&&(scene||Mode==Kind.Generate))||(dispatch>=(Scent?12:4)&&SupportsPhone&&PhoneRow>0)
   ?" RUN"+Guid.NewGuid().ToString("N"):"";
  Proof=ProofError=null;
  bool retryMenu=false;
  int skipped=0,from=-1,to=-1,missedBites=0;
  int maxAttempts=Rod?5:10;
  int pivot=-1,reachable=0,eggPhone=0;
  var fixedTime=passive&&Mode==Kind.Fixed&&dispatch>=12&&run.Length>0?new FixedTiming29(target.Advance):null;
  var movingTrials=passive&&Mode==Kind.Fixed&&run.Length>0?new HashSet<int>():null;
  int earlierResult=-1,laterResult=-1;
  var usedPivots=new HashSet<int>();
  var missedPresses=new HashSet<int>();
  // When two field probes have crossed the very same short target
  // during a battle, try the configured phone before the first turn.
  bool phoneFirst=PhoneRow>0&&Scent&&dispatch<=10&&battleGaps.Exists(pending=>pending.Item1<dispatch&&dispatch<pending.Item2);
  for(int attempt=1;attempt<=maxAttempts&&dispatch>=0;attempt++){
   token.ThrowIfCancellationRequested();
   if(attempt>1)report("RETRY "+(attempt-1)+(Rod?" ROD":""));
   StarterTarget actual;
   int routeTry=phoneFirst?(attempt==1?9:attempt-2):attempt-1;
   try{
    actual=Mode==Kind.Generate&&Game.Johto&&PhoneRow==0&&dispatch>0
     ?TakeEggByPhone(p,dispatch,token,report,target,routeTry,run,ref eggPhone)
     :Take(p,dispatch,token,report,target,(pivot>=0?" CAST"+pivot:"")+run+(fixedTime!=null?fixedTime.Tag:""),retryMenu,routeTry);
   }
   catch(MissedRowException ex){
     if(PtGrass&&ex.Message.Contains("乱数没有推进")){
      if(usingSummary&&attempt==1&&latestSummaryAdvance<12){
       VerifyReturn(p);
       report("能力页没有推进，正在从原位置放慢翻页重试");
       run="";continue;
      }
      stopped=usingSummary?"能力页未推进，已回到读取点。":"转身没有推进，已回到读取点。";
      break;
     }
     target.Blocked=missedRows[RouteKey(target,Natural,PhoneRow)]=ex.Message;throw;
    }
   catch(PhoneAdvanceException ex){
    if(PhoneRow<=0||Mode==Kind.Generate)throw;
    stopped=ex.Message;break;
   }
   catch(SkipException skip){
    if(Id)throw;
    if(fishing&&skip.From<0)break;
    Journal.Event("推进偏差",Mode+" "+skip.From+" -> "+skip.To+" / "+dispatch+(skip.FieldBurst?" 转向":""));
    if(!fishing&&skip.FieldBurst){
     if(history.Repeated("turn",dispatch,skip.From,0,2)||history.TurnLimit(skip.From)){
      stopped=skip.To>skip.From?"转向时从第 "+skip.From+" 帧跳到了第 "+skip.To+" 帧，可能提前遇敌。":"转向时乱数变化过大，可能提前遇敌。";
      break;
     }
     report("正在从转向前的位置调整节奏，仍对准原目标");continue;
    }
    if(skip.From>=0&&(skip.From<dispatch||fishing&&skip.From==dispatch)&&skip.To>dispatch){
     // A pending field update can happen before the summary opens. It
     // was already included in the no-menu calibration. Count it once.
     if(usingSummary&&!adjustedOpening&&skip.From==0&&skip.To<=Offset&&dispatch+skip.To<=target.Advance){
      dispatch+=skip.To;adjustedOpening=true;
      report("打开队伍前已推进 "+skip.To+" 次，正在按原目标重新校准。");
      continue;
     }
     if(skip.From!=from||skip.To!=to)skipped=0;
     from=skip.From;to=skip.To;skipped++;
     if(recoverCase&&skipped==2)break;
     if(fixedTime!=null){
      if(!fixedTime.Gap(skip.From,skip.To,skip.FixedJumpFrame,ref dispatch)){
       stopped="场景从第 "+skip.From+" 帧跳到第 "+skip.To+" 帧，没有可用的触发时机。";break;
      }
      report("场景一次消耗了多次乱数，正在从附近快照校准原目标。");
      continue;
     }
     // Count repeated intervals even if the route alternates A-B-A.
     // Different phone rows and changes of turn rhythm can be useful.
     int limit=Scent&&PhoneRow>0?4:scene&&Scent&&skip.To-skip.From<=8?3:2;
     if(!fishing&&history.Repeated("gap",dispatch,skip.From,skip.To,limit)){
      stopped="多次从第 "+from+" 帧跳到第 "+to+" 帧，错过第 "+dispatch+" 帧。";break;
     }
     if(fishing){
      // Two NPCs can draw in the same field frame. Replaying the same
      // inputs cannot split the draws. A known empty cast just before
      // the jump changes the timing without accepting a different fish.
      if(skip.To-skip.From>8)break;
      if(reachable==0)reachable=skip.Reachable;
      pivot=-1;
      // Leave enough time to dismiss the empty cast before the target.
      for(int n=Math.Max(0,dispatch-20);n<=Math.Min(dispatch-1,skip.From);n++){
       if(reachable!=0&&(reachable&(1<<(dispatch-n-1)))==0)continue;
       if(usedPivots.Contains(n)||!Predict(Jump(Seed,n),n).NoBite)continue;
       usedPivots.Add(n);pivot=n;break;
      }
      if(pivot<0)break;
      if(attempt<maxAttempts)Journal.Event("调整抛竿",Mode+" "+pivot+" -> "+dispatch);
     }
    }else if(!fishing&&history.Repeated("unknown",dispatch,0,0,2)){
     stopped="场景乱数反复跳变，无法确定触发时机。";break;
    }
    continue;
   }
   catch(NoCatchException){
    if(!Rod)throw;
    if(!fishing&&(usingSummary||PhoneRow>0)){
     missedPresses.Add(dispatch);
     int start=DispatchAt(target.Advance),alternative=-1;
     foreach(int correction in new[]{0,-1,1,-2,2,-3,3,-4,4}){
      int candidate=Math.Min(target.Advance,start+correction);
      if(candidate<0||missedPresses.Contains(candidate))continue;
      alternative=candidate;break;
     }
     if(alternative<0||attempt>=maxAttempts){
      stopped="调整抛竿时机后仍未咬钩，已保留原目标。";break;
     }
     dispatch=alternative;reachable=0;pivot=-1;
     report("刚才没有咬钩，正从附近快照调整同一目标的抛竿时机。");
     continue;
    }
    if(fishing&&++missedBites>=2){
     if(dispatch<=0||missedBites>=4)break;
     dispatch--;pivot=-1;reachable=0;
    }
    continue;
   }
   finally{retryMenu=false;}
   if(KeepOtherWild(p,target,actual))return;
   bool committed=false;
   try{
    token.ThrowIfCancellationRequested();
    if(Id){
     Pilot.Require(Mt4.Id(actual.Pid)==((uint)actual.Sid<<16|(uint)actual.Tid),"实际训练家 ID 与读回的初始种子不符，已回退。");
     if(!actual.Matches(target)&&FrameClock){
      // Rewind to the same naming prompt. Correct the press time, never
      // either component of the user's ID or the selected initial seed.
      int difference=unchecked((short)(actual.Pid-target.Pid));
      int adjust=dispatch-difference;
      // A premature Platinum TV press is ignored. Subsequent presses are
      // spaced 24 frames apart. Move whole ignored intervals in one retry,
      // retaining the measured parity of the final 42/43-frame animation.
      if(Game.Version==Edition.Platinum&&difference<0&&difference%24==0&&Offset>=66&&attempt==1)
       adjust=Math.Max(adjust,target.Advance-(42+(Offset&1)));
      report("正在校准 ID 触发时间  "+actual.Pid.ToString("X8")+"  /  "+target.Pid.ToString("X8")+"  偏差 "+difference+" 帧");
      if(history.Repeated("id",dispatch,difference,0,2))break;
      if(difference!=0&&Math.Abs(difference)<=(Game.Version==Edition.Platinum?1800:360)&&adjust>=0){dispatch=adjust;continue;}
     }
    }
    if(actual.Matches(target)&&actual.Shiny==target.Shiny&&(Mode!=Kind.Generate||actual.OriginalPid==target.OriginalPid)){
     if(Id)p.CheckIdentity(actual);
     CheckResult(target,actual);
     int measured=Mode==Kind.Generate?-1:Id?target.Advance-dispatch:OffsetOf(actual,dispatch);
     MeasuredAdvance=measured<0?-1:dispatch+measured;
     // TRACK includes both idle draws and turns. A static reconstruction
     // can alias the same monster to a different draw. Do not report it.
     if(StepGrass&&movingField&&dispatch>0&&MeasuredAdvance!=target.Advance)MeasuredAdvance=-1;
     var ack=p.Call("COMMIT");committed=true;Received=actual;
     string route=null;
     if(Scent&&PhoneRow>0&&ack.StartsWith("MATCH ")){
      var parts=ack.Split(' ');
      if(parts.Length==3)route="本次命中使用宝可齿轮第 "+PhoneRow+" 行，拨号 "+parts[1]+" 次，局部回退 "+parts[2]+" 次。";
     }
     try{Proof=Evidence.Write(p,target,actual,Mode,route);}catch(Exception ex){ProofError=ex.Message;}
     return;
    }
    if(Id)break;
    // Only count equal *observed* results from the same trigger. A
    // correction that reaches a new frame still gets its own chance.
    if(!fishing&&history.Repeated(fixedTime!=null?"result"+fixedTime.Tag:"result",dispatch,Mode==Kind.Generate?actual.OriginalPid:actual.Pid,actual.Ivs,Mode==Kind.Generate||Scent&&PhoneRow>0?3:2)){
     stopped=Mode==Kind.Generate?"调整步速后仍重复生成相同的非目标蛋。":"调整时机后仍重复得到相同的非目标结果。";break;
    }
    if(Mode==Kind.Generate)continue;
    int delta;
    if(Mode==Kind.Grass&&!Game.Johto&&!usingRadio&&Area!=null&&!Area.Safari&&dispatch>0){
     // TRACK already retried from its trigger snapshot. A new dispatch
     // would still be converted back to the same absolute target.
     if(StepGrass&&movingField){
      stopped="调整转身时机后仍未对准，已保留原目标。";break;
     }
     int drift=FieldDrift(target,actual);
     if(drift==0){
      stopped="实遇对应的推进次数无法唯一确认，已保留原目标。";break;
     }
     // Preserve the original target and correct the previous command.
     delta=target.Advance-dispatch+drift;
    }else delta=OffsetOf(actual,dispatch);
#if ACCEPT
    Console.WriteLine("QA mismatched "+actual.Name+" "+actual.Pid.ToString("X8")+" "+actual.Stats+" expected "+target.Name+" "+target.Pid.ToString("X8")+" "+target.Stats+" offset="+delta+" dispatch="+dispatch);
#endif
    // In Platinum a pending field update may consume RNG on the first
    // menu close. Count it before using Chatot on the retry. Keep the
    // original snapshot, advance and identity checks unchanged.
    if(attempt==1&&Mode==Kind.Fixed&&Game.Version==Edition.Platinum&&Birds&&dispatch>0&&dispatch<12&&delta>Offset){
     retryMenu=true;continue;
    }
    if(fixedTime!=null&&fixedTime.Edge>0&&delta<0){
     stopped="重试实遇与所选目标附近的预测不符。";break;
    }
    if(delta>=0){
     int corrected=target.Advance-delta;
     // First input and actual interaction need not coincide. A moving
     // sprite can return to our tile after *several* distinct waits.
     // The observed draw is not monotone in the first button time.
     int observed=dispatch+delta;
     if(movingTrials!=null&&Math.Abs(observed-target.Advance)>4&&actual.Species==target.Species&&FieldDrift(target,actual)==0){
      var sample=Predict(Jump(Seed,observed),observed);
      try{CheckResult(sample,actual);}catch(InvalidDataException){
       stopped="实遇属性与预测不符，无法确认触发时机。";break;
      }
      bool repeat=observed==earlierResult||observed==laterResult;
      if(observed<target.Advance)earlierResult=observed;else laterResult=observed;
      movingTrials.Add(dispatch);
      // When a repeated early result includes the initial calibration
      // itself, let that interaction pass and test as close to the chosen
      // draw as possible. Leave room for the last draw of the trigger.
      int edge=target.Advance-1;
      if(observed<target.Advance&&(observed==Offset||repeat)&&delta>1)
       corrected=edge;
      // All draws up to dispatch have already elapsed. Advance at most
      // another local interval, or backtrack inside the saved 32 band.
      corrected=Math.Max(1,Math.Min(dispatch+32,Math.Max(dispatch-24,corrected)));
      if((repeat&&laterResult>=0)||movingTrials.Contains(corrected)||
         (earlierResult>=0&&laterResult>=0&&dispatch>=edge)){
       if(edge>dispatch&&edge-dispatch<=32&&!movingTrials.Contains(edge))corrected=edge;
       else{
        stopped="实遇落在第 "+observed+" 帧，没对上所选第 "+target.Advance+" 帧。若目标会移动，请等它停在正前方再读取。";
        break;
       }
      }
      token.ThrowIfCancellationRequested();
      if(corrected>48&&p.Call("FIXED_LOCAL"+run+" "+corrected.ToString(CultureInfo.InvariantCulture))!="NEAR"){
       stopped="实遇落在第 "+observed+" 帧，没对上所选第 "+target.Advance+" 帧。附近没有更早的可用时机。";break;
      }
      report("实遇第 "+observed+" 帧，正在校准所选第 "+target.Advance+" 帧。");
     }
     if(fixedTime!=null){
      // Only unambiguous nearby results with verified PK4 attributes
      // may establish a timing bound. Keep the original draw correction
      // when the ordinary method has more than one possible origin.
      int drift=FieldDrift(target,actual),press;
      if(drift!=0&&int.TryParse(p.Call("FIXED_PRESS"+run),out press)&&press>0){
       if(!fixedTime.Sample(dispatch,press,drift,ref corrected)){
        stopped="两次实遇之间没有可用的按键时机。";break;
       }
       if(fixedTime.Edge>0)report("已确定触发区间，正在微调原目标的按键时机。");
      }else if(fixedTime.Edge>0){stopped="实遇偏差无法唯一确认。";break;}
     }
     tooClose=corrected<0;
     if(corrected>=0){
      if(usingSummary&&attempt<10&&corrected!=dispatch)
       report("实测触发"+(corrected<dispatch?"晚":"早")+"了 "+Math.Abs(corrected-dispatch)+" 次，正在调整按键时机，目标不变。");
      dispatch=corrected;
      if(pivot>=dispatch)pivot=-1;
      reachable=0;
     }
    }
   }finally{if(!committed)p.Call(token.IsCancellationRequested?"STOP":"UNDO");}
  }
  token.ThrowIfCancellationRequested();
  if(Id)throw new InvalidDataException("实际 ID 不符，已回退。请刷新预约时间。");
  if(recoverCase&&skipped==2){
   target.Blocked=missedRows[RouteKey(target,Natural,PhoneRow)]="游戏从 "+from+" 跳到 "+to+"，无法领取所选目标。已保留原位置和选择。请确认游戏内存档也在手提箱前。";
   throw new MissedRowException(target.Blocked);
  }
  if(fishing){
   string why=skipped>0?"场景一次从 "+from+" 推进到 "+to+"，跳过了抛竿时机。":
    missedBites>0?"多次调整抛竿和收竿时机仍未确认上钩。":"本次实际遇到的宝可梦与目标不符。";
   string hint=HasBirds?"可切换到聒噪鸟推进。":"可换到有 NPC 活动的岸边，或带一只已录音的聒噪鸟和另一名队员后重新读取。";
   target.Blocked=missedRows[RouteKey(target,Natural,PhoneRow)]=why+"已停止重复推进，保留原目标。"+hint;
   throw new MissedRowException(target.Blocked);
  }
  string nextStep=Mode==Kind.Fixed&&(SupportsPhone||HasBirds&&Natural)?"切换推进方式后需重新读取当前位置。":PhoneRow>0?"可切换联系人或推进方式。":HasBirds&&Natural&&Mode!=Kind.Generate?"可切到聒噪鸟推进，再试原目标。":
   SupportsPhone&&PhoneRow==0?"可在选项中指定电话行，再试原目标。":
   Scent&&!HasBirds?"可带上已录音的聒噪鸟和另一名队员，重新读取。":"可更换推进方式或重新读取。";
  string whyStopped=stopped??(tooClose?"触发前消耗的乱数已超过目标。":"调整时机后仍未命中。");
  if(PtGrass){
   nextStep=ScentAdvice(Natural);
   if(whyStopped.StartsWith("转向时"))whyStopped="转身跳帧，已回退。";
   target.Blocked=missedRows[RouteKey(target,Natural,PhoneRow)]=whyStopped+nextStep;
  }else target.Blocked=missedRows[RouteKey(target,Natural,PhoneRow)]=whyStopped+"已停止并保留原目标。"+nextStep;
  throw new MissedRowException(target.Blocked);
 
 }
}

// A wait can cross several draws on a single DS frame. When the same
// encounter was measured on both sides, only change the first button
// edge between those observations. Counts and DS ticks have separate units.
sealed class FixedTiming29 {
 readonly int target;
 readonly HashSet<int> fired=new HashSet<int>();
 int early=-1,late=-1,lo,hi,from=-1,to=-1;
 public int Edge {get;private set;}
 public string Tag {get{return Edge>0?" EDGE"+Edge.ToString(CultureInfo.InvariantCulture):"";}}
 public FixedTiming29(int targetDraw){target=targetDraw;}
 public bool Gap(int left,int right,int tick,ref int press){
  if(Edge>0||left<1||left>=press||right<=press||right-left>8)return false;
  from=left;to=right;
  // With zero trigger cost the later side can already be PAST the
  // target. Its observed DS tick is an upper bound; never press there.
  if(right>target&&tick>0&&(late<0||tick<late)){late=tick;hi=right;}
  if(!fired.Contains(left)){press=left;return true;}
  if(right<=target&&!fired.Contains(right)){press=right;return true;}
  return false;
 }
 public bool Sample(int press,int frame,int drift,ref int next){
  if(frame<1||drift==0||Math.Abs(drift)>4||press<1)return false;
  if(Edge!=0&&frame!=Edge)return false;
  Edge=0;fired.Add(press);
  if(drift<0){
   if(late>0&&frame>=late)return false;
   if(frame>early){early=frame;lo=press;}
  }else{
   if(early>0&&frame<=early)return false;
   if(late<0||frame<late){late=frame;hi=press;}
  }
  if(early>0&&late>0){
   if(hi<lo||late-early<=1)return false;
   if(hi-lo>1&&(lo!=from||hi!=to)){
    next=lo+(hi-lo)/2;
    return !fired.Contains(next);
   }
   // Between adjacent reachable draws the RNG must still be at lo.
   // The bridge rejects any divergence before sending a button.
   if(late-early>1801)return false;
   Edge=early+(late-early)/2;next=lo;
   return true;
  }
  next=press-drift;
  if(next>from&&next<to)next=drift<0?to:from;
  return next>0&&next<=target&&!fired.Contains(next);
 }
}

// One history per user action. Retrying a different route starts clean.
sealed class AdvanceHistory {
 readonly Dictionary<Tuple<string,int,long,long>,int> seen=new Dictionary<Tuple<string,int,long,long>,int>();
 int furthest=-1,stalled;
 public bool Repeated(string kind,int dispatch,long a,long b,int limit){
  var key=Tuple.Create(kind,dispatch,a,b);
  int n;seen.TryGetValue(key,out n);seen[key]=++n;
  return n>=limit;
 }
 public bool TurnLimit(int at){
  if(at>furthest){furthest=at;stalled=0;}
  return ++stalled>=2;
 }
}
sealed class MissedRowException:IOException {
 public MissedRowException(string message):base(message){}
}

