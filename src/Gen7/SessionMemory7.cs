using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

sealed partial class FieldHunt7 {
    [StructLayout(LayoutKind.Sequential)]
    struct MemoryStatus {
        public uint Length,Load;
        public ulong TotalPhysical,AvailablePhysical,TotalCommit,AvailableCommit;
        public ulong TotalVirtual,AvailableVirtual,AvailableExtended;
    }
    [DllImport("kernel32.dll")]
    static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
    byte[] current;
    int loads;
    // Snapshot the UI choice once: a menu click must never change where
    // an active trial is executing, especially when the helper owns input.
    static int ReadProfile(){
        object value=AppDomain.CurrentDomain.GetData("ShinyPilot.Trials7.Mode");
        return value is int&&(int)value>=0&&(int)value<=2?(int)value:1;
    }
    readonly int mode7=ReadProfile();
    internal int Budget7(int requested){
        return mode7==2?Math.Min(requested,4):requested;
    }
    int readCount;
    int residentRestores;
    byte[] Snapshot(){
        // While moving forward we may read many states without a Restore.
        // Reclaim discarded arrays at boundaries, never while stepping inputs.
        if((++readCount%(mode7==2?3:5)==0 && GC.GetTotalMemory(false)>=300L*1024*1024)||UnderPressure())
            GC.Collect(2,GCCollectionMode.Forced,true);
#if GEN7_LIVE
        if(trial!=null&&UnderPressure()){
            FinishTrials();
            if(current!=null)return current;
        }
#endif
        if(UnderPressure())WaitForMemory();
#if GEN7_LIVE
        var bytes=trial==null?Core.Snapshot():trial.Snapshot();
        if(trial!=null)lastVerified=bytes;
#else
        var bytes=Core.Snapshot();
#endif
        current=bytes;
        return bytes;
    }
    static bool UnderPressure(){return Low(false);}
    static bool ReserveLow(){return Low(true);}
    static bool Low(bool reserve){
        var memory=new MemoryStatus{Length=(uint)Marshal.SizeOf(typeof(MemoryStatus))};
        if(!GlobalMemoryStatusEx(ref memory))return false;
        if(reserve)return memory.AvailableCommit<2500UL*1024*1024||memory.AvailablePhysical<1700UL*1024*1024;
        return memory.AvailableCommit<1200UL*1024*1024||memory.AvailablePhysical<660UL*1024*1024;
    }
    // Keep this very call on the emulation thread. Nothing advances or
    // consumes input while waiting. Stop and close still cancel via Check().
    void WaitForMemory(bool reserve=false){
        Release();
        Check();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        if(!Low(reserve)){Check();return;}
        say("可用内存偏低，已保留当前进度。内存恢复后自动继续，也可点「停止」。");
        int clear=0;
        while(clear<3){
            Check();
            System.Threading.Thread.Sleep(250);
            clear=Low(reserve)?0:clear+1;
        }
        Check();
        say("内存已恢复，继续当前任务。");
    }
#if GEN7_LIVE
    TrialSession7 trial;
    byte[] handover;
    byte[] lastVerified;
    void Rotate(){
        // Remain recoverable throughout low-memory waiting and startup.
        handover=current??trial.Snapshot();
        DropTrial();
    }

