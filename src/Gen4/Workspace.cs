using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

// One view over both applications' real task controls. Selection, filtering,
// save recognition, validation and execution still belong to each edition.
partial class Window {
 PilotWorkspace workspace;
 void InitWorkspace(){
  workspace=new PilotWorkspace(this);
#if FOURTH && GEN345
  // A species change can reuse the last rows only while their search
  // conditions still apply. Neither edit invalidates the field snapshot.
  range.TextChanged+=(s,e)=>{localPool=null;};
  shiny.CheckedChanged+=(s,e)=>{localPool=null;};
#endif
#if GEN345
  table.SelectedIndexChanged+=(s,e)=>{
   if(!IsDisposed&&IsHandleCreated&&!busy&&workspace!=null)workspace.AfterSelection();
  };
#endif
  Controls.Add(workspace);
  workspace.ChooseTask(1);
  workspace.PickStarter(0);
#if GEN34 || GEN345
  workspace.RestoreNavigation();
#if GEN345
  PrepareCompanion();
#endif
#endif
  workspace.Reflow();
  ActiveControl=workspace;
  Shown+=(s,e)=>workspace.Reflow();
  Resize+=(s,e)=>workspace.Reflow();
 }
 void RefreshWorkspace(){if(workspace!=null)workspace.Reflow();}
 sealed partial class PilotWorkspace:Control {
  readonly Window app;
  readonly Panel badge=new Panel{BackColor=Color.White};
#if FOURTH
  const int Gen=4;
  const string ExportLabel="一键保存并导出";
  static readonly string[] titles={"钻石","珍珠","白金","心金","魂银"};
  static readonly int[] species={483,484,487,250,249};
  static readonly int[] editionIndex={3,4,0,1,2};
  int GameIndex{get{return Array.IndexOf(editionIndex,(int)app.p.Game.Version);}}
  bool Jp{get{return app.p.Game.Jp;}}
  bool Pair{get{return app.NeedsVersion;}}
  string Status{get{return app.foot.Text;}}
  TextBox Tid{get{return app.tidBox;}}
  TextBox Sid{get{return app.sidBox;}}
  bool Unavailable{get{return app.MissingGame;}}
  string SavePath{get{return app.p.Save;}}
#else
  const int Gen=5;
  const string ExportLabel="一键导出存档";
  static readonly string[] titles={"黑","白","黑２","白２"};
  static readonly int[] species={643,644,10022,10023};
  int GameIndex{get{return Array.IndexOf(codes,app.Code)%4;}}
  bool Jp{get{return app.Code.EndsWith("J");}}
  bool Pair{get{return false;}}
  string Status{get{return app.message;}}
  TextBox Tid{get{return app.tid;}}
  TextBox Sid{get{return app.sid;}}
  bool Unavailable{get{return string.IsNullOrEmpty(app.rom);}}
  string SavePath{get{return app.save;}}
#endif
  int Page{get{return app.page;}}
  bool EnabledNow{get{return !app.busy;}}
  public string PaneVersion{get{return Version;}}
  bool Live{get{return app.p.Live||app.busy;}}
  string Version{get{return titles[GameIndex]+" · "+(Jp?"日版":"美版");}}
#if GEN34 || GEN345
  public string Navigation{get{return (Jp?"jp":"us")+":"+Page+":"+GameIndex;}}
  public void RestoreNavigation(){
   string value=Environment.GetEnvironmentVariable(Gen34Save.View);
   if(String.IsNullOrEmpty(value))return;
   var state=value.Split(':');
   int page,index;
   if(state.Length!=3||!int.TryParse(state[1],out page)||page<0||page>=tasks.Length)return;
   if(!int.TryParse(state[2],out index)||index<0||index>=titles.Length)index=GameIndex;
   bool jp=state[0]=="jp";
#if GEN345 && !FOURTH
   // Never open a blank workspace on transfer from a US GBA / Gen IV game.
   string local;
   if(!jp&&String.IsNullOrEmpty(state[2])&&(!app.library.TryGetValue(codes[index+4],out local)||!File.Exists(local)))jp=true;
#endif
   if(jp!=Jp||index!=GameIndex)ChooseVersion(index,jp,true);
   if(page!=Page)ChooseTask(page);
  }
#endif
  readonly TextBox[] edits=new TextBox[3];
  readonly TextBox[] inputs;
  public PilotWorkspace(Window a){
   app=a;badge.SetBounds(17,0,212,62);
   a.header.Controls.Add(badge);badge.Visible=false;
   badge.Paint+=(sender,args)=>{
    var canvas=args.Graphics;
    canvas.InterpolationMode=InterpolationMode.NearestNeighbor;
    canvas.PixelOffsetMode=PixelOffsetMode.Half;
    canvas.DrawImage(ImageFor("p"+species[GameIndex]),new Rectangle(0,10,56,42));
    TextRenderer.DrawText(canvas,Version,FontAt(16,true),new Rectangle(64,0,145,62),C(Ink),TextFormatFlags.NoPadding|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
   };
   Name="PilotWorkspace";AccessibleName="Shiny Pilot 任务工作台";
   DoubleBuffered=true;TabStop=true;BackColor=C(Paper);
   SetStyle(ControlStyles.ResizeRedraw|ControlStyles.Selectable,true);
   inputs=new[]{a.range,Tid,Sid};
   for(int i=0;i<3;i++){
    int k=i;
    var t=edits[i]=new TextBox{BorderStyle=BorderStyle.None,BackColor=Color.White,ForeColor=C(Ink),
     Name=new[]{"searchRange","trainerID","secretID"}[i],AccessibleName=new[]{"搜索范围","表 ID","里 ID"}[i],MaxLength=i==0?10:5,TabIndex=i};
    t.KeyPress+=(s,e)=>{if(!char.IsControl(e.KeyChar)&&(e.KeyChar<'0'||e.KeyChar>'9'))e.Handled=true;};
    t.KeyDown+=(s,e)=>{
     if(e.KeyCode!=Keys.Enter&&e.KeyCode!=Keys.Escape)return;
     Focus();e.SuppressKeyPress=true;
#if GEN345
     if(k==0&&desk&&e.KeyCode==Keys.Enter&&Refilter.Enabled)SafeRun(Refilter.PerformClick);
#endif
    };
    t.TextChanged+=(s,e)=>{if(!setting&&inputs[k].Text!=t.Text)inputs[k].Text=t.Text;};
    t.GotFocus+=(s,e)=>Invalidate();t.LostFocus+=(s,e)=>Invalidate();
    Controls.Add(t);
   }
   Remember("等待选择存档");
  }
  public void Reflow(){
#if GEN345
   if(!app.layoutReady)return;
#endif
#if GEN345 && !SIX_DESK
   if(Page!=0||app.busy||app.p.Held||app.suiteAway||!app.p.Live)InvalidateCatch();
#endif
   if(layout||app.IsDisposed||IsDisposed||app.WindowState==FormWindowState.Minimized||app.ClientSize.Width<1)return;
   layout=true;
   try{
    Remember(Status);
    int cw=app.ClientSize.Width,ch=app.ClientSize.Height;
    bool live=Live;
#if GEN345
    app.ball.Visible=app.title.Visible=badge.Visible=false;
#else
    if(!app.compact){
     app.ball.Visible=app.title.Visible=false;
     if(!badge.Visible){badge.Visible=true;badge.BringToFront();}
     if(app.catchNow!=null){app.catchNow.Soft=true;app.catchNow.BackColor=Skin.Blue;}
    }else badge.Visible=false;
#endif
#if FOURTH
    ((Picker)app.choice).TargetLayout=Page==1;
#else
    app.method.TargetLayout=Page==1;
#endif
#if GEN345
    if(picker!=null&&(app.busy||Page!=1||app.suiteAway||pickerVersion!=Version))DismissTarget();
    desk=true;canReturn=app.p.Live;live=false;
    float factor=Math.Min(1f,Math.Min(cw/1108f,ch/766f));
#else
    if((live||Page!=1)&&picker!=null&&!picker.IsDisposed)picker.Close();
    if((live&&app.compact)||cw<720||ch<455){Visible=false;return;}
    float factor=Math.Min(1f,Math.Min(cw/1110f,ch/756f));
    if(live)factor=Math.Min(1f,cw/1150f);
#endif
    if(unit!=factor){unit=factor;over=key=-1;}
    w=(int)Math.Round(cw/unit);h=(int)Math.Round(ch/unit);
    var bounds=new Rectangle(0,0,cw,live?65:ch);
    bool changed=Bounds!=bounds||!Visible;
    if(Bounds!=bounds)Bounds=bounds;
    if(!Visible)Visible=true;
    if(Parent!=null&&Parent.Controls.GetChildIndex(this)!=0)BringToFront();
    setting=true;
    for(int i=0;i<3;i++){
     var t=edits[i];bool show=!live&&!Pair&&(i==0||Page==3);
     if(show){
      bool enabled=!app.busy&&(i==0||inputs[i].Enabled);
      t.Enabled=enabled;t.BackColor=C(enabled?White:Paper);
      t.Font=FontAt(15,false);var box=EntryBounds(i);
      t.SetBounds(box.Left+X(11),box.Top+(box.Height-t.PreferredHeight)/2,box.Width-X(22),t.PreferredHeight);
      if(t.Text!=inputs[i].Text)t.Text=inputs[i].Text;
     }
#if GEN345
     t.Visible=show&&!SharedDesk;
#else
     t.Visible=show;
#endif
    }
#if GEN345
    PlaceResults(cw,ch);
    PlaceAdvanceBand(cw,ch,Page==3||Pair);
    app.SyncCompanion();
#endif
    if(changed&&!live&&app.Visible&&app.ContainsFocus)Focus();
    string state=Page+"|"+Version+"|"+Status+"|"+live+"|"+app.busy+"|"+Pair+"|"+app.shiny.Checked+"|"+SavePath+"|"+app.exportNow.Enabled+"|"+app.anySid.Checked+"|"+(Page==1?SelectedName:"");
#if GEN345
    state+=DeskState();
#if FOURTH
    if(Page==0)state+="|"+SelectedName;
#endif
#endif
    if(changed||paintState!=state){paintState=state;badge.Invalidate();Invalidate();}
   }finally{setting=layout=false;}
#if GEN345
   NotifyCommon();
#endif
  }
  string paintState;
  int EntryY(int i){
#if GEN345
   if(desk&&i==0)return Page==3?IdRange:RangeY;
#endif
   return i==0?521:i==1?IdTop:IdBottom;
  }
  Rectangle EntryBounds(int i){return R(221,EntryY(i),148,40);}
  protected override bool ProcessCmdKey(ref Message m,Keys k){
   bool navigate=!Live;
#if GEN345
   navigate|=desk;
   if(canReturn&&k==Keys.F6){Peek();return true;}
#endif
   if(navigate&&spots.Count>0){
    if(k==(Keys.Control|Keys.O)&&Page!=3){SafeRun(Import);return true;}
    if(k==Keys.F1){SafeRun(Guide);return true;}
    if(k==Keys.Tab||k==(Keys.Shift|Keys.Tab)){
     if(!Focused){Focus();focusKeys=true;Invalidate();return true;}
     focusKeys=true;
     key=(key+(k==Keys.Tab?1:spots.Count-1)+spots.Count)%spots.Count;Invalidate();return true;
    }
    if(Focused&&focusKeys&&key>=0&&(k==Keys.Enter||k==Keys.Space)){ActivateSpot(key);return true;}
   }
   return base.ProcessCmdKey(ref m,k);
  }
  void SafeRun(Action a){
   if(app.IsDisposed||app.busy)return;
   notice="";
#if FOURTH
   app.TryAction(a);
#else
   app.Safe(a);
#endif
   if(IsDisposed)return;
   over=-1;Cursor=Cursors.Default;Reflow();Invalidate();
  }
  protected override void OnPaint(PaintEventArgs e){
   g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
   spots.Clear();bool live=Live;
#if GEN345
   if(desk){
    StartCommon();g.Clear(C(Paper));Header(false);Versions();DeskFilters();DeskMain();Footer();NotifyCommon();
   }else
#endif
   {
    g.Clear(C(live?Dark:Paper));Header(live);
    if(!live){Versions();Sidebar();MainCard();Footer();}
   }
   if(Focused&&focusKeys&&key>=0&&key<spots.Count){
    var r=spots[key].Area;r.Inflate(-2,-2);ControlPaint.DrawFocusRectangle(g,r,C(Amber),C(White));
   }
   g=null;
  }

  void Sidebar(){
   Box(29,173,364,h-228,White,13,Edge);
   string heading=new[]{"野生遇敌","定点目标","孵蛋目标","目标 ID"}[Page];
   TextAt(heading,53,193,182,36,18,Ink,true);
   bool help=Hit("操作说明",275,193,97,38,Pair?(Action)PairMenu:Guide);
   Art("CircleHelpmuted",286,202,18,18);TextAt("操作说明",311,193,60,36,13,help?Ink:Dim);
   if(Pair){
    bool pair=Hit("选择游戏版本",53,246,316,40,PairMenu);
    Box(53,246,316,40,White,7,pair?Amber:Line);
    TextAt("请先选择游戏版本",65,246,263,40);
    Art("ChevronDownmuted",339,257);
    int left=53;
    for(int i=0;i<titles.Length;i++)if(Permitted(i)){
     int n=i;
     bool hot=Hit("确认"+titles[n],left,303,152,87,()=>ChooseVersion(n,Jp,true));
     Box(left,303,152,87,hot?Selected:White,8,hot?Amber:Line);
     Art("p"+species[i],left+48,309,56,42,true);
     TextAt(titles[i],left,355,152,27,14,Ink,true,1);
     left+=164;
    }
   }else if(Page==3)IdPanel();
   else{
    bool open=Hit("选择目标",53,246,316,40,TargetMenu);
    Box(53,246,316,40,White,7,open?Amber:Line);
    TextAt(SelectedName,65,246,266,40,14);
    Art("ChevronDownmuted",339,257);
    if(Page==1&&IsStarter)StarterPanel();
    else if(Page==0)WildPanel();
    else if(Page==2)EggPanel();
    else{
     Box(53,303,316,87,Paper,8);
     TextAt(LocationText,68,311,286,32,15,Ink,true);
     Link("查看站位图",68,346,140,31,Guide);
#if !FOURTH
     Link("查找定点",266,346,91,31,app.FindTarget,2);
#endif
    }
   }
   Box(53,407,316,71,Paper,8);Art("MapPinmuted",65,421);
   var hint=Pair?"这份存档适用于两个版本。\n选择对应版本后，将自动打开游戏。":Advice;
   if(hint.Contains("\n")){
    var a=hint.Split('\n');
    TextAt(a[0],90,418,270,24,13,Dim);TextAt(a[1],90,441,270,24,13,Dim);
   }else TextAt(hint,90,418,265,54,13,Dim,false,0,true);
   Box(53,501,316,1,Edge);
   TextAt(Page==3?(Gen==4?"最大延迟帧数":"最大重选次数"):Gen==4?"搜索范围（帧）":"搜索范围（次）",53,521,168,40);
   EntryFrame(0);
   if(Page!=3){
    Check("仅闪光",53,573,107,36,app.shiny);
    bool filter=Hit("筛选条件",277,573,92,36,app.MoreFilters);
    Art("SlidersHorizontalmuted",287,582,16,16);TextAt("筛选条件",312,573,58,36,13,filter?Ink:Dim);
   }
#if GEN345
   if(Page!=3)return;
#endif
   int bottom=h-120;
   Box(53,bottom,316,43,0xa7a9ab,8);
   Art("ScanLinelight",157,bottom+12);
   TextAt("读取当前位置",181,bottom,160,43,14,White,true);
  }
  void IdPanel(){
   IdLabels();
   EntryFrame(1);EntryFrame(2);
#if FOURTH
#if GEN345
   ActionBox("主角起名",53,351,151,38,Gold,app.EditTrainer,!app.busy);
#else
   Link(app.setupNames.Text,53,351,136,38,app.NameDialog);
#endif
   var selected=app.manaphyFilter;
   Link(selected.HasValue?"玛纳霏 · 已选":"玛纳霏",210,351,159,38,app.OpenManaphy,2);
#else
   Check("不限",148,248,71,36,app.anyTid);
#if GEN345
   ActionBox("主角起名",53,351,151,38,Gold,app.EditTrainer,!app.busy);
#else
   TextAt("表里 ID 范围为 0 到 65535。",53,351,315,38,13,Dim);
#endif
#endif
   Check("不限",148,305,71,36,app.anySid);
  }
  void Check(string label,int x,int y,int width,int height,CheckBox c){
   bool on=c.Checked;
   bool hover=Hit(label,x,y,width,height,()=>{
    c.Checked=!c.Checked;
#if FOURTH && GEN345
    if(desk&&c==app.shiny&&!app.busy&&app.position!=null&&app.p.Held){
     app.localOnly=true;
     try{app.TryAction(()=>app.Search(false));}finally{app.localOnly=false;}
    }
#endif
   },c.Enabled);
   DrawCheck(label,x,y,width,height,on,c.Enabled,hover);
  }
  void Link(string s,int x,int y,int width,int height,Action action,int align=0){
   bool hot=Hit(s,x,y,width,height,action);
   TextAt(s,x,y,width,height,14,hot?Ink:Dim,false,align);
  }
  void OptionTile(string s,int i,bool on,Action a,int number=0){
   int x=53+(i==2?217:109*i);
   bool hot=Hit(s,x,303,99,87,a);
   Box(x,303,99,87,on?Selected:hot?Paper:White,9,on||hot?Amber:Edge);
   if(on){Box(x+77,308,16,16,Gold,8);TickMark(x+77,308,Ink);}
   if(number!=0)Art("p"+number,x+21,312,56,42,true);
   TextAt(s,x+3,number!=0?355:329,93,number!=0?27:35,14,Ink,on,1);
  }
  void StarterPanel(){
   int first=StarterBase;
   var names=first==387?new[]{"草苗龟","小火焰猴","波加曼"}:first==152?new[]{"菊草叶","火球鼠","小锯鳄"}:new[]{"藤藤蛇","暖暖猪","水水獭"};
   for(int i=0;i<3;i++){
    int n=i;OptionTile(names[i],i,StarterNumber==first+3*i,()=>PickStarter(n),first+3*i);
   }
  }
  void WildPanel(){
#if FOURTH && !GEN345
   int ix=app.choice.SelectedIndex;
   OptionTile("甜甜香气",0,ix==0,()=>app.choice.SelectedIndex=0);
   OptionTile("水面",1,ix==1,()=>app.choice.SelectedIndex=1);
   OptionTile("钓鱼",2,ix>=2,Rods);
#else
   string[] types={"草丛走动","甜甜香气","水面","钓鱼"};
#if FOURTH
   int ix=app.choice.SelectedIndex;
   int current=ix==0?(app.FieldGrass?0:1):ix==1?2:3;
   Action[] picks={ ()=>app.PickGrass(true),()=>app.PickGrass(false),()=>app.choice.SelectedIndex=1,Rods };
#else
   int ix=app.method.SelectedIndex;
   int current=ix==0?0:ix==3?1:ix==2||ix==10?2:ix==4||ix==11?3:-1;
   Action[] picks={ ()=>app.method.SelectedIndex=0,()=>app.method.SelectedIndex=3,()=>app.method.SelectedIndex=2,()=>app.method.SelectedIndex=4 };
#endif
   for(int i=0;i<4;i++){
    int x=53+i*81;
    bool on=i==current;
    bool hot=Hit(types[i],x,303,73,87,picks[i]);
    Box(x,303,73,87,on?Selected:hot?Paper:White,8,on||hot?Amber:Edge);
    if(on){Box(x+51,309,16,16,Gold,8);TickMark(x+51,309,Ink);}
    TextAt(types[i],x+1,330,71,34,13,Ink,on,1);
   }
#endif
  }
  void EggPanel(){
#if FOURTH
   Check("按个体值范围自动领蛋",53,301,305,40,app.collectEgg);
   Check("自动孵化",53,347,305,40,app.hatchEgg);
#else
   Box(53,303,316,87,Paper,8);
   TextAt("3 号道路 · 培育屋",69,312,284,28,15,Ink,true);
   Link("查看领蛋站位与双亲要求",69,345,287,32,Guide);
#endif
  }
  void MainCard(){
   int x=413,width=w-442,cx=x+width/2;
   Box(x,173,width,h-228,White,13,Edge);
   TextAt("预测目标",438,188,81,39,18,Ink,true);
   Box(522,196,25,23,0xf0f0ef,7);TextAt("0",522,196,25,23,13,Dim,false,1);
   Art("FolderOutputmuted",w-175,199);
   TextAt(ExportLabel,w-151,188,105,39,13,Dim);
   Box(439,241,w-494,1,Edge);
   bool id=Page==3,missing=Unavailable&&!Pair;
   bool loaded=!id&&!String.IsNullOrEmpty(SavePath);
   string head=id?"打开新游戏，设置表里 ID":"导入存档，开始"+tasks[Page];
   string sub=id?"使用独立的新游戏，不会覆盖已有存档":"选择 .sav 或 .dsv 文件，或将存档直接拖到这里";
   string action=id?"打开游戏":"导入存档";
   Action run=Import;
   if(id)run=app.OpenGame;
   if(loaded||Pair){
    head=Pair?"请选择这份存档的游戏版本":"存档已选择";
    sub=Pair?"这份存档适用于两个版本，选定后自动打开":Path.GetFileName(SavePath);
    action=Pair?"选择版本":"打开游戏";run=Pair?(Action)PairMenu:app.OpenGame;
   }
   if(missing){
    head="请选择"+Version+"的游戏文件";sub="选择对应的 .nds 文件后，即可继续使用";action="选择游戏文件";run=PickLocal;
   }
   bool canReplace=loaded&&!Pair&&!missing;
   int bottom=h-116;
   int top=(241+bottom-(canReplace?175:140))/2;
   TextAt(head,x+15,top,width-30,44,23,Ink,true,1);
   TextAt(sub,x+20,top+43,width-40,29,14,Dim,false,1);
   int y=top+95,bw=missing?179:149,btn=cx-bw/2;
   bool hot=Hit(action,btn,y,bw,45,run);
   Box(btn,y,bw,45,hot?0xffc326:Gold,9);
   Art("FolderInputmuted",btn+29,y+13);
   TextAt(action,btn+58,y,bw-62,45,15,Ink,true);
   if(canReplace)Link("更换存档",cx-64,y+48,128,32,Import,1);
   Box(439,bottom,w-494,1,Edge);
   bool logs=Hit("运行日志",438,bottom+8,110,45,RunLog);
   TextAt(">_",440,bottom,26,61,14,logs?Ink:Dim);TextAt("运行日志",466,bottom,98,61,13,logs?Ink:Dim);
   string msg=notice!=""?notice:missing?"等待选择游戏文件":Pair?"等待选择版本":id?"等待打开新游戏":loaded?"等待打开游戏":"等待导入存档";
   TextAt(msg,551,bottom,w-606,61,13,Dim,false,2);
  }

#if GEN345 && !SIX_DESK
  internal bool CaptureInMain {get{return SharedDesk;}}
  // A menu can outlive a task change, a pause or a different emulator.
  // One rendered action is valid only for the selection it displayed.
  int catchEpoch;
  bool confirmingBall;
  internal void InvalidateCatch(){catchEpoch++;}
  bool CanThrowHere(){
   if(confirmingBall||!CaptureInMain||Page!=0||IsDisposed||!Visible||app.suiteAway||app.busy||
      !app.Enabled||app.confirmingClose||app.sessionSaving||!app.p.Live||app.p.Held||
      app.ballCodes==null||app.ballChoice==null||app.ballChoice.IsDisposed||
      app.continueBalls==null||app.continueBalls.IsDisposed||
      app.ballChoice.Items.Count!=app.ballCodes.Length)return false;
#if FOURTH
   if(app.exporting||app.closingSession||app.recoveryView!=null)return false;
#else
   if(app.closing||!app.p.Responsive)return false;
#endif
   int index=app.ballChoice.SelectedIndex;
   return index>=0&&index<app.ballCodes.Length;
  }
  void CatchMenu(Func<bool> current){
   if(!current())return;
   var balls=app.ballChoice;
   var m=Menu();
   Add(m.Items,"挣脱后续投",()=>{
    if(!current())return;
    InvalidateCatch();
    app.continueBalls.Checked=!app.continueBalls.Checked;Invalidate();
   },app.continueBalls.Checked);
   m.Items.Add(new ToolStripSeparator());
   for(int i=0;i<app.ballCodes.Length;i++){
    int index=i;
    Add(m.Items,balls.GetItemText(balls.Items[i]),()=>{
     if(!current())return;
     InvalidateCatch();
     balls.SelectedIndex=index;Invalidate();
    },balls.SelectedIndex==i);
   }
   Pop(m);
  }
  void CatchFooter(int cy){
   if(!CaptureInMain||Page!=0)return;
   int right=ClientSize.Width-147,gap=Math.Max(6,X(10)),button=Math.Max(112,X(137)),pick=Math.Max(96,X(122));
   int top=X(cy)-16;
   bool active=CanThrowHere();
   var pilot=app.p;
   var child=pilot.Ds;
   var codes=app.ballCodes;
   int epoch=catchEpoch,selected=active?app.ballChoice.SelectedIndex:-1;
   bool again=app.continueBalls!=null&&app.continueBalls.Checked;
   Func<bool> current=()=>active&&epoch==catchEpoch&&pilot==app.p&&child==pilot.Ds&&
    codes==app.ballCodes&&CanThrowHere()&&selected==app.ballChoice.SelectedIndex&&again==app.continueBalls.Checked;
   string name=active?app.ballChoice.GetItemText(app.ballChoice.SelectedItem):"选择球种";
   SharedCommand("ballKind",name,new Rectangle(right-button-gap-pick,top,pick,33),White,()=>CatchMenu(current),active,"dropdown");
   SharedCommand("oneClickCatch",again?"一键捕捉 · 续投":"一键捕捉",
      new Rectangle(right-button,top,button,33),Gold,()=>{
       if(!current())return;
       if(codes[selected]==1){
        DialogResult answer;
        confirmingBall=true;
        try{
         answer=MessageBox.Show(app.TopLevelControl??app,"确认在本次捕捉中使用大师球吗？",
           "确认使用大师球",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2);
        }finally{confirmingBall=false;}
        if(answer!=DialogResult.Yes||!current()){
         InvalidateCatch();if(!IsDisposed)Invalidate();return;
        }
       }
       InvalidateCatch();app.StartCatch();
      },active,"button");
  }
#endif
  void Footer(){
   int cy=h-28;
#if GEN345 && !SIX_DESK
   CatchFooter(cy);
#endif
   Box(31,cy-3,7,7,0x45a37a,4);
   TextAt(Pair?"等待选版":Version,47,cy-18,91,36,13,Dim);TextAt("/",139,cy-18,14,36,13,0xb6b9be);
   bool hot=Hit("模拟器设置",157,cy-19,152,39,SettingsMenu);
   string core="DeSmuME";
#if GEN345
#if FOURTH
   if(app.p.Live&&app.p.FastCore)core="FastDS";
#else
   if(app.p.Live?app.p.Fast:app.useFast&&Jp&&GameIndex>=2&&Page!=3)core="FastDS";
#endif
#elif !FOURTH
   if(app.useFast&&Jp&&GameIndex>=2&&Page!=3)core="FastDS";
#endif
   TextAt("NDS    "+core,161,cy-18,120,36,13,hot?Ink:Dim);
   Art("ChevronDownmuted",278,cy-7,15,15);
   bool clock=Hit("调节时间",308,cy-19,89,39,app.AdjustClock);
   TextAt("调节时间",318,cy-18,84,36,13,clock?Ink:Dim);
  }

  int StarterBase{get{
#if FOURTH
   return app.p.Game.Johto?152:387;
#else
   return 495;
#endif
  }}
  int StarterNumber{get{
   if(Page!=1)return 0;
#if FOURTH
   var enc=app.SelectedEncounter;return enc==null||enc.Mode!=Kind.Starter?0:enc.Species;
#else
   return app.route!=null&&app.route.Starter?app.route.Species:0;
#endif
  }}
  bool IsStarter{get{return StarterNumber!=0;}}
  public void PickStarter(int i){
   if(Page!=1)return;
   int num=StarterBase+i*3;
#if FOURTH
   var entries=StaticEncounter.For(app.p.Game);
   int at=Array.FindIndex(entries,a=>a.Mode==Kind.Starter&&a.Species==num);
   if(at>=0)SelectFixed4(at);
#else
   var target=Route.ForVersion(app.Code).FirstOrDefault(r=>r.Starter&&r.Species==num);
   if(target!=null)app.SelectFixed(target);
#endif
  }
  string StarterLocation{get{
#if FOURTH
   return app.p.Game.Johto?"空木研究所":app.p.Game.DP?"心齐湖的公文包":"201 号道路的公文包";
#else
   return GameIndex<2?"主角房间的礼物盒":"桧扇市眺望台";
#endif
  }}
  string SelectedName{get{
   if(IsStarter)return "御三家 · "+StarterLocation;
#if FOURTH
   if(Page==2)return (app.p.Game.Johto?"34 号道路":"随意镇")+" · 培育屋";
   if(Page==1&&app.special.SelectedIndex>0)return app.special.Text;
#if GEN345
   if(app.FieldGrass)return "草丛走动";
#endif
   if(Page==0&&app.choice.SelectedIndex<2)return "甜甜香气 · "+(app.choice.SelectedIndex==0?"草丛 / 洞穴":"水面");
   return app.choice.Text;
#else
   return app.route==null?"选择目标":Page==0&&app.method.SelectedIndex==0?"草丛走动":app.route.ToString();
#endif
  }}
  string LocationText{get{
#if FOURTH
   var item=app.SelectedEncounter;return item==null||item.Auto?SelectedName:item.Place(false);
#else
   return app.route.Place+(app.route.Named?"   ·   "+app.route.Badge:"");
#endif
  }}
  string Advice{get{
#if GEN345
   if(Page==3&&!app.p.Live)return app.AutoNameReady?"已设置自动起名。打开独立新游戏后，\n工具会停在读取表里 ID 的位置。":"可先点「主角起名」，再打开新游戏。\n也可以在游戏内手动输入。";
#endif
#if FOURTH
   if(IsStarter)return app.p.Game.Johto?"站在领取装置正下方，面朝上。\n先保存，再重新打开存档。":app.p.Game.DP?"在心齐湖打开公文包，看到三枚精灵球\n和下方白色对话框时停手。":"201 号道路，面朝未打开的公文包。\n停在地图画面，先别按 A。";
#if GEN345
   if(app.FieldGrass)return "站在普通草丛中，关闭菜单和喷雾。\n工具会原地转身遇敌。";
   if(Page==0&&app.choice.SelectedIndex==0&&GameIndex==2&&!Jp)return "队首带甜甜香气，在草丛中存档。\n201、202 号道路可兼带清除浓雾。";
   if(Page==0&&app.choice.SelectedIndex==0&&GameIndex==2&&Jp)return "队首带甜甜香气，在草丛中存档。\n心齐湖、201 和 202 可兼带清除浓雾。";
#endif
   if(Page==0)return app.choice.SelectedIndex>=2?"面朝水面，把钓竿登记到 Y 键。\n关闭菜单后，读取当前位置。":"队首只带「甜甜香气」这一个场外招式。\n移动后，把光标停在招式上，先别按 A。";
   if(Page==2)return "站在培育屋外，面朝老爷爷。\n队伍留一个空位，先别对话。";
   if(Page==3)return app.p.Game.Johto?"完成取名，在博士最后一句对白时停手。\n进入游戏前，读取当前位置。":"取好主角和劲敌的名字。\n电视画面出现白字时停手，再读取。";
#if GEN345
   if(app.OnlyArceus)return "首次也要带能触发剧情的阿尔宙斯。\n"+(app.SelectedEncounter.Map==521?"需已引导。首次请用场内法阵。":"法阵下方一格朝上保存，重读后点读取。");
#endif
   var a=app.SelectedEncounter;return a==null?app.Hint():a.Steps(false);
#else
   if(IsStarter)return GameIndex<2?"站在礼物盒正上方，面朝下。\n停在房间画面，先别按 A。":"在眺望台站到白露身旁，面向她。\n停在地图画面，先别对话。";
   if(Page==3)return "输入主角名字，在第一次确认时停手。\n选中「是」，先别按 A。";
   if(Page==2)return "有蛋待领时，面朝培育屋外的老爷爷。\n队伍留一个空位，先别对话。";
   return app.route.Guide;
#endif
  }}
  public void ChooseTask(int page){
   if(!EnabledNow)return;
#if FOURTH
   app.SelectTab(page);
#else
   app.Switch(page);
#endif
   Remember("切换到"+tasks[Page]);
   if(Page==1&&IsStarter)Remember(SelectedName);
  }
  bool Permitted(int i){
#if FOURTH
   return !Pair||app.GameChoices.Any(a=>(int)a.Version==editionIndex[i]);
#else
   return true;
#endif
  }
  void ChooseVersion(int i,bool jp,bool explicitChoice){
   if(Live)return;
   if(Pair&&!explicitChoice)i=Enumerable.Range(0,titles.Length).First(Permitted);
   if(!Permitted(i))return;
   bool starter=IsStarter;int before=(StarterNumber-StarterBase)/3;
#if FOURTH
   bool pair=Pair;
   var selected=Game4.ForRegion(jp)[editionIndex[i]];
   app.SelectGame(selected,null,explicitChoice);
   if(starter)PickStarter(before);
   if(pair&&explicitChoice)app.StartGame(null,true);
#else
   app.UseCode(codes[i+(jp?0:4)]);
   if(starter)PickStarter(before);
#endif
   Remember("已选择"+Version);
  }
  void PairMenu(){
   var m=Menu();
   for(int i=0;i<titles.Length;i++)if(Permitted(i)){int n=i;Add(m.Items,titles[i],()=>ChooseVersion(n,Jp,true));}
   Pop(m);
  }
#if GEN345
#elif !GEN34
  void GenerationMenu(){
   var m=Menu();
   Add(m.Items,"第四世代",()=>ChangeGeneration(4),Gen==4);
   Add(m.Items,"第五世代",()=>ChangeGeneration(5),Gen==5);Pop(m);
  }
  void ChangeGeneration(int n){
   if(n==Gen||Live)return;
   if(String.IsNullOrEmpty(Environment.GetEnvironmentVariable("SHINYPILOT_PICKER"))){
    notice="请从四五代整合版切换世代";return;
   }
   FormClosedEventHandler request=(sender,e)=>Environment.ExitCode=40+n;
   app.FormClosed+=request;app.Close();
   if(!app.IsDisposed)app.FormClosed-=request;
  }
#endif
  void Import(){
#if GEN34 || (GEN345 && FOURTH)
   string file=app.PickFile(false,null);
   if(file!=null)app.DropSave(file);
#elif FOURTH
   app.Choose(false);
#else
   app.ChooseSave();
#endif
  }
  void PickLocal(){
#if FOURTH
   app.Choose(true);
#else
   app.PickGame(app.Code);
#endif
  }
  void ExportNow(){
   if(!app.exportNow.Enabled)return;
#if FOURTH
   app.QuickExport();
#else
   app.Export();
#endif
  }
  void Guide(){
#if FOURTH
   app.Guide();
#else
   app.ShowGuide();
#endif
  }
  void KeysGuide(){
   app.showOnTool=!app.showOnTool;app.hideAtGame=false;app.PlaceKeyGuide();
  }
  void SettingsMenu(){
   var m=Menu();
#if GEN345
   if(Live&&!Gen34Save.Six)for(int i=3;i<=5;i++){
    int next=i;
    if(next!=Gen)Add(m.Items,"切换到"+GenerationName(i),()=>app.RequestGeneration(next,null));
   }
#elif GEN34
   if(Live)Add(m.Items,"切换到第三世代",()=>app.SwitchToThird(null));
#endif
   Add(m.Items,"调节时间",app.AdjustClock);
   Add(m.Items,"键位对照",KeysGuide);Add(m.Items,"按键设置",app.KeySettings);
   Add(m.Items,"选项",app.Options);
#if !FOURTH
   if(!Live)Add(m.Items,"选择本地游戏文件…",()=>app.PickGame(null));
#endif
   Pop(m);
  }
  void SaveMenu(){
   var m=Menu();
   if(!Live&&Page!=3){
    Add(m.Items,"导入存档…",Import);
#if FOURTH
    Add(m.Items,"最近存档",app.Recent);
#else
    foreach(string file in app.recent.Where(File.Exists).Take(8)){string path=file;Add(m.Items,Path.GetFileName(path),()=>app.ImportSave(path,true));}
#endif
    m.Items.Add(new ToolStripSeparator());
   }
   if(Live){
    Add(m.Items,ExportLabel,ExportNow,false,app.exportNow.Enabled);
#if FOURTH
    Add(m.Items,"存档另存为…",app.Export,false,app.export.Enabled);
#endif
   }
   Add(m.Items,"历史记录",app.History);
   Add(m.Items,"运行日志",RunLog);Pop(m);
  }
  void RunLog(){
   using(var d=new Form{Text="运行日志  ·  "+Version,StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(630,410),MinimizeBox=false,ShowInTaskbar=false,BackColor=Color.White,Padding=new Padding(20)}){
    string data=string.Join(Environment.NewLine,log);
#if FOURTH
    if(app.log.TextLength>0)data+="\r\n\r\n"+app.log.Text;
#endif
    var t=new TextBox{Dock=DockStyle.Fill,ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,BackColor=Color.White,ForeColor=C(Ink),BorderStyle=BorderStyle.None,Font=FontAt(14,false),Text=data};
    d.Controls.Add(t);d.Shown+=(s,e)=>{t.Select(t.TextLength,0);t.ScrollToCaret();};d.ShowDialog(app);
   }
  }
#if FOURTH
  void SelectFixed4(int index){
   if(app.special.SelectedIndex!=0)app.special.SelectedIndex=0;
   app.choice.SelectedIndex=index;
  }
  void Rods(){
   var m=Menu();for(int i=2;i<app.choice.Items.Count;i++){int n=i;Add(m.Items,app.choice.Items[i].ToString(),()=>app.choice.SelectedIndex=n,n==app.choice.SelectedIndex);}
   Pop(m);
  }
  string Group4(StaticEncounter a){
   if(a.Auto)return "自动识别";
   if(a.Mode==Kind.Starter)return "御三家";
   if(a.Group=="fossil")return "化石复活";
   if(a.Group=="prize")return "游戏厅奖品";
   if(a.Egg)return "领取蛋";
   if(a.Mode==Kind.Gift)return "赠送与领取";
   return "定点战斗";
  }
#endif
  TargetPicker picker;
#if GEN345
  string pickerVersion;
  public void DismissTarget(){
   var former=picker;picker=null;pickerVersion=null;
   if(former!=null&&!former.IsDisposed)former.Close();
  }
  string TargetKey {
   get {
#if FOURTH
    return app.special.SelectedIndex+"/"+app.choice.SelectedIndex;
#else
    return app.route==null?"":app.route.Key.ToString();
#endif
   }
  }
  bool TargetAllowed(){
   return !IsDisposed&&!Disposing&&!app.IsDisposed&&!app.Disposing&&Visible&&app.Visible&&
      Enabled&&app.Enabled&&!app.suiteAway&&Page==1&&app.DeskEvent("busy","")=="";
  }
  void AcceptTarget(TargetPicker origin,string version,string path,bool hadGame,string initial,Action select){
   // Accept closes the popup before calling us. The identity and the opening
   // session matter here, not the disposed state of the popup's native handle.
   if(origin!=picker)return;
   picker=null;pickerVersion=null;
   if(!TargetAllowed()||Version!=version||SavePath!=path||app.p.Live!=hadGame||TargetKey!=initial)return;
   SafeRun(()=>{
    select();
    if(initial==TargetKey)return;
    // Let the original selection handlers update the task and its guide.
    // Clear any remaining prediction of the previous target, including special
    // entries whose picker index did not otherwise change. Never resume or send
    // a key to the paused game merely because a menu item was chosen.
#if FOURTH
    app.localPool=null;
    if(app.position!=null||app.matches.Count!=0||app.table.VirtualListSize!=0)app.ResetValues();
#else
    if(app.ready||app.rows.Count!=0||app.table.VirtualListSize!=0||app.nearPage!=null)app.Clear();
    if(app.route.Disabled||app.ForceOrdinary){app.Sync();return;}
#endif
    if(app.p.Live)app.Note("已选择"+CurrentTarget+"。"+(app.p.Held?"游戏仍暂停，确认站位后重新读取当前位置。":"站好位置后重新读取当前位置。"));
    app.Sync();
   });
  }
#endif
  void TargetMenu(){
   if(Page==2){Guide();return;}
   if(Page==0){
    var m=Menu();
#if FOURTH
#if GEN345
    Add(m.Items,"草丛走动",()=>app.PickGrass(true),app.FieldGrass);
    Add(m.Items,"甜甜香气 · 草丛 / 洞穴",()=>app.PickGrass(false),app.choice.SelectedIndex==0&&!app.FieldGrass);
    int first=1;
#else
    int first=0;
#endif
    for(int i=first;i<app.choice.Items.Count;i++){
     int n=i;string name=(i<2?"甜甜香气 · ":"")+app.choice.Items[i].ToString();
     Add(m.Items,name,()=>app.choice.SelectedIndex=n,app.choice.SelectedIndex==i);
    }
#else
    for(int i=0;i<app.method.Items.Count;i++){int n=i;Add(m.Items,i==0?"草丛走动":app.method.Items[i].ToString(),()=>app.method.SelectedIndex=n,n==app.method.SelectedIndex);}
#endif
    Pop(m);return;
   }
   if(picker!=null&&!picker.IsDisposed){picker.Close();return;}
   var entries=new List<TargetPicker.Entry>();
#if FOURTH
   var all=StaticEncounter.For(app.p.Game);
   var catalog=StaticEncounter.GuideFor(app.p.Game);
   for(int i=0;i<all.Length;i++){
    int n=i;var row=all[n];string label=row.Name(false);
    if(all.Count(s=>s.Name(false)==row.Name(false))>1)label+=" · "+row.Place(false);
    entries.Add(new TargetPicker.Entry{
     Title=label,Group=Group4(row),Current=app.special.SelectedIndex==0&&app.choice.SelectedIndex==n,
     Matches=q=>MatchesGuide(row,q),Select=()=>SelectFixed4(n)});
   }
   for(int i=1;i<app.special.Items.Count;i++){
    int n=i;string text=app.special.Items[i].ToString();
    var row=n==1?catalog.FirstOrDefault(a=>a.Mode==Kind.Delivery):n>=3?catalog.FirstOrDefault(a=>a.Mode==Kind.Roamer&&a.Species==ReleaseList.For(app.p.Game)[n-3]):null;
    entries.Add(new TargetPicker.Entry{Title=row==null?text:row.Name(false),Group=n==1?"神秘礼物":"游走",
     Current=app.special.SelectedIndex==n,Matches=q=>text.Contains(q)||(row!=null&&MatchesGuide(row,q)),Select=()=>app.special.SelectedIndex=n});
   }
#else
   foreach(var option in Route.ForVersion(app.Code).OrderBy(r=>r.Starter?r.Species:10000)){
    var row=option;
    entries.Add(new TargetPicker.Entry{Title=row.ToString(),Group=row.Group,Current=app.route.Key==row.Key,
     Matches=q=>row.Search(q)||row.ToString().Contains(q),Select=()=>app.SelectFixed(row)});
   }
#endif
   var area=RectangleToScreen(R(53,246,316,40));
   #if GEN345
   if(!TargetAllowed())return;
   string version=Version,save=SavePath,target=TargetKey;bool live=app.p.Live;
   TargetPicker current=null;
   current=new TargetPicker(entries,area,action=>AcceptTarget(current,version,save,live,target,action));
   picker=current;pickerVersion=version;
#else
   picker=new TargetPicker(entries,area,action=>{if(!app.busy&&Page==1&&Visible)SafeRun(action);});
#endif
   picker.Show(app);
  }
 }
}
