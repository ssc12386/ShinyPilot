using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using Bag = System.Collections.Generic.Dictionary<string,object>;
using UiTimer = System.Windows.Forms.Timer;

namespace ShinyPilot.Gen7 {
    public static partial class Workbench7 {
        sealed partial class Session {
            enum Operation { Idle, Choosing, Starting, Reading, Stepping, Hunting, Exporting, Catching }
            Runtime7 host;
            IDisposable lease;
            Engine game;
            PlayWindow video;
            UiTimer refresh;
            Operation operation;
            volatile bool stopCore;
            bool closingGame;
            Options7 shelved;
            MainRng point;
            LiveRows7 history;
            bool LiveBusy {get{return job!=null||operation!=Operation.Idle||closingGame;}}
            bool Ready {get{return game!=null&&game.Open&&!game.Exit&&!closingGame;}}
            bool CanOpen {get{return !disposed&&!closing&&active&&job==null&&host!=null&&lease==null&&
                operation==Operation.Idle&&index>=2&&(Page.Task==3?CanStartIdentity(Page):Page.Save!=null&&Page.Save.Version==index)&&!host.Owner.IsDisposed;}}

            // Keep the modal UI separate from the session and the core thread.
            Func<Form,int,string> chooseGame=ChooseGame;
            Func<Form,int,string> chooseExport;
            Action<Form,Form> present=Present;
            static string ChooseGame(Form owner,int version){
                if(version!=2&&version!=3)throw new InvalidOperationException("现场仅支持究极之日和究极之月。");
                string key=DB.Games[version];
                var added=AppDomain.CurrentDomain.GetData("ShinyPilot.Local."+key) as string;
                if(!String.IsNullOrEmpty(added)){
                    try{Runtime7.CheckGame(added,version);return added;}
                    catch(InvalidDataException){}
                    catch(IOException){}
                    catch(UnauthorizedAccessException){}
                    catch(ArgumentException){}
                    catch(NotSupportedException){}
                }
                using(var d=new OpenFileDialog{Title="打开 "+DB.Titles[version]+" 游戏本体",
                    Filter="3DS 游戏 (*.3ds;*.cci;*.cxi)|*.3ds;*.cci;*.cxi",CheckFileExists=true,
                    Multiselect=false,RestoreDirectory=true}){
                    if(d.ShowDialog(owner)!=DialogResult.OK)return null;
                    string file=d.FileName;
                    Runtime7.CheckGame(file,version);
                    var remember=AppDomain.CurrentDomain.GetData("ShinyPilot.RememberLocal") as Action<string,string>;
                    if(remember!=null)remember(key,file);
                    return file;
                }
            }
            // Do not inherit the last game picker folder. The selected
            // source belongs to this version and only changes on import.
            SaveFileDialog NewExportDialog(int version){
                string home=string.IsNullOrWhiteSpace(Page.ExportSource)?null:Path.GetDirectoryName(Page.ExportSource);
                if(!Directory.Exists(home))home=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                if(!Directory.Exists(home))home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                if(!Directory.Exists(home))throw new DirectoryNotFoundException("找不到存档目录和文档目录，请重新导入进度。");
                string name=DB.Games[version]+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".main";
                return new SaveFileDialog{Title="另存游戏内已保存的进度（仅新文件）",
                    Filter="七代存档 (*.main)|*.main|全部文件 (*.*)|*.*",
                    InitialDirectory=home,FileName=Path.Combine(home,name),
                    OverwritePrompt=false,RestoreDirectory=true,AddExtension=false,CheckPathExists=true,ValidateNames=true};
            }
            string ChooseExport(Form owner,int version){
                using(var d=NewExportDialog(version)){
                    return d.ShowDialog(owner)==DialogResult.OK?d.FileName:null;
                }
            }
            static void Present(Form owner,Form window){
                if(!window.Visible){
                    var deskScreen=window as PlayWindow;
                    if(deskScreen!=null)deskScreen.Place(owner);
                    else{
                        var desk=Screen.FromControl(owner).WorkingArea;
                        int left=owner.Right+4;
                        if(left+window.Width>desk.Right)left=Math.Max(desk.Left,owner.Left-window.Width-4);
                        window.Location=new System.Drawing.Point(left,Math.Max(desk.Top,desk.Top+(desk.Height-window.Height)/2));
                    }
                    window.Show(owner);
                }
                window.WindowState=FormWindowState.Normal;window.Activate();window.Focus();
            }
            void ShowGame(){
                if(video==null||video.IsDisposed||!active||closingGame)return;
                present(host.Owner,video);
                video.Present();
            }
            static void Change(Bag[] buttons,Bag item){
                int k=Array.FindIndex(buttons,b=>(string)b["key"]==(string)item["key"]);
                if(k>=0)buttons[k]=item;
            }
            Bag DescribeGame(){
                var state=State();
                bool live=lease!=null,busy=LiveBusy;
                state["readInfo7"]="";
                state["readTitle7"]="";
                if(!live&&operation==Operation.Idle&&Page.Save!=null){
                    state["readInfo7"]=Options7.Reading(Page.Save,null,-1,false);
                    state["readTitle7"]="存档读数";
                }else if(live&&point!=null&&game!=null&&game.Pause&&!closingGame&&Page.PointInfo!=null){
                    state["readInfo7"]=Page.PointInfo;
                    state["readTitle7"]="现场读数";
                }
                state["paused"]=live&&game!=null&&game.Pause;
                state["closing"]=closingGame;
                state["live"]=live;state["busy"]=busy;state["locked"]=busy;
                if(!live&&operation==Operation.Idle){
                    string help=index<2?Page.LiveReason:Page.Task==3?
                        (CanStartIdentity(Page)?"使用独立进度开始新游戏，保留原有存档。":"刷号请先选择简体中文、日文或英文。"):Page.Save==null?"请先导入究极日月的游戏进度。":
                        CanOpen?"选择与进度对应的游戏，以独立副本继续。":"请先停止查询或切回七代。";
                    Change((Bag[])state["actions"],Button("open",Page.Task==3?"开始新游戏":"打开游戏",CanOpen,help));
                    return state;
                }
                bool ready=Ready&&!busy&&active;
                bool paused=game!=null&&game.Pause;
                bool has=ready&&paused&&point!=null;
                string reason=game==null?"正在选择游戏。":!Ready?"正在启动或关闭游戏。":busy?"请先停止当前操作。":
                    point==null?"请先读取当前位置。":null;
                string query=reason??Page.QueryBlock;
                var chosen=Page.Result.Chosen;
                string block=reason??Page.ExecutionBlock(chosen);
                if(block==null&&chosen!=null&&!chosen.Shiny)block="请选择闪光行，或取消选择以搜索整个范围。";
                bool stop=active&&!closingGame&&(job!=null||operation==Operation.Starting||operation==Operation.Stepping||
                    operation==Operation.Reading||operation==Operation.Hunting||operation==Operation.Catching);
                string hint=game==null?reason:Page.PositionHint();
                state["hint"]=hint;
                state["fields"]=game==null?Page.Fields(false).ToArray():Page.GameFields(ready).ToArray();
                state["actions"]=new[]{
                    Button("import","导入存档",false,"请先关闭本次游戏。"),
                    Button("search","查询",has&&query==null,query??"从暂停读点计算，不推进游戏。"),
                    Button("read","读取现场",ready,"暂停并核对当前训练家与主随机数。"),
                    Button("run","自动刷闪",has&&block==null,block??(chosen==null?"按当前范围和筛选寻找闪光。":
                        "只尝试所选行的推进 +"+chosen.Frame+"，遇到其它闪光也会停止。")),
                    Button("stop","停止",stop,"停止当前操作并保留画面，启动阶段则取消打开。"),
                    Button("manual","手动操作",ready,"恢复并聚焦双屏游戏，键盘和触摸交给玩家。"),
                    Button("open","打开游戏",false,"已有七代游戏会话。"),
                    Button("export","导出存档",ready,"请先在游戏内保存。只导出磁盘上已校验的进度，不能覆盖文件。"),
                    Button("game",paused?"继续游戏":"暂停游戏",ready,"F6 暂停或继续，F7 推进一帧。"),
                    Button("showGame","游戏窗口",Ready&&!closingGame,"显示或前置双屏游戏画面。"),
                    Button("closeGame","关闭游戏",ready,"请先在游戏内保存，未保存的进度会丢失。")
                };
                if(newTrainer)return DescribeIdentity(state,ready,stop);
                DescribeCatch(state);
                if(history!=null)history.Describe(state,busy);
                else if((int)state["count"]==0)state["empty"]=busy?Page.Status:
                    query??(Page.DeskGift?Page.GiftBlock():null)??"已读取现场，可查询后选中闪光行，或直接按当前条件刷取。";
                return state;
            }
            // A release is posted only after Retro.Close and the console mutex.
            // A dead owner cannot pump the callback, so release the host lease
            // on the worker as a last resort in that case.
            bool PostCore(Engine source,Action callback){
                try{
                    var f=host.Owner;
                    if(f.IsDisposed||f.Disposing||!f.IsHandleCreated)return false;
                    f.BeginInvoke((Action)(()=>{
                        if(disposed||game!=source)return;
                        try{callback();}catch(Exception ex){Page.Status=ex.Message;}
                        Notify();
                    }));
                    return true;
                }catch(InvalidOperationException){return false;}
            }
            void ReleaseLease(){
                var l=Interlocked.Exchange(ref lease,null);
                if(l!=null)l.Dispose();
            }
            // A new US/UM profile creates an unassigned main before the first save.
            // Recognize its exact two-counter footer only inside a new-game session.
            static Save7 ReadProgress(Engine e,bool fresh){
                if(fresh&&e.Save==null&&(e.Version==2||e.Version==3)){
                    if(!File.Exists(e.MainFile))return null;
                    using(var f=new FileStream(e.MainFile,FileMode.Open,FileAccess.Read,FileShare.Read)){
                        if(f.Length==Save7.USUM){
                            f.Seek(-512,SeekOrigin.End);
                            int i=0;
                            for(;i<512;i++)if(f.ReadByte()!=((i==0||i==8)?1:0))break;
                            if(i==512)return null;
                        }
                    }
                }
                return e.ReadDisk();
            }
            void ResetGame(Engine e,string reason,Save7 latest){
                if(game!=e)return;
                Cancel();point=null;history=null;ForgetCatch();
                bool wasNew=newTrainer;
                newTrainer=false;ForgetIdentity();checkId=null;idProof=null;
                if(refresh!=null){refresh.Stop();refresh.Dispose();refresh=null;}
                if(video!=null){var old=video;video=null;old.Release();old.Dispose();}
                game=null;operation=Operation.Idle;closingGame=false;stopCore=false;
                var previous=shelved;shelved=null;
                if(previous!=null)pages[index]=previous;
                try{
                    if(!wasNew&&latest!=null&&previous!=null&&previous.Save!=null&&!latest.Bytes.SequenceEqual(previous.Save.Bytes))
                        previous.Import(latest,Path.GetFileName(e.MainFile));
                    Page.Status=!string.IsNullOrEmpty(reason)?"游戏已停止。"+reason:
                        string.IsNullOrEmpty(e.Root)?"已取消打开。":wasNew&&latest==null?"已关闭新游戏，尚未在游戏内正式保存。":"游戏已关闭，进度副本保留在 "+e.Root;
                }finally{ReleaseLease();}
            }
            void BeginGame(){
                if(!CanOpen)return;
                operation=Operation.Choosing;
                Engine e=null;
                try{
                    lease=host.Acquire();
                    if(lease==null)throw new InvalidOperationException("当前无法使用六七代共用核心。");
                    var path=chooseGame(host.Owner,index);
                    if(string.IsNullOrEmpty(path)){Page.Status="已取消打开。";return;}
                    Runtime7.CheckGame(path,index);
                    if(!host.Owner.IsHandleCreated||host.Owner.IsDisposed)throw new InvalidOperationException("请在工作台显示后再打开游戏。");
                    bool fresh=Page.Task==3;
                    var p=fresh?Page.ForIdentity():Page.ForGame();
                    e=new Engine{Version=index,Rom=path,Save=p.Save,Language=fresh?Array.IndexOf(Options7.Languages,p.Language):p.Save.Language};
                    newTrainer=fresh;
                    shelved=Page;pages[index]=p;game=e;
                    operation=Operation.Starting;stopCore=false;
                    video=new PlayWindow(e);
                    var screen=video;
                    screen.Toggle=()=>Shortcut("game");screen.Step=()=>Shortcut("step");screen.Read=()=>Shortcut("read");
                    screen.ExportAction=()=>LiveCommand("action","export");
                    screen.FinishAction=()=>{
                        if(LiveBusy){LiveCommand("action","stop");return;}
                        if(game!=null&&game.Pause){LiveCommand("action","manual");return;}
                        if(Ready&&!closingGame&&MessageBox.Show(host.Owner,
                            "要关闭第七世代游戏吗？\r\n\r\n还没在游戏内保存并导出的进度可能丢失。需要保留进度时，请先取消，保存并导出。",
                            "关闭第七世代游戏",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes)
                            LiveCommand("action","closeGame");
                    };
                    screen.VisibleChanged+=(s,a)=>{
                        if(video!=screen||screen.Visible||game!=e||closingGame)return;
                        ReleaseInput();
                        if(operation==Operation.Hunting||operation==Operation.Catching)stopCore=true;
                        if(operation==Operation.Idle)Page.Status="已暂停。点击「游戏窗口」或「恢复手动」返回双屏。";
                        Notify();
                    };
                    refresh=new UiTimer{Interval=30};
                    refresh.Tick+=(s,a)=>{
                        if(video!=screen||screen.IsDisposed)return;
                        bool canStop=active&&!closingGame&&(job!=null||operation==Operation.Starting||operation==Operation.Stepping||
                            operation==Operation.Reading||operation==Operation.Hunting||operation==Operation.Catching);
                        screen.Present();
                        screen.SyncMode(Page.Status,LiveBusy,game!=null&&game.Pause,Ready&&!LiveBusy,canStop);
                    };
                    refresh.Start();
                    e.PrepareSession=()=>host.Prepare(e,fresh);
                    e.Paint=screen.Frame;
                    e.Progress=message=>Progress(e,message);
                    e.Ready=()=>PostCore(e,()=>{
                        if(e.Exit||closingGame)return;
                        operation=Operation.Idle;
                        Page.Status=fresh?IdentityHint():"已打开 "+DB.Titles[index]+"。继续游戏后按 F8 读取当前位置。";
                        ShowGame();
                    });
                    e.Stopped=reason=>{
                        Save7 latest=null;
                        if(!string.IsNullOrEmpty(e.Root)&&File.Exists(e.MainFile)){
                            try{latest=ReadProgress(e,fresh);}catch(Exception ex){if(reason==null)reason=ex.Message;}
                        }
                        if(!PostCore(e,()=>ResetGame(e,reason,latest)))ReleaseLease();
                    };
                    p.Status=fresh?"正在打开独立的新游戏…":"正在打开 "+DB.Titles[index]+" 的独立进度副本…";
                    e.Start();
                }catch(Exception ex){
                    if(e!=null&&game==e)ResetGame(e,ex.Message,null);
                    else Page.Status=ex.Message;
                }finally{
                    if(game==null){operation=Operation.Idle;ReleaseLease();}
                }
            }
            void ReleaseInput(){
                if(game==null)return;
                game.Pause=true;game.Release();
                if(video!=null)video.Release();
            }
            void ClearPoint(){
                ForgetIdentity();point=null;history=null;ForgetCatch();
                Page.ClearReading();Page.Result.Clear();
            }
            void ReturnControl(bool manual){
                if(!Ready||LiveBusy)return;
                bool resume=manual||game.Pause;
                ReleaseInput();
                if(resume){
                    ClearPoint();game.Pause=false;
                    Page.Status="已交还游戏。F6 暂停，F7 单帧，F8 读取。";
                    ShowGame();
                }else Page.Status="已暂停。可按 F8 读取当前位置。";
            }
            void EndGame(){
                if(closingGame||game==null)return;
                var e=game;
                Cancel();ReleaseInput();stopCore=true;closingGame=true;
                Page.Status="正在停止输入并关闭游戏…";
                if(!e.Open||operation==Operation.Starting){e.Exit=true;return;}
                // Validate the on-disk copy before relinquishing a live session.
                // A bad save leaves the game paused for recovery.
                e.Queue.Enqueue(()=>{
                    try{e.Clear();ReadProgress(e,newTrainer);e.Exit=true;}
                    catch(Exception ex){
                        PostCore(e,()=>{
                            closingGame=false;stopCore=false;operation=Operation.Idle;
                            Page.Status="无法确认进度，已取消关闭。"+ex.Message;
                        });
                    }
                });
            }
            void Shortcut(string id){
                if(!active||closing||disposed||!Ready||LiveBusy)return;
                if(id=="step"){StepOnce();Notify();}
                else LiveCommand("action",id);
            }
            bool GameCommand(string op,object value){
                if(op=="focus")return true;
                if(op=="action"){
                    var key=value as string;
                    if(key=="oneClickCatch")return ThrowOne();
                    if(!((Bag[])DescribeGame()["actions"]).Any(x=>(string)x["key"]==key&&(bool)x["enabled"]))return false;
                    switch(key){
                        case "read":if(newTrainer)ReadIdentity();else ReadPoint();break;
                        case "run":if(newTrainer)return StartIdentity(null);Hunt();break;
                        case "stop":StopGameWork();break;
                        case "search":if(newTrainer)SearchIdentity();else GameSearch();break;
                        case "game":ReturnControl(false);break;
                        case "manual":ReturnControl(true);break;
                        case "export":Export();break;
                        case "showGame":ShowGame();break;
                        case "closeGame":EndGame();break;
                        default:return false;
                    }
                    return true;
                }
                if(LiveBusy||!Ready)return false;
                if(newTrainer){
                    if(op=="runId7")return value is string[]&&StartIdentity((string[])value);
                    if(op=="edit"){
                        var edit=value as string[];
                        if(edit==null||edit.Length!=2||!new[]{"range","showId","tid","sid","tsv"}.Contains(edit[0]))return false;
                        if(!Page.Edit(edit[0],edit[1]))return false;
                        Page.Status=IdReady?"条件已更新，可从同一读点重新查询。":IdentityHint();
                        return true;
                    }
                    if(op=="enterRange"||op=="empty"){
                        if(value!=null||!IdReady)return false;
                        SearchIdentity();return true;
                    }
                }
                if(op=="edit"){
                    var pair=value as string[];
                    if(pair!=null&&pair.Length==2&&pair[0]=="ballKind")return SelectBall(pair[1]);
                    if(pair==null||pair.Length!=2||!Page.GameEdit(pair[0],pair[1]))return false;
                    if(pair[0]=="task")ForgetCatch();
                    history=null;
                    return true;
                }
                if(op=="enterRange"||op=="empty"){
                    if(point==null||Page.QueryBlock!=null||value!=null)return false;
                    GameSearch();return true;
                }
                if(!(value is int))return false;
                if(history!=null)return history.Command(op,(int)value,Page);
                if(op=="select"||op=="activate"||op=="sort")return Dispatch(op,value);
                return false;
            }
            internal object LiveCommand(string op,object value){
                if(op=="host"){
                    if(disposed||closing||job!=null||host!=null||operation!=Operation.Idle)return false;
                    try{host=Runtime7.Bind(value as Bag);}catch(ArgumentException){return false;}
                    return host!=null;
                }
                if(host==null||disposed)return Command(op,value);
                if(!host.OnUI)return false;
                if(op=="state"){lock(gate)return DescribeGame();}
                if(lease==null&&operation==Operation.Idle){
                    if(op!="action"||value as string!="open")return Command(op,value);
                    if(!CanOpen)return false;
                    BeginGame();Notify();return true;
                }
                if(op=="dispose"||operation==Operation.Choosing)return false;
                if(op=="close"){
                    if(!closingGame){EndGame();Notify();}
                    return false;
                }
                if(closingGame)return false;
                if(op=="leave"){
                    if(LiveBusy){Page.Status="请先停止七代当前操作，再切换世代。";Notify();return false;}
                    active=false;ForgetCatch();ReleaseInput();if(video!=null)video.Hide();return true;
                }
                if(op=="enter"){active=true;closing=false;return true;}
                if(!active||closing)return false;
                bool handled;
                try{handled=GameCommand(op,value);}
                catch(Exception ex){Page.Status=ex.Message;handled=true;}
                if(handled)Notify();
                return handled;
            }
        }
    }
}
