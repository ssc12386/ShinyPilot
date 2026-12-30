using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using System.Windows.Forms;

partial class Pilot {
 public string[] Walk(string key,int duration,int idle,CancellationToken token){
  token.ThrowIfCancellationRequested();
  var answer=Call("WALK "+key+" "+duration+" "+idle).Split(' ');
  token.ThrowIfCancellationRequested();
  return answer;
 }
 public void ToDaycare(int expected,bool pickup,CancellationToken token){
  int x=Game.Johto?365:555,z=Game.Johto?411:649;
  if(!pickup){x+=Game.Johto?1:-2;if(Game.Johto)z++;}
  var status=Walk("none",0,12,token);
  int blocked=0;
  for(int i=0;i<32;i++){
   int map=int.Parse(status[0]),dx=x-int.Parse(status[1]),dz=z-int.Parse(status[2]);
   Require(map==(Game.Johto?38:433)&&Math.Abs(dx)+Math.Abs(dz)<=12,"请在站位图所示的培育屋门前操作。未继续走动。");
   Require(int.Parse(status[3])==expected,"队伍数量发生变化，已停止。");
   if(dx==0&&dz==0){
    if(pickup)Walk("up",3,20,token);
    return;
   }
   string key=(!pickup&&dz!=0)||dx==0?(dz>0?"down":"up"):dx>0?"right":"left";
   var prior=status;
   status=Walk(key,8,21,token);
   if(Game.Johto&&status[1]==prior[1]&&status[2]==prior[2]){
    // Close a trainer call or an interrupted dialogue without accepting a choice.
    if(++blocked>=2)status=Walk("B",4,25,token);
   }else blocked=0;
  }
  throw new InvalidDataException("未能到达目标位置，请检查是否有障碍。");
 }
 internal StarterTarget ReadHatching(int slot,CancellationToken token){
  // The game rewrites the encrypted record during the hatching cutscene.
  // Accept only two matching, checksum-valid samples. Do not press any key while sampling.
  string previous=null;
  for(int i=0;i<25;i++){
   token.ThrowIfCancellationRequested();
   string raw=Call("MEMBER "+slot);
   if(raw!="-"&&raw==previous){
    try{return Starter.ReadParty(raw);}
    catch(InvalidDataException){if(i==24)throw;}
   }
   previous=raw;token.WaitHandle.WaitOne(45);
  }
  throw new InvalidDataException("孵化期间队伍数据未稳定，已停止并保留当前状态。");
 }
 public void Hatch(StarterTarget egg,int index,CancellationToken token,Action<string> report){
  Require(egg.Egg&&index>=0&&index<6,"无可孵化的蛋。");
  var info=Walk("B",4,16,token);int start=int.Parse(info[1]),map=int.Parse(info[0]),dir=1,stuck=0,prior=start;
  int last=-1;
  for(int n=0;n<6000;n++){
   token.ThrowIfCancellationRequested();
   string raw=Call("MEMBER "+index);
   if(raw!="-"){
    StarterTarget actual;
    try{actual=Starter.ReadParty(raw);}
    catch(InvalidDataException){actual=ReadHatching(index,token);}
    Require(actual.Species==egg.Species&&actual.Pid==egg.Pid&&actual.Ivs==egg.Ivs,"队伍中对应位置的宝可梦已改变，停止孵化。");
    if(!actual.Egg){
     for(int k=0;k<34;k++)Walk("B",3,29,token);
     var final=ReadHatching(index,token);
     Require(!final.Egg&&final.Pid==egg.Pid&&final.Species==egg.Species&&final.Ivs==egg.Ivs,"孵化后队伍不符，已停止。");
     return;
    }
    if(actual.Cycles!=last){last=actual.Cycles;report("正在孵化 "+egg.Name+"，剩余孵化周期 "+last);}
   }
   int x=int.Parse(info[1]);
   Require(int.Parse(info[0])==map&&Math.Abs(x-start)<=11,"已离开孵化区域，停止移动。");
   if(x>=start+4)dir=-1;else if(x<=start-4)dir=1;
   if(x==prior){stuck++;dir=-dir;}else stuck=0;
   if(stuck>90)throw new InvalidDataException("无法继续移动，蛋已保留。请在开阔处孵化。");
   prior=x;
   // The hatch text may still be closing for the previous egg. Retry a
   // bounded walk periodically, otherwise tapping B keeps us stuck forever.
   if(stuck>2&&stuck%4!=0)info=Walk("B",4,35,token);
   else info=Call("STRIDE "+start+" "+map+" "+(dir>0?"right":"left")).Split(' ');
  }
  throw new InvalidDataException("达到自动行走上限，请查看已领取的蛋。");
 }
}
partial class Window {
 CheckBox hatchEgg,collectEgg;
 ActionButton eggPlan;
 StarterTarget[] bookedEggs;
 bool HasPlan(StarterTarget first){
  return first!=null&&bookedEggs!=null&&bookedEggs[0]==first&&collectEgg.Checked;
 }
 void SyncEggPlan(StarterTarget selected){
  eggPlan.Visible=ShowingFilters&&page==2&&position!=null&&position.Mode==Kind.Generate&&position.TimedLab;
  eggPlan.Enabled=!busy&&selected!=null&&selected.Scheduled&&selected.Unavailable==null&&position!=null&&position.Team<5;
  eggPlan.Text=HasPlan(selected)?"管理蛋 ×"+bookedEggs.Length:"追加目标蛋";
 }
 // Only one Continue is used. Keep the initial selection separate from
 // the list of later MT draws so sorting cannot move the first egg.
 void EditEggPlan(){
  if(busy||position==null||!position.TimedLab||position.Mode!=Kind.Generate||table.SelectedIndices.Count!=1)return;
  var first=matches[table.SelectedIndices[0]];
  int max;
  Pilot.Require(first.Unavailable==null,first.Unavailable);
  max=FrameLimit();
  int limit=5-position.Team;
  Pilot.Require(limit>0,"队伍至少要有两个空位才能追加目标蛋。");
  var chosen=new SortedDictionary<int,StarterTarget>();
  if(HasPlan(first))foreach(var t in bookedEggs.Skip(1))chosen.Add(t.Advance,t);
  var include=Conditions(true);
  int natureIndex=nature.SelectedIndex-1;
  using(var d=Popup("追加目标蛋",706,532))
  using(var timer=new System.Windows.Forms.Timer{Interval=25}){
   d.Name="eggPlan";
   Caption(d,"首颗  "+first.Name+"  "+first.ShineMark+first.Pid.ToString("X8")+"    "+first.At.ToString("HH:mm:ss")+"  ·  种子 "+first.ContinueSeed.Value.ToString("X8"),16,8,674,32,true);
   Caption(d,"只读档一次。后续帧从 0 起算，按帧数依次领取。领蛋时核对「筛选条件」中的六项个体值范围。",16,39,674,26);
   var shinyOnly=new CheckBox{Name="followShiny",Text=ShineLabel,Checked=shiny.Checked};
   var apply=new CheckBox{Text="沿用种类、性别、性格和特性",Checked=true};
   shinyOnly.SetBounds(18,69,95,30);apply.SetBounds(121,69,289,30);d.Controls.AddRange(new Control[]{shinyOnly,apply});
   var list=new ListView{Name="followList",ShowItemToolTips=true,View=View.Details,CheckBoxes=true,MultiSelect=false,
    FullRowSelect=true,HideSelection=false,HeaderStyle=ColumnHeaderStyle.Nonclickable,UseCompatibleStateImageBehavior=false};
   list.SetBounds(16,106,674,262);
   list.Columns.Add("后续帧",100);list.Columns.Add("宝可梦",156);list.Columns.Add("性别",56);
   list.Columns.Add("性格",70);list.Columns.Add("特性",122);list.Columns.Add("PID",110);
   d.Controls.Add(list);
   var summary=Caption(d,"",16,373,674,29,true);
   var help=Caption(d,"",16,403,674,28);
   var status=Caption(d,"",16,434,674,26);
   var rows=new List<StarterTarget>();
   IEnumerator<StarterTarget> stream=null;
   bool loading=false,done=false,updating=false;
   int pageStart=0,scanned=0;
   const int size=100;
   Action render=null,reset=null;
   var back=Btn(d,"",()=>{pageStart-=size;render();});back.Text="上一页";back.SetBounds(477,67,99,34);
   var next=Btn(d,"",()=>{pageStart+=size;render();});next.Text="下一页";next.SetBounds(586,67,104,34);
   var clear=Btn(d,"",()=>{chosen.Clear();render();});clear.Text="清空追加";clear.Name="clearFollow";clear.SetBounds(16,473,117,40);
   var cancelPlan=Btn(d,"",d.Close);cancelPlan.Text="取消";cancelPlan.SetBounds(444,473,95,40);d.CancelButton=cancelPlan;
   var save=Btn(d,"",()=>{
    if(first.Unavailable!=null){help.Text=first.Unavailable;return;}
    bookedEggs=chosen.Count==0?null:new[]{first}.Concat(chosen.Values).ToArray();
    if(bookedEggs!=null)collectEgg.Checked=true;
    d.DialogResult=DialogResult.OK;
   },true);
   save.Text="确认选择";save.Name="saveFollow";save.SetBounds(548,473,142,40);
   Action update=()=>{
    bool gap=chosen.Count>0&&chosen.Keys.Last()>=chosen.Count;
    bool phone=gap&&position.Game.Johto&&phoneRow==0;
    summary.Text="已选 "+(1+chosen.Count)+" / "+(1+limit)+" 颗    "+(chosen.Count==0?"首颗已保留":"后续帧  "+string.Join("、",chosen.Keys));
    help.Text=first.Unavailable??(phone?"跨帧领取会自动选择可用的电话联系人，也可在选项里指定。":
     gap&&!position.Game.Johto?"跨帧领取时，请在读档前将宝可表切换到抛硬币。":
     position.Everstone?"不变之石可能多消耗随机数。若越过所选蛋，将保留已领取的蛋并停止。":"勾选想要的蛋，再点确认选择。已选的蛋会保留在其他页。");
    save.Enabled=first.Unavailable==null;
   };
   render=()=>{
    if(rows.Count<=pageStart+size&&!done){
     loading=true;back.Enabled=next.Enabled=false;list.Enabled=false;timer.Start();return;
    }
    loading=false;timer.Stop();list.BeginUpdate();updating=true;
    try{
     list.Items.Clear();
     foreach(var t in rows.Skip(pageStart).Take(size)){
      var item=new ListViewItem(new[]{t.Advance.ToString("N0"),t.ShineMark+t.Name,t.Gender,t.Nature,
        DisplayDex.AbilityName(DisplayDex.Ability(t),false),t.Pid.ToString("X8")}){Tag=t,Checked=chosen.ContainsKey(t.Advance)};
      item.ToolTipText=t.ShineName+"   "+t.ShineValues;
      list.Items.Add(item);
     }
    }finally{updating=false;list.EndUpdate();}
    list.Enabled=true;back.Enabled=pageStart>0;next.Enabled=rows.Count>pageStart+size;
    status.Text=rows.Count==0?"当前范围没有匹配的后续蛋。可放宽条件，或返回主界面调整最大帧数。":
      "第 "+(1+pageStart/size)+" 页    已检查 "+scanned.ToString("N0")+" / "+max.ToString("N0")+" 帧";
    update();
   };
   list.ItemCheck+=(o,e)=>{
    if(updating)return;
    var row=(StarterTarget)list.Items[e.Index].Tag;
    if(e.NewValue==CheckState.Checked){
     if(!chosen.ContainsKey(row.Advance)&&chosen.Count>=limit){
      e.NewValue=CheckState.Unchecked;help.Text="队伍空位不足。请先取消一颗已选的蛋。";return;
     }
     chosen[row.Advance]=row;
    }else chosen.Remove(row.Advance);
    update();
   };
   timer.Tick+=(o,e)=>{
    if(first.Unavailable!=null){timer.Stop();update();return;}
    if(!loading)return;
    try{
     int scanBudget=4096;
     while(scanBudget-->0&&rows.Count<=pageStart+size){
      if(!stream.MoveNext()){done=true;break;}
      var t=stream.Current;scanned++;
      if(shinyOnly.Checked&&!t.AcceptsShine(shinyChoice))continue;
      if(apply.Checked&&((natureIndex>=0&&t.Pid%25!=natureIndex)||(include!=null&&!include(t))))continue;
      rows.Add(t);
     }
     if(done||rows.Count>pageStart+size)render();
     else status.Text="正在检查后续蛋  "+scanned.ToString("N0")+" / "+max.ToString("N0");
    }catch(Exception ex){timer.Stop();save.Enabled=false;status.Text=ex.Message;}
   };
   reset=()=>{
    if(stream!=null)stream.Dispose();
    stream=position.FollowingEggs(first,max).GetEnumerator();
    rows.Clear();pageStart=scanned=0;done=false;update();render();
   };
   apply.CheckedChanged+=(o,e)=>reset();shinyOnly.CheckedChanged+=(o,e)=>reset();
   reset();
   try{d.ShowDialog(this);}finally{timer.Stop();stream.Dispose();}
  }
  Sync();
 }

