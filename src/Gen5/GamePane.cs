using System;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;

// The main window owns the task state. The companion window only hosts the
// existing DS display, touch input, virtual controller and capture buttons.
partial class Window {
 GamePane gamePane;
 Timer deskTimer;
 bool openingPane;
 bool GameHasFocus {
  get{return gamePane!=null&&!gamePane.IsDisposed&&gamePane.Visible&&gamePane.Enabled&&
      gamePane.WindowState!=FormWindowState.Minimized&&gamePane.ContainsFocus&&Enabled;}
 }
 bool GameCanStop{
  get{
#if FOURTH
   return busy&&stop!=null&&stop.Enabled&&!exporting&&!closingSession;
#else
   return busy&&canStop&&!stopRequested;
#endif
  }
 }
 void StopOrResume(){
  if(busy&&!GameCanStop)return;
#if FOURTH
  StopTask();
#else
  if(busy)Stop();
  else if(p.Held)Resume();
#endif
 }
#if !FOURTH
 int? paneExitWork,hostExitWork;
 void StopForPaneExit(){
  if(!busy||!canStop||closing||confirmingClose||hostExitWork==workId||paneExitWork.HasValue)return;
  ReleaseGameKeys();
  paneExitWork=workId;
  if(!stopRequested)StopOrResume();
  if(!stopRequested)paneExitWork=null;
 }
 void ContinuePaneExit(){
  if(!paneExitWork.HasValue)return;
  if(suiteAway||paneExitWork.Value!=workId||closing||confirmingClose){paneExitWork=null;return;}
  if(busy)return;
  paneExitWork=null;
  // CloseGame presents the regular unsaved-progress question, default Cancel.
  if(p.Live&&Enabled&&gamePane!=null&&gamePane.Visible)CloseGameFromPane();
 }
#endif
 void CloseGameFromPane(){
  if(!p.Live||busy||!Enabled)return;
#if !FOURTH
  if(hostExitWork==workId||closing||confirmingClose)return;
#endif
  Activate();
#if FOURTH
  TryAction(()=>ExitGame(false));
#else
  Safe(CloseGame);
#endif
 }
 // A live DS feed can be shown as soon as it has a complete frame.
 // Controls stay disabled throughout the scripted start sequence.
 bool OpeningGame{get{return busy&&runCaption!=null&&runCaption.Contains("打开游戏");}}
 bool CanShowFeed{get{
   if(!busy)return true;
   var feed=p.Feed;
   return OpeningGame&&feed!=null&&!feed.Closed&&System.Threading.Volatile.Read(ref feed.Frames)>0;
 }}
 string StartupStatus{get{
#if !FOURTH
   if(stopRequested)return "正在停止…";
   string phase=p.Preparing;
   int done,goal;
   string beat=p.LiveBeat;
   string pulse=DescribeProgress(beat,out done,out goal);
   if(beat.StartsWith("IDLE ")&&pulse.Length>0)return pulse;
   if(phase.Length>0)return phase;
   if(pulse.Length>0)return pulse;
#endif
   if(!p.Live)return "正在准备游戏文件和存档副本…";
   if(!CanShowFeed)return "正在启动游戏，等候双屏画面…";
   if(page==3&&AutoNameReady)return "正在进入新游戏并自动起名…";
   return page==3?"正在进入新游戏…":"正在跳过片头、读取游戏存档…";
 }}
 void PrepareCompanion(){
  controllerOpen=true;
  deskTimer=new Timer{Interval=180};
  deskTimer.Tick+=(s,e)=>{
   if(suiteAway||!Visible||IsDisposed||Disposing||workspace==null||workspace.IsDisposed)return;
#if !FOURTH
   if(paneExitWork.HasValue){ContinuePaneExit();if(IsDisposed||Disposing)return;}
#endif
   if(p.Live && (gamePane==null||!gamePane.Visible)&&CanShowFeed)SyncCompanion();
   else if(gamePane!=null&&gamePane.Visible){
    if(!p.Live&&!busy)gamePane.Hide();
    else gamePane.RefreshMode(false);
   }
   if(busy)workspace.RefreshRun();
  };
  Shown+=(s,e)=>{deskTimer.Start();SyncCompanion();};
  FormClosed+=(s,e)=>{
   deskTimer.Stop();deskTimer.Dispose();
   if(gamePane!=null&&!gamePane.IsDisposed)gamePane.Dispose();
  };
 }
 void SyncCompanion(){
  if(suiteAway||openingPane||!Visible||IsDisposed||Disposing||!IsHandleCreated||deskTimer==null)return;
  if(!p.Live){if(!busy&&gamePane!=null&&gamePane.Visible)gamePane.Hide();return;}
  if(!CanShowFeed&&(gamePane==null||!gamePane.Visible))return;
  openingPane=true;
  try{
   if(gamePane==null||gamePane.IsDisposed)gamePane=new GamePane(this);
   if(!gamePane.Visible){gamePane.Place();if(suiteRequest!=null&&TopLevelControl is Form)gamePane.Show((Form)TopLevelControl);else gamePane.Show();}
   gamePane.RefreshMode(true);
  }finally{openingPane=false;}
 }
 void ShowGamePane(){
  if(!p.Live)return;
  SyncCompanion();
  if(gamePane==null||gamePane.IsDisposed)return;
  if(gamePane.WindowState==FormWindowState.Minimized)gamePane.WindowState=FormWindowState.Normal;
  gamePane.Activate();gamePane.BringToFront();
  if(ds.Enabled)ds.Focus();
 }
 void ReleaseGameKeys(){
  padBits=0;
  if(dsPad!=null&&!dsPad.IsDisposed)dsPad.CancelPress();
#if FOURTH
  if(p.Live&&!busy&&!IsDisposed)PumpDisplay();
#else
  mask=0;
  if(p.Live&&!busy&&!IsDisposed)Tick();
#endif
 }

