using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Drawing;

partial class Pilot {
 public bool FreshForSearch;
}
sealed partial class Hunt {
 internal int AdvanceStyle,BirdSlot;
 internal Func<bool> PermitRestart;
 internal string SeedInfo;
 internal bool FromReset;
 internal int LastHit=-1;
 readonly Target[] heldBattles=new Target[3];
 int latest;
 internal string SearchStep="";
 internal bool BirdStill;
 internal string AdvanceHint;
 internal static int BirdPosition(Mon[] team){
  if(team.Length<2||team.Length>6)return 0;
  int first=0,prior=0;
  for(int j=0;j<team.Length;j++){
   var m=team[j];
   if(m==null||m.Species!=441||m.Egg||!m.HasChatter)continue;
   if(first==0)first=j+1;
   else if(prior==j)return prior;
   prior=j+1;
  }
  return first;
 }
#if GEN345
 internal static bool AcceptsBirds(Route r,string input){
  return r!=null&&!r.Disabled&&!r.Starter&&!r.Fixed&&r.Kind!="ROAM"&&r.Kind!="ID"&&
    (r.Scent||r.Rod||r.Named||r.Kind=="EGG"||r.Surf||r.Name=="桥上鸟影"||(!String.IsNullOrEmpty(input)&&input.StartsWith("left:")));
 }
 int RequireChatot(){
  if(Field.Count<2||Field.Count>6)throw new NoAdvanceException("已选「聒噪鸟推进」。队伍至少需要两只宝可梦，请补齐队伍或改选「读内存推进」。");
  int slot;
  try{
   var team=ReadParty5();
   slot=BirdPosition(team);
   if(slot==0){
    if(team.Any(x=>x!=null&&x.Species==441&&!x.Egg))throw new NoAdvanceException("队伍里的聒噪鸟不会「喋喋不休」。请先学会招式或改选「读内存推进」。");
    throw new NoAdvanceException("队伍里没有聒噪鸟。请带上录过音的聒噪鸟，或改选「读内存推进」。");
   }
  }catch(InvalidDataException){throw new NoAdvanceException("没能读全队伍，请关闭菜单并站稳后重新读取。");}
  if(p.Call("RECORDED5")!="YES")throw new NoAdvanceException("聒噪鸟还没录音。请先用「喋喋不休」录音，或改选「读内存推进」。");
  return slot;
 }
#endif
 void ChooseAdvance(){
  BirdSlot=0;BirdStill=false;AdvanceHint=null;
#if GEN345
  if(AdvanceStyle!=2||!AcceptsBirds(Route,Script))return;
  int selected=RequireChatot();
  bool still=p.Call("MOTION")=="STILL";
  Pilot.Require(p.Call("BIRDS "+selected+" "+(still?1:0)+" STRICT")=="OK","未能开启聒噪鸟推进，请重新读取。");
  BirdSlot=selected;BirdStill=still;
  AdvanceHint="聒噪鸟推进 · 使用队伍第 "+selected+" 位，末段按现场校准。";
  Report(AdvanceHint);
#else
  if(AdvanceStyle==1||Field.Count<2||Field.Count>6||Route.Starter||Route.Fixed||Route.Kind=="ROAM"||Route.Kind=="ID"||
    !(Route.Scent||Route.Rod||Route.Named||Route.Kind=="EGG"||Script.StartsWith("left:")))return;
  try{
   string[] parts=p.Call("PARTY5").Split(' ');
   if(parts.Length!=Field.Count)return;
   int slot=BirdPosition(parts.Select(x=>Mon.Parse(x)).ToArray());
   if(slot==0){
    if(AdvanceStyle==2)AdvanceHint="未找到会「喋喋不休」的聒噪鸟，按场景推进。";
    return;
   }
   if(p.Call("RECORDED5")!="YES"){
    AdvanceHint="聒噪鸟还没录音，已跳过。可用「喋喋不休」录音后重读。";
    Report(AdvanceHint);return;
   }
   bool frozen=p.Call("MOTION")=="STILL";
   if(!frozen&&AdvanceStyle==0)return;
   p.Call("BIRDS "+slot+" "+(frozen?1:0));
   BirdSlot=slot;BirdStill=frozen;
   AdvanceHint="使用第 "+BirdSlot+" 位的聒噪鸟，按实际乱数推进。";
   Report(AdvanceHint);
  }catch(InvalidDataException){BirdSlot=0;}
#endif
 }

