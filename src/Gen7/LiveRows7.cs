using System;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using Bag = System.Collections.Generic.Dictionary<string,object>;

namespace ShinyPilot.Gen7 {
    // Only scalar readings and their captions cross from the core thread.
    // Never retain a FieldTrial7 or any snapshot in the virtual list.
    internal sealed class LiveRows7 {
        static readonly string[] Headers={"实际推进","目标推进","偏差","闪光","宝可梦","PID","EC","所选比对","尝试","等待帧","性格","性别","特性","等级","HP","攻击","防御","特攻","特防","速度","按键推进","触发消耗","移动帧","收竿帧","数据核对"};
        static readonly int[] Widths={82,82,58,48,126,90,90,92,55,64,68,48,55,52,45,46,46,46,46,46,82,79,65,66,86};
        static long sequence;
        static string Next(){return "7-observed-"+Interlocked.Increment(ref sequence);}
        string version=Next();
        internal sealed class Reading {
            internal readonly string[] Text;
            internal readonly long[] Sort;
            internal readonly bool Checked;
            static string At(int n){return n<0?"—":"+"+n;}
            // Parsed roll and selected identity are separate checks. A
            // charm can give several EC origins for one shiny PID.
            static readonly string[] Verdicts={"待确认","按范围","种类不同","PID 不同","EC 不同","推进不同","属性不同","符合所选"};
            internal static int Compare(FieldTrial7 t,Hit chosen,Encounter7 request){
                if(t==null||t.Monster==null||!t.Fresh||!t.Matched)return 0;
                if(chosen==null)return 1;
                var m=t.Monster;var row=chosen.Main;
                if(row==null||request==null)return 0;
                if(m.Species!=(chosen.Id&2047)||
                   (request.Area!=null&&m.Species!=774&&m.Form!=(chosen.Id>>11))||
                   (request.Site!=null&&request.Site.Partner&&!FieldHunt7.IsPartner(m))||
                   (request.Site!=null&&request.Site.SurfGift&&m.Form!=0))return 2;
                if(m.PID!=row.PID)return 3;
                if(m.EC!=row.EC)return 4;
                if(t.PID!=row.PIDIndex||request.Low!=chosen.Frame||request.High!=chosen.Frame||
                   !request.InRange(m,t.EC,t.PID))return 5;
                if((request.Site!=null&&!request.SpeciesOk(m))||!FieldHunt7.Match(m,row)||
                   (request.Area!=null&&row.LevelRoll!=m.MetLevel))return 6;
                return 7;
            }
            // The EC offset, not just the PID offset, identifies a particular
            // stationary encounter. Only report draws confirmed in-game.
            internal static string Details(Encounter7 request,Hit chosen,int attempt,int nearest){
                var t=request.Actual;
                if(!request.SingleStation||!request.Verified||t==null||t.Monster==null||
                   !t.Fresh||!t.Matched||chosen==null||chosen.Main==null||t.EC<0||t.PID<0||
                   t.Monster.Species!=(chosen.Id&2047))return "";
                if(!t.Monster.Shiny){
                    if(attempt<=0||attempt==t.Attempt||Math.Abs(nearest)>=Math.Abs(t.PID-chosen.Main.PIDIndex))return "";
                    return "最接近的是第 "+attempt+" 次，PID 推进偏差 "+nearest.ToString("+0;-0;0")+"。";
                }
                int expected=chosen.Frame+61,aim=chosen.Main.PIDIndex-expected,seen=t.PID-t.EC;
                if(aim<1||aim>3||seen<1||seen>3)return "";
                return "所选 EC 推进 +"+expected+"（第 "+aim+" 抽），实遇 +"+t.EC+"（第 "+seen+" 抽）。";
            }
            internal static string Outcome(Encounter7 request,Hit chosen){
                var t=request.Actual;
                if(chosen==null||t==null||t.Monster==null)return request.Result;
                var m=t.Monster;
                int result=Compare(t,chosen,request);
                if(m.Shiny&&result!=7){
                    return "已保护闪光 · "+Verdicts[result]+" · "+DB.Name(m.Species|(m.Form<<11))+
                        " · 所选 PID "+chosen.PID.ToString("X8")+" / EC "+chosen.EC.ToString("X8")+
                        " · 实遇 PID "+m.PID.ToString("X8")+" / EC "+m.EC.ToString("X8")+"。请手动确认。"+(request.WaterAdvice??"");
                }
                if(request.GiftReturned)return request.Result;
                if(request.Verified&&!m.Shiny&&t.PID>=0){
                    return "未命中所选行，已暂停。目标 PID 推进 +"+chosen.Main.PIDIndex+
                        "，实遇 +"+t.PID+"，偏差 "+(t.PID-chosen.Main.PIDIndex).ToString("+0;-0;0")+
                        "。实际 PID "+m.PID.ToString("X8")+"，EC "+m.EC.ToString("X8")+"。";
                }
                if(request.Accepted&&!request.Verified)return "已保留画面，尚未完成二次复核。请手动确认。";
                return request.Result;
            }
            internal Reading(FieldTrial7 t,Hit chosen,Encounter7 request){
                var m=t.Monster;
                // Ordinary gift rows in the prediction table start at the EC draw.
                // Use that same origin in the observed columns, including sorting.
                bool gift=request!=null&&request.Gift&&request.ReturnGiftMiss;
                int actual=gift?t.EC:t.PID;
                int target=chosen!=null&&chosen.Main!=null?(gift?chosen.Frame:chosen.Main.PIDIndex):
                    (gift&&t.Target>=1?t.Target-1:t.Target);
                int delta=target>=0&&actual>=0?actual-target:int.MinValue;
                int comparison=Compare(t,chosen,request);
                Checked=t.Fresh&&t.Matched;
                int id=m.Species|(m.Form<<11);
                Text=new[]{At(actual),target<0?"试遇":At(target),
                    delta==int.MinValue?"—":delta.ToString("+0;-0;0"),m.Shiny?"★":"—",DB.Name(id),
                    m.PID.ToString("X8"),m.EC.ToString("X8"),Verdicts[comparison],t.Attempt.ToString(),t.Wait.ToString(),
                    DB.Natures[m.Nature],DB.Gender[m.Gender],m.Ability==2?"隐藏":(m.Ability+1).ToString(),m.IsEgg?"蛋":m.MetLevel.ToString(),
                    m.IV[0].ToString(),m.IV[1].ToString(),m.IV[2].ToString(),m.IV[4].ToString(),m.IV[5].ToString(),m.IV[3].ToString(),
                    At(t.Pressed),t.Delay<0?"—":t.Delay.ToString(),t.Movement==0?"—":t.Movement.ToString(),t.Hook<0?"—":t.Hook.ToString(),Checked?"已核实":"待确认"};
                Sort=new long[]{actual,target,delta,m.Shiny?1:0,id,m.PID,m.EC,comparison,t.Attempt,t.Wait,
                    m.Nature,m.Gender,m.Ability,m.MetLevel,m.IV[0],m.IV[1],m.IV[2],m.IV[4],m.IV[5],m.IV[3],
                    t.Pressed,t.Delay,t.Movement,t.Hook,Checked?1:0};
            }
        }
        Reading[] rows=new Reading[0];
        int selected=-1,order=-1;
        bool desc;
        internal int Count { get { return rows.Length; } }
        internal void Add(Reading measured){
            var next=new Reading[rows.Length+1];
            Array.Copy(rows,0,next,1,rows.Length);next[0]=measured;rows=next;
            selected=order=-1;desc=false;version=Next();
        }
        internal void Describe(Bag state,bool busy,string status=null){
            var copy=rows;
            state["labels"]=Headers.ToArray();state["widths"]=Widths.ToArray();
            state["count"]=copy.Length;state["selected"]=selected;
            state["sortIndex"]=order;state["descending"]=desc;state["version"]=version;
            state["ids"]=false;state["longSeed"]=false;state["locked"]=busy;
            state["row"]=new Func<int,ListViewItem>(i=>(uint)i<(uint)copy.Length?
                new ListViewItem(copy[i].Text.ToArray()):new ListViewItem(""));
            state["disabled"]=new Func<int,bool>(i=>(uint)i>=(uint)copy.Length||!copy[i].Checked);
            state["empty"]=busy?"正在等待游戏生成新个体…":
                (!string.IsNullOrEmpty(status)?status:"没有可复核的新个体，请检查画面并重新读取。");
        }
        internal bool Command(string op,int n,Options7 page){
            if(op=="sort"){
                if(rows.Length==0||(uint)n>=(uint)Headers.Length)return false;
                var keep=selected<0?null:rows[selected];
                desc=order==n&&!desc;order=n;
                rows=(desc?rows.OrderByDescending(r=>r.Sort[n]):rows.OrderBy(r=>r.Sort[n])).ThenBy(r=>r.Sort[8]).ToArray();
                selected=keep==null?-1:Array.IndexOf(rows,keep);
                version=Next();return true;
            }
            if(op!="select"&&op!="activate")return false;
            if(n== -1&&op=="select"&&selected>=0){selected=-1;return true;}
            if((uint)n>=(uint)rows.Length||!rows[n].Checked||op=="select"&&selected==n)return false;
            selected=n;
            if(op=="activate"){
                string[] t=rows[n].Text;
                page.Status=t[7]+" · 数据"+t[24]+" · 实遇 "+t[4]+" · PID "+t[5]+" · EC "+t[6]+" · 实际 "+t[0]+" · 目标 "+t[1]+" · 偏差 "+t[2];
            }
            return true;
        }
    }
}
