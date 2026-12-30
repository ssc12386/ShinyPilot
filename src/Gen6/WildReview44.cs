using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

sealed partial class StationScene {
 // Both pictures come from the very same reload. Never use a picture
 // from a different method, release, language or location as a fallback.
 internal StationScene BeforeMenu(Route r){
    if(r==null||r.Task!=0||WalkInfo.Length==0)return null;
    bool door=r.Kind=="落影突袭"&&File.StartsWith("stop-wild-",StringComparison.Ordinal)&&
       File.EndsWith("-shadow-104.png",StringComparison.Ordinal);
    if(!door&&!(r.Scent&&File.StartsWith("stop-horde-")||r.Smash&&File.StartsWith("stop-smash-")))return null;
    string name="field44-"+File;
    using(var s=DB.Open(name))if(s==null)return null;
    if(door)return new StationScene(name,"进洞画面","先看前方地面上的黑影。没有黑影就出洞再进。",Credit);
    return new StationScene(name,"站位实拍",r.Smash?"从这里靠近面前的岩石并调查。":"在这里打开队伍，选中甜甜香气。",Credit);
 }
}

static class WildGuide44 {
 internal static Route[] Colours(int v,int language){
    return Route.All.Where(x=>x.V==v&&x.Berry&&!x.Locked&&SiteReview.Catalogue(x,language)=="")
       .GroupBy(x=>x.Number).Select(group=>group.First()).OrderBy(x=>x.Number).ToArray();
 }
 internal static void Add(Form host,bool choose,Route r,int language,StopPicture preview,
    Label title,Label location,Label details,bool pair){
    int y=host.ClientSize.Height-58;
    if(pair){
       string label=r.Kind=="落影突袭"?"进洞画面":"站位实拍";
       var select=UI.Combo(host,choose?254:140,y,choose?125:227,new[]{"停手画面",label});
       select.Name="fieldPhoto";select.AccessibleName="切换"+label+"与停手画面";
       select.SelectedIndexChanged+=(s,e)=>preview.SetRoute(r,0,0,language,select.SelectedIndex==1);
    }else if(!choose&&r.Berry){
       var fruit=Colours(r.V,language);
       int index=Array.FindIndex(fruit,x=>x.Number==r.Number);
       if(index<0||fruit.Length<2)return;
       var select=UI.Combo(host,140,y,232,fruit.Select(x=>x.Place.Replace("7号道路 · ","")+"  ·  "+DB.Name(x.Number)).ToArray());
       select.Name="berryPhoto";select.AccessibleName="按树果颜色查看站位";select.SelectedIndex=index;
       select.SelectedIndexChanged+=(s,e)=>{
          if(select.SelectedIndex<0)return;
          var other=fruit[select.SelectedIndex];
          var photo=StationScene.For(other,0,0,language);
          if(photo==null||photo.WalkInfo.Length==0)return;
          preview.SetRoute(other,0,0,language);
          title.Text=other.Title;
          location.Text=other.Kind+"   ·   "+other.Place+"   "+other.Level;
          details.Text=photo.ApproachText(other)+other.Instructions;
       };
    }
 }
}

// Site names alone are not enough in Kalos. The garden and the road,
// two floors inside a cave and the bridge/indoor ambush share labels.
static partial class SiteReview {
 internal static string SiteArea(string kind,string place){
    if(kind=="朋友狩猎"&&place=="奇楠市 · 朋友狩猎")return kind;
    return ScentMap.Short(ScentMap.Area(place??""));
 }
 public static string Field(State s,Route chosen){
    var label=Field(s);
    if(label==""||chosen==null||chosen.Task!=0)return label;
    if(chosen.V!=s.Player.V)return "";
    if(chosen.V>=2)return label;
    if(chosen.Kind=="树果摇动")return s.Zone==352&&s.MapId==38?label:"";
    if(chosen.Kind=="朋友狩猎")return s.Zone==354&&s.MapId==148?label:"";
    if(chosen.Kind=="洞穴"&&s.MapId==56&&s.Zone!=305)return "";
    if(chosen.Approach){
       bool matched=chosen.Kind=="落影突袭"?
          (s.MapId==56&&s.Zone==306||s.MapId==104&&s.Zone==324||
           s.MapId==132&&s.Zone==304||s.MapId==140&&s.Zone==344):
          chosen.Kind=="突袭"?s.Zone==327&&s.MapId==104:
          chosen.Kind=="沙土突袭"?s.Zone==272&&s.MapId==66:
          s.MapId==34&&s.Zone==263||s.MapId==88&&s.Zone==279;
       return matched?label:"";
    }
    // The remaining XY methods with a reviewed route still require the
    // live submap to have the same place ID as the encounter catalogue.
    if(chosen.Walking||chosen.Scent||chosen.Smash)
       return WildPlaces.Kalos(s.Zone)==s.MapId?label:"";
    return label;
 }
}

