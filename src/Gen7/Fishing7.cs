using System;
using System.Drawing;
using System.Collections.Generic;

sealed partial class FieldHunt7 {
    public Action<int,string,VideoFrame> FishingTrace;
    void FishingFrame(int cast,string stage){if(FishingTrace!=null)FishingTrace(cast,stage,Frame);}
    static bool Pink(Color c){return c.R>190 && c.B>130 && c.G<147 && c.B>c.G+42;}
    // The magenta punctuation is surrounded by the light burst with a
    // black outline. It can clip against the upper edge of the 3DS screen.
    public static bool Bite(VideoFrame f) {
        if(f==null||f.Width!=400||f.Height!=480)return false;
        for(int y=0;y<154;y++)for(int x=70;x<330;x++){
            if(!Pink(f.GetPixel(x,y)))continue;
            int center=0,light=0,dark=0;
            for(int j=Math.Max(0,y-9);j<=y+11;j++)for(int i=x-18;i<=x+18;i++){
                var c=f.GetPixel(i,j);
                if(Math.Abs(i-x)<=5&&Pink(c))center++;
                if(c.R>198&&c.G>218&&c.B>220)light++;
                if(c.R<68&&c.G<68&&c.B<68)dark++;
            }
            if(center>=4&&light>=118&&dark>=12)return true;
            x+=3;
        }
        return false;
    }
    public static bool Spot(VideoFrame f) {
        if(f==null||f.Width!=400||f.Height!=480)return false;
        for(int y=12;y<229;y+=2)for(int x=15;x<385;x+=2){
            var c=f.GetPixel(x,y);
            if(c.R>60||c.G>60||c.B>60)continue;
            int yellow=0,white=0,black=0;
            for(int j=-10;j<=10;j+=2)for(int i=-10;i<=10;i+=2){
                c=f.GetPixel(x+i,y+j);
                if(c.R>215&&c.G>=120&&c.G<211&&c.B<65)yellow++;
                else if(c.R>215&&c.G>215&&c.B>205)white++;
                else if(c.R<58&&c.G<58&&c.B<58)black++;
            }
            if(yellow>=28&&white>=9&&black>=12)return true;
        }
        return false;
    }
    public static bool RodMessage(VideoFrame f) {
        if(f==null||f.Width!=400||f.Height!=480)return false;
        // Single-line field text with a red continuation triangle. Check
        // the dimmed Rotom frame as well, to exclude the battle UI.
        // With a Rotom speech behind the dialog only 123 samples remain.
        return Pixels(f,334,207,353,226,1,c=>c.R>186&&c.G<81&&c.B<82)>18 &&
               Pixels(f,55,197,324,226,4,c=>c.R<86&&c.G<82&&c.B<82)>300 &&
               Pixels(f,42,243,351,313,5,c=>c.R>30&&c.R<99&&c.G<c.R*.59&&c.B<c.R*.74)>110;
    }
    internal int Cast(int count){
        if(Bite(Frame))throw new InvalidOperationException("当前已有咬钩提示，请手动收竿。");
        FishingFrame(count,"ready");
        Step(12,256);
        Step(85);
        FishingFrame(count,"line");
        for(int ticks=97;ticks<490;ticks+=5){
            if(Bite(Frame)){FishingFrame(count,"bite");return ticks;}
            Step(5);
        }
        FishingFrame(count,"miss");
        return -1;
    }
    // With a charm, the same shiny PID can be the first, second or
    // third roll. All three possible ECs can select different fish.
    // Prefer a nearby group with more compatible origins. The first
    // admissible PID is always retained if a better one is unavailable.
    internal static int CastCandidate(ulong[] pool,uint owner,int first,int end,int attempts,
                                       Func<ulong[],int,int,int> origin){
        if(first<0||attempts!=3||origin==null)return first;
        int limit=Math.Min(Math.Min(pool.Length,end),first+24577);
        int best=first,score=0;
        for(int i=first;i<limit;i++){
            if(!IsShiny((uint)pool[i],owner))continue;
            int ok=0;
            for(int n=1;n<=3&&i>=n;n++)if(origin(pool,i-n,i)>=0)ok++;
            if(ok<=score)continue;
            best=i;score=ok;
            if(score==3)break;
        }
        return best;
    }
    int NextCast(int from,bool optional=false){
        int first=Next(from,optional);
        int pick=CastCandidate(Draws,Owner,first,MaxDraws,Attempts,EventAt);
        if(pick!=first)say("钓鱼   优先选择更多判定次数符合要求的候选   +"+pick);
        return pick;
    }
    // The visible exclamation mark is sampled at intervals. Two reel
    // delays can lead to exactly the same draw. If the timing correction
    // would leave a measured bracket, try its untested interior first.
    internal static int NextReel(int current,int error,double speed,int lower,int upper,HashSet<int> used){
        int direction=Math.Sign(error);
        if(direction==0)return -1;
        int next=current+(int)Math.Round(error/Math.Max(.08,speed));
        if(lower>=0&&upper<=34&&lower<upper){
            if(next<=lower||next>=upper||used.Contains(next))next=(lower+upper)/2;
            for(int step=0;step<=upper-lower;step++){
                int a=next+step*direction,b=next-step*direction;
                if(a>lower&&a<upper&&!used.Contains(a))return a;
                if(b>lower&&b<upper&&!used.Contains(b))return b;
            }
        }
        if(next<0||next>40)return -1;
        next=Math.Max(0,Math.Min(34,next));
        if(!used.Contains(next))return next;
        for(int step=1;step<=4;step++){
            int w=next+direction*step;
            if(w>=0&&w<=34&&!used.Contains(w))return w;
            if(Math.Abs(error)>6)continue;
            w=next-direction*step;
            if(w>=0&&w<=34&&!used.Contains(w))return w;
        }
        return -1;
    }
    internal bool FocusedRod;
    public FieldTrial7 Fish(byte[] point) {
        try{
            Begin(point);Check();
            double rate=InitialRate;
            var stage=new Window(point,0);
            if(rate<=0){
                Restore(point);Step(360);
                rate=IdleAt(Snapshot())/360.0;
                if(rate<0.05)throw new InvalidOperationException("抛竿前的画面没有持续推进随机数。");
            }
            double normal=rate;
            int after=InitialDelay>0?InitialDelay:64+(int)Math.Round(rate*45);
            int window=(int)Math.Round(240*rate);
            int desired=NextCast(Math.Max(MinOffset,after+window+10));
            int misses=0,tries=0,shift=0;
            int castLimit=FocusedRod?32:16;
            var castWaits=new HashSet<int>();
            for(int c=1;c<=MaxTrials*3 && TrialNumber<MaxTrials;c++){
                Check();
                int ec=ChosenPosition(desired);
                int landing=ec-after-(int)Math.Round(17*rate);
                int goal=landing-window;
                if(tries==0){
                    castWaits.Clear();
                    if(goal-stage.Pos>Math.Max(240,rate*360))stage=Approach(stage,goal-Math.Max(24,(int)(80*rate)),ref rate);
                    rate=Math.Max(normal*.74,Math.Min(normal*1.25,rate));
                    say("钓鱼   目标 PID +"+desired+"   收竿后预计消耗 "+after);
                }
                // A clamped advance can otherwise restore the same snapshot
                // and cast at the same instant several times in a row.
                int center=(int)Math.Round((goal-stage.Pos)/rate);
                int wait=Math.Max(6,center+shift);
                while(!castWaits.Add(wait))wait+=5;
                shift=wait-center;
                // An empty cast or a skipped hook can finish the search.
                // Its screen no longer contains the previous trial, which
                // remains in the measurement log only.
                Restore(stage.Bytes);
                Last=null;
                Step(wait+2);
                if(!Spot(Frame)){
                    FishingFrame(c,"unsafe");
                    throw new InvalidOperationException("未识别到钓点的 A 标记，已暂停。请站到钓点前。");
                }
                int bite=Cast(c);
                tries++;
                if(bite<0){
                    bool empty=RodMessage(Frame);
                    say("第 "+c+" 竿   "+(empty?"空竿，已确认游戏提示":"未见咬钩提示"));
                    // A confirmed empty cast is a valid outcome. The safety
                    // stop remains in force for eight unrecognised screens.
                    if(empty)misses=0;
                    else if(++misses>=8)throw new InvalidOperationException("连续未检测到咬钩，已停下。请检查钓点、钓竿和画面。");
                    shift+=tries%2==0?-16:23;
                }else{
                    misses=0;
                    var snap=Snapshot();
                    int pos=IdleAt(snap);
                    int off=landing-pos;
                    say("第 "+c+" 竿   咬钩 +"+pos+"   抛竿后 "+bite+" 帧");
                    int pull=(int)Math.Round((double)(ec-after-pos)/rate);
                    int clamp=Math.Max(6,Math.Min(33,pull));
                    if((pull>=-22&&pull<=58)||tries==1&&TrialNumber==0){
                        var used=new HashSet<int>();
                        int lower=-1,upper=35;
                        for(int r=0;r<6&&TrialNumber<MaxTrials;r++){
                            Check();
                            if(!used.Add(clamp))break;
                            if(r!=0){Restore(snap);Last=null;}
                            Step(clamp);
                            if(!Bite(Frame)&&clamp>26){
                                upper=Math.Min(upper,clamp);
                                int back=lower>=0?(lower+clamp)/2:clamp-8;
                                if(used.Contains(back)||back<0)break;
                                clamp=back;continue;
                            }
                            FishingFrame(c,"hook"+r);
                            TrialNumber++;
                            int pressed=clamp==0?pos:IdleAt(Snapshot());
                            Step(12,256);Step(465);
                            var t=Read(wait,desired);
                            if(t.Monster==null&&!RodMessage(Frame)){
                                Step(445);t=Read(wait,desired);
                                if(t.Monster==null&&!RodMessage(Frame)&&RetryRead>0){Step(RetryRead);t=Read(wait,desired);}
                            }
                            t.Hook=clamp;t.Pressed=pressed;
                            Last=t;
                            if(Inspect!=null)Inspect(t);
                            say("收竿等 "+clamp+" 帧   "+t.Detail);
                            if(t.Monster==null){
                                FishingFrame(c,"empty");
                                if(!RodMessage(Frame))return t;
                                if(clamp>=20&&r<3){
                                    upper=Math.Min(upper,clamp);
                                    int back=lower>=0&&lower<clamp?(lower+clamp)/2:clamp-9;
                                    if(back>=0&&!used.Contains(back)){clamp=back;continue;}
                                }
                                break;
                            }
                            if(!t.Fresh||!t.Matched||IsTargetHit(t))return t;
                            if(t.Monster.Shiny)say("钓鱼遇到确认非目标闪光，已回档继续刷取所选目标…");
                            int delta=ec-t.EC;
                            int hint=t.Delay>=0?t.Delay:t.EC-pos-(int)Math.Round(clamp*rate);
                            if(hint>50&&hint<600)after=(int)Math.Round(.6*after+.4*hint);
                            if(delta>0)lower=Math.Max(lower,clamp);
                            else upper=Math.Min(upper,clamp);
                            int next=NextReel(clamp,delta,rate,lower,upper,used);
                            if(next<0){off=delta;break;}
                            clamp=next;
                        }
                    }
                    int change=(int)Math.Round(off/Math.Max(.1,rate));
                    if(Math.Abs(change)<8)change=change<0?-12:12;
                    int prev=shift;
                    shift=Math.Max(-Math.Max(0,wait-shift),Math.Min(320,shift+change));
                    if(shift==prev)shift+=14;
                }
                if(tries>=castLimit){
                    if(TrialNumber>=MaxTrials)break;
                    desired=NextCast(desired+1,true);tries=0;shift=0;
                    if(desired<0)break;
                }
            }
            return Last;
        }finally{Release();}
    }
}
