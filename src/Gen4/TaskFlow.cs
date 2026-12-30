using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

partial class Window {
 Label sectionTitle,railHeading,emptyResults;
 Panel walkthrough;
 StationPreview station;
 Label refTitle,refBody,standbyName,standbyNote;
 Panel running,runTrack,runFill;
 Label runTitle,runStatus;
 string runCaption="";
 Panel standby;
 
 void BuildStandby(){
  standby=Box(stage,Skin.C(0x152640));
  standby.Paint+=(s,e)=>{
   var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
   int x=standby.Width/2,y=standby.Height/2-93;
   using(var ring=new Pen(Skin.C(0x2b4262),1.2f)){
    g.DrawEllipse(ring,x-82,y-82,164,164);g.DrawEllipse(ring,x-63,y-63,126,126);
   }
   Skin.Surface(g,new Rectangle(x-40,y-47,80,94),Skin.C(0x223e62),Skin.C(0xadc9eb),12,2);
   Skin.Surface(g,new Rectangle(x-31,y-38,62,37),Skin.C(0x4662b5),Skin.C(0x4662b5),5);
   Skin.Surface(g,new Rectangle(x-19,y+8,38,28),Skin.C(0x6f91b7),Skin.C(0x6f91b7),4);
   Skin.Symbol(g,"▶",x+1,y-20,Color.White);
   using(var pen=new Pen(Color.White,2)){
    g.DrawLine(pen,x-35,y+22,x-25,y+22);g.DrawLine(pen,x-30,y+17,x-30,y+27);
    g.DrawEllipse(pen,x+25,y+23,2,2);g.DrawEllipse(pen,x+31,y+17,2,2);
   }
  };
  standbyName=LabelOn(standby,14,true);standbyName.TextAlign=ContentAlignment.MiddleCenter;standbyName.ForeColor=Color.White;
  standbyNote=LabelOn(standby,10);standbyNote.TextAlign=ContentAlignment.MiddleCenter;standbyNote.ForeColor=Skin.C(0xbbcde8);
 }
 void PlaceStandby(bool on){
  bool cold=!on&&!compact,needSave=page!=3&&p.Save==null;
  standby.Visible=cold;
  ds.Visible=stageTitle.Visible=!cold;
  if(cold)pad.Visible=false;else if(controllerOpen)pad.Visible=true;
  if(cold){
   if(standby.Bounds!=stage.ClientRectangle){standby.Bounds=stage.ClientRectangle;standby.Invalidate();}
   standby.BringToFront();
   int w=stage.Width,y=stage.Height/2;
   standbyName.Text=needSave?"开始游戏":page==3?"独立新游戏":choosePair?"选择游戏版本":p.Game.Label(false);
   standbyNote.Text=busy?"正在载入，请稍候":MissingGame&&!NeedsVersion?MissingGameText:needSave?"拖入或选择 .sav / .dsv 存档，自动打开游戏":page==3?"不会覆盖已导入的存档":choosePair?"在右上角选好版本后自动打开":p.Rom==null?"点击下方按钮选择对应的 .nds 文件":"已载入存档副本";
   standbyName.SetBounds(4,y-16,w-8,37);standbyNote.SetBounds(6,y+20,w-12,42);
   var action=needSave?import:launch;
   action.Parent=standby;
   action.SetBounds((w-166)/2,y+75,166,44);action.BringToFront();
   action.BackColor=Skin.C(0x4064bf);action.ForeColor=Color.White;
   if(needSave)action.Text="选择存档";
   else if(page!=3){
    import.Parent=header;import.SetBounds(region.Left-128,12,116,38);
    import.BackColor=Skin.Head;import.ForeColor=Skin.Ink;
   }
  }
  if(compact){
   import.Parent=header;launch.Parent=header;
   import.SetBounds(5,3,116,33);launch.SetBounds(128,3,116,33);
   exportNow.SetBounds(252,3,108,33);
  }
 }