 sealed class GamePane:Form {
  readonly Window app;
  readonly Panel strip;
  readonly Label state;
  readonly Button keys,save,close;
  readonly MenuStrip topMenu;
  bool placing,fullscreen;
  Rectangle normalBounds;
  FormBorderStyle normalStyle;
  string mode;
  int GenNumber { get {
#if FOURTH
   return 4;
#else
   return 5;
#endif
  }}
  public GamePane(Window w){
   app=w;
   Name="GameWindow";Text="游戏画面";Icon=w.Icon;Font=Skin.Font(10);
   StartPosition=FormStartPosition.Manual;AutoScaleMode=AutoScaleMode.None;
   MinimumSize=new Size(344,535);BackColor=Skin.C(0x131d2d);
   DoubleBuffered=true;KeyPreview=true;
   topMenu=new MenuStrip{BackColor=Color.White,ForeColor=Skin.Ink,Font=Skin.Font(9),Dock=DockStyle.Top};
   var optMenu=new ToolStripMenuItem("选项");
   var spdMenu=new ToolStripMenuItem("加速");
   foreach(int mul in new[]{1,2,4,8,0}){
    int m=mul;
    var item=new ToolStripMenuItem(m==0?"不限速":m+" 倍");
    item.Click+=(s,e)=>{
     foreach(ToolStripMenuItem mi in spdMenu.DropDownItems)mi.Checked=mi==item;
     UnifiedSettings.Current.ManualSpeed=m;
     UnifiedSettings.Current.Save();
     if(w.p.Live){
      try{
       System.IO.File.WriteAllText(w.p.PathIn("manual-speed-mult"),m.ToString());
       System.IO.File.WriteAllText(w.p.PathIn("auto-speed-mult"),UnifiedSettings.Current.AutoSpeed.ToString());
      }catch{}
     }
    };
    item.Checked=UnifiedSettings.Current.ManualSpeed==m;
    spdMenu.DropDownItems.Add(item);
   }
   optMenu.DropDownItems.Add(spdMenu);
   topMenu.Items.Add(optMenu);
   Controls.Add(topMenu);
   MainMenuStrip=topMenu;
   strip=new Panel{BackColor=Color.White};
   state=new Label{BackColor=Color.White,ForeColor=Skin.Ink,TextAlign=ContentAlignment.MiddleCenter};
   Controls.Add(strip);strip.Controls.Add(state);
#if GEN345 && !SIX_DESK
   VisibleChanged+=(s,e)=>{if(!Visible&&w.workspace!=null)w.workspace.InvalidateCatch();};
#endif
   strip.Controls.AddRange(new Control[]{w.continueBalls,w.ballChoice,w.catchNow});
   Controls.Add(w.ds);Controls.Add(w.pad);
   keys=NewButton("虚拟按键",()=>{app.controllerOpen=!app.controllerOpen;app.ReleaseGameKeys();RefreshMode(true);if(w.ds.Enabled)w.ds.Focus();});
   save=NewButton("一键导出",()=>{
    if(w.busy)return;
    w.Activate();
#if FOURTH
    w.TryAction(w.QuickExport);
#else
    w.Safe(w.Export);
#endif
   });
   close=NewButton("关闭游戏",()=>{
    if(w.busy||w.p.Held)w.StopOrResume();
    else w.CloseGameFromPane();
   });
   ResizeEnd+=(s,e)=>{if(!fullscreen&&WindowState==FormWindowState.Normal)UnifiedSettings.SaveWindowRect("Gen"+GenNumber,Bounds);};
   SizeChanged+=(s,e)=>{if(WindowState==FormWindowState.Minimized)w.ReleaseGameKeys();else RefreshMode(true);};
   Activated+=(s,e)=>{if(w.p.Live&&!w.p.Held&&!w.busy&&w.ds.Enabled)w.ds.Focus();};
   Deactivate+=(s,e)=>{if(!w.IsDisposed&&!w.Disposing)w.ReleaseGameKeys();};
   FormClosing+=(s,e)=>{
    if(!fullscreen&&WindowState==FormWindowState.Normal)UnifiedSettings.SaveWindowRect("Gen"+GenNumber,Bounds);
    if(e.CloseReason!=CloseReason.UserClosing||w.IsDisposed||w.Disposing)return;
#if !FOURTH
    if(w.hostExitWork==w.workId||w.closing||w.confirmingClose){e.Cancel=true;return;}
#endif
    e.Cancel=true;
    if(w.busy){
#if FOURTH
       WindowState=FormWindowState.Minimized;
#else
       w.StopForPaneExit();
#endif
       return;
    }
    if(w.p.Live)w.BeginInvoke((Action)w.CloseGameFromPane);else Hide();
   };
   // The same drag/drop path checks the save and asks before replacing a live game.
   AllowDrop=true;
   DragEnter+=(s,e)=>w.ForwardDragEnter(e);
   DragDrop+=(s,e)=>w.ForwardDragDrop(e);
  }
  Button NewButton(string text,Action action){
   var b=new Button{Text=text,Font=Skin.Font(10,true),FlatStyle=FlatStyle.Flat,TabStop=false,
       BackColor=Color.White,ForeColor=Skin.Ink,UseVisualStyleBackColor=false,Cursor=Cursors.Hand};
   b.FlatAppearance.BorderSize=0;b.Click+=(s,e)=>action();Controls.Add(b);return b;
  }
  public void Place(){
   var saved=UnifiedSettings.LoadWindowRect("Gen"+GenNumber);
   if(saved.HasValue){
    Bounds=saved.Value;
    return;
   }
   var area=Screen.FromControl(app).WorkingArea;
   int width=Math.Min(470,Math.Max(352,Math.Min(area.Height/2,area.Width/3)));
   int height=Math.Min(area.Height,Math.Max(540,Math.Min(978,area.Height-24)));
   if(area.Height<MinimumSize.Height)MinimumSize=new Size(330,area.Height);
   var owner=(app.TopLevelControl as Form)??app;
   var parent=owner.Bounds;
   // Unified Spec 3: Default emulator window sits to the LEFT of Shiny Pilot.
   int left=parent.Left-area.Left,right=area.Right-parent.Right;
   int x=left>=width?parent.Left-width:right>=width?parent.Right:area.Left;
   if(Math.Max(left,right)<width&&owner.WindowState==FormWindowState.Normal&&area.Width-width>=Math.Max(920,owner.MinimumSize.Width)){
    int remain=area.Width-width;
    owner.SetBounds(area.Left+width,Math.Max(area.Top,parent.Top),Math.Min(parent.Width,remain),Math.Min(area.Height,parent.Height));
    x=area.Left;
   }
   int y=Math.Max(area.Top,Math.Min(area.Bottom-height,app.Top+(app.Height-height)/2));
   Bounds=new Rectangle(Math.Max(area.Left,Math.Min(area.Right-width,x)),y,width,height);
  }
  void ToggleFullscreen(){
   if(!fullscreen){
    normalBounds=Bounds;normalStyle=FormBorderStyle;
    FormBorderStyle=FormBorderStyle.None;
    Bounds=Screen.FromControl(this).Bounds;
    fullscreen=true;
   }else{
    FormBorderStyle=normalStyle;
    Bounds=normalBounds;
    fullscreen=false;
   }
   RefreshMode(true);
  }
  public void RefreshMode(bool reflow){
   if(placing||IsDisposed||Disposing||app.IsDisposed||app.Disposing||WindowState==FormWindowState.Minimized)return;
   bool manual=app.p.Live&&!app.busy&&!app.p.Held;
   string status=app.sessionSaving?"正在游戏内保存":app.OpeningGame?"正在进入游戏":app.busy?"自动操作中":app.p.Held?"已暂停":"手动操作";
   bool waiting=false;
#if !FOURTH
   waiting=app.p.Live&&!app.busy&&!app.p.Responsive;
   if(waiting){manual=false;status="未响应";}
#endif
   string next=status+app.controllerOpen+app.GameCanStop+app.stageTitle.Text;
   if(!reflow&&mode==next)return;
   mode=next;placing=true;
   try{
    Text="游戏画面  ·  "+app.workspace.PaneVersion+"  ·  "+status;
    int w=ClientSize.Width,h=ClientSize.Height;
    int menuH=topMenu!=null&&topMenu.Visible?topMenu.Height:0;
    strip.SetBounds(0,menuH,w,46);
    bool catching=manual&&app.ballChoice!=null;
    bool useStrip=true;
#if GEN345 && !SIX_DESK
    bool inMain=app.workspace!=null&&app.workspace.CaptureInMain;
    useStrip=!inMain;strip.Visible=useStrip;
    catching=catching&&!inMain;
#endif
    app.continueBalls.Visible=false;
    app.ballChoice.Visible=app.catchNow.Visible=catching;
    state.Visible=!catching;
    if(catching){
     int bw=Math.Min(112,Math.Max(90,(w-22)/3));
     app.ballChoice.SetBounds(8,7,w-24-bw,32);
     app.catchNow.SetBounds(w-bw-8,6,bw,34);
     app.catchNow.Enabled=true;app.catchNow.BackColor=Skin.C(0xffcf42);app.catchNow.ForeColor=Skin.Ink;
    }else{
     state.Bounds=strip.ClientRectangle;state.Text=waiting?"等待模拟器恢复响应…":app.OpeningGame?app.StartupStatus:app.busy?app.runCaption:"已暂停，选好目标后可在主窗口开始刷取。";
    }
    int buttonY=h-46,bw3=(w-32)/3;
    keys.SetBounds(9,buttonY,bw3,36);save.SetBounds(keys.Right+7,buttonY,bw3,36);close.SetBounds(save.Right+7,buttonY,w-save.Right-16,36);
    keys.Text=app.controllerOpen?"收起按键":"虚拟按键";
    save.Enabled=manual&&app.exportNow.Enabled;keys.Enabled=!app.busy;
    close.Enabled=app.busy?app.GameCanStop:app.p.Live;
    close.Text=app.busy?"停止":app.p.Held?"恢复手动":"关闭游戏";
    close.BackColor=app.busy?Skin.C(0xb93838):Color.White;
    close.ForeColor=app.busy?Color.White:Skin.Ink;
    int ph=app.controllerOpen?Math.Min(Math.Max(106,(w+29)/3),Math.Min(166,h/4)):0;
    int y0=menuH+(useStrip?53:7),bottom=buttonY-8;
    app.ds.SetBounds(7,y0,w-14,Math.Max(100,bottom-y0-ph));
    app.ds.Visible=true;app.ds.Enabled=manual;
    app.pad.Visible=app.controllerOpen;app.pad.Enabled=manual;
    if(app.controllerOpen)app.pad.SetBounds(9,bottom-ph,w-18,ph);
   }finally{placing=false;}
  }
  static bool KeyMatches(Keys actual,string name,Keys fallback){
   Keys parsed;
   if(string.IsNullOrWhiteSpace(name)||!Enum.TryParse(name,true,out parsed))parsed=fallback;
   return actual==parsed;
  }
  protected override bool ProcessCmdKey(ref Message msg,Keys key){
   GameKeys.SyncFromUnified();
   var cfg=UnifiedSettings.Current;
   if(KeyMatches(key,cfg.KeyFullscreen,Keys.F11)){ToggleFullscreen();return true;}
   if((key==Keys.Escape||KeyMatches(key,cfg.KeyStop,Keys.F10))&&app.busy){app.StopOrResume();return true;}
   if(KeyMatches(key,cfg.KeyPause,Keys.F6)){app.Activate();return true;}
   if(app.ds.Focused&&(Array.IndexOf(GameKeys.Keyboard,key&Keys.KeyCode)>=0||key==Keys.Space))return true;
   return base.ProcessCmdKey(ref msg,key);
  }
  protected override bool ProcessKeyPreview(ref Message m){
#if !FOURTH
   if(app.ds.Focused&&(m.Msg==256||m.Msg==257)){
    GameKeys.SyncFromUnified();
    Keys code=(Keys)(int)m.WParam;int bit=code==Keys.Space?12:Array.IndexOf(GameKeys.Keyboard,code);
    if(bit>=0){if(m.Msg==256)app.mask|=1<<bit;else app.mask&=~(1<<bit);return true;}
   }
#endif
   return base.ProcessKeyPreview(ref m);
  }
 }
 void ForwardDragEnter(DragEventArgs e){OnDragEnter(e);}
 void ForwardDragDrop(DragEventArgs e){OnDragDrop(e);}
}
