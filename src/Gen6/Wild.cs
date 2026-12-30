using System;
using System.Linq;
using System.Collections.Generic;

static class WildPlaces {
 static readonly Dictionary<int,string> names=DB.Lines("wild-places.tsv").Select(l=>l.Split('\t')).ToDictionary(p=>int.Parse(p[0]),p=>p[1]);
 static readonly Dictionary<int,int> zones=DB.Lines("wild-kalos.tsv").Select(l=>l.Split('\t')).ToDictionary(p=>int.Parse(p[0]),p=>int.Parse(p[1]));
 // A site can be used from the generic method button only after X
 // and Y each have both localized, checked encounter records.
 static readonly HashSet<string> ambushSites=new HashSet<string>(
   DB.Lines("wild-views.tsv").Select(t=>t.Split('\t')).Where(a=>a.Length==6&&
      (a[2]=="灌木突袭"||a[2]=="落影突袭"||a[2]=="突袭"||a[2]=="沙土突袭"))
   .GroupBy(a=>a[2]+"|"+a[3]).Where(s=>new[]{"X|JP","X|EN","Y|JP","Y|EN"}.All(p=>s.Count(a=>a[0]+"|"+a[1]==p)==1))
   .Select(g=>g.Key));
 public static bool Confirmed(string kind,string place){
    return !string.IsNullOrEmpty(place)&&ambushSites.Contains(kind+"|"+ScentMap.Short(ScentMap.Area(place)));
 }
 // Several rooms share a map label. A cave fall cannot be triggered on
 // Victory Road's outdoor bridge, even if the map text is identical.
 // The set of rooms is checked against both local versions in tests.
 internal static bool AmbushRoom(string kind,int zone){
    switch(kind){
      case "灌木突袭":return zone==263||zone==279;
      case "落影突袭":return zone>=304&&zone<=307||zone==324||zone==326||zone==344||zone==345;
      case "突袭":return zone==323||zone==325||zone==327;
      case "沙土突袭":return zone==272;
      default:return false;
    }
 }
 public static int Kalos(int zone){int id;return zones.TryGetValue(zone,out id)?id:-1;}
 public static string Name(int id){string name;return names.TryGetValue(id,out name)?name:"";}
 public static int[] Local(Route method,int place,int rod=0){
    string label=Name(place);
    if(label==""||method.Kind=="朋友狩猎")return new int[0];
    string kind=method.WaterScent?"冲浪":method.Kind=="连锁钓鱼"&&rod>0?Route.RodName(rod):method.Kind;
    return Route.All.Where(r=>r.Task==0&&!r.Locked&&r.V==method.V&&r.Kind==kind&&r.Number>0&&ScentMap.Area(r.Place)==label)
       .Select(r=>r.Number).Distinct().OrderBy(n=>n).ToArray();
 }
}

