using System;
using System.Linq;
using System.Collections.Generic;

// One trial always begins at a checkpoint in this session. Only actual game
// inputs are sent. Encounter results must come back from the live state.
sealed class FieldTrial7 {
    public int Attempt,Wait,EC=-1,PID=-1,Advanced,Target=-1,EggUse,Pressed=-1,Movement,Hook=-1;
    public Mon7 Monster;
    public bool Matched,Fresh;
    public int Position {get{return Monster!=null&&Monster.IsEgg?PID:EC;}}
    // Positions (draws) and input waits (video ticks) use different clocks.
    public int Delay {get{return Pressed>=0&&Position>=Pressed?Position-Pressed:-1;}}
    public byte[] State;
    public string Detail {
        get {
            var m=Monster;
            string a=string.Format("第 {0} 次   等 {1} 帧   ",Attempt,Wait);
            if(m==null)return a+"尚未检测到新对手";
            return a+(m.Shiny?"★ ":"")+DB.Name(m.Species|(m.Form<<11))+(m.IsEgg?"的蛋   EC "+m.EC.ToString("X8"):"   Lv."+m.MetLevel+"   EC +"+EC)+
                "   PID "+m.PID.ToString("X8")+(Target>0&&PID>0?"   目标 +"+Target+"   实际 +"+PID+"   偏差 "+(PID-Target).ToString("+0;-0;0"):"")+
                (Delay>=0?"   触发后消耗 "+Delay:"")+"   "+m.IvText+(Matched?"   已核对":"   待确认");
        }
    }
}
sealed partial class FieldHunt7 {
    readonly Engine e;
    readonly Func<bool> canceled;
    readonly Action<string> say;
    readonly Action<FieldHunt7> act;
    public Action<FieldTrial7> Inspect;
    public Action<int,VideoFrame> Observe;
    public Action<byte[],int> Checkpoint;
    public Func<byte[],MainRng,Save7,Mon7> ReadTarget;
    public Func<Mon7,int,bool> ExtraMatch;
    public bool Gift,AllowEmpty;
    // A short bracket can cross the target without bracketing the
    // input. A delayed animation sometimes consumes more draws for an
    // earlier input. Only a selected static row gets this timing search.
    internal bool SingleStation,SelectedGift;
    internal int StationPid=-1;
    internal static int UntriedInput(IDictionary<int,int> waits,int closest,int suggestion,int direction){
        // A single outlier should never cause a large detour.
        // Favor new ticks on the side that brings us closer, testing the
        // opposite side as well. Never repeat a completed wait in this pass.
        int bias=direction<0?-1:1;
        int next=suggestion-closest;
        if(Math.Abs((long)next)<=4&&suggestion>=0&&!waits.ContainsKey(suggestion))return suggestion;
        for(int radius=1;radius<=20;radius++){
            int a=closest+bias*radius,b=closest-bias*radius;
            if(a>=0&&!waits.ContainsKey(a))return a;
            if(b>=0&&!waits.ContainsKey(b))return b;
        }
        return -1;
    }
    public bool MeterEachWindow;
    public bool OnlyShiny=true;
    public Func<FieldTrial7,bool> TargetMatch;
    public int RetryRead=300,MaxTrials=50,MaxDraws=450000,MinOffset,InitialDelay,ExpectedSpecies;
    bool IsTargetHit(FieldTrial7 t){
        if(t==null||t.Monster==null||!t.Fresh||!t.Matched)return false;
        if(TargetMatch!=null)return TargetMatch(t);
        return t.Monster.Shiny;
    }
    public double InitialRate;
    public int TrialNumber {get;private set;}
    public Save7 Player {get;private set;}
    public MainRng Source {get;private set;}
    public ulong[] Draws {get;private set;}
    public FieldTrial7 Last {get;private set;}
    public VideoFrame Frame {get{return e.Core.Frame;}}
    public Retro Core {get{return e.Core;}}
    public int Version {get{return e.Version;}}
    public int Attempts {get{return !Gift && Player.Charm?3:1;}}
    Mon7 old;
    int limit;
    public FieldHunt7(Engine engine,Func<bool> stop,Action<string> status,Action<FieldHunt7> action){
        e=engine;canceled=stop;say=status;act=action;
    }
    void Check(){if(canceled())throw new OperationCanceledException();}
    public void Release(){Core.Touch=false;Core.StickX=Core.StickY=0;Core.Keys=0;}
    public void Step(int n,int key=0,int x=0,int y=0,bool tap=false){
        Core.Touch=tap;
        if(tap)Core.Pointer(x,y,true);
        Core.StickX=tap?(short)0:(short)x;Core.StickY=tap?(short)0:(short)y;
        try{
            if(n>0)current=null;
            for(int t=0;t<n;t++){
                Check();
                bool show=t==n-1 || t%60==59;
                e.Tick(key<0?(t%12<6?-key:0):key,show);
            }
        }finally{Release();}
        if(Observe!=null)Observe(n,Frame);
    }
    public void Tap(int x,int y,int n=10){Step(n,0,x,y,true);}
    public void Button(int key,int wait,int n=10){Step(n,key);Step(wait);}
    static bool Same(Mon7 a,Mon7 b){return a!=null&&b!=null&&a.EC==b.EC&&a.PID==b.PID&&a.Species==b.Species;}
    public static bool Match(Mon7 m,MainRow r){
        return m!=null&&r!=null&&m.PID==r.PID&&m.EC==r.EC&&m.Shiny==r.Shiny&&m.Nature==r.Nature&&
            m.Ability+1==r.Ability&&m.Gender==r.Gender&&m.IV.SequenceEqual(r.IV);
    }
    public static bool IsShiny(uint pid,uint id){uint w=pid^id;return ((w^(w>>16))&65535)<16;}
    public MainRow Prediction(Mon7 m,int ec,int perfect,int ability,int sync=-1) {
        int index=ec-(Gift?0:61);
        if(index<0)return null;
        var plan=new MainPlan{TID=Player.TID,SID=Player.SID,Kind=Gift?MainKind.Gift:MainKind.Stationary,GenderRatio=DB.Ratio(m.Species),
            Charm=Player.Charm,Perfect=perfect,Ability=ability,SyncNature=sync,PartnerCap=PartnerCap};
        return plan.Roll(Draws,index);
    }
    bool CheckStats(Mon7 m,int ec){
        if(ExtraMatch!=null)return ExtraMatch(m,ec);
        if(PartnerCap)return IsPartner(m)&&Match(m,Prediction(m,ec,0,1));
        int perfect=DB.Perfect(m.Species);
        // Variable species may have fixed ability and / or guaranteed values
        // (e.g. a legendary). Validate every field, not just a matching PID.
        foreach(int count in perfect==0?new[]{0,3}:new[]{perfect,0})
        foreach(int ability in new[]{0,1,2,3})
            if(Match(m,Prediction(m,ec,count,ability)))return true;
        return false;
    }
    public void Begin(byte[] state){
        Release();Check();
        if(Version!=2&&Version!=3)throw new InvalidOperationException("现场试遇仅支持究极之日与究极之月。");
        var raw=MainRng.Unpack(state);
        Source=MainRng.FromImage(raw);
        Player=Field7.Player(raw,Source,Version);
        if(Player==null||Player.Count==0)throw new InvalidOperationException("请进入已带宝可梦的游戏进度。");
        ValidateGift();
        previousGift=Gift&&!PartnerCap?Field7.PendingGift(raw,Source,Player,ExpectedSpecies):null;
        if(previousGift!=null&&previousGift.Shiny)throw new InvalidOperationException("发现领取中的闪光个体，请先检查游戏画面并保存。");
        old=Field7.BattleRecord(raw,Source,Version)??Field7.Entering(raw,Source,Player);
        if(old!=null&&old.Shiny)throw new InvalidOperationException("读到上一场的闪光记录，请先确认当前画面并保存。");
        if(MaxDraws<2||MaxDraws>2100000||MinOffset<0||MaxDraws<=MinOffset)
            throw new InvalidOperationException("搜索区间过短或超出可用范围。");
        current=null;loads=0;
        limit=MaxDraws+30000;
        Draws=Source.Take(limit+400);
        TrialNumber=0;Last=null;
    }
    int Distance(MainRng r) {
        int a=Source.DistanceTo(r,limit);
        if(a<0)throw new InvalidOperationException("当前随机数与起点不连续，已暂停。");
        return a;
    }
    public FieldTrial7 Read(int wait,int target) {
        var result=new FieldTrial7{Attempt=TrialNumber,Wait=wait,Target=target,State=Snapshot()};
        var raw=MainRng.Unpack(result.State);
        var r=MainRng.FromImage(raw);
        var s=Field7.Player(raw,r,Version);
        if(s==null||s.Id!=Player.Id)throw new InvalidOperationException("未读到同一训练家，保留当前画面。");
        result.Advanced=Distance(r);
        var m=ReadTarget!=null?ReadTarget(raw,r,s):(Field7.Entering(raw,r,s)??Field7.BattleRecord(raw,r,Version));
        if(m==null || Same(old,m))return result;
        result.Monster=m;
        if(m.Owner!=Owner || Player.Party.Any(p=>Same(p,m)))return result;
        if(Egg!=null){CheckEgg(result,s);return result;}
        for(int k=0;k<result.Advanced&&k<limit;k++)if((uint)Draws[k]==m.EC) {
            result.EC=k;
            for(int j=1;j<=Attempts&&k+j<result.Advanced;j++) {
                if((uint)Draws[k+j]==m.PID || (PartnerCap && IsShiny((uint)Draws[k+j],Player.Id) && ((uint)Draws[k+j]^0x10000000)==m.PID)){
                    result.PID=k+j;
                    result.Fresh=true;
                    result.Matched=CheckStats(m,k);
                    return result;
                }
            }
        }
        return result;
    }
    public FieldTrial7 Trial(int wait,int target=-1,int at=-1,bool meter=false) {
        TrialNumber++;Moved=0;Step(wait);
        int pressed=wait==0?at:meter?IdleAt(Snapshot()):-1;
        act(this);
        var t=Read(wait,target);
        if(t.Monster==null&&RetryRead>0){
            if(Moved>0&&AllowEmpty&&OnMap(Frame)&&RetryRead>100){
                Step(80);t=Read(wait,target);
                if(t.Monster==null&&!OnMap(Frame)){Step(RetryRead-80);t=Read(wait,target);}
            }else{Step(RetryRead);t=Read(wait,target);}
        }
        t.Pressed=pressed;t.Movement=Moved;
        Last=t;
        if(Inspect!=null)Inspect(t);
        say(t.Detail);
        return t;
    }
    int ChosenPosition(int pid){
        if(SingleStation){
            int ec=MinOffset+61;
            return pid==StationPid&&pid>ec&&pid<=ec+Attempts&&pid<MaxDraws&&EventAt!=null&&
                EventAt(Draws,ec,pid)==MinOffset?ec:-1;
        }
        if(Egg!=null)return pid;
        int center=pid-(Attempts+1)/2;
        if(EventAt==null||EventAt(Draws,center,pid)>=0)return center;
        for(int j=1;j<=Attempts;j++)if(EventAt(Draws,pid-j,pid)>=0)return pid-j;
        return -1;
    }
    int Next(int from,bool optional=false){
        for(int i=Math.Max(1,from);i<MaxDraws;i++){
            if(OnlyShiny){
                uint value=(uint)Draws[i];
                if(PartnerCap&&IsShiny(value,Player.Id))value^=0x10000000;
                if(!IsShiny(value,Owner))continue;
            }
            if(ChosenPosition(i)>=0)return i;
        }
        if(optional)return -1;
        throw new InvalidOperationException(OnlyShiny?"当前搜索范围内没有下一个闪光候选。":"当前搜索范围内没有下一个目标候选。");
    }
    sealed class Window {
        public byte[] Bytes;
        public int Pos;
        public Window(byte[] bytes,int position){Bytes=bytes;Pos=position;}
    }
    int IdleAt(byte[] data){
        var r=MainRng.FromSnapshot(data);return Distance(r);
    }
    // Stage long waits once. Keep the most recent point *before* the
    // requested window, so fine timing corrections do not replay the world.
    Window Approach(Window first,int target,ref double rate) {
        Window w=first;
        int cap=6000;
        for(int k=0;k<100;k++){
            int left=target-w.Pos;
            if(left<Math.Max(75,rate*52))return w;
            int n=Math.Max(1,Math.Min(cap,(int)((left-Math.Max(25,rate*20))*0.94/Math.Max(.08,rate))));
            Check();Restore(w.Bytes);
            Step(n);
            var b=Snapshot();
            int pos=IdleAt(b);
            if(pos<=w.Pos){
                if(n>240||cap<240)throw new InvalidOperationException("等待期间随机数不动，请在打开背包之前或移动之前开始。");
                return w;
            }
            double measured=(double)(pos-w.Pos)/n;
            rate=n>=900?Math.Max(rate*.6,Math.Min(rate*1.7,measured)):rate*.75+Math.Max(rate*.6,Math.Min(rate*1.7,measured))*.25;
            if(pos>target){cap=Math.Max(1,n*2/3);if(cap<=8)return w;continue;}
            w=new Window(b,pos);
            if(Checkpoint!=null)Checkpoint(b,pos);
            say("正在接近候选   +"+pos+"   /   +"+target);
            cap=6000;
        }
        return w;
    }
    // Input ticks can duplicate or skip an EC, and the two endpoints can
    // swap order. Use a measured local slope only for a valid bracket.
    // Never fall through to the next PID for a selected stationary row.
    internal static int StationInput(IDictionary<int,int> errors,int nearest,int suggestion,int side=0){
        int error=errors[nearest];
        if(error==0)return -1;
        int sign=Math.Sign(error);
        int span=int.MaxValue,other=-1;
        foreach(var p in errors){
            int diff=p.Key-nearest;
            if(Math.Sign(diff)!=sign||Math.Sign(p.Value)!=-sign||Math.Abs(diff)>=span)continue;
            span=Math.Abs(diff);other=p.Key;
        }
        if(other>=0&&span>1){
            double fraction=(double)error/(error-errors[other]);
            // A charm PID can also be reached one or two ECs earlier
            // (roll 1) or later (roll 3). Round the interpolated input
            // away from those other encounters. Keep exact roots intact.
            double raw=span*fraction;
            int step=Math.Max(1,Math.Min(span-1,(int)(side==0?Math.Round(raw):
                side==sign?Math.Ceiling(raw):Math.Floor(raw))));
            int middle=nearest+sign*step;
            if(!errors.ContainsKey(middle))return middle;
            if(side!=0){
                int edge=middle+side;
                if(edge>Math.Min(nearest,other)&&edge<Math.Max(nearest,other)&&!errors.ContainsKey(edge))return edge;
            }
        }
        if(other<0&&suggestion>=0&&Math.Sign(suggestion-nearest)==sign){
            int distance=Math.Abs(suggestion-nearest),limit=Math.Max(4,Math.Abs(error)*3);
            if(distance<=limit&&!errors.ContainsKey(suggestion))return suggestion;
            // At less than one draw per three ticks the measured correction
            // can exceed the step bound. Saturate it rather than falling
            // back to a single tick. Never extrapolate a crossed bracket.
            if(distance>limit&&errors.Values.All(v=>Math.Sign(v)==sign)){
                int bounded=nearest+sign*limit;
                if(!errors.ContainsKey(bounded))return bounded;
            }
        }
        // A repeated wait is not a new trial. At most errors.Count keys
        // are unavailable, including the nearest measurement itself.
        int next=UntriedInput(errors,nearest,nearest,side==0?sign:side);
        if(next>=0)return next;
        for(int k=21;k<=errors.Count;k++){
            int first=nearest+sign*k,second=nearest-sign*k;
            if(first>=0&&!errors.ContainsKey(first))return first;
            if(second>=0&&!errors.ContainsKey(second))return second;
        }
        return -1;
    }
    public FieldTrial7 Hunt(byte[] point) {
        try{
            Begin(point);
            if(SingleStation&&ChosenPosition(StationPid)<0)
                throw new InvalidOperationException("当前读点无法重现所选定点的个体，请重新查询。");
            if(Egg!=null&&Egg.PidKnown)return Trial(0);
            double rate=InitialRate;
            var basePoint=new Window(point,0);
            int delay=InitialDelay,miss=0;
            // Calibrate at this location and for this one selected event.
            // Calibration allows unlimited recoverable retries; an incidental shiny
            // during calibration rolls back normally so official hunting starts clean.
            var delays=new Queue<int>();
            if(delay<=0){
                say("正在自动校准，核对对手及消耗量…");
                for(int i=0;;i++){
                    Check();
                    Restore(basePoint.Bytes);
                    var sample=Trial(FirstCall?0:(i%8)*17,-1,basePoint.Pos,true);
                    if(FirstCall&&sample.Monster==null){
                        if(i>=2||!ReopenOrb())return sample;
                        var next=Snapshot();
                        int pos=IdleAt(next);
                        if(pos>=MaxDraws-1||pos<basePoint.Pos)return sample;
                        basePoint=new Window(next,pos);
                        say("尚无回应，已核对胆怯球。准备第 "+(i+2)+" 回合   +"+pos);
                        continue;
                    }
                    if(sample.Monster==null&&AllowEmpty)continue;
                    if(sample.Monster==null||!sample.Fresh||!sample.Matched)return sample;
                    if(ExpectedSpecies>0&&sample.Monster.Species!=ExpectedSpecies)return sample;
                    if(sample.Monster.Shiny)say("校准期间遇到偶发闪光，已正常回档继续校准…");
                    delay=sample.Delay;
                    if(delay>=0)delays.Enqueue(delay);
                    break;
                }
                if(delay<0)return Last;
                // Reset official trial counter so target hunting gets the full 50 tries.
                TrialNumber=0;
            }
            if(rate<=0){
                Check();Restore(basePoint.Bytes);
                Step(240);
                int d=IdleAt(Snapshot())-basePoint.Pos;
                if(d==0)throw new InvalidOperationException("当前画面不会推进随机数，请在移动之前或打开背包之前开始。");
                rate=d/240.0;
            }
            delay=Math.Max(0,delay);
            int target=SingleStation?StationPid:Next(Math.Max(MinOffset,basePoint.Pos+delay+Attempts+1));
            while(TrialNumber<MaxTrials){
                Check();
                int mid=ChosenPosition(target);
                say("寻找闪光   PID +"+target+"   预计触发后消耗 "+delay);
                basePoint=Approach(basePoint,mid-delay-Math.Max(36,(int)(rate*18)),ref rate);
                int near=(int)Math.Round((mid-delay-basePoint.Pos)/Math.Max(rate,0.06));
                int n=Math.Max(0,near);
                int side=SingleStation&&Attempts==3?Math.Sign(2-(target-mid)):0;
                var tries=new Dictionary<int,int>();
                int best=int.MaxValue,bestN=n;
                if(SingleStation){
                    say("锁定所选定点   EC +"+mid+"   PID +"+target+"   第 "+(target-mid)+" 抽");
                    if(ReferenceEquals(basePoint.Bytes,point)&&Last!=null&&Last.Wait==0&&Last.Fresh&&Last.Matched){
                        tries.Add(0,mid-Last.Position);
                        bestN=0;best=Math.Abs(tries[0]);
                    }
                }
                int lastN=-1,lastEC=0;
                int lower=-1,upper=int.MaxValue;
                double localRate=rate;
                for(int j=0;(SingleStation||j<12)&&TrialNumber<MaxTrials;j++){
                    Check();n=Math.Max(0,n);
                    if(SingleStation&&tries.Count!=0){
                        n=StationInput(tries,bestN,n,side);
                        if(n<0)return Last;
                        if(j==12)say("尚未命中，继续尝试所选行附近未测试的按键帧。");
                    }
                    int repeats;
                    if(!SingleStation&&tries.TryGetValue(n,out repeats)){
                        // Each confirmed wait replays the same local checkpoint.
                        // For a selected receipt try an unmeasured input on either side.
                        if(SelectedGift){
                            n=UntriedInput(tries,bestN,bestN,1);
                            if(n<0)return Last;
                        }else if(best<=Attempts+3&&repeats<2&&j<7){}
                        else{
                            int a=0;
                            for(int delta=1;delta<=12;delta++){
                                if(!tries.ContainsKey(bestN+delta)){a=bestN+delta;break;}
                                if(bestN>=delta&&!tries.ContainsKey(bestN-delta)){a=bestN-delta;break;}
                            }
                            n=a;
                        }
                    }
                    if(!SingleStation)tries[n]=tries.TryGetValue(n,out repeats)?repeats+1:1;
                    Restore(basePoint.Bytes);
                    var t=Trial(n,target,basePoint.Pos,FirstCall||j==0&&(ExpectedSpecies>0||MeterEachWindow));
                    if(t.Monster==null&&AllowEmpty){
                        if(++miss>=6)return t;
                        n=Math.Max(0,n+(j%2==0?3:-6));continue;
                    }
                    if(t.Monster==null||!t.Fresh||!t.Matched||IsTargetHit(t)||
                       ExpectedSpecies>0&&t.Monster.Species!=ExpectedSpecies)return t;
                    if(t.Monster.Shiny)say("遇到确认非目标闪光，已回档继续刷取所选目标…");
                    miss=0;
                    if((ExpectedSpecies>0||FirstCall||MeterEachWindow)&&t.Delay>=0){
                        if(delays.Count==5)delays.Dequeue();
                        delays.Enqueue(t.Delay);
                        // On a mixed encounter table the initial sample can
                        // have a longer animation than later map updates.
                        delay=MeterEachWindow&&delays.Count==2?t.Delay:delays.OrderBy(x=>x).ElementAt(delays.Count/2);
                    }
                    int deltaEC=mid-t.Position;
                    if(SingleStation)tries.Add(n,deltaEC);
                    if(Math.Abs(deltaEC)<best){best=Math.Abs(deltaEC);bestN=n;}
                    if(deltaEC>0)lower=Math.Max(lower,n);else upper=Math.Min(upper,n);
                    if(lastN>=0&&Math.Abs(n-lastN)>=12){
                        double measured=(double)(t.Position-lastEC)/(n-lastN);
                        if(measured>rate*.25&&measured<rate*3)localRate=measured;
                    }
                    lastN=n;lastEC=t.Position;
                    double correction=deltaEC/Math.Max(.08,localRate);
                    int shift=(int)(side>0?Math.Ceiling(correction):side<0?Math.Floor(correction):Math.Round(correction));
                    if(shift==0)shift=Math.Sign(deltaEC);
                    if(!SingleStation&&n==0&&deltaEC<0&&j>1)break;
                    n=Math.Max(0,n+shift);
                    if(SingleStation)continue;
                    // Both inputs were observed in this one hunt. Once adjacent
                    // waits straddle the requested EC, there is no input between
                    // them. Keep the verified outcome for ReturnGiftMiss.
                    if(SelectedGift&&lower>=0&&upper==lower+1)return t;
                    if(upper<int.MaxValue&&lower>=0 && upper>lower+1 && (n<=lower||n>=upper))
                        n=(lower+upper)/2;
                    if(j>=5&&best>20&&Math.Abs(n-near)>240)break;
                    if(j>=6&&best>0&&upper<=lower+1)break;
                    // With many nearby models a single game update often jumps
                    // over a one-draw gift. Bracket it, then try the next PID.
                    if(Gift&&rate>2&&best>0&&lower>=0&&upper<=lower+1&&j>=2)break;
                }
                if(SingleStation||TrialNumber>=MaxTrials)break;
                target=Next(target+1,true);
                if(target<0)break;
            }
            return Last;
        }finally{Release();}
    }
}
