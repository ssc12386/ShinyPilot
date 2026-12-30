using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
partial class Window {
 readonly Font smallHeader=Skin.Font(10,true),largeHeader=Skin.Font(11,true);
 void BuildResults(){
  right=Frame(this);resultsTitle=LabelOn(right,13,true);

  grid=Frame(right);grid.Edge=Skin.C(0xa5a5a5);
  heading=Box(grid,Skin.Head);heading.Font=Skin.Font(11,true);
#if GEN345
  MakeResultTable();
#else
  table=new Results{Font=Skin.Font(11),ForeColor=Skin.Ink};grid.Controls.Add(table);
#endif
  emptyResults=LabelOn(grid,10);emptyResults.Visible=false;emptyResults.BackColor=Color.White;
  emptyResults.TextAlign=ContentAlignment.MiddleCenter;emptyResults.ForeColor=Skin.Muted;
#if !GEN345
  heading.Paint+=(s,e)=>{
   int x=0;
   foreach(ColumnHeader col in table.Columns.Cast<ColumnHeader>().OrderBy(c=>c.DisplayIndex)){
    if(col.Width<=0)continue;
    TextRenderer.DrawText(e.Graphics,col.Text+(col.Index==sort?(descending?"↓":"↑"):""),heading.Font,new Rectangle(x+(grid.Width<660?5:12),1,col.Width-(grid.Width<660?5:12),heading.Height),Skin.Ink,Skin.Flags);
    x+=col.Width;
   }
  };
#endif
  table.RetrieveVirtualItem+=(s,e)=>e.Item=Row(rows[e.ItemIndex]);
  table.VirtualMode=true;
#if !GEN345
  heading.Cursor=Cursors.Hand;
  heading.MouseClick+=(s,e)=>{
   if(busy||e.Button!=MouseButtons.Left)return;
   int x=e.X;
   foreach(ColumnHeader col in table.Columns){x-=col.Width;if(x<0){SortRows(col.Index);break;}}
  };
#endif
  table.SelectedIndexChanged+=(s,e)=>UpdateSelection();
 }
 void LayoutColumns(){
#if GEN345
  FitResultTable();
#else
  if(table.Columns.Count==0)return;
  int w=grid.Width-2-SystemInformation.VerticalScrollBarWidth;
  table.Font=w<650?smallRow:regularRow;
  if(w<=0)return;
  bool id=page==3;
  int[] normal=id?new[]{89,90,90,120,175}:w<660?new[]{67,104,49,65,88,155,66}:new[]{78,141,63,84,110,197,94};
  if(!id&&h!=null&&h.RoamList&&ready){
   normal[1]-=16;normal[2]+=16;
  }
  heading.Font=w<660?smallHeader:largeHeader;
  int total=normal.Sum(),used=0;
  for(int i=0;i<normal.Length;i++){
   int size=i==normal.Length-1?w-used:normal[i]*w/total;
   if(table.Columns[i].Width!=size)table.Columns[i].Width=size;
   used+=size;
  }
  heading.Invalidate();
#endif
 }

