using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;

partial class Hunt {
 // Game item identifiers, not PK6 Ball values. Safari/event-only balls are not bag choices.
 static readonly string[] throwNames6={"","大师球","高级球","超级球","精灵球","","网纹球","潜水球","巢穴球","重复球","计时球","豪华球","纪念球","黑暗球","治愈球","先机球"};
 static readonly int[] throwOrder6={4,3,2,15,13,10,9,8,7,6,11,12,14,1};
 internal static string WildBallName6(int ballId){
    return ballId>0&&ballId<throwNames6.Length?throwNames6[ballId]:"";
 }
 sealed class WildPocket6 {
    public readonly int[] qty=new int[16];
    public readonly List<int> order=new List<int>();
    public int[] Choices(){return throwOrder6.Where(i=>qty[i]>0).ToArray();}
 }
 static int BallOffset6(int v){return v<2?0x14d4c:0x14e5c;}
 static WildPocket6 Pocket6(byte[] bytes,int begin){
    if(bytes==null||begin<0||bytes.Length-begin<0x640)throw new Exception("没有读全背包，已暂停。");
    var result=new WildPocket6();
    for(int j=0;j<0x640;j+=4){
       int id=BitConverter.ToUInt16(bytes,begin+j);
       if(WildBallName6(id).Length==0)continue;
       int n=BitConverter.ToUInt16(bytes,begin+j+2);
       if(n==0)continue;
       if(n>999||result.qty[id]>0)throw new Exception("背包数量无法核对，未投球。");
       result.qty[id]=n;result.order.Add(id);
    }
    return result;
 }
 internal static int[] WildBalls6(Save save){
    if(save==null||save.Player==null||save.Player.V<0||save.Player.V>3||save.Bytes==null||
       save.Bytes.Length!=(save.Player.V<2?0x65600:0x76000))return new int[0];
    try{return Pocket6(save.Bytes,0x400).Choices();}catch(Exception){return new int[0];}
 }
 static bool ThrowScreen6(VideoFrame f){
    return f!=null&&((f.Width==400&&f.Height==480)||(f.Width==800&&f.Height==960));
 }
 internal static bool WildMenu6(VideoFrame f){
    if(!ThrowScreen6(f)||!FightMenu(f)||FiveBars(f))return false;
    int bag=0,run=0,team=0;
    for(int y=447;y<478;y+=2)for(int x=0;x<70;x+=2){
       var c=Pixel(f,44+x,y);
       if(c.R>=175&&c.G>=100&&c.G>c.B+46&&c.R>c.B+50)bag++;
       c=Pixel(f,165+x,y);
       if(c.B>=151&&c.G>100&&c.B>c.R+35&&c.B>c.G+15)run++;
       c=Pixel(f,286+x,y);
       if(c.G>=120&&c.G>c.R+32&&c.G>c.B+22)team++;
    }
    return bag>=100&&run>=80&&team>=65;
 }
 sealed class ThrowSite6{
    public State state;
    public WildPocket6 pocket;
 }
 static void PlayerCheck6(Save file,int v,State s){
    if(file==null||file.Player==null||s==null||s.Player==null||
       v<0||v>3||file.Player.V!=v||s.Player.V!=v||file.Player.Id!=s.Player.Id||
       file.Player.OT!=s.Player.OT||s.Player.Language!=file.Player.Language||
       (s.Player.Language!=1&&s.Player.Language!=2))
       throw new Exception("请核对当前游戏、训练家和存档。支持日文或英文的 X、Y 和宝石复刻。");
 }
 static void OneFoe6(byte[] data,int o,State now,Monster expected){
    Monster m=now.Foe;
    if(m==null||m.IsEgg||m.Owner!=now.Player.Id||now.Opponents[0]==null||now.Party[0]==null||
       now.Opponents.Skip(1).Any(x=>x!=null)||now.Party.Any(x=>SameRecord(x,m))||
       (expected!=null&&!SameRecord(m,expected)))throw new Exception("没有核对到同一只野生宝可梦，未投球。");
    int p=o-(now.Player.V<2?10828904:0xa56f5c);
    for(int i=1;i<6;i++)if(Monster.Read(data,p+484*i)!=null)
       throw new Exception("检测到多只对手，未投球。请先留下一只野生宝可梦。");
 }

