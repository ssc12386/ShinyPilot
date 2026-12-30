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
  bool cold=!on&&!compact,needSave=page!=3&&save=="";
  standby.Visible=cold;
  if(cold&&page==3&&import.Parent!=header)import.Parent=header;
  ds.Visible=stageTitle.Visible=!cold;
  pad.Visible=on&&controllerOpen;
  if(cold){
   if(standby.Bounds!=stage.ClientRectangle){standby.Bounds=stage.ClientRectangle;standby.Invalidate();}
   standby.BringToFront();
   int w=stage.Width,y=stage.Height/2;
   standbyName.Text=needSave?"开始游戏":page==3?"独立新游戏":Pilot.VersionName(Code);
   standbyNote.Text=busy?"正在载入，请稍候":needSave?"拖入或选择 .sav / .dsv 存档，自动打开游戏":page==3?"不会覆盖已导入的存档":rom==""?"点击下方按钮选择对应的 .nds 文件":"已载入存档副本";
   standbyName.SetBounds(4,y-16,w-8,37);standbyNote.SetBounds(6,y+20,w-12,42);
   var action=needSave?import:open;
   action.Parent=standby;
   action.SetBounds((w-166)/2,y+75,166,44);action.BringToFront();
   action.BackColor=Skin.C(0x4064bf);action.ForeColor=Color.White;
   if(needSave)action.Text="选择存档";
   else if(page!=3){
    import.Parent=header;import.SetBounds(ClientSize.Width-315,12,116,38);
    import.BackColor=Skin.Head;import.ForeColor=Skin.Ink;
   }
  }
  if(compact){
   import.Parent=header;open.Parent=header;
   import.SetBounds(5,3,116,33);open.SetBounds(128,3,116,33);
   exportNow.SetBounds(252,3,108,33);
  }
 }

 ActionButton timeButton;
 void InitFlow(){
  InitCatch();
  timeButton=Btn(rail,"",AdjustClock);timeButton.Text="调节时间";timeButton.Name="adjustClock";
  tips.SetToolTip(timeButton,"设置下次打开游戏时的日期和时间。");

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
  tips.SetToolTip(tabs[2],"从培育屋领取已产生的蛋。");
  tips.SetToolTip(compactTools,"最近存档、导出、键位和设置");
  foreach(Button b in new Button[]{tabs[0],tabs[1],tabs[2],tabs[3],history,compactTools,keyButton,timeButton}){
   var action=(ActionButton)b;action.Inset=13;action.LeftAligned=true;action.Font=Skin.Font(10,true);
  }
  foreach(Button b in new Button[]{import,exportNow,open,guide,read,more,apply,start,stop,seedButton,
       areaButton,land,water,controller,closeGame,compactRead,expandResults,compactGame}){
   var a=b as ActionButton;if(a!=null)a.Soft=true;
  }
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
  string[] labels=titles;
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

  railHeading.BringToFront();
  title.Text="Shiny Pilot";
  trainerInfo.Parent=header;
  trainerInfo.Font=smallRow;

  if(narrow){
   trainerInfo.SetBounds(8,1,w-270,36);
  }else{
   title.SetBounds(61,5,174,52);
   game.SetBounds(w-185,14,164,34);
   open.SetBounds(w-320,12,122,38);
   import.SetBounds(w-450,12,118,38);
   exportNow.SetBounds(w-320,12,122,38);
  }
 }
 void LayoutWorkspace(int w,int h,int x,int rw){
  int y=compact?81:146;
  sectionTitle.Visible=!compact;
  sectionTitle.Text=titles[page];
  if(!compact){
   sectionTitle.SetBounds(x,y,rw-280,38);
   guide.Text="查看站位图";guide.SetBounds(x+rw-110,y+2,110,34);
   areaButton.SetBounds(x+rw-239,y+2,120,34);
   y+=47;
   if(page==0){
    int extra=0;
#if GEN345
    if(rw>=580){extra=134;scentButton.SetBounds(x+134,y,126,37);}
#endif
    land.SetBounds(x,y,126,37);water.SetBounds(x+134+extra,y,86,37);rodChoice.SetBounds(x+228+extra,y+2,121,33);
    wildChoice.SetBounds(x+360+extra,y+2,Math.Max(84,Math.Min(275,rw-360-extra)),33);
   }else if(page==1){
    findTarget.SetBounds(x+rw-223,y-45,104,34);findTarget.Text="查找定点";
    special.SetBounds(x,y,206,36);
    method.SetBounds(x+218,y,rw-218,36);
   }else if(page==2){
    method.SetBounds(x,y,210,37);
   }
   if(page==3){
    idTop.Location=new Point(x,y);idBottom.Location=new Point(idTop.Right+8,y);
    y+=154;
    seedButton.SetBounds(x,y,120,38);apply.SetBounds(x+130,y,142,38);read.SetBounds(x+rw-169,y,169,38);y+=50;
   }
  }
  Control actionParent=compact||page==3?(Control)this:right;
  if(seedButton.Parent!=actionParent)seedButton.Parent=actionParent;
  if(nextWild.Parent!=actionParent)nextWild.Parent=actionParent;
  if(compact){LayoutNarrow(w,h,x,rw);return;}
  if(page!=3){
   y+=44;

   rangeLabel.SetBounds(x,y+5,80,35);
   int width=ready?98:152;
   read.SetBounds(x+rw-width,y+2,width,40);
   apply.SetBounds(read.Left-114,y+2,106,40);
   range.SetBounds(x+81,y+9,Math.Min(136,(ready?apply.Left:read.Left)-x-282),29);
   shiny.SetBounds(range.Right+7,y+4,87,37);shiny.BackColor=Skin.Page;
   more.SetBounds(shiny.Right+3,y+4,94,36);
   y+=58;
  }
  int footer=h-65;
  right.SetBounds(x,y,rw,footer-y-(page==3&&h<560?44:61));
  walkthrough.SetBounds(x,y,rw,footer-y-10);
  resultsTitle.SetBounds(13,3,Math.Max(149,rw-325),37);
  
  if(page!=3){
   seedButton.SetBounds(rw-126,5,114,32);
   seedButton.BringToFront();nextWild.SetBounds(rw-246,5,112,32);nextWild.BringToFront();
  }
  if(grid.Parent==right){grid.SetBounds(1,44,rw-2,right.Height-45);}
  LayoutColumns();
  detail.SetBounds(x,right.Bottom+7,rw,page==3&&h<560?34:49);
  footLine.SetBounds(x,footer,rw,1);progress.SetBounds(x,footer,rw,4);
  start.SetBounds(x+rw-140,footer+13,140,40);
  stop.SetBounds(start.Left-119,footer+13,109,40);
  dot.SetBounds(x,footer+11,15,42);status.SetBounds(x+20,footer+6,rw-290,53);

 }

 bool live;
 void Arrange(){
  if(!layoutReady||arranging||WindowState==FormWindowState.Minimized)return;
  arranging=true;SuspendLayout();
  try{
   int w=Math.Max(620,ClientSize.Width),height=Math.Max(288,ClientSize.Height);
   ArrangeChrome(w,height);
   int x=compact?(split&&!preview?stage.Right+8:8):stage.Right+14;
   int rw=w-x-(compact?8:20);
   range.Parent=page==3?(Control)idBottom:this;
   if(page==3)LayoutIds(x,rw);
   LayoutWorkspace(w,height,x,rw);
   SyncFlow();
  }finally{ResumeLayout(false);arranging=false;}
 }
 void LayoutIds(int x,int rw){
  int half=(rw-8)/2;
  idTop.Size=new Size(half,compact?70:143);idBottom.Size=new Size(rw-half-8,compact?70:143);
  idHeader.Visible=idStep.Visible=idHelp.Visible=!compact;
  idHeader.SetBounds(12,8,180,30);
  for(int i=0;i<2;i++){
   int y=compact?3+32*i:48+39*i;
   (i==0?tidLabel:sidLabel).SetBounds(10,y,86,30);
   (i==0?tid:sid).SetBounds(98,y+2,86,26);
   (i==0?anyTid:anySid).SetBounds(190,y,65,30);
  }
  idHelp.SetBounds(12,9,104,27);idGuide.SetBounds(compact?10:115,compact?3:9,idBottom.Width-(compact?18:123),28);
  idStep.SetBounds(13,38,idBottom.Width-26,60);
  idLimit.SetBounds(12,compact?35:100,110,29);range.SetBounds(125,compact?36:101,idBottom.Width-143,27);
 }
 void LayoutNarrow(int w,int h,int x,int rw){
  int y=81;
  if(page==3){
   idTop.Location=new Point(x,y);idBottom.Location=new Point(idTop.Right+8,y);
   seedButton.SetBounds(x,y+73,116,32);read.SetBounds(x+122,y+73,163,32);apply.SetBounds(x+291,y+73,Math.Min(220,rw-291),32);
  }else{
   guide.Text=page==1?"定点站位图与刷法":page==2?"孵蛋站位图与刷法":"野生站位图与刷法";
   guide.SetBounds(x+rw-164,y,164,34);
   land.SetBounds(x,y,107,34);water.SetBounds(x+110,y,62,34);rodChoice.SetBounds(x+176,y+2,105,33);
   areaButton.SetBounds(x+285,y,78,34);
   if(page==0&&HasTable){
    guide.SetBounds(x+rw-81,y,81,34);guide.Text="站位图";
    wildChoice.SetBounds(x+286,y+2,Math.Max(90,Math.Min(245,rw-375)),33);
    areaButton.SetBounds(x+290,y+73,88,32);
   }
   nextWild.SetBounds(x+385,y+73,96,32);
   if(page==1){
    method.SetBounds(x,y,rw-176,34);
    special.SetBounds(x+(CanFindNear?289:175),y+73,Math.Min(205,rw-300),32);
    guide.SetBounds(x+rw-88,y,88,34);guide.Text="站位图";
    findTarget.SetBounds(x+rw-169,y,75,34);findTarget.Text="查找";
   }else if(page==2)method.SetBounds(x,y,210,32);
   y+=37;read.SetBounds(x,y,149,32);more.SetBounds(x+155,y,98,32);
   rangeLabel.SetBounds(x+261,y,80,32);range.SetBounds(x+343,y+2,Math.Min(148,rw-445),27);
   shiny.SetBounds(range.Right+6,y,94,32);shiny.BackColor=Skin.Page;
   apply.SetBounds(x,y+36,169,32);seedButton.SetBounds(x+175,y+36,107,32);
  }
  ArrangeCompactResults(w,h,x,190,rw);
 }
 void Sync(){
#if GEN345
  RefreshSound45((previousMask&4096)!=0);
#endif
  if(!layoutReady||IsDisposed||Disposing)return;
  for(int i=0;i<4;i++){
   tabs[i].Enabled=!busy;tabs[i].BackColor=i==page?Skin.Blue:Skin.Navy;
   tabs[i].ForeColor=i==page?Color.White:Skin.C(0xd3dff1);
  }
  live=p.Live;Arrange();
 }
 void SyncFlow(){try{
  bool on=p.Live,connected=on&&p.Responsive,playable=connected&&p.NewGame==(page==3);
  bool ui=ShowingFilters&&!busy,normal=page!=3;
  bool show=ready&&!busy&&!preview;
  for(int i=0;i<4;i++)tabs[i].Enabled=!busy;
  history.Visible=keyButton.Visible=!compact;
  timeButton.Enabled=compactTools.Enabled=keyButton.Enabled=history.Enabled=!busy;
  compactGame.Enabled=!busy;compactRead.Visible=preview&&!busy;
  expandResults.Visible=compact&&ready&&!preview&&!busy;
  expandedFilters.Visible=expandResults.Visible&&expanded&&normal;
  game.Visible=!busy&&!on;
  import.Visible=!on&&normal&&!busy;
  open.Visible=!on&&(page==3||save!="")&&!busy;
  open.Enabled=import.Enabled=!busy&&!on;
  import.Text=save==""?"导入存档":"更换存档";import.BackColor=Skin.Head;import.ForeColor=Skin.Ink;
  open.BackColor=compact?Color.White:Skin.Blue;open.ForeColor=compact?Skin.Ink:Color.White;
  if(compact)import.BackColor=Color.White;
  PlaceStandby(on);
  trainerInfo.Visible=false;
  trainerInfo.SetBounds(compact?8:236,compact?1:10,expandedFilters.Visible?245:Math.Max(80,ClientSize.Width-(compact?278:on?440:707)),compact?36:42);
  trainerInfo.Text=page==3?"":saveInfo;
  tips.SetToolTip(trainerInfo,ready&&h!=null?h.Field.Describe():save);
  exportNow.Visible=on&&!busy;
  exportNow.Enabled=connected&&!busy&&!p.Held;
  if(compact)exportNow.SetBounds(ClientSize.Width-121,3,113,33);else exportNow.SetBounds(ClientSize.Width-136,12,116,38);
  LayoutCatch(connected);
  closeGame.Visible=on&&!busy;
  controller.Visible=on&&!busy;controller.Enabled=!busy;
  ds.Enabled=pad.Enabled=connected&&!p.Held&&!busy;
  UpdateStage();
  sectionTitle.Visible=!compact&&!busy;
  land.Visible=water.Visible=rodChoice.Visible=ui&&page==0;
#if GEN345
  bool showScent=ui&&ScentTab;
  if(scentButton.Visible!=showScent){
   scentButton.Visible=showScent;
   if(land.Visible&&route!=null)PaintMethod();
  }
#endif
  findTarget.Visible=special.Visible=ui&&page==1;
  method.Visible=ui&&(page==1||page==2);
  method.Enabled=page!=2;
  idTop.Visible=idBottom.Visible=ui&&!normal;
  shiny.Visible=more.Visible=guide.Visible=rangeLabel.Visible=ui&&normal;
  range.Visible=ui;read.Visible=ui&&(playable||compact);
  read.Enabled=compactRead.Enabled=playable&&!busy&&!route.Disabled;
  read.Text=ready?"重新读取":"读取当前位置";
  read.Symbol=ready?"":"◎";
  compactRead.Text=ready?"重新筛选":"读取当前位置";
  compactRead.Symbol=read.Symbol;
  tips.SetToolTip(read,ready?"重新校准并试跑，会替换本次结果。只改条件请点「重新筛选」。":"站好位置后读取并校准。");
  read.BackColor=ready?Color.White:Skin.Blue;read.ForeColor=ready?Skin.Ink:Color.White;
  start.Visible=show;start.Enabled=show&&Selected()!=null;
  stop.Visible=busy||p.Held;stop.Text=busy?"停止":"恢复手动";stop.Enabled=busy?canStop&&!stopRequested:connected;
  stop.Symbol=busy?"■":"";stop.BackColor=busy?Skin.C(0xb93838):Color.White;stop.ForeColor=busy?Color.White:Skin.Ink;
  seedButton.Enabled=connected&&!busy&&(!CanForecast||Selected()!=null);
  tips.SetToolTip(seedButton,CanContinueWild?"从上一次命中之后继续搜索，保留已验证的目标。":CanForecast?"只检查所选帧及之前的闪光时机，不刷取。也可直接开始刷取。":"");
  seedButton.Text=SeedWild?"反查近程":CheckWild?(h.LastHit>=0?"继续验证":"现场验证"):CanContinueWild?"继续找下一只":CanForecast?"预判到此帧":CanFindNear?"寻找近程":"重新启动";
  wildChoice.Visible=ui&&HasTable;
  nextWild.Visible=ui&&ready&&moreWild;
  if(SeedWild)tips.SetToolTip(seedButton,"从可安全重启的存档中寻找更近的起点，未找到会恢复现有列表。");
  apply.Visible=ui&&ready;seedButton.Visible=ui&&on&&(SeedWild||CheckWild||CanContinueWild||CanFindNear||CanForecast||page==3);
  areaButton.Visible=ui&&ready&&(page==0||page==2);areaButton.Text=page==0?(HasTable?"当地种类":"遇敌记录"):"双亲";
  right.Visible=show;table.Visible=rows.Count>0;emptyResults.Visible=show&&rows.Count==0;
  if(rows.Count==0){
   emptyResults.Bounds=table.Bounds;
   emptyResults.Text="未搜索到";
   emptyResults.BringToFront();
  }
  detail.Visible=show&&(!compact||expanded||ClientSize.Height>=350);UpdateSelection();
  resultsTitle.Visible=!compact;resultsTitle.Text=rows.Count==0?"未搜索到":(h!=null&&(h.WildList||h.RoamList)?"预测目标  ·  ":"可选目标  ·  ")+rows.Count.ToString("N0");
#if GEN345
  // PilotWorkspace shows its own hint and opens the guide on demand.
  // Do not decode the standalone preview beneath it.
  walkthrough.Visible=false;
#else
  walkthrough.Visible=ui&&!ready;
  if(walkthrough.Visible){
   if(compact)walkthrough.SetBounds(right.Left,page==0||page==2?156:190,right.Width,56);
   ShowTaskHelp();
  }
#endif
  progress.Visible=false;running.Visible=busy&&!preview;
  status.Visible=dot.Visible=footLine.Visible=!running.Visible;
  if(busy&&!preview){
   int x=right.Left,y=compact?81:stage.Top,height=compact?Math.Max(200,footLine.Top-y+39):stage.Height;
   int mid=height/2-18,w=right.Width,barWidth=Math.Min(w-96,408);
   running.SetBounds(x,y,w,mid+67);
   runTitle.SetBounds(16,Math.Max(0,mid-84),w-32,50);
   runTrack.SetBounds((w-barWidth)/2,mid-14,barWidth,6);
   runStatus.SetBounds(22,mid+3,w-44,56);running.BringToFront();
   stop.SetBounds(x+(w-116)/2,y+mid+(height<240?68:78),116,40);stop.BringToFront();
   DisplayProgress();
  }else{
   if(!compact)stop.SetBounds(start.Visible?start.Left-119:start.Right-109,start.Top,109,40);
   else stop.SetBounds(start.Visible?start.Left-98:start.Right-92,start.Top,92,34);
   status.Width=Math.Max(80,(stop.Visible?stop.Left:start.Visible?start.Left:start.Right)-status.Left-8);
  }
  }finally{RefreshWorkspace();}
 }
 void ShowTaskHelp(){
  string where=page==2?"3 号道路 · 培育屋":page==3?"剧情停手位置":"站位提示";
  string how=route.Guide;
  if(page==1&&route.Named)where=route.Place+"　"+route.Level+" · "+route.Badge;
  if(page==0&&method.SelectedIndex==0)how="站在普通草丛里，左右各留两格。关闭喷雾和菜单，再点「读取当前位置」。";
  if(page==3)how="第一次确认主角名字时停在「是」，不要按 A，再点「读取当前位置」。";
  if(p.Live&&p.NewGame&&page!=3){where="新游戏";how="点击双屏，用 X 键确认。到能走动的地图点「一键导出」，再打开导出的存档。";}
  if(p.Live&&!p.NewGame&&page==3){where="请先关闭当前游戏";how="表里 ID 从独立新游戏开始。请先保存并导出当前进度。";}
  if(resultNote!=""){where="已恢复手动操作";how=resultNote;}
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
  ShowStation(height,room,pad);
  tips.SetToolTip(refBody,refBody.Text);
  if(station.Visible)tips.SetToolTip(station,station.AccessibleName+"　点击放大");
 }
}

