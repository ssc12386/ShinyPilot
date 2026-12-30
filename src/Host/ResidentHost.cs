using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Text;
using System.Linq;
using System.Collections.Generic;

[assembly:AssemblyTitle("Shiny Pilot · 第三至第七世代")]
[assembly:AssemblyProduct("Shiny Pilot")]
[assembly:AssemblyDescription("内部合编候选 · 第三至第七世代")]
[assembly:AssemblyVersion("1.0.14.36")]
[assembly:AssemblyFileVersion("1.0.14.36")]

internal sealed partial class ResidentHost : Form {
 internal const string Caption="Shiny Pilot · 第三至第七世代";
 const string EarlierCaption="Shiny Pilot · 三四五六代乱数工具";
 static readonly string[] names={"","","","第三世代","第四世代","第五世代","第六世代","第七世代"};
 static readonly string home=AppDomain.CurrentDomain.BaseDirectory;
 internal static string QA {get{return Environment.GetEnvironmentVariable("SHINYPILOT_QA_ROOT");}}
 internal static string Data {get{return Path.Combine(home,"组件");}}
 static readonly string lastFile=Path.Combine(String.IsNullOrEmpty(QA)?Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData):QA,"ShinyPilotCombined","Suite","last.txt");
 static readonly Stopwatch clock=Stopwatch.StartNew();
 internal static void Trace(string message){
    if(String.IsNullOrEmpty(QA))return;
    try{lock(clock)File.AppendAllText(Path.Combine(QA,"suite.log"),clock.ElapsedMilliseconds+"  "+message+Environment.NewLine,Encoding.UTF8);}catch{}
 }
 internal sealed class Module {
    internal int Generation;
    internal Control Body;
    internal SessionPlan Setup;
    internal Func<string,string,string> Send;
    internal Func<string,object,object> Bind;
    internal int RefreshPending,Top,ScrollX;
    internal string ScrollVersion;
    internal string Call(string op,string value=null){return Send(op,value)??"";}
    internal bool Live{get{return Call("live")=="1";}}
    internal bool Busy{get{return Call("busy")=="1";}}
 }
 readonly Dictionary<int,Module> pages=new Dictionary<int,Module>();
 internal int Current{get;private set;}
 internal Module Active {get{Module m;return pages.TryGetValue(Current,out m)?m:null;}}
 bool moving,closing,disposedOnce,closeAfterSwitch;
 bool waitingForEmptyDesk;
 // Read from the GBA interpreter thread. Mapping a Tk window may otherwise
 // remove capture from an open generation picker on its first click.
 volatile bool choosingGeneration;
 internal bool ExitRequested {get{return closing||closeAfterSwitch||closingPage!=0||stoppingFifth!=null||disposedOnce;}}
 int pending;
 volatile int closingPage;
 Module stoppingFifth;
 readonly Panel view=new Panel{Dock=DockStyle.Fill,BackColor=Color.FromArgb(246,246,245)};
 readonly ProgressStrip strip=new ProgressStrip();
 string startupSave;
 int initial;
 internal bool Switching {get{return moving;}}
 internal string Failure="";
 internal Module Page(int n){Module m;return pages.TryGetValue(n,out m)?m:null;}
 readonly string[] gameChoice={"","","","","","","2",""};
 internal static int ReadLast(){
    try{int i;if(File.Exists(lastFile)&&new FileInfo(lastFile).Length<=8&&Int32.TryParse(File.ReadAllText(lastFile),out i)&&i>=3&&i<=7)return i;}catch{}
    return 6;
 }
 void Remember(){
    if(Current<3||Current>7)return;
    try{Directory.CreateDirectory(Path.GetDirectoryName(lastFile));File.WriteAllText(lastFile,Current.ToString(),new UTF8Encoding(false));}catch{}
 }
 internal static void Configure(){
    AppDomain.CurrentDomain.SetData(ConsoleLease.SixthKey,new Func<IDisposable>(()=>ConsoleLease.Acquire(6)));
    foreach(string n in new[]{"34","345","3456","34567"})Environment.SetEnvironmentVariable("SHINYPILOT_GEN"+n,"1");
    foreach(string n in new[]{Gen34Save.Key,Gen34Save.View,"SHINYPILOT_PICKER","SHINYPILOT_GEN34_SAVE"})Environment.SetEnvironmentVariable(n,null);
    var library=Path.Combine(Data,"本机游戏库.bin");
    if(!String.IsNullOrEmpty(QA)){
       Directory.CreateDirectory(QA);
       string local=Environment.GetEnvironmentVariable("SHINYPILOT_TEST_LIBRARY");
       if(!string.IsNullOrEmpty(local)&&File.Exists(local))library=Path.GetFullPath(local);
    }
    if(!File.Exists(library))throw new FileNotFoundException("请将「组件」目录和主程序放在同一目录，再重新打开。");
    Environment.SetEnvironmentVariable("SHINYPILOT_GAME_LIBRARY",library);
    Trace("configured "+Process.GetCurrentProcess().Id);
    OpenTaskLibrary();
 }
 internal ResidentHost(int start,string path){
    if(start<3||start>7)throw new ArgumentOutOfRangeException("start");
    initial=start;startupSave=path;
    Text=Caption;Name="ShinyPilotDesk";
    AutoScaleMode=AutoScaleMode.None;
    DoubleBuffered=true;BackColor=view.BackColor;KeyPreview=true;
    Font=new Font("Microsoft YaHei UI",14,FontStyle.Regular,GraphicsUnit.Pixel);
    using(var stream=typeof(ResidentHost).Assembly.GetManifestResourceStream("ui.pilot.ico"))
       if(stream!=null)using(var logo=new Icon(stream,32,32))Icon=(Icon)logo.Clone();
    var area=Screen.PrimaryScreen.WorkingArea;
    StartPosition=FormStartPosition.Manual;
    ClientSize=new Size(Math.Min(1240,area.Width-32),Math.Min(820,area.Height-50));
    Location=new Point(area.Left+(area.Width-Width)/2,area.Top+Math.Max(0,Math.Min(32,(area.Height-Height)/3)));
    MinimumSize=SizeFromClientSize(new Size(Math.Min(880,ClientSize.Width),Math.Min(575,ClientSize.Height)));
    Controls.Add(view);Controls.Add(strip);
    // DockStyle.Fill skips hidden panels. Give the embedded desktop time
    // to reflow while another generation is still in the foreground.
    view.ClientSizeChanged+=(s,e)=>{
       if(gba==null||gba.Panel.IsDisposed||gba.Panel.Visible||WindowState==FormWindowState.Minimized)return;
       var bounds=view.ClientRectangle;
       if(bounds.Width>=300&&bounds.Height>=200)gba.Panel.Bounds=bounds;
    };
    strip.BringToFront();
    view.Paint+=(s,e)=>{
       if(Active!=null)return;
       using(var head=new SolidBrush(Color.FromArgb(36,38,43)))e.Graphics.FillRectangle(head,0,0,view.Width,65);
       using(var brand=new Font("Microsoft YaHei UI",22,FontStyle.Bold,GraphicsUnit.Pixel))
          TextRenderer.DrawText(e.Graphics,"Shiny Pilot",brand,new Point(28,16),Color.White);
       TextRenderer.DrawText(e.Graphics,Failure.Length>0?Failure:"正在准备"+names[initial]+"工作台…",Font,view.ClientRectangle,Color.FromArgb(82,94,113),TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.WordBreak);
    };
    SaveDrop.Attach(this,RouteSave);
    FormClosed+=(s,e)=>EndPerformance(); Shown+=(s,e)=>{StartPerformance();Trace("host shown "+Handle);BeginInvoke((Action)(()=>Navigate(initial,startupSave)));
#if HAS_STANDBY && SESSION_SETUP && !LOCAL_IMPORT
       if(!LowResource&&initial==3&&String.IsNullOrEmpty(startupSave)&&Environment.ProcessorCount>=4)
           BeginGba(Warm(3),"jp");
#endif
    };
    Deactivate+=(s,e)=>{if(Active!=null&&!Active.Body.IsDisposed)Active.Call("blur");};
    FormClosing+=ClosingDesk;
    FormClosed+=(s,e)=>{StopIdleMonitor();if(gba!=null)gba.CancelWarm();DisposeUnvisited();Remember();Trace("host closed");};
 }
 internal void RouteSave(string save){
    try{
       if(String.IsNullOrWhiteSpace(save))return;
       int n=Gen34Save.Generation(save);
       Navigate(n,Path.GetFullPath(save));
    }catch(Exception ex){Report(ex);}
 }
 internal void Request(int gen,string path){
    if(IsDisposed||Disposing||closing)return;
    BeginInvoke((Action)(()=>Navigate(gen,path)));
 }
 void Report(Exception error){
    Exception x=error.GetBaseException();
    Failure=x.Message;Trace("FAIL "+error);view.Invalidate();
    if(String.IsNullOrEmpty(QA))MessageBox.Show(this,Failure,"Shiny Pilot",MessageBoxButtons.OK,MessageBoxIcon.Information);
 }
 static Assembly LoadModule(int n,int readers){
    if(n==7)return LoadSeventh();
    string file=Path.Combine(Data,"ShinyPilot.Gen"+n+".dll");
    using(var f=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read,1048576,FileOptions.SequentialScan)){
       if(f.Length!=Parts.Sizes[n])throw new IOException(names[n]+"组件大小不正确。");
#if DESK_DIRECTORY
       try{ResidentVerifier.Check(f,n,Parts.Hashes[n],readers);}
       catch(InvalidDataException e){throw new IOException(names[n]+"组件校验不通过。",e);}
#else
       using(var sha=new SHA256Cng()){
          if(BitConverter.ToString(sha.ComputeHash(f)).Replace("-","")!=Parts.Hashes[n])throw new IOException(names[n]+"组件校验不通过。");
       }
#endif
       // LoadFile uses the explicit path. The independent DS assemblies can
       // have identical managed names and are never resolved by simple name.
       return Assembly.LoadFile(file);
    }
 }
 // Only the instance owning the named mutex starts this work. The foreground
 // module is validated while WinForms creates the top-level window.
 static Task<Assembly>[] starting;
 static Task<Assembly> ReadModule(int n,bool foreground=false){
    int readers=Environment.ProcessorCount<4?1:foreground?(Environment.ProcessorCount>=6?4:3):2;
    return Task.Run(()=>{var code=LoadModule(n,readers);Trace("module ready "+n);return code;});
 }
 static void QueueInitial(int gen,string file){
    var tasks=new Task<Assembly>[8];
    #if HAS_STANDBY && SESSION_SETUP
    bool early=String.IsNullOrEmpty(file)&&Environment.ProcessorCount>=4;
    // Initial JIT was already scheduled during WinForms setup.
    tasks[gen]=ReadModule(gen,!early);
    // The first selection shares Warm(3); PrepareControllers schedules it on idle.
#else
    tasks[gen]=ReadModule(gen,true);
#endif
#if HAS_STANDBY
#if !SESSION_SETUP
    if((gen>=4&&gen<=6)&&String.IsNullOrEmpty(file)&&Environment.ProcessorCount>=4)
       tasks[3]=ReadModule(3);
#endif
#endif
    starting=tasks;
 }
 readonly Task<Assembly>[] assemblies=Interlocked.Exchange(ref starting,null)??new Task<Assembly>[8];
 Task<Assembly> Warm(int n){
    if(assemblies[n]==null||assemblies[n].IsFaulted)
       assemblies[n]=ReadModule(n,moving&&pending==n);
    return assemblies[n];
 }
