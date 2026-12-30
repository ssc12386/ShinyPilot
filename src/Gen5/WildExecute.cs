using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// A verified wild shiny is on screen. Do not reset or count it as the selected row.
internal sealed class WildKept:IOException {
 public WildKept(string text):base(text){}
}

sealed class WildMiss:IOException {
 public WildMiss(string text):base(text){}
}

sealed partial class Hunt {
 WildMiss Miss(Target goal,string explanation){
  return new WildMiss(explanation+"已回到读取点，保留所选的"+Gen5.Name(goal.P.Species)+"。");
 }
 Target missedFixed;
 bool waterStopped;
#if GEN345
 bool CanArmBird{
  get{return p!=null&&p.Live&&p.Held&&Field!=null&&Sample!=null&&Model&&!Still&&AdvanceStyle==1&&BirdSlot==0&&
   Route!=null&&Route.Kind=="FOE"&&AcceptsBirds(Route,Script)&&
   (Route.Named&&Script.StartsWith("A:2:",StringComparison.Ordinal)||
    waterStopped&&WildList&&Route.Rod&&Script==global::Route.AutoCast);}
 }
 internal bool CanKeepFixedTarget(Target row){
  return CanArmBird&&row!=null&&row.Kind==Route.Kind&&row.P!=null&&row.Id==Field.ID&&row.Script==Script&&
   row.Advance>=0&&row.Start==Gen5.Jump(Field.Seed,row.Advance);
 }
 // Called exclusively after an explicit change in the advance selector.
 // A failed check must leave the old row, input mode and checkpoint usable.
 internal bool TryChangeAdvance(int style,out string reason){
  reason="";
  if(style!=2||!CanArmBird){reason="当前读取点已变化，请重新读取。";return false;}
  Begin();
  int slot;
  try{
   try{
    slot=RequireChatot();
    Check();
    Pilot.Require(p.Call("BIRDS "+slot+(waterStopped?" 1":" 0")+" STRICT")=="OK","未能开启聒噪鸟推进。");
   }finally{Back();}
  }catch(IOException e){reason=e.Message;return false;}
   catch(InvalidDataException e){reason=e.Message;return false;}
  AdvanceStyle=2;BirdSlot=slot;BirdStill=waterStopped;
  AdvanceHint="聒噪鸟推进 · 使用队伍第 "+slot+" 位，已保留所选目标。";
  return true;
 }
#endif
 Target ResumeFixed(Target goal){
  bool success=false;
  try{
   Check();
   Report("正在从附近快照用聒噪鸟重试原目标。");
   string result=p.Call("FIXED_BIRD "+goal.Advance);
   if(!result.StartsWith("BRANCH "))throw Miss(goal,"附近快照暂不可用。");
   Check();
   var actual=Probe(goal.Advance,goal.Phase);
   Check();
   if(!goal.Matches(actual))throw Miss(goal,"附近快照重试后，实际定点个体仍与所选不符。");
   actual.Note="已从附近快照补进最后 "+(goal.Advance-int.Parse(result.Split(' ')[1]))+" 帧，核对了选定的 PID、等级、形态、性格、性别、特性、闪光与六项个体值。";
   success=true;return actual;
  }catch(SkippedFrameException){Check();throw Miss(goal,"关闭队伍后跳过了确认时机。");}
   catch(IOException){Check();throw;}
   finally{if(!success)Back();}
 }
 // Between two consecutive observations, no intermediate draw can be
 // reached just by waiting. Try the last input, then narrow the window
 // only when the actual PID indicates that the interaction ran late.
 Target TryFixedGap(Target goal,SkippedFrameException gap,out bool exhausted){
  exhausted=false;
  if(gap.Before<0||gap.Before>=goal.Advance||goal.Advance>=gap.After||
     gap.Idle<0||goal.Offset!=1||Field.Charm||AdvanceStyle!=1||BirdSlot!=0)return null;
  int lo=-1,hi=gap.Idle+1,phase=gap.Idle;
  int wanted=goal.Advance+goal.Offset;
  while(hi-lo>1){
   Check();
   Target got;
   try{got=Probe(gap.Before,phase);}
   catch(SkippedFrameException){return null;}
   catch(NoEncounterException){return null;}
   Check();
   if(goal.Matches(got)){
    got.Note="已从附近快照校正对话时机，核对了所选个体。";
    return got;
   }
   int offset=Offset(Field,got);
   if(offset<0||gap.Before+offset==wanted)return null;
   if(gap.Before+offset<wanted)lo=phase;else hi=phase;
   phase=lo<0?0:lo+(hi-lo)/2;
  }
  exhausted=true;return null;
 }
 // Re-align a skipped stationary encounter using only legal inputs.
 // The ordinary path stays intact if all the alternates fail.
 Target RetryFixedInput(Target goal){
  if(AdvanceStyle==1&&BirdSlot==0&&goal.Advance>=8&&goal.Phase==0&&
     goal.Start==Gen5.Jump(Field.Seed,goal.Advance)){
   var exact=RetryMeasuredTurns5(goal);
   if(exact!=null)return exact;
  }
  for(int path=1;path<=5;path++){
   Check();
   Report("附近人物跳帧，正从快照调整原目标的对话时机。");
   var change=p.Call("REPATH FIXED "+goal.Advance+" "+path);
   if(change=="SAME")break;
   if(!change.StartsWith("BRANCH"))continue;
   Check();Target actual;
   try{actual=Probe(goal.Advance,0);}
   catch(SkippedFrameException){continue;}
   catch(NoEncounterException){continue;}
   Check();
   if(goal.Matches(actual)){
    actual.Note="已从附近快照修正跳帧，核对原目标的种类、等级、形态、PID、性格、性别、特性、闪光与六项个体值。";
    return actual;
   }
  }
  p.Call("CLEAR_BRANCH");
  return null;
 }
 Target ExecuteWalk(Target goal){
  bool success=false;
  try{
   Check();
   int draw=checked(goal.Advance+goal.WildBase);
   if(draw<stepCalls)throw Miss(goal,"目标离读取点太近，来不及走动。");
   Report("正在推进到选定的"+Gen5.Name(goal.P.Species));
   Trials++;
   int gate=Area.Percent(StepGate(Gen5.Jump(Field.Seed,draw-3)));
   // A fresh B2W2 patch ramps through 4, 7, 10 and 13 percent.
   // This only orders nearby inputs. The actual encounter must match.
   int prior=Area.BW?Math.Min(4,gate*4/Math.Max(1,Area.Rate)):
     Area.Rate!=1||gate<=4?0:gate<=7?1:gate<=10?2:3;
   bool land=NormalSteps&&Area.Kind==0&&!Route.Surf;
   // The trailing integer is the number of verified steps before the
   // first live check (9 denotes no usable witness). Never send a map.
   string profile=land?" LAND"+(walkWarm5>=0&&walkWarm5<=8?walkWarm5:9):"";
   string result=p.Call("WALK5 "+draw+" "+goal.P.Pid.ToString("X8")+" "+(stepGrace?"1":"0")+" "+prior+" "+goal.Advance+(stepCalls==5?" 5":"")+profile);
   bool kept=land&&result.StartsWith("KEPT ",StringComparison.Ordinal);
   if(!kept&&(!land||!result.StartsWith("HIT ",StringComparison.Ordinal)))Check();
   if(result=="BLOCKED")throw Miss(goal,Route.Surf?"冲浪受阻，请在左右两侧各留两格水面。":"走动受阻，请确认草丛内左右各有可通行的一格。");
   if(result=="STATIC")throw Miss(goal,"原地乱数不动，转身会提前遇敌。可改选聒噪鸟推进。");
   if(result=="EARLY")throw Miss(goal,"目标离读取点太近，来不及完成遇敌动作。");
   if(!kept&&!result.StartsWith("HIT "))throw Miss(goal,"附近快照重试后，仍没踩中选定的遇敌时机。");
   // The live game, not the movement planner, supplies all Pokémon data.
   string[] parts=result.Split(new[]{' '},4);
   int at=int.Parse(parts[1]),tries=int.Parse(parts[2]);
   var actual=Target.Read(Field,Route.Kind,Script,at,0,parts[3],Route);
   bool shiny=land&&actual.P!=null&&actual.Shiny>=0&&actual.Shiny<8;
   if(shiny)success=true;
   int offset=Offset(Field,actual);
   bool exact=!kept&&offset>=0&&actual.Advance+offset==goal.Advance+goal.Offset&&goal.Matches(actual);
   if(shiny&&!exact)throw new WildKept("遇到了另一只闪光"+Gen5.Name(actual.P.Species)+"（PID "+actual.P.Pid.ToString("X8")+"）。已保留战斗，请手动操作。选中的目标未命中。");
   Route.Validate(Field,actual);
   if(!exact)throw Miss(goal,"该次走动生成的个体和选中行不符。");
   try{Check();}
   catch(OperationCanceledException){
    if(shiny)throw new WildKept("停止时已遇到选中的闪光"+Gen5.Name(actual.P.Species)+"，已保留战斗，请手动操作。");
    throw;
   }
   success=true;
   actual.Note="已核对走动遇敌的目标、PID、等级、形态、性格、性别、特性、闪光和六项个体值。选定 "+goal.Advance+
     (land?"，最后一次输入前推进 "+at+"，实际生成位置 "+(actual.Advance+offset):"，实际按键 "+at)+"，附近快照重试 "+tries+" 次。";
   return actual;
  }catch(WildKept){throw;}catch(IOException){Check();throw;}
  finally{if(!success)Back();}
 }
 // Only replay an empty cast if the game confirms that the IV sequence
 // is untouched. A fish which escaped can still consume the next IV set.
 List<int> SafeCasts(Target goal){
  var choices=new List<int>();
  if(Area.Kind!=5||LeaderAbility==21||LeaderAbility==60)return choices;
  int last=Math.Min(128,goal.Advance);
  for(int i=last;i>=3;i--){
   ulong s=Gen5.Jump(Field.Seed,goal.Advance-i+goal.WildBase-2);
   if(Area.Percent(s)>Area.Rate)choices.Add(i);
  }
  var sorted=new List<int>();
  foreach(int at in new[]{40,62,80,100,120,46,33,56,71,93,112,25,15,7}){
   int distance=choices.Where(x=>!sorted.Contains(x)&&Math.Abs(at-x)<=10).OrderBy(x=>Math.Abs(at-x)).FirstOrDefault();
   if(distance!=0)sorted.Add(distance);
  }
  return sorted;
 }
 Target ExecuteRod(Target goal){
  bool success=false;
  try{
   if(waterStopped&&BirdSlot==0)throw Miss(goal,"这里原地等待无法推进。可手动选择聒噪鸟推进。");
   int checks=0,retries=0,floor=0;
   var locations=SafeCasts(goal);
   string allowed=","+string.Join(",",locations)+",";
   var paths=new HashSet<string>();
   for(int pass=0;pass<=locations.Count;pass++){
    Check();
    if(pass>0){
     if(retries>=5)break;
     Report("正在校正原目标的抛竿时机 · "+Gen5.Name(goal.P.Species));
     var path=p.Call("ROD_PATH "+goal.Advance+" "+locations[pass-1]+" "+allowed);
     if(!path.StartsWith("BRANCH")||!paths.Add(path))continue;
     var v=path.Split(' ');floor=int.Parse(v[1])+int.Parse(v[2]);
     retries++;
     Report("已核对个体值序列，正在重试原目标");
    }else Report("目标 "+Gen5.Name(goal.P.Species)+" · 预计推进 "+goal.Advance.ToString("N0"));
    int n=goal.Advance;
    var tried=new HashSet<int>();
    while(n>=floor&&Math.Abs(n-goal.Advance)<=16&&tried.Add(n)){
     Check();Target actual;
     try{actual=Probe(n,0);}
     catch(SkippedFrameException skipped){
      Check();Report("水边乱数跳过了 "+n+"，到达 "+skipped.After+"。");
      if(pass==0&&n==goal.Advance&&n>=8&&AdvanceStyle==1&&BirdSlot==0&&goal.Phase==0&&
          Script==global::Route.AutoCast&&goal.Start==Gen5.Jump(Field.Seed,n)){
       var corrected=TryDryChain5(goal)??RetryMeasuredTurns5(goal)??TryShoreTurns5(goal);
       if(corrected!=null){success=true;return corrected;}
      }
      break;
     }
     catch(NoEncounterException ex){
      Check();if(!ex.MissedBite)throw;
      Report("这次没咬钩，正在调整原目标的抛竿时机。");break;
     }
     Check();checks++;
     if(goal.Matches(actual)){
      success=true;
      actual.Note="已核对原目标的种类、等级、形态、PID、性格、性别、特性、闪光和六项个体值。预计推进 "+
       goal.Advance+"，实际触发 "+actual.Advance+"，校正 "+retries+" 次。";
      return actual;
     }
     int off=Offset(Field,actual);
     if(off<0||goal.P.Pid==actual.P.Pid)break;
     n=goal.Advance+goal.Offset-off;
    }
   }
   throw Miss(goal,checks==0?"水边乱数跳过了选定的抛竿时机。":"调整后仍未钓到选定的个体。");
  }catch(NoAdvanceException){
   Check();
   if(BirdSlot>0)throw;
   waterStopped=true;
   throw Miss(goal,"这里原地乱数不动，试抛无法安全推进。可手动切换到聒噪鸟推进，再刷这一只。");
  }catch(IOException){Check();throw;}
  finally{if(!success)Back();}
 }

