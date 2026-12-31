using System;
using System.Drawing;
using System.Threading;

// All game reads and inputs run in the existing Engine queue. No disk save
// access, state restoration, background controller or independent event loop.
internal static class IdFlow7 {
    internal sealed class Point {
        internal readonly MainRng Source;
        internal readonly int Game, Language, Gender;
        internal readonly string Name;
        internal readonly object VersionStamp;
        internal readonly long Ticks;
        internal readonly Engine Owner;
        internal readonly object Core;
        internal int Consumed;
        internal Plan Selection;
        internal bool Submitted, Arrived;
        internal Point(Engine e, object ticket, State s) {
            Owner=e; Core=e.Core; VersionStamp=ticket; Ticks=e.Core.Ticks;
            Source=s.Rng; Game=s.Player.Version; Language=s.Player.Language;
            Gender=s.Player.Gender; Name=s.Player.OT;
        }
    }
    internal sealed class Result {
        internal readonly bool Verified, Submitted;
        internal readonly string Text;
        internal readonly Save7 Player;
        internal int TID {get{return Player==null?-1:Player.TID;}}
        internal int SID {get{return Player==null?-1:Player.SID;}}
        internal int DisplayId {get{return Player==null?-1:Player.DisplayId;}}
        internal string Message {get{return Text;}}
        internal Result(bool verified,bool submitted,string text,Save7 player=null) {
            Verified=verified; Submitted=submitted; Text=text; Player=player;
        }
    }
    internal sealed class State {
        internal MainRng Rng;
        internal Save7 Player;
    }
    internal sealed class Plan {
        internal readonly int Offset,Gender,Language;
        internal readonly uint Id;
        internal readonly string Name;
        internal string Label {get{return "显示 ID "+(Id%1000000).ToString("D6")+"  表 "+(Id&65535)+"  里 "+(Id>>16);}}
        internal Plan(Point p,MainRow row,string name,int gender,int language) {
            if(p==null||row==null||row.Index<0||row.Index>2000000)
                throw new InvalidOperationException("请选择当前读点的 ID 结果。");
            if(language!=p.Language)throw new InvalidOperationException("计划语言与游戏内语言不符，请重新起名。");
            Name=name??"";
            if(Name.Length>0&&(String.IsNullOrWhiteSpace(Name)||Name.Length>(language==2?12:6)))
                throw new InvalidOperationException("计划名与游戏的姓名长度不符，请重新设置。");
            foreach(char c in Name)if(char.IsSurrogate(c)||char.IsControl(c))
                throw new InvalidOperationException("计划名含无法核对的字符。");
            if(gender!=p.Gender&&(gender!=-1||Name.Length>0))
                throw new InvalidOperationException("性别与开局选择不符，请核对主角起名。");
            Gender=p.Gender; Language=language; Offset=row.Index;
            Id=unchecked((uint)p.Source.Take(Offset+1)[Offset]);
            if(row.TID!=(int)(Id&65535)||row.SID!=(int)(Id>>16)||row.ShowID!=(int)(Id%1000000))
                throw new InvalidOperationException("选中行与本次读点不符，请重新查询。");
            if(Id==0)throw new InvalidOperationException("全零 ID 无法与尚未分配区分，请另选目标。");
        }
        internal bool Matches(Plan other) {
            return other!=null&&Id==other.Id&&Offset==other.Offset&&Language==other.Language&&
                Gender==other.Gender&&Name==other.Name;
        }
    }
    static bool Live(Engine e) {
        return e!=null&&e.Core!=null&&e.Open&&!e.Exit&&e.Pause&&e.Save==null&&(e.Version==2||e.Version==3);
    }
    static bool Same(Engine e,Point p) {
        return Live(e)&&p!=null&&ReferenceEquals(e,p.Owner)&&ReferenceEquals(e.Core,p.Core)&&e.Version==p.Game;
    }
    internal static bool IsCurrent(Engine e,Point point,object token) {
        return Same(e,point)&&token!=null&&ReferenceEquals(point.VersionStamp,token)&&
            e.Core.Ticks==point.Ticks&&Interlocked.CompareExchange(ref point.Consumed,0,0)==0;
    }
    static State Peek(Engine e) {
        if(!Live(e))throw new InvalidOperationException("请暂停在究极之日或究极之月的新游戏起名确认页。");
        var raw=MainRng.Unpack(e.Core.Snapshot());
        var rng=MainRng.FromImage(raw);
        var p=Save7.ReadPlayer(raw,rng.Offset-0xc0db4);
        if(!rng.Ultra||p==null||String.IsNullOrWhiteSpace(p.OT)||p.Version!=e.Version||(p.Language!=1&&p.Language!=2&&p.Language!=9))
            throw new InvalidOperationException("未核对到本次新游戏的版本、姓名和语言。仅支持日文、英文、简体中文。");
        return new State{Rng=rng,Player=p};
    }
    internal static Point Read(Engine e,object token) {
        if(token==null||!Live(e))throw new InvalidOperationException(
            "请在新游戏输入名字，在确认画面选中“是”，先别确认。");
        e.Core.Step(0,true);
        if(!Confirm(e.Core.Frame))throw new InvalidOperationException(
            "请在新游戏输入名字，在确认画面选中“是”，先别确认。");
        var s=Peek(e);
        if(s.Player.Id!=0)throw new InvalidOperationException("已经分配了 ID，请核对实际结果或开启新的独立游戏。");
        return new Point(e,token,s);
    }
    static Result Actual(Engine e,Point p,Plan plan,State s) {
        if(!Same(e,p)||!plan.Matches(p.Selection)||!p.Arrived)
            throw new InvalidOperationException("未到达原定读点或任务已切换，请重新读取。");
        Save7 a=s.Player;
        if(a.Id==0)return new Result(false,p.Submitted,(p.Submitted?"已发送一次确认。":"")+
            "尚未读到实际 ID，请手动继续并暂停复核。目标"+plan.Label+"。");
        bool ok=a.Id==plan.Id&&a.Version==p.Game&&a.Gender==plan.Gender&&a.Language==plan.Language&&
            (plan.Name.Length==0||a.OT==plan.Name);
        string values="实际显示 ID "+a.DisplayId.ToString("D6")+"  表 "+a.TID+"  里 "+a.SID+"  "+a.OT;
        return new Result(ok,p.Submitted,ok?"已核对，"+values+"。":
            values+"。与选定的 ID 或角色信息不一致，已暂停。目标"+plan.Label+"。",a);
    }
    internal static Result Verify(Engine e,Point point,MainRow selected,string name,int gender,int language) {
        if(!Same(e,point))throw new InvalidOperationException("游戏已切换，请核对原任务。");
        var plan=new Plan(point,selected,name,gender,language);
        if(!plan.Matches(point.Selection)||!point.Arrived)
            throw new InvalidOperationException("目标或计划不一致，请使用原任务复核。");
        return Actual(e,point,plan,Peek(e));
    }
    static bool Bright(Color c){return c.R>172&&c.G>208&&c.B>218;}
    static bool Lime(Color c){return c.G>165&&c.R>85&&c.B<110&&c.G>c.R;}
    static bool Yellow(Color c){return c.R>195&&c.G>172&&c.B<128;}
    static bool Blue(Color c){return c.B>95&&c.B>c.R+65;}
    static bool Dark(Color c){return c.R<65&&c.G<63&&c.B<59;}
    static bool Frame(VideoFrame f){return f!=null&&f.Width==400&&f.Height==480;}
    internal static bool Confirm(VideoFrame f) {
        if(!Frame(f)||!Bright(f.GetPixel(311,135))||!Bright(f.GetPixel(317,162))||
           !Dark(f.GetPixel(130,220))||!Dark(f.GetPixel(250,220))||
           !Blue(f.GetPixel(170,412))||!Blue(f.GetPixel(275,405)))return false;
        // Avatar confirmation reuses the very same Yes/No buttons. Its
        // portrait covers the otherwise plain blue center of the name page.
        int blue=0;
        for(int x=160;x<240;x+=4)for(int y=80;y<160;y+=4)
            if(Blue(f.GetPixel(x,y)))blue++;
        if(blue<350)return false;
        int glow=0,text=0,red=0,lower=0;
        for(int x=307;x<=381;x+=4)for(int y=121;y<126;y++)if(Yellow(f.GetPixel(x,y)))glow++;
        for(int x=286;x<304;x++)for(int y=127;y<=143;y++){
            var c=f.GetPixel(x,y);if(c.R>178&&c.G+40<c.R&&c.B+20<c.R)red++;
            c=f.GetPixel(x,y+29);if(c.R>178&&c.G+40<c.R&&c.B+20<c.R)lower++;
        }
        for(int x=48;x<350;x+=2)for(int y=190;y<210;y+=2)if(f.GetPixel(x,y).G>140)text++;
        return glow>=9&&text>=10&&red>=7&&lower<7;
    }

