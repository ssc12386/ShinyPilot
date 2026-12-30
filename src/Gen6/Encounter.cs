using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

partial class Route {
 public bool Walking{get{return Task==0&&(Kind=="草丛"||Kind=="高草丛"||Kind=="洞穴"||Kind=="沼泽"||
    Kind=="冲浪"||Kind=="红花丛"||Kind=="黄花丛"||Kind=="紫花丛"||Kind=="骑乘"||Kind=="朋友狩猎");}}
 public bool Approach{get{return Task==0&&V<2&&(Kind=="灌木突袭"||Kind=="落影突袭"||Kind=="突袭"||Kind=="沙土突袭");}}
 public bool ApproachReady{get{return Approach&&WildPlaces.Confirmed(Kind,Place);}}
 public bool Directional{get{return Walking||Approach;}}
 public bool Smash{get{return Task==0&&Kind=="碎岩";}}
 public bool Berry{get{return Task==0&&V<2&&Kind=="树果摇动";}}
 public bool Bin{get{return V<2&&Task==1&&Kind=="垃圾桶";}}
 public bool WaterScent{get{return Task==0&&Kind=="水面甜甜香气";}}
 public bool StoryBridge{get{return Task==1&&(V==2||V==3)&&Number==352&&Place=="120号道路 · 剧情";}}
 public bool GiftEgg{get{return Task==1&&V>=2&&Kind=="赠送蛋"&&(Number==175||Number==360);}}
 public bool BirchGift{get{return Task==1&&V>=2&&Kind=="御三家"&&!Live&&
    (Number==152||Number==155||Number==158||Number==387||Number==390||Number==393||Number==495||Number==498||Number==501);}}
 public bool Gift{get{return GiftEgg||Kind=="化石复活"||Kind=="御三家"||Kind=="赠送"||Kind=="剧情赠送";}}
 public bool Calibrate{get{
    if(Live||Locked)return false;
    if(Task==0)return Approach?ApproachReady:FromField||WaterScent||Smash||Berry;
    if(Task!=1)return false;
    var scene=StationScene.For(this);
    return scene!=null&&!scene.PositionOnly&&(Gift||Battle);
 }}
 public string TrialHint{get{
    if(Berry)return "调查 7 号道路树果田里摇动的树。停在「ポケモンが とびだしてきた！」或「A Pokémon appeared!」，别再按确认。本次树果颜色决定种类。";
    if(Approach&&!ApproachReady)return "此处的"+DisplayKind+"还在验证中。手动接敌前可打开「开战自动暂停」。";
    if(Approach){
       string target=Kind=="灌木突袭"?"靠近会摇动的灌木":Kind=="沙土突袭"?"找到追过来的沙土堆":Kind=="落影突袭"?"找到洞内阴影":"找到俯冲的鸟影";
       return Place+" · "+target+"，距触发点一两步停稳，点「读取当前位置」选靠近方向。如果没有实际触发就暂停。";
    }
    if(Kind=="连锁钓鱼")return "把一根钓竿设为唯一 Y 快捷道具，面向水面停稳。自动试钓，核实本竿实际判定次数后列出本竿的目标。漏竿或闪光会停，不会自动逃跑。";
    if(OrdinaryRod)return "Y 快捷栏只登记"+Kind+"，四个方向任选一个。面向水面停稳，点「读取当前位置」。先试钓，再点种类选帧。漏竿或闪光会停。";
    if(Smash)return "对准可击碎的岩石，停在「はい / Yes」，先别确认。确认没有遇敌并已回到地图才会再试。连续 4 次试测或 3 次执行没有遇敌就停，得到道具也停。";
    if(WaterScent)return "冲浪时打开队伍，红框停在甜甜香气，先别确认。将试按一次，仅在实测为单只时列帧。";
    if(Kind=="高草丛"&&V<2)return "站在能遮住主角的高草里。6 号道路请避开中央大路和灌木。点「读取当前位置」选往返方向，工具会自动走动遇敌。";
    if(Walking)return "在"+Kind+"中停稳，预留左右或上下各几步的安全空间。读取时选方向，工具会短距离往返，首遇即停。";
    return Hint;
 }}
}

