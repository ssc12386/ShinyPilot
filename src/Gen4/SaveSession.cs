using System;
using System.IO;
using System.Windows.Forms;

// A normal export always travels through the game's own menu. Choose a
// destination only for the immutable, already checked result of this request.
// A cancelled dialog cannot turn an older battery or a snapshot into the result.
partial class Window {
 bool sessionSaving;
 void SaveSessionAndExport(Action after){
  if(busy||sessionSaving)return;
#if FOURTH
  if(exporting||closingSession)return;
#else
  if(closing)return;
#endif
  if(!p.Live||p.Held){
   SaveSessionNotice(!p.Live?"请先打开游戏，回到能走动的地图再保存。":"游戏已暂停。请先恢复手动操作，回到能走动的地图再保存。");
   return;
  }
  byte[] verified=null;
  string failure=null;
  const string title="正在游戏内保存并核对进度，请勿关闭游戏";
  sessionSaving=true;
  ReleaseGameKeys();
  Action save=()=>{
   try{verified=p.SaveAndRead();}
   catch(Exception ex){failure=ex.Message;}
  };
  Action finish=()=>{
   try{
    if(verified==null){
     SaveSessionNotice("未导出。"+(failure??"未确认游戏内保存成功，请回到地图后再试。"));
     return;
    }
    Note("游戏内保存已完成，正在选择导出位置。");
    string path=SelectNewExport();
    if(path==null){
     Note("已在游戏内保存。已取消导出，当前游戏仍然保留。");
     return;
    }
#if FOURTH
    path=Pilot.WriteExport(verified,path);
    foot.Tag=path;foot.Cursor=Cursors.Hand;
    tips.SetToolTip(foot,path+"\n点击在文件夹中查看。");
#else
    WriteSessionExport(verified,path);
    Log("已在游戏内保存并导出  "+path);
#endif
    Note("已在游戏内保存并导出到 "+Path.GetFileName(path));
    if(after!=null)BeginInvoke(after);
   }catch(Exception ex){
    var reason=ex is UnauthorizedAccessException?"此位置无法写入，请另选文件夹。":ex.Message;
    SaveSessionNotice("游戏内已保存，文件未导出。"+reason);
   }finally{sessionSaving=false;}
  };
#if FOURTH
  exporting=true;
  Run(title,()=>{save();return "";},s=>{
   try{finish();}finally{exporting=false;}
  });
#else
  Work(title,save,finish);
#endif
 }
 void SaveSessionNotice(string reason){
  Note(reason,true);
#if !FOURTH
  Log("保存并导出  "+reason);
#endif
  if(!hiddenEmulator)MessageBox.Show(this,reason,"未能导出存档",MessageBoxButtons.OK,MessageBoxIcon.Information);
 }
#if !FOURTH
 // Keep the suggested name extension-free. An explicit suffix wins over
 // the selected format, including when the player changes it by hand.
 static bool IsDsvExport(string path){
  return String.Equals(Path.GetExtension(path),".dsv",StringComparison.OrdinalIgnoreCase);
 }
 internal static string ExportPath(string file,int filter){
  return Path.HasExtension(file)?file:file+(filter==2?".dsv":".sav");
 }
 internal static string ExportProblem(string path){
  if(!IsDsvExport(path)&&!String.Equals(Path.GetExtension(path),".sav",StringComparison.OrdinalIgnoreCase))
   return "请使用 .sav 或 .dsv 扩展名。";
  string stem=Path.GetFileNameWithoutExtension(path);
  if(String.IsNullOrWhiteSpace(stem))return "请输入存档的文件名。";
  if(IsDsvExport(stem)||String.Equals(Path.GetExtension(stem),".sav",StringComparison.OrdinalIgnoreCase))
   return "文件名末尾只保留一个 .sav 或 .dsv。";
  if(File.Exists(path)||Directory.Exists(path))return "此名称已被使用，请换一个文件名。已有文件不会被覆盖。";
  return null;
 }
 internal static void WriteSessionExport(byte[] verified,string path){
  string issue=ExportProblem(path);
  if(issue!=null)throw new IOException(issue);
  // SaveAndRead returns a verified raw cartridge. Only the DSV copy
  // gets the DeSmuME footer. PublishSave checks and commits it atomically.
  Pilot.PublishSave(IsDsvExport(path)?Pilot.Dsv(verified):verified,path);
 }
#endif
 string SelectNewExport(){
  using(var d=new SaveFileDialog{Title="游戏内已保存 · 选择导出位置",CheckPathExists=true,RestoreDirectory=true,OverwritePrompt=false}){
   d.Filter="原始存档 (*.sav)|*.sav|DeSmuME 存档 (*.dsv)|*.dsv";
   d.AddExtension=false;
#if FOURTH
   string file=p.ExportName(DateTime.Now);
   d.FilterIndex=Pilot.IsDsv(file)?2:1;d.FileName=Path.GetFileNameWithoutExtension(file);
#else
   string file=p.ExportSpecies>0?Gen5.Name(p.ExportSpecies):Pilot.VersionName(p.Code);
   foreach(char bad in Path.GetInvalidFileNameChars())file=file.Replace(bad,'_');
   d.FilterIndex=!p.NewGame&&IsDsvExport(save)?2:1;
   d.FileName=file+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss");
#endif
   Func<string> path=()=>ExportPath(d.FileName,d.FilterIndex);
   Func<string> problem=()=>ExportProblem(path());
   d.FileOk+=(sender,e)=>{
    var issue=problem();if(issue==null)return;
    e.Cancel=true;MessageBox.Show(issue,"请换一个文件名",MessageBoxButtons.OK,MessageBoxIcon.Information);
   };
   if(d.ShowDialog(this)!=DialogResult.OK)return null;
   var reason=problem();if(reason!=null)throw new IOException(reason);
   return path();
  }
 }
}
