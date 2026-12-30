using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

sealed class RoamMiss:IOException { public RoamMiss(string message):base(message){} }

sealed partial class Hunt {
 readonly Pilot p;
 public Field Field;
 public Target Sample;
 public Route Route;
 public string Script,WaterMode;
 public int Cal=-1;
 // Remember the actual inputs which triggered the calibration battle.
 // A replay of the sample must take the same side, even at advance zero.
 string stepProbe;
 static readonly string ReverseSteps="right:12:0;wait:16:0;left:12:0;wait:16:0;"+
   string.Concat(Enumerable.Repeat("right:2:0;wait:26:0;left:2:0;wait:26:0;",18))+"wait:360:0";
 public bool Model,Still;
 ulong? stormSeed;
 ulong TriggerSeed{get{return stormSeed??Field.Seed;}}
 public bool InStorm{get{return stormSeed.HasValue;}}
 public volatile bool Stopped;
 internal Func<bool> CancelClock;
 internal Action<string,int,int> SearchGauge;
 internal Action<int> ScanProgress;
 internal int ClockGroup;
 long lastGauge;
 void Gauge(string text,int done,int total){
  if(SearchGauge==null)return;
  long now=System.Diagnostics.Stopwatch.GetTimestamp();
  if(now-lastGauge<System.Diagnostics.Stopwatch.Frequency/6)return;
  lastGauge=now;SearchGauge(text,done,total);
 }
 void ScanCheck(int pos){
  Check();if(ScanProgress!=null)ScanProgress(pos);
 }
 public Action<string> Report=s=>{};
 public Action<Target> Found=t=>{};
 public Func<Target,bool> Enough=t=>false;
 Breeding breed; public int Trials;
 public bool BoxMode{get{return Field!=null&&Field.Map==391&&Field.Count==0&&(p.Code=="IRBJ"||p.Code=="IRAJ")&&Route.Starter;}}
 public Hunt(Pilot game){p=game;}
 public void Cancel(){Stopped=true;p.Stop();}
 void Check(){if(Stopped||p!=null&&p.UserStopped!=null&&p.UserStopped()||CancelClock!=null&&CancelClock())throw new OperationCanceledException("已停止，保留原目标。");}
 public void Begin(){
  Stopped=false;
  Check();
  if(p.Live)File.Delete(p.PathIn("cancel"));
  Check();
 }
 public void Back(){
  p.Call("BACK");
  p.Hold();
 }
 public static int Offset(Field f,Target t){
  ulong s=t.Start;
  for(int i=0;i<=4096;i++){
   s=Gen5.Next(s);uint r=(uint)(s>>32);
   if(t.Kind=="ID"&&Gen5.Scale(r,uint.MaxValue)==t.Id)return i;
   if(t.P==null)continue;
   uint pid=t.P.Pid;
   if(t.Kind=="EGG"){
    if(f.Ver>=22?((pid^r)&0xfffeffff)==0:Gen5.Scale(r,uint.MaxValue)==pid)return i;
   }else if(t.Kind=="ROAM"?pid==r:Gen5.Make(r,t.Id,t.Kind=="FOE")==pid)return i;
  }
  return -1;
 }
 public static Mon Predict(Field f,Mon template,ulong s,bool wild){
  uint pid=0;
  for(int r=0;r<(wild&&f.Charm?3:1);r++){
   s=Gen5.Next(s);pid=Gen5.Make((uint)(s>>32),f.ID,wild);
   if(Gen5.X(pid,f.ID)<8)break;
  }
  int n=template.Species;
  return new Mon{Pid=pid,Owner=f.ID,Species=n,Level=template.Level,Form=template.Form,Gender=Gen5.Gender(n,pid),Nature=(int)Gen5.Scale((uint)(Gen5.Next(s)>>32),25),
   IV=f.IV,Ability=int.Parse(Gen5.Dex[n][4+((pid>>16)&1)])};
 }
 public Target Probe(int n,int phase,bool confirmedBox=false){
  return ProbeCore(n,phase,confirmedBox,null);
 }
 Target ProbeCore(int n,int phase,bool confirmedBox,Route[] choices){
  Check();Trials++;
  string method=InStorm?"STORM":confirmedBox&&BoxMode?"BOX":Route.Kind;
  var data=
#if GEN345
   ShadowSite5?ShadowTrial5(n,phase):
   RippleSite5?TryRipple5(n,phase):
#endif
   p.Call("TRY "+method+" "+n+" "+phase+" "+WalkTrial5(n,phase));
  var t=Target.Read(Field,Route.Kind,Script,n,phase,data,Route,stormSeed);
  if(Sample==null&&NormalSteps){
   // Only the calibration fight can set the cost of the final step.
   var fields=data.Split(' ');
   stepCalls=fields.Length>6&&fields[6]=="5"?5:4;
   ReadWalkSample5(fields);
  }
  if(Route.Kind=="ID")p.ValidateIntro(t.Id);
  if(InStorm)t.Note+="\r\n推进从暴风雨对话开始计算，已核对游走记录。";
  if(WaterMode!=null)t.Note=WaterMode+"　"+t.Note;
  var actual=choices==null?Route:Route.IdentifyBattle(Field,t,choices);
  if(actual.Key!=Route.Key)t=Target.Read(Field,actual.Kind,Script,n,phase,data,actual);
  actual.Validate(Field,t);
  Route=actual;
  return t;
 }
 // Once a snapshot is taken, rereading it verbatim can return the same
 // mid-update bytes forever. Only use a verified team, never a partial lead.
 Mon[] ReadParty5(){
  for(int i=0;i<4;i++){
   Check();
   string data=p.Call(i==0?"PARTY5":i==1?"PARTY5 VERIFY 2":i==2?"PARTY5 VERIFY 8":"PARTY5 VERIFY 24");
   Check();
   string[] rows=data.Split(' ');
   if(rows.Length!=Field.Count||rows.Any(x=>x.Length!=440))continue;
   try{
    return rows.Select(Mon.Parse).ToArray();
   }catch(InvalidDataException){
    // The flag can be clear while the game is still updating the last block.
   }
  }
  throw new InvalidDataException("队伍数据尚未稳定，请关掉菜单，站稳后重新读取。");
 }
 public void Capture(Route route,string script){
  Begin();Area=null;WildReason=null;missedFixed=null;waterStopped=false;missedRoam.Clear();timings.Clear();stormSeed=null;breed=null;Model=false;Still=false;Cal=-1;Sample=null;Field=null;Trials=0;
  Pilot.Require(!route.Disabled,route.Guide);
  Pilot.Require(route.Kind!="ID"||p.NewGame,"表里 ID 必须从未导入存档的新游戏开始。");
  Pilot.Require(route.Kind!="ROAM"||"AB".Contains(p.Code[2]),"黑白２没有这条游走路线。");
  Pilot.Require(!route.Guaranteed||"DE".Contains(p.Code[2]),"此必闪场景仅适用于黑白２。");
  Script=script;Route=route;WaterMode=null;stepProbe=null;stepCalls=4;
  LastHit=-1;Array.Clear(heldBattles,0,heldBattles.Length);latest=0;FromReset=false;
  string captured=p.Call("SNAP");Field=new Field(captured);
  MadeEgg=false;NurseryMT=null;
#if GEN345
  nearRtc=null;nearWaterStill=false;ResetWave5();shadowKey5=null;shadowAnchor5=null;shadowMisses5=null;
#endif
  try{
   if(route.Kind=="ID")Pilot.Require(Field.ID==0,"ID 已生成，请在最终确认名字前读取。");
   else{
    Pilot.Require(Field.Count<=6&&Field.Ver>=20&&Field.Ver<=23&&Field.Lang>0,"训练家数据尚未就绪。");
    Pilot.Require(Field.Ver-20=="ABDE".IndexOf(p.Code[2])&&Field.Lang==(p.Code[3]=='J'?1:2),"运行版本与文件头不一致。");
   }
   if(route.Rod&&route.Name.Contains("波纹")&&script==global::Route.AutoCast)
    Pilot.Require(Field.RippleDirection!=null,"未找到相邻的水面波纹，请站到波纹旁并面朝波纹。");
#if GEN345
   if(route.Name=="桥上鸟影"){BindShadow5(script);shadowMisses5=new HashSet<int>();}
#endif
   if(route.Surf&&script==route.Input){
    Pilot.Require(Field.LiveMap>0,"请在水面停稳，关闭菜单后重新读取。");
    string dir=Field.RippleDirection;
    WaterMode=dir==null?"普通冲浪":"波纹冲浪 · 向"+(dir=="left"?"左":dir=="right"?"右":dir=="up"?"上":"下");
    // Bind this script to the same snapshot as the resulting targets.
    if(dir!=null)Script=dir+":18:0;wait:480:0";
    Report("已识别"+WaterMode);
   }
   Route[] choices=null;
   if(route.Named){
    choices=global::Route.ForVersion(p.Code);
    var hint=route.BattleHint(p.Code,Field,script,choices);
    if(hint.Key!=route.Key){route=Route=hint;Script=hint.InputFor(p.Code);}
   }
   route.CheckField(p.Code,Field);
   // Read prerequisites before sending the first controller input.
   var missing=new List<string>();
#if GEN345
   if(AdvanceStyle==2&&AcceptsBirds(route,Script)){
    try{RequireChatot();}catch(NoAdvanceException e){missing.Add(e.Message);}
   }
#endif
   Mon leader=null;
   if(route.Scent&&script==route.Input){
    var lead=leader=Field.Count==0?null:ReadParty5()[0];
    if(lead==null||lead.Egg||!lead.SweetScent)missing.Add("队首需要会「甜甜香气」。请调整队伍，关菜单后重新读取。");
    Script="scent";
   }
   if(Wild&&leader==null&&Field.Count>0)leader=ReadParty5()[0];
   if(route.Rod&&script==global::Route.AutoCast){
    try{p.Call("ROD_CHECK");}
    catch(IOException e){if(!e.Message.Contains("钓竿"))throw;missing.Add(e.Message);}
   }
   if(missing.Count!=0)throw new NoAdvanceException(string.Join("\n",missing));
   // At a quiet shore an empty calibration cast cannot be retried by
   // waiting. Arm only the explicitly selected Chatot input, even for
   // the initial calibration. Never switch the user's input silently.
   bool rodBirds=false,quietBank5=false;
#if GEN345
   if(route.Rod&&Script==global::Route.AutoCast&&AdvanceStyle==2){
    ChooseAdvance();rodBirds=BirdSlot>0;
   }
#endif
   if(route.Kind=="EGG")PrepareEgg(captured);
   if(route.Kind=="ROAM"&&Script=="down:30:0;A:2700:14"){
    Report("正在确认出门剧情和暴风雨推进速度");
    string start=p.Call("STORM");
    if(start!="INDOOR")stormSeed=Convert.ToUInt64(start,16);
   }
   Report(WaterMode!=null?WaterMode+" · 正在试跑":route.Rod&&Script==global::Route.AutoCast?"正在抛竿，等待咬钩":"正在试跑并校准，完成后自动回退。");
   try{
    // A retry must consume different measured draws, never the same empty cast.
    int misses=0,skips=0;bool tryGate5=false;int predictedBank5=-1;
    for(int n=0;;n++){
     Check();
     try{Sample=ProbeCore(n,0,false,choices);route=Route;break;}
     catch(NoEncounterException ex){
#if GEN345
      if(ShadowSite5){
       shadowMisses5.Add(n);
       if(++misses>=12||n>=96)throw new NoEncounterException("当前鸟影连续未遇敌，已保留原站位。");
       if(n==0)Report("首次未遇敌，正在原鸟影核对其他时机。");
       continue;
      }
#endif
      if(n==0&&NormalSteps&&(stepProbe==null||stepProbe=="steps")){
       // TRY restores the same starting tile before each input sequence.
       // A narrow grass patch can support one of the two directions only.
       Check();stepProbe=stepProbe==null?"steps":ReverseSteps;n=-1;
       Report(stepProbe=="steps"?"长步没有触发，正在原地附近短步校准":"左侧没有遇敌，正在从原位置向右试走");continue;
      }
      if(!route.Rod||!ex.MissedBite||script!=global::Route.AutoCast)throw;
      ++misses;
      if(misses==1&&!rodBirds&&p.Fast){
       tryGate5=p.Call("MOTION")!="STILL";
       if(!tryGate5)quietBank5=p.Call("PRECISION5 BANK "+Field.ID.ToString("X8"))=="BANK";
      }
      if(n==predictedBank5)throw new NoEncounterException("实际咬钩结果与水域数据不一致。已恢复站位，请检查队首特性和特殊水面。");
      if(misses>=6)throw new NoEncounterException("连续试钓仍未咬钩，已回到原位置。请换一个水格或换时间后重新读取。");
      if(rodBirds&&BirdStill)n+=7;
      else if(quietBank5){
       predictedBank5=NextBite5(n+2,leader,true);
       if(predictedBank5<0)n++;
       else n=predictedBank5-1;
      }
      else if(tryGate5)n=NextBite5(n+1,leader)-1;
      Report(quietBank5?"岸边静止，正在按空竿消耗校准下一次咬钩。":"未咬钩，正在核对下一次抛竿时机。");
     }
     catch(NoAdvanceException){
      if(!route.Rod||n==0||rodBirds)throw;
      throw new NoEncounterException("未咬钩，原地等候时乱数也没有推进。已回退，请换到附近有人走动的水边再读。");
     }
     catch(SkippedFrameException ex){
#if GEN345
      if(ShadowSite5){
       Check();
       if(n<=0||ex.After<=n||ex.After>96||++skips>12)throw new NoEncounterException("当前鸟影没有可试的时机。");
       for(int skip=n;skip<ex.After;skip++)shadowMisses5.Add(skip);
       n=ex.After-1;continue;
      }
#endif
      if(!route.Rod||n==0||ex.After<=n||++skips>12)throw;
      n=(tryGate5?NextBite5(ex.After,leader):ex.After)-1;
     }
    }
   }
   catch(NoEncounterException){
    if(route.Scent)throw new NoEncounterException("甜甜香气未触发战斗，已回退。请确认区域可遇敌、天气允许，并检查队首的招式顺序。");
    if(WaterMode!=null)throw new NoEncounterException(WaterMode+"未遇敌。请检查喷雾和站位，确认可通行后重新读取。");
#if GEN345
    if(Wild&&route.Name.Contains("走动")){
     if(route.Deep)throw new NoEncounterException("走动后没有触发遭遇。请站在深色草丛里，确保可以左右移动，关闭喷雾后再读。");
     throw new NoEncounterException("走动后没有触发遭遇。点「恢复手动」，走到"+(route.Name.Contains("洞穴")?"可遇敌的洞穴地面":"普通草丛里")+"，左右各留两格，关闭喷雾后再读。");
    }
    if(ShadowSite5)throw new NoEncounterException("同一鸟影未触发战斗，可能拾取了羽毛。已回到读取点。");
    if(Wild&&!route.Rod)throw new NoEncounterException(route.Name+"没有触发。请确认现象就在相邻格，面朝它再读。");
#endif
    if(!route.Named)throw;
    if(route.CatalogIndex==35||route.CatalogIndex==36||route.CatalogIndex==43||route.CatalogIndex==44)
     throw new NoEncounterException("未触发"+Gen5.Name(route.Species)+"。站在它正下方一格，轻点 ↑ 转身后再读。");
    throw new NoEncounterException("未触发"+Gen5.Name(route.Species)+"。请确认目标已出现、剧情对话已结束。"+route.Place+" · "+route.Guide);
   }
   Cal=Offset(Field,Sample);
   if(!rodBirds)ChooseAdvance();
   if(Wild){
    int month=0;string clock=p.Call("RTC");
    if(clock.Length==12)int.TryParse(clock.Substring(2,2),out month);
    CalibrateWild(month,leader);
    ReadFieldMotion();
#if GEN345
    nearRtc=clock;
    if(ShadowSite5&&BirdSlot==0&&p.Fast){
     Still=p.Call("MOTION")=="STILL";
     if(Still)Report("鸟影旁原地等候没有消耗乱数，仅列出已试遇的目标。");
    }
    if(RippleSite5)ReadWaveTiming5();
    if(Model&&Route.Rod&&BirdSlot==0&&p.Fast)nearWaterStill=quietBank5||p.Call("MOTION")=="STILL";
#endif
    if(!Model)Report(WildReason);
    return;
   }
   if(!InStorm&&route.Named&&!route.Fixed&&!route.Starter){
    Report("正在检查等候时能否自然推进…");
    Still=BirdSlot==0&&p.Call("MOTION")=="STILL";
    if(Still){
     Sample.Note+=(AdvanceHint??"")+"\r\n这里原地不推进，可查看读档时能命中的个体。";
     if(!route.Model||route.Locked||route.Guaranteed||route.Ordinary||route.Kind=="ROAM")return;
    }
   }
   if(route.Kind=="ROAM"){
    Pilot.Require(Cal>=0&&Cal<=4096,"无法核对游走个体的生成帧，请在小屋门前重新读取。");
    var seed=Gen5.Jump(TriggerSeed,Cal+2);
    Pilot.Require(Sample.P.Nature==Gen5.Scale((uint)(seed>>32),25),"游走性格与预测不符，已回退，请重新读取。");
    Sample.Offset=Cal;Model=true;
#if GEN345
    if(StormClock5)nearRtc=p.Call("RTC");
#endif
    return;
   }
   if(route.Ordinary||route.Guaranteed||route.Kind=="GGEGG"||route.Kind=="TRADE")return;
   if(route.Kind=="ID"){
    Pilot.Require(Gen5.Scale((uint)(Field.Seed>>32),uint.MaxValue)==Sample.Id||Cal>=0,"此处会重新初始化训练家乱数，请移至最终确认处。");
   }
   if(route.Kind=="ID"&&Gen5.Scale((uint)(Field.Seed>>32),uint.MaxValue)==Sample.Id){
    Report("正在核对重新确认主角名字的推进量…");
    var second=Probe(1,0);
    Pilot.Require(second.Id==Gen5.Scale((uint)(Gen5.Next(Field.Seed)>>32),uint.MaxValue),"此处不支持连续确认，请停在主角第一次确认名字时。");
    Model=true;Cal=0;return;
   }
   if(route.Kind=="EGG"){LearnEgg();return;}
   if(route.Model&&Cal>=0&&!Sample.P.Hidden&&Sample.P.Form==0&&Sample.Other==null){
    bool battle=route.Kind=="FOE";
    for(int j=0;j<=(battle&&Field.Charm?2:0)&&j<=Cal;j++){
     if(Predict(Field,Sample.P,Gen5.Jump(Field.Seed,Cal-j),battle).Match(Sample.P)){
      Cal-=j;Model=true;break;
     }
    }
    // Special gifts or shiny-locked encounters can share one ordinary PID.
    // Only extrapolate stable, allowlisted encounters.
    if(battle&&!new[]{144,145,146,377,378,379,380,381,480,481,482,485,486,488,637,638,639,640,646}.Contains(Sample.P.Species))Model=false;
    if(!battle&&!new[]{138,140,142,345,347,408,410,495,498,501,564,566,511,513,515,636}.Contains(Sample.P.Species))Model=false;
   }
   if(!Model)return;
   Sample.Offset=Cal;
   // English BW has no tested save-cycle menu. The box is stationary,
   // so allow only the actual first result and verified timed restarts.
   if(route.Starter&&Field.Count==0&&Field.LiveMap==391&&(p.Code=="IRAO"||p.Code=="IRBO"))Still=true;
#if GEN345
   if(SupportsAutoClock)nearRtc=p.Call("RTC");
#endif
  }finally{Back();}
 }
 public IEnumerable<Target> Predictions(int min,int max){return FilteredPredictions(min,max,null);}
 internal IEnumerable<Target> FilteredPredictions(int min,int max,Filter rule){
  Pilot.Require(Model,"当前场景只列出实际试跑成功的候选。");
  if(WildList){foreach(var t in WildRows(null,min,max))yield return t;yield break;}
  if(RoamList){
   foreach(var entry in RoamTargets(min,max,0))yield return entry;
   yield break;
  }
  if(Still&&!Wild&&breed==null){
   if(min<=0&&max>=0&&Sample!=null&&(rule==null||rule.Allow(Sample)))yield return Sample;
   yield break;
  }
  if(breed!=null){
   if(Still){
    if(min<=0&&max>=0&&(rule==null||rule.Allow(Sample)))yield return Sample;
    yield break;
   }
   var seen=new HashSet<uint>();
   ulong initial=Gen5.Jump(Field.Seed,min);
   for(int i=min;i<=max;i++,initial=Gen5.Next(initial)){
    if((i&1023)==0)ScanCheck(i);
    if(BirdStill&&i>0&&i<4)continue;
    var row=EggAt(initial,i,NurseryMT,rule);
    if(row!=null&&(row.Shiny>=8||seen.Add(row.P.Pid)))yield return row;
   }
   yield break;
  }
  ulong s=Gen5.Jump(Field.Seed,min),raw=Gen5.Jump(s,Cal);
  for(int i=min;i<=max;i++,s=Gen5.Next(s),raw=Gen5.Next(raw)){
   if((i&2047)==0)ScanCheck(i);
   if(Route.Kind=="ID"){
    uint id=Gen5.Scale((uint)(s>>32),uint.MaxValue);
    if(rule!=null&&(rule.TID>=0&&(id&65535)!=rule.TID||rule.SID>=0&&(id>>16)!=rule.SID))continue;
    yield return new Target{Id=id,Start=s,Advance=i,Script=Script,Kind="ID",Note="从主角名字确认处重选 "+i+" 次，保持名字不变。每次约 505 模拟帧，长距离会耗时较久。"};
    continue;
   }
   if(rule!=null&&rule.Flash!=0&&(Route.Kind!="FOE"||!Field.Charm)){
    uint pid=Gen5.Make((uint)(Gen5.Next(raw)>>32),Field.ID,Route.Kind=="FOE");
    if(Gen5.X(pid,Field.ID)>=8)continue;
   }
   yield return new Target{P=Predict(Field,Sample.P,raw,Route.Kind=="FOE"),Id=Field.ID,Advance=i,Start=s,Kind=Route.Kind,Offset=Cal,Script=Script,Note="现场校准，触发偏移 "+Cal+"。个体值由 MT 状态计算，执行后按实际个体核对。"};
  }
 }
 bool Usable(Target t){
  if(!Route.Deep)return true;
  return Route.Name.Contains("双遇")==(t.Other!=null);
 }
 bool Publish(Target t){
  if(!Usable(t))return false;
  Found(t);
  bool match=Enough(t);
  if(t.Other!=null){
   var other=t.Reverse();Found(other);
   match=match||Enough(other);
  }
  if(match)KeepBattle(t);
  return match;
 }
 // For variable encounters the emulator itself resolves the slot, phenomena,
 // inheritance and IV draws. Only include outcomes with verified records.
 public void Explore(int min,int max,bool shiny){
  Pilot.Require(Sample!=null,"请先读取当前位置。");
  if(Route.Kind=="ROAM"){
   if(RoamList){foreach(var row in RoamTargets(min,max,shiny?1:0))Found(row);}
   else Publish(Sample);
   return;
  }
  // The list is re-filterable. Only a matching record may end the search.
  Check();
  if(Sample.Advance>=min&&Sample.Advance<=max&&Publish(Sample))return;
  if(Route.Kind=="ID"||Route.Fixed||Still||max==0)return;
  measuredOffset=-1;desiredDraw=-1;
  int candidate=0;string previous="";
  var tuned=new HashSet<int>();
  try{
   foreach(int i in ProbeList(Math.Max(min,1),max,shiny)){
    Check();
    if(i==Sample.Advance)continue;
    Report(SearchStep+"候选 "+(++candidate)+" · 目标 "+i.ToString("N0")+previous);
    try{
     var t=Probe(i,0);
     if(Publish(t))break;
     previous=t.Shiny>=8&&shiny?" · 上次"+Gen5.Name(t.P.Species)+"未闪":" · 上次不符合筛选";
     if(shiny&&(Route.Scent||Route.Rod))measuredOffset=Offset(Field,t);
     if(Route.Scent&&Script=="scent"&&shiny&&measuredOffset>=0&&desiredDraw>=0){
      int diff=desiredDraw-i-measuredOffset;
      // The same RNG position may be visible for several video frames.
      // Try a few delays inside that interval, never crossing the next draw.
      if(diff>=1&&diff<=4&&tuned.Add(desiredDraw)){
       foreach(int phase in new[]{2,6,12,22}){
        Check();
        Target finer;
        try{finer=Probe(i,phase);}
        catch(IOException ex){
         if(Stopped||!ex.Message.Contains("跳过"))throw;
         break;
        }
        if(Publish(finer))return;
        int at=Offset(Field,finer);
        if(at>=0&&i+at>=desiredDraw)break;
       }
      }
     }
    }
    catch(NoAdvanceException){
     if(Stopped||(!Route.Surf&&!Route.Rod&&!Route.Scent))throw;
     Still=true;
     break;
    }
    catch(SkippedFrameException){
     if(Stopped)throw;
     previous=" · 上次跳帧";
     // ProbeList is finite and never reissues a skipped advance.
    }
    catch(NoEncounterException ex){
     if(Stopped||Route.Rod&&!ex.MissedBite)throw;
     previous=ex.MissedBite?" · 上次未咬钩":" · 上次未遇敌";
    }
    catch(IOException ex){
     Check();
     if(!ex.Message.Contains("跳过"))throw;
    }
   }
  }finally{Back();}
 }
 // BW generates a roaming PID directly from the high 32 bits. The
 // ordinary encounter PID transform would select the wrong shiny frames.
 internal static bool RoamFlash(ulong next,uint id,int mode){
  int x=Gen5.X((uint)(next>>32),id);
  return mode==2?x==0:mode==3?x>0&&x<8:x<8;
 }
 // Roamer PIDs use the unmodified high word, followed by the nature roll.
 // A list entry identifies a generation draw, not a button-press time.
 public bool RoamList {get{return Model&&Route!=null&&Route.Kind=="ROAM";}}
 readonly HashSet<int> missedRoam=new HashSet<int>();
 readonly Dictionary<int,string[]> timings=new Dictionary<int,string[]>();
 public string Timing(int draw){
  if(draw==Cal)return "已核对";
  string[] entry;
  return !timings.TryGetValue(draw,out entry)?"待预判":entry[0]=="PRESS"?"可尝试":"待确认";
 }
 void ReadTimings(int[] draws,int selected){
  if(draws.Length==0)return;
  Check();
  var entries=p.Call("STORMPLAN "+string.Join(" ",draws)).Split(';');
  Check();
  Pilot.Require(entries.Length==draws.Length,"预判记录不完整，请重新读取。");
  for(int i=0;i<draws.Length;i++){
   int draw=draws[i];
   string[] parts=entries[i].Split(' ');
   if(parts[0]=="GAP"&&draw!=selected)missedRoam.Add(draw);
   else{
    Pilot.Require(parts[0]=="EARLY"||(parts[0]=="PRESS"||parts[0]=="GAP")&&parts.Length==4,"未能读取暴风雨推进情况。");
    timings[draw]=parts;
   }
  }
 }
 public int ForecastTo(Target[] choices){
  Pilot.Require(InStorm&&RoamList&&choices.Length>0,"请先选中预测目标。");
  Begin();
  int initial=missedRoam.Count;
  try{
   foreach(var row in choices)Pilot.Require(row.RoamPlan&&row.Id==Field.ID&&row.Script==Script&&row.Advance>=Cal&&Gen5.Jump(TriggerSeed,row.Advance)==row.Start,"读取点已变化，请重新选择。");
   int[] draws=choices.Select(t=>t.Advance).Where(n=>n>Cal&&!timings.ContainsKey(n)&&!missedRoam.Contains(n)).Distinct().OrderBy(n=>n).ToArray();
   if(draws.Length>0){
    Report("正在预判 "+draws.Length+" 只的按键时机");
    ReadTimings(draws,choices.Max(t=>t.Advance));
   }
   return missedRoam.Count-initial;
  }finally{Back();}
 }
 public IEnumerable<Target> RoamTargets(int min,int max,int flash){
  Pilot.Require(RoamList,"请重新读取游走位置。");
  min=Math.Max(Cal,min);
  ulong at=Gen5.Jump(TriggerSeed,min);
  for(int draw=min;draw<=max;draw++,at=Gen5.Next(at)){
   if((draw&2047)==0)ScanCheck(draw);
   ulong next=Gen5.Next(at);
   if(flash!=0&&!RoamFlash(next,Field.ID,flash)||missedRoam.Contains(draw))continue;
   var m=Sample.P;
   var monster=new Mon{Pid=(uint)(next>>32),Owner=Field.ID,Species=m.Species,Gender=m.Gender,Ability=m.Ability,
    IV=m.IV,Nature=(int)Gen5.Scale((uint)(Gen5.Next(next)>>32),25)};
   yield return new Target{Kind=Route.Kind,P=monster,Id=Field.ID,Script=Script,Start=at,Advance=draw,
    RoamPlan=true,Note=draw==Cal?"已回读校准个体。":"预测生成帧，选中后验证按键时机。"};
  }
 }
 // Never restart the outdoor journey for a timing correction. The
 // bridge keeps an anchor 1152 draws before the selected generation.
 // Reuse measured nearby inputs, never another prediction.
 internal static int NearbyStormInput(int draw,int center,HashSet<int> tested,params int[] candidates){
  int floor=Math.Max(0,Math.Max(draw-1024,center-256));
  int ceiling=Math.Min(draw,center+256);
  foreach(int candidate in candidates)
   if(candidate>=floor&&candidate<=ceiling&&!tested.Contains(candidate))return candidate;
  return -1;
 }
 Target ConfirmRoam(Target goal){
  Pilot.Require(RoamList&&goal.Advance>=Cal&&goal.Advance<=3000000&&!missedRoam.Contains(goal.Advance)
   &&goal.Id==Field.ID&&goal.P!=null&&goal.P.Pid==(uint)(Gen5.Next(goal.Start)>>32),"请从本次预测中重新选择目标。");
  bool success=false;
  try{
   Check();
   int draw=goal.Advance;
   int n=draw-Cal,earlier=-1,later=-1;
   if(InStorm&&n>0){
    Report("正在推进到选定目标 · 第 "+draw.ToString("N0")+" 帧");
    if(!timings.ContainsKey(draw))ReadTimings(new[]{draw},draw);
    Check();
    var plan=timings[draw];
    if((plan[0]=="PRESS"||plan[0]=="GAP")&&plan.Length==4){
     n=int.Parse(plan[1]);earlier=int.Parse(plan[2]);later=int.Parse(plan[3]);
    }else Pilot.Require(plan[0]=="EARLY","未能读取暴风雨推进情况。");
   }
   Report("正在核对选定的"+Gen5.Name(goal.P.Species)+" · 第 "+draw.ToString("N0")+" 帧");
   int center=n,below=-1,above=int.MaxValue;
   bool expectedGap=timings.ContainsKey(draw)&&timings[draw][0]=="GAP";
   bool mismatch=false;
   var tested=new HashSet<int>();
   for(int attempt=0;attempt<5&&n>=0&&tested.Add(n);attempt++){
    Check();
    if(attempt>0)Report("从暴风雨附近的快照校正原目标时机。");
    Target live;
    try{live=Probe(n,0);}
    catch(SkippedFrameException skipped){
     Check();
     if(!InStorm||draw==Cal)break;
     n=NearbyStormInput(draw,center,tested,skipped.After,earlier,later);
     continue;
    }
    Check();
    if(goal.Matches(live)){
     live.Note="已核对游走个体，预测生成帧 "+draw+"，确认前推进 "+n+"。";
     success=true;return live;
    }
    if(!InStorm||draw==Cal)break;
    int offset=Offset(Field,live);
    if(offset<0)break;
    int error=draw-n-offset;
    if(error==0){mismatch=true;break;}
    // A storm cutscene can end several seconds earlier or later than
    // the standard sequence. Measure the actual PID offset on each try.
    // When both sides of a jump were seen, prefer their midpoint over
    // repeating the same two inputs.
    if(error>0)below=Math.Max(below,n);else above=Math.Min(above,n);
    int adjusted=draw-offset,middle=-1;
    if(below>=0&&above<int.MaxValue&&above>below){
     if(adjusted<=below||adjusted>=above)adjusted=-1;
     if(above-below>1)middle=below+(above-below)/2;
    }
    int first=error>0?later:earlier,second=error>0?earlier:later;
    n=NearbyStormInput(draw,center,tested,adjusted,middle,first,second);
   }
   if(!mismatch&&InStorm&&draw>Cal&&draw<=1152){
    var rain=RetryRain5(goal,center);
    if(rain!=null){success=true;return rain;}
   }
   string why=mismatch?"实际游走个体的属性与选择不符。":
    expectedGap?"暴风雨跳过了第 "+draw.ToString("N0")+" 帧。":
    "出门剧情的生成时机有偏差，未命中第 "+draw.ToString("N0")+" 帧。";
   throw new RoamMiss(why+"已回到屋内，保留原目标。");
  }catch(IOException){Check();throw;}
  finally{if(!success)Back();}
 }