    // A slot must be visibly selected. A keyboard without a usable caret is
    // never allowed to accept more taps, including after the last character.
    internal static int Layout(VideoFrame f,int language) {
        if(!Frame(f)||!Dark(f.GetPixel(130,220))||!Bright(f.GetPixel(240,278)))return 0;
        if(language==1&&Blue(f.GetPixel(320,345))&&Lime(f.GetPixel(284,445))&&Lime(f.GetPixel(238,450))) {
            var kana=f.GetPixel(73,467);
            if(kana.R>180&&kana.G<180&&kana.B<90)return 3;
            return 0;
        }
        if((language==2||language==9)&&Lime(f.GetPixel(276,349))&&Lime(f.GetPixel(320,345))) {
            var shift=f.GetPixel(271,462);
            if(shift.R>180&&shift.G<170&&shift.B<90)return 1;
            if(Lime(shift))return 2;
        }
        return 0;
    }
    internal static int Slot(VideoFrame f,int language) {
        if(Layout(f,language)==0)return -1;
        int slot=-1;
        for(int i=0;i<(language==2?12:6);i++){
            int n=0;
            for(int x=105+i*18;x<115+i*18;x++)if(Yellow(f.GetPixel(x,285)))n++;
            if(n>=5){if(slot>=0)return -1;slot=i;}
        }
        if(slot>=0)return slot;
        // When all positions are filled, the yellow underline disappears.
        // Require the blue end caret and a full row of gray underlines.
        int cap=language==2?12:6;
        for(int i=0;i<cap;i++){
            var bar=f.GetPixel(108+18*i,282);
            if(bar.R<60||bar.R>170||Math.Abs(bar.G-bar.R)>15||Math.Abs(bar.B-bar.R)>15)return -1;
        }
        int ink=0;
        for(int x=99+18*cap;x<=102+18*cap;x++)for(int y=260;y<276;y++){
            var c=f.GetPixel(x,y);
            if(c.R<45&&c.G>92&&c.B>210)ink++;
        }
        return ink>=18?cap:-1;
    }
    internal static bool Locate(char c,int layout,int language,out int x,out int y) {
        x=y=0;
        if(layout==3){
            string[] rows={"あかさたなはまやらわぁゃ゛","いきしちにひみ り ぃゅ゜","うくすつぬふむゆるをぅょー","えけせてねへめ れ ぇっ、","おこそとのほもよろんぉ 。"};
            for(int i=0;i<rows.Length;i++){
                int k=rows[i].IndexOf(c);
                if(k>=0&&c!=' '&&k<12){x=80+20*k;y=305+30*i;return true;}
            }
            return false;
        }
        if(layout!=1&&layout!=2)return false;
        // The English lower case top row has an extra '!' before 1.
        string[] bank=layout==1?new[]{language==2?"!♂♀+-*/=%()":"","QWERTYUIOP","ASDFGHJKL","ZXCVBNM"}:
            new[]{language==2?"!1234567890":"1234567890","qwertyuiop","asdfghjkl","zxcvbnm"};
        int[] starts={70,80,90,100};
        for(int j=0;j<bank.Length;j++){
            int k=bank[j].IndexOf(c);
            if(k>=0){x=starts[j]+20*k;y=315+35*j;return true;}
        }
        return false;
    }

