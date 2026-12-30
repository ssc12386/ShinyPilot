using System;
using System.Linq;

sealed partial class FieldHunt7 {
    public EggRow7 Egg {get;private set;}
    uint[] nextEggSeed;
    // This choice is made before the receipt, unlike the black delivery
    // prompt. A ready flag alone is not enough to press A.
    public static bool EggPrompt(VideoFrame f){
        return Pixels(f,300,117,373,126,1,c=>c.R>=211&&c.G>224&&c.B<145)>36
            && Pixels(f,300,160,373,171,1,c=>c.R<72&&c.G<158&&c.B>135)>36
            && Pixels(f,264,124,299,145,1,c=>c.R>177&&c.G+40<c.R&&c.B+32<c.R)>9
            && Pixels(f,264,146,299,166,1,c=>c.R>177&&c.G+40<c.R&&c.B+32<c.R)<9
            && Pixels(f,40,184,361,227,3,c=>c.R>150&&c.G>215&&c.B>204)>720;
    }
    public static bool EggMatches(EggRow7 x,Mon7 m){
        return m!=null&&x!=null&&m.IsEgg&&m.MetLevel==1&&x.Species==m.Species&&
            x.Owner==m.Owner&&x.EC==m.EC&&x.Gender==m.Gender&&x.Ability==m.Ability&&
            x.Nature==m.Nature&&x.IV.SequenceEqual(m.IV)&&x.Ball==m.Ball&&
            (!x.PidKnown||x.PID==m.PID);
    }
    public void UseEgg(Save7 s,Criteria filter){
        if(!s.EggReady)throw new InvalidOperationException("寄放屋还没有可领取的蛋。");
        if(s.Count>=6)throw new InvalidOperationException("领取前请先在队伍中留一个空位。");
        var model=Egg7.FromSave(s);
        Egg=model.Search(0).First();
        if(Egg.PidKnown&&!Egg.Shiny)
            throw new InvalidOperationException("当前蛋已确定不闪，已停在选择框。请按蛋帧搜索给出的领拒路线推进。");
        if(!filter.Pass(Egg.IV,Egg.Nature,Egg.Gender,Egg.Ability+1))
            throw new InvalidOperationException("当前蛋不符合筛选，已停在选择框。请先核对领拒路线。");
        Gift=true;ExpectedSpecies=Egg.Species;
        nextEggSeed=model.SeedAt(Egg.Used);
        ReadTarget=(raw,r,live)=>{
            if(live.Count==Player.Count)return null;
            if(live.Count!=Player.Count+1||!Player.Party.Select((m,i)=>Same(m,live.Party[i])).All(x=>x))
                throw new InvalidOperationException("领取前后队伍顺序发生变化，请检查当前画面。");
            var baby=live.Party[Player.Count];
            if(!baby.IsEgg)throw new InvalidOperationException("队尾新加入的不是蛋，请核对寄放屋现场。");
            return baby;
        };
    }
    void CheckEgg(FieldTrial7 t,Save7 s){
        // EC and IVs always come from TinyMT. Only a same-language egg
        // without a Shiny Charm draws its PID from the field SFMT.
        t.EggUse=Egg.Used;
        if(!Egg.PidKnown){
            for(int i=0;i<t.Advanced&&i<limit;i++){
                if((uint)Draws[i]!=t.Monster.PID)continue;
                if(t.PID>=0){t.PID=-1;return;}
                t.PID=i;
            }
            if(t.PID<0)return;
        }
        t.Fresh=!s.EggReady&&s.EggSeed.SequenceEqual(nextEggSeed);
        t.Matched=t.Fresh&&EggMatches(Egg,t.Monster)&&t.Monster.Version==Version+30;
    }
}
