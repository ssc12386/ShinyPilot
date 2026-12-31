using System;
using System.Linq;
using System.Collections.Generic;
using Bag = System.Collections.Generic.Dictionary<string,object>;

namespace ShinyPilot.Gen7 {
    internal sealed partial class Options7 {
        // Editing a live page never changes another title or the imported settings.
        internal string ExportSource;
        internal Options7 ForGame(){
            var copy=new Options7(Game){Task=Task,siteKey=siteKey,areas=areas,species=species};
            foreach(var pair in input)copy.input[pair.Key]=pair.Value;
            copy.Import(Save,SaveName);
            copy.ExportSource=ExportSource;
            copy.input["extra"]="0";
            copy.input["attempts"]="50";
            copy.input["stride"]=Task==1?"32":input["method"]=="ride"?"66":"34";
            copy.input["direction"]=Task==1?"2":"0";
            copy.input["trigger"]=ButtonSite?"a":"move";
            return copy;
        }
        static bool StarterLabelJp(VideoFrame frame,string name){
            // The closest two name signatures are 51 units apart. Reject partial text.
            return Label(frame,190,name+"AAAASXOGQQMLQMDAJC",16)||
                   Label(frame,190,name+"AAABMVOHQQMLQMDAJC",16);
        }
        internal static int IntroName29(VideoFrame frame,int version,int language) {
            if(version<2||version>3||!Pilot7.Receipt(frame))return 0;
            int red=0;
            for(int y=206;y<225;y++)for(int x=333;x<355;x++){
                var p=frame.GetPixel(x,y);
                if(p.R>185&&p.G<95&&p.B<95)red++;
            }
            if(red<9)return 0;
            int id=0;
            if(language==1){
                // Kana and kanji use different glyphs for the second part of the message.
                if(StarterLabelJp(frame,"F[MEJJPARIPCEEDQKIC"))id=722;
                if(StarterLabelJp(frame,"EIICFNJAYIKCEEDQKIC"))id=id==0?725:-1;
                if(StarterLabelJp(frame,"GNNDKLJBIOMHKGOQKIC"))id=id==0?728:-1;
            }else if(language==2){
                if(Label(frame,190,@"MMKKMJEMOLIMJKPJMOQMNPK\PQFL"))id=722;
                if(Label(frame,190,@"MMKKMJEMOLIMJKPJARVQNKPPLL"))id=id==0?725:-1;
                if(Label(frame,190,@"MMKKMJEMOLIMJKPJLWMMYOXOZUMIL"))id=id==0?728:-1;
            }else if(language==9){
                if(Label(frame,190,@"JLSIPVOHIWUFKUFHVJESVTABK"))id=722;
                if(Label(frame,190,@"JLSIPVOHIWUHHGHSQ[FOW^ABK"))id=id==0?725:-1;
                if(Label(frame,190,@"JLSIPVOHIWUNMPLPNQHKUXKUTRACJ"))id=id==0?728:-1;
            }
            return id>0?id:0;
        }

