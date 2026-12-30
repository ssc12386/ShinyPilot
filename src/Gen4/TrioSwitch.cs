using System;
using System.IO;
using System.Text;
using System.Windows.Forms;

// Embedded editions delegate to the persistent desk. Standalone 3/4/5
// builds retain the file handoff used by their original launcher.
partial class Window {
 Action<int,string> suiteRequest;
#if FOURTH
 bool sessionOpened;
 // A version choice can be restored before BindDesk. Never read or unpack
 // the cartridge from a constructor, even for a foreign-language selection.
 bool PrepareBundledInWorker{get{return LocalGame.Packaged&&(suiteRequest!=null||
      Environment.GetEnvironmentVariable("SHINYPILOT_GEN3456")=="1"&&!String.IsNullOrEmpty(Environment.GetEnvironmentVariable(Gen34Save.View)));}}
 void LoadBundledInWorker(){
    var game=p.Game;
    var file=LocalGame.Find(null,p.Save,System.IO.Path.GetDirectoryName(typeof(Window).Assembly.Location),
         Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),game);
    Pilot.Require(!String.IsNullOrEmpty(file)&&game==p.Game,"内置游戏未能载入，请检查安装包。");
    p.Rom=file;
 }
#endif
 bool suiteHeld,suiteAway;
 public Func<string,string,string> BindDesk(Action<int,string> request){
  suiteRequest=request;
#if FOURTH
  FormClosed+=(s,e)=>{if(sessionOpened)Journal.Session(false);};
#endif
  return DeskEvent;
 }
 string DeskEvent(string op,string arg){
  switch(op){
  case "nav":return workspace.Navigation;
  case "busy":
#if FOURTH
   return busy||exporting||closingSession||confirmingClose?"1":"";
#else
   return busy||closing||confirmingClose?"1":"";
#endif
#if !FOURTH
  // Only interruptible work may turn a close request into a stop.
  // Saving and teardown must finish without sending a cancellation.
  case "stop":
   if(!busy||!canStop||closing||confirmingClose)return "";
   paneExitWork=null;
   ReleaseGameKeys();
   if(!stopRequested)Stop();
   if(stopRequested)hostExitWork=workId;
   return stopRequested?"1":"";
  case "releaseClose":
   if(hostExitWork.HasValue&&hostExitWork.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)==arg)
      hostExitWork=null;
   return "";
  case "work":return workId.ToString(System.Globalization.CultureInfo.InvariantCulture);
#endif
  case "live":return p.Live?"1":"";
#if FOURTH
  case "closing":return closingSession?"1":"";
#else
  case "closing":return closing&&closeAfterStop?"1":"";
#endif
  case "leave":
   if(suiteAway)return "";
   if(DeskEvent("busy","")!="")return "请等当前操作完成或先停止任务。";
   workspace.DismissTarget();
   ReleaseGameKeys();
   // Do not resume a hit, a manually paused game, or a calibration stop.
   if(p.Live&&!p.Held){p.Hold();suiteHeld=true;}
   suiteAway=true;
   if(gamePane!=null&&!gamePane.IsDisposed)gamePane.Hide();
   return "";
  case "enter":
#if FOURTH
   if(!sessionOpened){sessionOpened=true;Journal.Session(true);}
#endif
   suiteAway=false;
   if(p.Live&&suiteHeld&&p.Held)p.ResumeGame();
   suiteHeld=false;
   workspace.Reflow();
   if(Visible){workspace.Focus();SyncCompanion();}
   return "";
  case "blur":ReleaseGameKeys();return "";
  case "save":
   if(DeskEvent("busy","")!="")return "请先完成当前操作。";
#if FOURTH
   TryAction(()=>DropSave(arg));
#else
   Safe(()=>DropSave(arg));
#endif
   return "";
  case "close":Close();return "";
  case "alive":return !IsDisposed&&p.Live?"1":"";
  default:return "";
  }
 }
 void RequestGeneration(int next,string path){
#if FOURTH
  if(next==4)return;
  bool blocked=busy||exporting||closingSession||confirmingClose;
#else
  if(next==5)return;
  bool blocked=busy||closing||confirmingClose;
#endif
  if(next<3||next>(suiteRequest!=null&&Gen34Save.Seven?7:Gen34Save.Six?6:5))return;
  if(suiteRequest!=null&&!blocked){suiteRequest(next,path);return;}
  if(blocked||p.Live){
   string reason=blocked?"请先停止任务或等保存完成，再切换世代。":"请先在游戏内保存并关闭当前游戏，再切换世代。";
   MessageBox.Show(this,reason,"切换世代",MessageBoxButtons.OK,MessageBoxIcon.Information);
   return;
  }
  string target=Environment.GetEnvironmentVariable(Gen34Save.Key);
  if(Environment.GetEnvironmentVariable("SHINYPILOT_GEN345")!="1"||String.IsNullOrEmpty(target)){
   MessageBox.Show(this,"请从三四五代乱数工具打开。","切换世代");return;
  }
  bool created=false;
  FormClosedEventHandler done=(s,e)=>Environment.ExitCode=40+next;
  try{
   using(var stream=new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    created=true;
    using(var writer=new StreamWriter(stream,new UTF8Encoding(false))){
     writer.WriteLine(workspace.Navigation);
     if(path!=null)writer.Write(Path.GetFullPath(path));
    }
   }
   FormClosed+=done;
   Close();
  }catch(Exception e){
   MessageBox.Show(this,"未能切换世代。"+e.Message,"切换世代",MessageBoxButtons.OK,MessageBoxIcon.Information);
  }finally{
   if(!IsDisposed){
    FormClosed-=done;
    if(created)try{File.Delete(target);}catch(IOException){}catch(UnauthorizedAccessException){}
   }
  }
 }
}
