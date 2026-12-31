using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

static class BallCapture {
 internal static readonly int[] Types={4,3,2,15,13,14,6,7,8,9,10,11,12,492,493,494,495,496,497,498,1};
 internal static readonly string[] Labels={"精灵球","超级球","高级球","先机球","暗黑球","治愈球","捕网球","潜水球","巢穴球","重复球","计时球","豪华球","纪念球","速度球","等级球","诱饵球","沉重球","甜蜜球","友友球","月亮球","大师球"};
 internal static string WithBridge(string main,string module){
#if FOURTH
  const string entry="local function handle(op)";
#else
  const string entry="local function command(op)";
#endif
  if(!main.Contains(entry))throw new InvalidDataException("缺少模拟器通信入口。");
  return main.Replace(entry,module+"\n"+entry+"\n if op:sub(1,6)=='CATCH ' then return catchCommand(op:sub(7)) end");
 }
 internal static string Reason(string response){
  switch(response){
   case "FAIL CANCEL":return "已停止捕捉，已交还操作。";
   case "FAIL BATTLE":case "FAIL MENU":return "请在单只野生宝可梦的战斗中，停在能点「背包」的指令画面。";
   case "FAIL CHANGED":return "对手或战斗画面发生变化，已停止投球。";
   case "FAIL SAME_ROLL":return "已尝试多种合法出手时机，捕捉判定仍相同，已安全回到投球前（未消耗球）。请换球、削血或手动操作。";
   case "FAIL UNKNOWN_ROLL":return "无法确认新的捕捉判定，已回到投球前。请换球或手动操作。";
   case "FAIL EXHAUST":return "本轮所选球已用完，未确认捕捉成功，已回到投球前。";
   case "FAIL MASTER":return "未确认大师球捕捉结果，已回到投球前。";
   case "FAIL STOCK":return "球数与预期不符，已回到投球前。";
   case "FAIL EMPTY":return "球袋里没有选中的球，请更换球种。";
   case "FAIL SELECT":return "未能确认选中的球，已回到投球前。";
   case "FAIL BAG":return "未识别到球袋，请检查背包是否有球、当前战斗能否捕捉。";
   case "FAIL RESTORE":return "模拟器未能恢复战斗，请检查当前画面。";
   case "FAIL BLOCKED":return "游戏未允许投球。请检查是否为训练家战斗或无法捕捉的剧情。";
   default:return "未能确认捕捉结果，已停止。请检查游戏画面。";
  }
 }
 internal static string Run(Pilot p,int type,bool continueTurn,CancellationToken token,Action<string> progress){
#if FOURTH
  if(Array.IndexOf(Types,type)<0||(type>=492&&(p.Game==null||!p.Game.Johto)))
   return "当前版本的普通战斗不能使用这种球，请重新选球。";
#endif
  var label=Labels[Array.IndexOf(Types,type)];
  string flag=p.PathIn("catch.stop");
  File.Delete(flag);
  bool checkpoint=false;
#if !FOURTH
  int initial=0;
#endif
  using(token.Register(()=>{
   try{File.WriteAllText(flag,"1");}catch(IOException){}catch(UnauthorizedAccessException){}
  })){
   try{
    token.ThrowIfCancellationRequested();
    string status=p.Call("CATCH "+type+(continueTurn?" 1":" 0"));
#if !FOURTH
    if(status=="FAIL EMPTY")return "背包中没有"+label+"（库存为 0）。请选择其他球种。";
#endif
    if(!status.StartsWith("READY "))return Reason(status);
    checkpoint=true;
    var detail=status.Split(' ');
    if(detail.Length!=5)return Reason("FAIL BATTLE");
#if !FOURTH
    if(!int.TryParse(detail[2],out initial)||initial<=0)return Reason("FAIL STOCK");
#endif
    string pid=detail[1];
    uint player=Convert.ToUInt32(detail[3],16);
#if FOURTH
    int inventory4;
    if(!int.TryParse(detail[2],out inventory4)||inventory4<1||inventory4>999)return Reason("FAIL STOCK");
    if(detail[4].Length!=272||detail[4].Substring(0,8)!=pid)return Reason("FAIL CHANGED");
    var foe=Starter.ReadParty(detail[4]);
    uint owner=(uint)foe.Tid|((uint)foe.Sid<<16);
#else
    var foe=Mon.Parse(detail[4]);
    if(foe==null)return Reason("FAIL BATTLE");
    uint owner=foe.Owner;
#endif
    if(foe.Egg||owner!=player)return Reason("FAIL BLOCKED");
    long attempts=0,restores=0;int used=0;
    string mode="";
    while(true){
     token.ThrowIfCancellationRequested();
     progress("正在一键捕捉（"+label+"）…");
     status=p.Call("CATCH THROW");
     if(status=="CAUGHT "+pid){
      checkpoint=false;
      return "捕捉成功！使用"+label+"，净消耗 1 颗。请接手完成后续对话。";
     }
     if(status=="NEXT "+pid){attempts++;used++;mode="  ·  继续投球";continue;}
     if(status=="RETRY "+pid){attempts++;restores++;used=0;mode="  ·  已读回同一只";continue;}
     if(status=="RESYNC "+pid){used=0;mode="  ·  重新确认球袋";continue;}
#if !FOURTH
     if(status=="FAIL BAG"||status=="FAIL LIST5"||status=="FAIL SELECT"||status=="FAIL EMPTY"){
      var where=status=="FAIL BAG"?"未能打开战斗背包":status=="FAIL SELECT"?"未能确认选中的球":"未能在球袋中定位图标";
      return "已读到"+label+" "+initial+" 颗。"+where+"，已回到投球前。请在战斗指令画面重试。";
     }
#endif
     return Reason(status);
    }
   }finally{
    try{
     // Unified Spec 6.4: Manual Stop keeps live screen without rolling back.
     if(checkpoint&&!token.IsCancellationRequested&&p.Live)p.Call("CATCH RESET");
    }
    finally{try{File.Delete(flag);}catch(IOException){}}
   }
  }
 }
}
partial class Window {
 Picker ballChoice;
 ActionButton catchNow;
 CheckBox continueBalls;
 int[] ballCodes;
#if !FOURTH
 CancellationTokenSource catchCancel;
#endif
 void InitCatch(){
  continueBalls=new CheckBox{Name="continueBalls",Text="挣脱后续投",Font=Skin.Font(9),AutoSize=false,BackColor=Color.Transparent,ForeColor=Skin.Ink};
  header.Controls.Add(continueBalls);
  tips.SetToolTip(continueBalls,"勾选后，挣脱且仍在战斗时继续使用同种球。逃走、倒下或用完后读回。成功会保留本轮消耗。不勾选时每次失败就读回。");
  ballChoice=List(header,10,32);ballChoice.Name="captureBall";
  ballChoice.AccessibleName="捕捉球种";ballChoice.MaxDropDownItems=12;
  catchNow=Btn(header,"",StartCatch,true);catchNow.Text="一键捕捉";catchNow.Name="oneClickCatch";
  tips.SetToolTip(ballChoice,"选择要使用的球。仅显示当前背包库存大于 0 的球种与数量。");
  tips.SetToolTip(catchNow,"在单只野生宝可梦的战斗指令画面使用。挣脱后自动回到投球前并变化时机，净消耗 1 颗球。点停止保留当前实时画面。");
  FormClosed+=(s,e)=>ballChoice.Dispose();
 }
 internal bool catchInBattle;
 string lastBallListKey;
 long lastBallPollTick;
 internal void RefreshLiveBalls(bool force=false){
  if(!p.Live||busy||p.Held||ballChoice==null||ballChoice.IsDisposed){
   catchInBattle=false;
   return;
  }
  long now=Environment.TickCount;
  if(!force&&Math.Abs(now-lastBallPollTick)<450)return;
  lastBallPollTick=now;
  try{
   string resp=p.Call("CATCH LIST");
   if(string.IsNullOrEmpty(resp)||!resp.StartsWith("LIST ")){catchInBattle=false;return;}
   if(resp==lastBallListKey)return;
   lastBallListKey=resp;
   string body=resp.Substring(5).Trim();
   int sp=body.IndexOf(' ');
   string flag=sp<0?body:body.Substring(0,sp);
   string items=sp<0?"":body.Substring(sp+1).Trim();
   catchInBattle=flag=="1";
   int preserve=ballCodes!=null&&ballChoice.SelectedIndex>=0&&ballChoice.SelectedIndex<ballCodes.Length?ballCodes[ballChoice.SelectedIndex]:4;
   var codes=new System.Collections.Generic.List<int>();
   var labels=new System.Collections.Generic.List<string>();
   if(catchInBattle&&items.Length>0){
    foreach(string part in items.Split(',')){
     int colon=part.IndexOf(':');
     int id,qty;
     if(colon>0&&int.TryParse(part.Substring(0,colon),out id)&&int.TryParse(part.Substring(colon+1),out qty)&&qty>0){
      int idx=Array.IndexOf(BallCapture.Types,id);
      if(idx>=0){codes.Add(id);labels.Add(BallCapture.Labels[idx]+" ×"+qty);}
     }
    }
   }
   ballCodes=codes.ToArray();
   int sel=Array.IndexOf(ballCodes,preserve);
   if(sel<0&&ballCodes.Length>0)sel=0;
   Fill(ballChoice,labels,sel);
   if(workspace!=null)workspace.InvalidateCatch();
  }catch(Exception){catchInBattle=false;}
 }
 void LayoutCatch(bool on){
  bool show=on&&!busy&&!p.Held;
  continueBalls.Visible=false;
  ballChoice.Visible=catchNow.Visible=show;
  if(!show)return;
#if FOURTH
  if(compact)exportNow.SetBounds(ClientSize.Width-121,3,113,33);
#endif
  RefreshLiveBalls();
  bool canCatch=catchInBattle&&ballCodes!=null&&ballCodes.Length>0;
  ballChoice.Enabled=catchNow.Enabled=canCatch;
  int x=exportNow.Left-(compact?212:242);
  continueBalls.SetBounds(x-109,exportNow.Top,106,exportNow.Height);
  ballChoice.SetBounds(x,compact?3:15,compact?98:114,32);
  catchNow.SetBounds(ballChoice.Right+6,exportNow.Top,compact?102:112,exportNow.Height);
#if FOURTH
  if(advancePicker.Visible){
   int left=compact?8:x-353;
   bool label=continueBalls.Left-left>=232;
   advanceLabel.Visible=label;
   advanceLabel.Left=left;advancePicker.Left=left+(label?78:0);
   advancePicker.Width=Math.Min(154,Math.Max(94,continueBalls.Left-advancePicker.Left-6));
   x=left;
  }
#endif
  trainerInfo.Width=Math.Max(0,Math.Min(x,continueBalls.Left)-trainerInfo.Left-8);
  if(trainerInfo.Width<90)trainerInfo.Visible=false;
  continueBalls.BringToFront();ballChoice.BringToFront();catchNow.BringToFront();
 }
 void StartCatch(){
  if(!p.Live||busy||p.Held||ballChoice.SelectedIndex<0||ballCodes==null||ballChoice.SelectedIndex>=ballCodes.Length)return;
  int type=ballCodes[ballChoice.SelectedIndex];
  bool again=false;
  const string label="正在捕捉";
#if FOURTH
  cancel=new CancellationTokenSource();
  var token=cancel.Token;
  Run(label,()=>BallCapture.Run(p,type,again,token,s=>BeginInvoke((Action)(()=>{
   if(busy){progressLine=s;ShowProgress();}
  }))),s=>{
   bool success=s.StartsWith("捕捉成功");
   if(success){ResetValues();SetAvailable(false);completedHint=s;}
   Note(s,!success&&!s.StartsWith("已停止"));
  });
#else
  catchCancel=new CancellationTokenSource();
  var active=catchCancel;
  string status=null;
  Work(label,()=>{
   try{status=BallCapture.Run(p,type,again,active.Token,Report);}
   catch(OperationCanceledException){status="已停止捕捉，已交还操作。";}
  },()=>{
   bool success=status.StartsWith("捕捉成功");
   if(success){Clear();resultNote=status;}
   Note(status,!success&&!status.StartsWith("已停止"));
   Log(status);
  },true);
#endif
 }
}

