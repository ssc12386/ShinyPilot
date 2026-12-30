using System;
using System.IO;
using System.Diagnostics;
using System.Linq;

partial class Hunt {
 public volatile bool WritingSave;
 // Shared OR/AS menu artwork. The save confirmation also has to match the selected language.
 internal bool SaveMenu(){
    return RedAt(46,283,10,10)&&(MenuIcons("menu")||MenuIcons("menu-alt"));
 }
 bool MenuIcons(string image){
    return Near(image,48,280,35,36,17)&&Near(image,48,342,36,35,17)&&Near(image,212,343,30,32,17);
 }
 internal bool FirstSaveDialog(){
    return Near("save2",51,295,211,16,14)&&Near("save2",47,379,286,27,16)&&
           RedAt(270,308,13,11)&&RedAt(347,331,11,12);
 }
 internal bool SaveQuestion(int language){
    if(!NameKeys.Available(language)||!FirstSaveDialog())return false;
    string image="save"+language;
    return (Near(image,52,250,255,43,12)||language==1&&Near("hoenn-kanji",52,250,255,43,12))&&Near(image,283,315,60,19,13)&&
           Near(image,280,350,64,15,15);
 }
 public void FirstIdSave(Profile player,Action requireBlank){
    Check();requireBlank();
    tell("已核对名字和 ID，等待地图加载完成…");
    // The ID can be ready before the moving truck has finished fading in.
    // Do not send X while the map toolbar is absent or transitioning.
    for(int attempt=0;attempt<3&&!SaveMenu();attempt++){
       int settled=0;
       for(int i=0;i<240&&settled<4;i++){
          Run(24);
          if(SaveMenu())break;
          settled=SaveMap()&&QuickEntry.InMap(game.Frame,false)?settled+1:0;
       }
       if(SaveMenu()||settled<4)break;
       Check();requireBlank();
       tell("正在打开游戏内保存菜单…");
       Run(10,512);
       for(int i=0;i<84&&!SaveMenu();i++)Run(10);
       if(SaveMenu())break;
       if(!SaveMap())break;
    }
    if(!SaveMenu())throw new Exception("保存菜单未识别，已暂停。回到地图后点「一键导出」。");
    Run(24);
    if(!SaveMenu())throw new Exception("保存菜单已变化，已在选择前暂停。");
    Tap(120,359);Run(320);
    for(int i=0;i<108&&!SaveQuestion(player.Language);i++)Run(10);
    if(!SaveQuestion(player.Language))throw new Exception("保存确认画面未核准，已暂停，未按确认。");
    Run(60);
    if(!SaveQuestion(player.Language))throw new Exception("保存提示已变化，已在确认前暂停。");
    requireBlank();ConfirmSave(()=>SaveQuestion(player.Language));
 }
 void ConfirmSave(Func<bool> stillYes=null){
    Check();
    // Do not interrupt a write after sending the game's normal confirm button.
    WritingSave=true;
    try{
       tell("游戏正在保存，请勿关闭…");
       for(int attempt=0;attempt<2;attempt++){
          for(int j=0;j<610;j++)game.StepLive(j<10?256:0,j==609,paint);
          if(stillYes==null||!stillYes())return;
          for(int j=0;j<45;j++)game.StepLive(0,j==44,paint);
          if(!stillYes())return;
          if(attempt==1)throw new InvalidOperationException("游戏仍在询问是否保存，未导出旧档。请检查确认键后重试。");
          tell("游戏仍停在保存确认，已重新核实「是」，正在重试…");
       }
    }finally{WritingSave=false;}
 }
}
partial class Pilot {
 string idOutput;
 string ExportDirectory{get{return Path.Combine(DB.Store,"导出存档");}}
 Action<string> revealExport=path=>Process.Start("explorer.exe","/select,\""+path+"\"");
 void OpenExports(){
    Directory.CreateDirectory(ExportDirectory);
    Process.Start("explorer.exe","\""+ExportDirectory+"\"");
 }
 bool outputPending;
 void RequireBlankMain(){
    string path=DB.SavePath(root,v);
    if(!File.Exists(path))throw new IOException("未检测到新游戏的初始文件，已暂停。");
    try{Save.Read(path);}
    catch(PendingSaveException){return;}
    throw new IOException("当前已有游戏存档，已停止操作。");
 }
 void SaveVerifiedId(){
    if(save!=null||!verifiedID.HasValue||firstSaveReady)return;
    var active=hunt;
    var identity=verifiedName;
    string problem=null;
    Save disk=null;
    outputPending=true;
    runCaption="已命中，正在保存并导出";
    Submit(()=>{
       try{
          active.FirstIdSave(identity,RequireBlankMain);
          disk=SavedProgress();
       }catch(Exception e){problem=e.Message;}
    },()=>{
       if(disk==null){
          if(problem!=null&&problem.Contains("已停止按键"))outputPending=false;
          Status("已命中。"+problem);NameHint();return;
       }
       MarkFirstSave(disk);
    });
 }
 void ExportToFolder(Save s){
    Directory.CreateDirectory(ExportDirectory);
    // Reuse a verified auto-export only while it still matches the session byte for byte.
    if(idOutput!=null&&Path.GetDirectoryName(idOutput)==ExportDirectory&&File.Exists(idOutput)
         &&new FileInfo(idOutput).Length==s.Bytes.Length&&File.ReadAllBytes(idOutput).SequenceEqual(s.Bytes)){
       Status("上次导出后存档未变，已定位原文件。");
       return;
    }
    string stem=DB.Games[v]+"-"+s.Player.LocaleTag+"-表"+s.Player.TID.ToString("D5")+"-里"+s.Player.SID.ToString("D5")+"-"+Path.GetFileName(root);
    string path=Path.Combine(ExportDirectory,stem+".main");
    if(File.Exists(path))path=Path.Combine(ExportDirectory,stem+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".main");
    WriteExport(s,path);
 }
 void ExportFirstId(Save s){
    outputPending=false;
    try{
       ExportToFolder(s);
       var result=directIdResult??Current;
       if(result!=null)try{Log("存档已导出",result,idOutput);}catch(IOException){Status("存档已导出，历史记录写入失败。点主角名定位存档。");}
    }catch(Exception ex){Status("游戏已保存，自动导出失败。请用「更多工具 → 另存上次存档」。"+ex.Message);}
 }
 void OpenIdOutput(){
    if(idOutput==null){Info();return;}
    if(!File.Exists(idOutput)){Warn(this,"上次导出的文件已移动或删除。请点「一键导出」重新导出。");return;}
    try{revealExport(idOutput);}
    catch(System.ComponentModel.Win32Exception){Warn(this,"存档已导出，未能打开文件夹。\r\n"+idOutput);}
 }
}
