using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// A map number is a live zone, not the saved map or an encounter table id.
// Each season has a separate block. Keep duplicate slots: their level,
// form and probability can be different even within the same species.
sealed class WildArea {
 internal sealed class Slot {
  internal int Species,Form,Min,Max,Upper,Weight;
  internal bool Contains(Mon m){
   return Species==m.Species&&Form==m.Form&&m.Level>=Min&&m.Level<=Max;
  }
 }
 sealed class Index {
  internal ushort[] Zones;
  internal byte[][] Tables;
  internal Index(BinaryReader r){
   Zones=new ushort[r.ReadUInt16()];Tables=new byte[r.ReadUInt16()][];
   for(int i=0;i<Zones.Length;i++)Zones[i]=r.ReadUInt16();
   for(int i=0;i<Tables.Length;i++)Tables[i]=r.ReadBytes(232*r.ReadByte());
  }
 }
 static readonly Dictionary<char,Index> Versions=ReadIndex();
 static Dictionary<char,Index> ReadIndex(){
  var result=new Dictionary<char,Index>();
  using(var r=new BinaryReader(new MemoryStream(Pilot.Resource("wild5.bin")))){
   Pilot.Require(new string(r.ReadChars(4))=="SPW1","遇敌表版本不符。");
   foreach(char k in "ABDE")result.Add(k,new Index(r));
   Pilot.Require(r.BaseStream.Position==r.BaseStream.Length,"遇敌表读取不完整。");
  }
  return result;
 }
 static readonly int[][] Bands={new[]{20,40,50,60,70,80,85,90,94,98,99,100},
  new[]{60,90,95,99,100},new[]{40,80,95,99,100}};
 static readonly int[] Begin={8,56,104,152,172,192,212};
 static readonly string[] Terrain={"普通草丛 / 洞穴","深色草丛","草丛 / 洞穴现象","水面","水面波纹","钓鱼","波纹钓鱼"};
 internal readonly Slot[] Slots;
 internal readonly int Map,Kind,Rate,Season;
 internal readonly bool BW;
 internal string Title{get{return Terrain[Kind]+(Season<0?"":" · "+"春夏秋冬"[Season]+"季");}}
 internal IEnumerable<int> Species{get{return Slots.GroupBy(x=>x.Species).OrderByDescending(x=>x.Sum(v=>v.Weight)).Select(x=>x.Key);}}
 internal string Description(int id){
  var a=Slots.Where(s=>s.Species==id).ToArray();
  int min=a.Min(s=>s.Min),max=a.Max(s=>s.Max);
  return Gen5.Name(id)+"    Lv."+min+(min==max?"":"–"+max)+"    "+a.Sum(s=>s.Weight)+"%";
 }
 internal string Describe(){
  return Title+"　地图 "+Map+"\r\n基础出现比例（遇敌后）\r\n\r\n"+string.Join("\r\n",Species.Select(Description))+
   "\r\n\r\n特殊大量出现、领队特性和遭遇之力可能改变实际分布。";
 }
 WildArea(char code,int map,byte[] data,int month,int kind){
  Map=map;Kind=kind;BW=code=='A'||code=='B';
  Season=data.Length==232?-1:(month-1)%4;
  int start=Math.Max(0,Season)*232;
  Rate=data[start+kind];
  var bounds=Bands[kind<3?0:kind<5?1:2];
  Slots=new Slot[bounds.Length];
  for(int i=0;i<Slots.Length;i++){
   int at=start+Begin[kind]+i*4,raw=BitConverter.ToUInt16(data,at);
   Slots[i]=new Slot{Species=raw&2047,Form=raw>>11,Min=data[at+2],Max=data[at+3],Upper=bounds[i],
    Weight=bounds[i]-(i==0?0:bounds[i-1])};
  }
 }
 internal static WildArea Read(string code,int map,int month,int kind){
  Index index;
  if(code==null||code.Length!=4||!Versions.TryGetValue(code[2],out index)||map<=0||map>=index.Zones.Length||kind<0||kind>6)return null;
  int slot=index.Zones[map];
  if(slot>=index.Tables.Length||month<1||month>12)return null;
  var area=new WildArea(code[2],map,index.Tables[slot],month,kind);
  return area.Rate>0&&area.Slots.All(x=>x.Species>0&&x.Species<=649)?area:null;
 }
 // Select the ROM table the game actually loaded, rather than inferring
 // it from a single sample species shared between several seasons.
 internal static int[] ActiveMonths(string code,Field field,int month){
  Index index;
  int map=field.LiveMap;
  byte[] live=field.LiveEncounters;
  if(code!=null&&code.Length==4&&Versions.TryGetValue(code[2],out index)&&map>0&&map<index.Zones.Length&&index.Zones[map]<index.Tables.Length){
   byte[] tables=index.Tables[index.Zones[map]];
   if(tables.Length==232)return new[]{month};
   if(live!=null&&live.Length==232&&tables.Length==4*232){
    for(int k=0;k<4;k++){
     int i=0;
     // Byte 7 contains a runtime flag, not a rate or encounter slot.
     while(i<232&&(i==7||live[i]==tables[232*k+i]))i++;
     if(i==232)return new[]{k+1};
    }
   }
  }
  return new[]{month,1,2,3,4}.Distinct().ToArray();
 }
 internal int Percent(ulong value){
  uint high=(uint)(value>>32);
  return (int)(BW?Gen5.Scale(high,65535)/656:Gen5.Scale(high,100));
 }
 internal Slot At(ulong value){
  int v=Percent(value);
  for(int i=0;i<Slots.Length;i++)if(v<Slots[i].Upper)return Slots[i];
  throw new InvalidDataException("遇敌槽无效。");
 }
}

