using System;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

// Explicit and independent of the automatic preference on the left.
// Editing or cancelling the modal never changes the live list or its filters.
partial class Window {
 int lastNearCap=3000;
#if FOURTH
 int lastFieldCap4=-1;
#endif
 void OfferNearSeed(){
#if !FOURTH
  if(BridgeShadowPage5)return;
#endif
  if(busy||page==3||!p.Live||!p.Held)return;
  int species=0,old=-1;string name="当前筛选条件";
  bool all=false,clock=true;
#if FOURTH
  if(position==null||position.Id)return;
  var reading4=position;
  bool here4=reading4.NearFromHere4;
  if(here4)clock=false;
  if(table.SelectedIndices.Count>1){Note("请先选一行，再按这只的种类反查。");return;}
  if(table.SelectedIndices.Count==1){
   var row=matches[table.SelectedIndices[0]];
   species=row.Species;name=row.Name;old=row.Advance;
   all=page==0&&speciesId==0&&species>0;
  }else if(speciesId>0){species=speciesId;name=DisplayDex.Name(species,en);}
  else if(page!=0&&position.Species>0){species=position.Species;name=DisplayDex.Name(species,en);}
#else
  if(!ready||h==null||h.Field==null){Note("请先读取当前位置，再反查。",true);return;}
  var loadedHunt=h;var loadedPoint=h.Field;
  var row=Selected();
  if(row!=null&&row.P!=null){
   species=row.P.Species;name=Gen5.Name(species);old=row.Advance;
   all=page==0&&(criteria.Species==null||criteria.Species.Count>1);
  }else if(criteria.Species!=null&&criteria.Species.Count==1){
   species=criteria.Species.First();name=Gen5.Name(species);
  }else if(page!=0&&h.Sample!=null&&h.Sample.P!=null){
   species=h.Sample.P.Species;name=Gen5.Name(species);
  }
  clock=h.SupportsAutoClock&&!h.RippleSite5;
#endif
  using(var d=new Form{Text="一键反查",Name="nearSeedDialog",Font=Skin.Font(10),BackColor=Color.White,
    AutoScaleMode=AutoScaleMode.None,ShowInTaskbar=false,ClientSize=new Size(476,all?282:248),
    FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,StartPosition=FormStartPosition.CenterParent}){
   string current=name+(old>=0?"     当前 "+old.ToString("N0")+" 帧":"");
   var heading=new Label{Text=current,Font=Skin.Font(12,true),ForeColor=Skin.Ink,Bounds=new Rectangle(21,12,436,34),
     AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false};
   var caption=new Label{Text="反查帧数上限",ForeColor=Skin.Ink,Bounds=new Rectangle(21,55,118,32),TextAlign=ContentAlignment.MiddleLeft};
   var input=new NumericUpDown{Name="nearSeedCap",AccessibleName="反查帧数上限",Minimum=0,Maximum=3000000,
    Value=lastNearCap,ThousandsSeparator=true,Font=Skin.Font(12),Bounds=new Rectangle(145,55,197,34),TabIndex=0};
   var suffix=new Label{Text="帧以内",ForeColor=Skin.Ink,Bounds=new Rectangle(352,55,105,32),TextAlign=ContentAlignment.MiddleLeft};
   var any=new CheckBox{Text="允许当前筛选范围内的其他种类",Name="nearAllSpecies",Visible=all,Checked=false,
     ForeColor=Skin.Ink,Bounds=new Rectangle(23,91,411,30),TabIndex=1};
   int top=all?128:94;
   string note=clock?"先列出预测。换种子后 PID 和个体值可能改变。\r\n点「刷选中目标」才会读档，未保存的进度可能丢失。\r\n只调整模拟器时间，电脑时间和原存档不变。":
     "当前任务无法预计算其他启动时间。\r\n只检查当前读取点内符合条件的目标。\r\n不会重启游戏或改变时间。";
#if !FOURTH
   if(h.RippleSite5)note="只在当前波纹搜索，不读档、不调时。\r\n选定后从同一快照冲浪或抛竿，核对实际遇敌。";
#endif
   var explain=new Label{Text=note,ForeColor=Skin.Muted,Bounds=new Rectangle(21,top,439,79),TextAlign=ContentAlignment.MiddleLeft};
   var no=new Button{Text="取消",Name="cancelNearSeed",DialogResult=DialogResult.Cancel,Bounds=new Rectangle(213,top+92,98,39),TabIndex=3};
   var yes=new Button{Text="开始反查",Name="startNearSeed",Bounds=new Rectangle(323,top+92,129,39),
    ForeColor=Skin.Ink,BackColor=Skin.C(0xffcf42),FlatStyle=FlatStyle.Flat,UseVisualStyleBackColor=false,TabIndex=2};
#if !FOURTH
   if(h.RippleSite5){
    d.Text="原地查找波纹目标";
    caption.Text=input.AccessibleName="推进上限";
    yes.Text="原地查找";
   }
#endif
#if FOURTH
   if(here4){
    int limit=lastFieldCap4;
    if(limit<0&&(!int.TryParse(range.Text,out limit)||limit<0))limit=lastNearCap;
    input.Value=Math.Min(limit,3000000);
    d.Text="从当前位置查找";
    caption.Text=input.AccessibleName="查找帧数上限";
    yes.Text="原地查找";
    string method=reading4.LocalLake4?"红色暴鲤龙":reading4.StepGrass?"草丛走动":reading4.Scent?"甜甜香气":"钓鱼";
    explain.Text=reading4.LocalLake4?
      "红色暴鲤龙 · 按当前读取点查找，无需重新进档。\r\n暴鲤龙可能游开，预测帧不一定能对话。\r\n点「刷选中目标」后才会操作游戏。":
      method+" · 读档无法还原这里，改用当前读取点。\r\n查找时游戏保持暂停，不重启、不调时。\r\n选择目标并点「刷选中目标」后才会操作游戏。";
   }
#endif
   yes.FlatAppearance.BorderSize=0;
   yes.Click+=(s,e)=>{
    int parsed;
    if(!Int32.TryParse(input.Text,System.Globalization.NumberStyles.AllowThousands,System.Globalization.CultureInfo.CurrentCulture,out parsed)||parsed<0||parsed>input.Maximum){
     explain.ForeColor=Color.Firebrick;explain.Text="请输入 0 到 3,000,000 之间的整数。";input.Focus();return;
    }
    input.Value=parsed;d.DialogResult=DialogResult.OK;
   };
   d.Controls.AddRange(new Control[]{heading,caption,input,suffix,any,explain,no,yes});
   d.AcceptButton=yes;d.CancelButton=no;
   d.Shown+=(s,e)=>{input.Focus();input.Select(0,input.Text.Length);};
#if FOURTH
   if(d.ShowDialog(this)!=DialogResult.OK||busy||!p.Live||!p.Held)return;
#else
   var owner=TopLevelControl as Form;
   if(owner==null||!owner.Visible)owner=Form.ActiveForm;
   if(owner!=null&&owner.Visible){d.StartPosition=FormStartPosition.CenterParent;d.Shown+=(s,e)=>d.Activate();}
   else d.StartPosition=FormStartPosition.CenterScreen;
   if(d.ShowDialog(owner)!=DialogResult.OK||busy)return;
   if(BridgeShadowPage5)return;
   if(!p.Live||!p.Held||h!=loadedHunt||!ready||h.Field!=loadedPoint){
    Note("读取点已改变，请重新读取后反查。",true);return;
   }
#endif
#if FOURTH
   if(!ReferenceEquals(position,reading4)||reading4.Session!=p.Key)return;
   if(here4)lastFieldCap4=(int)input.Value;
   else
#endif
   lastNearCap=(int)input.Value;
   if(any.Checked)species=0;
  }
#if FOURTH
  BeginNearSeed(here4?lastFieldCap4:lastNearCap,species);
#else
  BeginNearSeed(lastNearCap,species);
#endif
 }
 static string NearMessage(int n,int cap){
  return "已找到 "+n.ToString("N0")+" 帧的目标，符合 "+cap.ToString("N0")+" 帧上限。";
 }
}