    // Only the five non-branching acknowledgements immediately after
    // confirming the name. Identify the computer frame or the angled monitor,
    // text, red continuation marker and blank lower screen together.
    internal static int AfterName(VideoFrame f) {
        if(!Frame(f)||!Dark(f.GetPixel(200,377))||!Dark(f.GetPixel(109,305))||
           !Dark(f.GetPixel(301,436)))return 0;
        int red=0,ink=0;
        for(int x=346;x<358;x++)for(int y=220;y<238;y++){
            var c=f.GetPixel(x,y);
            if(c.R>196&&c.G<98&&c.B<98)red++;
        }
        if(red<10)return 0;
        for(int x=49;x<340;x+=2)for(int y=201;y<237;y+=2){
            var c=f.GetPixel(x,y);
            if(c.R>168&&c.G>165&&c.B>164)ink++;
        }
        if(ink<2)return -1;
        if(Bright(f.GetPixel(355,21))&&Bright(f.GetPixel(355,56))&&
           Bright(f.GetPixel(354,91))&&Bright(f.GetPixel(311,137))&&
           Blue(f.GetPixel(315,91))&&Bright(f.GetPixel(176,11))&&Bright(f.GetPixel(308,11)))return 1;
        if(Blue(f.GetPixel(169,133))&&Blue(f.GetPixel(219,129))&&
           Blue(f.GetPixel(310,142))&&Blue(f.GetPixel(273,160))&&
           Dark(f.GetPixel(355,56))&&Dark(f.GetPixel(354,91))&&
           Dark(f.GetPixel(124,140)))return 2;
        return -1;
    }

