using System;
using System.Drawing;
using System.Linq;

// The Kalos introduction keeps advancing on its own while this line is visible.
// We sample the original game's sequence, then verify the generated trainer in-game.
partial class Hunt {
 internal static bool KalosName(VideoFrame frame,int language=2){
    if(frame==null||!(frame.Size==new Size(400,480)||frame.Size==new Size(800,960)))return false;
    if(!NameKeys.Available(language))return false;
    using(var stream=DB.Open(StationScene.LookFile(0,0,0,language)))using(var image=new Bitmap(stream)){
       Func<int,int,Color> read=(x,y)=>Pixel(frame,x,y);
       if(KalosDiff(read,image.GetPixel,38,201,146,20)>=19||
          KalosDiff(read,image.GetPixel,0,60,28,102)>=21)return false;
       // In Italian the text fits on one line in both scenes. The preceding
       // question uses a different camera and has a red Yes/No cursor.
       if(language==4){
          for(int x=269;x<286;x++)for(int y=64;y<80;y++){
             var c=read(x,y);
             if(c.R>138&&c.R>c.G*2&&c.B<99)return false;
          }
          int portrait=RecognizeLook(frame,0,false);
          if(portrait<0)return false;
          using(var sample=DB.Open(StationScene.LookFile(0,portrait/3,portrait%3,language)))
          using(var detail=new Bitmap(sample))
             return KalosDiff(read,detail.GetPixel,155,112,97,48)<16;
       }
       return true;
    }
 }
 int AdvanceKalosId(int ticks,uint[] origin){
    if(ticks>0)Run(ticks,0,false,"正在等待开场乱数");
    if(!KalosName(game.Frame,Start.Player.Language))throw new Exception("未找到博士称赞名字的画面，已停在按键前。");
    Check();Run(840,256);
    var after=Current();
    if(after.Player.Gender!=Start.Player.Gender||after.Player.Language!=Start.Player.Language||after.Starter!=null||KalosName(game.Frame,Start.Player.Language))
       throw new Exception("无法核对开场，保留现场。");
    var rng=new Tiny(origin);
    for(int i=0;i<64+ticks/30;i++){
       if(rng.Same(after.Tiny))return i;
       rng.Next();
    }
    throw new Exception("开场乱数与读取点不符，已暂停。");
 }
 void ReturnToName(VideoFrame picture,byte[] snapshot,State origin){
    Check();game.Restore(snapshot);RestoreImage(picture);
    var state=Current();
    if(!new Tiny(origin.Tiny).Same(state.Tiny)||state.Index!=origin.Index||!state.MT.SequenceEqual(origin.MT)||
       state.Player.V!=origin.Player.V||state.Player.Gender!=origin.Player.Gender||state.Player.Id!=0||
       state.Player.Language!=origin.Player.Language||state.Player.OT!=origin.Player.OT||!KalosName(game.Frame,state.Player.Language))
       throw new Exception("恢复开场未通过核对，已暂停。");
 }
 public int KalosAppearance{get;private set;}
 void ReadKalos(){
    Point=game.Snapshot();Start=State.Decode(Point);
    if(!KalosName(game.Frame,Start.Player.Language))throw new Exception("确认名字后，停在博士称赞名字的对话框，先别再按键。");
    if(Start.Player.V!=Version||!NameKeys.Available(Start.Player.Language)||Start.Player.Id!=0||Start.Player.OT.Length==0||Start.Starter!=null)
       throw new Exception("请使用 X／Y 的独立新游戏，核对主角和名字。");
    int look=RecognizeLook(game.Frame,Version,false);
    if(look<0||look/3!=Start.Player.Gender)throw new Exception("无法核对主角形象，已在按键前暂停。");
    KalosAppearance=look%3;
    Key="XY · "+new Tiny(Start.Tiny);
    var picture=game.Frame.Copy();
    tell("正在试按开场确认，测量本局编号偏移…");
    Delay=AdvanceKalosId(0,Start.Tiny);
    if(Delay<1||Delay>32)throw new Exception("开场偏移超出实测范围，已暂停。");
    var test=new Tiny(Start.Tiny);test.Skip(Delay);
    VerifyKalosId(test.Next());
    ReturnToName(picture,Point,Start);Ready=true;
 }
 Profile VerifyKalosId(uint id){
    Run(1660,0,false,"等待游戏生成编号");
    var end=State.Decode(game.Snapshot()).Player;
    for(int j=0;j<4&&end.Id==0;j++){Run(200);end=State.Decode(game.Snapshot()).Player;}
    if(end.Id!=id||end.Id==0||end.V!=Version||end.Language!=Start.Player.Language||end.OT!=Start.Player.OT||end.Gender!=Start.Player.Gender)
       throw new Exception("未能核对编号，已留在当前画面。实际 "+end);
    return end;
 }
 // A snapshot serializes the entire emulator. On long waits, space them
 // further apart but always re-read the generator and leave a measured tail.
 internal static int KalosBlock(int remaining){
    if(remaining<=24)return 0;
    return (int)Math.Min(21600L,(remaining-16L)*30);
 }
 // Only schedule neutral input. The measured state, not the estimate,
 // determines how many advances remain. Never confirm on an estimate.
 internal static int MeasuredBlock(int remaining,long steps,int advances,bool cautious){
    if(remaining<=24||cautious)return KalosBlock(remaining);
    long pace=steps>0&&advances>0?Math.Min(82L,Math.Max(30L,(steps/advances)*9L/10L)):65L;
    return (int)Math.Min(21600L,(remaining-12L)*pace);
 }
 string ExecuteKalosId(Target t,VideoFrame picture){
    // Four independent animations consume TinyMT. A tick estimate only moves
    // the clock. Never accept the estimate until we observe the actual state.
    int remaining=t.Wait;
    long elapsed=0;
    bool cautious=false;
    var near=Start;var cursor=Point;var view=picture;
    // Measure advances between checkpoints. Retrying from near the
    // selected row avoids replaying a long opening on each correction.
    while(remaining>24){
       int block=MeasuredBlock(remaining,elapsed,t.Wait-remaining,cautious);
       Run(block,0,false,"等待开场推进，剩余约 "+remaining+" 次");
       if(!KalosName(game.Frame,Start.Player.Language))throw new Exception("开场画面已变化，未继续。");
       byte[] latest=game.Snapshot();
       var next=State.Decode(latest);
       var rng=new Tiny(near.Tiny);
       int used=0;
       while(used<=block/30+8&&!rng.Same(next.Tiny)){rng.Next();used++;}
       if(used==0||!rng.Same(next.Tiny)||next.Player.Id!=0||
          next.Player.V!=Version||next.Player.OT!=Start.Player.OT||next.Player.Language!=Start.Player.Language||next.Player.Gender!=Start.Player.Gender)
          throw new Exception("开场推进无法核对，已暂停。");
       if(used>remaining){
          if(cautious)throw new Exception("实测推进超过预期，已暂停。");
          tell("已核对推进速度，回到刚才的读取点，保持原名。");
          ReturnToName(view,cursor,near);
          cautious=true;continue;
       }
       elapsed+=block;
#if !STANDALONE
       Console.WriteLine("ID checkpoint "+block+" ticks used "+used+" remaining "+(remaining-used));
#endif
       remaining-=used;
       near=next;cursor=latest;view=game.Frame.Copy();
    }
    // Keep repeated final confirmations short. After a long calibrated
    // wait, move close to the chosen point without sending a single key.
    if(remaining>=12&&!cautious&&elapsed>0){
       int trim=(remaining-5)*75;
       Run(trim,0,false,"接近目标编号，正在核对开场乱数");
       if(!KalosName(game.Frame,Start.Player.Language))throw new Exception("开场画面已变化，未继续。");
       byte[] trimmed=game.Snapshot();
       var close=State.Decode(trimmed);
       int advance=TinyDistance(near.Tiny,close.Tiny,trim/30+8);
       if(advance<0||close.Player.Id!=0||close.Player.V!=Version||close.Player.OT!=Start.Player.OT||
          close.Player.Language!=Start.Player.Language||close.Player.Gender!=Start.Player.Gender)
          throw new Exception("未能核对开场乱数，已保留画面。");
       if(advance>remaining)ReturnToName(view,cursor,near);
       else {remaining-=advance;near=close;cursor=trimmed;view=game.Frame.Copy();}
#if !STANDALONE
       Console.WriteLine("ID trim "+trim+" ticks used "+advance+" remaining "+remaining);
#endif
    }
    int goal=Delay+remaining;
    var check=new Tiny(near.Tiny);check.Skip(goal);
    if(check.Next()!=t.Id)throw new Exception("所选行不属于本次读取。");
    int lower=0,upper=int.MaxValue;
    int ticks=remaining*90;
    for(int trial=0;trial<10;trial++){
       tell("第 "+(trial+1)+" 次 · 等待目标编号，保持原名");
       int got=AdvanceKalosId(ticks,near.Tiny);
       Console.WriteLine("id wait="+ticks+" actual="+got+" wanted="+goal);
       if(got==goal){
          var actual=VerifyKalosId(t.Id);
          return "已命中并核对  "+actual;
       }
       ReturnToName(view,cursor,near);
       if(got<goal)lower=ticks+1;else upper=ticks-1;
       if(lower>upper)break;
       ticks=upper==int.MaxValue?checked(ticks+(goal-got)*86):lower+(upper-lower)/2;
    }
    if(near!=Start)ReturnToName(picture,Point,Start);
    Ready=true;
    return "此编号未能命中，已回到原停手点。可以重试或改选其他行。";
 }
}