 // LiveBalls6 and CatchWild6 must share this Hunt on the emulation thread.
 // The caller retains only the read-only key for a menu/confirmation check.
 internal string WildCatchKey6 {get;private set;}
 readonly int[] cachedStock6=new int[16];
 long stockFrame6=-1;
 internal int WildBallCount6(int ballId){
    return stockFrame6<0||WildBallName6(ballId).Length==0?-1:cachedStock6[ballId];
 }
 string CatchKey6(State s){
    return s.Player.V+"-"+s.Player.Id.ToString("X8")+"-"+s.Foe.Species+"-"+s.Foe.EC.ToString("X8")+"-"+s.Foe.PID.ToString("X8")+"-"+game.Ticks;
 }
 ThrowSite6 ThrowRead6(Save save,Monster expected,bool battle){
    Check();
    if(save==null||save.Player==null||game==null)throw new Exception("请先载入游戏存档。");
    if(battle&&!WildMenu6(game.Frame))throw new Exception("请在单只野生战斗的指令菜单投球。");
    var raw=State.Unpack(game.Snapshot(),true);
    var s=State.Read(raw);
    Check();PlayerCheck6(save,Version,s);
    int o=State.RngOffset(raw);
    OneFoe6(raw,o,s,expected);
    var bag=Pocket6(raw,o+BallOffset6(Version));
    return new ThrowSite6 {state=s,pocket=bag};
 }
 internal int[] LiveBalls6(Save save){
    WildCatchKey6=null;stockFrame6=-1;Array.Clear(cachedStock6,0,cachedStock6.Length);
    var now=ThrowRead6(save,null,true);
    WildCatchKey6=CatchKey6(now.state);stockFrame6=game.Ticks;
    now.pocket.qty.CopyTo(cachedStock6,0);
    return now.pocket.Choices();
 }
 static bool Golden6(Color c){return c.R>225&&c.G>140&&c.R>c.B+112&&c.G>c.B+70;}
 static int GoldArea6(VideoFrame f,int x,int y,int w,int h){
    int seen=0;
    for(int dx=-w;dx<=w;dx+=2)for(int dy=-h;dy<=h;dy+=2)
       if(Golden6(Pixel(f,x+dx,y+dy)))seen++;
    return seen;
 }
 static bool Pockets6(VideoFrame f){
    if(!ThrowScreen6(f))return false;
    int blue=0,red=0,green=0,purple=0;
    for(int x=53;x<=75;x+=2)for(int y=259;y<=281;y+=2){
       var a=Pixel(f,x,y);
       if(a.B>139&&a.B>a.R+51&&a.G>a.R+24)blue++;
       a=Pixel(f,x+160,y);
       if(a.R>154&&a.R>a.G+75&&a.R>a.B+80)red++;
       a=Pixel(f,x,y+85);
       if(a.G>110&&a.G>a.B+22&&a.G>a.R+40)green++;
       a=Pixel(f,x+160,y+85);
       if(a.R>90&&a.B>144&&a.B>a.G+45&&a.B>a.R+25&&a.R>a.G+23)purple++;
    }
    return blue>=41&&red>=44&&green>=39&&purple>=35;
 }
 static bool HoennPockets6(VideoFrame f){
    if(!ThrowScreen6(f))return false;
    int green=0,blue=0,pink=0,red=0;
    for(int i=-14;i<=14;i+=2)for(int j=-12;j<=12;j+=2){
       var c=Pixel(f,62+i,294+j);
       if(c.G>113&&c.G>c.R+28&&c.G>c.B+28)green++;
       c=Pixel(f,62+i,364+j);
       if(c.B>142&&c.B>c.G+37&&c.B>c.R+70)blue++;
       c=Pixel(f,241+i,307+j);
       if(c.R>148&&c.B>116&&c.R>c.G+60&&c.B>c.G+47)pink++;
       c=Pixel(f,241+i,378+j);
       if(c.R>158&&c.R>c.G+71&&c.R>c.B+59)red++;
    }
    return green>75&&blue>72&&pink>47&&red>83;
 }
 static bool Arrow6(VideoFrame f,int x){
    int blue=0;
    for(int i=-13;i<=13;i+=2)for(int j=-13;j<=13;j+=2){
        var c=Pixel(f,x+i,450+j);
        if(c.B>160&&c.B>c.R+46&&c.B>c.G+17)blue++;
    }
    return blue>78;
 }
 static int Page6(VideoFrame f,int n,bool xy=true){
    if(!ThrowScreen6(f)||n<1||n>14)return -1;
    bool left=Arrow6(f,70),right=Arrow6(f,135);
    int last=(n-1)/6;
    int page=!left?0:right?1:last;
    if(left!=(page!=0)||right!=(page<last)||page>last)return -1;
    for(int k=0;k<6;k++){
       int hit=xy?GoldArea6(f,56+(k%2)*160,268+k/2*60,5,8):
                  GoldArea6(f,64+(k%2)*160,272+k/2*56+(k%2)*6,7,5);
       if(k+page*6<n?hit<(xy?38:25):hit>(xy?13:11))return -1;
    }
    return page;
 }
 // Coarse color statistics of the item in the confirmation dialog. No text
 // recognition or slot index alone authorizes the final use command.
 static readonly byte[][] WildIcon6={
    null,
    new byte[]{205,51,217,196,62,238,237,74,212,177,97,226,175,76,234,154,39,201,171,172,181,132,124,156,124,116,148},
    new byte[]{209,209,168,115,132,148,231,194,47,144,146,117,144,146,118,169,153,68,171,172,181,136,135,138,137,132,125},
    new byte[]{112,176,231,57,156,255,139,123,176,66,123,207,57,135,239,131,62,110,171,172,181,124,129,157,116,120,150},
    new byte[]{255,207,106,255,148,57,246,133,57,232,139,60,241,140,58,232,108,57,171,172,181,146,130,138,134,120,130},
    null,
    new byte[]{107,166,173,77,177,193,83,103,110,81,129,138,82,137,147,79,90,95,171,172,181,127,130,144,119,124,139},
    new byte[]{248,254,254,199,215,248,203,203,245,151,219,227,138,197,243,104,172,254,150,168,180,111,136,164,87,122,155},
    new byte[]{215,237,143,177,214,94,187,207,102,130,187,69,145,195,77,120,168,64,171,172,181,130,137,139,132,132,132},
    new byte[]{237,212,157,191,186,106,240,137,57,199,179,95,209,195,93,227,116,57,171,172,181,146,144,138,131,125,130},
    new byte[]{209,167,145,160,109,94,170,135,131,226,222,221,235,229,231,232,221,249,171,172,181,146,144,162,132,131,147},
    new byte[]{226,194,135,196,146,97,157,113,76,159,149,149,132,125,135,104,107,115,216,176,97,221,176,122,178,124,118},
    new byte[]{255,255,255,255,255,255,246,242,253,242,232,230,246,240,242,232,221,249,210,164,160,188,138,146,173,127,134},
    new byte[]{83,115,77,87,144,71,78,112,78,117,172,60,123,196,67,77,141,69,183,95,16,183,120,22,150,71,33},
    new byte[]{255,193,231,255,151,216,251,118,212,237,115,213,244,124,213,253,206,187,148,137,206,161,122,205,158,141,196},
    new byte[]{229,248,205,141,201,213,238,236,21,224,229,32,236,238,19,118,179,136,172,171,113,145,141,76,99,116,88},
 };
 static bool CyanButton6(VideoFrame f){
    int seen=0;
    for(int dy=-8;dy<=8;dy+=2)for(int dx=-97;dx<=97;dx+=2){
       var c=Pixel(f,171+dx,454+dy);
       if(c.G>190&&c.B>180&&c.B>c.R+32&&c.G>c.R+32)seen++;
    }
    return seen>615;
 }
 internal static int DialogWildBall6(VideoFrame f,bool xy=true){
    if(!ThrowScreen6(f)||(xy?GoldArea6(f,171,454,97,8)<612:!CyanButton6(f)))return 0;
    var feature=new int[27];int j=0;
    for(int y=289;y<=297;y+=4)for(int x=84;x<=92;x+=4){
       int r=0,g=0,b=0;
       for(int i=0;i<4;i++)for(int k=0;k<4;k++){
          var c=Pixel(f,x+i,y+k);
          r+=c.R;g+=c.G;b+=c.B;
       }
       feature[j++]=r/16;feature[j++]=g/16;feature[j++]=b/16;
    }
    int winner=0,first=int.MaxValue,second=int.MaxValue;
    foreach(int id in throwOrder6){
       int d=0;
       for(int i=0;i<27;i++)d+=Math.Abs(WildIcon6[id][i]-feature[i]);
       if(d<first){second=first;first=d;winner=id;}
       else if(d<second)second=d;
    }
    return first<=195&&second-first>=130?winner:0;
 }
 // A checkpoint can still contain the previous blurred screen on first
 // opening the bag. Wait for two matching rendered checkpoints. Never
 // replay a tap or use a guessed slot while the panel is changing.
 static int StableThrowPanel6(Func<int> read,Action idle){
    int last=-1;
    for(int attempt=0;attempt<=30;attempt++){
       int now=read();
       if(now>=0&&last==now)return now;
       last=now;
       if(attempt<30)idle();
    }
    return -1;
 }
 int WaitThrowPanel6(Func<VideoFrame,int> read){
    // At high speed cold UI loading can outlast hundreds of emulated
    // ticks. Pace only the empty waiting ticks, never the tap itself.
    return StableThrowPanel6(()=>{Check();return read(game.Frame);},
       ()=>PaceFieldLoad(6,60,"BALL_MENU"));
 }
 void WildTouch6(int x,int y,int delay){
    Check();
    game.Pointer(x,y,true);
    try{Run(7);}finally{game.Touch=false;}
    Run(delay);
 }
 static bool Gotcha6(VideoFrame f,int language){
    if(!ThrowScreen6(f)||language<1||language>2||WildMenu6(f))return false;
    int[] shape=language==1?new[]{0,2,14,13,10,8,1,3,6,8,7,3,16,12,9,6,0,6,6,6,6,0,0,8,8,0,0,0,0,0}:
       new[]{0,11,9,10,7,6,6,13,6,7,3,13,9,6,14,1,8,0,0,0,0,0};
    int cost=0;
    for(int j=0;j<shape.Length;j++){
       int count=0;
       for(int x=12+3*j;x<15+3*j;x++)for(int y=201;y<216;y++){
          var c=Pixel(f,x,y);
          if(c.R>187&&c.G>187&&c.B>187)count++;
       }
       if((cost+=Math.Abs(count-shape[j]))>15)return false;
    }
    return true;
 }
 int ReceiptStatus6(Save save,ThrowSite6 before,int ballId,out string message){
    int lang=before.state.Player.Language;
    bool caught=false,returned=false;
    for(int tick=0;tick<1680;tick+=24){
       Run(24);
       if(tick<216)continue;
       if(Gotcha6(game.Frame,lang)){caught=true;break;}
       if(WildMenu6(game.Frame)){returned=true;break;}
    }
    Check();
    var raw=State.Unpack(game.Snapshot(),true);
    var state=State.Read(raw);PlayerCheck6(save,Version,state);
    var pocket=Pocket6(raw,State.RngOffset(raw)+BallOffset6(Version));
    Check();
    string name=WildBallName6(ballId);
    foreach(int id in throwOrder6)if(pocket.qty[id]!=before.pocket.qty[id]-(id==ballId?1:0)){
       message="已暂停，未能核实"+name+"的消耗。请查看当前画面。";
       return -1;
    }
    pocket.qty.CopyTo(cachedStock6,0);stockFrame6=game.Ticks;
    string ball=name+"剩余 "+pocket.qty[ballId]+" 个。";
    Monster foe=before.state.Foe;
    if((caught&&SameRecord(state.Foe,foe))||state.Party.Any(m=>SameRecord(m,foe))){
       message="已捕获"+DB.Name(foe.Species)+"。"+ball;
       return 1;
    }
    if(returned&&SameRecord(state.Foe,foe)){
       message="没有抓到"+DB.Name(foe.Species)+"，已回到战斗菜单。"+ball;
       return 0;
    }
    message="已投出"+name+"，请在游戏中确认结果。"+ball;
    return -1;
 }
 internal string CatchWild6(int ballId,Save save){
    Check();
    string name=WildBallName6(ballId);
    if(name.Length==0)throw new Exception("请选择背包里可用的球。");
    if(game==null||stockFrame6<0||stockFrame6!=game.Ticks||string.IsNullOrEmpty(WildCatchKey6))
       throw new Exception("战斗已变化，请重新核对球袋。");
    var start=ThrowRead6(save,null,true);
    if(WildCatchKey6!=CatchKey6(start.state)||game.Ticks!=stockFrame6||
       !cachedStock6.SequenceEqual(start.pocket.qty))
       throw new Exception("对手或背包已变化，请重新核对。");
    var bag=start.pocket;
    int slot=bag.order.IndexOf(ballId);
    if(slot<0)throw new Exception("背包里没有"+name+"，未投球。");
    WildCatchKey6=null;stockFrame6=-1;
    // Immutable pre-throw base savestate: every breakout restores THIS exact state
    // and shifts +1, +2, +3... emulated frames from this same baseline.
    byte[] baseSnap=game.Snapshot();
    var baseFrame=game.Frame.Copy();
    bool xy=Version<2;
    long firstBreakSpan=-1;
    int identicalBreaks=0;
    for(int attempt=0;;attempt++){
       Check();
       if(attempt>0){
          game.Restore(baseSnap);
          RestoreImage(baseFrame);
          var restored=ThrowRead6(save,start.state.Foe,true);
          if(!restored.pocket.qty.SequenceEqual(start.pocket.qty)||!SameSlots(restored.state.Party,start.state.Party))
             throw new Exception("回档后未能核实投球前状态一致，已暂停。");
          tell("正在一键捕捉（"+name+"）…");
          Run(attempt);
          if(!WildMenu6(game.Frame))throw new Exception("变帧等待后未处于野生战斗菜单，已暂停。");
       }else{
          tell("正在一键捕捉（"+name+"）…");
       }
       WildTouch6(77,456,92);
       if(WaitThrowPanel6(f=>(xy?Pockets6(f):HoennPockets6(f))?1:-1)<0)throw new Exception("未识别战斗背包，已停在当前画面。");
       WildTouch6(270,xy?296:306,78);
       int page=WaitThrowPanel6(f=>Page6(f,bag.order.Count,xy));
       int want=slot/6;
       for(int turns=0;page>=0&&page!=want&&turns<3;turns++){
          int dir=Math.Sign(want-page);
          WildTouch6(dir>0?135:70,449,94);
          int expected=page+dir;
          page=WaitThrowPanel6(f=>Page6(f,bag.order.Count,xy)==expected?expected:-1);
       }
       if(page!=want||Page6(game.Frame,bag.order.Count,xy)!=want)
          throw new Exception("球袋页码或数量不符，已停在球袋。");
       WildTouch6(slot%2==0?117:277,xy?268+60*((slot%6)/2):270+56*((slot%6)/2)+6*(slot%2),78);
       if(WaitThrowPanel6(f=>DialogWildBall6(f,xy)==ballId?ballId:-1)!=ballId)throw new Exception("未能确认选中的是"+name+"，未点击使用。");
       var checkedSite=ThrowRead6(save,start.state.Foe,false);
       if(!checkedSite.pocket.order.SequenceEqual(bag.order)||!checkedSite.pocket.qty.SequenceEqual(bag.qty)||
          !SameSlots(checkedSite.state.Party,start.state.Party)||DialogWildBall6(game.Frame,xy)!=ballId)
          throw new Exception("背包、队伍或所选球有变化，未投球。");
       long throwTick=game.Ticks;
       WildTouch6(166,454,16);
       string msg;
       int status=ReceiptStatus6(save,start,ballId,out msg);
       if(status==1)return "一键捕捉成功！"+msg;
       if(status<0)return msg;
       long span=game.Ticks-throwTick;
       if(firstBreakSpan<0){firstBreakSpan=span;identicalBreaks=1;}
       else if(Math.Abs(span-firstBreakSpan)<=20)identicalBreaks++;
       else{firstBreakSpan=span;identicalBreaks=1;}
       if(identicalBreaks>=6){
          game.Restore(baseSnap);
          RestoreImage(baseFrame);
          throw new Exception("六代战斗菜单等待期间捕捉判定未发生变化，已安全恢复至投球前（未消耗球）。请换球、削血或手动捕捉。");
       }
       // status == 0: confirmed breakout -> loop restores baseSnap and waits +(attempt+1) frames!
       tell("正在一键捕捉（"+name+"）…");
    }
 }
}
