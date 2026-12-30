using System;
using System.Collections.Generic;
using System.Linq;

// A working RNG model, an old stop picture and a checked walk are different
// facts. Only the last one, with an exact match, can open the actions in Pilot.
// GuideProof binds each index to the walks, saves and encounter logs.
static partial class SiteReview {
 public const string Pending="站位未复核";
 public const string Unavailable="未开放刷取";
 public const string Language="需日语或英语";
 public const string Locked="锁闪";
 static string Key(int v,int language,string kind){
    return v+"|"+language+"|"+kind;
 }
 static readonly Dictionary<string,string[]> areas=Load();
 static Dictionary<string,string[]> Load(){
    return DB.Lines("wild-views.tsv").Select(s=>s.Split('\t'))
      .Where(c=>StationScene.Walked(c[4]))
      .GroupBy(c=>Key(Array.IndexOf(DB.Games,c[0]),c[1]=="JP"?1:c[1]=="EN"?2:0,c[2]))
      .ToDictionary(g=>g.Key,g=>g.Select(r=>SiteArea(r[2],r[3])).Distinct().ToArray());
 }
 static readonly string[] none=new string[0];
 public static string[] Areas(int v,int language,string kind){
    string[] values;
    return (language==1||language==2)&&areas.TryGetValue(Key(v,language,kind),out values)?values:none;
 }
 public static string Area(Route r){return SiteArea(r.Kind,r.Place);}
 public static bool IsVisit(Route r){return r!=null&&(r.Task==0||r.Task==1||r.Task==2);}
 public static string MapName(int id){return ScentMap.Short(WildPlaces.Name(id));}
 public static bool Reviewed(Route r,int language,string actual=null){
    if(!IsVisit(r)||language!=1&&language!=2)return false;
    if(r.Task==2)return Nursery.Reviewed(r,language);
    if(r.Task==1){
       var scene=StationScene.For(r,0,0,language);
       return scene!=null&&!scene.PositionOnly&&scene.WalkInfo.Length>0;
    }
    if(r.Berry){
       var picture=StationScene.For(r,0,0,language);
       if(picture==null||!StationScene.Walked(picture.File))return false;
    }
    // Never authorize a fallback example from another road.
    return Areas(r.V,language,r.Kind).Contains(actual??Area(r));
 }
 public static string Block(Route r,int language,string actual=null){
    if(!IsVisit(r))return "";
    if(r.Locked)return Locked;
    if(language!=1&&language!=2)return Language;
    if(!Reviewed(r,language,actual))return Pending;
    return r.CanRead?"":Unavailable;
 }
 // Catalogue selection is not permission to operate on the running game.
 // Water Scent has one catalogue row covering all surf areas.
 public static string Catalogue(Route r,int language){
    if(r!=null&&(r.WaterScent&&r.Place=="冲浪中"||r.Scent&&r.Place==ScentMap.Auto)&&Areas(r.V,language,r.Kind).Length>0)
       return Block(r,language,Areas(r.V,language,r.Kind)[0]);
    return Block(r,language);
 }
 public static string Explain(Route r,string reason){
    if(reason==Locked)return r.Reason;
    if(reason==Language)return "这个来源只核对过日语和英语，当前存档暂不开放自动刷取。";
    if(reason==Unavailable)return "尚未验证自动刷取流程，已停用读取和刷取。";
    if(reason!=Pending)return reason;
    if(r.Scent||r.Smash)return "这个地点还没有实走和实遇记录，请在已复核地点中选择。";
    if(r.Task==1&&r.Number==249&&r.Place=="海紫堇")return "只复核了水下的一段路，尚未从水面潜入核实。读取和刷取已停用。";
    return "还没有完整的实走记录。读取和刷取已停用，可继续手动操作。";
 }
 // Only explicitly matched field sections are usable. Kalos has two
 // separate zones with the Route 21 label. The walk reached the west bank.
 public static string Field(State state){
    if(state==null||state.Player==null)return "";
    if(state.Player.V<2&&(state.MapId==100&&state.Zone!=283||state.MapId==74&&state.Zone!=275))return "";
    return MapName(state.MapId);
 }
 public static bool AtSite(Route r,int language,State s,string requested){
    if(r==null||s==null||s.Player==null||s.Player.V!=r.V||s.Player.Language!=language)return false;
    if(r.Task==2)return Block(r,language)==""&&s.NurseryInfo!=null&&s.MapId==s.NurseryInfo.Map&&s.NurseryInfo.Map==DayCareInfo.MapFor(r)&&s.NurseryInfo.InFront;
    if(r.Task==0){
       string actual=Field(s,r);
       return actual!=""&&actual==requested&&Block(r,language,actual)=="";
    }
    if(r.Task!=1||Block(r,language)!="")return false;
    // The overworld location remains the city of takeoff, including
    // while the player is answering the question in the sky.
    if(r.Place=="高空")return r.V>=2&&
       ((r.Number==641||r.Number==642||r.Number==645)&&s.MapId==192||
        (r.Number==483||r.Number==484||r.Number==487)&&s.MapId==174);
    return s.MapId>=0&&MapName(s.MapId)==Area(r);
 }
 public static void Require(Route r,Save save,State s,string requested){
    if(save==null||r==null||save.Player.V!=r.V||s==null||s.Player==null||s.Player.Id!=save.Player.Id||
       s.Player.OT!=save.Player.OT||s.Player.Gender!=save.Player.Gender||!AtSite(r,save.Player.Language,s,requested))
       throw new SiteChangedException(s);
 }
}
sealed class SiteChangedException:InvalidOperationException {
 public readonly State Observed;
 public SiteChangedException(State s):base("当前地图、分区或训练家与已复核站位不符，已停止。请核对游戏位置。"){Observed=s;}
}

partial class Pilot {
 bool MatchingRead{get{return !Visit||hunt!=null&&hunt.MatchesReview(selected,save,fieldPlace);}}
}

partial class Hunt {
 Route approvedRoute;
 Save approvedSave;
 string approvedPlace;
 public void BindReview(Route r,Save save,string place){
    if(!SiteReview.IsVisit(r)||save==null||save.Player.V!=Version||r.V!=Version||
       SiteReview.Block(r,save.Player.Language,place)!=""||r.Missing(save)!="")
       throw new InvalidOperationException("当前站位或条件尚未核实，未启动刷取。");
    approvedRoute=r;approvedSave=save;approvedPlace=place;
 }
 public bool MatchesReview(Route r,Save save,string place){
    return SameReviewedRoute(r)&&approvedSave==save&&approvedPlace==place&&
      SiteReview.AtSite(r,save.Player.Language,Start,place)&&Start.Player.Id==save.Player.Id&&
      Start.Player.Gender==save.Player.Gender&&Start.Player.OT==save.Player.OT;
 }
 void CheckReview(Route r,State observed){
#if !STANDALONE
    // Development probes exercise candidate routes to collect evidence.
    // Pilot always binds a verified choice before invoking an encounter.
    if(approvedRoute==null)return;
#endif
    if(approvedRoute==null||approvedRoute!=r)throw new InvalidOperationException("没有对应的站位复核记录，未发送输入。");
    SiteReview.Require(r,approvedSave,observed,approvedPlace);
 }
 void CheckReviewedRead(){
    if(approvedRoute!=null)CheckReview(approvedRoute,Start);
#if STANDALONE
    else if(HasTrial||ScentPlace!=null||Species!=0)throw new InvalidOperationException("请先在已复核站位读取目标。");
#endif
 }
}