 Target QuietScent(Target goal){
  int n=goal.Advance;
  var seen=new HashSet<int>();
  while(n>=0&&Math.Abs(n-goal.Advance)<=16&&seen.Add(n)){
   Check();
   Report("正在原地转向推进到选定的"+Gen5.Name(goal.P.Species));
   if(p.Call("TURN_SCENT "+n)!="READY")
    throw Miss(goal,"原地转向时乱数不连续，或已提前遇敌。可改选聒噪鸟推进。");
   Check();
   var actual=Probe(n,0);
   Check();
   if(goal.Matches(actual)){
    actual.Note="已核对原地转向后甜甜香气的种类、等级、形态、PID、性格、性别、特性、闪光与六项个体值。";
    return actual;
   }
   int off=Offset(Field,actual);
   if(off<0||goal.P.Pid==actual.P.Pid)break;
   n=goal.Advance+goal.Offset-off;
  }
  throw Miss(goal,"原地转向后使用甜甜香气，实际个体与所选目标不一致。");
 }
 Target ExecuteScent(Target goal){
  bool success=false;int intended=goal.Advance+goal.WildBase;
  try{
   Check();
   Report("目标 "+Gen5.Name(goal.P.Species)+" · 预计推进 "+goal.Advance.ToString("N0"));
   if(turnScent){
    var result=QuietScent(goal);
    success=true;return result;
   }
   bool attempted=false;
   // A reachable idle draw is not a guarantee that opening the menu
   // leaves the same NPC phase. Re-plan from the original nearby marks
   // after a real miss as well as after a gap in the idle stream.
   for(int path=0;path<=4;path++){
    Check();
    if(path>0){
     Report("正从附近快照调整甜甜香气时机，仍是原目标。");
     if(!p.Call("REPATH SCENT "+(intended-3)+" "+path).StartsWith("BRANCH"))continue;
    }
    var plan=p.Call("SCENT_PLAN "+intended).Split(' ');
    Check();
    if(plan[0]=="GAP")continue;
    if(plan[0]=="EARLY"){
     if(path>0)continue;
     if(goal.Advance!=0)throw Miss(goal,"该目标离读取点太近，来不及触发。");
    }else if(plan[0]!="PRESS"||plan.Length!=7)throw new IOException("无法判断触发时机，请重新读取。");
    var seen=new HashSet<string>();
    for(int i=0;i<3;i++){
     int n=goal.Advance,phase=0;
     if(plan[0]=="PRESS"){
      n=int.Parse(plan[1+2*i]);phase=int.Parse(plan[2+2*i]);
     }
     if(!seen.Add(n+" "+phase))continue;
     Report(i==0?"正在核对选定的"+Gen5.Name(goal.P.Species):"从附近快照校正按键时机 · 仍是同一目标");
     Target actual;
     try{actual=Probe(n,phase);}
     catch(SkippedFrameException){Check();continue;}
     Check();attempted=true;
     if(goal.Matches(actual)){
      success=true;
      actual.Note="已核对选定的种类、等级、形态、PID、性格、性别、特性、闪光与六项个体值。预计推进 "+
       goal.Advance+"，实际触发 "+n+"，等待 "+phase+" 帧。";
      return actual;
     }
     if(actual.P.Pid==goal.P.Pid)throw Miss(goal,"触发时机一致，但遇到的种类或个体信息不符。");
     int off=Offset(Field,actual);
     Report("现场偏差 "+(off<0?"未知":(actual.Advance+off-goal.Advance-goal.Offset).ToString())+"，保留原目标");
    }
   }
   throw Miss(goal,attempted?"使用甜甜香气后，实际个体与所选目标不一致。":"现场乱数跳过了选定的甜甜香气时机。");
  }catch(IOException){Check();throw;}
  finally{if(!success)Back();}
 }
}
