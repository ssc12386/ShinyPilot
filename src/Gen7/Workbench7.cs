using System;
using System.IO;
using System.Linq;
using System.Threading;
using Bag = System.Collections.Generic.Dictionary<string,object>;

namespace ShinyPilot.Gen7 {
    public static partial class Workbench7 {
        // The normal build has no runtime bridge. A live build still needs
        // an explicit host binding before any game operation is available.
        public static Func<string,object,object> Connect(Action changed) {
#if GEN7_LIVE
            return new Session(changed).LiveCommand;
#else
            return new Session(changed).Command;
#endif
        }
        sealed class Job {
            internal volatile bool Canceled;
            internal Search7 Search;
            internal string Path;
            internal Options7 Owner;
        }
        sealed partial class Session {
            readonly object gate=new object();
            readonly Options7[] pages=new Options7[4];
            Action changed;
            int index=2;
            bool active=true,closing,disposed,worker;
            Job job;
            Options7 Page {get{return pages[index]??(pages[index]=new Options7(index));}}
            internal Session(Action callback) {
                changed=callback;
#if GEN7_LIVE
                chooseExport=ChooseExport;
#endif
            }

            static Bag Button(string key,string label,bool enabled,string tip) {
                return new Bag{{"key",key},{"label",label},{"enabled",enabled},{"tip",tip}};
            }
            Bag[] Actions(){
                string reason=Page.LiveReason;
                return new[]{
                    Button("import","导入存档",active && !closing && !disposed,"只读导入七代 main，自动识别游戏和语言。"),
                    Button("read","读取现场",false,reason),
                    Button("run","自动刷闪",false,reason),
                    Button("stop","停止",active && job!=null,"停止当前导入。"),
                    Button("manual","手动操作",false,reason),
                    Button("open","打开游戏",false,reason),
                    Button("export","导出存档",false,"请先在游戏内保存进度。")
                };
            }
            Bag State(){
                bool busy=job!=null;
                var p=Page;
                var place=p.SelectedPlace;
                var state=new Bag{
                    {"game",Options7.Games[index]},{"task",p.Task},{"language",p.Language},{"saveName",p.SaveName},
                    {"consoleArea",place!=null?place.ConsoleName:"未设置"},
                    {"consolePattern",place!=null?place.Form:"未读取"},
                    {"consoleTitle",place!=null?place.Title:"未设置"},
                    {"consoleKey",place!=null?(place.Country+","+place.Region):""},
                    {"status",p.Status},{"hint",p.Hint},{"live",false},{"busy",busy},
                    {"ballKind",""},{"ballValues",new string[0]},{"ballOptions",new string[0]},
                    {"ballEnabled",false},{"oneClickCatch",false},{"catchKey",""},
                    {"catchHint",index<2?Options7.Unsupported:"请进入究极日月单只野生战斗，在可投球的指令菜单按 F8 读取。"},
                    {"fields",p.Fields(active && !busy && !closing && !disposed).ToArray()},{"actions",Actions()}
                };
                p.Result.Describe(state,p.Task,busy,p.Block??p.BeforePlay);
#if GEN7_LIVE
                p.DescribeStation(state);
#endif
                return state;
            }
            void Notify(){
                Action callback;
                lock(gate)callback=disposed||closing?null:changed;
                if(callback!=null)try{callback();}catch(ObjectDisposedException){}catch(InvalidOperationException){}
            }
            void Cancel(){
                if(job==null)return;
                job.Canceled=true;
                job.Owner.Status="已停止，保留上一次完成的结果。";
                job=null;
            }
            void Start(Job next){
                Cancel();
                job=next;
                Page.Status=job.Search==null?"正在校验存档…":"正在计算推进 "+job.Search.Low+"–"+job.Search.High+"…";
                // Only one worker per connection. Repeated stop/search or imports
                // replace the pending request without starting competing searches.
                if(worker)return;
                worker=true;
                if(!ThreadPool.QueueUserWorkItem(Run)){
                    worker=false;job=null;
                    throw new InvalidOperationException("未能启动后台查询。");
                }
            }
            void Run(object ignored){
                for(;;){
                    Job current;
                    lock(gate){
                        current=job;
                        if(current==null){worker=false;return;}
                    }
                    Save7 save=null;
                    string error=null;
                    try{
                        if(current.Search!=null)current.Search.Run(()=>current.Canceled);
                        else save=Save7.Read(current.Path);
                    }catch(Exception e){error=e.Message;}
                    lock(gate){
                        if(current!=job || current.Canceled || closing || disposed)continue;
                        job=null;
                        try{
                            if(error!=null)current.Owner.Status=(current.Search==null?"导入失败，已保留原数据。":"查询失败。")+error;
                            else if(save!=null){
                                var target=pages[save.Version]??(pages[save.Version]=new Options7(save.Version));
                                if(target!=current.Owner)current.Owner.Status="已保留该版本的设置。";
                                target.Import(save,Path.GetFileName(current.Path));
#if GEN7_LIVE
                                target.ExportSource=Path.GetFullPath(current.Path);
#endif
                                index=save.Version;
#if GEN7_LIVE
                                // P0-2: Auto-open registered US/UM ROM right after importing main so user enters playable map directly.
                                if(save.Version>=2&&host!=null&&lease==null&&operation==Operation.Idle&&active&&!closing&&!disposed){
                                    string regRom=AppDomain.CurrentDomain.GetData("ShinyPilot.Local."+DB.Games[save.Version]) as string;
                                    if(!string.IsNullOrEmpty(regRom)&&File.Exists(regRom)){
                                        try{
                                            if(!host.Owner.IsDisposed&&host.Owner.IsHandleCreated)
                                                host.Owner.BeginInvoke((Action)(()=>{
                                                    if(CanOpen&&!LiveBusy&&lease==null&&index==save.Version)BeginGame();
                                                }));
                                        }catch(Exception){}
                                    }
                                }
#endif
                            }else current.Owner.Status=current.Owner.Result.Publish(current.Search);
                        }catch(Exception e){current.Owner.Status="未能更新结果。"+e.Message;}
                    }
                    Notify();
                }
            }
            bool Dispatch(string op,object value){
                if(op=="import"){
                    var path=value as string;
                    if(string.IsNullOrWhiteSpace(path))return false;
                    Start(new Job{Owner=Page,Path=path});
                    return true;
                }
                if(op=="action"){
                    string key=value as string;
                    if(!Actions().Any(a=>(string)a["key"]==key && (bool)a["enabled"]))return false;
                    if(key=="stop"){Cancel();return true;}
                    return false; // host owns the import dialog
                }
                if(job!=null)return false;
                if(op=="edit"){
                    var pair=value as string[];
                    if(pair==null || pair.Length!=2 || pair[0]==null || pair[1]==null)return false;
                    if(pair[0]=="game"){
                        int target=Array.IndexOf(Options7.Games,pair[1]);
                        if(target<0 || index==target)return false;
                        index=target;
                        return true;
                    }
                    return Page.Edit(pair[0],pair[1]);
                }
                if(!(value is int))return false;
                if(op=="select")return Page.Result.Select((int)value);
                if(op=="sort")return Page.Result.Sort(Page.Task,(int)value);
                if(op=="activate"){
                    string s=Page.Result.Activate(Page.Task,(int)value);
                    if(s==null)return false;
                    Page.Status=s;
                    return true;
                }
                return false;
            }
            internal object Command(string op,object value){
                bool notify;
                lock(gate){
                    if(disposed)return op=="dispose"||op=="close";
                    if(op=="state")return State();
                    if(op=="places")return ConsolePlace.Selectable.Select(pl=>new[]{
                        pl.ConsoleId.ToString(),pl.Country.ToString(),pl.Region.ToString(),pl.Pattern.ToString(),
                        pl.ConsoleName,pl.Nation,pl.City,pl.Form,pl.CountryEn,pl.CityEn,pl.SearchAliases
                    }).ToArray();
                    if(op=="close"){Cancel();closing=true;active=false;return true;}
                    if(op=="dispose"){Cancel();disposed=true;changed=null;Array.Clear(pages,0,pages.Length);return true;}
                    if(op=="leave"){active=false;return true;}
                    if(op=="enter"){active=true;closing=false;return true;}
                    if(!active || closing)return false;
                    if(op=="focus")return true;
                    try{notify=Dispatch(op,value);}
                    catch(Exception e){Page.Status=e.Message;notify=true;}
                }
                if(notify)Notify();
                return notify;
            }
        }
    }
}
