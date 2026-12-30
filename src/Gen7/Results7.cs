using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using Bag = System.Collections.Generic.Dictionary<string,object>;

namespace ShinyPilot.Gen7 {
    internal sealed partial class Results7 {
        static readonly string[] Standard={"推进","闪光","宝可梦","PID","性格","性别","特性","HP","攻击","防御","特攻","特防","速度","EC"};
        static readonly int[] BaseWidths={80,50,125,93,68,52,55,48,48,48,48,48,48,93};
        static readonly string[] IdLabels={"推进","显示 ID","表 ID","里 ID","TSV","TRV"};
        static readonly int[] IdWidths={98,105,95,95,80,65};
        static long serial;
        Hit[] rows=new Hit[0];
        int selected=-1,order=-1;
        bool descending,searched;
        string version=NewVersion();
        static string NewVersion(){return "7-"+Interlocked.Increment(ref serial).ToString(CultureInfo.InvariantCulture);}
        internal void Clear(){
            rows=new Hit[0];selected=order=-1;descending=searched=false;
            version=NewVersion();
        }
        internal string Publish(Search7 search){
            rows=search.Hits.ToArray();selected=order=-1;descending=false;searched=true;
            version=NewVersion();
            return "推进 "+search.Low+"–"+search.High+" · 命中 "+search.Count+" 条"+
                (search.Count>rows.Length?" · 表中显示前 "+rows.Length+" 条":"");
        }
        static string[] Columns(int task){
            if(task==3)return IdLabels.ToArray();
            if(task==1)return Standard.Concat(new[]{"PID 推进"}).ToArray();
            if(task==2)return Standard.Concat(new[]{"蛋消耗"}).ToArray();
            return Standard.Concat(new[]{"等级","PID 推进"}).ToArray();
        }
        static string[] Cells(int task,Hit hit){
            if(task==3 || task==2)return hit.Cells.ToArray();
            return hit.Cells.Take(task==0?15:14).Concat(new[]{"+"+hit.Main.PIDIndex}).ToArray();
        }
        internal void Describe(Bag state,int task,bool busy,string blocked){
            // Keep the original array for delayed virtual-list requests. Sorting
            // publishes a *new* array and never mutates existing snapshots.
            var copy=rows;
            state["labels"]=Columns(task);
            state["widths"]=task==3?IdWidths.ToArray():BaseWidths.Concat(task==0?new[]{52,92}:new[]{task==1?92:76}).ToArray();
            state["ids"]=task==3;state["longSeed"]=task==2;
            state["count"]=copy.Length;state["selected"]=selected;
            state["sortIndex"]=order;state["descending"]=descending;state["version"]=version;
            state["row"]=new Func<int,ListViewItem>(i=>(uint)i<(uint)copy.Length?new ListViewItem(Cells(task,copy[i])):new ListViewItem(""));
            state["disabled"]=new Func<int,bool>(i=>(uint)i>=(uint)copy.Length);
            state["locked"]=busy;
            state["empty"]=busy?"正在读取或查询…":blocked??(searched?"未命中，可扩大范围或放宽条件。":"设置条件后点击查询，或在范围框按回车。");
        }
        internal bool Select(int index) {
            if(index< -1 || index>=rows.Length || index==selected)return false;
            selected=index;
            return true;
        }
        internal string Activate(int task,int index) {
            if((uint)index>=(uint)rows.Length)return null;
            selected=index;
            Hit h=rows[index];
            if(task==3)return "已选择 "+h.Cells[0]+" · 显示 ID "+h.Cells[1]+" · 表 "+h.Cells[2]+" · 里 "+h.Cells[3]+" · TSV "+h.Cells[4];
            return "已选择 "+h.Cells[2]+" "+h.Cells[0]+" · PID "+h.Cells[3]+" · EC "+h.Cells[13]+
                (task==2?" · 蛋消耗 "+h.Egg.Used:" · PID 推进 +"+h.Main.PIDIndex);
        }
        static long SortKey(Hit h,int task,int column) {
            if(column==0)return h.Frame;
            if(task==3) {
                switch(column){
                    case 1:return h.Main.ShowID;
                    case 2:return h.Main.TID;
                    case 3:return h.Main.SID;
                    case 4:return h.Main.TSV;
                    default:return (h.Main.TID^h.Main.SID)&15;
                }
            }
            switch(column){
                case 1:return h.Egg!=null && !h.Egg.PidKnown?-1:h.Shiny?1:0;
                case 2:return h.Egg==null?h.Id:h.Egg.Species;
                case 3:return h.Egg!=null && !h.Egg.PidKnown?-1L:h.PID;
                case 4:return h.Egg==null?h.Main.Nature:h.Egg.Nature;
                case 5:return h.Egg==null?h.Main.Gender:h.Egg.Gender;
                case 6:return h.Egg==null?h.Main.Ability:h.Egg.Ability+1;
                case 13:return h.EC;
                case 14:return task==2?h.Egg.Used:task==1?h.Main.PIDIndex:h.Main.LevelRoll;
                case 15:return h.Main.PIDIndex;
                default:return (h.Egg==null?h.Main.IV:h.Egg.IV)[DB.Order[column-7]];
            }
        }
        internal bool Sort(int task,int column) {
            if(rows.Length==0 || (uint)column>=(uint)Columns(task).Length)return false;
            var keep=selected<0?null:rows[selected];
            descending=order==column && !descending;
            order=column;
            Func<Hit,long> key=h=>SortKey(h,task,column);
            rows=(descending?rows.OrderByDescending(key):rows.OrderBy(key)).ThenBy(h=>h.Frame).ToArray();
            selected=keep==null?-1:Array.IndexOf(rows,keep);
            version=NewVersion();
            return true;
        }
    }
}
