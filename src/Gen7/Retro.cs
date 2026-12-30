using System;
using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Text;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Collections.Generic;

// x64 libretro frontend. All calls including snapshots run on one emulation thread.
class Retro {
    const string Core="azahar_libretro.dll";
    public delegate void VoidCall();
    delegate byte Env(int cmd,IntPtr data);
    delegate void Video(IntPtr data,int width,int height,IntPtr pitch);
    delegate void Sample(short l,short r);
    delegate IntPtr Batch(IntPtr data,IntPtr length);
    delegate short Input(int port,int dev,int index,int key);
    delegate IntPtr Resolve(string name);
    delegate IntPtr Buffer();
    [StructLayout(LayoutKind.Sequential)]
    struct AvInfo {
        public uint width,height,maxWidth,maxHeight;
        public float aspect;
        public double fps,rate;
    }
    internal readonly GameAudio3DS Audio=new GameAudio3DS();
#if SIX_DESK || GEN7_LIVE
    // The native core caches its first writable SD path for the lifetime of
    // the DLL. Own one handle for one game, from load to shutdown. In particular,
    // never let a second player write to the previous game's working directory.
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true,SetLastError=true)]
    static extern IntPtr LoadLibraryExW(string path,IntPtr reserved,uint flags);
    [DllImport("kernel32.dll",ExactSpelling=true)] static extern bool FreeLibrary(IntPtr module);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int GetModuleFileNameW(IntPtr module,StringBuilder path,int size);
    IntPtr sessionCore;
    internal string RuntimeFolder;
    T Native<T>(string name) where T:class{
        var p=GetProcAddress(sessionCore,name);
        if(p==IntPtr.Zero)throw new EntryPointNotFoundException(name);
        return (T)(object)Marshal.GetDelegateForFunctionPointer(p,typeof(T));
    }
    void LoadSession(){
#if GEN7_LIVE
        string rootDir=RuntimeFolder;
#else
        string rootDir=NativeRuntime.DirectoryPath;
#endif
        if(String.IsNullOrEmpty(rootDir)||!Path.IsPathRooted(rootDir))throw new InvalidOperationException("模拟器目录无效。");
        string path=Path.GetFullPath(Path.Combine(rootDir,Core));
        if(GetModuleHandle(Core)!=IntPtr.Zero)throw new InvalidOperationException("上次的游戏尚未完全退出。请关闭工具再打开，以保护原进度。");
        using(var file=File.OpenRead(path))
        using(var hash=new System.Security.Cryptography.SHA256Cng()){
            if(BitConverter.ToString(hash.ComputeHash(file)).Replace("-","")!="0812999E566EA3DEFC950A0D18D4F344DC2005E08621D3BA2C154F774E0EA37E")
                throw new InvalidDataException("模拟器组件校验失败。");
            sessionCore=LoadLibraryExW(path,IntPtr.Zero,0x100|0x800);
            if(sessionCore==IntPtr.Zero)throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            var actual=new StringBuilder(2048);
            int length=GetModuleFileNameW(sessionCore,actual,actual.Capacity);
            if(length<=0||length>=actual.Capacity||!String.Equals(actual.ToString(),path,StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("模拟器组件与核准目录不一致。");
        }
        retro_set_environment=Native<Fn_retro_set_environment>("retro_set_environment");
        retro_set_input_poll=Native<Fn_retro_set_input_poll>("retro_set_input_poll");
        retro_set_input_state=Native<Fn_retro_set_input_state>("retro_set_input_state");
        retro_set_audio_sample=Native<Fn_retro_set_audio_sample>("retro_set_audio_sample");
        retro_set_audio_sample_batch=Native<Fn_retro_set_audio_sample_batch>("retro_set_audio_sample_batch");
        retro_set_video_refresh=Native<Fn_retro_set_video_refresh>("retro_set_video_refresh");
        retro_init=Native<Fn_retro_init>("retro_init");
        retro_load_game=Native<Fn_retro_load_game>("retro_load_game");
        retro_run=Native<Fn_retro_run>("retro_run");
        retro_get_system_av_info=Native<Fn_retro_get_system_av_info>("retro_get_system_av_info");
        retro_unload_game=Native<Fn_retro_unload_game>("retro_unload_game");
        retro_deinit=Native<Fn_retro_deinit>("retro_deinit");
        retro_serialize_size=Native<Fn_retro_serialize_size>("retro_serialize_size");
        retro_serialize=Native<Fn_retro_serialize>("retro_serialize");
        retro_unserialize=Native<Fn_retro_unserialize>("retro_unserialize");
    }
    delegate void Fn_retro_set_environment(Env env);
    Fn_retro_set_environment retro_set_environment;
    delegate void Fn_retro_set_input_poll(VoidCall cb);
    Fn_retro_set_input_poll retro_set_input_poll;
    delegate void Fn_retro_set_input_state(Input cb);
    Fn_retro_set_input_state retro_set_input_state;
    delegate void Fn_retro_set_audio_sample(Sample cb);
    Fn_retro_set_audio_sample retro_set_audio_sample;
    delegate void Fn_retro_set_audio_sample_batch(Batch cb);
    Fn_retro_set_audio_sample_batch retro_set_audio_sample_batch;
    delegate void Fn_retro_set_video_refresh(Video cb);
    Fn_retro_set_video_refresh retro_set_video_refresh;
    delegate void Fn_retro_init();
    Fn_retro_init retro_init;
    delegate byte Fn_retro_load_game(IntPtr[] info);
    Fn_retro_load_game retro_load_game;
    delegate void Fn_retro_run();
    Fn_retro_run retro_run;
    delegate void Fn_retro_get_system_av_info(out AvInfo info);
    Fn_retro_get_system_av_info retro_get_system_av_info;
    delegate void Fn_retro_unload_game();
    Fn_retro_unload_game retro_unload_game;
    delegate void Fn_retro_deinit();
    Fn_retro_deinit retro_deinit;
    delegate long Fn_retro_serialize_size();
    Fn_retro_serialize_size retro_serialize_size;
    delegate byte Fn_retro_serialize(byte[] data,long size);
    Fn_retro_serialize retro_serialize;
    delegate byte Fn_retro_unserialize(byte[] data,long size);
    Fn_retro_unserialize retro_unserialize;
#else
    [DllImport(Core)] static extern void retro_set_environment(Env env);
    [DllImport(Core)] static extern void retro_set_input_poll(VoidCall cb);
    [DllImport(Core)] static extern void retro_set_input_state(Input cb);
    [DllImport(Core)] static extern void retro_set_audio_sample(Sample cb);
    [DllImport(Core)] static extern void retro_set_audio_sample_batch(Batch cb);
    [DllImport(Core)] static extern void retro_set_video_refresh(Video cb);
    [DllImport(Core)] static extern void retro_init();
    [DllImport(Core)] static extern byte retro_load_game(IntPtr[] info);
    [DllImport(Core)] static extern void retro_run();
    [DllImport(Core)] static extern void retro_get_system_av_info(out AvInfo info);
    [DllImport(Core)] static extern void retro_unload_game();
    [DllImport(Core)] static extern void retro_deinit();
    [DllImport(Core)] static extern long retro_serialize_size();
    [DllImport(Core)] static extern byte retro_serialize(byte[] data,long size);
    [DllImport(Core)] static extern byte retro_unserialize(byte[] data,long size);
#endif
    [DllImport("user32")] static extern IntPtr GetDC(IntPtr window);
    [DllImport("user32")] static extern int ReleaseDC(IntPtr window,IntPtr dc);
    [DllImport("opengl32")] static extern bool wglDeleteContext(IntPtr context);
    [DllImport("gdi32")] static extern int ChoosePixelFormat(IntPtr dc,byte[] pfd);
    [DllImport("gdi32")] static extern bool SetPixelFormat(IntPtr dc,int fmt,byte[] pfd);
    [DllImport("opengl32")] static extern IntPtr wglCreateContext(IntPtr dc);
    [DllImport("opengl32")] static extern bool wglMakeCurrent(IntPtr dc,IntPtr ctx);
    [DllImport("opengl32")] static extern IntPtr wglGetProcAddress(string name);
    [DllImport("kernel32")] static extern IntPtr GetModuleHandle(string name);
    [DllImport("kernel32",ExactSpelling=true)] static extern IntPtr GetProcAddress(IntPtr lib,string name);
    [DllImport("opengl32")] static extern void glReadPixels(int x,int y,int w,int h,int format,int type,[Out] byte[] data);
    [DllImport("opengl32")] static extern void glReadBuffer(int mode);
    [DllImport("opengl32")] static extern void glPixelStorei(int param,int value);
    readonly List<Delegate> keep=new List<Delegate>();
    readonly Dictionary<string,IntPtr> strings=new Dictionary<string,IntPtr>();
    T Pin<T>(T cb) where T:class {keep.Add(cb as Delegate);return cb;}
    IntPtr Str(string s){
        IntPtr p;
        if(!strings.TryGetValue(s,out p)){
            byte[] b=Encoding.UTF8.GetBytes(s+"\0");
            p=Marshal.AllocHGlobal(b.Length);Marshal.Copy(b,0,p,b.Length);strings[s]=p;
        }
        return p;
    }
    IntPtr FindGL(string name){
        var p=wglGetProcAddress(name);
        return p==IntPtr.Zero?GetProcAddress(GetModuleHandle("opengl32.dll"),name):p;
    }
    Control surface;
    IntPtr windowHandle,dc,context;
    bool libraryOpen,gameOpen;
    VoidCall reset;
    string root;
    public string Error="";
#if !STANDALONE
    internal int BenchPercent=100;
    internal bool BenchChange;
#endif
    byte EnvironmentCall(int cmd,IntPtr data){
        switch(cmd&0xFFFF){
        case 9:case 31:Marshal.WriteIntPtr(data,Str(root));return 1;
        case 3:Marshal.WriteByte(data,1);return 1;
        case 6:case 60: Error=Marshal.PtrToStringAnsi(Marshal.ReadIntPtr(data));Console.WriteLine(Error);return 1;
        case 10:case 11:case 16:case 18:case 32:case 37:case 44:case 53:case 67:return 1;
        case 52:Marshal.WriteInt32(data,2);return 1;
#if !STANDALONE
        case 17:Marshal.WriteByte(data,BenchChange?(byte)1:(byte)0);BenchChange=false;return 1;
#endif
        case 15:
            string key=Marshal.PtrToStringAnsi(Marshal.ReadIntPtr(data));
            string value=null;
#if !STANDALONE
            if(key=="citra_cpu_clock_percentage")value=BenchPercent.ToString();
#endif
            if(key=="citra_region_value"&&NewLanguage!=0)value=(Place??ConsolePlace.Default(NewLanguage)).CoreName;
            if(key=="citra_language_value"&&NewLanguage==1)value="Japanese";
            if(key=="citra_language_value"&&NewLanguage==2)value="English";
            if(key=="citra_resolution_factor")value=Resolution.ToString();
            if(key=="citra_graphics_api") value="OpenGL";
            if(key=="citra_is_new_3ds")value="Old 3DS";
            if(key=="citra_use_libretro_save_path")value="LibRetro Default";
            if(key=="citra_layout_option")value="default";
            if(key=="citra_use_disk_shader_cache")value="enabled";
            if(value==null)return 0;
            Marshal.WriteIntPtr(data,8,Str(value));return 1;
        case 14:
            reset=(VoidCall)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(data,8),typeof(VoidCall));
            Marshal.WriteIntPtr(data,16,Marshal.GetFunctionPointerForDelegate(Pin<Buffer>(()=>IntPtr.Zero)));
            Marshal.WriteIntPtr(data,24,Marshal.GetFunctionPointerForDelegate(Pin<Resolve>(FindGL)));return 1;
        case 36:return 1;
        default:return 0;
        }
    }
    public int Resolution=2;
    public int NewLanguage;
    internal ConsolePlace Place;
    public int Keys;
    public short X,Y,StickX=0,StickY=0;
    public void Pointer(int x,int y,bool down){X=(short)((x-200)*163);Y=(short)((y-240)*136);Touch=down;}
    public bool Touch,Capture,Updated;
    public VideoFrame Frame;
    public long Ticks;
    short Read(int port,int dev,int index,int id){
        if(port!=0)return 0;
        if(dev==5&&index==0)return id==0?StickX:StickY;
        if(dev==1)return (short)(id==256?Keys:(Keys>>id)&1);
        if(dev==6 && index==0)return id==0?X:id==1?Y:(short)((id==2||id==3)&&Touch?1:0);
        return 0;
    }
    void Draw(IntPtr data,int w,int h,IntPtr pitch){
        if(!Capture||data==IntPtr.Zero||w<=0||h<=0||w>1200||h>1200)return;
        if(Frame==null||Frame.Width!=w||Frame.Height!=h)Frame=new VideoFrame(w,h);
        glReadBuffer(0x405);glPixelStorei(0x0D02,0);
        glReadPixels(0,0,w,h,0x80E1,0x1401,Frame.Bytes);
        Updated=true;
    }
    internal Action ContextReady;
    public void Open(string file,string dir){
        Directory.CreateDirectory(dir);
        root=Path.GetFullPath(dir).Replace('\\','/');
        surface=new Control{Size=new Size(800,960)};
        windowHandle=surface.Handle;dc=GetDC(windowHandle);
        byte[] pfd=new byte[40];pfd[0]=40;pfd[2]=1;pfd[4]=37;pfd[9]=32;pfd[23]=24;pfd[24]=8;
        if(dc==IntPtr.Zero||!SetPixelFormat(dc,ChoosePixelFormat(dc,pfd),pfd)||(context=wglCreateContext(dc))==IntPtr.Zero||!wglMakeCurrent(dc,context))
            throw new Exception("无法创建 OpenGL 上下文。");
#if SIX_DESK || GEN7_LIVE
        LoadSession();
#endif
        if(ContextReady!=null)ContextReady();
        retro_set_environment(Pin<Env>(EnvironmentCall));
        retro_set_input_poll(Pin<VoidCall>(()=>{}));
        retro_set_input_state(Pin<Input>(Read));
        retro_set_audio_sample(Pin<Sample>(Audio.Sample));
        retro_set_audio_sample_batch(Pin<Batch>(Audio.Batch));
        retro_set_video_refresh(Pin<Video>(Draw));
        retro_init();libraryOpen=true;
        gameOpen=retro_load_game(new[]{Str(Path.GetFullPath(file)),IntPtr.Zero,IntPtr.Zero,IntPtr.Zero})!=0;
        if(!gameOpen||reset==null)
            throw new Exception("游戏打开失败。"+Error);
        reset();
        try{AvInfo info;retro_get_system_av_info(out info);Audio.Configure(info.rate);}
        catch(EntryPointNotFoundException){Audio.Configure(0);}
    }
    #if GEN7_LIVE
    internal Action<int,bool> TrialStep;
    internal int SessionLoads;
    // Keep the last actual battle recoverable even if the first native
    // handover fails. Only a successful load re-enables gameplay.
    internal byte[] PendingTrial;
    internal void CompleteTrial(){
        if(PendingTrial==null)return;
        try{Restore(PendingTrial);PendingTrial=null;}
        catch(Exception ex){throw new IOException("试遇进度仍保留，已锁定输入。请在当前窗口按 F8 重试恢复。",ex);}
    }
#endif
    public void Step(int keys,bool capture){
        Updated=false;Capture=capture;Keys=keys;
#if GEN7_LIVE
        if(PendingTrial!=null)return;
        if(TrialStep!=null){TrialStep(keys,capture);Ticks++;return;}
#endif
        retro_run();Ticks++;if(Audio.Active)Audio.Flush();
    }
    // Accelerated automation is never paced by the UI. Always read the last
    // frame of an input sequence for the visual checks, even above 60 Hz.
    long nextPreview;
    public void StepLive(int keys,bool checkpoint,Action present){
#if !STANDALONE
        if(BatchFrames){Step(keys,checkpoint);return;}
#endif
        long now=Stopwatch.GetTimestamp();
        Step(keys,checkpoint||now>=nextPreview);
        if(!Updated)return;
        nextPreview=now+Stopwatch.Frequency/60;
        present();
    }
#if GEN7_LIVE
    internal int SerializeTrial(ref byte[] packet){
        if(PendingTrial!=null||TrialStep!=null)throw new InvalidOperationException();
        long size=retro_serialize_size();
        if(size<=0||size>512L*1024*1024)throw new InvalidOperationException("此时不能读取现场，请等待游戏进入稳定画面。");
        int n=(int)size,capacity=(n+0x1fffff)&~0x1fffff;
        if(packet==null||packet.Length<n||packet.Length-capacity>32*1024*1024)
            packet=new byte[capacity];
        else Array.Clear(packet,0,n);
        if(retro_serialize(packet,size)==0)throw new InvalidOperationException("现场读取失败。");
        return n;
    }
#endif
    public byte[] Snapshot(){
#if GEN7_LIVE
        CompleteTrial();
#endif
#if !STANDALONE
        long begin=Stopwatch.GetTimestamp();
#endif
        long n=retro_serialize_size();
        if(n<=0||n>512*1024*1024)throw new Exception("此时不能读取现场，请等待游戏进入稳定画面。");
        byte[] bytes=new byte[n];
        if(retro_serialize(bytes,n)==0)throw new Exception("现场读取失败。");
#if !STANDALONE
        if(TraceSteps)Console.WriteLine("Snapshot {0} {1}ms {2}KiB {3:F2}",Ticks,1000*(Stopwatch.GetTimestamp()-begin)/Stopwatch.Frequency,n/1024,timeline.Elapsed.TotalSeconds);
#endif
        return bytes;
    }
#if !STANDALONE
    internal bool TraceSteps;
    internal bool BatchFrames {get;set;}
    internal readonly Stopwatch timeline=Stopwatch.StartNew();
#endif
    public void Restore(byte[] data){
        Audio.Enable(false);
        if(retro_unserialize(data,data.Length)==0)throw new Exception("无法恢复读取点，已停止。");
#if !STANDALONE
        if(TraceSteps)Console.WriteLine("Restore {0} {1:F2}",Ticks,timeline.Elapsed.TotalSeconds);
#endif
    }
    public void Close(){
        Audio.Close();
        try{
           if(gameOpen){gameOpen=false;retro_unload_game();}
        }finally{
           try{if(libraryOpen){libraryOpen=false;retro_deinit();}}
           finally{
#if SIX_DESK || GEN7_LIVE
              if(sessionCore!=IntPtr.Zero){FreeLibrary(sessionCore);sessionCore=IntPtr.Zero;}
#endif
              if(context!=IntPtr.Zero){
                 wglMakeCurrent(IntPtr.Zero,IntPtr.Zero);
                 wglDeleteContext(context);context=IntPtr.Zero;
              }
              if(dc!=IntPtr.Zero){ReleaseDC(windowHandle,dc);dc=IntPtr.Zero;}
              foreach(var p in strings.Values)Marshal.FreeHGlobal(p);
              strings.Clear();keep.Clear();Frame=null;reset=null;
              if(surface!=null){surface.Dispose();surface=null;}
              windowHandle=IntPtr.Zero;
           }
        }
    }
}

