using System;
using System.IO;
using System.Windows.Forms;
using System.Drawing;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Reflection;
using System.Text;

static class Program {
 [DllImport("user32")]static extern bool SetProcessDPIAware();
 [STAThread]static void Main(string[] args){
   SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
#if GEN3456
   SuiteLibrary.Configure();
#endif
Directory.CreateDirectory(DB.Store);
   var window=new Pilot();
   if(args.Length==2&&args[0]=="--id")window.OpenID(Array.IndexOf(DB.Games,args[1]));
   if(args.Length>=2&&args[0]=="--fixed")window.OpenFixed(Array.IndexOf(DB.Games,args[1]),args.ElementAtOrDefault(2),args.ElementAtOrDefault(3));
#if GEN3456
   window.StartSuite(args);
#endif
   Application.Run(window);
 }
}
partial class Pilot:UI {
 int v=3,page=0;
 Route selected;
 Save save;
 string rom,root;
 Filter filter=new Filter();
 IReadOnlyList<Target> rows=new List<Target>();
 bool building,launched;
 volatile bool busy;
 volatile bool paused,exit,opened,fast,entering,cancelEntry,preparingGame;
 QuickEntry entry;
 string lastScentHit;
 volatile int keys;
 volatile short ax,ay;
 volatile bool pointer;
 volatile int px,py;
 bool gameFocus,resumeFocus;
 Retro game;
 readonly NativeDock3DS docking=new NativeDock3DS();
 System.Windows.Forms.Timer dockTimer;
 Hunt hunt;
 ChainForm chainWindow;
 VideoFrame source;
 Thread worker;
 readonly ConcurrentQueue<Action> jobs=new ConcurrentQueue<Action>();
 readonly object pictureLock=new object();
 VideoFrame next,spare;
 Bitmap backBuffer;
 string log{get{return Path.Combine(DB.Store,"目标记录.tsv");}}
 public Pilot():this(3,0,false){}
 Pilot(int initialGame,int initialTask,bool english):this(initialGame,initialTask,english,false){}
 IEnumerator<int> startupSteps;
 Pilot(int initialGame,int initialTask,bool english,bool staged){
   startupSteps=BuildTaskWindow(initialGame,initialTask,english).GetEnumerator();
   Disposed+=(s,e)=>{
     if(startupSteps==null)return;
     startupSteps.Dispose();startupSteps=null;
     tips.Dispose();
     if(ball!=null&&ball.Image!=null)ball.Image.Dispose();
     deskTitle.Dispose();smallRow.Dispose();regularRow.Dispose();
   };
   if(!staged)while(!AdvanceDesk()){}
 }
 // Called only by the owner STA, synchronously for independent tests or in
 // short, interruptible batches for the shared workbench.
 public bool AdvanceDesk(){
   if(startupSteps==null)return true;
   if(startupSteps.MoveNext())return false;
   startupSteps.Dispose();startupSteps=null;return true;
 }
 IEnumerable<int> BuildTaskWindow(int initialGame,int initialTask,bool english){
   v=initialGame;
   KeyPreview=true;AllowDrop=true;
   foreach(var n in BuildLayoutSteps())yield return n;
   yield return 10;
#if GEN3456
   if(english){
      suiteRegion="us";building=true;
      try{trainerLang.SelectedIndex=Array.IndexOf(NameKeys.Languages,2);}finally{building=false;}
   }
#endif
   screen.MouseDown+=(s,e)=>{if(!opened||paused||busy)return;ReleaseKeys();ActiveControl=null;gameFocus=true;screen.Capture=true;PointAt(e);};
   screen.MouseMove+=(s,e)=>{if(screen.Capture&&gameFocus)PointAt(e);};
   screen.MouseUp+=(s,e)=>{pointer=false;screen.Capture=false;};
   Deactivate+=(s,e)=>{resumeFocus=gameFocus;padBits=0;ReleaseKeys();};
   Activated+=(s,e)=>{if(resumeFocus&&ActiveControl==null)FocusGame();resumeFocus=false;};
   WatchInput(this);
   yield return 11;
   DragEnter+=(s,e)=>{if(!launched&&e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
   DragDrop+=(s,e)=>{try{Import(((string[])e.Data.GetData(DataFormats.FileDrop))[0]);}catch(Exception ex){Warn(this,ex.Message);}};
   FormClosed+=(s,e)=>{
     if(dockTimer!=null){dockTimer.Stop();dockTimer.Dispose();dockTimer=null;}
     docking.Reset();
     lock(pictureLock){next=spare=null;}
     if(screen.Image!=null)screen.Image.Dispose();if(backBuffer!=null)backBuffer.Dispose();source=null;
   };
   FormClosing+=ClosingApp;
   Resize+=(s,e)=>{Arrange();Invalidate(true);};Change(initialTask,null);
 }
 public void OpenFixed(int index,string number=null,string place=null){
   if(index<0||index>=DB.Games.Length)return;
   var matches=Route.All.Where(r=>r.Task==1&&r.V==index&&r.Number.ToString()==number&&
       (string.IsNullOrEmpty(place)||r.Place.EndsWith(place,StringComparison.Ordinal))).ToArray();
   version.SelectedIndex=index;Change(1,matches.Length==1?matches[0]:null);
 }
 public void OpenID(int index){
   if(index<0||index>=DB.Games.Length)return;
   version.SelectedIndex=index;Change(3,null);
 }
 void NewIDWindow(){
   if(busy)return;
#if GEN3456
   if(suiteRequest!=null){
      // ConfirmGameClose keeps the prior play/pause state when the user cancels.
      if(launched&&(!ConfirmGameClose()||!StopSuiteGame()))return;
      suiteRequest(6,null);
      return;
   }
#endif
   if(opened&&!paused)Toggle();
#if GEN3456
   SuiteLibrary.OpenId(v);
#else
   Process.Start(Application.ExecutablePath,"--id "+DB.Games[v]);
#endif
 }
 void WatchInput(Control owner){
    foreach(Control c in owner.Controls){
       if(c==screen)continue;
       c.MouseDown+=(s,e)=>ReleaseKeys();
       c.Enter+=(s,e)=>{if(c is TextBoxBase||c is NumericUpDown||c is ComboBox||c is DataGridView)ReleaseKeys();};
       WatchInput(c);
    }
 }
 void ReleaseKeys(){held.Clear();keys=0;ax=ay=0;fast=pointer=gameFocus=false;}
 void PointAt(MouseEventArgs e){px=Math.Max(0,Math.Min(399,400*e.X/screen.Width));py=Math.Max(0,Math.Min(479,480*e.Y/screen.Height));pointer=py>=240;}
 protected override bool ProcessCmdKey(ref Message msg,Keys keyData){
    if(keyData==(Keys.Control|Keys.F)&&!busy){Safe(()=>{if(page==1)FindTarget();else Tools(0);});return true;}
    if(keyData==Keys.F6){if(opened&&!busy)Toggle();return true;}
    if(gameFocus&&opened&&!paused&&!busy){Key(keyData&Keys.KeyCode,true);return true;}
    return base.ProcessCmdKey(ref msg,keyData);
 }
 protected override void OnKeyDown(KeyEventArgs e){if(opened&&gameFocus&&!paused&&!busy){Key(e.KeyCode,true);e.Handled=true;}else base.OnKeyDown(e);}
 protected override void OnKeyUp(KeyEventArgs e){Key(e.KeyCode,false);base.OnKeyUp(e);}
 HashSet<Keys> held=new HashSet<Keys>();
 void Key(Keys key,bool down){
   if(!gameFocus){held.Clear();return;}
   if(down)held.Add(key);else held.Remove(key);
   int k=0;var bindings=new[]{Keys.Z,Keys.A,Keys.Back,Keys.Enter,Keys.Up,Keys.Down,Keys.Left,Keys.Right,Keys.X,Keys.S,Keys.Q,Keys.W};
   for(int i=0;i<bindings.Length;i++)if(held.Contains(bindings[i]))k|=1<<i;
   fast=held.Contains(Keys.Space);int speed=held.Contains(Keys.ShiftKey)?12500:31500;
   ax=(short)(speed*((held.Contains(Keys.L)?1:0)-(held.Contains(Keys.J)?1:0)));
   ay=(short)(speed*((held.Contains(Keys.K)?1:0)-(held.Contains(Keys.I)?1:0)));keys=k;
 }
 void Tools(int index){
   if(index==0){
     if(busy)return;
     using(var a=new Atlas(v,"",save==null?2:save.Player.Language))if(a.ShowDialog(this)==DialogResult.OK){
       var r=a.Selected;
       if(r.V!=v){if(launched||save!=null){Warn(this,"当前存档或游戏版本不同。可以查看其他版本，选择目标需先导入对应版本。");return;}version.SelectedIndex=r.V;}
       if(SiteReview.Catalogue(r,GuideLanguage)!="")return;
       Change(r.Task,r);
       if(r.FromField||r.Berry||r.Smash){wantedWild=r.Number;if(!ActionsOpen){ShowReview();Buttons();return;}desc.Text=r.Title+"  ·  "+r.DisplayKind+"  ·  "+r.Place;hint.Text="只列 "+r.Title+" 的目标。"+r.TrialHint;}
     }
   }else if(index==1){
      if(!File.Exists(log)){Warn(this,"还没有记录。选中结果后点「记录目标帧」。");return;}
      using(var f=new UI{Text="目标记录   ·   "+log,Size=new Size(950,520)}){
        var text=new TextBox{Multiline=true,ReadOnly=true,Dock=DockStyle.Fill,BackColor=Color.White,ScrollBars=ScrollBars.Both,WordWrap=false,Text=string.Join("\r\n\r\n",File.ReadLines(log).Reverse())};f.Controls.Add(text);f.ShowDialog(this);
      }
   }else if(index==2){showOnTool=!showOnTool;PlaceKeyGuide();}
   else Process.Start("explorer.exe","\""+(root??DB.Store)+"\"");
 }
 void Log(string what,Target t,string more){
    if(t==null&&what=="已选目标")return;
    Directory.CreateDirectory(DB.Store);
    string title=hunt==null?selected.ToString():hunt.RecordSource(selected,t);
    if(what=="执行结果"&&hunt!=null&&t!=null&&t.Path!=null&&!string.IsNullOrEmpty(hunt.RodReport))
       more+="  ｜  试竿记录 "+hunt.RodReport;
    File.AppendAllText(log,string.Join("\t",new[]{DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),DB.Games[v],title,what,t==null?"":t.Summary,hunt==null?"":hunt.RecordKey(t),more.Replace("\r"," ").Replace("\n"," ")})+"\r\n",new UTF8Encoding(true));
    if(what=="已选目标")Status("目标已保存到「目标记录」。记录的帧只适用于本次读取点。");
 }
 void Status(string s){message.Text=runStatus.Text=s;tips.SetToolTip(message,s);if(busy){DisplayProgress();if(ReadingScent&&!compact)sectionTitle.Text=hunt.CalibrationProgress;}}
 void DisplayProgress(){
    var words=message.Text.Replace(",","").Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
    int done,total;
    runTrack.Visible=false;
    if(words.Length>0&&words[words.Length-1].EndsWith("%")&&int.TryParse(words[words.Length-1].TrimEnd('%'),out done)&&done>=0&&done<=100){
       runTrack.Visible=true;runFill.Size=new Size(Math.Max(1,runTrack.Width*done/100),6);
    }else if(words.Length>=4&&words[2]=="/"&&int.TryParse(words[1],out done)&&int.TryParse(words[3],out total)&&total>0){
       runTrack.Visible=true;runFill.Size=new Size(Math.Max(1,(int)Math.Min(runTrack.Width,(long)runTrack.Width*done/total)),6);
    }
 }
 void Post(Action a){if(!exit&&IsHandleCreated)try{BeginInvoke(a);}catch(InvalidOperationException){}}
 void Tell(string text){Post(()=>Status(text));}
 void PickSave(){using(var d=new OpenFileDialog{Title="选择游戏内 main 存档",Filter="游戏内存档|main;*.sav;*.main|全部文件|*.*"})if(d.ShowDialog(this)==DialogResult.OK)Import(d.FileName);}
 void Import(string path){
#if GEN3456
    if(launched||busy){Status("请先停止任务并关闭当前游戏，再导入存档。");return;}
    int source=Gen34Save.Generation(path);
    if(source!=6){SwitchGeneration(source,path);return;}
#endif
    var data=Save.Read(path);if(chainWindow!=null&&!chainWindow.IsDisposed)chainWindow.Close();if(data.Player.V!=v)version.SelectedIndex=data.Player.V;save=data;
    profile.Text=data.Player.ToString()+"   ·   "+data.Player.LanguageText+" · "+data.Player.ConsoleText+"   ·   队伍 "+data.Count+" / 6    ·    点击查看";
    if(page==3)Change(1,null);else SelectRoute(selected);Buttons();Status("存档校验通过，将使用独立副本。");
    if(GameReady())Launch();else PickRom();
 }
 bool GameReady(){
    if(rom==null&&BundledGames.Enabled){
       var added=AppDomain.CurrentDomain.GetData("ShinyPilot.Local."+DB.Games[v]) as string;
       if(!String.IsNullOrEmpty(added)&&File.Exists(added)){
          if(GameImage.Inspect(added).Version!=v)throw new InvalidDataException("游戏文件已变化，请重新添加对应版本。");
          rom=added;
       }
    }
    if(rom!=null||BundledGames.Enabled)return true;
    rom=Locate();return rom!=null;
 }
 string Locate(){
    string picked=AppDomain.CurrentDomain.GetData("ShinyPilot.Local."+DB.Games[v]) as string;
    if(!String.IsNullOrWhiteSpace(picked)&&File.Exists(picked)){
       try{if(GameImage.Inspect(picked).Version==v)return picked;}
       catch(IOException){}catch(UnauthorizedAccessException){}catch(InvalidDataException){}
    }
    return null;
 }
 void PickRom(){
    using(var d=new OpenFileDialog{Title="选择自备的未加密游戏",Filter="3DS 游戏|*.cci;*.3ds;*.cxi;*.cia"})if(d.ShowDialog(this)==DialogResult.OK){
      int index=DB.Version(d.FileName);if(save!=null&&save.Player.V!=index)throw new Exception("当前存档和游戏版本不同。");
      if(index!=v)version.SelectedIndex=index;
      rom=d.FileName;AppDomain.CurrentDomain.SetData("ShinyPilot.Local."+DB.Games[v],rom);var rememberLocal=AppDomain.CurrentDomain.GetData("ShinyPilot.RememberLocal") as Action<string,string>;if(rememberLocal!=null)rememberLocal(DB.Games[v],rom);
      if(save!=null)Launch();else Status("已选择 "+DB.Titles[v]+"，请导入存档或选择独立新游戏。");
    }
 }
 void NewGame(bool lookup=false){
    if(launched||busy)return;
    if(HasName){GetName();ReadCriteria();}
    if(!GameReady()){var old=save;save=null;try{PickRom();}finally{save=old;}}
    if((rom==null&&!BundledGames.Enabled)||launched)return;
    if(lookup&&(v<2||!HasName||!HasIdRequest))throw new Exception("请检查游戏版本、目标编号和主角名。");
    pendingName=HasName?GetName():null;
    if(pendingName!=null)ReadCriteria();
    pendingLookup=lookup;
    if(lookup)lookupWatch=Stopwatch.StartNew();
    save=null;profile.Text="独立新游戏 · 未保存";Change(3,null);Launch();}
 int newLanguage;
 // Retain only an explicit choice across "another new game" in this process.
 // Imported trainers never supply defaults for later games.
 static ConsolePlace lastChosenPlace=null;
 ConsolePlace preferredPlace=lastChosenPlace,newPlace;
 ConsolePlace SelectedPlace{get{return preferredPlace??ConsolePlace.Default(ChosenLanguage);}}
 void Launch(){
    if(launched||rom==null&&!BundledGames.Enabled)return;
    IDisposable permit=null;
#if SIX_DESK
    // The host also owns the Alola session. A paused session is still live.
    var claim=AppDomain.CurrentDomain.GetData("ShinyPilot.Resident.Console6") as Func<IDisposable>;
    if(claim!=null){
       try{permit=claim();}
       catch(InvalidOperationException e){Status(e.Message);return;}
    }
#endif
    try{
       root=null;
       newLanguage=save!=null?0:ChosenLanguage;
       newPlace=save!=null?null:SelectedPlace;
       entering=save!=null;cancelEntry=false;preparingGame=true;paused=false;
       runCaption=entering?"正在进入存档":"正在打开游戏";launched=true;busy=true;Buttons();Status("正在准备 "+DB.Titles[v]+"，会优先使用本机已有文件。");
       worker=new Thread(()=>Loop(permit)){IsBackground=true};worker.SetApartmentState(ApartmentState.STA);worker.Start();
    }catch{
       if(permit!=null)permit.Dispose();
       preparingGame=entering=busy=launched=false;
       Buttons();throw;
    }
 }
 void Loop(IDisposable permit){
    Retro session=null;
    string failure=null;
    try{
#if STANDALONE
      NativeRuntime.Initialize();
#endif
      Func<bool> stopping=()=>exit||cancelEntry;
      if(stopping())throw new OperationCanceledException();
      string path=rom==null?BundledGames.Prepare(v,Tell,stopping):GameImage.Prepare(rom,v,Tell,stopping);
      if(stopping())throw new OperationCanceledException();
      // Keep path probes, directory creation and the isolated save copy off
      // the UI thread. The launcher owns this session until it is closed.
      root=DB.Session();
      // OR/AS and X/Y update the trainer's country from CFG when saving.
      // Match the imported trainer before copying the game into a new SD.
      var place=save==null?newPlace:ConsolePlace.FromSave(save.Player);
      int consoleLanguage=save==null?newLanguage:place==null?0:save.Player.Language;
      ConsoleLocale.Prepare(root,consoleLanguage,place);
      if(save!=null){
         string main=DB.SavePath(root,v);
         Directory.CreateDirectory(Path.GetDirectoryName(main));
         DB.Fresh(main,save.Bytes);
         DB.Fresh(Path.GetDirectoryName(main)+".metadata",new byte[]{0,0,4,0,1,0,0,0,1,0,0,0,1,0,0,0});
      }
      if(stopping())throw new OperationCanceledException();
      session=game=new Retro{Resolution=highResolution?2:1,NewLanguage=consoleLanguage,Place=place,NativeVersion=v};
      Tell("正在启动原版 Azahar · "+DB.Titles[v]+"…");
      session.Open(path,root);
      if(stopping())throw new OperationCanceledException();
      Post(()=>{
         if(dockTimer==null){
            dockTimer=new System.Windows.Forms.Timer{Interval=120};
            dockTimer.Tick+=(ds,de)=>{
               var owner=TopLevelControl as Form??this;
               if(!exit&&opened&&game!=null&&game.PilotWindow!=null&&!suiteAway)
                  docking.Follow(owner,game.PilotWindow);
            };
         }
         dockTimer.Start();
      });
      if(save==null&&v>=2)boot=IdBoot.Capture(session,PaintFrame);
      if(stopping())throw new OperationCanceledException();
      opened=true;preparingGame=false;
      string entryStatus=null;
      if(entering){
         Post(()=>{Buttons();});
         session.PilotWindow.Lock(true);
         try{
            entry=new QuickEntry(game,v,PaintFrame,Tell,()=>cancelEntry||exit);
            entryStatus=entry.Enter();
         }finally{
            try{session.PilotWindow.Lock(false);}catch{}
         }
      }
      var naming=pendingName;paused=naming!=null||cancelEntry;
      string apiNote=session.PilotWindow!=null
         ? ("实际渲染："+GraphicsProbe.ApiLabel(session.PilotWindow.ActualApi)+
            (string.IsNullOrEmpty(session.PilotWindow.ActualGpu)?"":" ("+session.PilotWindow.ActualGpu+")")+
            (session.PilotWindow.UsedFallback?" · "+session.PilotWindow.FallbackMessage:""))
         : "";
      Post(()=>{
         entering=false;busy=false;pendingName=null;
         if(save==null)WatchFirstSave();
         if(naming!=null){if(pendingLookup)RunFastId(naming,filter);else PrepareIdList(naming);return;}
         if(page!=3)ShowGameIfNeeded();Buttons();RefreshPlace();
         if(entryStatus!=null){if(!paused)FocusGame();Status(entryStatus+(apiNote.Length>0?"  ["+apiNote+"]":""));return;}
         Status((page==3?(v>=2?"填好名字后直接点「开始刷取」，无需操作游戏。":"选好开场语言、形象和名字，点「开始刷取」列出 ID。"):"原版 Azahar 窗口已就绪，可直接手动游玩。点「一键导出」保存并导出。")+(apiNote.Length>0?"  ["+apiNote+"]":""));
      });
      var clock=Stopwatch.StartNew();long nextTick=0;
      long sampleTick=0;
      using(var wait=new FrameWait())while(!exit){
        if(session.PilotWindow!=null&&session.PilotWindow.Ended){
           failure="原版 Azahar 窗口已关闭。进度副本保存在 "+root;
           exit=true;break;
        }
        Action action;if(jobs.TryDequeue(out action)){action();nextTick=clock.ElapsedTicks;continue;}
        if(paused){Thread.Sleep(5);nextTick=clock.ElapsedTicks;continue;}
        if(!fast&&clock.ElapsedTicks<nextTick){wait.Sleep(nextTick-clock.ElapsedTicks);continue;}
        nextTick=Math.Max(clock.ElapsedTicks-Stopwatch.Frequency/30,nextTick)+Stopwatch.Frequency/60;
        if(fast)nextTick=clock.ElapsedTicks;
        // Native Azahar handles keyboard/gamepad/touch/video directly.
        // Only sample a frame periodically when BattleWatch or Wild catch UI needs it.
        bool needSample=Volatile.Read(ref watching)!=null||(page==0&&save!=null);
        int sampleEvery=UnifiedSettings.Current.PerfTier>=UnifiedSettings.TierLow?60:30;
        bool doCapture=needSample&&(++sampleTick%sampleEvery==0);
        game.Step(0,doCapture);
        if(doCapture&&game.Updated){
           PaintFrame();
           CheckBattle();
        }
        TrackTransition();
      }
    }catch(OperationCanceledException){
       failure="已停止准备游戏，原存档未改动。";
    }catch(Exception ex){
       failure="打开或运行失败。"+ex.Message+" 请重新载入。";
    }finally{
       opened=false;
       // Release the worker's own native context before enabling a retry.
       try{
          if(session!=null)session.Close();
       }
       catch(Exception ex){if(failure==null)failure="关闭游戏时出错。"+ex.Message;}
       finally{if(permit!=null)permit.Dispose();}
       Post(()=>{
          if(dockTimer!=null){dockTimer.Stop();}
          docking.Reset();
          if(failure!=null||exit){
             preparingGame=entering=cancelEntry=paused=busy=launched=false;pendingName=null;
             if(chainWindow!=null&&!chainWindow.IsDisposed)chainWindow.Close();
             if(game==session)game=null;
             boot=null;entry=null;
             exit=false;
#if SIX_DESK
             SuiteHideScreen();
#endif
             if(failure!=null)Status(failure);
             Buttons();
          }
       });
    }
 }
 // Keep the latest complete raw frame. Only the UI thread creates and paints display bitmaps.
 void PaintFrame(){
    var f=game.Frame;if(f==null||exit)return;
    bool schedule;
    lock(pictureLock){
       if(exit)return;
       schedule=next==null;
       if(schedule){next=spare;spare=null;}
       next=f.Copy(next);
    }
    if(schedule)Post(ShowFrame);
 }
 void ShowFrame(){
    VideoFrame frame;lock(pictureLock){frame=next;next=null;}
    if(frame==null||exit||screen.IsDisposed)return;
    try{
      if(backBuffer==null||backBuffer.Size!=frame.Size){
         if(backBuffer!=null)backBuffer.Dispose();
         backBuffer=new Bitmap(frame.Width,frame.Height,System.Drawing.Imaging.PixelFormat.Format32bppRgb);
      }
      frame.WriteBitmap(backBuffer);
#if SIX_DESK
      if(workspace!=null)workspace.ObserveBalls6(frame);
#endif
      var old=screen.Image as Bitmap;screen.Image=backBuffer;backBuffer=old;
      // The message pump coalesces redundant previews without blocking input.
      if(screen.Visible&&WindowState!=FormWindowState.Minimized)screen.Invalidate();
    }finally{lock(pictureLock){spare=frame;}}
 }
 void Submit(Action job,Action done,Action<Exception> problem=null){
    Interlocked.Exchange(ref watching,null);
    ReleaseKeys();padBits=0;paused=true;busy=true;Status("");preview=false;expanded=false;Buttons();
    jobs.Enqueue(()=>{
       bool locked=false;
       try{
        game.Touch=false;game.StickX=game.StickY=0;
        if(game.PilotWindow!=null){
           game.PilotWindow.Lock(true);locked=true;
           if(game.Frame==null)game.Step(0,true);
        }
        job();
        if(locked&&game.PilotWindow!=null){game.PilotWindow.Lock(false);locked=false;}
        Post(()=>{busy=false;done();Buttons();});
       }catch(Exception e){
        if(locked&&game!=null&&game.PilotWindow!=null)try{game.PilotWindow.Lock(false);}catch{}
        Console.Error.WriteLine(e);
        Post(()=>{busy=false;if(hunt!=null&&hunt.ScentHit!=null)lastScentHit=hunt.ScentHit;InvalidateRead();BindScentArea();Status(e.Message);if(problem!=null)problem(e);Buttons();});
       }
    });
 }
 void ReadHere(){
   if(CanReadArea&&!HelperOnly28&&selected.CanRead){RefreshAreaAndThen(ReadVerifiedHere);return;}
   ReadVerifiedHere();
 }
 void ReadVerifiedHere(){
   if(!read.Enabled||busy||!ActionsOpen)return;
   if(DirectTid&&CanBeginId){BeginId();return;}
   if(!ready&&rows.Count>0){Status("已完成这次操作，请恢复手动并确认现场。");return;}
   if(page==3&&ready){
     if(!dirty&&Current!=null&&Current.Wait>0)Execute();
     else if(HasIdRequest&&HasName)LookupCriteria();
     return;
   }
   if(CanBeginId&&HasName){BeginId();return;}
   if(selected.CanRead)ReadCriteria();
   // The emulator cannot move while the menu is paused. Once all species
   // have been verified, reapply the current criteria to that exact read.
   if(LocatedScent&&paused&&hunt.MissingSpecies.Length==0&&hunt.SameScentRead){
      RefreshRows();return;
   }
   if(ready&&paused&&(hunt.HasTrial||hunt.HasNursery)){RefreshRows();return;}
   int axis=0;
   if(selected.Directional&&selected.CanRead){
      if(!selected.Approach){
         // Unified Spec 5.1: Grass / walking defaults directly to left-right oscillation without modal direction dialog.
         axis=128;
      }else{
         bool heldPause=paused;paused=true;ReleaseKeys();padBits=0;
         using(var dialog=new UI{Text="选择靠近方向",StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(428,154),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}){
            var note=LabelOn(dialog,10);note.SetBounds(18,9,396,78);
            note.Text=selected.TrialHint;
            int column=0;
            foreach(int key in new[]{16,32,64,128,0}){
              var button=Btn(dialog,"",()=>{axis=key;dialog.Close();},key==128);
              button.Text=key==16?"向上":key==32?"向下":key==64?"向左":key==128?"向右":"取消";
              button.SetBounds(12+(column++)*82,98,74,37);
            }
            dialog.ShowDialog(this);
         }
         if(axis==0){paused=heldPause;return;}
      }
   }
   int requested=LocatedScent?hunt.Species:selected.Scent?wantedWild:0;
   lastScentHit=null;
   runCaption=selected.Scent?"正在校准甜甜香气并列出目标帧":"读取当前位置";
   if(page==2&&!opened){Assist();return;}
   if(!selected.CanRead){
     if(page!=0&&!selected.Battle){Assist();return;}
     InvalidateRead();string info="";
     Submit(()=>{var s=State.Decode(game.Snapshot());info=s.Report(selected.Kind=="群战"?5:1,selected.Number);},()=>{
        Status("仅读取已开战的对手记录。此来源暂不支持自动推进。");
        Log("战斗记录",null,info);Warn(this,info);
     });return;
   }
   InvalidateRead();hunt=new Hunt(game,v,Tell,PaintFrame);
   if(Visit)hunt.BindReview(selected,save,fieldPlace);
   bool wasPaused=paused;
   State field=null;
   Submit(()=>{
     if(game.PilotWindow!=null)game.Step(0,true);
     if(game.Frame==null)throw new Exception("请等待双屏显示。");
     source=game.Frame.Copy();
     if(selected.Scent){
        var active=hunt;
        if(active.SaveMap()&&!Hunt.ScentMenu(source,save.Player.Language)){
           Tell("正在读取当前地图和群战种类…");
           var now=State.Decode(game.Snapshot());
           if(active.Stop)throw new OperationCanceledException("已停止读取，未按键。");
           if(!SamePlayer(now.Player,save.Player))throw new Exception("现场训练家与存档不符，未识别地点。");
           field=now;return;
        }
        active.ReadScentTable(selected,save,source,points=>{
           var list=new ScentRows(points,requested,filter);
           Post(()=>{
              if(!busy||hunt!=active)return;
              AcceptRows(list,manualTarget);
           });
        });
        active.Species=requested;
     }else if(page==2){
        hunt.ReadNursery(selected,save);
     }else if(selected.Calibrate){
        hunt.ReadTrial(selected,save,axis);
        if(hunt.HasWild){hunt.Wanted=wantedWild;hunt.SeekWild(false);}
     }
     else hunt.Read(selected.Number);
     if(page!=2&&selected.Task!=3&&!selected.Scent&&!selected.Calibrate)hunt.RestoreImage(source);
   },()=>{
      if(field!=null){ShowFieldHordes(field,wasPaused);return;}
      if(LocatedScent){SetScentResult();if(rows is ScentRows){AcceptRows(rows,manualTarget);return;}}
      if(hunt.HasNursery)desc.Text=hunt.PairText+"  ·  领蛋已校准";
      else if(hunt.HasWild)desc.Text=hunt.WildTitle;
      else if(hunt.HasTrial)desc.Text=selected.Kind+"  ·  实测 "+DB.Name(hunt.Species)+"  ·  已校准";
      if(page==3)ShowTrainer();RefreshRows();
   },e=>{var changed=e as SiteChangedException;if(changed!=null&&page==0){AcceptPlace(changed.Observed);DescribeRoute(selected);}else ShowReadProblem(e);});
 }
 void Execute(){
    var t=Current;if(dirty||busy||t==null||hunt==null||!hunt.Ready||!ActionsOpen||!MatchingRead)return;
    runCaption=page==3?"正在刷取表里 ID":"正在刷取"+(t.P==null?selected.Title:DB.Name(t.P.Species));
    string text="";
    string backupPath=null;
    if(page==2)hunt.HatchAfterPickup=false;
    Submit(()=>{
      text=hunt.Execute(t,source);
      if(text!=null&&text.StartsWith("已命中")&&game!=null&&game.PilotWindow!=null){
         try{
            uint titleId=(uint)(v==0?0x00055d00:v==1?0x00055e00:v==2?0x0011c400:0x0011c500);
            uint pid=t.P!=null?t.P.PID:t.Id;
            backupPath=game.PilotWindow.Backup(titleId,pid);
            if(t.P!=null&&t.P.Shiny){
               Bitmap shot=null;
               try{
                  if(game.Frame!=null){
                     shot=new Bitmap(game.Frame.Width,game.Frame.Height,System.Drawing.Imaging.PixelFormat.Format32bppRgb);
                     game.Frame.WriteBitmap(shot);
                  }
               }catch(Exception){}
               using(shot){
                  ShinyArchive.RecordShinyHit(6,DB.Games[v],DB.Titles[v],t.P.Species,DB.Name(t.P.Species),
                     DB.Natures[t.P.Nature],string.Join("/",t.P.IV),t.P.PID,t.P.EC,"闪光",shot,backupPath);
               }
            }
         }catch(Exception){}
      }
    },()=>{
      if(!string.IsNullOrEmpty(backupPath))text+="  即时备份已生成："+backupPath;
      FinishTarget(t,text);
    },e=>{
      if(page==1||page==2)ShowReadProblem(e,true);
    });
 }
 void FinishTarget(Target t,string text){
      if(hunt!=null&&hunt.ScentHit!=null)lastScentHit=hunt.ScentHit;
      if(page==2&&hunt!=null&&hunt.CanRefilterEgg&&t.Egg!=null&&t.Egg.SecondTiming){
         manualTarget=null;detail.Text="";
         desc.Text=hunt.PairText+"  ·  首蛋已保留，第二颗待领";
         AcceptRows(new List<Target>(),null);
      }
      if((page==1||page==2)&&!ready)ShowFieldResult(t,text);
      Status(text);Log("执行结果",t,text);
      // Unified Spec 5.6: ONLY after target egg is formally received & verified, ask whether to hatch immediately.
      if(page==2&&hunt!=null&&hunt.LastEggState!=null&&text!=null&&text.StartsWith("已命中并核对")){
         if(MessageBox.Show(TopLevelControl,"已正式领到并核实目标蛋！\r\n是否立即一键孵化？","一键孵化",
               MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes){
            string hatchText="";
            var h=hunt;
            runCaption="正在一键孵化目标蛋";
            Submit(()=>{hatchText=h.HatchReceivedEgg();},()=>{Status(hatchText);Log("一键孵化",t,hatchText);});
            return;
         }
         Status(text+"  已交还手动，请自行孵化并保存。");
      }
      if(page==3&&text.StartsWith("已命中")){
         verifiedID=t.Id;verifiedName=hunt.Start.Player.WithId(t.Id);boot=null;
#if SIX_DESK
         directIdResult=t;
#endif
         profile.Text=text+"   ·   待游戏内保存";NameHint();
         if(v>=2)SaveVerifiedId();else Status(text+"。点「继续游戏」，能走动时点「一键导出」。");
      }
 }
 void Toggle(){
   if(!opened||busy)return;
   padBits=0;ReleaseKeys();paused=!paused;
   if(!paused){
      ClearAssistant28("已恢复手动，请回到指定画面后重新读取。");
      MarkRowsStale();
      if(selected.Scent){
         selected=Route.Horde(v);
         desc.Text=selected.Title+"  ·  "+ScentMap.Auto+"  ·  "+Flag(selected);
         hint.Text=ScentHelp(selected);BindScentArea();DescribeRoute(selected);
      }
      ShowGameIfNeeded();gameFocus=true;ActiveControl=null;
   }
   if(page==3)NameHint();
   Status(paused?"已暂停，可单帧或读取现场。":staleRows?"已恢复手动（原预测表已失效，请重新读取）。":lastScentHit!=null?lastScentHit+"。请保留它，避免群攻。":NeedsFirstSave&&verifiedID.HasValue?SaveKeys:"已恢复手动操作。");Buttons();
 }
 void Cancel(){if(preparingGame){cancelEntry=true;Status("正在停止准备游戏…");return;}if(entering){cancelEntry=true;Status("正在停止快速进入…");return;}var active=exporting??hunt;if(active!=null&&busy){if(active.WritingSave){Status("正在等待游戏写入完成，请勿关闭。");return;}active.Stop=true;Status("正在停止…");}}
 void Single(){if(opened&&!busy){ClearAssistant28("已单帧推进，请重新读取。");InvalidateRead();if(selected.Scent){filter=new Filter{Max=filter.Max};DisplayFilter();}BindScentArea();Submit(()=>{game.Step(0,true);PaintFrame();},()=>Status("已推进一帧。"));}}
 void Info(){
    Save shown=save;
    if(!busy&&root!=null&&File.Exists(DB.SavePath(root,v))){
        try{shown=SavedProgress();}catch(PendingSaveException){}
    }
    string note=shown==null?"本局还没有正式存档。":shown.Summary;
    if(shown==null&&verifiedName!=null)note+="\r\n"+verifiedName+"\r\n"+verifiedName.LocaleText;
    if(shown!=null&&shown.Player.Language==1&&(shown.Player.ConsoleRegion!=0||shown.Player.Country!=1))
       note+="\r\n这份存档的游戏语言为日语，主机或国家地区在日本以外。导入会保留原资料。";
    Warn(this,note+"\r\n\r\n"+(rom??(BundledGames.Enabled?"内置游戏 · "+DB.Titles[v]:"尚未选择游戏"))+"\r\n"+(idOutput??root??""));
 }
 void ReadRadar(Action<State> applyRadar){
    ReadAssistant28("宝可追踪",applyRadar);
 }
 void Assist(){
   if(selected.Chain){
      if(!CanAssist28)return;
      if(chainWindow==null||chainWindow.IsDisposed){
        chainWindow=new ChainForm(selected,save,ReadRadar,fieldPlace,()=>ReadAssistant28("图鉴导航",null));
        AttachFishing28(chainWindow);
        chainWindow.KeyPreview=true;
        chainWindow.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.F6&&opened&&!busy){Toggle();e.Handled=true;}};
        chainWindow.Show(TopLevelControl??this);
      }else chainWindow.Activate();
      return;
   }
   if(page==2){Warn(this,Nursery.Check(save,selected,ready&&hunt.HasNursery?hunt.Start:null));return;}
   if(!opened){Info();return;}
   InvalidateRead();string note="";
   Submit(()=>{var s=State.Decode(game.Snapshot());note=s.Player+"\r\nMT 游标 "+s.Index+" / 624    TinyMT [0→3] "+new Tiny(s.Tiny);},
     ()=>{Status(note);Log("现场快照",null,note);});
 }
 bool ConfirmGameClose(){
    bool wasPaused=paused;
    paused=true;padBits=0;ReleaseKeys();
    if(MessageBox.Show(TopLevelControl??this,DB.Titles[v]+" · 关闭会失去未保存的进度。请确认已保存并导出。\r\n点「取消」或按 Esc 返回当前游戏。","关闭本次游戏？",MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.OK)return true;
    paused=wasPaused;
    if(!paused){FocusGame();Status("已取消关闭，键盘可直接操作游戏。");}
    return false;
 }
 void ClosingApp(object sender,FormClosingEventArgs ev){
    if(busy&&worker!=null&&worker.IsAlive){Cancel();ev.Cancel=true;return;}
    if(opened&&!ConfirmGameClose()){ev.Cancel=true;return;}
    if(game!=null&&game.PilotWindow!=null)game.PilotWindow.ConfirmedClose=true;
    exit=true;Cancel();if(worker!=null)worker.Join(6000);
 }
}