    sealed class Job {
        internal Engine E;
        internal Point P;
        internal Plan Target;
        internal Action<string> Progress;
        internal Func<bool> Cancel;
        MainRng previous;
        int verified;
        VideoFrame Screen {get{return E.Core.Frame;}}
        void Check() {
            if(!Same(E,P)||Cancel())throw new OperationCanceledException("已停止刷号，请核对画面后重读。");
        }
        void Steps(int n,int keys=0) {
            for(int i=0;i<n;i++){
                Check();
                E.Tick(keys,i==n-1);
            }
            Check();
        }
        void Touch(int x,int y) {
            Check();
            E.Core.Pointer(x,y,true);
            try{Steps(10);}finally{E.Core.Pointer(200,240,false);}
        }
        bool Stable(Func<VideoFrame,bool> expected,int limit) {
            int n=0;
            for(int i=0;i<limit;i+=12){
                Steps(12);
                if(expected(Screen)){if(++n==2)return true;}else n=0;
            }
            return false;
        }
        Save7 At(int expected) {
            Check();
            var fresh=Peek(E);
            var p=fresh.Player;
            int delta=expected-verified;
            if(p.Id!=0||p.Gender!=P.Gender||p.Language!=P.Language||p.Version!=P.Game||
               delta<0||(previous??P.Source).DistanceTo(fresh.Rng,delta)!=delta)
                throw new InvalidOperationException("训练家或推进与所选目标不一致，已停止。请重新读取。");
            previous=fresh.Rng;verified=expected;
            Check();
            return p;
        }
        Result Manual(string reason) {
            return new Result(false,P.Submitted,reason+" 目标 +"+Target.Offset+"，"+Target.Label+"。请在确认后复核实际 ID。");
        }
        static char InputChar(char c,int language) {
            if(language==9&&c>='\uff01'&&c<='\uff5e')return (char)(c-0xfee0);
            return c;
        }
        bool CanType(string name) {
            int x,y;
            foreach(char v in name) {
                char c=InputChar(v,P.Language);
                if(P.Language==1?!Locate(c,3,P.Language,out x,out y):
                    !(Locate(c,1,P.Language,out x,out y)||Locate(c,2,P.Language,out x,out y)))return false;
            }
            return true;
        }
        void Type(string name) {
            int lang=P.Language;
            for(int i=0;i<name.Length;i++){
                char c=InputChar(name[i],lang);
                int x,y;
                int layout=Layout(Screen,lang);
                if(layout==0||Slot(Screen,lang)!=i)throw new InvalidOperationException("姓名键盘或光标已变化，已停止输入。");
                if(!Locate(c,layout,P.Language,out x,out y)){
                    int next=layout==1?2:1;
                    if(layout==3||!Locate(c,next,P.Language,out x,out y))
                        throw new InvalidOperationException("请手动完成姓名输入。");
                    Touch(294,454);
                    if(!Stable(f=>Layout(f,lang)==next&&Slot(f,lang)==i,180))
                        throw new InvalidOperationException("未确认键盘大小写，已停止输入。");
                }
                Touch(x,y);
                int pos=i+1;
                if(!Stable(f=>Slot(f,lang)==pos,192))
                    throw new InvalidOperationException("未核对到第 "+pos+" 位输入，保留键盘，请手动核对。");
            }
            if(Slot(Screen,lang)!=name.Length)throw new InvalidOperationException("姓名长度待确认。");
            Touch(lang==1?280:300,lang==1?450:350);
            if(!Stable(Confirm,1800))throw new InvalidOperationException("未返回姓名确认画面，已停止。");
        }
        internal Result Execute(bool accept) {
            Check();
            if(!Confirm(Screen)||!Stable(Confirm,48))
                throw new InvalidOperationException("未停在起名确认的“是”，请重新读取。");
            Save7 state=At(0);
            if(state.OT!=P.Name)throw new InvalidOperationException("现场名字已变化，请重新读取。");
            for(int i=1;i<=Target.Offset;i++){
                if(Progress!=null)Progress("表里 ID  ·  返回键盘  "+i+" / "+Target.Offset+"   目标 "+Target.Label);
                if(!Confirm(Screen))throw new InvalidOperationException("未确认当前选项，已停止。");
                Steps(8,1); // B on the verified Yes prompt, never a blind repeat.
                if(!Stable(f=>Slot(f,P.Language)==0,1200))
                    throw new InvalidOperationException("没有进入已识别的空白姓名键盘，请手动核对。");
                if(i==1||i==Target.Offset||i%8==0)state=At(i);
                if(i!=Target.Offset)Type(P.Language==1?"あ":P.Language==9?"１":"!");
            }
            P.Arrived=true;
            if(Target.Name.Length==0)
                return Manual(Target.Offset==0?"已到目标，请核对名字并手动确认。":"已到目标，请输入正式名字并手动选“是”。");
            if(Target.Offset>0) {
                if(!CanType(Target.Name))return Manual("已到目标，当前键盘不能可靠录入计划名，请手动输入。");
                Type(Target.Name);
            }
            if(!Confirm(Screen))return Manual("未停在姓名确认页，请手动核对。");
            state=At(Target.Offset);
            if(state.OT!=Target.Name)return Manual("当前名字与计划名不一致，没有确认。选“否”会多推进一次。");
            if(!accept)return Manual("姓名、性别、语言和目标推进均已核对，尚未发送“是”。");
            Check();
            if(!Confirm(Screen))return Manual("画面已变化，没有确认。");
            P.Submitted=true;
            Steps(6,256);
            Steps(24);
            var actual=Peek(E);
            Check();
            if(actual.Player.Id!=0)return Actual(E,P,Target,actual);
            // Do not hold A through the opening. Send one short press per
            // identified prompt, after two stable observations. Each press
            // must clear the previous marker before we accept another one.
            bool released=true;
            for(int stage=1;stage<=5;stage++){
                int type=stage<=4?1:2,stable=0;
                for(int elapsed=0;elapsed<1800&&stable<2;elapsed+=8){
                    Steps(8);
                    int view=AfterName(Screen);
                    if(view==0){released=true;stable=0;continue;}
                    if(!released)continue;
                    if(view!=type)return Manual("后续画面与开场对白不符，已暂停。");
                    stable++;
                }
                if(stable<2)return Manual("尚未识别下一段开场对白，请手动继续。");
                if(Progress!=null)Progress("已确认名字 · 开场对话 "+stage+" / 5，等待实际 ID。");
                Check();
                if(AfterName(Screen)!=type)return Manual("对白已变化，已暂停。");
                Steps(6,256);released=false;
            }
            // Cinematic has no input. Red lens flare on the title artwork
            // is not a dialogue. Stop for a recognized prompt or choice.
            if(Progress!=null)Progress("正在等待开场动画结束，尚未核对到实际 ID。");
            for(int elapsed=0;elapsed<10800;elapsed+=60){
                Steps(60);
                if(elapsed>120&&(AfterName(Screen)>0||Confirm(Screen)))
                    return Manual("出现额外对话，已暂停。");
                if(elapsed!=5940&&elapsed!=7440&&elapsed!=8940&&elapsed!=10740)continue;
                actual=Peek(E);
                Check();
                if(actual.Player.Id!=0)return Actual(E,P,Target,actual);
            }
            return Manual("尚未分配实际 ID，请手动继续。");
        }
    }
    internal static Result Run(Engine e,Point point,MainRow selected,string name,int gender,int language,
                               Func<bool> cancel,Action<string> progress,bool confirm) {
        if(cancel==null)throw new ArgumentNullException("cancel");
        if(!IsCurrent(e,point,point==null?null:point.VersionStamp))
            throw new InvalidOperationException("现场已变化或本次读点已使用，请重新读取。");
        var target=new Plan(point,selected,name,gender,language);
        if(cancel())throw new OperationCanceledException();
        if(Interlocked.CompareExchange(ref point.Consumed,1,0)!=0)
            throw new InvalidOperationException("请勿重复启动同一读点。");
        point.Selection=target;
        try {
            e.Clear();
            return new Job{E=e,P=point,Target=target,Cancel=cancel,Progress=progress}.Execute(confirm);
        } finally {
            e.Core.Keys=0;e.Clear();e.Pause=true;
        }
    }

