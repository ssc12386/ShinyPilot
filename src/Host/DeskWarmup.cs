// Additive implementation for the existing ResidentHost. Controls are always
// created on their owning UI thread. A preview never receives files or starts a game.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed partial class ResidentHost {
    sealed class StandbyDesk {
        internal Module Page;
        internal string Nav;
    }
    readonly Dictionary<int,StandbyDesk> standby=new Dictionary<int,StandbyDesk>();
    int firstDesk;
    readonly bool[] desktopCodeReady=new bool[7];
    bool CanPrime {get{return !ExitRequested&&!IsDisposed&&!Disposing&&IsHandleCreated;}}
    bool CanPrepare {
        get {
#if LOCAL_IMPORT
            if(localDialog!=null||readingLocal)return false;
#endif
            return CanPrime&&!choosingGeneration&&!moving&&Active!=null&&!Active.Busy&&!Active.Live&&Enabled
                &&WindowState!=FormWindowState.Minimized&&!view.IsDisposed&&view.Enabled;
        }
    }
    // Bound JIT work to desktop constructors / layout. No assembly code is invoked
    // on the background thread, nor is the process-wide language variable changed.
    static void CompileControls(Assembly asm,int gen){
        // Prepare compiler-generated step methods as well as ordinary code.
        var t=asm.GetType(gen==6?"Pilot":"Window",false);
        if(t==null)return;
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly;
        var names=new HashSet<string>{"InitWorkspace","BuildLayout","Reflow","Arrange","RefreshWorkspace","BuildTasks","Switch","ChooseTask","OnPaint","BuildShell","Sync","BuildFlow","BindDesk","StartSuite","InstallWorkspace","RestoreNavigation","UpdateView","Change","PaintTasks","Compact","LayoutTasks","SyncFlow"};
        if(gen==4||gen==5)names.UnionWith(new[]{"BuildHeader","BuildBody","BuildWild","BuildFilters","BuildResults","BuildId",
            "BuildKeyGuide","InitDesk","InitCompact","InitFlow","SelectTab","Labels","ChooseVersion","PickStarter","PrepareCompanion"});
        foreach(var inner in t.GetNestedTypes(BindingFlags.NonPublic)){
            if(!inner.Name.StartsWith("<BuildDesktop>")&&!inner.Name.StartsWith("<BuildTaskWindow>")&&!inner.Name.StartsWith("<BuildLayoutSteps>"))continue;
            var move=inner.GetMethod("MoveNext",flags);
            if(move!=null&&!move.ContainsGenericParameters)RuntimeHelpers.PrepareMethod(move.MethodHandle);
        }
        foreach(var ty in new[]{t,t.GetNestedType("PilotWorkspace",BindingFlags.NonPublic)}){
            if(ty==null)continue;
            foreach(var m in ty.GetConstructors(flags))if(!m.ContainsGenericParameters)RuntimeHelpers.PrepareMethod(m.MethodHandle);
            foreach(var m in ty.GetMethods(flags))if(names.Contains(m.Name)&&!m.IsAbstract&&!m.ContainsGenericParameters)RuntimeHelpers.PrepareMethod(m.MethodHandle);
        }
    }
    // Only observe this workbench's own UI queue. An input event, a page
    // transition or a close request always outranks speculative code work.
    sealed class InputActivity:IMessageFilter {
        internal long last;
        public bool PreFilterMessage(ref Message m){
            if((m.Msg>=0x100&&m.Msg<=0x109)||(m.Msg>=0x200&&m.Msg<=0x20e)||m.Msg==0x112||m.Msg==0x10||m.Msg==0x21b||m.Msg==0x211||m.Msg==0x212)
                last=clock.ElapsedMilliseconds;
            return false;
        }
    }
    InputActivity input;
    long settledAt;
    void StartIdleMonitor(){
        if(input!=null)return;
        input=new InputActivity();
        Application.AddMessageFilter(input);
    }
    void StopIdleMonitor(){
        if(input!=null){Application.RemoveMessageFilter(input);input=null;}
    }
    static int[] OrderAfter(int n){
        if(n==3)return new[]{5,4,6};
        return n==4?new[]{5,6}:n==5?new[]{4,6}:new[]{4,5};
    }
    bool WaitingForGba {get{return CanPrime&&Current==0&&pending==3&&moving&&gba!=null&&String.IsNullOrEmpty(startupSave);}}
    void StageDesk(Assembly code,int n,string state){
        if(Page(n)!=null||standby.ContainsKey(n))return;
        string nav=EffectiveNavigation(NewNavigation(state,n,gameChoice[n]),n);
        if(nav==null)return;
        long began=clock.ElapsedMilliseconds;
        try{
            var next=Managed(code,n,nav);
            standby[n]=new StandbyDesk{Page=next,Nav=nav};
            Trace("standby "+n+" ms="+(clock.ElapsedMilliseconds-began));
        }catch(Exception e){Trace("standby build "+n+" "+e.GetBaseException().Message);}
    }
    bool primingEnded;
    async void PrimeDesk(int first,string nav){
        if(firstDesk!=0||!CanPrime)return;
        firstDesk=first;
#if SESSION_SETUP
        // The common editor schedules and cancels its own background work.
        // An explicit save or local-library import cannot prime empty forms.
        primingEnded=true;await Task.FromResult(0);
#else
        StartIdleMonitor();
        try{
            // Only read the other DS module on blank starts. Constructor and
            // control creation stay on the UI thread and keep their normal
            // priority. Never block the foreground on a speculative read.
            if((first==4||first==5)&&Environment.ProcessorCount>=4&&String.IsNullOrEmpty(startupSave)){
                int partner=first==5?4:5;
                try{
                    var partnerCode=await Warm(partner);
                    if(!CanPrime)return;
                    if(CanPrepare&&Active.Generation==first){
                        await Task.Run(()=>CompileControls(partnerCode,partner));
                        desktopCodeReady[partner]=true;
                        Trace("partner code ready "+partner);
                    }
                }catch(Exception e){Trace("standby partner "+e.GetBaseException().Message);}
            }
            // The GBA UI has its own STA. Only stage the common Gen 5
            // destination while the *initial* Gen 3 page is still loading.
            if(first==3&&String.IsNullOrEmpty(startupSave)){
                await Task.Yield();
                if(WaitingForGba){
                    var code=await Warm(5);
                    if(WaitingForGba)StageDesk(code,5,nav);
                }
            }
        }catch(Exception e){Trace("standby stopped "+e.GetBaseException().Message);}
        finally{primingEnded=true;}
#endif
    }
    string EffectiveNavigation(string value,int n){
#if LOCAL_IMPORT
        if(value!=null)return PreferredNavigation(n,value,null);
#endif
        return value;
    }
    static string NewNavigation(string state,int n,string choice){
        var parts=state.Split(':');
        if(parts.Length!=3)return null;
        return parts[0]+":"+parts[1]+":"+(choice??"");
    }
    // Called after the foreground is usable. Building another WinForms
    // tree here can stall even an actively used Tk window. Only verify and
    // JIT code. Never delay a user request behind a background constructor.
    async void QueueDesks(){
        try{
            if(firstDesk==0||!CanPrime||!String.IsNullOrEmpty(startupSave))return;
            if(firstDesk!=3)await Task.Delay(firstDesk==6?300:570);
            long until=clock.ElapsedMilliseconds+5000;
            while(CanPrime&&!primingEnded&&clock.ElapsedMilliseconds<until)await Task.Delay(100);
            if(!CanPrepare||!primingEnded)return;
            if(firstDesk!=3&&gba==null){
                try{
                    var code=await Warm(3);
                    if(CanPrepare&&gba==null)WarmGba(code,EffectiveNavigation(Active.Call("nav"),3).StartsWith("us:",StringComparison.Ordinal)?"us":"jp");
                }catch(Exception e){Trace("standby GBA "+e.GetBaseException().Message);}
            }
            foreach(var n in OrderAfter(firstDesk)){
                if(!CanPrime)return;
                if(desktopCodeReady[n]||Page(n)!=null||standby.ContainsKey(n))continue;
                // Once navigation has begun, prioritize the requested page.
                // Stop speculation entirely while playing, importing or closing.
                long deadline=clock.ElapsedMilliseconds+5000;
                while(CanPrime&&(moving||(n==6&&clock.ElapsedMilliseconds-Math.Max(settledAt,input==null?0:input.last)<1500))){
                    if(Page(n)!=null||clock.ElapsedMilliseconds>=deadline)break;
                    await Task.Delay(120);
                }
                if(!CanPrepare)return;
                if(Page(n)!=null||standby.ContainsKey(n))continue;
                try{
                    var code=await Warm(n);
                    if(!CanPrepare)return;
                    if(Page(n)!=null)continue;
                    await Task.Run(()=>CompileControls(code,n));
                    Trace("desktop code ready "+n);
                }catch(Exception e){Trace("standby JIT "+e.GetBaseException().Message);}
            }
        }catch(Exception e){Trace("standby stopped "+e.GetBaseException().Message);}
        finally{StopIdleMonitor();}
    }
    Module TakeManaged(Assembly code,int n,string nav){
        StandbyDesk staged;
        if(standby.TryGetValue(n,out staged)){
            standby.Remove(n);
            Module cached=staged.Page;
            if(!cached.Body.IsDisposed&&!cached.Live&&!cached.Busy){
                if(n==6&&staged.Nav.StartsWith("us:",StringComparison.Ordinal)&&!nav.StartsWith("us:",StringComparison.Ordinal)){
                    RetireStandby(cached);
                    return Managed(code,n,nav);
                }
                if(staged.Nav!=nav){
                    var old=Environment.GetEnvironmentVariable(Gen34Save.View);
                    try{
                        Environment.SetEnvironmentVariable(Gen34Save.View,nav);
                        const BindingFlags mask=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
                        var form=cached.Body;var type=form.GetType();
                        if(n==6){
                            type.GetMethod("StartSuite",mask).Invoke(form,new object[]{new string[0]});
                        }else{
                            var workspace=type.GetField("workspace",mask).GetValue(form);
                            workspace.GetType().GetMethod("RestoreNavigation",mask).Invoke(workspace,null);
                        }
                    }catch(Exception e){
                        Trace("standby refresh "+e.GetBaseException().Message);
                        RetireStandby(cached);
                    }finally{Environment.SetEnvironmentVariable(Gen34Save.View,old);}
                }
                if(!cached.Body.IsDisposed){Trace("used standby "+n);return cached;}
            }
        }
        return Managed(code,n,nav);
    }
    // Hidden Forms have FormClosed cleanup for their timers and companion
    // windows. Do not run FormClosing, which also writes gameplay settings.
    static void RetireStandby(Module m){
        var form=m.Body as Form;
        if(form==null||form.IsDisposed)return;
        try{
            var cleanup=typeof(Form).GetMethod("OnFormClosed",BindingFlags.NonPublic|BindingFlags.Instance);
            cleanup.Invoke(form,new object[]{new FormClosedEventArgs(CloseReason.FormOwnerClosing)});
        }catch(Exception ex){Trace("standby cleanup "+ex.GetBaseException().Message);}
        finally{form.Dispose();}
    }
    void DisposeUnvisited(){
#if SESSION_SETUP
        DiscardPrepared();
#endif
        foreach(var spare in standby.Values)RetireStandby(spare.Page);
        standby.Clear();
    }
}
