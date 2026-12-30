#if GEN345
using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Threading;

// Tickets are bound to a physical egg and a complete chosen individual,
// not to an index in the table. The following egg is a new nursery state.
sealed partial class Hunt {
 internal sealed class EggTicket {
  internal Hunt Source;
  internal Field Anchor;
  internal Target Goal;
  internal ClockChoice Clock;
  internal Filter Rule;
  internal ulong Next;
 }
 internal sealed class EggResult {
  internal List<Target> Taken=new List<Target>();
  internal int Hatched,Steps;
  internal uint Trainer;
  internal Hunt Last;
  internal Exception Failure;
  internal string Detail;
  internal readonly List<int> Slots=new List<int>();
 }
 internal EggTicket ChooseEgg(NearPage page,Target row,Filter rule){
  Pilot.Require(EggMode&&row!=null&&row.Kind=="EGG"&&row.P!=null&&row.P.Egg&&rule.Allow(row),
    "请在当前列表选择一个符合条件的目标蛋。");
  ClockChoice clock=null;
  if(page!=null&&page.Choices.Count!=0){
   Pilot.Require(page.Source==this&&page.Anchor==Field&&page.Rule.Allow(row)&&page.Choices.TryGetValue(row,out clock)
     &&clock.Preview==row,"这颗蛋的反查结果已改变，请重新选择。");
  }else{
   Pilot.Require(!FutureEgg&&row.Start==Gen5.Jump(Field.Seed,row.Advance)&&
     (row.Advance==0?Sample.Matches(row):!Still&&row.Matches(EggAt(row.Start,row.Advance,NurseryMT,rule))),
     "读取位置已改变，请重新选择目标蛋。");
  }
  ulong next=NextNursery;
  if(clock!=null&&breed.Sequel)using(var model=new TimeModel5(p.Code))next=model.NextEggSeed(clock.Seed);
  return new EggTicket{Source=this,Anchor=Field,Goal=row,Clock=clock,Rule=KeepRule(rule),Next=next};
 }
 internal NearPage NextEggPage(IList<EggTicket> queue,Filter rule,Func<bool> cancel){
  Pilot.Require(queue!=null&&queue.Count>0&&queue[0].Source==this&&queue[0].Anchor==Field,
    "领取计划已失效，请重新选择第一颗蛋。");
  Pilot.Require(EggClockAvailable&&Field.Count+queue.Count<6,"队伍空位不足或当前内核不支持连续反查。");
  var prev=queue.Last();var next=prev.Source;
  var shadow=(Hunt)next.MemberwiseClone();
  shadow.FutureEgg=true;shadow.MadeEgg=true;shadow.Stopped=false;
  shadow.Field=next.Field.ForClock();shadow.Field.Count++;
  if(breed.Sequel)shadow.Field.EggSeed=prev.Next.ToString("X16");
  shadow.breed=next.breed.Future(prev.Next,next.Sample.P);
  shadow.Cal=0;
  shadow.Sample=new Target{Kind="EGG",Id=Field.ID,Script=Script,Note="后续目标蛋，实际领取前将重新校准。",
   P=shadow.breed.Predict(next.Sample.P,Field.ID,0,shadow.NurseryMT)};
  shadow.CancelClock=cancel;
  try{
   var page=shadow.EggClocks(rule,cancel,false);
   if(page==null)return null;
   var seen=new HashSet<uint>(queue.Select(x=>x.Goal.P.Pid));
   foreach(var item in page.Rows.Where(x=>seen.Contains(x.P.Pid)).ToArray()){
    page.Rows.Remove(item);page.Choices.Remove(item);
   }
   return page;
  }finally{shadow.CancelClock=null;}
 }
 static void MatchTeam(Mon[] expected,Mon[] observed,uint? hatcher=null){
  Pilot.Require(expected.Length==observed.Length,"队伍数量变化，已暂停以保留进度。");
  for(int i=0;i<expected.Length;i++){
   Pilot.Require(SameEgg(expected[i],observed[i],true,hatcher),"队伍第 "+(i+1)+" 位与刚才不一致，已暂停。");
  }
 }
 static void CheckTargetTeam(EggResult result,Mon[] observed){
  int hatched=0;
  for(int i=0;i<result.Taken.Count;i++){
   int slot=result.Slots[i];
   Pilot.Require(slot<observed.Length&&SameEgg(result.Taken[i].P,observed[slot],true,result.Trainer),
     "第 "+(i+1)+" 颗蛋的个体校验失败，已暂停。");
   if(!observed[slot].Egg)hatched++;
  }
  result.Hatched=hatched;
 }
 void CommitNursery(){
  // A stop received after the acknowledgement must not exclude a committed
  // pickup from the user-visible list. Observe that stop at the next boundary.
  Check();
  p.Call("NURSERY PIN");
 }
 internal static bool HatchProgress(Mon[] before,Mon[] after){
  return before.Where((m,i)=>m.Egg&&(!after[i].Egg||after[i].HatchCycles<m.HatchCycles)).Any();
 }
 void HatchSeries(EggResult result){
  Pilot.Require(result.Taken.Count>0,"没有需要孵化的蛋。");
  var team=NurseryParty();CheckTargetTeam(result,team);
  int unchanged=0;
  while(result.Hatched<result.Taken.Count){
   Check();
   Report("正在孵化 "+result.Hatched+" / "+result.Taken.Count+" 颗 · 已走 "+result.Steps.ToString("N0")+" 步");
   string[] reply=NurseryCall("WALK 240").Split(' ');
   int steps=int.Parse(reply[0]);
   Pilot.Require(steps>0,"没有走动，请关闭菜单并在培育屋外重新读取。");
   var current=NurseryParty();MatchTeam(team,current,result.Trainer);
   unchanged=HatchProgress(team,current)?0:unchanged+steps;
   Pilot.Require(unchanged<512,"已走过两个孵化周期，蛋的剩余周期仍未减少。请检查队伍和站位。");
   CheckTargetTeam(result,current);
   CommitNursery();
   result.Steps+=steps;team=current;
  }
 }
 void RollbackEgg(EggResult result,Exception ex){
  if(!p.Live||!p.Responsive){
   result.Failure=ex;result.Detail="模拟器失去响应，无法确认当前进度。请先检查游戏内的队伍。";return;
  }
  try{
   p.Call("NURSERY ROLLBACK");
   string raw=p.Call("NURSERY TEAM");
   Pilot.Require(!String.IsNullOrEmpty(raw)&&raw!="-","恢复后暂时无法核对队伍。");
   var team=raw.Split(' ').Select(Mon.Parse).ToArray();
   CheckTargetTeam(result,team);
   result.Failure=ex;
   bool stopped=Stopped||ex is OperationCanceledException||p.UserStopped!=null&&p.UserStopped();
   result.Detail=(stopped?"已停止":ex.Message)+(result.Taken.Count==0?"，保留领蛋前进度。":
     " 已保留 "+result.Taken.Count+" 颗，其中 "+result.Hatched+" 颗已孵化。");
  }catch(Exception restore){throw new IOException("无法确认恢复位置，请先检查游戏和队伍。",restore);}
 }
 internal EggResult HatchCurrent(){
  Begin();
  Pilot.Require(NurseryCall("HERE")=="OK","请步行站在培育屋老爷爷正下方，面朝上并关闭菜单。");
  var team=NurseryParty();
  var result=new EggResult{Last=this,Trainer=new Field(p.Call("READ")).ID};
  for(int i=0;i<team.Length;i++){
   if(!team[i].Egg)continue;
   result.Taken.Add(new Target{Kind="EGG",P=team[i],Id=result.Trainer});
   result.Slots.Add(i);
  }
  Pilot.Require(result.Taken.Count>0,"队伍里没有蛋。");
  CommitNursery();p.FreshForSearch=false;
  try{HatchSeries(result);}
  catch(Exception ex){RollbackEgg(result,ex);}
  finally{if(p.Live&&p.Responsive)p.Call("NURSERY RELEASE");}
  return result;
 }
 // The same routine handles a fixed queue and "take N with these filters".
 // Only the latter may compute an unselected next egg, and it locks that PID
 // before any clock/advancement input. A miss never substitutes another row.
 internal EggResult TakeEggs(IList<EggTicket> queue,int count,bool hatch,bool useClock,Func<bool> cancel){
  return TakeChosenEggs5(queue,count,hatch,useClock,cancel,null);
 }
 internal EggResult TakeChosenEggs5(IList<EggTicket> queue,int count,bool hatch,bool useClock,Func<bool> cancel,Func<EggPage5,Target> select){
  Begin();
  Pilot.Require(select==null||!useClock,"逐颗选择不需要调整时间。");
  Pilot.Require(p.Held&&queue!=null&&queue.Count>0&&queue.Count<=count&&count>=1&&
   queue[0].Source==this&&queue[0].Anchor==Field,"领取计划已失效，请重新选择。");
  Pilot.Require(Field.Count+count<=6,"队伍只剩 "+(6-Field.Count)+" 个空位，无法连续领取 "+count+" 颗蛋。");
  Pilot.Require(queue.All(q=>q.Clock==null||useClock),"当前目标需要反查时间，请重新选择是否允许自动调时。");
  var result=new EggResult{Last=this,Trainer=Field.ID};
  var source=this;
  bool pinned=false;
  try{
   p.Call("BACK");
   CommitNursery();pinned=true;
   var expected=NurseryParty();p.Hold();
   for(int i=0;i<count;i++){
    ClockCheck(cancel);
    Report("正在准备第 "+(i+1)+" / "+count+" 颗蛋");
    if(i>0){
     source=new Hunt(p){AdvanceStyle=AdvanceStyle,Report=Report,SearchGauge=SearchGauge,AutoBreed=true,CancelClock=cancel};
     source.Capture(Route,Script);result.Last=source;
     Pilot.Require(source.Field.Count==expected.Length&&SameParents(Field,source.Field),"连续领取时队伍或双亲发生变化。");
    }
    EggTicket ticket=null;
    if(i<queue.Count){
     ticket=queue[i];
     Pilot.Require(ticket.Anchor.Count==source.Field.Count&&SameNursery(ticket.Anchor,source.Field),
       "第 "+(i+1)+" 颗蛋与预约时的双亲或待领状态不同。");
    }else if(select!=null){
     // Never preselect the next egg against the old parents, MT or party.
     var observed=source.NurseryParty();
     MatchTeam(expected,observed,result.Trainer);
     source.Back();
     ClockCheck(cancel);
     ticket=source.PickCurrentEgg5(queue[0].Rule,result.Taken,count,hatch,select,cancel);
    }else{
     var rule=queue[0].Rule;
     var page=useClock?source.PreviewPreferred(rule,cancel):null;
     Func<Target,bool> distinct=t=>rule.Allow(t)&&!result.Taken.Any(x=>x.P.Pid==t.P.Pid);
     Target row=page==null?null:page.Rows.FirstOrDefault(distinct);
     if(row==null){page=null;row=source.FilteredPredictions(rule.From,rule.To,rule).FirstOrDefault(distinct);}
     if(row==null)throw new NoAdvanceException("第 "+(i+1)+" 颗未搜索到。");
     ticket=source.ChooseEgg(page,row,rule);
    }
    Target goal=ticket.Goal;
    if(ticket.Clock!=null){
     var page=new NearPage{Source=source,Anchor=source.Field,Rule=ticket.Rule};
     page.Choices.Add(goal,ticket.Clock);page.Rows.Add(goal);
     var armed=source.ArmNear(page,goal,cancel);
     source=armed.Position;result.Last=source;goal=armed.First;
    }
    ClockCheck(cancel);
    Report("正在领取第 "+(i+1)+" / "+count+" 颗蛋");
    var picked=source.Execute(goal);
    Pilot.Require(ticket.Goal.Matches(picked)&&ticket.Rule.Allow(picked),"领到的个体与选中目标不符。");
    source.NurseryCall("CLOSE");
    var party=source.NurseryParty();
    Pilot.Require(party.Length==expected.Length+1&&picked.P.Match(party.Last()),"领蛋后队伍没有加入选定个体。");
    MatchTeam(expected,party.Take(expected.Length).ToArray(),result.Trainer);
    source.CommitNursery();
    result.Taken.Add(picked);result.Slots.Add(expected.Length);
    CheckTargetTeam(result,party);expected=party;
    if(i+1<queue.Count&&source.breed.Sequel){
     var latestField=new Field(p.Call("READ"));
     Pilot.Require(latestField.EggSeed==ticket.Next.ToString("X16"),"下一颗蛋的实际遗传序列与预约不符。");
    }
    Report("已核对第 "+(i+1)+" 颗 · "+Gen5.Name(picked.P.Species)+" · "+picked.Flash);
   }
   if(hatch)source.HatchSeries(result);
   result.Last=source;
  }catch(Exception ex){
   if(pinned)RollbackEgg(result,ex);else{
    if(p.Live&&p.Responsive)Back();
    throw;
   }
  }finally{
   if(result.Last!=null)result.Last.CancelClock=null;
   if(pinned&&p.Live&&p.Responsive)p.Call("NURSERY RELEASE");
  }
  return result;
 }
}
#endif