 // A live reset gives us a cartridge-specific starting state. Screen its
 // nearby PID stream first, then load Continue and check MT, map and outcome.
 int Nearest(ulong s,Filter f,int max,int margin){
  for(int i=0;i<=max+margin;i++,s=Gen5.Next(s)){
   uint raw=(uint)(Gen5.Next(s)>>32);
   uint pid=Route.Kind=="EGG"?(Field.Ver<22?Gen5.Scale(raw,uint.MaxValue):raw):
     Route.Kind=="ROAM"?raw:Gen5.Make(raw,Field.ID,Route.Kind=="FOE");
   int x=Gen5.X(pid,Field.ID);
   if(x<8&&(f.Flash!=2||x==0)&&(f.Flash!=3||x!=0)&&i>=f.From)return i;
  }
  return int.MaxValue;
 }
 bool SamePlace(Field b){
  return Field.ID==b.ID&&Field.Count==b.Count&&Field.Ver==b.Ver&&Field.Lang==b.Lang&&
   Field.LiveMap==b.LiveMap&&Field.LiveX==b.LiveX&&Field.LiveY==b.LiveY;
 }
 internal bool CanTryWildSeed{
  get{return
#if GEN345
    RippleModel5||
#endif
    WildList&&WorkingField5||WildList&&p.FreshForSearch&&!p.NewGame&&Field.LiveMap>0&&Field.LiveMap==Field.Map&&
    Field.LiveX==Field.X&&Field.LiveY==Field.Y&&Field.RippleDirection==null;}
 }
 // Before Continue, a boot has not revealed its IV stream or its exact
 // overworld entry frame yet. Only use it to shortlist matching slots.
 int WildBoot(ulong seed,Filter f,int range){
  int first=Math.Max(3,Cal+f.From);
  int limit=range+Math.Max(Cal,24)+384;
  var basic=f.Copy();basic.Low=new int[6];basic.High=Enumerable.Repeat(31,6).ToArray();
  basic.MinPower=30;basic.MaxPower=70;basic.Type=-1;basic.From=0;basic.To=limit;
  ulong stream=Gen5.Jump(seed,first-3);
  for(int i=first;i<=limit;i++,stream=Gen5.Next(stream))
   if(Forecast(Area,stream,0,i,Cal,basic)!=null)return i;
  return int.MaxValue;
 }
 public Hunt PreferSeed(Filter f,bool enable,List<Target> records,Func<bool> cancel){
  SeedInfo=null;
  SearchStep="";
  if(EggMode)return this;
  if(!enable||f.Flash==0||p.NewGame||Route.Kind=="ID"||Route.Fixed||Route.Locked||Route.Guaranteed||Route.Ordinary||
     Cal<0||Route.Kind=="TRADE"||Route.Kind=="GGEGG"||Field.RippleDirection!=null)return this;
  if(!p.FreshForSearch||Field.LiveMap<=0||Field.LiveMap!=Field.Map||Field.LiveX!=Field.X||Field.LiveY!=Field.Y){
   SeedInfo="保留现场，使用原读取点推进。";return this;
  }
  int range=Math.Min(f.To,BoxMode?128:3072);
  if(f.From>range||range<1)return this;
  if(f.Allow(Sample))return this;
  if(Wild&&!WildList)return this;
  if(SupportsAutoClock&&p.Call("CAN_CLOCK5")=="YES")return SeekClock(f,range,cancel);
  var existing=WildList?WildRows(f,f.From,range).FirstOrDefault():null;
  int current=WildList?(existing==null?int.MaxValue:existing.Advance):Nearest(TriggerSeed,f,range,Math.Max(24,Cal));
  // Avoid a fresh boot when nearby NPCs can reach the first draw
  // faster than loading, calibrating and verifying another start.
  int keep=Route.Scent&&BirdSlot==0?1536:640;
  if(current<=Math.Max(keep,f.From+96)&&!Still){
   SeedInfo="当前起点已有近程目标。";return this;
  }
  if(current!=int.MaxValue&&!Still)range=Math.Min(range,current-64);
  if(range<f.From)return this;
  bool commit=false;
  if(PermitRestart!=null&&!PermitRestart()){
   SeedInfo="已沿用当前读取点。";return this;
  }
  Check();if(cancel())throw new OperationCanceledException();
  SeedInfo="未找到合适的近程 Seed，已回到原读取点。";
  p.Call("KEEP5");
  try{
   // Keep two distinct real boots. Limit only the startup overhead, never
   // truncate the original user-selected search range or number of encounters.
   var choices=new SortedDictionary<int,int>();
   var budget=System.Diagnostics.Stopwatch.StartNew();
   for(int i=1;i==1||budget.ElapsedMilliseconds<(p.Fast?10000:15500);i++){
    Check();if(cancel())throw new OperationCanceledException();
    Report("反查近程 Seed · 第 "+i+" 次启动");
    ulong s=Convert.ToUInt64(p.Call("RESET5"),16);
    int near=WildList?WildBoot(s,f,range):Nearest(s,f,range,Math.Max(Cal,24)+384);
    if(near==int.MaxValue||near<f.From+Cal||choices.ContainsKey(near))continue;
    int slot=choices.Count+1;
    if(choices.Count==2){
     var far=choices.Last();if(near>=far.Key)continue;
     choices.Remove(far.Key);slot=far.Value;
    }
    p.Call("STORE5 "+slot);choices.Add(near,slot);
    if(near<=f.From+440)break;
   }
   int bootIndex=0;
   foreach(var boot in choices){
    Check();if(cancel())throw new OperationCanceledException();
    p.Call("PICK5 "+boot.Value);
    Report("正在核对读档位置和实际遇敌条件");
    var back=new Field(p.Call("OPEN5"));
    if(!SamePlace(back))continue;
    var alt=new Hunt(p){Report=Report,PermitRestart=PermitRestart,AdvanceStyle=AdvanceStyle,SearchStep="读档 "+(++bootIndex)+"/"+choices.Count+" · "};
    if(cancel())throw new OperationCanceledException();
    alt.Capture(Route,Route.InputFor(p.Code));
    if(!SamePlace(alt.Field)||alt.Route.Key!=Route.Key||alt.Script!=Script||alt.Cal<0)break;
    if(cancel())throw new OperationCanceledException();
    var list=new List<Target>();
    if(Wild){
     if(!alt.WildList||alt.Area.Kind!=Area.Kind||alt.Area.Season!=Area.Season||
        !alt.WildRows(f,f.From,range).Any())continue;
    }else if(alt.Model){
     var options=alt.RoamList?alt.RoamTargets(f.From,range,f.Flash):alt.Predictions(f.From,range);
     if(!options.Any(f.Allow))continue;
    }else{
     if(alt.Still||alt.Nearest(alt.TriggerSeed,f,range,Math.Max(24,alt.Cal))==int.MaxValue)continue;
     alt.Found=t=>list.Add(t);alt.Enough=f.Allow;
     alt.Explore(f.From,range,true);
     if(!list.Any(f.Allow))continue;
    }
    Check();if(cancel())throw new OperationCanceledException();
    p.Call("ACCEPT5");p.Hold();commit=true;
    alt.SearchStep="";records.AddRange(list);alt.SeedInfo="已找到更近的起点，请选择目标。原存档未改动。";alt.FromReset=true;
    return alt;
   }
  }catch(IOException){if(cancel()||Stopped)throw new OperationCanceledException();}
   catch(InvalidDataException){if(cancel()||Stopped)throw new OperationCanceledException();}
  finally{
   if(!commit){
    var restored=new Field(p.Call("RETURN5"));p.Hold();
    Pilot.Require(restored.Seed==Field.Seed&&SamePlace(restored),"无法核对原读取点，请重新读取。");
   }
  }
  return this;
 }
 void KeepBattle(Target t){
  LastHit=Math.Max(LastHit,t.Advance);
  if(t==Sample||t.Kind!="FOE"||Model)return;
  try{
   int k=latest++%heldBattles.Length;
   heldBattles[k]=null;p.Call("KEEPHIT "+k);heldBattles[k]=t;
  }catch(IOException){Check();}
 }
 Target UseBattle(Target t){
  if(t.Kind!="FOE")return null;
  int k=Array.FindIndex(heldBattles,x=>x!=null&&x.Advance==t.Advance&&x.Phase==t.Phase&&x.Start==t.Start);
  if(k<0)return null;
  var heldBattle=heldBattles[k];
  if(t.Side==1&&heldBattle.Other==null)return null;
  var cached=t.Side==1?heldBattle.Reverse():heldBattle;
  if(!t.Matches(cached))return null;
  bool hit=false;
  try{
   Check();var raw=p.Call("USEHIT "+k).Split(' ');
   var actual=Target.Read(Field,"FOE",Script,t.Advance,t.Phase,t.Start.ToString("X16")+" "+t.Frames+" "+raw[0]+" 0 "+raw[1],Route);
   if(t.Side==1)actual=actual.Reverse();
   Check();
   if(!t.Matches(actual))return null;
   actual.Note="已恢复验证过的遇敌画面，并核对实际个体。";
   hit=true;return actual;
  }catch(IOException){Check();return null;}
   catch(InvalidDataException){Check();return null;}
   finally{if(!hit)Back();}
 }
}
partial class Window {
 bool preferSeeds=true;
 int advanceStyle;
 bool CanContinueWild{get{return page==0&&ready&&h!=null&&!h.Model&&!h.Still&&h.LastHit>=0&&p.Held;}}
 void ContinueWild(){
  if(!CanContinueWild||busy)return;
  var f=Criteria().Copy();int after=Math.Max(h.LastHit+1,f.From);
  if(after>f.To){Note("已到搜索上限，可提高最大推进后继续。");return;}
  var extra=new List<Target>();
  var seen=new HashSet<uint>(actuals.Where(f.Allow).Select(t=>t.P.Pid));
  h.Found=t=>{if(!seen.Contains(t.P.Pid))extra.Add(t);};h.Enough=t=>!seen.Contains(t.P.Pid)&&f.Allow(t);
  Work("继续寻找下一只",()=>{
   h.Begin();
   try{h.Explore(after,f.To,f.Flash!=0);}
   catch(OperationCanceledException){if(!stopRequested||!p.Held)throw;}
  },()=>{
   actuals.AddRange(extra);ShowRows(f);
   Note(stopRequested?"已停止，前面的结果仍可选择。":extra.Any(f.Allow)?"已追加新目标，之前的选择也保留。":"本次范围未找到其他目标。");
  },true);
 }
}

