#if GEN345
using System;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Collections.Generic;

sealed partial class TimeModel5 {
 internal ulong NextEggSeed(ulong seed){
  IVs(seed,15);
  ulong next=0;
  for(int j=15;j<17;j++){
   uint u=(state[j]&0x80000000u)|(state[j+1]&0x7fffffffu);
   next=(next<<32)|Breeding.Whole(state[j+397]^(u>>1)^((u&1)!=0?0x9908b0dfu:0));
  }
  return next;
 }
}
sealed partial class Hunt {
 // A just-generated egg, walked party or previous pickup isn't in the
 // original frame-zero cartridge. Only make a private save when executing
 // an explicitly chosen time, never while computing or browsing the table.
 internal bool NeedsEggSave {get{return MadeEgg||!p.FreshForSearch||
    Field.Map!=Field.LiveMap||Field.X!=Field.LiveX||Field.Y!=Field.LiveY;}}
 NearPage EggClocks(Filter rule,Func<bool> cancel,bool prefer){
  Stopped=false;ClockCheck(cancel);
  Pilot.Require(p.Held&&EggMode&&Field!=null&&Sample!=null&&rule.From>=0&&rule.From<=rule.To&&rule.To<=3000000,
    "请先读取培育屋位置，再检查搜索范围。");
  var f=KeepRule(rule);
  var page=new NearPage{Source=this,Anchor=Field,Rule=f,Preferred=prefer};
  if(!EggClockAvailable){page.Notice="当前内核不能自动调时，沿用原读取点。";return prefer?null:page;}
  if(!EggPossible(f)){page.Notice="未搜索到";return prefer?null:page;}
  if(!FutureEgg&&f.From==0&&f.Allow(Sample)){
   if(prefer)return null;
   page.Rows.Add(Sample);return page;
  }
  DateTime now;
  if(!DateTime.TryParseExact("20"+nearRtc,"yyyyMMddHHmmss",CultureInfo.InvariantCulture,DateTimeStyles.None,out now)||
       now.Year<2000||now.Year>2099){
   page.Notice="没有读到游戏时钟，请重新读取。";return prefer?null:page;
  }
  var hour=now.Date.AddHours(now.Hour);
  // When stationary, a fresh clock can produce a first-input hit even
  // without a Chatot. Do not advertise hypothetical idle frames.
  if(Still&&f.From>0){page.Notice="这里原地不会推进。请允许从第 0 帧反查，或选择聒噪鸟推进。";return prefer?null:page;}
  var seen=new HashSet<uint>();
  bool temporary=NeedsEggSave;
  var wishes=new List<ClockChoice>();
  using(var model=new TimeModel5(p.Code)){
   bool linked=false;
   bool idle=true;
   bool ambiguous=false;
   if(breed.Sequel){
    // After a normal field save the load on Route 3 can be one draw
    // earlier than the initial visit. Account for this separately from
    // Memory Link rather than silently offsetting the selected PID.
    ulong cold=model.EnterAt(Field.BootSeed,false,false);
    ulong warm=model.EnterAt(Field.BootSeed,true,false);
    bool a=Field.LoadedSeed==cold||Field.LoadedSeed==Gen5.Next(cold);
    bool b=Field.LoadedSeed==warm||Field.LoadedSeed==Gen5.Next(warm);
    linked=b&&!a;
    ambiguous=a==b;
    idle=!temporary&&Field.LoadedSeed==Gen5.Next(linked?warm:cold);
   }
   int index=breed.Sequel?2:624;
   // Search immediate, then a short measured advance when an input
   // method can actually reach it. The original search remains available.
   var bands=new List<int[]>();
   if(f.From==0)bands.Add(new[]{0,0});
   if(!Still&&f.To>0){
    int from=Math.Max(f.From,BirdStill?4:1);
    int top=Math.Min(f.To,prefer?3072:3000000);
    if(from<=top)bands.Add(new[]{from,Math.Min(top,from+63)});
    if(from+64<=top)bands.Add(new[]{from+64,Math.Min(top,from+3071)});
   }
   foreach(var band in bands){
    int group=0;
    foreach(int buttons in TimeModel5.Combinations()){
     ClockCheck(cancel);group++;
     if(band[1]>0&&group>1)break;
     string phase="反查领蛋时间 · 第 "+group+" 组";
     for(int sec=0;sec<3540;sec++){
      if((sec&63)==0){ClockCheck(cancel);Gauge(phase,sec,3540);}
      DateTime when=hour.AddSeconds(sec);
      ulong seed=model.Seed(when,buttons);
      ulong entry=model.EnterAt(seed,linked,idle);
      if(ambiguous&&model.EnterAt(seed,!linked,idle)!=entry)continue;
      int[] mt=null;
      ulong at=Gen5.Jump(entry,band[0]);
      for(int j=band[0];j<=band[1];j++,at=Gen5.Next(at)){
       if((j&511)==0&&j>band[0])ClockCheck(cancel);
       if(f.Flash!=0&&!breed.Shiny(Sample.P,Gen5.Jump(at,Cal),Field.ID))continue;
       if(!breed.Sequel&&mt==null)mt=model.IVs(seed,7);
       var target=EggAt(at,j,mt,f);
       if(target==null||!seen.Add(target.P.Pid))continue;
       target.Note="启动时间 "+when.ToString("yyyy-MM-dd HH:mm:ss")+" · 已按双亲和本颗蛋计算。";
       wishes.Add(new ClockChoice{Entry=entry,Seed=seed,Buttons=buttons,Cost=j,Preview=target,
         First=j==0?target:null,IV=model.IVs(seed,index),Start=when});
       break;
      }
      if(wishes.Count>=32)break;
     }
     if(wishes.Count>=12||wishes.Count>=3&&group>=16)break;
    }
    if(wishes.Count>0)break;
   }
  }
  ClockCheck(cancel);
  foreach(var plan in wishes.OrderBy(v=>v.Cost).ThenBy(v=>Math.Abs((v.Start-now).TotalSeconds))){
   page.Choices.Add(plan.Preview,plan);page.Rows.Add(plan.Preview);
  }
  if(page.Rows.Count==0){page.Notice="未搜索到";if(prefer)return null;}
  return page;
 }
 NearResult ArmEggClock(NearPage page,Target selected,ClockChoice plan,Func<bool> cancel){
  Pilot.Require(EggClockAvailable&&plan.Preview==selected&&selected.Kind=="EGG"&&plan.Cost==selected.Advance,
    "目标蛋或启动时间已改变，请重新选择。");
  Begin();ClockCheck(cancel);
  bool kept=false,committed=false;
  try{
   p.Call("KEEP5");kept=true;
   var party=NurseryParty();
   ClockCheck(cancel);
   Pilot.Require(p.Call("CAN_CLOCK5")=="YES","当前模拟器不支持自动调时。");
   string key=plan.Seed.ToString("X16");
   string args=plan.Start.ToString("yyyyMMddHHmmss",CultureInfo.InvariantCulture)+" "+key+" "+plan.Buttons.ToString(CultureInfo.InvariantCulture);
   string loaded;
   if(NeedsEggSave){
    Report("正在保存工作副本，保留已领的蛋");
    var copy=p.SaveAndRead();ClockCheck(cancel);
    Report("正在从最新工作副本启动 · "+plan.Start.ToString("HH:mm:ss"));
    loaded=p.WithNurseryBoot(copy,()=>p.Call("NURSERY BOOT "+args),()=>ClockCheck(cancel));
   }else{
    Report("正在核对领蛋时间 · "+plan.Start.ToString("HH:mm:ss"));
    loaded=p.Call("TIME5 "+args);
   }
   ClockCheck(cancel);
   Pilot.Require(loaded.StartsWith(key+" ",StringComparison.Ordinal),"启动种子与选择的时间不符，已保留原目标。");
   var entry=new Field(loaded.Substring(17));
   Pilot.Require(SamePlace(entry)&&SameNursery(Field,entry)&&entry.IV.SequenceEqual(plan.IV),
     "重启后的待领蛋、队伍或双亲发生变化，已回到反查前。");
   var restored=NurseryParty();
   Pilot.Require(party.Length==restored.Length&&party.Select((x,i)=>SameEgg(x,restored[i],false)).All(x=>x),
     "重新读档后的队伍和原位置不一致，已回退。");
   var next=new Hunt(p){Report=Report,AdvanceStyle=AdvanceStyle,AutoBreed=AutoBreed,NoNurseryWalk=true,
     PermitRestart=PermitRestart,SearchGauge=SearchGauge,CancelClock=cancel};
   next.Capture(Route,Script);ClockCheck(cancel);
   Pilot.Require(SamePlace(next.Field)&&SameNursery(Field,next.Field)&&next.Field.IV.SequenceEqual(plan.IV)&&
    next.BirdSlot==BirdSlot,"刷新后待领蛋或双亲已变化，已保留原目标。");
   Target actual=next.LocateSelected(selected,page.Rule,false,cancel);
   Pilot.Require(actual!=null&&selected.Matches(actual)&&page.Rule.Allow(actual),
    "游戏读档后的领蛋帧与选定个体不符。已恢复现场，没有改刷其他蛋。");
   next.FromReset=true;next.SeedInfo="已核对目标蛋和工作副本。";next.NoNurseryWalk=false;next.CancelClock=null;
   ClockCheck(cancel);
   Pilot.Require(p.Call("ACCEPT5")=="OK","未能保留本次起点。");
   committed=true;p.Hold();
   return new NearResult{Position=next,First=actual,Tries=1,ImmediateOnly=actual.Advance==0};
  }finally{
   if(kept&&!committed){
    try{
     var old=new Field(p.Call("RETURN5"));p.Hold();
     Pilot.Require(SameNursery(Field,old)&&SamePlace(old)&&old.Seed==Field.Seed&&old.Index==Field.Index,
       "未能恢复领蛋前的位置。");
    }catch(Exception ex){throw new NearRestoreException(ex);}
   }
  }
 }
}
#endif
