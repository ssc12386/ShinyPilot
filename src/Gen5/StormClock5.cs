using System;
using System.Collections.Generic;
using System.Linq;

sealed partial class Hunt {
 // A single weather tick can cross both sides of a selected PID. Only
 // when the house is still inside the ordinary 1152-draw recovery window
 // can a short NPC wait change the rain phase without a distant replay.
 Target RetryRain5(Target goal,int center){
#if GEN345
  if(!p.Fast||!InStorm||!goal.RoamPlan||!RoamList||BirdSlot!=0||
     Field.LiveMap!=344||goal.Id!=Field.ID||Script!=Route.InputFor(p.Code)||
     goal.Start!=Gen5.Jump(TriggerSeed,goal.Advance))return null;
  ulong walk=Field.Seed;
  int lead=0;
  while(walk!=TriggerSeed&&lead<256){walk=Gen5.Next(walk);lead++;}
  if(walk!=TriggerSeed)return null;
  // The usual 436-frame cutscene consumes about 340 draws on this
  // branch. This schedules the first attempt only. Confirm from the
  // actual PID, then correct by the measured offset on the same branch.
  var used=new HashSet<int>();
  int aim=NearbyStormInput(goal.Advance,center,used,goal.Advance-340,center);
  for(int attempt=0;attempt<3&&aim>=0&&used.Add(aim);attempt++){
   Check();
   Report(attempt==0?"暴雨跨过了目标，正在调整出门时机。":"从出门后的快照微调同一个目标。");
   Trials++;
   string reply=p.Call("PRECISION5 RAIN "+Field.Seed.ToString("X16")+" "+Field.ID.ToString("X8")+" 16 "+(lead+aim)+" 14");
   Check();
   if(!reply.StartsWith("AT "))break;
   var parts=reply.Split(new[]{' '},5);
   int press,room,anchor;
   if(parts.Length!=5||!int.TryParse(parts[1],out press)||!int.TryParse(parts[2],out room)||
      !int.TryParse(parts[3],out anchor)||room<16||anchor<room||press<anchor||press<lead)break;
   int at=press-lead;
   if(at>goal.Advance)break;
   var live=Target.Read(Field,Route.Kind,Script,at,0,parts[4],Route,TriggerSeed);
   Route.Validate(Field,live);
   int actual=Offset(Field,live);
   if(actual<0)break;
   int delta=goal.Advance-at-actual;
   if(delta==0){
    if(!goal.Matches(live))return null;
    live.Note="已核对游走个体。出门前等待 "+room+" 次，生成帧 "+goal.Advance+"，确认前推进 "+at+"。";
    return live;
   }
   // Never replay a jump with identical controls or try another PID.
   if(Math.Abs(delta)>96)break;
   used.Add(at);
   aim=NearbyStormInput(goal.Advance,center,used,at+delta);
  }
#endif
  return null;
 }
 // The indoor read, the last line of the storm dialogue and the actual
 // roamer all have different origins. Only the trigger stream determines
 // its raw PID. Re-measure it after Continue before accepting a row.
 internal bool StormClock5 {get{
#if GEN345
  return p!=null&&p.Fast&&!p.NewGame&&TimeModel5.Supports(p.Code)&&(p.Code[2]=='B'||p.Code[2]=='A')&&
   InStorm&&RoamList&&Cal>0&&Field!=null&&Field.LiveMap==344&&
   Field.ClockIndex==624&&Field.BootSeed!=0&&Field.LoadedSeed!=0&&
   Script==Route.InputFor(p.Code)&&Sample!=null&&Sample.P!=null&&
   Sample.Start==TriggerSeed&&Sample.P.Species==(p.Code[2]=='B'?641:642);
#else
  return false;
#endif
 }}
 // MT first supplies a field spread. On creation the roamer uses that
 // same sequence shifted by one, independent of the PID timing.
 bool StormSpread5(ClockChoice choice,Target row){
  if(!StormClock5||row==null||!row.RoamPlan||row.P==null||choice.IV==null)return false;
  using(var model=new TimeModel5(p.Code)){
   return choice.IV.SequenceEqual(model.IVs(choice.Seed,0))&&
          row.P.IV.SequenceEqual(model.IVs(choice.Seed,1));
  }
 }
 List<ClockChoice> StormStarts5(Filter f,DateTime now,int last,Func<bool> cancel,int buttons){
  var plans=new List<ClockChoice>();
  if(!StormClock5||last<Math.Max(Cal,f.From)||!PossibleClockTarget(f))return plans;
  // The first unblocked frame depends on rain and season. Keep time
  // inside the same hour. Prefer an input window beyond the cutscene,
  // then search the rest of the user's range if needed.
  using(var model=new TimeModel5(p.Code)){
   if(!model.IVs(Field.BootSeed,1).SequenceEqual(Sample.P.IV))return plans;
   bool linked;
   int drift=model.EntryDrift(Field,out linked);
   if(drift<0)return plans;
   ulong s=Field.Seed;
   int pre=0;
   while(pre<4096&&s!=TriggerSeed){s=Gen5.Next(s);pre++;}
   if(s!=TriggerSeed)return plans;
   var hour=now.Date.AddHours(now.Hour);
   int low=Math.Max(Cal,f.From);
   int margin=Math.Min(192,(last-low)/4);
   int first=Math.Max(low,Cal+margin);
   int high=Math.Min(first+383,last-margin);
   var seen=new HashSet<ulong>();
   var starts=new List<ClockChoice>();
   for(int sec=0;sec<3540;sec++){
    if((sec&63)==0){ClockCheck(cancel);Gauge("反查游走启动时间",sec,3540);}
    var when=hour.AddSeconds(sec);
    ulong boot=model.Seed(when,buttons);
    int[] iv=model.IVs(boot,1);
    if(!f.AcceptIV(iv)||!seen.Add(boot))continue;
    ulong field=Gen5.Jump(model.Enter(boot,false),drift);
    starts.Add(new ClockChoice{Seed=boot,Entry=Gen5.Jump(field,pre),Start=when,IV=iv,Buttons=buttons});
   }
   var sample=Sample.P;
   // Avoid reading millions of frames in an uncancellable operation.
   foreach(int[] band in new[]{new[]{first,high},new[]{low,first-1},new[]{Math.Max(high+1,first),last}}){
    for(int from=band[0];from<=band[1];from+=1024){
     int to=Math.Min(band[1],from+1023),index=0;
     foreach(var plan in starts){
      if((index++&31)==0){ClockCheck(cancel);Gauge("核对游走预测 · "+from+"–"+to,index,starts.Count);}
      ulong at=Gen5.Jump(plan.Entry,from);
      for(int draw=from;draw<=to;draw++,at=Gen5.Next(at)){
       ulong next=Gen5.Next(at);
       if(f.Flash!=0&&!RoamFlash(next,Field.ID,f.Flash))continue;
       var mon=new Mon{Owner=Field.ID,Species=sample.Species,Ability=sample.Ability,Gender=sample.Gender,
         Pid=(uint)(next>>32),IV=plan.IV,Nature=(int)Gen5.Scale((uint)(Gen5.Next(next)>>32),25)};
       var row=new Target{P=mon,Id=Field.ID,Kind=Route.Kind,Script=Script,Start=at,Advance=draw,RoamPlan=true};
       if(!f.Allow(row))continue;
       plan.IV=model.IVs(plan.Seed,0);plan.Preview=row;plan.Cost=draw;plans.Add(plan);
       break;
      }
     }
     if(plans.Count!=0)return plans.OrderBy(x=>x.Cost).ThenBy(x=>Math.Abs((x.Start-now).TotalSeconds)).Take(128).ToList();
    }
   }
  }
  return plans;
 }
 Target LocateStorm5(Target selected,Filter f,Func<bool> cancel){
  if(!StormClock5||!selected.RoamPlan||selected.Id!=Field.ID||!selected.P.IV.SequenceEqual(Sample.P.IV))return null;
  int first=Math.Max(Cal,f.From);
  ulong at=Gen5.Jump(TriggerSeed,first);
  for(int i=first;i<=f.To;i++,at=Gen5.Next(at)){
   if((i&1023)==0)ClockCheck(cancel);
   if(at!=selected.Start)continue;
   var t=RoamTargets(i,i,f.Flash).FirstOrDefault();
   return selected.Matches(t)&&f.Allow(t)?t:null;
  }
  return null;
 }
}
