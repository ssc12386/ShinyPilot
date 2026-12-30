using System;
using System.Drawing;
using System.Linq;

// At a Rock Smash prompt the primary stream keeps moving. The overworld
// stream can also move, but on a much slower, irregular schedule. Check
// both streams at the last Yes. Never press A to clear an item message.
partial class Hunt {
 sealed class RockPoint {
    public byte[] Bytes;
    public State Live;
    public VideoFrame Frame;
    public int Position,Tiny;
    public bool AtGoal;
 }
 RockPoint measuredRock;
 int rockConfirm=-1,rockTiny=-1;
 internal static bool RockQuestion(VideoFrame frame,int version,int language){
    if(frame==null||version<0||version>3||language!=1&&language!=2)return false;
    Func<int,int,Color> pixel=(x,y)=>Pixel(frame,x,y);
    // Hoenn sometimes still shows the red continue symbol one dialogue
    // before the actual yes/no choice. Only progress this exact message.
    if(version<2||!Red(pixel,381,211))return false;
    using(var stream=DB.Open(StationScene.SmashFile(version,language)))using(var sample=new Bitmap(stream)){
       if(Diff(pixel,sample,new Rectangle(24,184,language==1?211:221,16))>=16)return false;
       int cx=language==1?302:327;
       return Diff(pixel,sample,new Rectangle(cx+21,102,language==1?28:19,16))>=24;
    }
 }
 void OpenRockChoice(){
    tell("核对碎岩对话和确认光标…");
    int lang=Start.Player.Language;
    for(int i=0;i<3;i++){
       Run(8,256);Run(192);
       if(SmashPrompt(game.Frame,Version,lang))return;
       if(i==2){
          Run(13);
          if(SmashPrompt(game.Frame,Version,lang))return;
       }
       if(FightMenu(game.Frame))break;
       if(RockQuestion(game.Frame,Version,lang)){
          Run(8,256);Run(120);
          if(SmashPrompt(game.Frame,Version,lang))return;
          break;
       }
       if(FieldVisible())break;
    }
    throw new Exception("没看到碎岩的「是 / 否」选项，已暂停。请停在「はい / Yes」再读取。");
 }
 void RequireRock(State live){
    if(!SmashPrompt(game.Frame,Version,Start.Player.Language)||FightMenu(game.Frame)||
       live.MapId!=Start.MapId||live.Zone!=Start.Zone||live.Player.Id!=Start.Player.Id||live.Player.OT!=Start.Player.OT||
       live.Player.V!=Version||live.Player.Language!=Start.Player.Language||
       !SameSlots(Start.Party,live.Party)||!SameSlots(Start.Opponents,live.Opponents))
       throw new Exception("碎岩确认框、地图或队伍已变化，没有按确认。");
 }
 RockPoint ReadRock(uint[] seq,bool keep){
    var r=new RockPoint();
    if(keep){r.Frame=game.Frame.Copy();r.Bytes=game.Snapshot();r.Live=State.Decode(r.Bytes);}
    else r.Live=Current();
    RequireRock(r.Live);
    r.Position=TrialAdvance(seq,new MT(r.Live).Take(8),seq.Length-8);
    r.Tiny=TinyDistance(Start.Tiny,r.Live.Tiny,100000);
    if(r.Position<moveMt||r.Tiny<moveTiny)throw new Exception("碎岩确认前的进度与读取点不符，没有按确认。");
    return r;
 }
 void SampleRock(){
    measuredRock=null;
    OpenRockChoice();
    var seq=new MT(Start).Take(6500);
    measuredRock=ReadRock(seq,true);
    // A short measured reserve absorbs differences in the dialogue length.
    Run(44);
    var ready=ReadRock(seq,false);
    rockConfirm=ready.Position;rockTiny=ready.Tiny;
#if !STANDALONE
    tell("ROCK MT "+measuredRock.Position+" -> "+rockConfirm+" Tiny "+measuredRock.Tiny+" -> "+rockTiny);
#endif
    PressRock();
 }
 void PressRock(){
    Run(8,256);
    // In Hoenn the transition after Yes can shift by dozens of calls
    // at full speed, even with an identical pair of verified clocks.
    // Pace only the first four neutral battle checks, for both reads
    // and attempts. Leave the long wait and the XY path untouched.
    if(Version>=2)PaceFieldLoad(360,60,"ROCK");
 }
 internal static int RockHold(int expected,int current,int desiredTiny,int currentTiny){
    long gap=(long)expected-current;
    return expected<0||current<0||currentTiny<0||currentTiny>desiredTiny||gap<0||gap>216?-1:(int)gap;
 }
 internal static int CorrectRockHold(int goal,int reached,int held){
    long delta=(long)goal-reached,offset=held+delta;
    return goal<0||reached<0||held<0||delta==0||Math.Abs(delta)>6||offset<0||offset>216?-1:(int)offset;
 }
 // Never trade a later target or a different encounter for a miss. For
 // short waits the last choice itself is closer than the party menu.
 internal static int? RockRetryShift(int shift,int target,int observed,bool sameSpecies){
    long change=(long)target-observed,adjusted=shift+change;
    if(!sameSpecies||target<0||observed<0||change==0||Math.Abs(change)>24||Math.Abs(adjusted)>32)return null;
    return (int)adjusted;
 }
 // If the dialogue was already past the chosen confirmation, moving
 // time only between the two menus has no effect. Start the dialogue
 // earlier, leaving the final decision and its two checks unchanged.
 internal static int RockApproachShift(int current,int remaining,int available){
    if(available<0||remaining>=0&&remaining<=216||remaining < -128||remaining>344)return current;
    int shift=current+(remaining<0?remaining-44:remaining-172);
    return Math.Max(-Math.Min(available,120),Math.Min(120,shift));
 }
 // On Route 111, the NPCs can spend extra calls during the dialogue.
 // Use only a reading from the intended main frame to estimate when
 // to *open* the next prompt. A projected opening never authorizes Yes.
 internal static int RockOpeningBias(int moveError,int promptError){
    if(moveError < -6||moveError>6||promptError < -6||promptError>6||promptError==0)return 0;
    int next=moveError-promptError;
    return Math.Abs(next)<=6?next:0;
 }
 internal static bool TryRockChoice(int difference,int bias){
    return difference>=-2&&difference<=2||
       difference>=-6&&difference<=6&&bias>=-6&&bias<=6&&Math.Abs(difference-bias)<=1;
 }
 bool ConfirmRock(uint[] seq,int wait,int shift,ref RockPoint window,out int error){
    error=0;
    if(rockConfirm<0||rockTiny<0||measuredRock==null)
       throw new Exception("缺少本次碎岩的确认记录，请重新读取。");
    bool nearby=window!=null;
    if(nearby)BackToScent(window.Bytes,window.Frame,window.Live);
    else OpenRockChoice();
    var before=ReadRock(seq,!nearby);
    if(!nearby)window=before;
    else if(before.Position!=window.Position||before.Tiny!=window.Tiny)
       throw new Exception("碎岩确认框的进度已变化，已停止按键。");
    int goal=rockConfirm+wait+shift;
    int hold=RockHold(goal,before.Position,rockTiny,before.Tiny);
    if(hold>0)Run(hold);
    var at=hold>0?ReadRock(seq,false):before;
    // Animation updates can consume two calls at once. A close miss
    // before A has no game outcome yet. Recheck the same prompt once,
    // without returning to the party or changing the chosen individual.
    int adjusted=CorrectRockHold(goal,at.Position,hold);
    if(adjusted>=0){
       BackToScent(window.Bytes,window.Frame,window.Live);
       if(adjusted>0)Run(adjusted);
       at=ReadRock(seq,false);hold=adjusted;
    }
    error=at.Tiny-rockTiny;
#if !STANDALONE
    tell("ROCK CHECK "+at.Position+"/"+goal+" Tiny "+at.Tiny+"/"+rockTiny+" hold "+hold+(nearby?" near":""));
#endif
    window.AtGoal=hold>=0&&at.Position==goal;
    if(!window.AtGoal||error!=0)return false;
    PressRock();return true;
 }
 string NearbyRock(Target t,uint[] seq,ref int emptyBreaks,ref int correction,RockPoint window=null){
    // A short target can reuse the sample. A long target must reuse the
    // prompt from its own verified approach, never the original sample.
    bool sample=window==null;
    if(sample){
       moveMt=t.Path.StartMoving;moveTiny=t.Path.TinyAtMove;
       window=measuredRock;
    }
    int error;
    // Restoring the party after two near misses can change an encounter
    // into an item. Use this same confirmed prompt for up to four tries.
    int attempts=sample?3:4;
    for(int i=0;i<attempts;i++){
       int pressed=rockConfirm+t.Wait+correction;
       if(!ConfirmRock(seq,t.Wait,correction,ref window,out error))break;
       tell("从碎岩确认框核对 "+DB.Name(Species)+" +"+t.Advance);
       Monster mon;
       try{mon=TrialOutcome(t.P);}
       catch(EmptyRock){emptyBreaks++;break;}
       if(Search.Equal(t.P,mon)&&mon.Ability==t.P.Ability)return "已命中并核对 +"+t.Advance+"  "+mon.Detail;
       if(mon.Shiny)return KeepShiny(t.P,mon);
       int actual=Array.IndexOf(seq,mon.EC);
       var model=mon.Species==Species?spread:TrialSpread(trial,Start,mon,seq,actual,charm);
       if(mon.Owner!=Start.Player.Id||actual<pressed||actual-pressed>2700||model==null||!model.Matches(seq,actual,mon))
          return "未核实碎岩对手，已保留现场。"+mon.Detail;
       int? next=RockRetryShift(correction,t.Advance,actual,mon.Species==Species);
       if(!next.HasValue){correction=0;break;}
       correction=next.Value;
       if(i+1<attempts)tell("实测 +"+actual+"，从同一确认框校正原目标。");
    }
    if(sample)RestoreTrial(Point,anchor,Start);
    return null;
 }
}
