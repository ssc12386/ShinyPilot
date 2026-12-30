using System;
using System.IO;

// A verified live MyStatus profile is the anchor for all reads. Azahar can
// move the serialized heap between snapshots, so absolute offsets are unsafe.
// This layout describes the local Ultra Sun and Ultra Moon cores only.
public static partial class Field7 {
    const int StatusDistance=0xc0db4, TeamDistance=0xc0ce8, NurseryDistance=0x585bc;
    static uint Word(byte[] b,int p) { return BitConverter.ToUInt32(b,p); }

    public static Save7 Player(byte[] raw,MainRng rng,int version) {
        if (raw==null || rng==null || (version!=2 && version!=3) || !rng.Ultra ||
            rng.Offset<StatusDistance+0xf20 || rng.Offset>raw.Length-0x9c4) return null;
        int p=rng.Offset-StatusDistance, team=rng.Offset-TeamDistance, nursery=rng.Offset-NurseryDistance;
        // Check the save container header plus the virtual table on both
        // sides of the team and nursery before trusting any data offsets.
        if (Word(raw,p-0xf20)!=0x5544 || Word(raw,p-0xf1c)!=0x6a648 ||
            Word(raw,p-8)!=0x64d418 || Word(raw,team-4)!=0x64d14c ||
            Word(raw,team+0x61c)!=0x64a184 || Word(raw,nursery-8)!=0x64d48c ||
            Word(raw,nursery+0x200)!=0x64d098) return null;
        var s=Save7.ReadPlayer(raw,p);
        if (s==null || s.Version!=version || s.Id==0) return null;

        // Each runtime item pocket has a pointer. Confirm the key items,
        // machines and medicine pointers relative to the general-items pocket.
        uint basePtr=Word(raw,p-0xb8);
        if (basePtr<0x33000000 || basePtr>=0x33100000 || Word(raw,p-0xee8)!=0x64d37c ||
            Word(raw,p-0xac)!=basePtr+0x6ac || Word(raw,p-0xb4)!=basePtr+0x9c4 ||
            Word(raw,p-0xbc)!=basePtr+0xb74) return null;
        if (raw[nursery+0x1d8]>1 || raw[nursery]>1 || raw[nursery+233]>1) return null;
        s.Charm=Save7.HasCharm(raw,p-0xee4,true);
        s.Party=ReadActiveParty(raw,rng.Offset);
        if (s.Party==null) return null;
        try { Save7.ReadNursery(s,raw,nursery,true); }
        catch (InvalidDataException) { return null; }
        return s;
    }

    // The save-backed team beside MyStatus is stale until the next in-game
    // save. Use the six live team object pointers and verify each allocation.
    // Their address table immediately follows the local "data:/main" object.
    static Mon7[] ReadActiveParty(byte[] raw,int origin) {
        const int firstDelta=0xeac478, listDelta=firstDelta-0x8c;
        if (origin>raw.Length-firstDelta-0xc00) return null;
        int list=origin+listDelta;
        if (Word(raw,list-0x58)!=Save7.USUM || Word(raw,list-0x50)!=0x00610064 ||
            Word(raw,list-0x4c)!=0x00610074 || Word(raw,list-0x48)!=0x002f003a ||
            Word(raw,list-0x44)!=0x0061006d || Word(raw,list-0x40)!=0x006e0069 ||
            Word(raw,list+0x1c)!=0x5544) return null;
        int count=raw[list+24];
        if (count>6) return null;
        var result=new Mon7[count];
        int seen=0;
        for (int k=0;k<6;k++) {
            int address=(int)Word(raw,list+4*k);
            int diff=address-0x33f7fa04;
            if (diff<0 || diff>5*0x1e4 || diff%0x1e4!=0) return null;
            int bit=1<<(diff/0x1e4);
            if ((seen&bit)!=0) return null;
            seen|=bit;
            int body=origin+firstDelta+diff;
            if (Word(raw,body-0x40)!=0x647348 || Word(raw,body-0x3c)!=address+0x40 ||
                Word(raw,body-0x30)!=0x5544 || Word(raw,body-0x2c)!=0x108) return null;
            if (k>=count) continue;
            result[k]=Mon7.Read(raw,body);
            if (result[k]==null) return null;
        }
        return result;
    }

