using System;
using System.Linq;

// Only the first ally in a single wild encounter. The original battle
// record continues to point to the caller, even after that caller faints.
public static partial class Field7 {
    internal static bool FirstPair(byte[] raw,MainRng rng,int version,out Mon7 lead,out Mon7 ally){
        lead=ally=null;
        if(raw==null||rng==null||rng.Offset<0x30a3c2c||rng.Offset>=raw.Length)return false;
        int left=rng.Offset-0x30a3c2c,right=left+0xba4;
        var a=BattleRecord(raw,rng,version);
        if(a==null||!Same(a,Mon7.Read(raw,left))||!Same(a,Mon7.Read(raw,right)))return false;
        lead=a;
        var one=Mon7.Read(raw,left+0x1e4);
        var two=Mon7.Read(raw,right+0x1e4);
        if(one==null&&two==null)return true;
        if(!Same(one,two)||Same(a,one)||one.Ball!=0||two.Ball!=0||one.Version!=0||two.Version!=0||
           one.IsEgg||one.Owner!=a.Owner||one.Language!=a.Language||one.MetLevel<1||
           one.MetLevel>100||one.MetLevel!=two.MetLevel||two.Language!=one.Language)return false;
        ally=one;
        return true;
    }
    internal static Mon7 AllyRecord(byte[] raw,MainRng rng,int version){
        Mon7 lead,ally;
        return FirstPair(raw,rng,version,out lead,out ally)?ally:null;
    }
}

sealed partial class FieldHunt7 {
    public bool FirstCall {get;private set;}
    // Require the Battle Items dialog, orb icon and Use button. Merely
    // being in combat, in the item list or on a Ball prompt is insufficient.
    public static bool OrbPrompt(VideoFrame f){
        return Matches(f,new[]{67,271,0x9a5eba,135,294,0xffe95c,172,320,0xffde5a,263,349,0xff9105,
                 345,368,0xf99e02,110,455,0xe3ffff,128,470,0x78e8ff,159,463,0xcdfdff},7,21)
            && Matches(f,new[]{200,326,0x6bc6ef,200,330,0x6bc6ef,200,333,0x294273,
                 194,330,0x395a94,207,329,0x212121},5,16);
    }
    // Only reopen the bag after a verified empty ally slot and a return
    // to the same battle menu. Never confirm a different item's prompt.
    internal static bool BattleItems(VideoFrame f){
        return Matches(f,new[]{55,449,0xffffff,75,452,0xf7931e,154,323,0xffc629,
                 328,260,0xefdeff,354,264,0xa0750a,331,469,0xf0f9ff,
                 323,458,0xad66ff,331,456,0xb87aff,83,260,0x12f94c,58,429,0xff8429},9,21);
    }
    bool ReopenOrb(){
        if(!FirstCall||!AtBattle(Frame))return false;
        Tap(86,398,12);Step(140);
        if(!BattleItems(Frame))return false;
        Tap(269,256,12);Step(55);
        return OrbPrompt(Frame);
    }
    public void UseOrb(Mon7 lead){
        if(lead==null||lead.Shiny)throw new InvalidOperationException("未读到单只普通对手，已停止。请检查战斗画面。");
        FirstCall=true;AllowEmpty=true;RetryRead=0;
        ReadTarget=(raw,r,p)=>{
            Mon7 current,other;
            if(!Field7.FirstPair(raw,r,Version,out current,out other)||!Same(current,lead))
                throw new InvalidOperationException("无法确认原对手与闯入位置，已保留当前战斗。");
            if(!AtBattle(Frame))throw new InvalidOperationException("战斗尚未回到指令菜单，请先核对现场。");
            return other;
        };
    }
    public static void CallAlly(FieldHunt7 h){
        // A restored point may still display the previous trial's frame.
        h.Step(4);
        if(!OrbPrompt(h.Frame))throw new InvalidOperationException("请先选中胆怯球，停在下屏「使用」按钮处。");
        h.Tap(202,462,12);
        h.Step(210);
        for(int i=0;i<116&&!AtBattle(h.Frame);i++)h.Step(40);
    }
}
