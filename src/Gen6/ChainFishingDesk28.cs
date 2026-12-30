using System;
using System.Drawing;
using System.Windows.Forms;

partial class Pilot {
 // Called once when a new assistant opens. An existing manual counter is
 // neither evidence of an in-game chain nor permission to leave a battle.
 internal void AttachFishing28(ChainForm form){
    if(form==null||form.IsDisposed||selected==null||selected.Kind!="连锁钓鱼"||save==null||save.Player==null||
       !Hunt.ChainMethod28(selected,v,save.Player.Language,fieldPlace)||form.Controls.ContainsKey("startChainFishing"))return;
    var choice=selected;var owner=save;string bank=fieldPlace;
    int y=form.ClientSize.Height-21;
    form.ClientSize=new Size(form.ClientSize.Width,y+74);
    string rods=owner==null||owner.Player==null?"":Hunt.RodLabel28(choice.V,owner.Player.Language);
    var note=L(form,"Y 键只登记"+rods+"。\r\n普通单只会逃跑，遇闪、漏竿或异常就停。",23,y-3,402,52,13);
    note.ForeColor=Muted;
    var startChain=B(form,"开始连续钓鱼",441,y,152,43,()=>{
       if(!ReadyToFish28(form,choice,owner,bank)){
          Warn(form,"现场或任务已变化。请恢复手动，站稳后重新核对地点并打开连锁助手。");return;
       }
       var text=bank+"  ·  "+DB.Titles[choice.V]+"\r\n"+Hunt.ShoreHint28(choice.V)+"\r\n\r\n"+
          "Y 键只登记一件道具。可用"+rods+"。\r\n建议让速度较快的宝可梦排在首位。\r\n\r\n"+
          "连续模式只找闪光，不按种类或性格筛选。核实普通单只后会点一次逃跑，再原地抛竿。"+
          "任何闪光都会保留，漏竿、逃跑失败或无法确认时也会停下。\r\n\r\n点「停止」可随时暂停。现在开始吗？";
       bool wasPlaying=!paused;
       if(wasPlaying)Toggle();
       if(MessageBox.Show(form,text,"开始连续钓鱼？",MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.OK){
          if(wasPlaying&&paused&&ReadyToFish28(form,choice,owner,bank))Toggle();
          return;
       }
       if(!ReadyToFish28(form,choice,owner,bank))return;
       form.Close();
       runCaption="正在连续钓鱼 · 遇闪自动停手";
       InvalidateRead();
       var active=hunt=new Hunt(game,v,Tell,PaintFrame);
       Action<string> finish=why=>{
          var progress=active.FishingProgress28;
          string report=progress.StopText(why);
          InvalidateRead();BindScentArea();
          Status(report);
          try{Log("连续钓鱼",null,bank+" · "+progress.Rod+" · "+report+" "+progress.LastVerified);}
          catch(System.IO.IOException){Status(report+" 记录写入失败。");}
          catch(UnauthorizedAccessException){Status(report+" 记录写入失败。");}
          if(progress.Kept!=null)Warn(TopLevelControl??this,report);
       };
       Submit(()=>active.FishContinuously28(choice,owner,bank),
          ()=>finish("已结束，当前画面已暂停。"),
          ex=>finish(ex is OperationCanceledException?"已停止，当前画面已暂停。":ex.Message));
    },true);
    startChain.Name="startChainFishing";
    startChain.Enabled=ReadyToFish28(form,choice,owner,bank);
    if(!startChain.Enabled)note.Text="请先恢复手动，回到已实走的钓点并核对地点。\r\n已选帧、正在监测或不在钓点时不能连续抛竿。";
 }
 bool ReadyToFish28(ChainForm form,Route r,Save owner,string place){
    return form==chainWindow&&!form.IsDisposed&&page==0&&opened&&!busy&&!exit&&game!=null&&
      watching==null&&!checkingPlace&&!askingReload&&!preparingGame&&!entering&&owner!=null&&owner==save&&selected==r&&
      fieldPlace==place&&!ready&&rows.Count==0&&ActionsOpen&&
      Hunt.ChainMethod28(r,v,owner.Player.Language,place);
 }
}