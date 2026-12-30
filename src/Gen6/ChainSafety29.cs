using System;
using System.Linq;

// All reads in this class are on the session worker, without stepping the
// emulated clock. Reading the primary slot alone is insufficient: the normal
// State.Read view filters by trainer and omits the sixth battle slot.
partial class Hunt {
 internal static Monster FirstStar29(State s, Monster[] extra){
    if(s==null)return null;
    if(s.Foe!=null&&s.Foe.Shiny)return s.Foe;
    var found=s.Opponents.FirstOrDefault(x=>x!=null&&x.Shiny);
    return found??(extra==null?null:extra.FirstOrDefault(x=>x!=null&&x.Shiny));
 }
 void ProtectStars29(State s,Monster[] extra){
    var star=FirstStar29(s,extra);
    if(star==null)return;
    FishingProgress28.Kept=star;
    throw new TrialShinyException("★ 发现闪光，已停止输入并保留现场。"+star.Detail);
 }
 internal static bool SameFullFish29(Monster a,Monster b){
    return a!=null&&b!=null&&a.IV!=null&&b.IV!=null&&a.IV.Length==6&&b.IV.Length==6&&
      !a.IsEgg&&!b.IsEgg&&a.Language==b.Language&&a.Experience==b.Experience&&
      a.Ability==b.Ability&&RepeatFish28(a,b);
 }
 internal static bool LeaveOnly29(State start,State last,Monster prior,Monster expected,Monster[] more){
    if(start==null||last==null||more==null||more.Length!=5||more.Any(m=>m!=null)||
       FirstStar29(last,more)!=null||!OneFish28(start,last,prior)||!SameFullFish29(last.Foe,expected)||
       !SameFullFish29(last.Foe,last.Opponents[0]))return false;
    return !Monster.IsShiny(last.Foe.PID,start.Player.Id);
 }
 static Monster[] OtherSlots29(byte[] raw,int off,int v){
    int p=off-(v<2?10828904:0xa56f5c);
    if(raw==null||p<0||p>raw.Length-5*484-232)throw new InvalidOperationException("对手记录不完整，已保留战斗。");
    var more=new Monster[5];
    for(int i=1;i<=5;i++)more[i-1]=Monster.Read(raw,p+484*i);
    return more;
 }
 // No wait here. A UI callback, a menu transition or cancellation must
 // invalidate this permission, even when a different fish is also normal.
 void ConfirmRun29(Monster fish,Monster prior,long tick){
    Check();
    var raw=State.Unpack(game.Snapshot(),true);
    var live=State.Read(raw);
    var extra=OtherSlots29(raw,State.RngOffset(raw),Version);
    ProtectStars29(live,extra);
    Check();
    if(!FishMenu28(game.Frame))throw new InvalidOperationException("战斗菜单已变，保留现场。");
    CheckReview(trial,live);
    if(!LeaveOnly29(Start,live,prior,fish,extra))throw new InvalidOperationException("对手或队伍记录已变化，保留战斗。");
    if(!game.Updated||game.Ticks!=tick||game.Touch||game.Keys!=0||game.StickX!=0||game.StickY!=0)
       throw new InvalidOperationException("操作画面或输入已变化，保留战斗。");
    Check();
 }
 // On an inconclusive reel, never press A to dismiss an unknown dialogue.
 // Catch a late or unexpected shiny even if the battle menu is not visible.
 void CastAndWait29(){
    try{Cast();WaitFish28();}
    catch(OperationCanceledException){throw;}
    catch(TrialShinyException){throw;}
    catch(Exception){
       Check();
       var raw=State.Unpack(game.Snapshot(),true);
       var observed=State.Read(raw);
       ProtectStars29(observed,OtherSlots29(raw,State.RngOffset(raw),Version));
       throw;
    }
 }
}