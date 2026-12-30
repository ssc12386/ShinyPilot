#if GEN345
using System;
using System.Linq;
using System.Collections.Generic;

sealed partial class Hunt {
 internal sealed class EggPage5 {
  internal NearPage Page;
  internal Target[] Completed;
  internal int Total,PageNumber,Move;
  internal bool Hatch;
  internal Target Choice;
 }
 EggTicket PickCurrentEgg5(Filter filter,List<Target> completed,int total,bool hatch,
     Func<EggPage5,Target> select,Func<bool> cancel){
  var original=Field;
  var rule=KeepRule(filter);
  Pilot.Require(p.Held&&EggMode&&Model&&!FutureEgg&&completed.Count>0&&completed.Count<total,
   "当前待领蛋未确认，已暂停领取。");
  int number=completed.Count+1;
  var skip=new HashSet<uint>(completed.Select(v=>v.P.Pid));
  var starts=new List<int>{rule.From};
  int index=0;
  for(;;){
   ClockCheck(cancel);
   Pilot.Require(p.Live&&p.Held&&Field==original,"培育屋位置发生变化，请重新读取。");
   Report("正在查找第 "+number+" / "+total+" 颗蛋");
   var page=new NearPage{Source=this,Anchor=original,Rule=rule};
   foreach(var row in FilteredPredictions(starts[index],rule.To,rule)){
    if(!rule.Allow(row)||skip.Contains(row.P.Pid))continue;
    if(page.Rows.Count==200){page.MoreFrom=row.Advance;break;}
    page.Rows.Add(row);
   }
   if(page.Rows.Count==0)throw new NoAdvanceException("第 "+number+" 颗未搜索到。");
   ClockCheck(cancel);
   var prompt=new EggPage5{Page=page,Completed=completed.ToArray(),Total=total,PageNumber=index,Hatch=hatch};
   Report("等待选择第 "+number+" / "+total+" 颗蛋");
   var selected=select(prompt);
   ClockCheck(cancel);
   Pilot.Require(p.Live&&p.Held&&p.Responsive&&Field==original&&original.Count<6,"待领蛋已改变，请重新读取。");
   if(prompt.Move==-1&&index>0){index--;continue;}
   if(prompt.Move==1&&page.MoreFrom>starts[index]){
    if(index+1==starts.Count)starts.Add(page.MoreFrom);
    else Pilot.Require(starts[index+1]==page.MoreFrom,"候选位置已改变，请重新读取。");
    index++;continue;
   }
   if(selected==null)throw new OperationCanceledException();
   Pilot.Require(prompt.Move==0&&page.Rows.Contains(selected)&&!skip.Contains(selected.P.Pid),
    "这颗蛋不在当前列表中，已停止领取。");
   return ChooseEgg(page,selected,rule);
  }
 }
}

#endif
