using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Threading;

// Only the new console's RTC in an uninitialized Azahar snapshot is adjustable.
// No gameplay data is edited. The source snapshot stays intact in memory.
sealed class OpeningNotReadyException:InvalidOperationException{
 public OpeningNotReadyException(string message):base(message){}
}
sealed class BootClock {
 const long Epoch=3155673600000L;
 const string CoreHash="0812999E566EA3DEFC950A0D18D4F344DC2005E08621D3BA2C154F774E0EA37E";
 [DllImport("libzstd.dll")]static extern long ZSTD_compress(byte[] dst,long cap,byte[] src,long len,int level);
 public static void VerifyCore(){
#if STANDALONE
    if(NativeRuntime.LoadedCoreDigest!=CoreHash)
       throw new Exception("此模拟器内核尚未验证启动时间，已停止反查。");
#else
    using(var file=File.OpenRead(Path.Combine(NativeRuntime.DirectoryPath,"azahar_libretro.dll")))
    using(var hash=new System.Security.Cryptography.SHA256Cng())
      if(BitConverter.ToString(hash.ComputeHash(file)).Replace("-","")!=CoreHash)
         throw new Exception("此模拟器内核尚未验证启动时间，已停止反查。");
#endif
 }
 readonly byte[] source,body;
 readonly int position;
 public readonly long Time;
 public BootClock(byte[] snap,long captured){
   source=snap;body=State.Unpack(snap);
   if(State.RngOffset(body)>=0)throw new Exception("本次启动已越过时间校准点。");
   long now=captured;
   // SharedPageDef, counter=1, retail hardware, first hourly update in date_time_1.
   int found=-1;
   for(int i=256;i<Math.Min(body.Length-4096,0x400000);i++){
     if(body[i]!=1||body[i+4]!=1||body[i+0x86]!=1||BitConverter.ToInt32(body,i)!=1||
        BitConverter.ToInt64(body,i+80)!=268111856||BitConverter.ToInt64(body,i+88)!=0||
        BitConverter.ToInt64(body,i+32)!=0||BitConverter.ToInt64(body,i+72)<=0)continue;
     long date=BitConverter.ToInt64(body,i+64);
     if(date<now-7200000||date>now+7200000)continue;
     if(found>=0)throw new Exception("检测到多个模拟时钟，已停止。");
     found=i+64;
   }
   if(found<0)throw new Exception("无法核实新游戏的模拟时钟。");
   position=found;Time=BitConverter.ToInt64(body,position)-Epoch;
 }
 public byte[] At(long ms){
   if(Math.Abs(ms-Time)>2147600000L)throw new Exception("启动日期超出校准范围。");
   var tmp=new byte[source.Length+5242880];long n;
   try{
      Buffer.BlockCopy(BitConverter.GetBytes(ms+Epoch),0,body,position,8);
      n=ZSTD_compress(tmp,tmp.Length,body,body.Length,1);
   }finally{Buffer.BlockCopy(BitConverter.GetBytes(Time+Epoch),0,body,position,8);}
   if(n<=0||n>tmp.Length)throw new Exception("模拟时钟载入失败。");
   var dst=new byte[n+256];Buffer.BlockCopy(source,0,dst,0,256);
   Buffer.BlockCopy(tmp,0,dst,256,(int)n);
   return dst;
 }
 public static int Measure(long time,uint[] state,out int advances){
   // Slow file I/O can advance the virtual counter far beyond 30 seconds
   // in the first few video frames. This is a finite offline comparison, not
   // a wait. All four game words must still match exactly.
   for(int ms=0;ms<=300000;ms++){
      var t=new Tiny(unchecked((uint)(time+ms)));
      for(int j=0;j<=5;j++){
        if(t.Same(state)){advances=j;return ms;}
        t.Next();
      }
   }
   throw new OpeningNotReadyException("无法核对开场时差，已在取名前暂停。");
 }
 // Samples are local to one checkpoint. Reuse a measured offset rather
 // than interpolating between adjacent frames, which cannot produce the
 // requested seed. Two equal readings indicate a stable shift. With
 // jitter, prefer the most frequent reading closest to the median.
 internal static int EstimateDelay(int[] sample,int count){
    if(count<=2||sample[count-1]==sample[count-2])return sample[count-1];
    var ordered=sample.Take(count).OrderBy(d=>d).ToArray();
    int middle=ordered[count/2]+ordered[(count-1)/2];
    return ordered.GroupBy(d=>d).OrderByDescending(g=>g.Count())
           .ThenBy(g=>Math.Abs(g.Key*2-middle)).ThenBy(g=>g.Key).First().Key;
 }
 public static string Display(long ms){
    return new DateTime(2000,1,1).AddMilliseconds(ms).ToString("yyyy-MM-dd HH:mm:ss.fff");
 }
}
sealed class BootGoal{
 public long At;
 public Target Row;
 public int Advances;
 // Search milliseconds outward from the current virtual date. With a single ID
 // field, prioritize the first entry. For exact pairs, compare short re-entry
 // paths in parallel and stop when more searching would cost more than typing.
 public static BootGoal Find(long center,int advances,Filter f,Func<bool> cancel,Action<string> tell){
   f.Validate(true);
   if(f.Min!=0||f.TID<0&&f.SID<0)throw new Exception("反查需指定表 ID 或里 ID，最小重选次数设为 0。");
   var watch=Stopwatch.StartNew();
   int best=int.MaxValue;
   BootGoal goal=null;
   object gate=new object();
   int depth=Math.Min(f.Max,(f.TID>=0&&f.SID>=0||f.TSV>=0)?7:0);
   int batch=65536, threads=Math.Max(1,Math.Min(12,Environment.ProcessorCount-1));
   long range=1L<<32;
   long firstHit=0,lastReport=-1;
   for(long begin=0;begin<range;begin+=(long)batch*threads){
     if(cancel())throw new OperationCanceledException("已停止反查，未确认编号。");
     long elapsed=watch.ElapsedMilliseconds;
     if(elapsed/1000>lastReport){tell("正在反查启动时间，已用 "+elapsed/1000+" 秒…");lastReport=elapsed/1000;}
     Parallel.For(0,threads,k=>{
       long first=begin+(long)k*batch,end=Math.Min(range,first+batch);
       for(long n=first;n<end;n++){
         if((n&1023)==0&&(Volatile.Read(ref best)==0||cancel()))break;
         long stamp=center+((n&1)==0?n/2:-(n/2)-1);
         Tiny t=new Tiny(unchecked((uint)stamp));t.Skip(advances+11);
         int upto=Math.Min(depth,Volatile.Read(ref best)-1);
         for(int i=0;i<=upto;i++){
           uint value=t.Next();if(!f.IdOK(value))continue;
           lock(gate)if(i<best){
             if(goal==null)firstHit=watch.ElapsedMilliseconds;
             goal=new BootGoal{At=stamp,Advances=advances,Row=new Target{Id=value,Advance=i,Wait=i}};
             Volatile.Write(ref best,i);
           }
           break;
         }
       }
     });
     if(goal!=null&&(best==0||watch.ElapsedMilliseconds-firstHit>=best*2500L))break;
   }
   if(cancel())throw new OperationCanceledException("已停止反查，未确认编号。");
   if(goal==null)throw new Exception(f.Max==0?
      "没找到能直接命中这组 ID 的启动时间，已在取名前停止。可在本窗口改选，或选择「本局用 a 推进」。":
      "本轮启动时间未找到符合指定条件的短路径。请用手选列表搜索更远的目标。");
   return goal;
 }
}