 ActionButton timeButton;
 void InitFlow(){
  InitCatch();
  timeButton=Btn(rail,"",AdjustClock);timeButton.Text="调节时间";timeButton.Name="adjustClock";
  tips.SetToolTip(timeButton,"设置下次打开游戏时的日期和时间。");
  InitAdvance();
  railHeading=LabelOn(rail,9,true);railHeading.Text="选择任务";railHeading.ForeColor=Skin.C(0x9eb4d2);
  sectionTitle=LabelOn(this,17,true);sectionTitle.ForeColor=Skin.Navy;
  walkthrough=Frame(this);
  station=new StationPreview();walkthrough.Controls.Add(station);
  BuildStandby();
  refTitle=LabelOn(walkthrough,12,true);refTitle.ForeColor=Skin.Navy;
  refBody=LabelOn(walkthrough,11);refBody.ForeColor=Skin.Muted;refBody.TextAlign=ContentAlignment.TopLeft;
  running=Box(this,Skin.Page);running.Visible=false;
  runTitle=LabelOn(running,16,true);runTitle.TextAlign=ContentAlignment.MiddleCenter;
  runStatus=LabelOn(running,11);runStatus.TextAlign=ContentAlignment.MiddleCenter;runStatus.ForeColor=Skin.Muted;
  runTrack=Box(running,Skin.C(0xe1e3e6));runFill=Box(runTrack,Skin.C(0xffbd1e));
  tips.SetToolTip(tabs[1],"在目标列表中选择御三家、定点或赠送宝可梦。");
  tips.SetToolTip(tabs[2],"用于培育屋生蛋、领蛋和孵化。");
  tips.SetToolTip(compactTools,"最近存档、导出、键位和设置");
  foreach(Button b in new Button[]{tabs[0],tabs[1],tabs[2],tabs[3],recent,history,compactTools,keyButton,timeButton}){
   var action=(ActionButton)b;action.Inset=13;action.LeftAligned=true;action.Font=Skin.Font(10,true);
  }
  foreach(Button b in new Button[]{import,exportNow,launch,guide,capture,more,filter,hit,stop,seedButton,
       areaButton,land,water,controller,closeGame,compactRead,expandResults,compactGame}){
   var a=b as ActionButton;if(a!=null)a.Soft=true;
  }
 }
 void ShowTaskHelp(){
  var entry=page==1?SelectedEncounter:null;
  string where=page==2?(p.Game.Johto?"34 号道路 · 培育屋":"随意镇 · 培育屋"):
    page==3?"剧情停手位置":entry!=null&&!entry.Auto?entry.Place(false):"站位提示";
  string how=entry!=null&&!entry.Auto?entry.Steps(false):Hint();
  if(!p.Live&&NeedsVersion){
   where="选择游戏版本";
   how="请先在右上角选定"+imported.Choices[0].Title+"或"+imported.Choices[1].Title+"，选好后自动打开。";
  }
  if(p.Live&&completedHint!=null){
   where="已恢复手动操作";
   how=completedHint;
  }
  if(p.Live&&p.NewTrainer!=(page==3)){
   where="请先保存进度并关闭当前游戏";
   how=page==3?"表里 ID 需要独立新游戏。请保存进度并关闭当前游戏。":"请先保存并关闭独立新游戏，再打开存档。";
  }
  int pad=compact?12:21;
  int tw=Math.Max(40,walkthrough.Width-pad*2);
  int lines=TextRenderer.MeasureText(how,refBody.Font,new Size(tw,220),TextFormatFlags.WordBreak).Height+7;
  int room=Math.Max(44,footLine.Top-walkthrough.Top-6);
  int height=Math.Min(room,lines+(compact?49:77));
  walkthrough.Height=height;
  refTitle.Text=where;refBody.Text=how;
  refTitle.Visible=height>=74;
  int top=refTitle.Visible?(compact?37:53):7;
  refTitle.SetBounds(pad,compact?5:13,tw,30);
  refBody.SetBounds(pad,top,tw,Math.Max(21,height-top-5));
  ShowStation(entry,height,room,pad);
  tips.SetToolTip(refBody,refBody.Text);
  if(station.Visible)tips.SetToolTip(station,station.AccessibleName+"　点击放大");
 }
 void DisplayProgress(){
  if(!busy||running==null||!running.Visible)return;
  string status=progressLine;
  string caption=runCaption;
  if(caption.StartsWith("正在刷取选中的"))caption="正在刷取"+caption.Substring("正在刷取选中的".Length);
  if(caption=="正在记录位置并校准")caption="正在读取当前位置";
  if(caption=="正在用已记录的位置重新筛选")caption="正在重新筛选";
  if(caption=="正在打开游戏并跳过开场动画")caption="正在打开游戏";
  runTitle.Text=completedHint==null?caption:"核对通过";
  runStatus.Text=status==runCaption||completedHint!=null?"":status;
  runTrack.Visible=progress.Value>0;
  runFill.BackColor=Skin.C(0xffbd1e);
  runFill.SetBounds(0,0,Math.Max(1,runTrack.Width*progress.Value/progress.Maximum),runTrack.Height);
 }
 void DisplayRunPanel(){
  bool full=busy&&!preview;
  running.Visible=full;
  progress.Visible=busy&&!full;
  if(full){
#if GEN345
   walkButton.Visible=false;
#endif
   // Keep the emulator and the real Stop button available. Hide the work
   // controls, including native list windows, instead of covering them.
   foreach(Control c in new Control[]{sectionTitle,guide,areaButton,land,water,rodChoice,radioMusic,choice,
      special,hatchEgg,collectEgg,eggPlan,range,rangeLabel,shiny,more,capture,filter,seedButton,bar,
      idTop,idBottom,manaphyButton,right,walkthrough,detail,expandResults})
    if(c.Parent==this)c.Visible=false;
   int x=right.Left,y=compact?81:stage.Top;
   int height=compact?Math.Max(200,footLine.Top-y+39):stage.Height;
   int mid=height/2-18;
   running.SetBounds(x,y,right.Width,mid+67);
   int w=running.Width,barWidth=Math.Min(w-96,408);
   runTitle.SetBounds(16,Math.Max(0,mid-84),w-32,50);
   runTrack.SetBounds((w-barWidth)/2,mid-14,barWidth,6);
   runStatus.SetBounds(22,mid+3,w-44,56);
   running.BringToFront();
   stop.SetBounds(x+(right.Width-116)/2,y+mid+(height<240?68:78),116,40);
   stop.BringToFront();
   DisplayProgress();
  }else if(!compact){
   stop.SetBounds(hit.Visible?hit.Left-119:hit.Right-109,hit.Top,109,40);
  }else{
   stop.SetBounds(hit.Visible?hit.Left-98:hit.Right-92,hit.Top,92,34);
   foot.Width=Math.Max(80,(stop.Visible?stop.Left:hit.Visible?hit.Left:hit.Right)-foot.Left-8);
  }
  bool statusVisible=!full&&(busy||error||!quietStatus);
  foot.Visible=dot.Visible=statusVisible;
  footLine.Visible=!full&&(statusVisible||hit.Visible||stop.Visible);
 }
 void LayoutTasks(int w,int h){
  bool narrow=compact;
  railHeading.Visible=!narrow;
  if(narrow){
   rail.SetBounds(0,41,w,36);
  }else{
   rail.SetBounds(0,65,w>=1150?148:132,h-65);
   railHeading.SetBounds(19,17,rail.Width-25,22);
  }
  int tw=narrow?(w-292)/4:rail.Width-16;
  var nav=new ActionButton[]{(ActionButton)tabs[0],(ActionButton)tabs[1],(ActionButton)tabs[2],(ActionButton)tabs[3]};
  string[] labels=tabNames;
  string[] icons={"leaf","pin","egg","id"};
  for(int i=0;i<nav.Length;i++){
   var b=nav[i];b.Text=labels[i];b.Symbol=narrow?"":icons[i];b.LeftAligned=!narrow;
   if(narrow)b.SetBounds(3+i*tw,2,tw-1,32);
   else b.SetBounds(8,47+i*49,tw,43);
  }
  compactTools.Visible=true;
  compactTools.LeftAligned=!narrow;
  compactTools.Text=narrow?"工具 ▾":"更多工具";
  compactTools.Symbol=narrow?"":"⚙";
  timeButton.Visible=true;timeButton.LeftAligned=!narrow;
  if(narrow){
   compactTools.BackColor=timeButton.BackColor=Color.White;compactTools.ForeColor=timeButton.ForeColor=Skin.Ink;
   timeButton.Symbol="";timeButton.SetBounds(w-286,2,86,32);
  }
  else{
   int i=0;
   foreach(var b in new ActionButton[]{timeButton,history,keyButton,compactTools}){
    b.BackColor=Skin.Navy;b.ForeColor=Skin.C(0xc6d6ee);b.Symbol=new[]{"clock","history","keys","⚙"}[i];
    b.SetBounds(8,rail.Height-190+i++*43,tw,39);
   }
  }
  recent.Visible=options.Visible=mapKeys.Visible=false;
  railHeading.BringToFront();
  title.Text="Shiny Pilot";
  trainerInfo.Parent=header;
  trainerInfo.Font=smallRow;
  gameLabel.Visible=false;
  int edge=w-(narrow?8:20),top=narrow?3:14;
  game.SetBounds(edge-126,top,126,33);
  region.SetBounds(game.Left-96,top,88,33);
  if(narrow){
   trainerInfo.SetBounds(8,1,w-270,36);
  }else{
   title.SetBounds(61,5,174,52);
   launch.SetBounds(region.Left-128,12,116,38);
   import.SetBounds(region.Left-128,12,116,38);
   exportNow.SetBounds(region.Left-254,12,116,38);
  }
 }
 void ArrangeIdActions(int x,int y,int width,int height){
  int gap=compact?6:10;
  int read=Math.Min(169,width-414);
  manaphyButton.SetBounds(x,y,166,height);
  seedButton.SetBounds(manaphyButton.Right+gap,y,108,height);
  filter.SetBounds(seedButton.Right+gap,y,108,height);
  capture.SetBounds(x+width-read,y,read,height);
 }
 void LayoutWorkspace(int w,int h,int x,int rw){
  int y=compact?81:146;
  sectionTitle.Visible=!compact;
  sectionTitle.Text=tabNames[page];
  if(!compact){
   sectionTitle.SetBounds(x,y,rw-280,38);
   guide.Text="查看站位图";guide.SetBounds(x+rw-110,y+2,110,34);
   areaButton.SetBounds(x+rw-239,y+2,120,34);
   y+=47;
   if(page==0){
#if GEN345
    LayoutGrass4(x,y,rw,false);
    radioMusic.Text="广播遭遇";
#else
    land.SetBounds(x,y,126,37);water.SetBounds(x+134,y,86,37);rodChoice.SetBounds(x+228,y+2,121,33);
    radioMusic.SetBounds(x+359,y,Math.Min(238,rw-359),37);radioMusic.Text="广播遭遇";
#endif
   }else if(page==1){
    bool normal=special.SelectedIndex<=0;
    hatchEgg.SetBounds(x+rw-236,y-46,115,34);
    special.SetBounds(x,y,normal?206:rw,36);
    choice.SetBounds(x+218,y,rw-218,36);
   }else if(page==2){
    collectEgg.SetBounds(x,y,210,37);hatchEgg.SetBounds(x+rw-116,y,115,37);
    eggPlan.SetBounds(x+215,y,Math.Min(169,rw-345),36);
   }
   if(page==3){
    idTop.Location=new Point(x,y);idBottom.Location=new Point(idTop.Right+8,y);
    y+=154;
    ArrangeIdActions(x,y,rw,38);y+=50;
   }
  }
  Control actionParent=compact||page==3?(Control)this:right;
  if(filter.Parent!=actionParent){filter.Parent=actionParent;seedButton.Parent=actionParent;}
  if(compact){
   if(page==0)radioMusic.Text="广播遭遇（周三／周四）";
   if(page==3)filter.Text="重新筛选";
   walkthrough.SetBounds(right.Left,right.Top,right.Width,right.Height);
   SyncFlow();return;
  }
  if(page!=3){
   y+=44;
   bar.Visible=false;
   rangeLabel.SetBounds(x,y+5,80,35);
   range.SetBounds(x+81,y+9,Math.Min(136,rw-460),29);
   shiny.SetBounds(range.Right+15,y+4,95,37);shiny.BackColor=Skin.Page;
   more.SetBounds(shiny.Right+6,y+4,96,36);
   capture.SetBounds(x+rw-152,y+2,152,40);
   y+=58;
  }
  int footer=h-65;
  right.SetBounds(x,y,rw,footer-y-61);
  walkthrough.SetBounds(x,y,rw,footer-y-10);
  resultsTitle.SetBounds(13,3,Math.Max(149,rw-325),37);
  refresh.Visible=false;
  if(page!=3){
   filter.SetBounds(rw-125,5,115,32);
   seedButton.SetBounds(rw-248,5,114,32);
   filter.BringToFront();seedButton.BringToFront();
  }
  if(grid.Parent==right){grid.SetBounds(1,44,rw-2,right.Height-45);}
  LayoutColumns();
  detail.SetBounds(x,right.Bottom+7,rw,49);
  footLine.SetBounds(x,footer,rw,1);progress.SetBounds(x,footer,rw,4);
  hit.SetBounds(x+rw-140,footer+13,140,40);
  stop.SetBounds(hit.Left-119,footer+13,109,40);
  dot.SetBounds(x,footer+11,15,42);foot.SetBounds(x+20,footer+6,rw-290,53);
  SyncFlow();
 }
 string EmptyHint(){
  if(position!=null&&position.Id)return "暂无匹配的 ID，请调整条件后重新筛选。";
  if(position!=null&&position.Mode==Kind.Egg&&shiny.Checked)return "领蛋时闪光已确定。请放宽闪光条件后重新筛选。";
  if(position!=null&&(position.TimedLab||position.StillLab||position.Mode==Kind.Delivery))
   return "暂无匹配目标，请调整条件或恢复手动操作。";
  return "暂无匹配目标，请放宽条件或增大最大帧数。";
 }
 void SyncFlow(){try{
  if(!layoutReady||walkthrough==null)return;
  bool on=p.Live,ready=position!=null,playable=on&&p.NewTrainer==(page==3);
  manaphyButton.Visible=page==3&&ShowingFilters&&!busy;
  bool hasData=ready||busy&&matches.Count>0;
  bool showTable=hasData||compact&&expanded;
  if(!compact){
   trainerInfo.SetBounds(236,10,Math.Max(80,ClientSize.Width-(on?440:750)),42);
   Color primary=Skin.Blue;
   import.Visible=!on&&page!=3;
   launch.Visible=!on&&(page==3||p.Save!=null);
   import.Text=p.Save==null?"导入存档":"更换存档";
   import.BackColor=p.Save==null?primary:Skin.Head;import.ForeColor=p.Save==null?Color.White:Skin.Ink;
   launch.BackColor=primary;launch.ForeColor=Color.White;
   capture.Visible=playable;
   hit.Visible=!busy&&ready;
   detail.Visible=ready;
   filter.Visible=ready;
   seedButton.Visible=on&&(page==3||ready&&position.CanTimeLab);
   areaButton.Visible=ready&&(page==0||page==2);
   controller.Visible=on&&!busy;
   boostHint.Visible=false;
   int fx=foot.Left;
   foot.Width=Math.Max(90,(hit.Visible?hit.Left-119:hit.Right)-fx-10);
   resultsTitle.Text=matches.Count>0?"可选目标  ·  "+matches.Count.ToString("N0"):"未搜索到";
   filter.Text="重新筛选";
   more.Text="筛选条件";
   exportNow.SetBounds(on?ClientSize.Width-136:region.Left-254,12,116,38);
  }else{
   trainerInfo.Visible=on;import.Visible=!on&&page!=3;launch.Visible=!on&&(p.Save!=null||page==3);
   trainerInfo.SetBounds(8,1,ClientSize.Width-270,36);
   import.Text=p.Save==null?"导入存档":"更换存档";import.BackColor=launch.BackColor=Color.White;import.ForeColor=launch.ForeColor=Skin.Ink;
   hit.Visible=!busy&&!preview&&ready;
   expandResults.Visible=!preview&&hasData;
   seedButton.Visible=ShowingFilters&&on&&(page==3||ready&&position.CanTimeLab);
   filter.Visible=ShowingFilters&&ready;
   filter.Text="重新筛选";
  }
  launch.Enabled=!busy&&!on&&!NeedsVersion&&!MissingGame;
  region.Visible=game.Visible=!busy&&!on;
  closeGame.Visible=on&&!busy;
  if(compact)compactRead.Visible=preview&&!busy;
  PlaceStandby(on);
  exportNow.Visible=exportNow.Enabled;
  if(compact&&on&&exportNow.Visible)trainerInfo.Width=exportNow.Left-trainerInfo.Left-8;
#if GEN345
  trainerInfo.Visible=on&&page==2&&position!=null;
#else
  trainerInfo.Visible=compact?on:page!=3&&(imported!=null||on);
#endif
  SyncAdvance(on);
  LayoutCatch(on);
  if(compact)boostHint.Visible=false;
  bool quietLab=ready&&position.StillLab&&!position.TimedLab;
  seedButton.BackColor=quietLab&&position.CanTimeLab?Skin.Blue:Color.White;
  seedButton.ForeColor=quietLab&&position.CanTimeLab?Color.White:Skin.Ink;
  if(ready&&position.PtGrass&&!position.TimedLab&&!position.HasBirds&&position.CanTimeLab){
   seedButton.BackColor=Skin.Blue;seedButton.ForeColor=Color.White;
  }
  if(quietLab){
   resultsTitle.Text="直领帧  "+position.Offset;
   if(table.SelectedIndices.Count==0)
    detail.Text=position.StageGift?(position.CanTimeLab?"法阵不会自然推进。点「一键反查」搜索读档目标。":"在法阵正下方一格朝上保存后重新读档。"):"装置前只能直接领取第 "+position.Offset+" 帧。"+(position.CanTimeLab?"想找其他结果，请点「预约读档」。":"想预约其他结果，请在装置前保存后重新打开。");
  }
  stop.Text=busy?"停止":"恢复手动";
  ((ActionButton)stop).Symbol=busy?"■":"";
  stop.BackColor=busy?Skin.C(0xb93838):Color.White;stop.ForeColor=busy?Color.White:Skin.Ink;
  hit.Text=RetryScent()?"聒噪鸟重试":"开始刷取";
  capture.Enabled=playable&&!busy;
  compactRead.Enabled=capture.Enabled;
  capture.Text=ready?"重新读取":"读取当前位置";
  capture.BackColor=ready?Color.White:Skin.Blue;capture.ForeColor=ready?Skin.Ink:Color.White;
  right.Visible=showTable&&!preview;
  bool empty=ready&&!busy&&matches.Count==0;
  table.Visible=!empty;
  emptyResults.Visible=empty&&!preview;
  if(empty&&!preview){
   emptyResults.Bounds=table.Bounds;
   emptyResults.Text="未搜索到";
   emptyResults.BringToFront();
   if(!compact)resultsTitle.Text="未搜索到";
  }
  walkthrough.Visible=!preview&&!showTable;
  if(compact){
   detail.Visible=ready&&!preview&&(ClientSize.Height>=350||expanded);
   if(!showTable&&!preview){
    int top=right.Top;
    if(page!=3&&!seedButton.Visible&&!filter.Visible&&!radioMusic.Visible&&!hatchEgg.Visible&&!special.Visible)top-=34;
    walkthrough.SetBounds(right.Left,top,right.Width,Math.Max(48,foot.Top-7-top));
   }
  }
  if(walkthrough.Visible&&!busy)ShowTaskHelp();
  DisplayRunPanel();
  if(empty&&page!=1)detail.Text=EmptyHint();
  if(ready&&page==1&&!busy&&!preview&&table.SelectedIndices.Count==0&&matches.Count==0){
   detail.Text=position.ManaphyDelivery&&(shiny.Checked||!position.TimedLab)?position.RangerHint(shiny.Checked):
    quietLab&&position.CanTimeLab?"此处不会自然推进，点「预约读档」查找其他结果。":"这个范围内没有符合条件的结果。可调整最大帧数或筛选条件，然后点「重新筛选」。";
  }
  }finally{RefreshWorkspace();}
 }
}
