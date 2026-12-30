using System;
using System.Drawing;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

// Shared by the two DS engines. Never close the current game on a cancelled or failed export.
partial class Window {
 // Remember the place independently from a paused list. Re-reading the same map
 // keeps the selected filters. Changing location, task or method starts clean.
 int lastFilterMap=-1;
 bool ConfirmSeedChange(bool clock){
  if(InvokeRequired)return (bool)Invoke(new Func<bool>(()=>ConfirmSeedChange(clock)));
  if(IsDisposed||Disposing)return false;
  string text="工具会从导入的存档重新读档，未保存的进度可能丢失。\n"+
    (clock?"自动选择更近的启动时间，只调整模拟器时钟。":"不会改动游戏时间设置或电脑时间。")+
    "\n原存档保持不变。取消后沿用当前读取点。";
  using(var d=new Form{Text="确认反查 Seed",ClientSize=new Size(504,173),Font=Skin.Font(10),ShowInTaskbar=false,
      StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}){
   var hint=new Label{Text=text,Bounds=new Rectangle(20,14,469,84),TextAlign=ContentAlignment.MiddleLeft};
   var no=new Button{Name="keepSeed",Text="沿用当前读取点",DialogResult=DialogResult.Cancel,Bounds=new Rectangle(155,115,157,39)};
   var yes=new Button{Name="confirmSeed",Text=clock?"允许自动调时":"确认反查",DialogResult=DialogResult.Yes,Bounds=new Rectangle(328,115,155,39)};
   d.Controls.AddRange(new Control[]{hint,no,yes});d.AcceptButton=d.CancelButton=no;d.ActiveControl=no;
   return d.ShowDialog(this)==DialogResult.Yes;
  }
 }
#if FOURTH
 ActionButton walkButton;
 bool walkGrass;
 void SetupWalk(){
  walkButton=Btn(this,"",()=>PickGrass(true));
  walkButton.Name="WalkOnGrass";walkButton.Soft=true;
  walkButton.Visible=false;
  tips.SetToolTip(walkButton,"在普通草丛里原地转身遇敌，不需要甜甜香气。");
 }
 void LayoutGrass4(int x,int y,int width,bool small){
  walkButton.Visible=land.Visible;
  walkButton.Enabled=!busy;
  int gap=small?4:7,h=small?34:37;
  int button=small?Math.Max(73,Math.Min(94,(width-147-3*gap)/2)):108;
  int waterWidth=small?55:75;
  int rodWidth=small?Math.Max(88,Math.Min(121,width-2*button-waterWidth-gap*3)):121;
  walkButton.SetBounds(x,y,button,h);
  land.SetBounds(walkButton.Right+gap,y,button,h);
  water.SetBounds(land.Right+gap,y,waterWidth,h);
  rodChoice.SetBounds(water.Right+gap,y+2,rodWidth,h-4);
  if(!small)radioMusic.SetBounds(rodChoice.Right+gap,y,Math.Max(0,Math.Min(220,x+width-rodChoice.Right-gap)),h);
 }
 void PaintGrass4(){
  if(walkButton==null)return;
  bool field=FieldGrass;
  bool move=choice.SelectedIndex==0&&!field;
  land.Symbol=water.Symbol="";
  land.Font=walkButton.Font=water.Font;
  walkButton.Text=T("草丛走动","Grass");
  land.Text=T("甜甜香气","Sweet Scent");
  land.BackColor=move?Skin.Blue:Skin.Sub;
  land.ForeColor=move?Color.White:Skin.Ink;
  walkButton.BackColor=field?Skin.Blue:Skin.Sub;
  walkButton.ForeColor=field?Color.White:Skin.Ink;
  if(field)radioMusic.Visible=false;
 }
 // Only automation-opened move pickers are eligible for restoration.
 string ReleaseReading(bool autoMenu){
  p.ResumeGame();p.Call("STOP");
  return autoMenu?p.Call("LEAVE_SCENT"):"MANUAL";
 }
 void WildMethodChanged(){
  bool held=page==0&&position!=null&&p.Live&&p.Held;
  bool menu=held&&position.Scent;
  ClearTaskFilters();ResetValues();SetAvailable(false);PaintMethod();
  if(held){
   Run("正在切换遇敌方式",()=>ReleaseReading(menu),s=>{
    Note(s=="FIELD"?"已回到打开招式菜单前的位置。":"已恢复手动操作。");
    Arrange();Sync();
   });
  }else{
   if(p.Live&&page==0)Note("已切换遇敌方式。");
   Arrange();Sync();
  }
 }

