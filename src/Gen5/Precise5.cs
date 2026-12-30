using System;
using System.Collections.Generic;
using System.Linq;

sealed partial class TimeModel5 {
 // A BW2 Continue can enter a quiet map without the usual extra draw.
 // Read the boot and Continue samples as a pair. Never infer this from a
 // later encounter or the amount of real time spent on the map.
 internal bool ZeroIdle5(Field field,ref bool linked,ref bool ambiguous){
  if(!sequel||field.BootSeed==0||field.LoadedSeed==0)return false;
  bool a=EnterAt(field.BootSeed,false,false)==field.LoadedSeed;
  bool b=EnterAt(field.BootSeed,true,false)==field.LoadedSeed;
  if(!a&&!b)return false;
  linked=b&&!a;
  ambiguous=a&&b;
  return true;
 }
 internal bool TryFieldEntry5(ulong seed,bool linked,bool ambiguous,int drift,bool zero,out ulong entry){
  if(!zero)return TryFirstEntry(seed,linked,ambiguous,drift,out entry);
  entry=EnterAt(seed,linked,false);
  return !ambiguous||entry==EnterAt(seed,!linked,false);
 }
}

sealed partial class Hunt {
  void StarterTiming5(Target goal,int offset,ref int n,ref int phase){
   if(Route==null||!Route.Starter||Route.Kind!="GIFT"||!p.Fast||Field.Ver<22||
      Field.LiveMap!=427||Field.Count!=0||BirdSlot!=0||!Model||offset<0||offset>64||
      Script!=Route.InputFor(p.Code)||goal.Advance<1||goal.Start!=Gen5.Jump(Field.Seed,goal.Advance))return;
   Check();
   var ticket=p.Call("PRECISION5 START "+(goal.Advance+offset)+" "+Field.ID.ToString("X8")).Split(' ');
   Check();
   int point,delay;
   if(ticket.Length!=3||ticket[0]!="WINDOW"||!int.TryParse(ticket[1],out point)||
      !int.TryParse(ticket[2],out delay)||point<0||point>goal.Advance+offset||delay<0||delay>=1300)return;
   n=point;phase=delay;
  }
 // Used only before any target has been selected. Estimate just the gate
 // and still require a live calibration encounter before predicting rows.
 int NextBite5(int first,Mon lead,bool quiet=false){
  int fallback=quiet?-1:first;
  if(lead==null||lead.Ability==21||lead.Ability==60||Route==null||!Route.Rod||
     Script!=global::Route.AutoCast||Route.Name.Contains("波纹"))return fallback;
  string rtc=p.Call("RTC");
  int month;
  if(rtc.Length!=12||!int.TryParse(rtc.Substring(2,2),out month))return fallback;
  var tables=WildArea.ActiveMonths(p.Code,Field,month).Select(m=>WildArea.Read(p.Code,Field.LiveMap,m,5)).ToArray();
  if(tables.Length==0||tables.Any(x=>x==null||x.Rate!=tables[0].Rate))return fallback;
  var a=tables[0];
  if(a.Rate<=0)return fallback;
  // On a static shore the previous miss proves which parity is reachable.
  // Never skip a real bite. Each intermediate dry cast still has to preserve
  // the entire IV stream before its following draw can be used.
  if(quiet&&a.Percent(Gen5.Jump(Field.Seed,first))<=a.Rate)return fallback;
  ulong gate=Gen5.Jump(Field.Seed,first+2);
  for(int j=0;first+j<=3000000;j+=quiet?2:1){
   if((j&1023)==0)Check();
   if(a.Percent(gate)<=a.Rate)return first+j;
   gate=quiet?Gen5.Next(Gen5.Next(gate)):Gen5.Next(gate);
  }
  return fallback;
 }
 Target TryDryChain5(Target goal){
  if(Area==null||Area.Kind!=5||LeaderAbility==21||LeaderAbility==60||goal.WildBase!=4)return null;
  bool success=false;
  try{
   int last=goal.Advance;
   // First fill an exact gap with consecutive, verified empty casts.
   // If the last cast would bite, look for an earlier safe input which
   // shifts the NPC cadence. Skip an entire interval the game jumped.
   int cursor=Math.Max(0,last-48),back=2;
   bool chain=true;
   while(chain||cursor<last-2){
    Check();
    int start=chain?last-back:cursor++;
    if(chain&&(back>8||start<0)){chain=false;continue;}
    if(Area.Percent(Gen5.Jump(Field.Seed,start+goal.WildBase-2))<=Area.Rate){
     if(chain)chain=false;
     continue;
    }
    int casts=chain?back/2:1;
    if(chain)back+=2;
    var path=p.Call("PRECISION5 ROD "+last+" "+start+" "+goal.Start.ToString("X16")+" "+Field.ID.ToString("X8")+" "+casts);
    if(!chain&&path.StartsWith("NEXT ")){
     int after;
     if(Int32.TryParse(path.Substring(5),out after)&&after>start)cursor=after;
    }
    if(path=="STATIC")break;
    Check();
    if(!path.StartsWith("BRANCH "))continue;
    Report("抛竿时机已校正，正在核对原目标。");
    foreach(int phase in new[]{0,4,10}){
     Check();Target actual;
     try{actual=Probe(goal.Advance,phase);}
     catch(SkippedFrameException){break;}
     catch(NoEncounterException){continue;}
     Check();
     if(!goal.Matches(actual)||actual.Start!=goal.Start||actual.Advance!=goal.Advance)break;
     actual.Note="已在第 "+start+" 帧附近按实测空竿数量调整，核对了原目标的种类、PID、闪光和六项个体值。";
     success=true;
     return actual;
    }
   }
   return null;
  }finally{if(!success&&p.Live&&p.Responsive)p.Call("CLEAR_BRANCH");}
 }
 Target TryShoreTurns5(Target goal){
  // Consider Surf only after ordinary inputs have skipped this exact
  // fishing gate. The branch is discarded unless the game returns to
  // the original tile and actually generates the selected individual.
  if(!p.Fast||Area==null||Area.BW||Area.Kind!=5||Field.Ver<22||Field.Count<=0||
     Field.RippleDirection!=null||AdvanceStyle!=1||BirdSlot!=0||goal.WildBase!=4||
     !Route.Rod||Script!=global::Route.AutoCast||LeaderAbility==21||LeaderAbility==60||
     goal.Advance<8||goal.Phase!=0||goal.Start!=Gen5.Jump(Field.Seed,goal.Advance))return null;
  Check();
  var team=p.Call("PARTY5").Split(' ');
  if(team.Length!=Field.Count||!team.Select(Mon.Parse).Any(x=>x!=null&&x.CanSurf5))return null;
  int begin=Math.Max(0,goal.Advance-64);
  var mask=new string(Enumerable.Range(begin,goal.Advance-begin)
    .Select(j=>Area.Percent(Gen5.Jump(Field.Seed,j+2))>Area.Rate?'1':'0').ToArray());
  bool success=false;
  try{
   Check();Report("抛竿时机被跳过，正在尝试从岸边转身后回到原位。");
   string path=p.Call("PRECISION5 SHORE "+goal.Advance+" "+begin+" "+goal.Start.ToString("X16")+
      " "+Field.ID.ToString("X8")+" "+mask);
   Check();
   if(!path.StartsWith("BRANCH "))return null;
   Target got;
   try{got=Probe(goal.Advance,0);}
   catch(SkippedFrameException){return null;}
   catch(NoEncounterException ex){if(!ex.MissedBite)throw;return null;}
   Check();
   if(got.Advance!=goal.Advance||got.Start!=goal.Start||!goal.Matches(got))return null;
   got.Note="已返回原岸边，在选定帧抛竿。种类、PID、等级、闪光和六项个体值均一致。";
   success=true;
   return got;
  }finally{if(!success&&p.Live&&p.Responsive)p.Call("CLEAR_BRANCH");}
 }
 Target RetryMeasuredTurns5(Target goal){
  bool success=false;
  try{
   string identity=goal.Start.ToString("X16")+" "+Field.ID.ToString("X8");
   for(int path=1;path<=8;path++){
    Check();
    if(path==1)Report(Route.Rod?"水边跳帧，正从快照调整原目标的抛竿时机。":"附近人物跳帧，正从快照调整转身时机。");
    var branch=p.Call("PRECISION5 "+goal.Advance+" "+path+" "+identity);
    Check();
    if(branch=="SLOW")break;
    if(!branch.StartsWith("BRANCH "))continue;
    Target actual;
    try{actual=Probe(goal.Advance,0);}
    catch(SkippedFrameException){continue;}
    catch(NoEncounterException ex){if(Route.Rod&&!ex.MissedBite)throw;continue;}
    Check();
    if(!goal.Matches(actual)||actual.Start!=goal.Start||actual.Advance!=goal.Advance)continue;
    actual.Note="已从第 "+branch.Split(' ')[1]+" 帧附近恢复，核对了原目标的 PID、六项个体值和闪光。";
    success=true;
    return actual;
   }
   return null;
  }finally{if(!success&&p.Live&&p.Responsive)p.Call("CLEAR_BRANCH");}
 }
 // An idle field and a fixed individual are two different constraints.
 // A standard gift or encounter on a quiet map can still have an exact
 // first draw at Continue. Only use a model matched to an actual pickup.
 internal bool CanBootBox5 {get{
#if GEN345
  return BoxMode&&p.Fast&&Route!=null&&Route.Starter&&Field.Count==0&&
    Script==Route.InputFor(p.Code)&&Field.LiveMap==391;
#else
  return false;
#endif
 }}
 internal bool StaticClock5 {get{return !Wild&&!EggMode&&!RoamList&&!InStorm&&(!BoxMode||CanBootBox5)&&
    Model&&Cal>=0&&Route!=null&&!Route.Fixed&&!Route.Locked&&!Route.Guaranteed&&!Route.Ordinary&&
    (Route.Kind=="FOE"||Route.Kind=="GIFT")&&Field!=null&&Field.LoadedSeed!=0&&Field.BootSeed!=0;}}
 List<ClockChoice> FirstFixed5(Filter filter,DateTime now,Func<bool> cancel,IEnumerable<int> keys){
  var options=new List<ClockChoice>();
  if(!StaticClock5||filter.From>0||Sample==null||Sample.P==null||!PossibleClockTarget(filter))return options;
  var copy=Field.ForClock();
  bool battle=Route.Kind=="FOE",sequel=Field.Ver>=22;
  var hour=now.Date.AddHours(now.Hour);
  using(var model=new TimeModel5(p.Code)){
   int min=Int32.MaxValue;bool linked=false,ambiguous=false;
   // Choose only a measured branch, with no assumed extra draw at startup.
   for(int branch=0;branch<=(sequel?1:0);branch++){
    ulong candidate=model.EnterAt(Field.BootSeed,branch!=0,false);
    for(int drift=0;drift<=128;drift++,candidate=Gen5.Next(candidate)){
     if(candidate!=Field.LoadedSeed)continue;
     if(drift<min){min=drift;linked=branch!=0;ambiguous=false;}
     else if(drift==min)ambiguous=true;
     break;
    }
   }
   if(min==Int32.MaxValue)return options;
   int idle=0;
   ulong t=Field.LoadedSeed;
   // Turns and steps since Continue are not repeated after saving here.
   if(!WorkingField5){
    while(t!=Field.Seed&&idle<128){t=Gen5.Next(t);idle++;}
    if(t!=Field.Seed)return options;
   }else if(sequel&&min>0)min--;
   var found=new HashSet<uint>();
   foreach(int buttons in keys){
    for(int sec=0;sec<3540;sec++){
     if((sec&63)==0){ClockCheck(cancel);Gauge("第 "+ClockGroup+" 组 · 反查定点起始时刻",sec,3540);}
     var when=hour.AddSeconds(sec);
     ulong seed=model.Seed(when,buttons);
     ulong before=model.EnterAt(seed,linked,false);
     if(ambiguous&&before!=model.EnterAt(seed,!linked,false))continue;
     ulong entry=Gen5.Jump(before,min+idle);
     ulong origin=Gen5.Jump(entry,Cal);
     if(filter.Flash!=0){
      bool possible=false;
      ulong check=origin;
      for(int n=0;n<(battle&&Field.Charm?3:1);n++){
       check=Gen5.Next(check);
       if(Gen5.X(Gen5.Make((uint)(check>>32),Field.ID,battle),Field.ID)<8){possible=true;break;}
      }
      if(!possible)continue;
     }
     var iv=model.IVs(seed,Field.ClockIndex);
     if(!filter.AcceptIV(iv))continue;
     copy.Seed=entry;copy.IV=iv;
     var row=new Target{P=Predict(copy,Sample.P,origin,battle),Id=Field.ID,Start=entry,
       Advance=0,Offset=Cal,Script=Script,Kind=Route.Kind};
     if(!filter.Allow(row)||!found.Add(row.P.Pid))continue;
     options.Add(new ClockChoice{Entry=entry,IV=iv,Start=when,Seed=seed,Buttons=buttons,First=row,Preview=row,Cost=0});
     if(options.Count>=16)break;
    }
    if(options.Count>=16)break;
   }
  }
  return options.OrderBy(p=>Math.Abs((p.Start-now).TotalSeconds)).ToList();
 }
}