    void DropTrial(){
        var previous=trial;trial=null;
        if(previous!=null)previous.Dispose();
    }
#endif
    internal void FinishTrials(){
#if GEN7_LIVE
        if(trial==null&&handover==null)return;
        try{
            if(trial!=null){
                handover=current??lastVerified;
                if(current==null&&!trial.Failed)handover=trial.Snapshot();
            }
        }finally{
            Core.PendingTrial=handover;
            DropTrial();Release();
            if(GC.GetTotalMemory(false)>=300L*1024*1024)
                GC.Collect(2,GCCollectionMode.Forced,true);
            Core.CompleteTrial();
            current=handover;
            lastVerified=handover=null;
        }
#endif
    }
    // A staged point may already be the active state.
    void Restore(byte[] bytes){
        Check();
        if(ReferenceEquals(current,bytes))return;
#if GEN7_LIVE
        if(trial!=null&&(trial.Full||UnderPressure()))Rotate();
#endif
        if(UnderPressure())WaitForMemory();
        else if(++loads%5==0||GC.GetTotalMemory(false)>560L*1024*1024){
            GC.Collect();
            GC.WaitForPendingFinalizers();
            if(UnderPressure())WaitForMemory();
        }
        Check();
#if GEN7_LIVE
        if(mode7!=2&&Core.SessionLoads>=2){
            if(trial==null){
                if(ReserveLow())WaitForMemory(true);
                Check();
                trial=new TrialSession7(e,Check);
                trial.Balanced=mode7==1;
            }
            try{trial.Restore(bytes);lastVerified=bytes;handover=null;}
            catch{if(handover==null)handover=current??lastVerified;DropTrial();throw;}
        }else{
            if(mode7==2){
                // No speculative second core in low mode. The native core can
                // retain a worker per load. Stop before further restored input.
                if(residentRestores>=6)
                    throw new InvalidOperationException("低占用模式本次已恢复 6 次，已停手。请核对画面，继续长任务可切换至均衡模式。");
                if(Core.SessionLoads>=6){
                    GC.Collect(2,GCCollectionMode.Forced,true);
                    using(var me=Process.GetCurrentProcess())
                        if(me.PrivateMemorySize64>=2000L*1024*1024)
                            throw new InvalidOperationException("低占用模式下主窗口内存较高，已停手。请先核对游戏进度，保存后再重开游戏。");
                }
                residentRestores++;
            }
            Core.SessionLoads++;
            Core.Restore(bytes);
        }
#else
        Core.Restore(bytes);
#endif
        current=bytes;
    }
}

