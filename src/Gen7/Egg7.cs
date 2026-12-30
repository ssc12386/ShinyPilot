using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Globalization;

// Supports the two separate egg PID paths described at
// https://www.pokemonrng.com/retail-usum-egg-mmsc/ and /retail-usum-egg-no-mmsc/.
// Model cross-checked against 3DSRNGTool, Gen7/Egg7.cs. No global RNG state.
public sealed class EggRow7 : Mon7 {
    public int Frame, Used;
}

public sealed class Egg7 {
    public uint[] Seed;
    public uint Id;
    public bool Masuda, Charm, SameSpecies, SplitSpecies;
    public int Ratio=127, Species;
    public Mon7 Male = new Mon7(), Female = new Mon7();
    public bool PidKnown { get { return Masuda || Charm; } }
    static readonly int[] ToSaveOrder={0,1,2,4,5,3};
    static readonly int[] PowerOrder={1,2,3,4,5,0};
    static readonly int[,] Incense = {
        {298,183,254},{360,202,255},{439,122,314},{438,185,315},{446,143,316},
        {458,226,317},{406,315,318},{440,113,319},{433,358,320}
    };
    static class Nursery {
        // Facts derived from personal_uu & evos_uu in PKHeX.Core/Resources/byte.
        internal static readonly int[][] Rows=Read();
        static int[][] Read() {
            var tables=new List<int[]>();
            using (var file=typeof(Egg7).Assembly.GetManifestResourceStream("nursery.tsv")) {
                if (file==null) throw new InvalidOperationException("未载入寄放屋物种表。");
                using (var r=new StreamReader(file)) {
                    string line;
                    while ((line=r.ReadLine())!=null) tables.Add(line.Split('\t').Select(int.Parse).ToArray());
                }
            }
            if (tables.Count!=808) throw new InvalidDataException("寄放屋物种表不完整。");
            return tables.ToArray();
        }
    }

