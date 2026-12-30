using System;
using System.Linq;
using System.Collections.Generic;

// An observed landing at +d from the target estimates the required wait as
// wait - d. Retain independent observations rather than accumulating jitter.
sealed class MeasuredWindow {
 readonly int start;
 readonly List<int> estimates=new List<int>();
 public MeasuredWindow(int nominal){start=nominal;estimates.Add(start);}
 public int Correct(int wait,int delta){
    int value=wait+delta;
    if(value>=0&&Math.Abs(value-start)<=128)estimates.Add(value);
    var samples=estimates.OrderBy(x=>x).ToList();
    int median=samples[samples.Count/2];
    int mode=samples.GroupBy(x=>x).OrderByDescending(g=>g.Count()).ThenBy(g=>Math.Abs(g.Key-median)).First().Key;
    int next=estimates.Count%5==0?start:estimates.Count%3==0?median:mode;
    if(estimates.Count==2&&value>=0&&Math.Abs(value-start)<=128)next=value;
    return next;
 }
}
partial class Hunt {
 internal static string KeepShiny(Monster target,Monster caught){
    if(caught==null||!caught.Shiny)throw new ArgumentException("未核实闪光。");
    string label=target!=null&&target.Species!=caught.Species?
       "目标"+DB.Name(target.Species)+"，遇到闪光"+DB.Name(caught.Species)+"！":"发现闪光！";
    return label+"已暂停并保留战斗。"+caught.Detail;
 }
 sealed class OrdinaryWalkHorde:Exception {}
 bool FreshWalkGroup(Monster[] group){
    if(group.Length!=5||Start.MapId<0||ScentMap.Place(Start.MapId)==null||
       group.Any(m=>m==null||m.Owner!=Start.Player.Id||m.Shiny||Start.Opponents.Any(a=>SameRecord(a,m))))return false;
    var catalog=WildPlaces.Local(Route.Horde(Version),Start.MapId);
    if(catalog.Length==0||group.Any(m=>!catalog.Contains(m.Species)))return false;
    var sequence=new MT(Start).Take(moveMt+6100);
    int pos=Array.IndexOf(sequence,group[0].EC);
    if(pos<moveMt||pos>moveMt+5900)return false;
    for(int i=0;i<group.Length;i++){
       var mon=group[i];
       var model=TrialSpread(trial,Start,mon,sequence,pos,charm);
       if(model==null||!Search.Equal(model.Draw(sequence,ref pos,true),mon))return false;
    }
    return true;
 }

