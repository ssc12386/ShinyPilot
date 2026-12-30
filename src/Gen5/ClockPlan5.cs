using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Globalization;
using System.Collections.Generic;
using System.Security.Cryptography;

// FastDS (DS mode) samples its timer on the 20th neutral frame after the
// bootstrap snapshot. The profiles are observations of our bundled native
// runner. A different core/ROM or an observed seed mismatch cannot commit.
sealed partial class TimeModel5 : IDisposable {
 readonly byte[] input=new byte[52];
 readonly SHA1 sha=SHA1.Create();
 readonly uint[] state=new uint[624];
 readonly bool sequel,whiteBW;
 static byte Bcd(int n){return (byte)((n/10)*16+n%10);}
 void Word(int pos,uint n){
  int i=pos*4;
  for(int k=0;k<4;k++)input[i+k]=(byte)(n>>(8*k));
 }
 internal static bool FastSupported(string code){
#if CLOCK5_BW_TRIAL || GEN345
  return Supports(code);
#else
  return code=="IRDJ"||code=="IREJ";
#endif
 }
 internal static bool Supports(string code){
  return code=="IRAJ"||code=="IRBJ"||code=="IREJ"||code=="IRDJ"||
   code=="IRAO"||code=="IRBO"||code=="IREO"||code=="IRDO";
 }
 internal TimeModel5(string code){
  if(!Supports(code))throw new ArgumentException("不支持此版本的自动调时。");
  bool english=code[3]=='O';
  whiteBW=code=="IRAJ";
  sequel=code[2]=='D'||code[2]=='E';
  int timer,vcount;
  if(!sequel){
   // DS profile addresses per version (PokeFinder Core/Gen5/Nazos.cpp).
   // Timer0/VCount measured on the FastDS frame-zero restore path.
   uint a=english?(code[2]=='A'?0x022160D0U:0x022160B0U):(whiteBW?0x02215F30U:0x02215F10U);
   Word(0,a);Word(1,a+0xFC);Word(2,a+0xFC);Word(3,a+0x148);Word(4,a+0x148);
   if(english){
    timer=code[2]=='A'?0xAE6:0xAEC;vcount=code[2]=='A'?0x53:0x54;
   }else{
    timer=whiteBW?0xB1C:0xAC5;vcount=whiteBW?0x55:0x52;
   }
  }else{
   bool white=code[2]=='D';
   uint a=english?(white?0x02200050U:0x02200010U):(white?0x021FF9D0U:0x021FF9B0U);
   Word(0,english?(white?0x0209AF28U:0x0209AEE8U):(white?0x0209A8FCU:0x0209A8DCU));
   Word(1,english?(white?0x02039E15U:0x02039DE9U):(white?0x02039AF5U:0x02039AC9U));
   Word(2,a);Word(3,a+0x54);Word(4,a+0x54);
   timer=english?(white?0xF3D:0xFCE):(white?0xF40:0xFCD);vcount=white?0x75:0x79;
  }
  Word(5,(uint)(timer|(vcount<<16)));
  // The emulator's default firmware MAC, VFrame 4 and GXStat 6.
  input[26]=0x22;input[27]=0x33;
  input[28]=4;input[29]=0x09;input[30]=0xBF;input[31]=0x11^6;
  input[48]=0xFF;input[49]=0x2F;
 }
 internal ulong Seed(DateTime when){return Seed(when,0);}
 internal ulong Seed(DateTime when,int buttons){
  // FastDS resumes the pre-boot state when applying a plan. White JP
  // reads one more Timer0 tick in these months. A cold boot is different.
  if(whiteBW){
   int month=when.Month;
   input[20]=(byte)((month>=3&&month<=5||month==10||month==11)?0x1D:0x1C);
  }
  Word(12,(uint)(0x2FFF^buttons));
  input[32]=Bcd(when.Year%100);input[33]=Bcd(when.Month);input[34]=Bcd(when.Day);
  input[35]=(byte)when.DayOfWeek;
  input[36]=(byte)(Bcd(when.Hour)|(when.Hour>=12?64:0));
  input[37]=Bcd(when.Minute);input[38]=Bcd(when.Second);
  return Gen5.Next(BitConverter.ToUInt64(sha.ComputeHash(input),0));
 }
 // After Continue, a still map has a reproducible initial PID state.
 // Use the game's five probability tables, then the sequel's three
 // distinct rolls. The field's first idle draw is included for BW2.
 static readonly int[][] thresholds={
  new int[0],new[]{50},new[]{30},new[]{25,30},new[]{20,25,33}
 };
 static uint Roll(ref ulong s,uint size){
  s=Gen5.Next(s);
  return Gen5.Scale((uint)(s>>32),size);
 }
 internal ulong Enter(ulong s,bool linked){return EnterAt(s,linked,true);}
 internal ulong EnterAt(ulong s,bool linked,bool idleDraw){
  for(int pass=0;pass<5;pass++){
   foreach(var row in thresholds){
    for(int j=0;j<=row.Length;j++){
     if(j==row.Length){s=Gen5.Next(s);break;}
     if(Roll(ref s,101)<=row[j])break;
    }
   }
   if(sequel&&pass==0)s=Gen5.Jump(s,linked?2:3);
  }
  if(sequel){
   for(int group=0;group<100;group++){
    uint a=Roll(ref s,15),b=Roll(ref s,15),c=Roll(ref s,15);
    if(a!=b&&a!=c&&b!=c)break;
   }
   if(idleDraw)s=Gen5.Next(s);
  }
  return s;
 }
 // Two independent observations. The startup rolls vary with the seed,
 // while the extra draws before control returns are specific to this map.
 // Don't count the time the player spent walking or reading the menu.
 internal int EntryDrift(Field field,out bool linked){
  linked=false;
  if(field.BootSeed==0||field.LoadedSeed==0)return -1;
  ulong cursor=Enter(field.BootSeed,false);
  if(cursor==field.LoadedSeed)return 0;
  if(sequel&&Enter(field.BootSeed,true)==field.LoadedSeed){linked=true;return 0;}
  for(int i=1;i<=4096;i++){
   cursor=Gen5.Next(cursor);
   if(cursor==field.LoadedSeed)return i;
  }
  return -1;
 }
 // A save only uses one Memory Link branch. If the observed boot does
 // not distinguish the branches, accept a first draw only if they agree.
 internal bool TryFirstEntry(ulong seed,bool linked,bool ambiguous,int drift,out ulong entry){
  entry=Enter(seed,linked);
  if(ambiguous&&entry!=Enter(seed,!linked))return false;
  if(drift>0)entry=Gen5.Jump(entry,drift);
  return true;
 }
 // Safe boot-only inputs. Never use A, Start, Select, opposing directions
 // or interact with the menu. Release all buttons on the 20th frame.
 internal static IEnumerable<int> Combinations(){
  var dpad=new[]{0,16,32,64,128,80,96,144,160};
  for(int mask=0;mask<32;mask++)
   foreach(int d in dpad)
    yield return d|((mask&15)<<8)|((mask&16)>>3);
 }
 // The wild and standard stationary IV stream is independent of PID steps.
 // The initial MT index varies by save. Read it at Continue, before
 // the player can encounter a Pokémon and consume more draws.
 internal int[] IVs(ulong seed,int observedIndex){
  int start=observedIndex==624?0:observedIndex;
  if(start<0||start>220)start=sequel?2:0;
  state[0]=(uint)(seed>>32);
  unchecked{
   for(int i=1;i<=start+402;i++){
    uint old=state[i-1];
    state[i]=(old^(old>>30))*1812433253U+(uint)i;
   }
  }
  int[] iv=new int[6];
  for(int k=0;k<6;k++){
   int j=start+k;
   uint u=(state[j]&0x80000000U)|(state[j+1]&0x7FFFFFFFU);
   iv[k]=Gen5.Temper(state[j+397]^(u>>1)^((u&1)!=0?0x9908B0DFU:0U));
  }
  return iv;
 }
 public void Dispose(){sha.Dispose();}
}

