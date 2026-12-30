#if GEN345
using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;

// A water phenomenon is a live field event. A local forecast has no reboot plan.
sealed partial class Hunt {
 internal bool RippleSite5 {
  get {
   if(Field==null||Field.RippleDirection==null||Route==null||!Wild)return false;
   if(Route.Surf)return Script==Field.RippleDirection+":18:0;wait:480:0";
   return Route.Rod&&Route.Name.Contains("波纹")&&Script==global::Route.AutoCast;
  }
 }
 internal bool RippleModel5 {
  get {return RippleSite5&&Sample!=null&&WildList&&Area.Kind==(Route.Surf?4:6);}
 }
 // Timing for one calibrated surf entry. The game consumes RNG both during
 // a turn and while moving onto the water effect. Record the idle cadence,
 // then subtract the measured input latency before issuing the direction.
 int entryTicks5=-1,entryIdle5;
 WaveTimeline5 firstWave5;
 sealed class WaveTimeline5 {
  internal readonly int[] At;
  internal readonly HashSet<int> Reached=new HashSet<int>();
  internal int Last {get{return At[At.Length-1];}}
  internal WaveTimeline5(string data){
   string[] parts=data.Split(' ');
   const string invalid="水面乱数记录不完整，请重新读取。";
   Pilot.Require(parts.Length>=3&&parts.Length<=1027&&parts.Length%2==1&&parts[0]=="WAVE5",invalid);
   int end;
   Pilot.Require(int.TryParse(parts[parts.Length-1],out end)&&end>0&&end<=8193,invalid);
   At=new int[end];
   int previous=-1,begin=0;
   for(int j=1;j<parts.Length;j+=2){
    int n,limit;
    Pilot.Require(int.TryParse(parts[j],out n)&&n>previous&&n<=4000000,invalid);
    Pilot.Require(int.TryParse(parts[j+1],out limit)&&limit>begin&&limit<=end,invalid);
    Reached.Add(n);
    while(begin<limit)At[begin++]=n;
    previous=n;
   }
   Pilot.Require(begin==end,invalid);
  }
  internal int Deficit(int wanted){
   for(int k=At.Length-1;k>=0;k--)if(At[k]<=wanted)return wanted-At[k];
   return -1;
  }
  internal IEnumerable<KeyValuePair<int,int>> Press(int wanted,int lead){
   int left=Array.IndexOf(At,wanted);
   if(left<0||lead<0)yield break;
   int last=Array.LastIndexOf(At,wanted);
   int from=Math.Max(0,left-lead),to=last-lead;
   if(to<from)yield break;
   // The update immediately before the field action can be one video
   // frame earlier or later, depending on the phase of the input loop.
   int middle=(from+to)/2;
   var used=new HashSet<int>();
   foreach(int at in new[]{from,middle,to,from-1,to+1}){
    if(at<0||at>=At.Length||!used.Add(at))continue;
    int n=At[at],hold=at-Array.IndexOf(At,n);
    if(hold<1300)yield return new KeyValuePair<int,int>(n,hold);
   }
  }
 }
 void ResetWave5(){firstWave5=null;entryTicks5=-1;entryIdle5=0;}
 void ReadWaveTiming5(){
  if(!RippleModel5||!Route.Surf||BirdSlot!=0||Still||Sample.Advance!=0||entryTicks5<1||entryTicks5>48)return;
  var chart=WaveChart5(0,0,0);
  if(chart==null||chart.At[0]!=0||chart.At.Length<=entryTicks5)return;
  int moved=chart.At[entryTicks5];
  if(Cal-moved<3||Cal-moved>8)return;
  firstWave5=chart;entryIdle5=moved;
 }
 WaveTimeline5 WaveChart5(int target,int turns,int path,int delay=0){
  Check();
  var text=TryRipple5(target,0,"CHART "+turns+" "+path+" "+delay+" ");
  Check();
  return text=="BLOCKED"?null:new WaveTimeline5(text);
 }
 bool OfferWave5(int n){
  // Only exclude gaps measured at this exact origin. Do not infer a
  // periodic stride beyond the recorded interval or for a different route.
  return firstWave5==null||n==0||n+entryIdle5>firstWave5.Last||firstWave5.Reached.Contains(n+entryIdle5);
 }
 Target ResolveWave5(Target goal,WaveTimeline5 route,int required){
  if(route==null)return null;
  foreach(var point in route.Press(required,entryTicks5)){
   Check();
   Target actual;
   try{actual=Probe(point.Key,point.Value);}
   catch(SkippedFrameException){Check();continue;}
   catch(NoEncounterException){Check();continue;}
   Check();
   if(goal.Matches(actual)&&actual.Advance+Offset(Field,actual)==goal.Advance+goal.Offset){
    actual.Note="波纹冲浪已核对所选个体和实际生成帧。";
    return actual;
   }
  }
  return null;
 }
 Target EnterRipple5(Target goal){
  bool success=false;
  try{
   Check();
   int wanted=goal.Advance+entryIdle5;
   Report("正在核对原波纹的进入时机");
   WaveTimeline5 natural=wanted<firstWave5.Last?firstWave5:WaveChart5(wanted,0,0);
   if(natural==null)throw Miss(goal,"找不到原波纹附近的快照。");
   var hit=ResolveWave5(goal,natural,wanted);
   if(hit!=null){success=true;return hit;}
   Check();
   int gap=natural.Deficit(wanted);
   if(wanted>=8&&gap>=0&&natural.Last>=wanted){
    Report("水面乱数有偏差，正在从附近快照重试原目标。");
    // Start with the measured deficit. Actual turns may themselves change
    // the timing of an NPC. Remeasure that branch before moving into water.
    var counts=new[]{gap,gap+1,gap-1,2,3,4,1}.Where(n=>n>0&&n<=12).Distinct().ToArray();
    int limit=Array.FindLastIndex(natural.At,n=>n<=wanted)+1;
    var seen=new HashSet<Tuple<int,int,int>>();
    foreach(int slack in new[]{6,22,0,-1}){
     foreach(int path in new[]{0,1}){
      foreach(int turns in counts){
       Check();
       if(slack>0&&turns!=gap&&turns!=gap+1&&turns!=gap-1)continue;
       int delay=slack<0?0:Math.Max(0,limit-Math.Max(17,entryTicks5)-12*turns-slack);
       if(!seen.Add(Tuple.Create(path,turns,delay)))continue;
       var chart=WaveChart5(wanted,turns,path,delay);
       try{
        hit=ResolveWave5(goal,chart,wanted);
        if(hit!=null){success=true;return hit;}
       }finally{
        if(!success&&chart!=null&&p.Live&&p.Responsive&&!Stopped)p.Call("CLEAR_BRANCH");
       }
      }
     }
    }
   }
   throw Miss(goal,"附近人物跳过了原波纹的进入时机。");
  }finally{if(!success&&p.Live&&p.Responsive)Back();}
 }
 string TryRipple5(int advance,int phase,string plan="") {
  try{
   Check();
   var request=String.Format(System.Globalization.CultureInfo.InvariantCulture,
    "TRY FOE {0} {1} WAVE5 {2} {3} {4} {5} {6} {7}",advance,phase,Field.LiveMap,
    Field.LiveX,Field.LiveY,Field.RippleX,Field.RippleY,plan+Script);
   var reply=p.Call(request);
   if(plan.Length==0&&Sample==null&&Route.Surf){
    int at=reply.LastIndexOf(" WAVE5:",StringComparison.Ordinal),lead;
    if(at>=0&&int.TryParse(reply.Substring(at+7),out lead))entryTicks5=lead;
   }
   return reply;
  }catch(IOException ex){
   Check();
   if(ex.Message.Contains("WAVE5_ANGLE"))throw new WildMiss("请面朝相邻的波纹，再读取当前位置。");
   if(ex.Message.Contains("WAVE5_GONE"))throw new WildMiss("原来的波纹已消失或换了位置，已停止。");
   if(ex.Message.Contains("WAVE5_MOVED")||ex.Message.Contains("WAVE5_INVALID"))
    throw new WildMiss("波纹与站位不匹配，请靠近波纹后重新读取。");
   throw;
  }
 }
 internal bool RippleInput5(string input) {
  return RippleSite5&&input!=null&&(input==Route.InputFor(p.Code)||input==Script);
 }
 internal string ShadowRangeNote5(Filter filter,int limit,Func<bool> cancel){
  string prefix="鸟影 "+filter.From.ToString("N0")+"～"+filter.To.ToString("N0")+" 帧无结果，原表已保留。";
  if(!WildList||Area.Kind!=2||Still)return prefix+"本次只能核对试遇，请重新读取。";
  if(limit<=filter.To||limit>3000000)return prefix+"可扩大上限或放宽筛选。";
  var rule=KeepRule(filter);
  rule.From=filter.To+1;rule.To=limit;
  var old=CancelClock;
  try{
   CancelClock=()=>cancel()||old!=null&&old();
   ClockCheck(cancel);
   var next=WildRows(rule,rule.From,rule.To).FirstOrDefault();
   ClockCheck(cancel);
   if(next!=null)return prefix+"下一条预测在 "+next.Advance.ToString("N0")+" 帧，请调高上限。";
   return prefix+"主表范围内也没有，请放宽筛选。";
  }finally{CancelClock=old;}
 }
 internal NearPage LocalRipple5(Filter original,Func<bool> cancel,bool preferred){
  bool shadow=ShadowSite5;
  Pilot.Require(p.Held&&(shadow||RippleSite5)&&Sample!=null,shadow?"请在相邻鸟影旁重新读取。":"请停在波纹旁边，重新读取当前位置。");
  Pilot.Require(original.From>=0&&original.To>=original.From&&original.To<=3000000,"请检查搜索范围。");
  Stopped=false;ClockGroup=0;ClockCheck(cancel);
  var f=KeepRule(original);
  var page=new NearPage{Source=this,Anchor=Field,Rule=f,Preferred=false};
  var oldCancel=CancelClock;
  try{
   CancelClock=()=>cancel!=null&&cancel()||oldCancel!=null&&oldCancel();
   ClockCheck(cancel);
   if(shadow?(!WildList||Area.Kind!=2):!RippleModel5){
    // An uncalibrated site can only offer the real encounter already observed.
    if(Sample.Advance>=f.From&&Sample.Advance<=f.To&&f.Allow(Sample))page.Rows.Add(Sample);
   }else{
    foreach(var t in WildRows(f,f.From,f.To)){
     ClockCheck(cancel);
     if(page.Rows.Count==500){page.MoreFrom=t.Advance;break;}
     page.Rows.Add(t);
    }
   }
   ClockCheck(cancel);
   if(page.Rows.Count==0)page.Notice=shadow?"本次上限内没有符合条件的鸟影目标，已保留原列表。":"未搜索到";
   return preferred&&page.Rows.Count==0?null:page;
  }finally{CancelClock=oldCancel;}
 }