// Predict only the part which can be checked against a real encounter.
// Choosing a species never changes the live RNG or silently changes the target.
sealed partial class Hunt {
 internal bool Wild{get{return Route!=null&&Route.Kind=="FOE"&&!Route.Named&&Route.Species==0;}}
 internal WildArea Area;
 internal bool WildList{get{return Wild&&Area!=null&&Model;}}
 internal string WildReason;
 internal int LeaderAbility,LeaderNature;
 // Only the default normal-grass/cave movement sequence has this entry
 // check. A scented encounter can have the same PID but a different gate.
 internal bool PlainSurf5{get{return Wild&&Route.Surf&&Field!=null&&Field.RippleDirection==null&&Script==Route.Input;}}
 internal bool NormalSteps{get{return Wild&&!Route.Deep&&(!Route.Surf||PlainSurf5)&&!Route.Rod&&!Route.Scent&&
  Script==Route.Input&&Script.StartsWith("left:",StringComparison.Ordinal);}}
 int moveRate,stepCalls=4;
 // A calibration report belongs only to the most recent on-foot trial.
 // Surf and dark grass share a route script, so tag the intent here.
 ulong walkBurst5;
 int walkWarm5;
 string WalkTrial5(int advance,int phase){
  if(advance==0&&phase==0&&NormalSteps&&!Route.Surf&&Field.Ver>=22){
   if(stepProbe==null)return "stride";
   if(stepProbe=="steps")return "strideR";
  }
  return stepProbe??Script;
 }
 void ReadWalkSample5(string[] words){
  walkBurst5=0;walkWarm5=-1;
  if(words==null||words.Length!=8||Field==null||Field.Ver<22||Field.Ver>23||
     !NormalSteps||Route.Surf||(words[6]!="4"&&words[6]!="5")||string.IsNullOrEmpty(words[7]))return;
  string[] data=words[7].Split(':');ulong burst;int warm;
  if(data.Length!=3||data[0]!="STEP5"||data[1].Length!=16||
     !ulong.TryParse(data[1],System.Globalization.NumberStyles.HexNumber,System.Globalization.CultureInfo.InvariantCulture,out burst)||
     !int.TryParse(data[2],out warm)||warm<0||warm>8)return;
  walkBurst5=burst;walkWarm5=warm;
 }
 // A default cost or a cost inferred from a plausible slot is not a
 // measurement. Bind the STEP5 burst to this field and this trial only.
 int VerifiedWalkCost5(){
  if(clockStepTable5||!WildList||!NormalSteps||Route.Surf||Area.Kind!=0||Area.BW||Field==null||
     Field.Ver<22||Field.Ver>23||!Field.Charm||Area.Map!=Field.LiveMap||
     walkBurst5==0||walkWarm5<0||walkWarm5>8||stepCalls<4||stepCalls>5||
     Sample==null||Sample.Advance!=0||Sample.Start!=Field.Seed||Sample.Id!=Field.ID||
     Sample.P==null||Sample.P.Owner!=Field.ID||Sample.Other!=null||Sample.Script!=Script||Sample.Kind!="FOE"||
     Cal<stepCalls||Cal>4096||Sample.Offset<Cal||Sample.Offset-Cal>=Rolls||
     Sample.P.IV==null||Field.IV==null||!Sample.P.IV.SequenceEqual(Field.IV)||
     Gen5.Jump(Field.Seed,Cal)!=walkBurst5)return 0;
  return stepCalls;
 }
 bool FreshProfile5 {get{return WildList&&NormalSteps&&Area.Kind==0&&!Area.BW&&
   stepGrace&&!Still&&Area.Rate==1&&moveRate==13&&stepCalls==4;}}
 // A row is anchored to the first encounter draw, not the last shiny
 // reroll. Only this exact instance and field may use an aligned action.
 Target alignedWalk5;
 Field alignedField5;
 bool IsAlignedWalk5(Target row){
  return row!=null&&row==alignedWalk5&&Field==alignedField5;
 }
#if GEN345
 // A manual reload additionally requires the exact battery stamp verified
 // by ResumeClock5. Do not reuse it after the player leaves the entry point.
 Target RecheckGrassRow5(Target selected,Filter rule){
  var plan=p==null?null:p.ReplayedClock5;
  if(plan==null||Field==null||Field.Map!=Field.LiveMap||
     Field.X!=Field.LiveX||Field.Y!=Field.LiveY)return null;
  if(Field.Index!=Field.LoadedIndex||Field.LoadedIndex<0||
     (Field.Seed!=Field.LoadedSeed&&!p.FreshForSearch))return null;
  string reason;
  return AlignClockWalk5(plan,selected,rule,out reason);
 }
 // Compare two *observed* anchors in both directions. Use the same
 // bounded drift window as TimeModel5.EntryDrift. No nearest PID search.
 static bool EntryShift5(ulong entry,ulong current,out int shift){
  ulong a=entry,b=current;
  shift=0;
  if(entry==current)return true;
  for(int i=1;i<=4096;i++){
   a=Gen5.Next(a);b=Gen5.Next(b);
   if(a==current){shift=i;return true;}
   if(b==entry){shift=-i;return true;}
  }
  return false;
 }
 // Continue may add or remove one call BETWEEN the gate and the slot.
 // A charm reroll can absorb exactly that change. Never move the encounter
 // check, widen its bound, or search for the PID at another position.
 int WalkRollShift5(ClockChoice plan,Target selected,int draw,int extra){
  int was=plan.WalkCost5;
  if(was<4||was>5||was==stepCalls||selected.WildBase<was||selected.Shiny>=8||
     Sample.Advance+Cal==draw||
     VerifiedWalkCost5()!=stepCalls||WalkGate5(draw))return 0;
  int delta=stepCalls-was,adjusted=draw+delta;
  if(extra-delta<0||extra-delta>=Rolls||!WalkGate5(adjusted))return 0;
  ulong before=Gen5.Jump(Field.Seed,adjusted-3);
  if(StepGate(before)!=Gen5.Jump(selected.Start,selected.WildBase-was+2))return 0;
  var old=Forecast(Area,Gen5.Jump(selected.Start,selected.WildBase-3),selected.Start,
                   selected.Advance,selected.WildBase,null);
  var now=Forecast(Area,before,Field.Seed,0,adjusted,null);
  if(old==null||old.Offset!=selected.Offset||!selected.Matches(old)||
     now==null||now.Offset!=draw+extra||!selected.Matches(now)||
     Gen5.Jump(Field.Seed,now.Offset)!=Gen5.Jump(selected.Start,selected.Offset))return 0;
  return delta;
 }
 Target AlignClockWalk5(ClockChoice plan,Target selected,Filter rule,out string why){
  why="无法核实原走动目标和本次进图的对应关系。";
  if(!WildList||!NormalSteps||Area.Kind!=0||Field==null||Sample==null||Cal<3||
     plan==null||selected==null||plan.Preview!=selected||!selected.WildPlan||
     selected.Script!=Script||selected.Kind!="FOE"||selected.Id!=Field.ID||
     selected.P==null||selected.Other!=null||selected.Advance<0||selected.Advance>3000000||
     plan.Seed==0||plan.Seed!=Field.BootSeed||Field.LoadedSeed==0||plan.Entry==0||
     selected.Start!=Gen5.Jump(plan.Entry,selected.Advance)||selected.WildBase<3||
     selected.Offset<selected.WildBase||selected.Offset-selected.WildBase>=Rolls||
     plan.IV==null||!plan.IV.SequenceEqual(Field.IV)||!plan.IV.SequenceEqual(selected.P.IV)||
     (rule!=null&&!rule.Allow(selected)))return null;
  int shift,elapsed;
  if(!EntryShift5(plan.Entry,Field.LoadedSeed,out shift)||
     !EntryShift5(Field.LoadedSeed,Field.Seed,out elapsed)||elapsed<0)return null;
  int draw=checked(selected.Advance+selected.WildBase-shift-elapsed);
  int extra=selected.Offset-selected.WildBase;
  if(draw<3){
   why="进图时已越过原目标的遇敌检查，无法靠原地等待补回。";return null;
  }
  if(Gen5.Jump(Field.Seed,draw)!=Gen5.Jump(selected.Start,selected.WildBase))return null;
  int delta=WalkRollShift5(plan,selected,draw,extra);
  draw+=delta;extra-=delta;
  // A real first encounter counts only at the same slot AND same PID draw.
  if(Sample.Advance>=0&&Sample.Advance+Cal==draw&&Sample.Advance+Sample.Offset==draw+extra&&
     Sample.Start==Gen5.Jump(Field.Seed,Sample.Advance)&&selected.Matches(Sample)&&
     (rule==null||rule.Allow(Sample)))return Sample;
  if(draw<stepCalls){
   why="进图后余下 "+draw+" 次乱数，走动触发至少需 "+stepCalls+" 次。";return null;
  }
  if(!WalkGate5(draw)){
   why="原目标不满足本次实测的走动触发条件。";return null;
  }
  // A long unrelated trial is not a lower bound on a new input. Prefer
  // its measured timing, otherwise enter the short-step controller.
  // Reuse a proven entry and its original input when they match exactly.
  // For example, replacing a short grace step with a long trial can lose
  // an otherwise reachable battle even when the final draw is identical.
  bool same=Field.Seed==plan.Entry&&selected.WildBase>=stepCalls;
  int n=same?selected.Advance:draw-Math.Max(Cal,stepCalls);
  if(n<0)n=Math.Min(selected.Advance,draw-stepCalls);
  if(Still&&n>0){why="当前位置无法原地推进到所选目标。";return null;}
  if(rule!=null&&(n<rule.From||n>rule.To)){
   why="重新校准需推进 "+n+" 次，超出本次范围 "+rule.From+" 至 "+rule.To+"。";return null;
  }
  int cost=draw-n;
  ulong start=Gen5.Jump(Field.Seed,n);
  var row=Forecast(Area,Gen5.Jump(Field.Seed,draw-3),start,n,cost,rule);
  if(row==null||row.Offset!=cost+extra||row.WildBase!=cost||!selected.Matches(row)||
     Gen5.Jump(row.Start,row.Offset)!=Gen5.Jump(selected.Start,selected.Offset)){
   why="同一生成位置的物种、等级或个体核对未通过。";return null;
  }
  alignedField5=Field;alignedWalk5=row;
  return row;
 }
#endif
 bool requireBothStepCosts,clockStepTable5;
 // The encounter check is the second call of the triggering step. The
 // slot and level stay fixed relative to the first PID, even when the
 // live game consumes one extra call between the check and the slot.
 ulong StepGate(ulong before){return stepCalls==5?before:Gen5.Next(before);}
 bool stepGrace,turnScent,clockReplayWalk5;
 Target clockReplayRow5;
 internal void ReadFieldMotion(){
  stepGrace=turnScent=clockReplayWalk5=false;clockReplayRow5=null;
  if(!Model)return;
  if(NormalSteps){
   // The idle test already ran while arming a recorded Chatot.
   if(BirdSlot<=0||BirdStill){
    string motion=p.Call(PlainSurf5&&BirdSlot==0?"MOTION":BirdStill?"TURN_CHECK":"STEP_STYLE");
    stepGrace=motion=="GRACE";
    Still=BirdSlot==0&&motion=="STILL";
   }
#if GEN345
   // Only a confirmed restart of this exact save and clock may reuse the
   // preview's step offset. Validate its full row against the loaded field.
   var planned=p.ReplayedClock5;
   if(planned!=null&&planned.Preview!=null&&planned.Seed==Field.BootSeed&&planned.Preview.Script==Script){
    clockReplayRow5=RecheckGrassRow5(planned.Preview,null);
    clockReplayWalk5=IsAlignedWalk5(clockReplayRow5);
   }
#endif
  }else if(Route.Surf&&BirdSlot==0){
   Still=p.Call("MOTION")=="STILL";
  }else if(BirdSlot==0&&Script=="scent"){
   // A freshly entered B2W2 patch can permit one input draw per
   // in-place turn without allowing a wild encounter yet. Prove it first.
   bool testTurns=Area.Kind==0&&!Area.BW;
   string motion=p.Call(testTurns?"STEP_STYLE":"MOTION");
   turnScent=motion=="GRACE";
   Still=motion=="STILL";
   if(turnScent)Report("这里原地等待不推进，可通过原地转向使用甜甜香气。");
  }
  if(Still){
   WildReason=NormalSteps?"这里原地乱数不动，转身会先遇敌。远距离请改选聒噪鸟推进。":
    "这里原地乱数不动。远距离请改选聒噪鸟推进。";
   Report(WildReason);
  }
 }
 // During the fresh-arrival grace period B2W2 profile 1 permits a
 // maximum of 4, 7, 10 and then 13. Starting a check earlier cannot
 // help if that would necessarily generate a different encounter first.
 internal static bool OpenStep(int gate,int previous,int twoBack,int threeBack,int before){
  if(before<3)return false;
  if(gate<=4)return true;
  if(before<5||previous<=4)return false;
  if(gate<=7)return true;
  if(before<7||previous<=7||twoBack<=4)return false;
  if(gate<=10)return true;
  return before>=9&&gate<=13&&previous>10&&twoBack>7&&threeBack>4;
 }
 int StepRate(WildArea area,int observed){
  // BW stores the rate directly. B2W2 profile 1 after a fresh arrival
  // uses inclusive limits 4, 7, 10 and 13 as checks accumulate.
  int rate=area.BW?area.Rate-1:area.Rate==1?13:3;
  if(LeaderAbility==1||LeaderAbility==73||LeaderAbility==95)rate/=2;
  return Math.Max(rate,observed);
 }
 internal int Rolls{get{return Field.Ver>=22&&Field.Charm?3:1;}}
 int[] Kinds(){
  if(Route.Scent)return Sample.Other==null?new[]{0,1,3}:new[]{1};
  if(Route.Rod)return new[]{Route.Name.Contains("波纹")?6:5};
  if(Route.Surf)return new[]{Script.StartsWith("left:30:")?3:4};
  if(Route.Deep)return new[]{1};
  if(Route.Name=="摇动草丛"||Route.Name=="桥上鸟影"||Route.Name=="洞穴尘土")return new[]{2};
  return new[]{0};
 }
 internal void CalibrateWild(int month,Mon lead){
  var m=Sample.P;
  LeaderAbility=lead==null?0:lead.Ability;
  LeaderNature=lead==null?0:lead.Nature;
  WildReason="当前遭遇无法通过校准，只保留游戏实测记录。";
  if(Field.LiveMap<=0){WildReason="未读到实时地图，请关菜单并站稳后再读。";return;}
  if(month<1||month>12)month=1;
  int observed=Cal;
  foreach(int season in WildArea.ActiveMonths(p.Code,Field,month)){
   foreach(int kind in Kinds()){
    var a=WildArea.Read(p.Code,Field.LiveMap,season,kind);
    if(a==null||!a.Slots.Any(s=>s.Contains(m)))continue;
    if(Area==null)Area=a;
    if(Sample.Other!=null||m.Hidden)continue;
    int[] crossed=null;
    if(!m.IV.SequenceEqual(Field.IV)){
     // A long surf calibration can cross the 128-step party check
     // before the first bite. Use only a demonstrable party-sized MT
     // jump on an idle water tile. Do not transplant it to Continue.
     if(!PlainSurf5||BirdSlot!=0||Field.Count<1||Field.Count>6||Field.StepSequence5==null)continue;
     crossed=Gen5.StepIV5(Field.StepSequence5,Field.Index,Field.Count);
     if(!crossed.SequenceEqual(m.IV)||p.Call("MOTION")!="STILL")continue;
    }
    if(LeaderAbility==9||LeaderAbility==42||LeaderAbility==56){
     WildReason="队首特性会改变遭遇。可换下队首，或手动开始现场验证。";return;
    }
    // A non-shiny charm roll consumes all three PID attempts. A shiny
    // sample can stop on any roll, so bind its slot to the first one.
    // A shiny charm roll may fit several slots of the same species and level.
    // Prefer a fully matching origin within the uninflated encounter rate.
    // If none matches, retain the original observation-based fallback.
    bool land=NormalSteps&&!a.BW&&a.Kind==0;
    bool ranked=land&&Rolls>1&&Sample.Shiny>=0&&Sample.Shiny<8;
    // First try the observed end of the actual triggering burst. Two
    // separate slot draws can yield an identical level and shiny PID.
    bool measured=land&&walkBurst5!=0;
    for(int pass=measured?0:ranked?1:2;pass<=2;pass++)
    for(int k=Rolls-1;k>=0;k--){
     int offset=observed-k;
     if(offset<3)continue;
     ulong baseSeed=Gen5.Jump(Sample.Start,offset-3);
     if(pass==0&&Gen5.Jump(baseSeed,3)!=walkBurst5)continue;
     // A complete, matching burst fixes the actual slot even above a
     // fresh-patch rate. Only the unobserved fallback ranks by that rate.
     if(pass==1&&a.Percent(StepGate(baseSeed))>StepRate(a,0))continue;
     var candidate=Forecast(a,baseSeed,Sample.Start,Sample.Advance,offset,null);
     if(candidate!=null&&crossed!=null)candidate.P.IV=crossed;
     if(candidate!=null&&candidate.Offset==observed&&candidate.Matches(Sample)&&candidate.P.Level==m.Level){
      if(NormalSteps&&(a.Kind==0||PlainSurf5&&a.Kind==3)){
       // Resolve a missing cost from the two possible gates. A full
       // STEP5 burst and an exact slot/level/PID match take priority
       // over that estimate. Neither ambiguity can raise the search rate.
       bool couldBeFive=land&&(a.Rate==1||measured)&&stepCalls==4&&
          LeaderAbility!=35&&LeaderAbility!=71&&LeaderAbility!=99&&
          a.Percent(Gen5.Next(baseSeed))>StepRate(a,0)&&a.Percent(baseSeed)<=StepRate(a,0);
       if(couldBeFive&&pass!=0)stepCalls=5;
       moveRate=StepRate(a,couldBeFive?0:a.Percent(StepGate(baseSeed)));
       if(pass==0&&ranked&&moveRate>StepRate(a,0)){
        // A charm reroll may match at two offsets. Keep the observed
        // individual, but never raise every future gate on this ambiguity.
        for(int j=0;j<Rolls;j++){
         int alt=observed-j;
         if(alt<3||alt==offset)continue;
         ulong prior=Gen5.Jump(Sample.Start,alt-3);
         if(a.Percent(StepGate(prior))>StepRate(a,0))continue;
         var other=Forecast(a,prior,Sample.Start,Sample.Advance,alt,null);
         if(other!=null&&other.Offset==observed&&other.Matches(Sample)&&other.P.Level==m.Level){
          moveRate=StepRate(a,0);break;
         }
        }
       }
      }
      Area=a;Cal=offset;Sample.Offset=observed;Model=true;WildReason=null;return;
     }
    }
   }
   if(Area!=null)break;
  }
  if(Sample.Other!=null)WildReason="双遇按实际两只宝可梦核对。选择种类后再验证。";
 }
 // "before" is three draws before the first PID's pre-state. Consume
 // the lead / bite / double check, slot, and level in their real order.
 Target Forecast(WildArea a,ulong before,ulong start,int advance,int offset,Filter f){
  ulong flag=Gen5.Next(before),slot=Gen5.Next(flag),level=Gen5.Next(slot),r=level;
  bool rod=a.Kind==5;
  if(rod&&a.Percent(flag)>a.Rate&&LeaderAbility!=21&&LeaderAbility!=60)return null;
  if(a.Kind==1&&a.Percent(flag)<40)return null;
  uint pid=0;int shiny=65536,k=0;
  for(;k<Rolls;k++){
   r=Gen5.Next(r);pid=Gen5.Make((uint)(r>>32),Field.ID,true);
   shiny=Gen5.X(pid,Field.ID);
   if(shiny<8)break;
  }
  if(f!=null&&f.Flash!=0&&(shiny>=8||f.Flash==2&&shiny!=0||f.Flash==3&&shiny==0))return null;
  var z=a.At(slot);int sp=z.Species;
  if(f!=null&&f.Species!=null&&!f.Species.Contains(sp))return null;
  int nature=(int)Gen5.Scale((uint)(Gen5.Next(r)>>32),25);
  bool boost=a.Percent(rod||a.Kind==1?before:flag)>=50;
  if(LeaderAbility==28&&boost)nature=LeaderNature;
  int lvl=z.Min+a.Percent(level)%(z.Max-z.Min+1);
  if((LeaderAbility==46||LeaderAbility==55||LeaderAbility==72)&&boost)lvl=z.Max;
  int ability=int.Parse(Gen5.Dex[sp][4+((pid>>16)&1)]);
  if(sp==550&&z.Form==1&&ability==120&&!a.BW)ability=69;
  var mon=new Mon{Pid=pid,Owner=Field.ID,Species=sp,Form=z.Form,Level=lvl,Gender=Gen5.Gender(sp,pid),Nature=nature,IV=Field.IV,Ability=ability};
  var result=new Target{WildPlan=true,Advance=advance,Offset=offset+Math.Min(k,Rolls-1),WildBase=offset,Start=start,
   P=mon,Id=Field.ID,Script=Script,Kind="FOE",Note="按现场遇敌表预测。只尝试选定目标，成功后核对实际个体。"};
  return f==null||f.Allow(result)?result:null;
 }
 HashSet<int> shadowMisses5;
 internal IEnumerable<Target> WildRows(Filter f,int min,int max){
  if(!WildList||min>max)yield break;
  bool replay=clockReplayWalk5&&!clockStepTable5&&IsAlignedWalk5(clockReplayRow5)&&
    clockReplayRow5.Advance>=min&&clockReplayRow5.Advance<=max&&(f==null||f.Allow(clockReplayRow5));
  if(Still
#if GEN345
     ||RippleSite5&&BirdSlot==0&&(waterStopped||nearWaterStill)
#endif
  ){
   if(replay)yield return clockReplayRow5;
   if(Sample!=null&&(!replay||Sample.Advance!=clockReplayRow5.Advance)&&Sample.Advance>=min&&Sample.Advance<=max&&(f==null||f.Allow(Sample)))yield return Sample;
   yield break;
  }
  if(f!=null){
   if(f.Species!=null&&!Area.Species.Any(f.Species.Contains))yield break;
   if(!f.AcceptIV(Field.IV))yield break;
  }
  ulong start=Gen5.Jump(Field.Seed,min),before=Gen5.Jump(start,Cal-3);
  // A shiny charm may select the same PID on consecutive starting draws.
  // A different monster/slot at the same PID must remain selectable.
#if GEN345
  // For a freshly measured B2W2 shadow, the feather check occurs
  // before the lead check. Anchor to the first slot, before charm rerolls.
  // If the live sample does not agree, do not extrapolate the gate.
  bool checkShadow=ShadowSite5&&shadowMisses5!=null&&!Area.BW&&Area.Kind==2&&
   Sample!=null&&Sample.P!=null&&Cal>=4&&Model&&
   Area.Percent(Gen5.Jump(Sample.Start,Cal-3))<20;
#endif
  bool steps=NormalSteps&&(Area.Kind==0||PlainSurf5&&Area.Kind==3);
  bool fresh=steps&&stepGrace&&!Area.BW&&Area.Rate==1&&moveRate==13;
  int[] gates=new int[8];
  if(fresh){
   for(int j=1;j<=6;j++)gates[(min-j)&7]=Area.Percent(Gen5.Jump(Field.Seed,min+Cal-stepCalls+2-j));
  }
  Target last=null,previous=null;
  for(int i=min;i<=max;i++,start=Gen5.Next(start),before=Gen5.Next(before)){
   if((i&2047)==0)ScanCheck(i);
   if(steps){
    int gate=Area.Percent(StepGate(before));
    if(fresh)gates[i&7]=gate;
    if(replay&&i==clockReplayRow5.Advance){yield return clockReplayRow5;continue;}
    // The sample is proof only for the captured stream. A proposed
    // clock cannot inherit a free encounter at that same row number.
    if((clockStepTable5||requireBothStepCosts||i!=Sample.Advance)&&(gate>moveRate||fresh&&!OpenStep(gate,gates[(i-2)&7],gates[(i-4)&7],gates[(i-6)&7],i+Cal-stepCalls)))continue;
    if(requireBothStepCosts&&Area.Percent(stepCalls==5?Gen5.Next(before):before)>moveRate)continue;
   }
#if GEN345
   if(firstWave5!=null&&!OfferWave5(i))continue;
   // Only exclude inputs rejected at the bound event during calibration.
   if(ShadowSite5&&shadowMisses5!=null&&shadowMisses5.Contains(i))continue;
   if(checkShadow&&i!=Sample.Advance&&Area.Percent(before)>=20)continue;
#endif
   Target t=Forecast(Area,before,start,i,Cal,f);
   if(t==null)continue;
   if(Rolls>1&&((last!=null&&i-last.Advance<3&&last.Matches(t))||(previous!=null&&i-previous.Advance<3&&previous.Matches(t))))continue;
   previous=last;last=t;
   yield return t;
  }
 }
}