    // Initial partner between the final confirmation and the nickname choice.
    // During this interval the active party is still empty.
    public static Mon7 PendingStarter(byte[] raw,MainRng rng,int version) {
        var s=Player(raw,rng,version);
        if (s==null || s.Count!=0 || rng.Offset<0x710978) return null;
        int p=rng.Offset-0x710958;
        if (Word(raw,p-0x20)!=11 || Word(raw,p-0x1c)!=32 || Word(raw,p+0x118)!=0x647370) return null;
        var m=Mon7.Read(raw,p);
        if (m==null || m.Owner!=s.Id || m.Version!=version+30 || m.Language!=s.Language ||
            m.MetLevel!=5 || m.Ball!=4 || m.IsEgg || (m.Species!=722 && m.Species!=725 && m.Species!=728)) return null;
        return m;
    }
    static bool Same(Mon7 a,Mon7 b) {
        if (a==null || b==null || a.Species!=b.Species || a.Form!=b.Form || a.PID!=b.PID ||
            a.EC!=b.EC || a.Owner!=b.Owner || a.Nature!=b.Nature || a.Gender!=b.Gender ||
            a.Ability!=b.Ability || a.IsEgg!=b.IsEgg) return false;
        for (int i=0;i<6;i++) if (a.IV[i]!=b.IV[i]) return false;
        return true;
    }