partial class Hunt {
 sealed class MissedAmbush:Exception {
    internal MissedAmbush(string kind):base("没有触发"+kind+"，已停止。请靠近触发点或调整方向。"){}
 }
 // An empty pass has no menu, dialogue, new party member or new opponent.
 // Require two consistent field readings before restoring a nearby snapshot.
 bool ConfirmEmptyAmbush(uint[] seq){
    if(!trial.Approach||Start.MapId<0||Version>=2)return false;
    int last=moveMt;
    for(int i=0;i<2;i++){
       if(i==1)Run(50);
       if(FightMenu(game.Frame)||PssWalkNotice(game.Frame)||!QuickEntry.InMap(game.Frame,true)||!SaveMap())return false;
       var observed=Current();RequireField(observed);
       if(observed.Opponents.Any(m=>m!=null&&m.Shiny))return false;
       int pos=TrialAdvance(seq,new MT(observed).Take(8),seq.Length-8);
       if(pos<=last||pos>moveMt+512)return false;
       last=pos;
    }
    return true;
 }
 // A replay from the same main menu can reproduce the exact same wrong
 // encounter. Vary the split between menu/field time, keeping the chosen
 // PID, advance and route fixed. A verified offset gets its own search.
 static long MenuAttemptKey(int adjustment,int bias){
    return (((long)adjustment)<<32)+(uint)bias;
 }
 internal static int UnusedMenuBias(HashSet<long> tried,int requested,int adjustment,int fieldWait){
    int upper=Math.Max(0,Math.Min(60,fieldWait-12));
    int center=Math.Max(-60,Math.Min(upper,requested));
    for(int radius=0;radius<=120;radius++){
       int high=center+radius,low=center-radius;
       if(high<=upper&&tried.Add(MenuAttemptKey(adjustment,high)))return high;
       if(radius>0&&low>=-60&&tried.Add(MenuAttemptKey(adjustment,low)))return low;
    }
    throw new InvalidOperationException("附近可用的时机已核对完毕，已保留原目标。");
 }
 // XY may display a PSS introduction after the start of a long walk.
 // Do not treat a tutorial as an encounter or dismiss it with battle input.
 internal static bool PssWalkNotice(VideoFrame frame){
    if(frame==null)return false;
    int blue=0,gold=0,edges=0;
    for(int x=120;x<310;x+=10){
       var c=Pixel(frame,x,397);
       if(c.R<38&&c.G<79&&c.B>60&&c.B>c.G+24)blue++;
       c=Pixel(frame,x,420);
       if(c.R>175&&c.G>139&&c.B<120&&c.G>c.B+55)gold++;
    }
    for(int y=325;y<396;y+=8){
       var c=Pixel(frame,106,y);
       if(c.R>165&&c.G>165&&c.B>165)edges++;
    }
    return blue>=16&&gold>=16&&edges>=7;
 }
 void CheckWalkOverlay(){
    if(Version<2&&trial!=null&&trial.Directional&&PssWalkNotice(game.Frame))
       throw new InvalidOperationException("下屏弹出了玩家交流提示，已暂停移动。请关闭提示，回到原站位后重新读取。");
 }
 // A horde read has a fixed reference to its starting route. Filtering an
 // already measured group changes the display row only. Associate that row
 // with this hunt, without approving a route supplied by a different read.
 Route measuredHorde;
 internal Route MeasuredHorde(){
    if(ScentPlace==null||Start==null)throw new InvalidOperationException("尚未校准本次群战。");
    var r=new Route{Task=0,V=Version,Kind="群战",Place=ScentPlace,Number=Species};
    if(approvedRoute!=null){
       if(!approvedRoute.Scent||approvedRoute.V!=Version||SiteReview.Area(r)!=approvedPlace)
          throw new SiteChangedException(Start);
       SiteReview.Require(approvedRoute,approvedSave,Start,approvedPlace);
    }
    return measuredHorde=r;
 }
 bool SameReviewedRoute(Route r){
    return r!=null&&approvedRoute!=null&&(approvedRoute==r||
       r==measuredHorde&&r.Scent&&approvedRoute.Scent&&r.V==Version&&r.Number==Species&&
       r.Place==ScentPlace&&SiteReview.Area(r)==approvedPlace);
 }
}

