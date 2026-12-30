using System;
using System.Drawing;
using System.Collections.Generic;
using System.Linq;

sealed class EggChoice {
 internal bool Next;
 internal uint Low,High;
 internal bool SecondTiming,OnlyShiny,Resolved;
 internal int Limit,Min;
 internal string Which{get{return Next?"下一颗":"当前蛋";}}
}

partial class Hunt {
 Route dayRoute;
 Nursery.Pair pair;
 int eggSlot;
 Monster waitingEgg;
 VideoFrame eggPoint;
 internal bool HatchAfterPickup=true;
 internal bool HasNursery{get{return dayRoute!=null;}}
 internal bool NeedsSecondEgg{get;private set;}
 // Only the calibrated second question may continue with an egg in
 // the party. A new ReadNursery keeps the normal pre-existing egg guard.
 bool holdingSecond;
 internal bool CanRefilterEgg{get{return holdingSecond&&Ready;}}
 internal string PairText{get{return pair==null?"":pair.Title;}}
 internal string EggSummary{
    get{return PairText+" · "+(holdingSecond?"首蛋已保留 · 第二颗":NeedsSecondEgg?"下一颗 · 保留首蛋":"当前蛋");}
 }
 internal static string EggArt(int map,int language){
    return "nursery-ask-"+(map==38?"xy":map==318?"resort":"ao")+"-"+(language==1?"jp":"en")+".png";
 }
 // A localized, question-specific text match and a separate pointer test.
 // Menu position matters. Never confirm a selected No.
 internal static bool EggQuestion(VideoFrame frame,int map,int lang,bool yes=true){
    if(frame==null||(lang!=1&&lang!=2)||(map!=38&&map!=236&&map!=318))return false;
    Func<int,int,Color> f=(x,y)=>Pixel(frame,x,y);
    int left=lang==1?315:341;
    int whites=0;
    for(int i=left+5;i<375;i+=3)for(int j=103;j<138;j+=3){
       var c=f(i,j);if(c.R>190&&c.G>190&&c.B>190)whites++;
    }
    if(whites<(375-left)*1.8)return false;
    using(var st=DB.Open(EggArt(map,lang))){
       if(st==null)return false;
       using(var b=new Bitmap(st)){
          if(Diff(f,b,new Rectangle(left+2,101,372-left,37))>14)return false;
          int x=map==38?38:18,w=lang==1?182:map==236?195:170;
          if(Diff(f,b,new Rectangle(x,183,w,18))>12||
             lang==1&&map==38&&Diff(f,b,new Rectangle(x,203,w,18))>12)return false;
          int score=0,other=0;
          for(int i=left-16;i<=left-9;i++)for(int j=108;j<=112;j++){
             if(f(i,j).GetBrightness()>0.81f)score++;
             if(f(i,j+20).GetBrightness()>0.81f)other++;
          }
          return yes?score>=12&&score>other:other>=12&&other>score;
       }
    }
 }
 static void EggRequire(bool ok,string message){
    if(!ok)throw new InvalidOperationException(message);
 }
 internal static bool ExactChild(Monster expected,Monster actual){
    return Search.Equal(expected,actual)&&expected.Ability==actual.Ability;
 }
 bool AskingEgg(){return EggQuestion(game.Frame,Start.MapId,Start.Player.Language);}
 void EggButton(int wait,int key=256){Run(8,key);Run(wait);}
 static int FreeSlot(State s){
    int i=0;while(i<6&&s.Party[i]!=null)i++;
    for(int k=i;k<6;k++)EggRequire(s.Party[k]==null,"没有读到连续的队伍记录，已停下。");
    return i;
 }
 static void RequirePlace(State s,Route r,bool front){
    var d=s.NurseryInfo;
    EggRequire(d!=null&&d.Map==DayCareInfo.MapFor(r)&&(!front||d.InFront),
        "请到"+r.Place+"寄放屋，站在领蛋人正下方一格，步行停稳后再读取。");
 }
 static bool SameSeed(DayCareInfo a,DayCareInfo b){
    return a!=null&&a.SameParents(b)&&a.Ready==b.Ready&&a.Low==b.Low&&a.High==b.High;
 }
 void AskDayCare(){
    if(AskingEgg())return;
    EggRequire(FieldVisible()&&!FightMenu(game.Frame),"请在领蛋人下方停稳，或将光标放在领蛋确认的第一项再读取。");
    // Short D-pad up also faces the attendant after a walking pass.
    Run(5,16);Run(35);
    EggRequire(FieldVisible(),"未能面向寄放屋外的领蛋人。请步行停稳再试。");
    for(int i=0;i<9;i++){
       EggButton(190);
       if(AskingEgg())return;
       if(i==0&&FieldVisible()&&!FightMenu(game.Frame))
          throw new InvalidOperationException("没有和领蛋人对上话。请确认领蛋人已在屋外，步行站在他正下方一格，面朝他再读取。");
       if(EggQuestion(game.Frame,Start.MapId,Start.Player.Language,false)||FieldVisible()||FightMenu(game.Frame))break;
       // Stop at any unrecognized Yes/No choice, including a different text setting.
       if(EggMenuPresent(game.Frame,Start.Player.Language))break;
    }
    throw new InvalidOperationException("没认出领蛋确认。请将光标停在「はい / Yes」第一项，再读取。");
 }
 static bool EggMenuPresent(VideoFrame f,int lang){
    int white=0;
    for(int x=lang==1?318:344;x<374;x+=3)for(int y=102;y<139;y+=3){
       var c=Pixel(f,x,y);if(c.R>205&&c.G>205&&c.B>205)white++;
    }
    return white>(lang==1?125:63);
 }
 void LeaveDayCare(){
    // Already read and verified a fresh party slot. B only closes receipt text.
    for(int i=0;i<5&&!FieldVisible();i++)EggButton(i==0?150:115,1);
    EggRequire(FieldVisible()&&!FightMenu(game.Frame),"已领蛋，未能核实返回地图。请手动检查并保存。");
 }
 static int SeedIndex(uint[] seq,DayCareInfo result,int from,int to){
    int match=-1;
    for(int i=Math.Max(0,from);i<=to&&i+1<seq.Length;i++){
       if(seq[i]!=result.Low||seq[i+1]!=result.High)continue;
       if(match>=0)return -1;
       match=i;
    }
    return match;
 }
 // Recheck a single hand-over. Never assemble one party out of different frames.
 // A momentary missing member is recoverable. A replaced one is not.
 State ReadReceiptParty(State before,int slot,out bool canRepeat){
    canRepeat=true;
    Monster observed=null;
    bool changed=false,waited=false;
    int[] settle={2,6,15,24,48};
    for(int n=0;;){
       Check();
       var seen=Current();
       Check();
       RequirePlace(seen,dayRoute,true);
       var d=seen.NurseryInfo;
       EggRequire(seen.Player.Language==before.Player.Language&&seen.Player.Gender==before.Player.Gender&&
          seen.Zone==before.Zone&&seen.MapId==before.MapId&&before.NurseryInfo.SameParents(d)&&
          SameSlots(before.Opponents,seen.Opponents),"领蛋现场或双亲已变，已停下。请恢复手动并检查队伍。");
       bool missing=false;
       for(int i=0;i<slot;i++){
          if(seen.Party[i]==null)missing=true;
          else EggRequire(SameRecord(before.Party[i],seen.Party[i]),"领蛋前后的原队伍不一致，已暂停。");
       }
       for(int i=slot+1;i<6;i++)
          EggRequire(seen.Party[i]==null,"领蛋后发现预期栏位以外的队伍记录。已保留当前画面，请恢复手动并检查队伍。");
       var egg=seen.Party[slot];
       if(egg!=null){
          EggRequire(egg.IsEgg&&egg.Owner==before.Player.Id&&
             (observed==null||SameRecord(observed,egg)&&ExactChild(observed,egg)),
             "领蛋后队伍第 "+(slot+1)+" 位与本次领取不符。已保留当前画面，请恢复手动并检查队伍。");
          observed=egg;
       }
       if(egg!=null||!SameSeed(before.NurseryInfo,d))changed=true;
       if(missing||changed)canRepeat=false;
       if(!missing&&egg!=null&&!d.Ready)return seen;
       // Preserve the original allowance for an unchanged Yes prompt. Never
       // issue a second confirmation after even one ambiguous observation.
       if(!missing&&!changed&&canRepeat){
          if(waited)return seen;
          Check();Run(95);waited=true;continue;
       }
       if(n>=settle.Length)throw new InvalidOperationException(
          "领蛋后仍无法核实队伍第 "+(slot+1)+" 位和原队伍。已保留当前画面。请恢复手动检查队伍，确认后再保存，暂勿重新读档。");
       if(n==0)tell("正在核对领蛋后的队伍，请稍候。");
       Check();Run(settle[n++]);
    }
 }
 partial void BeforeReceivePress(ref int key);
 State Receive(int wait,State before,int slot,byte[] snap=null,VideoFrame picture=null,State point=null){
    State after=null;Monster m=null;
    for(int pass=0;pass<2;pass++){
       if(wait>0)Run(wait,0,false,"等待领蛋时机");
       Check();EggRequire(AskingEgg(),"领蛋确认画面或光标发生变化，已停在确认前。");
       int key=256;BeforeReceivePress(ref key);
       Run(pass==0?8:16,key);Run(268);
       bool mayRetry;
       after=ReadReceiptParty(before,slot,out mayRetry);m=after.Party[slot];
       // Only a positively identified, unchanged Yes screen is safe to retry.
       // Never restore over an actual receipt, a changed team or a changed egg.
       if(m!=null||pass!=0||!mayRetry||!UnchangedEggQuestion(before,after,slot))break;
       tell("领蛋确认键未生效，正在重试同一颗蛋。");
       Check();
       if(snap!=null)RestoreEggPoint(snap,picture,point);
       else EggRequire(wait==0&&pair.FixedPid,"领蛋确认未完成，请在当前画面重新读取。");
    }
    EggRequire(m!=null&&m.IsEgg&&m.Owner==before.Player.Id&&FreeSlot(after)==slot+1,
       "未在预期位置读到新蛋，请检查队伍。已保留当前画面。");
    for(int i=0;i<slot;i++)EggRequire(SameRecord(before.Party[i],after.Party[i]),"领蛋前后的原队伍不一致，已暂停。");
    RequirePlace(after,dayRoute,true);
    EggRequire(before.NurseryInfo.SameParents(after.NurseryInfo)&&!after.NurseryInfo.Ready,
       "寄放屋记录与领取结果不一致，已保留本次领取。");
    return after;
 }
 bool UnchangedEggQuestion(State before,State after,int slot){
    return before.Player.Language==after.Player.Language&&before.MapId==after.MapId&&before.Zone==after.Zone&&
       before.NurseryInfo.Ready&&SameSeed(before.NurseryInfo,after.NurseryInfo)&&after.NurseryInfo.InFront&&
       SameSlots(before.Party,after.Party)&&FreeSlot(after)==slot&&SameSlots(before.Opponents,after.Opponents)&&AskingEgg();
 }
 void RestoreEggPoint(byte[] snap,VideoFrame frame,State state){
    Check();game.Restore(snap);RestoreImage(frame);
    var s=Current();
    EggRequire(s.Player.Language==state.Player.Language&&s.MapId==state.MapId&&s.Index==state.Index&&s.MT.SequenceEqual(state.MT)&&
       s.Tiny.SequenceEqual(state.Tiny)&&SameSlots(s.Party,state.Party)&&SameSeed(s.NurseryInfo,state.NurseryInfo)&&
       s.NurseryInfo.InFront&&AskingEgg(),"未能核对领蛋读取点，已停止。");
 }
 void CalibrateEgg(){
    Point=game.Snapshot();eggPoint=game.Frame.Copy();Start=State.Decode(Point);
    RequirePlace(Start,dayRoute,true);
    var d=Start.NurseryInfo;
    EggRequire(d.Ready&&(d.Low|d.High)!=0&&eggSlot==FreeSlot(Start),"未读到待领蛋，已停在确认前。");
    waitingEgg=pair.Child(d,Start.Player.Id);
    Species=dayRoute.Number==0?waitingEgg.Species:dayRoute.Number;
    Key=d.SeedText+" / MT "+Start.Index;
    if(pair.FixedPid&&waitingEgg.Shiny){
       // A fixed, shiny first egg must never be skipped, even when a filter
       // would hide it. Do not consume anything until the player selects it.
       Delay=0;return;
    }
    tell("试领一次，核对蛋的种类、性格、个体值和领取偏移…");
    var after=Receive(0,Start,eggSlot,Point,eggPoint,Start);var child=after.Party[eggSlot];
    if(child.Shiny)throw new TrialShinyException("已领到闪光蛋，保留在队伍第 "+(eggSlot+1)+" 位。"+child.Detail);
    var seq=new MT(Start).Take(128);
    int index=SeedIndex(seq,after.NurseryInfo,1,119);
    Delay=pair.FixedPid?index:index-1;
    if(!pair.FixedPid&&Delay>=0)waitingEgg.PID=seq[Delay];
    bool good=Delay>=0&&Delay<120&&ExactChild(waitingEgg,child);
#if !STANDALONE
    Console.WriteLine("DAYCARE current "+d.SeedText+" expected "+waitingEgg.Detail+" A "+waitingEgg.Ability+" EC "+waitingEgg.EC.ToString("X8"));
    Console.WriteLine("DAYCARE measured "+child.Detail+" A "+child.Ability+" EC "+child.EC.ToString("X8")+" delay "+Delay+" next "+after.NurseryInfo.SeedText);
#endif
    RestoreEggPoint(Point,eggPoint,Start);
    EggRequire(good,"试领结果和推算不一致，已回到领蛋确认。请核对双亲、携带道具和闪耀护符，重新保存并读取。");
 }
 internal void ReadNursery(Route route,Save save){
    Ready=false;holdingSecond=false;
    EggRequire(route!=null&&route.V==Version&&route.Task==2&&save!=null&&save.Player.V==Version,
       "请先选择当前游戏的存档和寄放屋。");
    dayRoute=route;Start=State.Decode(game.Snapshot());
    var me=Start.Player;
    EggRequire(me.V==Version&&me.Language==save.Player.Language&&(me.Language==1||me.Language==2)&&
       me.OT==save.Player.OT&&me.Id==save.Player.Id&&me.Gender==save.Player.Gender,"请使用与当前现场一致的日文或英文存档。");
    RequirePlace(Start,route,true);
    CheckReview(route,Start);
    var d=Start.NurseryInfo;
    pair=new Nursery.Pair(d.First,d.Second,save.HasCharm);
    EggRequire(pair.CanProduce(route.Number),"这对亲本的子代为"+DB.Name(pair.Species)+"，请核对所选种类和薰香。");
    eggSlot=FreeSlot(Start);
    EggRequire(eggSlot>0&&eggSlot<6,"队伍至少需要一只可行动的宝可梦和一个空位。");
    EggRequire(!Start.Party.Any(m=>m!=null&&m.IsEgg),"为避免同时孵化，请先将队伍里已有的蛋暂存电脑，再来刷取。");
    EggRequire((d.Low|d.High)!=0,"没有读到有效的蛋种子，请先在此处寄放双亲并保存。");
    if(!d.Ready){
       EggRequire(FieldVisible()&&!FightMenu(game.Frame),"当前还没有蛋，请先退出菜单，面对领蛋人。");
       tell("双亲已确认，正在寄放屋前往返等蛋…");
       WaitForEgg(Start,eggSlot);
    }
    AskDayCare();CalibrateEgg();
    NeedsSecondEgg=pair.FixedPid&&!waitingEgg.Shiny;
    Ready=true;
 }
 static Monster WithPid(Monster m,uint pid){
    return new Monster{Owner=m.Owner,PID=pid,EC=m.EC,Species=m.Species,Gender=m.Gender,IV=m.IV,
       Nature=m.Nature,Ability=m.Ability,IsEgg=true};
 }
 static bool BodyMatches(Filter f,Monster m){
    // PID is not known until the second timing pass. Test all the other
    // criteria without mutating the user's filter or showing a made-up PID.
    return f.MatchesTraits(m);
 }
 bool WantSpecies(Monster m){return dayRoute.Number==0||m.Species==dayRoute.Number;}
 internal bool ProtectFirst{get{return HasNursery&&pair!=null&&pair.FixedPid&&waitingEgg!=null&&waitingEgg.Shiny;}}
 internal string NoEggText{get;private set;}
 IReadOnlyList<Target> NurseryRows(Filter f){
    f.Validate();
    var list=new List<Target>();NoEggText="";
    if(ProtectFirst){
       NeedsSecondEgg=false;
       list.Add(new Target{P=waitingEgg,Egg=new EggChoice(),Note="已有闪光蛋"});
       return list;
    }
    NeedsSecondEgg=pair.FixedPid||!WantSpecies(waitingEgg)||!BodyMatches(f,waitingEgg);
    if(holdingSecond&&NeedsSecondEgg){
       NeedsSecondEgg=false;
       NoEggText="第二颗蛋的种类和属性已确定。请调整筛选条件，首蛋仍在队伍里。";return list;
    }
    if(NeedsSecondEgg){
       NoEggText=Nursery.TraitConflict(pair,dayRoute.Number,f);
       if(NoEggText.Length!=0)return list;
    }
    if(NeedsSecondEgg&&eggSlot>4){
       NoEggText="下一颗需要两个空位。保留首蛋和目标蛋，请先腾出位置再读取。";return list;
    }
    var seq=new MT(Start).Take(f.Max+5);
    var eggMt=new MT(19650218u);
    for(int i=Delay;i<=f.Max&&list.Count<1500;i+=2){
       if(((i-Delay)&8191)==0){
          Check();
          if(NeedsSecondEgg)tell("搜索下一颗蛋    "+i.ToString("N0")+" / "+f.Max.ToString("N0"));
       }
       if(i<f.Min)continue;
       Monster candidate;
       int z=pair.FixedPid?i:i+1;
       if(!NeedsSecondEgg){
          if(f.OnlyShiny&&!Monster.IsShiny(seq[i],Start.Player.Id))continue;
          candidate=WithPid(waitingEgg,seq[i]);
       }else{
          // Never plan over an unexpected shiny first egg.
          if(!pair.FixedPid&&Monster.IsShiny(seq[i],Start.Player.Id))continue;
          eggMt.ResetEgg(seq[z],seq[z+1]);
          candidate=Nursery.Predict(eggMt,pair.Species,Start.Player.Id,pair.Male,pair.Female,pair.Charm);
       }
       bool second=NeedsSecondEgg&&!pair.FixedPid;
       if(!WantSpecies(candidate)||!(second?BodyMatches(f,candidate):f.Matches(candidate)))continue;
       var choice=new EggChoice{Next=NeedsSecondEgg,Low=seq[z],High=seq[z+1],SecondTiming=second,OnlyShiny=f.OnlyShiny,Limit=f.Max,Min=f.Min};
       list.Add(new Target{P=candidate,Advance=i,Wait=i-Delay,Id=Start.Player.Id,Egg=choice,
          Note=second?"下一颗 · 领蛋时再定位 PID":holdingSecond?"第二颗 · 首蛋已保留":choice.Which});
    }
    if(list.Count==0)NoEggText=f.Max<Delay?"最大推进小于实测偏移 +"+Delay+"。":"此范围没有符合条件的蛋，请放宽筛选或增加最大推进。";
    if(list.Count==0&&holdingSecond)NoEggText="首蛋已保留。第二颗未领，请调整范围后点「重新筛选」。";
    return list;
 }
}
