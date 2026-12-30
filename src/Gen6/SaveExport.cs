using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

partial class Hunt {
 // The two shortcuts move together as the player unlocks the party and Pokédex.
 // Use both icons so a battle action or a dialogue can never count as the menu.
 internal bool SaveMap(){
    if(game.Frame==null)return false;
    bool xy=Version<2;
    string image=xy?"kalos-export-map":"hoenn-export-map";
    int x=xy?177:180, pitch=xy?46:40;
    for(int n=0;n<=2;n++){
       int dx=n*pitch;
       if(Near(image,x-11,455,22,20,24,dx)&&Near(image,x+pitch-11,455,22,20,24,dx))return true;
    }
    return false;
 }
 internal Point SaveButton(){
    string image=Version<2?"kalos-export-menu":"menu-alt";
    if(!Near(image,152,242,96,22,20)||!Near(image,327,456,23,20,22))return System.Drawing.Point.Empty;
    // The notebook and the adjacent settings icon are independent of text language.
    foreach(int i in new[]{0,1,2}){
       int y=60*(i/2),dx=i%2*160;
       if(Near(image,52,348,25,24,21,dx,y)&&Near(image,212,348,25,24,21,-dx,i==0?0:60))
          return new Point(120+dx,360+y);
    }
    return System.Drawing.Point.Empty;
 }
 // Keep the prompt, both labels and the selected row independent. In Japanese
 // the in-game Kanji option changes the report wording without changing language.
 internal enum ReportCursor { Unknown,Yes,No }
 bool SaveCorners(int y){
    return RedAt(269,y,15,12)&&RedAt(345,y,14,12)&&
           RedAt(269,y+24,15,13)&&RedAt(345,y+24,14,13);
 }
 ReportCursor SelectedReportRow(){
    bool top=SaveCorners(306),bottom=SaveCorners(336);
    return top==bottom?ReportCursor.Unknown:top?ReportCursor.Yes:ReportCursor.No;
 }
 internal ReportCursor ReportChoice(int language,bool fromMenu){
    if(game.Frame==null||!NameKeys.Available(language))return ReportCursor.Unknown;
    var row=SelectedReportRow();
    if(row==ReportCursor.Unknown)return row;
    if(Version>=2){
       string key="save"+language;
       bool prompt=Near(key,52,250,255,43,13)||language==1&&Near("hoenn-kanji",52,250,255,43,13);
       return prompt&&Near(key,51,295,211,16,14)&&Near(key,282,315,61,19,14)&&Near(key,280,350,64,15,16)
           ?row:ReportCursor.Unknown;
    }
    string image=language==1?"kalos-export-ja":"kalos-export-en";
    if(!Near(image,48,294,299,12,14)||!Near(image,51,393,283,9,12)||
       !Near(image,325,313,23,22,17)||!Near(image,325,345,23,22,17)||
       !Near(image,42,247,7,42,13)||!Near(image,346,248,9,40,14))return ReportCursor.Unknown;
    if(language!=1&&language!=2)return fromMenu&&row==ReportCursor.Yes?row:ReportCursor.Unknown;
    bool kalos=Near(image,50,249,288,41,14)||language==1&&Near("kalos-kanji",50,249,288,41,14);
    return kalos&&Near(image,280,315,40,20,16)&&Near(image,280,347,40,18,16)?row:ReportCursor.Unknown;
 }
 internal bool ExportQuestion(int language,bool fromMenu){return ReportChoice(language,fromMenu)==ReportCursor.Yes;}
 public Profile SaveCurrent(Action<Profile> validate,Action beforeConfirm){
    Check();
    Point button=SaveButton();
    bool map=button.IsEmpty&&SaveMap();
    if(!map&&button.IsEmpty&&!FirstReport())throw new InvalidOperationException("请先回到能走动的地图再点「一键导出」。战斗中请先完成捕捉。");
    var player=State.Decode(game.Snapshot()).Player;
    validate(player);
    if(string.IsNullOrEmpty(player.OT))throw new InvalidOperationException("主角尚未就绪，等开场结束后再试。");
    if(map){
       tell("正在打开游戏菜单…");
       Run(6);Check();
       if(!SaveMap())throw new InvalidOperationException("地图画面已变化，未按键。");
       Run(8,512);Run(85);
       for(int i=0;i<14&&SaveButton().IsEmpty;i++)Run(12);
       button=SaveButton();
       if(button.IsEmpty)throw new InvalidOperationException("没有找到保存图标，请等能自由走动后重试。");
    }
    if(!button.IsEmpty){
       tell("正在选择保存并核对确认画面…");
       Tap(button.X,button.Y);Run(150);
    }
    bool fromMenu=!button.IsEmpty;
    var choice=ReportChoice(player.Language,fromMenu);
    for(int j=0;j<28&&choice==ReportCursor.Unknown;j++){Run(14);choice=ReportChoice(player.Language,fromMenu);}
    // The red cursor appears while slow text is still printing. The game
    // ignores a press during that animation, especially in Japanese.
    if(choice!=ReportCursor.Unknown){
       Run(58);
       choice=ReportChoice(player.Language,fromMenu);
    }
    if(choice==ReportCursor.No){
       tell("已识别存档确认框，正在从「否」移回「是」…");
       Run(6,16);Run(20);
    }
    if(choice==ReportCursor.Unknown||!ExportQuestion(player.Language,fromMenu))
       throw new InvalidOperationException("未能同时核对保存提示和「是」光标，已暂停。请停在保存确认框再点一键导出。");
    Run(6);
    if(!ExportQuestion(player.Language,fromMenu))throw new InvalidOperationException("保存确认画面已变化，未按确认。");
    beforeConfirm();
    ConfirmSave(()=>ExportQuestion(player.Language,fromMenu));
    return player;
 }
 bool FirstReport(){
    return game.Frame!=null&&SelectedReportRow()!=ReportCursor.Unknown&&
           (Version<2?Near("kalos-export-en",48,294,299,12,14):Near("save2",51,295,211,16,14));
 }
}

