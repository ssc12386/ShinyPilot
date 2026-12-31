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
        int selected=-1,order=-1,walkMode,walkSkipped;
        bool descending,searched,showWalk;
        internal bool Stale;
        string version=NewVersion();
        static string NewVersion(){return "7-"+Interlocked.Increment(ref serial).ToString(CultureInfo.InvariantCulture);}
        internal void Clear(){
            rows=new Hit[0];selected=order=-1;walkMode=walkSkipped=0;descending=searched=showWalk=Stale=false;
            version=NewVersion();
        }
        internal void MarkStale(){
            if(rows.Length==0)return;
            Stale=true;selected=-1;
            version=NewVersion();
        }
        internal string Publish(Search7 search){
            rows=search.Hits.ToArray();selected=order=-1;descending=false;searched=true;Stale=false;
            walkMode=search.WalkMode;walkSkipped=search.WalkSkipped;
            showWalk=search.WalkMode>0&&rows.Length>0;
            version=NewVersion();
            if(search.WalkMode==1){
                return "推进 "+search.Low+"–"+search.High+" · 走路可刷 "+search.Count+" 条（推荐 "+search.WalkPreferred+" / 可试 "+search.WalkSecondary+"）"+
                    (search.WalkSkipped>0?" · 已排除 "+search.WalkSkipped+" 条难触发（改用甜甜蜜可刷全部）":"")+
                    (search.Count>rows.Length?" · 显示前 "+rows.Length+" 条":"");
            }
            if(search.WalkMode==2){
                return "推进 "+search.Low+"–"+search.High+" · 水上可刷 "+search.Count+" 条"+
                    (search.WalkSkipped>0?" · 已排除 "+search.WalkSkipped+" 条水上难触发（改用甜甜蜜可刷全部）":"")+
                    (search.Count>rows.Length?" · 显示前 "+rows.Length+" 条":"");
            }
            return "推进 "+search.Low+"–"+search.High+" · 命中 "+search.Count+" 条"+
                (search.Count>rows.Length?" · 表中显示前 "+rows.Length+" 条":"");
        }
        string[] Columns(int task){
            if(task==3)return IdLabels.ToArray();
            if(task==1)return Standard.Concat(new[]{"PID 推进"}).ToArray();
            if(task==2)return Standard.Concat(new[]{"蛋消耗"}).ToArray();
            return showWalk?Standard.Concat(new[]{"等级","PID 推进","走路判定"}).ToArray():Standard.Concat(new[]{"等级","PID 推进"}).ToArray();
        }
        string[] Cells(int task,Hit hit){
            if(task==3 || task==2)return hit.Cells.ToArray();
            if(task==0&&showWalk)return hit.Cells.Take(15).Concat(new[]{"+"+hit.Main.PIDIndex,hit.WalkStatus}).ToArray();
            return hit.Cells.Take(task==0?15:14).Concat(new[]{"+"+hit.Main.PIDIndex}).ToArray();
        }
        internal void Describe(Bag state,int task,bool busy,string blocked){
            // Keep the original array for delayed virtual-list requests. Sorting
            // publishes a *new* array and never mutates existing snapshots.
            var copy=rows;
            state["labels"]=Columns(task);
            state["widths"]=task==3?IdWidths.ToArray():BaseWidths.Concat(task==0?(showWalk?new[]{52,92,98}:new[]{52,92}):new[]{task==1?92:76}).ToArray();
            state["ids"]=task==3;state["longSeed"]=task==2;
            state["count"]=copy.Length;state["selected"]=selected;
            state["sortIndex"]=order;state["descending"]=descending;state["version"]=version;
            state["row"]=new Func<int,ListViewItem>(i=>(uint)i<(uint)copy.Length?new ListViewItem(Cells(task,copy[i])):new ListViewItem(""));
            bool isStale=Stale;
            state["disabled"]=new Func<int,bool>(i=>isStale||(uint)i>=(uint)copy.Length);
            state["stale"]=isStale;
            state["locked"]=busy;
            string noHit=walkMode==2&&walkSkipped>0?
                "范围内有 "+walkSkipped+" 条命中，但水上骑乘判定均难触发（需 0）。可扩大范围、换起点，或改用「甜甜蜜」。":
                walkMode==1&&walkSkipped>0?
                "范围内有 "+walkSkipped+" 条命中，但走路判定均难触发（>15）或推进过近。可扩大范围、换起点，或改用「甜甜蜜」。":
                "未命中，可扩大范围或放宽条件。";
            state["empty"]=busy?"正在读取或计算…":isStale?"已失效，请重新读取。":blocked??(searched?noHit:"按 F8 读取当前位置后将自动计算。");
        }
        internal bool Select(int index) {
            if(Stale||index< -1 || index>=rows.Length || index==selected)return false;
            selected=index;
            return true;
        }
        internal string Summary(int task,Hit h) {
            if(h==null)return null;
            if(task==3)return "已选择 "+h.Cells[0]+" · 显示 ID "+h.Cells[1]+" · 表 "+h.Cells[2]+" · 里 "+h.Cells[3]+" · TSV "+h.Cells[4];
            return "已选择 "+h.Cells[2]+" "+h.Cells[0]+" · PID "+h.Cells[3]+" · EC "+h.Cells[13]+
                (task==2?" · 蛋消耗 "+h.Egg.Used:" · PID 推进 +"+h.Main.PIDIndex)+
                (string.IsNullOrEmpty(h.WalkStatus)?"":" · "+h.WalkStatus);
        }
        internal string Activate(int task,int index) {
            if(Stale||(uint)index>=(uint)rows.Length)return null;
            selected=index;
            return Summary(task,rows[index]);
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
                case 16:return h.Main!=null&&h.Main.PIDIndex<96?1000:h.WalkRoll<0?999:h.WalkRoll;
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
