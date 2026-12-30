using System;
using System.Linq;

// Check the newly appended party slot, or the in-progress gift before
// the Pokedex and nickname decisions. Never accept an older record.
sealed partial class FieldHunt7 {
    public bool PartnerCap {get;private set;}
    Mon7 previousGift;
    public uint Owner {get{return PartnerCap?MainPlan.PartnerId:Player.Id;}}
    public static bool GiftPrompt(VideoFrame f){
        return Pixels(f,334,205,354,230,1,c=>c.R>175&&c.G<93&&c.B<100)>15 &&
            Pixels(f,50,188,335,229,3,c=>c.R<94&&c.G<94&&c.B<96)>1010 &&
            Pixels(f,46,188,335,225,1,c=>c.R>184&&c.G>184&&c.B>184)>27;
    }
    public static bool IsPartner(Mon7 m){
        return m!=null&&!m.IsEgg&&m.Species==25&&m.Form==7&&m.Owner==MainPlan.PartnerId&&
            m.MetLevel==21&&m.Ability==0&&m.Nature==0&&m.Gender==0;
    }
    void ValidateGift(){
        if(!Gift)return;
        if(Player.Count>=6)throw new InvalidOperationException("领取前请先在队伍中留出一个空位。");
        if(PartnerCap&&Player.TSV==1009)
            throw new InvalidOperationException("玩家 TSV 是 1009，和小智相同。这个进度的搭档帽皮卡丘无法出闪。");
    }
    public void UseGift(int species,bool partner){
        if(species<1||species>807||partner&&species!=25)throw new ArgumentException("请核对赠送对象。");
        Gift=true;PartnerCap=partner;ExpectedSpecies=species;
        ReadTarget=(raw,r,s)=>{
            if(s.Count==Player.Count){
                if(partner)return null;
                if(!Player.Party.Select((m,i)=>Same(m,s.Party[i])).All(x=>x))
                    throw new InvalidOperationException("领取期间队伍发生变化，已保留现场。");
                var incoming=Field7.PendingGift(raw,r,s,species);
                return Same(previousGift,incoming)?null:incoming;
            }
            if(s.Count!=Player.Count+1 || !Player.Party.Select((m,i)=>Same(m,s.Party[i])).All(x=>x))
                throw new InvalidOperationException("队伍顺序发生变化，已保留现场。");
            var p=s.Party[s.Count-1];
            if(p.IsEgg||p.Species!=species||partner&&!IsPartner(p))
                throw new InvalidOperationException("刚加入的宝可梦与所选赠送事件不符。请先检查队伍。");
            return p;
        };
    }
}
