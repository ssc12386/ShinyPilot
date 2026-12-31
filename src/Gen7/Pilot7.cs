using System;
using System.Linq;
using System.IO;

// No game memory writes. Use only physical controls, read-only observation,
// and restoring this session's own checkpoint after a verified non-shiny trial.
sealed class Pilot7 {
 internal Action<FieldTrial7> Inspect;
 internal FieldTrial7 Reported;
 internal int Limit=500;
 int trials,requested=-1;
 FieldTrial7 latest;
 readonly Engine e;
 readonly Func<bool> canceled;
 readonly Action<string> progress;
 public Pilot7(Engine g,Func<bool> stop,Action<string> say){e=g;canceled=stop;progress=say;}
 void Check(){if(canceled())throw new OperationCanceledException();}
 void Steps(int n,int keys=0){
   for(int k=1;k<=n;k++){Check();e.Tick(keys,k==n||k%40==0);}
 }
 int At(MainRng source,byte[] state,int limit){
   int now=source.DistanceTo(MainRng.FromSnapshot(state),limit);
   if(now<0)throw new Exception("现场与读点不连续，已停止。");
   return now;
 }
 int Advance(MainRng source,int target,bool gift,int expected=0){
   int limit=Math.Max(100000,target+200000);
   var keep=e.Core.Snapshot();int pos=At(source,keep,limit);
   if(pos!=expected)throw new Exception("当前游戏已移动，请重新读取。");
   double rate=gift?0.8:1.0;int stall=0,cap=1200;
   while(pos<target){
     Check();
     int remain=target-pos;
     int step=Math.Max(1,Math.Min(cap,(int)Math.Floor((remain>20?0.96:1.0)*remain/rate)));
     if(!gift&&pos==0)step=Math.Min(step,24);
     if(stall>0)step=Math.Min(cap,48*stall);
     progress("正在对齐    +"+pos+"  /  +"+target+"    ·    试走 "+step+" 画面帧");
     Steps(step);
     byte[] next=e.Core.Snapshot();int actual=At(source,next,limit);
     if(actual<pos)throw new Exception("随机数进度倒退，已停手。");
     if(actual>target){
       if(step==1||gift&&actual==target+1)return actual;
       e.Core.Restore(keep);
       cap=Math.Max(1,step/2);stall=0;rate=Math.Max(0.01,(double)(actual-pos)/step);continue;
     }
     if(actual==pos){if(++stall>=5)throw new Exception("现场未持续推进，请检查是否在菜单或特殊对话。");}
     else{rate=Math.Max(0.01,(double)(actual-pos)/step);stall=0;}
     keep=next;pos=actual;cap=1200;
   }
   return pos;
 }
 public Blink7 Measure(MainRng source,byte[] point){
   if(!Receipt(e.Core.Frame))return null;
   var ticks=new[]{90,120,240,600,601,750,751};int elapsed=0;var advances=new int[ticks.Length];Blink7 model=null;
   var points=new MainRng[ticks.Length];
   progress("正在测量初始伙伴画面的角色动作，期间不会按键…");
   try{
     for(int i=0;i<ticks.Length;i++){
       while(elapsed<ticks[i]){Check();e.Core.Step(0,false);elapsed++;}
       points[i]=MainRng.FromSnapshot(e.Core.Snapshot());
       advances[i]=source.DistanceTo(points[i],3000);
       if(advances[i]<0)throw new Exception("动作测量与读点不连续，已停止。");
       if(i==4||i==6){
          model=Blink7.Calibrate(source,1000000,ticks.Take(i+1).ToArray(),advances.Take(i+1).ToArray());
          if(model!=null)break;
       }
     }
     if(model==null){
       // Keep the original player checkpoint and cumulative search bounds.
       // Require five independent samples including odd and even ticks.
       for(int i=0;i<=1&&model==null;i++){
          Check();
          int offset=advances[i],skipped=ticks[i];
          var shorter=ticks.Skip(i+1).Select(t=>t-skipped).ToArray();
          var later=advances.Skip(i+1).Select(n=>n-offset).ToArray();
          var tail=Blink7.Calibrate(points[i],1000000-offset,shorter,later);
          if(tail==null)continue;
          model=tail.After(skipped,offset);
          progress("跳过开场动作 "+skipped+" 帧，已核对 +"+offset+" 之后的动作。目标仍从原始读点计算。");
       }
     }
   }finally{e.Core.Restore(point);}
   if(At(source,e.Core.Snapshot(),0)!=0)throw new Exception("测量结束后未能确认原始读点，请手动检查。");
   progress("动作测量    "+string.Join("、",advances.Take(Array.IndexOf(ticks,elapsed)+1).Select(v=>"+"+v)));
   return model;
 }
 public string Move(MainRng source,int target){
   int actual=Advance(source,target,false);
   return actual==target?"已到 +"+actual+"，保持暂停，尚未触发相遇。请手动接管。":"角色一次消耗跳过目标，实际 +"+actual+"。已暂停，未按 A。";
 }
 public static bool Receipt(VideoFrame f){
   if(f==null||f.Width!=400||f.Height!=480)return false;
   int dark=0,shine=0,blank=0;
   for(int y=191;y<227;y+=2)for(int x=55;x<344;x+=3){
     var c=f.GetPixel(x,y);if(c.R<90&&c.G<78&&c.B<78)dark++;
     if(c.R>175&&c.G>175&&c.B>175)shine++;
   }
   for(int y=251;y<479;y+=8)for(int x=45;x<355;x+=8){var c=f.GetPixel(x,y);if((c.R|c.G|c.B)<16)blank++;}
   return dark>1280&&shine>4&&blank>1050;
 }
 static Mon7 Pending(byte[] raw,MainRng rng){return rng.Offset<0x710958?null:Mon7.Read(raw,rng.Offset-0x710958);}
 static bool Same(Mon7 actual,MainRow expected){
    return actual.PID==expected.PID&&actual.EC==expected.EC&&actual.Nature==expected.Nature&&actual.Gender==expected.Gender&&actual.Ability+1==expected.Ability&&actual.IV.SequenceEqual(expected.IV)&&actual.Shiny==expected.Shiny;
 }
 int Grant(MainRng source,MainPlan plan,int id,int from,out Mon7 m){
    if(trials>=Limit)throw new InvalidOperationException("已到尝试上限，已暂停在领取前。");
    Check();Steps(12,256);Steps(40);
    var raw=MainRng.Unpack(e.Core.Snapshot());var now=MainRng.FromImage(raw);
    m=Field7.PendingStarter(raw,now,e.Version);
    if(m==null)throw new Exception("按 A 后未确认初始伙伴，保留现场。请在举起伙伴、下方出现黑色领取提示时读取。");
    if(m.Species!=id||m.Owner!=((uint)plan.SID<<16|(uint)plan.TID))throw new Exception("实际为 "+DB.Name(m.Species)+(m.Shiny?" ★":"")+"，种类或训练家不符，已保留现场。");
    var pool=source.Take(from+1100);
    for(int i=from;i<=from+900;i++){
      if((uint)pool[i]!=m.EC)continue;
      var row=plan.Roll(pool,i);
      if(Same(m,row)){
          latest=new FieldTrial7{Attempt=++trials,EC=i,PID=row.PIDIndex,Monster=m,Matched=true,
              Fresh=true,Pressed=from,Target=requested,Wait=-1};
          if(Inspect!=null)Inspect(latest);
          return i;
      }
    }
    throw new Exception("实际个体 "+(m.Shiny?"★ ":"")+"PID "+m.PID.ToString("X8")+" 未能完整复算，已保留现场。");
 }
 string Report(Mon7 m,int idx,Hit goal){
   Reported=latest;
   string note=(m.Shiny?"★ 闪光   ":"")+DB.Name(m.Species)+"   +"+idx+"   "+DB.Natures[m.Nature]+"   PID "+m.PID.ToString("X8")+"   "+m.IvText;
   if(idx==goal.Frame&&Same(m,goal.Main))note="已核对命中   "+note;
   else note="保留实际结果   "+note;
   progress(note);Steps(540);for(int i=0;i<60;i++){Steps(40);if(e.Core.Frame!=null&&e.Core.Frame.GetPixel(200,370).G>50)break;}return note+"。请手动接管。";
 }
 public string Starter(Search7 q,Hit goal,bool follow=false){
   Check();
   if(!Receipt(e.Core.Frame))throw new Exception("站位未确认。请等主角举起伙伴、下方出现黑色领取提示后再读取。");
   var start=e.Core.Snapshot();var raw=MainRng.Unpack(start);var rng=MainRng.FromImage(raw);
   var s=Field7.Player(raw,rng,e.Version);
   if(s==null||s.TID!=q.Plan.TID||s.SID!=q.Plan.SID||s.Count!=0||Pending(raw,rng)!=null||q.Source.DistanceTo(rng,0)!=0)
      throw new Exception("未确认空队伍、训练家或初始站位，未执行领取。");
   bool file=File.Exists(e.MainFile);DateTime stamp=File.GetLastWriteTimeUtc(e.MainFile);
   int origin=0;
   Action restore=()=>{
     Check();
     if(File.Exists(e.MainFile)!=file||File.GetLastWriteTimeUtc(e.MainFile)!=stamp)throw new Exception("检测到游戏保存，保留当前现场。");
     e.Core.Restore(start);
     if(At(rng,e.Core.Snapshot(),origin)!=origin)throw new Exception("未确认读点已还原，已暂停。");
   };
   latest=Reported=null;trials=0;this.requested=goal.Main.PIDIndex;
   Mon7 m;int index,delay=0;
   if(q.Model==null){
   progress("正在试领并复算实际个体…");
   index=Grant(rng,q.Plan,goal.Id,0,out m);
   delay=index;
   progress("试领   +"+index+"    PID "+m.PID.ToString("X8"));
   if(index==goal.Frame&&Same(m,goal.Main))return Report(m,index,goal);
   if(m.Shiny)progress("试领遇到非目标闪光，已回档继续刷取所选目标…");
   restore();
   }
   // Keep a near checkpoint. If an NPC skips the chosen input, measure the
   // realized EC at the next reachable point instead of assuming a fixed delay.
   var candidates=q.Hits.Where(h=>h.Frame>=goal.Frame&&(h==goal||follow&&goal.Shiny&&h.Shiny)).Take(4);
   foreach(var candidate in candidates){
     int target=candidate.Frame;this.requested=candidate.Main.PIDIndex;
     if(trials>=Limit)break;
     if(q.Model!=null){
       int ticks=q.Model.Press(target);
       if(ticks<0)continue;
       int expected=q.Model.At(ticks);
       // Keep a checkpoint before input. A game update spans two video ticks.
       int tail=Math.Min(ticks,24),done=0;
       while(done<ticks-tail){
         Check();int part=Math.Min(ticks-tail-done,600);
         progress("目标 +"+target+"   ·   等待按键    "+done+" / "+ticks+" 画面帧");
         Steps(part);done+=part;
       }
       var near=e.Core.Snapshot();
       Steps(tail);
       int pos=At(rng,e.Core.Snapshot(),target+2000);
       if(pos!=expected){
         // Re-align only an observed small drift. Never substitute another target.
         Check();
         int drift=pos-expected;
         progress("按键前实测 +"+pos+"，预期 +"+expected+"，正在复核原目标 +"+target+"。");
         bool verified=false;
         if(Math.Abs(drift)<=6&&tail==24&&expected>=0){
           // Model.At is predictive. Identify a reachable press by checking the actual
           // 13-update interval without A, preserving phase and the exact desired EC draw.
           for(int d=0;d<=tail;d+=2){
             Check();
             if(File.Exists(e.MainFile)!=file||File.GetLastWriteTimeUtc(e.MainFile)!=stamp)
                 throw new Exception("检测到游戏保存，保留当前现场。");
             int adjust=drift>0?-d:d;
             if(d!=0){e.Core.Restore(near);Steps(tail+adjust);}
             var atPress=e.Core.Snapshot();
             int now=At(rng,atPress,target+2000);
             Steps(26);
             int birth=At(rng,e.Core.Snapshot(),target+2000);
             progress("检查时机 "+adjust+"   按键点 +"+now+"   预计生成 +"+birth);
             if(drift>0?birth<target:birth>target)break;
             if(birth!=target||now>target||now<target-26)continue;
             Check();
             e.Core.Restore(atPress);
             var verify=MainRng.Unpack(e.Core.Snapshot());
             var anchor=MainRng.FromImage(verify);
             var current=Field7.Player(verify,anchor,e.Version);
             if(rng.DistanceTo(anchor,now)!=now||current==null||current.Id!=s.Id||
                 current.Count!=0||current.Language!=s.Language||Pending(verify,anchor)!=null)break;
             pos=now;verified=true;
             progress("按键时机修正 "+adjust+" 画面帧，已复核原目标 +"+target+"。");
             break;
           }
         }
         if(!verified)throw new Exception("未能确认原目标的按键时机，已暂停，未按 A。请重新读取。");
       }
       progress("已核对按键点 +"+pos+"，正在领取并核对个体…");
       index=Grant(rng,q.Plan,candidate.Id,pos,out m);
       if(index==target&&Same(m,candidate.Main))return Report(m,index,candidate);
       restore();progress((m.Shiny?"本次为非目标闪光（+":"本次实际 +")+index+"），未命中目标，已回到读取点。");continue;
     }
     if(target-origin>100){
       origin=Advance(rng,target-82,true,origin);start=e.Core.Snapshot();
     }
     var tried=new System.Collections.Generic.HashSet<int>();
     int best=Math.Max(origin,target-delay);
     for(int turn=0;turn<5;turn++){
       Check();int requested=best;
       if(tried.Contains(requested)){
         int[] variants={best-1,best+1,best-2,best+2,best-3,best+3};
         requested=variants.FirstOrDefault(x=>x>origin&&x<target&&!tried.Contains(x));
         if(requested==0)break;
       }
       tried.Add(requested);
       progress("校准 "+(turn+1)+"  ·  目标 +"+target+"，按键点 +"+requested);
       int actual=Advance(rng,requested,true,origin);
       index=Grant(rng,q.Plan,goal.Id,actual,out m);
       progress("实际 +"+index+"    PID "+m.PID.ToString("X8")+"    偏差 "+(index-target));
       if(index==target&&Same(m,candidate.Main))return Report(m,index,candidate);
       if(m.Shiny)progress("遇到非目标闪光，已回档继续刷取所选目标…");
       restore();
       int adjust=actual+target-index;
       if(adjust<origin||adjust>target)break;
       if(!tried.Contains(adjust))best=adjust;
       if(turn>0&&Math.Abs(index-target)==1&&tried.Contains(adjust)&&tried.Contains(adjust-1)&&tried.Contains(adjust+1))break;
     }
     progress("无法对齐 +"+target+"，已还原领取前的检查点。");
   }
   Steps(2);
   return "未命中，已回到领取提示，未保留普通试领结果。请重新读取或换一个目标。";
 }
}
