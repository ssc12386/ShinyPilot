using System;
using System.Linq;

enum Way7 { Walk, Ride, Honey, Rod, Bubbles, Static, Gift, Nursery, SOS }
sealed class Encounter7 {
    public static readonly string[] Names={"走路遇敌","水上骑乘","甜甜蜜","钓鱼 · 普通","钓鱼 · 水花","定点遇敌","领取礼物","寄放屋领蛋","首次闯入 · 胆怯球"};
    public Way7 Way;
    public int Stride=32,Direction,Tries=50,Low,High=300000,Sync=-1,Species;
    public double InitialRate=-1;
    public EggRow7 TargetEgg;
    public Egg7 NurseryModel;
    public bool OnlyShiny=true;
    public Site Site;
    public Area Area;
    public Criteria Filter=new Criteria();
    public bool AButton;
    internal bool SelectedOrigin;
    // Copy the query row before leaving the UI thread. A sort, another
    // query, or the other two charm rolls cannot redefine this request.
    MainRow lockedRow;
    int lockedSpecies;
    internal void LockStation(int species,MainRow row){
        if(lockedRow!=null||Way!=Way7.Static||Site==null||Grove||Berry||
           Site.Id!=species||row==null||(OnlyShiny&&!row.Shiny)||row.Index!=Low||Low!=High||
           row.PIDIndex<Low+62||row.PIDIndex>Low+64||row.IV==null||row.IV.Length!=6)
            throw new InvalidOperationException("所选定点与查询结果不一致，请重新读取并查询。");
        lockedSpecies=species;
        lockedRow=new MainRow{Index=Low,PIDIndex=row.PIDIndex,TID=row.TID,SID=row.SID,
            PID=row.PID,EC=row.EC,Shiny=row.Shiny,Nature=row.Nature,Gender=row.Gender,
            Ability=row.Ability,IV=(int[])row.IV.Clone()};
        SelectedOrigin=true;
    }
    bool SameSelection(int species,MainRow r){
        var s=lockedRow;
        return s!=null&&SingleStation&&species==lockedSpecies&&s.Index==r.Index&&
            s.PIDIndex==r.PIDIndex&&s.PID==r.PID&&s.EC==r.EC&&s.TID==r.TID&&s.SID==r.SID&&
            s.Nature==r.Nature&&s.Gender==r.Gender&&s.Ability==r.Ability&&r.IV.SequenceEqual(s.IV);
    }
    internal bool ConfirmStation(FieldTrial7 t,Mon7 m){
        return lockedRow!=null&&SingleStation&&t!=null&&t.Fresh&&t.Matched&&m!=null&&
            Site!=null&&Site.Id==lockedSpecies&&SpeciesOk(m)&&
            m.Owner==((uint)lockedRow.SID<<16|(uint)lockedRow.TID)&&
            lockedRow.Index==Low&&t.EC==Low+61&&t.PID==lockedRow.PIDIndex&&
            FieldHunt7.Match(m,lockedRow);
    }
    internal bool ReturnGiftMiss,GiftReturned;
    internal bool SingleStation {get{return SelectedOrigin&&Way==Way7.Static&&!Grove&&!Berry&&Low==High;}}
    public bool Rod {get{return Way==Way7.Rod || Way==Way7.Bubbles;}}
    public bool Grove {get{return Way==Way7.Static && Site!=null && (Site.Id==805 || Site.Id==806);}}
    public bool GroveHoney;
    public bool Moving {get{return Way==Way7.Walk || Way==Way7.Ride || (Grove&&!GroveHoney);}}
    public bool Gift {get{return Way==Way7.Gift;}}
    public bool Nursery {get{return Way==Way7.Nursery;}}
    public bool SOS {get{return Way==Way7.SOS;}}
    Mon7 caller;
    public bool Receipt {get{return Gift||Nursery;}}
    public bool Berry {get{return Way==Way7.Static&&Site!=null&&Site.Berry;}}
    public string Name {get{return Nursery?Names[(int)Way]:Site!=null?Site.ToString():Names[(int)Way]+" · "+(Species==0?"全部种类":DB.Name(Species));}}
    public string Prompt {
        get {
            if(SOS)return "首只普通野生对手仅剩少量 HP，尚未有过闯入。选择胆怯球，在「使用」处停下。无人回应时最多试 3 回合，仅使用胆怯球，不攻击或逃跑。";
            if(Nursery)return "停在寄放屋姐姐第一次询问是否要蛋的选择框，光标放在「是」。队伍至少留一格。已有固定 PID 的蛋仅在确认会闪时领取。";
            if(Gift) return Site.Partner?
                "皮卡丘山谷的配送员说完话后，停在已收到皮卡丘的黑色提示框，等红色箭头出现。此时不要再按 A。":
                "停在领取黑框的红箭头处，队伍至少留一格。工具只按一次 A。命中后请自己完成图鉴或取名。";
            if(Berry)return "先调查树果堆。只有提示宝可梦跳出来时，才在黑框红箭头处停下。工具会按 A，单纯捡到树果时请勿启动。";
            if(Grove&&GroveHoney)return "波尼树林异兽剧情进行中，将甜甜蜜放在道具第一格，在草丛中打开 X 菜单第一页。";
            if(Grove)return "在波尼树林的异兽剧情进行中进入草丛，关掉菜单。按选定方向来回走动，建议从左右各 32 帧开始。";
            if(Way==Way7.Static) return "面向目标，在触发前停下。选择前进时，请指定方向和移动时长。互动触发时选按 A。";
            if(Way==Way7.Honey) return "把甜甜蜜移到道具口袋首格，选中后退出背包。回到可遇敌区域，打开 X 菜单第一页。";
            if(Rod)return Way==Way7.Bubbles?
                "面向有水花的钓点，等黄色 A 标记出现。暂时不要抛竿。水花消失后请重新选择普通钓点。":
                "读档后水花位置可能变化。面向无白色水圈的钓点，等黄色 A 标记出现，先不要抛竿。";
            if(Way==Way7.Ride)return "骑乘拉普拉斯，关掉菜单，面向开阔水域。窄水面可把单程设为 14 帧，低于 20 帧时会先停稳再折返。";
            return "关闭菜单，站在可遇敌区域中央，避开出口、训练家和剧情触发点。工具会沿指定方向来回移动。";
        }
    }
    public string Result {get;private set;}
    public bool Verified {get;private set;}
    public bool AwaitingParty {get;private set;}
    public bool Accepted {get;private set;}
    public FieldTrial7 Actual {get;private set;}
    public Save7 Player {get;private set;}
    public Action<FieldTrial7> Inspect;
    internal Action<byte[],int> Checkpoint;
    MainPlan plan;
    void Validate(int version) {
        if(GroveHoney&&!Grove)throw new InvalidOperationException("此甜甜蜜触发方式仅适用于波尼树林剧情。");
        if(version<2||version>3)throw new InvalidOperationException("当前现场功能需要究极日月。");
        if(Tries<1||Tries>500||Low<0||High<Low||High>2000000||Stride<8||Stride>150||Direction<0||Direction>3)
            throw new ArgumentException("请检查尝试次数、方向、步幅与搜索范围。");
        if(Nursery)return;
        if(SOS){
            if(Site!=null||Area!=null||Species!=0||Sync!=-1)throw new InvalidOperationException("首次闯入只按现场个体校准，请使用未设置同步的首发。");
            return;
        }
        if(Gift||Way==Way7.Static){
            if(Site==null||Site.Starter||Site.Gift!=Gift)throw new InvalidOperationException("当前来源不能用这种方式刷取。");
        }else if(Area==null||Area.Version!=version||Area.Fishing!=Rod||Rod&&((Area.Mode=="bubble")!=(Way==Way7.Bubbles))||
                  Moving&&Area.Surf!=(Way==Way7.Ride)||Species!=0&&!Area.Slots.Contains(Species))
            throw new InvalidOperationException("请核对游戏版本、遇敌方式、地点及目标种类。");
    }
    // The event index is distinct from the EC and from the one to three PID
    // draws. Reconstruct the full event before picking a species or IV filter.
    internal MainRow Forecast(ulong[] pool,int ec,out int id,int extra=0){
        id=0;
        if(plan==null||ec<0||ec>=pool.Length-128||extra<0||extra>1)return null;
        if(SOS){
            if(extra!=0||caller==null)return null;
            id=caller.Species;plan.GenderRatio=DB.Ratio(id);
            return plan.Roll(pool,ec);
        }
        int start=ec-(Gift?0:Area==null?61:64)-extra;
        if(start<0)return null;
        if(Area!=null){
            id=Area.Map[pool[start+1]%100];
            // Both a standard slot and the preceding Minior slot can
            // point at the same EC. Evaluate each possible origin.
            if(((id&2047)==774)!=(extra==1))return null;
            plan.Extra=extra;
            plan.GenderRatio=DB.Ratio(id);plan.Perfect=DB.Perfect(id);
        }else{
            if(extra!=0)return null;
            id=Site.Id;
        }
        return plan.Roll(pool,start);
    }
    internal void Prepare(Save7 player){
        Player=player;
        if(Nursery){plan=null;return;}
        plan=new MainPlan{TID=player.TID,SID=player.SID,Charm=player.Charm,SyncNature=Sync};
        if(SOS){plan.Kind=MainKind.FirstAlly;plan.SyncNature=-1;return;}
        if(Site!=null)Site.Configure(plan);
        else{plan.Kind=MainKind.Wild;plan.LevelMin=Area.Min;plan.LevelMax=Area.Max;}
    }
    internal int SelectedEvent(ulong[] pool,int ec,int pid){
        if(pid>=0&&(pid<=ec||pid>=pool.Length))return -1;
        for(int extra=0;extra<=(Area==null?0:1);extra++){
            int id;var r=Forecast(pool,ec,out id,extra);
            if(r==null||(OnlyShiny&&!r.Shiny)||r.Index<Low||r.Index>High||(Species!=0&&Species!=id))continue;
            if(lockedRow!=null&&!SameSelection(id,r))continue;
            if(pid>=0){
                uint expected=(uint)pool[pid];
                if(Site!=null&&Site.Partner&&FieldHunt7.IsShiny(expected,Player.Id))expected^=0x10000000;
                if(pid!=r.PIDIndex||expected!=r.PID)continue;
            }
            if(Filter.Pass(r.IV,r.Nature,r.Gender,r.Ability))return r.Index;
        }
        return -1;
    }
    internal bool Eligible(ulong[] pool,int ec){return SelectedEvent(pool,ec,-1)>=0;}
    // Non-event encounters still come from the normal Grove day/night
    // tables. Only continue a search after a complete, fresh stat match.
    bool OtherGroveRoll(ulong[] pool,Mon7 m,int ec){
        if(ec<64 || ec>=pool.Length-128 || m.Form!=0 || m.MetLevel<52 || m.MetLevel>55)return false;
        int start=ec-64;
        int slot=(int)(pool[start+1]%100);
        if(!DB.Areas.Any(a=>a.Version==Player.Version && !a.Surf && a.Place=="波尼树林" &&
           a.Min==52 && a.Max==55 && a.Map[slot]==m.Species))return false;
        var wild=new MainPlan{Kind=MainKind.Wild,TID=Player.TID,SID=Player.SID,Charm=Player.Charm,SyncNature=Sync,
            GenderRatio=DB.Ratio(m.Species),Perfect=DB.Perfect(m.Species),LevelMin=52,LevelMax=55};
        var row=wild.Roll(pool,start);
        return row.LevelRoll==m.MetLevel && FieldHunt7.Match(m,row);
    }
    // On re-entering a map the bubbling rock can move. An alternative result
    // is a diagnostic only. It must not change the selected pool or accept an
    // unverified monster, even one with the expected shiny PID.
    internal string WaterAdvice {get;private set;}
    internal string CheckWater(ulong[] pool,FieldTrial7 t){
        if(!Rod||Area==null||Player==null||t==null||t.Monster==null||t.Matched||!t.Fresh||t.EC<64)return null;
        string wanted=Way==Way7.Bubbles?"fish":"bubble";
        foreach(var site in DB.Fishing.Where(x=>x.Version==Area.Version&&x.Place==Area.Place&&x.Night==Area.Night&&x.Mode==wanted)){
            var other=new Encounter7{Way=Way==Way7.Bubbles?Way7.Rod:Way7.Bubbles,Area=site,Sync=Sync};
            other.Prepare(Player);
            if(other.ActualMatches(pool,t.Monster,t.EC))return "实遇符合此地的"+
                (wanted=="fish"?"普通钓点":"水花钓点")+(t.Monster.Shiny?"。请先手动捕获。":"。请先处理当前对战，再核对水花并重新读取。");
        }
        return null;
    }
    internal bool ActualMatches(ulong[] pool,Mon7 m,int ec){
        if(m==null)return false;
        if(Grove && m.Species!=Site.Id)return OtherGroveRoll(pool,m,ec);
        if(SOS){
            if(ec<0||ec>=pool.Length-128)return false;
            plan.GenderRatio=DB.Ratio(m.Species);
            return FieldHunt7.Match(m,plan.Roll(pool,ec));
        }
        int id;
        var r=Forecast(pool,ec,out id,Area!=null&&m.Species==774?1:0);
        if(r==null||(id&2047)!=m.Species||!FieldHunt7.Match(m,r))return false;
        if(Area==null)return SpeciesOk(m);
        return r.LevelRoll==m.MetLevel&&(m.Form==(id>>11)||m.Species==774);
    }
    // The search bounds refer to event starts. An incidental shiny can
    // appear while calibrating, or share its EC with another possible slot.
    // Preserve it either way, and credit only the origin actually observed.
    internal bool InRange(Mon7 m,int ec,int pid){
        if(Nursery&&pid<0)return true; // Known TinyMT PID has no field draw.
        int index=Nursery?pid:ec-(Gift||SOS?0:Area==null?61:m.Species==774?65:64);
        return index>=Low&&index<=High;
    }
    // Exclusive end. On the last included Minior event the third PID
    // can be 65 + 3 advances past its start.
    internal int DrawLimit{get{return Nursery?Math.Max(2,High+1):High+(Gift?2:SOS?4:Area==null?65:69);}}
    // A live encounter has no capture location yet. Only trust the Poni
    // profile after the active reading and the prompt have been verified.
    internal bool PoniBerry {get;set;}
    internal bool SpeciesOk(Mon7 m){
        if(m==null)return false;
        if(Site!=null)return Site.MatchesStation(m.Species,m.Form,m.MetLevel,m.MetLocation,m.IsEgg,
            Berry&&PoniBerry&&m.Version==0&&m.MetLocation==0)
            &&(!Site.Partner||FieldHunt7.IsPartner(m));
        return Species==0||(Species&2047)==m.Species&&((Species>>11)==m.Form||Species==774);
    }
    void Trigger(FieldHunt7 h){
        if(SOS)FieldHunt7.CallAlly(h);
        else if(Way==Way7.Honey||GroveHoney)FieldHunt7.Honey(h);
        else if(Moving)FieldHunt7.Walk(h);
        else if(Receipt){
            h.Button(256,132,12);
        }else if(Way==Way7.Static){
            if(Berry)h.Button(256,170,12);
            else if(AButton)h.Button(256,260,12);
            else{h.Move(Stride,h.Reverse);h.Step(215);}
        }
    }
    static string Brief(Mon7 m){
        return (m.Shiny?"★ ":"")+DB.Name(m.Species|(m.Form<<11))+(m.IsEgg?"的蛋":" Lv."+m.MetLevel)+"   PID "+m.PID.ToString("X8")+"   EC "+m.EC.ToString("X8");
    }
    public void Run(Engine engine,Func<bool> stop,Action<string> log,Save7 imported){
        Validate(engine.Version);
        GiftReturned=AwaitingParty=Verified=Accepted=false;Actual=null;Result="";WaterAdvice=null;
        engine.WatchBattle=false;
        var h=new FieldHunt7(engine,stop,log,Trigger){
            MaxTrials=Math.Min(50,Tries),Stride=Stride,Vertical=Direction>=2,Reverse=(Direction&1)!=0,RetryRead=1100,
            MinOffset=Low,MaxDraws=DrawLimit,AllowEmpty=Moving,Inspect=Inspect,Checkpoint=Checkpoint,OnlyShiny=OnlyShiny,
            InitialRate=InitialRate>0?InitialRate:0
        };
        h.MaxTrials=h.Budget7(h.MaxTrials);
        h.TargetMatch=tr=>tr!=null&&tr.Monster!=null&&tr.Fresh&&tr.Matched&&
            (!OnlyShiny||tr.Monster.Shiny)&&InRange(tr.Monster,tr.EC,tr.PID)&&SpeciesOk(tr.Monster)&&
            Filter.Pass(tr.Monster.IV,tr.Monster.Nature,tr.Monster.Gender,tr.Monster.Ability+1)&&
            (!SingleStation||ConfirmStation(tr,tr.Monster));
        h.FocusedRod=Rod&&(Species!=0||Low==High);
        if(Gift)h.UseGift(Site.Id,Site.Partner);
        else if(Site!=null && !Grove)h.ExpectedSpecies=Site.Id;
        h.SingleStation=SingleStation;
        h.SelectedGift=Gift&&ReturnGiftMiss&&SelectedOrigin&&Low==High;
        if(lockedRow!=null||SingleStation){
            if(!SingleStation||lockedRow==null)throw new InvalidOperationException("定点选择已变化，请重新查询。");
            h.StationPid=lockedRow.PIDIndex;
        }
        if(Grove){
            // The Grove throws a roaming encounter by walking, then
            // creates the monster as a static, without a normal level slot.
            h.MoveBudget=1260;
            h.GroveWalking=!GroveHoney;
            // Honey may also draw an ordinary Grove encounter. Re-measure
            // on each new target without making the beast mandatory for
            // ordinary calibration. ActualMatches still verifies every roll.
            h.MeterEachWindow=GroveHoney;
        }
        if(Way==Way7.Ride){
            // A much lower encounter rate on Lapras. In confirmed water
            // trials the check immediately before the slot was always 0.
            h.WalkPriority=0;
            h.WalkSecondaryMax=0;
            h.MoveBudget=Math.Max(200,Stride*3);
            if(Stride<20)h.Brake=24;
        }else if(Way==Way7.Walk||Grove){
            h.WalkPriority=8;
            h.WalkSecondaryMax=15;
            h.SelectedWalkRow=SelectedOrigin&&Low==High;
        }
        h.Release();
        var point=engine.Core.Snapshot();
        var raw=MainRng.Unpack(point);
        var p=Field7.Player(raw,MainRng.FromImage(raw),engine.Version);
        if(p==null||p.Count==0||imported!=null&&p.Id!=imported.Id)
            throw new InvalidOperationException("无法核实训练家或队伍，请进入对应进度后再试。");
        Prepare(p);
        if(Nursery){
            if(TargetEgg!=null&&NurseryModel!=null){
                Actual=FieldHunt7.RunNurseryRoute(engine,NurseryModel,TargetEgg,Filter,OnlyShiny,stop,log,imported);
                Verified=Actual!=null&&Actual.Monster!=null&&Actual.Fresh&&Actual.Matched;
                Accepted=Verified;
                Result=Verified?("已正式领到并核实目标蛋："+Brief(Actual.Monster)):
                    (Actual!=null&&Actual.Monster!=null?("已领到蛋但校验未通过："+Brief(Actual.Monster)):"未领到目标蛋，已暂停。");
                return;
            }
            if(!FieldHunt7.EggPrompt(h.Frame))throw new InvalidOperationException("请停在寄放屋第一次领蛋选择框，并将光标放在「是」。");
            h.UseEgg(p,Filter);
            log(DB.Name(h.Egg.Species)+"的蛋   消耗 "+h.Egg.Used+"   "+(h.Egg.PidKnown?"蛋种子已锁定闪光":"主随机数决定 PID"));
        }
        if(SOS){
            Mon7 other;
            if(!Field7.FirstPair(raw,MainRng.FromImage(raw),engine.Version,out caller,out other)||other!=null||caller.Shiny)
                throw new InvalidOperationException("需要仅有一只普通对手的野生战斗。若已有闯入，请先检查双方。");
            if(!FieldHunt7.OrbPrompt(h.Frame))throw new InvalidOperationException("请选中胆怯球并停在「使用」确认框。");
            h.UseOrb(caller);
            log("原对手   "+Brief(caller)+"   搜索首只闯入，按 EC 推进量筛选。");
        }
        if(!Receipt&&!SOS&&FieldHunt7.AtBattle(h.Frame))
            throw new InvalidOperationException("已在战斗中，请先检查对手。");
        if(Berry&&!FieldHunt7.GiftPrompt(h.Frame))throw new InvalidOperationException("请停在树果堆有宝可梦跳出来的黑框红箭头处。");
        if(GroveHoney&&!FieldHunt7.FieldMenu(h.Frame))throw new InvalidOperationException("请在波尼树林草丛里打开 X 菜单第一页。");
        if(Way==Way7.Static&&!Berry&&!GroveHoney&&!FieldHunt7.OnMap(h.Frame))
            throw new InvalidOperationException("尚未识别到可控制的地图画面（"+FieldHunt7.DescribeMapCheck(h.Frame)+"）。");
        if(Rod&&!FieldHunt7.Spot(h.Frame))throw new InvalidOperationException("请面对钓点，等黄色 A 标记出现再开始。");
        if(Gift&&!FieldHunt7.GiftPrompt(h.Frame))throw new InvalidOperationException("请先在领取黑框等到红色箭头出现。");
        if(!Nursery)h.EventAt=SelectedEvent;
        h.ExtraMatch=(m,ec)=>ActualMatches(h.Draws,m,ec);
        log(Name+"   "+(p.Charm?"有闪耀护符":"无闪耀护符")+"   范围 +"+Low+" 至 +"+High);
        FieldTrial7 t;
        try{t=Rod?h.Fish(point):Moving?h.Track(point):h.Hunt(point);}
        finally{h.FinishTrials();}
        Actual=t;
        if(t==null||t.Monster==null){Result=SOS?"未确认闯入，已暂停。请核对战况和胆怯球位置。":Rod?"最后一竿未确认新对手，已暂停。请检查画面和钓点，确认安全后再读取。":"未确认新的个体，已暂停。请检查起点和当前画面。";return;}
        var seen=t.Monster;
        if(!t.Fresh||!t.Matched){
            WaterAdvice=CheckWater(h.Draws,t);
            Result=Brief(seen)+(seen.Shiny?"   已保留闪光，请先确认画面。":"   已暂停复核。")+
                (WaterAdvice??(Area!=null?"请核对地点、昼夜、同步特性和遭遇方式。":"请确认来源及领取时机。"));return;}
        if(SOS)h.Step(32);
        else if(!Receipt){
            for(int i=0;i<56&&!FieldHunt7.AtBattle(h.Frame);i++)h.Step(80);
        }else h.Step(64);
        var image=MainRng.Unpack(engine.Core.Snapshot());
        var r=MainRng.FromImage(image);
        var live=Field7.Player(image,r,engine.Version);
        Mon7 m2=live==null||live.Id!=p.Id?null:Receipt?
            (live.Count==p.Count+1?live.Party[p.Count]:null):SOS?Field7.AllyRecord(image,r,engine.Version):Field7.BattleRecord(image,r,engine.Version);
        if(m2==null&&Gift&&!Site.Partner&&live!=null&&live.Id==p.Id&&live.Count==p.Count&&
           p.Party.Select((m,i)=>SameRecord(m,live.Party[i])).All(same=>same)){
            m2=Field7.PendingGift(image,r,live,Site.Id);
            AwaitingParty=SameRecord(seen,m2);
        }
        if(!SameRecord(seen,m2)||Nursery&&(!FieldHunt7.EggMatches(h.Egg,m2)||live.EggReady||
            !live.EggSeed.SequenceEqual(Egg7.FromSave(p).SeedAt(h.Egg.Used)))){
            Result=Brief(seen)+"   未能再次确认，请检查当前画面。";return;
        }
        Verified=true;Player=live;
        bool inRange=InRange(m2,t.EC,t.PID);
        Accepted=(!OnlyShiny||m2.Shiny)&&inRange&&SpeciesOk(m2)&&Filter.Pass(m2.IV,m2.Nature,m2.Gender,m2.Ability+1);
        if(SingleStation)Accepted=Accepted&&ConfirmStation(t,m2);
        log("现场复核   "+Brief(m2)+"   "+m2.IvText);
        // A normal, twice-checked gift can otherwise leave the player
        // past the one-time receipt when a frame is skipped. The input
        // session is isolated; restore only this run's in-memory point.
        // An unexpected, pending, or shiny result never takes this path.
        if(ReturnGiftMiss&&Gift&&!m2.Shiny&&SpeciesOk(m2)&&
           (Site.Partner?FieldHunt7.IsPartner(m2)&&m2.MetLocation==40005&&m2.Ball==4:m2.Owner==p.Id)&&
           m2.Version==30+engine.Version&&m2.Language==p.Language&&!m2.IsEgg&&
           (AwaitingParty||live.Count==p.Count+1)&&
           p.Party.Select((m,i)=>SameRecord(m,live.Party[i])).All(same=>same)){
            if(stop()||engine.Exit)throw new OperationCanceledException();
            engine.Core.Restore(point);
            h.Step(4);
            var restored=MainRng.Unpack(engine.Core.Snapshot());
            var current=Field7.Player(restored,MainRng.FromImage(restored),engine.Version);
            if(current==null||current.Id!=p.Id||current.Count!=p.Count||
               !p.Party.Select((m,i)=>SameRecord(m,current.Party[i])).All(same=>same))
                throw new InvalidOperationException("已停止。未能核实领取前的队伍，请检查当前画面。");
            Player=current;GiftReturned=true;AwaitingParty=false;
            Result=(SelectedOrigin?"未命中所选行":"本轮未出闪")+"，已回到领取前。"+
                (SelectedOrigin?"所选推进 +"+Low+"，实际 +"+t.EC+"。":"")+
                "请在黑框红箭头处重新读取。";
            return;
        }
        string end=Accepted?"命中并复核":m2.Shiny&&!inRange?"遇到范围外的闪光，已保护":m2.Shiny?"遇到其他闪光，已保护":!SpeciesOk(m2)?(Site!=null?"实际种类、来源、形态或等级不符":"实际物种与目标不同"):"本轮未出闪";
        Result=end+"   "+Brief(m2)+(m2.Shiny?(SOS?"   已保留闯入对手，先分清双方，再手动捕获。":AwaitingParty?"   请完成图鉴或取名，确认入队后保存。":Receipt?"   请在游戏内保存。":"   请手动捕获。"):"   已暂停。");
    }
#if GEN7_LIVE
    // The first partner exists in the pending slot before it joins the party.
    internal void RunStarter(Engine e,Func<bool> stop,Action<string> log,Search7 q,Hit choice){
        if(!Gift||Site==null||!Site.Starter||Site.Locked||q==null||q.Site!=Site||q.Source==null||
           !q.Live||q.Model==null||q.Plan==null||q.Plan.Kind!=MainKind.Gift||e.Save==null||
           e.Version<2||e.Version>3||Tries<1||Tries>500||Low<0||High<Low||High>1000000)
            throw new InvalidOperationException("请在初始伙伴领取提示处重新读取。");
        Accepted=Verified=AwaitingParty=false;Actual=null;Result="";
        var raw=MainRng.Unpack(e.Core.Snapshot());var origin=MainRng.FromImage(raw);
        var player=Field7.Player(raw,origin,e.Version);
        if(player==null||player.Id!=e.Save.Id||player.OT!=e.Save.OT||player.Count!=0||
           q.Source.DistanceTo(origin,0)!=0||Field7.PendingStarter(raw,origin,e.Version)!=null)
            throw new InvalidOperationException("队伍、训练家或领取状态已变化，请重新读取。");
        Prepare(player);
        if(stop())throw new OperationCanceledException();
        q.Only=OnlyShiny;
        if(choice!=null)q.Low=q.High=Low;
        q.Run(stop);
        var goal=q.Hits.FirstOrDefault();
        if(goal==null)throw new InvalidOperationException("范围内没有可对齐的目标伙伴，未按 A。请扩大范围或放宽筛选。");
        if(choice!=null&&(choice.Main==null||(OnlyShiny&&!choice.Shiny)||choice.Id!=Site.Id||choice.Frame!=Low||
           choice.Frame!=High||choice.EC!=goal.EC||choice.PID!=goal.PID||choice.Main.PIDIndex!=goal.Main.PIDIndex||
           !choice.Main.IV.SequenceEqual(goal.Main.IV)||choice.Main.Nature!=goal.Main.Nature||
           choice.Main.Ability!=goal.Main.Ability||choice.Main.Gender!=goal.Main.Gender))
            throw new InvalidOperationException("所选目标已变化，未按 A。请重新读取并选择。");
        var pilot=new Pilot7(e,stop,log){Inspect=Inspect,Limit=Math.Min(50,Tries)};
        Result=pilot.Starter(q,goal,choice==null);
        var t=Actual=pilot.Reported;
        if(t==null||t.Monster==null)return;
        if(stop())throw new OperationCanceledException();
        var next=MainRng.Unpack(e.Core.Snapshot());var rng=MainRng.FromImage(next);
        var live=Field7.Player(next,rng,e.Version);
        Mon7 confirm=live==null||live.Id!=player.Id||live.OT!=player.OT?null:
            live.Count==1?live.Party[0]:Field7.PendingStarter(next,rng,e.Version);
        if(!SameRecord(t.Monster,confirm)){
            Result="已保留初始伙伴，第二次读取未完成。请手动核对。";return;
        }
        Verified=true;Player=live;AwaitingParty=live.Count==0;
        Accepted=(!OnlyShiny||confirm.Shiny)&&SpeciesOk(confirm)&&InRange(confirm,t.EC,t.PID)&&
            Filter.Pass(confirm.IV,confirm.Nature,confirm.Gender,confirm.Ability+1)&&
            (choice==null||ShinyPilot.Gen7.LiveRows7.Reading.Compare(t,choice,this)==7);
        Result=(Accepted?"命中并复核":"未命中，已暂停")+
            "   "+Brief(confirm)+"。请手动完成后续对话，确认入队后在游戏内保存。";
    }
#endif
    static bool SameRecord(Mon7 a,Mon7 b){
        return a!=null&&b!=null&&a.Species==b.Species&&a.Form==b.Form&&a.MetLevel==b.MetLevel&&a.Owner==b.Owner&&
            a.EC==b.EC&&a.PID==b.PID&&a.Nature==b.Nature&&a.Gender==b.Gender&&a.Ability==b.Ability&&
            a.Shiny==b.Shiny&&a.Ball==b.Ball&&a.IsEgg==b.IsEgg&&a.Version==b.Version&&a.IV.SequenceEqual(b.IV);
    }
}
