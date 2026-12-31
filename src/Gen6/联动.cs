using System;
using System.IO;
using System.Text;
using System.Windows.Forms;
using System.Diagnostics;
using System.Drawing;
using System.Linq;

static class SuiteLibrary {
 internal static void Configure(){
  string qa=Environment.GetEnvironmentVariable("SHINYPILOT_QA_ROOT");
  if(!String.IsNullOrWhiteSpace(qa))DB.Store=Path.Combine(Path.GetFullPath(qa),"ShinyPilot6");
 }
 internal static string Launcher {
  get{
   var path=Environment.GetEnvironmentVariable("SHINYPILOT_GAME_LIBRARY");
   if(String.IsNullOrEmpty(path)||!File.Exists(path))throw new InvalidOperationException("请从「三四五六代乱数工具」进入六代。");
   return path;
  }
 }
 internal static string GamePack(){
  string path=Launcher;
  using(var f=File.OpenRead(path)){
   if(f.Length>=52){
    f.Position=f.Length-8;
    var b=new byte[8];
    if(f.Read(b,0,8)==8&&Encoding.ASCII.GetString(b)=="SP6ROM01")return path;
   }
  }
  string sidecar=Path.Combine(Path.GetDirectoryName(path),"数据","第六世代.pack");
  if(File.Exists(sidecar))return sidecar;
  throw new InvalidDataException("未找到六代游戏库。请从完整的联合程序打开，或在「设置」中选择自己的游戏文件。");
 }
 internal static void OpenId(int v){
  Process.Start(new ProcessStartInfo(Launcher,"--new-id "+v){UseShellExecute=false});
 }
}

