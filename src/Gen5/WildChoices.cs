using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;


#if GEN345
sealed partial class Hunt {
 internal string WalkLimit5(Filter f){
  if(!NormalSteps||Route.Surf||Sample==null||Field==null||f==null)return null;
  if(!WildList){
   if(Sample.P!=null&&Sample.P.IV!=null&&Field.IV!=null&&!Sample.P.IV.SequenceEqual(Field.IV))
    return "试走时个体值发生变化，无法预测后续目标。请在草丛或洞内换个位置读取。";
   return WildReason??"走动试遇未通过校准，只能筛选实遇记录。";
  }
  if(f.Species!=null&&!Area.Species.Any(f.Species.Contains))
   return "当地没有选定的宝可梦。请选择「当地全部」重新筛选。";
  if(Still)return "这里无法安全推进，只能复现试遇。可改用已录音的聒噪鸟推进后再读取。";
  if(!f.AcceptIV(Field.IV))return "当前读取点的个体值不符合条件。请放宽个体值或觉醒力量后重新筛选。";
  return f.From.ToString("N0")+" 至 "+f.To.ToString("N0")+" 内没有符合条件的"+(f.Flash==2?"方闪":f.Flash==3?"星闪":f.Flash!=0?"闪光":"目标")+"。可扩大范围或放宽条件后重新筛选。";
 }
}
#endif