#if GEN7_LIVE
// A native core may retain workers after unserialize. Run speculative loads in
// bounded batches. There is one owner of real input and one UI for the session.
sealed class TrialSession7 : IDisposable {
    const int MaxState=512*1024*1024;
    const byte Load=1, Advance=2, Read=3;
    const int Limit=6;
    readonly Engine engine;
    readonly System.IO.Pipes.NamedPipeServerStream pipe;
    readonly BinaryReader reader;
    readonly BinaryWriter writer;
    readonly Process child;
    readonly Microsoft.Win32.SafeHandles.SafeFileHandle trialJob;
    int loads;
    readonly int[] batch=new int[60];
    int used;
    [DllImport("kernel32.dll")]static extern bool GetNamedPipeClientProcessId(IntPtr pipe,out int pid);
    [DllImport("kernel32.dll")]static extern bool GetNamedPipeServerProcessId(IntPtr pipe,out int pid);
    // A private, unnamed handle. The client never inherits it. Do not attach
    // the workbench, a previously running process or a client with a window.
    [StructLayout(LayoutKind.Sequential)]
    struct TrialLimits {
        public long ProcessTime,JobTime;
        public uint Flags;
        public UIntPtr MinWorkingSet,MaxWorkingSet;
        public uint Active;
        public UIntPtr Affinity;
        public uint Priority,Schedule;
        public ulong Reads,Writes,Other,ReadBytes,WriteBytes,OtherBytes;
        public UIntPtr ProcessMemory,JobMemory,PeakProcess,PeakJob;
    }
    [DllImport("kernel32.dll",ExactSpelling=true,CharSet=CharSet.Unicode,SetLastError=true)]
    static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateJobObjectW(IntPtr security,string name);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool SetInformationJobObject(Microsoft.Win32.SafeHandles.SafeFileHandle job,int kind,ref TrialLimits limits,uint length);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool AssignProcessToJobObject(Microsoft.Win32.SafeHandles.SafeFileHandle job,IntPtr process);
    Microsoft.Win32.SafeHandles.SafeFileHandle OwnTrial(){
        child.Refresh();
        if(child.HasExited||child.MainWindowHandle!=IntPtr.Zero)
            throw new IOException("未能确认无窗口的试遇进程，已停止。");
        var job=CreateJobObjectW(IntPtr.Zero,null);
        try{
            const uint KillOnClose=0x2000,OneClient=8;
            var limits=new TrialLimits{Flags=KillOnClose|OneClient,Active=1};
            if(job.IsInvalid||!SetInformationJobObject(job,9,ref limits,(uint)Marshal.SizeOf(typeof(TrialLimits)))||
                !AssignProcessToJobObject(job,child.Handle))
                throw new IOException("系统未允许独立管理试遇进程，已停止。",new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error()));
            return job;
        }catch{job.Dispose();throw;}
    }
    internal bool Balanced;
    int reads;
    internal bool Heavy {
        get{
            if(reads<6||Failed||used!=0)return false;
            child.Refresh();
            return child.PrivateMemorySize64>=(Balanced?1280L:1450L)*1024*1024;
        }
    }
    internal bool Full {get{child.Refresh();return loads>=(Balanced?4:Limit)||child.PrivateMemorySize64>(Balanced?1120L:1280L)*1024*1024;}}
    static string Host(){
        foreach(var a in AppDomain.CurrentDomain.GetAssemblies()){
            if(a.IsDynamic||a.GetType("ResidentHost",false)==null)continue;
            if(!String.IsNullOrEmpty(a.Location))return a.Location;
        }
        throw new InvalidOperationException("无法定位当前工作台。");
    }
    static byte[] GetBytes(BinaryReader r,int max){
        int n=r.ReadInt32();
        if(n<=0||n>max)throw new InvalidDataException("读取点长度异常。");
        var b=r.ReadBytes(n);if(b.Length!=n)throw new EndOfStreamException();return b;
    }
    static void Send(BinaryWriter w,byte[] b){w.Write(b.Length);w.Write(b);w.Flush();}
    // A client can exit before connecting. On .NET Framework the pipe's
    // IO completion can still signal its own wait handle after Close.
    // Pair Begin/End in the callback and never take ownership of that handle.
    static bool HandshakeReady(System.Threading.Tasks.Task operation){
        try{return operation.Wait(100);}
        catch(AggregateException error){
            var cause=error.GetBaseException();
            throw new IOException("试遇连接失败："+cause.Message,cause);
        }
    }
    static void DrainHandshake(System.Threading.Tasks.Task operation){
        if(operation==null)return;
        try{if(operation.Wait(1200))return;}
        catch(AggregateException){return;} // cancelled I/O after pipe disposal
        // Keep Stop bounded even if Windows schedules the callback late.
        operation.ContinueWith(t=>t.Exception.Handle(_=>true),
            System.Threading.CancellationToken.None,
            System.Threading.Tasks.TaskContinuationOptions.OnlyOnFaulted|
            System.Threading.Tasks.TaskContinuationOptions.ExecuteSynchronously,
            System.Threading.Tasks.TaskScheduler.Default);
    }
    internal TrialSession7(Engine e,Action check){
        engine=e;checkCancel=check;
        string key=Guid.NewGuid().ToString("N");
        pipe=new System.IO.Pipes.NamedPipeServerStream("sp7-"+key,System.IO.Pipes.PipeDirection.InOut,1,
            System.IO.Pipes.PipeTransmissionMode.Byte,System.IO.Pipes.PipeOptions.Asynchronous,65536,65536);
        System.Threading.Tasks.Task pending=null;
        try{
            int pid;using(var me=Process.GetCurrentProcess())pid=me.Id;
            var info=new ProcessStartInfo(Host(),"--sp-trials7 "+pid+" "+key){
                UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden};
            pending=System.Threading.Tasks.Task.Factory.FromAsync(
                pipe.BeginWaitForConnection,pipe.EndWaitForConnection,null);
            child=Process.Start(info);
            for(int n=0;!HandshakeReady(pending);n++){
                check();if(child.HasExited||n>=150||e.Exit)throw new IOException("试遇进程未连接。");
            }
            int peer;
            if(!GetNamedPipeClientProcessId(pipe.SafePipeHandle.DangerousGetHandle(),out peer)||peer!=child.Id)
                throw new IOException("试遇连接不匹配。");
            // Pair the exact Process.Start handle before disclosing any game
            // paths. EOF is still the normal exit. Closing the last job handle
            // also covers a lost owner while client shutdown itself is stuck.
            trialJob=OwnTrial();
            check();
            reader=new BinaryReader(pipe);writer=new BinaryWriter(pipe);
            writer.Write(e.Version);writer.Write(e.Rom);writer.Write(e.RuntimeFolder);writer.Write(e.MainFile);writer.Flush();
            pending=System.Threading.Tasks.Task.Factory.StartNew((Action)Ack,
                System.Threading.CancellationToken.None,System.Threading.Tasks.TaskCreationOptions.None,
                System.Threading.Tasks.TaskScheduler.Default);
            for(int n=0;!HandshakeReady(pending);n++){
                check();
                if(n>=450||child.HasExited)throw new IOException("试遇进程准备超时。");
            }
            check();
            e.Core.TrialStep=Step;
        }catch{
            try{Dispose();}finally{DrainHandshake(pending);}
            throw;
        }
    }
    void Ack(){
        int tag=reader.ReadByte();
        if(tag!=1)throw new IOException(tag==0?reader.ReadString():"试遇回执异常。");
    }
    // Kill only the child we own on a stalled request. The STA gets an
    // IO error and hands back its last completed point; never abandon a read
    // thread that might consume another command's reply.
    internal bool Failed {get;private set;}
    readonly Action checkCancel;
    void Request(Action command){
        if(Failed)throw new IOException("试遇连接已断开。");
        int busy=1,seconds=0,cancelSeconds=0;
        using(var timer=new System.Threading.Timer(_=>{
            bool stop=engine.Exit;
            try{checkCancel();}catch(OperationCanceledException){stop=true;}
            if(stop)System.Threading.Interlocked.Increment(ref cancelSeconds);
            if(System.Threading.Interlocked.Increment(ref seconds)<30&&cancelSeconds<5)return;
            if(System.Threading.Interlocked.Exchange(ref busy,0)!=1)return;
            trialJob.Dispose();
        },null,1000,1000)){
            try{command();}
            catch(IOException ex){Failed=true;throw new IOException("试遇进程响应中断，已停止。请核对当前画面。",ex);}
            finally{System.Threading.Interlocked.Exchange(ref busy,0);}
        }
    }
    internal void Restore(byte[] bytes){Request(()=>LoadPoint(bytes));}
    void LoadPoint(byte[] data){
        used=0;writer.Write(Load);Send(writer,data);Ack();loads++;
    }
    internal byte[] Snapshot(){
        byte[] result=null;
        Request(()=>{writer.Write(Read);writer.Flush();Ack();result=GetBytes(reader,MaxState);});
        reads++;return result;
    }
    void Step(int keys,bool show){
        batch[used++]=keys;
        if(!show&&used<60)return;
        Request(()=>SendSteps(show));
    }
    void SendSteps(bool show){
        var core=engine.Core;
        writer.Write(Advance);writer.Write(used);
        for(int i=0;i<used;i++)writer.Write(batch[i]);
        writer.Write(core.StickX);writer.Write(core.StickY);writer.Write(core.X);writer.Write(core.Y);
        writer.Write(core.Touch);writer.Write(show);writer.Flush();
        used=0;Ack();
        if(!reader.ReadBoolean())return;
        int x=reader.ReadInt32(),y=reader.ReadInt32();
        if(x!=400||y!=480)throw new IOException("双屏尺寸异常。");
        var f=core.Frame;if(f==null||f.Width!=x||f.Height!=y)core.Frame=f=new VideoFrame(x,y);
        int off=0;
        while(off<f.Bytes.Length){
            int m=reader.Read(f.Bytes,off,f.Bytes.Length-off);if(m==0)throw new EndOfStreamException();off+=m;
        }
        core.Updated=true;
    }
    public void Dispose(){
        engine.Core.TrialStep=null;
        // EOF shuts down an idle helper without a potentially blocking write.
        try{
            pipe.Dispose();
            if(child!=null)using(child){
                if(trialJob!=null&&!child.WaitForExit(4500)){
                    trialJob.Dispose();
                    child.WaitForExit(2000);
                }
            }
        }finally{if(trialJob!=null)trialJob.Dispose();}
    }
    internal static int Run(string[] args){
        int pid;Guid key;
        if(args.Length!=3||!int.TryParse(args[1],out pid)||pid<=0||!Guid.TryParseExact(args[2],"N",out key))return 2;
        using(var owner=Process.GetProcessById(pid))
        using(var channel=new System.IO.Pipes.NamedPipeClientStream(".","sp7-"+key.ToString("N"),System.IO.Pipes.PipeDirection.InOut)){
            channel.Connect(5000);
            int peer;
            if(!GetNamedPipeServerProcessId(channel.SafePipeHandle.DangerousGetHandle(),out peer)||peer!=pid)return 3;
            owner.Exited+=(s,e)=>Environment.Exit(4);owner.EnableRaisingEvents=true;
            var r=new BinaryReader(channel);var w=new BinaryWriter(channel);
            var c=new Retro{Resolution=1};
            string tmp=null;
            try{
                int v=r.ReadInt32();string rom=r.ReadString();c.RuntimeFolder=r.ReadString();
                string save=r.ReadString();
                ShinyPilot.Gen7.Runtime7.CheckGame(rom,v);
                var data=Save7.Read(save);
                if(data.Version!=v)throw new InvalidDataException("试遇进度版本不符。");
                var store=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Temp","ShinyPilot7");
                tmp=DB.StartFolder(v,data,0,store);
                c.Open(rom,tmp);
                for(int i=1;i<=18000;i++){
                    c.Step(0,i%60==0);
                    if(c.Updated&&Engine.Lit(c.Frame))break;
                    if(i==18000)throw new IOException("试遇进程未收到游戏画面。");
                }
                w.Write((byte)1);w.Flush();
                int loaded=0;
                byte[] packet=null;
                while(true){
                    byte cmd;try{cmd=r.ReadByte();}catch(EndOfStreamException){return 0;}
                    
                    if(cmd==Load){
                        if(++loaded>Limit)throw new IOException("试遇次数超出上限。");
                        c.Restore(GetBytes(r,MaxState));w.Write((byte)1);
                    }else if(loaded!=0&&cmd==Read){
                        int size=c.SerializeTrial(ref packet);
                        w.Write((byte)1);w.Write(size);w.Write(packet,0,size);w.Flush();
                    }else if(loaded!=0&&cmd==Advance){
                        int n=r.ReadInt32();if(n<=0||n>60)return 6;
                        var k=new int[n];for(int i=0;i<n;i++)k[i]=r.ReadInt32();
                        c.StickX=r.ReadInt16();c.StickY=r.ReadInt16();c.X=r.ReadInt16();c.Y=r.ReadInt16();
                        c.Touch=r.ReadBoolean();bool show=r.ReadBoolean();
                        for(int i=0;i<n;i++)c.Step(k[i],show&&i+1==n);
                        c.Touch=false;c.StickX=c.StickY=0;c.Keys=0;
                        w.Write((byte)1);w.Write(c.Updated);
                        if(c.Updated){w.Write(c.Frame.Width);w.Write(c.Frame.Height);w.Write(c.Frame.Bytes);}
                    }else return 7;
                    w.Flush();
                }
            }catch(Exception ex){
                try{w.Write((byte)0);w.Write(ex.Message);w.Flush();}catch{}
                return 8;
            }finally{
                try{c.Close();}finally{if(tmp!=null&&Directory.Exists(tmp))try{Directory.Delete(tmp,true);}catch(IOException){}}
            }
        }
    }
}
#endif