 // The party screen freezes encounter RNG, but the transition back to the
 // overworld does not take a fixed number of calls to the main generator.
 int moveMt,moveTiny,exitMt,exitTiny,fieldWait,moveLegs,beforeContact=-1,closingMenu=-1;
 // The west bank's moving trainers keep acting during the transition.
 // Observe the X menu before closing it, just as for a measured walk.
 bool MeasureWalkMenu{get{return trial!=null&&(trial.Approach||trial.Smash||trial.Walking&&trial.Kind!="冲浪"||MeasureBank);}}
 bool MeasureBank{get{
#if !STANDALONE
    if(PreviousRodTiming||PreviousBankAlignment)return false;
#endif
    return Route21Rod;
 }}
 bool FixedAmbush{get{return trial.Kind=="落影突袭"||trial.Kind=="灌木突袭";}}
 sealed class FieldPoint {
    public byte[] Bytes;
    public VideoFrame Frame;
    public State Live;
    public int Position,Closing=-1,TransitionSlack;
 }
 internal static int TinyDistance(uint[] from,uint[] to,int limit){
    var x=new Tiny(from);
    for(int i=0;i<=limit;i++){
       if(x.Same(to))return i;
       x.Next();
    }
    return -1;
 }
 // A moving shadow can schedule the drop relative to the return from
 // the menu. Shift that transition and the neutral wait together, so
 // the contact is approached from the same observed TinyMT position.
 internal static int ShiftAmbush(int intended,int move,int target,int landed){
    long delta=(long)target-landed;
    long offset=(long)move-intended+delta;
    return delta!=0&&Math.Abs(delta)<=80&&Math.Abs(offset)<=96?(int)offset:0;
 }
 // Two different approaches from the same field snapshot can produce
 // the same landing. In that case the shadow is tied to the menu exit.
 // Correct the original exit, not the second, already adjusted step.
 internal static int AmbushMenuShift(int intended,int move,int target,int landed,int previousLanding,
    int entryAdjustment,int reserve,int retries){
    if(retries<0||retries>=4||reserve<0||intended<0||move<0||target<=intended||landed<=move)return 0;
    bool repeated=previousLanding!=0&&previousLanding==landed-target;
    if(!repeated&&Math.Abs(landed-target)<=8&&Math.Abs(move-intended)<=12)return 0;
    int correction=ShiftAmbush(intended,repeated?intended+entryAdjustment:move,target,landed);
    return correction>=-reserve?correction:0;
 }
 // A different bite delay can displace the individual by several frames.
 // Reusing that correction as extra time on the map also advances NPCs.
 // Keep the measured time on the bank and shift the menu exit instead.
 internal static int RodMenuCorrection(int intended,int move,int target,int landed){
    long delta=(long)target-landed,shift=(long)move-intended+delta;
    if(Math.Abs(delta)<2||Math.Abs(delta)>80||Math.Abs(shift)>96)return 0;
    return (int)shift;
 }
 // On the west bank the individual is already determined before the bite.
 // Change only the cast time for a close miss. Several adjacent inputs can
 // land on one frame, or one input can spend a pair of calls. Never change
 // the requested row, cross an unverified encounter or retry indefinitely.
 internal static int? NearRodShift(int first,int used,int target,int actual,HashSet<int> tried){
    long delta=(long)target-actual;
    if(tried==null||tried.Count>=4||!tried.Contains(used)||delta==0||Math.Abs(delta)>8||
       Math.Abs((long)first)>96||Math.Abs((long)used-first)>4)return null;
    int sign=Math.Sign(delta),center=used+sign*(int)((Math.Abs(delta)+1)/2);
    for(int step=0;step<=4;step++){
       int n=center+sign*step;
       if(Math.Abs(n-first)<=4&&Math.Abs(n)<=96&&!tried.Contains(n))return n;
       if(step==0)continue;
       n=center-sign*step;
       if((n-used)*sign>0&&Math.Abs(n-first)<=4&&Math.Abs(n)<=96&&!tried.Contains(n))return n;
    }
    return null;
 }
 internal string RodReport{get;private set;}
 // Bounded, per-run observations for the checked Route 21 bank. Nothing
 // is written to disk by the engine, and no trainer data is retained.
 internal string RodTiming{get;private set;}
 internal static bool RetryRodExit(int pass,int mainError,int exitError,int gap){
    if(mainError!=0)return true;
    return pass<3&&(Math.Abs(gap)>2||exitError!=0);
 }
 void RodNote(string note){
    if(trial.OrdinaryRod)RodReport+=((string.IsNullOrEmpty(RodReport)?"":"，")+note);
 }
#if !STANDALONE
 internal bool PreviousRodTiming,PreviousBankAlignment;
#endif
 void RequireField(State s){
    if(!FieldVisible()||FightMenu(game.Frame)||s.MapId!=Start.MapId||s.Zone!=Start.Zone||s.Player.V!=Version||
       s.Player.Id!=Start.Player.Id||s.Player.OT!=Start.Player.OT||s.Player.Language!=Start.Player.Language||
       !SameSlots(s.Party,Start.Party)||!SameSlots(s.Opponents,Start.Opponents)||trial.Fishing&&s.Rod!=Start.Rod)
       throw new Exception("离开菜单后地图、队伍或现场有变，已停在当前画面。");
 }
 // The party -> X menu transition can consume a different number of calls
 // even on a restore of the same party. Measure BEFORE closing the menu.
 // Keep the long wait inside the party. Use only a small, measured
 // reserve here. The main menu does not freeze the encounter stream.
 const int WalkMenuReserve=40,WalkMenuLimit=128;
 // A delayed menu can make the intended split impossible on this pass.
 // Keep that split available for the next restore. Only the main clock
 // is allowed to move between menus, never the selected encounter.
 static bool InMenuWindow(int slack){
    return slack>=-WalkMenuReserve&&slack<=WalkMenuLimit-WalkMenuReserve;
 }
 internal static bool MenuHoldReached(HashSet<long> tried,int bias,int adjustment,int slack){
    if(InMenuWindow(slack))return true;
    tried.Remove(MenuAttemptKey(adjustment,bias));
    return false;
 }
 internal static bool RetryMenuExit(int attempt,int gap,bool reached,bool correctingAmbush){
    // A delayed menu can otherwise erase a measured correction on
    // attempts seven and later, even before another step was taken.
    return (attempt<6||correctingAmbush)&&(gap>72||!reached&&gap>3);
 }
 internal static int NextWalkPhase(HashSet<long> tried,int phase){
    tried.Clear();
    return phase<=0?1-phase:-phase;
 }
 internal static bool WalkSkippedCall(int previousWait,int previousDiff,int wait,int diff){
    return previousWait>=0&&wait>=0&&Math.Abs(wait-previousWait)<=1&&
       (diff==1||diff==-1)&&previousDiff==-diff;
 }
 // A cave NPC may take the same two calls before control returns, even
 // when the field wait is changed. Change the exit phase, never accept
 // an off-by-one TinyMT observation as the selected encounter.
 internal static bool FixedPhaseStuck(int previousWait,int previousDiff,int wait,int diff){
    if(previousWait<0||wait<0||Math.Abs(diff)!=1)return false;
    return WalkSkippedCall(previousWait,previousDiff,wait,diff)||
       (previousDiff==diff&&Math.Abs(previousWait-wait)>=6);
 }
 // An exit through a different menu phase can have exactly the same
 // outcome. In Reflection Cave that used to retry waits 74/73/63 three
 // times. Allow the new phase to be measured, then avoid repeating the
 // same cycle if the exit, approach and movement observations all recur.
 // These observations belong to one target. A separate correction after
 // a verified battle must retain its own set of usable menu timings.
 internal sealed class ShadowRetries {
    readonly HashSet<Tuple<int,int,int,int,int>> samples=new HashSet<Tuple<int,int,int,int,int>>();
    readonly HashSet<long> misses=new HashSet<long>();
    bool repeated;
    public void Miss(int bias,int wait,int exit,int early,int move,int diff,int clockError,int slack){
       if(diff==0||clockError!=0||!InMenuWindow(slack)||wait<12||exit<0||early<exit||move<early)return;
       misses.Add(MenuAttemptKey(0,bias));
       if(!samples.Add(Tuple.Create(bias,wait,exit,early,move)))repeated=true;
    }
    public void SkipRepeats(HashSet<long> tried){
       if(repeated)tried.UnionWith(misses);
    }
 }
 // In Hoenn the drawing transition may have ended earlier or later
 // than during calibration, yet both clocks can already have converged
 // at the first step. Do not discard that attempt because of the fade.
 internal static bool GrassClocksMatch(int mtError,int tinyError,int exitError,int waitGap){
    return mtError==0&&tinyError==0&&Math.Abs(exitError)<=2&&Math.Abs(waitGap)<=18;
 }
 // Route 13's moving dust may arrive from a different square even
 // when the two current RNG positions agree. Don't start the approach
 // a full movement pulse early or late, or after a different exit.
 internal static bool DustExitMatches(int exitError,int waitGap){
    return Math.Abs(exitError)<=2&&Math.Abs(waitGap)<12;
 }
 // An NPC may spend one call on a different side of the exit fade.
 // A fixed shadow is ready only when the early and movement readings
 // both match, at precisely the original interval.
 internal static bool FixedContactReady(int mainError,int moveError,int early,int expectedEarly,
    int exitError,int waitGap){
    return mainError==0&&moveError==0&&early>=0&&early==expectedEarly&&waitGap==0&&
       (exitError==1||exitError==-1);
 }
 // In the rain on Route 18 an immediate menu exit can cost over 200
 // encounter calls, even on two consecutive restores. Let the party
 // menu settle before sampling, and keep that lead on this read only.
 const int BushSettleTicks=1800;
 State bushRead;
 readonly HashSet<int> settledBushExits=new HashSet<int>();
 internal static bool BushExitBurst(int map,int zone,int distance){
    return map==88&&zone==279&&distance>WalkMenuLimit;
 }
 FieldPoint ExitToField(uint[] seq,int phase=0,int requestedMenu=-1,bool calibrateMenu=false){
    var first=ReadFieldExit(seq,phase,requestedMenu,calibrateMenu);
    if(!calibrateMenu||trial.Kind!="灌木突袭"||
       !BushExitBurst(first.Live.MapId,first.Live.Zone,TinyDistance(Start.Tiny,first.Live.Tiny,100000)))return first;
    CheckWalkOverlay();
    tell("灌木旁的遇敌顺序变化较快，正在重新核对进场时机。");
    RestoreTrial(Point,anchor,Start);Run(MenuLead+BushSettleTicks,0,false,"正在核对灌木旁的遇敌顺序");
    if(!AtStop())throw new Exception("没有回到原菜单，未靠近灌木。");
    var settled=ReadFieldExit(seq,phase,requestedMenu,true);
    if(!object.ReferenceEquals(bushRead,Start)){settledBushExits.Clear();bushRead=Start;}
    settledBushExits.Add(settled.Closing);
#if !STANDALONE
    tell("BUSH EXIT "+TinyDistance(Start.Tiny,first.Live.Tiny,100000)+" -> "+
       TinyDistance(Start.Tiny,settled.Live.Tiny,100000)+" close "+settled.Closing);
#endif
    return settled;
 }
 FieldPoint ReadFieldExit(uint[] seq,int phase,int requestedMenu,bool calibrateMenu){
    Run(8,1);Run(172+phase);
    WaitForMenu(()=>!SaveButton().IsEmpty,"游戏主菜单",trial);
    int closing=-1,slack=0;
    if(MeasureWalkMenu){
       var onMenu=Current();
       if(onMenu.MapId!=Start.MapId||onMenu.Zone!=Start.Zone||onMenu.Player.Language!=Start.Player.Language||
          onMenu.Player.Id!=Start.Player.Id||onMenu.Player.OT!=Start.Player.OT||onMenu.Player.V!=Start.Player.V||
          !SameSlots(onMenu.Party,Start.Party)||!SameSlots(onMenu.Opponents,Start.Opponents))
          throw new Exception("退出队伍后地图或队伍已变化，已停止按键。");
       closing=TrialAdvance(seq,new MT(onMenu).Take(8),seq.Length-8);
       if(closing<0)throw new Exception("未能核对主菜单进度，已停在菜单。");
       int remaining=calibrateMenu?WalkMenuReserve:requestedMenu<0?0:requestedMenu-closing;
       if(requestedMenu>=0)slack=remaining-WalkMenuReserve;
       if(remaining>0){
          Run(Math.Min(remaining,WalkMenuLimit));
          if(SaveButton().IsEmpty||FightMenu(game.Frame))
             throw new Exception("等待期间主菜单已关闭，已停止按键。");
          if(calibrateMenu){
             // Only the original measured path needs the exact closing
             // position. Retries read the actual map position below.
             closing=TrialAdvance(seq,new MT(Current()).Take(8),seq.Length-8);
             if(closing<0)throw new Exception("主菜单推进已经变化，已暂停。");
          }
       }
#if !STANDALONE
       tell("MENU "+closing+" goal "+requestedMenu+" hold "+remaining+" tiny "+TinyDistance(Start.Tiny,onMenu.Tiny,100000));
#endif
    }
    Run(8,1);
    // On the Kalos flower routes and near fixed ambushes the overworld
    // can spend a different number of NPC calls before input returns.
    // Match the short fade on the initial read and the restore. Keep
    // the party wait and actual walking at the usual accelerated speed.
    if(Version<2&&(trial.Walking&&
       (trial.Kind=="红花丛"||trial.Kind=="紫花丛"||trial.Kind=="洞穴")||
       FixedAmbush||MeasureBank))
       PaceFieldLoad(54,60,"WALK");
    else Run(54);
    if(!FieldVisible())throw new Exception("退出菜单后未认出地图，已暂停，没有移动。");
    var f=new FieldPoint{Frame=game.Frame.Copy(),Bytes=game.Snapshot(),Closing=closing,TransitionSlack=slack};
    f.Live=State.Decode(f.Bytes);
    RequireField(f.Live);
    f.Position=TrialAdvance(seq,new MT(f.Live).Take(8),seq.Length-8);
    if(f.Position<0)throw new Exception("未能定位退出菜单后的帧数，已暂停，没有移动。");
    return f;
 }
 // On these two cave floors the NPCs can spend a different number of
 // calls between the end of the fade and the first step. Match the
 // cadence of that short interval on read and replay, keeping the two
 // observations exactly twelve ticks apart. Never pace the long wait.
 internal static bool ShadowCadence(string kind,int map,int zone){
    return kind=="落影突袭"&&map==56&&zone==306||VictoryShadow(kind,map,zone);
 }
 internal static bool VictoryShadow(string kind,int map,int zone){
    return kind=="落影突袭"&&map==104&&zone==324;
 }
 // At the Victory Road entrance the first battle can take 159–191
 // calls after movement while a restored one takes about 109. If the
 // excess is larger than the local eight-call correction window, take
 // one more real sample BEFORE presenting any target. Do not subtract
 // a guessed delay from a listing, or resample an unverified battle.
 const int WarmShadowLimit=109+8;
 internal static bool ColdShadowSample(string kind,int map,int zone,int afterMove){
    return VictoryShadow(kind,map,zone)&&afterMove>WarmShadowLimit;
 }
 internal static bool ShadowLoadMiss(int position,int target,int actual){
    // Only replay a late, cold transition. Corrections for a nearby
    // landing and delays from an earlier trigger use the usual path.
    return position>=0&&target>position&&target-position<=WarmShadowLimit&&actual-target>8&&
       actual-position>WarmShadowLimit&&actual-position<=2700;
 }
 FieldPoint BeforeStep(FieldPoint field,int goal,bool keepContact=false){
    int count=goal-field.Position;
    if(count<0||count>1600)throw new Exception("未能对齐开始行动的时机，已暂停。");
    // A matching TinyMT cursor alone cannot tell whether an NPC just
    // advanced it or is about to move. Compare the approach interval
    // while the player is still standing clear of the fixed trigger.
    beforeContact=-1;
    if(FixedAmbush&&count>=12){
       bool cadence=ShadowCadence(trial.Kind,Start.MapId,Start.Zone);
       int first=cadence?Math.Min(count-12,78):0;
       if(first>0)PaceFieldLoad(first,60,"SHADOW FIELD");
       if(count>first+12)Run(count-first-12);
       var early=Current();
       RequireField(early);
       beforeContact=TinyDistance(Start.Tiny,early.Tiny,100000);
       if(beforeContact<0)throw new Exception("未能核对靠近前的遇敌顺序，已暂停。");
       if(cadence)PaceFieldLoad(12,60,"SHADOW CONTACT");
       else Run(12);
    }else if(count>0)Run(count);
    // Reuse the snapshot needed for the clock reading itself. Capturing
    // a second state here can disturb a short approach on a busy host.
    byte[] sample=keepContact?game.Snapshot():null;
    var live=sample==null?Current():State.Decode(sample);
    RequireField(live);
    int offset=TrialAdvance(new MT(field.Live).Take(count+64),new MT(live).Take(8),count+56);
    exitMt=field.Position;fieldWait=count;closingMenu=field.Closing;
    exitTiny=TinyDistance(Start.Tiny,field.Live.Tiny,100000);
    moveTiny=TinyDistance(Start.Tiny,live.Tiny,100000);
    if(offset<0||exitTiny<0||moveTiny<exitTiny||beforeContact>=0&&(beforeContact<exitTiny||beforeContact>moveTiny))throw new Exception("现场推进不连续，已停止自动输入。");
    moveMt=field.Position+offset;
#if !STANDALONE
    tell("STEP "+field.Position+" +"+count+" MT "+moveMt+" Tiny "+moveTiny+" ExitTiny "+exitTiny+" Early "+beforeContact);
#endif
    return sample==null?null:new FieldPoint{Bytes=sample,Frame=game.Frame.Copy(),Live=live,Position=moveMt};
 }
 // The overworld runs on a different cadence from the Pokémon menu.  A
 // monotonic binary search can get stuck on the same two waits when an NPC
 // consumes more than one TinyMT value.  Keep a small neighbourhood of the
 // best observed menu exit, and try a new phase on each pass.
 internal static int Neighbour(int center,int next,int ceiling,HashSet<int> used){
    next=Math.Max(0,Math.Min(ceiling,next));
    center=Math.Max(0,Math.Min(ceiling,center));
    if(!used.Contains(next))return next;
    for(int j=1;j<=used.Count+1;j++){
       int d=next<=center?-j:j;
       if(center+d>=0&&center+d<=ceiling&&!used.Contains(center+d))return center+d;
       if(center-d>=0&&center-d<=ceiling&&!used.Contains(center-d))return center-d;
    }
    return center;
 }
 // Compensate the time spent on the map, not just the main RNG offset.
 // NPCs can change the species without changing the stats. If the first
 // correction fails, move time between the party screen and the X menu.
 internal static int Phase(int attempt){
    int[] offsets={0,0,0,-8,8,-18,18,-32,32,-48,48,-62,62,-76,76,-82};
    return offsets[Math.Min(attempt,offsets.Length-1)];
 }
 internal static int PartyWait(int party,int observed,int expected,int phase,int next){
    return party+observed-expected+phase-next;
 }
 // Walk timing has two constraints. Keep the selected main frame fixed
 // and shift time between the menu and overworld to bracket the observed
 // encounter count. Do not change the species or use an unobserved slot.
 internal sealed class WalkTiming {
    readonly int original;
    int low=-1,high=-1,samples;
    public WalkTiming(int initial){original=initial;}
    public int Adjust(int wait,int diff){
       if(diff==0)return original;
       if(diff>0)high=high<0?wait:Math.Min(wait,high);
       else low=Math.Max(wait,low);
       ++samples;
       if(samples==1&&Math.Abs(wait-original)>5&&Math.Sign(wait-original)==Math.Sign(diff))
          return original;
       if(low>=0&&high>low+1)return (high+low)/2;
       // A different transition can change NPC order at the same frame.
       // Discard an inconsistent bracket, then alternate nearby phases.
       if(low>=0&&high>=0&&high<=low+1){low=-1;high=-1;}
       int step=Math.Min(42,4+Math.Min(5,samples)*Math.Min(7,2+Math.Abs(diff)));
       // If all exits land one encounter call late, move the start of
       // the walk towards the transition itself. Never use a later call
       // in place of the TinyMT state recorded during the trial.
       if(samples>=3&&diff>0&&low<0)step=Math.Max(step,(wait+2)/3);
       if(samples>=3&&diff<0&&high<0)step=Math.Max(step,Math.Min(60,wait/3));
       int next=wait-Math.Sign(diff)*step;
       return Math.Max(4,Math.Min(Math.Min(1600,original+180),next));
    }
 }
 // Compare the sample taken twelve ticks earlier separately from the
 // actual movement state. A two-call NPC update can straddle that
 // sample. It is only safe to try after both clocks have converged at
 // movement, from the same exit and within that twelve-tick interval.
 internal static int AmbushDrift(int atMove,int early,int expectedEarly,bool retry,
    bool sameExit,int waitChange,int clockError){
    if(atMove!=0||expectedEarly<0)return atMove;
    if(early<0)return -1;
    int gap=early-expectedEarly;
    if(Math.Abs(gap)<=1)return 0;
    if(retry&&sameExit&&clockError==0&&Math.Abs(waitChange)<=12&&Math.Abs(gap)==2)return 0;
    return gap;
 }
 string FieldTarget(Target t,uint[] seq,byte[] point,VideoFrame image,State near,int prefix){
    RodReport=RodTiming=null;
    bool route21=Route21Rod,alignBank=route21;
#if !STANDALONE
    if(PreviousRodTiming)route21=false;
    if(PreviousRodTiming||PreviousBankAlignment)alignBank=false;
#endif
    int rodShifts=0;
    int intended=t.Path.StartMoving+t.Wait;
    int party=t.Wait-prefix+MenuLead,adjust=0;
    if(trial.Kind=="灌木突袭"&&object.ReferenceEquals(bushRead,Start)&&settledBushExits.Contains(t.Path.MenuPosition))
       party+=BushSettleTicks;
    int nominal=party,best=party,score=int.MaxValue,phase=0,correction=0;
    int mismatchedPhase=0,emptyCasts=0,ambushMoves=0,emptyBreaks=0,emptyAmbushes=0;
    int rockShift=0,rockOpening=0;
    bool replayedRock=false,replayedShadow=false;
    if(trial.Smash&&prefix==0&&t.Wait<=170){
       string matched=NearbyRock(t,seq,ref emptyBreaks,ref rockShift);
       if(matched!=null)return matched;
    }
    var parties=new HashSet<int>();
    int ceiling=trial.Directional||trial.Smash?nominal+t.Path.WaitingOnField+95:
       Math.Max(nominal,nominal+t.Path.ToField-155-MenuLead);
    FieldPoint field=null,bank=null;
    int bankExitTiny=-1;
    var tested=new HashSet<int>();
    var timing=new WalkTiming(t.Path.WaitingOnField);
    bool measured=MeasureWalkMenu&&t.Path.MenuPosition>=0;
    int menuBias=0,transition=0,measuredAttempts=0;
    bool closeMeasured=false;
    int stepParity=0,previousLanding=0,walkPhases=0,entryAdjustment=0;
    int previousWait=-1,previousDiff=0;
    var usedMenu=new HashSet<long>();
    var shadows=trial.Kind=="落影突袭"?new ShadowRetries():null;
    bool victory=VictoryShadow(trial.Kind,Start.MapId,Start.Zone);
    for(int i=0;i<14;i++){
       Check();
       bool atMenu=measured&&(measuredAttempts<9||closeMeasured||trial.Smash||victory||field!=null&&bank!=null);
       tell("核对 "+DB.Name(Species)+" +"+t.Advance+"  ·  第 "+(i+1)+" 次");
       if(field==null){
          bank=null;
          if(i>0)RestoreTrial(point,image,near);
          parties.Add(party);
          // Reserve time for the observed transition. Spread subsequent
          // attempts between the two menus, keeping the same selected row.
          if(atMenu){
             if(shadows!=null&&adjust==0)shadows.SkipRepeats(usedMenu);
             // The cave's NPCs repeatedly skipped the measured call on
             // wide changes of field time. Search neighbouring menu exits
             // first. A measured battle correction has its own key.
             menuBias=UnusedMenuBias(usedMenu,victory?0:menuBias,adjust,t.Path.WaitingOnField);
          }
          int dwell=atMenu?Math.Max(0,nominal+adjust+menuBias+transition+stepParity):party;
          int close=atMenu?t.Path.MenuPosition+t.Wait+adjust+menuBias:-1;
          if(dwell>0)Run(dwell);
          if(!AtStop())throw new Exception("未认出游戏菜单，已暂停。");
          field=ExitToField(seq,atMenu?-stepParity:phase,close);tested.Clear();previousLanding=0;
          entryAdjustment=adjust;
          if(atMenu){
             // Loading the party can take longer on the first visit than
             // on a restore. Transfer the measured surplus to the party
             // without changing which frame or monster was selected.
             int error=field.TransitionSlack;
             transition=Math.Max(-90,Math.Min(200,transition+(Math.Abs(error)>35?error:error/2)));
             bool reached=MenuHoldReached(usedMenu,menuBias,adjust,error);
             if(reached)measuredAttempts++;
             int off=Math.Abs(intended+adjust-field.Position-t.Path.WaitingOnField);
             if(RetryMenuExit(i,off,reached,trial.Approach&&closeMeasured&&adjust!=0)){
                field=null;continue;
             }
          }
       }else{
          var resume=bank??field;
          BackToScent(resume.Bytes,resume.Frame,resume.Live);
          RequireField(resume.Live);
       }
       int goal=intended+adjust;
       if(goal<field.Position||goal-field.Position>1600){
          int safer=party+goal-field.Position-t.Path.WaitingOnField;
          party=Neighbour(best,safer,ceiling,parties);
          field=null;adjust=0;continue;
       }
       // Capture the quiet bank before Y. The counter at the bite is too
       // late. This snapshot is local to one verified menu exit and is
       // never used for chains or other maps. Keep the actual exit values
       // for the normal calibration and check both clocks on every replay.
       if(route21&&atMenu&&bank==null&&tested.Count==0&&goal-field.Position>=16){
          bank=BeforeStep(field,goal-12,true);
          bankExitTiny=exitTiny;
          if(bank.Position!=goal-12){field=null;continue;}
       }
       if(bank!=null&&goal<bank.Position){field=null;continue;}
       var contact=BeforeStep(bank??field,goal,victory&&adjust==0&&!replayedShadow&&t.Advance-goal<=WarmShadowLimit);
       if(bank!=null){
          exitTiny=bankExitTiny;exitMt=field.Position;closingMenu=field.Closing;fieldWait=goal-field.Position;
       }
       if(victory&&moveMt!=goal){
          tell("靠近前的帧数有偏差，正在从原菜单校正。");
          field=null;continue;
       }
       tested.Add(adjust);
       int diff=moveTiny-t.Path.TinyAtMove;
       // A rock has a second, checkable pause at the end of its dialogue.
       // A small change before talking is tolerable only if both clocks
       // match exactly at Yes. No other walk gets this latitude.
       if(trial.Smash&&TryRockChoice(diff,rockOpening))diff=0;
       if(FixedAmbush)diff=AmbushDrift(diff,beforeContact,t.Path.BeforeContact,i>=2,
          exitTiny==t.Path.TinyAtExit,fieldWait-t.Path.WaitingOnField,moveMt-goal);
       int rank=Math.Abs(diff)*256+Math.Abs(exitTiny-t.Path.TinyAtExit)*10+Math.Abs(fieldWait-t.Path.WaitingOnField);
       if(rank<score){score=rank;best=party;}
       int gap=fieldWait-t.Path.WaitingOnField;
       if(route21){
          RodTiming+=(RodTiming==null?"base "+t.Path.MenuPosition+"/"+t.Path.ToField+"/"+t.Path.WaitingOnField+"/"+t.Path.TinyAtExit+"/"+t.Path.TinyAtMove+"; ":"")+
             (i+1)+": bias="+menuBias+" close="+(field.Closing<0?-1:field.Closing-t.Wait)+" exit="+(exitMt-t.Wait)+" shore="+fieldWait+" main="+(moveMt-goal)+" tiny="+exitTiny+"/"+moveTiny+"; ";
       }
       bool warmup=(trial.Walking||trial.Approach)&&adjust==0&&(atMenu?i<2:correction<3)&&
          (Math.Abs(gap)>(trial.Kind=="骑乘"?1:3)||exitTiny!=t.Path.TinyAtExit);
       if(warmup&&atMenu&&Version>=2&&(trial.Kind=="草丛"||trial.Kind=="高草丛")&&
          GrassClocksMatch(moveMt-goal,diff,exitTiny-t.Path.TinyAtExit,gap))warmup=false;
       if(warmup&&atMenu&&FixedAmbush&&FixedContactReady(moveMt-goal,moveTiny-t.Path.TinyAtMove,
          beforeContact,t.Path.BeforeContact,exitTiny-t.Path.TinyAtExit,gap))warmup=false;
       bool dustDrift=trial.Approach&&trial.Kind=="沙土突袭"&&
          !DustExitMatches(exitTiny-t.Path.TinyAtExit,gap);
       if(dustDrift)warmup=true;
       if(route21&&measured&&RetryRodExit(i,moveMt-goal,exitTiny-t.Path.TinyAtExit,
          bank!=null&&tested.Count>1?gap-(adjust-entryAdjustment):gap))warmup=true;
       if(diff!=0||warmup){
          tell(diff!=0?"已发现遇敌顺序变化，正在对齐原路线…":"正在校正退出菜单的时机…");
          if(atMenu){
             if(shadows!=null&&adjust==0)
                shadows.Miss(menuBias,fieldWait,exitTiny,beforeContact,moveTiny,diff,moveMt-goal,field.TransitionSlack);
             // A moving NPC can spend two calls in a single tick. If
             // adjacent waits straddle the intended call, change the
             // menu split instead of walking with the wrong state.
             bool skipped=WalkSkippedCall(previousWait,previousDiff,fieldWait,diff);
             bool shadowPhase=FixedAmbush&&FixedPhaseStuck(previousWait,previousDiff,fieldWait,diff)||
                dustDrift&&diff==0;
             previousWait=fieldWait;previousDiff=diff;
             if(adjust==0&&walkPhases<2&&
                (shadowPhase||trial.Walking&&(skipped||diff==0&&warmup&&gap==0&&walkPhases==0))){
                previousWait=-1;
                walkPhases++;
                stepParity=NextWalkPhase(usedMenu,stepParity);
                timing=new WalkTiming(t.Path.WaitingOnField);
                menuBias=0;field=null;continue;
             }
             // Prefer the measured time on the field. An NPC consuming
             // the previous or next call merits a nearby correction, not
             // a jump to a different encounter or a different target.
             int targetDelay=timing.Adjust(fieldWait,diff);
             menuBias=i==0||i==3||i==6?0:Math.Max(-40,Math.Min(40,t.Path.WaitingOnField-targetDelay));
             field=null;continue;
          }
          int nextPhase=Phase(++correction);
          // On X's west bank a passing NPC can put the encounter counter
          // ahead or behind even at the original wait. Move time between
          // the menus and the bank. Never change the requested main frame.
          int desired=trial.Directional||trial.Smash||alignBank?timing.Adjust(fieldWait,diff):t.Path.WaitingOnField;
          int next=PartyWait(party,fieldWait,desired,phase,nextPhase);
#if !STANDALONE
          tell("ALIGN party "+party+" next "+next+" wait "+desired+" phase "+nextPhase+" diff "+diff);
#endif
          // With a different X-menu duration a previously used party wait
          // has different effects on both clocks and is safe to try again.
          if(phase!=nextPhase){parties.Clear();phase=nextPhase;}
          party=Neighbour(best,next,ceiling,parties);
          field=null;
          if(!trial.Approach&&!route21)adjust=0;
          continue;
       }
       previousWait=-1;
       RockPoint rockWindow=null;
       try{
          if(trial.Smash){
             int clockError;
             if(!ConfirmRock(seq,t.Wait,rockShift,ref rockWindow,out clockError)){
                tell("碎岩确认前的时机有偏差，正在核对原目标…");
                int remaining=rockConfirm+t.Wait+rockShift-rockWindow.Position;
                adjust=RockApproachShift(adjust,remaining,t.Wait-prefix);
                if(Version>=2&&Start.MapId==224&&rockWindow.AtGoal){
                   rockOpening=RockOpeningBias(moveTiny-t.Path.TinyAtMove,clockError);
#if !STANDALONE
                   if(rockOpening!=0)tell("ROCK OPEN "+rockOpening+" after "+clockError);
#endif
                }
                menuBias=Math.Max(-40,Math.Min(40,menuBias+Math.Sign(clockError)*6));
                party=Neighbour(best,party+Math.Sign(clockError)*6,ceiling,parties);
                field=null;continue;
             }
             rockOpening=0;
          }else Walk();
       }
       catch(MissedAmbush){
          if(!ConfirmEmptyAmbush(seq))throw new Exception("没有确认突袭结果，已保留当前画面。请检查对话和战斗状态。");
          if(++emptyAmbushes>=3)break;
          tell("本次没有触发突袭。已确认仍在地图，从附近快照重试原目标…");
          party=Neighbour(best,nominal,ceiling,parties);
          field=null;adjust=menuBias=0;continue;
       }
       catch(EmptyRod){
          RodNote("空竿");
          if(++emptyCasts>=3)break;
          tell("没有咬钩，已核实本次空竿。继续核对原目标…");
          if(atMenu&&route21){
             // The line was empty. A second visit to the measured exit
             // with a different menu split is a new observation, never
             // permission to cast with a different encounter stream.
             stepParity=NextWalkPhase(usedMenu,stepParity);
             menuBias=adjust=0;field=null;
             timing=new WalkTiming(t.Path.WaitingOnField);
             continue;
          }
          int nextPhase=Phase(2+emptyCasts);
          party=Math.Max(0,Math.Min(ceiling,PartyWait(party,fieldWait,t.Path.WaitingOnField,phase,nextPhase)));
          phase=nextPhase;parties.Clear();field=null;adjust=0;
          continue;
       }
       Monster mon;
       try{mon=TrialOutcome(t.P);}
       catch(EmptyRock){
          if(++emptyBreaks>=3)break;
          tell("已核实本次碎岩后回到原地图且没有新对手。继续核对选中目标…");
          int nextPhase=Phase(3+emptyBreaks);
          int next=PartyWait(party,fieldWait,t.Path.WaitingOnField,phase,nextPhase);
          phase=nextPhase;parties.Clear();
          party=Math.Max(0,Math.Min(ceiling,next));
          field=null;adjust=0;
          continue;
       }
       catch(OrdinaryWalkHorde){
          tell("实测为群战。已逐只核实没有闪光，正在重新对齐原目标。");
          party=Neighbour(best,nominal-Math.Min(138,8+16*i),ceiling,parties);
          field=null;adjust=0;continue;
       }
       // A different loader delay can invalidate a good menu exit. Only
       // a fully checked, non-shiny encounter of the intended species may
       // be rewound. Check the two clocks again before sending input.
       if(contact!=null&&!mon.Shiny&&mon.Species==t.P.Species&&mon.Owner==Start.Player.Id){
          int landed=Array.IndexOf(seq,mon.EC);
          if(ShadowLoadMiss(contact.Position,t.Advance,landed)&&spread.Matches(seq,landed,mon)){
             replayedShadow=true;
             tell("落影进战偏晚，正在从靠近前的快照重试原目标 +"+t.Advance+"。");
#if !STANDALONE
             tell("SHADOW REPLAY "+contact.Position+" target "+t.Advance+" actual "+landed);
#endif
             BackToScent(contact.Bytes,contact.Frame,contact.Live);
             RequireField(contact.Live);
             try{Walk();mon=TrialOutcome(t.P);}
             catch(MissedAmbush){
                if(!ConfirmEmptyAmbush(seq))throw new Exception("无法确认落影是否触发，已保留当前画面。");
                if(++emptyAmbushes>=3)break;
                field=null;adjust=menuBias=0;continue;
             }
          }
       }
       if(Search.Equal(t.P,mon)&&mon.Ability==t.P.Ability){
          RodNote(DB.Name(mon.Species)+" +"+t.Advance+" 命中");
          return "已命中并核对 +"+t.Advance+"  "+mon.Detail;
       }
       int actual=Array.IndexOf(seq,mon.EC);
       if(mon.Shiny){
          if(actual>=moveMt&&actual-moveMt<=5600&&mon.Species==t.P.Species&&spread.Matches(seq,actual,mon)&&actual!=t.Advance)
             return "已保留闪光。实际 +"+actual+"，所选 +"+t.Advance+"，相差 "+(actual-t.Advance).ToString("+0;-0;0")+"。"+mon.Detail;
          return KeepShiny(t.P,mon);
       }
       var check=mon.Species==Species?spread:TrialSpread(trial,Start,mon,seq,actual,charm);
       if(mon.Owner!=Start.Player.Id||actual<moveMt||actual-moveMt>(trial.Walking?5600:2700)||check==null||!check.Matches(seq,actual,mon))
          return "未核实本次遭遇，已保留现场。"+mon.Detail;
       RodNote(DB.Name(mon.Species)+" +"+actual+"（"+(actual-t.Advance).ToString("+0;-0;0")+"）");
       tell("实测 "+DB.Name(mon.Species)+" +"+actual+"，继续核对原目标 +"+t.Advance+"。");
       if(trial.Smash){
          int? delta=RockRetryShift(rockShift,t.Advance,actual,mon.Species==Species);
          rockShift=delta??0;
          if(!replayedRock&&delta.HasValue&&rockWindow!=null&&
             RockHold(rockConfirm+t.Wait+rockShift,rockWindow.Position,rockTiny,rockWindow.Tiny)>=0){
             replayedRock=true;
             string result=NearbyRock(t,seq,ref emptyBreaks,ref rockShift,rockWindow);
             if(result!=null)return result;
             if(emptyBreaks>=3)break;
          }
          field=null;continue;
       }
       // Only a verified non-shiny of the requested species reaches this
       // branch. A cold load or a repeated landing can exceed the short
       // step correction window. Move the menu and the approach together.
       if(atMenu&&trial.Approach&&mon.Species==Species){
          int shifted=AmbushMenuShift(intended,moveMt,t.Advance,actual,previousLanding,
             entryAdjustment,nominal,ambushMoves);
          if(shifted!=0){
             ambushMoves++;adjust=shifted;field=null;closeMeasured=true;
             tell("按实遇偏差调整退出菜单的时机，保留原目标 +"+t.Advance+"。");
#if !STANDALONE
             tell("AMBUSH SHIFT "+shifted+" entry "+entryAdjustment+" last "+previousLanding);
#endif
             continue;
          }
       }
       // Reuse the exact map entry for a close miss. Re-entering through
       // both menus can itself change the trigger. BeforeStep rechecks
       // the near and contact states before any subsequent movement.
       if((trial.Approach||trial.Walking&&trial.Kind!="冲浪")&&mon.Species==Species&&
          (!trial.Walking||moveLegs==t.Path.Legs)&&Math.Abs(t.Advance-actual)<=8&&tested.Count<=2){
          if(atMenu)closeMeasured=true;
          int nearby=moveMt-intended+t.Advance-actual;
          if(tested.Contains(nearby)&&tested.Count==2){
             int first=tested.Min(),last=tested.Max();
             if(last-first>=2&&nearby>=first&&nearby<=last)nearby=first+(last-first)/2;
          }
          if(nearby>=field.Position-intended&&Math.Abs(nearby)<=12&&!tested.Contains(nearby)){
             previousLanding=actual-t.Advance;
             adjust=nearby;
             tell("从靠近前的快照校正，保留原目标。");
             continue;
          }
          // If adjacent inputs land one call early and one late, that
          // field phase skips the goal. Change which menu owns one tick
          // on the next approach. Still require exact contact RNG.
          if(atMenu&&Math.Abs(previousLanding)==1&&actual-t.Advance==-previousLanding){
             stepParity=NextWalkPhase(usedMenu,stepParity);
             menuBias=0;adjust=0;field=null;continue;
          }
       }
       if(atMenu&&bank!=null&&mon.Species==Species){
          // Only a fully identified ordinary fish can reach this branch.
          int? nearby=NearRodShift(entryAdjustment,adjust,t.Advance,actual,tested);
          if(nearby.HasValue){
             adjust=nearby.Value;
             tell("正在从抛竿前重新对时，仍核对原目标 +"+t.Advance+"。");
             continue;
          }
       }
       if(atMenu&&route21&&mon.Species==Species&&rodShifts<3){
          int delta=RodMenuCorrection(intended,moveMt,t.Advance,actual);
          if(delta!=0&&delta!=adjust){
             ++rodShifts;adjust=delta;menuBias=0;field=null;
             tell("按原目标校正抛竿时间，保留岸边等待和鱼种…");
             continue;
          }
       }
       if(atMenu){
          // Relative corrections are valid only for the same movement.
          // A different number of steps is a new encounter delay.
          int shift=moveMt-intended+t.Advance-actual;
          bool same=mon.Species==Species&&(!trial.Walking||moveLegs==t.Path.Legs);
          adjust=same&&Math.Abs(shift)<=12&&Math.Abs(t.Advance-actual)<=12?shift:0;
          // An ordinary encounter after a different number of steps
          // invalidates that timing, not the chosen target. Retry the
          // measured walk in an adjacent animation phase at most twice.
          if(!same&&trial.Walking&&moveLegs!=t.Path.Legs&&walkPhases<2){
             walkPhases++;
             stepParity=NextWalkPhase(usedMenu,stepParity);
             timing=new WalkTiming(t.Path.WaitingOnField);
          }
          if(!same)menuBias=0;
          field=null;continue;
       }
       if(route21&&mon.Species==Species&&rodShifts<3){
          int shift=RodMenuCorrection(intended,moveMt,t.Advance,actual);
          // fieldWait includes the previous adjustment, if there was one.
          int next=party+fieldWait-t.Path.WaitingOnField+shift-adjust;
          if(shift!=0&&next>=0&&next<=ceiling&&!parties.Contains(next)){
             rodShifts++;party=next;adjust=shift;field=null;
             tell("按原目标校正抛竿时间，保留岸边等待和鱼种…");
#if !STANDALONE
             tell("ROD offset "+shift+" party "+party+" shore "+t.Path.WaitingOnField);
#endif
             continue;
          }
       }
       if(trial.Approach&&mon.Species==Species&&ambushMoves<4){
          int shift=ShiftAmbush(intended,moveMt,t.Advance,actual);
          int next=party+t.Advance-actual;
          if(shift!=0&&next>=0&&next<=ceiling&&!parties.Contains(next)){
             ambushMoves++;party=next;adjust=shift;field=null;
             continue;
          }
       }
       // After a close surf miss reuse this exact menu exit once. A fresh
       // exit can change the number of strokes or even the encountered
       // species. BeforeStep still checks the encounter stream on retry.
       if(trial.Kind=="冲浪"&&mon.Species==Species&&moveLegs==t.Path.Legs&&
          Math.Abs(t.Advance-actual)<=4&&tested.Count==1){
          int nearby=adjust+t.Advance-actual;
          if(nearby>=field.Position-intended&&!tested.Contains(nearby)){
             adjust=nearby;continue;
          }
       }
       // During a walk the game can consume a pair of main calls per
       // update. Adding one neutral tick after landing one early can step
       // over the target. Change the menu transition instead, retaining the
       // requested movement frame and the verified species.
       if(trial.Directional&&mon.Species==Species&&moveLegs==t.Path.Legs&&
          Math.Abs(t.Advance-actual)<=5&&((actual-t.Advance)&1)==1&&mismatchedPhase++<4){
          int nextPhase=Phase(Math.Max(3,++correction))+Math.Sign(t.Advance-actual);
          int next=PartyWait(party,fieldWait,t.Path.WaitingOnField,phase,nextPhase);
          if(nextPhase!=phase){parties.Clear();phase=nextPhase;}
          party=Neighbour(best,next,ceiling,parties);
          field=null;adjust=0;
          continue;
       }
       if(mon.Species!=Species||Math.Abs(t.Advance-actual)>80||moveLegs!=t.Path.Legs){
          int nextPhase=Phase(Math.Max(3,++correction));
          int next=PartyWait(party,fieldWait,t.Path.WaitingOnField,phase,nextPhase);
          if(phase!=nextPhase){parties.Clear();phase=nextPhase;}
          party=Neighbour(best,next,ceiling,parties);
          field=null;adjust=0;
          continue;
       }
       int center=adjust+t.Advance-actual;
       adjust=center;
       for(int k=1;k<=16&&tested.Contains(adjust);k++)
          adjust=center+(k%2==1?1:-1)*((k+1)/2);
       if(tested.Count>=3||tested.Contains(center)||adjust<field.Position-intended){
          field=null;adjust=0;
          party=Neighbour(best,party+Math.Sign(t.Advance-actual),ceiling,parties);
       }
    }
    RestoreTrial(Point,anchor,Start);Ready=true;
    if(emptyAmbushes>=3)return "连续三次没有触发突袭，已回到读取点，保留原目标。请对照站位图检查方向。";
    if(trial.OrdinaryRod&&string.IsNullOrEmpty(RodReport))RodReport="未对齐遇敌顺序，未抛竿";
    return "未命中，已回到读取时的游戏菜单，原目标保留。";
 }
}
