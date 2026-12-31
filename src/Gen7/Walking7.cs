using System;
using System.Drawing;

sealed partial class FieldHunt7 {
    public int Stride = 28, MoveBudget = 1080;
    public bool Vertical, Reverse, Run;
    public int Brake;
    public int Moved;

    static int Pixels(VideoFrame f, int x0, int y0, int x1, int y1, int stride, Func<Color, bool> yes) {
        if (f == null || f.Width != 400 || f.Height != 480) return 0;
        int n = 0;
        for (int y = y0; y < y1; y += stride)
            for (int x = x0; x < x1; x += stride)
                if (yes(f.GetPixel(x, y))) n++;
        return n;
    }

    public static bool HasRotomMap(VideoFrame f) {
        if (f == null || f.Width != 400 || f.Height != 480) return false;
        int red = Pixels(f, 40, 240, 360, 320, 8, c => c.R > 150 && c.R > c.G * 1.6 && c.B < 150);
        int pale = Pixels(f, 40, 240, 360, 320, 8, c => c.R >= 208 && c.G >= 224 && c.B >= 224);
        return red > 65 && pale > 22;
    }

    // Before obtaining the Rotom Dex (e.g., right after picking the starter on Route 1),
    // the lower 3DS screen displays a distinctive dark neutral-gray horizontal scanline
    // stripe pattern (even rows ~50, odd rows ~29, avg row-to-row delta ~20-28, zero color/bright).
    // Flat gray intro screens have rowDiff ~= 0; menus/bag/battle have colored/bright tiles;
    // black fades have black pixels (<16).
    public static bool HasEarlyStripeBottom(VideoFrame f) {
        if (f == null || f.Width != 400 || f.Height != 480) return false;
        int total = 0, stripe = 0, bad = 0;
        for (int y = 248; y < 472; y += 8) {
            for (int x = 48; x < 352; x += 8) {
                var c = f.GetPixel(x, y);
                total++;
                int mx = Math.Max(c.R, Math.Max(c.G, c.B));
                int mn = Math.Min(c.R, Math.Min(c.G, c.B));
                if (mx - mn <= 14 && mn >= 20 && mx <= 92) stripe++;
                else if (mx < 16 || mn > 120 || mx - mn > 22) bad++;
            }
        }
        if (total == 0 || stripe * 100 < total * 94 || bad > 6) return false;

        // Require true alternating horizontal scanline stripes across 3 columns.
        int sumDiff = 0, pairs = 0;
        int[] cols = { 100, 200, 300 };
        for (int ci = 0; ci < cols.Length; ci++) {
            int cx = cols[ci];
            for (int y = 260; y < 440; y += 2) {
                var a = f.GetPixel(cx, y);
                var b = f.GetPixel(cx, y + 1);
                sumDiff += Math.Abs(a.R - b.R);
                pairs++;
            }
        }
        double avgDiff = pairs > 0 ? (double)sumDiff / pairs : 0;
        return avgDiff >= 10.0 && avgDiff <= 45.0;
    }

    // Rejects top-screen dialogue boxes (bright white/cream speech banner or dark system prompt box)
    // so early-game dialogue/cutscenes with a dark striped bottom screen are NOT mistaken for free movement.
    public static bool HasTopDialogue(VideoFrame f) {
        if (f == null || f.Width != 400 || f.Height != 480) return false;
        if (GiftPrompt(f)) return true;
        int total = 0, white = 0, dark = 0;
        for (int y = 184; y < 226; y += 4) {
            for (int x = 60; x < 340; x += 8) {
                var c = f.GetPixel(x, y);
                total++;
                if (c.R >= 212 && c.G >= 212 && c.B >= 205) white++;
                else if (c.R <= 46 && c.G <= 46 && c.B <= 46) dark++;
            }
        }
        if (total == 0) return false;
        if (white * 100 >= total * 52) return true;
        if (dark * 100 >= total * 76) return true;
        return false;
    }

    public static bool TopTooWhite(VideoFrame f) {
        if (f == null || f.Width != 400 || f.Height != 480) return true;
        int total = 0, white = 0;
        for (int y = 12; y < 228; y += 10) {
            for (int x = 20; x < 380; x += 10) {
                var c = f.GetPixel(x, y);
                total++;
                if (c.R >= 242 && c.G >= 242 && c.B >= 242) white++;
            }
        }
        return total > 0 && white * 100 >= total * 72;
    }

    public static bool OnMap(VideoFrame f) {
        if (f == null || f.Width != 400 || f.Height != 480) return false;
        if (Dark(f) || AtBattle(f) || TopTooWhite(f)) return false;
        if (HasRotomMap(f)) return true;
        if (HasEarlyStripeBottom(f) && !HasTopDialogue(f)) return true;
        return false;
    }