partial class Pilot {
 string[] AvailableScentSites {
    get {
       var reviewed=SiteReview.Areas(v,GuideLanguage,"群战");
       return ScentMap.AreasFor(v).Where(s=>reviewed.Contains(ScentMap.Short(s))).ToArray();
    }
 }
 Route GuideForField(){
    string[] choices=CheckedAreas;
    if(choices.Length==0)return selected;
    string requested=SiteReview.Area(selected);
    string area=wantedWild>0&&choices.Contains(requested)?requested:
       choices.Contains(PreviewArea)?PreviewArea:choices.Contains(requested)?requested:choices[0];
    if(selected.Berry){
       int id=wantedWild>0?wantedWild:ready&&hunt!=null&&hunt.HasWild?hunt.Species:selected.Number;
       var colour=Route.All.FirstOrDefault(r=>r.V==v&&r.Berry&&r.Number==id&&!r.Locked);
       if(colour!=null&&SiteReview.Catalogue(colour,GuideLanguage)=="")return colour;
    }
    return new Route{V=v,Task=0,Kind=selected.Kind,Number=wantedWild,Place=area};
 }
}

// In X/Y the shadow on this tile is rolled on entering the room. The player's
// hat can cover it at the normal stopping point. Only use the unobstructed
// doorway for visual checks. Never change rooms once a row has been offered.
partial class Hunt {
 const int VictoryEntryLimit=12;
 bool victoryRefreshed;

