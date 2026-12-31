using System;
using System.Linq;
using System.Text;
using System.IO;
using System.Windows.Forms;
using System.Diagnostics;
using System.Drawing;
using System.Threading.Tasks;
using System.Collections.Generic;

partial class Window {
 void Log(string text){
  try{Directory.CreateDirectory(Path.GetDirectoryName(record));File.AppendAllText(record,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"   "+p.Title+"   "+text+"\r\n",Encoding.UTF8);}catch(IOException){}catch(UnauthorizedAccessException){}
 }

 bool canStop,opening;
 bool closeAfterStop;
 const string LostContact="模拟器停止响应。可关闭游戏，或等恢复后重新读取。";
 volatile bool stopRequested;
 volatile int workId;
 volatile string searchBeat="";
 Action afterWork;
 bool filteringRows;
 void SetSearchProgress(string phase,int n,int total){
  if(total>0&&n>=0&&n<=total&&!stopRequested)searchBeat="SEARCH "+n+" / "+total+" "+phase;
 }
 void Report(string s){
  int owner=workId;searchBeat="";
  if(IsDisposed||Disposing)return;
  BeginInvoke((Action)(()=>{if(busy&&workId==owner&&!stopRequested){Note(s);Log(s);}}));
 }
 void Work(string title,Action work,Action done,bool interruptible=false){
  if(busy)return;
  if(!closing&&p.Live&&!p.Responsive){Note(LostContact,true);return;}
  p.ResetStop();p.TrialWait5="";
  ++workId;searchBeat="";progressDone=progressGoal=0;progressDetail="";
  if(h!=null)h.SearchGauge=SetSearchProgress;
  canStop=interruptible;stopRequested=false;busy=true;mask=padBits=0;boost=false;runCaption=title;Note(title);runStatus.Text="";runTitle.Text=title;Sync();
  // A host can call the form before Application.Run installs a synchronization
  // context. Always create newly visible controls on the form's owner thread.
  Task.Run(()=>{
   Exception failure=null;
   p.UserStopped=()=>stopRequested;
   try{work();}catch(Exception ex){
    failure=ex;
    // Resume involves a round trip. Never wait for a bridge reply on the UI thread.
    if(stopRequested&&p.Responsive&&p.Held&&!ready)try{p.ResumeGame();}catch(Exception restore){failure=restore;}
   }finally{p.UserStopped=null;}
   BeginInvoke((Action)(()=>Finish(failure,done)));
  });
 }
 void Finish(Exception failure,Action done){
  try{if(failure!=null)throw failure;done();}
  catch(Exception ex){
   if(ex is WildKept){
    // Covers both a worker exception and a near-search callback throwing
    // from done(). Never honour an exit intended for the previous state.
    failure=ex;afterWork=null;closeAfterStop=false;
#if GEN345
    // A pending host close polls workId. Invalidate that exact ticket before
    // unlocking the game, and forget the companion's pending close too.
    if(hostExitWork==workId)++workId;
    paneExitWork=null;hostExitWork=null;
#endif
    Clear();resultNote=ex.Message;Note(ex.Message,true);
   }else
#if GEN345
   if((ex is WildMiss&&h!=null&&h.Sample!=null||ex is RoamMiss&&h!=null&&h.RoamList)&&p.Held&&ready){
    // Retain the user's row, selection, column order and anchor for the same target.
    Note(ex.Message,true);
#else
   if((ex is WildMiss&&h.WildList||ex is RoamMiss&&h.RoamList)&&p.Held&&ready){
    ShowRows(Criteria());
    Note(ex.Message);
#endif
   }else if(stopRequested&&opening&&!p.Live&&ex is OperationCanceledException){
    Note("已停止准备游戏，原存档未修改。");
   }else if(stopRequested&&p.Held&&ready){
    Note("已回到读取点，可重新筛选或恢复手动。");
   }else{
    bool released=stopRequested&&!p.Held&&p.Live&&p.Responsive;
    if(released&&!ready)Clear();
    Note(released?"已停止，已交还手动操作。":ex.Message,!released);
   }
   Log("中断  "+(route==null?"":route.Name)+"  "+ex.GetType().Name+"  "+ex.Message+"  "+(p.Live?p.LiveBeat:"模拟器已关闭"));
  }
  finally{
   if(!string.IsNullOrEmpty(p.TrialWait5))Log(p.TrialWait5);
   if(catchCancel!=null){catchCancel.Dispose();catchCancel=null;}
   p.ResetStop();
   // A failed shutdown can leave the emulator alive. Do not re-enter
   // the confirmation dialog automatically on the same close request.
   bool exit=closeAfterStop&&(!closing||!p.Live);closeAfterStop=false;
   busy=false;closing=false;opening=false;canStop=false;filteringRows=false;
   searchBeat=progressDetail="";progressDone=progressGoal=0;
   var next=afterWork;afterWork=null;
   if(!p.Live||!p.Responsive)Clear();
   // Near-seed execution can report its own error from done(). Never
   // present an unacknowledged rollback as a successful hand-off.
   if(p.Live&&!p.Responsive){
    previousMask=-1;resultNote="";Note(LostContact,true);Log(LostContact);
   }
   if(next!=null&&!exit&&failure==null&&p.Live&&p.Responsive&&!stopRequested){next();}else Sync();
   if(exit)BeginInvoke((Action)Close);
   else if(!busy&&p.Live&&p.Responsive&&!p.Held){ShowGameIfNeeded();ds.Focus();}
  }
 }
 bool watchingReply;
 async void AwaitRecovery(Pilot session){
  watchingReply=true;
  try{
   while(!IsDisposed&&!Disposing&&p==session&&session.Live&&!session.Responsive){
    await Task.Delay(640);
    if(IsDisposed||Disposing||session!=p||!session.Live)return;
    if(!await Task.Run<bool>(()=>session.ObserveReply()))continue;
    if(IsDisposed||Disposing||session!=p||!session.Live||busy)return;
    Note("模拟器已恢复响应，请重新读取当前位置。");
    Sync();
    return;
   }
  }finally{watchingReply=false;}
 }
 void Stop(){
  if(!busy||!canStop||stopRequested)return;
  stopRequested=true;
  p.Stop();
  mask=padBits=0;boost=false;previousMask=-1;stop.Enabled=false;
  if(filteringRows){if(h!=null)h.Stopped=true;Note("正在停止筛选…");}
#if GEN345
  else if(planningNear){if(h!=null)h.Stopped=true;Note("正在停止反查…");}
#endif
  else if(catchCancel!=null){catchCancel.Cancel();Note("正在恢复投球前的战斗…");}
  else{
   if(h!=null)h.Stopped=true;
   Note("正在停止并释放按键…");
  }
  DisplayProgress();
 }
 int progressDone,progressGoal;
 string progressDetail="";
 internal static string DescribeProgress(string raw,out int done,out int goal){
  done=goal=0;
  var parts=(raw??"").Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
  int n,m;
  if(parts.Length==3&&parts[0]=="NURSERY"){
   int steps,limit;
   if(int.TryParse(parts[1],out steps)&&int.TryParse(parts[2],out limit)&&steps>=0&&limit>0){
    done=Math.Min(steps,limit);goal=limit;
    return "本段已走 "+steps+" 步";
   }
   return "";
  }
  if(parts.Length<2||!int.TryParse(parts[1],out n)||n<0)return "";
  if(parts[0]=="TICK"&&parts.Length>3&&parts[2]!="TICK"){
   string detail=DescribeProgress(string.Join(" ",parts,2,parts.Length-2),out done,out goal);
   if(detail.Length==0)return "";
   return detail+" · "+n.ToString("N0")+" 游戏帧";
  }
  if(parts[0]=="IDLE"){
   string reason=parts.Length<3?"":parts[2];
   if(reason=="STOPPING")return "正在停止本次试遇，等待模拟器确认";
   if(reason=="DISPLAY")return "游戏画面仍在更新，等待试遇进度 · "+n+" 秒";
   if(reason=="QUEUED")return "模拟器尚未读取试遇指令 · "+n+" 秒";
   if(reason=="PAUSED")return "模拟器处于暂停状态 · "+n+" 秒";
   if(reason=="QUIET")return "试遇暂无画面或进度更新 · "+n+" 秒";
   return "等待模拟器响应 · "+n+" 秒";
  }
  if(parts[0]=="STAGE"&&parts.Length>=3)return string.Join(" ",parts,2,parts.Length-2)+" · "+n.ToString("N0")+" 游戏帧";
  if(parts[0]=="RUN"&&parts.Length>=3&&int.TryParse(parts[2],out m)&&m>=0)
   return "正在核对游戏结果 · 已运行 "+m.ToString("N0")+" 游戏帧";
  if(parts[0]=="CHECK")return "正在校准第 "+n.ToString("N0")+" 帧的触发时机";
  if(parts[0]=="WALK_CHECK"&&n>0)
   return n==1?"正在核对走动遇敌时机":"从附近快照校正走动时机 · 第 "+n+" 轮";
  if(parts.Length<4||parts[2]!="/"||!int.TryParse(parts[3],out m)||m<=0||n>m)return "";
  string label;
  switch(parts[0]){
   case "SEARCH":label=parts.Length>4?string.Join(" ",parts,4,parts.Length-4):"正在筛选";break;
   case "BIRD":label="聒噪鸟推进";break;
   case "NAME":label="重新确认";break;
   case "BOX":label="副本内保存";break;
   case "CAST":label="原地抛竿推进";break;
   case "WAIT":case "WALK":label="乱数推进";break;
   default:return "";
  }
  done=n;goal=m;
  return label+" "+n.ToString("N0")+" / "+m.ToString("N0");
 }
 void DisplayProgress(){
  if(!busy)return;
  runTitle.Text=runCaption;string s=message==runCaption?"":message;
  if(p.Live&&!opening&&canStop&&catchCancel==null&&!stopRequested){
   string raw=p.LiveBeat;
   if(raw.Length==0&&p.CurrentStep.Length==0)raw=searchBeat;
   progressDetail=DescribeProgress(raw,out progressDone,out progressGoal);
   if(progressDetail.Length==0)progressDetail=p.CurrentStep;
   if(progressDetail.Length>0){
    if(progressGoal>0)runFill.Width=Math.Max(1,(int)((long)runTrack.Width*progressDone/progressGoal));
    s+="\r\n"+progressDetail;
    if(message.Contains("候选 ")&&page==0){runTitle.Text="正在实测野生候选";if(message.StartsWith("读档 ")){
     int pos=message.IndexOf(" · ");if(pos>0){runTitle.Text="正在实测 · "+message.Substring(0,pos);s=s.Substring(pos+3);}
    }}
   }
  }else{progressDone=progressGoal=0;progressDetail="";runFill.Width=0;}
  runTrack.Visible=progressGoal>0;runStatus.Text=s;
 }
 void QuickSave(){
  Work("正在保存即时进度…",()=>p.Call("SAVE"),()=>Note("已保存当前会话的即时进度。要生成存档文件，请回到地图点「一键导出」。"));
 }
 void QuickLoad(){
  Pilot.Require(File.Exists(p.PathIn(@"StateSlots\game.ds2")),"本次会话还没有即时存档。");
  if(MessageBox.Show("回到本次即时存档？之后的进度将回退。","读取存档",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
  p.FreshForSearch=false;Work("正在读档…",()=>p.Call("LOAD"),()=>{Clear();resultNote="";h.Field=null;ds.Focus();Note("已读档，请重新读取位置。");});
 }
 void Resume(){
  Work("正在恢复手动操作…",p.ResumeGame,()=>{Clear();ds.Focus();Note("按键已交还，请点击双屏操作。");});
 }
 void Restore(){
  if(!p.Held&&MessageBox.Show("会回退读取点之后的进度，确认返回？","回读取点",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
  Work("回退中…",()=>p.Call("BACK"),()=>{Clear();ds.Focus();Note("已回到读取点并交还控制。");});
 }
 void Export(){ExportThen(null);}
 void ExportThen(Action afterSaved){
  if(!p.Responsive){Note(LostContact,true);return;}
#if GEN345
  SaveSessionAndExport(afterSaved);
#else
  if(busy||closing)return;
  Pilot.Require(p.Live&&!p.Held,"请先恢复手动操作，再在能走动的地图上导出。");
  string suggested=p.ExportSpecies>0?Gen5.Name(p.ExportSpecies):Pilot.VersionName(p.Code);
  foreach(var bad in Path.GetInvalidFileNameChars())suggested=suggested.Replace(bad,'_');
  using(var d=new SaveFileDialog{Title="选择保存位置 · 确认后在游戏内存档并导出",
    Filter="原始游戏存档 (*.sav)|*.sav",FileName=suggested+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".sav",
    RestoreDirectory=true,DefaultExt="sav",AddExtension=true,CheckPathExists=true,OverwritePrompt=false}){
   d.FileOk+=(sender,e)=>{
    if(!File.Exists(d.FileName)&&!Directory.Exists(d.FileName)&&
       String.Equals(Path.GetExtension(d.FileName),".sav",StringComparison.OrdinalIgnoreCase))return;
    e.Cancel=true;MessageBox.Show("请选择新的 .sav 文件名。不会覆盖已有存档。","请选择保存位置",MessageBoxButtons.OK,MessageBoxIcon.Information);
   };
   if(d.ShowDialog(this)!=DialogResult.OK)return;
   string name=d.FileName;
   Pilot.Require(p.Live&&!p.Held,"游戏状态已改变，本次未导出。");
   Pilot.Require(!File.Exists(name)&&!Directory.Exists(name),"请换一个未使用的文件名。");
   string error=null;
   Work("正在游戏内保存并导出，请勿关闭游戏",()=>{
    bool saved=false;
    try{
     var bytes=p.SaveAndRead();
     saved=true;
     Pilot.PublishSave(bytes,name);
    }catch(Exception ex){
     var reason=ex is UnauthorizedAccessException?"没有权限写入这个位置，请另选文件夹。":ex.Message;
     error=(saved?"游戏已保存，文件导出失败。":"本次未导出。")+reason;
    }
   },()=>{
    if(error!=null){
     Note(error,true);Log("导出失败  "+error);
     if(!hiddenEmulator)MessageBox.Show(this,error,"未能导出存档",MessageBoxButtons.OK,MessageBoxIcon.Information);
     return;
    }
    Note("已在游戏内保存并导出到 "+Path.GetFileName(name));Log("已保存并导出  "+name);
    if(afterSaved!=null)BeginInvoke(afterSaved);
   });
  }
#endif
 }
 void ExportRows(){
  if(busy||rows.Count==0)return;
  using(var d=new SaveFileDialog{Filter="CSV (*.csv)|*.csv",FileName="ShinyPilot-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".csv",OverwritePrompt=false}){
   if(d.ShowDialog()!=DialogResult.OK)return;
   string path=d.FileName;
   Work("正在导出结果…",()=>{
    using(var f=new StreamWriter(new FileStream(path,FileMode.CreateNew,FileAccess.Write),Encoding.UTF8)){
     f.WriteLine((h.RoamList?"预测生成帧":h.WildList?"预计推进":"推进")+",闪光,种类,性格,性别,特性,个体值,觉醒,PID,XOR,表ID,里ID,"+(h.RoamList?"生成前状态":"触发前状态"));
     foreach(var r in rows)f.WriteLine(string.Join(",",r.Values()));
    }
   },()=>Note("结果已导出。"));
  }
 }
 void HelpPage(){
  TextDialog("Shiny Pilot  ·  使用说明  "+Release.Name,System.Text.Encoding.UTF8.GetString(Pilot.Resource("manual")));
 }
 void TextDialog(string title,string text){
  using(var d=Popup(title,710,440)){
   var t=new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,Text=text.Replace("\r\n","\n").Replace("\n","\r\n"),Dock=DockStyle.Fill,BackColor=Color.White,ForeColor=Skin.Ink};
   d.Controls.Add(t);t.Select(0,0);d.ShowDialog(this);
  }
 }
 void EditSteps(){
  using(var d=new Form{Text="触发按键  /  "+route.Name,Font=Font,StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(620,315)}){
   L(d,"按键名:持续帧:连按周期，周期 0 为按住。触屏用 x,y:持续帧。各段用英文分号隔开。",16,12,584,50);
   var t=new TextBox{Multiline=true,ScrollBars=ScrollBars.Vertical,Text=route.EditorText(script)};d.Controls.Add(t);t.SetBounds(18,70,582,87);
   L(d,"按键可用 up down left right A B X Y L R start select wait。例  A:3:0;wait:90:0\r\n触屏示例  128,96:4;wait:60:0    请勿录入保存、删除存档等操作。",16,164,596,66);
   B(d,"恢复默认",18,255,103,()=>t.Text=route.EditorText(route.InputFor(Code)));
   B(d,"应用",497,255,102,()=>{
    string v=t.Text.Replace(" ","").Replace("\r","").Replace("\n","");
    if((route.Rod||route.Surf)&&v==route.EditorText(route.Input))v=route.Input;
    else if(v.Length>4000||!System.Text.RegularExpressions.Regex.IsMatch(v,@"^((up|down|left|right|A|B|X|Y|L|R|start|select|wait):[0-9]+:[0-9]+|[0-9]+,[0-9]+:[0-9]+)(;((up|down|left|right|A|B|X|Y|L|R|start|select|wait):[0-9]+:[0-9]+|[0-9]+,[0-9]+:[0-9]+))*$")){MessageBox.Show("按键格式无效。");return;}
    script=v;Clear();Sync();d.Close();
   },32,Skin.Blue);d.ShowDialog(this);
  }
 }
 Label L(Control q,string text,int x,int y,int w,int h,bool bold=false){return Caption(q,text,x,y,w,h,bold);}
 ActionButton B(Control q,string text,int x,int y,int w,Action act,int height=32,Color? bg=null){
  var b=Btn(q,"",act,bg.HasValue);b.Text=text;b.SetBounds(x,y,w,height);return b;
 }
 void ReadPlace(){
  if(!p.Responsive){Note(LostContact,true);return;}
#if GEN345
  if(!EnsureAdvanceChoice())return;
  int selectedStyle=UsesAdvanceChoice?ExplicitAdvance:1;
  Hunt.NearPage preferred=null;
#endif
  var f=Criteria().Copy();int flash=criteria.Flash;
  string correction=null,readWarning=null;
  resultNote="";Clear();var r=route;string steps=script;var tmp=new List<Target>();
  Work("正在读取当前位置",()=>{
#if GEN345
   h.AutoBreed=makeEgg5;
   h.AdvanceStyle=selectedStyle;h.PermitRestart=()=>ConfirmSeedChange(h.SupportsAutoClock);
#else
   h.AdvanceStyle=advanceStyle;
#endif
   h.Found=t=>tmp.Add(t);h.Enough=f.Allow;
   try{h.Capture(r,steps);}
   catch{
    // Capture rewinds before returning. Let the player correct a failed
    // approach immediately, without leaving the D-pad disabled.
    if((r.Named||r.Surf||r.Rod||r.Scent||r.Kind=="EGG")&&p.Held&&!stopRequested&&h.Sample==null)p.ResumeGame();
    throw;
   }
   if(r.Named&&r.Key!=h.Route.Key){
    f.Flash=h.Route.Ordinary?0:flash;
    string place=h.Route.Place;
    string stage=place.EndsWith("初遇")?"初遇":place.EndsWith("通关后再遇")?"通关后再遇":h.Route.Badge;
    correction="已自动切换到 "+Gen5.Name(h.Route.Species)+" Lv."+h.Sample.P.Level+" · "+stage;
    Report(correction);
   }
   if(h.Wild){
    // One sample is enough. Never search past it while reading a position.
    if(!h.Route.Deep||h.Route.Name.Contains("双遇")==(h.Sample.Other!=null)){
     tmp.Add(h.Sample);if(h.Sample.Other!=null)tmp.Add(h.Sample.Reverse());
    }
    return;
   }
#if GEN345
   if(preferSeeds&&steps==r.InputFor(p.Code)&&h.SupportsAutoClock){
    try{preferred=PreferredPage(h,f);}
    catch(OperationCanceledException){if(!stopRequested||!p.Held)throw;}
   }else
#endif
   h=h.PreferSeed(f,preferSeeds&&steps==r.InputFor(p.Code),tmp,()=>stopRequested);
   h.Found=t=>tmp.Add(t);h.Enough=f.Allow;
   if(!h.Model&&!tmp.Any(f.Allow)){
    if(h.SeedInfo!=null){Report(h.SeedInfo);h.SearchStep=h.SeedInfo.StartsWith("未找到")?"已回退 · ":"原位置 · ";}
    try{h.Explore(f.From,f.To,f.Flash!=0);}
    catch(OperationCanceledException){
     if(!stopRequested||tmp.Count==0||!p.Held)throw;
    }
    catch(IOException e){
     if(tmp.Count==0||!p.Held)throw;
     readWarning=e.Message;Report("已保留完成的试跑。"+readWarning);
    }
   }
  },()=>{
   if(correction!=null){
    SelectFixed(h.Route);
    Pilot.Require(route.Key==h.Route.Key,"请重新选择定点后再读取。");
    script=h.Script;
   }
#if GEN345
   if(h.Wild&&h.Field.LiveMap>=0){
    if(lastFilterMap>=0&&h.Field.LiveMap!=lastFilterMap){ClearTaskFilters();f=Criteria().Copy();}
    lastFilterMap=h.Field.LiveMap;
   }
#endif
   actuals=tmp;ready=true;
   Log("读取  "+(h.WaterMode??route.Name)+"  "+h.Field.Describe()+"\r\n"+h.Sample.Details());
#if GEN345
   if(preferred!=null&&!stopRequested){PresentNearPage(preferred,f.To);return;}
#endif
   WithRows(f,()=>{
   if(stopRequested)Note("已停止，保留 "+tmp.Count+" 条试跑记录，可重新筛选。");
   else if(readWarning!=null)Note(readWarning+" 已保留完成的试跑。",true);
   else if(rows.Count==0)Note("未搜索到");
   else if(h.Wild)Note(WildSummary(f));
   else if(CanContinueWild&&rows.Count>0)Note("已找到匹配目标。选中后开始，或点「继续找下一只」。");
   else if(h.SeedInfo!=null&&rows.Count>0)Note(h.SeedInfo);
   else if(h.RoamList)Note(RoamSummary());
   else if(h.WaterMode!=null)Note("已识别"+h.WaterMode+"　"+message,error);
   else if(correction!=null)Note(correction+(h.Still?" · 仅当前个体":" · 匹配 "+rows.Count.ToString("N0")+" 条"));
   });
  },true);
 }
 void Refilter(){
  if(!ready||busy)return;
  WithRows(Criteria(),()=>{
  if(rows.Count==0){Note("未搜索到");return;}
  if(HasWild){Note(WildSummary(Criteria()));return;}
  if(h.RoamList){Note(RoamSummary());return;}
  Note((h.Model?"已按原读取点重新筛选":"已筛选 "+actuals.Count+" 条试跑记录")+"  ·  "+rows.Count.ToString("N0")+" 条匹配");
  });
 }
 bool ConfirmBox(int count){
  using(var d=Popup("黑白 · 礼物盒推进",472,218)){
   d.Name="boxConfirmation";
   Caption(d,"需要在工作副本中保存 "+count.ToString("N0")+" 次",20,12,430,36,true).Font=Skin.Font(12,true);
   Caption(d,"程序会按键打开游戏菜单并保存，每次核对乱数。原存档保持不变。推进较多时可能需要数小时，可随时停止。命中后可在地图上点「一键导出」。",20,53,432,92).ForeColor=Skin.Muted;
   var no=B(d,"取消",202,163,104,()=>d.DialogResult=DialogResult.Cancel,38);
   var yes=B(d,"确认开始",321,163,131,()=>d.DialogResult=DialogResult.Yes,38,Skin.Blue);
   no.Name="cancelBox";yes.Name="confirmBox";d.CancelButton=no;d.AcceptButton=no;d.ActiveControl=no;
   return d.ShowDialog(this)==DialogResult.Yes;
  }
 }
 void Execute(){
  if(!ready||busy||!p.Held)return;
  var t=Selected();if(t==null)return;
#if GEN345
  if(h.EggMode){ExecuteEgg5(t);return;}
  if(nearPage!=null&&nearPage.Choices.ContainsKey(t)){ExecuteNearSelection(t);return;}
#endif
  if(HasWild){
   var current=Criteria().Copy();bool sameRange=CurrentWildRange(current);
#if GEN345
   if(nearPage!=null)current.To=nearPage.Rule.To;
#endif
   if(!sameRange||!current.Allow(t)){Refilter();Note("筛选条件已改变，请重新选择目标。");return;}
  }
  bool box=h.BoxMode&&t.Advance>0;if(box&&!ConfirmBox(t.Advance))return;
  Target got=null;Log("选定  "+route.Name+"  "+t.Details());
  Work(t.WildPlan?"正在刷取"+Gen5.Name(t.P.Species):"正在刷取选中目标",()=>got=h.Execute(t,box),()=>CompletedTarget(got),true);
 }
 void CompletedTarget(Target got){
   Log("命中  "+route.Name+"  "+got.Details());p.ExportSpecies=got.P==null?0:got.P.Species;
   if(got.P!=null&&got.Shiny>=0&&got.Shiny<8){
    try{
     string backupPath="";
     // P1-6: Capture real emulator savestate (.ds2 via QUICK), never plain .sav battery!
     string snapFile=p.PathIn(@"StateSlots\game.ds2");
     if(p.Live){
      try{p.Call("QUICK");}catch(Exception){}
     }
     if(!File.Exists(snapFile)&&File.Exists(p.PathIn(@"StateSlots\game.ds5")))snapFile=p.PathIn(@"StateSlots\game.ds5");
     if(File.Exists(snapFile))
      backupPath=ShinyArchive.SaveOfficialBackup("G5_"+Code,Path.GetExtension(snapFile),File.ReadAllBytes(snapFile),got.P.Pid.ToString("X8"));
     Bitmap shot=null;
     try{if(ds!=null&&ds.Width>0&&ds.Height>0){shot=new Bitmap(ds.Width,ds.Height);ds.DrawToBitmap(shot,new Rectangle(0,0,ds.Width,ds.Height));}}catch(Exception){}
     using(shot){
      ShinyArchive.RecordShinyHit(5,"G5_"+Code,Pilot.VersionName(Code),got.P.Species,Gen5.Name(got.P.Species),
       Gen5.Natures[got.P.Nature],string.Join("/",got.P.IV),got.P.Pid,0,got.Flash,shot,backupPath);
     }
    }catch(Exception){}
   }
#if GEN345
   nearPage=null;moreWild=false;ready=false;expanded=false;actuals.Clear();
#else
   Clear();
#endif
   string head=got.P==null?"ID "+(got.Id&65535)+" / "+(got.Id>>16):got.Flash+" "+Gen5.Name(got.P.Species)+" · PID "+got.P.Pid.ToString("X8")+" · XOR "+got.Shiny;
   if(route.Kind=="GGEGG")head+="（按当前训练家孵化）";
   string next=got.Kind=="ROAM"?"捕获后回到地图，点「一键导出」。":"回到地图后可点「一键导出」。";
   Note("已命中 "+head+"。"+next);resultNote="已核对  "+head+"。"+next;ds.Focus();System.Media.SystemSounds.Exclamation.Play();
 }
 [STAThread] static void Main(){
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  using(var w=new Window())Application.Run(w);
 }
}




