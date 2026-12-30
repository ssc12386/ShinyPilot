using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.Linq;

partial class Pilot {
 bool pendingLookup;
 Stopwatch lookupWatch;
 IdBoot boot;
 Target directIdResult;
 bool HasTid{get{return !anyTid.Checked&&!string.IsNullOrWhiteSpace(tid.Text);}}
 bool HasSid{get{return !anySid.Checked&&!string.IsNullOrWhiteSpace(sid.Text);}}
 bool DirectTid{get{return page==3&&v>=2&&save==null&&!verifiedID.HasValue&&!firstSaveReady&&HasTid&&!HasSid;}}
 bool HasIdRequest{get{return DirectTid||page==3&&v>=2&&filter.Min==0&&(HasTid||HasSid);}}
 // An ID in the result list is an example of a match. Do not silently turn
 // its unrestricted half into a second search condition when selecting it.
 static Filter RowLookup(Filter applied,uint id){
    int tid=applied.TID,sid=applied.SID;
    if(tid<0&&sid<0){
       // A manual pick without an ID filter normally selects the exact pair.
       bool both=applied.IgnoreTid==applied.IgnoreSid;
       if(both||!applied.IgnoreTid)tid=(int)(id&65535);
       if(both||!applied.IgnoreSid)sid=(int)(id>>16);
    }
    return new Filter{TID=tid,SID=sid,TSV=applied.TSV,Max=0};
 }
 static string LookupScope(Filter f){
    string tid=f.TID<0?"不限":f.TID.ToString("D5");
    string sid=f.SID<0?"不限":f.SID.ToString("D5");
    return "表 ID "+tid+" · 里 ID "+sid+(f.TSV<0?"":" · TSV "+f.TSV.ToString("D4"));
 }
 void LookupCriteria(){
    if(busy||!opened||!HasIdRequest||!HasName||verifiedID.HasValue||save!=null)return;
    var plan=GetName();ReadCriteria();RunFastId(plan,filter);
 }
 void LookupSelected(){
    var t=Current;
    if(page!=3||busy||dirty||!ready||!opened||!paused||!HasName||verifiedID.HasValue||save!=null||t==null||t.Wait<=0)return;
    // Keep the original filter and selected row until the new ID is confirmed.
    var request=RowLookup(filter,t.Id);
    if(!request.IdOK(t.Id))throw new InvalidOperationException("所选行已不符合条件，请重新筛选。");
    RunFastId(GetName(),request);
 }
 void RunFastId(NameChoice plan,Filter request){
    if(!pendingLookup)lookupWatch=Stopwatch.StartNew();
    pendingLookup=false;
    bool direct=DirectTid;
    if(direct)request=new Filter{TID=Number(tid.Text,65535,"表 ID"),TSV=request.TSV,Max=0};
    request.Validate(true);
    if(save!=null||verifiedID.HasValue||firstSaveReady||boot==null){
       Status("本局已有进度或缺少启动读取点，无法回退。");Buttons();return;
    }
    var previous=hunt;
    var active=new Hunt(game,v,Tell,PaintFrame);
    hunt=active;
    string caption=direct?"表 ID "+request.TID.ToString("D5"):LookupScope(request);
    runCaption="正在反查  "+caption;
    Target goal=null;string text=null,recovered=null;
    Submit(()=>{
       byte[] checkpoint=null;
       VideoFrame picture=null;
       State initial=null;
       try{
          Tell("正在读取开场画面…");
          initial=active.ReadOpening(out checkpoint);
          RequireBlankMain();
          picture=game.Frame.Copy();
          goal=active.FastId(plan,request,boot,initial);
          string info=active.BootInfo;
          Console.WriteLine("Target "+goal.Summary+" "+info+" "+lookupWatch.Elapsed);
          Post(()=>{runTitle.Text="正在刷取 "+(direct?caption:goal.Label);runCaption=runTitle.Text;});
          text=active.Execute(goal,null);
          lookupWatch.Stop();
          active.BootInfo=info+" · 共 "+lookupWatch.Elapsed.TotalSeconds.ToString("0.0")+" 秒";
          Console.WriteLine(text+" "+active.BootInfo);
       }catch(Exception ex){
          if(active.IdConfirmStarted)throw;
          if(checkpoint!=null&&initial!=null&&picture!=null){
             game.Restore(checkpoint);
             var now=State.Decode(game.Snapshot());
             if(!initial.Tiny.SequenceEqual(now.Tiny)||initial.Index!=now.Index||!initial.MT.SequenceEqual(now.MT)||
                now.Player.Id!=initial.Player.Id||now.Player.V!=initial.Player.V||now.Player.OT!=initial.Player.OT||
                now.Player.Language!=initial.Player.Language||now.Player.Gender!=initial.Player.Gender)
                throw new Exception("恢复开场后校验未通过，已暂停。请重新读取。");
             active.RestoreImage(picture);
          }
          recovered=ex.Message;
       }
    },()=>{
       if(recovered!=null){
          hunt=previous;
          Status(recovered+(ready&&!direct?" 原列表和选中行已保留。":""));
          return;
       }
       if(direct){
          manualTarget=null;table.SelectedIndices.Clear();table.VirtualListSize=0;
          rows=new List<Target>();dirty=false;
          if(text.StartsWith("已命中"))directIdResult=goal;
       }else ShowRows(new List<Target>{goal},0,goal);
       FinishTarget(goal,text);
       if(direct)return;
       detail.Text=goal.Summary+"\r\n模拟时间 "+active.BootInfo;
       tips.SetToolTip(detail,detail.Text);
    });
 }
}
