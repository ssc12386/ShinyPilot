using System;
using System.Linq;
using System.Threading;

// User-controlled encounters. No automated inputs or restores in this mode.
partial class Pilot {
 ActionButton watchButton;
 State watching;
 void BuildWatch(){
    watchButton=Btn(this,"",()=>{if(WildList)AnotherWild();else WatchBattle();});
    watchButton.Name="watchBattle";
    tips.SetToolTip(watchButton,"手动接敌。识别到战斗菜单后暂停并检查新对手，不会出招或逃跑。");
 }
 void ShowWatch(bool visible){
    watchButton.Visible=visible&&opened&&!selected.Locked&&page==0&&(!ready&&!selected.Scent&&!selected.WaterScent||WildList&&hunt.CanSample);
    if(!watchButton.Visible)return;
    int x=(selected.Chain?assist.Right:rodChoice.Right)+8;
    int width=right.Right-x-(compact?94:0);
    if(width<86){watchButton.Visible=false;return;}
    watchButton.SetBounds(x,land.Top,Math.Min(width,133),land.Height);
    tips.SetToolTip(watchButton,WildList?"从原读取点再试一次，保留已校准的路线。发现闪光或无法确认时保留现场。":"手动接敌时核对新对手，自动暂停。");
    watchButton.Text=WildList?"再测一次":watching!=null?"取消监测":width<116?"开战暂停":"开战自动暂停";
 }
 void WatchBattle(){
    if(!opened||busy||save==null)return;
    if(Interlocked.Exchange(ref watching,null)!=null){Status("已取消监测。");Buttons();return;}
    if(!ActionsOpen)return;
    InvalidateRead();
    State before=null;
    Submit(()=>{
       if(game.PilotWindow!=null)game.Step(0,true);
       if(Hunt.FightMenu(game.Frame))throw new Exception("已经进入战斗，请直接核对现场。");
       before=State.Decode(game.Snapshot());
       if(!SamePlayer(before.Player,save.Player))throw new Exception("玩家信息已变化，未开启监测。");
    },()=>{
       Interlocked.Exchange(ref watching,before);
       paused=false;FocusGame();Status("监测中。请手动接敌，出现战斗菜单时会暂停。");
    });
 }
 void CheckBattle(){
    var before=Volatile.Read(ref watching);
    if(before==null||!game.Updated||!Hunt.FightMenu(game.Frame))return;
    if(Interlocked.CompareExchange(ref watching,null,before)!=before)return;
    paused=true;
    string result;
    try{
       var state=State.Decode(game.Snapshot());
       var found=state.Opponents.Where(m=>m!=null).ToArray();
       if(!SamePlayer(before.Player,state.Player)||found.Length==0||
          found.Any(m=>before.Opponents.Any(old=>old!=null&&m.EC==old.EC&&m.PID==old.PID)))
          result="未能确认是本次野生对手，已暂停。请检查战斗画面。";
       else{
          bool shiny=found.Any(m=>m.Shiny);
          result=(shiny?"★ 发现闪光！请保留现场。":"已暂停。以下为当前可核对的对手记录。")+
             (found.Length==1||found.Length==5?"":"未能完整核对队列。")+
             "\r\n"+string.Join("\r\n",found.Select(m=>m.Detail));
          if(found.Length==1&&!shiny){
             var seq=new MT(before).Take(300128);
             var foe=found[0];
             int index=Array.IndexOf(seq,foe.EC);
             if(index>=0&&index<=300000&&new Spread(foe.Species,before.Player.Id,foe.Ability==2,Spread.FixedThree(v,foe.Species),save.HasCharm).Matches(seq,index,foe))
                result+="\r\n已复算本次生成帧 +"+index+"（相对开启监测时），仅记录本次结果。";
          }
       }
    }catch(Exception ex){result="已暂停，未能核对对手。"+ex.Message;}
    Post(()=>{
       ReleaseKeys();padBits=0;Buttons();Status(result.Split('\r')[0]);
       Log("开战自动暂停",null,result);Warn(this,result);
    });
 }
}
