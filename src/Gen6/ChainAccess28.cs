using System;
using System.Linq;
using System.Windows.Forms;

// Read-only support has its own approvals. It must never add sites to the
// execution catalogue or grant access to Calibrate, Execute or WatchBattle.
static class ChainAccess28 {
 internal static bool Eligible(Route r,int language){
    if(r==null||r.Task!=0||r.Locked||r.CanRead||language!=1&&language!=2)return false;
    if(r.Kind=="宝可追踪")return Radar45.Approved(r,language);
    if(r.Kind=="图鉴导航")return DexNav28.Approved(r,language);
    return false;
 }
 internal static Route First(int version,int language,string kind){
    if(kind!="宝可追踪"&&kind!="图鉴导航")return null;
    return Route.All.FirstOrDefault(r=>r.V==version&&r.Kind==kind&&Eligible(r,language));
 }
 internal static bool AtMap(Route r,Save save,State now){
    if(r==null||save==null||save.Player==null||now==null||now.Player==null||
       save.Player.V!=r.V||now.Player.V!=r.V||now.Player.Language!=save.Player.Language||
       now.Player.Id!=save.Player.Id||now.Player.Gender!=save.Player.Gender||now.Player.OT!=save.Player.OT||
       !Eligible(r,now.Player.Language)||now.Party==null||now.Party.Length==0||now.Party[0]==null||SiteReview.Field(now,r)!=SiteReview.Area(r))return false;
    if(r.Kind=="宝可追踪")return now.MapId==74&&now.Zone==275;
    return r.Kind=="图鉴导航"&&DexNav28.CanReadMap(r,save,now);
 }
}
partial class Pilot {
 bool HelperOnly28{get{return page==0&&selected!=null&&selected.V==v&&ChainAccess28.Eligible(selected,GuideLanguage);}}
 bool LocateHelper28{get{return CheckedAreas.Length!=0||HelperOnly28;}}
 bool OnHelperMap28{get{return HelperOnly28&&!checkingPlace&&!String.IsNullOrEmpty(fieldPlace)&&fieldPlace==SiteReview.Area(selected);}}
 bool CanAssist28{get{
    if(busy||!opened||exit||game==null||save==null||page!=0||selected==null||selected.V!=v||
       selected.Locked||!selected.Chain||checkingPlace||save.Player.V!=v)return false;
    if(selected.Kind=="连锁钓鱼")return ActionsOpen;
    return watching==null&&!ready&&rows.Count==0&&OnHelperMap28;
 }}
 string HelperTitle28{get{return selected.Kind=="宝可追踪"?"追踪助手":"导航助手";}}
 string HelperNote28(){
    string place=SiteReview.Area(selected);
    if(!opened||save==null)return "载入存档后前往"+place+"，打开"+HelperTitle28+"可读取现场。";
    if(checkingPlace)return "正在核对当前地点。";
    if(!OnHelperMap28)return (fieldLabel==""?"未确认当前地图。":"当前在"+fieldLabel+"。")+"请到"+place+"，打开"+HelperTitle28+"时会自动核对。";
    return selected.Kind=="宝可追踪"?"在普通草丛起链后，在草丛中央打开背包的道具页。请核对连锁数和音乐，再读取闪草候选位置。":
       "在下屏打开图鉴导航，停在"+DB.Name(selected.Number)+"的搜寻页面。读取时暂停，请手动核对连锁数。";
 }
 void ClearAssistant28(string why){
    if(chainWindow!=null&&!chainWindow.IsDisposed)chainWindow.ClearObservation28(why);
 }
 // All calls to the core stay on its worker. The form and all session
 // references must still be the same on return, even after a failed read.
 void ReadAssistant28(string kind,Action<State> radar){
    var form=chainWindow;var choice=selected;var owner=save;var live=game;
    if(form==null||form.IsDisposed||form.Disposing)return;
    if(!CanAssist28||!HelperOnly28||choice.Kind!=kind){
       if(!busy)form.ClearObservation28("当前地点或任务已变化，请核对地点再读取。");
       return;
    }
    int generation=placeGeneration;
    Func<bool> current=()=>form==chainWindow&&!form.IsDisposed&&!form.Disposing&&choice==selected&&
        owner==save&&game==live&&opened&&!exit&&page==0&&paused&&generation==placeGeneration;
    State observation=null;
    DexNav28.Reading reading=null;
    runCaption=kind+" · 正在读取现场";
    Submit(()=>{
       if(live!=game||exit||!opened||live.Frame==null||Hunt.FightMenu(live.Frame))
          throw new InvalidOperationException("请在战斗外打开对应界面，再读取现场。");
       byte[] point=live.Snapshot();
       if(kind=="宝可追踪")observation=Radar45.Read(choice,owner,point,live.Frame);
       else reading=DexNav28.Read(choice,owner,point,live.Frame);
    },()=>{
       if(!current())return;
       if(reading!=null)form.ShowNav28(reading);
       else if(observation!=null&&radar!=null)radar(observation);
       else {form.ClearObservation28("没有读到有效记录，请核对站位。");return;}
       Status("游戏已暂停。请在"+HelperTitle28+"中核对本次读数。");
    },ex=>{if(current())form.ClearObservation28(ex.Message);});
 }
}