 internal static bool VictoryTile(byte[] data,int off,int zone,int x,int y,int face){
    if(data==null||off<0||off>data.Length-84372||ScentMap.KalosZone(data,off)!=zone)return false;
    for(int k=0;k<2;k++){
       int p=off+(k==0?84132:84360);
       int facing=BitConverter.ToUInt16(data,p-(k==0?10:14));
       if(BitConverter.ToUInt16(data,p-(k==0?14:16))!=zone||
          (face<0?facing!=0&&facing!=1:facing!=face)||
          BitConverter.ToSingle(data,p)!=x*18+9||BitConverter.ToSingle(data,p+8)!=y*18+9)return false;
       if(k>0&&facing!=BitConverter.ToUInt16(data,off+84122))return false;
    }
    return true;
 }
 static bool VictoryTile(byte[] point,int zone,int x,int y,int face){
    var data=State.Unpack(point,true);
    return VictoryTile(data,State.RngOffset(data),zone,x,y,face);
 }
 static int VictoryTone(VideoFrame scene,int x,int y,int w,int h){
    int sum=0;
    for(int yy=y;yy<y+h;yy++)for(int xx=x;xx<x+w;xx++){
       var c=Pixel(scene,xx,yy);sum+=c.R+c.G+c.B;
    }
    return sum/(3*w*h);
 }
 // 1: localized shadow, 0: bare floor, -1: unknown scene. Check two
 // regions on the floor and three reference patches in the corridor.
 internal static int VictoryFloor(VideoFrame scene){
    if(scene==null||!QuickEntry.InMap(scene,true)||FightMenu(scene)||PssWalkNotice(scene))return -1;
    if(Math.Abs(VictoryTone(scene,173,64,12,9)-39)>3||
       Math.Abs(VictoryTone(scene,214,66,15,14)-25)>3||
       Math.Abs(VictoryTone(scene,175,86,40,18)-37)>3)return -1;
    int floor=VictoryTone(scene,192,70,12,8),core=VictoryTone(scene,197,72,6,4);
    if(floor>=22&&floor<=27&&core>=21&&core<=26)return 1;
    if(floor>=31&&floor<=34&&core>=29&&core<=32)return 0;
    return -1;
 }
 static bool ClearVictoryParty(State s){
    foreach(var m in s.Opponents)if(m!=null&&m.Shiny)return false;
    return true;
 }
 static bool SameVictoryPlayer(State here,State first){
    return first!=null&&here.Player.Id==first.Player.Id&&here.Player.Language==first.Player.Language&&
       here.Player.OT==first.Player.OT&&here.Player.V==first.Player.V&&here.MapId==104&&
       SameSlots(here.Party,first.Party)&&SameSlots(here.Opponents,first.Opponents)&&
       ClearVictoryParty(here);
 }
 void VictoryFieldScreen(){
    Check();
    if(FightMenu(game.Frame)||PssWalkNotice(game.Frame)||!QuickEntry.InMap(game.Frame,true))
       throw new Exception("没有认出冠军之路的地图画面，已保留现场。");
 }
 // Both location records must agree. On this doorway 0 means north and
 // 1 means south. Only accept a short step on this same verified column.
 bool VictoryArrived(State first,int zone,int x,int y,int facing,int shortY=-1){
    VictoryFieldScreen();
    var raw=State.Unpack(game.Snapshot(),true);var here=State.Read(raw);
    int o=State.RngOffset(raw);
    Check();
    if(SameVictoryPlayer(here,first)&&here.Zone==zone){
       if(VictoryTile(raw,o,zone,x,y,facing))return true;
       if(shortY>=0&&Math.Abs(y-shortY)==1&&VictoryTile(raw,o,zone,x,shortY,facing))return false;
    }
    throw new Exception("未到达预期的洞口或石柱，已停下。请对照站位图确认位置。");
 }
 void CrossVictoryDoor(State first,bool enter){
    VictoryFieldScreen();
    Run(22,enter?16:32);
    Run(330);
    for(int k=0;k<48&&!QuickEntry.InMap(game.Frame,true)&&!FightMenu(game.Frame)&&!PssWalkNotice(game.Frame);k++)Run(36);
    if(enter)VictoryArrived(first,324,44,72,0);
    else VictoryArrived(first,323,65,21,1);
 }
 void WalkVictoryTiles(State first,bool up){
    VictoryFieldScreen();
    int y=up?68:72,face=up?0:1,key=up?16:32;
    Run(50,key);Run(35);
    if(!VictoryArrived(first,324,44,y,face,up?69:71)){
       Run(10,key);Run(35);
       VictoryArrived(first,324,44,y,face);
    }
 }
 void SeekVictoryDoor(State first){
    for(int n=0;n<=VictoryEntryLimit;n++){
       VictoryFieldScreen();
       int floor=VictoryFloor(game.Frame);
       if(floor<0)throw new Exception("未能看清洞口前方的地面，已停下。请对照「进洞画面」确认位置。");
       if(floor==1){
          tell("看到了黑影，正在走到左侧石柱旁。");
          WalkVictoryTiles(first,true);
          return;
       }
       if(n==VictoryEntryLimit)break;
       tell("前方没有黑影，正在出洞再进  "+(n+1)+" / "+VictoryEntryLimit+"，可随时停止。");
       CrossVictoryDoor(first,false);
       Run(19+n*37%97);
       VictoryArrived(first,323,65,21,1);
       CrossVictoryDoor(first,true);
    }
    throw new Exception("进洞后仍没有黑影，已停在洞口。可以重新读取。");
 }
 // Only this edition and language have been walked through both starting points.
 internal static bool VictoryDoorAllowed(int version,int language){return version==0&&language==2;}
 void PrepareVictoryDoor(byte[] point,State here){
    if(!VictoryDoorAllowed(Version,here.Player.Language))return;
    if(direction!=16||!VictoryShadow(trial.Kind,here.MapId,here.Zone)||paths.Count!=0||
       !QuickEntry.InMap(game.Frame,true)||!VictoryTile(point,324,44,72,-1))return;
    if(!ClearVictoryParty(here))throw new Exception("还有待核对的闪光记录，已保留现场。");
    SeekVictoryDoor(here);
 }
 void MeasureAtStation(Route route,Save save,int axis,bool isolatedProbe){
    try{MeasureTrial();}
    catch(MissedAmbush){
       // A bare corridor can be walked through without an encounter. Verify
       // the original stop plus two fresh, advancing field observations. This
       // branch is off once a list exists and is never reachable from Execute.
       if(!VictoryDoorAllowed(Version,save.Player.Language))throw;
       if(victoryRefreshed||route.Task!=0||axis!=16||paths.Count!=0||!VictoryShadow(route.Kind,Start.MapId,Start.Zone)||
          !ClearVictoryParty(Start)||!VictoryTile(Point,324,44,68,0)||!ConfirmEmptyAmbush(new MT(Start).Take(6500)))throw;
       tell("已确认石柱前没有触发落影，正在回到洞口检查。");
       RestoreTrial(Point,anchor,Start);
       var field=ExitToField(new MT(Start).Take(6500));
       if(!VictoryTile(field.Bytes,324,44,68,0))throw new Exception("未确认石柱旁的站位，已停下。");
       WalkVictoryTiles(Start,false);
       SeekVictoryDoor(Start);
       victoryRefreshed=true;
       try{ReadTrial(route,save,axis,isolatedProbe);}
       finally{victoryRefreshed=false;}
    }
 }
}