 ListViewItem Row(Target t){
#if GEN345
  return ForecastRow(t);
#else
  var v=t.Values();
  var item=new ListViewItem(t.P==null?new[]{v[0],v[10],v[11],t.Id.ToString("X8"),v[12]}:new[]{v[0],v[2],t.RoamPlan?h.Timing(t.Advance):v[4],v[3],v[5],v[6],v[1]});
  item.Tag=t;item.ToolTipText=ShortRow(t);return item;
#endif
 }
 string ShortRow(Target t){
  var v=t.Values();
  if(t.P==null)return "重选 "+v[0]+" 次    表 ID "+v[10]+"    里 ID "+v[11]+"    合并值 "+t.Id.ToString("X8");
  return (t.WildPlan?"预测   ":t.RoamPlan?"预测  ":"")+v[2]+"    "+v[1]+"    PID "+v[8]+"    XOR "+v[9]+"    觉醒力量 "+v[7]+"\r\n"+v[3]+"    "+v[4]+"    "+v[5]+"    "+v[6]+(t.Other==null?"":"    双遇 "+(t.Side+1));
 }
 void UpdateSelection(){
  if(!layoutReady)return;
  var t=Selected();start.Enabled=ready&&!busy&&t!=null;
  if(CanForecast)seedButton.Enabled=t!=null&&!busy;
#if GEN345
  detail.Text=t==null?rows.Count==0?"":nearPage!=null&&nearPage.Choices.Count>0?"选中一行查看该目标的 PID 和个体值。":h!=null&&h.WildList&&rows.Count>1?
   "这批目标的个体值相同。"+(SeedWild?"可点「筛选并反查起点」换一批。":"要换个体值，请从新的起点读取。"):
   "":SelectedDescription(t);
#else
  detail.Text=t==null?rows.Count==0?"可以修改筛选条件，或恢复手动操作。":"选择一行目标，再点「开始刷取」。":ShortRow(t);
#endif
  detail.Cursor=t==null?Cursors.Default:Cursors.Hand;
  tips.SetToolTip(detail,t==null?detail.Text:"点击查看目标详情");
 }
 Target Selected(){
  if(table.SelectedIndices.Count!=1)return null;
  int i=table.SelectedIndices[0];return i<rows.Count?rows[i]:null;
 }
 void SelectRow(int i){
  table.SelectedIndices.Clear();
  if(i>=0&&i<rows.Count){table.SelectedIndices.Add(i);table.EnsureVisible(i);}
  UpdateSelection();
 }
 void SortRows(int col){
  if(busy||rows.Count==0)return;
  var was=Selected();descending=sort==col&&!descending;sort=col;
#if GEN345
  Func<Target,IComparable> key=t=>ColumnKey(t,col);
#else
  Func<Target,IComparable> key=t=>{
   if(col==0)return t.Advance;
   if(t.P==null){if(col==1)return t.Id&65535;if(col==2)return t.Id>>16;if(col==3)return t.Id;return t.Start;}
   switch(col){
    case 1:return t.P.Species*32+t.P.Form;
    case 2:if(t.RoamPlan)return h.Timing(t.Advance);return t.P.Gender;
    case 3:return Gen5.Natures[t.P.Nature];
    case 4:return Gen5.Abilities[t.P.Ability];
    case 5:return t.P.IV.Aggregate(0,(a,b)=>a*32+b);
    default:return t.Shiny;
   }
  };
#endif
  rows=(descending?rows.OrderByDescending(key):rows.OrderBy(key)).ToList();
  table.Invalidate();heading.Invalidate();SelectRow(was==null?-1:rows.IndexOf(was));
 }
 bool CanForecast{get{return ready&&!compact&&page==1&&h!=null&&h.RoamList&&h.InStorm&&criteria.Flash!=0;}}
 void ForecastSelection(){
  var chosen=Selected();if(chosen==null||busy||!CanForecast)return;
  var preceding=rows.Where(t=>t.Advance<=chosen.Advance).ToArray();
  if(!preceding.Any(t=>h.Timing(t.Advance)=="待预判")){Note("已预判到此帧。选中一只后点「开始刷取」。");return;}
  int count=0;
  Work("预判到第 "+chosen.Advance.ToString("N0")+" 帧",()=>count=h.ForecastTo(preceding),()=>{
   WithRows(Criteria(),()=>{
    int selected=rows.FindIndex(t=>t.Advance==chosen.Advance);
    if(selected>=0)SelectRow(selected);
    Note("已排除 "+count+" 个跳帧目标。「可尝试」仍需实际核对。");
   });
  },true);
 }
 string RoamSummary(){
  return rows.Count==0?"未搜索到":
   "已列出 "+rows.Count.ToString("N0")+" 只，选中后只刷这一只。";
 }
 void ShowRows(Filter f){WithRows(f,null);}
 // Consume one page on a worker. Even an empty result can require the entire
 // 3,000,000 draw scan. Publish only a completed page, never a partial sort.
 void WithRows(Filter filter,Action finished,bool append=false){
  var f=filter.Copy();
  var source=h;
  if(!source.Model){
   InstallRows(f,actuals.Where(f.Allow).ToList(),false,false);
   if(finished!=null)finished();
   return;
  }
  int first=append?nextAdvance:f.From;
  var anchor=source.Field;
  Action startQuery=()=>{
   if(!ready||h!=source||source.Field!=anchor)return;
   List<Target> pageRows=null;
   filteringRows=true;
   Work(append?"正在加载更多目标":"正在筛选预测目标",()=>{
    try{
     source.Stopped=false;
     if(stopRequested)throw new OperationCanceledException();
     pageRows=source.CollectPage(f,first,WildPageSize,()=>stopRequested);
    }finally{source.Stopped=false;}
   },()=>{
    if(stopRequested||source!=h||source.Field!=anchor){Note("已停止筛选，保留当前读取点。");return;}
    bool more=pageRows.Count>WildPageSize;
    if(more){nextAdvance=pageRows[WildPageSize].Advance;pageRows.RemoveAt(WildPageSize);}
    InstallRows(f,pageRows,more,append);
    if(finished!=null)finished();
   },true);
  };
  if(busy)afterWork=startQuery;
  else startQuery();
 }
 void InstallRows(Filter f,List<Target> batch,bool more,bool append){
  moreWild=more;
  if(append){
   int old=rows.Count;var held=Selected();
   rows.AddRange(batch);
   if(sort>=0)rows=rows.OrderBy(t=>t.Advance).ToList();
   sort=-1;table.VirtualListSize=rows.Count;table.Invalidate();
   SelectRow(held==null?-1:rows.IndexOf(held));if(rows.Count>old)table.EnsureVisible(old);
   Note(HasWild?WildSummary(f):"已加载 "+rows.Count.ToString("N0")+" 个目标。");Sync();return;
  }
#if GEN345
  nearPage=null;
#endif
  shownWildMax=f.To;
  if(HasWild)FillLocal(f);
  table.BeginUpdate();
  try{
   table.SelectedIndices.Clear();table.VirtualListSize=0;sort=-1;rows=batch;
#if !GEN345
   table.Columns.Clear();
   foreach(string name in page==3?new[]{"重选","表 ID","里 ID","合并值","触发前状态"}:new[]{h.RoamList?"目标帧":h.WildList?"预计推进":"推进","种类",h.RoamList?"时机":"性别","性格","特性","个体值","闪光"})table.Columns.Add(name);
#endif
   table.VirtualListSize=rows.Count;LayoutColumns();table.Invalidate();
  }finally{table.EndUpdate();}
  if(rows.Count==0)Note("未搜索到");
  else if(HasWild)Note(WildSummary(f));
  else if(h.RoamList)Note(RoamSummary());
  else if(h.Still&&route.Scent){
   Note("这里等候时乱数没有推进。请关闭菜单，在附近有人走动的可遇敌区域重新读取。");
  }else if(h.Still&&(route.Surf||route.Rod)){
   Note("此处停止推进，保留 "+actuals.Count+" 条试跑，匹配 "+rows.Count+" 条。换到有行人的水边可再试。");
  }else Note(h.Still?"等候时乱数未推进，只能重放当前个体。匹配 "+rows.Count+" 条。可在对话前重新读取。":route.Fixed?"固定个体，仅显示回读结果。不会尝试改变性格与个体值。":route.Locked?"锁闪，含普通  ·  回读 "+actuals.Count+" 条  ·  匹配 "+rows.Count+" 条":CanFindNear&&(rows.Count==0||rows[0].Advance>128)?"目标太远时，点「寻找近程」试试。":h.Model?"校准通过  ·  "+rows.Count.ToString("N0")+" 条匹配":"已试跑 "+h.Trials+" 次  ·  回读 "+actuals.Count+" 条  ·  "+rows.Count+" 条匹配");
  Sync();
 }
 void Details(){
  var t=Selected();if(t==null)return;
  using(var d=Popup("目标详情",580,403)){
   var v=t.Values();
   var lines=new List<string>{route.Name+"    ·    "+(t.P==null?"表里 ID":v[2]+"    "+v[1])};
   lines.Add((t.WildPlan?"预计触发前推进  ":t.RoamPlan?"预测生成帧  ":t.P==null?"重新确认名字  ":h.BoxMode?"副本内保存次数  ":"触发前推进  ")+v[0]+(h.Model?"     现场校准预测":"     现场试跑已回退"));
   if(t.P!=null){
    lines.Add("性别  "+v[4]+"       性格  "+v[3]+"       特性  "+v[5]+"       形态  "+t.P.Form);
    lines.Add("个体值   "+v[6]+"        觉醒力量  "+v[7]);
#if GEN345
    lines.Add("PID  "+v[8]+"       PSV  "+PsvText(t.P.Pid)+"       XOR  "+v[9]+"       "+v[1]);
#else
    lines.Add("PID  "+v[8]+"       XOR  "+v[9]+"       "+v[1]);
#endif
   }else lines.Add("合并值   "+t.Id.ToString("X8"));
   if(t.P==null)lines.Add("表 ID  "+v[10]+"        里 ID  "+v[11]);
   lines.Add((t.RoamPlan?"生成前状态   ":"触发前状态   ")+v[12]);
   if(t.Other!=null)lines.Add("双遇另一只    "+t.Other.Summary+"    "+t.Other.Pid.ToString("X8"));
   else if(t.P!=null)lines.Add(t.RoamPlan?"仅验证选定目标。遇到跳帧将返回列表。":h.Model?"执行时以游戏实际生成的个体为准。":"按键触发耗时  "+t.Frames+"  帧。");
   for(int i=0;i<lines.Count;i++)Caption(d,lines[i],20,12+i*39,540,38,i==0);
   var close=Btn(d,"",d.Close,true);close.Text="关闭";close.SetBounds(438,345,122,40);d.CancelButton=close;d.ShowDialog(this);
  }
 }
 void AreaInfo(){
  if(!ready)return;
  if(HasTable){TextDialog("当地可遇到的宝可梦",h.Area.Describe()+"\r\n\r\n校准遇到  "+ShortRow(h.Sample));return;}
  if(page==2){TextDialog("双亲与遗传",h.Field.Parents(h.Sample.P));return;}
  var log=actuals.Select(t=>"推进 "+t.Advance+"    "+ShortRow(t)).ToArray();
  TextDialog("现场遇敌记录",h.Field.Describe()+"\r\n\r\n校准   "+ShortRow(h.Sample)+"\r\n\r\n"+string.Join("\r\n\r\n",log));
 }
}

sealed partial class Hunt {
 internal List<Target> CollectPage(Filter rule,int start,int count,Func<bool> cancelled){
  var prior=ScanProgress;
  try{
   ScanProgress=pos=>{
    if(cancelled())throw new OperationCanceledException();
    Gauge("已检查帧数",pos-start+1,rule.To-start+1);
   };
   if(cancelled())throw new OperationCanceledException();
   if(!rule.IdPage&&!PossibleClockTarget(rule))return new List<Target>();
   IEnumerable<Target> source=WildList?WildRows(rule,start,rule.To):
      RoamList?RoamTargets(start,rule.To,rule.Flash):FilteredPredictions(start,rule.To,rule);
   var result=source.Where(rule.Allow).Take(count+1).ToList();
   if(cancelled())throw new OperationCanceledException();
   return result;
  }finally{ScanProgress=prior;}
 }
}