partial class Hunt {
 Route trial;
 Spread spread;
 int direction,partyIndex;
 VideoFrame anchor;
 public bool HasTrial{get{return trial!=null;}}
 internal static bool FightMenu(VideoFrame frame){
    if(frame==null)return false;
    int red=0;
    for(int x=138;x<265;x+=4)for(int y=311;y<=370;y+=4){
       var c=Pixel(frame,x,y);if(c.R>165&&c.G<98&&c.B<85)red++;
    }
    return red>225;
 }
 static bool SameRecord(Monster a,Monster b){
    return a==null?b==null:b!=null&&a.PID==b.PID&&a.EC==b.EC&&a.Owner==b.Owner&&a.Species==b.Species;
 }
 static bool SameSlots(Monster[] a,Monster[] b){
    return a.Length==b.Length&&Enumerable.Range(0,a.Length).All(i=>SameRecord(a[i],b[i]));
 }
 bool FieldVisible(){return QuickEntry.InMap(game.Frame,Version<2)||SaveMap();}
 // Only the Kalos field, with the actual bin at the inspection point.
 // Its green lid may tip or shake. This is a position gate, not a species
 // classifier. The species and level are checked on the new opponent.
 internal static bool BinAt(VideoFrame frame,int place,Route route){
    if(frame==null||route==null||!route.Bin||FightMenu(frame)||!QuickEntry.InMap(frame,true))return false;
    if(place!=(route.Place=="宝可梦村"?98:142))return false;
    int cx=place==142&&(route.Number==568||route.Number==569)?125:200;
    int cy=cx==125?120:place==98?89:97;
    int green=0;
    for(int y=cy-12;y<=cy+12;y+=2)for(int x=cx-12;x<=cx+12;x+=2){
       var c=Pixel(frame,x,y);
       if(c.G>45&&c.G>c.R*2+12&&c.B>12&&c.B<c.G*0.88&&c.R<46&&c.G<202)green++;
    }
    return green>=(place==98?26:56);
 }
 // Garden and Route 7 share a displayed name. Match the actual garden
 // zone and the appearance message. The arrow pulses independently.
 internal static bool BerryPrompt(VideoFrame f,int zone,int lang){
    if(f==null||zone!=352||(lang!=1&&lang!=2)||FightMenu(f))return false;
    int dots=0,miss=0,dark=0;
    using(var file=DB.Open("field-tree-"+(lang==1?"jp":"en")+".png"))using(var sample=new Bitmap(file)){
       for(int y=183;y<203;y++)for(int x=42;x<291;x++){
          bool ink=RodLetters(sample.GetPixel(x,y));
          if(ink)dots++;
          if(ink!=RodLetters(Pixel(f,x,y)))miss++;
       }
       for(int y=204;y<218;y+=2)for(int x=48;x<=335;x+=4){
          var c=Pixel(f,x,y);
          if(c.R<100&&c.G<100&&c.B<100)dark++;
       }
    }
    return dots>130&&miss*100<dots*26&&dark>420;
 }
 internal static bool SmashPrompt(VideoFrame frame,int version,int language){
    if(frame==null||version<0||version>3||language!=1&&language!=2)return false;
    Func<int,int,Color> pixel=(x,y)=>Pixel(frame,x,y);
    int cx=language==1?302:327;
    int white=0,lower=0;
    for(int x=cx;x<=cx+6;x++)for(int y=108;y<=112;y++){
       var c=pixel(x,y);var d=pixel(x,y+20);
       if(c.R>190&&c.G>190&&c.B>190)white++;
       if(d.R>190&&d.G>190&&d.B>190)lower++;
    }
    if(white<17||lower>19)return false;
    using(var stream=DB.Open(StationScene.SmashFile(version,language)))using(var b=new Bitmap(stream)){
       return Diff(pixel,b,new Rectangle(version<2?44:24,184,language==1?211:221,16))<17&&
              Diff(pixel,b,new Rectangle(cx+21,102,language==1?28:19,16))<19;
    }
 }
 // The island changes lighting with the clock. Compare the localized cry
 // and its final advance marker, never the outdoor scenery or the DexNav.
 internal static bool EonCry(VideoFrame frame,Route r,int map,int lang){
    if(frame==null||map!=320||r==null||r.Kind!="无限船票"||r.V<2||r.V>3||
       r.Number!=(r.V==2?381:380)||(lang!=1&&lang!=2))return false;
    var scene=StationScene.For(r,0,0,lang);
    if(scene==null||scene.PositionOnly)return false;
    int left=lang==2?158:r.Number==380?126:142;
    int arrow=lang==2?249:r.Number==380?281:265;
    // One tile to the side the game puts the same balloon above the model.
    // Require the red arrow, white balloon and exact localized text together.
    Func<Func<int,int,Color>,int,bool> marker=(f,dy)=>{
       int marks=0,white=0;
       for(int y=205;y<=222;y++)for(int x=arrow-6;x<=arrow+6;x++){
          Color c=f(x,y+dy);
          if(c.R>150&&c.G<85&&c.B<90)marks++;
       }
       if(marks<15)return false;
       for(int x=left+3;x<arrow-3;x++){
          Color c=f(x,185+dy);
          if(c.R>220&&c.G>220&&c.B>220)white++;
       }
       return white*10>(arrow-left-6)*9;
    };
    Func<int,int,Color> live=(x,y)=>Pixel(frame,x,y);
    int position=marker(live,0)?0:-156;
    if(position!=0&&!marker(live,position))return false;
    using(var stream=DB.Open(scene.File))using(var b=new Bitmap(stream)){
       int sample=marker(b.GetPixel,0)?0:-156;
       if(sample!=0&&!marker(b.GetPixel,sample))return false;
       Func<int,int,Color> f=(x,y)=>live(x,y+position-sample);
       return Diff(f,b,new Rectangle(left,191+sample,(lang==2?220:234)-left,18))<14&&
              Diff(f,b,new Rectangle(left,177+sample,arrow-left,13))<8;
    }
 }
 internal static string IslandStopReason(Route r,int map,int language=1){
    string source=r.Title+" · "+r.Kind+"。";
    if(map!=320)return source+"当前不是南方孤岛内侧。请先核对版本和来源。";
    if(r.Kind=="无限船票"){
       string cry=r.Number==381?(language==2?"Shwahn!":"しゅわーん！"):(language==2?"Hyahhn!":"ひゅああーん！");
       return "与"+r.Title+"对话，停在白色气泡「"+cry+"」的红箭头，先别确认。";
    }
    string words=language==2?"joined your team!":"手持ちに 加わった！ / てもちに くわわった！";
    return "剧情战后，停在加入队伍（"+words+"）的红箭头，先别确认。";
 }
 internal static bool StoryReady(VideoFrame frame,int version,int lang){
    if(frame==null||version<2||version>3||(lang!=1&&lang!=2))return false;
    var r=Route.All.Single(x=>x.V==version&&x.Kind=="剧情赠送");
    var scene=StationScene.For(r,0,0,lang);
    if(scene==null)return false;
    Func<int,int,Color> f=(x,y)=>Pixel(frame,x,y);
    if(!Red(f,381,211))return false;
    // The two Japanese name glyphs differ in one place. The in-game text
    // option changes the rest of this line but not the save's language.
    var name=lang==1?new Rectangle(70,185,15,15):new Rectangle(45,185,32,16);
    using(var stream=DB.Open(scene.File))using(var b=new Bitmap(stream)){
       if(Diff(f,b,name)>=17||Diff(f,b,new Rectangle(40,260,320,190))>=12)return false;
       if(Diff(f,b,new Rectangle(19,183,lang==1?282:162,20))<10)return true;
    }
    if(lang!=1)return false;
    using(var stream=DB.Open(version==2?"storygift-as-jp-kanji.png":"storygift-or-jp-kanji.png"))
    using(var b=new Bitmap(stream))
       return Diff(f,b,new Rectangle(19,183,282,20))<10;
 }
 // The large red Poké Ball overlaps the generic FIGHT-button sample.
 // Accept this screen only for the matching professor gift, map, name and YES.
 internal static bool BirchReady(VideoFrame frame,Route route,int map,int lang){
    if(frame==null||route==null||!route.BirchGift||map!=204||(lang!=1&&lang!=2))return false;
    var scene=StationScene.For(route,0,0,lang);
    if(scene==null||scene.PositionOnly)return false;
    Func<int,int,Color> f=(x,y)=>Pixel(frame,x,y);
    if(!Red(f,269,307)||!Red(f,350,307))return false;
    using(var stream=DB.Open(scene.File))using(var b=new Bitmap(stream)){
       return Diff(f,b,new Rectangle(106,190,190,40))<10&&
              Diff(f,b,new Rectangle(145,209,110,19))<9&&
              Diff(f,b,new Rectangle(274,310,80,26))<12&&
              Diff(f,b,new Rectangle(48,428,230,28))<12;
    }
 }
 // These three large models block the tile directly in front of their
 // origin. Check the reachable view and the actual map independently.
 internal static bool RuinStop(VideoFrame frame,int map,Route r,int language){
    if(frame==null||r==null||r.V<2||r.Task!=1||r.Kind!="定点"||
       r.Number<377||r.Number>379||language<1||language>2||
       map!=(r.Number==377?278:r.Number==378?306:308)||FightMenu(frame))return false;
    var scene=StationScene.For(r,0,0,language);
    if(scene==null||scene.PositionOnly)return false;
    using(var file=DB.Open(scene.File))using(var b=new Bitmap(file)){
       Func<int,int,Color> f=(x,y)=>Pixel(frame,x,y);
       // Avoid the player's outfit and the optional lower-screen Nav page.
       return Diff(f,b,new Rectangle(150,45,100,59))<18&&
              Diff(f,b,new Rectangle(11,176,378,50))<12&&
              Diff(f,b,new Rectangle(56,16,288,150))<16;
    }
 }
 // Route 120 has several Kecleon with exactly the same last line.
 // The story camera is fixed, but the deck and water change color with time.
 internal static bool BridgeStop(VideoFrame frame,Route route,int map,int lang){
    if(frame==null||route==null||!route.StoryBridge||map!=242||
       (lang!=1&&lang!=2)||FightMenu(frame))return false;
    var scene=StationScene.For(route,0,0,lang);
    if(scene==null||scene.PositionOnly)return false;
    Func<int,int,Color> live=(x,y)=>Pixel(frame,x,y);
    int red=0;
    for(int y=205;y<=223;y++)for(int x=378;x<=391;x++){
       var c=live(x,y);
       if(c.R>150&&c.G<85&&c.B<90)red++;
    }
    if(red<15)return false;
    using(var stream=DB.Open(scene.File))using(var b=new Bitmap(stream)){
       if(Diff(live,b,new Rectangle(21,182,201,18))>=12||
          Diff(live,b,new Rectangle(20,201,247,19))>=12)return false;
       // Compare luminance patterns independently of exposure. Exclude
       // the player's outfit, which differs between save files.
       double a=0,d=0,aa=0,dd=0,ad=0,n=0;
       for(int y=16;y<166;y+=3)for(int x=56;x<344;x+=3){
          if(y>85&&x>=207&&x<=255)continue;
          Color c=live(x,y),s=b.GetPixel(x,y);
          double u=c.R+c.G+c.B,w=s.R+s.G+s.B;
          a+=u;d+=w;aa+=u*u;dd+=w*w;ad+=u*w;n++;
       }
       double left=n*aa-a*a,right=n*dd-d*d;
       return left>0&&right>0&&n*ad-a*d>0.78*Math.Sqrt(left*right);
    }
 }
 bool AtStop(){
    if(onGiftReceipt)return GiftReceipt(Start);
    if(trial.StoryBridge)return BridgeStop(game.Frame,trial,Start.MapId,Start.Player.Language);
    if(!HoennTile.Correct(trial,Start))return false;
    if(trial.Task==1&&trial.Number>=377&&trial.Number<=379)
       return FieldVisible()&&RuinStop(game.Frame,Start.MapId,trial,Start.Player.Language);
    if(trial.BirchGift)return BirchFinal(game.Frame,trial,Start.MapId,Start.Player.Language);
    if(trial.Berry)return BerryPrompt(game.Frame,Start.Zone,Start.Player.Language);
    if(trial.GiftEgg)return EggReceipt(game.Frame,Start.Player.Language);
    if(trial.Bin)return Bin44AtStop(game.Frame,trial,Start,Point);
    if(trial.Kind=="无限船票")return EonCry(game.Frame,trial,Start.MapId,Start.Player.Language);
    if(trial.Kind=="剧情赠送")return Start.MapId==320&&StoryReady(game.Frame,Version,Start.Player.Language);
    if(trial.Smash)return Corners(game.Frame,40,246,198,301);
    if(trial.WaterScent)return ScentMenu(game.Frame,Start.Player.Language);
    if(trial.FromField)return Corners(game.Frame,40,246,198,301);
    var scene=StationScene.For(trial,0,0,Start.Player.Language);
    if(scene==null||scene.PositionOnly||game.Frame==null||FightMenu(game.Frame))return false;
    using(var stream=DB.Open(scene.File))using(var b=new Bitmap(stream)){
       Func<int,int,Color> f=(x,y)=>Pixel(game.Frame,x,y);
       if(trial.Number==352&&trial.Task==1)return KecleonLine(f,b);
       if(trial.Number==442&&trial.Task==1)return SpiritombCry(f,b,Start.Player.Language);
       if(trial.Kind=="御三家"&&trial.V<2)
          return Diff(f,b,new Rectangle(38,23,295,19))<8&&Diff(f,b,new Rectangle(37,42,246,20))<10;
       // Match the localized prompt. A Yes/No prompt must also match the
       // pointer, even if the text happens to be identical.
       if(trial.Number==351&&trial.Gift&&!Red(f,381,211))return false;
       // The red arrow bobs vertically. Validate the complete cry and the
       // empty second line separately from the animated arrow.
       if(trial.Number==486)return Start.MapId==306&&Red(f,381,211)&&
          Diff(f,b,new Rectangle(22,182,Start.Player.Language==1?146:65,20))<9&&
          Diff(f,b,new Rectangle(22,203,195,18))<10;
       if(trial.Kind=="幻之地点"||trial.Number==485||trial.Number==249||trial.Number==250||
          trial.Number==131||trial.Number==374||trial.Number==319||trial.Number==323)
          return StationChoice(trial,f,b,Start.Player.Language);
       if(trial.Kind=="化石复活"){
          var box=Version<2?new Rectangle(33,20,286,44):new Rectangle(15,181,357,44);
          return Diff(f,b,box)<10;
       }
       return Diff(f,b,new Rectangle(56,16,288,150))<22&&
              Diff(f,b,new Rectangle(11,176,378,50))<14&&Diff(f,b,new Rectangle(267,302,91,65))<23;
    }
 }
#if !STANDALONE
 internal static bool TraceAmbush=false;
#endif
 void Walk(){
    moveLegs=0;
    if(trial.Fishing){Cast();return;}
    if(trial.Approach){
       tell("正在靠近"+trial.DisplayKind+"的触发点…");
       for(int step=0;step<4;step++){
#if !STANDALONE
          if(TraceAmbush){
             for(int tick=0;tick<2;tick++){
                Run(6,direction);
                var flight=Current();
                tell("APPROACH "+(12*step+6*tick+6)+" "+TinyDistance(Start.Tiny,flight.Tiny,10000)+
                  " "+(FieldVisible()?"map":"other")+" "+(flight.Foe==null?"-":flight.Foe.Detail));
             }
          }else
#endif
          ShadowStep(direction);
          if(!FieldVisible()||FightMenu(game.Frame)){CheckWalkOverlay();return;}
       }
       Run(165);
       CheckWalkOverlay();
       if(FieldVisible())throw new MissedAmbush(trial.DisplayKind);
       return;
    }
    if(trial.Smash){SampleRock();return;}
    bool settle=trial.Kind=="冲浪"||trial.Kind=="洞穴"||trial.Kind=="骑乘";
    // With the slower surf mount in Hoenn the old tap often turned in
    // place. Finish the movement before reversing along the same line.
    int stride=trial.Kind=="骑乘"?30:trial.Kind=="冲浪"?(Version>=2?24:18):settle?12:18;
    int maxLegs=settle&&trial.Kind!="骑乘"?100:60;
    for(int i=0;i<maxLegs;i++){
       if(i%10==0)tell(measuring+trial.Kind+" · "+(direction==128?"左右":"上下")+"短步往返中  "+(i/2+1)+" / "+maxLegs/2);
       int key=i%2==0?direction:direction/2;
       moveLegs++;
       Run(stride,key);
       if(!FieldVisible()||FightMenu(game.Frame)){CheckWalkOverlay();return;}
       // Release before reversing. Holding the next direction during a turn
       // can queue a second tile, and a surfer will eventually walk ashore.
       if(settle){
          Run(trial.Kind=="骑乘"?46:24);
          if(!FieldVisible()||FightMenu(game.Frame)){CheckWalkOverlay();return;}
       }
    }
    if(FieldVisible())throw new Exception("往返后仍未遇敌，已停止移动。请检查是否使用了喷雾、是否在可遇敌区域，或换一个往返方向。");
 }
 sealed class EmptyRock:Exception {}
 FieldPoint sampledExit;
 int MenuLead{get{return trial.Kind=="朋友狩猎"?480:trial.Smash||trial.Approach?180:MeasureWalkMenu?96:0;}}
 bool ReuseExit{get{return trial.Walking||trial.Smash||trial.Fishing&&trial.Kind!="连锁钓鱼";}}
 internal static int NextCast(int current,int missed){
    int[] gaps={148,232,312,414};
    return missed<0||missed>=gaps.Length||current<0||current>1430-gaps[missed]?-1:current+gaps[missed];
 }
 // A verified empty cast at the end of a sampling pass is not a failed
 // initial read. Keep the other fish and offer the unused alternate times.
 internal static bool KeepBankSamples(bool west,bool knownExit,int results,int pass,int delay,int retry){
    return west&&knownExit&&results>0&&pass>0&&pass<bankIntervals.Length&&
       delay>=0&&delay<=1430&&retry>=0&&retry<=4&&NextCast(delay,retry)<0;
 }
 Monster TrialResult(int wait,Monster expected=null){
    if(wait>0)Run(wait,0,false,"等待选中帧");
    bool fromCheckedExit=ReuseExit&&sampledExit!=null;
    if(!fromCheckedExit&&!AtStop())throw new InvalidOperationException("停手画面已变化，未触发。请对照站位图。");
    if(trial.FromField||trial.Smash){
       FieldPoint field;
       if(fromCheckedExit){
          // Every alternate sample starts from the same verified menu exit.
          // Never sample again after a shiny, failed read, or changed party.
          field=sampledExit;
          BackToScent(field.Bytes,field.Frame,field.Live);
          RequireField(field.Live);
       }else{
          if(MenuLead>0){
             // Match the restored menu and the extra NPC ticks present
             // on some maps when the emulator resumes.
             RestoreTrial(Point,anchor,Start);Run(MenuLead);
             if(!AtStop())throw new Exception("试测前已离开游戏菜单，未移动。");
          }
          field=ExitToField(new MT(Start).Take(6500),calibrateMenu:MeasureWalkMenu);
          if(ReuseExit)sampledExit=field;
       }
       BeforeStep(field,Math.Max((trial.Kind=="朋友狩猎"?390:334)+MenuLead,field.Position+72)+idle);
       Walk();
    }else Run(8,256);
    return TrialOutcome(expected);
 }
 internal static bool FreshSingle(State start,State end){
    var m=end.Opponents[0];
    return m!=null&&m.Owner==start.Player.Id&&end.Opponents.Skip(1).All(o=>o==null)&&
       end.Player.Id==start.Player.Id&&end.Player.V==start.Player.V&&end.Player.OT==start.Player.OT&&
       end.MapId==start.MapId&&SameSlots(start.Party,end.Party)&&
       !start.Opponents.Any(o=>o!=null&&SameRecord(o,m));
 }
 internal static string UnconfirmedBattle(Monster[] foes,bool visibleGroup){
    if(visibleGroup)return ShinyWarning(foes)??"未能确认群战里的全部对手，已保留现场。";
    var stars=foes.Where(m=>m!=null&&m.Shiny).Select(m=>m.Detail).ToArray();
    if(stars.Length>0)return "读到闪光个体，尚未确认战斗画面。已暂停，请保留现场。"+string.Join("、",stars);
    return "未能确认新的单只对手，已停止输入。请检查位置、遭遇方式和战斗画面。";
 }
 Monster TrialOutcome(Monster expected=null){
    if(trial.Gift){
       Run(800);
       var received=Current();
       for(int j=0;j<4&&received.Party[partyIndex]==null;j++){Run(180);received=Current();}
       var m=received.Party[partyIndex];
       if(m!=null&&m.Shiny&&(m.Owner!=Start.Player.Id||m.Species!=trial.Number))throw new Exception("发现其他闪光，已暂停。"+m.Detail);
       if(m==null||m.Owner!=Start.Player.Id||m.Species!=trial.Number||trial.GiftEgg!=m.IsEgg||
          received.Party.Where((a,i)=>i!=partyIndex&&!SameRecord(a,Start.Party[i])).Any()||
          !SameSlots(received.Opponents,Start.Opponents))
          throw new Exception("未确认新增队员或队伍发生变化，保留现场。"+(m==null?"":m.Detail));
       return m;
    }
    tell(measuring+"等待战斗菜单，核对实际对手…");
#if !STANDALONE
    if(trial.Walking)tell("LEGS "+moveLegs);
#endif
    int menuChecks=trial.Smash||trial.Bin?27:48;
#if !STANDALONE
    if(Environment.GetEnvironmentVariable("G6_EARLY_MENU")=="1")menuChecks=14;
#endif
    if(trial.Bin)Bin44Wait(menuChecks);
    else for(int j=0;j<menuChecks&&!FightMenu(game.Frame);j++){
       // XY Victory Road. A first transition to the falling-shadow battle
       // loads more assets than a retry. Keep both waits on the same cadence.
       if(j<2&&trial.Task==0&&VictoryShadow(trial.Kind,Start.MapId,Start.Zone))ShadowTransition(j);
       else Run(90);
    }
    // A shiny entrance and the partner's send-out animation can exceed
    // the first check on slow frames. Never press a battle button here.
    Monster entering=null;
    if(!FightMenu(game.Frame)){
       var early=Current();
       if(!FreshSingle(Start,early)){
          if(early.Opponents.Any(m=>m!=null&&m.Shiny))
             throw new Exception(UnconfirmedBattle(early.Opponents,false));
       }else{
          entering=early.Opponents[0];
          if(entering.Shiny&&(expected==null||!Search.Equal(expected,entering)||expected.Ability!=entering.Ability))
             throw new Exception(KeepShiny(expected,entering));
          if(trial.Task==1&&entering.Species!=trial.Number)
             throw new Exception("对手与所选定点不符，已保留战斗。"+entering.Detail);
          tell("已读到"+DB.Name(entering.Species)+(entering.Shiny?" ★":"")+"，等待登场动画结束…");
          for(int j=0;j<80&&!FightMenu(game.Frame);j++)Run(90);
          if(!FightMenu(game.Frame))throw new Exception(UnconfirmedBattle(early.Opponents,false));
       }
    }
    if(trial.Bin&&!FightMenu(game.Frame))throw new Exception(Bin44NoBattle());
    if(trial.Smash&&!FightMenu(game.Frame)){
       // Only a fully restored, stable field with unchanged party and
       // opponents is an empty break. Never dismiss or erase an item prompt.
       if(Start.MapId>=0&&QuickEntry.InMap(game.Frame,Version<2)&&SaveMap()&&
          WildPlaces.Local(trial,location).Length>0){
          var firstStill=Current();
          RequireField(firstStill);
          if(firstStill.Zone==Start.Zone&&!firstStill.Opponents.Any(a=>a!=null&&a.Shiny)){
             Run(60);
             if(QuickEntry.InMap(game.Frame,Version<2)&&SaveMap()&&!FightMenu(game.Frame)){
                var lastStill=Current();
                RequireField(lastStill);
                if(lastStill.Zone==Start.Zone)throw new EmptyRock();
             }
          }
       }
       throw new Exception("碎岩后未确认进入战斗，已暂停。可能没有遇敌或获得了道具，请核对当前画面。");
    }
    var end=Current();
    var foes=end.Opponents;var first=foes[0];
    if(entering!=null&&(!FreshSingle(Start,end)||!SameRecord(entering,first)))
       throw new Exception("登场时现场发生变化，已暂停。请保留战斗。"+entering.Detail);
    bool one=first!=null&&foes.Skip(1).All(m=>m==null);
    if(!one&&trial.Walking&&FightMenu(game.Frame)&&FiveBars(game.Frame)){
       string stars=ShinyWarning(foes);
       if(stars!=null)throw new Exception(stars);
       if(end.MapId!=Start.MapId||!SameSlots(end.Party,Start.Party)||!FreshWalkGroup(foes))
          throw new Exception("走动时触发群战，未能逐只核对，已保留现场。");
       throw new OrdinaryWalkHorde();
    }
    if(!one||!FightMenu(game.Frame)||FiveBars(game.Frame)||!SameSlots(end.Party,Start.Party)||
       Start.Opponents.Any(m=>m!=null&&SameRecord(m,first))){
       throw new Exception(UnconfirmedBattle(foes,FiveBars(game.Frame)));
    }
    if((trial.Task==0||trial.Bin)&&end.MapId!=Start.MapId)throw new Exception("遇敌时地图发生了变化，已保留现场。"+first.Detail);
    if(trial.Bin&&(first.Species!=trial.Number||first.MetLevel.ToString()!=trial.Level)){
       throw new Exception((first.Shiny?"发现闪光，已保留战斗！":"已保留战斗，未替换目标。")+"本次为 "+first.MetLevel+" 级"+first.Detail+"，原目标为 "+trial.Level+" 级"+trial.Title+"。");
    }
    if(trial.Berry&&(end.Zone!=352||!WildPlaces.Local(trial,location).Contains(first.Species)||expected!=null&&expected.Species!=first.Species))
       throw new Exception((first.Shiny?"发现闪光！":"")+"实际对手不符合本次树果田记录，已保留战斗。"+first.Detail);
    if(trial.Smash&&WildPlaces.Local(trial,location).Length>0&&!WildPlaces.Local(trial,location).Contains(first.Species))
       throw new Exception("无法核对本地点的碎岩对手，已保留战斗。"+first.Detail);
    if(trial.Approach&&!WildPlaces.Local(trial,location).Contains(first.Species))
       throw new Exception(first.Shiny?KeepShiny(expected,first):"未能确认是所选突袭，已保留现场。"+first.Detail);
    if(trial.Task==1&&first.Species!=trial.Number)
       throw new Exception("实际出现了"+first.Detail+"，与所选定点不同。已保留战斗。");
    return first;
 }