partial class Pilot {
 Action<int,string> suiteRequest;
 bool suiteHeld,suiteAway,wasChainOpen;
 public static Form CreateDesk(){return ConstructDesk(false);}
 public static Form BeginDesk(){return ConstructDesk(true);}
 static Form ConstructDesk(bool staged){
  SuiteLibrary.Configure();
  Directory.CreateDirectory(DB.Store);
#if STANDALONE
  NativeRuntime.Warm();
#endif
  // Construct the requested view once. The resident host has already
  // chosen the region and game before calling this entry point.
  int task,gameIndex;
  bool english=ReadSuiteStart(out task,out gameIndex);
  return new Pilot(gameIndex,task,english,staged);
 }
 public Func<string,string,string> BindDesk(Action<int,string> request){
  suiteRequest=request;
  InstallWorkspace();
  return DeskEvent;
 }
 string DeskEvent(string op,string arg){
  switch(op){
  case "nav":return (save!=null?(save.Player.Language==2?"us":"jp"):suiteRegion)+":"+page+":"+v;
  case "busy":return busy||exporting!=null||entering||askingReload?"1":"";
  case "live":return launched?"1":"";
  case "leave":
   if(suiteAway)return "";
   if(DeskEvent("busy","")!="")return "请等当前操作完成或先停止任务。";
   padBits=0;ReleaseKeys();suiteHeld=opened&&!paused;
   if(suiteHeld)paused=true;
   suiteAway=true;
   wasChainOpen=chainWindow!=null&&!chainWindow.IsDisposed&&chainWindow.Visible;
   if(wasChainOpen)chainWindow.Hide();
   SuiteHideScreen();
   return "";
  case "enter":
   suiteAway=false;
   if(suiteHeld&&opened&&!busy){paused=false;FocusGame();}
   suiteHeld=false;
   if(wasChainOpen&&chainWindow!=null&&!chainWindow.IsDisposed)chainWindow.Show(TopLevelControl);
   wasChainOpen=false;Buttons();Arrange();return "";
  case "blur":padBits=0;ReleaseKeys();showOnTool=false;if(keyGuide!=null)keyGuide.Hide();return "";
  case "save":Safe(()=>Import(arg));return "";
  case "close":Close();return "";
  }
  return "";
 }
 partial void SuiteHideScreen();
 string suiteRegion="jp";
 static bool ReadSuiteStart(out int task,out int gameIndex){
  var env=(Environment.GetEnvironmentVariable(Gen34Save.View)??"").Split(':');
  task=0;gameIndex=2;
  if(env.Length!=3)return false;
  int n;
  if(Int32.TryParse(env[1],out n)&&n>=0&&n<=3)task=n;
  if(Int32.TryParse(env[2],out n)&&n>=0&&n<=3)gameIndex=n;
  return env[0]=="us";
 }
 public void RestoreEmptyDesk(){
   if(save!=null||launched||busy||entering)throw new InvalidOperationException("有游戏在运行，无法切换配置。");
   int task,index;
   bool english=ReadSuiteStart(out task,out index);
   building=true;
   try{
      suiteRegion=english?"us":"jp";
      trainerLang.SelectedIndex=Array.IndexOf(NameKeys.Languages,english?2:1);
      if(index!=v){rom=null;v=index;version.SelectedIndex=v;}
   }finally{building=false;}
   Change(task,null);
 }
 internal void StartSuite(string[] args){
  int task,gameIndex;
  if(ReadSuiteStart(out task,out gameIndex)){
     suiteRegion="us";trainerLang.SelectedIndex=Array.IndexOf(NameKeys.Languages,2);
  }
  if(args.Length==0||args.Length==1){
   version.SelectedIndex=gameIndex;
   if(task!=page)Change(task,null);
  }
  if(args.Length==1){
   string path=args[0];
   Shown+=(s,e)=>BeginInvoke(new Action(()=>Safe(()=>Import(path))));
  }
 }
 void GenerationMenu(){
  var m=new ContextMenuStrip{Font=regularRow,ShowImageMargin=false,ShowCheckMargin=true,
    MinimumSize=new Size(suiteGen.Width,0),BackColor=Color.White,ForeColor=Skin.Ink};
  for(int i=3;i<=6;i++){
   int next=i;
   var item=new ToolStripMenuItem("第"+"〇一二三四五六"[i]+"世代"){
    Name="generation"+i,Checked=i==6,Padding=new Padding(5,5,9,5)};
   item.Click+=(s,e)=>{if(next!=6)Safe(()=>SwitchGeneration(next,null));};
   m.Items.Add(item);
  }
  m.Closed+=(s,e)=>{if(!IsDisposed&&IsHandleCreated)BeginInvoke(new Action(m.Dispose));else m.Dispose();};
  m.Show(suiteGen,new Point(0,suiteGen.Height+3));
 }
 void SwitchGeneration(int next,string path,bool returnHome=false){
  if((next==6&&!returnHome)||next<3||next>(suiteRequest!=null&&Gen34Save.Seven?7:6))return;
  if(busy||exporting!=null||entering){Status("请先停止当前任务，等保存完成后再切换世代。");return;}
  if(suiteRequest!=null){
    if(path!=null&&Gen34Save.Generation(path)!=next)throw new InvalidDataException("存档与当前选的世代不符。");
    if(returnHome&&!StopSuiteGame())return;
    suiteRequest(next,path);return;
  }
  if(launched&&!returnHome){Status("请先在游戏内保存并导出，再点左侧「关闭游戏」后切换世代。");return;}
  string file=Environment.GetEnvironmentVariable(Gen34Save.Key);
  if(!Gen34Save.Six||String.IsNullOrEmpty(file)){Status("请从「三四五六代乱数工具」启动。");return;}
  if(path!=null&&Gen34Save.Generation(path)!=next)throw new InvalidDataException("存档与当前选的世代不符。");
  string region=save!=null?(save.Player.Language==2?"us":"jp"):suiteRegion;
  bool made=false;
  FormClosedEventHandler done=(s,e)=>Environment.ExitCode=40+next;
  try{
   using(var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    made=true;
    using(var w=new StreamWriter(output,new UTF8Encoding(false))){
     w.WriteLine(region+":"+page+":"+v);
     if(path!=null)w.Write(Path.GetFullPath(path));
    }
   }
   // CloseGame already displayed the normal unsaved-progress warning.
   if(returnHome){
    FormClosing-=ClosingApp;exit=true;padBits=0;ReleaseKeys();
    if(worker!=null&&!worker.Join(5000)){
     FormClosing+=ClosingApp;
     throw new IOException("游戏仍在退出。请等保存和退出完成，再切换世代。");
    }
   }
   FormClosed+=done;
   Close();
  }finally{
   if(!IsDisposed){
    FormClosed-=done;
    if(made)try{File.Delete(file);}catch(IOException){}
   }
  }
 }
 bool StopSuiteGame(){
    padBits=0;ReleaseKeys();
    if(game!=null&&game.PilotWindow!=null)game.PilotWindow.ConfirmedClose=true;
    exit=true;
    if(worker!=null&&!worker.Join(6500)){
       Status("正在结束本次游戏，请稍后重试。");return false;
    }
    FormClosing-=ClosingApp;
    return true;
 }
 void SuiteSaveMenu(){
  var m=new ContextMenuStrip{Font=regularRow,ShowImageMargin=false};
  Action<string,Action> add=(text,run)=>m.Items.Add(text,null,(s,e)=>Safe(run));
  if(!launched)add("导入存档…",()=>{using(var d=new OpenFileDialog{Title="导入游戏内存档",Filter="游戏内存档|main;*.main;*.sav;*.dsv|全部文件|*.*",Multiselect=false})if(d.ShowDialog(this)==DialogResult.OK)Import(d.FileName);});
  if(opened){add("重新读档",ReloadSave);add("一键导出",SaveAndExport);add("另存上次存档…",SaveLastAs);}
  add("打开导出目录",OpenExports);
  if(save!=null||opened)add("查看存档信息",Info);
  ShowMenu(m,suiteSaves);
 }
}
