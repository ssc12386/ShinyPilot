using System;
using System.Linq;
using System.Collections.Generic;

// On a normal step, the roll preceding the slot, level and level modifier
// strongly filters which PID candidates are reachable. Prefer lower rolls
// (<= WalkPriority, e.g. 8 for grass / 0 for water), and allow secondary
// reachable grass rolls (<= WalkSecondaryMax) rather than silently failing.
// Acceptance always comes from the game's generated monster.
sealed partial class FieldHunt7 {
    public Func<ulong[], int, int, int> EventAt;
    public int WalkPriority = 8;
    public int WalkSecondaryMax = 15;
    public bool GroveWalking;
    internal bool SelectedWalkRow;
    int WalkTriggerLead;

    int GroveTarget(int first, out int ec) {
        int fallback = -1, backup = -1;
        for (int pid = Math.Max(70, first); pid < MaxDraws; pid++) {
            if (OnlyShiny && !IsShiny((uint)Draws[pid], Player.Id)) continue;
            if (fallback >= 0 && pid - fallback > 18000) break;
            int lead = 1, choice = -1, score = -1;
            for (int j = 1; j <= Attempts; j++) {
                int k = pid - j;
                int start = EventAt(Draws, k, pid);
                if (start <= 0) continue;
                if (fallback < 0) { fallback = pid; backup = k; }
                for (int offset = 30; offset >= 6; offset -= 4) {
                    int roll = start - offset;
                    if (roll < 0) continue;
                    int chance = (int)(Draws[roll] % 100);
                    int branch = (int)(Draws[roll + 1] % 100);
                    if (chance > 13 || branch >= 80) continue;
                    int weight = offset * 2 - chance;
                    if (weight > score) { score = weight; choice = k; lead = offset; }
                }
            }
            if (choice >= 0 && score >= 31) {
                WalkTriggerLead = lead; ec = choice; return pid;
            }
        }
        WalkTriggerLead = 1; ec = backup; return fallback;
    }

    int ScanWalkTier(int first, int maxRoll, out int ec, out int chosenRoll) {
        chosenRoll = 100;
        for (int pid = Math.Max(70, first); pid < MaxDraws; pid++) {
            if (OnlyShiny && !IsShiny((uint)Draws[pid], Player.Id)) continue;
            int chosen = -1, score = maxRoll;
            for (int j = 1; j <= Attempts; j++) {
                int k = pid - j;
                int start = EventAt != null ? EventAt(Draws, k, pid) : k - 64;
                if (start < WalkTriggerLead) continue;
                int x = (int)(Draws[start - WalkTriggerLead] % 100);
                if (x <= score) { chosen = k; score = x; }
            }
            if (chosen >= 0) { ec = chosen; chosenRoll = score; return pid; }
        }
        ec = -1;
        return -1;
    }

    int TrackTarget(int first, int priority, out int ec) {
        if (GroveWalking && EventAt != null) return GroveTarget(first, out ec);
        int roll;
        int pid = ScanWalkTier(first, priority, out ec, out roll);
        if (pid >= 0) return pid;

        // If no preferred-tier candidate (<= 8) exists, fall back to reachable secondary grass tier (<= WalkSecondaryMax),
        // picking the lowest trigger roll first so walking encounters remain genuinely reachable.
        if (priority > 0 && WalkSecondaryMax > priority) {
            int bestPid = -1, bestEc = -1, bestRoll = WalkSecondaryMax + 1;
            for (int p = Math.Max(70, first); p < MaxDraws; p++) {
                if (OnlyShiny && !IsShiny((uint)Draws[p], Player.Id)) continue;
                for (int j = 1; j <= Attempts; j++) {
                    int k = p - j;
                    int start = EventAt != null ? EventAt(Draws, k, p) : k - 64;
                    if (start < WalkTriggerLead) continue;
                    int x = (int)(Draws[start - WalkTriggerLead] % 100);
                    if (x <= WalkSecondaryMax && x < bestRoll) {
                        bestRoll = x; bestPid = p; bestEc = k;
                    }
                }
            }
            if (bestPid >= 0) {
                say("范围内无 ≤" + priority + " 优选判定，改试次优走路候选（判定值 " + bestRoll + "）");
                ec = bestEc;
                return bestPid;
            }
        }
        ec = -1;
        return -1;
    }

