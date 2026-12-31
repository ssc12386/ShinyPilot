using System;
using System.Linq;
using System.Collections.Generic;

partial class Hunt {
 static bool SeedMatches(EggChoice target,DayCareInfo state){
    return state!=null&&target.Low==state.Low&&target.High==state.High;
 }
 void CheckEggTarget(Target row){
    var plan=row.Egg;
    EggRequire(plan!=null&&row.P!=null&&row.P.IsEgg&&row.Wait>=0&&(row.Wait&1)==0&&
       row.Advance==Delay+row.Wait&&row.Advance<=300000,"请重新读取领蛋位置并选择目标。");
    if(ProtectFirst){
       EggRequire(!plan.Next&&row.Wait==0&&ExactChild(waitingEgg,row.P),"已有闪光蛋，请选择当前蛋。");
       return;
    }
    EggRequire(!holdingSecond||!plan.Next,"首蛋已保留，请从第二颗蛋的新列表中选择。");
    EggRequire(!plan.Next||eggSlot<5,"下一颗需两个队伍空位。");
    int i=row.Advance,k=pair.FixedPid?i:i+1;
    var seq=new MT(Start).Take(k+2);
    EggRequire(plan.Low==seq[k]&&plan.High==seq[k+1]&&plan.SecondTiming==(plan.Next&&!pair.FixedPid),
       "原目标已过期，请重新读取领蛋位置。");
    Monster expected=plan.Next?Nursery.Predict(plan.Low,plan.High,pair.Species,Start.Player.Id,pair.Male,pair.Female,pair.Charm)
        :WithPid(waitingEgg,seq[i]);
    EggRequire(ExactChild(expected,row.P)&&WantSpecies(row.P)&&(!pair.FixedPid||plan.Next)&&
       (!plan.Next||pair.FixedPid||!Monster.IsShiny(seq[i],Start.Player.Id)),"此目标与当前寄放组合不符，未继续。");
 }
 // A selected row is immutable. Only calibrated, non-shiny passes may be
 // repeated. Any observed shiny in a new slot is left in the running game.
 State TimeEgg(Target row){
    CheckEggTarget(row);
    var cur=Current();
    EggRequire(SameTrial(cur)&&SameSeed(Start.NurseryInfo,cur.NurseryInfo)&&cur.NurseryInfo.InFront&&AskingEgg(),
       "领蛋现场已有变化，未继续。请重新读取。");
    if(ProtectFirst)return Receive(0,Start,eggSlot);
    var seq=new MT(Start).Take(row.Advance+2048);
    int prefix=row.Wait>440?row.Wait-240:0;
    var near=Start;var snap=Point;var pic=eggPoint;
    int advance=0;
    while(prefix>0){
       Run(prefix,0,false,"等待选中的领蛋帧");
       EggRequire(AskingEgg(),"领蛋选项已改变，未继续按键。");
       snap=game.Snapshot();pic=game.Frame.Copy();near=State.Decode(snap);
       EggRequire(near.Player.Id==Start.Player.Id&&near.Player.OT==Start.Player.OT&&near.Player.Language==Start.Player.Language&&
          SameSlots(Start.Party,near.Party)&&SameSeed(Start.NurseryInfo,near.NurseryInfo)&&near.NurseryInfo.InFront,
          "现场发生变化，未领取。");
       int prev=advance;
       advance=TrialAdvance(seq,new MT(near).Take(8),seq.Length-8);
       EggRequire(advance>prev&&advance<=row.Wait,"无法对齐领蛋帧，已停在领取前。请重新读取。");
       prefix=row.Wait-advance>440?row.Wait-advance-240:0;
    }
    int wait=row.Wait-advance;
    var tried=new HashSet<int>();
    for(int attempt=0;attempt<50;attempt++){
       Check();
       if(attempt>0)tell("正在校正同一颗蛋的领取时机    "+(attempt+1)+" / 50");
       tried.Add(wait);
       var after=Receive(wait,Start,eggSlot,snap,pic,near);
       var egg=after.Party[eggSlot];
       int z=SeedIndex(seq,after.NurseryInfo,row.Advance-640,row.Advance+640);
       int got=pair.FixedPid?z:z-1;
       if(got>=0&&got==row.Advance&&SeedMatches(row.Egg,after.NurseryInfo)){
          var expected=pair.FixedPid?waitingEgg:WithPid(waitingEgg,seq[got]);
          EggRequire(ExactChild(expected,egg),"种子一致但新蛋属性不符，已保留实际领到的蛋。"+egg.Detail);
          return after;
       }
       EggRequire(got>=0&&ExactChild(pair.FixedPid?waitingEgg:WithPid(waitingEgg,seq[got]),egg),
          "领取结果无法与本次读取对应，已保留现场。"+egg.Detail);
       if(egg.Shiny)tell("遇到确认非目标闪光蛋，已回档继续领取所选目标蛋…");
       int next=wait+row.Advance-got;
       if(tried.Contains(next)){
          for(int j=1;j<=60;j++){
             int test=next+(j%2==1?1:-1)*((j+1)/2);
             if(test>=0&&!tried.Contains(test)){next=test;break;}
          }
       }
       if(next<0||attempt==49)break;
       RestoreEggPoint(snap,pic,near);wait=next;
    }
    RestoreEggPoint(Point,eggPoint,Start);Ready=true;
    return null;
 }
 // The original choice led to a real first egg. Do not throw away
 // this read, restore the earlier save, or accept a third egg. Reuse
 // only the second question just measured and verified in this game.
 State RefilterSecond(string why){
    var now=Current();
    EggRequire(!pair.FixedPid&&eggSlot>0&&eggSlot<6&&SameTrial(now)&&AskingEgg()&&
       FreeSlot(now)==eggSlot&&now.Party[eggSlot-1]!=null&&!now.Party[eggSlot-1].Shiny&&
       now.NurseryInfo!=null&&now.NurseryInfo.InFront&&now.NurseryInfo.Ready&&
       SameSeed(Start.NurseryInfo,now.NurseryInfo),"第二颗的领取画面或队伍有变。已保留首蛋，请手动核对。");
    holdingSecond=true;NeedsSecondEgg=false;Ready=true;
    NoEggText="首蛋已保留。"+why+"请调整范围后点「重新筛选」，不用重新读档。";
    return null;
 }
 // No PID is guessed for a same-language, no-Charm second egg. First
 // re-measure the new Yes screen, then choose a matching real PID there.
 State SecondTiming(Target target){
    eggSlot++;CalibrateEgg();
    var e=target.Egg;
    EggRequire(SeedMatches(e,Start.NurseryInfo)&&ExactChild(WithPid(target.P,waitingEgg.PID),waitingEgg),
       "下一颗的属性发生变化，未继续领取。请核对寄放屋。");
    var rng=new MT(Start).Take(e.Limit+5);
    for(int n=Delay;n<=e.Limit;n+=2){
       if(n<e.Min||e.OnlyShiny&&!Monster.IsShiny(rng[n],Start.Player.Id))continue;
       var expected=WithPid(waitingEgg,rng[n]);
       var selected=new Target{P=expected,Advance=n,Wait=n-Delay,Egg=new EggChoice{Low=rng[n+1],High=rng[n+2]}};
       tell("已定位下一颗蛋的 PID "+expected.PID.ToString("X8")+"，等待 +"+n+"。");
       var after=TimeEgg(selected);
       if(after!=null){target.P=expected;target.Egg.Resolved=true;}
       else return RefilterSecond("未对准第二颗的领取时机。");
       return after;
    }
    return RefilterSecond("当前范围内没有第二颗的目标 PID。");
 }
 string ExecuteNursery(Target row){
    int first=holdingSecond?eggSlot-1:eggSlot;
    try{return ExecuteEggPlan(row);}
    catch(OperationCanceledException){
       // A real egg may already have been handed over when Stop is clicked.
       // Release inputs and observe, without dismissing any game prompt.
       game.Keys=0;game.Touch=false;game.StickX=game.StickY=0;
       string reason="已停止领蛋，保留当前画面。请核对队伍后恢复手动。";
       try{
          var live=Current();
          var slots=new List<string>();
          for(int i=first;i<Math.Min(6,first+2);i++){
             var m=live.Party[i];
             if(m==null||m.Owner!=Start.Player.Id)break;
             slots.Add("第 "+(i+1)+" 位"+(m.Shiny?"闪光":"")+DB.Name(m.Species)+(m.IsEgg?"蛋":""));
          }
          if(slots.Count>0)reason="已停止，保留"+String.Join("、",slots)+"。请恢复手动并保存。";
       }catch(Exception){/* Keep the original stop if the current frame is still loading. */}
       throw new OperationCanceledException(reason);
    }
 }
    internal State LastEggState {get;private set;}
    internal int LastEggSlot {get;private set;}
    internal Monster LastEggMon {get;private set;}
    internal string HatchReceivedEgg(){
       if(LastEggState==null||LastEggMon==null)return "未找到已领取的目标蛋，请手动孵化。";
       var st=LastEggState;int sl=LastEggSlot;var mon=LastEggMon;
       LastEggState=null;LastEggMon=null;
       LeaveDayCare();
       return HatchSelected(st,sl,mon);
    }
    string ExecuteEggPlan(Target row){
    LastEggState=null;LastEggMon=null;
    bool firstShiny=ProtectFirst;
    var after=TimeEgg(row);
    if(after==null)return "未命中，已回到领蛋确认并保留原目标。";
    int slot=eggSlot;
    if(row.Egg.Next){
       EggRequire(!after.Party[slot].Shiny,"首颗是闪光蛋，已保留。");
       tell("首蛋已保留在队伍第 "+(slot+1)+" 位。正在等目标蛋…");
       LeaveDayCare();
       WaitForEgg(after,slot+1);
       AskDayCare();
       var second=Current();
       RequirePlace(second,dayRoute,true);
       EggRequire(FreeSlot(second)==slot+1&&SameSlots(after.Party,second.Party)&&
          second.NurseryInfo.Ready&&SeedMatches(row.Egg,second.NurseryInfo)&&
          second.NurseryInfo.SameParents(Start.NurseryInfo),"下一颗的种子、亲本或队伍发生变化，未确认。");
       slot++;
       after=row.Egg.SecondTiming?SecondTiming(row):Receive(0,second,slot);
       if(after==null)return NoEggText;
    }
    var actual=after.Party[slot];
    if(!ExactChild(row.P,actual)){
       return "实际结果与所选目标不符，已保留在第 "+(slot+1)+" 位。"+actual.Detail;
    }
    LastEggState=after;LastEggSlot=slot;LastEggMon=actual;
    string result="已命中并核对"+(firstShiny?"已有闪光蛋":"第 "+(slot+1)+" 位的"+(actual.Shiny?"闪光蛋":"蛋"));
    tell(result+"。"+actual.Detail);
    return result+"，请确认是否立即一键孵化。"+actual.Detail;
 }
}
