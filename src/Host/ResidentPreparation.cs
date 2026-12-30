#if HAS_STANDBY && SESSION_SETUP
// One in-process task controller per edition. Data and JIT work have no HWND.
// The STA advances a constructor only between messages. No UI thread ever
// waits on a task while holding the navigation environment variable.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed partial class ResidentHost {
    sealed class TaskDesk {
        internal Form Form;
        internal Func<bool> Advance;
        internal int Step;
        internal string Navigation;
        internal Module Ready;
        internal bool Painted;
        internal void Release(){
            if(Form==null||Form.IsDisposed)return;
            if(Ready!=null)RetireStandby(Ready);
            else Form.Dispose();
            Form=null;
        }
    }
    readonly TaskDesk[] staged=new TaskDesk[8];
    readonly Task[] preparation=new Task[8];
    readonly bool[] skipped=new bool[8];
    bool preparing;
    void DiscardPrepared(){
        for(int n=4;n<=6;n++){
            var ticket=staged[n];
            staged[n]=null;
            if(ticket!=null)ticket.Release();
        }
    }
    // Compile only the host's first-paint methods. Do not instantiate a
    // control on a worker or read an engine before it passes verification.
    static void PrepareFirstFrame(){
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.DeclaredOnly|BindingFlags.Public|BindingFlags.NonPublic;
        try{
            var names=new HashSet<string>{"MoveNext","Attach","RefreshNow","Inputs","Buttons","Grid","OnPaint","State","PaintCartridges","BindColumns","Fit","DrawHeader"};
            var nav=typeof(ResidentHost).GetNestedTypes(BindingFlags.NonPublic).FirstOrDefault(t=>t.Name.StartsWith("<Navigate>",StringComparison.Ordinal));
            foreach(var t in new[]{nav,typeof(ResidentWorkbench),typeof(PlanPanel),typeof(PredictionTable),typeof(DeskHeader),typeof(DeskButton)}){
                if(t==null)continue;
                foreach(var m in t.GetConstructors(flags))if(!m.ContainsGenericParameters)
                    System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(m.MethodHandle);
                foreach(var m in t.GetMethods(flags))if(names.Contains(m.Name)&&!m.IsAbstract&&!m.ContainsGenericParameters)
                    System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(m.MethodHandle);
            }
            Trace("prepared shared code");
        }catch(Exception ex){Trace("first draw prepare failed "+ex.GetBaseException().Message);}
    }
    static void PrimeData(Assembly code,int n){
        if(n==7){
            var entry=code.GetType("ShinyPilot.Gen7.Workbench7",true).GetMethod("Connect");
            var dry=(Func<string,object,object>)entry.Invoke(null,new object[]{new Action(()=>{})});
            try{dry("state",null);}finally{dry("dispose",null);}
            return;
        }
        CompileControls(code,n);
        if(n==6)code.GetType("DeskCatalog6",true).GetMethod("Prepare").Invoke(null,null);
        if(n==4){
            var games=(Array)code.GetType("Game4",true).GetMethod("ForRegion").Invoke(null,new object[]{true});
            code.GetType("StaticEncounter",true).GetMethod("For").Invoke(null,new[]{games.GetValue(0)});
        }
    }
    Task PrimeCode(int n,Assembly code){
        return preparation[n]??(preparation[n]=Task.Run(()=>{
            try{PrimeData(code,n);Trace("prepared data "+n);}
            catch(Exception e){Trace("prepare data failed "+n+" "+e.GetBaseException().Message);}
        }));
    }
    // The small, embedded offline index has no game files. Prepare its
    // data after the first paint instead of waiting behind every emulator.
    bool gettingIndex;
    async void PrepareOfflineIndex(){
        if(LowResource||gettingIndex||!CanPrime||ExitRequested||Page(7)!=null||preparation[7]!=null||
           !String.IsNullOrEmpty(startupSave)||Environment.ProcessorCount<4)return;
        gettingIndex=true;
        try{
            var code=await Warm(7);
            if(!LowResource&&CanPrime&&Page(7)==null&&!pages.Values.Any(m=>m.Live||m.Busy))await PrimeCode(7,code);
        }catch(Exception e){Trace("offline preload skipped "+e.GetBaseException().Message);}
        finally{gettingIndex=false;}
    }
    bool Eligible(int n){
        if(skipped[n])return false;
        var page=Page(n);
        if(page!=null&&page.Setup==null)return false;
        if(n==3)return gba==null;
        if(n==7)return preparation[n]==null||!preparation[n].IsCompleted;
        return staged[n]==null||!staged[n].Painted;
    }
    string DefaultNav(int n){
        var m=Page(n);
        if(m!=null&&m.Setup!=null)return m.Setup.Navigation;
        string s=Active==null?"jp:1:":Active.Call("nav");
        return EffectiveNavigation(NewNavigation(s,n,gameChoice[n])??"jp:1:",n);
    }
    int[] ControllerOrder(){
        if(Current==3)return new[]{3,5,4,6,7};
        if(Current==5)return new[]{5,3,4,6,7};
        return new[]{Current,3,5,4,6,7};
    }
    bool AllowedToPrepare {
        get{return CanPrepare&&!pages.Values.Any(m=>m.Live||m.Busy)&&
            (input==null||clock.ElapsedMilliseconds-input.last>120);}
    }
    // Called after the first interactive paint and again after a settings
    // change. Foreground activation takes the exact same ticket at any step.
    async void PrepareControllers(){
        if(LowResource||preparing||!CanPrime||!String.IsNullOrEmpty(startupSave))return;
        preparing=true;StartIdleMonitor();
        try{
            await Task.Delay(150);
            if(!LowResource&&CanPrepare)PrepareOfflineIndex();
            while(!LowResource&&CanPrime){
                if(!AllowedToPrepare){await Task.Delay(200);continue;}
                var order=ControllerOrder();
                int pick=0;
                bool pendingWork=false;
                foreach(int n in order.Distinct()){
                    if(!Eligible(n))continue;
                    pendingWork=true;
                    try{
                        if(n==3){
                            BeginGba(Warm(3),DefaultNav(3).StartsWith("us:")?"us":"jp");
                            continue;
                        }
                        // Keep file reads and JIT bounded on machines with
                        // four logical CPUs. Always allow an explicit request.
                        if(assemblies[n]==null&&(assemblies.Count(t=>t!=null&&!t.IsCompleted)>0||
                           preparation.Any(t=>t!=null&&!t.IsCompleted)))continue;
                        var load=assemblies[n]??Warm(n);
                        if(!load.IsCompleted)continue;
                        var code=load.GetAwaiter().GetResult();
                        if(!PrimeCode(n,code).IsCompleted||n==7)continue;
                        pick=n;break;
                    }catch(Exception error){
                        skipped[n]=true;
                        Trace("background data "+n+" "+error.GetBaseException().Message);
                    }
                }
                if(!pendingWork){Trace("task controllers settled");return;}
                if(pick==0){await Task.Delay(32);continue;}
                if(!AllowedToPrepare)continue;
                // Avoid entering a whole unrelated WinForms layout pass while a GBA tab is receiving input.
                if(Current==3&&pick!=3&&input!=null&&clock.ElapsedMilliseconds-Math.Max(input.last,settledAt)<1100){
                    await Task.Delay(90);continue;
                }
                var item=staged[pick]??(staged[pick]=new TaskDesk{Navigation=DefaultNav(pick)});
                try{
                    if(item.Ready==null)AdvanceController(assemblies[pick].GetAwaiter().GetResult(),pick,item);
                    if(item.Ready!=null){
                        long stamp=clock.ElapsedMilliseconds;
                        item.Ready.Body.GetType().GetMethod("PrimeWorkbench").Invoke(item.Ready.Body,null);
                        item.Painted=true;
                        Trace("task controller primed "+pick+" "+item.Ready.Call("nav")+" paint="+(clock.ElapsedMilliseconds-stamp));
                    }
                }catch(Exception error){
                    skipped[pick]=true;staged[pick]=null;item.Release();
                    Trace("controller preparation stopped "+pick+" "+error);
                }
                // Use a timer, not a chain of BeginInvoke which could starve
                // input, painting, WM_CLOSE and the user's save-drop message.
                await Task.Delay(12);
            }
        }catch(Exception e){Trace("setup idle ended "+e.GetBaseException().Message);}
        finally{preparing=false;StopIdleMonitor();}
    }
    void AdvanceController(Assembly code,int n,TaskDesk item){
        string old=Environment.GetEnvironmentVariable(Gen34Save.View);
        long start=clock.ElapsedMilliseconds;
        try{
            Environment.SetEnvironmentVariable(Gen34Save.View,item.Navigation);
            if(item.Form==null){
                var type=code.GetType(n==6?"Pilot":"Window",true);
                item.Form=(Form)type.GetMethod("BeginDesk").Invoke(null,null);
                item.Advance=(Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>),item.Form,type.GetMethod("AdvanceDesk"));
            }else if(item.Advance!=null){
                if(item.Advance())item.Advance=null;
            }else{
                item.Ready=MountManaged(item.Form,item.Form.GetType(),n);
                if(item.Ready.Live||item.Ready.Busy)throw new InvalidOperationException("预加载不能启动游戏或操作存档。");
            }
        }finally{
            Environment.SetEnvironmentVariable(Gen34Save.View,old);
            long elapsed=clock.ElapsedMilliseconds-start;
            if(elapsed>=20)Trace("controller step "+n+"."+item.Step+" ms="+elapsed);
            item.Step++;
        }
    }
    async Task<Module> TakeController(Assembly code,int n,string nav){
        var item=staged[n]??(staged[n]=new TaskDesk{Navigation=nav});
        bool primed=item.Ready!=null;
        int step=item.Step;
        try{
            long slice=clock.ElapsedMilliseconds;
            while(item.Ready==null){
                if(disposedOnce||Disposing||IsDisposed||staged[n]!=item)throw new OperationCanceledException();
                AdvanceController(code,n,item);
                if(item.Ready==null&&clock.ElapsedMilliseconds-slice>=20){
                    await Task.Delay(1);slice=clock.ElapsedMilliseconds;
                }
            }
            var result=item.Ready;
            if(nav!=item.Navigation){
                string old=Environment.GetEnvironmentVariable(Gen34Save.View);
                try{
                    Environment.SetEnvironmentVariable(Gen34Save.View,nav);
                    result.Body.GetType().GetMethod("RestoreEmptyDesk").Invoke(result.Body,null);
                }finally{Environment.SetEnvironmentVariable(Gen34Save.View,old);}
            }
            Trace("controller used "+n+" primed="+primed+" step="+step+" nav="+result.Call("nav"));
            return result;
        }catch{
            item.Release();throw;
        }finally{if(staged[n]==item)staged[n]=null;}
    }
}
#endif
