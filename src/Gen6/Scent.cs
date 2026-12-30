using System;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;

// A plan belongs to one menu snapshot. Never import a group from a different menu
// or assume that the species selected by the player will occur on every trial.
sealed class ScentPlan {
 readonly int[] species;
 readonly Spread[] draws;
 public readonly int Delay;
 public readonly string Group;
 public int[] Members{get{return species.Distinct().ToArray();}}
 public bool Contains(int id){return id==0||species.Contains(id);}
 public int SpeciesAt(int slot){return species[slot];}
 ScentPlan(Monster[] group,int delay,State origin,bool charm){
    Delay=delay;
    species=group.Select(m=>m.Species).ToArray();
    Group=string.Join("、",species.GroupBy(i=>i).Select(g=>DB.Name(g.Key)+"×"+g.Count()));
    draws=group.Select(m=>new Spread(m.Species,origin.Player.Id,m.Ability==2,Spread.FixedThree(origin.Player.V,m.Species),charm)).ToArray();
 }
 public bool Verify(uint[] a,int n,Monster[] group){
    if(n<0||n+65>a.Length||group.Length!=5)return false;
    for(int i=0;i<5;i++){
       var m=draws[i].Draw(a,ref n,true);
       if(!Search.Equal(m,group[i])||m.Ability!=group[i].Ability)return false;
    }
    return true;
 }
 internal static bool ValidDelay(int delay){return delay>=60&&delay<=1600;}
 public static ScentPlan Measure(State start,Monster[] group,bool charm){
    if(group.Length!=5||group.Any(m=>m==null||m.Shiny))return null;
    var a=new MT(start).Take(1800);
    int delay=Array.IndexOf(a,group[0].EC);
    if(!ValidDelay(delay))return null;
    var plan=new ScentPlan(group,delay,start,charm);
    return plan.Verify(a,delay,group)?plan:null;
 }
 public void Collect(uint[] values,int frame,int id,Filter f,int key,bool unrestricted,List<int> keys,Monster buffer){
    int p=frame;
    for(int i=0;i<5;i++){
       bool match=id==0||id==species[i];
       if(unrestricted){
          if(match)keys.Add(key+i);
          continue;
       }
       var m=draws[i].Draw(values,ref p,match&&!f.OnlyShiny,buffer);
       if(match&&m!=null&&f.Matches(m))keys.Add(key+i);
    }
 }
 public Monster Member(uint[] values,int frame,int slot){
    for(int i=0;i<slot;i++)draws[i].Draw(values,ref frame,false);
    return draws[slot].Draw(values,ref frame,true);
 }
}

