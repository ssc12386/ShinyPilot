#if GEN345
using System;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
using System.Windows.Forms;

partial class Window {
 DialogResult EggModeDialog5(int count,bool hatch){
  using(var d=new Form{Name="eggPickMode",Text="连续领取 "+count+" 颗蛋",Font=Skin.Font(10),
    StartPosition=FormStartPosition.CenterParent,ShowInTaskbar=false,FormBorderStyle=FormBorderStyle.FixedDialog,
    MaximizeBox=false,MinimizeBox=false,AutoScaleMode=AutoScaleMode.None,ClientSize=new Size(502,237),BackColor=Color.White}){
   var label=new Label{Bounds=new Rectangle(22,15,460,36),Font=Skin.Font(13,true),ForeColor=Skin.Ink,Text="后面的蛋怎么选？"};
   var body=new Label{Bounds=new Rectangle(23,60,458,116),ForeColor=Skin.Ink,
    Text="第一颗按已选目标领取。之后每领一颗，都会重新读取队伍。\r\n逐颗选择时，游戏会暂停，等你选好下一颗。\r\n按条件自动领时，每次领取符合筛选的第一颗。\r\n"+
      (hatch?"领完后自动孵化，同行的蛋也可能孵化。":"中途停止会保留已领的蛋。")+" 不会调整时间。"};
   d.Controls.AddRange(new Control[]{label,body});
   Button previous=null;
   foreach(var mode in new[]{DialogResult.Cancel,DialogResult.No,DialogResult.Yes}){
    bool ask=mode==DialogResult.Yes,auto=mode==DialogResult.No;
    var b=new Button{Name=ask?"chooseEachEgg":auto?"takeByFilter":"cancelEggMode",
      Text=ask?"逐颗选择":auto?"按条件自动领":"取消",DialogResult=mode,
      FlatStyle=FlatStyle.Flat,BackColor=ask?Skin.C(0xffcf42):Color.White,
      ForeColor=Skin.Ink,Bounds=new Rectangle(ask?343:auto?188:23,177,ask?136:auto?144:91,40)};
    b.FlatAppearance.BorderColor=Skin.C(0xdce0e6);d.Controls.Add(b);
    if(ask){d.AcceptButton=b;previous=b;}else if(!auto)d.CancelButton=b;
   }
   d.Shown+=(s,e)=>previous.Focus();
   return d.ShowDialog(this);
  }
 }
 Target SelectLiveEgg5(Hunt.EggPage5 prompt){
  if(stopRequested||IsDisposed||Disposing||!IsHandleCreated)throw new OperationCanceledException();
  return (Target)Invoke((Func<Target>)(()=>{
   if(stopRequested||IsDisposed||Disposing||!busy||!p.Held||!p.Live)return null;
   using(var d=new NurseryQueue5(prompt.Page.Source,new List<Hunt.EggTicket>(),prompt.Total,prompt.Page.Rule,prompt.Hatch))
   using(var t=new System.Windows.Forms.Timer{Interval=180}){
    d.livePage=prompt;
    t.Tick+=(s,e)=>{
     if(!stopRequested&&busy&&p.Live&&p.Held&&p.Responsive)return;
     t.Stop();d.DialogResult=DialogResult.Cancel;d.Close();
    };
    t.Start();
    var outcome=d.ShowDialog(this);
    t.Stop();
    if(stopRequested||outcome!=DialogResult.OK){prompt.Move=0;return null;}
    if(prompt.Choice!=null)Log("已选第 "+(prompt.Completed.Length+1)+" 颗蛋 "+prompt.Choice.P.Pid.ToString("X8"));
    return prompt.Choice;
   }
  }));
 }
}

sealed partial class NurseryQueue5 {
 internal Hunt.EggPage5 livePage;
 void MoveLive5(int offset){
  livePage.Move=offset;DialogResult=DialogResult.OK;Close();
 }
 void ShowLivePage5(){
  current=livePage.Page;
  int i=livePage.Completed.Length+1;
  title.Text="选择第 "+i+" / "+count+" 颗蛋";
  prior.Text="已领  "+String.Join("    ·    ",livePage.Completed.Select((r,k)=>
     (k+1)+"  "+Gen5.Name(r.P.Species)+"  "+r.P.Pid.ToString("X8")));
  stop.Text="停止并保留";stop.SetBounds(534,447,140,39);
  back.Text="上一页";back.Enabled=livePage.PageNumber>0;
  var forward=new Button{Name="nextEggPage",Text="下一页",Enabled=current.MoreFrom>=0,FlatStyle=FlatStyle.Flat,
   Bounds=new Rectangle(136,447,104,39),BackColor=Color.White};
  forward.FlatAppearance.BorderColor=Skin.C(0xdce0e6);forward.Click+=(s,e)=>MoveLive5(1);
  Controls.Add(forward);
  next.Text=i==count&&hatch?"领取并孵化":"领取这一颗";
  next.Enabled=current.Rows.Count>0;
  // Keep columns and colours in sync with the seed-based chooser.
  grid.Columns.Insert(0,new DataGridViewTextBoxColumn{HeaderText="帧数",Width=80,SortMode=DataGridViewColumnSortMode.NotSortable});
  // Leave room for the vertical scroll bar and all six IVs.
  int[] widths={83,96,85,56,60,46,97,39,45,45,45,45,45};
  for(int c=0;c<widths.Length;c++)grid.Columns[c].Width=widths[c];
  grid.Columns[2].Frozen=true;
  foreach(var row in current.Rows){
   var m=row.P;
   var cells=new object[]{row.Advance.ToString("N0"),Gen5.Name(m.Species),m.Pid.ToString("X8"),row.Flash,
      Gen5.Natures[m.Nature],Gen5.Sex[m.Gender],Gen5.Abilities[m.Ability]}.Concat(m.IV.Cast<object>()).ToArray();
   grid.Rows[grid.Rows.Add(cells)].Tag=row;
  }
  if(next.Enabled)grid.CurrentCell=grid[0,0];
  status.Text="第 "+(livePage.PageNumber+1)+" 页　游戏已暂停。按当前队伍和双亲重新计算，未调整时间。\r\n"+
   "停止后保留已领的 "+livePage.Completed.Length+" 颗蛋。"+(hatch?"全部领完后自动孵化。":"");
 }
}
#endif