partial class Pilot {
 Hunt exporting;
 void SaveAndExport(){
    if(!opened||busy)return;
    if(ready){
       Status(page==3?"请先完成取名和 ID 选择，再从地图导出。":"已保留选帧。请先完成操作或恢复手动，回到地图再导出。");
       return;
    }
    ClearAssistant28("正在保存，请在完成后回到指定画面重新读取。");
    bool resume=!paused;
    var task=exporting=new Hunt(game,v,Tell,PaintFrame);
    Save disk=null;
    string error=null;
    runCaption="正在保存并导出";
    Submit(()=>{
       try{
          Save previous=null;
          var live=task.SaveCurrent(CheckPlayer,()=>{
             string path=DB.SavePath(root,v);
             if(NeedsFirstSave&&!File.Exists(path))return;
             try{previous=SavedProgress();}
             catch(PendingSaveException){if(!NeedsFirstSave)throw;}
          });
          Tell("正在核对新存档和训练家…");
          var current=SavedProgress();
          if(!SamePlayer(live,current.Player)||previous!=null&&previous.Bytes.SequenceEqual(current.Bytes))
             throw new InvalidDataException("未确认本次写入的新进度，没有导出旧档。");
          disk=current;
       }catch(Exception ex){error=ex.Message;}
    },()=>{
       exporting=null;
       if(disk==null){Status("未导出。"+error);ShowGameIfNeeded();return;}
       if(NeedsFirstSave){outputPending=false;MarkFirstSave(disk);}
       try{
          ExportToFolder(disk);
          Status("已在游戏内保存并导出，已核对新进度。"+disk.Player.LocaleText);
          if(resume)paused=false;
          ShowGameIfNeeded();
          OpenIdOutput();
       }catch(Exception ex){
          Status("游戏已保存，导出失败。用「更多工具 → 另存上次存档」重试。"+ex.Message);
       }
    });
 }
 void SaveLastAs(){
    if(!opened||busy)return;
    if(NeedsFirstSave){Warn(this,"本局还没有正式存档。请回到地图，点「一键导出」。");return;}
    using(var d=new SaveFileDialog{FileName="main",AddExtension=false,OverwritePrompt=false,Title="仅另存上次游戏内存档 · 不含未保存进度"}){
       if(d.ShowDialog(this)!=DialogResult.OK)return;
       if(File.Exists(d.FileName)){Warn(this,"没有覆盖已有文件。请另选文件名。");return;}
       WriteExport(SavedProgress(),d.FileName);
       OpenIdOutput();
    }
 }
}