partial class Hunt {
 public ScentPlan Scent{get;private set;}
 public string ScentPlace{get;private set;}
 public string ScentHit{get;private set;}
 // Generation order is right to left in the opening, front-facing lineup.
 internal static string ScentSide(int slot){
    return slot<1||slot>5?"":new[]{"最右边","右起第 2 只","正中间","左起第 2 只","最左边"}[slot-1];
 }
 internal static string ScentLocation(Monster[] group){
    if(group==null||group.Length!=5||group.Any(m=>m==null))return null;
    var hits=group.Select((m,i)=>m.Shiny?ScentSide(i+1)+" "+DB.Name(m.Species)+(m.Gender==2?"":m.Gender==1?"♀":"♂"):null)
                  .Where(x=>x!=null).ToArray();
    return hits.Length==0?null:"★ 开战时"+string.Join("、",hits);
 }
 // Older Hoenn captures were taken at 2x, while live stage images have
 // native pixels. The menu rectangles are always in native coordinates.
 static double ScentDiff(Func<int,int,Color> read,Bitmap sample,int x,int y,int w,int h){
    if(sample.Size==new Size(400,480))return Diff(read,sample,new Rectangle(x,y,w,h));
    if(sample.Size==new Size(800,960))return KalosDiff(read,sample.GetPixel,x,y,w,h);
    return double.PositiveInfinity;
 }
 internal static bool ScentMenu(VideoFrame screen,int language=0){
    if(screen==null||!(screen.Size==new Size(400,480)||screen.Size==new Size(800,960)))return false;
    if(language==0)return ScentMenu(screen,1)||ScentMenu(screen,2);
    if(language!=1&&language!=2)return false;
    Func<int,int,Color> f=(x,y)=>Pixel(screen,x,y);
    // Japanese text changes the width of both the move and its parent menu.
    int left=language==1?135:163;
    if(Corners(screen,left,328,language==1?246:258,361)){
       using(var stream=DB.Open(language==1?"stop-horde-x-ja.png":"stop-horde-x.png"))using(var b=new Bitmap(stream))
         if(Diff(f,b,new Rectangle(left,328,357-left,33))<8)return true;
    }
    if(language==1){
       if(!Corners(screen,136,328,244,360))return false;
       using(var stream=DB.Open("stop-horde-or-ja.png"))using(var b=new Bitmap(stream))
          return ScentDiff(f,b,144,337,94,16)<12&&ScentDiff(f,b,257,337,92,16)<14;
    }
    if(!Red(f,163,327)||!Red(f,247,352))return false;
    using(var stream=DB.Open("stop-horde-as.png"))using(var b=new Bitmap(stream)){
       return ScentDiff(f,b,172,337,76,16)<12&&ScentDiff(f,b,268,337,80,16)<14;
    }
 }
 static bool FiveBars(VideoFrame screen){
    if(screen==null)return false;
    // All five opponents must be visible at full HP, before any battle input.
    foreach(var point in new[]{new Point(74,20),new Point(208,20),new Point(342,20),new Point(74,53),new Point(342,53)}){
       int count=0;
       for(int x=0;x<42;x+=3){
          for(int y=-3;y<=3;y++){
             var c=Pixel(screen,x+point.X,y+point.Y);
             if(c.G>145&&c.G>c.R+38&&c.G>c.B+38){count++;break;}
          }
       }
       if(count<12)return false;
    }
    // Wait for the battle menu, not a transition or a stale opponent buffer.
    int red=0;
    for(int x=138;x<265;x+=4)for(int y=311;y<=370;y+=4){
       var c=Pixel(screen,x,y);
       if(c.R>165&&c.G<98&&c.B<85)red++;
    }
    return red>225;
 }
 // In Hoenn the transition after confirming the move loads the field
 // asynchronously. Running that transition unbounded gives the same
 // group different generation delays. The long menu wait and everything
 // after the load remain unrestricted. No extra input or game tick.
 void ScentTransition(){
    const int total=1170;
    if(Version<2){Run(total);return;}
    PaceFieldLoad(480,90,"SCENT");
    Run(total-480);
 }
 // Keep the same key and twelve ticks per pulse while the cave starts
 // loading the battle. The original map and menu checks still run after
 // every pulse. The long wait in the party menu remains unrestricted.
 void ShadowStep(int key){
    if(trial.Task==0&&VictoryShadow(trial.Kind,Start.MapId,Start.Zone))
       PaceFieldLoad(12,60,"SHADOW STEP",key);
    else Run(12,key);
 }
 // The first poll after contact spans the cave's asynchronous load.
 // Reserve extra wall time for that poll only, without adding ticks,
 // changing the selected row or slowing the long menu wait.
 void ShadowTransition(int poll){
    int rate=poll==0?30:60;
#if WILD44
    if(poll==0&&testShadowHz>0)rate=testShadowHz;
#endif
    PaceFieldLoad(90,rate,"SHADOW");
 }
 void PaceFieldLoad(int count,int updatesPerSecond,string source,int key=0){
    var watch=System.Diagnostics.Stopwatch.StartNew();
    double next=0;
    for(int i=1;i<=count;i++){
       Check();
       game.StepLive(key,i==count,paint);
       if((i&1)!=0)continue;
       next+=2000.0/updatesPerSecond;
       double remain=next-watch.Elapsed.TotalMilliseconds;
       if(remain>=1)System.Threading.Thread.Sleep((int)remain);
       if(remain<-40)next=watch.Elapsed.TotalMilliseconds;
    }
#if !STANDALONE
    tell(source+" TRANSITION "+count+" "+watch.ElapsedMilliseconds);
#endif
 }
 Monster[] ScentBattle(int wait){
    if(wait>0)Run(wait);
    Check();
    if(!ScentMenu(game.Frame,Start.Player.Language))throw new Exception("未认出甜甜香气，已暂停，未按确认。");
    tell("正在发动甜甜香气，等待五只宝可梦登场…");
    Run(8,256);ScentTransition();
    for(int i=0;i<42&&!FiveBars(game.Frame);i++)Run(90);
    Check();
    if(!FiveBars(game.Frame))throw new Exception("未确认五条血条和战斗菜单，已保留现场。请检查双屏。");
    var live=Current();var group=live.Opponents;
    if(ShinyWarning(group)!=null){
       ScentHit=ScentLocation(group);
       return group;
    }
    if(live.MapId!=Start.MapId)throw new Exception("地图发生变化，已停在战斗中。没有发送战斗指令。");
    for(int i=0;i<5;i++){
       if(group[i]==null||Start.Opponents.Any(m=>m!=null&&m.EC==group[i].EC&&m.PID==group[i].PID))
          throw new Exception("未能确认是新出现的五只宝可梦，已保留现场。");
    }
    return group;
 }
 internal static string ShinyWarning(Monster[] group){
    var stars=group.Where(m=>m!=null&&m.Shiny).Select(m=>DB.Name(m.Species)+" ★ "+m.PID.ToString("X8")).ToArray();
    return stars.Length==0?null:(ScentLocation(group)??"发现闪光，位置待确认")+"。请保留闪光，避免群攻。"+string.Join("、",stars);
 }
 // A shifted horde can still contain the exact selected individual.
 // Keep all shiny battles and report its live opening position, without
 // labelling a shifted group as a hit on the original frame or slot.
 internal static string ScentShift(Monster[] group,Monster wanted,int slot){
    if(wanted==null||!wanted.Shiny||slot<1||slot>5||group==null||group.Length!=5||
       group.Any(x=>x==null)||group.Count(x=>x.Shiny)!=1)return null;
    int i=Array.FindIndex(group,m=>m.Shiny&&m.Ability==wanted.Ability&&Search.Equal(wanted,m));
    if(i<0||i==slot-1)return null;
    return "群战位置有变化。已核实所选闪光"+DB.Name(wanted.Species)+"在开战时"+ScentSide(i+1)+
       "，请按实际位置捕捉，避免群攻。";
 }
 // A floor can change without changing the map label. Keep the same
 // trainer, language, floor and team when returning to a field snapshot.
 internal static bool SameWildStop(State actual,State expected){
    return actual!=null&&expected!=null&&actual.Player!=null&&expected.Player!=null&&
       actual.MapId==expected.MapId&&actual.Zone==expected.Zone&&
       actual.Player.Id==expected.Player.Id&&actual.Player.OT==expected.Player.OT&&
       actual.Player.V==expected.Player.V&&actual.Player.Language==expected.Player.Language&&
       SameSlots(actual.Party,expected.Party)&&SameSlots(actual.Opponents,expected.Opponents);
 }
 void BackToScent(byte[] point,VideoFrame picture,State expected){
    Check();game.Restore(point);RestoreImage(picture);
    var now=Current();
    if(!SameWildStop(now,expected)||now.Rod!=expected.Rod)
       throw new Exception("快照里的地点、训练家或队伍不符，已暂停。请重新读取当前位置。");
    if(now.Index!=expected.Index||!now.MT.SequenceEqual(expected.MT)||!now.Tiny.SequenceEqual(expected.Tiny))
       throw new Exception("无法核实恢复后的乱数，未继续按键。");
 }
 void ReadLocation(Route route,Save save,int expectedMap=-1){
    Ready=false;Scent=null;ScentHit=null;
    if(!route.Scent||Version!=route.V||save==null||save.Player.V!=Version||(save.Player.Language!=1&&save.Player.Language!=2))
       throw new Exception("请先导入与版本对应的日语或英语存档。");
    if(!ScentMenu(game.Frame,save.Player.Language))throw new Exception("请把红框停在甜甜香气（あまいかおり / Sweet Scent），先别确认。");
    tell("保留甜甜香气菜单，读取当前乱数…");
    Check();Point=game.Snapshot();Start=State.Decode(Point);Check();CheckReview(route,Start);
    if(Start.Player.Id==0||Start.Player.V!=Version||Start.Player.Id!=save.Player.Id||Start.Player.OT!=save.Player.OT||Start.Player.Language!=save.Player.Language)
       throw new Exception("当前训练家与导入的存档不一致，未确认。");
    Key=Start.MT[0].ToString("X8")+" / "+Start.Index+" · "+new Tiny(Start.Tiny);
    ScentPlace=ScentMap.Place(Start.MapId);
    if(expectedMap>=0&&Start.MapId!=expectedMap)
       throw new Exception("地点已变，已在发动前暂停。请重新读取当前位置。");
    if(Start.MapId<0)throw new Exception("没能读到当前地图。请回到游戏地图，重新打开甜甜香气。未按确认。");
    if(ScentPlace==null)throw new Exception("当前位置没有可核实的群战资料（地点编号 "+Start.MapId+"），未按确认。");
    Key+=" · "+ScentMap.Short(ScentPlace);
 }
 void MeasureScent(Save save,VideoFrame picture){
    Ready=false;
    tell("正在核对"+ScentMap.Short(ScentPlace)+"的群战。遇到闪光会停下…");
    var group=ScentBattle(0);
    var warning=ShinyWarning(group);
    if(warning!=null)throw new Exception(warning);
    Check();var plan=ScentPlan.Measure(Start,group,save.HasCharm);
    if(plan==null)throw new Exception("五只的生成结果未全部匹配，停在战斗中。未执行重试或逃跑。");
    // The live map and five verified monsters supersede the earlier guide selection.
    // Shared floors and partial encounter tables must not veto an exact five-way match.
    tell("已核实 "+plan.Group+"，正在返回甜甜香气…");
    BackToScent(Point,picture,Start);
    Scent=plan;Delay=plan.Delay;
 }
 // Observed slot windows are only a way to prioritize trials. The clock on
 // the field varies with NPCs. Only a full five-member match unlocks execution.
 const int TimingAttempts=10;
 static bool TimedArea(int map){return map==206||map==222;}
 bool PossibleSlot(int map,int id,int roll){
    if(map==206)return roll<60?id==263:roll<95?id==(Version==3?273:270):id==280;
    if(map==222)return roll<60?id==81:id==(Version==3?312:311)||roll>=95&&id==(Version==3?311:312);
    return true;
 }
 bool Candidate(State s,int[] ids){
    if(!TimedArea(s.MapId))return true;
    var t=new Tiny(s.Tiny);t.Skip(19);
    int a=t.Roll(100),b=t.Roll(100);
    return ids.Any(id=>PossibleSlot(s.MapId,id,a)||PossibleSlot(s.MapId,id,b));
 }
 // Remember the last safe position on the field. Each subsequent probe
 // starts beyond it, even if the last menu was unsuitable or a duplicate.
 sealed class FieldCursor {
    public byte[] Snapshot;
    public VideoFrame Image;
    public State State;
    public int X,Y;
 }
 void AimOnField(FieldCursor cursor,int wait){
    int map=Start.MapId;
    if(cursor.Snapshot!=null){
       BackToScent(cursor.Snapshot,cursor.Image,cursor.State);
       Run(wait);
    }
    for(int i=0;;i++){
       Check();var checkpoint=game.Snapshot();var field=State.Decode(checkpoint);
       RequireMenu(field.MapId==map&&field.Player.Id==Start.Player.Id&&field.Player.OT==Start.Player.OT&&
          field.Player.V==Version&&QuickEntry.InMap(game.Frame,Version<2),"原地图和训练家");
       if(cursor.State!=null&&cursor.State.Tiny.SequenceEqual(field.Tiny)&&i<4){Run(42);continue;}
       var t=new Tiny(field.Tiny);t.Skip(21);
       int ahead=0;
       if(TimedArea(map))while(ahead<80&&!PossibleSlot(map,Species,t.Roll(100)))ahead++;
       if(ahead<=2||i>=7){
          cursor.Snapshot=checkpoint;cursor.State=field;cursor.Image=game.Frame.Copy();
          return;
       }
       Run(Math.Min(450,(ahead-1)*(map==206?12:10)));
    }
 }
 static bool Corners(VideoFrame frame,int x,int y,int right,int bottom){
    if(frame==null)return false;
    Func<int,int,Color> f=(a,b)=>Pixel(frame,a,b);
    return Red(f,x,y)&&Red(f,right-8,y)&&Red(f,x,bottom-8)&&Red(f,right-8,bottom-8);
 }
 bool HasMoveOption(VideoFrame frame){
    if(Version<2){
       using(var stream=DB.Open(Start.Player.Language==1?"stop-horde-x-ja.png":"stop-horde-x.png"))using(var b=new Bitmap(stream))
          return Diff((x,y)=>Pixel(frame,x,y),b,new Rectangle(268,337,80,16))<16;
    }
    if(Start.Player.Language==1){
       using(var stream=DB.Open("stop-horde-or-ja.png"))using(var b=new Bitmap(stream))
          return ScentDiff((x,y)=>Pixel(frame,x,y),b,257,337,92,16)<16;
    }
    using(var stream=DB.Open("stop-horde-as.png"))using(var b=new Bitmap(stream))
        return ScentDiff((x,y)=>Pixel(frame,x,y),b,268,337,80,16)<16;
 }
 internal static string MenuStop(string step,Route field){
    string prefix="未确认"+step+"，已暂停。";
    if(field==null)return prefix+"请回到甜甜香气，重新读取当前位置。";
    if(field.Fishing)return prefix+"请恢复手动，回到岸边面向水面，再读取"+field.DisplayKind+"。";
    return prefix+"请恢复手动，回到"+field.DisplayKind+"的停手位置，重新读取。";
 }
 static void RequireMenu(bool valid,string step){
    if(!valid)throw new Exception(MenuStop(step,null));
 }
 // A cold load or a busy host may leave the party screen black after the
 // usual settling period. Only advance neutral frames until it is recognizable.
 void WaitForMenu(Func<bool> visible,string step,Route field=null){
    if(visible())return;
    tell("等待"+step+"显示…");
    // A slow disk can leave both screens black for longer than 600 ticks.
    // Give the loader wall time with no keys held. A different visible
    // screen must not extend the ordinary timeout or trigger another tap.
    for(int i=0,limit=25;i<limit;i++){
       bool loading=field!=null&&QuickEntry.Black(game.Frame);
       if(loading){
          limit=Math.Max(limit,Math.Min(75,i+5));
          if(i==25)tell("仍在等待"+step+"，没有发送按键。可随时停止。");
          System.Threading.Thread.Sleep(40);
       }
       Run(24);
       if(visible()){Run(12);if(visible())return;}
    }
    throw new Exception(MenuStop(step,field));
 }
 void TapMenu(int x,int y,int settle){
    Check();
    game.Pointer(x,y,true);
    try{Run(8);}finally{game.Touch=false;}
    Run(settle);
 }
 // Return to the field without walking. A delay in the move menu alone
 // advances the PID stream but does not give us a new measured group.
 FieldCursor LeaveScent(){
    RequireMenu(ScentMenu(game.Frame,Start.Player.Language),"甜甜香气");
    Run(8,1);Run(52);
    int optionX=Start.Player.Language==1?249:260;
    WaitForMenu(()=>Corners(game.Frame,optionX,327,357,361)&&HasMoveOption(game.Frame),"使用招式");
    Run(8,1);Run(65);
    int sx=-1,sy=-1;
    WaitForMenu(()=>{
       sx=sy=-1;
       for(int i=0;i<6;i++){
          int x=40+160*(i%2),y=246+65*(i/2)+10*(i%2);
          if(!Corners(game.Frame,x,y,x+158,y+55))continue;
          RequireMenu(sx<0,"队伍光标");
          sx=x+72;sy=y+27;
       }
       return sx>=0;
    },"使用招式的队员");
    Run(8,1);Run(142);
    // AreaNav's green shortcut goes directly to the party, bypassing the
    // X menu completely. B then lands on the field, so do not press B again.
    WaitForMenu(()=>Corners(game.Frame,46,284,193,316)||QuickEntry.InMap(game.Frame,Version<2),"地图或队伍菜单");
    if(Corners(game.Frame,46,284,193,316))Run(8,1);
    Run(180);
    WaitForMenu(()=>QuickEntry.InMap(game.Frame,Version<2),"当前地图");
    return new FieldCursor{X=sx,Y=sy};
 }
 void ReopenScent(FieldCursor cursor){
    RequireMenu(QuickEntry.InMap(game.Frame,Version<2),"当前地图");
    Run(8,512);Run(106);
    if(!Corners(game.Frame,46,284,193,316)&&QuickEntry.InMap(game.Frame,Version<2)){
       Run(48);
       if(QuickEntry.InMap(game.Frame,Version<2)){Run(8,512);Run(106);}
    }
    WaitForMenu(()=>Corners(game.Frame,46,284,193,316),"队伍菜单");
    TapMenu(116,297,330);
    WaitForMenu(()=>Corners(game.Frame,40,246,198,301),"队伍首页");
    TapMenu(cursor.X,cursor.Y,94);
    int optionX=Start.Player.Language==1?249:260;
    WaitForMenu(()=>(Corners(game.Frame,optionX,298,357,329)||Corners(game.Frame,optionX,327,357,361))&&HasMoveOption(game.Frame),"队员的招式选项");
    TapMenu(300,345,110);
    WaitForMenu(()=>ScentMenu(game.Frame,Start.Player.Language),"甜甜香气");
 }
 readonly List<ScentPoint> menus=new List<ScentPoint>();
 public volatile bool Calibrating,UseMeasured;
 public volatile string CalibrationProgress;
 long scentReadTick;
 public bool SameScentRead{get{return Ready&&game.Ticks==scentReadTick&&ScentMenu(game.Frame,Start.Player.Language);}}
 public int[] VerifiedSpecies{get{return menus.SelectMany(m=>m.Plan.Members).Distinct().ToArray();}}
 public string MissingSpecies{get;private set;}
 void UseMenu(ScentPoint menu){
    if(menu==null||!menus.Contains(menu))throw new InvalidOperationException("该帧不属于本次读取。");
    Start=menu.State;Point=menu.Snapshot;Scent=menu.Plan;Delay=menu.Plan.Delay;
    BackToScent(Point,menu.Image,Start);
 }
 public void ReadScentTable(Route route,Save save,VideoFrame picture,Action<ScentPoint[]> publish){
    Calibrating=true;Species=0;menus.Clear();ReadLocation(route,save);
    int map=Start.MapId;
    var origin=Start;
    var local=ScentMap.DexAt(Version,ScentPlace);
    CalibrationProgress="正在读取"+ScentMap.Short(ScentPlace)+"的 "+local.Length+" 种宝可梦";
    MeasureScent(save,picture);
    var first=new ScentPoint(this,picture,0,origin);menus.Add(first);
    string originKey=Key;
    publish(menus.ToArray());
    // Each alternative still originates from this one read. We only keep
    // menus whose MT position and complete group have both been verified.
    var attempts=new Dictionary<int,int>();
    var tested=new HashSet<string>{new Tiny(origin.Tiny).ToString()};
    FieldCursor cursor=null;
    int limit=TimedArea(map)?32:TimingAttempts;
    for(int n=0;n<limit&&!UseMeasured;n++){
       Check();
       var pending=local.Except(VerifiedSpecies).ToArray();
       if(pending.Length==0)break;
       foreach(var id in pending)if(!attempts.ContainsKey(id))attempts[id]=0;
       Species=pending.OrderBy(id=>attempts[id]).ThenByDescending(id=>id==280||id==(Version==3?311:312)).First();
       attempts[Species]++;
       CalibrationProgress="已核实 "+VerifiedSpecies.Length+" / "+local.Length+" 种，正在校准"+DB.Name(Species)+"（"+(n+1)+"/"+limit+"）";
       tell(CalibrationProgress);
       if(cursor==null)cursor=LeaveScent();
       AimOnField(cursor,TimedArea(map)?33+n%3*7:120+n*11);
       if(UseMeasured)break;
       ReopenScent(cursor);
       var shot=game.Frame.Copy();
       ReadLocation(route,save,map);
       if(UseMeasured)break;
       if(!tested.Add(new Tiny(Start.Tiny).ToString())||!Candidate(Start,pending))continue;
       MeasureScent(save,shot);
       if(!Scent.Members.Except(VerifiedSpecies).Any())continue;
       menus.Add(new ScentPoint(this,shot,menus.Count,origin));
       publish(menus.ToArray());
    }
    Check();
    if(Point!=first.Snapshot||UseMeasured)UseMenu(first);
    Species=0;Key=originKey;
    MissingSpecies=string.Join("、",local.Except(VerifiedSpecies).Select(DB.Name));
    scentReadTick=game.Ticks;Calibrating=false;Ready=true;
 }
 string RunScentRow(Target row){
    var menu=row.Menu;
    if(menu==null||!menus.Contains(menu)||row.Advance!=menu.First+row.Wait||row.Wait<0||
       (row.Wait&1)!=0||row.Slot<1||row.Slot>5||row.Advance>300000||
       !Search.Equal(row.P,menu.Plan.Member(new MT(menus[0].State).Take(row.Advance+256),row.Advance,row.Slot-1)))
       throw new InvalidOperationException("目标已失效，请重新选择表中的帧。");
    UseMenu(menu);
    return RunScent(row,menu.Image);
 }
 // A rendered menu can lag the clock by a few frames. Only correct a unique
 // match on this menu's MT stream. Keep the measured two-step cadence.
 internal static int MenuAdvance(uint[] sequence,int expected,uint[] check){
    int found=-1;
    if(check.Length!=8)return -1;
    for(int n=Math.Max(0,expected-16);n<=expected+16&&n+8<=sequence.Length;n++){
       int j=0;while(j<8&&sequence[n+j]==check[j])j++;
       if(j!=8)continue;
       if(found>=0||((n-expected)&1)!=0)return -1;
       found=n;
    }
    return found;
 }
 // A cold battle can take a very different amount of time from the
 // next one. Keep the nearest verified offset across isolated outliers.
 // This never changes the selected slot or the reference generation.
 internal sealed class ScentCorrection {
    readonly int baseline;
    readonly MeasuredWindow history;
    readonly List<int> recent=new List<int>();
    int closest=int.MaxValue,best;
    public ScentCorrection(int initial){
       baseline=best=initial;history=new MeasuredWindow(initial);
    }
    public int Next(int wait,int delta){
       if(wait<0||Math.Abs((long)delta)>128||(delta&1)!=0)return best;
       int median=history.Correct(wait,delta);
       int candidate=wait+delta;
       // A cold Hoenn load can be more than 128 calls slower than
       // the following battles. A repeated measured estimate near the
       // boundary is reliable even if the first estimate was an outlier.
       // Each correction still comes from a verified group within 128
       // calls, with no changes to the target, slot or menu snapshot.
       bool plausible=candidate>=0&&Math.Abs((long)candidate-baseline)<=192&&
          ((candidate-baseline)&1)==0;
       if(plausible){
          recent.Add(candidate);
          if(recent.Count>6)recent.RemoveAt(0);
       }
       int support=plausible?recent.Count(v=>Math.Abs(v-candidate)<=4):0;
       bool safe=plausible&&(Math.Abs(candidate-baseline)<=128||support>=2);
       int gap=Math.Abs(delta);
       if(safe&&gap<=closest){closest=gap;best=candidate;}
       // A validated near hit is a stronger estimate than the initial
       // timing. Don't let one slow transition erase that observation.
       if(safe&&gap<=8)return candidate;
       if(closest<=8&&gap>24)return best;
       if(support>=2){
          // Prefer a recent matching pair over a mode that included
          // the startup measurement. Do not average distinct load times.
          var nearby=recent.Where(v=>Math.Abs(v-candidate)<=4).ToArray();
          return nearby.GroupBy(v=>v).OrderByDescending(g=>g.Count())
             .ThenBy(g=>Math.Abs(g.Key-candidate)).First().Key;
       }
       return median;
    }
 }
 // The first load can populate the emulator's scene cache. A large
 // difference is usable only after all five actual opponents have been
 // matched to a single stream and the implied delay fits the same range
 // as calibration. Only the remaining wait at this snapshot may change.
 internal static int ScentWarmWait(int local,int position,int prefix,int wait){
    if(local<=0||position<0||prefix<0||wait<0||prefix>position||wait>position-prefix)return -1;
    int observed=position-prefix-wait;
    if(!ScentPlan.ValidDelay(observed)||local<prefix||local-prefix<observed)return -1;
    int next=local-prefix-observed;
    return (next&1)==0?next:-1;
 }
 // Only a verified checkpoint can become the next restore point. Keep an
 // even interval and a short tail for the measured battle adjustment.
 internal static int ScentLeg(int wait,int verified,int failures){
    if(wait<0||wait>300000||verified<0||verified>wait||(wait&1)!=0||(verified&1)!=0||
       failures<0||failures>2)return -1;
    int left=wait-verified-240;
    if(left<=16)return 0;
    // Split an unverified leg once or twice. Very short legs are replayed
    // as-is and cannot cause a zero-length retry loop.
    return failures==0?Math.Min(4096,left):Math.Min(4096>>failures,Math.Min(left,Math.Max(128,(left>>failures)&~1)));
 }
 string RunScent(Target target,VideoFrame picture){
    int offset=target.Menu.Offset,local=target.Advance-offset;
    if(target.Slot<1||target.Slot>5||target.P==null||(Species!=0&&target.P.Species!=Species)||target.Wait<0||local!=Delay+target.Wait)
       throw new Exception("目标与现场不匹配，请重新读取。");
    int prefix=0,failures=0,displayed=-300;
    var near=Point;var frame=picture;var before=Start;
    var seq=new MT(Start).Take(local+2000);
    while(true){
       int leg=ScentLeg(target.Wait,prefix,failures);
       if(leg<0)throw new Exception("甜甜香气菜单的推进量连续核对失败，已停在最近确认的位置，未按确认。");
       if(leg==0)break;
       int expected=prefix+leg;
       for(int i=0;i<leg;i++){
          Check();game.StepLive(0,i==leg-1,paint);
          if(prefix+i-displayed>=300&&target.Wait>1200){
             displayed=prefix+i;
             tell("等待目标帧    "+displayed.ToString("N0")+" / "+target.Wait.ToString("N0")+"    可随时停止");
          }
       }
       Check();
       if(!ScentMenu(game.Frame,Start.Player.Language))throw new Exception("已离开甜甜香气菜单，未确认。");
       var next=game.Snapshot();var state=State.Decode(next);
       if(!SameWildStop(state,Start)||state.Player.V!=Version)
          throw new Exception("地点、训练家或队伍发生变化，未发动甜甜香气。请重新读取。");
       if(!state.Tiny.SequenceEqual(Start.Tiny))
          throw new Exception("群战种类乱数已变化，未按确认。请重新读取。");
       var observed=new MT(state).Take(8);
       int actual=MenuAdvance(seq,expected,observed);
#if !STANDALONE
       tell("SCENT LEG "+prefix+" expected "+expected+" match "+actual+" measured "+
          (actual<0?TrialAdvance(seq,observed,seq.Length-8):actual)+" retry "+failures);
#endif
       if(actual<=prefix||actual>target.Wait){
          BackToScent(near,frame,before);
          if(++failures<=2)tell("菜单推进量有偏差，从最近核实的位置重试，保留目标 +"+target.Advance+"。");
          continue;
       }
       if(actual!=expected)tell("菜单实测推进 "+actual+"，已调整等待，保留目标 +"+target.Advance+"。");
       near=next;before=state;frame=game.Frame.Copy();
       prefix=actual;failures=0;
    }
    int baseline=target.Wait-prefix,wait=baseline;
    var window=new ScentCorrection(baseline);
    for(int attempt=0;attempt<12;attempt++){
       tell("目标 +"+target.Advance+"  ·  "+(attempt==0?"等待发动甜甜香气":"修正偏移，第 "+(attempt+1)+" 次"));
       var group=ScentBattle(wait);
       string stars=ShinyWarning(group);
       if(stars!=null&&(group.Any(m=>m==null)||group.Any(g=>Start.Opponents.Any(m=>m!=null&&g.EC==m.EC&&g.PID==m.PID))))return stars;
       int position=Array.IndexOf(seq,group[0].EC);
       int got=position+offset;
       bool valid=Scent.Verify(seq,position,group);
#if !STANDALONE
       tell("HORDE wait "+wait+" position "+position+" offset "+offset+" got "+got+" verified "+valid);
#endif
       var chosen=group[target.Slot-1];
       if(valid&&got==target.Advance&&Search.Equal(chosen,target.P)){
          if(stars!=null&&!chosen.Shiny)return stars;
          return "已命中 +"+got+"  "+(stars??DB.Name(chosen.Species)+"，请恢复手动。")+" 五只已核实。"+chosen.Detail;
       }
       if(stars!=null)return (valid?ScentShift(group,target.P,target.Slot):null)??stars;
       if(!valid)return "实遇的五只与本次群战记录不一致，已保留战斗。";
       bool cold=attempt==0&&Math.Abs(target.Advance-got)>128;
       int warm=cold?ScentWarmWait(local,position,prefix,wait):-1;
       if(Math.Abs(target.Advance-got)>128&&warm<0)return "群战实测 +"+got+"，与选中帧 +"+target.Advance+" 偏差过大，已保留战斗。";
       if(got==target.Advance)return "群战帧数已到，但选中位置的个体不符，已保留战斗。";
       Check();
       int adjust=wait+target.Advance-got;
       tell("实测 +"+got+"，没有闪光。正在返回菜单，保留目标 +"+target.Advance+"。");
       if(attempt==11||adjust<0&&target.Wait==0){
          BackToScent(Point,picture,Start);Ready=true;
          return "实测 +"+got+"，未命中 +"+target.Advance+"。已返回菜单并保留目标，可再点「开始刷取」。";
       }
       if(warm>=0){
          wait=warm;window=new ScentCorrection(warm);
          tell("首次加载耗时变化，已核对五只对手。按实测时间重试原目标。");
       }else wait=window.Next(wait,target.Advance-got);
       BackToScent(near,frame,before);
    }
    throw new Exception("已暂停。");
 }
}
