using System;
using System.Linq;

// Keep the two streams separate. An appointment is a new search and may
// only be chosen before presenting rows. It cannot rescue an existing PID.
sealed partial class HuntPosition {
 internal bool PtGrass {get{return StandardField&&Scent;}}
 internal string ScentAdvice(bool natural){
  if(HasBirds&&natural)return "可用聒噪鸟重试原目标。";
  if(HasBirds)return "请检查队伍、录音和招式光标。";
  return CanTimeLab?"已回到读取点，保留原目标。":"已保留原目标。";
 }
 internal string NoBird {get{return PairWithoutCry?"聒噪鸟未录音":"没有可用的聒噪鸟";}}
 internal bool CanRetryWithBird(StarterTarget row){
  return PtGrass&&row!=null&&!row.Scheduled&&row.Advance>Offset&&HasBirds&&
    MissedRow(row,true,0)!=null&&MissedRow(row,false,0)==null;
 }
}

partial class Window {
 bool RetryScent(){
  return !busy&&p.Live&&p.Held&&page==0&&advanceChoice==1&&position!=null&&
    table.SelectedIndices.Count==1&&position.CanRetryWithBird(matches[table.SelectedIndices[0]]);
 }
 void HitOrRetry(){
  if(RetryScent()){
   int i=table.SelectedIndices[0];
   var goal=matches[i];
   SelectAdvance(2);
   if(table.SelectedIndices.Count!=1||table.SelectedIndices[0]!=i||
      !object.ReferenceEquals(matches[i],goal)||goal.Unavailable!=null)return;
  }
  Hunt();
 }
 string ScentReadNote(HuntPosition anchor,int total){
#if GEN345
  if(!anchor.TimedLab&&anchor.QuietScent&&!anchor.Birds)
   return "当前站位未测到持续的自然推进，可直接使用甜甜香气。"+
     (anchor.HasBirds?"其他目标可选聒噪鸟推进。":anchor.CanTimeLab?"其他目标可用一键反查预约。":"其他目标可带已录音的聒噪鸟再读取。");
  if(advanceChoice==1&&total>0)return anchor.TimedLab?"已列出预约，选择后尽早开始。":"原地等待自然推进，随后使用甜甜香气。";
#endif
  if(anchor.TimedLab){
   if(total==0)return "没有匹配的预约。点「重新筛选」刷新时间，或放宽条件。";
   return anchor.HasBirds?"预约已列出，选行后尽早开始。":anchor.NoBird+"，请选预约。";
  }
  if(advanceChoice==2&&!anchor.HasBirds)return anchor.NoBird+"。"+anchor.ScentAdvice(false);
  if(!anchor.HasBirds)return anchor.NoBird+"，将等待自然推进。"+anchor.ScentAdvice(false);
  if(advanceChoice==1)return "将原地等待，也可用聒噪鸟推进。";
  return "将用第 "+anchor.ActiveBirdSlots+" 位的聒噪鸟推进。";
 }
}