 bool FieldGrass {get{return page==0&&choice.SelectedIndex==0&&walkGrass;}}
 void PickGrass(bool walk){
  if(busy||page!=0||choice.SelectedIndex==0&&walkGrass==walk)return;
  walkGrass=walk;
  if(radioMusic!=null)radioMusic.Checked=false;
  if(choice.SelectedIndex!=0)choice.SelectedIndex=0;
  else WildMethodChanged();
  if(workspace!=null)workspace.Invalidate();
 }
 List<StarterTarget> localPool;
 bool localOnly;
 void ClearTaskFilters(){
  localPool=null;lastFilterMap=-1;
  minFrame=0;wantedForm=0;powerType=-1;powerMin=30;powerMax=70;
  allowedNature=new int[0];low=new int[6];high=Enumerable.Repeat(31,6).ToArray();
  foreach(var c in rules)if(c!=null&&c.Items.Count>0)c.SelectedIndex=0;
  foreach(var c in new ComboBox[]{ivCount,gender,nature})if(c!=null&&c.Items.Count>0)c.SelectedIndex=0;
  if(shiny!=null)SetShineMode(shiny.Checked?ShineMode.Shiny:ShineMode.All);
  if(species!=null&&species.Items.Count>0)SetAvailable(false);
 }
 void ChooseLocal4(){
  if(busy||page!=0||position==null||!p.Held)return;
  int id=speciesId;
  if(localPool==null){
   localOnly=true;
   try{Search(false);}finally{localOnly=false;}
   return;
  }
  var filtered=id==0?localPool:localPool.Where(t=>t.Species==id).ToList();
  SetResults(new List<StarterTarget>(filtered));RefreshTargets();
  string hint=position.TimedLab&&filtered.Count!=0?null:position.FieldLimit4(position.ShownWildCap4,position.TimedLab);
  Note(hint??(filtered.Count==0?position.WildEmpty4():"已找到 "+filtered.Count.ToString("N0")+" 个预测目标。"));Sync();
 }
#else
 void ClearTaskFilters(){
  lastFilterMap=-1;
  int top=criteria.To;
  int flash=criteria.Flash==0?0:1;
  criteria=Initial();criteria.To=top;criteria.Flash=flash;
  speciesQuery="";ivMode=new int[6];
  bool old=filling;filling=true;
  shiny.Checked=flash!=0;shiny.Text=" 仅闪光";filling=old;
 }
#endif
 void OfferReplacement(Action open){
  if(!p.Live){open();return;}
#if FOURTH
  const string caption="保存并切换";
  const string hint="保存并切换会先在游戏内存档，并导出到新文件。\n直接切换会丢失未保存的进度。";
  Action change=()=>CloseSession(false,open);
#else
  const string caption="保存并切换";
  const string hint="保存并切换会先在游戏内存档，并导出到新文件。\n直接切换会丢失未保存的进度。";
  Action change=()=>{
   closing=true;
   Work("正在切换存档",()=>p.Dispose(),()=>{
    closing=false;preview=false;h=null;resultNote="";
    BeginInvoke((Action)(()=>Safe(open)));
   });
  };
#endif
  DialogResult answer;
  confirmingClose=true;
  try{
   using(var d=new Form{Text="切换存档",ClientSize=new Size(550,170),StartPosition=FormStartPosition.CenterParent,
     FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,ShowInTaskbar=false,Font=Skin.Font(10)}){
    var intro=new Label{Text=hint,AutoSize=false,Bounds=new Rectangle(20,17,510,82),TextAlign=ContentAlignment.MiddleLeft};
    var save=new Button{Name="saveAndSwitch",Text=caption,DialogResult=DialogResult.Yes,Bounds=new Rectangle(20,112,160,38)};
    var skip=new Button{Name="discardAndSwitch",Text="直接切换",DialogResult=DialogResult.No,Bounds=new Rectangle(195,112,160,38)};
    var cancelButton=new Button{Name="keepCurrent",Text="取消",DialogResult=DialogResult.Cancel,Bounds=new Rectangle(370,112,160,38)};
    d.Controls.AddRange(new Control[]{intro,cancelButton,save,skip});d.AcceptButton=d.CancelButton=cancelButton;d.ActiveControl=cancelButton;
    answer=d.ShowDialog(this);
   }
  }finally{confirmingClose=false;}
  if(answer==DialogResult.No){change();return;}
  if(answer!=DialogResult.Yes)return;
  if(p.Held){Note("游戏已暂停。请先恢复手动操作并保存，再切换存档。",true);return;}
#if FOURTH
  if(!p.CanExport){Note("当前无法导出，已保留游戏。",true);return;}
  ChooseExportThen(true,change);
#else
  ExportThen(change);
#endif
 }
}