    string DiagnoseNoWalkCandidate(int from) {
        int shinyInRange = 0, tooClose = 0, minRoll = 100, minPid = -1;
        for (int p = 65; p < MaxDraws; p++) {
            if (OnlyShiny && !IsShiny((uint)Draws[p], Player.Id)) continue;
            for (int j = 1; j <= Attempts; j++) {
                int k = p - j;
                int start = EventAt != null ? EventAt(Draws, k, p) : k - 64;
                if (start < 0) continue;
                shinyInRange++;
                if (p < from) { tooClose++; continue; }
                int x = (int)(Draws[start - WalkTriggerLead] % 100);
                if (x < minRoll) { minRoll = x; minPid = p; }
            }
        }
        if (shinyInRange == 0)
            return "当前范围内没有符合条件的闪光预测，请扩大推进范围或放宽筛选。";
        if (tooClose == shinyInRange)
            return "所选目标推进过近（PID 序号小于起步余量 96），无法从当前读点直接走到。请选择更靠后的目标或重新读取。";
        int ceiling = WalkPriority == 0 ? 0 : Math.Max(WalkPriority, WalkSecondaryMax);
        if (SelectedWalkRow)
            return "所选目标（PID +" + minPid + "）的" + (WalkPriority == 0 ? "水上" : "走路") +
                "遇敌判定值为 " + minRoll + "，高于常规触发上限 " + ceiling +
                "。请选择表中标注「推荐/可试」的行，或改用甜甜蜜触发。";
        return "范围内共 " + shinyInRange + " 个闪光预测，最低遇敌判定值为 " + minRoll +
            "（超过" + (WalkPriority == 0 ? "水上上限 0" : "草丛常规上限 " + ceiling) +
            "）。可扩大范围、换个起点，或改用甜甜蜜。";
    }

    FieldTrial7 StartSwimming(ref Window w, int target) {
        Restore(w.Bytes);
        int moved = 0;
        bool go = Reverse;
        while (moved < 310) {
            int n = moved == 0 ? Stride : 2 * Stride;
            Move(n, go); moved += n;
            if (!OnMap(Frame) || Dark(Frame)) break;
            if (Brake > 0) {
                Step(Brake);
                if (!OnMap(Frame) || Dark(Frame)) break;
            }
            go = !go;
        }
        if (Brake == 0) Step(12);
        var t = Read(0, -1);
        if (t.Monster == null && (!OnMap(Frame) || Dark(Frame))) {
            Step(RetryRead); t = Read(0, -1);
        }
        if (t.Monster == null && OnMap(Frame) && !Dark(Frame)) {
            if (t.Advanced > 0 && t.Advanced + 180 < target) {
                w = new Window(t.State, t.Advanced);
                say("水上骑乘   起步 " + moved + " 帧   当前推进 +" + w.Pos);
            }
            return null;
        }
        t.Attempt = ++TrialNumber; t.Movement = moved; t.Pressed = 0; Last = t;
        if (Inspect != null) Inspect(t);
        say(t.Detail);
        return t;
    }