// PCM from the running core only. The emulator thread controls playback.
// No clock waits, system volume changes, file capture or timers. Silence is the
// fallback if Windows has no working endpoint. Audio never drives game timing.
sealed class GameAudio3DS {
    [StructLayout(LayoutKind.Sequential, Pack=2)]
    struct Format {
        public ushort tag, channels;
        public uint rate, bytes;
        public ushort align, bits, extra;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Header {
        public IntPtr data;
        public uint length, recorded;
        public UIntPtr user;
        public uint flags, loops;
        public IntPtr next;
        public UIntPtr reserved;
    }
    const string Lib="winmm.dll";
    [DllImport(Lib)] static extern uint waveOutOpen(out IntPtr handle,uint id,ref Format fmt,IntPtr callback,IntPtr tag,uint flags);
    [DllImport(Lib)] static extern uint waveOutPrepareHeader(IntPtr handle,IntPtr header,int size);
    [DllImport(Lib)] static extern uint waveOutUnprepareHeader(IntPtr handle,IntPtr header,int size);
    [DllImport(Lib)] static extern uint waveOutWrite(IntPtr handle,IntPtr header,int size);
    [DllImport(Lib)] static extern uint waveOutReset(IntPtr handle);
    [DllImport(Lib)] static extern uint waveOutClose(IntPtr handle);
    const int Slots=8;
    static readonly int Size=Marshal.SizeOf(typeof(Header));
    static readonly int Flags=Marshal.OffsetOf(typeof(Header),"flags").ToInt32();
    readonly IntPtr[] blocks=new IntPtr[Slots];
    readonly bool[] sent=new bool[Slots];
    readonly short[] input=new short[16384];
    readonly object gate=new object();
    int count, pending, cursor, blockSamples;
    long retry;
    IntPtr handle;
    internal volatile bool Active;
    internal int Rate;
    internal long Submitted, NonSilent, Completed, Dropped, Resets;
    internal uint Error;
    internal void Configure(double hz){
        Rate=hz>=8000 && hz<=192000 ? (int)Math.Round(hz) : 0;
        blockSamples=2*((Rate+99)/100);
    }
    internal void Sample(short l,short r){
        if(!Active)return;
        lock(gate){
            if(!Active||count+2>input.Length)return;
            input[count++]=l;input[count++]=r;
        }
    }
    internal IntPtr Batch(IntPtr data,IntPtr frames){
        if(!Active||data==IntPtr.Zero)return frames;
        long n=frames.ToInt64();
        if(n<=0||n>1048576)return frames;
        lock(gate){
            if(!Active)return frames;
            int take=Math.Min((int)n,(input.Length-count)/2);
            if(take!=0)Marshal.Copy(data,input,count,2*take);
            count+=2*take;
            Dropped+=n-take;
        }
        return frames;
    }
    void Check(uint result){
        if(result==0)return;
        Error=result;
        throw new InvalidOperationException("Audio endpoint unavailable");
    }
    bool Open(){
        if(handle!=IntPtr.Zero)return true;
        if(Stopwatch.GetTimestamp()<retry)return false;
        var f=new Format{tag=1,channels=2,rate=(uint)Rate,bytes=(uint)(4*Rate),align=4,bits=16};
        IntPtr device;
        Check(waveOutOpen(out device,UInt32.MaxValue,ref f,IntPtr.Zero,IntPtr.Zero,0));
        handle=device;
        for(int i=0;i<Slots;i++){
            var h=Marshal.AllocHGlobal(Size+blockSamples*2);
            blocks[i]=h;
            Marshal.StructureToPtr(new Header{data=IntPtr.Add(h,Size),length=(uint)(blockSamples*2)},h,false);
            Check(waveOutPrepareHeader(handle,h,Size));
        }
        Error=0;
        return true;
    }
    // Never write to a block that the Windows mixer still owns.
    bool Free(){
        if(!sent[cursor])return true;
        if((Marshal.ReadInt32(blocks[cursor],Flags)&1)==0)return false;
        sent[cursor]=false;Completed++;
        return true;
    }
    internal void Flush(){
        if(!Active)return;
        try{
            lock(gate){
                if(count==0)return;
                if(!Open()){count=0;return;}
                int start=0;
                while(start<count){
                    if(!Free()){Dropped+=(count-start)/2;break;}
                    int len=Math.Min(count-start,blockSamples-pending);
                    var h=blocks[cursor];
                    Marshal.Copy(input,start,IntPtr.Add(h,Size+pending*2),len);
                    bool signal=false;
                    for(int j=start;j<start+len;j++)if(input[j]!=0){signal=true;break;}
                    if(signal)NonSilent+=len/2;
                    pending+=len;start+=len;
                    if(pending==blockSamples){
                        Check(waveOutWrite(handle,h,Size));
                        sent[cursor]=true;Submitted+=pending/2;
                        pending=0;cursor=(cursor+1)%Slots;
                    }
                }
                count=0;
            }
        }catch(Exception){Fail();}
    }
    internal void Enable(bool on){
        if(Active==on)return;
        if(on){Active=Rate>0;return;}
        Active=false;
        try{
            lock(gate){
                count=pending=cursor=0;
                if(handle!=IntPtr.Zero){Check(waveOutReset(handle));Resets++;}
                Array.Clear(sent,0,sent.Length);
            }
        }catch(Exception){Fail();}
    }
    void Fail(){
        retry=Stopwatch.GetTimestamp()+Stopwatch.Frequency*5;
        Close();
    }
    internal void Close(){
        Active=false;
        lock(gate){
            count=pending=cursor=0;
            if(handle==IntPtr.Zero)return;
            try{
                waveOutReset(handle);
                for(int i=0;i<Slots;i++){
                    IntPtr h=blocks[i];blocks[i]=IntPtr.Zero;sent[i]=false;
                    if(h==IntPtr.Zero)continue;
                    // A device failure must never leave Windows using freed memory.
                    if(waveOutUnprepareHeader(handle,h,Size)==0)Marshal.FreeHGlobal(h);
                }
                waveOutClose(handle);
            }catch(Exception){}finally{handle=IntPtr.Zero;}
        }
    }
}