    // P0-4: Full-auto US/UM New Game flow from power-on to Name Confirmation screen ("Yes" highlighted).
    // Selects exact Language (JP=1, EN=2, ZH-CN=9), Gender (0=Boy, 1=Girl), Appearance (0..3),
    // enters PlannedName on the keyboard, and pauses cleanly at Confirm(frame) so IdFlow7.Read/Run takes over.
    internal static bool AutoBootToConfirm(Engine e, int language, int gender, int look, string name,
        Func<bool> cancel, Action<string> progress) {
        if (!Live(e)) return false;
        Action chk = () => { if (cancel() || e.Exit) throw new OperationCanceledException(); };
        Action<int, int> stepKeys = (n, k) => {
            for (int i = 0; i < n; i++) { chk(); e.Tick(k, i == n - 1 || i % 24 == 0); }
        };
        Action<int, int> tap = (x, y) => {
            chk();
            e.Core.Pointer(x, y, true);
            try { stepKeys(10, 0); } finally { e.Core.Pointer(200, 240, false); }
            stepKeys(36, 0);
        };

        // Language list order in US/UM (9 rows on touchscreen / D-pad):
        // 0:日本語(1), 1:English(2), 2:Français(3), 3:Italiano(4), 4:Deutsch(5),
        // USUM language list order depends on console region:
        // USA/EUR (cid=1,2): 0:English, 1:Español, 2:Français, 3:Deutsch, 4:Italiano, 5:日本語, 6:한국어, 7:简体中文, 8:繁體中文
        // JPN/CHN/TWN:       0:日本語, 1:English, 2:Español, 3:Français, 4:Deutsch, 5:Italiano, 6:한국어, 7:简体中文, 8:繁體中文
        int cid = (e.Place ?? ConsolePlace.Default(language)).ConsoleId;
        int langDowns = (cid == 1 || cid == 2)
            ? (language == 2 ? 0 : language == 1 ? 5 : language == 9 ? 7 : 0)
            : (language == 1 ? 0 : language == 2 ? 1 : language == 9 ? 7 : 0);
        // Portrait grid in US/UM: 8 portraits (4 Boy on top row / left-to-right, 4 Girl on bottom row / left-to-right)
        // Touch centers for the 8 portrait cards on the 3DS lower screen (x in [40..360], y in [240..480]):
        int[] px = { 84, 161, 239, 316 };
        int py = gender == 1 ? 404 : 316;
        int lookIdx = Math.Max(0, Math.Min(3, look));

        bool langPicked = false;
        bool lookPicked = false;
        bool typedName = false;
        if (progress != null) progress("全自动开局 · 正在选择游戏语言…");

        for (int tick = 0; tick < 9000; tick += 30) {
            chk();
            stepKeys(30, 0);
            var f = e.Core.Frame;
            if (Confirm(f)) return true;

            // Stage 3: Name keyboard detected -> type planned name & confirm!
            if (!typedName && Slot(f, language) == 0) {
                if (progress != null) progress("全自动开局 · 正在自动输入主角名…");
                string toType = !string.IsNullOrWhiteSpace(name) ? name : (language == 1 ? "あ" : language == 9 ? "１" : "A");
                // Reuse the exact keyboard layout/slot typing logic.
                int pos = 0;
                for (int i = 0; i < toType.Length; i++) {
                    char c = toType[i];
                    if (language == 9 && c >= '\uff01' && c <= '\uff5e') c = (char)(c - 0xfee0);
                    int layout = Layout(e.Core.Frame, language);
                    int x, y;
                    if (!Locate(c, layout, language, out x, out y)) {
                        int next = layout == 1 ? 2 : 1;
                        if (layout == 3 || !Locate(c, next, language, out x, out y)) break;
                        tap(294, 454);
                        stepKeys(36, 0);
                    }
                    tap(x, y);
                    stepKeys(36, 0);
                    pos++;
                }
                if (pos > 0) {
                    tap(language == 1 ? 280 : 300, language == 1 ? 450 : 350); // OK on keyboard
                    stepKeys(90, 0);
                    typedName = true;
                }
                if (Confirm(e.Core.Frame)) return true;
                continue;
            }

            // Stage 1: Early boot language screen (top screen has bright white/yellow language pills;
            // bottom screen has dark instruction box "Use the +Control Pad to select a language...").
            if (!langPicked && tick >= 180 && !FieldHunt7.Dark(f)) {
                int brightTop = 0, darkBottom = 0;
                for (int y = 76; y < 224; y += 8)
                    for (int x = 80; x < 320; x += 16) {
                        var c = f.GetPixel(x, y);
                        if (c.R > 210 && c.G > 205 && c.B > 170) brightTop++;
                    }
                for (int y = 264; y < 460; y += 12)
                    for (int x = 80; x < 320; x += 20) {
                        var c = f.GetPixel(x, y);
                        if (c.R < 65 && c.G < 65 && c.B < 65) darkBottom++;
                    }
                if (brightTop >= 45 && darkBottom >= 80) {
                    // Reset cursor cleanly to index 0 (日本語), then move down to requested language.
                    for (int u = 0; u < 9; u++) { stepKeys(5, 16); stepKeys(12, 0); } // Up (bit 4 = 16)
                    for (int d = 0; d < langDowns; d++) { stepKeys(5, 32); stepKeys(14, 0); } // Down (bit 5 = 32)
                    stepKeys(8, 256); stepKeys(60, 0); // A select language
                    stepKeys(8, 256); stepKeys(90, 0); // A confirm "Yes"
                    langPicked = true;
                    if (progress != null) progress("全自动开局 · 已选择语言，正在推进库库伊开场对话…");
                    continue;
                }
            }

            // Stage 2: Detect 8-portrait appearance selection screen (bright multi-color portraits on lower screen).
            if (langPicked && !lookPicked && tick >= 600) {
                int coloredPortraits = 0;
                foreach (int cx in px) {
                    var c1 = f.GetPixel(cx, 316);
                    var c2 = f.GetPixel(cx, 404);
                    if (c1.R + c1.G + c1.B > 180 && c2.R + c2.G + c2.B > 180) coloredPortraits++;
                }
                // Check if top screen is blue gradient (Kukui photo select) with bright bottom portraits
                int topBlue = 0;
                for (int x = 60; x < 340; x += 20) if (Blue(f.GetPixel(x, 40))) topBlue++;
                if (coloredPortraits >= 4 && topBlue >= 8 && !Confirm(f)) {
                    if (progress != null) progress("全自动开局 · 正在选择主角性别与形象 " + (lookIdx + 1) + "…");
                    tap(px[lookIdx], py);
                    stepKeys(60, 0);
                    stepKeys(8, 256); // Confirm selected portrait ("Yes")
                    stepKeys(90, 0);
                    lookPicked = true;
                    continue;
                }
            }

            // Advance Kukui dialogues safely with short A presses.
            if (langPicked && !Confirm(f) && Slot(f, language) < 0) {
                stepKeys(6, 256);
                stepKeys(24, 0);
            }
        }
        return Confirm(e.Core.Frame);
    }