    // This identifies a single wild battle record, not whether a battle is
    // currently open. Never decide to flee on the absence of a record.
    public static Mon7 BattleRecord(byte[] raw,MainRng rng,int version) {
        var s=Player(raw,rng,version);
        if (s==null || s.Count==0 || rng.Offset<0xb84800) return null;
        int start=rng.Offset-0xb84120;
        if (Word(raw,start-0x28)!=0x3254ee30 || Word(raw,start-0x24)!=0x3254fac8 ||
            Word(raw,start-0x20)!=0xffffffe5 || Word(raw,start-0x1c)!=32) return null;
        var ours=Mon7.Read(raw,rng.Offset-0xb8476c);
        if (ours==null || !Array.Exists(s.Party,p=>Same(ours,p))) return null;
        var foe=Mon7.Read(raw,start);
        if (foe==null || foe.Owner!=s.Id || foe.Language!=s.Language || foe.Version!=0 ||
            foe.Ball!=0 || foe.IsEgg || foe.MetLevel<1 || foe.MetLevel>100) return null;
        // The second allocation moves with the scene (e.g. fishing in
        // Paniola Town). In it two complete enemy records flank the active
        // lead. Require all three in addition to both primary records.
        if (Mirrors(raw,rng.Offset-0x741910,ours,foe) ||
            Mirrors(raw,rng.Offset-0x737e90,ours,foe) ||
            Mirrors(raw,rng.Offset-0x4fb8d8,ours,foe)) return foe;
        for(int p=rng.Offset-0x890000;p<=rng.Offset-0x610000;p+=4) {
            if(raw[p]!=(byte)foe.EC || Word(raw,p)!=foe.EC)continue;
            if(Mirrors(raw,p,ours,foe))return foe;
        }
        return null;
    }
    // During the entry flash the field manager already holds two consistent
    // opponents and our lead. The full battle object is not populated yet.
    // The ordinary gift slot is populated before the Pokedex / nickname
    // sequence finishes. A party append can be many inputs later. The caller
    // must additionally verify a fresh EC, PID and all generated attributes.
    internal static Mon7 PendingGift(byte[] raw,MainRng rng,Save7 s,int expected){
        if(raw==null||rng==null||!rng.Ultra||s==null||s.Party==null||rng.Offset<0x890040||rng.Offset>=raw.Length)return null;
        // The allocation moves with the scene. During the same nickname
        // choice Poipole was at -0x741670 and Type: Null at -0x6f1dc0.
        // Require the live object, payload and both back-references.
        Mon7 result=null;
        for(int i=rng.Offset-0x890000;i<=rng.Offset-0x600000;i+=4){
            if(raw[i-0x40]!=0x48||Word(raw,i-0x40)!=0x647348||Word(raw,i-0x30)!=0x5544||
               Word(raw,i-0x2c)!=0x108||Word(raw,i-0x20)!=11||Word(raw,i-0x1c)!=32||
               Word(raw,i+0x118)!=0x647370)continue;
            uint body=(uint)(0x330d35cc+(i-rng.Offset));
            if(Word(raw,i-0x3c)!=body||Word(raw,i+0x120)!=body||
               Word(raw,i-0x38)!=body+0x158||Word(raw,i+0x11c)!=body+0x158)continue;
            var g=Mon7.Read(raw,i);
            if(g==null||g.Owner!=s.Id||g.Language!=s.Language||g.Version!=30+s.Version||
               g.IsEgg||g.Ball==0||g.MetLevel<1||g.MetLevel>100||g.Species!=expected||
               Array.Exists(s.Party,p=>Same(p,g)))continue;
            if(result!=null&&!Same(result,g))return null;
            result=g;
        }
        return result;
    }
    // Only use this for a fresh trial, with an additional RNG continuity test.
    internal static Mon7 Entering(byte[] raw,MainRng rng,Save7 s){
        if(s==null||s.Count==0||rng==null||!rng.Ultra||rng.Offset<0x890000||raw==null||rng.Offset>=raw.Length)return null;
        foreach(int delta in new[]{0x741910,0x737e90,0x4fb8d8}) {
            var m=EntryAt(raw,rng.Offset-delta,s);
            if(m!=null)return m;
        }
        const int stride=0xba4;
        foreach(var p in s.Party) {
            int hi=rng.Offset-0x610000+stride;
            for(int o=rng.Offset-0x890000+stride;o<=hi;o+=4) {
                if(raw[o]!=(byte)p.EC || Word(raw,o)!=p.EC || Word(raw,o-stride)==0 ||
                    Word(raw,o-stride)!=Word(raw,o+stride))continue;
                var m=EntryAt(raw,o-stride,s);
                if(m!=null)return m;
            }
        }
        return null;
    }
    static Mon7 EntryAt(byte[] raw,int p,Save7 s){
        const int stride=0xba4;
        if(Word(raw,p)!=Word(raw,p+2*stride)||Word(raw,p)==0)return null;
        var ours=Mon7.Read(raw,p+stride);
        if(ours==null||!Array.Exists(s.Party,q=>Same(q,ours)))return null;
        var foe=Mon7.Read(raw,p);
        if(foe==null||foe.Owner!=s.Id||foe.Language!=s.Language||foe.Version!=0||foe.Ball!=0||foe.IsEgg||
           foe.MetLevel<1||foe.MetLevel>100||!Same(foe,Mon7.Read(raw,p+2*stride)))return null;
        return foe;
    }
    static bool Mirrors(byte[] raw,int p,Mon7 ours,Mon7 foe) {
        const int stride=0xba4;
        return Word(raw,p)==foe.EC && Word(raw,p+stride)==ours.EC && Word(raw,p+2*stride)==foe.EC &&
               Same(ours,Mon7.Read(raw,p+stride)) && Same(foe,Mon7.Read(raw,p)) &&
               Same(foe,Mon7.Read(raw,p+2*stride));
    }
    public static Mon7[] Party(byte[] raw,MainRng rng,int version) {
        var player=Player(raw,rng,version);
        return player==null ? null : player.Party;
    }
}
