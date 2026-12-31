using System;
using System.IO;
using System.Threading.Tasks;
using System.Threading;
using System.Text;
using System.Collections.Concurrent;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Reflection;

internal sealed partial class ResidentHost {
 EmbeddedGba gba;
 void WarmGba(Assembly code,string region){
    BeginGba(Task.FromResult(code),region);
 }
 void BeginGba(Task<Assembly> code,string region){
    if(gba!=null)return;
    var holder=new Panel{Dock=DockStyle.Fill,Visible=false,BackColor=Color.FromArgb(246,246,245),Name="Gen3"};
    view.Controls.Add(holder);
    holder.Bounds=view.ClientRectangle;
    try{
       gba=new EmbeddedGba(this,holder);
       gba.Start(code,region);
    }catch{holder.Dispose();gba=null;throw;}
 }
 async Task<Module> CreateGba(Assembly code,string initial){
    WarmGba(code,initial.StartsWith("us:")?"us":"jp");
    var instance=gba;
    var m=new Module{Body=instance.Panel,Generation=3,Send=instance.Message};
    m.Bind=instance.Connect(m);
    var preview=Page(3);
    await instance.Activate(initial,preview==null?null:preview.Setup);
    return m;
 }
 // Tk runs on its own STA in the same executable. Both loops stay alive;
 // neither waits synchronously for the other to process a window message.
 sealed class EmbeddedGba {
    readonly ResidentHost host;
    readonly Panel panel;
    readonly long parent;
    volatile string nav,chosen,preferred;
    string firstEdits;
    internal void Prefer(string region){
       if(region!="jp"&&region!="us")return;
       lock(setupGate){
          if(exiting||requested)return;
          preferred=region;
       }
    }
    volatile bool visible;
    internal Panel Panel {get{return panel;}}
    // The GBA STA polls for activation while it services its own UI loop.
    volatile bool requested;
    readonly object setupGate=new object();
    bool installing;
    // An empty desk can close during a recoverable asset installation.
    // Keep the legacy guard for engines without atomic progress records.
    internal bool CancelPendingDesk(){
       lock(setupGate){
          if(installing||prepared.Task.IsCompleted)return false;
          exiting=true;
          return true;
       }
    }
    readonly ConcurrentQueue<string> queue=new ConcurrentQueue<string>();
    volatile ThirdBinding desk;
    readonly int processId=System.Diagnostics.Process.GetCurrentProcess().Id;
    void EnqueueWork(string message){
       queue.Enqueue(message);
       // Tk uses a timer on its own STA. Wake an idle message pump without
       // invoking Tcl from WinForms or submitting the command a second time.
       if(exiting||stopped||parent==0)return;
       var receiver=FindWindowEx(new IntPtr(parent),IntPtr.Zero,"TkTopLevel",null);
       int pid;
       if(receiver!=IntPtr.Zero&&GetWindowThreadProcessId(receiver,out pid)!=0&&pid==processId)
          PostMessage(receiver,0,IntPtr.Zero,IntPtr.Zero);
    }
    internal Func<string,object,object> Connect(Module m){
       desk=new ThirdBinding(host,m,EnqueueWork);
       return desk.Invoke;
    }
    readonly TaskCompletionSource<bool> prepared=new TaskCompletionSource<bool>();
    volatile TaskCompletionSource<bool> drawing;
    internal async Task WaitForPaint(){
       var signal=drawing;
       if(signal!=null&&await Task.WhenAny(signal.Task,Task.Delay(2000))!=signal.Task)
          Trace("GBA awaiting repaint");
    }
    volatile bool working,playing,exiting,stopped;
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] delegate int Signal(int op,IntPtr text);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void Init(int signals);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void Assign(IntPtr text);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Script(IntPtr utf8,IntPtr flags);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate IntPtr NewBytes([In] byte[] data,IntPtr size);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int SetSystemItem([MarshalAs(UnmanagedType.LPStr)] string name,IntPtr item);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void Decref(IntPtr item);
    [DllImport("kernel32",CharSet=CharSet.Unicode,SetLastError=true)]static extern IntPtr LoadLibraryExW(string path,IntPtr file,uint flags);
    [DllImport("kernel32",CharSet=CharSet.Ansi,ExactSpelling=true)]static extern IntPtr GetProcAddress(IntPtr dll,string name);
    [DllImport("kernel32",CharSet=CharSet.Unicode,ExactSpelling=true)]static extern IntPtr AddDllDirectory(string path);
    readonly Signal endpoint;
    IntPtr dll;
    readonly System.Collections.Generic.List<IntPtr> strings=new System.Collections.Generic.List<IntPtr>();
    Thread thread;
    T Symbol<T>(string name) where T:class{
       var ptr=GetProcAddress(dll,name);
       if(ptr==IntPtr.Zero)throw new EntryPointNotFoundException(name);
       return Marshal.GetDelegateForFunctionPointer(ptr,typeof(T)) as T;
    }
    IntPtr Wide(string s){var p=Marshal.StringToHGlobalUni(s);strings.Add(p);return p;}
    internal EmbeddedGba(ResidentHost owner,Panel holder){
       host=owner;panel=holder;parent=panel.Handle.ToInt64();
       endpoint=new Signal(Dispatch);
       panel.SizeChanged+=(s,e)=>queue.Enqueue("size");
       panel.Enter+=(s,e)=>queue.Enqueue("focus");
    }
    internal void Start(Task<Assembly> code,string region){
       thread=new Thread(()=>Run(code,region)){Name="Shiny Pilot GBA",IsBackground=true};
       thread.SetApartmentState(ApartmentState.STA);thread.Start();
    }
    internal Task Activate(string initial,SessionPlan plan){
       lock(setupGate){
          if(plan!=null&&plan.Range.Length<=10&&plan.Range.All(c=>c>='0'&&c<='9')){
             firstEdits=(plan.Page==1?plan.Starter:-1)+":"+plan.Range+":"+(plan.Shiny?"1":"0");
          }
          chosen=initial;requested=true;return prepared.Task;
       }
    }
    internal void CancelWarm(){
       if(!requested)exiting=true;
    }
    // The optional resource is part of the verified engine. Expose it only
    // to this interpreter, with the GIL held, and never accept a file path.
    void SupplyStartupCache(Assembly code){
       using(var stream=code.GetManifestResourceStream("Pilot.startup")){
          if(stream==null||stream.Length<5||stream.Length>16*1024*1024)return;
          byte[] bytes;
          using(var input=new BinaryReader(stream))bytes=input.ReadBytes(checked((int)stream.Length));
          var release=Symbol<Decref>("Py_DecRef");
          var set=Symbol<SetSystemItem>("PySys_SetObject");
          IntPtr obj=Symbol<NewBytes>("PyBytes_FromStringAndSize")(bytes,new IntPtr(bytes.Length));
          if(obj==IntPtr.Zero)throw new OutOfMemoryException();
          try{
             if(set("_pilot_startup",obj)!=0)throw new IOException("无法初始化第三世代界面缓存。");
          }finally{release(obj);}
       }
    }
    void Execute(string script){
       var bytes=Encoding.UTF8.GetBytes(script+"\0");IntPtr buffer=Marshal.AllocHGlobal(bytes.Length);
       try{
          Marshal.Copy(bytes,0,buffer,bytes.Length);
          if(Symbol<Script>("PyRun_SimpleStringFlags")(buffer,IntPtr.Zero)!=0)
             throw new IOException("第三世代界面加载失败，请查看本机运行记录。");
       }finally{Marshal.FreeHGlobal(buffer);}
    }
    static string Quote(string value){return "'"+value.Replace("\\","\\\\").Replace("'","\\'").Replace("\n","\\n").Replace("\r","\\r")+"'";}
    void Run(Task<Assembly> loading,string region){
       try{
          // Wait on this STA only, never on the UI thread. A direct request
          // shares the same module verification and the same interpreter.
          var code=loading.GetAwaiter().GetResult();
          if(exiting)return;
          Trace("GBA preparing");
          var type=code.GetType("Launcher",true);
          string profile=(string)type.GetField("Profile",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
          var root=Path.GetFullPath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ShinyPilot",profile+"Desk"));
          playerHome=root;
          var rt=Path.Combine(root,"runtime");
          var mask=BindingFlags.Static|BindingFlags.NonPublic;
          if(!(bool)type.GetMethod("Ready",mask).Invoke(null,new object[]{root})){
             lock(setupGate){
                if(exiting)return;
                installing=code.GetType("DesktopAssets",false)==null;
             }
             try{type.GetMethod("Prepare",mask).Invoke(null,new object[]{root});}
             finally{lock(setupGate)installing=false;}
          }
          if(exiting)return;
          Trace("GBA files ready");
          string resources=Path.Combine(rt,"DLLs");
          if(AddDllDirectory(rt)==IntPtr.Zero||AddDllDirectory(resources)==IntPtr.Zero)
             throw new IOException("无法加载第三世代运行组件。");
          string library=Path.Combine(rt,"python312.dll");
          dll=LoadLibraryExW(library,IntPtr.Zero,0x100|0x400|0x800);
          if(dll==IntPtr.Zero)throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
          string python=Path.Combine(rt,"pythonw.exe");
          Symbol<Assign>("Py_SetProgramName")(Wide(python));
          Symbol<Assign>("Py_SetPythonHome")(Wide(rt));
          string paths=String.Join(";",new[]{rt,Path.Combine(rt,"python312.zip"),resources,Path.Combine(rt,"Lib"),root});
          Symbol<Assign>("Py_SetPath")(Wide(paths));
          foreach(string name in new[]{"Py_IsolatedFlag","Py_IgnoreEnvironmentFlag","Py_DontWriteBytecodeFlag","Py_NoUserSiteDirectory","Py_NoSiteFlag"}){
             IntPtr flag=GetProcAddress(dll,name);if(flag!=IntPtr.Zero)Marshal.WriteInt32(flag,1);
          }
          if(exiting)return;
          Symbol<Init>("Py_InitializeEx")(0);
          SupplyStartupCache(code);
          if(exiting)return;
          // Only the controls are primed. No file is imported and no game
          // or visible window is opened until an actual navigation request.
          if(requested)region=chosen.Split(':')[0];
          else if(preferred!=null)region=preferred;
          Trace("GBA building UI "+region);
          string snippet;
          using(var reader=new StreamReader(typeof(ResidentHost).Assembly.GetManifestResourceStream("desk.third.py"),Encoding.UTF8))snippet=reader.ReadToEnd();
          string launcher=String.IsNullOrEmpty(QA)?Application.ExecutablePath:Path.Combine(QA,"三四五六代乱数工具.exe");
          snippet="launcher="+Quote(launcher)+"\n"+"home="+Quote(root)+"\ninterpreter="+Quote(python)+"\nparent="+parent+"\nendpoint="+Marshal.GetFunctionPointerForDelegate(endpoint).ToInt64()+"\ninitial="+Quote(region)+"\n"+snippet;
          Execute(snippet);
       }catch(Exception ex){
          Trace("GBA fault "+ex);
          prepared.TrySetException(ex.GetBaseException());
       }finally{
          Trace("GBA loop exited");
          stopped=true;
          bool wasOpen=prepared.Task.Status==TaskStatus.RanToCompletion;
          if(!prepared.Task.IsCompleted)prepared.TrySetException(new IOException("第三世代运行组件未就绪。"));
          if(!host.IsDisposed&&!host.Disposing)try{host.BeginInvoke(new Action(()=>{
             Trace("GBA disposing panel");
             ReturnGames(false);panel.Dispose();var p=host.Page(3);if(p!=null&&p.Body==panel)host.OnChildClosed(p);
             if(wasOpen&&!exiting&&!host.IsDisposed)host.Report(new IOException("第三世代已结束。请查看第三世代运行记录。"));
          }));}catch(InvalidOperationException){}
          GC.KeepAlive(endpoint);
       }
    }
    int Dispatch(int op,IntPtr arg){
       try{
          if(op==0){
             string command;
             if(!queue.TryDequeue(out command))return 0;
             if(command=="size"){while(queue.TryPeek(out command)&&command=="size")queue.TryDequeue(out command);command="size";}
             if(command.Length>=32767)return 0;
             Marshal.Copy((command+"\0").ToCharArray(),0,arg,command.Length+1);
             return 1;
          }
          if(op==14){
             if(exiting)return 0;
             if(host.choosingGeneration)return 2;
             return 1;
          }
          if(op==13){
             var edits=Interlocked.Exchange(ref firstEdits,null);
             if(edits==null)return 0;
             Marshal.Copy((edits+"\0").ToCharArray(),0,arg,edits.Length+1);
             return 1;
          }
          string value=arg==IntPtr.Zero?"":Marshal.PtrToStringUni(arg);
          switch(op){
             case 1:
               nav=value;Trace("GBA ready "+value);
               if(!prepared.TrySetResult(true)&&visible)queue.Enqueue("show");break;
             case 2: nav=value;break;
             case 3: working=value.Contains("b");playing=value.Contains("g");break;
             case 4:case 5:case 6: host.Request(op,value.Length==0?null:value);break;
             case 7: Trace("GBA "+value);break;
             case 8: Trace("GBA close cancelled");exiting=false;host.closingPage=0;break;
             case 9: Trace("GBA exception "+value);prepared.TrySetException(new InvalidOperationException(value));break;
             case 12:
                if(desk==null)return 0;
                desk.Receive(value);break;
             case 15:
                // P1-6: Record Gen 3 official shiny hit into unified ShinyArchive (real .ss0 savestate + screenshot).
                try{
                   var ser=new System.Web.Script.Serialization.JavaScriptSerializer();
                   var rec=ser.Deserialize<System.Collections.Generic.Dictionary<string,object>>(value);
                   if(rec!=null){
                      string gk=rec.ContainsKey("gameKey")?Convert.ToString(rec["gameKey"]):"G3";
                      string gn=rec.ContainsKey("gameName")?Convert.ToString(rec["gameName"]):"第三世代";
                      int sp=rec.ContainsKey("speciesId")?Convert.ToInt32(rec["speciesId"]):0;
                      string sn=rec.ContainsKey("speciesName")?Convert.ToString(rec["speciesName"]):"";
                      string nat=rec.ContainsKey("nature")?Convert.ToString(rec["nature"]):"";
                      string ivs=rec.ContainsKey("ivs")?Convert.ToString(rec["ivs"]):"";
                      uint pid=rec.ContainsKey("pid")?Convert.ToUInt32(rec["pid"]):0u;
                      string stype=rec.ContainsKey("shinyType")?Convert.ToString(rec["shinyType"]):"闪光";
                      string stateFile=rec.ContainsKey("statePath")?Convert.ToString(rec["statePath"]):"";
                      string shotFile=rec.ContainsKey("shotPath")?Convert.ToString(rec["shotPath"]):"";
                      string backupPath="";
                      if(!string.IsNullOrEmpty(stateFile)&&File.Exists(stateFile))
                         backupPath=ShinyArchive.SaveOfficialBackup("G3_"+gk,Path.GetExtension(stateFile),File.ReadAllBytes(stateFile),pid.ToString("X8"));
                      Bitmap shot=null;
                      try{if(!string.IsNullOrEmpty(shotFile)&&File.Exists(shotFile))using(var tmp=new Bitmap(shotFile))shot=new Bitmap(tmp);}catch(Exception){}
                      using(shot){
                         ShinyArchive.RecordShinyHit(3,"G3_"+gk,gn,sp,sn,nat,ivs,pid,0,stype,shot,backupPath);
                      }
                   }
                }catch(Exception ex){Trace("GBA shiny archive "+ex.Message);}
                break;
             case 11:
                var signal=drawing;if(signal!=null)signal.TrySetResult(true);
                break;
             case 10:
                lock(setupGate){
                    if(exiting)return 0;
                    if(requested){
                        Marshal.Copy((chosen+"\0").ToCharArray(),0,arg,chosen.Length+1);
                        return 1;
                    }
                    if(preferred==null||preferred==value)return 2;
                    string reset=preferred+":1:";
                    Marshal.Copy((reset+"\0").ToCharArray(),0,arg,reset.Length+1);
                    return 1;
                }
          }
          return 1;
       }catch(Exception e){Trace("GBA signal "+e.Message);return 0;}
    }
    // Only this desk's own mGBA build is eligible. A separate emulator
    // started by the player (or by another build) is never sent a command.
    string playerHome;
    sealed class PlayerWindow {
       internal IntPtr Handle;
       internal int Pid;
       internal bool Resume,Minimized;
    }
    readonly System.Collections.Generic.List<PlayerWindow> heldGames=new System.Collections.Generic.List<PlayerWindow>();
    [DllImport("user32",CharSet=CharSet.Unicode)]static extern IntPtr FindWindowEx(IntPtr root,IntPtr last,string cls,string title);
    [DllImport("user32")]static extern int GetWindowThreadProcessId(IntPtr w,out int pid);
    [DllImport("user32")]static extern bool IsWindowVisible(IntPtr w);
    [DllImport("user32")]static extern bool PostMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
    [DllImport("user32")]static extern bool IsWindowEnabled(IntPtr w);
    [DllImport("user32",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr w,StringBuilder text,int max);
    [DllImport("user32",CharSet=CharSet.Unicode)]static extern IntPtr SendMessageTimeout(IntPtr w,int msg,IntPtr param,IntPtr data,int flags,int ms,out IntPtr result);
    static string PlayerTitle(IntPtr h){
       var s=new StringBuilder(256);GetWindowText(h,s,s.Capacity);return s.ToString();
    }
    bool OurPlayer(IntPtr h,int pid){
       int current;
       if(playerHome==null||pid<=0||GetWindowThreadProcessId(h,out current)==0||current!=pid)return false;
       try{
          using(var p=System.Diagnostics.Process.GetProcessById(pid)){
             var file=Path.GetFullPath(p.MainModule.FileName);
             string region=nav!=null&&nav.StartsWith("us:")?"us":"jp";
             var expected=Path.Combine(playerHome,region,"emulator","vba-rr","pilot-mgba.exe");
             return file.Equals(expected,StringComparison.OrdinalIgnoreCase);
          }
       }catch(ArgumentException){return false;}catch(InvalidOperationException){return false;}catch(System.ComponentModel.Win32Exception){return false;}
    }
    static bool TogglePlayer(IntPtr h){
       // The built-in player's menu ID for "暂停 / 继续". Never send a
       // global keystroke. A toggle is issued only for an observed state.
       IntPtr result;
       return SendMessageTimeout(h,0x111,new IntPtr(40201),IntPtr.Zero,0x2,450,out result)!=IntPtr.Zero;
    }
    [DllImport("user32")]static extern bool GetWindowRect(IntPtr h,out Rect r);
    struct Rect { public int Left,Top,Right,Bottom; }
    string HoldGames(){
       if(heldGames.Count!=0)return "";
       IntPtr h=IntPtr.Zero;
       while((h=FindWindowEx(IntPtr.Zero,h,"ShinyPilotMgba",null))!=IntPtr.Zero){
          int pid;GetWindowThreadProcessId(h,out pid);
          if(!IsWindowVisible(h)||!OurPlayer(h,pid))continue;
          Rect rc;
          if(!IsIconic(h)&&GetWindowRect(h,out rc)&&rc.Right-rc.Left>=200&&rc.Bottom-rc.Top>=160)
             UnifiedSettings.SaveWindowRect("Gen3",new Rectangle(rc.Left,rc.Top,rc.Right-rc.Left,rc.Bottom-rc.Top));
          var title=PlayerTitle(h);
          bool play=title.EndsWith("游戏中"),paused=title.Contains("已暂停");
          if(!IsWindowEnabled(h)||!play&&!paused){
             ReturnGames(true);return "请先结束第三世代的操作或关闭游戏对话框。";
          }
          if(play&&(!TogglePlayer(h)||!PlayerTitle(h).Contains("已暂停"))){
             ReturnGames(true);return "未确认第三世代游戏已暂停，请先在游戏窗口按 P 暂停。";
          }
          heldGames.Add(new PlayerWindow{Handle=h,Pid=pid,Resume=play,Minimized=IsIconic(h)});
          ShowWindowAsync(h,0);
          Trace("GBA player held pid="+pid+" manualPause="+paused);
       }
       return "";
    }
    void ReturnGames(bool resume){
       foreach(var item in heldGames){
          if(!OurPlayer(item.Handle,item.Pid))continue;
          ShowWindowAsync(item.Handle,item.Minimized?7:4);
          if(resume&&item.Resume&&PlayerTitle(item.Handle).Contains("已暂停"))
             TogglePlayer(item.Handle);
          Trace("GBA player returned pid="+item.Pid+" resume="+(resume&&item.Resume));
       }
       heldGames.Clear();
    }
    [DllImport("user32.dll")]static extern bool RedrawWindow(IntPtr window,IntPtr rect,IntPtr region,uint flags);
    internal string Message(string op,string value){
       switch(op){
          case "busy":return working||desk!=null&&desk.Launching?"1":"";
          case "live":return playing?"1":"";
          case "nav":return nav;
          case "leave":
             if(working)return "请先停止第三世代正在执行的任务。";
             var why=HoldGames();if(why!="")return why;
             visible=false;queue.Enqueue("hide");break;
          case "enter":
             drawing=new TaskCompletionSource<bool>();
             visible=true;queue.Enqueue("show");
             // Tk children are native windows on a second STA. Repaint the
             // full tree when a previously hidden, resized panel returns.
             // Invalidate now. The Tk event loop paints on its own STA and
             // acknowledges the draw through op 11 before the desk is ready.
             RedrawWindow(panel.Handle,IntPtr.Zero,IntPtr.Zero,0x0001|0x0004|0x0080);
             ReturnGames(true);break;
          case "save":queue.Enqueue("save "+value);break;
          case "close":
             ReturnGames(false);
             if(!exiting&&!stopped){
                exiting=true;
                // Ask the Tk event loop to dispatch its own WM_DELETE_WINDOW
                // even if the workbench is withdrawn and its timer is idle.
                var child=FindWindowEx(panel.Handle,IntPtr.Zero,"TkTopLevel",null);
                int pid;
                if(child==IntPtr.Zero||GetWindowThreadProcessId(child,out pid)==0||
                   pid!=System.Diagnostics.Process.GetCurrentProcess().Id||
                   !PostMessage(child,0x10,IntPtr.Zero,IntPtr.Zero)){
                   Trace("GBA queued close");
                   queue.Enqueue("close");
                }else Trace("GBA posted close");
             }
             break;
          case "closing":return exiting?"1":"";
       }
       return "";
    }
 }
}