 int measuredOffset=-1,desiredDraw=-1;
 IEnumerable<int> ProbeList(int min,int max,bool shiny){
  if(!shiny||Cal<0||Route.Guaranteed||Route.Ordinary||Route.Kind=="GGEGG"){
   for(int i=min;i<=max;i++)yield return i;
   yield break;
  }
  var f=Field;
  // Prioritize states that can yield the desired XOR. NPCs, encounters and
  // parent items may shift the measured consumption, so probe adjacent states.
  bool walk=Route.Kind=="FOE"&&Script.StartsWith("left:");
  ulong s=Gen5.Jump(f.Seed,min);
  var seen=new HashSet<int>();
  for(int pos=min;pos<=max+Math.Max(24,Cal);pos++,s=Gen5.Next(s)){
   if((pos&4095)==0)Check();
   uint r=(uint)(Gen5.Next(s)>>32);
   uint pid=Route.Kind=="EGG"?(f.Ver<22?Gen5.Scale(r,uint.MaxValue):r):Gen5.Make(r,f.ID,Route.Kind=="FOE");
   if(Gen5.X(pid,f.ID)>=8)continue;
   int i=pos-Cal;desiredDraw=pos;
   if(walk){
    // Low pre-PID draws were more productive on Route 19. Use this only
    // to allocate extra trials. Never infer species or declare a hit here.
    bool priority=pos>=3&&Gen5.Scale((uint)(Gen5.Jump(f.Seed,pos-2)>>32),100)<20;
    if(priority){
     for(int k=4;k<=24;k++){
      int j=pos-k;
      if(j>=min&&j<=max&&seen.Add(j))yield return j;
     }
    }else{
     int j=Math.Max(min,i);
     if(j<=max&&j<=pos&&seen.Add(j))yield return j;
     continue;
    }
   }
   // An NPC can consume extra draws between pressing X/Y and generating
   // the encounter. Prioritize the last measured offset within this group.
   int reach=Route.Scent?10:Route.Rod?6:7;
   for(int k=0;k<=reach;k++){
    if((Route.Scent||Route.Rod)&&measuredOffset>=0){
     int centre=pos-measuredOffset;measuredOffset=-1;
     if(centre>=min&&centre<=max&&Math.Abs(centre-i)<=32&&seen.Add(centre))yield return centre;
    }
    int earlier=i-k,later=i+k;
    if(earlier>=min&&earlier<=max&&seen.Add(earlier))yield return earlier;
    if(k>0&&(k<=3||Route.Scent||Route.Rod)&&later>=min&&later<=max&&later<=pos&&seen.Add(later))yield return later;
   }
  }
 }
 public Target Execute(Target goal,bool confirmedBox=false){
  Begin();
  Pilot.Require(Field!=null&&goal.Script==Script&&Gen5.Jump(TriggerSeed,goal.Advance)==goal.Start,"读取点已变化，请重新选择。");
  p.FreshForSearch=false;
#if GEN345
  if(ShadowSite5)CheckShadow5(goal);
  if(RippleSite5)CheckRippleOrigin5(goal);
#endif
  var cached=UseBattle(goal);if(cached!=null)return cached;
  if(goal.RoamPlan)return ConfirmRoam(goal);
#if GEN345
  if(firstWave5!=null&&RippleModel5&&goal.WildPlan&&Route.Surf&&BirdSlot==0&&goal.Advance!=Sample.Advance)return EnterRipple5(goal);
#endif
  if(missedFixed!=null&&BirdSlot>0&&AdvanceStyle==2&&goal.Advance==missedFixed.Advance&&
    goal.Start==missedFixed.Start&&missedFixed.Matches(goal))return ResumeFixed(goal);
  if(goal.WildPlan&&NormalSteps&&(Area.Kind==0||PlainSurf5&&Area.Kind==3)&&(goal.Advance!=Sample.Advance||IsAlignedWalk5(goal)))return ExecuteWalk(goal);
  if(goal.WildPlan&&Script==global::Route.AutoCast&&!BirdStill&&goal.Advance!=Sample.Advance)return ExecuteRod(goal);
  if(goal.WildPlan&&Script=="scent"&&!BirdStill&&goal.Advance!=Sample.Advance&&Area.Kind==0)return ExecuteScent(goal);
  int initial=goal.Advance,n=initial;
  int targetDraw=goal.Kind=="EGG"?Offset(Field,goal):goal.Offset;
  Pilot.Require(!BoxMode||initial==0||confirmedBox,"需要先确认在副本中用游戏内保存推进。");
  var tried=new HashSet<string>();
  var order=new Queue<int>(); int below=-1,above=int.MaxValue;
  var skipped=new HashSet<int>();
  int phaseLow=0,phaseHigh=int.MaxValue;
  foreach(int j in new[]{-1,1,-2,2,-3,3,-4,4})if(initial+j>=0)order.Enqueue(initial+j);
  bool success=false;string last="";
  try{
   for(int i=0;i<14;i++){
    Check();
    int phase=i==0?goal.Phase:0;
    if(i==0)StarterTiming5(goal,targetDraw,ref n,ref phase);
    // When the two reachable advances straddle the desired PID, narrow
    // the waiting interval before pressing A. Slow NPCs can take hundreds
    // of frames to make another call. Never cross a transition in phase.
    bool bracket=below>=0&&above!=int.MaxValue&&above>below&&above-below<=skipped.Count+1;
    for(int k=below+1;bracket&&k<above;k++)bracket=skipped.Contains(k);
    // At a skipped direct interaction, a complete bracket with no
    // untested key frame cannot benefit from checking farther PIDs.
    if(bracket&&Route.Named&&Route.Kind=="FOE"&&skipped.Contains(initial)&&
       (phaseHigh-phaseLow<=1||phaseLow>=1299))break;
    if(bracket&&phaseHigh-phaseLow>1){
     n=below;
     phase=phaseHigh!=int.MaxValue?phaseLow+(phaseHigh-phaseLow)/2:
      phaseLow==0?4:phaseLow<64?phaseLow*4:Math.Min(1299,phaseLow*2);
    }else if(tried.Contains(n+"-0")||n<0)n=order.Count>0?order.Dequeue():initial;
    while(tried.Contains(n+"-"+phase))phase++;
    tried.Add(n+"-"+phase);
#if GEN345
    if(i==0)Report(BoxMode?"正在从副本保存推进":"正在推进到选定目标");
    else Report("上次未命中，正在校正同一目标  ·  第 "+(i+1)+" / 14 次");
#else
    Report("执行 "+(i+1)+" / 14   原目标 "+(goal.P==null?goal.Id.ToString("X8"):goal.P.Pid.ToString("X8"))+(BoxMode?"   存档推进 "+n:"   本次推进 "+n+" + "+phase+" 帧"));
#endif
    Target actual;
    try{actual=Probe(n,phase,confirmedBox);}
    catch(NoEncounterException ex){
#if GEN345
     if(ShadowSite5){
      Check();
      if(i>=5)throw Miss(goal,"原鸟影未触发预期战斗，可能拾取了羽毛。");
      n=initial;continue;
     }
#endif
     if(Stopped||!Route.Rod||!ex.MissedBite||i>=3)throw;
     Report("未咬钩，从邻近位置重试原目标。");
     n=initial;continue;
    }
    catch(IOException ex){
     Check();
     if(!ex.Message.Contains("跳过"))throw;
     if(phase==0&&n==initial&&Model&&Route.Named&&Route.Kind=="FOE"&&!BirdStill&&
        Script.StartsWith("A:2:",StringComparison.Ordinal)&&ex is SkippedFrameException){
      var recovered=RetryFixedInput(goal);
      if(recovered!=null){success=true;return recovered;}
#if GEN345
      // Short distances normally stay on the field. If an NPC skips the
      // exact draw, a player who already selected Chatot can still use it.
      if(initial>=8&&initial<48&&AdvanceStyle==2&&BirdSlot>0){
       recovered=ResumeFixed(goal);success=true;return recovered;
      }
      var gap=(SkippedFrameException)ex;
      bool exhausted;
      recovered=TryFixedGap(goal,gap,out exhausted);
      if(recovered!=null){success=true;return recovered;}
      if(exhausted){
       if(initial>=8)missedFixed=goal;
       throw Miss(goal,"附近人物让乱数从 "+gap.Before+" 跳到 "+gap.After+"，跳过了第 "+initial+" 帧。"+
         (initial>=8?"可切换「聒噪鸟推进」，从附近快照重试。":""));
      }
#endif
     }
     if(phase==0)skipped.Add(n);
     else if(n==below)phaseHigh=Math.Min(phaseHigh,phase);
     n=initial;continue;
    }
#if GEN345
    if(ShadowSite5&&actual.P!=null&&actual.Shiny>=0&&actual.Shiny<8){
     success=true;
     try{Check();}catch(OperationCanceledException){throw new WildKept("停止时已在鸟影遇到闪光，已保留战斗，请手动操作。");}
     if(!goal.Matches(actual)||goal.WildPlan&&!SameShadowDraw5(goal,actual))
      throw new WildKept("已在鸟影遇到闪光"+Gen5.Name(actual.P.Species)+"（PID "+actual.P.Pid.ToString("X8")+"），已保留战斗，请手动接管。未登记命中。");
    }else
#endif
    Check();
    if(goal.Side==1&&actual.Other!=null)actual=actual.Reverse();
    if(goal.Matches(actual)
#if GEN345
     &&(!ShadowSite5||!goal.WildPlan||SameShadowDraw5(goal,actual))
#endif
     ){
     success=true;
     actual.Note="命中第 "+(i+1)+" 次执行。已核对 "+(goal.P==null?"表 ID 与里 ID":"PID、种类、形态、性别、性格、特性、六项个体值与闪光 XOR")+"。\r\n"+(goal.Kind=="EGG"?Field.Parents(actual.P):"");
     return actual;
    }
    if(goal.Kind=="ID")throw new IOException("实际 ID 未匹配，已回退。请核对名字确认位置。");
    last=actual.P==null?actual.Id.ToString("X8"):actual.P.Pid.ToString("X8");
    int off=Offset(Field,actual);
    Report("实际 "+last+"，回退重试同一目标。");
    if(BoxMode){
     if(i>=1||initial==0)throw new IOException("回读与目标不符，已回退。请检查站位与菜单设置。");
     tried.Clear();n=initial;continue;
    }
    if(Model&&off>=0){
     if(n+off<initial+targetDraw){
      if(n>below){below=n;phaseLow=0;phaseHigh=int.MaxValue;}
      if(n==below)phaseLow=Math.Max(phaseLow,phase);
     }
     if(n==below&&phase>0&&n+off>initial+targetDraw)phaseHigh=Math.Min(phaseHigh,phase);
     if(n+off>initial+targetDraw&&phase==0)above=Math.Min(above,n);
    }
    n=Model&&off>=0?initial+targetDraw-off:initial;
   }
#if GEN345
   if(goal.WildPlan)
    throw Miss(goal,Route.Name.Contains("走动")?"走动时的遇敌时机与预测不符。":"现场遭遇与预测不符。");
   if(Route.Named&&goal.P!=null){
    if(Model&&Route.Kind=="FOE"&&goal.Advance>=8&&AdvanceStyle==1&&BirdSlot==0&&skipped.Contains(initial)){
     missedFixed=goal;
     throw Miss(goal,"附近人物连续跳过了选定帧。可手动切换到聒噪鸟推进，重试最后一段。");
    }
    throw Miss(goal,"实际结果与选中的定点不符。");
   }
   throw new IOException("实际结果与选中目标不符，已还原读取点并保留原目标。");
#else
   throw new IOException("未命中，最后回读 "+last+"。保留原目标，已回退。");
#endif
  }finally{if(!success)Back();}
 }
}



