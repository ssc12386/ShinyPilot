#if SIX_DESK
using System;
using System.Collections.Generic;
using System.Windows.Forms;

partial class Pilot {
 // Keep only a monotonically changing revision, never references to a
 // previous page's target list. IdResults can represent millions of rows.
 object boundResults6,boundPage6;
 int boundRevision6;
 void Describe6(Dictionary<string,object> state){
   if(!ReferenceEquals(rows,boundResults6)||!ReferenceEquals(selected,boundPage6)){
     boundResults6=rows;boundPage6=selected;boundRevision6++;
   }
   int count=SingleIdHit?1:rows.Count;
   state["count"]=count;state["ids"]=page==3;state["longSeed"]=false;
   state["labels"]=page==3?new[]{v<2?"额外推进":"重输次数","表 ID","里 ID","TSV","操作"}:DeskColumns();
   state["selected"]=table.SelectedIndices.Count==1?table.SelectedIndices[0]:-1;
   state["sortIndex"]=deskSort;state["descending"]=deskReverse;
   state["locked"]=busy;state["status"]=message.Text;
   state["version"]=v+":"+page+":"+boundRevision6+":"+count+":"+deskSort+":"+deskReverse+":"+idPages.SelectedIndex+":"+
      (SingleIdHit?(idOutput==null?"hit":"saved"):"")+":"+busy+":"+ready+":"+dirty;
   state["row"]=(Func<int,ListViewItem>)ReadDeskRow;
   state["disabled"]=(Func<int,bool>)(i=>false);
 }
 ListViewItem ReadDeskRow(int i){
   if(i<0||i>=table.VirtualListSize)return new ListViewItem("");
   return (ListViewItem)table.Items[i].Clone();
 }
 void Command6(string op,object value){
   if(busy||!(value is int)||IsDisposed)return;
   int i=(int)value;
   if(op=="sort"){if(i>=0&&i<(page==3?5:17))DeskSort(i);return;}
   if(op!="select"&&op!="activate")return;
   if(i<0){if(i==-1&&op=="select")table.SelectedIndices.Clear();return;}
   if(i>=table.VirtualListSize)return;
   if(table.SelectedIndices.Count!=1||table.SelectedIndices[0]!=i){
      bool saved=rendering;rendering=true;
      try{table.SelectedIndices.Clear();table.SelectedIndices.Add(i);}
      finally{rendering=saved;}
      if(Current!=null)manualTarget=Current;
      UpdateDetail();
   }
   if(op=="activate"&&Current!=null)Details();
 }
}
#endif
