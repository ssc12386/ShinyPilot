using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

partial class Pilot {
 // This only controls availability. Snapshot access and all button input
 // stay on the game thread. No guess about the opponent enables a throw.
 sealed partial class PilotWorkspace {
    int ball6;
    int[] choices6=new int[0];
    Save ballSave6;
    Retro ballGame6;
    bool battleFrame6,confirming6,observing6;
    int ballEpoch6;
    ContextMenuStrip ballsMenu6;

    internal void ObserveBalls6(VideoFrame frame){
       if(!SharedDesk||!Visible||IsDisposed||app.suiteAway||app.exit)return;
       bool present=Page==0&&app.opened&&app.save!=null&&Hunt.WildMenu6(frame);
       if(present==battleFrame6)return;
       battleFrame6=present;ballEpoch6++;
       if(!present&&ballsMenu6!=null)ballsMenu6.Close();
       Invalidate();
    }
    void StoreChoices6(int[] ids,bool initial){
       choices6=ids??new int[0];
       // Never silently substitute a different item for an explicit choice.
       if(initial)ball6=choices6.Contains(4)?4:0;
       else if(!choices6.Contains(ball6))ball6=0;
    }
    int CatchFooter6(){
       if(!observing6&&SharedDesk){
          observing6=true;
          VisibleChanged+=(s,e)=>{
             if(Visible)return;
             ballEpoch6++;battleFrame6=false;
             if(ballsMenu6!=null)ballsMenu6.Close();
          };
       }
       if(!SharedDesk||Page!=0){
          if(ballsMenu6!=null)ballsMenu6.Close();
          ballEpoch6++;
          return w-137;
       }
       if(ballSave6!=app.save||ballGame6!=app.game){
          bool reset=ballSave6!=app.save;
          ballSave6=app.save;ballGame6=app.game;ballEpoch6++;
          StoreChoices6(Hunt.WildBalls6(ballSave6),reset);
       }
       if(!app.busy&&app.opened&&app.paused&&app.game!=null&&app.save!=null){
          bool present=Hunt.WildMenu6(app.game.Frame);
          if(present!=battleFrame6){battleFrame6=present;ballEpoch6++;}
       }
       int cw=ClientSize.Width;
       double scale=Math.Max(.75,Math.Min(1,Math.Min(cw/1108.0,ClientSize.Height/766.0)));
       int width=Math.Max(112,(int)Math.Round(137*scale)),pick=Math.Max(96,(int)Math.Round(122*scale));
       int right=cw-147,left=right-width-Math.Max(6,(int)Math.Round(10*scale))-pick;
       int y=ClientSize.Height-Math.Max(37,(int)Math.Round(28*scale)+16);
       bool can=app.save!=null&&!app.busy&&!app.entering&&!app.preparingGame&&!app.exit&&!confirming6;
       bool menu=can&&battleFrame6&&app.opened&&app.game!=null;
       int stamp=ballEpoch6,choice=ball6;
       string name=ball6>0?Hunt.WildBallName6(ball6):"选择球种";
       SharedCommand("ballKind",name,new Rectangle(left,y,pick,33),White,()=>BallRequest6(true,stamp,choice),can&&(menu||choices6.Length!=0),"dropdown");
       commonButtons.Last()["tip"]=menu?"暂停并核对当前战斗中的背包。":"可按存档预选，投球前会重新核对背包。";
       SharedCommand("oneClickCatch","一键捕捉 · 1 球",new Rectangle(right-width,y,width,33),Gold,()=>BallRequest6(false,stamp,choice),menu&&ball6>0,"button");
       commonButtons.Last()["tip"]=menu?"按当前球种投一次，结果由游戏判定。":"请在单只野生宝可梦的战斗菜单投球。";
       return Math.Max(0,(int)Math.Floor((left-10)/unit));
    }
    bool Here6(Save owner,Retro engine){
       return !IsDisposed&&!Disposing&&!app.IsDisposed&&!app.Disposing&&Visible&&!app.suiteAway&&Page==0&&
          !app.busy&&!app.entering&&!app.preparingGame&&!app.exit&&owner!=null&&owner.Player!=null&&owner==app.save&&engine==app.game&&
          !app.askingReload&&app.v==owner.Player.V;
    }
    void PickBall6(Save owner,Retro engine,Hunt checkedBag){
       bool live=checkedBag!=null;
       if(!Here6(owner,engine)||ballsMenu6!=null)return;
       if(choices6.Length==0){app.Status("没有可用的精灵球，未投球。");return;}
       int epoch=ballEpoch6;
       long tick=live?engine.Ticks:-1;
       bool valid=true;
       var menu=ballsMenu6=Menu();
       menu.Name="ballMenu6";
       foreach(int number in choices6){
          int id=number;
          int amount=live?checkedBag.WildBallCount6(number):-1;
          string text=Hunt.WildBallName6(id)+(amount>0?" ×"+amount:"");
          Add(menu.Items,text,()=>{
             if(!valid||menu.IsDisposed||epoch!=ballEpoch6||!Here6(owner,engine)||!choices6.Contains(id)||
                live&&(!app.opened||!app.paused||engine.Ticks!=tick||!Hunt.WildMenu6(engine.Frame)))return;
             valid=false;ball6=id;ballEpoch6++;Invalidate();
          },ball6==id).Name="ball6_"+id;
       }
       menu.Closed+=(s,e)=>{
          if(e.CloseReason!=ToolStripDropDownCloseReason.ItemClicked)valid=false;
          if(menu==ballsMenu6)ballsMenu6=null;
       };
       try{menu.Show(this,new Point(Math.Max(0,anchorX),Math.Max(0,anchorY-35)),ToolStripDropDownDirection.AboveRight);}
       finally{if(menu==ballsMenu6&&!menu.Visible){ballsMenu6=null;menu.Dispose();}}
    }
    void BallRequest6(bool pick,int stamp,int choice){
       if(stamp!=ballEpoch6||choice!=ball6)return;
       var owner=app.save;var engine=app.game;int number=ball6;
       if(confirming6||ballsMenu6!=null||!Here6(owner,engine)||owner!=ballSave6||engine!=ballGame6)return;
       int request=++ballEpoch6;
       Invalidate();
       if(!app.opened||engine==null||!battleFrame6){
          if(pick)PickBall6(owner,engine,null);
          return;
       }
       if(!pick&&(number<=0||!choices6.Contains(number)))return;
       // Submit pauses at a frame boundary and clears all held keys.
       var saved=app.hunt;
       var work=new Hunt(engine,app.v,app.Tell,app.PaintFrame);
       int[] verified=null;string error=null;long tick=-1;
       app.hunt=work;app.runCaption="正在核对野生战斗和背包";
       app.Submit(()=>{
          try{
             if(work.Stop||!Hunt.WildMenu6(engine.Frame))throw new InvalidOperationException("请先回到单只野生战斗的主菜单。");
             verified=work.LiveBalls6(owner);
             tick=engine.Ticks;
          }catch(Exception ex){error=ex.Message;}
       },()=>{
          if(app.hunt!=work)return;
          app.hunt=saved;
          if(request!=ballEpoch6||!Here6(owner,engine)||!app.opened||!app.paused)return;
          if(work.Stop){app.Status("已停止核对，未投球。");return;}
          if(error!=null){app.Status(error);return;}
          if(verified==null||String.IsNullOrEmpty(work.WildCatchKey6)||tick!=engine.Ticks||!Hunt.WildMenu6(engine.Frame)){
             app.Status("战斗画面已变化，未投球。");return;
          }
          StoreChoices6(verified,false);
          app.Status("已暂停，已核对当前背包。");
          if(pick){PickBall6(owner,engine,work);return;}
          if(ball6!=number||!verified.Contains(number)||work.WildBallCount6(number)<1){app.Status("当前背包没有所选球，请重新选择。未投球。");return;}
          if(number==1){
             confirming6=true;
             try{
                if(MessageBox.Show(TopLevelControl,"要对眼前的野生宝可梦使用一颗大师球吗？","确认使用大师球",
                    MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes){
                   app.Status("已取消使用大师球，游戏保持暂停。");return;
                }
             }finally{confirming6=false;}
          }
          if(request!=ballEpoch6||!Here6(owner,engine)||!app.opened||!app.paused||number!=ball6||
             engine.Ticks!=tick||!Hunt.WildMenu6(engine.Frame))return;
          string battle=work.WildCatchKey6;
          app.ClearAssistant28("已进入野生战斗，请重新读取。");
          app.InvalidateRead();
          string result=null;
          app.hunt=work;app.runCaption="正在投出"+Hunt.WildBallName6(number);
          app.Submit(()=>{
             if(work.Stop||engine.Ticks!=tick||work.WildCatchKey6!=battle)throw new OperationCanceledException("战斗已变化或操作已停止，未投球。");
             try{result=work.CatchWild6(number,owner);}
             finally{app.PaintFrame();}
          },()=>{
             if(app.hunt==work)app.hunt=null;
             app.Status(String.IsNullOrWhiteSpace(result)?"游戏已暂停，请查看战斗结果。":result);
          });
       });
    }
 }
}
