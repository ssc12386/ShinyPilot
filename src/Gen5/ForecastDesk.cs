using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

// Stable view over the live result control, even before the first search.
partial class Window {
 sealed partial class PilotWorkspace {
  bool desk,canReturn,selectionPending;
  public void AfterSelection(){
   if(!desk||selectionPending||!IsHandleCreated||IsDisposed)return;
   selectionPending=true;
   BeginInvoke((Action)(()=>{
    selectionPending=false;
    if(!IsDisposed&&desk)Reflow();
   }));
  }

  const int RangeY=356;
  Button ReadAgain{get{
#if FOURTH
   return app.capture;
#else
   return app.read;
#endif
  }}
  Button Refilter{get{
#if FOURTH
   return app.filter;
#else
   return app.apply;
#endif
  }}
  Button RunChosen{get{
#if FOURTH
   return app.hit;
#else
   return app.start;
#endif
  }}
  string CurrentTarget{get{
#if FOURTH
   return Page==1&&app.special.SelectedIndex==0?app.choice.Text:SelectedName;
#else
   return Page==0&&app.method.SelectedIndex==0?"草丛走动":app.method.Text.Length==0?SelectedName:app.method.Text;
#endif
  }}
  string SpeciesLabel{get{
#if FOURTH
   return app.species.SelectedIndex>0?app.species.Text:HasSpecies?"当地全部（"+(app.species.Items.Count-1)+" 种）":"全部种类";
#else
   return app.HasTable||app.table.VirtualListSize>0&&app.wildChoice.SelectedIndex>=0?app.wildChoice.Text:"全部种类";
#endif
  }}
  bool HasSpecies{get{
#if FOURTH
   return ReadyHere&&app.species.Items.Count>1;
#else
   return app.HasTable&&app.wildChoice.Items.Count>1;
#endif
  }}
  string DeskState(){
   if(!desk)return canReturn?"|peek":"";
   return "|desk|"+app.p.Live+"|"+app.p.Held+"|"+ReadyHere+"|"+app.detail.Text+"|"+RunChosen.Enabled+"|"+RunChosen.Text+"|"+app.table.VirtualListSize+"|"+
     app.seedButton.Text+"|"+app.seedButton.Visible+"|"+app.seedButton.Enabled+"|"+app.preferSeeds+"|"+
     CurrentTarget+"|"+app.AdvanceCaption+"|"+SpeciesLabel+"|"+app.table.SelectedIndices.Count+"|"+app.error+
#if FOURTH
     "|"+app.allowSeedClock;
#else
     "|"+app.nextWild.Visible+"|"+app.makeEgg5+"|"+app.hatchEgg5+"|"+app.eggCount5;
#endif
  }
  bool ReadyHere{get{
#if FOURTH
   return app.position!=null&&app.p.Held;
#else
   return app.ready&&app.p.Held;
#endif
  }}
  bool LoadedSave{get{return Page!=3&&!String.IsNullOrEmpty(SavePath);}}
  bool WaitingForGame{get{return !app.p.Live&&!app.busy;}}
  string EmptyHint(){
   if(Pair)return "请先选择对应的游戏版本";
   if(app.OpeningGame)return app.StartupStatus;
   if(app.busy)return app.runCaption;
#if FOURTH
   if(ReadyHere&&Page==0)return app.position.WildEmpty4();
#elif GEN345
   if(ReadyHere&&Page==0)return app.EmptyWalk5()??"未搜索到";
#endif
   if(ReadyHere)return "未搜索到";
   if(!app.p.Live){
    if(Unavailable)return "请选择游戏文件";
    if(Page==3)return app.AutoNameReady?"打开独立新游戏后将自动起名":"先设置主角名字，或打开独立新游戏手动输入";
    return LoadedSave?"打开游戏后，在目标位置读取":"拖入存档，或点击「导入存档」开始";
   }
   return app.p.Held?"请恢复手动操作，再读取当前位置":"在游戏窗口站好位置，点击「读取当前位置」";
  }
  string lastProgress;
  public void RefreshRun(){
   if(!desk||!app.busy||IsDisposed||!Visible)return;
   if(app.OpeningGame&&app.emptyResults.Visible&&app.emptyResults.Text!=app.StartupStatus)
      app.emptyResults.Text=app.StartupStatus;
   string p=ProgressText()+"|"+app.runFill.Width+"|"+app.GameCanStop;
   if(lastProgress!=p){lastProgress=p;Invalidate();}
  }
  string ProgressText(){
   if(app.OpeningGame)return app.StartupStatus;
#if !FOURTH
   // Keep live counts in view even if a long engagement message would be clipped.
   if(app.progressDetail.Length!=0&&!app.stopRequested)
    return app.runCaption+"  ·  "+app.progressDetail;
#endif
   string title=app.runTitle.Text.Trim();
   if(title.Length==0)title=app.runCaption;
   string progress=app.runStatus.Text.Replace("\r"," ").Replace("\n","  ").Trim();
   return progress.Length==0?title:title+"  ·  "+progress;
  }
  void PlaceResults(int cw,int ch){
   if(app.grid==null||app.table==null||app.emptyResults==null)return;
   var box=R(435,269,w-486,h-429);
   if(app.grid.Parent!=this)app.grid.Parent=this;
   if(app.grid.Bounds!=box)app.grid.Bounds=box;
   app.grid.Visible=!SharedDesk;
   app.table.Visible=true;
   app.heading.Visible=true;
   app.FitResultTable();
   ((PredictionTable)app.table).PickingLocked=app.busy;
   bool empty=app.table.VirtualListSize==0;
   if(empty){
    var label=app.emptyResults;
    if(label.Parent!=app.grid)label.Parent=app.grid;
    label.Text=EmptyHint();
    label.Bounds=app.table.Bounds;
    label.TextAlign=ContentAlignment.MiddleCenter;
    label.BackColor=Color.White;label.ForeColor=C(Dim);
    label.BringToFront();
   }
   app.emptyResults.Visible=empty;
   if(app.grid.Visible&&Controls.GetChildIndex(app.grid)!=0)app.grid.BringToFront();
  }
  void Peek(){app.ShowGamePane();}
  void MainAction(){
   if(app.busy){
    ActionBox("停止",53,h-119,316,43,0xb93838,app.StopOrResume,app.GameCanStop);
    return;
   }
   if(WaitingForGame){
    if(Pair)ActionBox("选择版本",53,h-119,316,43,Gold,PairMenu);
    else if(Unavailable)ActionBox("选择游戏文件",53,h-119,316,43,Gold,PickLocal);
    else if(Page==3)ActionBox("打开新游戏",53,h-119,316,43,Gold,app.OpenGame);
    else if(LoadedSave){
     ActionBox("更换存档",53,h-119,153,43,White,Import);
     ActionBox("打开游戏",216,h-119,153,43,Gold,app.OpenGame);
    }else ActionBox("导入存档",53,h-119,316,43,Gold,Import);
    return;
   }
   bool paused=app.p.Held;
   ActionBox(ReadyHere?"重新读取":"读取当前位置",53,h-119,paused?153:316,43,paused?Dark:Gold,
    ()=>{if(ReadAgain.Enabled)ReadAgain.PerformClick();},ReadAgain.Enabled);
   if(paused)ActionBox("恢复手动",216,h-119,153,43,White,app.StopOrResume);
  }
  void PickSpecies(){
   if(!HasSpecies||Page!=0)return;
   var m=Menu();
#if FOURTH
   var picker=app.species;
#else
   var picker=app.wildChoice;
#endif
   for(int i=0;i<picker.Items.Count;i++){
    int n=i;
    Add(m.Items,picker.GetItemText(picker.Items[i]),()=>{
      if(!HasSpecies||n>=picker.Items.Count||picker.SelectedIndex==n)return;
      picker.SelectedIndex=n;
#if FOURTH
      app.ChooseLocal4();
#else
      app.ChooseLocal();
#endif
    },i==picker.SelectedIndex);
   }
   Pop(m);
  }
  void ToggleSeed(){
#if FOURTH
   app.UseSeedOptions(!app.preferSeeds,!app.preferSeeds);
#else
   if(app.BridgeShadowPage5)return;
   app.preferSeeds=!app.preferSeeds;app.SaveSettings();
   if(!app.preferSeeds&&app.nearPage!=null&&app.nearPage.Preferred&&app.ready)app.Refilter();
   app.Sync();
   app.Note(app.preferSeeds?"已开启优先反查。选好条件后，点击下方筛选按钮。":"已关闭反查，沿用当前读取点。");
#endif
  }
  void DeskButton(Button button,string label,int x,int y,int width,int height,int color=White){
   bool enable=button.Visible&&button.Enabled;
   bool hot=Hit(label,x,y,width,height,()=>{if(button.Visible&&button.Enabled)button.PerformClick();},enable);
   bool dark=color==Dark;
   int shade=!enable?0xeff0f1:hot?(dark?0x3b404a:color==Gold?0xffc026:Selected):color;
   Box(x,y,width,height,shade,6,enable&&color==White?(hot?Amber:Line):-1);
   TextAt(label,x+3,y,width-6,height,14,!enable?0x9098a5:dark?White:Ink,color!=White,1);
  }
  void DeskLink(Button button,int x,int y,int width){
   if(!button.Visible)return;
   string label=button.Text;
   bool hot=Hit(label,x,y,width,34,button.PerformClick,button.Enabled);
   TextAt(label,x,y,width,34,13,!button.Enabled?0x979da6:hot?Ink:Dim,false,2);
  }
  void DeskFilters(){
   Box(29,173,364,h-228,White,11,Edge);
   string title=new[]{"遇敌方式","定点目标","孵蛋目标","目标 ID"}[Page];
   TextAt(title,52,190,123,35,18,Ink,true);
   if(Pair){
    TextAt("这份存档适用于两个版本",53,238,316,37,15,Ink,true);
    TextAt("在上方选定版本后将自动打开游戏。",53,282,316,36,14,Dim);
    MainAction();return;
   }
   if((Page==0||Page==2)&&app.areaButton.Visible)DeskLink(app.areaButton,164,190,90);
   if(Page==1){
#if !FOURTH
    Link("查找定点",168,190,88,35,app.FindTarget,2);
#endif
   }
   bool guide=Hit("查看站位图",268,190,101,35,Guide);
   Art("CircleHelpmuted",272,199,17,17);
   TextAt(Page==3?"停手画面":"查看站位图",291,190,78,35,13,guide?Ink:Dim,false,2);
   if(Page==3)IdPanel();
#if !FOURTH
   else if(Page==2)NurseryHeader();
#endif
   else{
    bool choose=Hit("选择目标",53,234,316,41,TargetMenu);
    Box(53,234,316,41,Selected,6,choose?Amber:0xffdf83);
    TextAt(CurrentTarget,66,234,269,41,14,Ink,true);
    Art("ChevronDownmuted",341,246,16,16);
   }
   int hy=Page==3?IdAdvice:285;
   Box(53,hy,316,59,Paper,7);
   Art("MapPinmuted",65,hy+12,17,17);
   string hint=Advice.Replace("\r","").Trim();
#if FOURTH
   if(Page==1&&ReadyHere&&app.position.LocalLake4)
    hint="已按当前读取点筛选，无需重新进档。\n暴鲤龙会游动，部分帧无法对话。";
   if(Page==0&&ReadyHere)hint=app.position.LocalWild4?
    "已读取当地种类，按当前位置查找。\n改条件可直接筛选，换站位再读取。":
    "已读取当地种类，改条件后直接筛选。\n切换站位或遇敌方式后再读取。";
   if(Page==0&&ReadyHere&&!app.position.TimedLab&&app.position.SingleGrass4)
    hint=(app.position.PredictableGrass?"未测到可用的推进。":"走草消耗与预测不符。")+"\n仅可核对实测第 "+app.position.Offset.ToString("N0")+" 帧。";
#endif
#if !FOURTH
   if(Page==2)hint="先寄放双亲，队伍留出空位。\n在老爷爷正下方，面朝上，关闭对话。";
   else if(app.route!=null&&Page==0&&app.route.Scent)hint="队首的场外招式只留「甜甜香气」。\n站在草丛或洞穴，关掉菜单后读取。";
   else if(app.route!=null&&Page==0&&app.route.Rod)hint="面朝要钓鱼的水格，登记钓竿。\n关闭菜单，先别抛竿。";
   else if(app.route!=null&&Page==0&&app.route.Name=="普通草丛 · 走动")hint="站在能左右走动的普通草丛中。\n关掉喷雾和菜单，再读取。";
#endif
   string[] note=hint.Split('\n');
   if(note.Length==1&&hint.Length>20)note=new[]{hint.Substring(0,20),hint.Substring(20)};
   TextAt(note[0],91,note.Length>1?hy+7:hy+18,266,21,13,Dim);
   if(note.Length>1)TextAt(string.Join(" ",note.Skip(1)),91,hy+29,266,21,13,Dim);
   TextAt(Page==3?(Gen==4?"最大延迟帧数":"最大重选次数"):Gen==4?"搜索范围（帧）":"搜索范围（次）",53,EntryY(0),163,40);
   EntryFrame(0);
   if(Page!=3){
    Check("仅闪光",53,403,113,34,app.shiny);
    bool more=Hit("筛选条件",271,403,98,34,app.MoreFilters);
    Art("SlidersHorizontalmuted",282,412,16,16);
    TextAt("筛选条件",306,403,63,34,13,more?Ink:Dim,false,2);
    if(Page==0)Choice("种类",HasSpecies||app.table.VirtualListSize>0?SpeciesLabel:"读取后可选",446,PickSpecies,ReadyHere&&HasSpecies);
    else if(Page==1){
     TextAt("地点",53,446,72,37);
     TextAt(LocationText,124,446,245,37,14,Dim,false,2);
    }else{
#if FOURTH
     Check("自动领蛋",53,446,146,37,app.collectEgg);
     Check("自动孵化",211,446,158,37,app.hatchEgg);
#else
     NurseryOptions();
#endif
    }
#if !FOURTH
    if(app.BridgeShadowPage5)TextAt("仅筛选当前鸟影",53,534,220,36,14,Dim);
    else
#endif
    {
     bool seed=Hit("优先反查 Seed",53,534,230,36,ToggleSeed);
     Box(53,544,16,16,app.preferSeeds?Gold:White,3,seed?Amber:app.preferSeeds?Gold:Line);
     if(app.preferSeeds)TickMark(53,544,Ink);
     bool timing=
#if FOURTH
      app.allowSeedClock;
#else
      app.p.Live?app.p.Fast:app.useFast&&TimeModel5.FastSupported(app.Code);
#endif
     TextAt(timing?"优先反查 Seed · 自动调时":"优先反查 Seed",78,534,222,36);
    }
    Link("调节时间",281,534,88,36,app.AdjustClock,2);

   }
   if(ReadyHere&&!app.busy){
    bool auto=
#if FOURTH
     app.preferSeeds&&app.allowSeedClock&&app.shiny.Checked&&!app.position.Id&&app.position.CanTimeLab&&!app.position.ManualSeedStream;
#else
     app.CanFilterTime;
#endif
    DeskButton(Refilter,auto?"筛选并反查起点":"按条件重新筛选",53,576,316,39,Gold);
   }
   MainAction();
  }
  void DeskMain(){
   int right=w-51;
   Box(413,173,w-442,h-228,White,11,Edge);
   TextAt("预测目标",435,190,83,35,18,Ink,true);
   string count=CountText(app.table.VirtualListSize);
   int size=Math.Max(34,count.Length*9+14);
   Box(521,196,size,23,Paper,4);
   TextAt(count,521,195,size,25,13,Dim,true,1);
   if(Page!=3&&ReadyHere&&!app.busy
#if !FOURTH
      &&!app.BridgeShadowPage5
#endif
   ){
    int left=521+size+14;
#if FOURTH
    ActionBox(app.position.LocalLake4?"原地查找":"一键反查",left,190,100,35,White,app.OfferNearSeed);
#else
    ActionBox("一键反查",left,190,100,35,White,app.OfferNearSeed);
#endif
   }
#if !FOURTH
   DeskLink(app.nextWild,right-302,190,85);
#endif
#if FOURTH
    if(ReadyHere)DeskLink(app.seedButton,right-205,190,106);
#else
    if(!app.SeedWild)DeskLink(app.seedButton,right-205,190,106);
#endif
   if(app.p.Live)ActionBox("游戏窗口",right-87,190,87,35,White,Peek);

   string context="";
   if(!ReadyHere&&!app.busy&&app.table.VirtualListSize>0)context="上次结果 · 仅供核对";
   int setup=right-92;
   bool waiting=false;
#if !FOURTH
   waiting=app.p.Live&&!app.busy&&!app.p.Responsive;
#endif
   if(!waiting&&app.p.Live&&app.exportNow.Enabled&&!app.busy&&!app.p.Held)
    ActionBox("一键导出",right-192,190,96,35,White,ExportNow);
   if(waiting){
    setup=right-185;
    Box(right-77,242,7,7,0xb93838,4);
    TextAt("未响应",right-68,229,68,33,13,0xb93838,false,2);
   }
   bool cols=Hit("表格设置",setup,229,92,33,()=>((PredictionTable)app.table).ChooseColumns());
   Box(setup,229,92,32,cols?Selected:White,6,cols?Amber:Line);
   TextAt("表格设置",setup,228,92,33,13,Ink,false,1);
   if(context.Length>0)TextAt(context,435,229,setup-446,33,14,Dim);
   int line=h-155;
   if(app.busy){
    OperationLine(ProgressText(),435,line,right-435,34,Ink);
    int span=right-435;
    Box(435,line+36,span,4,Edge,2);
#if FOURTH
    if(app.runTrack.Visible&&app.runTrack.Width>0)
     Box(435,line+36,Math.Max(3,Math.Min(span,(int)(span*(double)app.runFill.Width/app.runTrack.Width))),4,Gold,2);
#else
    // The old overlay is hidden on the desktop. Its child controls report
    // Visible=false even when an operation has a valid numerator and total.
    if(app.progressGoal>0&&app.progressDone>0)
     Box(435,line+36,Math.Max(3,(int)((long)span*app.progressDone/app.progressGoal)),4,Gold,2);
#endif
   }else if(!String.IsNullOrEmpty(Status)){
    bool unsafeState=app.error||ActionNotice30.Problem(Status);
    if(unsafeState||ActionNotice30.Prompt(Status)){
     Hit("查看完整提示",435,line,right-435,38,RunLog);
     OperationLine(Status,435,line,right-435,38,unsafeState?0xb23329:Ink);
    }
   }
   Box(435,h-112,right-435,1,Edge);
   string info=app.detail.Text.Trim().Replace("\r","").Replace("\n","  ·  ");
   bool chosen=app.table.SelectedIndices.Count==1&&app.table.SelectedIndices[0]<app.table.VirtualListSize;
   if(!chosen&&(app.table.VirtualListSize==0||info==Status||info.StartsWith("选择一行目标")||info.StartsWith("选择目标后点")))info="";
#if FOURTH
   if(!chosen&&app.table.VirtualListSize>0&&app.position!=null&&app.position.TimedLab&&app.position.PtGrass)
    info="将重读启动存档并使用甜甜香气。过期后请重新筛选。";
#endif
   bool inspect=Hit("查看目标详情",435,h-106,right-647,45,()=>{
#if FOURTH
    app.ShowSelectedTarget();
#else
    app.Details();
#endif
   },chosen);
   if(info.StartsWith("此行不可执行"))info=app.detail.Text.Split('\n')[0].Trim();
   if(chosen){
    int index=app.table.SelectedIndices[0];
    var row=app.table.Items[index];
    if(row.SubItems.Count>=16){
     var v=row.SubItems;
     string title=v[14].Text+"    "+v[5].Text+"     PID  "+v[2].Text+"     PSV  "+v[12].Text;
     string[] stat={"HP","攻击","防御","特攻","特防","速度"};
     string values=String.Join("   ",Enumerable.Range(0,6).Select(i=>stat[i]+" "+v[6+i].Text));
     TextAt(title,435,h-109,right-647,24,14,inspect?0x906500:Ink,true);
     TextAt(values,435,h-86,right-647,24,13,Dim);
    }else TextAt(info,435,h-106,right-647,42,13,Ink,true);
   }else TextAt(info,435,h-106,right-647,42,13,Dim);
   bool opts=Hit("选项",right-204,h-106,66,42,app.Options);
   Art("SlidersHorizontalmuted",right-201,h-93,16,16);
   TextAt("选项",right-179,h-106,37,42,13,opts?Ink:Dim);
   string label=RunChosen.Text=="开始刷取"?"刷选中目标":RunChosen.Text;
#if !FOURTH
   if(Page==2)label=app.eggCount5>1?"连领 "+app.eggCount5+" 颗":app.hatchEgg5?"领取并孵化":"领取目标蛋";
#endif
   ActionBox(Page==3?"刷选中 ID":label.Length==0?"刷选中目标":label,right-132,h-106,132,39,Dark,
    ()=>{if(RunChosen.Enabled&&RunChosen.Visible)RunChosen.PerformClick();},
    !app.busy&&ReadyHere&&RunChosen.Enabled&&RunChosen.Visible&&app.table.SelectedIndices.Count>0);
  }
 }
}

