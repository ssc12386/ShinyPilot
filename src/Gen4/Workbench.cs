using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

partial class Window {
 DSView ds;
 Picker rodChoice;
 Panel rail,stage;
 Label trainerInfo,detail,stageTitle;
 ActionButton closeGame,controller,recent,history,exportNow,mapKeys,more,areaButton,seedButton;
 Panel pad;
 ProgressBar progress;
 int padBits,lastMask,lastX=-1,lastY=-1,gameTicks,retries;
 bool controllerOpen;
#if !GEN345
 readonly List<Button> padButtons=new List<Button>();
#endif
 DateTime lastPad;
 readonly Keys[] defaults=(Keys[])GameKeys.Keyboard.Clone();
 string SettingsFile{get{return Path.Combine(Pilot.Root,"workspace.ini");}}
 internal static Rectangle FitWindow(Rectangle saved,Rectangle work,Size minimum){
  int width=Math.Min(work.Width,Math.Max(minimum.Width,saved.Width));
  int height=Math.Min(work.Height,Math.Max(minimum.Height,saved.Height));
  int x=Math.Max(work.Left,Math.Min(saved.Left,work.Right-width));
  int y=Math.Max(work.Top,Math.Min(saved.Top,work.Bottom-height));
  return new Rectangle(x,y,width,height);
 }
 bool lastMaximized;
 void LoadSettings(){
  LoadClockSettings();LoadSeedOptions();
  Resize+=(sender,args)=>{if(WindowState!=FormWindowState.Minimized)lastMaximized=WindowState==FormWindowState.Maximized;};
  try{
   if(!File.Exists(SettingsFile))return;
   if(new FileInfo(SettingsFile).Length>16384){Journal.Event("设置","配置过大，已使用默认布局。");return;}
   var lines=File.ReadLines(SettingsFile).Take(2).ToArray();
   if(lines.Length!=2)return;
   var rect=lines[0].Split(',').Select(int.Parse).ToArray();
   var area=new Rectangle(rect[0],rect[1],rect[2],rect[3]);
   if(!hiddenEmulator&&area.Width>0&&area.Height>0&&area.Width<100000&&area.Height<100000){
    var work=Screen.FromRectangle(area).WorkingArea;
    if(!area.IntersectsWith(work))work=Screen.PrimaryScreen.WorkingArea;
    MinimumSize=new Size(Math.Min(work.Width,MinimumSize.Width),Math.Min(work.Height,MinimumSize.Height));
    Bounds=FitWindow(area,work,MinimumSize);
    if(rect.Length>4&&rect[4]==1){lastMaximized=true;WindowState=FormWindowState.Maximized;}
   }
   var keys=lines[1].Split(',').Select(k=>(Keys)int.Parse(k)).ToArray();
   if(keys.Length==12&&keys.All(k=>k>0&&(int)k<256&&k!=Keys.Space)&&keys.Distinct().Count()==12)
    Array.Copy(keys,GameKeys.Keyboard,12);
  }catch(Exception ex){Journal.Event("设置",ex.GetType().Name);}
 }
 void SaveSettings(){
  if(hiddenEmulator)return;
  try{
   var r=WindowState==FormWindowState.Normal?Bounds:RestoreBounds;
   Journal.Write(SettingsFile,new[]{string.Join(",",r.X,r.Y,r.Width,r.Height,(WindowState==FormWindowState.Minimized?lastMaximized:WindowState==FormWindowState.Maximized)?1:0),
    string.Join(",",GameKeys.Keyboard.Select(k=>(int)k))});
  }catch(Exception ex){Journal.Event("设置",ex.GetType().Name);}
 }
 void KeySettings(){
  using(var d=Popup("键盘映射",428,414)){
   var local=(Keys[])GameKeys.Keyboard.Clone();
   var fields=new TextBox[12];
   Caption(d,"点选按键后按新键。空格用于加速，手柄支持 XInput。",18,10,402,36);
   for(int i=0;i<12;i++){
    int j=i,x=15+(i/6)*205,y=54+(i%6)*43;
    Caption(d,GameKeys.Buttons[i],x,y,65,30,true);
    var b=fields[i]=Entry(d,GameKeys.Caption(local[i]));b.ReadOnly=true;b.SetBounds(x+65,y,118,29);
    b.PreviewKeyDown+=(s,e)=>{if(e.KeyCode!=Keys.Tab)e.IsInputKey=true;};
    b.KeyDown+=(s,e)=>{
     e.SuppressKeyPress=true;
     if(e.KeyCode==Keys.Space||e.KeyCode==Keys.Tab||e.KeyCode==Keys.Escape||e.Alt||e.Control)return;
     local[j]=e.KeyCode;b.Text=GameKeys.Caption(local[j]);
    };
   }
   var info=Caption(d,"手柄肩键对应 L / R。Back 对应 Select。",17,311,393,34);
   var reset=Btn(d,"",()=>{for(int i=0;i<12;i++)fields[i].Text=GameKeys.Caption(local[i]=defaults[i]);});
   reset.Text="恢复默认";reset.SetBounds(16,358,120,38);
   var ok=Btn(d,"",()=>{
    if(local.Distinct().Count()!=12){info.Text="存在重复键位，请修改。";info.ForeColor=Skin.Error;return;}
    Array.Copy(local,GameKeys.Keyboard,12);SaveSettings();keyGuide.Invalidate();d.Close();
   },true);
   ok.Text="保存键位";ok.SetBounds(285,358,125,38);d.ShowDialog(this);
  }
 }
 [StructLayout(LayoutKind.Sequential)] struct XState{public uint Packet;public ushort Keys;public byte LT,RT;public short X,Y,RX,RY;}
 [DllImport("xinput1_4.dll")] static extern int XInputGetState(int user,out XState st);
 bool hasPad=true;
 static readonly int[] joyButtons={1,2,4,8,4096,8192,16384,32768,256,512,16,32};
 internal static int PadInput(ushort keys,short x,short y){
  int bits=0;
  for(int k=0;k<joyButtons.Length;k++)if((joyButtons[k]&keys)!=0)bits|=1<<k;
  if(x>18000)bits|=8;if(x< -18000)bits|=4;
  if(y>18000)bits|=1;if(y< -18000)bits|=2;
  return bits;
 }
 int padSlot=-1;
 DateTime probePadAfter;
 int ReadPad(){
  if(!hasPad)return 0;
  try{
   XState st;
   if(padSlot>=0){
    if(XInputGetState(padSlot,out st)==0)return PadInput(st.Keys,st.X,st.Y);
    padSlot=-1;
   }
   if(DateTime.UtcNow<probePadAfter)return 0;
   probePadAfter=DateTime.UtcNow.AddMilliseconds(750);
   for(int slot=0;slot<4;slot++)if(XInputGetState(slot,out st)==0){
    padSlot=slot;
    return PadInput(st.Keys,st.X,st.Y);
   }
   return 0;
  }catch(DllNotFoundException){hasPad=false;return 0;}catch(EntryPointNotFoundException){hasPad=false;return 0;}
 }
 void PumpDisplay(){
  RefreshSound45(false);
  if(!layoutReady||IsDisposed||Disposing||closingSession)return;
  var stream=(recoveryView??p).Feed;
  if(WindowState!=FormWindowState.Minimized)ds.UpdateFrame(stream);
  if(stream==null||!p.Live)return;
  int mask=0,x=-1,y=-1;
#if GEN345
  if(ds.Visible&&!busy&&!p.Held&&GameHasFocus){
#else
  if(ds.Visible&&!busy&&!p.Held&&GetForegroundWindow()==Handle&&Enabled&&WindowState!=FormWindowState.Minimized){
#endif
   if(ds.Focused){
    for(int k=0;k<12;k++)if((GetAsyncKeyState((int)GameKeys.Keyboard[k])&0x8000)!=0)mask|=1<<k;
    mask|=ReadPad();x=ds.TouchX;y=ds.TouchY;
   }
#if !GEN345
   mask|=padBits;
#endif
  }
#if GEN345
  // Mouse capture already belongs to this pad, even on the first click
  // which activates the form. Keyboard polling remains foreground-only.
  if(dsPad!=null){
   if(dsPad.Capture&&dsPad.Visible&&Enabled&&ds.Visible&&!busy&&!p.Held&&gamePane!=null&&gamePane.WindowState!=FormWindowState.Minimized)mask|=padBits;
   dsPad.Feedback(mask);
  }
#endif
  bool changed=mask!=lastMask||x!=lastX||y!=lastY;
  if(changed||((mask!=0||x>=0)&&(DateTime.UtcNow-lastPad).TotalMilliseconds>=62)){
   // The emulator may still be consuming the previous press. Retry the
   // newest state (including release) until it has actually been sent.
   if(!busy&&!p.Held&&p.Pad(mask,x,y)){
    lastMask=mask;lastX=x;lastY=y;lastPad=DateTime.UtcNow;
   }
  }
  if(++gameTicks%30==0&&stream.Closed&&!busy&&p.Live)Note("双屏连接已中断，请关闭游戏后重新打开。",true);
 }
 CheckBox radioMusic;
 void InitDesk(){
  radioMusic=new CheckBox{Text="广播遭遇（周三／周四）",Font=Skin.Font(10),Visible=false};
  Controls.Add(radioMusic);
  tips.SetToolTip(radioMusic,"需要全国图鉴和收音机卡。站在草丛里并关闭菜单，读取时自动收听周三丰缘之声或周四神奥之声。");
  radioMusic.CheckedChanged+=(o,e)=>{if(layoutReady&&!busy){ResetValues();SetAvailable(false);Sync();}};
  LoadSettings();BuildEggControls();special=List(this,10);SetSpecial();special.SelectionChangeCommitted+=(s,e)=>{ResetValues();SetAvailable(false);Arrange();Sync();};
  rodChoice=List(this,10);Fill(rodChoice,new[]{"钓鱼","破旧钓竿","好钓竿","厉害钓竿"});
  rodChoice.SelectionChangeCommitted+=(s,e)=>{if(!busy)choice.SelectedIndex=rodChoice.SelectedIndex==0?0:rodChoice.SelectedIndex+1;};
  rail=Box(this,Skin.Navy);
  stage=Box(this,Skin.C(0x121d30));
  ds=new DSView{Font=Skin.Font(10)};stage.Controls.Add(ds);
  stageTitle=LabelOn(stage,10,true);stageTitle.ForeColor=Color.White;
  pad=Box(stage,Skin.C(0x1c2d46));
#if GEN345
  CreateDsPad();
#else
  for(int i=0;i<12;i++){
   int k=i;
   var b=Btn(pad,"",()=>{});b.Text=i<4?new[]{"↑","↓","←","→"}[i]:GameKeys.Buttons[i];
   b.Font=Skin.Font(9,true);b.BackColor=Skin.Head;
   b.MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Left){padBits|=1<<k;PumpDisplay();}};
   b.MouseCaptureChanged+=(s,e)=>{if(!b.Capture)padBits&=~(1<<k);};
   b.MouseUp+=(s,e)=>{padBits&=~(1<<k);ds.Focus();};padButtons.Add(b);
  }
#endif
  controller=Btn(stage,"",()=>{controllerOpen=!controllerOpen;Arrange();ds.Focus();});
  controller.BackColor=Skin.Head;controller.Font=Skin.Font(10,true);
  closeGame=Btn(stage,"",()=>ExitGame(false));closeGame.Text="关闭游戏";closeGame.Font=Skin.Font(10,true);
  foreach(var tab in tabs){tab.Parent=rail;tab.Font=Skin.Font(11,true);}
  recent=Btn(rail,"",Recent);recent.Text="最近存档";
  history=Btn(rail,"",History);history.Text="历史记录";
  mapKeys=Btn(rail,"",KeySettings);mapKeys.Text="按键设置";
  exportNow=Btn(header,"",QuickExport);exportNow.Text="一键导出";
  tips.SetToolTip(exportNow,"选择保存位置和文件名。游戏运行时先自动存档，验证后导出，不覆盖已有文件。");
  foot.Click+=(s,e)=>ShowExport();
  import.Parent=header;launch.Parent=header;
  keyButton.Parent=rail;
  options.Parent=rail;options.Symbol="";
  trainerInfo=LabelOn(this,10,true);trainerInfo.ForeColor=Skin.Navy;
  detail=LabelOn(this,10);
  detail.Click+=(sender,args)=>ShowSelectedTarget();
  InitCompact();
  detail.TextAlign=ContentAlignment.TopLeft;detail.ForeColor=Skin.Ink;
  progress=new ProgressBar{Maximum=1000,Style=ProgressBarStyle.Continuous};Controls.Add(progress);
  more=Btn(this,"",MoreFilters);more.Text="筛选条件";
  areaButton=Btn(this,"",AreaInfo);areaButton.Text="遭遇表";
  seedButton=Btn(this,"",()=>{
   if(position!=null&&position.CanTimeLab){
#if GEN345
    if(!position.TimedLab&&!ConfirmSeedChange(false))return;
#endif
    position.ManualSeedStream=true;
    position.TimedLab=!position.TimedLab;
    Search(false);return;
   }
   ExitGame(true);
  });seedButton.Text="重新启动";
  foreach(var b in new[]{more,areaButton,seedButton,refresh,exportNow})b.Font=Skin.Font(10,true);
  foreach(Control b in new Control[]{choice,guide,range,shiny,rangeLabel,filter})b.Parent=this;
  left.Visible=logCard.Visible=globe.Visible=language.Visible=credit.Visible=idStatus.Visible=methodTitle.Visible=false;
  guide.Symbol="";guide.Font=Skin.Font(10,true);guide.LeftAligned=false;
  tips.SetToolTip(ds,"点击画面后使用键盘或手柄。下屏支持鼠标触控。");
  tips.SetToolTip(seedButton,"保存游戏后重启，重新生成初始种子。不会修改游戏数据。");
  tips.SetToolTip(more,"设置多选性格、最小帧数及六项个体值范围。");
  tips.SetToolTip(areaButton,"到草丛或水面读取后，查看当前遇敌种类、概率和等级。");
  tips.SetToolTip(launch,"打开游戏并自动跳过开场。");
  tips.SetToolTip(capture,"按本页指南就位后读取，完成校准后自动暂停。");
  tips.SetToolTip(hit,"执行当前选中的目标。未命中时继续重试同一目标。");
  tips.SetToolTip(stop,"停止脚本，保留当前位置并恢复手动操作。");
  InitFlow();
  var timer=new Timer{Interval=16};timer.Tick+=(s,e)=>PumpDisplay();timer.Start();
  FormClosed+=(s,e)=>{timer.Dispose();SaveSettings();p.Detach();p.ClearSessions();deskTitle.Dispose();};
  Deactivate+=(s,e)=>{padBits=0;};
 }
 bool confirmingClose,closingSession,exitApproved;
 bool ConfirmClose(bool quit,bool force,bool replace=false){
  if(confirmingClose||wildNoticePending)return false;
  int askedAt=wildEpoch;
  confirmingClose=true;
  try{
   string action=force?"强制关闭":replace?"切换存档":quit?"关闭并退出":"关闭游戏";
   string prompt=force?"模拟器未能正常关闭，要强制关闭吗？":
     replace?"关闭当前游戏并打开拖入的存档吗？":quit?"确定关闭游戏并退出工具吗？":"确定关闭游戏吗？";
   string detail=force?"最近的进度可能丢失。工具会保留本次工作副本。":
     (busy?"当前任务将停止。":"")+"尚未在游戏内保存的进度会丢失。";
   if(!force&&p.ParkedWild!=null)detail="同时关闭暂停中的原会话。两边未保存的进度会丢失。";
   using(var d=Popup(force?"关闭失败":quit?"退出工具":"关闭游戏",424,170)){
    d.Name="closeConfirmation";
    Caption(d,prompt,20,13,384,32,true).Font=Skin.Font(12,true);
    Caption(d,detail,20,48,384,49).ForeColor=Skin.Muted;
    var no=Btn(d,"",()=>d.DialogResult=DialogResult.Cancel);
    no.Name="cancelClose";no.Text="取消";no.SetBounds(166,111,104,39);
    var yes=Btn(d,"",()=>d.DialogResult=DialogResult.Yes,true);
    yes.Name="confirmClose";yes.Text=action;yes.SetBounds(282,111,122,39);
    if(force)yes.BackColor=Skin.C(0xb93838);
    d.CancelButton=no;d.AcceptButton=no;d.ActiveControl=no;
    return d.ShowDialog(this)==DialogResult.Yes&&!wildNoticePending&&askedAt==wildEpoch;
   }
  }finally{confirmingClose=false;}
 }
 void WindowClosing(object sender,FormClosingEventArgs e){
  if(exitApproved)return;
  if(!confirmingClose&&!closingSession&&!busy&&!exporting&&!p.Live&&p.ParkedWild==null)return;
  e.Cancel=true;
  if(!closingSession&&ConfirmClose(true,false))CloseSession(true);
 }
 async void CloseSession(bool quit,Action afterClose=null){
  if(closingSession)return;
  if(wildNoticePending)return;
  int requestedAt=wildEpoch;
  closingSession=true;RefreshSound45(false);Enabled=false;
  var closingPilot=p;
  closingPilot.ClosingSession=true;
  try{
   if(cancel!=null)cancel.Cancel();
   padBits=0;
   // Return from the first FormClosing before requesting the final Close.
   await Task.Yield();
   while(busy||exporting)await Task.Delay(40);
   if(wildNoticePending||requestedAt!=wildEpoch)return;
   if(p.Live){
    Note("正在关闭游戏…");
    Journal.Event("任务",quit?"正在关闭游戏并退出工具":"正在关闭游戏");
    try{await Task.Run(()=>p.CloseGame());}
    catch(Exception ex){Journal.Failure("关闭游戏",ex);}
    if(p.Live){
     if(!ConfirmClose(quit,true))return;
     await Task.Run(()=>p.ForceCloseGame());
    }
   }
   if(p.Live)return;
   while(p.ParkedWild!=null){
    var prior=p.ParkedWild;
    try{if(prior.Live)await Task.Run(()=>prior.CloseGame());}
    catch(Exception ex){Journal.Failure("关闭原会话",ex);}
    if(prior.Live){
     if(!ConfirmClose(quit,true))return;
     await Task.Run(()=>prior.ForceCloseGame());
     if(prior.Live)return;
    }
    prior.Detach();p.ParkedWild=prior.ParkedWild;
   }
   exitApproved=quit;
  }catch(Exception ex){
   Journal.Failure("关闭失败",ex);
   Note("关闭失败。"+ex.Message,true);
  }finally{
   closingPilot.ClosingSession=false;
   closingSession=false;Enabled=true;
   if(!exitApproved){
    Sync();
    if(p.Live&&!p.Held&&ds.Visible)ds.Focus();
   }
  }
  if(exitApproved)Close();
  else if(!p.Live&&afterClose!=null)TryAction(afterClose);
 }
 void ExitGame(bool restart){
  if(busy||!p.Live||closingSession)return;
  if(!restart){if(ConfirmClose(false,false))CloseSession(false);return;}
  if(MessageBox.Show(this,"将关闭游戏并从游戏内存档重新启动，重新生成初始种子。未保存进度会丢失，继续吗？",
    "更换初始种子",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
  Action reopen=()=>{
   BeginInvoke(new Action(()=>{try{
    if(closingSession||IsDisposed)return;
    string working=page!=3&&File.Exists(p.Battery)&&new FileInfo(p.Battery).Length>0?p.Battery:null;
    if(working!=null)Pilot.Require(Save4.Identify(Pilot.ReadSave(working)).Accepts(p.Game),"游戏内保存无法校验，已停止重启。");
    StartGame(working);}catch(Exception ex){Note(ex.Message,true);}}));
  };
  if(p.ParkedWild!=null){CloseSession(false,reopen);return;}
  Run("正在关闭游戏",()=>{p.CloseGame();return "";},s=>reopen());
 }
 int lastTimeSecond=-1;
 string SaveCaption(string saved){
#if GEN345
  return "";
#else
  if(imported==null||page==3)return "";
  string name=imported.Trainer;
  int cut=name.LastIndexOf("  表 ",StringComparison.Ordinal);
  if(cut>=0)name=name.Substring(0,cut).TrimEnd(' ','♂','♀');
  string location=position!=null&&!position.Id?AreaLabel(position):!p.Live&&saved.StartsWith("存档位置 ")?
   saved.Substring(5).Split(new[]{" (#","   已玩 "},StringSplitOptions.None)[0]:"";
  return "训练家   "+name+(location==""||location.StartsWith("地图 ")?"":"    ·    "+location);
#endif
 }
 void SyncDesk(){
  if(ds==null)return;
  special.Enabled=hatchEgg.Enabled=collectEgg.Enabled=!busy;
  radioMusic.Visible=ShowingFilters&&page==0&&p.Game.Johto&&p.Game.Jp&&Mode==Kind.Grass;
  radioMusic.Enabled=!busy;
  if(page==1&&special.SelectedIndex>0){choice.Enabled=false;guide.Enabled=!busy;}
  closeGame.Enabled=p.Live&&!busy;
  history.Enabled=mapKeys.Enabled=recent.Enabled=!busy;
  recent.Enabled&=!p.Live&&page!=3;exportNow.Enabled=export.Enabled||(!busy&&p.Live&&p.Held&&!p.Demo);
  more.Enabled=!busy;pad.Enabled=ds.Enabled=p.Live&&!p.Held&&!busy;
  bool lab=position!=null&&position.CanTimeLab;
  seedButton.Text=lab?(position.TimedLab?"返回当前列表":"预约读档"):"重新启动";
  tips.SetToolTip(seedButton,lab?"在当前结果与预约读档之间切换。预约模式会从启动时的存档重新读档，保留所选种类。":"保存游戏后重启，重新生成初始种子。不会修改游戏数据。");
#if GEN345
  if(!busy&&position!=null&&(position.Id||position.TimedLab)&&lastTimeSecond!=DateTime.Now.Second){
   lastTimeSecond=DateTime.Now.Second;table.Invalidate();
  }
#else
  if(table.Columns.Count>=7){
   bool scheduled=lab&&position.TimedLab;
   string frameTitle=scheduled?"延迟帧":"帧数",timeTitle=scheduled?"读档 / 预计":"预计";
   if(table.Columns[0].Text!=frameTitle||table.Columns[6].Text!=timeTitle){
    table.Columns[0].Text=frameTitle;table.Columns[6].Text=timeTitle;
    LayoutColumns();
   }
   if(!busy&&scheduled&&lastTimeSecond!=DateTime.Now.Second){
    lastTimeSecond=DateTime.Now.Second;table.Invalidate();
   }
  }
#endif
  seedButton.Enabled=p.Live&&!busy&&p.NewTrainer==(page==3)&&(page==3||p.Save!=null);
  setupNames.Enabled=!busy&&!p.Live&&IntroNames.Supported(p.Game);
  setupNames.Text=autoNames&&IntroNames.Supported(p.Game)?"取名 · "+heroName:"角色取名";
  areaButton.Enabled=position!=null&&(position.Area!=null||position.Parent(0)!=null)&&!busy;
  controller.Enabled=!busy;keyButton.Enabled=!busy;controller.Visible=!busy;
  timeButton.Enabled=compactTools.Enabled=!busy;
  compactRead.Enabled=capture.Enabled;
  hit.Visible=!busy&&!preview;stop.Visible=busy||p.Held;progress.Visible=busy;
  refresh.Enabled=filter.Enabled;
  if(!busy){progress.Value=0;progress.Style=ProgressBarStyle.Continuous;}
  stageTitle.Text=p.Game.Label(false)+(busy?"   ·   自动操作中":p.Held?"   ·   已暂停":p.Live?ds.Focused?"   ·   手动操作":"   ·   点击画面操作":"   ·   未启动");
  string saved=SavedSummary();
  trainerInfo.Text=SaveCaption(saved);
  trainerInfo.AutoEllipsis=true;
  if(page==2&&position!=null){
   trainerInfo.Text+="  空位 "+(6-position.Team);
   if(position.Mode==Kind.Generate)trainerInfo.Text+="   已选 "+table.SelectedIndices.Count;
  }
  var t=table.SelectedIndices.Count==1?matches[table.SelectedIndices[0]]:null;
  detail.Text=t==null||position==null?(position==null?Hint():"选择一行目标，再点「开始刷取」。"):Details(t);
  if(position!=null&&position.CanTimeLab&&t==null)detail.Text=position.TimedLab?
   (position.FrameClock?"预约按游戏内时间执行，重新读取启动存档。无需等待电脑时钟。":"选择目标后尽早开始。工具会重读启动时的游戏存档，过期行可点「重新筛选」更新。"):
   "选择目标后点「开始刷取」。也可以预约读档。";
  if(t!=null&&t.SeedBoot.HasValue)detail.Text="将用副本调整游戏时间至 "+t.At.ToString("yyyy-MM-dd HH:mm:ss")+" 读档。电脑时间不变。";
  SyncEggPlan(t);
  if(position!=null&&position.Mode==Kind.Generate&&table.SelectedIndices.Count!=1)
   detail.Text=position.TimedLab?(position.Everstone?"不变之石的遗传结果以实际确认为准。":"选中第一颗蛋后，可点击「追加目标蛋」。"):"按住 Ctrl 可多选目标蛋。勾选自动领蛋后会依次领取。";
  if(HasPlan(t)){
   trainerInfo.Text=SaveCaption(saved)+"  空位 "+(6-position.Team)+"   已选 "+bookedEggs.Length;
   detail.Text="已预约 "+bookedEggs.Length+" 颗蛋。"+(hatchEgg.Checked?"领完后自动孵化。":"领完后暂停。");
  }
  if(t!=null&&t.Unavailable==null&&position!=null&&position.Mode==Kind.Generate&&position.Game.Johto&&!t.Scheduled&&t.Advance>0&&phoneRow==0)
   detail.Text=detail.Text.Split('\n')[0]+"\n自动选择电话联系人。若跳过目标，将回退并保留选择。";
#if GEN345
  if(position!=null&&t!=null&&position.IsConfirmed(t))detail.Text="已核对  ·  "+detail.Text;
  if(position!=null&&t==null&&position.TimedLab&&matches.Count>0&&position.PlatinumChoice(matches[0]))
   detail.Text=position.FrameClock?"读档时会打开公文包。带绿点的目标已在游戏里核对。":"读档后会自动打开公文包。灰色目标已失效，点击「重新筛选」可更新。";
#endif
  if(t!=null&&t.Unavailable!=null)detail.Text="此行不可执行。"+t.Unavailable+"\n"+detail.Text.Split('\n')[0];
  if(position!=null&&position.PtGrass){
   if(RetryScent())detail.Text="点击「聒噪鸟重试」，保留原目标。\n"+Details(t);
   else if(t==null&&position.TimedLab)detail.Text="预约时会重新读入启动存档，直接使用甜甜香气。\n过期可重新筛选。要用原位置推进，点「返回当前列表」。";
#if GEN345
   else if(t==null&&advanceChoice==1)detail.Text="按场景推进，草丛转身可能提前遇敌。";
#endif
   else if(t==null&&!position.HasBirds)detail.Text=position.NoBird+"，在草丛转身可能提前遇敌。\n"+position.ScentAdvice(false);
  }
  bool inspect=!busy&&t!=null&&position!=null&&!position.Id;
  detail.Cursor=inspect?Cursors.Hand:Cursors.Default;
  tips.SetToolTip(detail,inspect?"点击查看目标详情":detail.Text);
#if GEN345
  tips.SetToolTip(trainerInfo,null);
#else
  tips.SetToolTip(trainerInfo,Profile()+(saved.Length>0?"\n"+saved:""));
#endif
  if(busy)ShowProgress();
  SyncFlow();
 }
 void Theme(){
  Skin.Blue=Skin.C(new[]{0x4662b5,0x956409,0x50698c,0x236fa0,0xa34176}[(int)p.Game.Version]);
  foreach(var tab in tabs){
   tab.BackColor=tab==tabs[page]?Skin.Blue:Skin.Navy;
   tab.ForeColor=tab==tabs[page]?Color.White:Skin.C(0xd3dff1);
  }
  hit.BackColor=capture.BackColor=Skin.Blue;
  topLine.BackColor=Skin.Line;
 }
 bool arranging;
 void Arrange(){
  if(!layoutReady||arranging||WindowState==FormWindowState.Minimized)return;
  arranging=true;
  SuspendLayout();
  var previous=AutoScrollPosition;
  try{
  // Reflow first. Only exceptionally small client areas need a scrollbar.
  if(AutoScroll)AutoScrollPosition=Point.Empty;
  var minimum=SmallClient;
  int fullWidth=ClientSize.Width+(VerticalScroll.Visible?SystemInformation.VerticalScrollBarWidth:0);
  int fullHeight=ClientSize.Height+(HorizontalScroll.Visible?SystemInformation.HorizontalScrollBarHeight:0);
  bool tight=fullWidth<minimum.Width||fullHeight<minimum.Height;
  if(!tight){AutoScrollMinSize=Size.Empty;AutoScrollMargin=Size.Empty;AutoScroll=false;}
  else{
   AutoScroll=true;
   AutoScrollMargin=new Size(SystemInformation.VerticalScrollBarWidth+6,SystemInformation.HorizontalScrollBarHeight+6);
   AutoScrollMinSize=minimum;
  }
  int w=Math.Max(minimum.Width,fullWidth-(tight&&fullHeight<minimum.Height?SystemInformation.VerticalScrollBarWidth:0));
  int h=Math.Max(minimum.Height,fullHeight-(tight&&fullWidth<minimum.Width?SystemInformation.HorizontalScrollBarHeight:0));
  bool id=page==3,wild=page==0;
  ArrangeChrome(w,h);
  int x=compact?(split&&!preview?stage.Right+8:8):stage.Right+14;
  int rw=w-x-(compact?8:20),y=compact?81:75;
  right.Visible=!preview;
  capture.Visible=range.Visible=seedButton.Visible=filter.Visible=ShowingFilters;
  hit.Visible=!busy&&!preview;
  trainerInfo.Visible=boostHint.Visible=ShowingFilters&&(!compact||h>=390);
  detail.Visible=resultsTitle.Visible=!compact;
  idHeader.Visible=idStep.Visible=!compact;
  foreach(Control item in idTop.Controls)if(item is ActionButton&&item!=setupNames)item.Visible=!compact;
  trainerInfo.SetBounds(x,y,rw-106,31);
  boostHint.SetBounds(w-118,y,102,31);
  boostHint.Text="按住空格加速";
  boostHint.ForeColor=Skin.Blue;
  y+=compact?0:39;EggControls(x,y,rw);
  rodChoice.Visible=land.Visible=water.Visible=wild;
#if GEN345
  walkButton.Visible=wild&&ShowingFilters;
#endif
  areaButton.Visible=wild||page==2;areaButton.Text=page==2?"双亲与遗传":"遭遇表";
  tips.SetToolTip(areaButton,page==2?"读取后查看双亲的性格、语言、道具和六项个体值。":"读取后查看当前遇敌种类、概率和等级。");Theme();PaintMethod();choice.Visible=page==1;
  guide.Visible=rangeLabel.Visible=shiny.Visible=more.Visible=bar.Visible=!id;
  idTop.Visible=idBottom.Visible=id;
  special.Visible=page==1;
  if(range.Parent!=(id?(Control)idBottom:this))range.Parent=id?(Control)idBottom:this;
  if(!ShowingFilters){
   foreach(var c in new Control[]{rodChoice,land,water,areaButton,choice,guide,rangeLabel,shiny,more,bar,
       idTop,idBottom,special,collectEgg,hatchEgg,eggPlan,radioMusic})c.Visible=false;
  }
  if(id){
   idNote.Visible=false;anySid.Text="不限制里 ID";idGuide.Text="查看停手画面";
  }
  if(id&&compact){
   ArrangeCompactId(x,y,rw);y+=109;
  }else if(id){
   int half=rw/2-4;
   idTop.SetBounds(x,y,half,143);idBottom.SetBounds(x+half+8,y,rw-half-8,143);
   idHeader.SetBounds(14,8,115,25);setupNames.SetBounds(half-121,5,112,34);setupNames.BringToFront();tidLabel.SetBounds(15,51,83,30);sidLabel.SetBounds(15,86,83,30);
   tidBox.SetBounds(103,54,87,26);sidBox.SetBounds(103,88,87,26);
   anySid.SetBounds(12,115,half-19,25);
   idGuide.SetBounds(13,7,idBottom.Width-26,30);
   idStep.SetBounds(13,38,idBottom.Width-26,60);
   idLimit.SetBounds(13,100,111,29);range.SetBounds(125,101,idBottom.Width-143,27);range.BringToFront();
   y+=198;
  }else{
   guide.Text=page==1?"定点站位图与刷法":page==2?"孵蛋站位图与刷法":"野生站位图与刷法";
   guide.SetBounds(x+rw-164,y,164,34);
   if(page==2){guide.Left=x;areaButton.SetBounds(x+379,y,118,34);}
   if(wild){
#if GEN345
    if(compact){
     int available=rw-170;bool showArea=available>=425;
     LayoutGrass4(x,y,available-(showArea?81:0),true);
     areaButton.Visible=showArea&&ShowingFilters;
     areaButton.SetBounds(rodChoice.Right+5,y,76,34);
    }
#else
    land.SetBounds(x,y,107,34);water.SetBounds(x+110,y,62,34);rodChoice.SetBounds(x+176,y+2,105,33);areaButton.SetBounds(x+285,y,78,34);
#endif
   }else if(page==1){
    choice.SetBounds(x,y,rw-176,34);choice.Visible=ShowingFilters&&special.SelectedIndex<=0;
    special.SetBounds(special.SelectedIndex>0?x:x+289,special.SelectedIndex>0?y:y+145,special.SelectedIndex>0?rw-176:Math.Min(205,rw-398),34);
    if(special.SelectedIndex>0)guide.Text=special.SelectedIndex==1?"配送员站位图":"游走站位图与刷法";
   }
   if(compact){
    bar.Visible=false;
    y+=37;
    capture.SetBounds(x,y,149,32);more.SetBounds(x+155,y,98,32);
    rangeLabel.SetBounds(x+261,y,80,32);range.SetBounds(x+343,y+2,Math.Min(148,rw-445),27);
    shiny.SetBounds(range.Right+6,y,94,32);shiny.BackColor=Skin.Page;
    y+=36;
    filter.SetBounds(x,y,169,32);seedButton.SetBounds(x+175,y,107,32);
    radioMusic.SetBounds(x+288,y,Math.Min(229,rw-288),32);
    if(page==1&&special.SelectedIndex<=0)special.SetBounds(x+289,y,Math.Min(205,rw-398),32);
    if(page==2)eggPlan.Top=y;
    hatchEgg.Top=y;
    y+=36;
   }else{
    bar.SetBounds(x,y+42,rw,46);PlaceStatus();
    capture.SetBounds(x,y+98,150,37);
    more.SetBounds(x+158,y+98,98,37);
    rangeLabel.SetBounds(x+268,y+98,80,37);
    range.SetBounds(x+346,y+103,Math.Min(137,rw-448),27);
    shiny.SetBounds(range.Right+7,y+98,92,37);shiny.BackColor=Skin.Page;
    filter.SetBounds(x,y+145,169,35);
    seedButton.SetBounds(filter.Right+8,y+145,103,35);
    radioMusic.SetBounds(x+293,y+145,Math.Min(229,rw-294),35);
    y+=190;
   }
  }
  if(compact)ArrangeCompactResults(w,h,x,y,rw);
  Theme();LayoutWorkspace(w,h,x,rw);
  }finally{
   try{
    ResumeLayout(true);
    if(AutoScroll){
     AutoScrollPosition=new Point(Math.Max(0,-previous.X),Math.Max(0,-previous.Y));
     if(busy&&stop.Visible)ScrollControlIntoView(stop);
    }
   }finally{arranging=false;}
  }
 }
 readonly Font deskTitle=Skin.Font(16,true);
}
