#if GEN345 && !SIX_DESK
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

partial class Window {
 // Both engines replace their list on sort or a new search. Paging can append
 // to the same list. Do not scan or format all results when the host polls.
 object bindingList45,bindingSource45;
 System.Collections.IEnumerator bindingCursor45;
 int bindingSize45;
 long bindingRevision45;

 void Track45(System.Collections.IList list,object source){
  if(ReferenceEquals(bindingList45,list)&&ReferenceEquals(bindingSource45,source)&&bindingSize45==list.Count){
   // List<T> invalidates even a parked enumerator after an in-place reorder.
   // Reset validates the revision in constant time without inspecting rows.
   try{bindingCursor45.Reset();return;}
   catch(InvalidOperationException){ }
  }
  bindingList45=list;bindingSource45=source;bindingSize45=list.Count;
  bindingCursor45=list.GetEnumerator();
  bindingRevision45++;
 }

 sealed partial class PilotWorkspace {
  internal string Empty45(){return EmptyHint();}
  internal string Status45(){return app.busy?ProgressText():Status;}
  internal void Enter45(){
   if(!desk||!Refilter.Enabled)return;
   // The original button may be hidden by the common workbench.
#if FOURTH
   SafeRun(()=>app.Search(false));
#else
   SafeRun(app.FilterWithSeed);
#endif
  }
 }

 bool Locked45(){
#if FOURTH
  return busy||exporting||closingSession||confirmingClose;
#else
  return busy||closing||confirmingClose;
#endif
 }
 int Count45(){
  if(IsDisposed||Disposing||table==null||table.IsDisposed)return 0;
#if FOURTH
  return Math.Min(table.VirtualListSize,matches.Count);
#else
  return Math.Min(table.VirtualListSize,rows.Count);
#endif
 }
 ListViewItem Row45(int index){
  if(index<0||index>=Count45())return new ListViewItem("");
#if FOURTH
  return Row(matches[index]);
#else
  return Row(rows[index]);
#endif
 }
 bool Disabled45(int index){
  if(index<0||index>=Count45())return true;
#if FOURTH
  return matches[index].Unavailable!=null;
#else
  return false;
#endif
 }

 // Keep field numbers identical to ResultCells.FitResultTable and ColumnKey.
 string[] Labels45(){
#if FOURTH
  if(page==3)return new[]{"延迟帧","Seed","表 ID","里 ID","目标时间"};
  if(position!=null&&position.TimedLab){
   var names=resultLabels.Concat(new[]{"读档时间"}).ToArray();
   names[0]="延迟帧";return names;
  }
  if(position!=null&&position.Mode==Kind.Delivery){
   var names=(string[])resultLabels.Clone();names[0]="试领次数";return names;
  }
#else
  if(page==3)return new[]{"重选","Seed","表 ID","里 ID","合并值"};
  if(h!=null&&h.RoamList)return resultLabels.Concat(new[]{"时机"}).ToArray();
  if(h!=null&&h.BoxMode){
   var names=(string[])resultLabels.Clone();names[0]="保存次数";return names;
  }
#endif
  return (string[])resultLabels.Clone();
 }

 internal void Describe45(Dictionary<string,object> state){
#if FOURTH
  Track45(matches,position);
  int column=sortedBy;
  string gameKey=p.Game.Code+":"+en;
  state["longSeed"]=false;
#else
  Track45(rows,h);
  int column=sort;
  string gameKey=Code;
  state["longSeed"]=true;
#endif
  int count=Count45();
  var labels=Labels45();
  var picks=count==0?new int[0]:table.SelectedIndices.Cast<int>().Where(i=>i>=0&&i<count).ToArray();
  bool locked=Locked45();
  state["labels"]=labels;
  state["ids"]=page==3;
  state["count"]=count;
  state["selected"]=picks.Length==1?picks[0]:-1;
  state["multi"]=count>0&&table.MultiSelect;
  state["selection"]=picks;
  state["sortIndex"]=column;
  state["descending"]=descending;
  state["version"]=gameKey+":"+page+":"+bindingRevision45+":"+count+":"+column+":"+descending+":"+locked+":"+labels[0]+":"+labels.Length;
  state["row"]=(Func<int,ListViewItem>)Row45;
  state["disabled"]=(Func<int,bool>)Disabled45;
  state["locked"]=locked;
  state["empty"]=count==0?workspace.Empty45():"";
  state["status"]=workspace.Status45();
 }

 void Select45(int[] indices){
  int count=Count45();
  if(indices==null||indices.Length>count||(!table.MultiSelect&&indices.Length>1)||
     indices.Any(i=>i<0||i>=count))return;
  if(indices.Length>1&&indices.Distinct().Count()!=indices.Length)return;
#if FOURTH
  // A bulk update must not clear an existing egg plan before checking capacity.
  if(table.MultiSelect&&position!=null&&position.Mode==Kind.Generate&&indices.Length>6-position.Team){
   Note("队伍只有 "+(6-position.Team)+" 个空位，请取消一个已选目标后再选择。",true);
   return;
  }
#endif
  if(indices.Length==0&&table.SelectedIndices.Count==0)return;
  // Virtual selection is native even when the old model is no longer shown.
  if(!table.IsHandleCreated){var handle=table.Handle;}
  if(table.SelectedIndices.Cast<int>().SequenceEqual(indices))return;
  table.SelectedIndices.Clear();
  foreach(int i in indices)table.SelectedIndices.Add(i);
 }

 internal void Command45(string op,object value){
  if(IsDisposed||Disposing||table==null||table.IsDisposed)return;
  if(op=="focus"){ReleaseGameKeys();return;}
  if(suiteAway||Locked45())return;
  switch(op){
   case "enter":workspace.Enter45();return;
   case "empty":return;
   case "selection":Select45(value as int[]);return;
  }
  if(!(value is int))return;
  int i=(int)value;
  if(op=="sort"){
   if(i<0||i>=Labels45().Length||Count45()==0)return;
#if FOURTH
   SortResults(i);
#else
   SortRows(i);
#endif
   return;
  }
  if(op=="select"&&i==-1){Select45(new int[0]);return;}
  if((op!="select"&&op!="activate")||i<0||i>=Count45())return;
  Select45(new[]{i});
  if(op!="activate"||table.SelectedIndices.Count!=1||table.SelectedIndices[0]!=i)return;
#if FOURTH
  ShowSelectedTarget();
#else
  Details();
#endif
 }
}
#endif
