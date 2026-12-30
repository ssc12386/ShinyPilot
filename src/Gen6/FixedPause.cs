using System;
using System.Drawing;

// A pause is a safety state. It does not by itself say whether the read worked.
sealed class StopScreenException:InvalidOperationException {
 public StopScreenException(string reason):base(reason){}
}
sealed class TrialShinyException:InvalidOperationException {
 public TrialShinyException(string reason):base(reason){}
}

partial class Pilot {
 string fixedNotice;
 void ResetFixedNotice(){
   if(fixedNotice==null)return;
   fixedNotice=null;tips.SetToolTip(desc,"");tips.SetToolTip(stageTitle,"");
   if(selected!=null&&(page==1||page==2))DescribeRoute(selected);
 }
 internal static string ReadNotice(Exception e){
   if(e is TrialShinyException)return "发现闪光，请保留现场";
   if(e is OperationCanceledException)return "已停止读取";
   if(e is StopScreenException)return "未识别停手画面";
   return "读取未完成，请核对现场";
 }
 void ShowFieldResult(Target t,string text){
   bool hit=text.StartsWith("已命中")&&t!=null&&t.P!=null;
   bool kept=text.StartsWith("已保留闪光")||text.StartsWith("发现闪光");
   fixedNotice=hit?(t.P.Shiny?"闪光命中，请接手":"已命中，请接手"):kept?"已保留闪光，请接手":"已暂停，请核对结果";
   desc.Text=selected.Place+"  ·  "+fixedNotice;
   desc.ForeColor=hit||kept?Color.DarkGreen:Color.Firebrick;
   if(hit){
      string name=(t.P.Shiny?"闪光":"")+DB.Name(t.P.Species);
      if(page==2){
         string last=text.Contains("已孵化")?name+"已孵化。":name+"的蛋已领到。";
         hint.Text=last+"\r\n"+(text.Contains("决定昵称")?"点「恢复手动」取名并保存。":"点「恢复手动」继续游戏并保存。");
         if(text.Contains("走步上限"))hint.Text="已领到目标蛋，走步达到上限。\r\n请点「恢复手动」继续孵化并保存。";
      }else{
         hint.Text="已命中"+name+(t.P.IsEgg?"的蛋":"")+"。\r\n"+
            (selected.Gift?"点「恢复手动」继续游戏并保存。":"点「恢复手动」接手捕捉。");
      }
   }else hint.Text=text;
   tips.SetToolTip(desc,desc.Text);tips.SetToolTip(message,text);
 }
 void ShowReadProblem(Exception e,bool executing=false){
   if((page!=1&&page!=2)||selected==null)return;
   fixedNotice=executing&&e is OperationCanceledException?(page==2||selected.Gift?"已停止，请核对队伍":"已停止，请核对现场"):
      executing&&!(e is TrialShinyException)?"已暂停，请核对现场":ReadNotice(e);
   desc.Text=selected.Title+"  ·  "+selected.Kind+"  ·  "+fixedNotice;
   desc.ForeColor=e is TrialShinyException?Color.DarkGreen:Color.Firebrick;
   // Preserve the complete exception above the screenshot. The single-line
   // status bar can be quite narrow with both action buttons on screen.
   hint.Text=e.Message;
   if(e is TrialShinyException)
      hint.Text+="\r\n先别重新读档。点「恢复手动」接手当前画面。";
   else if(e is OperationCanceledException&&!executing)
      hint.Text+="\r\n先核对当前画面，点「恢复手动」可继续游戏。";
   else if(e is StopScreenException)
      hint.Text+="\r\n点「恢复手动」调整，再点「读取当前位置」。";
   else if(!executing||!(e is OperationCanceledException))hint.Text+="\r\n游戏已暂停，请先检查画面。点「恢复手动」可接手。";
   if(e is StopScreenException)Status("未识别停手画面。请看右侧提示，先别确认。");
   else if(e is TrialShinyException)Status("发现闪光！先别重新读档，点「恢复手动」。");
   tips.SetToolTip(message,e.Message);tips.SetToolTip(desc,desc.Text);
 }
 internal static string FixedPhase(bool ready,bool dirty,int n,string notice){
   if(!string.IsNullOrEmpty(notice))return notice;
   if(!ready)return "已暂停";
   if(dirty)return "已暂停，待重新筛选";
   return n==0?"已暂停，无匹配目标":"已暂停，待选帧（"+n.ToString("N0")+" 行）";
 }
 void RefreshFixedPhase(){
   if((page!=1&&page!=2)||!opened||!paused||busy){tips.SetToolTip(stageTitle,"");return;}
   string label=FixedPhase(ready,dirty,rows.Count,fixedNotice);
   stageTitle.Text=DB.Titles[v]+"   •   "+label;
   if(System.Windows.Forms.TextRenderer.MeasureText(stageTitle.Text,stageTitle.Font).Width>stageTitle.Width)
      stageTitle.Text=label;
   tips.SetToolTip(stageTitle,label);
 }
 internal static string EmptyFixedRows(int max,int delay,bool shiny){
   if(max<delay)return "已读到现场。最大推进 "+max+" 小于实测偏移 +"+delay+"。\r\n请增大「最大推进」，再点「重新筛选」。";
   string next=max<300000?"可增大「最大推进」或放宽筛选条件，再点「重新筛选」。":"可放宽性格、个体值等条件，再点「重新筛选」。";
   return "已读到现场。当前范围内没有符合条件的"+(shiny?"闪光":"")+"目标。\r\n"+next;
 }
}