 public void ReadTrial(Route route,Save save,int axis,bool isolatedProbe=false){
    if(save==null||route.V!=Version||!route.Calibrate&&!(isolatedProbe&&(route.Approach||route.Bin)&&!route.Locked)||route.Walking&&axis!=128&&axis!=32||route.Approach&&axis!=16&&axis!=32&&axis!=64&&axis!=128)
       throw new InvalidOperationException("请先核对游戏版本、来源和行走方向。");
    trial=route;direction=axis;Ready=false;sampledExit=null;onGiftReceipt=false;
    measuredRock=null;rockConfirm=rockTiny=-1;
    if(route.Task==0)CheckWalkOverlay();
    if(FightMenu(game.Frame)&&!route.BirchGift)throw new Exception("已经进入战斗，请先核对当前对手。");
    if(route.GiftEgg)PrepareEggGift(save);
    if(route.Task==0){
       var locationPoint=game.Snapshot();var here=State.Decode(locationPoint);
       if(here.Player.Id!=save.Player.Id||here.Player.V!=Version||here.Player.OT!=save.Player.OT||here.Player.Language!=save.Player.Language)
          throw new Exception("当前现场与存档不符，未发送输入。");
       CheckReview(route,here);
       location=here.MapId;
       if(here.Zone==352&&!route.Berry)throw new Exception("已识别 7 号道路树果田。请选择「树果摇动」，调查摇动的树后停在宝可梦出现的提示。");
       if(route.Berry&&(location!=38||!BerryPrompt(game.Frame,here.Zone,here.Player.Language)))
          throw new Exception("请先调查树果田里摇动的树，停在宝可梦出现的提示。除草、浇水或收获对话不会触发。");
       if((location==148)!=(route.Kind=="朋友狩猎"))
          throw new Exception(location==148?"当前在朋友狩猎区，请选择「朋友狩猎」。":"没有读到朋友狩猎区，已保留现场。");
       if(route.Approach&&!isolatedProbe&&!WildPlaces.Confirmed(route.Kind,WildPlaces.Name(location))){
          var name=WildPlaces.Name(location);
          throw new Exception((name==""?"未识别当前地点":"已识别"+name)+"，这里的"+route.DisplayKind+"还没有双语实测，已停在当前位置。");
       }
       if(route.Approach&&!WildPlaces.AmbushRoom(route.Kind,here.Zone))
          throw new Exception("已识别"+WildPlaces.Name(location)+"，当前分区没有"+route.DisplayKind+"。请对照停手图换到对应分区，未移动。");
       if(route.Approach&&WildPlaces.Local(route,location).Length==0)
          throw new Exception("当前地图没有可核对的"+route.DisplayKind+"记录，未移动。");
       RequireRod(route,here);
       PrepareVictoryDoor(locationPoint,here);
    }
    if(route.Smash){
       if(!SmashPrompt(game.Frame,Version,save.Player.Language))throw new Exception("请按到询问是否使用碎岩，光标停在「はい / Yes」。");
       tell("确认碎岩提示，正在返回游戏菜单计时…");
       Run(8,1);Run(235);
       if(!FieldVisible())throw new Exception("未确认退出碎岩提示，已保留画面。");
    }
    if((route.FromField||route.Smash)&&SaveButton().IsEmpty){
       if(!FieldVisible())throw new Exception("请先在目标区域停稳，回到能自由走动的地图。");
       Run(8,512);Run(130);
    }
    if(route.FromField||route.Smash){
       if(SaveButton().IsEmpty)throw new Exception("未识别游戏菜单，没有移动。");
       TapMenu(116,297,415);
       WaitForMenu(()=>Corners(game.Frame,40,246,198,301),"队伍首页",route);
       // Loading the party right before leaving can introduce a different
       // transition from leaving after a long target wait. Let it settle.
       if(route.Walking)Run(180);
    }
    tell("保留停手画面，核对队伍和训练家…");
    Point=game.Snapshot();Start=State.Decode(Point);
    CheckReview(route,Start);
    if(Start.Player.Id==0||Start.Player.Id!=save.Player.Id||Start.Player.V!=Version||
       Start.Player.OT!=save.Player.OT||Start.Player.Language!=save.Player.Language||
       Start.Player.Language!=1&&Start.Player.Language!=2)
       throw new Exception("需要与当前现场相符的日语或英语存档。");
    RequireRod(route,Start);
    partyIndex=Start.Party.TakeWhile(m=>m!=null).Count();
    if(partyIndex==0||Start.Party.Skip(partyIndex).Any(m=>m!=null)||route.Gift&&partyIndex==6)
       throw new Exception("请核对当前队伍，领取宝可梦时需要留出一个空位。");
    if(route.BirchGift)PrepareBirch();
    if(!AtStop())throw new StopScreenException(route.FromField?"未识别游戏菜单，请检查现场。":
       route.Kind=="剧情赠送"||route.Kind=="无限船票"?IslandStopReason(route,Start.MapId,Start.Player.Language):
       route.Bin?Bin44StopReason(route):
       HoennTile.Needed(route)?HoennTile.Reason(route):
       route.StoryBridge?"120 号道路剧情。和桥上的大吾对话，等变隐龙现身。停在「The startled Pokémon attacked! / おそいかかってきた！」的红箭头。":
       route.Task==1&&route.Number>=377&&route.Number<=379?
       "未识别到"+route.Title+"。请在遗迹内室正对目标，向上走到自然停步，松开方向键，先别按 X。":
       "请对照当前版本停手图，停在最后一步，先别确认。");
    if(HasGiftReceipt(route))PrepareGiftReceipt();
    if(location<0)location=Start.MapId;
    anchor=game.Frame.Copy();charm=save.HasCharm;
    MeasureAtStation(route,save,axis,isolatedProbe);
 }
 void MeasureTrial(bool checkedShadow=false){
    var route=trial;
    tell(measuring+"试测本次遭遇，发现闪光会停在现场…");
    Monster m0;
    for(int retry=0;;retry++){
       try{m0=TrialResult(0);break;}
       catch(EmptyRod){
          int next=NextCast(idle,retry);
          if(KeepBankSamples(Route21Rod,ReuseExit&&sampledExit!=null,paths.Count,attempt,idle,retry)){
             Check();
             RestoreTrial(Point,anchor,Start);
             if(!SameTrial(Current()))throw new Exception("原钓点发生变化，已暂停，请重新读取。");
             Ready=true;
             tell("这次没有咬钩，已回到原钓点，保留前面实测的 "+paths.Count+" 种。");
             return;
          }
          if(next<0||!ReuseExit||sampledExit==null)throw new Exception("连续没有咬钩，已停在游戏提示处。请核对水面与钓竿。");
          tell("游戏提示没有咬钩，已确认没有新对手。正在试测第 "+(retry+2)+" / 5 竿…");
          idle=next;
       }
       catch(EmptyRock){
          if(retry>=3||idle>1070||sampledExit==null)throw new Exception("多次碎岩没有遇敌，已停在地图。");
          tell("已核实本次碎岩没有遇敌并已回到地图。正在试测第 "+(retry+2)+" / 4 次…");
          idle+=104+retry*36;
       }
       catch(OrdinaryWalkHorde){
          if(retry==2||idle>1260)throw new Exception("连续遇到群战，已保留本次战斗。请换个位置再试。");
          tell("走动时遇到群战，已逐只核实没有闪光。正在从原地重测单只路线…");
          if(!ReuseExit||sampledExit==null)RestoreTrial(Point,anchor,Start);
          idle+=92;
       }
    }
    if(m0.Shiny)throw new TrialShinyException("发现闪光，已暂停。"+m0.Detail);

    var values=new MT(Start).Take(6500);
    Delay=Array.IndexOf(values,m0.EC);
    Species=m0.Species;
    spread=TrialSpread(route,Start,m0,values,Delay,charm);
    if(Delay<0||Delay>6100||spread==null||!spread.Matches(values,Delay,m0))
       throw new Exception("实测属性与生成过程不符，保留现场，不列预测帧。"+m0.Detail);
    if(!checkedShadow&&route.Task==0&&idle==0&&ColdShadowSample(route.Kind,Start.MapId,Start.Zone,Delay-moveMt)){
       tell("首次落影进战较慢，正在从原站位再核对一次。");
#if !STANDALONE
       tell("SHADOW RESAMPLE "+(Delay-moveMt));
#endif
       RestoreTrial(Point,anchor,Start);
       MeasureTrial(true);
       return;
    }
    Key=route.Kind+" · "+DB.Name(Species)+" · "+Start.Index+" +"+Delay;
    tell("已核实 "+DB.Name(Species)+"，正在恢复停手画面…");
    RestoreTrial(Point,anchor,Start);
    RememberPath();Ready=true;
 }
 void RestoreTrial(byte[] snapshot,VideoFrame picture,State state){
    BackToScent(snapshot,picture,state);
    if(!AtStop())throw new Exception("未能恢复停手画面，已暂停。");
 }
 // Rendering time can vary independently of the in-game clock. Require
 // a unique match of eight consecutive outputs before using a shorter wait.
 internal static int TrialAdvance(uint[] sequence,uint[] observed,int last){
    if(observed==null||observed.Length!=8||last<0)return -1;
    int found=-1;
    for(int i=0;i<=last&&i+8<=sequence.Length;i++){
       if(sequence[i]!=observed[0])continue;
       int j=1;while(j<8&&sequence[i+j]==observed[j])j++;
       if(j<8)continue;
       if(found>=0)return -1;
       found=i;
    }
    return found;
 }
 bool SameTrial(State now){
    return HoennTile.Correct(trial,now)&&now.Player.Language==Start.Player.Language&&now.Index==Start.Index&&now.MT.SequenceEqual(Start.MT)&&
       now.Tiny.SequenceEqual(Start.Tiny)&&now.MapId==Start.MapId&&now.Zone==Start.Zone&&now.Rod==Start.Rod&&
       SameSlots(now.Party,Start.Party)&&SameSlots(now.Opponents,Start.Opponents);
 }
 string RunTrial(Target t){
    ChoosePath(t);
    var live=Current();
    if(t.Wait<0||(t.Wait&1)!=0||t.Advance!=Delay+t.Wait||t.Advance>300000||t.P==null||
       !SameTrial(live)||!AtStop())throw new Exception("原现场已经变化，请重新读取。");
    var seq=new MT(Start).Take(t.Advance+(trial.Walking?6300:1400));
    if(!spread.Matches(seq,t.Advance,t.P))throw new Exception("这个目标不属于本次读取。");
    // On short waits reuse the verified starting point for a retry.
    int prefix=t.Wait<=360?0:Math.Max(0,t.Wait-(trial.Fishing?450:180));
    var point=Point;var frame=anchor;var near=Start;
    if(prefix>0){
       Run(prefix,0,false,"推进至选中帧");
       if(!AtStop())throw new Exception("已离开原停手画面，未触发。");
       point=game.Snapshot();near=State.Decode(point);frame=game.Frame.Copy();
       int got=TrialAdvance(seq,new MT(near).Take(8),t.Wait);
       // The tree's colour already fixes the insect at the appearance
       // message. The idle NPC clock still runs in this dialogue. Verify
       // it is a forward continuation, plus the exact garden, party and text.
       bool stable=trial.Task!=0||Start.Tiny.SequenceEqual(near.Tiny);
       if(trial.Berry&&!stable&&got>=0&&near.Zone==352){
          int distance=TinyDistance(Start.Tiny,near.Tiny,got+64);
          stable=distance>=0;
#if !STANDALONE
          tell("GARDEN MT "+got+" Tiny "+distance+" expected "+prefix);
#endif
       }
       if(got<0||!HoennTile.Correct(trial,near)||near.Player.Id!=Start.Player.Id||near.Player.V!=Version||near.MapId!=Start.MapId||near.Zone!=Start.Zone||
          near.Player.Language!=Start.Player.Language||near.Player.OT!=Start.Player.OT||
          !SameSlots(near.Party,Start.Party)||!SameSlots(near.Opponents,Start.Opponents)||!stable)
          throw new Exception("菜单推进与实测不一致，未触发。请重新读取。");
       prefix=got;
    }
    if(trial.FromField||trial.Smash)return FieldTarget(t,seq,point,frame,near,prefix);
    int wait=t.Wait-prefix;
    // The Sea Mauville battle transition and the disguised item balls
    // can consume different animation ticks on identical input. One noisy
    // measurement must not accumulate into the next wait.
    bool variableBattle=trial.Task==1&&trial.V>=2&&
       (trial.Number==249||trial.Number==250||trial.Number==100||trial.Number==101);
    int tries=trial.WaterScent||variableBattle?14:6;
    var window=new MeasuredWindow(wait);
    var used=new HashSet<int>();
    for(int i=0;i<tries;i++){
       used.Add(wait);
       tell("第 "+(i+1)+" 次核对 "+DB.Name(Species)+" +"+t.Advance);
#if !STANDALONE
       if(variableBattle)tell("WAIT "+wait+" DELAY "+Delay+" PREFIX "+prefix);
#endif
       var m=TrialResult(wait,t.P);
       if(Search.Equal(t.P,m)&&t.P.Ability==m.Ability)return "已命中并核对 +"+t.Advance+"  "+m.Detail+
           (trial.GiftEgg?"。已核实新增的蛋，请由当前训练家孵化。":"");
       if(m.Shiny)return "发现闪光，已保留现场！"+m.Detail;
       int actual=Array.IndexOf(seq,m.EC);
       // A retry requires the complete real spread and an ordinary opponent.
       var model=m.Species==Species?spread:trial.WaterScent?TrialSpread(trial,Start,m,seq,actual,charm):null;
       if(actual<0||Math.Abs(t.Advance-actual)>(trial.Task==0?360:64)||model==null||!model.Matches(seq,actual,m))
          return "实际遭遇与预测不符，已保留现场。"+m.Detail;
       tell("实测 +"+actual+"，继续核对原目标 +"+t.Advance+"。");
       if(trial.WaterScent||variableBattle){wait=window.Correct(wait,t.Advance-actual);}
       else if(m.Species==Species)wait+=t.Advance-actual;
       if(!trial.WaterScent&&!variableBattle&&used.Contains(wait)){
          // A step can span two game ticks. Try the intervening tick when
          // earlier corrections bounced between the same two positions.
          int center=wait;
          for(int k=1;k<=tries&&used.Contains(wait);k++){
             if(center>=k&&!used.Contains(center-k))wait=center-k;
             else if(!used.Contains(center+k))wait=center+k;
          }
       }
       if(wait<0||i+1==tries)break;
       RestoreTrial(point,frame,near);
    }
    RestoreTrial(Point,anchor,Start);Ready=true;
    return "未命中，已恢复停手画面并保留原目标。";
 }
}

