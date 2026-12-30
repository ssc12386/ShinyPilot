using System;
using System.Windows.Forms;
using System.IO;
using System.Linq;
using System.Drawing;
static class Odds {
 public static double Fishing(int streak,bool charm){
   return 1-Math.Pow(4095.0/4096,1+Math.Min(20,streak)*2+(charm?2:0));
 }
 public static double Forced(int level,int encounter,bool charm,bool boost){
   double target=Math.Ceiling((Math.Min(100,level)*6+Math.Max(0,Math.Min(level-100,100))*2+Math.Max(level-200,0))/100.0);
   int checks=1+(charm?2:0)+(boost||encounter%5==0?4:0)+(encounter==50?5:encounter==100?10:0);
   return 1-Math.Pow(1-target/10000,checks);
 }
}
class ChainForm:UI {
 CheckBox charm;
 Label chance;
 bool nav;
 RadarPanel45 radarPanel;
 Label navStatus28;
 bool applyingLevel28;
 int manualLevel28;
 bool fromGame28;
 internal void ClearObservation28(string why){
    if(radarPanel!=null)radarPanel.InvalidateLive(why);
    if(navStatus28==null||navStatus28.IsDisposed)return;
    if(fromGame28)SetNavLevel28(manualLevel28);
    fromGame28=false;
    navStatus28.Text=why;
 }
 void SetNavLevel28(int n){
    applyingLevel28=true;
    try{research.Value=n;}
    finally{applyingLevel28=false;}
 }
 internal void ShowNav28(DexNav28.Reading value){
    if(navStatus28==null||navStatus28.IsDisposed)return;
    if(!value.LevelKnown||value.Level<0||value.Level>research.Maximum){
       ClearObservation28(value.Note);
       return;
    }
    if(!fromGame28)manualLevel28=(int)research.Value;
    fromGame28=true;
    SetNavLevel28(value.Level);
    navStatus28.Text=value.Note;
 }
 void AttachNav28(Action read){
    if(read==null)return;
    ClientSize=new Size(ClientSize.Width,560);
    navStatus28=L(this,"下屏打开图鉴导航后读取。本次读数不改变连锁数。",24,443,411,100,13);
    navStatus28.Name="navReading";
    B(this,"读取现场",450,467,141,39,read,true).Name="navRead";
 }
 void ShowOdds(){
   if(chance==null)return;
   int n=chain+1;
   if(!nav){
      chance.Text="已连续钓起 "+chain+" 次   ·   闪光率约 "+Odds.Fishing(chain,charm.Checked).ToString("P3")+"\r\n20 连锁达到上限。此处不含咬钩率和钓到目标种类的概率。";
      return;
   }
   if(n>100){chance.Text="超过 100 次的计数方式未核对，暂停估算。";return;}
   chance.Text="下次第 "+n+" 遇   ·   强制闪光率 "+Odds.Forced(level,n,charm.Checked,false).ToString("P3")+
     (n%5==0?"   已计入第 5 次加成":"   获额外加成时 "+Odds.Forced(level,n,charm.Checked,true).ToString("P3"))+
     "\r\n仅列出导航附加判定，不含普通野生闪光率。";
 }
 int chain,level;
 bool stopped;
 string path;
 Label counter,state;
 NumericUpDown research;
 void RefreshCount(){
    counter.Text=chain.ToString("D2")+"  连锁";
    state.Text=stopped?"已暂停 · 原目标保留":"手动记录中";
    state.ForeColor=stopped?Color.Firebrick:Green;
    ShowOdds();
    if(radarPanel!=null)radarPanel.Changed();
    File.WriteAllText(path,chain+" "+(fromGame28?manualLevel28:level)+" "+(stopped?1:0));
 }
 public ChainForm(Route r,Save save,Action<Action<State>> readLive=null,string bank=null,Action readNav=null){
    bool radar=r.Kind=="宝可追踪",dex=r.Kind=="图鉴导航";
    nav=dex;
    bool fishing=r.Kind=="连锁钓鱼";
    Text=fishing?r.Kind:r.Kind+"   ·   "+r.Title;ClientSize=new Size(622,radar?583:483);
    FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;
    L(this,fishing?r.Kind:r.Title+"   /   "+r.Kind,22,14,380,40,21,true);
    state=L(this,"",410,14,200,40,15,true);
    string place=fishing?(String.IsNullOrEmpty(bank)?"以游戏内 Y 快捷栏和钓点为准":bank+"  ·  以游戏内 Y 快捷栏为准"):r.Place;
    L(this,place+"    "+DB.Titles[r.V],23,57,566,28).ForeColor=Muted;
    bool automatic=fishing&&save!=null&&save.Player!=null&&Hunt.ChainMethod28(r,r.V,save.Player.Language,bank);
    string instructions=automatic?Hunt.ShoreHint28(r.V)+" 单竿选帧会保留战斗。下方的连续钓鱼会在核实普通单只后逃跑。":r.Hint;
    L(this,instructions,23,94,570,61).TextAlign=ContentAlignment.TopLeft;
    Directory.CreateDirectory(DB.Store);
    path=Path.Combine(DB.Store,"chain-"+DB.Games[r.V]+"-"+(save==null?0:save.Player.Id)+"-"+r.Number+"-"+Route.All.IndexOf(r)+".txt");
    if(File.Exists(path)){
      var q=File.ReadAllText(path).Split(' ');
      if(q.Length==3){int.TryParse(q[0],out chain);int.TryParse(q[1],out level);stopped=q[2]=="1";}
    }
    if(chain<0||chain>99999)chain=0;if(level<0||level>999)level=0;
    counter=L(this,"",23,164,172,52,23,true);
    B(this,"成功 +1",188,166,104,42,()=>{if(stopped)throw new Exception("已暂停。请核实后恢复或重开。");if(chain>=99999)throw new Exception("已达到计数上限。");chain++;RefreshCount();},true);
    B(this,"暂停 / 恢复",306,166,126,42,()=>{stopped=!stopped;RefreshCount();});
    B(this,"断链 · 重开",446,166,145,42,()=>{chain=0;stopped=false;RefreshCount();});
    RefreshCount();
    L(this,fishing?(automatic?"上方仅手动计数。连钓会另外统计，不改动手动记录。":"上方仅手动计数。每次只试钓一竿，保留战斗。"):"上方仅手动计数。遇到闪光或不确定时，先按 F6 暂停游戏。",24,227,577,35,13).ForeColor=Muted;
    if(!radar){
      if(dex){
        L(this,"搜索等级",24,283,94,32);
        research=Put(this,new NumericUpDown{Maximum=999,Value=level},130,286,108,30);
        research.ValueChanged+=(s,e)=>{
           level=(int)research.Value;
           if(applyingLevel28){ShowOdds();return;}
           fromGame28=false;
           if(navStatus28!=null)navStatus28.Text="已改用手填搜索等级。";
           RefreshCount();
        };
        L(this,"搜索等级与连锁独立，按游戏下屏填写。",255,277,336,46);
      }
      charm=Put(this,new CheckBox{Text="闪耀护符",Checked=save!=null&&save.HasCharm},24,326,120,32);
      L(this,save==null?"未导入存档，请自行勾选。":"已按存档初始化，可手动更正。",158,326,423,32);
      if(!dex)L(this,"成功钓起后再 +1。漏竿、移动或过早收竿时，请核对是否断链。",24,278,570,36);
      chance=L(this,"",24,362,581,88,14,true);chance.ForeColor=Blue;
      charm.CheckedChanged+=(s,e)=>ShowOdds();ShowOdds();
      if(dex)AttachNav28(readNav);
      return;
    }
    radarPanel=new RadarPanel45(this,r,save,readLive,()=>chain,()=>stopped,n=>{chain=n;RefreshCount();});
 }
}