    // P0-4: After target ID is verified in live RAM, advance past bedroom wakeup / Mom cutscene
    // to the first saveable overworld moment, execute in-game Save, and verify disk `main` matches!
    internal static Save7 AdvanceToFirstSaveAndVerify(Engine e, Save7 expected, Func<bool> cancel, Action<string> progress) {
        if (e == null || e.Core == null || expected == null)
            throw new InvalidOperationException("缺少目标 ID 核对信息，无法执行首次保存。");
        Action chk = () => { if (cancel() || e.Exit) throw new OperationCanceledException(); };
        Action<int, int> stepKeys = (n, k) => {
            for (int i = 0; i < n; i++) { chk(); e.Tick(k, i == n - 1 || i % 24 == 0); }
        };
        Action<int, int> tap = (x, y) => {
            chk();
            e.Core.Pointer(x, y, true);
            try { stepKeys(10, 0); } finally { e.Core.Pointer(200, 240, false); }
            stepKeys(36, 0);
        };

        if (progress != null) progress("目标 ID 已核对 · 正在自动推进至首个可保存地图…");
        bool menuOpened = false;
        for (int tick = 0; tick < 18000 && !menuOpened; tick += 30) {
            chk();
            stepKeys(30, 0);
            var f = e.Core.Frame;
            if (FieldHunt7.OnMap(f)) {
                // Try opening X menu to check whether saving is unlocked!
                stepKeys(8, 512); // X button
                stepKeys(60, 0);
                if (FieldHunt7.FieldMenu(e.Core.Frame)) {
                    menuOpened = true;
                    break;
                }
                // If X menu isn't unlocked yet (still inside bedroom before getting Hat/Bag),
                // step downward / press A to progress the Mom intro cutscene.
                e.Core.StickY = 32000;
                try { stepKeys(24, 0); } finally { e.Core.StickY = 0; }
                stepKeys(8, 256);
                stepKeys(24, 0);
            } else {
                // Advance opening cutscene / Mom dialogue cleanly with A.
                stepKeys(6, 256);
                stepKeys(24, 0);
            }
        }
        if (!menuOpened)
            throw new InvalidOperationException("已核对目标 ID，但尚未到达可打开 X 菜单保存的位置，已安全暂停保留现场。请手动保存。");

        if (progress != null) progress("已到达首个可保存地图 · 正在执行游戏内保存…");
        // In US/UM X menu page 1, Save icon is at bottom-right (around x=305, y=435) or reachable via X-menu save button.
        // Try touching Save icon on lower screen, then press A -> A to confirm "Yes, save the game".
        tap(305, 435);
        stepKeys(48, 0);
        for (int k = 0; k < 10; k++) {
            stepKeys(8, 256); // A to confirm Save
            stepKeys(60, 0);
            try {
                var disk = e.ReadDisk();
                if (disk != null && disk.Id == expected.Id && disk.OT == expected.OT &&
                    disk.Gender == expected.Gender && disk.Language == expected.Language) {
                    if (progress != null) progress("首次游戏内保存已写入并回读核验通过！");
                    return disk;
                }
            } catch (Exception) { }
        }
        // Final disk verification check
        var verified = e.ReadDisk();
        if (verified == null || verified.Id != expected.Id || verified.OT != expected.OT || verified.Gender != expected.Gender)
            throw new InvalidOperationException("游戏内保存尚未写入磁盘 main，已保留现场，请手动确认保存。");
        return verified;
    }
}
