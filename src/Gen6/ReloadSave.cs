using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

partial class Pilot {
 ActionButton reloadSave;
 bool askingReload;
 bool CanReloadSave{get{
    return launched&&opened&&!exit&&!busy&&!entering&&!askingReload&&watching==null&&
           !NeedsFirstSave&&root!=null&&File.Exists(DB.SavePath(root,v));
 }}
 bool ConfirmReload(Save disk){
    using(var d=new UI{Text="重新读档",Name="reloadPrompt",ClientSize=new Size(476,190),
         FormBorderStyle=FormBorderStyle.FixedDialog,StartPosition=FormStartPosition.CenterParent,
         MaximizeBox=false,MinimizeBox=false,ShowInTaskbar=false}){
       L(d,DB.Titles[v]+"  ·  "+disk.Player.OT+"  ·  读取本局最近一次游戏内存档",20,12,440,30,14,true);
       L(d,"重启会丢失未保存的进度，包括刚遇到或捕获的闪光。",20,48,440,26,15,true).ForeColor=Color.Firebrick;
       L(d,"任务和筛选条件会保留。原来的目标帧和校准结果会清空。\r\n想保留当前进度，请先取消，回到地图保存。",20,77,440,48);
       var back=Btn(d,"",()=>d.DialogResult=DialogResult.Cancel,true);
       back.Name="cancelReload";back.Text="取消";back.SetBounds(206,137,112,37);
       var go=Btn(d,"",()=>d.DialogResult=DialogResult.OK);
       go.Name="confirmReload";go.Text="确认重读";go.SetBounds(330,137,126,37);
       d.CancelButton=back;d.AcceptButton=back;d.ActiveControl=back;
       return d.ShowDialog(this)==DialogResult.OK;
    }
 }
 // Refuse a concurrent writer. Only the current session's own main is a
 // source for a restart, never the path the user imported or exported.
 Save ReloadProgress(){
    using(var guard=new FileStream(DB.SavePath(root,v),FileMode.Open,FileAccess.Read,FileShare.Read))
       return SavedProgress();
 }
 void ReloadSave(){
    if(!CanReloadSave)return;
    bool wasPaused=paused,approved=false;
    paused=askingReload=true;padBits=0;ReleaseKeys();
    Save disk;
    try{
       disk=ReloadProgress();
       if(!ConfirmReload(disk))return;
       approved=true;
    }catch(Exception){
       Status("本局存档正在写入、校验失败或训练家不符，未重启。请等游戏保存完成再试。");
       return;
    }finally{
       askingReload=false;
       if(!approved){paused=wasPaused;Buttons();FocusGame();}
    }
    if(!CanReloadSave){
       paused=wasPaused;Buttons();FocusGame();Status("本局状态已变化，未重启。");return;
    }
    ClearAssistant28("正在重新读档，请核对新进度后再读取。");
    string error=null;
    bool started=false;
    cancelEntry=false;entering=true;runCaption="正在重新读档";
    Submit(()=>{
       try{
          Tell("正在核对本局存档和训练家…");
          var before=State.Decode(game.Snapshot());
          if(!SamePlayer(before.Player,disk.Player)){
             error="训练家与本局存档不符，未重启。";return;
          }
          if(!ReloadProgress().Bytes.SequenceEqual(disk.Bytes)){
             error="确认期间存档发生变化，未重启。请检查后重试。";return;
          }
          if(cancelEntry||exit){error="已取消重新读档。";return;}
          started=true;
          entry=new QuickEntry(game,v,PaintFrame,Tell,()=>cancelEntry||exit);
          var result=entry.Restart();
          if(!entry.Arrived||entry.Confirmations==0){error=result;return;}
          var after=State.Decode(game.Snapshot());
          if(!SamePlayer(after.Player,disk.Player)||!ReloadProgress().Bytes.SequenceEqual(disk.Bytes)){
             error="读档后训练家或存档不一致，已暂停，请检查现场。";return;
          }
          if(before.MT.SequenceEqual(after.MT)||before.Tiny.SequenceEqual(after.Tiny))
             error="未确认新的乱数状态，已暂停。请重新读档或恢复手动。";
       }catch(Exception ex){
          error=(started?"重新读档未完成，已暂停。":"未重启。")+ex.Message;
       }
    },()=>{
       entering=false;
       if(started){
          if(WildList)wantedWild=hunt.Wanted;
          if(LocatedScent){wantedWild=hunt.Species;selected=Route.Horde(v);}
          lastScentHit=null;ClearPlace();
          InvalidateRead();
          if(chainWindow!=null&&!chainWindow.IsDisposed)chainWindow.Close();
          if(error==null){
             save=disk;boot=null;
             profile.Text=disk.Player+"     ·     队伍 "+disk.Count+" / 6    ·    "+(idOutput==null?"点击查看":"点击定位导出");
          }
          BindScentArea();DescribeRoute(selected);SetColumns();
       }
       paused=started?(error!=null||cancelEntry):wasPaused;
       cancelEntry=false;
       if(started){ShowGameIfNeeded();if(!paused)RefreshPlace();}
       FocusGame();
       Status(error??(paused?"已停止重新读档，点「恢复手动」接管。":page==3?
          "已重新读档，保留原有表里 ID。请选择刷闪任务。":"已重新读档，筛选条件已保留。请回到停手位置，点「读取当前位置」。"));
    });
 }
}