    // Cross-checks live RAM state for controllable overworld walking (used on entry).
    public static bool CanWalkInRam(byte[] raw, MainRng rng, int version, out string reason) {
        reason = null;
        if (raw == null || rng == null || !rng.Ultra || (version != 2 && version != 3)) {
            reason = "未读取到究极日月实时内存状态";
            return false;
        }
        var p = Field7.Player(raw, rng, version);
        if (p == null || p.Count == 0) {
            reason = "未读取到有效训练家和队伍";
            return false;
        }
        if (Field7.Entering(raw, rng, p) != null) {
            reason = "当前正在进入战斗";
            return false;
        }
        // Check overworld field actor vectors (same verified US/UM anchor used by FieldPosition.Current).
        if (rng.Offset >= 0x2d2e024 && rng.Offset <= raw.Length - 0xedaadc) {
            int o = rng.Offset, at = o + 0xe9a17c;
            uint code = BitConverter.ToUInt32(raw, at);
            bool areaMatch = code == BitConverter.ToUInt32(raw, o + 0xe94bf4) &&
                             (code & 65535) == BitConverter.ToUInt32(raw, o + 0xedaad8);
            bool actorMatch = true;
            foreach (int other in new[] { o - 0x2d2e024, o - 0x2d2daf8 }) {
                for (int k = 0; k < 12; k += 4) {
                    float a = BitConverter.ToSingle(raw, at + 4 + k);
                    float b = BitConverter.ToSingle(raw, other + k);
                    if (!(Math.Abs(a - b) <= 0.25f)) { actorMatch = false; break; }
                }
            }
            if (!areaMatch || !actorMatch) {
                reason = "当前不在可自由移动的地图状态（可能处于菜单、过场或切换场景）";
                return false;
            }
        }
        return true;
    }

    public static string DescribeMapCheck(VideoFrame f) {
        if (f == null) return "画面为空";
        if (f.Width != 400 || f.Height != 480) return "画面尺寸异常(" + f.Width + "x" + f.Height + ")";
        int red = Pixels(f, 40, 240, 360, 320, 8, c => c.R > 150 && c.R > c.G * 1.6 && c.B < 150);
        int pale = Pixels(f, 40, 240, 360, 320, 8, c => c.R >= 208 && c.G >= 224 && c.B >= 224);
        return string.Format("尺寸={0}x{1} 红={2} 浅={3} 早期条纹={4} 对话框={5} 黑屏={6} 白屏={7} 战斗={8}",
            f.Width, f.Height, red, pale, HasEarlyStripeBottom(f), HasTopDialogue(f), Dark(f), TopTooWhite(f), AtBattle(f));
    }

    public static bool AtBattle(VideoFrame f) {
        return Matches(f, new[] { 50, 337, 0x001708, 66, 321, 0x97f3e8, 50, 380, 0xf7e42f, 91, 399, 0xf7eb28, 124, 468, 0xa8eff7,
                    191, 447, 0x0095f7, 205, 469, 0x173f77, 230, 475, 0x488aef, 82, 256, 0x108aad }, 6, 22);
    }

    public static bool Dark(VideoFrame f) {
        return f != null && Pixels(f, 0, 0, 400, 232, 10, c => c.R + c.G + c.B > 110) < 11;
    }

    public void Move(int n, bool positive) {
        int dir = positive ? 32000 : -32000;
        Step(n, Run ? 1 : 0, Vertical ? 0 : dir, Vertical ? dir : 0);
    }

    static double FieldDisplacement(byte[] raw, MainRng rng, ref double lastX, ref double lastY, ref bool hasLast) {
        if (raw == null || rng == null || !rng.Ultra || rng.Offset < 0x2d2e024 || rng.Offset > raw.Length - 0xedaadc) return -1;
        int at = rng.Offset + 0xe9a17c;
        double x = BitConverter.ToSingle(raw, at + 4);
        double y = BitConverter.ToSingle(raw, at + 12);
        if (!hasLast) { lastX = x; lastY = y; hasLast = true; return -1; }
        double dx = x - lastX, dy = y - lastY;
        lastX = x; lastY = y;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    public static void Walk(FieldHunt7 h) {
        bool go = h.Reverse;
        int n = Math.Max(8, Math.Min(150, h.Stride)), used = 0;
        double lx = 0, ly = 0;
        bool hasPos = false;
        int stalledLegs = 0;
        if (!h.Vertical && h.Source != null) {
            try {
                var raw0 = MainRng.Unpack(h.Core.Snapshot());
                FieldDisplacement(raw0, MainRng.FromImage(raw0), ref lx, ref ly, ref hasPos);
            } catch (Exception) { }
        }
        while (used < h.MoveBudget) {
            int next = used == 0 ? n : 2 * n;
            h.Move(next, go); used += next;
            if (!OnMap(h.Frame) || Dark(h.Frame)) break;
            if (h.Brake > 0) {
                h.Step(h.Brake);
                if (!OnMap(h.Frame) || Dark(h.Frame)) break;
            }
            // Wall-stall check for horizontal grass oscillation: if character cannot move,
            // pause safely and ask player to adjust standing spot (never auto-switch to up/down).
            if (!h.Vertical && hasPos && used >= n) {
                try {
                    var rawNow = MainRng.Unpack(h.Core.Snapshot());
                    double dist = FieldDisplacement(rawNow, MainRng.FromImage(rawNow), ref lx, ref ly, ref hasPos);
                    if (dist >= 0 && dist < 4.0) {
                        if (++stalledLegs >= 2)
                            throw new InvalidOperationException("角色左右往返移动受阻（可能撞墙或被障碍物挡住），已暂停。请调整站位后重试。");
                    } else if (dist >= 4.0) {
                        stalledLegs = 0;
                    }
                } catch (InvalidOperationException) { throw; } catch (Exception) { }
            }
            go = !go;
        }
        h.Moved = used;
        h.Step(12);
    }
}
