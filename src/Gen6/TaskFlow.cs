using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

partial class Pilot {
 Label sectionTitle,railHeading,emptyResults;
 Panel walkthrough;
 Label desc,hint,standbyName,standbyNote;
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
  bool cold=!on&&!compact,needSave=page!=3&&save==null;
  standby.Visible=cold;
  if(cold&&page==3&&import.Parent!=header)import.Parent=header;
  ds.Visible=!cold;stageTitle.Visible=!cold&&!(compact&&busy);
  pad.Visible=controllerOpen&&!busy&&!cold;
  if(cold){
   if(standby.Bounds!=stage.ClientRectangle){standby.Bounds=stage.ClientRectangle;standby.Invalidate();}
   standby.BringToFront();
   int w=stage.Width,y=stage.Height/2;
   standbyName.Text=needSave?"开始游戏":page==3?"独立新游戏":DB.Titles[v];
   standbyNote.Text=busy?"正在载入，请稍候":needSave?"选择存档后自动打开游戏":page==3?(v<2&&!HasName?"选择语言并确认名字，等博士称赞名字时停手":v<2?"先自动取名，再选目标 ID":HasName?"先选目标 ID，工具再自动取名":"可先开游戏，也可直接填好名字开始刷取"):rom==null?"点击下方按钮选择对应的游戏文件":"已载入存档副本";
   if(!busy&&DirectTid)standbyNote.Text=HasName?"自动取名，命中表 ID 后保存并导出":"可先打开游戏，也可填好主角名直接刷取";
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

 void InitFlow(){

  railHeading=LabelOn(rail,9,true);railHeading.Text="选择任务";railHeading.ForeColor=Skin.C(0x9eb4d2);
  sectionTitle=LabelOn(this,17,true);sectionTitle.ForeColor=Skin.Navy;
  walkthrough=Frame(this);
  BuildStopGuide();InitReview();
  BuildStandby();
  desc=LabelOn(walkthrough,12,true);desc.ForeColor=Skin.Navy;
  hint=LabelOn(walkthrough,11);hint.ForeColor=Skin.Muted;hint.TextAlign=ContentAlignment.TopLeft;
  running=Box(this,Skin.Page);running.Visible=false;
  runTitle=LabelOn(running,16,true);runTitle.TextAlign=ContentAlignment.MiddleCenter;
  runStatus=LabelOn(running,11);runStatus.TextAlign=ContentAlignment.MiddleCenter;runStatus.ForeColor=Skin.Muted;
  runTrack=Box(running,Skin.C(0xdbe3ef));runFill=Box(runTrack,Skin.Blue);
  tips.SetToolTip(nav[1],"在目标列表中选择御三家、定点或赠送宝可梦。");
  tips.SetToolTip(nav[2],"从培育屋领取已产生的蛋。");
  tips.SetToolTip(compactTools,"全部站位、工作目录和存档信息");
  foreach(Button b in new Button[]{nav[0],nav[1],nav[2],nav[3],history,compactTools,keyButton}){
   var action=(ActionButton)b;action.Inset=13;action.LeftAligned=true;action.Font=Skin.Font(10,true);
  }
  foreach(Button b in new Button[]{import,exportNow,exportFolder,reloadSave,open,guide,read,more,apply,start,stop,seedButton,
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
  int tw=narrow?(w-202)/4:rail.Width-16;
  var taskButtons=new ActionButton[]{(ActionButton)nav[0],(ActionButton)nav[1],(ActionButton)nav[2],(ActionButton)nav[3]};
  string[] labels=pages;
  string[] icons={"leaf","pin","egg","id"};
  for(int i=0;i<taskButtons.Length;i++){
   var b=taskButtons[i];b.Text=labels[i];b.Symbol=narrow?"":icons[i];b.LeftAligned=!narrow;
   if(narrow)b.SetBounds(3+i*tw,2,tw-1,32);
   else b.SetBounds(8,47+i*49,tw,43);
  }
  compactTools.Visible=true;
  compactTools.LeftAligned=!narrow;
  compactTools.Text=narrow?"工具 ▾":"更多工具";
  compactTools.Symbol=narrow?"":"⚙";
  if(narrow){compactTools.BackColor=Color.White;compactTools.ForeColor=Skin.Ink;}
  else{
   int i=0;
   foreach(var b in new ActionButton[]{history,keyButton,compactTools}){
    b.BackColor=Skin.Navy;b.ForeColor=Skin.C(0xc6d6ee);b.Symbol=new[]{"history","keys","⚙"}[i];
    b.SetBounds(8,rail.Height-147+i++*43,tw,39);
   }
  }

  railHeading.BringToFront();
  title.Text="Shiny Pilot";
  profile.Parent=header;
  profile.Font=smallRow;

  if(narrow){
   profile.SetBounds(8,1,w-270,36);
  }else{
   title.SetBounds(61,5,174,52);
   version.SetBounds(w-185,14,164,34);
   open.SetBounds(w-320,12,122,38);
   import.SetBounds(w-450,12,118,38);
   exportNow.SetBounds(w-320,12,122,38);
  }
 }
 void LayoutWorkspace(int w,int h,int x,int rw){
#if GEN3456
  int y=compact?81:stage.Top;
#else
  int y=compact?81:83;
#endif
  sectionTitle.Visible=!compact;
  sectionTitle.Text=pages[page];
  if(!compact){
   sectionTitle.SetBounds(x,y,rw-280,38);
   guide.Text="查看站位图";guide.SetBounds(x+rw-110,y+2,110,34);
   areaButton.SetBounds(x+rw-239,y+2,120,34);
   y+=47;
   if(page==0){
    land.SetBounds(x,y,126,37);water.SetBounds(x+134,y,86,37);rodChoice.SetBounds(x+228,y+2,121,33);
   }else if(page==1){
    findTarget.SetBounds(x+rw-223,y-45,104,34);findTarget.Text="查找定点";
    kind.SetBounds(x,y,206,36);
    target.SetBounds(x+218,y,rw-218,36);
   }else if(page==2){
    kind.SetBounds(x,y,206,36); target.SetBounds(x+218,y,rw-218,36);
   }
   if(page==3){
    idTop.Location=new Point(x,y);idBottom.Location=new Point(idTop.Right+8,y);
    y+=154;
    seedButton.SetBounds(x,y,120,38);apply.SetBounds(x+130,y,142,38);read.SetBounds(x+rw-169,y,169,38);y+=50;
   }
  }
  Control actionParent=compact||page==3?(Control)this:right;
  if(apply.Parent!=actionParent){apply.Parent=actionParent;seedButton.Parent=actionParent;}
  if(compact){LayoutNarrow(w,h,x,rw);return;}
  if(page!=3){
   y+=44;

   rangeLabel.SetBounds(x,y+5,80,35);
   range.SetBounds(x+81,y+9,Math.Min(136,rw-460),29);
   shiny.SetBounds(range.Right+15,y+4,95,37);shiny.BackColor=Skin.Page;
   more.SetBounds(shiny.Right+6,y+4,96,36);
   read.SetBounds(x+rw-152,y+2,152,40);
   y+=58;
  }
  int footer=h-65;
  right.SetBounds(x,y,rw,footer-y-(page==3&&h<560?44:61));
  walkthrough.SetBounds(x,y,rw,footer-y-10);
  resultsTitle.SetBounds(13,3,Math.Max(149,rw-325),37);
  
  if(page!=3){
   apply.SetBounds(rw-125,5,115,32);
   seedButton.SetBounds(rw-248,5,114,32);
   apply.BringToFront();seedButton.BringToFront();
  }
  grid.SetBounds(1,44,rw-2,right.Height-45);heading.SetBounds(1,1,grid.Width-2,28);
  table.SetBounds(1,29,grid.Width-2,grid.Height-30);LayoutColumns();
  detail.SetBounds(x,right.Bottom+7,rw,page==3&&h<560?34:49);
  footLine.SetBounds(x,footer,rw,1);progress.SetBounds(x,footer,rw,4);
  start.SetBounds(x+rw-140,footer+13,140,40);
  stop.SetBounds(start.Left-119,footer+13,109,40);
  dot.SetBounds(x,footer+11,15,42);message.SetBounds(x+20,footer+6,rw-290,53);

 }

 void Arrange(){
  if(!layoutReady||arranging||WindowState==FormWindowState.Minimized)return;
  arranging=true;SuspendLayout();
  try{
   int w=Math.Max(620,ClientSize.Width),height=Math.Max(288,ClientSize.Height);
#if SIX_DESK
   if(workspace!=null){
      if(selected==null)return;
      if(page==3)LayoutIds(475,752);
      SyncFlow();workspace.Reflow();return;
   }
#endif
   ArrangeChrome(w,height);
#if GEN3456
   LayoutSuite(w,height);
#endif
   int x=compact?(split&&!preview?stage.Right+8:8):stage.Right+14;
   int rw=w-x-(compact?8:20);
   range.Parent=page==3?(Control)idBottom:this;
   if(page==3)LayoutIds(x,rw);
   LayoutWorkspace(w,height,x,rw);
   SyncFlow();
#if GEN3456
   UpdateSuite(w,height);
#endif
  }finally{ResumeLayout(false);arranging=false;}
 }
 void LayoutIds(int x,int rw){
  int half=(rw-8)/2;
  idTop.Size=new Size(half,compact?70:143);idBottom.Size=new Size(rw-half-8,compact?70:143);
  idHeader.Visible=idHelp.Visible=!compact;
  idHeader.SetBounds(12,8,180,30);
  for(int i=0;i<2;i++){
   int y=compact?3+32*i:48+39*i;
   (i==0?tidLabel:sidLabel).SetBounds(10,y,86,30);
   (i==0?tid:sid).SetBounds(98,y+2,86,26);
   (i==0?anyTid:anySid).SetBounds(190,y,65,30);
  }
  idHelp.SetBounds(12,9,104,27);idGuide.SetBounds(compact?10:115,compact?3:9,idBottom.Width-(compact?18:123),28);
  LayoutNameInput();
  if(compact){
     idLimit.Text=v<2?"最大推进":"最大重选";idLimit.SetBounds(10,35,65,29);
     range.SetBounds(77,36,idBottom.Width-184,27);
  }else{
     idLimit.SetBounds(12,compact?35:104,110,29);range.SetBounds(125,compact?36:105,idBottom.Width-137,27);
  }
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
   if(page==1){
    target.SetBounds(x,y,rw-176,34);
    kind.SetBounds(x+289,y+73,Math.Min(205,rw-300),32);
    guide.SetBounds(x+rw-88,y,88,34);guide.Text="站位图";
    findTarget.SetBounds(x+rw-169,y,75,34);findTarget.Text="查找";
   }else if(page==2)target.SetBounds(x,y,210,32);
   y+=37;read.SetBounds(x,y,149,32);more.SetBounds(x+155,y,98,32);
   rangeLabel.SetBounds(x+261,y,80,32);range.SetBounds(x+343,y+2,Math.Min(148,rw-445),27);
   shiny.SetBounds(range.Right+6,y,94,32);shiny.BackColor=Skin.Page;
   apply.SetBounds(x,y+36,169,32);seedButton.SetBounds(x+175,y+36,107,32);
  }
  ArrangeCompactResults(w,h,x,190,rw);
 }
 void Buttons(){
  if(!layoutReady||selected==null||IsDisposed||Disposing)return;
  for(int i=0;i<4;i++){
   nav[i].Enabled=!busy;nav[i].BackColor=i==page?Skin.Blue:Skin.Navy;
   nav[i].ForeColor=i==page?Color.White:Skin.C(0xd3dff1);
  }
  Arrange();
 }
 ActionButton useMeasured;
 bool ready{get{return hunt!=null&&hunt.Ready;}}
 void SyncFlow(){
  if(selected==null)return;
  bool on=opened,normal=page!=3;
  bool playable=on&&(normal||save==null&&!verifiedID.HasValue)&&(!selected.CanRead||save==null||save.Player.Language==2||save.Player.Language==1||selected.Scent);
  bool ui=ShowingFilters&&!busy;
  bool completed=!ready&&rows.Count>0;
  bool scanning=ReadingScent&&!compact;
  useMeasured.Visible=scanning;
  useMeasured.Enabled=scanning&&!hunt.UseMeasured;
  bool direct=DirectTid;
  bool show=(ready||completed)&&!direct&&!busy&&!preview||scanning;
  for(int i=0;i<4;i++)nav[i].Enabled=!busy;
  history.Visible=keyButton.Visible=!compact;
  compactTools.Enabled=keyButton.Enabled=history.Enabled=!busy;
  compactGame.Enabled=!busy;compactRead.Visible=preview&&!busy;
  expandResults.Visible=compact&&show&&!preview&&!busy;
  version.Visible=!busy&&!launched;
  import.Visible=!launched&&normal&&!busy;
  open.Visible=!launched&&(page==3||save!=null)&&!busy;
  open.Enabled=import.Enabled=!busy&&!launched;
  import.Text=save==null?"导入存档":"更换存档";import.BackColor=Skin.Head;import.ForeColor=Skin.Ink;
  open.BackColor=compact?Color.White:Skin.Blue;open.ForeColor=compact?Skin.Ink:Color.White;
  if(compact)import.BackColor=Color.White;
  open.Text=page==3?(HasName?(direct?start.Text:compact?"列出 ID":"打开并列出 ID"):"打开新游戏"):"选择游戏";PlaceStandby(on);
  if(page==3&&v>=2&&ready&&!busy&&save==null&&!verifiedID.HasValue)
     profile.Text=trainerName.Text+"    ·    "+trainerLang.Text+"    ·    "+trainerGender.Text+(direct?"    ·    表 ID "+tid.Text.Trim():"    ·    待选 ID");
  exportNow.Visible=on;
  exportNow.Enabled=on&&!busy;
  tips.SetToolTip(exportNow,"在地图上点一次，自动保存游戏、校验并导出新存档。");
  if(compact)exportNow.SetBounds(ClientSize.Width-121,3,113,33);else exportNow.SetBounds(ClientSize.Width-136,12,116,38);
  exportFolder.Visible=!busy;
  int anchor=on?exportNow.Left:!compact&&import.Parent==header&&import.Visible?import.Left:version.Left;
  exportFolder.SetBounds(anchor-(compact?108:124),compact?3:12,compact?101:114,compact?33:38);
  reloadSave.Visible=on;
  reloadSave.Enabled=CanReloadSave;
  reloadSave.SetBounds(exportFolder.Left-(compact?108:124),exportFolder.Top,exportFolder.Width,exportFolder.Height);
  int leftAction=on?reloadSave.Left:exportFolder.Left;
  if(compact)expandResults.Left=leftAction-expandResults.Width-6;
  profile.Visible=!compact||on;
  int profileEnd=compact&&show&&!preview?expandResults.Left:leftAction;
  int profileStart=compact?8:236;
  profile.SetBounds(profileStart,compact?1:10,Math.Max(80,profileEnd-profileStart-8),compact?36:42);
  tips.SetToolTip(profile,profile.Text);
  closeGame.Visible=launched&&!busy;
  controller.Visible=!busy&&(on||compact);controller.Enabled=!busy;
  ds.Enabled=pad.Enabled=on&&!paused&&!busy;
  stageTitle.Text=lastScentHit!=null&&on&&!busy?(paused?"已暂停  ·  ":"上次记录  ·  ")+lastScentHit:DB.Titles[v]+"   •   "+(busy?"进行中":!on?"未启动":page==3&&ready&&!direct?"等待选择 ID":paused?"已暂停":"手动操作");
  RefreshFixedPhase();
  sectionTitle.Visible=!compact&&!busy;
  land.Visible=water.Visible=rodChoice.Visible=ui&&page==0;
  scentArea.Enabled=!completed;
  scentNow.Visible=ui&&selected.Scent&&LocatedScent;
  scentArea.Visible=ui&&selected.Scent&&!scentNow.Visible;
  if(scentArea.Visible||scentNow.Visible){
     int left=compact?areaButton.Right+6:rodChoice.Right+10;
     int end=right.Right-(compact?94:0);
     scentArea.SetBounds(left,rodChoice.Top,Math.Max(62,end-left),rodChoice.Height);
     scentNow.Bounds=scentArea.Bounds;
  }
  findTarget.Visible=ui&&page==1;
  kind.Visible=target.Visible=ui&&(page==1||page==2);
  idTop.Visible=idBottom.Visible=ui&&!normal;
  idTop.Enabled=normal||!on||save==null&&!verifiedID.HasValue;
  shiny.Visible=more.Visible=guide.Visible=rangeLabel.Visible=ui&&normal;
  shiny.Enabled=!completed;more.Enabled=!completed&&selected.CanRead&&!selected.Locked;
  tips.SetToolTip(more,more.Enabled?"性格、性别、个体值及觉醒力量":"当前来源未开放生成预测。");
  idLimit.Visible=!direct&&directIdResult==null;
  range.Visible=ui&&(normal||idLimit.Visible);range.Enabled=!completed&&selected.CanRead&&(!on||normal||save==null&&!verifiedID.HasValue);
  read.Visible=(page!=3||v<2&&!HasName&&!ready&&save==null&&!verifiedID.HasValue)&&ui&&!completed&&(on||compact&&page!=3||page==2&&save!=null);
  read.Enabled=compactRead.Enabled=!completed&&!busy&&!selected.Locked&&(page==2?playable&&save!=null:playable&&(!selected.Scent||save!=null)&&(page!=3||selected.CanRead));
  read.Text=compactRead.Text=selected.CanRead?(ready?(hunt.HasTrial||hunt.HasNursery?"重新筛选":"重新读取"):"读取当前位置"):page==2?"核对待领蛋":page==0||selected.Battle?"核对战斗现场":"读取现场";
  if(page==3&&(v>=2||HasName)){compactRead.Visible=preview&&!busy&&CanBeginId&&HasName;compactRead.Text=start.Text;}
  read.BackColor=ready?Color.White:Skin.Blue;read.ForeColor=ready?Skin.Ink:Color.White;
  more.BackColor=Color.White;more.ForeColor=Skin.Navy;
  if(selected.Scent)tips.SetToolTip(more,LocatedScent?"选择当前位置的群战种类、性格、性别和个体值。":"读取当前位置后即可选择当地的群战种类。");
  if(page==3&&CanBeginId&&!busy)NameHint();
  start.Visible=show&&ready&&!busy||ui&&CanBeginId;
  stop.Visible=busy&&(exporting!=null||hunt!=null||entering||preparingGame)||!busy&&paused&&on;stop.Text=busy?"停止":"恢复手动";stop.Enabled=!busy||exporting!=null||hunt!=null||entering||preparingGame;
  if(!busy&&page==3&&verifiedID.HasValue)stop.Text="继续游戏";
  stop.Symbol=busy?"■":"";stop.BackColor=busy?Skin.C(0xb93838):Color.White;stop.ForeColor=busy?Color.White:Skin.Ink;
  var ids=rows as IdResults;
  idPages.Visible=ui&&ready&&!direct&&ids!=null&&ids.Pages>1;
  if(idPages.Visible){
     idPages.Enabled=!dirty;
     idPages.SetBounds(read.Left,read.Top+2,read.Width,read.Height-4);
  }
  apply.Visible=ui&&ready&&!direct;
  bool newID=page==3&&on&&(save!=null||verifiedID.HasValue);
  seedButton.Visible=ui&&!direct&&(ready||newID);seedButton.Enabled=newID||Current!=null&&!dirty;
  seedButton.Text=newID?"另开新游戏":"记录目标帧";
  if(page==3&&!compact){seedButton.SetBounds(right.Left,idTop.Bottom+11,120,38);apply.SetBounds(right.Left+130,idTop.Bottom+11,142,38);}
  areaButton.Visible=ui&&(page==0||page==2&&!compact);areaButton.Text=compact?"查找":"查找宝可梦";
  hatchEgg.Visible=ui&&page==2&&!compact&&!completed;
  hatchEgg.Enabled=!busy&&!completed&&ActionsOpen;
  if(hatchEgg.Visible)hatchEgg.SetBounds(areaButton.Left-155,areaButton.Top+1,151,32);
  assist.Visible=ui&&selected.Chain;
  if(assist.Visible)assist.SetBounds(compact?right.Left+369:rodChoice.Right+10,land.Top,compact?87:110,land.Height);
  ShowWatch(ui&&!completed);
  if(page==0&&compact){guide.SetBounds(right.Right-87,land.Top,87,34);guide.Text="站位图";}
  right.Visible=show;
#if SIX_DESK
  if(workspace==null){
#endif
  table.Visible=rows.Count>0;emptyResults.Visible=show&&rows.Count==0;
  heading.Visible=true;
  if(rows.Count==0){
    emptyResults.Bounds=table.Bounds;
    emptyResults.Text=scanning?"正在校准其他种类…":page==2&&ready?hunt.NoEggText:page==1&&ready?EmptyFixedRows(filter.Max,hunt.Delay,filter.OnlyShiny):ScentEmpty();emptyResults.BringToFront();
  }
#if SIX_DESK
  }
#endif
  detail.Visible=show&&(!compact||expanded||ClientSize.Height>=350);UpdateDetail();
  resultsTitle.Visible=!compact;resultsTitle.Text=completed?"本次目标":rows.Count==0?"暂无符合条件的目标":"可选目标  ·  "+(ids!=null?ids.Total:rows.Count).ToString("N0")+(page!=3&&rows.Count==1500?"（显示上限）":"");
  var scentRows=rows as ScentRows;
#if SIX_DESK
  if(workspace==null)
#endif
  LayoutSpeciesRows(scentRows,show&&(scentRows!=null||WildList),scanning);
  if(show&&WildList)resultsTitle.Text=hunt.WildTitle+" · "+rows.Count+" 行"+(rows.Count==1500?"（上限）":"");
  if(scentRows!=null){
     resultsTitle.Text=(scanning?"校准中  ·  已列 "+rows.Count.ToString("N0")+" 个目标":(ready?"可选目标  ·  "+rows.Count.ToString("N0"):"本次目标"));
     if(scanning){resultsTitle.Width=right.Width-28;sectionTitle.Visible=true;sectionTitle.Width=right.Width;sectionTitle.Text=hunt.CalibrationProgress;}
  }
  walkthrough.Visible=ui&&!show;
  if(walkthrough.Visible){
   if(compact)walkthrough.SetBounds(right.Left,page==0||page==2?156:190,right.Width,56);
   ShowTaskHelp();
  }
  if(page==1&&StationScene.For(selected)==null)guide.Text=compact?"说明":"查看说明";
  ApplyReview(ui);SyncStopGuide();
  progress.Visible=false;running.Visible=busy&&!preview&&!scanning;
  message.Visible=dot.Visible=footLine.Visible=!running.Visible;
  if(busy&&!preview&&!scanning){
   int x=compact?stage.Right+8:right.Left,y=stage.Top,height=stage.Height;
   int mid=height/2-18,w=compact?ClientSize.Width-x-8:right.Width,barWidth=Math.Min(w-96,408);
   running.SetBounds(x,y,w,mid+67);
   runTitle.SetBounds(16,Math.Max(0,mid-84),w-32,50);
   runTrack.SetBounds((w-barWidth)/2,mid-14,barWidth,6);
   runStatus.SetBounds(22,mid+3,w-44,56);running.BringToFront();
   stop.SetBounds(x+(w-116)/2,y+mid+(height<240?68:78),116,40);stop.BringToFront();
   runTitle.Text=runCaption;runStatus.Text=message.Text;
   DisplayProgress();
  }else{
   if(!compact)stop.SetBounds(start.Visible?start.Left-119:start.Right-109,start.Top,109,40);
   else stop.SetBounds(start.Visible?start.Left-98:start.Right-92,start.Top,92,34);
   if(scanning){useMeasured.SetBounds(stop.Left-124,stop.Top,116,stop.Height);useMeasured.BringToFront();}
   message.Width=Math.Max(80,(scanning?useMeasured.Left:stop.Visible?stop.Left:start.Visible?start.Left:start.Right)-message.Left-8);
  }
 }

 void ShowTaskHelp(){
  string how=hint.Text;
  int pad=compact?12:21;
  int tw=Math.Max(40,walkthrough.Width-pad*2);
  int lines=TextRenderer.MeasureText(how,hint.Font,new Size(tw,220),TextFormatFlags.WordBreak).Height+7;
  int room=Math.Max(44,footLine.Top-walkthrough.Top-6);
  int height=Math.Min(room,lines+(compact?49:77));
  walkthrough.Height=height;
  
  desc.Visible=height>=74;
  int top=desc.Visible?(compact?37:53):7;
  desc.SetBounds(pad,compact?5:13,tw,30);
  hint.SetBounds(pad,top,tw,Math.Max(21,height-top-5));
  LayoutReview(pad,tw);tips.SetToolTip(hint,how);
 }
}
