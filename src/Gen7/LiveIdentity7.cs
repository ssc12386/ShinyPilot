using System;
using System.Linq;
using System.Windows.Forms;
using Bag = System.Collections.Generic.Dictionary<string,object>;

namespace ShinyPilot.Gen7 {
    internal sealed partial class Options7 {
        internal Options7 ForIdentity(){
            if(Task!=3||Game<2||Game>3)throw new InvalidOperationException("请先选择究极日月和表里 ID。");
            var p=new Options7(Game){Task=3,Language=Language,PreferredPlace=PreferredPlace,
                Look=Look,PlannedGender=PlannedGender,PlannedName=PlannedName};
            foreach(string k in new[]{"range","showId","wantT","wantS","tsv"})p.input[k]=input[k];
            p.ClearReading();
            p.SaveName="新游戏 · 独立进度";
            return p;
        }
        internal Search7 SearchIdentity(MainRng rng){
            if(rng==null||Task!=3||Save!=null)throw new InvalidOperationException("请先读取起名确认画面。");
            return Query(rng);
        }
        internal void ShowIdentity(IdFlow7.Point p){
            if(p.Game!=Game||p.Language<1||p.Language>=Languages.Length)throw new InvalidOperationException("游戏版本或语言不符，请重新读取。");
            Language=Languages[p.Language];
            PointInfo="当前主角 "+(p.Gender==1?"女":"男")+" · "+p.Name+"\r\n尚未确认新游戏的 ID。";
        }
    }
    public static partial class Workbench7 {
        sealed partial class Session {
            bool newTrainer;
            object idStamp;
            IdFlow7.Point idPoint;
            sealed class PendingId {
                internal IdFlow7.Point Point;
                internal MainRow Row;
                internal string Name;
                internal int Gender;
            }
            PendingId checkId;
            string idProof;
            static bool CanStartIdentity(Options7 p){
                return p!=null&&p.Task==3&&(p.Game==2||p.Game==3)
                    &&(p.Language=="ZH-CN"||p.Language=="JP"||p.Language=="EN");
            }
            bool IdReady {get{return newTrainer&&Ready&&!LiveBusy&&active&&game.Pause&&idPoint!=null&&
                idStamp!=null&&idPoint.VersionStamp==idStamp&&point==idPoint.Source&&Page.Task==3;}}
            void ForgetIdentity(){
                idPoint=null;idStamp=null;
            }
            internal static string FormatIds(int t,int s){
                return "显示 ID "+((((uint)s<<16)|(uint)t)%1000000).ToString("D6")+"  表 ID "+t+"  里 ID "+s;
            }
            string IdentityHint(){
                if(!string.IsNullOrEmpty(idProof))return idProof;
                if(checkId!=null&&checkId.Point.Arrived)
                    return checkId.Point.Submitted?"已发送确认，请按 F8 核对实际 ID。":"手动完成起名后，按 F8 核对实际 ID。";
                if(idPoint==null)return "在游戏中选择语言和主角，输入姓名，停在「是」高亮的起名确认页，按 F8。";
                return (idPoint.Gender==1?"女":"男")+" · "+idPoint.Name+"    选择一行刷号。空白条件表示不限。";
            }
            Bag DescribeIdentity(Bag state,bool ready,bool stop){
                var selected=Page.Result.Chosen;
                var valid=IdReady&&selected!=null&&selected.Main!=null;
                state["hint"]=IdentityHint();
                state["newTrainer7"]=true;
                state["fields"]=Page.Fields(ready).ToArray();
                if(!String.IsNullOrEmpty(idProof)){
                    state["readTitle7"]="实测 ID";state["readInfo7"]=idProof;
                }
                if(valid)state["idTarget7"]=FormatIds(selected.Main.TID,selected.Main.SID);
                if((int)state["count"]==0&&!IdReady)state["empty"]=LiveBusy?Page.Status:IdentityHint();
                var actions=(Bag[])state["actions"];
                Change(actions,Button("read","读取现场",ready,checkId==null?"在起名确认页按 F8，暂停并读取当前随机状态。":"核对实际分配的 ID。"));
                Change(actions,Button("run","刷选中 ID",valid,valid?"只执行所选 ID。":"请先读取起名确认页，查询并选中目标 ID。"));
                Change(actions,Button("search","查询",IdReady,IdReady?"按当前读点计算 ID。":"在起名确认页读取后查询。"));
                if(ready&&idPoint==null&&checkId==null)
                    Change(actions,Button("autoId7","全自动开局刷号",true,"自动完成语言、形象、起名、目标 ID 刷取及首次游戏内保存。"));
                return state;
            }
            void PublishActual(PendingId current,IdFlow7.Result result){
                if(result==null)throw new InvalidOperationException("没有收到 ID 核对结果。");
                var p=result.Player;
                if(p==null){
                    Page.Status=result.Text;
                    return;
                }
                bool same=result.Verified&&p.Version==index&&p.Language==current.Point.Language&&
                    current.Row.TID==p.TID&&current.Row.SID==p.SID&&current.Row.ShowID==p.DisplayId;
                checkId=current;
                idProof=(same?"选中 ID 已实测吻合。":"已读取实际 ID，未确认命中。")+"\r\n实际 "+
                    FormatIds(p.TID,p.SID)+"\r\n目标 "+FormatIds(current.Row.TID,current.Row.SID);
                Page.Status=idProof+"。请继续游戏，游戏内保存后另存进度。";
            }
            void ReadIdentity(){
                if(!newTrainer||!Ready||LiveBusy)return;
                ClearPoint();
                var token=idStamp=new object();
                var pending=checkId;
                IdFlow7.Point found=null;
                IdFlow7.Result result=null;
                Work(Operation.Reading,pending==null?"核对起名确认页…":"核对新游戏的实际 ID…",e=>{
                    if(pending!=null&&pending.Point.Arrived){
                        result=IdFlow7.Verify(e,pending.Point,pending.Row,pending.Name,pending.Gender,pending.Point.Language);
                        if(result!=null&&(result.Player!=null||pending.Point.Submitted))return;
                    }
                    found=IdFlow7.Read(e,token);
                    if(found==null||found.Game!=e.Version||found.Source==null||!IdFlow7.IsCurrent(e,found,token))
                        throw new InvalidOperationException("画面或版本发生变化，请重新读取。");
                },ex=>{
                    if(ex!=null||idStamp!=token||!newTrainer)return;
                    if(result!=null&&found==null){PublishActual(pending,result);return;}
                    checkId=null;idProof=null;
                    Page.ShowIdentity(found);
                    idPoint=found;
                    point=found.Source;
                    Page.Status=Page.PointInfo+" 正在计算目标 ID…";
                    SearchIdentity();
                });
            }
            void SearchIdentity(){
                if(!IdReady)return;
                var q=Page.SearchIdentity(point);
                lock(gate)Start(new Job{Owner=Page,Search=q});
            }
            bool StartIdentity(string[] request){
                if(!IdReady)return false;
                var found=idPoint;
                var chosen=Page.Result.Chosen;
                if(chosen==null||chosen.Main==null||chosen.Frame!=chosen.Main.Index)return false;
                string name="";
                int gender=-1;
                bool confirm=false;
                if(request!=null){
                    var s=DescribeGame();
                    if(request.Length!=6||request[0]!=(string)s["game"]||request[1]!=Page.Language||
                       request[2]!=(string)s["version"]||request[3]!=((int)s["selected"]).ToString()||
                       (request[4]!="0"&&request[4]!="1")||string.IsNullOrWhiteSpace(request[5]))return false;
                    name=request[5];gender=request[4]=="1"?1:0;
                    if(gender!=found.Gender||chosen.Frame==0&&!string.Equals(name,found.Name,StringComparison.Ordinal)){
                        Page.Status="起名计划与实际主角不符。请按当前性别和姓名修改计划，或清空计划后手动确认。";
                        return true;
                    }
                    operation=Operation.Choosing;
                    try{
                        confirm=MessageBox.Show(host.Owner,
                            DB.Titles[index]+" · "+Page.Language+" · "+(gender==1?"女主角 ":"男主角 ")+name+"\r\n"+
                            FormatIds(chosen.Main.TID,chosen.Main.SID)+" · 推进 +"+chosen.Frame+
                            "\r\n\r\n推进到选中位置并在游戏中确认这次起名？确认后可能无法返回起名页面。",
                            "确认刷取选中的 ID",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
                    }finally{operation=Operation.Idle;}
                    if(!confirm){Page.Status="已取消刷号，保留读取点。";return true;}
                    if(!IdReady||found!=idPoint||Page.Result.Chosen!=chosen)return false;
                }
                var current=new PendingId{Point=found,Row=chosen.Main,Name=name,Gender=gender};
                var token=idStamp;
                checkId=current;
                Page.Result.Clear();
                point=null;idPoint=null;
                Page.ClearReading();
                IdFlow7.Result result=null;
                Save7 savedDisk=null;
                Work(Operation.Hunting,"正在核对所选 ID 和起名画面…",e=>{
                    if(!IdFlow7.IsCurrent(e,found,token))throw new InvalidOperationException("起名画面已变化，请重新读取。");
                    result=IdFlow7.Run(e,found,current.Row,name,gender,found.Language,
                        ()=>stopCore||e.Exit||idStamp!=token||game!=e,
                        msg=>Progress(e,msg),confirm);
                    if(result==null)throw new InvalidOperationException("没有收到本次刷号结果。");
                    if(result.Verified&&result.Player!=null&&confirm){
                        try{
                            savedDisk=IdFlow7.AdvanceToFirstSaveAndVerify(e,result.Player,
                                ()=>stopCore||e.Exit||idStamp!=token||game!=e,
                                msg=>Progress(e,msg));
                        }catch(OperationCanceledException){throw;}
                        catch(Exception saveEx){
                            Progress(e,"ID 已核对通过，首次自动保存未完成："+saveEx.Message);
                        }
                    }
                },ex=>{
                    if(!newTrainer||idStamp!=token)return;
                    if(ex!=null){
                        if(!current.Point.Arrived)checkId=null;
                        return;
                    }
                    PublishActual(current,result);
                    if(savedDisk!=null){
                        idProof+="\r\n已完成首个地图游戏内保存并重读核验（"+savedDisk.OT+" · 显示 ID "+savedDisk.DisplayId.ToString("D6")+"），未自动导出，请手动接手或导出。";
                        Page.Status=idProof;
                    }
                });
                return true;
            }
            // P0-4: Full-auto start right after booting an isolated new US/UM game.
            void AutoStartIdentity(){
                if(!newTrainer||!Ready||LiveBusy)return;
                ClearPoint();
                var token=idStamp=new object();
                int lang=Array.IndexOf(Options7.Languages,Page.Language);
                if(lang<=0)lang=9;
                int gender=Page.PlannedGender;
                int look=Page.Look;
                string planName=Page.PlannedName??"";
                IdFlow7.Point found=null;
                IdFlow7.Result autoResult=null;
                PendingId autoPending=null;
                Save7 savedDisk=null;
                Work(Operation.Hunting,"全自动开局 · 正在推进语言、形象与起名…",e=>{
                    bool atConfirm=IdFlow7.AutoBootToConfirm(e,lang,gender,look,planName,
                        ()=>stopCore||e.Exit||idStamp!=token||game!=e,
                        msg=>Progress(e,msg));
                    if(!atConfirm)throw new InvalidOperationException("未能自动到达起名确认页，已暂停保留当前画面。");
                    found=IdFlow7.Read(e,token);
                    if(found==null||found.Game!=e.Version||found.Source==null||!IdFlow7.IsCurrent(e,found,token))
                        throw new InvalidOperationException("到达起名确认页但未能核对读点，已暂停。");
                    // Search targets immediately using current user filter
                    var q=Page.SearchIdentity(found.Source);
                    bool hasTargetFilter=q.WantShow>=0||q.WantT>=0||q.WantS>=0||q.WantTSV>=0;
                    if(!hasTargetFilter||string.IsNullOrWhiteSpace(planName))return;
                    Progress(e,"正在按条件筛选目标 ID…");
                    q.Run(()=>stopCore||e.Exit||idStamp!=token||game!=e);
                    if(q.Hits.Count==0)return;
                    var firstHit=q.Hits[0];
                    autoPending=new PendingId{Point=found,Row=firstHit.Main,Name=planName,Gender=found.Gender};
                    autoResult=IdFlow7.Run(e,found,firstHit.Main,planName,found.Gender,found.Language,
                        ()=>stopCore||e.Exit||idStamp!=token||game!=e,
                        msg=>Progress(e,msg),true);
                    if(autoResult!=null&&autoResult.Verified&&autoResult.Player!=null){
                        try{
                            savedDisk=IdFlow7.AdvanceToFirstSaveAndVerify(e,autoResult.Player,
                                ()=>stopCore||e.Exit||idStamp!=token||game!=e,
                                msg=>Progress(e,msg));
                        }catch(OperationCanceledException){throw;}
                        catch(Exception saveEx){
                            Progress(e,"ID 已核对通过，首次自动保存未完成："+saveEx.Message);
                        }
                    }
                },ex=>{
                    if(!newTrainer||idStamp!=token)return;
                    if(ex!=null)return;
                    if(autoResult!=null&&autoPending!=null){
                        PublishActual(autoPending,autoResult);
                        if(savedDisk!=null){
                            idProof+="\r\n已完成首个地图游戏内保存并重读核验（"+savedDisk.OT+" · 显示 ID "+savedDisk.DisplayId.ToString("D6")+"），未自动导出，请手动接手或导出。";
                            Page.Status=idProof;
                        }
                        return;
                    }
                    if(found!=null){
                        checkId=null;idProof=null;
                        Page.ShowIdentity(found);
                        idPoint=found;point=found.Source;
                        Page.Status="已自动到达起名确认页（"+Page.PointInfo+"），正在计算目标 ID…";
                        SearchIdentity();
                    }
                });
            }
        }
    }
}