    public static Egg7 FromSave(Save7 s) {
        if (s==null || s.Parents==null || s.Parents.Length!=2 || s.Parents.Any(x=>x==null))
            throw new InvalidOperationException("存档中没有寄放两只亲本。");
        var a=s.Parents[0]; var b=s.Parents[1];
        if (a.IsEgg || b.IsEgg || a.Species<1 || b.Species<1 || a.Species>807 || b.Species>807 ||
            !Save7.GoodLanguage(a.Language) || !Save7.GoodLanguage(b.Language))
            throw new InvalidOperationException("亲本的种类或语言不明，无法确定国际孵化条件。");
        var da=Nursery.Rows[a.Species]; var db=Nursery.Rows[b.Species];
        bool ditto=a.Species==132 || b.Species==132;
        if (da[1]==15 || db[1]==15 || (a.Species==132 && b.Species==132) ||
            (!ditto && (a.Gender+b.Gender!=1 || (da[1]!=db[1] && da[1]!=db[2] && da[2]!=db[1] && da[2]!=db[2]))))
            throw new InvalidOperationException("这两只亲本不能一起生蛋。请检查性别和蛋群。");
        // A genderless parent is treated as male when paired with Ditto.
        if (a.Gender==1 || (a.Species==132 && b.Gender!=1)) { var tmp=a; a=b; b=tmp; }
        var parent=b.Species==132 ? a : b;
        int child=Nursery.Rows[parent.Species][3];
        for (int i=0;i<Incense.GetLength(0);i++) {
            if (Incense[i,0]==child && a.Item!=Incense[i,2] && b.Item!=Incense[i,2]) child=Incense[i,1];
        }
        bool split=child==29 || child==32 || child==313 || child==314;
        var model=new Egg7 { Id=s.Id, Seed=(uint[])s.EggSeed.Clone(), Male=a.Copy(), Female=b.Copy(), Charm=s.Charm,
            Masuda=a.Language!=b.Language, SameSpecies=a.Species==b.Species, Species=child,
            Ratio=split ? 127 : Nursery.Rows[child][0], SplitSpecies=split };
        model.Validate();
        return model;
    }
    static void CheckSeed(uint[] s) {
        if (s==null || s.Length!=4 || ((s[0]&0x7fffffff)|s[1]|s[2]|s[3])==0)
            throw new ArgumentException("蛋种子无效。请检查 4 组十六进制数，或在寄放屋保存后重新导入。");
    }
    public static uint[] ParseSeed(string text) {
        string str=(text??"").Trim().Replace("0x","").Replace("0X","");
        string[] words=str.Split(new[]{',','，',' ','\t','\r','\n','-','/'},StringSplitOptions.RemoveEmptyEntries);
        if (words.Length==1 && str.Length==32)
            words=Enumerable.Range(0,4).Select(i=>str.Substring(i*8,8)).ToArray();
        var seed=new uint[4];
        if (words.Length!=4) throw new FormatException("蛋种子应为 4 组 8 位十六进制数，可直接粘贴 32 位。");
        for (int i=0;i<4;i++)
            if (words[i].Length>8 || !uint.TryParse(words[i],NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out seed[3-i]))
                throw new FormatException("每组蛋种子最多 8 位，仅使用 0–9 和 A–F。");
        CheckSeed(seed);
        return seed;
    }
    public static string FormatSeed(uint[] seed) {
        if (seed==null || seed.Length!=4) return "";
        return string.Concat(seed.Reverse().Select(x=>x.ToString("X8")));
    }
    void Validate() {
        CheckSeed(Seed);
        if (Ratio<0 || Ratio>255) throw new ArgumentException("请检查子代性别比例。");
        foreach(var parent in new[]{Male,Female}) {
            if (parent==null || parent.IV==null || parent.IV.Length!=6 || parent.IV.Any(t=>t<0||t>31))
                throw new ArgumentException("双亲各需要 6 个 0 至 31 的个体值。");
            if ((uint)parent.Ability>2 || (uint)parent.Nature>24) throw new ArgumentException("请核对双亲性格和特性槽。");
        }
    }