partial class Pilot {
 internal static string WithTimePlan(string script){
  const string cmd="local function command(op)";
  Require(script.Contains(cmd),"未能加载游戏时钟组件。");
  var plan=Encoding.UTF8.GetString(Resource("timePlan5")).TrimStart('\ufeff');
  plan+="\n"+NurseryProgram5.Lua;
  script=script.Replace(cmd,cmd+"\n if op:sub(1,8)==\"NURSERY \" then return nursery(op:sub(9)) end\n if op:sub(1,15)==\"PRECISION5 ROD \" then return precisionRod5(op:sub(12)) end\n if op:sub(1,11)==\"PRECISION5 \" then return precision5(op:sub(12)) end");
  return script.Replace(cmd,plan+"\n"+cmd+"\n if op==\"CAN_CLOCK5\" or op:sub(1,6)==\"TIME5 \" then return runClock5(op) end");
 }
}

sealed partial class Hunt {
 internal sealed class ClockChoice {
  internal DateTime Start;
  internal ulong Seed;
  internal int[] IV;
  internal int Cost,Buttons;
  internal int WalkCost5; // Verified on the source field; zero if unobserved.
  internal Target First;
  internal Target Preview;
  internal ulong Entry;
 }
 // draw counts the calls before the first PID roll relative to Field.Seed.
 // The final step consumes the gate and its slot/level draws. A later
 // charm roll does not move that gate. A sampled opponent on a different
 // clock is never sufficient to skip this check, including a zero row.
 internal bool WalkGate5(int draw){
  if(!WildList||Field==null||!NormalSteps||Area.Kind!=0||stepCalls<4||stepCalls>5||
     draw<stepCalls||moveRate<0||moveRate>99)return false;
  int gate=Area.Percent(StepGate(Gen5.Jump(Field.Seed,draw-3)));
  if(gate>moveRate)return false;
  if(!stepGrace||Area.BW||Area.Rate!=1||moveRate!=13)return true;
  int lead=draw-stepCalls;
  // Only read predecessors that a grace-period ramp could actually use.
  // OpenStep checks the minimum lead time before consulting each one.
  return OpenStep(gate,
     lead>=5?Area.Percent(Gen5.Jump(Field.Seed,lead)):0,
     lead>=7?Area.Percent(Gen5.Jump(Field.Seed,lead-2)):0,
     lead>=9?Area.Percent(Gen5.Jump(Field.Seed,lead-4)):0,lead);
 }
 // Only a confirmed on-foot clock choice may shorten the neutral wait.
 // The Lua hint never replaces the exact checks on the returned Field.
#if GEN345
 // Chatot needs time both to open and to close Summary. The amount
 // available is bounded by the original search limit even if the next
 // trial finds a very short step. This hint affects only the neutral
 // post-Continue wait. The forecast and all three anchors are unchanged.
 ulong WalkMenuHint5(ClockChoice plan,int limit){
  ulong entry=plan.Entry;
  // An immediate plan has only a turn budget. On moving ground even
  // stepping out and back can use more draws. Reserve at most the
  // original trial length by ending the neutral post-Continue wait
  // earlier. The live trial must still pass the original range check.
  if(BirdSlot==0&&!BirdStill&&!Still&&limit>=0&&limit<=3000000&&
     plan.First!=null&&plan.Preview==plan.First&&plan.Preview.Advance==0&&
     plan.Preview.WildBase>=stepCalls&&stepCalls>=4&&stepCalls<=5&&
     Cal>plan.Preview.WildBase&&Field.LoadedSeed!=0&&Field.Seed!=Field.LoadedSeed){
   int entryTime;
   if(EntryShift5(plan.Seed,entry,out entryTime)&&entryTime>0)
    return Gen5.Jump(plan.Seed,Math.Max(0,entryTime-(Cal-plan.Preview.WildBase)));
  }
  if(AdvanceStyle!=2||BirdSlot<1||BirdSlot>Field.Count||BirdStill||
     limit<=0||limit>3000000||stepCalls<4||stepCalls>5)return entry;
  long gross=(long)plan.Preview.Advance+plan.Preview.WildBase;
  long spare=(long)limit-gross+stepCalls;
  if(gross<stepCalls||spare<=0)return entry;
  int distance;
  if(!EntryShift5(plan.Seed,entry,out distance)||distance<=0)return entry;
  int room=(int)Math.Min(spare,distance);
  return Gen5.Jump(plan.Seed,distance-room);
 }
 string WalkEntryHint5(ClockChoice plan,int limit){
  if(plan==null||plan.Entry==0||plan.Preview==null||!plan.Preview.WildPlan||
     !WildList||!NormalSteps||Route.Surf||Area.Kind!=0||Area.BW||Field==null||
     plan.Preview.Id!=Field.ID||plan.Preview.Script!=Script||Field.LiveMap<=0||
     Field.LiveX<0||Field.LiveY<0||Field.Count<1||Field.Count>6||
     Field.ClockIndex<0||Field.ClockIndex>624)return "";
  return string.Format(CultureInfo.InvariantCulture," LAND5 {0:X16} {1:X8} {2} {3} {4} {5} {6}",
   WalkMenuHint5(plan,limit),Field.ID,Field.LiveMap,Field.LiveX,Field.LiveY,Field.Count,Field.ClockIndex);
 }
#endif
 internal bool SupportsAutoClock {
  get{return EggClockAvailable||StormClock5||p.Fast&&TimeModel5.Supports(p.Code)&&Model&&!p.NewGame&&!InStorm&&
    !RoamList&&(!BoxMode||CanBootBox5)&&breed==null&&Field!=null&&Field.ClockIndex>=0&&
    (Field.ClockIndex==624||Field.ClockIndex<=220)&&Sample!=null&&Sample.P!=null&&
    (WildList||!Wild&&(Route.Kind=="FOE"||Route.Kind=="GIFT"));}
 }
 internal bool PossibleClockTarget(Filter f){
  if(breed!=null)return EggPossible(f);
  if(!SupportsAutoClock)return true;
  if(!f.PossibleSpread())return false;
  if(WildList)return Area.Slots.Any(slot=>f.PossibleEncounter(slot.Species,slot.Form,!Area.BW));
  return f.PossibleEncounter(Sample.P.Species,Sample.P.Form,false);
 }
 Target FirstMatch(Filter f,int first,int last){
  if(last<first)return null;
  if(breed!=null)return FilteredPredictions(first,last,f).FirstOrDefault();
  if(RoamList)return RoamTargets(first,last,f.Flash).FirstOrDefault(f.Allow);
  if(WildList)return WildRows(f,first,last).FirstOrDefault();
  if(Still)return Sample!=null&&Sample.Advance>=first&&Sample.Advance<=last&&f.Allow(Sample)?Sample:null;
  // Don't allocate a full target for every non-shiny PID. For a charm,
  // Predict must still see all rolls including the first shiny.
  bool battle=Route.Kind=="FOE";
  ulong cursor=Gen5.Jump(Field.Seed,first+Cal);
  for(int i=first;i<=last;i++,cursor=Gen5.Next(cursor)){
   if((i&2047)==0)Check();
   if(f.Flash!=0&&(!battle||!Field.Charm)){
    uint pid=Gen5.Make((uint)(Gen5.Next(cursor)>>32),Field.ID,battle);
    if(Gen5.X(pid,Field.ID)>=8)continue;
   }
   var m=Predict(Field,Sample.P,cursor,battle);
   if(f.Flash!=0&&Gen5.X(m.Pid,Field.ID)>=8)continue;
   var row=new Target{P=m,Id=Field.ID,Advance=i,Offset=Cal,Script=Script,Kind=Route.Kind,
    Start=Gen5.Jump(Field.Seed,i)};
   if(f.Allow(row))return row;
  }
  return null;
 }
 void ClockCheck(Func<bool> cancel){
  Check();if(cancel())throw new OperationCanceledException();
 }
 // A trial has an independent entry clock. Never inherit a replay row
 // or the verified-at-zero exception belonging to the captured field.
 Hunt ClockTrial5(Func<bool> cancel){
  var trial=(Hunt)MemberwiseClone();
  trial.Field=Field.ForClock();
  trial.Still=false;
  trial.CancelClock=()=>Stopped||cancel();
  trial.ScanProgress=null;
  trial.clockStepTable5=WildList&&NormalSteps&&Area.Kind==0;
  trial.clockReplayWalk5=false;
  trial.clockReplayRow5=null;
  // The measured check must pass. A different step cost after Continue
  // is tested on the new field, not as a simultaneous second encounter.
  trial.requireBothStepCosts=false;
  return trial;
 }
 void SetTrialEntry5(ulong boot,ulong entry,int[] iv){
  Field.Seed=entry;Field.IV=iv;
  if(!clockStepTable5)return;
  Field.BootSeed=boot;Field.LoadedSeed=entry;Field.Index=Field.ClockIndex;
 }
 Target ClockHit5(ClockChoice plan,Filter filter,int first,int last){
  if(first>last)return null;
  SetTrialEntry5(plan.Seed,plan.Entry,plan.IV);
  if(!clockStepTable5)return FirstMatch(filter,first,last);
  // The displayed wait can be zero even though the path costs draws.
  // The first PID draw, not the successful charm reroll, fixes the gate.
  first=Math.Max(first,stepCalls-Cal);
  foreach(var hit in WildRows(filter,first,last)){
   if(hit.WildPlan&&hit.Start==Gen5.Jump(plan.Entry,hit.Advance)&&
      WalkGate5(hit.Advance+hit.WildBase))return hit;
  }
  return null;
 }
 List<ClockChoice> PlanClocks(Filter f,DateTime now,int last,Func<bool> cancel){
  return PlanClockBatch(f,now,last,cancel,0,false);
 }
 List<ClockChoice> PlanClockBatch(Filter f,DateTime now,int last,Func<bool> cancel,int buttons,bool bounded){
  if(StormClock5)return StormStarts5(f,now,last,cancel,buttons);
  var list=new List<ClockChoice>();
  if(WildList&&f.Species!=null&&!Area.Species.Any(f.Species.Contains))return list;
  var trial=ClockTrial5(cancel);
  string phase=ClockGroup>0?"反查第 "+ClockGroup+" 组":"反查启动时间";
  // Rank by likely distance only. The exact point after loading depends on
  // the save, the NPCs and the map, and is always measured again below.
  int entry=Field.Ver>=22?178:112,drift=0;
  var hour=now.Date.AddHours(now.Hour);
  int walkCost=VerifiedWalkCost5();
  var possible=new List<ClockChoice>();
  using(var model=new TimeModel5(p.Code)){
   bool linked=false;
   // The same boot/Continue measurement is used by quick comparison and
   // manual clock search. A prior live reading is not a new boot anchor.
   bool measured=bounded||trial.clockStepTable5;
   if(measured)drift=Math.Max(0,model.EntryDrift(Field,out linked));
   bool ambiguous=false;
   // On a quiet B2W2 field, Continue can return before the first idle draw.
   // Use the same measured entry for the full sweep and for immediate rows.
   bool zero=trial.clockStepTable5&&!Area.BW&&model.ZeroIdle5(Field,ref linked,ref ambiguous);
   if(zero&&FreshProfile5)trial.Cal=stepCalls+3;
   // Preserve the day, season and time-of-day table, with room for Continue.
   for(int sec=0;sec<3540;sec++){
    if((sec&63)==0){ClockCheck(cancel);Gauge(phase+" · 校验时钟",sec,3540);}
    DateTime t=hour.AddSeconds(sec);
    ulong start=model.Seed(t,buttons);
    int[] iv=model.IVs(start,Field.ClockIndex);
    if(!f.AcceptIV(iv))continue;
    ulong field;
    if(zero){
     if(!model.TryFieldEntry5(start,linked,ambiguous,drift,true,out field))continue;
    }else field=measured?Gen5.Jump(model.Enter(start,linked),drift):Gen5.Jump(start,entry);
    possible.Add(new ClockChoice{Start=t,Seed=start,Buttons=buttons,IV=iv,Entry=field,WalkCost5=walkCost});
   }
  }
  // Add headroom for variable startup draws before checking nearby spreads.
  // Expand in inexpensive bands, keeping the user's full original fallback.
  // On moving maps leave space for a slightly busier or quieter Continue.
  // Only prefer the interior. If it is empty search both edges as well.
  int margin=bounded&&drift>0?Math.Min(Math.Min(48,4+drift/5),(last-f.From)/4):0;
  int low=bounded?f.From+margin:f.From+Math.Min(48,(last-f.From)/3);
  int first=low;
  int limit=last-margin;
  while(first<=limit){
   int end=Math.Min(limit,first==low?low+159:first==low+160?low+767:limit);
   // Keep the full requested range, but never put millions of draws inside
   // an uncancellable call. The cloned worker observes the parent's stop.
   end=Math.Min(end,first+4095);
   if(possible.Count==0)break;
   string band=phase+" · "+first.ToString("N0")+"–"+end.ToString("N0")+" 帧";
   int index=0;
   foreach(var c in possible){
    if((index++&7)==0){ClockCheck(cancel);Gauge(band,index,possible.Count);}
    var hit=trial.ClockHit5(c,f,first,end);
    if(hit==null)continue;
    c.Cost=hit.Advance;c.Preview=hit;
    list.Add(c);
   }
   if(list.Count>0)break;
   first=end+1;
  }
  // The automatic sweep also prefers an interior band on moving
  // fields. If it was empty, include the skipped lower edge once.
  if(list.Count==0&&(margin>0||trial.clockStepTable5&&low>f.From)){
   int index=0;
   foreach(var c in possible){
    if((index++&63)==0)ClockCheck(cancel);
    var hit=trial.ClockHit5(c,f,f.From,low-1)??trial.ClockHit5(c,f,limit+1,last);
    if(hit!=null){c.Cost=hit.Advance;c.Preview=hit;list.Add(c);}
   }
  }
  return list.OrderBy(x=>x.Cost).ThenBy(x=>Math.Abs((x.Start-now).TotalSeconds)).ToList();
 }
 // On a motionless patch the only useful natural target is the encounter
 // generated on the first input. On a freshly entered B2W2 patch a turn
 // before Sweet Scent may still be possible if that search is empty.
 List<ClockChoice> FindImmediate(Filter f,DateTime now,Func<bool> cancel,bool allKeys){
  return ImmediateBatch(f,now,cancel,allKeys?TimeModel5.Combinations():new int[]{0});
 }
 List<ClockChoice> ImmediateBatch(Filter f,DateTime now,Func<bool> cancel,IEnumerable<int> inputs){
  var options=new List<ClockChoice>();
  if(StaticClock5)return FirstFixed5(f,now,cancel,inputs);
  if(f.From>0||!WildList||(!Route.Scent&&!Route.Rod&&!NormalSteps))return options;
  if(f.Species!=null&&!Area.Species.Any(f.Species.Contains))return options;
  var trial=ClockTrial5(cancel);
  DateTime hour=now.Date.AddHours(now.Hour);
  // B2W2 ordinary Surf starts with four grace draws, then checks
  // the sixth draw. Slot and level follow. Grass and ripples differ.
  bool firstSurf=PlainSurf5&&!Area.BW;
  bool ramp=trial.clockStepTable5&&stepGrace&&!Area.BW&&Area.Rate==1&&moveRate==13;
  int offset=firstSurf?8:ramp?stepCalls+3:NormalSteps?stepCalls+2:Cal;
  if(offset<3)return options;
  using(var model=new TimeModel5(p.Code)){
   // Static maps have no natural catch-up window. Verify the Continue
   // path before presenting a first-input target as reachable.
   bool linked;int drift=model.EntryDrift(Field,out linked);
   bool ambiguous=!Area.BW&&(drift<0||model.Enter(Field.BootSeed,false)==model.Enter(Field.BootSeed,true));
   bool zero=model.ZeroIdle5(Field,ref linked,ref ambiguous);
   foreach(int buttons in inputs){
    for(int sec=0;sec<3540;sec++){
     if((sec&63)==0){ClockCheck(cancel);Gauge(ClockGroup>0?"反查第 "+ClockGroup+" 组 · 首次遇敌":"正在检查读档后的首次遇敌",sec,3540);}
     DateTime at=hour.AddSeconds(sec);
     ulong seed=model.Seed(at,buttons);
     ulong field;
     if(!model.TryFieldEntry5(seed,linked,ambiguous,drift,zero,out field))continue;
     ulong before=Gen5.Jump(field,firstSurf?5:offset-3);
     if(firstSurf){
      int jump=0;
      // The first few unobstructed checks are still two calls apart.
      // Accept a later low gate only if every earlier one is safely
      // outside the encounter threshold. Re-calibrate on Continue.
      while(jump<6&&Area.Percent(Gen5.Next(before))>Math.Max(13,moveRate)){
       before=Gen5.Next(Gen5.Next(before));jump+=2;
      }
      if(Area.Percent(Gen5.Next(before))>1)continue;
      offset=8+jump;
     }else if(trial.clockStepTable5){
      trial.Field.Seed=field;
      if(!trial.WalkGate5(offset))continue;
     }else if(NormalSteps&&Area.Percent(StepGate(before))>Math.Min(4,moveRate))continue;
     // IVs cost hundreds of MT steps, so only generate them when the
     // corresponding PID can be shiny for this trainer.
     bool shiny=false;
     ulong draw=Gen5.Jump(before,3);
     for(int j=0;j<Rolls;j++){
      draw=Gen5.Next(draw);
      if(Gen5.X(Gen5.Make((uint)(draw>>32),Field.ID,true),Field.ID)<8){shiny=true;break;}
     }
     if(!shiny&&f.Flash!=0)continue;
     var ivs=model.IVs(seed,Field.ClockIndex);
     if(!f.AcceptIV(ivs))continue;
     trial.SetTrialEntry5(seed,field,ivs);
     var goal=trial.Forecast(Area,before,field,0,offset,f);
     if(goal==null||options.Any(x=>x.Seed==seed))continue;
     options.Add(new ClockChoice{IV=ivs,Seed=seed,Start=at,Buttons=buttons,Cost=0,First=goal,Preview=goal,Entry=field,WalkCost5=VerifiedWalkCost5()});
    }
    if(options.Count>=3)break;
   }
  }
  return options.OrderBy(x=>Math.Abs((x.Start-now).TotalSeconds)).ToList();
 }
 Hunt SeekClock(Filter f,int range,Func<bool> cancel){
  // Pilot.Call wakes a paused DS, even for capability and RTC reads.
  // Return to the captured anchor before planning or asking the player.
  // Every early return below must keep its table and controls usable.
  if(!PossibleClockTarget(f))return this;
  bool stopped=Still&&BirdSlot==0;
  string capturedTime;
  try{
   capturedTime=p.Call("RTC");
   if(WildList&&Route.Rod&&BirdSlot==0){
    Report("正在检查水边能否原地推进");
    stopped=waterStopped||p.Call("MOTION")=="STILL";
   }
  }finally{Back();}
  if(stopped&&Route.Rod)waterStopped=true;
  var existing=stopped?null:FirstMatch(f,f.From,range);
  int current=existing==null?int.MaxValue:existing.Advance;
  if(current<=f.From+192){
   SeedInfo="当前起点已有近程目标，保留游戏时间。";return this;
  }
  if(current!=int.MaxValue)range=Math.Min(range,current-64);
  DateTime now;
  if(range<f.From||!DateTime.TryParseExact("20"+capturedTime,"yyyyMMddHHmmss",
    CultureInfo.InvariantCulture,DateTimeStyles.None,out now)||now.Year<2000||now.Year>2099){
   SeedInfo="无法确认游戏时间，已沿用原读取点。";return this;
  }
  ClockCheck(cancel);
  Report("正在按筛选条件比较可用的启动时间");
  var times=stopped||turnScent||stepGrace||BirdStill?
   FindImmediate(f,now,cancel,stopped):new List<ClockChoice>();
  if(!stopped&&times.Count==0)times=PlanClocks(f,now,range,cancel);
  ClockCheck(cancel);
  SeedInfo=stopped?"这里不会自然推进，未找到读档后可直接触发的目标。":"未找到更近的启动时间，已沿用原读取点。";
  if(times.Count==0)return this;
  if(PermitRestart!=null&&!PermitRestart()){SeedInfo="已沿用原读取点。";return this;}
  ClockCheck(cancel);
  bool commit=false;
  p.Call("KEEP5");
  try{
   int tries=0;
   foreach(var plan in times){
    ClockCheck(cancel);
    // Alternative times are tested only before picking a target. If the
    // calibration changes repeatedly, fall back instead of looping on boots.
    if(++tries>3)break;
    Report("正在核对游戏时钟和存档位置 · "+plan.Start.ToString("HH:mm:ss"));
    string key=plan.Seed.ToString("X16");
    string result=p.Call("TIME5 "+plan.Start.ToString("yyyyMMddHHmmss",CultureInfo.InvariantCulture)+" "+key+" "+plan.Buttons.ToString(CultureInfo.InvariantCulture));
    ClockCheck(cancel);
    if(!result.StartsWith(key+" ",StringComparison.Ordinal))break;
    var back=new Field(result.Substring(17));
    if(!SamePlace(back)||!back.IV.SequenceEqual(plan.IV))break;
    var next=new Hunt(p){Report=Report,PermitRestart=PermitRestart,AdvanceStyle=AdvanceStyle};
    try{next.Capture(Route,Script);}
    catch(NoEncounterException){ClockCheck(cancel);continue;}
    ClockCheck(cancel);
    if(!SamePlace(next.Field)||next.Route.Key!=Route.Key||next.Script!=Script||!next.SupportsAutoClock||
       next.Cal<0||!next.Field.IV.SequenceEqual(plan.IV))break;
    if(WildList&&(!next.WildList||next.Area.Kind!=Area.Kind||next.Area.Season!=Area.Season))break;
    var found=next.FirstMatch(f,f.From,range);
    if(found==null||found.Advance>=current)continue;
    if(plan.First!=null&&(!plan.First.Matches(next.Sample)||!f.Allow(next.Sample)||next.Sample.Advance!=0||
       found.Advance!=0||!plan.First.Matches(found)))continue;
    ClockCheck(cancel);
    p.Call("ACCEPT5");commit=true;p.Hold();
    if(stopped&&Route.Rod)next.waterStopped=true;
    next.FromReset=true;next.SeedInfo="游戏已自动调时至 "+plan.Start.ToString("HH:mm:ss")+"，最近目标 "+found.Advance.ToString("N0")+" 帧。";
    return next;
   }
   SeedInfo="新起点未通过核对，已回到原读取点。";
  }catch(IOException){ClockCheck(cancel);SeedInfo="未能核对新起点，已回到原读取点。";}
   catch(InvalidDataException){ClockCheck(cancel);SeedInfo="新起点条件变化，已回到原读取点。";}
  finally{
   if(!commit){
    var restored=new Field(p.Call("RETURN5"));p.Hold();
    Pilot.Require(restored.Seed==Field.Seed&&SamePlace(restored)&&restored.IV.SequenceEqual(Field.IV),"恢复原读取点失败，请重新读取。");
   }
  }
  return this;
 }
}
