using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using System.Collections.Generic;

[assembly:System.Reflection.AssemblyVersion("1.0.15.5")]
[assembly:System.Reflection.AssemblyFileVersion("1.0.15.5")]
[assembly:System.Reflection.AssemblyProduct("Shiny Pilot")]
[assembly:System.Reflection.AssemblyInformationalVersion("0.0.1")]
partial class Window:Form {
 volatile Pilot p=new Pilot();
 volatile Pilot recoveryView;
 Label rom,save,state,foot,tip;
 RichTextBox log;
 Button pick,import,launch,capture,restore,manual,self,export;
 Button filter,hit,stop;
 ListView table;
 TextBox range;
 ComboBox nature;
 CheckBox shiny;
 HuntPosition position;
 readonly string[] tabNames={"野生刷闪","定点刷闪","孵蛋刷闪","表里 ID"};
 readonly Button[] tabs=new Button[4];
 int page=0;
 ComboBox choice,ivCount;
 Label choiceTitle,natureLabel,rangeLabel;
 TextBox tidBox,sidBox;
 Label tidLabel,sidLabel;
 Kind Mode {get{
  if(page==0)return choice.SelectedIndex>=2?(Kind)((int)Kind.OldRod+choice.SelectedIndex-2):choice.SelectedIndex==1?Kind.Surf:Kind.Grass;
  if(page==2)return Kind.Egg;
  if(page==3)return Kind.Id;
  if(special!=null&&special.SelectedIndex>0)return special.SelectedIndex==1?Kind.Delivery:Kind.Roamer;
  return SelectedEncounter.Mode;
 }}
 CancellationTokenSource cancel;
 bool busy,live;
 string Hint(){
  if(page==1&&Mode==Kind.Delivery)return "在友好商店面朝配送员，留一个空位。最多试领 8 次。部分配信可预约读档筛选个体值。";
  if(page==1&&Mode==Kind.Roamer){
   if(special.SelectedIndex==2)return p.Game.Johto?
    "烧焦塔地下一层会同时放出雷公和炎帝。请在剧情触发前选择「游走 · 雷公」或「游走 · 炎帝」，再读取当前位置。":
    p.Game.DP?"在心齐湖洞窟面朝艾姆利多，或在满月岛面朝克雷色利亚。先选对应目标，再读取当前位置。":
    "请在首次放出前按站位图准备。三圣鸟会同时放出，请先指定要核验的一只。";
   return StaticEncounter.GuideFor(p.Game).First(x=>x.Mode==Kind.Roamer&&x.Species==ReleaseList.For(p.Game)[special.SelectedIndex-3]).Steps(false);
  }
  if(page==1)return SelectedEncounter.Hint(en);
  if(p.Game.DP&&page==2)return "在随意镇培育屋爷爷正下方面朝上，队伍留出空位。预约生蛋请先保存，打开游戏后直接读取。";
  if(p.Game.Johto&&page==2)return "请在 34 号道路培育屋外读取。有蛋时面朝爷爷，生蛋时自动选择电话联系人，也可在选项中指定。";
  if(p.Game.Johto&&page==3)return "完成取名，在博士最后一句对话前读取。";
  switch(Mode){
   case Kind.OldRod:case Kind.GoodRod:case Kind.SuperRod:return "面朝水面，将所选钓竿登记到 Y 键（心金和魂银第一栏），关闭菜单后读取。工具会试钓、回退并核验种类。";
   case Kind.Grass:case Kind.Surf:
#if GEN345
    if(FieldGrass)return "站在普通草丛中，关闭菜单，确认喷雾效果已结束。工具会原地转身遇敌。";
#endif
    if(p.Game.AutoScentMenu)return "队首仅带「甜甜香气」这一个场外招式。刚从站位存档进入可直接读取。移动后请先把光标停在甜甜香气上。";
    return T("队首仅带「甜甜香气」这一个场外招式。光标停在招式上，不要按 A，再点「读取当前位置」。","Leave the cursor on Sweet Scent, the lead’s only field move. Do not press A.");
   case Kind.Egg:return T("在随意镇培育屋外按图站好，点击「读取当前位置」，工具会自动判断是否已有蛋。","Stand outside Solaceon Day Care as shown in the guide, then read the position.");
   case Kind.Id:return T("新游戏取名后，等到电视画面出现白字就停手，再读取。","Stop on the white text on the TV, then read the position.");
   default:return T("在 201 号道路面朝公文包，不要按 A，点击「读取当前位置」。","Face the unopened briefcase on Route 201. Read the position without pressing A.");
  }
 }
 void RefreshTargets(){
  if(position==null)return;
  if(position.TimedLab||position.Game.Johto&&position.Mode==Kind.Generate||advanceChoice==2||position.HasMissedRows||position.OpeningAdvance>1||position.HasTurnGaps||position.TowerEntei||position.StillLab){
   foreach(var t in matches){
    if(t.Advance<position.Offset||t.IsId)continue;
    t.Blocked=UnavailableReason(position,t);
   }
  }else foreach(var t in matches)if(t.Advance>=position.Offset)t.Blocked=null;
  table.Invalidate();Sync();
 }
 string UnavailableReason(HuntPosition anchor,StarterTarget t){
#if GEN345
  if(t.Scheduled)return anchor.CaseBlock(t)??anchor.BookingBlock(t,advanceChoice==1);
#else
  if(t.Scheduled)return anchor.BookingBlock(t,advanceChoice==1);
#endif
  string gap=anchor.MissedRow(t,advanceChoice==1,phoneRow)??anchor.WalkBlock(t.Advance,advanceChoice==1,phoneRow);
  if(gap!=null)return gap;
  if(advanceChoice==2&&t.Advance>anchor.Offset&&!anchor.HasBirds&&(anchor.Battle||anchor.Mode==Kind.Gift||anchor.Mode==Kind.Roamer||anchor.Mode==Kind.Egg&&anchor.Game.Jp&&anchor.Game.Johto))return anchor.MissingBirds;
  return null;
 }
 string completedHint;
 volatile bool wildNoticePending;
 int wildEpoch;
 string wildNotice;
 void PresentOtherWild(HuntPosition anchor,StarterTarget selected){
  ++wildEpoch;wildNoticePending=false;
  RestoreRangerMode();position=null;localPool=null;table.MultiSelect=false;
  completedHint=null;nextAuto=DateTime.MaxValue;
  padBits=0;lastMask=-1;lastX=lastY=-1;
  var seen=anchor.OtherWild;
  string state=!p.Live?"模拟器已退出，无法保留战斗。":anchor.WildManual?
   "战斗已保留，请手动操作。":"未确认按键已释放，请检查游戏窗口。";
  wildNotice=seen==null?"任务中断，未确认战斗结果和手动控制。请检查游戏窗口。":
   (anchor.WildExact?"任务中断，所选闪光数据相符，未登记自动命中。":"原目标未命中。遇到闪光")+
   seen.Name+"（"+seen.Pid.ToString("X8")+"）。"+state;
  Note(wildNotice+" 原选"+selected.Name+"（"+selected.Pid.ToString("X8")+"）。");
  if(p.Live&&!closingSession)ShowGameIfNeeded();
 }
 bool quietStatus;
 void RestoreRangerMode(){
  if(!beforeRanger.HasValue)return;
  if(ActiveShine==ShineMode.All)SetShineMode(beforeRanger.Value);
  beforeRanger=null;
 }
 void ResetValues(){RestoreRangerMode();completedHint=null;position=null;SetResults(null);table.MultiSelect=false;}
 bool error;
 void Note(string s,bool err=false){
  foot.Tag=null;foot.Cursor=Cursors.Default;
  bool follow=log.TextLength==0||log.GetCharIndexFromPosition(new Point(1,Math.Max(0,log.Height-1)))>=log.TextLength-2||log.GetPositionFromCharIndex(log.TextLength-1).Y<log.Height;
  log.SelectionStart=log.TextLength;log.SelectionLength=0;
  log.SelectionColor=err?Skin.Error:s.Contains("一致")||s.Contains("通过。")||s.Contains("matched")?Skin.Green:Skin.C(0x2b2f45);
  log.AppendText(s+"\n");if(follow)log.ScrollToCaret();
  error=err;foot.Text=s;
  quietStatus=!err&&(s.StartsWith("存档校验通过")&&p.Rom!=null||s=="已进入游戏。"||s=="已暂停，等待选择目标。");
  if(!busy)foot.Visible=dot.Visible=!quietStatus;
  foot.ForeColor=err?Skin.Error:Skin.Ink;tips.SetToolTip(foot,s);
  if(err)Journal.Event("失败",s.Contains("\\")?"文件操作失败":s);
 }
 void Sync(){
  RefreshSound45(false);
  if(Disposing||IsDisposed||!layoutReady)return;
  if(!busy&&running.Visible){running.Visible=false;Arrange();}
  bool on=p.Live;
  if(live&&!on){wildNotice=null;p.Detach();p.Held=false;live=false;if(preview)SetPreview(false);ResetValues();SetAvailable(false);Note(T("游戏已关闭。可点击「一键导出」保存副本。","Game closed. Use Quick export to save a copy."));}
  live=on;self.Enabled=!busy&&!on;pick.Enabled=self.Enabled&&!LocalGame.Packaged;import.Enabled=page!=3&&!busy&&!on;
  launch.Enabled=!busy&&!on&&!NeedsVersion;capture.Enabled=!busy;manual.Enabled=!busy&&on;
  restore.Enabled=!busy&&on&&p.Dir!=null&&File.Exists(p.PathIn("position.txt"));
  hit.Enabled=!busy&&on&&position!=null&&(table.SelectedIndices.Count==1||position.Mode==Kind.Generate&&table.SelectedIndices.Count>1)&&table.SelectedIndices.Cast<int>().All(i=>matches[i].Unavailable==null);
  if(RetryScent())hit.Enabled=true;
  stop.Enabled=busy?cancel!=null&&!cancel.IsCancellationRequested:on&&p.Held;
  filter.Enabled=!busy&&on&&position!=null;
  refresh.Enabled=page==3?filter.Enabled:capture.Enabled;
  table.Enabled=heading.Enabled=!busy;foreach(var tab in tabs)tab.Enabled=!busy;
  range.Enabled=nature.Enabled=gender.Enabled=species.Enabled=ability.Enabled=shiny.Enabled=choice.Enabled=!busy;
  tidBox.Enabled=anySid.Enabled=!busy&&!manaphyFilter.HasValue;
  sidBox.Enabled=tidBox.Enabled&&!anySid.Checked;
  manaphyButton.Enabled=!busy;
  manaphyButton.Text=manaphyFilter.HasValue?"玛纳霏 · 已启用":"玛纳霏 · 读取存档";
  manaphyButton.ForeColor=manaphyFilter.HasValue?Color.White:Skin.Blue;
  manaphyButton.BackColor=manaphyFilter.HasValue?Skin.Blue:Color.White;
  rodChoice.Enabled=land.Enabled=water.Enabled=options.Enabled=language.Enabled=guide.Enabled=!busy;
#if GEN345
  walkButton.Enabled=!busy;
#endif
  region.Enabled=game.Enabled=!busy&&!on;
  ivCount.Enabled=clearIV.Enabled=!busy&&(position==null||position.Mode!=Kind.Generate);
  for(int i=0;i<6;i++)rules[i].Enabled=values[i].Enabled=ivCount.Enabled;
  export.Enabled=!busy&&p.CanExport;
  save.Text=(on?p.NewTrainer:page==3)?T("独立新游戏","Separate new game"):p.Save==null?T("未导入存档","No save imported"):Path.GetFileName(p.Save);
  rom.Text=p.Rom==null?T("未选择游戏","No game selected"):Path.GetFileName(p.Rom);
  dot.ForeColor=busy?Skin.Orange:error?Skin.Error:Skin.Green;
  SyncDesk();if(page==3){UpdateId();return;}
  string current=position==null?T("待读取","Not read"):position.Wild?position.Label:DisplayDex.Name(position.Species,en)+(page==2?T("的蛋"," Egg"):"");
  state.Text=page==1?T("当前目标：","Target: ")+(position!=null&&position.Encounter!=null?position.Encounter.Name(en):special.SelectedIndex>0?(position==null?special.Text:position.Label):choice.Text):T("当前位置：","Location: ")+current;
  PlaceStatus();
  if(!busy){
   var sel=table.SelectedIndices.Count==1?matches[table.SelectedIndices[0]] as StarterTarget:null;
   tip.Text=wildNotice!=null?wildNotice:sel!=null?T("点击「开始刷取」。","Click Start."):
    position!=null&&matches.Count==0?EmptyHint():
    position!=null?T("选中一行后点「开始刷取」。","Select a row and click Start."):
    on?Hint():p.Save!=null?save.Text+"    "+T("请点「打开游戏」。","Open the game to position your player."):
    page==0?T("请在游戏里走到要刷的地方，再点「读取当前位置」，种类与表格会按实时地图刷新。","Go to the encounter area and read your position to update species and predictions."):Hint();
   if(tips.GetToolTip(tip)!=tip.Text)tips.SetToolTip(tip,tip.Text);
  }
 }
 void Run(string label,Func<string> f,Action<string> ok){
  if(busy||closingSession)return;
  bool autoPreview=compact&&!split&&!preview&&p.Live&&position!=null;
  if(autoPreview)SetPreview(true);
  busy=true;completedHint=null;retries=0;localCastRetry=false;runCaption=progressLine=label;began=DateTime.Now;Journal.Event("任务",label);tip.Text=label;Note(label+"…");Sync();
  if(AutoScroll&&stop.Visible)ScrollControlIntoView(stop);
  Task.Run(()=>{
   try{return f();}
   catch{if(p.Held)p.ResumeGame();throw;}
  }).ContinueWith(done=>BeginInvoke(new Action(()=>{
#if GEN345
   finishingAction=true;
#endif
   try{string result=done.GetAwaiter().GetResult();if(!closingSession||wildNoticePending)ok(result);}
   catch(OperationCanceledException){ResetValues();Note("已停止，保留当前游戏位置。");}
   catch(Exception ex){
    Journal.Failure("操作异常",ex);
    string note=Journal.Notice(ex);
    ResetValues();Note(note,true);
    if(!closingSession&&!hiddenEmulator)MessageBox.Show(this,note,"操作提示",MessageBoxButtons.OK,MessageBoxIcon.Information);
   }
   finally{
#if GEN345
    finishingAction=false;
#endif
    tips.SetToolTip(tip,"");if(page==3)elapsed=(DateTime.Now-began).ToString(@"mm\:ss");busy=false;if(cancel!=null){cancel.Dispose();cancel=null;}if(autoPreview&&position!=null)SetPreview(false);Sync();
    // The busy screen hides the virtual list. Restore its viewport too.
    if(p.Held&&position!=null&&table.Visible&&table.SelectedIndices.Count==1&&table.SelectedIndices[0]<table.VirtualListSize)
     table.EnsureVisible(table.SelectedIndices[0]);
    if(p.Live&&!p.Held&&ds.Visible)ds.Focus();
   }
  })),TaskScheduler.Default);
 }
 void Choose(bool game){
  var file=PickFile(game,null);
  if(file!=null)ImportFile(game,file);
 }
 string PickFile(bool game,Game4 expected){
  using(var d=new OpenFileDialog{Filter=game?"第四世代 (*.nds)|*.nds":"游戏存档 (*.sav, *.dsv)|*.sav;*.dsv|原始存档 (*.sav)|*.sav|DeSmuME 存档 (*.dsv)|*.dsv",RestoreDirectory=true,
    Title=expected!=null?"选择"+expected.Label(en)+"游戏文件 (.nds)，选好后自动打开":
     game?T("选择第四世代游戏文件 (.nds)，下次自动打开","Choose a Gen 4 ROM (.nds) to remember"):T("导入存档并打开游戏 (.sav / .dsv)","Import save and play (.sav / .dsv)") }){
   return d.ShowDialog(this)==DialogResult.OK?d.FileName:null;
  }
 }
 void RememberGame(){
  if(!LocalGame.Remember(p.Rom,p.Game))
   Note(T("本次可正常打开，但未能保存游戏路径。","Game available, but the path could not be saved."),true);
 }
 void LocateGame(){if(PrepareBundledInWorker){p.Rom=null;return;}
  var prior=p.Rom;
  p.Rom=LocalGame.Find(prior,p.Save,Path.GetDirectoryName(typeof(Window).Assembly.Location),
   Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),p.Game);
  if(p.Rom!=null&&p.Rom!=prior)Note(T("已自动识别 ","Detected ")+p.Game.Label(en)+"  "+Path.GetFileName(p.Rom));
 }
 Save4 imported;
 bool choosePair;
 bool MissingGame {get{return LocalGame.Packaged&&!LocalGame.Contains(p.Game);}}
 string MissingGameText {get{return "当前安装包未内置"+p.Game.RegionTitle+"《"+p.Game.Title+"》。";}}
 void SelectGame(Game4 selected,string path,bool manual){
  if(manual)choosePair=false;
  if(p.Game!=selected||path!=null){
   if(imported!=null&&!imported.Accepts(selected)){
    p.Save=null;imported=null;
    Note("切换到不同游戏后已取消原存档关联，原文件保留。");
   }
   p.Game=selected;SetSpecial();phoneRow=0;p.Rom=path;p.Dir=null;choices[1]=0;
   ResetValues();Labels();Arrange();Sync();
  }
  FillGames();
  if(NeedsVersion){
   p.Rom=null;Note("请在右上角选定游戏版本，选好后自动打开。",true);Sync();return;
  }
  if(path==null)LocateGame();
  if(MissingGame)Note(MissingGameText,true);
  else if(!PrepareBundledInWorker&&p.Rom==null)Note("尚未找到"+selected.Label(false)+"。可在版本菜单末尾选择本地游戏文件。");
  Sync();
 }
 void ImportFile(bool game,string file){
  if(busy||p.Live||closingSession||(!game&&page==3))return;
  bool play=!game||NeedsVersion;
  if(game)LoadRom(file,null);
  else LoadSave(file);
  if(play&&!NeedsVersion)StartGame(null,true);
 }
 void LoadRom(string file,Game4 expected){
   int rev;var title=Game4.Read(file,out rev);
   if(LocalGame.Packaged){
    Pilot.Require(LocalGame.Contains(title),"当前安装包未内置"+title.Label(false)+"。");
    if(expected!=null)Pilot.Require(expected==title,"游戏版本不匹配。");
    if(NeedsVersion)Pilot.Require(imported.Accepts(title),"游戏与存档不符，已保留存档。");
    SelectGame(title,null,true);
    return;
   }
   if(expected!=null)Pilot.Require(title==expected,"游戏文件不匹配。请选"+expected.Label(en)+"，已保留导入的存档。");
   if(NeedsVersion)Pilot.Require(imported.Accepts(title),"所选游戏与存档不符。请选"+string.Join("或",imported.Choices.Select(g=>g.Title))+"，已保留存档。");
   SelectGame(title,file,true);
   Note("已识别 "+title.Label(en)+"  "+title.Code+"，修订号 "+rev+"。");
   RememberGame();
   SetAvailable(false);Sync();
 }
 void LoadSave(string file){
   imported=Save4.Identify(Pilot.ReadUserSave(file));p.Save=file;Journal.Remember(file);p.Dir=null;
#if GEN345
   ClearTaskFilters();
#endif
   choosePair=imported.Choices.Select(g=>g.Version).Distinct().Count()>1;
   if(choosePair){
    p.Rom=null;FillGames();
    Note("该存档可匹配 "+string.Join(" / ",imported.Choices.Select(g=>g.Title).Distinct())+"。请在右上角选定版本，选好后自动打开。",true);
   }else{
    SelectGame(imported.Accepts(p.Game)?p.Game:imported.Choices[0].InRegion(p.Game.Jp),null,false);
    if(MissingGame)return;
    Note("存档校验通过，当前版本为"+p.Game.Label(false)+(!PrepareBundledInWorker&&p.Rom==null?"，请选择对应的 .nds。":"，打开游戏时将备份原件。"));
   }
   ResetValues();SetAvailable(false);Sync();
 }
 void OpenGame(){StartGame(null);}
 void StartGame(string working,bool located=false){
  if(!p.Live&&p.ParkedWild!=null){
   if(ConfirmClose(false,false))CloseSession(false,()=>StartGame(working,located));
   return;
  }
  if(busy||p.Live||closingSession)return;
  Pilot.Require(!choosePair||Mode==Kind.Id,"请先在右上角明确选择与存档对应的游戏版本。");
  bool fresh=Mode==Kind.Id;
  if(!fresh)Pilot.Require(p.Save!=null,"请先导入 .sav 存档。");
  if(MissingGame){Note(MissingGameText,true);return;}
  if(!located)LocateGame();
  if(p.Rom==null&&!PrepareBundledInWorker){
   if(LocalGame.Packaged){Note("内置游戏未能载入，请检查安装包。",true);return;}
   Note("未找到"+p.Game.Label(false)+"，请选择对应的 .nds 文件。");
   var file=PickFile(true,fresh?null:p.Game);
   if(file==null)return;
   LoadRom(file,fresh?null:p.Game);
  }
  if(fresh){lastId="";elapsed="";}
  showOnTool=false;hideAtGame=false;
  p.NewTrainer=fresh;p.Isolated=true;nextAuto=DateTime.Now.AddMinutes(2);
  wildNotice=null;
  cancel=new CancellationTokenSource();
  var token=cancel.Token;
  Run("正在打开游戏并跳过开场动画",()=>{
   p.RestoreBattery=working;
   try{if(PrepareBundledInWorker)LoadBundledInWorker();p.Start(true);}finally{p.RestoreBattery=null;}
   p.ConnectDisplay();
   p.SkipIntro(token,()=>BeginInvoke(new Action(()=>{
    if(busy)tip.Text=fresh?"正在进入新游戏…":"正在读取游戏存档…";
   })));
 #if GEN345
  if(fresh&&AutoNameReady){
#else
  if(fresh&&autoNames&&IntroNames.Supported(p.Game)){
#endif
    new IntroNames(p,token).Enter(heroName,friendName,heroGirl);
    return "取名和剧情已完成。请点击「读取当前位置」开始搜索表里 ID。";
   }
   if(fresh&&p.Game.Johto)return "已进入新游戏。选择开始冒险并完成取名后，在博士最后一次确认前读取。";
   return fresh?"已进入新游戏。请完成取名，等电视画面出现白字后读取。":"已进入游戏。";
  },x=>{RememberGame();ShowGameIfNeeded();Note(x);});
 }
 internal static string AdvanceText(string detail){
  // Elapsed time and the retry baseline are needed for the ETA only.
  var parsed=System.Text.RegularExpressions.Regex.Match(detail,@"^(\d+)/(\d+) \d+ (FAST|FASTCLOCK|FINE)(?: (\d+))?(?: ~[DRW]\d+,\d+)? (\d+)$");
  int current,goal,start=0;
  long ms;
  var g=parsed.Groups;
  if(!parsed.Success||!int.TryParse(g[1].Value,out current)||!int.TryParse(g[2].Value,out goal)||
     !long.TryParse(g[5].Value,out ms)||goal<current||
     (g[4].Success&&(!int.TryParse(g[4].Value,out start)||start>current)))return "正在推进";
  bool booking=g[3].Value=="FASTCLOCK";
  string phase=g[3].Value=="FINE"?"正在对准目标":booking?"正在读档":start>0?"继续推进":"正在推进";
  string text=phase+"  "+current.ToString("N0")+" / "+goal.ToString("N0");
#if GEN345
  return text;
#else
  if(ms<1000||current==start||current==goal||g[3].Value=="FINE")return text;
  double seconds=Math.Ceiling((goal-current)*(ms/1000.0)/(current-start));
  string eta=seconds<60?seconds+" 秒":seconds<3600?Math.Ceiling(seconds/60)+" 分钟":(seconds/3600).ToString("0.0")+" 小时";
  return text+"   "+(booking?"距读档约 ":"预计还需 ")+eta;
#endif
 }
 string progressLine="";
 bool localCastRetry;
#if GEN345
 bool finishingAction;
#endif
 void ShowProgress(){
#if GEN345
  if(finishingAction)return;
#endif
  if(!busy)return;
  foot.Text=progressLine;
  tips.SetToolTip(foot,progressLine);
  if(page!=3)tip.Text=progressLine;
  DisplayProgress();
 }
 void Progress(string detail){UpdateProgress(detail,"");}
 void UpdateProgress(string detail,string prefix){
  string message;
  if(detail.StartsWith("RETRY "))message="正在重新对准目标";
  else if(detail.EndsWith(" RTC"))message="正在等待目标时间 "+detail.Substring(0,2)+":"+detail.Substring(2,2)+":"+detail.Substring(4,2);
  else if(detail.StartsWith("STEPS "))message="距离生蛋判定约 "+detail.Substring(6)+" 步";
  else if(detail.StartsWith("PHRASE "))message="正在输入第 "+detail.Substring(7)+" 组暗语，共 2 组。";
  else if(detail=="LOADING")message="正在进入游戏";
  else if(detail=="TAKE")message="正在核对结果";
  else if(detail.Contains(" FAST ")||detail.Contains(" FASTCLOCK ")||detail.Contains(" FINE "))message=AdvanceText(detail);
  else if(detail.StartsWith("已从第 "))message=detail;
  else if(detail.StartsWith("正在校准 ID"))message="正在校准表里 ID";
  else if(detail.Contains("重试")||detail.StartsWith("正在回退"))message="正在重新对准目标";
  else if(detail.StartsWith("正在")||detail.StartsWith("已核对"))message=detail;
  else{
   var count=System.Text.RegularExpressions.Regex.Match(detail,@"^\d+/\d+");
   message=count.Success?"正在推进  "+count.Value.Replace("/"," / "):"正在等待目标时机";
  }
  BeginInvoke(new Action(()=>{if(!busy)return;
#if GEN345
   if(finishingAction)return;
#endif
   if(detail.StartsWith("RETRY ")){
    retries++;localCastRetry=detail.EndsWith(" ROD");Journal.Event("重试",detail);
   }
   var fields=detail.Split(' ')[0].Split('/');
   int current,goal;
   if(fields.Length==2&&int.TryParse(fields[0],out current)&&int.TryParse(fields[1],out goal)&&goal>0){
    progress.Value=(int)Math.Min(1000,Math.Max(0,1000L*current/goal));
   }
   string retryText=localCastRetry?"钓鱼校准 "+retries+"/4 · ":"";
   progressLine=prefix+retryText+message;tip.Text=progressLine;tips.SetToolTip(tip,progressLine);ShowProgress();
  }));
 }

 int IdInput(TextBox box){
  int v;if(box.Text.Trim()=="")return -1;
  Pilot.Require(int.TryParse(box.Text.Trim(),out v)&&v>=0&&v<=65535,"表里 ID 请填写 0 到 65535，留空表示任意。");return v;
 }
 int FrameLimit(){
  int max;
  if(Mode==Kind.Delivery&&(position==null||!position.TimedLab)){
   Pilot.Require(int.TryParse(range.Text,out max)&&max>0,"试领次数应大于零。");
   return max;
  }
  Pilot.Require(int.TryParse(range.Text,out max)&&max>=0&&max<int.MaxValue,"最大帧数请输入 0 到 2147483646 的整数。");
  return max+1; // User-facing bounds are inclusive, stream limits are exclusive.
 }
 void Search(bool captureNew){
  if(busy)return;
  if(!p.Live){Note(T(page==3?"请先点击「打开游戏」，按当前版本的提示操作后再读。":"请先点击「打开游戏」，进入游戏后再读取当前位置。","Open the game and position your character before reading."),true);return;}
  int n=FrameLimit();
  Pilot.Require(page==3||n>minFrame,"最大帧数不能小于最小帧数。");
#if GEN345
  if(!EnsureAdvanceChoice())return;
  bool mustUseBird=UsesAdvanceChoice&&advanceChoice==2;
  bool filterOnly=localOnly;
  p.StepGrass=FieldGrass;
#endif
  if(captureNew)RestoreRangerMode();
  bool onlyShiny=shiny.Checked;int natureIndex=nature.SelectedIndex-1,minIv=ivCount.SelectedIndex;
  var anchor=position;var encounter=SelectedEncounter;Kind mode=Mode;int wanted=encounter==null?0:encounter.Species;
  if(mode==Kind.Delivery||mode==Kind.Roamer){encounter=null;wanted=mode==Kind.Roamer&&special.SelectedIndex>=3?ReleaseList.For(p.Game)[special.SelectedIndex-3]:0;}
  bool eggIds=mode==Kind.Id&&manaphyFilter.HasValue;
  int tid=mode==Kind.Id&&!eggIds?IdInput(tidBox):-1,sid=mode==Kind.Id&&!eggIds&&!anySid.Checked?IdInput(sidBox):-1;
  if(mode==Kind.Id)Pilot.Require(p.NewTrainer,"请关闭模拟器后，从「表里 ID」页打开独立新游戏。");
  var include=eggIds?Manaphy.ForEgg(manaphyFilter.Value):Conditions();
  var rangerFilter=captureNew&&onlyShiny&&mode==Kind.Delivery?Conditions(false,true):null;
  bool music=mode==Kind.Grass&&p.Game.Johto&&p.Game.Jp&&radioMusic.Checked;
#if GEN345
  if(p.StepGrass)music=false;
#endif
  int previousSpecies=speciesId,previousAbility=abilityId;
  if(!captureNew)Pilot.Require(anchor!=null,"请先读取当前位置。");
  if(captureNew&&wildNotice!=null){wildNotice=null;nextAuto=DateTime.Now.AddMinutes(2);}
  if(captureNew)ResetValues();
  else SetResults(null);
  cancel=new CancellationTokenSource();var token=cancel.Token;
  List<StarterTarget> found=null;int count=0;
  Run(captureNew?T("正在记录位置并校准","Reading and calibrating position"):T("正在用已记录的位置重新筛选","Filtering saved position"),()=>{
#if GEN345
    if(captureNew)anchor=HuntPosition.Calibrate(p,mode,wanted,token,Progress,encounter,n,music,!mustUseBird,mustUseBird);
    if(captureNew&&anchor.Wild&&anchor.Map>=0){
     Invoke(new Action(()=>{
      if(lastFilterMap>=0&&lastFilterMap!=anchor.Map){
       ClearTaskFilters();natureIndex=-1;minIv=0;include=Conditions();previousSpecies=previousAbility=0;
      }
      lastFilterMap=anchor.Map;
     }));
    }
    if(mustUseBird&&anchor.Mode!=Kind.Generate&&!anchor.HasBirds)
     throw new InvalidOperationException(anchor.PairWithoutCry?"已选「聒噪鸟推进」，但没有录音。请先用「喋喋不休」录音，或改选「读内存推进」。":
       anchor.Team<2?"已选「聒噪鸟推进」。队伍至少需要两只宝可梦，请补齐队伍或改选「读内存推进」。":
       "队伍里没有可用的聒噪鸟。请带上录过音的聒噪鸟，或改选「读内存推进」。");
#else
    if(captureNew)anchor=HuntPosition.Calibrate(p,mode,wanted,token,Progress,encounter,n,music);
#endif
    anchor.Check(p);
    anchor.Natural=advanceChoice==1;
    if(anchor.ManaphyDelivery&&rangerFilter!=null){onlyShiny=false;include=rangerFilter;}
    p.Hold();
#if GEN345
    bool useSeed=preferSeeds&&!filterOnly&&onlyShiny&&!anchor.Id&&!anchor.ManaphyDelivery;
    if(useSeed&&!anchor.ManualSeedStream&&anchor.CanTimeLab)
     useSeed=ConfirmSeedChange(allowSeedClock);
    token.ThrowIfCancellationRequested();
    anchor.SetSeedPreference(useSeed,allowSeedClock,onlyShiny);
#else
    anchor.SetSeedPreference(preferSeeds,allowSeedClock,onlyShiny);
#endif
    var clock=System.Diagnostics.Stopwatch.StartNew();
    found=anchor.SearchWithSeeds(n,onlyShiny,natureIndex,tid,sid,minIv,wanted,token,out count,include,(scanned,batch)=>{
     if(scanned==n||clock.ElapsedMilliseconds<100)return;
     // Keep virtual list reads on the UI thread; publish a snapshot of only the new rows.
     Invoke(new Action(()=>{
      int old=matches.Count;
      for(int i=old;i<batch.Count;i++)matches.Add(batch[i]);
      table.VirtualListSize=matches.Count;
      tip.Text="正在搜索  "+scanned.ToString("N0")+" / "+n.ToString("N0")+" 帧";
      progress.Value=(int)(1000L*scanned/n);progressLine=tip.Text;ShowProgress();
     }));
     clock.Restart();
    },true);
    token.ThrowIfCancellationRequested();return "";
   },r=>{
    if(anchor.ManaphyDelivery&&rangerFilter!=null){beforeRanger=ActiveShine;SetShineMode(ShineMode.All);}
    position=anchor;table.MultiSelect=anchor.Mode==Kind.Generate&&!anchor.TimedLab;SetAvailable(true);
    if(previousSpecies!=speciesId||previousAbility!=abilityId)Note(T("当前位置不支持之前选择的种类或特性。已重置该条件，请重新筛选。","This area has different species or abilities. Unsupported filters were reset. Filter again."));
    SetResults(found);RefreshTargets();
#if GEN345
    localPool=page==0&&speciesId==0?new List<StarterTarget>(found):null;
    if(page==0&&anchor.Wild){
     anchor.ShownWildCap4=n-1;
     string notice4=anchor.FieldLimit4(n-1,anchor.TimedLab);
     if(notice4!=null&&(found.Count==0||!anchor.TimedLab)){Note(notice4);return;}
     if(found.Count==0){Note(anchor.WildEmpty4());return;}
    }
    if(found.Count==0){Note("未搜索到");return;}
#endif

    if(anchor.Id){
     if(eggIds){Note(found.Count==0?"没有匹配此蛋的表里 ID，请增大最大延迟帧数或更换开机时间。":"列表中的每组表里 ID 都能让这颗玛纳霏蛋跨档孵闪。请自行选择一组。");return;}
     if(found.Count==0)Note("没有符合条件的表里 ID。可以扩大最大帧数、调整条件或更换开机时间。");
     else Note(anchor.FrameClock?"按游戏内时间生成表里 ID。选中目标后开始，暂停期间预约不会过期。":"请尽快选择目标并开始。超过预约时间后请重新筛选。");
     return;
    }
    if(anchor.Mode==Kind.Generate)Note(T("当前无蛋。命中后面朝爷爷重新读取，选择领取个体值。","No egg yet. After generation, face the Day-Care Man and read again to choose IVs."));
    if(anchor.Mode==Kind.Egg&&onlyShiny&&found.Count==0){Note(EmptyHint());return;}
    if(position.Mode==Kind.Generate)Note(T("生蛋阶段可筛选性别及特性，个体值在领蛋时确定。","Gender and ability can be filtered now. IVs are determined on pickup."));
    if(anchor.ManaphyDelivery&&(onlyShiny||!anchor.TimedLab)){Note(anchor.RangerHint(onlyShiny));return;}
    if(mode==Kind.Delivery&&!anchor.TimedLab){Note("试领 "+anchor.Deliveries.Count+" 次，符合 "+found.Count+" 个。"+anchor.DeliveryNote);return;}
    if(anchor.SeedNote!=null){Note(anchor.SeedNote);return;}
    if(anchor.PtGrass&&(anchor.TimedLab||found.Count>0)){
     Note(ScentReadNote(anchor,found.Count));return;
    }
    if(anchor.TimedLab){
     if(anchor.BookWithBird)Note("34 号道路预约时，若进图少推进一次，将自动查看聒噪鸟的能力。选择自然推进后请重新筛选。");
     else if(anchor.Rod&&anchor.Map==38&&anchor.Game.Jp&&anchor.Game.Johto&&advanceChoice!=1)Note("如需补一次进图消耗，可在队伍中带一只已录音的聒噪鸟，在岸边保存后重新打开游戏。");
     if(anchor.FrameClock){
      Note(found.Count==0?"指定游戏时间没有符合条件的目标。可放宽筛选或更换启动时刻。":"自定时钟按模拟帧运行。选择目标后将重新读取启动存档。");return;
     }
     Note(found.Count==0?(n<=anchor.LabDelay+64?"最大帧数过小，当前读档延迟至少需要 "+(anchor.LabDelay+64)+" 帧。":"这一分钟没有匹配结果。可重新筛选时间或放宽条件。"):"开始后会重新读档。");return;
    }
    if(found.Count==0&&!anchor.StillLab){Note("暂无匹配目标，可重新筛选或恢复手动。");return;}
    if(anchor.CanTimeLab&&!anchor.StillLab){
     Note("已暂停，等待选择目标。");return;
    }
    if(anchor.StillLab&&anchor.StageGift){
     Note(anchor.CanTimeLab?"在「はい／いいえ」时不会自然推进。点「一键反查」从原存档重走到本法阵。":"请在对应法阵正下方一格朝上保存，重新打开游戏，选择场内法阵并读取。");return;
    }
    if(anchor.StillLab){
     Note(anchor.CanTimeLab?"装置前无自然推进。点击「预约读档」可选择其他结果。":"可直接领取第 "+anchor.Offset+" 帧的"+Dex.Name(anchor.Species)+"。预约需先在装置正前方保存，再打开该存档。");return;
    }
    Note(found.Count==0?"没有符合条件的结果。请修改筛选条件，或点「恢复手动」。":"已暂停，等待选择目标。");
   });
 }
 void Hunt(){
  if(busy||!p.Live||position==null||table.SelectedIndices.Count==0)return;
  var selectedRows=table.SelectedIndices.Cast<int>().Select(i=>matches[i]).OrderBy(v=>v.Advance).ToArray();
  bool batch=position.Mode==Kind.Generate&&collectEgg.Checked;
  if(batch&&bookedEggs!=null){
   Pilot.Require(selectedRows.Length==1&&HasPlan(selectedRows[0]),"已选其他预约。请选回原首颗，或先取消自动领蛋以清空原计划。");
   selectedRows=bookedEggs.ToArray();
  }
  var pickupFilter=batch?IvFilter():null;
  bool hatch=false; // Unified Spec 5.6: Never auto-hatch silently; prompt ONLY after target egg is received & verified.
  Pilot.Require(selectedRows.Length==1||batch,"多选时请勾选「按个体值范围自动领蛋」。");
  Pilot.Require(!batch||selectedRows.Length<=6-position.Team,"所选蛋的数量超过队伍空位。");
  int max=FrameLimit();
  string profile=Profile();
  var selected=(StarterTarget)matches[table.SelectedIndices[0]];var anchor=position;
  anchor.Natural=advanceChoice==1;
  anchor.PhoneRow=anchor.SupportsPhone?phoneRow:0;
  if(batch)anchor.CheckEggQueue(selectedRows,max,CancellationToken.None,false);
  cancel=new CancellationTokenSource();var token=cancel.Token;
  Run(en?"Hunting selected target":"正在刷取选中的"+selected.Name,()=>{
   p.ResumeGame();
   bool recorded=false;
   if(batch){QueueEggs(anchor,selectedRows,hatch,max,profile,token,pickupFilter);return "";}
   try{
     try{p=anchor.HitSelected(p,selected,token,Progress,copy=>recoveryView=copy);}
     finally{recoveryView=null;}
     if(anchor.HasWildHandoff){
      p.ExportSpecies=anchor.OtherWild==null?0:anchor.OtherWild.Species;
      wildNoticePending=true;
      return "";
     }
     p.ExportSpecies=anchor.Id?0:anchor.Received.Species;
     if(hatch&&anchor.Received.Egg){
      Journal.Save(p,anchor,selected,profile,retries,DateTime.Now-began);
      recorded=true;
      p.Hatch(anchor.Received,anchor.Team,token,Progress);
      if(p.Call("AUTO_SAVE")=="SAVED")Journal.Save(p,null,null,profile,0,TimeSpan.Zero);
     }
     return "";
   }catch(Exception ex){
    if(!recorded)Journal.Incomplete(p,anchor,selected,profile,retries,DateTime.Now-began,ex);
#if GEN345
    if(p.Live&&anchor.RecordSkippedCase(selected,ex)){
     token.ThrowIfCancellationRequested();
     anchor.VerifyReturn(p);
     p.Hold();return anchor.CaseBlock(selected);
    }
#endif
    if(p.Live&&selected.Scheduled&&!recorded&&anchor.Received==null&&anchor.AutoSeedList&&
       (ex is InvalidDataException||ex is ClockMissException||ex is NoCatchException||ex is RodOvershotException)){
     token.ThrowIfCancellationRequested();
     anchor.VerifyReturn(p);
     p.Hold();
     // A user already picked a concrete PID. Only the pre-selection
     // search may fall back to a different stream.
     return ex.Message+" 已回到读取点，保留所选目标。";
    }
    bool phoneMiss=ex is PhoneAdvanceException&&anchor.Mode==Kind.Generate&&!selected.Scheduled;
    if(p.Live&&(phoneMiss||(ex is RodOvershotException||ex is MissedRowException)&&selected.Blocked!=null)){
     token.ThrowIfCancellationRequested();
     anchor.VerifyReturn(p);
     p.Hold();return ex.Message;
    }
    throw;
   }
  },r=>{
   if(!batch&&anchor.HasWildHandoff){PresentOtherWild(anchor,selected);return;}
   if(!string.IsNullOrEmpty(r)){RefreshTargets();Note(r,true);return;}
   if(batch){
    ResetValues();SetAvailable(false);
    Note("已核验 "+selectedRows.Length+" 颗蛋，已恢复手动操作。");
    if(!hiddenEmulator)MessageBox.Show(this,"已完成 "+selectedRows.Length+" 颗目标蛋。每颗的对照数据已保存到历史记录。","目标队列完成");return;
   }
   try{
    if(!hatch||!anchor.Received.Egg)Journal.Save(p,anchor,selected,Profile(),retries,DateTime.Now-began);
    Journal.Event("已核验",p.Game.Code+" "+anchor.Mode);
    if(!anchor.Id&&anchor.Received!=null&&anchor.Received.Shiny){
     string backupPath="";
     try{
      // P1-6: Use real emulator savestate (.ds8/.ds9/.ds5), never plain .sav battery!
      string snapFile=null;
      foreach(string cand in new[]{p.PathIn(@"StateSlots\game.ds8"),p.PathIn(@"StateSlots\game.ds9"),p.PathIn(@"StateSlots\game.ds5")}){
       if(File.Exists(cand)){snapFile=cand;break;}
      }
      if(snapFile==null&&p.Live){
       try{if(p.Call("EXPORT_SAVE")=="SAVED"&&File.Exists(p.PathIn(@"StateSlots\game.ds5")))snapFile=p.PathIn(@"StateSlots\game.ds5");}catch(Exception){}
      }
      byte[] snapBytes=snapFile!=null&&File.Exists(snapFile)?File.ReadAllBytes(snapFile):null;
      if(snapBytes!=null)backupPath=ShinyArchive.SaveOfficialBackup("G4_"+p.Game.Code,Path.GetExtension(snapFile),snapBytes,anchor.Received.Pid.ToString("X8"));
      Bitmap shot=null;
      try{if(ds!=null&&ds.Width>0&&ds.Height>0){shot=new Bitmap(ds.Width,ds.Height);ds.DrawToBitmap(shot,new Rectangle(0,0,ds.Width,ds.Height));}}catch(Exception){}
      using(shot){
       ShinyArchive.RecordShinyHit(4,"G4_"+p.Game.Code,p.Game.Label(false),anchor.Received.Species,anchor.Received.Name,
        anchor.Received.Nature,anchor.Received.Stats,anchor.Received.Pid,0,anchor.Received.ShineName,shot,backupPath);
      }
     }catch(Exception){}
    }
   }catch(Exception ex){anchor.ProofError=ex.Message;}
   // Unified Spec 5.6: Prompt immediately after formally receiving & verifying a target egg.
   if(!anchor.Id&&anchor.Received!=null&&anchor.Received.Egg&&!hiddenEmulator&&p.Live){
    if(MessageBox.Show(this,"已正式领到并核实目标蛋！\r\n是否立即一键孵化？","一键孵化",
      MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes){
     var recEgg=anchor.Received;int eggTeam=anchor.Team;
     cancel=new CancellationTokenSource();var hTok=cancel.Token;
     Run("正在一键孵化目标蛋",()=>{
      p.ResumeGame();
      p.Hatch(recEgg,eggTeam,hTok,Progress);
      return "";
     },hr=>{Note(string.IsNullOrEmpty(hr)?"已完成目标蛋孵化，请手动保存进度。":hr);});
    }
   }
   if(anchor.Id)lastId=selected.Tid.ToString("D5")+" / "+selected.Sid.ToString("D5");
#if GEN345
   RestoreRangerMode();position=null;localPool=null;table.MultiSelect=false;
#else
   ResetValues();SetAvailable(false);
#endif
   Note(en?(anchor.Mode==Kind.Generate?"Egg PID verified. Read again facing the Day-Care Man.":(anchor.Id?"Trainer IDs matched.":"PID, shiny status and IVs matched.")+" Manual control restored."):anchor.Mode==Kind.Generate?"已核对待领蛋的 PID，请面朝爷爷再次读取，选择领蛋时机。":
    (anchor.Id?"表里 ID 一致。":(selected.Shiny?selected.ShineName:"")+selected.Name+"的 PID 和六项个体值一致。")+"已恢复手动操作。");
   string summary=MatchSummary(anchor,selected);
   completedHint=summary.Substring(summary.LastIndexOf('\n')+1);
   DisplayProgress();
   if(anchor.Mode==Kind.Delivery&&anchor.Received!=null&&anchor.Received.ManaphyEgg){
    receivedManaphy=anchor.Received.Pid;
    if(manaphyFilter!=receivedManaphy)RestoreManualIds();
    if(!hiddenEmulator)using(var d=ManaphyDialog(null,receivedManaphy,true))d.ShowDialog(this);
   }else if(!hiddenEmulator)MessageBox.Show(this,summary,"命中成功");
   if(anchor.ProofError!=null)Note("核对已通过，但证据未完整保存。"+anchor.ProofError,true);
   else{Note(T("核对记录已保存到 ","Verification record saved to ")+anchor.Proof);foot.Text="核对通过";quietStatus=!compact;}
  });
 }
 static string MatchSummary(HuntPosition anchor,StarterTarget target){
  if(anchor.Id)return "表 ID  "+target.Tid.ToString("D5")+"     里 ID  "+target.Sid.ToString("D5")+"\n\n核对通过，可以继续游戏。";
  if(anchor.Mode==Kind.Generate)return target.ShineMark+target.ShineName+"    待领的蛋已核对。请面朝爷爷，再次读取当前位置。";
  var result=anchor.Received??target;
  if(anchor.Mode==Kind.Delivery&&result.ManaphyEgg)return "已核对玛纳霏蛋。请先保存，交换后再孵化。";
  string outcome=(result.Shiny?result.ShineMark+result.ShineName+"  ":"")+result.Name+"  ·  "+result.Nature;
  string next=anchor.Mode==Kind.Roamer?"可以接手游戏，追踪并捕捉目标。":
    anchor.Mode==Kind.Fixed||anchor.Wild?"请接手游戏，完成战斗。":"请接手游戏，完成对话后在游戏内保存。";
  string detail=anchor.StarterRecovery==null?"":"\n已用副本重新读档，原位置保存在历史记录中。";
  return outcome+"\n个体值  "+result.Stats+"\n觉醒力量  "+result.PowerText+detail+"\n\n"+next;
 }
 void Restore(){
  if(MessageBox.Show("恢复后会回到上次读取的位置，当前未保存的进度将丢失。继续吗？","恢复位置",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes)
    Run("正在恢复并核对位置",()=>p.Restore(),s=>Note(T("已恢复到读取时的位置。","Position restored.")));
 }
 void Probe(){
  Run("正在后台测试模拟器",()=>{
   var a=new Pilot{Demo=true};
   try{a.Start(true);
    Pilot.Require(a.Call("CHECK")=="true 1022 1023 true false","按键、触屏或内存快照测试失败。");
    var s=a.Capture();Thread.Sleep(150);
    Pilot.Require(s!=a.Call("READ")&&a.Restore()==s&&a.Call("RELEASE")=="MANUAL","逐帧运行或快照恢复失败。");
    return "连接自检通过。按键、触屏、快照、恢复均正常。";
   }finally{if(a.Live){a.Ds.Kill();a.Ds.WaitForExit(4000);}}
  },x=>{Note("自检使用内置的 NDS 测试程序，不验证实际游戏数据。");Note(x);});
 }
#if ACCEPT
 internal Func<SaveFileDialog,DialogResult> TestExportDialog;
#endif
 void QuickExport(){
  if(busy||exporting||closingSession)return;
#if GEN345
  SaveSessionAndExport(null);
#else
  Pilot.Require(!p.Held,"游戏当前暂停。请先点「停止」恢复操作，再点「一键导出」。");
  bool live=p.Live;
  if(!live&&MessageBox.Show(this,"游戏已关闭，无法自动存档。要导出上一次在游戏内保存的进度吗？","导出已有存档",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
  ChooseExport(live);
#endif
 }
 void Export(){ChooseExport(false);}
 // Keep the suggested name extension-free so changing the format never leaves a stale suffix.
 internal static string ExportPath(string file,int filter){
  return Path.HasExtension(file)?file:file+(filter==2?".dsv":".sav");
 }
 internal static string ExportProblem(string file){
  if(!Pilot.IsSaveFile(file))return "请使用 .sav 或 .dsv 扩展名。";
  if(File.Exists(file)||Directory.Exists(file))return "此名称已被使用，请换一个文件名。已有文件不会被覆盖。";
  return null;
 }
 void ChooseExport(bool saveFirst){ChooseExportThen(saveFirst,null);}
 void ChooseExportThen(bool saveFirst,Action afterSaved){
#if GEN345
  if(saveFirst){SaveSessionAndExport(afterSaved);return;}
#endif
  if(busy||exporting||closingSession||!p.CanExport)return;
  string suggested=p.ExportName(DateTime.Now);
  using(var d=new SaveFileDialog{
    Title=saveFirst?"选择保存位置 · 确认后在游戏内存档并导出":"导出上次已保存的进度",
    Filter="原始存档 (*.sav)|*.sav|DeSmuME 存档 (*.dsv)|*.dsv",
    FilterIndex=Pilot.IsDsv(suggested)?2:1,AddExtension=false,CheckPathExists=true,
    RestoreDirectory=true,OverwritePrompt=false,FileName=Path.GetFileNameWithoutExtension(suggested)}){
   d.FileOk+=(sender,e)=>{
    string reason=ExportProblem(ExportPath(d.FileName,d.FilterIndex));
    if(reason==null)return;
    e.Cancel=true;
    MessageBox.Show(reason,"请选择其他文件名",MessageBoxButtons.OK,MessageBoxIcon.Information);
   };
#if ACCEPT
   if(TestExportDialog!=null){if(TestExportDialog(d)!=DialogResult.OK)return;}
   else
#endif
   if(d.ShowDialog(this)!=DialogResult.OK)return;
   // The game can close or another app can create the file while the picker is open.
   Pilot.Require(!saveFirst||p.Live,"游戏已关闭，本次未存档或导出。");
   string path=ExportPath(d.FileName,d.FilterIndex);
   string issue=ExportProblem(path);
   if(issue!=null){Note(issue,true);return;}
   ExportThen(path,saveFirst,afterSaved);
  }
 }
 bool exporting;
 void ExportTo(string file,bool saveFirst){ExportThen(file,saveFirst,null);}
 async void ExportThen(string file,bool saveFirst,Action afterSaved){
  if(busy||exporting||closingSession||!p.CanExport)return;
  bool saved=false;
  exporting=true;Enabled=false;UseWaitCursor=true;
  try{
   Note(saveFirst?"正在游戏内存档并导出，请勿关闭游戏…":"正在导出游戏内存档…");
   bool same=false;
   string path=await Task.Run(()=>{
    byte[] data=saveFirst?p.SaveAndRead():p.ExportProgress();
    saved=saveFirst;
    string prior=p.PathIn("before.dsv");
    same=File.Exists(prior)&&File.ReadAllBytes(prior).Take(data.Length).SequenceEqual(data);
    return Pilot.WriteExport(data,file);
   });
   string where=Path.GetFileName(path);
   Note((saved?"已存档并导出到":"已导出到")+where+(same?"（与打开时相同）":"")+"，点击查看");
   foot.Tag=path;foot.Cursor=Cursors.Hand;
   tips.SetToolTip(foot,path+"\n点击在文件夹中查看。仅包含游戏内已保存的进度。");
   if(afterSaved!=null)BeginInvoke(afterSaved);
  }catch(Exception ex){
   Journal.Failure("导出存档",ex);
   string message=ex is UnauthorizedAccessException?"无法写入这个位置，请重新导出并选择其他文件夹。":ex.Message;
   if(saveFirst)message=(saved?"游戏内已保存，导出失败。":"未确认保存成功，本次未导出。")+message;
   Note(message,true);
   if(!hiddenEmulator)MessageBox.Show(this,message,"未能导出存档",MessageBoxButtons.OK,MessageBoxIcon.Information);
  }finally{
   exporting=false;Enabled=true;UseWaitCursor=false;Sync();
   if(p.Live&&!p.Held&&ds.Visible)ds.Focus();
  }
 }
 void ShowExport(){
  string path=foot.Tag as string;
  if(path==null)return;
  try{
   Pilot.Require(File.Exists(path),"导出文件已移动或删除。");
   System.Diagnostics.Process.Start("explorer.exe","/select,\""+path+"\"");
  }catch(Exception ex){Note(ex.Message,true);}
 }
}

// The first exception boundary must not depend on the Window type. Its controls
// and static resource tables may fail before an instance has been constructed.
static class Startup {
 static string phase="检查程序实例";
 static bool ready,failed;
 [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
 static extern int MessageBoxW(IntPtr owner,string text,string title,uint style);
 static void Notice(string message,bool error){
  MessageBoxW(IntPtr.Zero,message,"Shiny Pilot Gen4 · "+Game4.RegionName,error?0x00010010u:0x00010040u);
 }
 static void Fail(Exception error){
  if(failed)return;
  failed=true;
  var root=error.GetBaseException();
  string code=root.GetType().Name+"  0x"+root.HResult.ToString("X8");
  try{
   Journal.Event("启动失败",phase+" "+code);
   Journal.Failure("启动异常",root);
  }catch(Exception){ /* Diagnostics must not mask a startup exception. */ }
  string hint=root is UnauthorizedAccessException?"当前账户无法访问所需的文件或系统对象。":
   root is PathTooLongException?"请将完整压缩包解压到路径较短的本地文件夹。":
   root is IOException||root is BadImageFormatException?"请确认压缩包完整，并解压后再打开。":
   "请将这条提示的截图发给开发者。";
  Notice("程序启动失败（"+phase+"）\r\n"+code+"\r\n\r\n"+hint,true);
 }
 static void OnError(object sender,ThreadExceptionEventArgs args){
  if(!ready){
   Fail(args.Exception);
   Application.ExitThread();
   return;
  }
  Journal.Failure("界面异常",args.Exception);
  MessageBox.Show("已记录异常，请查看诊断日志。");
 }
 static int OpenWindow(){
  phase="初始化界面";
  Application.EnableVisualStyles();
  Application.SetCompatibleTextRenderingDefault(false);
  Application.ThreadException+=OnError;
  try{
   phase="创建主窗口";
   using(var window=new Window()){
    if(failed)return 1;
    phase="显示主窗口";
    window.Shown+=(s,e)=>{
     if(failed)return;
     ready=true;
     Journal.Event("启动完成",Game4.Region);
    };
    Application.Run(window);
   }
  }finally{Application.ThreadException-=OnError;}
  if(!ready&&!failed)Fail(new InvalidOperationException());
  return failed?1:Environment.ExitCode;
 }
 static int AlreadyOpen(){
  Notice("第四世代工具已打开，请查看任务栏中已打开的窗口。",false);
  return 0;
 }
 static int Start(){
  bool first;
  // Keep one guard for all new instances and honor the original mutex so
  // that running an older release cannot open the same workspace twice.
  using(var guard=new Mutex(false,@"Local\ShinyPilotGen4_Window_"+Game4.Region,out first)){
   if(!first)return AlreadyOpen();
   Mutex legacy=null;
   try{
    try{legacy=new Mutex(false,@"Local\ShinyPilotGen4_"+Game4.Region,out first);}
    catch(WaitHandleCannotBeOpenedException){
     // A different kind of named kernel object occupies the old name.
     // The independent guard above remains live until the window closes.
     Journal.Event("实例检查","旧名称冲突，已启用独立实例保护。");
    }
    if(legacy!=null&&!first)return AlreadyOpen();
    phase="读取运行记录";
    Journal.Session(true);
    int result=OpenWindow();
#if GEN345
    if(result==0||result==43||result==45)Journal.Session(false);
#else
    if(result==0)Journal.Session(false);
#endif
    return result;
   }finally{if(legacy!=null)legacy.Dispose();}
  }
 }
 [STAThread] static int Main(){
  try{
   AppDomain.CurrentDomain.UnhandledException+=(s,e)=>Journal.Failure("异常退出",e.ExceptionObject as Exception);
   return Start();
  }catch(Exception ex){
   Fail(ex);
   return 1;
  }
 }
}