    public FieldTrial7 Track(byte[] point) {
        try {
            Begin(point);
            var initRaw = MainRng.Unpack(point);
            string ramWhy;
            if (!CanWalkInRam(initRaw, Source, Version, out ramWhy))
                throw new InvalidOperationException("请先关闭菜单，站在可遇敌区域中央。（" + ramWhy + "）");
            Restore(point);
            Step(12);
            if (!OnMap(Frame))
                throw new InvalidOperationException("请先关闭菜单，站在可遇敌区域中央。（" + DescribeMapCheck(Frame) + "）");
            double rate = InitialRate;
            Window w = new Window(point, 0);
            int from = Math.Max(MinOffset, 96);
            if (WalkPriority == 0) {
                int firstEC;
                int first = TrackTarget(from, WalkPriority, out firstEC);
                if (first > 2500) {
                    var encountered = StartSwimming(ref w, firstEC);
                    if (encountered != null && (encountered.Monster == null || IsTargetHit(encountered) ||
                          !encountered.Fresh || !encountered.Matched || TrialNumber >= MaxTrials)) return encountered;
                    Restore(w.Bytes); Step(12);
                }
            }
            if (rate <= 0) {
                Step(228);
                int elapsed = IdleAt(Snapshot()) - w.Pos;
                if (elapsed == 0) throw new InvalidOperationException("随机数没有推进。请确认当前能自由移动。");
                rate = elapsed / 240.0;
            }
            while (TrialNumber < MaxTrials) {
                int ec;
                int pid = TrackTarget(from, WalkPriority, out ec);
                if (pid < 0) {
                    if (Last != null) return Last;
                    throw new InvalidOperationException(DiagnoseNoWalkCandidate(from));
                }
                int roll = (EventAt != null ? EventAt(Draws, ec, pid) : ec - 64) - WalkTriggerLead;
                if (roll <= w.Pos + 2) { from = pid + 1; continue; }
                string name = WalkPriority == 0 ? "水上骑乘" : "走路";
                say(name + "   目标 PID +" + pid + "   遇敌判定 +" + roll + " (判定值 " + (Draws[roll] % 100) + ")");
                int margin = Math.Max(78, (int)(rate * (GroveWalking ? 176 : 114)));
                w = Approach(w, roll - margin, ref rate);
                for (int j = 0; j < 5; j++) {
                    Check(); int left = roll - w.Pos;
                    if (left < margin + Math.Max(10, rate * 14)) break;
                    int n = Math.Max(1, (int)((left - margin) * .89 / rate));
                    Restore(w.Bytes); Step(n);
                    var b = Snapshot();
                    int pos = IdleAt(b);
                    if (pos >= roll - Math.Max(6, rate * 14) || pos <= w.Pos) break;
                    double local = (double)(pos - w.Pos) / n;
                    if (local > rate * .35 && local < rate * 2) rate = rate * .6 + local * .4;
                    w = new Window(b, pos);
                    if (Checkpoint != null) Checkpoint(b, pos);
                }
                int gap = roll - w.Pos;
                say(name + "   读点 +" + w.Pos + "   距判定 " + gap);
                var seen = new HashSet<int>();
                double strideRate = rate > .31 && rate < .59 ? .5 : rate;
                int center = (int)Math.Round(gap / Math.Max(.08, strideRate));
                int[] spans = { 18, 42, 70, 24, 32, 14, 36, 54, 22, 48, 28, 66, 38, 12, 44, 26, 34, 58, 20, 72, 16, 40, 30, 52 };
                if (GroveWalking) {
                    spans = new[] { 42, 78, 18, 112, 60, 142, 28, 86, 126, 54, 22, 98, 34, 152, 70, 48,
                        106, 16, 94, 170, 66, 118, 38, 132, 12, 82, 26, 58, 102, 46, 74, 158 };
                    say("波尼树林   预估判定到 EC " + (ec - roll) + "   起步间隔 " + center + " 帧");
                }
                var waits = new LinkedList<int>(Array.ConvertAll(spans, s => Math.Max(0, center - s)));
                if (WalkPriority == 0) {
                    int[] fractions = { 4, 1, 6, 2, 8, 0, 10, 5, 3, 7, 9, 11 };
                    var early = new LinkedList<int>(Array.ConvertAll(fractions, x => (int)Math.Round(center * x / 12.0)));
                    foreach (int wait in waits) early.AddLast(wait);
                    waits = early;
                }
                while (waits.Count != 0 && seen.Count < spans.Length && TrialNumber < MaxTrials) {
                    int wait = waits.First.Value; waits.RemoveFirst();
                    if (!seen.Add(wait)) continue;
                    Check(); Restore(w.Bytes);
                    var t = Trial(wait, pid, w.Pos, seen.Count == 1 || GroveWalking);
                    if (t.Monster == null) {
                        if (!AllowEmpty || !OnMap(Frame)) return t;
                        continue;
                    }
                    if (IsTargetHit(t) || !t.Fresh || !t.Matched) return t;
                    if (t.Monster.Shiny) say("遇到确认非目标闪光，已回档继续刷取所选目标…");
                    int delta = ec - t.EC;
                    if (delta != 0 && Math.Abs(delta) <= (WalkPriority == 0 ? 36 : GroveWalking ? 28 : 6)) {
                        int shift = (int)Math.Round(delta / Math.Max(.08, strideRate));
                        int retry = wait + (shift == 0 ? Math.Sign(delta) : shift);
                        if (retry >= 0 && !seen.Contains(retry)) waits.AddFirst(retry);
                        int direct = wait + delta;
                        if (WalkPriority == 0 && direct >= 0 && !seen.Contains(direct)) waits.AddFirst(direct);
                    }
                }
                from = pid + 1;
            }
            return Last;
        } finally { Release(); }
    }
}