internal static class ActionNotice30 {
    static readonly string[] stopWords={"失败","无法","不符","不能","未导出","未能","异常","出错","锁闪","未响应","没有读到","未读到","未识别","读数已","有变化","发生变化","已停下","已中断","已失效","已过期","暂不支持","不足","超时","暂勿","未核实","不一致","未确认","未命中","没有命中","未找到","无法确定"};
    static readonly string[] attention={"已保留","已暂停自动","手动检查","请手动","需手动","恢复手动后","保存游戏","请先保存","请在游戏内保存","请决定昵称","请确认","请重新","请先恢复","暂时不要","其他闪光","另一只闪光","请保留","请勿","上次存档未","请检查"};
    static bool Has(string s,string[] words){
        if(string.IsNullOrWhiteSpace(s))return false;
        foreach(string k in words)if(s.IndexOf(k,System.StringComparison.Ordinal)>=0)return true;
        return false;
    }
    internal static bool Problem(string text){
        return Has(text,stopWords)||(!string.IsNullOrEmpty(text)&&
            (text.Contains("预期栏位以外")||text.Contains("的原队伍已变")||text.Contains("尚未核实")));
    }
    internal static bool Prompt(string text){
        return Has(text,attention)||(!string.IsNullOrEmpty(text)&&
            (text.Contains("查看捕获结果")||text.Contains("请点「恢复手动」")||text.Contains("请点手动操作")||
             text.Contains("保留当前画面")||text.Contains("确认后再读取")||text.Contains("请在游戏中保存")));
    }
}
