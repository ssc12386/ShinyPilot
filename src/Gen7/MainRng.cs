using System;
using System.Runtime.InteropServices;

// SFMT19937, 64-bit draws. A frame is one pair of consecutive little-endian
// 32-bit words. A captured state represents the next draw, never a clock tick.
public sealed class MainRng {
    const int Count = 624;
    readonly uint[] words = new uint[Count];
    public int Cursor { get; private set; }
    public int Offset { get; private set; }
    public bool Ultra { get; private set; }

    MainRng() { Offset = -1; }
    public MainRng(uint seed) : this() {
        words[0] = seed;
        for (uint i = 1; i < Count; i++) {
            uint z = words[i - 1];
            words[i] = unchecked(1812433253u * (z ^ (z >> 30)) + i);
        }
        uint odd = (words[0] & 1) ^ (words[3] & 0x13c9e684u);
        for (int shift = 16; shift > 0; shift /= 2) odd ^= odd >> shift;
        words[0] ^= 1u ^ (odd & 1);
        Cursor = Count;
    }
    MainRng Copy() {
        var copy = new MainRng { Cursor = Cursor, Offset = Offset, Ultra = Ultra };
        Array.Copy(words, copy.words, Count);
        return copy;
    }
    static readonly uint[] Mask = {0xdfffffef, 0xddfecb7f, 0xbffaffff, 0xbffffff6};
    void Refresh() {
        // In-place ring of 156 128-bit blocks. Visit lanes high-to-low so
        // the left byte shift still sees the old value in the preceding lane.
        int back2 = 616, back1 = 620, jump = 488;
        for (int block = 0; block < Count; block += 4) {
            for (int j = 3; j >= 0; --j) {
                int i = block + j;
                uint left = words[i] << 8, right = words[back2 + j] >> 8;
                if (j != 0) left |= words[i - 1] >> 24;
                if (j != 3) right |= words[back2 + j + 1] << 24;
                words[i] ^= left ^ right ^ ((words[jump + j] >> 11) & Mask[j]) ^ (words[back1 + j] << 18);
            }
            back2 = back1;
            back1 = block;
            jump = (jump + 4) % Count;
        }
        Cursor = 0;
    }
    // One game update replaces 156 consecutive vectors in-place. A saved
    // game does not contain this block. Work on a copy of the live SFMT
    // and accept an initial seed only after replaying the complete state.
    void PreviousBlock() {
        for(int block=Count-4;block>=0;block-=4) {
            int back2=(block+616)%Count,back1=(block+620)%Count,jump=(block+488)%Count;
            uint prev=0;
            for(int j=0;j<4;j++) {
                uint right=words[back2+j]>>8;
                if(j<3)right|=words[back2+j+1]<<24;
                uint u=words[block+j]^right^((words[jump+j]>>11)&Mask[j])^
                    (words[back1+j]<<18)^(prev>>24);
                u^=u<<8;
                u^=u<<16;
                prev=words[block+j]=u;
            }
        }
    }
    internal bool ReadInitial(Func<bool> stop,out uint seed,out int advances) {
        seed=0;advances=-1;
        if(Cursor<0||Cursor>Count||(Cursor&1)!=0)return false;
        var past=Copy();
        // Bound the work on a corrupt, unsupported or very long session.
        for(int block=0;block<=32768;block++) {
            if((block&127)==0&&stop!=null&&stop())throw new OperationCanceledException();
            int distance=(block-1)*(Count/2)+Cursor/2;
            if(distance>=0)for(uint bit=0;bit<2;bit++) {
                // SFMT period certification can change bit 0 of word 0.
                uint value=past.words[0]^bit;
                if(unchecked(1812433253u*(value^(value>>30))+1u)!=past.words[1])continue;
                var first=new MainRng(value);
                int pos=0;
                while(pos<Count&&past.words[pos]==first.words[pos])pos++;
                if(pos!=Count||first.DistanceTo(this,distance)!=distance)continue;
                seed=value;advances=distance;return true;
            }
            past.PreviousBlock();
        }
        return false;
    }
    public ulong[] Take(int n) {
        if (n < 0) throw new ArgumentOutOfRangeException("n");
        var output = new ulong[n];
        var s = Copy();
        int pos = 0;
        while (pos < n) {
            if (s.Cursor == Count) s.Refresh();
            int part = Math.Min(n - pos, (Count - s.Cursor) / 2);
            Buffer.BlockCopy(s.words, s.Cursor * 4, output, pos * 8, part * 8);
            s.Cursor += part * 2;
            pos += part;
        }
        return output;
    }
    public int DistanceTo(MainRng later, int limit) {
        if (later == null || limit < 0) return -1;
        // Only compare at matching cursors. Require the full state to match,
        // including across a block boundary (624 and refreshed 0 are equivalent).
        var a = Copy();
        if (a.Cursor == Count) a.Refresh();
        if (later.Cursor == Count) { later = later.Copy(); later.Refresh(); }
        long d = (later.Cursor - a.Cursor) / 2;
        if (d < 0) { a.Refresh(); d += Count / 2; }
        for (; d <= limit; d += Count / 2) {
            int j = 0;
            while (j < Count && a.words[j] == later.words[j]) j++;
            if (j == Count) return (int)d;
            a.Refresh();
        }
        return -1;
    }

#if !GEN7_DATA_ONLY
    [DllImport("libzstd.dll",CallingConvention=CallingConvention.Cdecl)]
    static extern long ZSTD_getFrameContentSize(IntPtr src, long len);
    [DllImport("libzstd.dll",CallingConvention=CallingConvention.Cdecl)]
    static extern long ZSTD_decompress([Out] byte[] dst, long capacity, IntPtr src, long len);
    [ThreadStatic] static byte[] scratch;
    // Transient workspace, only valid until the next Unpack on this thread.
    public static unsafe byte[] Unpack(byte[] snapshot) {
        if (snapshot == null || snapshot.Length <= 256 || snapshot[0] != 67 || snapshot[1] != 83 || snapshot[2] != 84)
            throw new InvalidOperationException("无法识别 Azahar 现场格式。");
        fixed (byte* head = snapshot) {
            IntPtr input = (IntPtr)(head + 256);
            int n = snapshot.Length - 256;
            long bytes = ZSTD_getFrameContentSize(input, n);
            if (bytes < 100000000 || bytes > 320000000) throw new InvalidOperationException("现场长度不符。");
            // Field and battle alternate rapidly during a hunt. Reuse a
            // larger bucket instead of allocating hundreds of MiB per
            // transition. Always clear the remainder before reading it.
            int length = (int)bytes;
            int capacity = (length + 0x1fffff) & ~0x1fffff;
            if (scratch == null || scratch.Length < capacity || scratch.Length - capacity > 64*1024*1024)
                scratch = new byte[capacity];
            if (ZSTD_decompress(scratch, bytes, input, n) != bytes) throw new InvalidOperationException("现场解压失败。");
            Array.Clear(scratch, length, scratch.Length - length);
            return scratch;
        }
    }
    public static MainRng FromSnapshot(byte[] data) { return FromImage(Unpack(data)); }
    public static unsafe MainRng FromImage(byte[] raw) {
        // Distinguish the main SFMT from SOS and stale copies via both linked
        // allocation headers. The serialized heap is not word-aligned.
        if (raw == null) throw new ArgumentNullException("raw");
        int found = -1;
        bool ultra = false;
        fixed (byte* p = raw) {
            int last = raw.Length - 0xa08;
            for (int start = 0; start <= last; start += 8) {
                ulong bits = *(ulong*)(p + start) ^ 0xe8e8e8e8e8e8e8e8UL;
                if ((unchecked(bits - 0x0101010101010101UL) & ~bits & 0x8080808080808080UL) == 0) continue;
                for (int k = start; k < start + 8 && k <= last; k++) {
                    if (p[k] != 0xe8 || k < 4 || *(ulong*)(p + k - 4) != 0x000009e800005544UL) continue;
                    byte* h = p + k - 4;
                    uint before = *(uint*)(h + 8), after = *(uint*)(h + 12);
                    bool us = before >= 0x330d3500 && before < 0x330d3600;
                    bool sm = before >= 0x33195a80 && before < 0x33195c00;
                    if ((!us && !sm) || after - before != 0xa40 || *(uint*)(h + 20) != 32) continue;
                    if (*(uint*)(h + 0x9f8) != 0x5544 || *(uint*)(h + 0xa00) != before + 0x48) continue;
                    if (found >= 0) throw new InvalidOperationException("发现多个主乱数现场，请重新进入游戏。");
                    found = k - 4 + 0x30;
                    ultra = us;
                }
            }
        }
        if (found < 0) throw new InvalidOperationException("尚未找到七代主乱数，请进入游戏后重试。");
        var rng = new MainRng { Offset = found, Cursor = BitConverter.ToInt32(raw, found + Count * 4), Ultra = ultra };
        Buffer.BlockCopy(raw, found, rng.words, 0, Count * 4);
        if (rng.Cursor < 0 || rng.Cursor > Count || (rng.Cursor & 1) != 0 || Array.TrueForAll(rng.words, x => x == rng.words[0]))
            throw new InvalidOperationException("七代主乱数尚未准备好。");
        return rng;
    }
#endif
}