        internal int StarterId {get{return Task==1&&Source.Starter?Source.Id:0;}}
        internal int StarterPoint;
        internal Blink7 StarterModel;
        internal const string StarterHelp="在 1 号道路选好伙伴。等主角举起它，黑色领取框出现红箭头，别按 A，按 F8 读取。";
        internal static void CheckStarter(int id,Save7 player,VideoFrame frame){
            if(id==0||player==null||player.Count!=0)throw new InvalidOperationException("领取初始伙伴前队伍应为空，请检查存档和剧情进度。");
            if(player.Language!=1&&player.Language!=2&&player.Language!=9)throw new InvalidOperationException("初始伙伴自动领取目前支持简中、英文和日文。");
            int actual=IntroName29(frame,player.Version,player.Language);
            if(actual==0)throw new InvalidOperationException(StarterHelp);
            if(actual!=id)throw new InvalidOperationException("画面中是"+DB.Name(actual)+"，请选对应伙伴再读取。未按 A。");
        }
        internal string PointInfo;
        static string EggReading(Save7 s){
            uint[] a=s.EggSeed;
            if(a==null||a.Length!=4||((a[0]&0x7fffffff)|a[1]|a[2]|a[3])==0)return "";
            return Egg7.FormatSeed(a);
        }
        internal static string Reading(Save7 p,string seed,int advances,bool live){
            string egg=EggReading(p);
            if(egg.Length==32)egg=string.Join(" ",Enumerable.Range(0,4).Select(i=>egg.Substring(i*8,8)));
            else egg="尚未初始化";
            string main=p.Version<2?"暂不支持现场读取":!live?"进入游戏后按 F8 读取":advances<0?"已取得当前状态，初始值未核实":seed;
            return DB.Titles[p.Version]+"  ·  "+p.OT+(live?"  ·  游戏现场":"  ·  导入进度")+
                "\r\n主种子  "+main+(live&&advances>=0?"    累计推进 +"+advances:"")+
                "\r\n蛋种子  "+egg+
                "\r\n显示 ID  "+p.DisplayId.ToString("D6")+"    TSV  "+p.TSV.ToString("D4")+
                "\r\n表 ID  "+p.TID+"    里 ID  "+p.SID+
                (live?"\r\n现场查询从本次读取位置 +0 开始。":"");
        }
        internal void ReadPointInfo(Save7 p,string seed,int advances){
            UsePlayer(p);
            input["eggSeed"]=EggReading(p);
            PointInfo=Reading(p,seed,advances,true);
        }
        internal void ClearReading(){
            StarterModel=null;StarterPoint=0;
            WildRate=-1;WildTrialNote=null;
            PointInfo=null;input["eggSeed"]="";
            if(positionIsLive)RefreshLocation(null,false);
            giftPointId=0;giftParty=0;giftPrompt=false;SpecialPoint29=null;
        }
        internal void UsePlayer(Save7 p){
            if(p==null||p.Version!=Game||Save==null||Save.Id!=p.Id||Save.OT!=p.OT)
                throw new InvalidOperationException("未能核对当前训练家与导入进度。");
            input["tid"]=p.TID.ToString();
            input["sid"]=p.SID.ToString();
            input["charm"]=p.Charm?"1":"0";
            input["trainerName"]=p.OT;
            if(p.Parents!=null&&p.Parents.Length==2&&p.Parents[0]!=null&&p.Parents[1]!=null){
                try{nursery=Egg7.FromSave(p);EggError=null;}catch(Exception ex){nursery=null;EggError=ex.Message;}
            }
        }
        internal string QueryBlock {
            get{
                if(StarterPoint!=0&&(StarterId!=StarterPoint||StarterModel==null))return "初始伙伴已切换，请重新读取。";
                if(Task==3)return "已载入游戏进度，刷号请先关闭当前游戏，再开始新游戏。";
                if(Sos)return "首次闯入需要战斗现场校准，暂不提供主种子预测。";
                return Block;
            }
        }
        // This gate covers only the four ordinary USUM gifts. A source
        // category, an earlier choice box, or a selected row is not proof
        // that a receipt can be advanced.
        int giftPointId,giftParty;
        bool giftPrompt;
        internal bool DeskGift {
            get {
                if(Task!=1||Game<2||Game>3)return false;
                var s=Source;
                return s.Gift&&!s.Starter&&!s.Locked&&s.Group=="赠送"&&
                    (s.Id==803||s.Id==772||s.Id==137||s.Id==142);
            }
        }
        internal int GiftId {get{return DeskGift?Source.Id:0;}}
        internal static bool ReceiptScreen(VideoFrame frame){
            if(frame==null||frame.Width!=400||frame.Height!=480||
                !FieldHunt7.GiftPrompt(frame)||FieldHunt7.AtBattle(frame))return false;
            // The preceding Big Malasada and bag messages share the same black
            // panel and red arrow. Their item/pocket names are printed in cyan.
            int cyan=0;
            for(int y=188;y<228;y++)for(int x=47;x<333;x++){
                var p=frame.GetPixel(x,y);
                if(p.R<125&&p.G>125&&p.B>175&&++cyan>=24)return false;
            }
            return true;
        }
        // Four-pixel column sums of light text. These are measured from
        // in-game receipt frames, not the surrounding scenery, trainer name,
        // lower screen, or animated arrow. A nearby black box alone is unsafe.
        static bool Label(VideoFrame frame,int y0,string profile,int tolerance=32){
            int error=0;
            for(int i=0;i<52;i++){
                int ink=0;
                for(int y=y0;y<y0+17;y++)for(int x=48+i*4;x<52+i*4;x++){
                    var p=frame.GetPixel(x,y);
                    if(p.R>180&&p.G>180&&p.B>180)ink++;
                }
                error+=Math.Abs(ink-(i<profile.Length?profile[i]-65:0));
                if(error>tolerance)return false;
            }
            return true;
        }
        internal static int ReadReceipt(VideoFrame frame,int language){
            if(!ReceiptScreen(frame))return 0;
            // Japanese trainer names occupy line 1. Match the complete gift receipt on line 2.
            if(language==1&&Label(frame,208,"KFOEJHMBGJEEPGHE[TDAAABXSPEQMLCJNERNLBBK"))return 803;
            if(language==1){
                if(Label(frame,208,@"JRJIPFRAIISCLIGEYTDAAABWRPEPMLCJNERNLBBK",16))return 137;
                if(Label(frame,208,@"EJPCJRIBOROCTWHAAAASRUAQMOBHMILQMDAJC",16))return 142;
                if(Label(frame,208,@"FPQFFOEBHLLAADAFPSBNMHDRWLAAAAHYSGNMQBFMLFTMGAFG",16))return 772;
            }
            if(language==2){
                if(Label(frame,190,"NOMMNLHFPNMNPUNMPPOMXQOOUYOOVUPL"))return 803;
                if(Label(frame,190,"MMKKMJHEPNMMPUMMPNKLE]PJYNPNAPLSI^WL"))return 772;
                if(Label(frame,190,"NOLKMJHEPNMMPUMMPNKLXNMMKKPNRMRGS"))return 137;
                if(Label(frame,190,"MMKKMJHEPNMMPUMMPNKLHXLPNGMNKUQMHRPJWL"))return 142;
            }
            if(language==9){
                if(Label(frame,208,@"OX\IZRMNDPEJX\RPLQBJRKABK"))return 803;
                if(Label(frame,208,@"OV\IWQMMCNEO[_MDNOFAEAGPNOACJ"))return 772;
                if(Label(frame,208,@"OV\IWQMMCNEEUPGMONKSVRABK"))return 137;
                if(Label(frame,208,@"OV\IWQMMCNEMFJINNIIYTXHQQOACJ"))return 142;
            }
            return -1;
        }
        int receiptId;
        internal void ReadGiftPoint(Save7 live,int id){
            receiptId=id;
            giftPointId=GiftId;giftParty=live.Count;giftPrompt=id==GiftId;
        }
        internal string GiftBlock(){
            if(!DeskGift)return null;
            string name=DB.Name(Source.Id);
            if(giftPointId!=0&&giftParty>=6)return "队伍已满。请先留一个空位，再回到"+name+"的领取黑框重新读取。";
            if(giftPointId!=0&&giftPointId!=Source.Id)return "赠送对象已更换，请在"+name+"的领取黑框处重新读取。";
            if(giftPointId!=0&&receiptId<0&&Source.Id==803)return "未认出毒贝比的领取文字。请停在简中、英文或日文的领取黑框，等红箭头出现再按 F8。未按 A。";
            if(giftPointId!=0&&receiptId<0)return "未认出简中、英文或日文领取文字，请确认黑框内是"+name+"，当前仅可查询，未按键。";
            if(giftPointId!=0&&receiptId>0&&receiptId!=Source.Id)return "画面是"+DB.Name(receiptId)+"，当前选择了"+name+"。请切换到正确赠送对象并重新读取，未按键。";
            if(!giftPrompt||giftPointId==0||giftParty<1){
                string step=Source.Id==803?"先选「我知道了」（わかりました）。":Source.Id==772?"先过完大马拉萨达和放入背包的提示。":"先确认接受"+name+"。";
                return (giftPointId!=0?"未识别到领取黑框。":"")+step+"等"+name+"的黑色领取框右下角出现红箭头，别再按确定，点「读取当前位置」。队伍留一格。";
            }
            return null;
        }
        internal string RunBlock {
            get{
                if(QueryBlock!=null)return QueryBlock;
                if(Task==0&&(input["method"]=="fish"||input["method"]=="bubble")){
                    if(Game<2||Game>3)return "原版太阳/月亮的钓鱼现场自动化暂未开放。";
                }
                if(Task==1){
                    if(Source.Starter)return StarterPoint==Source.Id&&StarterModel!=null?null:StarterHelp;
                    if(DeskGift)return null;
                    if(SpecialSource29!=null)return Save==null||Point29.Approved29(Source,Game,Save.Language)?null:"此版本和语言的定点未通过实测，暂只支持查询。";
                    if(Source.Gift||Source.Berry)return "此场景需要确认领取或事件对话，暂未接入统一工作台。";
                    if(Source.Id==805||Source.Id==806)return "波尼树林的异兽事件需要单独选择触发方式。";
                }
                return null;
            }
        }
        internal IEnumerable<Bag> GameFields(bool ready){
            foreach(var item in Fields(ready)){
                string id=(string)item["key"];
                if(id=="extra")continue;
                if(id=="place"&&(placeLabel=="手选地点"||speciesReset)){
                    string caption=areas.Length==0?"":areas[int.Parse(input["place"])].Place;
                    item["confirmArea7"]=(placeLabel=="手选地点"?"未能唯一确定当前分区。":"")+
                        (speciesReset?"原选种类已清除，当前种类为不限。":"")+"请确认在「"+caption+"」按当前条件开始。";
                }
                if(id=="eggSeed"&&(PointInfo==null||input["eggSeed"]==""))continue;
                if(id=="tid"||id=="sid"||id=="charm"||Task>=2)item["enabled"]=false;
                yield return item;
            }
            if(RunBlock!=null)yield break;
            if(Task==1&&!FixedScreen29)yield return Field("trigger","触发方式","choice",ready&&Source.Id!=797,0,
                new[]{"移动触发","按 A 互动"},new[]{"move","a"});
            bool staticMove=Task==1&&!FixedScreen29&&input["trigger"]=="move";
            if(staticMove){
                yield return Field("direction","起步方向","choice",ready,0,
                    new[]{"向左","向右","向上","向下"},new[]{"0","1","2","3"});
                yield return Field("stride","单程帧数","number",ready,3);
            }
        }
        internal bool GameEdit(string key,string value){
            if(string.IsNullOrEmpty(key)||value==null)return false;
            bool changed=false;
            if(key=="task")changed=Edit(key,value);
            else{
                var field=GameFields(true).FirstOrDefault(x=>(string)x["key"]==key);
                if(field==null||!(bool)field["enabled"]||(string)field["value"]==value)return false;
                if(key=="trigger"||key=="direction"||key=="attempts"||key=="stride"){
                    if(field.ContainsKey("max")&&(value.Length>(int)field["max"]||value.Any(c=>c<'0'||c>'9')))return false;
                    if(field.ContainsKey("values")&&!((string[])field["values"]).Contains(value))return false;
                    input[key]=value;
                    // Timing controls don't change the predicted monster or selection.
                    Status="已调整执行设置。";
                    return true;
                }
                changed=Edit(key,value);
            }
            if(!changed)return false;
            if(StarterPoint!=0&&(key=="task"||key=="species"))StarterModel=null;
            if(giftPointId!=0&&(key=="task"||key=="species"))giftPrompt=false;
            if(SpecialPoint29!=null&&(key=="task"||key=="species"))SpecialPoint29.Invalidate();
            if(key=="task"||key=="method"||(Task==1&&key=="species")){
                input["direction"]=Task==1?"2":"0";
                input["stride"]=Task==1?"32":input["method"]=="ride"?"66":"34";
            }
            if(Task==1&&(key=="task"||key=="species"))input["trigger"]=ButtonSite?"a":"move";
            Status=QueryBlock??"条件已更新，可在当前位置重新查询。";
            return true;
        }
        internal Search7 FromPoint(MainRng point){
            if(QueryBlock!=null)throw new InvalidOperationException(QueryBlock);
            if(point==null)throw new InvalidOperationException("请先读取游戏现场。");
            var q=Query(point);
            if(Task==0){
                q.WalkMode=input["method"]=="walk"?1:input["method"]=="ride"?2:0;
            }
            if(StarterId!=0&&StarterModel!=null){
                if(q.High>1000000)throw new InvalidOperationException("初始伙伴的校准范围上限为 1000000。");
                q.Model=StarterModel;
            }
            return q;
        }
        Way7 Mode {
            get{
                if(Task==2)return Way7.Nursery;
                if(Task==1)return Source.Gift?Way7.Gift:Way7.Static;
                switch(input["method"]){
                    case "walk":return Way7.Walk;
                    case "ride":return Way7.Ride;
                    case "honey":return Way7.Honey;
                    case "fish":return Way7.Rod;
                    case "bubble":return Way7.Bubbles;
                    default:throw new InvalidOperationException("请选择已验证的遭遇方式。");
                }
            }
        }
        internal string PositionHint(){
            if(RunBlock!=null)return RunBlock;
            if(StarterId!=0)return StarterHelp;
            if(DeskGift)return GiftBlock()??("确认黑框中是"+DB.Name(Source.Id)+"，停在红箭头处。可选一行或按范围刷取，命中后请完成入队再保存。");
            if(SpecialSource29!=null)return SpecialBlock29()??SpecialPoint29.Message(Source);
            if(Task==1&&Source.Id==797)return "从铁火辉夜的事件圈外向前走到边缘，面朝目标停稳，先不要按 A。";
            return new Encounter7{Area=Task==0?areas[int.Parse(input["place"])]:null,
                 Site=Task==1?Source:null,Way=Mode,AButton=input["trigger"]=="a"}.Prompt;
        }
        internal string ExecutionBlock(Hit chosen){
            string block=RunBlock;
            if(block==null&&giftPointId!=0&&!DeskGift)return "已切换目标，请在新位置重新读取。";
            if(block==null)block=SpecialBlock29();
            if(block==null&&DeskGift)block=GiftBlock();
            if(block==null&&chosen!=null&&SpecialSource29!=null&&chosen.Id!=Source.Id)return "定点已更换，请重新读取并查询。";
            if(block==null&&chosen!=null&&DeskGift&&chosen.Id!=Source.Id)return "赠送对象已更换，请重新读取并查询。";
            if(block==null&&chosen!=null&&Task==0&&(input["method"]=="walk"||input["method"]=="ride")){
                if(chosen.Main!=null&&chosen.Main.PIDIndex<96)
                    return "所选目标推进过近（PID +"+chosen.Main.PIDIndex+" < 起步余量 96），无法从当前读点直接走到。请选择更靠后的目标。";
                if(input["method"]=="walk"&&chosen.WalkRoll>15)
                    return "所选目标 +"+chosen.Frame+" 的走路遇敌判定值为 "+chosen.WalkRoll+"（超过草丛常规上限 15），普通走路极难触发。请选标注「推荐/可试」的行，或改用甜甜蜜。";
                if(input["method"]=="ride"&&chosen.WalkRoll>0)
                    return "所选目标 +"+chosen.Frame+" 的水上遇敌判定值为 "+chosen.WalkRoll+"（水上骑乘常规仅 0 触发）。请选标注「推荐(0)」的行，或改用甜甜蜜。";
            }
            return block;
        }
        internal Encounter7 Request(MainRng point,Hit chosen){
            string block=ExecutionBlock(chosen);
            if(block!=null)throw new InvalidOperationException(block);
            if(chosen==null)throw new InvalidOperationException("请先在预测表中选中目标行，再点击「刷选中目标」。");
            var q=FromPoint(point);
            if(Task==2){
                if(chosen.Egg==null||chosen.Frame<q.Low||chosen.Frame>q.High)
                    throw new InvalidOperationException("请选择本次读取后的目标蛋行。");
                return new Encounter7{
                    Way=Way7.Nursery,Filter=q.Filter,Low=chosen.Frame,High=chosen.Frame,
                    Tries=50,OnlyShiny=OnlyShiny,SelectedOrigin=true,
                    TargetEgg=chosen.Egg,NurseryModel=q.Eggs
                };
            }
            var r=new Encounter7{Way=Mode,Site=q.Site,Area=q.Area,Species=q.WildId,Filter=q.Filter,
                Sync=q.Plan.SyncNature,Low=q.Low,High=q.High,Tries=50,OnlyShiny=OnlyShiny,InitialRate=WildRate,
                ReturnGiftMiss=DeskGift||SpecialSource29!=null&&Source.Gift,AButton=Task==1&&!FixedScreen29&&input["trigger"]=="a"};
            if(SpecialSource29!=null&&r.Grove)r.GroveHoney=true;
            if(r.Moving||r.Way==Way7.Static&&!r.AButton&&!r.Berry&&!r.GroveHoney){
                r.Stride=Number("stride","单程帧数",150,-2);
                if(r.Stride<8)r.Stride=34;
                r.Direction=Task==0?0:Number("direction","起步方向",3,-2);
            }
            if(chosen!=null){
                if((OnlyShiny&&!chosen.Shiny)||chosen.Main==null||chosen.Frame<q.Low||chosen.Frame>q.High)
                    throw new InvalidOperationException(OnlyShiny?"请选择本次读取后的闪光行。":"请选择本次读取后的目标行。");
                r.Low=r.High=chosen.Frame;
                r.SelectedOrigin=true;
                if(r.Way==Way7.Static&&!r.Grove&&!r.Berry)r.LockStation(chosen.Id,chosen.Main);
                if(q.Area!=null)r.Species=chosen.Id;
            }
            return r;
        }
    }
    internal sealed partial class Options7 {
        // These events do not take the ordinary movement path. A point is
        // associated with a source (including Pikachu variant), not just a dex id.
        internal Site SpecialSource29 {
            get{
                if(Task!=1||Game<2||Game>3)return null;
                var s=Source;
                if(s==null||s.Locked||s.Starter)return null;
                if(s.Gift&&(s.SurfGift||s.Partner||s.Group=="化石复活"&&Point29.Fossil(s.Id)))return s;
                if(!s.Gift&&(s.Berry||s.Group=="波尼树林 · 异兽"&&s.Id==(Game==2?806:805)))return s;
                return null;
            }
        }
        internal bool FixedScreen29 {get{return StarterId!=0||DeskGift||SpecialSource29!=null;}}
        internal Point29 SpecialPoint29;
        internal string SpecialBlock29(){
            var s=SpecialSource29;
            if(SpecialPoint29!=null&&(s==null||SiteKey(s)!=SpecialPoint29.Key))
                return "已切换来源，请在新的停手位置重新读取。";
            if(s==null)return null;
            if(SpecialPoint29==null)return Point29.Hint(s);
            return SpecialPoint29.Reason;
        }
        internal sealed class Point29 {
            internal readonly string Key;
            internal string Reason {get;private set;}
            internal void Invalidate(){Reason="已变更来源，请回到对应停手画面重新读取。";}
            readonly int version,language;
            readonly uint owner;
            readonly bool charm;
            readonly uint[] team;
            readonly uint place;
            readonly float x,y,z;
            static readonly int[] fossils={138,140,345,347,408,410,564,566,696,698};
            internal static bool Fossil(int id){return Array.IndexOf(fossils,id)>=0;}
            internal static string Hint(Site s){
                if(s.Berry)return "在波尼原野海边的树果堆下方调查，等到有宝可梦跳出的黑框出现红箭头，再读取。只捡到树果时请停手。";
                if(!s.Gift)return "波尼树林异兽剧情中，在站位图的草丛打开 X 菜单第一页。甜甜蜜放在道具第一格，选中过再退出背包。";
                string where=s.Partner?"皮卡丘山谷的配送员前":s.SurfGift?"冲浪协会室内":"化石复活所";
                return where+"，停在已收到"+DB.Name(s.Id)+"的黑框红箭头处，先别按确定。队伍留一格，再读取当前位置。";
            }
            internal string Message(Site s){
                if(Reason!=null)return Reason;
                string detail=s.Partner?"皮卡丘山谷 · 搭档帽":s.SurfGift?"冲浪协会 · 冲浪皮卡丘":s.Berry?"波尼原野 · 好胜蟹":s.Gift?"化石复活 · "+DB.Name(s.Id):"波尼树林 · "+DB.Name(s.Id);
                return "已读取"+detail+"。"+(!s.Berry&&!s.Gift?"这里也可能遇到普通野生宝可梦，遇到其他闪光会保留。":"")+"可查询选行，或按范围刷取。";
            }
            static uint U(byte[] b,int p){return BitConverter.ToUInt32(b,p);}
            static bool Flag(byte[] b,int start,int k){return (b[start+(k>>3)]&(1<<(k&7)))!=0;}
            static bool Near(float a,float b,float tolerance){return Math.Abs(a-b)<=tolerance;}
            static bool SamePosition(byte[] b,int first,int second){
                for(int d=0;d<12;d+=4)if(!Near(BitConverter.ToSingle(b,first+d),BitConverter.ToSingle(b,second+d),0.25f))return false;
                return true;
            }
            static bool FirstHoney(byte[] b,int origin){
                uint word=U(b,origin-0xc0db4-0xee4);
                int count=(int)((word>>10)&1023);
                return (word&1023)==94&&count>0&&count<=999;
            }
            static uint AreaCode(Site s){
                if(s.Berry)return 0x010800c5;
                if(!s.Gift)return 0x010b00c5;
                return s.Partner?0x009d006eu:s.SurfGift?0x009c006du:0x00940065u;
            }
            // Derived from field snapshots on both Ultra versions. The last
            // in-game save position is stale after an area transition. Require
            // two stable area/subarea fields, a separate area index and three
            // matching actor vectors. The old transition object moves between
            // game languages and boots, so it cannot be a fixed-address gate.
            internal Point29(Site site,Save7 p,MainRng r,byte[] b,VideoFrame frame){
                Key=SiteKey(site);
                Reason="暂未核实当前地图和角色，已保留现场。"+Hint(site);
                if(p==null||p.Version<2||p.Version>3||p.Count<1||p.Count>6||r==null||!r.Ultra||b==null||frame==null||
                   frame.Width!=400||frame.Height!=480||r.Offset<0x2d2e050||r.Offset>b.Length-0xedaadc)return;
                version=p.Version;language=p.Language;owner=p.Id;charm=p.Charm;
                team=p.Party.SelectMany(m=>new[]{m.PID,m.EC}).ToArray();
                if(site.Gift&&p.Count==6){Reason="队伍已满。请留一个空位，再回到领取黑框重新读取。";return;}
                if(site.Partner&&p.TSV==1009){Reason="当前训练家 TSV 与小智相同，搭档帽皮卡丘无法出闪。";return;}
                if(!Approved29(site,version,language)){Reason="此版本和语言的停手画面还没有通过实测。可查询，未发送按键。";return;}
                int o=r.Offset,actor=o-0x2d2e024,second=o-0x2d2daf8,live=o+0xe9a17c;
                if(U(b,actor-8)!=0x7b23a8||U(b,actor-4)!=0x7b2388||U(b,actor+12)!=0x7b23b8||
                   U(b,second+12)!=0x5544||U(b,second+16)!=0x2c||
                   !SamePosition(b,actor,second)||!SamePosition(b,actor,live+4))return;
                place=U(b,live);
                if(place!=U(b,o+0xe94bf4)||(place&65535)!=U(b,o+0xedaad8))return;
                if(place!=AreaCode(site)){
                    Reason=site.Id==25?"皮卡丘的领取地点与所选来源不符。请区分山谷搭档帽和室内冲浪奖励。"+Hint(site):
                        "实际区域与所选来源不符。"+Hint(site);
                    return;
                }
                x=BitConverter.ToSingle(b,actor);y=BitConverter.ToSingle(b,actor+4);z=BitConverter.ToSingle(b,actor+8);
                if(FieldHunt7.AtBattle(frame)){Reason="已在战斗中，未发送按键。请先核对对手。";return;}
                if(site.Gift||site.Berry){
                    if(site.Berry&&!(Near(x,15893.62f,80)&&Near(y,-1031.1f,12)&&Near(z,11282.63f,80))){
                        Reason="暂只核实了波尼原野海边这棵树的好胜蟹。"+Hint(site);return;
                    }
                    if(!ReceiptScreen(frame)){Reason="未认出黑框红箭头。"+Hint(site);return;}
                    int read=ReadLabel(frame,language,site.Berry);
                    if(read!=site.Id){
                        Reason=(read==0?"未核实这句提示。":"画面是"+DB.Name(read)+"，选择的是"+DB.Name(site.Id)+"。")+"未发送按键。"+Hint(site);return;
                    }
                }else{
                    if(site.Id!=(version==2?806:805)||!(Near(x,26974,120)&&Near(y,-1196,16)&&Near(z,15913,120))){
                        Reason="请核对版本并回到已实测的草丛。"+Hint(site);return;
                    }
                    int flags=o-0xc0ce8+0x620+0x7d0;
                    if(!Flag(b,flags,4371)||Flag(b,flags,4370)!=(version==3)){
                        Reason="异兽事件进度与实测起点不符，未使用道具。请先核对波尼树林的剧情。";return;
                    }
                    if(!FieldHunt7.FieldMenu(frame)){Reason="未识别到 X 菜单第一页。"+Hint(site);return;}
                    if(!FirstHoney(b,o)){Reason="道具口袋第一格没有可用的甜甜蜜。请先整理，再读取。";return;}
                }
                Reason=null;
            }
            internal void Recheck(Encounter7 request,Save7 player,MainRng r,byte[] raw,VideoFrame frame){
                if(Reason!=null||request==null||request.Site==null||SiteKey(request.Site)!=Key||
                   request.Site.Gift!=request.Gift||request.Site.Berry!=request.Berry||request.Grove!=request.GroveHoney)
                    throw new InvalidOperationException("定点来源或触发方式已变动，请重新读取。");
                var again=new Point29(request.Site,player,r,raw,frame);
                if(again.Reason!=null)throw new InvalidOperationException(again.Reason);
                if(again.language!=language||again.version!=version||again.owner!=owner||again.charm!=charm||again.place!=place||
                   !Near(again.x,x,0.25f)||!Near(again.y,y,0.25f)||!Near(again.z,z,0.25f)||!again.team.SequenceEqual(team))
                    throw new InvalidOperationException("现场、语言或队伍已变动，未发送按键。请重新读取。");
                if(request.Berry)request.PoniBerry=true;
            }
            // Text signatures are generated only from the listed, unmodified
            // in-game receipts. Every candidate must be distinct within tolerance.
            static int Distance(VideoFrame frame,int top,int width,string expected){
                int error=0;
                for(int i=0;i<width;i++){
                    int ink=0;
                    for(int y=top;y<top+17;y++)for(int x=48+4*i;x<52+4*i;x++){
                        var c=frame.GetPixel(x,y);
                        if(c.R>180&&c.G>180&&c.B>180)ink++;
                    }
                    error+=Math.Abs(ink-(i<expected.Length?expected[i]-65:0));
                    if(error>32)break;
                }
                return error;
            }
            internal static bool Approved29(Site s,int version,int language){
                if(version<2||version>3||s==null)return false;
                if(language==2&&version==2)return new[]{"138","140","25:cap","25:surf","345","347","408","410","564","566","696","698","739","806"}.Contains(SiteKey(s));
                if(language==2&&version==3)return new[]{"138","140","25:cap","25:surf","345","347","408","410","564","566","696","698","739","805"}.Contains(SiteKey(s));
                if(language!=9)return false;
                if(version==2)return new[]{"138","140","25:cap","25:surf","345","347","408","410","564","566","696","698","739","806"}.Contains(SiteKey(s));
                if(version==3)return new[]{"138","140","25:cap","25:surf","345","347","408","410","564","566","696","698","739","805"}.Contains(SiteKey(s));
                return false;
            }
            static int ReadLabel(VideoFrame frame,int language,bool berry){
                int match=0;
                if(language==2){
                    if(berry&&Distance(frame,190,69,@"]EONPNHPEJPKRKODJQA[OKK^KSPMKMRGHMKPNPLTUNPOKIMMKARMKMMA[OPQELUPLOD")<=32&&Distance(frame,208,69,@"RRGQKLUQBWMMRRROPNKLIMKLRAMNRAMJMOIS")<=32)return 739;
                    if(!berry&&Distance(frame,190,52,@"MMKKMJHEPNMMPUMMPNKLXNYYKRMMOLINL")<=24){if(match!=0)return 0;match=25;}
                    if(!berry&&Distance(frame,190,52,@"MMKKMJEMTNMKTVMKPMMPFOSMMOTMLPJRMML")<=24){if(match!=0)return 0;match=138;}
                    if(!berry&&Distance(frame,190,52,@"MMKKMJEMTNMKTVMKPMMPMOGRUKMITJMP")<=24){if(match!=0)return 0;match=140;}
                    if(!berry&&Distance(frame,190,52,@"MMKKMJEMTNMKTVMKPMMPDVMNNMNMWFOIL")<=24){if(match!=0)return 0;match=347;}
                    if(!berry&&Distance(frame,190,52,@"MMKKMJEMTNMKTVMKPMMPFQJLMNNTTKTMJKL")<=24){if(match!=0)return 0;match=408;}
                    if(!berry&&Distance(frame,190,52,@"MMKKMJEMTNMKTVMKPMMPFQQLUMMZMTMPLL")<=24){if(match!=0)return 0;match=410;}
                    if(!berry&&Distance(frame,190,52,@"MMKKMJEMTNMKTVMKPMMPC]WKNJMMNNRRIL")<=24){if(match!=0)return 0;match=564;}
                    if(!berry&&Distance(frame,190,52,@"MMKKMJEMTNMKTVMKPMMPDVMLMHNJPSGS")<=24){if(match!=0)return 0;match=566;}
                    if(!berry&&Distance(frame,190,52,@"MMKKMJEMTNMKTVMKPMMPC]LPKJNMKRL")<=24){if(match!=0)return 0;match=696;}
                    if(!berry&&Distance(frame,190,52,@"MMKKMJEMTNMKTVMKPMMPDVMNNQQKLLMNL")<=24){if(match!=0)return 0;match=698;}
                    if(!berry&&Distance(frame,190,52,@"MMKKMJEMTNMKTVMKPMMPAPVWPOPYOO")<=24){if(match!=0)return 0;match=345;}
                }
                if(language==9){
                    if(!berry&&Distance(frame,208,52,@"MPSHQY]CCNEQ]UMKVNCRMSCTROACJ")<=9){if(match!=0)return 0;match=345;}
                    if(!berry&&Distance(frame,208,52,@"MPSHQY]CCNEFNJFJOJANQXIMVQACJ")<=9){if(match!=0)return 0;match=347;}
                    if(!berry&&Distance(frame,208,52,@"MPSHQY]CCNEIMOEJWSDJVPDBK")<=9){if(match!=0)return 0;match=408;}
                    if(!berry&&Distance(frame,208,52,@"MPSHQY]CCNEHSUQIWMKJVPDBK")<=9){if(match!=0)return 0;match=410;}
                    if(!berry&&Distance(frame,208,52,@"MPSHQY]CCNELYWNNNIISVRABK")<=9){if(match!=0)return 0;match=138;}
                    if(!berry&&Distance(frame,208,52,@"MPSHQY]CCNEMFJINNIIRXWCBK")<=9){if(match!=0)return 0;match=140;}
                    if(!berry&&Distance(frame,208,52,@"MPSHQY]CCNEFRUMJWSDKUXCRVSACJ")<=9){if(match!=0)return 0;match=564;}
                    if(!berry&&Distance(frame,208,52,@"MPSHQY]CCNELLUKQSNNINFBQSMACJ")<=9){if(match!=0)return 0;match=566;}
                    if(!berry&&Distance(frame,208,52,@"MPSHQY]CCNEHSTGLTRDXW\DQQOACJ")<=9){if(match!=0)return 0;match=696;}
                    if(!berry&&Distance(frame,208,52,@"MPSHQY]CCNEIKKLMTUDJVPDBK")<=9){if(match!=0)return 0;match=698;}
                    if(!berry&&Distance(frame,208,52,@"OV\IWQMMCNENQSKESMDJJOCBK")<=9){if(match!=0)return 0;match=25;}
                    if(berry&&Distance(frame,190,69,@"OQTFZPPHWSVJR[OTQPMMXQEPQQIWSJSGQCBKICONTFQZJAFG")<=32&&Distance(frame,208,69,@"")<=32)return 739;
                }
                return match;
            }
        }
    }
    internal sealed partial class Results7 {
        internal Hit Chosen {get{return selected>=0&&selected<rows.Length?rows[selected]:null;}}
    }
}