// Only use a spread after reproducing every field of the actual encounter.
sealed class Spread {
 readonly int id,ratio,perfect,rolls,forcedNature,forcedGender;
 public int Rolls{get{return rolls;}}
 readonly bool threeAbilities;
 internal bool AbilityUnresolved {get;private set;}
 internal void RequireAbilityAgreement(){AbilityUnresolved=true;}
 internal static bool CommonAbility(uint word){
    return (int)(word>>31)==MT.Scale(word,3);
 }
 internal static bool FixedThree(int v,int species){
    return v<2&&species>0&&species<=721&&DB.Dex[species][7]=="15";
 }
 readonly uint owner;
 readonly bool hidden,weatherGift,islandGift,giftEgg;
 readonly int prescribed;
 public Spread(int species,uint trainer,bool ha,bool threeIV,bool charm,bool castform=false,bool southern=false,int count=-1,int bonus=0,bool anyAbility=false,int sync=-1,int cute=-1,bool eggGift=false,int scriptedGift=0){
    prescribed=scriptedGift==species&&(species==131||species==319||species==323||species==374)?species:0;
    giftEgg=eggGift&&(species==360||species==175);
    islandGift=southern&&(species==380||species==381);
    weatherGift=castform&&species==351;
    id=species;owner=trainer;ratio=int.Parse(DB.Dex[id][3]);
    hidden=ha;perfect=count>=0?count:threeIV?3:0;rolls=(charm?3:1)+bonus;
    threeAbilities=anyAbility;forcedNature=sync;forcedGender=cute;
 }
 public Monster Draw(uint[] a,ref int n,bool full,Monster result=null){
    if(n<0||n+rolls+12>=a.Length)return null;
    uint ec=a[n++],pid=0;
    for(int j=0;j<rolls;j++){
       pid=a[n++];
       if(Monster.IsShiny(pid,owner))break;
    }
    // Gift-specific fixed stats skip their rolls entirely. The bit positions
    // follow the generation order HP, Atk, Def, SpA, SpD, Spe.
    int mask=weatherGift?8:prescribed==374?20:0;
    for(int k=0;k<perfect;){
       if(n+10>=a.Length)return null;
       int bit=1<<MT.Scale(a[n++],6);
       if((mask&bit)==0){mask|=bit;k++;}
    }
    int iv=n;n+=weatherGift?5:prescribed==131?0:prescribed==374?4:6-perfect;
    var agree=!AbilityUnresolved||CommonAbility(a[n]);
    int ability=weatherGift||islandGift||giftEgg||prescribed!=0?0:threeAbilities?MT.Scale(a[n++],3):hidden?2:(int)(a[n++]>>31);
    int nature=weatherGift?9:prescribed==131?6:prescribed==319?3:prescribed==323?17:forcedNature>=0?forcedNature:MT.Scale(a[n++],25);
    int sex=weatherGift||prescribed==319||prescribed==323?1:ratio==255?2:ratio==254?1:ratio==0?0:forcedGender>=0?forcedGender:MT.RollGender(a[n++],ratio);
    if(!agree||!full&&!Monster.IsShiny(pid,owner))return null;
    if(result==null)result=new Monster{IV=new int[6]};
    for(int k=0;k<6;k++)result.IV[Filter.DisplayOrder[k]]=prescribed==131?(k==0?31:20):
       (mask&(1<<k))!=0?31:(int)(a[iv++]>>27);
    result.EC=ec;result.PID=pid;result.Species=id;result.Owner=owner;
    result.Gender=sex;result.Ability=ability;result.Nature=nature;
    return result;
 }
 public bool Matches(uint[] values,int index,Monster actual){
    var p=Draw(values,ref index,true);
    return Search.Equal(p,actual)&&p.Ability==actual.Ability;
 }
 public IEnumerable<Target> Rows(State s,int delay,Filter f){
    var a=new MT(s).Take(f.Max+160);
    for(int i=delay;i<=f.Max;i+=2){
       if(i<f.Min)continue;
       int n=i;
       var p=Draw(a,ref n,!f.OnlyShiny);
       if(p!=null&&f.Matches(p))yield return new Target{P=p,Wait=i-delay,Advance=i,Id=owner};
    }
 }
}
