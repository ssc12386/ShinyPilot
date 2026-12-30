using System;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Globalization;

// Kept separate from the other two chain helpers.
sealed class RadarPanel45 {
 readonly Form window;
 readonly TextBox state,answers;
 readonly NumericUpDown size,completed;
 readonly CheckBox music,resume;
 int previous;
 readonly Func<int> count;
 readonly Func<bool> paused;
 int generation;
 bool loading;
 public RadarPanel45(Form form, Route route, Save save, Action<Action<State>> read,
      Func<int> chain,Func<bool> stopped,Action<int> edit){
    window=form;count=chain;paused=stopped;previous=count();
    UI.L(form,"候选闪草   ·   位置相对当前站位，请核对草地范围",24,273,570,34,15,true);
    var mono=new Font("Consolas",15,FontStyle.Regular,GraphicsUnit.Pixel);
    form.Disposed+=(s,e)=>mono.Dispose();
    state=UI.Put(form,new TextBox{Name="radarState",Font=mono,MaxLength=128},24,319,411,30);
    UI.B(form,read==null?"推算候选":"手动推算",452,315,139,37,Calculate,read==null).Name="radarPredict";
    UI.L(form,read==null?"手动输入四组乱数，每组 8 位十六进制值。":"读取会暂停游戏。连锁数与特殊音乐需手动确认。",25,355,423,29,13);
    UI.L(form,"队伍数量",25,393,72,29);
    size=UI.Put(form,new NumericUpDown{Name="radarParty",Minimum=1,Maximum=6,Value=save==null?1:Math.Max(1,save.Count)},103,396,60,28);
    UI.L(form,"连锁数",185,393,65,29);
    completed=UI.Put(form,new NumericUpDown{Name="radarCount",Minimum=0,Maximum=99999,Value=count()},250,396,93,28);
    music=UI.Put(form,new CheckBox{Name="music",Text="特殊音乐"},380,389,126,39);
    resume=UI.Put(form,new CheckBox{Name="radarResume",Text="沿用上次",Visible=previous>0,Enabled=previous>0},494,389,100,39);
    resume.CheckedChanged+=(s,e)=>InvalidateCandidate();
    answers=UI.Put(form,new TextBox{Name="result",ReadOnly=true,Multiline=true,WordWrap=false,MaxLength=0,ScrollBars=ScrollBars.Vertical,Font=mono,BackColor=Color.White,ForeColor=UI.Ink},24,434,566,123);
    answers.Text=paused()?"已暂停，请先恢复。":previous>0?"已保留上次手动计数。请核实后勾选「沿用上次」，或填入本次连锁数。":read==null?"起链后输入当前乱数和连锁数。":"起链后打开背包，填入本次连锁数，再点「读取并推算」。";
    completed.Enabled=!paused();
    completed.ValueChanged+=(s,e)=>{if(!loading&&!paused())edit((int)completed.Value);};
    state.TextChanged+=(s,e)=>InvalidateCandidate();
    size.ValueChanged+=(s,e)=>InvalidateCandidate();
    music.CheckedChanged+=(s,e)=>InvalidateCandidate();
    if(read!=null)UI.B(form,"读取并推算",452,357,139,34,()=>{
       if(paused())throw new Exception("连锁助手已暂停，请先恢复。");
       Reset("正在核对背包、队伍和乱数…");
       int ticket=generation;
       read(now=>{
          if(form.IsDisposed||form.Disposing||ticket!=generation||paused())return;
          if(now==null){Reset("没有读到当前背包，请在游戏内打开背包再试。");return;}
          int n=Radar45.Party(now);
          string text=new Tiny(now.Tiny).ToString();
          loading=true;
          try{state.Text=text;size.Value=n;}finally{loading=false;}
          if(count()<1){answers.Text="已读取队伍和乱数。请先确认已起链，填写连锁数后重新读取。";return;}
          if(resume.Enabled&&!resume.Checked){answers.Text="这是上次手动记录的连锁数，请先核对再推算。";return;}
          Calculate();
       });
    },true).Name="radarRead";
 }
 void InvalidateCandidate(){
    if(loading)return;
    ++generation;
    answers.Text="条件已改，请重新推算。游戏有移动时，请重新读取。";
 }
 void Reset(string message){
    ++generation;loading=true;
    try{state.Clear();answers.Text=message;}finally{loading=false;}
 }
 internal void Changed(){
    if(window.IsDisposed)return;
    loading=true;
    try{
       if(count()!=previous){resume.Enabled=false;resume.Visible=false;}
       previous=count();completed.Enabled=!paused();
       completed.Value=Math.Min(completed.Maximum,Math.Max(0,count()));
    }finally{loading=false;}
    Reset(paused()?"已暂停，原目标保留。恢复后重新读取。":"本次连锁数已更新，请重新读取。");
 }
 internal static uint[] Parse(string text){
    var w=(text??"").Split(new[]{' ',',','/','\r','\n','\t'},StringSplitOptions.RemoveEmptyEntries);
    uint[] words=new uint[4];
    if(w.Length!=4)throw new Exception("请按顺序填写四组状态值。");
    for(int i=0;i<4;i++)
       if(w[i].Length!=8||!uint.TryParse(w[i],NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out words[i]))
          throw new Exception("第 "+(i+1)+" 组应为 8 位十六进制值。");
    if(((words[0]&0x7fffffffU)|words[1]|words[2]|words[3])==0)throw new Exception("状态值无效，请重新读取。");
    return words;
 }
 internal static string Row(Target t){
    // Keep the shared note unchanged for existing exports. Show the reminder only once above.
    var note=t.Note??"";
    int at=note.IndexOf("   ",StringComparison.Ordinal);
    return ("+"+t.Advance.ToString(CultureInfo.InvariantCulture)).PadRight(9)+(at<0?note:note.Substring(0,at));
 }
 internal void InvalidateLive(string reason=null){
    if(!window.IsDisposed&&!window.Disposing)
       Reset(string.IsNullOrWhiteSpace(reason)?"现场有变化，请重新读取。":reason);
 }
 void Calculate(){
    answers.Clear();
    if(paused())throw new Exception("连锁助手已暂停，请先恢复。");
    if(count()<1)throw new Exception("首遇后请填好本次连锁数。");
    if(resume.Enabled&&!resume.Checked)throw new Exception("这是上次手动记录的连锁数，请先核对。");
    var list=Search.Radar(new Tiny(Parse(state.Text)),(int)size.Value,count(),music.Checked,new Filter{Max=20000}).Select(Row).ToArray();
    answers.Text=list.Length==0?"两万次推进内没有搜到候选闪草。":string.Join("\r\n",list);
    answers.SelectionStart=0;answers.SelectionLength=0;answers.ScrollToCaret();
 }
}