#if HAS_STANDBY
 // Validate heavy Gen 6 assets on the same read task a direct request will
 // use. UI creation and all game I/O still wait for an actual selection.
 bool sixthQueued;
 async void ReadSixthWhenFree(){
    if(LowResource||sixthQueued||assemblies[6]!=null||Environment.ProcessorCount<4||!String.IsNullOrEmpty(startupSave))return;
    sixthQueued=true;
    try{
       await Task.Delay(220);
       for(int i=0;i<32;i++){
          if(LowResource||!CanPrime||assemblies[6]!=null||Active==null||Active.Busy||Active.Live)return;
          if(CanPrepare&&!assemblies.Any(task=>task!=null&&!task.IsCompleted)){
             await Warm(6);
             return;
          }
          await Task.Delay(90);
       }
    }catch(Exception ex){Trace("preload 6 "+ex.GetBaseException().Message);}
 }
#endif
 bool warmed;
 async void Preload(){
    if(warmed)return;
    warmed=true;
    // Keep speculative reads sequential. An explicit user request can always
    // start immediately and will share the same validation task.
    foreach(int n in new[]{3,4,5,6}){
       if(n==Current)continue;
       try{
          // Let the 3DS loader finish warming its core and give an immediate
          // import priority over speculative GBA/DS disk reads.
          await Task.Delay(Current==6&&n==3?1600:120);
          while(!IsDisposed&&!Disposing&&!closing&&(moving||Active!=null&&(Active.Busy||Active.Live)))
             await Task.Delay(450);
          if(IsDisposed||Disposing||closing)return;
          var code=await Warm(n);
          if(n==3&&gba==null&&!moving&&!closing&&!IsDisposed&&!Disposing&&Active!=null&&!Active.Busy&&!Active.Live)
             WarmGba(code,Active.Call("nav").StartsWith("us:")?"us":"jp");
       }catch(Exception e){Trace("preload "+n+" "+e.GetBaseException().Message);}
    }
 }
 Module Managed(Assembly code,int n,string nav){
    Environment.SetEnvironmentVariable(Gen34Save.View,nav);
    Form form=null;
    try{
      var type=code.GetType(n==6?"Pilot":"Window",true);
      form=n==6?(Form)type.GetMethod("CreateDesk").Invoke(null,null):(Form)Activator.CreateInstance(type);
      return MountManaged(form,type,n);
    }catch{if(form!=null)form.Dispose();throw;}
    finally{Environment.SetEnvironmentVariable(Gen34Save.View,null);}
 }
 Module MountManaged(Form form,Type type,int n){
      form.TopLevel=false;form.ShowInTaskbar=false;form.FormBorderStyle=FormBorderStyle.None;
      form.MinimumSize=Size.Empty;form.MaximumSize=Size.Empty;
      form.StartPosition=FormStartPosition.Manual;form.Bounds=view.ClientRectangle;
      form.Dock=DockStyle.Fill;form.Name="Gen"+n;
      var api=(Func<string,string,string>)type.GetMethod("BindDesk").Invoke(form,new object[]{new Action<int,string>(Request)});
      var m=new Module{Generation=n,Body=form,Send=api};
      ConnectWorkbench(m,type);
      view.Controls.Add(form);
      form.FormClosed+=(s,e)=>OnChildClosed(m);
      return m;
 }
 [DllImport("user32.dll",EntryPoint="EnableWindow")]static extern bool SetInput(IntPtr handle,bool on);
 [DllImport("user32.dll",EntryPoint="IsWindowEnabled")]static extern bool HasInput(IntPtr handle);
 // A managed Enabled change repaints every descendant of the former DS
 // page. For an idle fifth-generation page block only its parent HWND.
 // The title bar stays interactive. Live games keep the full hold path.
 IntPtr HoldInput(Module prior,int target,string save){
    if(prior==null||(prior.Setup==null&&(target!=3||prior.Generation!=5))||save!=null||prior.Busy||prior.Live||
       !view.Enabled||!view.IsHandleCreated)return IntPtr.Zero;
    var handle=view.Handle;
    if(!HasInput(handle))return IntPtr.Zero;
    SetInput(handle,false);
    return HasInput(handle)?IntPtr.Zero:handle;
 }
 void RestoreInput(ref IntPtr blocked){
    var handle=blocked;
    blocked=IntPtr.Zero;
    if(handle==IntPtr.Zero||view.IsDisposed||!view.IsHandleCreated||view.Handle!=handle)return;
    SetInput(handle,true);
    if(!HasInput(handle)){
       // Recover the WinForms state if native enable was not accepted.
       view.Enabled=false;view.Enabled=true;
    }
 }
 internal async void Navigate(int n,string save=null){
    if(n<3||n>7||closing||stoppingFifth!=null||IsDisposed)return;
    if(ExitRequested||Disposing)return;
    Module prior=Active;
    if(moving||prior!=null&&prior.Busy){
       Trace("blocked busy");
       if(save!=null)Report(new InvalidOperationException("请等当前操作完成或先停止任务，再导入存档。"));
       return;
    }
    if(save!=null)try{
       if(Gen34Save.Generation(save)!=n)throw new InvalidDataException("存档格式不适用。");
       if(prior!=null&&Current==n&&prior.Setup==null){
          var why=prior.Call("save",save);
          if(why!="")throw new InvalidOperationException(why);
          return;
       }
    }catch(Exception e){Report(e);return;}
    if(bench!=null)bench.Flush();
    var pendingPlan=Page(n)==null?null:Page(n).Setup;
    bool connect=pendingPlan!=null&&(save!=null||pendingPlan.Waiting!=null);
    string operation=connect?pendingPlan.Waiting:null;
    bool reset=prior!=null&&prior.Setup==null&&n==6&&Current==6;
    if(prior!=null&&Current==n&&!reset&&!connect)return;
    bool left=false;
    IntPtr blocked=IntPtr.Zero;
    long began=clock.ElapsedMilliseconds;
    try{
      Failure="";moving=true;pending=n;
      Trace("switch "+Current+" -> "+n+" hwnd="+Handle);
      string nav=prior==null?"jp:1:":prior.Call("nav");
      var state=nav.Split(':');
      if(state.Length!=3)throw new InvalidDataException("未取得当前页面信息。");
      if(prior!=null)gameChoice[Current]=state[2];
      if(state[1]=="3"&&save!=null)state[1]="1";
      nav=state[0]+":"+state[1]+":"+(gameChoice[n]??"");
      Module next=reset?null:Page(n);
      if(connect){nav=pendingPlan.Navigation;next=null;}
      bool setup=next==null&&!connect&&!reset&&CanPlan(n,nav,save);
      // Pause before any asynchronous load. Even a first visit to another
      // generation must not consume additional manual gameplay frames.
      if(prior!=null&&!reset){
         string why=prior.Call("leave");
         if(why!="")throw new InvalidOperationException(why);
         left=true;
         Trace("held "+Current);
      }
      if(setup){
         // Only code in the host can run while setting up a search. Verify
         // the engine in parallel and use this same task before any access.
         CheckSetupEngine(n);
         next=CreatePlan(n,nav);pages[n]=next;
      }else if(next==null){
         blocked=HoldInput(prior,n,save);
         if(blocked==IntPtr.Zero){
            if(prior!=null&&!standby.ContainsKey(n))view.Enabled=false;
         }
         strip.Begin();
         waitingForEmptyDesk=save==null&&!reset;
#if HAS_STANDBY
         if(waitingForEmptyDesk&&prior==null&&n>=4&&n<=6&&Environment.ProcessorCount>=4&&gba==null){
            // Start the foreground validation first. The GBA STA can then
            // prepare the other desk during initial layout.
            var initialModule=Warm(n);
            if(!LowResource&&!initialModule.IsFaulted)try{BeginGba(Warm(3),EffectiveNavigation(nav,3).StartsWith("us:")?"us":"jp");}
            catch(Exception ex){Trace("standby GBA start "+ex.GetBaseException().Message);}
         }
#endif
         Assembly code=await Warm(n);if(prior==null)PrimeDesk(n,nav);
         if(IsDisposed||Disposing||closing)return;
         if(n==3){
            next=await CreateGba(code,nav);
            if(IsDisposed||Disposing||disposedOnce)return;
         }
         else if(n==7)next=Seventh(code);
          
#if HAS_STANDBY && SESSION_SETUP
         else next=await TakeController(code,n,nav);
#else
         else next=TakeManaged(code,n,nav);
#endif
         waitingForEmptyDesk=false;
         if(!reset&&!connect)pages[n]=next;
      }
      if(IsDisposed||Disposing||closing)return;
      if(!view.Enabled)view.Enabled=true;
      view.SuspendLayout();
      try{
         if(reset||connect)pages[n]=next;
         Current=n;
         next.Body.Bounds=view.ClientRectangle;
         bool sameSurface=prior!=null&&prior.Body==next.Body;
         // Keep options panes below the permanent shared editor, buttons and
         // result grid. Moving one pane saves a z-order change per shared HWND.
         if(!sameSurface&&view.Controls.GetChildIndex(next.Body)!=view.Controls.Count-1)
            next.Body.SendToBack();
         if(!next.Body.Visible)next.Body.Show();
         if(prior!=null&&!sameSurface)prior.Body.Hide();
         RestoreInput(ref blocked);
         next.Call("enter",nav);
         UseWorkbench(next);
      }catch{
         next.Body.Hide();
         if(prior!=null){Current=prior.Generation;pages[Current]=prior;prior.Body.SendToBack();prior.Body.Show();}
         else Current=0;
         if(bench!=null)bench.Attach(prior);
         throw;
      }finally{view.ResumeLayout(true);}
      left=false;
      if(n==3&&next.Setup==null)await gba.WaitForPaint();
      if(n==3&&next.Setup==null&&Active==next&&!IsDisposed&&!Disposing)bench.RefreshSafe();
      if(connect&&!ExitRequested){
         await TransferPlan(next,pendingPlan);
         if(!String.IsNullOrEmpty(operation)&&!ExitRequested)BeginInvoke(new Action(()=>FinishOption(next,operation)));
      }
      if(reset)prior.Call("close");
      if(save!=null){
         var why=next.Call("save",save);
         if(why!="")throw new InvalidOperationException(why);
      }
      Trace("entered "+n+" hwnd="+Handle+" ms="+(clock.ElapsedMilliseconds-began));
#if HAS_STANDBY && SESSION_SETUP
      if(!warmed){warmed=true;settledAt=clock.ElapsedMilliseconds;BeginInvoke(new Action(PrepareSettings));}
#else
      settledAt=clock.ElapsedMilliseconds;if(!warmed){warmed=true;BeginInvoke(new Action(QueueDesks));}
#if HAS_STANDBY
      if(prior==null&&save==null&&n!=6)ReadSixthWhenFree();
#endif
#endif
    }catch(Exception ex){
       RestoreInput(ref blocked);
       if(!view.IsDisposed&&!view.Enabled)view.Enabled=true;
       if(IsDisposed||Disposing||disposedOnce)return;
       if(left&&prior!=null)try{prior.Call("enter");}catch(Exception back){Trace("resume "+back);}
       Report(ex);
    }finally{
       if(connect)pendingPlan.Waiting=null;
       moving=false;pending=0;waitingForEmptyDesk=false;
       if(!ExitRequested&&Active!=null)WorkbenchChanged(Active);
       RestoreInput(ref blocked);
       if(!view.IsDisposed&&!view.Enabled)view.Enabled=true;
       if(!strip.IsDisposed)strip.End();
       // A click on X during initial loading or the first switch belongs to
       // this transition only. Finish layout before asking to close games.
       if(closeAfterSwitch&&!IsDisposed&&!Disposing&&IsHandleCreated){
          BeginInvoke(new Action(()=>{
             if(!closeAfterSwitch||IsDisposed||Disposing)return;
             closeAfterSwitch=false;
             Close();
          }));
       }
    }
 }
 void OnChildClosed(Module m){
    Trace("closed page "+m.Generation+" pending="+closingPage+" closing="+closing);
    if(Page(m.Generation)!=m)return;
    pages.Remove(m.Generation);
    if(closingPage==m.Generation){
       closingPage=0;
       if(!closing&&!IsDisposed&&IsHandleCreated)BeginInvoke(new Action(Close));
    }
 }
 // Poll only the work item the user tried to close. Keep the UI responsive
 // while Lua finishes its command or the bridge times out. The second Close
 // takes the normal confirmation path, including Cancel for unsaved progress.
 async void CloseAfterStop(Module m){
    if(stoppingFifth!=null)return;
    stoppingFifth=m;
    string ticket=null;
    try{
       ticket=m.Call("work");
       int current=Current;
       Trace("stop before close gen5 work="+ticket);
       var watch=Stopwatch.StartNew();
       do{
          await Task.Delay(110);
          if(IsDisposed||Disposing||!IsHandleCreated||m.Body.IsDisposed||Page(5)!=m||Current!=current||
             moving||ticket!=m.Call("work"))return;
          if(!m.Busy){
             stoppingFifth=null;
             Trace("stop complete gen5 work="+ticket);
             Close();
             return;
          }
       }while(watch.Elapsed.TotalSeconds<60);
       Trace("still stopping gen5 work="+ticket);
    }catch(Exception ex){if(!IsDisposed&&!Disposing)Report(ex);}
    finally{
       if(stoppingFifth==m)stoppingFifth=null;
       if(ticket!=null&&!m.Body.IsDisposed&&Page(5)==m){
          try{m.Call("releaseClose",ticket);}catch(Exception ex){Trace("release close "+ex.Message);}
       }
    }
 }
 // A failed asynchronous game shutdown leaves its page alive. The child
 // keeps the game, so release only this close request and wait for a new X.
 int pendingExitId;
 async void ObserveDsExit(Module m){
    int gen=m.Generation;
    int id=++pendingExitId;
    try{
       for(;;){
          await Task.Delay(110);
          if(id!=pendingExitId||IsDisposed||Disposing||disposedOnce||closingPage!=gen||
             Page(gen)!=m||m.Body.IsDisposed)return;
          if(m.Call("closing")=="1")continue;
          if(gen==5&&!m.Live)return; // FormClosed finishes a normal shutdown.
          if(m.Busy)continue;
          if(id!=pendingExitId||closingPage!=gen||Page(gen)!=m||m.Body.IsDisposed)return;
          closingPage=0;
          Trace("gen"+gen+" exit did not finish, released close request");
          // Gen IV already reports a refusal or a cancelled close. The next
          // close must be a new request, never an automatic retry.
          if(gen==4)return;
          Report(new InvalidOperationException("第五世代游戏仍在运行，已保留窗口。请检查游戏并保存进度，再尝试关闭。"));
          return;
       }
    }catch(Exception ex){
       if(id==pendingExitId&&!IsDisposed&&!Disposing&&closingPage==gen&&Page(gen)==m){
          closingPage=0;
          Report(ex);
       }
    }
 }
 // Stopping a query may finish synchronously, while a field task
 // finishes on the game thread. Let the adapter release the input first.
 async void CloseAfterSeventhStop(Module page){
    closingPage=7;
    try{
       var timeout=Stopwatch.StartNew();
       do{
          await Task.Delay(100);
          if(IsDisposed||Disposing||!IsHandleCreated||disposedOnce||closingPage!=7||
             Page(7)!=page||page.Body.IsDisposed)return;
          if(!page.Busy){
             closingPage=0;
             Close();return;
          }
       }while(timeout.Elapsed.TotalSeconds<60);
       closingPage=0;
       Trace("seven stop still pending, no forced shutdown");
       WorkbenchChanged(page);
    }catch(Exception ex){
       if(closingPage==7)closingPage=0;
       if(!IsDisposed&&!Disposing)Report(ex);
    }
 }
 void ClosingDesk(object sender,FormClosingEventArgs e){
    Trace("close request moving="+moving+" closing="+closing+" pages="+pages.Count+" reason="+e.CloseReason);
    bool requested=e.CloseReason==CloseReason.UserClosing||e.CloseReason==CloseReason.TaskManagerClosing;
    if(disposedOnce)return;
    // An X while waiting on a first, empty desktop requires no import,
    // gameplay or save to finish. Still close all previous pages normally.
    bool emptyClose=requested&&moving&&waitingForEmptyDesk&&!ExitRequested&&(Page(3)==null||Page(3).Setup!=null)&&
       pages.Values.All(m=>!m.Live&&!m.Busy)&&(gba==null||gba.CancelPendingDesk());
    if(emptyClose)Trace("closing empty workspace during load "+pending);
    if(moving&&!emptyClose){
       if(requested&&!closeAfterSwitch){
          closeAfterSwitch=true;
          Trace("deferred close during switch to "+pending);
       }
       e.Cancel=true;return;
    }
    if(closeAfterSwitch||stoppingFifth!=null||closingPage!=0){e.Cancel=true;return;}
    if(closing){e.Cancel=true;return;}
    closing=true;
    try{
       // Close games with an unsaved-progress prompt first. The embedded
       // Tcl runtime belongs to the host, so keep it alive until all WinForms
       // pages have finished or the user has cancelled one of their prompts.
       var order=pages.Values.OrderBy(x=>x.Generation==3).ThenByDescending(x=>x.Live).ThenBy(x=>x.Generation==Current).ToArray();
       foreach(var m in order)if(m.Busy){
          if(requested&&m.Generation==7&&m.Call("stop")=="1"){
             if(!m.Busy)continue;
             e.Cancel=true;CloseAfterSeventhStop(m);return;
          }
          e.Cancel=true;
          if(requested&&m.Generation==5&&m.Call("stop")=="1"){
             CloseAfterStop(m);return;
          }
          if(String.IsNullOrEmpty(QA))MessageBox.Show(this,names[m.Generation]+"正在执行操作，请先停止任务或等写入完成。","退出工具");
          return;
       }
       foreach(var m in order){
          if(m.Body.IsDisposed)continue;
          closingPage=m.Generation;
          Trace("closing page "+closingPage);
          m.Call("close");
          if(!m.Body.IsDisposed&&Page(m.Generation)==m){
             e.Cancel=true;
             if(m.Call("closing")!="1")closingPage=0;
             else if(m.Generation==4||m.Generation==5)ObserveDsExit(m);
             Trace("wait for close "+closingPage);
             return;
          }
          closingPage=0;
       }
       disposedOnce=true;
    }catch(Exception ex){closingPage=0;e.Cancel=true;Report(ex);}
    finally{closing=false;}
 }
 sealed class ProgressStrip:Control {
    readonly System.Windows.Forms.Timer tick=new System.Windows.Forms.Timer{Interval=18};
    int x;
    internal ProgressStrip(){
       SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint,true);
       BackColor=Color.FromArgb(36,38,43);Height=3;Dock=DockStyle.None;Visible=false;
       tick.Tick+=(s,e)=>{x+=15;if(x>Width)x=-Width/4;Invalidate();};
    }
    internal void Begin(){x=0;SetBounds(0,0,Parent.ClientSize.Width,3);Visible=true;BringToFront();tick.Start();}
    internal void End(){tick.Stop();Hide();}
    protected override void OnPaint(PaintEventArgs e){using(var b=new SolidBrush(Color.FromArgb(255,207,66)))e.Graphics.FillRectangle(b,x,0,Width/4,3);}
    protected override void Dispose(bool b){if(b)tick.Dispose();base.Dispose(b);}
 }
 [DllImport("user32")]static extern bool SetProcessDPIAware();
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindow(string className,string name);
 [DllImport("user32")]static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32")]static extern bool IsIconic(IntPtr h);
 [DllImport("user32")]static extern bool ShowWindowAsync(IntPtr h,int n);
 [STAThread]static int Main(string[] args){
    if(args.Length>0&&args[0]=="--sp-trials7"){
        try{
            SetProcessDPIAware();
            var method=LoadSeventh().GetType("TrialSession7",true).GetMethod("Run",BindingFlags.Static|BindingFlags.NonPublic);
            return (int)method.Invoke(null,new object[]{args});
        }catch{return 9;}
    }
    SetProcessDPIAware();
#if HAS_STANDBY && SESSION_SETUP
    // JIT host methods only. Component verification and desktop construction
    // still require mutex ownership and must not compete with the first page.
    if(args.Length==0&&Environment.ProcessorCount>=4)Task.Run((Action)PrepareFirstFrame);
#endif
    Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
    try{
       Configure();
       string file=null;int gen=ReadLast();
       if(args.Length==1){file=Path.GetFullPath(args[0]);gen=Gen34Save.Generation(file);}
       else if(args.Length==2&&args[0]=="--gen"&&Int32.TryParse(args[1],out gen)&&gen>=3&&gen<=7){}
       else if(args.Length!=0)throw new InvalidDataException("请选择一个游戏内存档。");
       using(var single=new Mutex(false,@"Local\ShinyPilot.Resident.1"+(String.IsNullOrEmpty(QA)?"":Process.GetCurrentProcess().Id.ToString()))){
          bool owns;
          try{owns=single.WaitOne(0);}catch(AbandonedMutexException){owns=true;}
          if(!owns){
             for(int i=0;i<30;i++){
                var other=FindWindow(null,Caption);
                if(other==IntPtr.Zero)other=FindWindow(null,EarlierCaption);
                if(other!=IntPtr.Zero){if(IsIconic(other))ShowWindowAsync(other,9);SetForegroundWindow(other);
                   if(file!=null&&!SaveDrop.Forward(other,file))MessageBox.Show("请在已打开的工作台里导入存档。",Caption);
                   return 0;
                }
                Thread.Sleep(100);
             }
             return 0;
          }
          QueueInitial(gen,file);
          try{using(var main=new ResidentHost(gen,file))Application.Run(main);}
          finally{single.ReleaseMutex();}
       }
       return 0;
    }catch(Exception ex){Trace("fatal "+ex);if(String.IsNullOrEmpty(QA))MessageBox.Show(ex.GetBaseException().Message,Caption);return 1;}
 }
}
