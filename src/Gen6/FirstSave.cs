using System;
using System.IO;
using System.Windows.Forms;

partial class Pilot {
 const string SaveKeys="能在地图上走动后点「一键导出」，工具将自动保存并导出。";
 bool firstSaveReady;
 Profile savedIdentity;
 bool NeedsFirstSave{get{return opened&&save==null&&!firstSaveReady;}}
 void WatchFirstSave(){
   var timer=new Timer{Interval=1000};
   FormClosed+=(s,e)=>timer.Dispose();
   timer.Tick+=(s,e)=>{
     if(!NeedsFirstSave||exit){timer.Stop();return;}
     if(busy)return;
     // Data and checksums can appear in separate writes. Validate the complete snapshot.
     try{
       string path=DB.SavePath(root,v);
       if(!File.Exists(path)||!Save.HasTable(path))return;
       var disk=SavedProgress();
       timer.Stop();
       MarkFirstSave(disk);
     }
     catch(IOException){}
     catch(UnauthorizedAccessException){}
     catch(InvalidDataException){}
   };
   timer.Start();
 }
 void MarkFirstSave(Save disk){
    firstSaveReady=true;boot=null;savedIdentity=disk.Player;
    if(verifiedID.HasValue&&verifiedID.Value==disk.Player.Id)verifiedName=disk.Player;
    profile.Text=disk.Player+"   ·   已在游戏内保存";
    if(page==3)NameHint();
    Status("游戏内存档已核对，可在「更多工具」中另存上次存档。");
    if(outputPending&&verifiedID.HasValue)ExportFirstId(disk);
    Buttons();
 }
}