 internal static bool SameRippleOrigin5(Field a,Field b){
  return a!=null&&b!=null&&a.RippleDirection!=null&&a.RippleDirection==b.RippleDirection&&
   a.Ver==b.Ver&&a.Lang==b.Lang&&a.ID==b.ID&&a.Count==b.Count&&a.Seed==b.Seed&&a.Index==b.Index&&
   a.Charm==b.Charm&&a.IV.SequenceEqual(b.IV)&&
   (a.LiveEncounters==null?b.LiveEncounters==null:b.LiveEncounters!=null&&a.LiveEncounters.SequenceEqual(b.LiveEncounters))&&
   a.LiveMap==b.LiveMap&&a.LiveX==b.LiveX&&a.LiveY==b.LiveY&&
   a.RippleX==b.RippleX&&a.RippleY==b.RippleY&&a.StepSequence5==b.StepSequence5;
 }
 void CheckRippleOrigin5(Target selected){
  Check();
  Pilot.Require(RippleSite5&&selected.Id==Field.ID&&selected.Script==Script&&selected.Start==Gen5.Jump(Field.Seed,selected.Advance),
   "波纹或遇敌方式已改变，请重新读取。");
  try{
   var live=new Field(p.Call("BACK"));
   Check();
   Pilot.Require(SameRippleOrigin5(Field,live),"原波纹已改变，请站到波纹旁重新读取。");
  }finally{
   if(p.Live&&p.Responsive&&!p.Held)p.Hold();
  }
  Check();
 }
}
#endif