    // TinyMT32. Passing this struct by value lets every candidate branch from
    // the next consecutive RNG state instead of the last accepted egg.
    struct Stream7 {
        uint a,b,c,d;
        public int Count;
        public Stream7(uint[] s) { a=s[0]; b=s[1]; c=s[2]; d=s[3]; Count=0; }
        public void Step() {
            uint x=(a&0x7fffffff)^b^c;
            x^=x<<1;
            d^=(d>>1)^x;
            a=b; b=c; c=x^(d<<10);
            if ((d&1)!=0) { b^=0x8f7011ee; c^=0xfc78ff1f; }
        }
        public uint Next() {
            Step(); Count++;
            uint y=unchecked(a+(c>>8));
            return d^y^((y&1)==1 ? 0x3793fdffu : 0u);
        }
        public uint[] State() { return new[]{a,b,c,d}; }
    }
    public uint[] SeedAt(int offset) {
        if (offset<0 || offset>10000000) throw new ArgumentOutOfRangeException("offset");
        CheckSeed(Seed);
        var stream=new Stream7(Seed);
        for (int i=0;i<offset;i++) stream.Step();
        return stream.State();
    }
    static int Power(int held) { return held<289 || held>294 ? -1 : PowerOrder[held-289]; }
    EggRow7 Make(Stream7 st,int offset) {
        var row=new EggRow7{IsEgg=true,Frame=offset,Species=Species,Owner=Id,PidKnown=PidKnown};
        if (SplitSpecies) {
            row.Gender=(int)(st.Next()&1);
            row.Species=Species==29 || Species==32 ? (row.Gender==0 ? 32 : 29) : (row.Gender==0 ? 313 : 314);
        } else row.Gender=Ratio==0?0:Ratio==254?1:Ratio==255?2:((int)(st.Next()%252)+1<Ratio ? 1 : 0);

        row.Nature=(int)(st.Next()%25);
        bool aStone=Male.Item==229, bStone=Female.Item==229;
        if (aStone || bStone)
            row.Nature=aStone && (!bStone || (st.Next()&1)==0) ? Male.Nature : Female.Nature;
        int ability=(Female.Species==132?Male:Female).Ability, roll=(int)(st.Next()%100);
        row.Ability=roll<(ability==0?80:20) ? 0 : (ability==2 && roll>=40 ? 2 : 1);

        // Egg RNG indexes stats in battle display order. Convert to the PK7
        // order only when accessing IV values and storing results.
        int aPower=Power(Male.Item), bPower=Power(Female.Item);
        int picks=(Male.Item==280 || Female.Item==280) ? 5 : 3;
        int male=0, inherited=0;
        if (aPower>=0 || bPower>=0) {
            bool takeMale=aPower>=0 && (bPower<0 || (st.Next()&1)==0);
            inherited=1<<(takeMale?aPower:bPower);
            if (takeMale) male=inherited;
            picks--;
        }
        while (picks>0) {
            int bit=1<<(int)(st.Next()%6);
            if ((inherited&bit)!=0) continue;
            inherited|=bit;
            if ((st.Next()&1)==0) male|=bit;
            picks--;
        }
        for (int j=0;j<6;j++) {
            int slot=ToSaveOrder[j], bit=1<<j, random=(int)(st.Next()&31);
            row.IV[slot]=(inherited&bit)==0 ? random : ((male&bit)!=0 ? Male : Female).IV[slot];
        }
        row.EC=st.Next();
        int attempts=(Masuda?6:0)+(Charm?2:0);
        for (int i=0;i<attempts;i++) {
            row.PID=st.Next();
            if (row.Shiny) break;
        }
        // Without Masuda/charm the PID is read from the main RNG on receipt.
        bool maleBall=Female.Species==132 || (SameSpecies && st.Next()%100>=50);
        row.Ball=maleBall?Male.Ball:Female.Ball;
        if (row.Ball==1 || row.Ball==16) row.Ball=4;
        row.Used=st.Count+2;
        return row;
    }
    public IEnumerable<EggRow7> Search(int max) {
        Validate();
        if (max<0 || max>10000000) throw new ArgumentOutOfRangeException("max");
        var st=new Stream7(Seed);
        for (int i=0;i<=max;i++) {
            yield return Make(st,i);
            st.Step();
        }
    }
    // Each rejection advances by one. Each acceptance advances by the number
    // of TinyMT calls used at its starting frame. Edges are forward-only.
    public int[] Route(int target) {
        if (target<0 || target>10000000) throw new ArgumentOutOfRangeException("target");
        var distance=new int[target+1]; var previous=new int[target+1];
        for (int i=1;i<=target;i++) distance[i]=int.MaxValue;
        foreach(var egg in Search(target)) {
            int i=egg.Frame;
            if (i==target) break;
            int accept=i+egg.Used, cost=distance[i]+1;
            if (accept<=target && cost<distance[accept]) { distance[accept]=cost; previous[accept]=i; }
            if (cost<distance[i+1]) { distance[i+1]=cost; previous[i+1]=i; }
        }
        int[] path=new int[distance[target]+1];
        for (int p=target,k=path.Length-1;k>=0;k--,p=previous[p]) path[k]=p;
        return path;
    }
    public string Plan(int target) {
        int[] path=Route(target);
        if (path.Length==1) return "领取当前目标蛋（+0）";
        var steps=new StringBuilder();
        for (int i=1;i<path.Length;) {
            bool reject=path[i]-path[i-1]==1;
            int start=i++;
            while (i<path.Length && (path[i]-path[i-1]==1)==reject) i++;
            steps.Append(reject?"拒绝×":"领取×").Append(i-start).Append(" → ");
        }
        return steps.Append("领取目标蛋（+").Append(target).Append("）").ToString();
    }
}

