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

    // Complete Gen 7 Paniola Ranch Nursery route execution (P0-3).
    // Follows Egg7.Route(targetFrame) to walk for eggs when needed, reject/accept
    // intermediate eggs safely, receive the verified target egg into an empty party slot,
    // and never alters existing party members or shows reject/round progress counts.
    internal static FieldTrial7 RunNurseryRoute(Engine engine, Egg7 model, EggRow7 targetEgg, Criteria filter,
        bool onlyShiny, Func<bool> stop, Action<string> progress, Save7 imported) {
        if (engine == null || engine.Core == null || model == null || targetEgg == null)
            throw new InvalidOperationException("缺少寄放屋蛋模型或目标蛋信息。");
        Action checkStop = () => { if (stop() || engine.Exit) throw new OperationCanceledException(); };
        Func<Save7> readLive = () => {
            var raw = MainRng.Unpack(engine.Core.Snapshot());
            var rng = MainRng.FromImage(raw);
            var p = Field7.Player(raw, rng, engine.Version);
            if (p == null || (imported != null && p.Id != imported.Id))
                throw new InvalidOperationException("无法核对当前训练家与寄放屋状态。");
            return p;
        };
        Action<int, int> holdBtn = (btn, frames) => {
            for (int i = 0; i < frames; i++) { checkStop(); engine.Tick(btn, i == frames - 1 || i % 24 == 0); }
        };
        Action<int> waitIdle = frames => holdBtn(0, frames);
        Action<int, short, short> moveStick = (frames, sx, sy) => {
            engine.Core.StickX = sx; engine.Core.StickY = sy;
            try { holdBtn(0, frames); }
            finally { engine.Core.StickX = 0; engine.Core.StickY = 0; }
        };

        var startPlayer = readLive();
        if (startPlayer.Count < 1) throw new InvalidOperationException("队伍为空，请先携带宝可梦再领蛋。");
        if (startPlayer.Count >= 6) throw new InvalidOperationException("队伍已满，请先留出一个空位再领蛋。");
        var liveModel = Egg7.FromSave(startPlayer);
        if (!liveModel.Seed.SequenceEqual(model.Seed))
            throw new InvalidOperationException("当前蛋种子与读取时不一致，请重新按 F8 读取。");

        int[] route = liveModel.Route(targetEgg.Frame);
        if (route == null || route.Length == 0 || route[route.Length - 1] != targetEgg.Frame)
            throw new InvalidOperationException("无法规划到达目标蛋的领拒路线。");

        if (progress != null) progress("正在前往寄放屋领取目标蛋…");
        bool alreadyAtPrompt = EggPrompt(engine.Core.Frame);

        for (int stepIdx = 0; stepIdx < route.Length; stepIdx++) {
            checkStop();
            bool isFinal = (stepIdx == route.Length - 1);
            bool isReject = !isFinal && (route[stepIdx + 1] - route[stepIdx] == 1);
            int curFrame = route[stepIdx];
            var curPlayer = readLive();

            // Wait for an egg if Nursery does not have one ready yet.
            if (!curPlayer.EggReady) {
                if (alreadyAtPrompt) throw new InvalidOperationException("寄放屋当前没有待领蛋，已暂停。");
                if (!OnMap(engine.Core.Frame))
                    throw new InvalidOperationException("请面向寄放屋领蛋人并关闭菜单后重试。");
                bool spawned = false;
                for (int lap = 0; lap < 40 && !spawned; lap++) {
                    checkStop();
                    moveStick(28, -32000, 0);
                    moveStick(28, 32000, 0);
                    if (readLive().EggReady) { spawned = true; break; }
                }
                if (!spawned)
                    throw new InvalidOperationException("长时间走步仍未生出新蛋，已暂停。请确认双亲可生蛋且站位无障碍。");
                // Re-face the Nursery Lady (upward) before talking.
                moveStick(8, 0, -32000);
                waitIdle(12);
            }

            // Talk to Nursery Lady until the Yes/No EggPrompt appears.
            if (!alreadyAtPrompt) {
                bool gotPrompt = false;
                for (int t = 0; t < 24; t++) {
                    checkStop();
                    if (EggPrompt(engine.Core.Frame)) { gotPrompt = true; break; }
                    holdBtn(256, 8); // A
                    waitIdle(36);
                    if (EggPrompt(engine.Core.Frame)) { gotPrompt = true; break; }
                }
                if (!gotPrompt)
                    throw new InvalidOperationException("未识别到领蛋确认框，请确认面向寄放屋领蛋人后重试。");
            }
            alreadyAtPrompt = false;

            if (isReject) {
                // Reject current egg: Down -> A (No), then clear dialogue back to map.
                uint[] expectedNext = liveModel.SeedAt(curFrame + 1);
                holdBtn(32, 6); // Down to "No"
                waitIdle(14);
                holdBtn(256, 8); // A to confirm Reject
                waitIdle(30);
                for (int clr = 0; clr < 25; clr++) {
                    checkStop();
                    if (OnMap(engine.Core.Frame)) break;
                    holdBtn(1, 6); // B to dismiss dialogue
                    waitIdle(24);
                }
                var after = readLive();
                if (after.EggReady || !after.EggSeed.SequenceEqual(expectedNext))
                    throw new InvalidOperationException("拒蛋后蛋种子校验不一致，已安全暂停。");
                continue;
            }

            if (!isFinal) {
                // Intermediate accept: accept egg and send to PC Box (or party if needed), verifying seed advance.
                int nextFrame = route[stepIdx + 1];
                uint[] expectedNext = liveModel.SeedAt(nextFrame);
                holdBtn(256, 8); // A on "Yes"
                waitIdle(45);
                // Clear dialogue / send-to-box confirmation using A/B safely without changing party order.
                for (int clr = 0; clr < 36; clr++) {
                    checkStop();
                    if (OnMap(engine.Core.Frame)) break;
                    // On the "Add to party / Send to PC Box" prompt, press Down + A to send to Box so party slot stays free.
                    holdBtn(32, 5);
                    waitIdle(8);
                    holdBtn(256, 6);
                    waitIdle(28);
                }
                var after = readLive();
                if (after.EggReady || !after.EggSeed.SequenceEqual(expectedNext))
                    throw new InvalidOperationException("过渡领蛋后蛋种子校验不一致，已安全暂停。");
                if (after.Count >= 6)
                    throw new InvalidOperationException("队伍已满，无法继续领取最终目标蛋，已安全暂停。");
                continue;
            }

            // Final target egg at targetEgg.Frame!
            int beforeParty = curPlayer.Count;
            if (beforeParty >= 6)
                throw new InvalidOperationException("领取目标蛋前队伍已满，请先留出一个空位。");

            if (!targetEgg.PidKnown) {
                // Same-language without Shiny Charm: PID comes from SFMT, delegate to FieldHunt7.UseEgg!
                var h = new FieldHunt7(engine, stop, progress, fh => fh.Button(256, 132, 12)) {
                    MaxTrials = 50, MinOffset = 0, MaxDraws = 4096, OnlyShiny = onlyShiny
                };
                h.UseEgg(curPlayer, filter ?? new Criteria());
                var pt = engine.Core.Snapshot();
                return h.Hunt(pt);
            }

            // Known TinyMT PID (Masuda or Shiny Charm): accept directly into party and verify strictly!
            uint[] finalSeed = liveModel.SeedAt(curFrame + targetEgg.Used);
            holdBtn(256, 8); // A on "Yes"
            waitIdle(45);
            Mon7 received = null;
            for (int clr = 0; clr < 40; clr++) {
                checkStop();
                var live = readLive();
                if (live.Count == beforeParty + 1) {
                    var cand = live.Party[beforeParty];
                    if (cand != null && cand.IsEgg) { received = cand; }
                }
                if (received != null && OnMap(engine.Core.Frame)) break;
                holdBtn(256, 6); // A to add to party / dismiss dialogue
                waitIdle(28);
            }
            var finalPlayer = readLive();
            if (received == null && finalPlayer.Count == beforeParty + 1)
                received = finalPlayer.Party[beforeParty];
            if (received == null || !received.IsEgg)
                throw new InvalidOperationException("未能核实目标蛋进入队伍，请检查画面与箱子。");
            // Verify existing party members were untouched.
            for (int i = 0; i < beforeParty; i++) {
                var a = curPlayer.Party[i]; var b = finalPlayer.Party[i];
                if (a == null || b == null || a.PID != b.PID || a.EC != b.EC)
                    throw new InvalidOperationException("领取前后原有队伍成员发生变化，已暂停。");
            }
            bool seedOk = !finalPlayer.EggReady && finalPlayer.EggSeed.SequenceEqual(finalSeed);
            bool matchOk = EggMatches(targetEgg, received) && received.Version == engine.Version + 30;
            return new FieldTrial7 {
                Monster = received,
                EggUse = targetEgg.Used,
                PID = 0,
                EC = 0,
                Fresh = seedOk,
                Matched = seedOk && matchOk
            };
        }
        throw new InvalidOperationException("未能完成领蛋流程，请核对寄放屋画面。");
    }

    // One-click hatching triggered ONLY when the user clicks "Yes" on the post-receipt modal.
    // Walks cleanly in the ranch yard until the egg in partySlot hatches, clears the hatch dialog,
    // re-reads RAM and verifies the hatched Pokémon matches the verified egg.
    internal static Mon7 HatchEgg7(Engine engine, int partySlot, Mon7 expectedEgg, Func<bool> stop, Action<string> progress, Save7 imported) {
        if (engine == null || engine.Core == null || expectedEgg == null)
            throw new InvalidOperationException("缺少待孵化目标蛋信息。");
        Action checkStop = () => { if (stop() || engine.Exit) throw new OperationCanceledException(); };
        Func<Save7> readLive = () => {
            var raw = MainRng.Unpack(engine.Core.Snapshot());
            var rng = MainRng.FromImage(raw);
            var p = Field7.Player(raw, rng, engine.Version);
            if (p == null || (imported != null && p.Id != imported.Id))
                throw new InvalidOperationException("孵化期间无法核对训练家状态，已暂停。");
            return p;
        };
        Action<int, int> holdBtn = (btn, frames) => {
            for (int i = 0; i < frames; i++) { checkStop(); engine.Tick(btn, i == frames - 1 || i % 24 == 0); }
        };

        var p0 = readLive();
        if (partySlot < 0 || partySlot >= p0.Count || p0.Party[partySlot] == null || !p0.Party[partySlot].IsEgg)
            throw new InvalidOperationException("指定槽位不是待孵化的目标蛋，已暂停。");
        if (progress != null) progress("正在一键孵化目标蛋…");

        bool hatched = false;
        for (int leg = 0; leg < 600 && !hatched; leg++) {
            checkStop();
            short dir = (short)((leg % 2 == 0) ? -32000 : 32000);
            engine.Core.StickX = dir; engine.Core.StickY = 0;
            try {
                for (int k = 0; k < 36; k++) {
                    checkStop();
                    engine.Tick(1, k == 35); // Hold B to run faster
                    if (!OnMap(engine.Core.Frame) && !Dark(engine.Core.Frame)) break;
                }
            } finally { engine.Core.StickX = 0; engine.Core.StickY = 0; }

            if (!OnMap(engine.Core.Frame)) {
                // Clear "Oh?" hatch animation and nickname prompt ("No") cleanly with B.
                for (int w = 0; w < 60; w++) {
                    checkStop();
                    holdBtn(1, 8); // B
                    holdBtn(0, 30);
                    var cur = readLive();
                    if (partySlot < cur.Count && cur.Party[partySlot] != null && !cur.Party[partySlot].IsEgg && OnMap(engine.Core.Frame)) {
                        hatched = true;
                        break;
                    }
                }
            }
            if (!hatched && leg % 10 == 9) {
                var cur = readLive();
                if (partySlot < cur.Count && cur.Party[partySlot] != null && !cur.Party[partySlot].IsEgg) {
                    hatched = true;
                    break;
                }
            }
        }
        var finalP = readLive();
        if (partySlot >= finalP.Count || finalP.Party[partySlot] == null || finalP.Party[partySlot].IsEgg)
            throw new InvalidOperationException("尚未检测到目标蛋孵化完成，已暂停保留当前画面。");
        var mon = finalP.Party[partySlot];
        if (mon.PID != expectedEgg.PID || mon.EC != expectedEgg.EC || mon.Species != expectedEgg.Species ||
            !mon.IV.SequenceEqual(expectedEgg.IV))
            throw new InvalidOperationException("孵出个体与目标蛋数据不一致，已暂停请手动核对。");
        return mon;
    }
}