public enum MainKind { Gift, Stationary, Wild, Id, FirstAlly }

public sealed class MainRow {
    public int Index, TID, SID, ShowID, Nature, Gender, Ability, SlotRoll = -1, LevelRoll = -1, PIDIndex = -1;
    public int[] IV;
    public uint EC, PID;
    public bool Shiny, Sync;
    public int TSV { get { return (TID ^ SID) >> 4; } }
    public int PSV { get { return (int)(((PID >> 16) ^ (PID & 65535)) >> 4); } }
}

public sealed class MainPlan {
    // Draw in displayed stat order, return the PK7 storage order everywhere.
    static readonly int[] Stat = {0,1,2,4,5,3};
    public MainKind Kind;
    public int TID, SID, Perfect, GenderRatio = 127, Ability, SyncNature = -1, Extra;
    public int LevelMin, LevelMax;
    public bool Charm, Locked, PartnerCap;
    public const uint PartnerId = 0x798B469B; // Ash • 170715 (TSV 1009)

    // index denotes the first draw of the event. Extra is an optional
    // additional consumption before EC, not elapsed video frames.
    public MainRow Roll(ulong[] numbers, int index) {
        if (numbers == null || index < 0 || index >= numbers.Length || Extra < 0 || Extra >= numbers.Length - index)
            throw new ArgumentOutOfRangeException("index");
        var row = new MainRow { Index = index };
        if (Kind == MainKind.Id) {
            uint id = (uint)numbers[index + Extra];
            row.TID = (ushort)id;
            row.SID = (int)(id >> 16);
            row.ShowID = (int)(id % 1000000);
            return row;
        }
        if (Perfect < 0 || Perfect > 6 || TID < 0 || TID > 65535 || SID < 0 || SID > 65535 ||
            Ability < 0 || Ability > 3 || GenderRatio < 0 || GenderRatio > 255 || SyncNature < -1 || SyncNature >= 25)
            throw new ArgumentException("请核对训练家、保底 V、性别和特性条件。");
        row.TID = TID;
        row.SID = SID;
        row.ShowID = (int)((((uint)SID << 16) | (uint)TID) % 1000000);
        if (PartnerCap && Kind!=MainKind.Gift)
            throw new ArgumentException("搭档帽皮卡丘只适用于究极日月的赠送事件。");
        int i = index;
        bool canSync = Kind != MainKind.FirstAlly;
        if (Kind == MainKind.Stationary || Kind == MainKind.Wild) {
            canSync = numbers[i++] % 100 >= 50;
            if (Kind == MainKind.Wild) {
                row.SlotRoll = (int)(numbers[i++] % 100);
                ulong level = numbers[i++];
                if (LevelMin > 0 && LevelMax >= LevelMin && LevelMax <= 100)
                    row.LevelRoll = LevelMin + (int)(level % (uint)(LevelMax - LevelMin + 1));
                i++; // level modifier
            }
            i += 60;
        }
        i += Extra;
        row.EC = (uint)numbers[i++];
        int attempts = Charm && !Locked && Kind != MainKind.Gift ? 3 : 1;
        for (int t = 0; t < attempts; t++) {
            row.PIDIndex = i;
            row.PID = (uint)numbers[i++];
            if (PartnerCap) {
                // This gift applies its lock against the player before assigning Ash's ID.
                if (row.TSV == row.PSV) row.PID ^= 0x10000000;
                row.TID = (int)(PartnerId & 65535);
                row.SID = (int)(PartnerId >> 16);
                row.ShowID = (int)(PartnerId % 1000000);
                row.Shiny = row.TSV == row.PSV;
                break;
            }
            if (row.TSV == row.PSV) {
                if (Locked) row.PID ^= 0x10000000;
                else row.Shiny = true;
                break;
            }
        }
        int[] iv = row.IV = new int[6];
        int v = 0;
        while (v < (PartnerCap ? 0 : Perfect)) {
            if (i >= numbers.Length) throw new ArgumentException("保底个体值抽选超出计算范围。");
            int stat = Stat[numbers[i++] % 6];
            if (iv[stat] == 0) { iv[stat] = 31; v++; }
        }
        for (int j = 0; j < 6; j++) if (iv[Stat[j]] == 0) iv[Stat[j]] = (int)(numbers[i++] & 31);
        if (PartnerCap) {
            row.Ability=1; row.Nature=0; row.Gender=0;
            return row;
        }
        row.Ability = Ability == 0 ? 1 + (int)(numbers[i++] & 1) : Ability;
        row.Sync = canSync && SyncNature >= 0;
        row.Nature = row.Sync ? SyncNature : (int)(numbers[i++] % 25);
        if (GenderRatio == 0) row.Gender = 0;
        else if (GenderRatio == 254) row.Gender = 1;
        else if (GenderRatio == 255) row.Gender = 2;
        else row.Gender = numbers[i] % 252 < (ulong)(GenderRatio - 1) ? 1 : 0;
        return row;
    }
}


