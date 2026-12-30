using System;
using System.IO;
using System.Linq;

namespace ShinyPilot.Gen7 {
    public static partial class Workbench7 {
        sealed partial class Session {
            // Only US/UM. The live read owns no emulator buffer after the
            // current call. A ticket is good for one paused command menu.
            sealed class Ball7 {
                internal readonly int Id;
                internal readonly string Name;
                internal readonly uint Mark;
                internal Ball7(int id,string name,uint mark){Id=id;Name=name;Mark=mark;}
            }
            // Icon fingerprints, independent of text, bag order and last-used ball.
            static readonly Ball7[] BallList={
                new Ball7(4,"精灵球",0x47186B8D),new Ball7(3,"超级球",0xCA940DC7),
                new Ball7(2,"高级球",0x1F532746),new Ball7(6,"捕网球",0xA6773833),
                new Ball7(7,"潜水球",0x6588B41E),new Ball7(8,"巢穴球",0x79C3E5F6),
                new Ball7(9,"重复球",0x73FDC3D5),new Ball7(10,"计时球",0xB301E33F),
                new Ball7(11,"豪华球",0x3134BB49),new Ball7(12,"纪念球",0x33876545),
                new Ball7(13,"黑暗球",0x1C991CC7),new Ball7(14,"治愈球",0x470815ED),
                new Ball7(15,"先机球",0x2C4499DF),new Ball7(492,"速度球",0xC624C0E8),
                new Ball7(493,"等级球",0x3DE0CF5F),new Ball7(494,"诱饵球",0xF5B8C0E2),
                new Ball7(495,"沉重球",0x93ACFF83),new Ball7(496,"甜蜜球",0x0F170F89),
                new Ball7(497,"友友球",0x2D1CADF7),new Ball7(498,"月亮球",0x5EFD97AD),
                new Ball7(851,"究极球",0x85CD24E2),new Ball7(1,"大师球",0x39390DCA)
            };
            sealed class ThrowMenu {
                internal readonly string Key=Guid.NewGuid().ToString("N");
                internal Mon7 Foe;
                internal long Ticks;
                internal int[] Counts;
                internal int[] Available;
                internal bool SameTarget(Mon7 m){
                    return m!=null&&m.EC==Foe.EC&&m.PID==Foe.PID&&m.Species==Foe.Species&&
                        m.Owner==Foe.Owner&&m.Form==Foe.Form&&m.MetLevel==Foe.MetLevel&&
                        m.Gender==Foe.Gender&&m.Nature==Foe.Nature&&m.Ability==Foe.Ability&&
                        m.Language==Foe.Language&&m.IV.SequenceEqual(Foe.IV);
                }
            }
            ThrowMenu menu;
            int ballIndex=-1;
            string catchReason;
            void ForgetCatch(){menu=null;ballIndex=-1;catchReason=null;}
            bool MayChoose {
                get{return Ready&&game.Pause&&!LiveBusy&&!closing&&active&&index>=2&&Page.Task==0&&menu!=null;}
            }
            bool MayThrow {get{return MayChoose&&ballIndex>=0&&menu.Available.Contains(ballIndex);}}
            void DescribeCatch(System.Collections.Generic.Dictionary<string,object> state){
                if(Page.Task!=0||index<2)return;
                if(!MayChoose){
                    state["catchHint"]=LiveBusy?"正在操作，请等待或停止。":
                        catchReason??"手动遇敌时请在可投球的单只野生战斗菜单按 F8 读取。";
                    return;
                }
                state["catchKey"]=menu.Key;
                state["ballOptions"]=menu.Available.Select(i=>BallList[i].Name+" ×"+menu.Counts[i]).ToArray();
                state["ballValues"]=menu.Available.Select(i=>BallList[i].Id.ToString()).ToArray();
                state["ballEnabled"]=true;
                state["ballKind"]=MayThrow?BallList[ballIndex].Id.ToString():"";
                state["oneClickCatch"]=MayThrow;
                var foe=menu.Foe;
                state["catchHint"]=(foe.Shiny?"闪光":"")+DB.Name(foe.Species|(foe.Form<<11))+" · Lv."+foe.MetLevel+
                    (MayThrow?"。只投一颗"+BallList[ballIndex].Name+"，不保证捕获。":"。请选择背包中要使用的球。");
            }
            bool SelectBall(string id){
                if(!MayChoose)return false;
                bool selected=ballIndex>=0;
                ballIndex=Array.FindIndex(BallList,b=>b.Id.ToString()==id);
                if(!MayThrow){
                    ballIndex=-1;
                    if(selected&&id!="")Notify();
                    return id=="";
                }
                return true;
            }
            static int[] Inventory(byte[] raw,MainRng rng){
                // ReadPlayer has checked the item container, pocket pointers,
                // USUM layout and the identity of this session's trainer.
                var counts=new int[BallList.Length];
                int start=rng.Offset-0xc0db4-0xee4;
                for(int p=start;p<start+0x6ac;p+=4){
                    uint entry=BitConverter.ToUInt32(raw,p);
                    int id=(int)(entry&1023),quantity=(int)((entry>>10)&1023);
                    if(quantity==0||id==0)continue;
                    int i=Array.FindIndex(BallList,b=>b.Id==id);
                    if(i<0)continue;
                    if(quantity>999||counts[i]!=0)return null;
                    counts[i]=quantity;
                }
                return counts;
            }
            static bool Rgb(VideoFrame f,int x,int y,int color){
                return (f.GetPixel(x,y).ToArgb()&0xffffff)==color;
            }
            static bool CanUseBag(VideoFrame f){
                // In addition to the normal command layout require the active
                // Y shortcut. No input on menus with the ball option missing.
                return f!=null&&f.Width==400&&f.Height==480&&FieldHunt7.AtBattle(f)&&!FieldHunt7.Dark(f)&&
                    Rgb(f,66,260,0xf7931e)&&Rgb(f,70,262,0xfef1e1)&&Rgb(f,74,260,0xffffff)&&
                    Rgb(f,76,264,0xf7931e)&&Rgb(f,68,268,0xf7931e);
            }
            static int Highlight(VideoFrame f){
                if(f==null||f.Width!=400||f.Height!=480||!Rgb(f,67,271,0xde2e2e)||
                    !Rgb(f,135,294,0xffe95c)||!Rgb(f,110,455,0xe3ffff)||!Rgb(f,128,470,0x78e8ff)||
                    !Rgb(f,49,309,0xffe05c)||!Rgb(f,73,457,0xfde9d2))return -1;
                uint mark=2166136261;
                for(int y=323;y<=332;y++)for(int x=195;x<=204;x++)
                    mark=unchecked((mark^(uint)(f.GetPixel(x,y).ToArgb()&0xffffff))*16777619);
                return Array.FindIndex(BallList,b=>b.Mark==mark);
            }
            static ThrowMenu InspectBattle(Engine e,MainRng rng,byte[] raw,bool picking,out string reason){
                reason="请在单只野生战斗的可投球指令菜单按 F8 读取。";
                if(!picking&&!CanUseBag(e.Core.Frame))return null;
                Mon7 foe,ally;
                reason="无法确认单只野生对手，已禁用投球。";
                if(!Field7.FirstPair(raw,rng,e.Version,out foe,out ally)||foe==null)return null;
                if(ally!=null){reason="场上有多只对手，不能投球。";return null;}
                // Both independent second slots must be empty even if decoding
                // a damaged monster happened to return null.
                int second=rng.Offset-0x30a3c2c+0x1e4;
                if(BitConverter.ToUInt32(raw,second)!=0||BitConverter.ToUInt32(raw,second+0xba4)!=0)return null;
                int[] counts=Inventory(raw,rng);
                if(counts==null){reason="无法确认背包数量。";return null;}
                var valid=Enumerable.Range(0,counts.Length).Where(i=>counts[i]>0).ToArray();
                if(valid.Length==0){reason="背包里没有可用的球。";return null;}
                reason=null;
                return new ThrowMenu{Foe=foe,Counts=counts,Available=valid,Ticks=e.Core.Ticks};
            }
            static ThrowMenu Recheck(Engine e,bool picking){
                MainRng rng;byte[] raw;string why;
                ReadPlayer(e,out rng,out raw);
                var now=InspectBattle(e,rng,raw,picking,out why);
                if(now==null)throw new InvalidOperationException(why);
                return now;
            }
            void BallFrames(Engine e,int count,int button){
                for(int n=1;n<=count;n++){
                    if(stopCore||e.Exit||!e.Pause)throw new OperationCanceledException();
                    e.Tick(button,n==count||n%24==0);
                }
            }
            bool ThrowOne(){
                if(!MayThrow)return false;
                var ticket=menu;
                int selected=ballIndex;
                string name=BallList[selected].Name;
                bool pressed=false,spent=false;
                // Consume the ticket before posting the work. A delayed repeat
                // cannot reuse the previous battle or the previous selection.
                ForgetCatch();point=null;Page.ClearReading();Page.Result.Clear();
                Work(Operation.Catching,"正在复核野生对手和"+name+"…",e=>{
                    var current=Recheck(e,false);
                    if(ticket.Ticks!=current.Ticks||!ticket.SameTarget(current.Foe)||
                        !ticket.Counts.SequenceEqual(current.Counts))
                        throw new InvalidOperationException("战斗或背包已变化，未投球。请重新读取。");
                    BallFrames(e,8,2);BallFrames(e,106,0);
                    var seen=new bool[BallList.Length];
                    while(true){
                        int i=Highlight(e.Core.Frame);
                        if(i<0||seen[i]||ticket.Counts[i]<=0)
                            throw new InvalidOperationException("未能核实球种，未投球。请检查游戏画面。");
                        if(i==selected)break;
                        seen[i]=true;
                        BallFrames(e,6,128);BallFrames(e,28,0);
                    }
                    // Never infer the selection from an index or a button count.
                    var check=Recheck(e,true);
                    if(!ticket.SameTarget(check.Foe)||!ticket.Counts.SequenceEqual(check.Counts)||
                        Highlight(e.Core.Frame)!=selected)
                        throw new InvalidOperationException("所选球或对手已变化，未投球。");
                    if(stopCore||e.Exit)throw new OperationCanceledException();
                    BallFrames(e,1,256);
                    pressed=true;
                    BallFrames(e,5,256);BallFrames(e,202,0);
                    MainRng next;byte[] raw;
                    ReadPlayer(e,out next,out raw);
                    var after=Inventory(raw,next);
                    int[] expected=(int[])ticket.Counts.Clone();
                    expected[selected]--;
                    spent=after!=null&&after.SequenceEqual(expected);
                },error=>{
                    if(error==null)Page.Status=spent?"已使用一颗"+name+"，游戏已暂停。请点手动操作查看捕获结果。":
                        "已按下"+name+"的使用键，尚未核实扣球。请手动确认，不会重投。";
                    else if(pressed)Page.Status+=" 已发送投球操作，请手动核对结果，不会重投。";
                });
                return true;
            }
            void Progress(Engine e,string message){
                if(!PostCore(e,()=>{
                    if(!closingGame&&!stopCore&&operation!=Operation.Idle)Page.Status=message;
                }))e.Exit=true;
            }
            // The queue runs between emulator steps, even when paused. All
            // native operations and access to a game frame happen on that STA.
            void Work(Operation mode,string message,Action<Engine> work,Action<Exception> done){
                if(!Ready||LiveBusy)return;
                var e=game;
                ReleaseInput();stopCore=false;operation=mode;Page.Status=message;
                e.Queue.Enqueue(()=>{
                    Exception error=null;
                    try{
                        e.Clear();
                        if((stopCore||e.Exit)&&mode!=Operation.Exporting)throw new OperationCanceledException();
                        work(e);
                    }catch(Exception ex){error=ex;}
                    finally{e.Clear();e.Pause=true;e.Paint(e.Core.Frame);}
                    if(!PostCore(e,()=>{
                        if(closingGame)return;
                        operation=Operation.Idle;
                        if(error==null&&stopCore&&mode!=Operation.Exporting)error=new OperationCanceledException();
                        stopCore=false;
                        if(error!=null)Page.Status=error is OperationCanceledException?
                            "已停止，保留当前画面。请确认后再读取或手动操作。":"已暂停。"+error.Message;
                        done(error);
                    }))e.Exit=true;
                });
            }
            void StopGameWork(){
                if(job!=null){lock(gate)Cancel();return;}
                if(operation==Operation.Starting){EndGame();return;}
                if(operation==Operation.Idle||operation==Operation.Exporting||closingGame)return;
                stopCore=true;ReleaseInput();Page.Status="正在停止，保留当前画面…";
            }
            void StepOnce(){
                if(!Ready||LiveBusy)return;
                ClearPoint();
                Work(Operation.Stepping,"正在推进一帧…",e=>e.Tick(0,true),ex=>{
                    if(ex==null)Page.Status="已推进一个画面帧。当前位置需要重新读取。";
                });
            }
            static Save7 ReadPlayer(Engine e,out MainRng rng){
                byte[] image;
                return ReadPlayer(e,out rng,out image);
            }
            static Save7 ReadPlayer(Engine e,out MainRng rng,out byte[] image){
                image=MainRng.Unpack(e.Core.Snapshot());
                rng=MainRng.FromImage(image);
                var p=Field7.Player(image,rng,e.Version);
                if(p==null||e.Save==null||!rng.Ultra||p.Version!=e.Save.Version||p.Id!=e.Save.Id||p.OT!=e.Save.OT)
                    throw new InvalidOperationException("未核对到本次进度的训练家。请在游戏内继续，进入地图后再读取。");
                return p;
            }
            void ReadPoint(){
                ClearPoint();
                MainRng origin=null;
                ThrowMenu readyMenu=null;
                bool wild=Page.Task==0;
                Options7.FieldPosition field=null;
                int starterId=Page.StarterId;Blink7 model=null;
                bool receipt=Page.DeskGift;int receiptId=0;
                Site site29=Page.SpecialSource29;Options7.Point29 point29=null;
                string why=null;
                Save7 player=null;
                string seed=null;
                int advances=-1;
                Work(Operation.Reading,"正在读取游戏现场…",e=>{
                    byte[] raw;
                    player=ReadPlayer(e,out origin,out raw);
                    field=Options7.FieldPosition.Current(origin,raw);
                    if(wild)readyMenu=InspectBattle(e,origin,raw,false,out why);
                    if(receipt)receiptId=Options7.ReadReceipt(e.Core.Frame,player.Language);
                    if(site29!=null)point29=new Options7.Point29(site29,player,origin,raw,e.Core.Frame);
                    if(starterId!=0){
                        Options7.CheckStarter(starterId,player,e.Core.Frame);
                        if(Field7.PendingStarter(raw,origin,e.Version)!=null)throw new InvalidOperationException("已生成初始伙伴，请手动完成入队。");
                        var pilot=new Pilot7(e,()=>stopCore||e.Exit,e.Progress);
                        model=pilot.Measure(origin,e.Core.Snapshot());
                        if(model==null)throw new InvalidOperationException("没有测到稳定的领取时机。等红箭头停稳再读取，未按 A。");
                    }else if(player.Count<1)throw new InvalidOperationException("请进入已有队伍的进度再读取。");
                    uint first;
                    if(origin.ReadInitial(()=>stopCore||e.Exit,out first,out advances))seed=first.ToString("X8");
                },error=>{
                    if(error!=null)return;
                    Page.ReadPointInfo(player,seed,advances);point=origin;
                    Page.RefreshLocation(field,true);
                    if(receipt)Page.ReadGiftPoint(player,receiptId);
                    Page.SpecialPoint29=point29;
                    Page.StarterPoint=starterId;Page.StarterModel=model;
                    menu=readyMenu;catchReason=why;
                    Page.Status="已暂停 · "+player.OT+" · ID "+player.DisplayId.ToString("D6")+
                        " · TSV "+player.TSV.ToString("D4")+" · "+(player.Charm?"有":"无")+"闪耀护符 · 已读取当前位置"+Page.LocationSummary;
                    if(model!=null)Page.Status="已读取并校准"+DB.Name(starterId)+"。可查询选行或按范围刷取，领取后请手动完成入队并保存。";
                    if(point29!=null)Page.Status=point29.Message(site29);
                    if(receipt)Page.Status=Page.GiftBlock()??("已读取领取黑框。请核对"+DB.Name(Page.GiftId)+"，可查询选行或直接按范围刷取。");
                });
            }
            void GameSearch(){
                if(!Ready||LiveBusy||point==null||!game.Pause)return;
                var q=Page.FromPoint(point);
                history=null;
                lock(gate)Start(new Job{Owner=Page,Search=q});
            }
            // Directed attempts share a checkpoint. Calibration (target -1)
            // does not. A local jump is evidence only for these two waits.
            static string StationSkip(System.Collections.Generic.Dictionary<int,int> seen,int wait,int ec,int goal){
                if(wait<0||ec<0||goal<0||seen.ContainsKey(wait))return "";
                seen.Add(wait,ec);
                if(ec==goal)return "";
                int adjacent;
                for(int d=-1;d<=1;d+=2){
                    if(!seen.TryGetValue(wait+d,out adjacent)||adjacent==goal||
                       (adjacent<goal)==(ec<goal))continue;
                    return "等待 "+Math.Min(wait,wait+d)+" 和 "+Math.Max(wait,wait+d)+
                        " 帧时，EC 推进分别为 +"+(d<0?adjacent:ec)+" 和 +"+(d<0?ec:adjacent)+
                        "，这两个时机跳过了所选的 +"+goal+"。";
                }
                return "";
            }
            void Hunt(){
                if(!Ready||LiveBusy||point==null||!game.Pause)return;
                var origin=point;
                Hit chosen=Page.Result.Chosen;
                var request=Page.Request(origin,chosen);
                var starter=Page.StarterId==0?null:Page.FromPoint(origin);
                var point29=Page.SpecialPoint29;
                request.SelectedOrigin=chosen!=null;
                ClearPoint();
                var list=history=new LiveRows7();
                var current=game;
                int bestAttempt=0,bestDelta=0;
                bool selectedGift=request.Gift&&request.ReturnGiftMiss&&chosen!=null&&chosen.Main!=null&&
                    request.Low==request.High&&request.Low==chosen.Frame;
                int ecGoal=selectedGift?chosen.Frame:request.SingleStation?chosen.Frame+61:-1;
                var waits=ecGoal>=0?new System.Collections.Generic.Dictionary<int,int>():null;
                string localJump="";
                bool wild=Page.Task==0;
                ThrowMenu readyMenu=null;
                string why=null;
                request.Inspect=t=>{
                    if(t.Monster==null||!t.Fresh)return;
                    if((request.SingleStation||selectedGift)&&t.Matched&&t.Target>=0&&t.PID>=0&&
                       chosen.Main!=null&&t.Monster.Species==(chosen.Id&2047)){
                        int delta=t.PID-chosen.Main.PIDIndex;
                        if(t.Target==chosen.Main.PIDIndex&&request.SpeciesOk(t.Monster)){
                            string jump=StationSkip(waits,t.Wait,t.EC,ecGoal);
                            if(jump.Length!=0)localJump=jump;
                        }
                        if(bestAttempt==0||Math.Abs(delta)<Math.Abs(bestDelta)){
                            bestDelta=delta;bestAttempt=t.Attempt;
                        }
                    }
                    var entry=new LiveRows7.Reading(t,chosen,request);
                    if(!PostCore(current,()=>{if(history==list)list.Add(entry);}))current.Exit=true;
                };
                Work(Operation.Hunting,"核对起点并校准生成位置…",e=>{
                    MainRng check;
                    byte[] snapshot29;
                    var now=ReadPlayer(e,out check,out snapshot29);
                    if(point29!=null)point29.Recheck(request,now,check,snapshot29,e.Core.Frame);
                    else if(request.ReturnGiftMiss&&(Options7.ReadReceipt(e.Core.Frame,now.Language)!=request.Site.Id||now.Count<1||now.Count>=6))
                        throw new InvalidOperationException("领取提示或队伍已变化。未发送按键，请留一格并重新读取黑框红箭头。");
                    if(origin.DistanceTo(check,0)!=0)throw new InvalidOperationException("当前位置已变化，请重新读取后查询。");
                    if(stopCore||e.Exit)throw new OperationCanceledException();
                    if(starter!=null){
                        Options7.CheckStarter(request.Site.Id,now,e.Core.Frame);
                        request.RunStarter(e,()=>stopCore||e.Exit,e.Progress,starter,chosen);
                    }else request.Run(e,()=>stopCore||e.Exit,e.Progress,e.Save);
                    if(wild&&request.Verified&&!request.SOS&&request.Actual!=null&&
                        request.Actual.Monster!=null&&!stopCore&&!e.Exit&&CanUseBag(e.Core.Frame)){
                        try{
                            var result=Recheck(e,false);
                            if(result.SameTarget(request.Actual.Monster))readyMenu=result;
                        }catch(InvalidOperationException ex){why=ex.Message;}
                        catch(InvalidDataException){why="未能复核投球现场，请手动确认。";}
                    }
                },error=>{
                    if(error!=null)return;
                    Page.Status=LiveRows7.Reading.Outcome(request,chosen)+
                        LiveRows7.Reading.Details(request,chosen,bestAttempt,bestDelta);
                    if(request.Verified&&!request.Accepted&&localJump.Length!=0&&request.Actual!=null&&
                       request.Actual.EC!=ecGoal)Page.Status+=localJump;
                    if(request.Player!=null)Page.UsePlayer(request.Player);
                    menu=readyMenu;catchReason=why;
                    if(menu!=null)Page.Status=Page.Status.Replace("请手动捕获。","可选球后点一键捕捉，或手动捕获。");
                });
            }
            void Export(){
                if(!Ready||LiveBusy)return;
                ReleaseInput();
                operation=Operation.Choosing;
                string path;
                try{path=chooseExport(host.Owner,index);}
                finally{operation=Operation.Idle;}
                if(string.IsNullOrWhiteSpace(path)){Page.Status="已取消导出，游戏保持暂停。";return;}
                path=Path.GetFullPath(path);
                if(File.Exists(path)||Directory.Exists(path)||string.Equals(path,game.MainFile,StringComparison.OrdinalIgnoreCase)||
                   string.Equals(path,Page.ExportSource,StringComparison.OrdinalIgnoreCase))
                    throw new IOException("目标已存在，请另选新的文件名。原文件不会被覆盖。");
                bool same=false;
                Work(Operation.Exporting,"正在核对并另存进度到 "+path,e=>{
                    var data=e.ReadDisk();
                    same=e.Save!=null&&e.Save.Bytes.SequenceEqual(data.Bytes);
                    DB.Fresh(path,data.Bytes);
                    var check=Save7.Read(path);
                    if(!check.Bytes.SequenceEqual(data.Bytes))throw new IOException("导出后的文件回读不一致，请另选路径。");
                },ex=>{
                    if(ex==null)Page.Status=(same?"导出与导入进度相同，未包含未保存的变化。":"游戏内存档已另存并回读。")+path;
                });
            }
        }
    }
}