// This checkpoint belongs to the current new game only. It never goes to disk.
sealed class IdBoot {
 public byte[] Point,Refined;
 public int Tick=16;
 public long Captured;
 public static IdBoot Capture(Retro game,Action paint){
    try{
       using(var wait=new FrameWait())for(int i=0;i<16;i++){
          long start=Stopwatch.GetTimestamp();
          game.StepLive(0,i==15,paint);
          wait.Sleep(Stopwatch.Frequency/160-(Stopwatch.GetTimestamp()-start));
       }
       return new IdBoot{Captured=(DateTime.Now-new DateTime(1900,1,1)).Ticks/10000,Point=game.Snapshot()};
    }catch(Exception ex){Console.Error.WriteLine(ex);return null;}
 }
}
partial class Hunt {
 public bool IdConfirmStarted;
 public string BootInfo;
 void Idle(int frames){
    for(int i=0;i<frames;i++){Check();game.StepLive(0,i==frames-1,paint);}
 }
 public State ReadOpening(out byte[] point){
    AwaitOpening();
    point=null;
    State state=null;
    foreach(int ticks in new[]{0,180,360,720,1440}){
       if(ticks>0)Idle(ticks);
       point=game.Snapshot();
       state=State.Read(State.Unpack(point,true),true);
       if(state!=null)break;
    }
    if(state==null)throw new OpeningNotReadyException("尚未读到完整开场资料，未发送按键。");
    if(state.Player.V!=Version||state.Player.Id!=0||state.Starter!=null||state.Foe!=null||
       (DetectIntro()==Intro.Unknown&&!AtNameYes(state.Player)))
       throw new Exception("当前画面不是可反查的新游戏开场，已暂停，未回退。");
    return state;
 }
 // Replaying a very early save point still schedules asynchronous boot
 // work. Find the last sample *before* TinyMT is created in this instance.
 // The very next frame gives us a measured offset without a blind replay.
 BootClock BeforeTitle(IdBoot boot,int first,out uint[] seed){
    boot.Refined=boot.Point;boot.Tick=16;seed=null;
    bool fallback=first==30;
    byte[] previous=boot.Point;int previousTick=16;
    for(int i=0;i<9;i++){
       Check();
       if(boot.Tick==16)game.Restore(boot.Point);
       int tick=boot.Tick==16?first:boot.Tick+1;
       Settle(tick-boot.Tick);
       var snap=game.Snapshot();
       var data=State.Unpack(snap,true);
       int off=State.RngOffset(data);
       if(off>=0){
          if(boot.Tick==16&&first>19){first-=3;continue;}
          if(tick==boot.Tick+1){
             seed=new uint[4];Buffer.BlockCopy(data,off,seed,0,16);
             if(seed.All(word=>word==0))seed=null;
          }
          break;
       }
       previous=boot.Refined;previousTick=boot.Tick;
       boot.Refined=snap;boot.Tick=tick;
       if(i==2)tell("正在定位本局乱数初始化前的画面…");
    }
    Check();
    // If a late snapshot straddled initialization, calibration must
    // replay an earlier one, not reload the same incomplete state.
    if(fallback&&previousTick>16){boot.Refined=previous;boot.Tick=previousTick;seed=null;}
    Console.WriteLine("RTC checkpoint="+boot.Tick+" adjacent="+(seed!=null));
    return new BootClock(boot.Refined,boot.Captured);
 }
 void Settle(int ticks){
    // Give the emulated filesystem and shader workers time to finish pending
    // startup work. Only pace the short RTC initialization interval.
    using(var idle=new FrameWait()){
       long period=Stopwatch.Frequency*(paceMs==0?5:paceMs)/1000;
       for(int i=0;i<ticks;i++){
          Check();long now=Stopwatch.GetTimestamp();
          game.Step(0,false);
          idle.Sleep(period-(Stopwatch.GetTimestamp()-now));
       }
    }
 }
 int paceMs;
 uint[] OpeningWords(byte[] point){
    game.Restore(point);Settle(12);Idle(100);
    for(int n=0;n<4;n++){
       Check();
       if(n>0){
          if(n==1)tell("正在等待模拟器完成开场初始化…");
          Idle(n==1?200:n==2?560:1200);
       }
       var data=State.Unpack(game.Snapshot(),true);
       int pos=State.RngOffset(data);
       if(pos>=0){
          var words=new uint[4];Buffer.BlockCopy(data,pos,words,0,16);
          if(words.Any(value=>value!=0))return words;
       }
    }
    throw new OpeningNotReadyException("暂时无法提早核实开场时钟。");
 }
 public Target FastId(NameChoice plan,Filter criteria,IdBoot boot,State opening){
    if(boot==null||Version<2)throw new Exception("缺少本局启动读取点，无法反查。");
    Check();BootClock.VerifyCore();
    tell("正在本窗口校准模拟时钟…");
    if(opening==null||opening.Player.V!=Version||opening.Player.Id!=0)throw new Exception("没有对应的新游戏现场。");
    BootGoal goal=null;
    // A transient one-call state can appear while the filesystem is still
    // loading. It is not a usable language menu even if a previous frame is
    // still visible. Measure multiple checkpoints, retaining the chosen ID.
    int trial=0;
    foreach(int tick in new[]{33,30,35}){
      paceMs=16;
      if(tick!=33)tell("正在等待开场加载稳定，保留原目标…");
      uint[] seed;
      var clock=BeforeTitle(boot,tick,out seed);
      int advances=2,delay;
      try{
         int count;
         // The allocation itself can be a frame earlier than seeding.
         // An incomplete sample is a reason to measure again from the
         // validated pre-init point, not to throw that point away.
         if(seed==null)delay=BootClock.Measure(clock.Time,OpeningWords(boot.Refined),out count);
         else try{delay=BootClock.Measure(clock.Time,seed,out count);}
         catch(OpeningNotReadyException){
            Console.WriteLine("RTC partial sample, rechecking after initialization");
            delay=BootClock.Measure(clock.Time,OpeningWords(boot.Refined),out count);
         }
         Console.WriteLine("RTC measure tick="+boot.Tick+" delay="+delay+" advances="+count);
         if(count>3)continue;
      }catch(OpeningNotReadyException e){Console.WriteLine("RTC sample unavailable tick="+tick+" "+e.Message);continue;}
      const int attempts=3;
      var samples=new int[attempts+1];samples[0]=delay;
      for(int pass=0;pass<attempts;pass++){
       trial++;
       Check();
       if(goal==null||goal.Advances!=advances)goal=BootGoal.Find(clock.Time+delay,advances,criteria,()=>Stop,tell);
       long launch=goal.At-delay;
       tell("正在核对启动时间  "+BootClock.Display(launch)+"  ·  第 "+trial+" 次");
       var point=clock.At(launch);Check();
       var expected=new Tiny(unchecked((uint)goal.At));expected.Skip(advances);
       try{
          int count;
          var early=OpeningWords(point);
          if(!expected.Same(early)){
             delay=BootClock.Measure(launch,early,out count);
             if(launch+delay!=goal.At){
                Console.WriteLine("RTC retry "+trial+" delay="+delay+" advances="+count);
                samples[pass+1]=delay;
                delay=BootClock.EstimateDelay(samples,pass+2);
                continue;
             }
          }
       }catch(OpeningNotReadyException e){
          Console.WriteLine("RTC candidate unavailable tick="+boot.Tick+" "+e.Message);
          samples[pass+1]=delay;continue;
       }
       // An image from the restored framebuffer can look like a language
       // menu while SD initialization is still replacing it. Require both
       // a current menu and the final RNG state before any button press.
       AwaitOpening(true);
       State actual=null;
       foreach(int ticks in new[]{120,240,480,720,1080,1440,1920}){
          Idle(ticks);
          if(!LanguageMenu()||!FirstLanguage())continue;
          var candidate=State.Read(State.Unpack(game.Snapshot(),true),true);
          if(candidate==null)continue;
          if(expected.Same(candidate.Tiny)){actual=candidate;break;}
          var prior=new Tiny(unchecked((uint)goal.At));prior.Skip(advances-1);
          if(!prior.Same(candidate.Tiny)){
             Console.WriteLine("RTC changed after early reading");
             break;
          }
          if(ticks>=240)tell("正在等游戏完成开场初始化，未确认名字…");
       }
       if(actual!=null&&LanguageMenu()&&FirstLanguage()){
          PrepareId(plan,actual);
          var verify=FirstIdState();verify.Skip(goal.Row.Wait);
          if(!criteria.IdOK(goal.Row.Id)||verify.Next()!=goal.Row.Id||goal.Row.Wait>criteria.Max)
             throw new Exception("开场候选与目标不一致，已暂停。");
          BootInfo=BootClock.Display(launch)+" · 重输 "+goal.Row.Wait+" 次";
          Key=BootInfo+" · "+Key;
          return goal.Row;
       }
       Console.WriteLine("RTC waiting for settled menu, retry from same point");
       samples[pass+1]=delay;
      }
    }
    throw new OpeningNotReadyException("未能核对本局开场时间。已保留原目标，未确认编号。");
 }
}