partial class Window {
 Picker wildChoice;
 ActionButton nextWild;
 int[] wildIds=new int[0];
 const int WildPageSize=500;
 int nextAdvance;
 bool moreWild;
 bool HasWild{get{return ready&&page==0&&h!=null&&h.Wild;}}
 bool HasTable{get{return HasWild&&h.Area!=null;}}
 // Bridge shadows belong to this live field. Keep the user's setting for every other route.
 bool BridgeShadowPage5{get{
#if GEN345
  return page==0&&((route!=null&&route.Name=="桥上鸟影")||(ready&&h!=null&&h.ShadowSite5));
#else
  return false;
#endif
 }}
 bool SeedWild{get{return HasWild&&!BridgeShadowPage5&&h.WildList&&criteria.Flash!=0&&preferSeeds&&script==route.InputFor(p.Code)&&h.CanTryWildSeed;}}
 bool CheckWild{get{return HasWild&&!h.Model&&!h.Still;}}
 void BuildWild(){
  wildChoice=List(this,10);wildChoice.Name="localSpecies";wildChoice.DropDownWidth=268;
  wildChoice.SelectionChangeCommitted+=(sender,args)=>Safe(ChooseLocal);
  nextWild=Btn(this,"",NextWildPage);nextWild.Name="moreWildTargets";nextWild.Text="更多候选";nextWild.Font=Skin.Font(10,true);
  tips.SetToolTip(nextWild,"沿用本次读取，加载下一批候选。不会推进游戏。");
  range.TextChanged+=(sender,args)=>{
   if(!filling&&!busy&&HasWild){
    table.SelectedIndices.Clear();UpdateSelection();
    Note("范围已修改，按回车或点击「重新筛选」。");
   }
  };
 }
#if GEN345
 object walkFilterPoint5;
 Filter walkFilter5;
 string EmptyWalk5(){
  if(!HasWild||h.Field==null||!ReferenceEquals(h.Field,walkFilterPoint5)||walkFilter5==null||nearPage!=null)return null;
  return h.WalkLimit5(walkFilter5);
 }
#endif
 void FillLocal(Filter f){
#if GEN345
  walkFilterPoint5=h.Field;walkFilter5=f;
#endif
  if(!HasTable)return;
  wildIds=h.Area.Species.ToArray();
  var choices=new List<string>{"当地全部（"+wildIds.Length+" 种）"};
  choices.AddRange(wildIds.Select(h.Area.Description));
  int index=0;
  if(f.Species!=null){
   if(f.Species.Count==1)index=Array.IndexOf(wildIds,f.Species.First())+1;
   if(index==0){index=choices.Count;choices.Add("筛选 · "+speciesQuery);}
  }
  Fill(wildChoice,choices,index);
  tips.SetToolTip(wildChoice,h.Area.Title+"。选择种类后筛选，具体分布见「当地种类」。");
 }
 void ChooseLocal(){
  if(busy||!HasTable)return;
  int i=wildChoice.SelectedIndex;
  if(i<0||i>wildIds.Length)return;
  criteria.Species=i==0?null:new HashSet<int>{wildIds[i-1]};
  speciesQuery=i==0?"":Gen5.Name(wildIds[i-1]);
  Refilter();
  // A species selection is a local filter. Only the dedicated button may reset.
 }
 void NextWildPage(){
  if(busy||!ready||!moreWild||!h.Model)return;
  var f=Criteria().Copy();
  if(!CurrentWildRange(f)){Refilter();return;}
#if GEN345
  if(nearPage!=null)f.To=nearPage.Rule.To;
#endif
  WithRows(f,null,true);
 }
 int shownWildMax;
 bool CurrentWildRange(Filter f){return shownWildMax==f.To;}
 string WildSummary(Filter f){
  if(rows.Count==0)return "未搜索到";
  if(!h.WildList)return h.WildReason??"仅保留实际遇敌记录。";
  if(f.Species!=null&&!h.Area.Species.Any(f.Species.Contains))return "所选种类不在当前遇敌表。请从「当地全部」重选。";
  if(!f.AcceptIV(h.Field.IV))return "当前起点的个体值不符合条件。"+(SeedWild?"可按条件反查启动时间。":"请调整个体值条件或换起点后重读。");
  if(h.Still)return "这里无法自然推进，只显示当前能触发的目标。";
#if GEN345
  return "已找到 "+rows.Count.ToString("N0")+" 个预测目标。"+(moreWild?"可继续加载。":"");
#else
  return moreWild?"已列出 "+rows.Count+" 个预测目标，可继续加载。":"请选择目标再开始。"+(SeedWild?"目标太远可点「反查近程」。":"执行时将核对实际个体。");
#endif
 }
 bool CanFilterTime{get{return ready&&!BridgeShadowPage5&&preferSeeds&&criteria.Flash!=0&&h!=null&&script==route.InputFor(p.Code)&&
    (SeedWild||!h.Wild&&h.SupportsAutoClock&&(p.FreshForSearch||h.EggMode||h.WorkingField5));}}
 void FilterWithSeed(){
  if(busy||!ready)return;
  if(CanFilterTime)FindWildNear();else Refilter();
 }
 void FindWildNear(){
  if(busy||!CanFilterTime)return;
  var f=Criteria().Copy();
  if(h.Wild&&f.Species!=null&&!h.Area.Species.Any(f.Species.Contains)){Refilter();return;}
  var original=h;Hunt selected=null;
#if GEN345
  if(original.SupportsAutoClock){ComparePreferred(f);return;}
  original.PermitRestart=()=>ConfirmSeedChange(original.SupportsAutoClock);
#endif
  Work(original.SupportsAutoClock?"正在反查启动时间":"正在反查近程目标",()=>{
   original.Begin();
   selected=original.PreferSeed(f,true,new List<Target>(),()=>stopRequested);
  },()=>{
   h=selected;
   if(h!=original){
    actuals.Clear();actuals.Add(h.Sample);
    Log("近程起点  "+h.Field.Describe()+"\r\n"+h.Sample.Details());
   }
   WithRows(f,()=>{if(rows.Count==0)Note("未搜索到");else if(h.SeedInfo!=null)Note(h.SeedInfo);});
  },true);
 }
 void VerifyWild(){
  if(busy||!CheckWild)return;
  var f=Criteria().Copy();
  if(h.Area!=null&&f.Species!=null&&!h.Area.Species.Any(f.Species.Contains)){Note("请先从当地种类中选择目标。");return;}
  if(h.LastHit>=0){ContinueWild();return;}
  var extra=new List<Target>();
  Work("正在现场验证所选条件",()=>{
   h.Begin();h.Found=t=>{if(t.Advance!=h.Sample.Advance)extra.Add(t);};h.Enough=f.Allow;
   try{h.Explore(Math.Max(f.From,h.Sample.Advance+1),f.To,f.Flash!=0);}
   catch(OperationCanceledException){if(!stopRequested||!p.Held)throw;}
  },()=>{
   actuals.AddRange(extra);ShowRows(f);
   Note(stopRequested?"已停止。保留已核对的记录。":rows.Count>0?"已核对现场遇敌，请选中后开始。":"未找到符合条件的现场记录。");
  },true);
 }
}