 int[] eggSelection=new int[0];
 bool fixingEggSelection;
 void TargetSelectionChanged(){
  if(fixingEggSelection||filling||!layoutReady)return;
  if(position!=null&&position.Mode==Kind.Generate&&table.MultiSelect){
   int slots=6-position.Team;
   if(table.SelectedIndices.Count>slots){
    fixingEggSelection=true;
    try{
     table.SelectedIndices.Clear();
     foreach(int i in eggSelection)
      if(i<table.VirtualListSize&&table.SelectedIndices.Count<slots)table.Items[i].Selected=true;
    }finally{fixingEggSelection=false;}
    Sync();
    Note("队伍只有 "+slots+" 个空位，请取消一个已选目标后再选择。",true);
    return;
   }
   eggSelection=table.SelectedIndices.Cast<int>().ToArray();
  }
  Sync();
 }
 void BuildEggControls(){
  hatchEgg=new CheckBox{Text="自动孵化",Font=Skin.Font(10)};
  collectEgg=new CheckBox{Text="按个体值范围自动领蛋",Font=Skin.Font(10)};
  Controls.Add(hatchEgg);Controls.Add(collectEgg);
  eggPlan=Btn(this,"",EditEggPlan);eggPlan.Visible=false;
  collectEgg.CheckedChanged+=(o,e)=>{if(!collectEgg.Checked)bookedEggs=null;if(layoutReady)Sync();};
  tips.SetToolTip(eggPlan,"先选一颗预约蛋，再勾选同一次读档后的目标。无需重复读档。");
  tips.SetToolTip(collectEgg,"按住 Ctrl 可多选目标。预约时选中首颗后点「追加目标蛋」。可在「筛选条件」调整六项个体值范围。");
  tips.SetToolTip(hatchEgg,"领取后在原地附近左右行走，请确保有空地。");
 }
 bool CanHatch {get{return page==2||page==1&&special.SelectedIndex<=0&&SelectedEncounter!=null&&SelectedEncounter.Egg;}}
 bool AutoHatch {get{return CanHatch&&hatchEgg.Checked;}}
 void EggControls(int x,int y,int width){
  hatchEgg.Visible=CanHatch;
  collectEgg.Visible=page==2;
  if(page==2){
   eggPlan.SetBounds(x+288,y+145,Math.Min(142,width-398),35);
   collectEgg.SetBounds(x+173,y+1,199,32);hatchEgg.SetBounds(x+width-104,y+145,104,33);
  }else hatchEgg.SetBounds(x+width-104,y+145,104,33);
 }
 void QueueEggs(HuntPosition first,StarterTarget[] targets,bool hatch,int max,string profile,CancellationToken token,Func<StarterTarget,bool> pickupFilter){
  first.CheckEggQueue(targets,max,token);
  var received=new List<StarterTarget>();
  var current=first;
  for(int i=0;i<targets.Length;i++){
   var requested=targets[i];var row=requested;
   var started=DateTime.Now;
   int eggRetries=0;
   string stage="第 "+(i+1)+" / "+targets.Length+" 颗  ·  "+requested.Pid.ToString("X8")+"  ·  ";
   Action<string> show=msg=>{if(msg.StartsWith("RETRY "))eggRetries++;UpdateProgress(msg,stage);};
   try{
   token.ThrowIfCancellationRequested();
   if(i>0){
    for(int k=0;k<14;k++)p.Walk("B",3,20,token);
    p.ToDaycare(first.Team+i,false,token);
    current=HuntPosition.Calibrate(p,Kind.Egg,0,token,Progress);
    Pilot.Require(current.Mode==Kind.Generate&&current.Team==first.Team+i&&first.SameBreeders(current),"培育屋状态已变化，已保留已领取的蛋。");
    int count;
    // Re-read the actual stream after each pickup. Never search past
    // the selected distance for a replacement, even for an identical shiny.
    int span=requested.Advance+1;
    var rows=current.Search(span,false,-1,-1,-1,0,0,token,out count,v=>v.OriginalPid==requested.OriginalPid&&v.Matches(requested));
    Pilot.Require(rows.Count>0,"下一颗选定的蛋已不在搜索范围，停止队列。");
    row=rows[0];
   }
   current.PhoneRow=first.PhoneRow;current.Natural=first.Natural;
   Progress("正在生成第 "+(i+1)+" / "+targets.Length+" 颗蛋");
   current.Hit(p,row,token,show);
   Pilot.Require(current.Received.OriginalPid==requested.OriginalPid&&current.Received.Matches(requested),"生蛋结果和所选目标不符，已停止。");
   show("正在前往培育屋领取目标蛋");
   p.ToDaycare(current.Team,true,token);
   var pickup=HuntPosition.Calibrate(p,Kind.Egg,0,token,Progress);
   Pilot.Require(pickup.Mode==Kind.Egg&&pickup.Team==current.Team&&first.SameBreeders(pickup)&&pickup.EggSeed==requested.OriginalPid,"待领蛋发生变化，已停止。");
   pickup.Natural=first.Natural;
   var target=pickup.EarliestPickup(requested,max,pickupFilter,token);
   pickup.Hit(p,target,token,show);
   p.ExportSpecies=pickup.Received.Species;
   string source="目标蛋 "+(i+1)+" / "+targets.Length+"    待领 PID "+requested.OriginalPid.ToString("X8");
   if(first.TimedLab)source+="    预约 "+targets[0].At.ToString("yyyy-MM-dd HH:mm:ss")+
      "    初始种子 "+targets[0].ContinueSeed.Value.ToString("X8")+"    延迟 "+targets[0].Advance+
      (i==0?"    首颗":"    后续帧 "+requested.Advance);
   else source+="    生蛋帧 "+requested.Advance;
   Journal.Save(p,pickup,target,profile,eggRetries,DateTime.Now-started,source);
   received.Add(pickup.Received);
   Progress("已核对第 "+(i+1)+" / "+targets.Length+" 颗蛋");
   }catch(Exception ex){
    Journal.Incomplete(p,current,requested,profile,eggRetries,DateTime.Now-started,ex);throw;
   }
  }
  // Walking can generate another daycare egg, consuming later MT candidates.
  // Finish the selected pickups before walking any of them to hatch.
  if(hatch)for(int i=0;i<received.Count;i++){
   int slot=first.Team+i;
   string hatchLabel="第 "+(i+1)+" / "+received.Count+" 颗  ·  "+received[i].Pid.ToString("X8")+"  ·  ";
   p.Hatch(received[i],slot,token,msg=>UpdateProgress(msg,hatchLabel));
   Progress("已核对第 "+(i+1)+" / "+received.Count+" 颗蛋的孵化结果");
   if(p.Call("AUTO_SAVE")=="SAVED")Journal.Save(p,null,null,profile,0,TimeSpan.Zero);
  }
 }
}
