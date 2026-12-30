using System;
using System.Collections.Generic;

// USUM only, while holding the last black "You chose ..." text box open.
// Each model gets one blink check per game update. The 3DS core takes two
// steps per update, and the read point may be on either half of the update.
// Model reference: 3DSRNGTool/Gen7/ModelStatus.cs. The timing of button
// sampling and EC is from local trials, see probe/实测记录.md.
public sealed class Blink7 {
    // Maps the EC index to one tested direction of advancement, in retro_run
    // ticks from the ORIGINAL snapshot. Negative means no agreed press time.
    readonly int[] buttons;
    readonly int[] frames;
    readonly int phase;
    public int Count { get; private set; }

    readonly int prefixTicks,prefixDraws;
    // A short animation can still consume draws when the black text box
    // first appears. Only extrapolate beyond a measured stable window.
    Blink7(Blink7 tail,int ticks,int draws){
        phase=tail.phase;buttons=tail.buttons;frames=tail.frames;Count=tail.Count;
        prefixTicks=ticks;prefixDraws=draws;
    }
    internal Blink7 After(int ticks,int draws){
        if(ticks<0||draws<0||prefixTicks!=0||prefixDraws!=0)throw new ArgumentOutOfRangeException();
        return new Blink7(this,ticks,draws);
    }
    public int Press(int target) {
        if(target<prefixDraws)return -1;
        int index=target-prefixDraws;
        if(index>=buttons.Length||buttons[index]<0)return -1;
        return prefixTicks+buttons[index];
    }
    public int At(int ticks) {
        if(ticks==0)return 0;
        if(ticks<prefixTicks)return -1;
        ticks-=prefixTicks;
        if(ticks>2*(frames.Length-1))return -1;
        int v=frames[(ticks+1-phase)/2];
        return v<0?-1:prefixDraws+v;
    }
    Blink7(int[] progression,int half,int limit,int count) {
        phase=half; frames=progression; Count=count;
        buttons=new int[limit+1];
        for (int i=0;i<buttons.Length;i++) buttons[i]=-1;
        // The button is polled before one of the paired core ticks. Use the
        // first safe tick, with 13 game updates remaining before the EC draw.
        for (int f=13;f<frames.Length;f++) {
            int k=frames[f];
            if ((uint)k>(uint)limit || buttons[k]!=-1 || frames[f-13]<0) continue;
            buttons[k]=(f-13)*2+phase;
        }
        if (phase==1 && frames[12]>=0 && frames[12]<=limit) buttons[frames[12]]=0;
    }

    struct Pair {
        public int A,B,Index;
        int Update(int c,ulong[] words) {
            if (c>1) return c-1;
            if (c<0) return c==-1 ? (words[Index++]%3==0 ? 36 : 30) : c+1;
            return (words[Index++]&127)==0 ? -5 : 1;
        }
        public void Step(ulong[] words) { A=Update(A,words); B=Update(B,words); }
    }

    // ticks and advances are cumulative measurements taken without pressing
    // any buttons. Include both odd and even sample times, e.g. 90/240/600/601.
    // The optional firstEC is the observed index after pressing A from +0.
    // A null result means either inconsistent data or unresolved input phase.
    public static Blink7 Calibrate(MainRng source,int limit,int[] ticks,int[] advances,int firstEC=-1) {
        if(source==null || limit<0 || limit>1000000 || ticks==null || advances==null ||
            ticks.Length==0 || ticks.Length!=advances.Length || firstEC < -1) return null;
        for (int i=0;i<ticks.Length;i++)
            if(ticks[i]<0 || ticks[i]>10000 || (i>0 && ticks[i]<=ticks[i-1]) ||
                advances[i]<0 || advances[i]>ticks[i]+1 || (i>0 && advances[i]<advances[i-1])) return null;
        int end=Math.Max(13,(ticks[ticks.Length-1]+1)/2);
        ulong[] draws=source.Take(Math.Max(2*end+50,limit+50));
        var paths=new List<Pair>();
        var seen=new HashSet<int>();
        int[] agreed=new int[end+1],sample=new int[end+1];
        int phase=-1;
        for (int half=0;half<2;half++) {
            for (int a=-5;a<=36;a++) for (int b=-5;b<=36;b++) {
                if (a==0 || b==0) continue; // 1 and 0 have identical behaviour
                var pair=new Pair{A=a,B=b};
                int idx=0;
                bool ok=true;
                for (int frame=0;frame<=end && ok;frame++) {
                    if(frame>0)pair.Step(draws);
                    sample[frame]=pair.Index;
                    if(frame==13-half && firstEC>=0 && pair.Index!=firstEC)ok=false;
                    while(idx<ticks.Length && (ticks[idx]+1-half)/2==frame)
                        if(pair.Index!=advances[idx++])ok=false;
                }
                if(!ok)continue;
                if(phase!=-1 && phase!=half) return null;
                phase=half;
                if(paths.Count==0) Array.Copy(sample,agreed,sample.Length);
                else for(int i=0;i<=end;i++)if(sample[i]!=agreed[i])agreed[i]=-1;
                if(seen.Add((pair.Index*42+pair.A+5)*42+pair.B+5)) paths.Add(pair);
            }
        }
        if(paths.Count==0 || paths.Count>64)return null;
        // Propagate only distinct terminal states. If trajectories diverge,
        // mark ambiguous updates as unusable rather than guessing a press.
        int states=paths.Count;
        var all=new List<int>(agreed);
        int stop=Math.Max(end+1,2*limit+256);
        while(all.Count<stop) {
            int common=-2;
            bool finished=true;
            if(paths.Count>1)seen.Clear();
            int kept=0;
            for(int j=0;j<paths.Count;j++) {
                var cur=paths[j];
                if(cur.Index<=limit)cur.Step(draws);
                if(cur.Index<=limit)finished=false;
                if(common==-2)common=cur.Index;else if(common!=cur.Index)common=-1;
                if(paths.Count==1 || seen.Add((cur.Index*42+cur.A+5)*42+cur.B+5))
                    paths[kept++]=cur;
            }
            if(kept<paths.Count)paths.RemoveRange(kept,paths.Count-kept);
            all.Add(common);
            if(finished)break;
        }
        return new Blink7(all.ToArray(),phase,limit,states);
    }
}
