using System;
using System.Linq;

partial class Hunt {
 // At each supported site a short paved lane runs horizontally directly
 // under the attendant. Stay on this row. One round is left then right.
 int LaneLength{get{return Start.MapId==318?5:10;}}
 bool LanePulse(int direction,int steps){
    Check();if(!FieldVisible()||FightMenu(game.Frame))return false;
    Run(steps*8,direction|1);Run(16);
    return FieldVisible()&&!FightMenu(game.Frame);
 }
 DayCareInfo VerifyLane(State state,State basis,int count){
    RequirePlace(state,dayRoute,false);
    var d=state.NurseryInfo;
    int front=DayCareInfo.FrontX(d.Map);
    EggRequire(d.Stable&&d.Y==DayCareInfo.FrontY(d.Map)&&d.X>=front-LaneLength-2&&d.X<=front+2&&
       d.SameParents(basis.NurseryInfo)&&state.Player.Language==basis.Player.Language&&
       FreeSlot(state)==count&&SameSlots(basis.Party,state.Party),
       "走动位置、亲本或队伍有变，已停止。请检查游戏画面和已领到的蛋。");
    return d;
 }
 State ReturnToMan(State state,State basis,int count){
    for(int i=0;i<4;i++){
       var d=VerifyLane(state,basis,count);if(d.InFront)return state;
       int delta=DayCareInfo.FrontX(d.Map)-d.X;
       EggRequire(FieldVisible()&&!FightMenu(game.Frame),"返回寄放屋时场景有变，已暂停。");
       Run(Math.Abs(delta)==1?11:Math.Abs(delta)*14-6,delta>0?128:64);Run(35);
       state=Current();
    }
    throw new InvalidOperationException("没能回到领蛋人面前。已保留现场，请手动检查。");
 }
 void CheckLane(State before,int count){
    EggRequire(LanePulse(64,LaneLength),"寄放屋外的路没有走通。请先下车并关闭菜单。");
    var left=Current();var d=VerifyLane(left,before,count);
    int distance=DayCareInfo.FrontX(d.Map)-d.X;
    EggRequire(Math.Abs(distance-LaneLength)<=1,"步速与实测不符。请下车，确认已获得跑步鞋并回到领蛋人面前。");
    EggRequire(LanePulse(128,LaneLength),"寄放屋外的路没有走通，已停止。");
    ReturnToMan(Current(),before,count);
 }
 bool WalkRounds(int rounds){
    for(int j=0;j<rounds;j++)if(!LanePulse(64,LaneLength)||!LanePulse(128,LaneLength))return false;
    return true;
 }
 void WaitForEgg(State before,int count){
    CheckLane(before,count);
    int rounds=Start.MapId==318?26:13;
    tell("正在等待寄放屋出蛋，可随时停止。");
    for(int i=0;i<32;i++){
       if(!WalkRounds(rounds))FinishHatchMovie(before,count);
       var s=ReturnToMan(Current(),before,count);var d=s.NurseryInfo;
       EggRequire(d.Low==before.NurseryInfo.Low&&d.High==before.NurseryInfo.High,
          "等待期间蛋种子发生了变化，未继续领取。");
       if(d.Ready)return;
    }
    throw new InvalidOperationException("寄放屋还没有出蛋，已暂停。请检查双亲是否能一起生蛋。");
 }
 string HatchSelected(State before,int slot,Monster target){
    int count=slot+1;int rounds=Start.MapId==318?26:13;
    string status=(target.Shiny?"已领到闪光蛋":"已领到目标蛋")+"，正在孵化"+DB.Name(target.Species)+"（队伍第 "+count+" 位）";
    tell(status);
    CheckLane(before,count);
    for(int i=0;i<96;i++){
       bool interrupted=!WalkRounds(rounds);
       if(interrupted)FinishHatchMovie(before,count,slot);
       var state=Current();
       var found=state.Party[slot];
       EggRequire(ExactChild(target,found),"无法确认目标宝可梦，已停止。请检查当前队伍。");
       if(!found.IsEgg)return "已命中并核对，"+(found.Shiny?"闪光":"")+DB.Name(found.Species)+"已孵化。"+(NicknameOffer()?"请决定昵称并保存。":"请保存游戏。")+found.Detail;
       ReturnToMan(state,before,count);
       if(interrupted)tell(status);
    }
    return "已命中并核对目标蛋。到达走步上限，请保留队伍第 "+count+" 位并继续孵化。";
 }
 bool NicknameOffer(bool lower=false){
    var frame=game.Frame;
    if(frame==null)return false;
    Func<int,int,System.Drawing.Color> f=(x,y)=>Pixel(frame,x,y);
    int dark=0,light=0;
    for(int x=55;x<=335;x+=40)for(int y=270;y<=450;y+=30)if(f(x,y).GetBrightness()<0.08f)dark++;
    if(dark<51)return false;
    for(int x=309;x<345;x+=4){
       if(f(x,130).GetBrightness()>0.6f)light++;
       if(f(x,164).GetBrightness()>0.6f)light++;
    }
    int top=lower?148:116,bottom=lower?173:143;
    return light>10&&Red(f,269,top)&&Red(f,351,top)&&Red(f,269,bottom)&&Red(f,351,bottom);
 }
 void FinishHatchMovie(State before,int count,int target=-1){
    Run(140);
    EggRequire(!FightMenu(game.Frame),"遇到战斗，已停下。请检查现场。");
    if(FieldVisible())return;
    var now=Current();VerifyLane(now,before,count);
    EggRequire(before.Party.Any(m=>m!=null&&m.IsEgg),"走步时场景改变，已停下。");
    for(int i=0;i<20;i++){
       if(FieldVisible()||FightMenu(game.Frame))break;
       if(NicknameOffer()){
          now=Current();VerifyLane(now,before,count);
          if(target>=0&&!now.Party[target].IsEgg)return;
          // Only an ordinary first egg from this run may use its default name.
          int first=target>=0?target-1:count-1;
          EggRequire(first>=0&&before.Party[first].IsEgg&&!now.Party[first].IsEgg&&!now.Party[first].Shiny,
              "请手动决定昵称，已保留孵化结果。");
          // On longer hatch animations the choice can already be visible
          // while the game still ignores the first directional input.
          bool declined=false;
          for(int attempt=0;attempt<3;attempt++){
             Run(42);
             if(!NicknameOffer(true)){
                if(!NicknameOffer())break;
                EggButton(55,32);
             }
             if(!NicknameOffer(true))continue;
             Run(14);
             if(!NicknameOffer(true)||NicknameOffer())break;
             // Re-read the party at the final decision. Never decline the
             // target's nickname or make a choice on a different egg.
             now=Current();VerifyLane(now,before,count);
             declined=!now.Party[first].IsEgg&&!now.Party[first].Shiny&&
                ExactChild(before.Party[first],now.Party[first])&&
                (target<0||now.Party[target].IsEgg);
             break;
          }
          EggRequire(declined,"已孵出首蛋。请核对取名选项，未继续确认。");
          tell(target<0?"首蛋已孵化，正在等待寄放屋出蛋，可随时停止。":"首蛋已孵化，已确认不取昵称，继续保留目标蛋。");
          EggButton(390);continue;
       }
       EggButton(i==0?830:150,1);
    }
    EggRequire(FieldVisible()&&!FightMenu(game.Frame),"已进入孵化事件，请接手当前画面并保存进度。");
 }
}
