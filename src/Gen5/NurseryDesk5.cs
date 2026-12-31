#if GEN345
using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Drawing;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

partial class Window {
 bool makeEgg5=true,hatchEgg5;
 int eggCount5=1;
 sealed partial class PilotWorkspace {
  void NurseryCount(){
   if(app.busy)return;
   var m=Menu();
   int free=ReadyHere&&app.h!=null&&app.h.Field!=null?6-app.h.Field.Count:5;
   for(int n=1;n<=5;n++){
    int k=n;
    Add(m.Items,(k==1?"领取 1 颗":"连续领取 "+k+" 颗")+(k>free?"（空位不足）":""),
      ()=>{app.eggCount5=k;if(k>1)app.makeEgg5=true;app.Sync();Invalidate();},
      app.eggCount5==k,k<=free);
   }
   Pop(m);
  }
  void NurserySwitch(string label,int x,int width,bool on,Action toggle){
   bool enabled=!app.busy;
   bool hover=Hit(label,x,446,width,37,()=>{toggle();app.Sync();Invalidate();},enabled);
   DrawCheck(label,x,446,width,37,on,enabled,hover);
  }
  void NurseryOptions(){
   NurserySwitch("自动生蛋",53,115,app.makeEgg5,()=>{
    app.makeEgg5=!app.makeEgg5;
    if(!app.makeEgg5)app.eggCount5=1;
   });
   bool hover=Hit("领取数量",240,446,129,37,NurseryCount,!app.busy);
   Box(240,447,129,35,White,6,hover?Amber:Line);
   TextAt("领 "+app.eggCount5+" 颗",250,446,84,37,14,Ink,true,1);
   Art("ChevronDownmuted",341,458,15,15);
  }
  void NurseryHeader(){
   Box(53,234,316,41,Selected,6,0xffdf83);
   TextAt("培育屋 · 生蛋与领取",66,234,290,41,14,Ink,true);
  }
 }
 void HatchParty5(){
  if(!p.Live||busy||p.Held||p.NewGame)return;
  Clear();
  Hunt.EggResult state=null;
  Work("正在检查队伍里的蛋",()=>{
   h.Report=Report;
   state=h.HatchCurrent();
  },()=>ShowEggResult5(state,true),true);
 }
 void ShowEggResult5(Hunt.EggResult state,bool inParty){
  ready=false;nearPage=null;actuals.Clear();expanded=false;moreWild=false;
  if(state.Last!=null)h=state.Last;
  if(state.Taken.Count>0){
   InstallNearRows(new List<Target>(state.Taken));
   p.ExportSpecies=state.Taken.Last().P.Species;
   foreach(var item in state.Taken)Log((inParty?"队伍孵化  ":"领蛋  ")+item.P.Pid.ToString("X8")+"  "+item.P.Summary);
  }else Clear();
  if(state.Failure!=null){
   resultNote=state.Detail??state.Failure.Message;Note(resultNote,!(state.Failure is OperationCanceledException));
   Log("培育屋已暂停  "+resultNote);return;
  }
  resultNote=(inParty?"":("已领取 "+state.Taken.Count+" 颗"+(state.Hatched>0?"，":"")))+
    (state.Hatched>0?"已孵化 "+state.Hatched+" 颗":"")+"。请用「一键导出」保存进度。";
  Note(resultNote);ds.Focus();System.Media.SystemSounds.Exclamation.Play();
  // Unified Spec 5.6: Prompt ONLY after formally receiving & verifying target egg(s).
  if(!inParty&&state.Taken.Count>0&&state.Hatched==0&&!hiddenEmulator&&p.Live){
   if(MessageBox.Show(this,"已正式领到并核实目标蛋！\r\n是否立即一键孵化？","一键孵化",
     MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes){
    HatchParty5();
   }
  }
 }
 void ExecuteEgg5(Target selected){
  if(!ready||busy||!p.Held||!h.EggMode)return;
  var original=h;var page=nearPage;
  int count=eggCount5;bool hatch=false; // Never auto-hatch silently; prompt after receipt.
  int free=6-original.Field.Count;
  if(count>free){Note("队伍只剩 "+free+" 个空位，请减少领取数量。",true);return;}
  var rule=Criteria().Copy();
  if(!rule.Allow(selected)){Note("筛选条件已改变，请重新筛选目标蛋。",true);return;}
  var first=original.ChooseEgg(page,selected,rule);
  bool allow=first.Clock!=null||preferSeeds&&original.EggClockAvailable;
  var queue=new List<Hunt.EggTicket>{first};
  bool perEgg=false;
  if(count>1&&allow){
   using(var dialog=new NurseryQueue5(original,queue,count,rule,hatch)){
    if(dialog.ShowDialog(this)!=DialogResult.OK){Note("已取消领取，保留原目标。");return;}
   }
  }else if(count>1){
   var choice=EggModeDialog5(count,hatch);
   if(choice!=DialogResult.Yes&&choice!=DialogResult.No){Note("已取消领取，保留原目标。");return;}
   perEgg=choice==DialogResult.Yes;
  }else if(first.Clock!=null){
   string hint=
    "仅调整模拟器时钟。需要保留新进度时，工具会先在工作副本内保存。";
   hint+="\n原存档保持不变。"+(hatch?"领取后自动孵化，同行的蛋也可能孵化。":"");
   if(MessageBox.Show(this,hint,"领取 "+count+" 颗蛋",MessageBoxButtons.OKCancel,
       MessageBoxIcon.Information,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return;
  }
  if(h!=original||!p.Held||!ready||busy||Selected()!=selected||!p.Live){Note("读取点已改变，请重新选择目标蛋。",true);return;}
  Hunt.EggResult state=null;
  foreach(var item in queue)Log("已选目标蛋 "+item.Goal.P.Pid.ToString("X8")+"  "+item.Goal.P.Summary);
  Work("正在领取目标蛋",()=>{
   state=perEgg?original.TakeChosenEggs5(queue,count,hatch,false,()=>stopRequested,SelectLiveEgg5):
    original.TakeEggs(queue,count,hatch,allow,()=>stopRequested);
  },()=>ShowEggResult5(state,false),true);
 }
}

// Later eggs have different inheritance. Each set of rows is recalculated
// for the previous selection. Browsing this dialog never touches the DS.
sealed partial class NurseryQueue5:Form {
 readonly Hunt source;
 readonly List<Hunt.EggTicket> queue;
 readonly Filter filter;
 readonly int count;
 readonly bool hatch;
 readonly Label title=new Label(),prior=new Label(),status=new Label();
 readonly DataGridView grid=new DataGridView();
 readonly Button next=new Button(),back=new Button(),stop=new Button();
 readonly CancellationTokenSource cancel=new CancellationTokenSource();
 Hunt.NearPage current;
 bool pending;
 internal NurseryQueue5(Hunt h,List<Hunt.EggTicket> selected,int quantity,Filter f,bool hatchAfter){
  source=h;queue=selected;count=quantity;filter=f;hatch=hatchAfter;
  Name="eggQueue5";Text="连续领取目标蛋";BackColor=Color.White;ForeColor=Skin.C(0x24262b);
  Font=Skin.Font(10);AutoScaleMode=AutoScaleMode.None;ShowInTaskbar=false;
  StartPosition=FormStartPosition.CenterParent;FormBorderStyle=FormBorderStyle.FixedDialog;
  MinimizeBox=MaximizeBox=false;ClientSize=new Size(865,510);
  title.Font=Skin.Font(13,true);title.SetBounds(23,15,816,32);
  prior.SetBounds(24,50,816,29);prior.ForeColor=Skin.C(0x465266);prior.AutoEllipsis=true;
  grid.Name="eggChoices";grid.SetBounds(24,88,817,276);grid.BackgroundColor=Color.White;
  grid.BorderStyle=BorderStyle.None;grid.CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal;
  grid.ColumnHeadersBorderStyle=DataGridViewHeaderBorderStyle.None;
  grid.GridColor=Skin.C(0xe2e4e8);grid.ReadOnly=true;grid.MultiSelect=false;
  grid.RowHeadersVisible=grid.AllowUserToAddRows=grid.AllowUserToDeleteRows=grid.AllowUserToResizeRows=false;
  grid.AllowUserToResizeColumns=false;grid.SelectionMode=DataGridViewSelectionMode.FullRowSelect;
  grid.ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
  grid.ColumnHeadersHeight=33;grid.RowTemplate.Height=30;grid.EnableHeadersVisualStyles=false;
  grid.ColumnHeadersDefaultCellStyle.BackColor=Skin.C(0x24262b);
  grid.ColumnHeadersDefaultCellStyle.ForeColor=Color.White;
  grid.ColumnHeadersDefaultCellStyle.Alignment=DataGridViewContentAlignment.MiddleCenter;
  grid.DefaultCellStyle.Alignment=DataGridViewContentAlignment.MiddleCenter;
  grid.AlternatingRowsDefaultCellStyle.BackColor=Skin.C(0xf6f7f9);
  grid.DefaultCellStyle.SelectionBackColor=Skin.C(0xffefbe);
  grid.DefaultCellStyle.SelectionForeColor=ForeColor;
  string[] cols={"种类","PID","异色","性格","性别","特性","HP","攻击","防御","特攻","特防","速度"};
  int[] sizes={109,102,67,80,53,105,43,47,47,47,47,47};
  for(int i=0;i<cols.Length;i++){
   var c=new DataGridViewTextBoxColumn{HeaderText=cols[i],Width=sizes[i],SortMode=DataGridViewColumnSortMode.NotSortable};
   grid.Columns.Add(c);
  }
  grid.CellDoubleClick+=(s,e)=>{if(e.RowIndex>=0&&next.Enabled)next.PerformClick();};
  status.SetBounds(25,373,811,57);status.ForeColor=Skin.C(0x465266);
  back.Name="previousEgg";stop.Name="cancelEggs";next.Name="confirmEgg";
  back.Text="上一步";stop.Text="取消";
  back.SetBounds(24,447,104,39);stop.SetBounds(570,447,104,39);next.SetBounds(687,447,154,39);
  foreach(var b in new[]{back,stop,next}){
   b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderColor=Skin.C(0xdce0e6);b.BackColor=Color.White;
  }
  next.BackColor=Skin.C(0xffcf42);next.FlatAppearance.BorderSize=0;next.Font=Skin.Font(10,true);
  back.Click+=(s,e)=>{if(livePage!=null){MoveLive5(-1);return;}if(!pending&&queue.Count>1){queue.RemoveAt(queue.Count-1);LoadChoices();}};
  next.Click+=(s,e)=>Confirm();stop.DialogResult=DialogResult.Cancel;CancelButton=stop;
  Controls.AddRange(new Control[]{title,prior,grid,status,back,stop,next});
  Shown+=(s,e)=>{if(livePage!=null)ShowLivePage5();else LoadChoices();};
  FormClosing+=(s,e)=>cancel.Cancel();
 }
 protected override void Dispose(bool disposing){if(disposing)cancel.Cancel();base.Dispose(disposing);}
 void Confirm(){
  if(pending||current==null||grid.CurrentRow==null)return;
  var row=(Target)grid.CurrentRow.Tag;
  if(livePage!=null){livePage.Choice=row;DialogResult=DialogResult.OK;Close();return;}
  queue.Add(current.Source.ChooseEgg(current,row,filter));
  if(queue.Count==count){DialogResult=DialogResult.OK;Close();return;}
  LoadChoices();
 }
 async void LoadChoices(){
  if(pending)return;
  pending=true;current=null;grid.Rows.Clear();back.Enabled=next.Enabled=false;
  int i=queue.Count+1;
  title.Text="选择第 "+i+" / "+count+" 颗蛋";
  prior.Text="已选  "+String.Join("    ·    ",queue.Select((q,k)=>(k+1)+"  "+Gen5.Name(q.Goal.P.Species)+"  "+q.Goal.P.Pid.ToString("X8")));
  status.Text="正在按上一颗蛋的领取结果计算可选目标…";
  next.Text=i<count?"选好，继续":"领取 "+count+" 颗"+(hatch?"并孵化":"");
  try{
   var input=queue.ToList();
   var page=await Task.Run(()=>source.NextEggPage(input,filter,()=>cancel.IsCancellationRequested));
   if(cancel.IsCancellationRequested||IsDisposed)return;
   if(page==null||page.Rows.Count==0){status.Text="第 "+i+" 颗未搜索到。请返回选择其他目标，或取消后调整筛选条件。";return;}
   current=page;
   foreach(var row in page.Rows){
    var m=row.P;
    var cells=new object[]{Gen5.Name(m.Species),m.Pid.ToString("X8"),row.Flash,Gen5.Natures[m.Nature],Gen5.Sex[m.Gender],Gen5.Abilities[m.Ability]}
     .Concat(m.IV.Cast<object>()).ToArray();
    grid.Rows[grid.Rows.Add(cells)].Tag=row;
   }
   grid.CurrentCell=grid[0,0];next.Enabled=true;
   status.Text="将按顺序领取已选个体。每颗单独核对，偏差时保留已领进度。\n仅调整模拟器时钟，在工作副本内保存。原存档保持不变。"+(hatch?"同行的蛋也可能孵化。":"");
  }catch(Exception ex){if(!cancel.IsCancellationRequested&&!IsDisposed)status.Text=ex.Message;}
  finally{pending=false;if(!IsDisposed&&!cancel.IsCancellationRequested)back.Enabled=queue.Count>1;}
 }
}
#endif