// Each trial records a distinct input sequence at the same paused party menu.
// Species from the location table never generate rows without a checked trial.
sealed class WildPath {
 public int Species,Delay,Idle,Index,StartMoving,TinyAtMove,ToField,WaitingOnField,TinyAtExit,Legs;
 public int BeforeContact=-1,MenuPosition=-1;
 public Spread Generator;
}
partial class Hunt {
 readonly List<WildPath> paths=new List<WildPath>();
 // Time on the field can change the encounter independently of the stat
 // frame. Vary it at the same starting menu, never cross the selected axis.
 static readonly int[] intervals={0,38,112,204,298,410,524,648,782,920,1068,1218,1370};
 // One optional pass on the verified west bank only. Interleave the 12
 // unsampled waits without increasing the duration of the initial search.
 internal static readonly int[] bankIntervals=intervals.Concat(intervals.Zip(intervals.Skip(1),(a,b)=>(a+b)/2)).ToArray();
 bool Route21Rod{get{return Version==0&&Start!=null&&Start.MapId==100&&Start.Zone==283&&
       trial!=null&&trial.OrdinaryRod&&Start.Rod==446&&trial.Kind=="好钓竿";}}
 int[] SampleTimes{get{return Route21Rod?bankIntervals:intervals;}}
 public bool MoreCasts{get{return Route21Rod&&attempt+1>=intervals.Length&&CanSample;}}
 int idle,attempt,location=-1;
 string measuring="";
 bool charm;
 public int Wanted;
 public bool HasWild{get{return HasTrial&&trial.Task==0&&paths.Count>0;}}
 public int[] LocalWild{get;private set;}
 public bool Measured(int id){return paths.Any(p=>p.Species==id);}
 public bool CanSample{get{return Ready&&HasWild&&trial.FromField&&trial.Kind!="连锁钓鱼"&&attempt+1<SampleTimes.Length;}}
 public Route LocalGuide(Route chosen){
    if(chosen==null||!HasWild||chosen.Task!=0||chosen.V!=Version||chosen.Kind!=trial.Kind)return chosen;
    if(chosen.Berry)return Route.All.FirstOrDefault(r=>r.V==Version&&r.Berry&&r.Number==Species)??chosen;
    if(chosen.Kind!="骑乘"&&!chosen.Approach&&!chosen.OrdinaryRod)return chosen;
    var area=WildPlaces.Name(location);
    return Route.All.FirstOrDefault(r=>r.V==Version&&r.Task==0&&r.Kind==trial.Kind&&ScentMap.Area(r.Place)==area)??chosen;
 }
 // A method button may be backed by the first species in the catalogue.
 // A logged wild result must instead refer to its observed map and path.
 internal static string FieldRecord(Route chosen,Target t,int id){
    if(chosen.Task!=0||t==null||t.Path==null||t.P==null||t.P.Species!=t.Path.Species)
       return chosen.ToString();
    string area=WildPlaces.Name(id);
    string place=area==""?"当前现场":area;
    if(!chosen.Fishing&&area!=""&&ScentMap.Area(chosen.Place)==area)place=chosen.Place;
    return DB.Name(t.P.Species)+"   ·   "+chosen.DisplayKind+"   /   "+place;
 }
 internal string RecordSource(Route chosen,Target t){
    return HasWild&&trial.Kind==chosen.Kind&&chosen.V==Version&&t!=null&&paths.Contains(t.Path)?
       FieldRecord(chosen,t,location):chosen.ToString();
 }
 internal string RecordKey(Target t){
    if(!HasWild||Start==null||t==null||t.P==null||t.Path==null||!paths.Contains(t.Path))return Key;
    return trial.Kind+" · "+DB.Name(t.P.Species)+" · "+Start.Index+" +"+t.Path.Delay;
 }
 public string WildTitle{get{
    string area=WildPlaces.Name(location);
    return trial.DisplayKind+" · "+(area==""?"当前现场":ScentMap.Short(area))+" · 实测 "+paths.Count+" 种"+(trial.Fishing&&spread!=null?" · 本竿 "+spread.Rolls+" 次判定":"");
 }}
 public string WildStatus{get{
    if(Wanted>0&&!Measured(Wanted)){
       if(trial.Berry){
          var type=Route.All.FirstOrDefault(r=>r.V==Version&&r.Berry&&r.Number==Wanted);
          return "这棵树实测为"+DB.Name(Species)+"，已保留原目标"+DB.Name(Wanted)+"。"+(type==null?"请换一棵树。":"需要"+type.Place+"。");
       }
       if(!LocalWild.Contains(Wanted))return "当前地点的"+trial.DisplayKind+"资料中没有"+DB.Name(Wanted)+"。可在当地种类中重新选择。";
       if(MoreCasts)return "尚未遇到"+DB.Name(Wanted)+"。可点「继续试钓」再测剩余时机，或切回已测种类。";
       return "尚未遇到"+DB.Name(Wanted)+"。"+(CanSample?"可从原位置继续试测。":trial.OrdinaryRod?"已保留本次实测。请恢复手动，稍等或换个岸边位置再读。":"已保留其他种类。可换方向，或确认所在分区和楼层后再读。");
    }
    if(paths.Any(p=>(Wanted==0||Wanted==p.Species)&&p.Generator.AbilityUnresolved))
       return "本次样本还不能确定是否解锁隐藏特性，仅列两种情况下特性都相同的帧。";
    return WildTitle+"。"+(CanSample?"点击种类选帧，待测种类可继续试测。":"选择目标帧开始刷取。");
 }}
 void RememberPath(){
    if(trial.Task!=0)return;
    if(!Measured(Species))paths.Add(new WildPath{Species=Species,Delay=Delay,Generator=spread,Idle=idle,Index=attempt+1,
       StartMoving=moveMt,TinyAtMove=moveTiny,ToField=exitMt,WaitingOnField=fieldWait,TinyAtExit=exitTiny,Legs=moveLegs,BeforeContact=beforeContact,MenuPosition=closingMenu});
    LocalWild=trial.Berry?new[]{Species}:paths.Select(p=>p.Species).Concat(WildPlaces.Local(trial,location,Start.Rod)).Distinct().ToArray();
 }
 public void SampleWild(){
    if(!CanSample||!AtStop())throw new InvalidOperationException("当前无法继续试测，请重新读取。");
    var now=Current();
    if(!SameTrial(now))
       throw new Exception("原读取点已变化，未继续试测。");
    Ready=false;attempt++;idle=SampleTimes[attempt];
    MeasureTrial();
 }
 public void SeekWild(bool addOne){
    CheckReviewedRead();
    bool requested=Wanted>0&&!Measured(Wanted);
    if(requested&&!LocalWild.Contains(Wanted))return;
    if(!requested){if(addOne&&CanSample)SampleWild();return;}
    try{
       int end=attempt+1<intervals.Length?intervals.Length:SampleTimes.Length;
       while(CanSample&&attempt+1<end&&!Measured(Wanted)){
          Check();
          measuring="寻找 "+DB.Name(Wanted)+" · 路线 "+(attempt+2)+" / "+end+"，已核实 "+paths.Count+" 种。";
          tell(measuring);
          SampleWild();
          if(!trial.SeekSpecies)break;
       }
    }finally{measuring="";}
 }
 List<Target> WildRows(Filter f){
    var list=new List<Target>();
    foreach(var plan in paths){
       if(Wanted>0&&Wanted!=plan.Species)continue;
       foreach(var t in plan.Generator.Rows(Start,plan.Delay,f).Take(1500)){
          t.Path=plan;list.Add(t);
       }
    }
    return list.OrderBy(t=>t.Advance).ThenBy(t=>t.Path.Index).Take(1500).ToList();
 }
 void ChoosePath(Target t){
    if(!HasWild)return;
    var plan=t.Path;
    if(plan==null||!paths.Contains(plan)||Wanted>0&&Wanted!=plan.Species||t.P==null||plan.Species!=t.P.Species)
       throw new Exception("目标不属于本次实测路线，请重新选择。");
    Species=plan.Species;Delay=plan.Delay;idle=plan.Idle;spread=plan.Generator;
 }
}
partial class Pilot {
 bool WildList{get{return ready&&hunt.HasWild;}}
 void AnotherWild(){
    if(busy||!WildList||!hunt.CanSample||!ActionsOpen||!MatchingRead)return;
    ReadCriteria();
    var active=hunt;
    runCaption="正在从原停手位置试测其他种类";
    Submit(()=>active.SeekWild(true),()=>{desc.Text=active.WildTitle;RefreshRows();});
 }
}
