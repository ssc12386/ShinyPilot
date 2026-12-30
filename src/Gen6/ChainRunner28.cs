using System;
using System.Linq;

partial class Hunt {
 // This mode never calls ReadTrial, Execute, Restore or retry logic. There is
 // one cast, at most one reel and exactly one possible Run touch per encounter.
 // Do not adopt another technique's site or a count from the manual assistant.
 internal readonly Chain28 FishingProgress28=new Chain28();
 internal static string ShoreHint28(int version){
    return version<2?"请到 15 号道路的实走点，贴住西岸朝右，打开 PSS，先别抛竿。":
                     "请到 110 号道路实走图中两簇花之间的岸边，向下对水，先别抛竿。";
 }
 // One flag per registered rod: 1 Old, 2 Good, 4 Super. Each game and
 // language must have a measured consecutive catch at this exact bank.
 // Entry order X-JP X-EN Y-JP Y-EN AS-JP AS-EN OR-JP OR-EN.
 static readonly byte[] ReviewedRods28={0,0,0,0,1,0,1,0};
 internal static int RodMask28(int version,int language){
    return version>=0&&version<4&&(language==1||language==2)?ReviewedRods28[version*2+language-1]:0;
 }
 internal static bool RodAllowed28(int version,int language,int item){
    return item>=445&&item<=447&&(RodMask28(version,language)&(1<<(item-445)))!=0;
 }
 internal static string RodLabel28(int version,int language){
    return string.Join("、",Enumerable.Range(445,3).Where(x=>RodAllowed28(version,language,x)).Select(Route.RodName));
 }
 internal static bool ChainMethod28(Route r,int version,int language,string area){
    return r!=null&&r.Task==0&&r.V==version&&r.Kind=="连锁钓鱼"&&!r.Locked&&
           RodMask28(version,language)!=0&&
           area==(version<2?"15号道路":"110号道路")&&SiteReview.Block(r,language,area)=="";
 }
 void FishRefresh28(){
    Check();
    for(int k=0;k<8&&!game.Updated;k++)Run(1);
    if(!game.Updated||!Frame28(game.Frame))throw new InvalidOperationException("未取得新的双屏画面，已停手。");
 }
 // The bottom HUD can remain visible behind an upper-screen dialogue.
 // At these exact banks the water also spans the lower part of the top screen.
 internal static bool ShoreWater28(VideoFrame f,int v){
    if(!Frame28(f))return false;
    int blue=0;
    for(int y=184;y<228;y+=4)for(int i=0;i<20;i++){
       var c=Pixel(f,v<2?245+i*5:85+i*12,y);
       if(c.B>=67&&c.B>c.R+32&&c.B>c.G-6)blue++;
    }
    return blue>=146;
 }
 bool FishField28(){
    var f=game.Frame;
    return ShoreWater28(f,Version)&&!FightMenu(f)&&!PssWalkNotice(f)&&QuickEntry.InMap(f,Version<2)&&SaveMap()&&
           !Bite(f)&&!NoBite(f,Version,approvedSave.Player.Language);
 }
 void ValidateField28(){
    FishRefresh28();
    if(!FishField28())throw new InvalidOperationException("未确认自由行动画面。"+ShoreHint28(Version));
 }
 State ReadBank28(out Bank28 bank){
    ValidateField28();
    var raw=State.Unpack(game.Snapshot(),true);
    Check();
    var s=State.Read(raw);
    CheckReview(trial,s);
    RequireRod(trial,s);
    if(!RodAllowed28(Version,s.Player.Language,s.Rod))
       throw new InvalidOperationException(Route.RodName(s.Rod)+"尚未通过此处连续钓鱼实测，未抛竿。可用"+RodLabel28(Version,s.Player.Language)+"，或改用单竿。");
    bank=Bank28.Read(raw,State.RngOffset(raw),Version<2);
    if(!bank.Reviewed(Version,s.Player.Language,s.MapId,s.Zone))
       throw new InvalidOperationException(bank.Help(Version,s.Player.Language));
    if(!SameBoat28(s,s)||WildPlaces.Local(trial,s.MapId,s.Rod).Length==0)
       throw new InvalidOperationException("未确认钓竿、队伍或当地鱼种，已暂停。");
    var more=OtherSlots29(raw,State.RngOffset(raw),Version);
    if(FirstStar29(s,more)!=null)throw new InvalidOperationException("有闪光记录，已暂停，请先核对游戏现场。");
    if(more.Any(m=>m!=null))throw new InvalidOperationException("上一场存在额外对手记录，已暂停。");
    return s;
 }
 void CheckStars28(State s){
    ProtectStars29(s,null);
 }
 State CheckFish28(Monster previous){
    Check();FishRefresh28();
    var s=Current();
    CheckStars28(s);
    if(!FishMenu28(game.Frame))throw new InvalidOperationException("没有确认单只野生战斗主菜单，保留现场。");
    CheckReview(trial,s);
    if(!OneFish28(Start,s,previous))
       throw new InvalidOperationException("未确认本竿唯一的新对手，已保留战斗。");
    return s;
 }
 void WaitFish28(){
    // Wait without touching any battle input, even if an animation is long.
    // Never move through the second menu if Run failed.
    for(int i=0;i<110;i++){
       Run(i<6?72:42);FishRefresh28();
       if(!FightMenu(game.Frame))continue;
       // The red centre may appear before the blue Run region has slid
       // into position. Wait with neutral input for the complete menu.
       for(int j=0;j<10;j++){
          Run(j==0?18:12);FishRefresh28();
          if(FishMenu28(game.Frame))return;
       }
       var observed=Current();
       CheckStars28(observed);
       throw new InvalidOperationException("战斗主菜单或血条未核实，已保留现场。");
    }
    CheckStars28(Current());
    throw new InvalidOperationException("未确认本竿进入单只战斗，已停止输入。");
 }
 State BackFromRun28(Monster last,Bank28 bank){
    for(int i=0;i<65;i++){
       Run(24);FishRefresh28();
       // A surviving menu can mean a failed escape or a trapped player.
       // Never try another touch, and never send A or B to dismiss a message.
       if(FightMenu(game.Frame)){
          // The blurred red command screen is visible during a successful
          // fade as well as during the opponent's turn after a failed escape.
          // Wait with neutral input. Never touch the Run region twice.
          if(i<4||!FishMenu28(game.Frame))continue;
          CheckStars28(Current());
          break;
       }
       if(!FishField28())continue;
       Run(42);
       Bank28 after;
       var map=ReadBank28(out after);
       if(!bank.Same(after)||!SameBoat28(Start,map)||!CleanAfter28(map,last))
          throw new InvalidOperationException("逃跑后位置、队伍、钓竿或对手记录有变，未抛下一竿。");
       return map;
    }
    throw new InvalidOperationException("没有确认逃跑成功，未再次点按。请手动核对战斗。");
 }
 bool chainStarted28;
 internal void FishContinuously28(Route route,Save save,string area,int limit=0){
    if(chainStarted28||trial!=null||Ready||HasNursery||save==null||save.Player==null||
       !ChainMethod28(route,Version,save.Player.Language,area)||limit<0)
       throw new InvalidOperationException("请在已复核地点重新开始连续钓鱼。");
    Check();
    BindReview(route,save,area);
    trial=route;chainStarted28=true;

    try{
       if(game.Touch||game.StickX!=0||game.StickY!=0)throw new InvalidOperationException("请松开触控和摇杆，已暂停。");
       ValidateField28();Run(18);
       RunRods28(route,save,area,limit);
    }finally{
       game.Touch=false;game.Keys=0;game.StickX=game.StickY=0;
       paint();
    }
 }
 void RunRods28(Route route,Save save,string area,int limit){
       var count=FishingProgress28;
       Monster previous=null;
       Bank28 bank;
       Start=ReadBank28(out bank);
       if(Start.Opponents.Skip(1).Any(m=>m!=null)||!SameRecord(Start.Foe,Start.Opponents[0]))
          throw new InvalidOperationException("上一场的对手记录尚未厘清，未抛竿。");
       count.Rod=Route.RodName(Start.Rod);
       while(true){
          Check();
          int rod=count.Hooked+1;
          tell(area+" · 第 "+rod+" 竿，随时可停止。");
          ValidateField28();
          CastAndWait29();
          State encounter=CheckFish28(previous);
          var fish=encounter.Foe;
          int advance;
          int bonus=Bonus28(route,Start,fish,save.HasCharm,count.LastBonus,out advance);
          if(bonus<0)throw new InvalidOperationException("本竿属性、种类或连锁加成未核实，已保留战斗。"+fish.Detail);
          Run(14);
          var still=CheckFish28(previous);
          if(!RepeatFish28(fish,still.Foe))
             throw new InvalidOperationException("两次读取的对手不一致，已保留战斗。");
          count.Hooked++;count.LastBonus=bonus;
          count.LastVerified="最近核实的普通对手 "+DB.Name(fish.Species)+"，PID "+fish.PID.ToString("X8")+
             "，抛竿前现场 +"+advance+"，"+(bonus+(save.HasCharm?3:1))+" 次判定。";
          long verifiedTick=game.Ticks;
          tell("第 "+rod+" 竿 · "+DB.Name(fish.Species)+"，本竿 "+(bonus+(save.HasCharm?3:1))+" 次判定。已核实普通单只，准备逃跑。");
          ConfirmRun29(fish,previous,verifiedTick);
          TapMenu(200,461,14);
          var back=BackFromRun28(fish,bank);
          count.Escaped++;
          previous=fish;Start=back;
          tell(count.Progress+"。已回到原钓点。");
          if(limit>0&&count.Escaped>=limit)return;
       }
 }
}