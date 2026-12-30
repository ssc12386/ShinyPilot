using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

partial class Window:Form {
 public Pilot p=new Pilot();
 public Hunt h;
 string rom="",save="";
 bool busy,ready,boost;
 int page;
 int mask;
 readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer{Interval=22};
 readonly DSView ds=new DSView();
 readonly ToolTip tips=new ToolTip{AutoPopDelay=12000,InitialDelay=450,ReshowDelay=150};
 readonly bool hiddenEmulator;
 bool layoutReady,arranging,filling,controllerOpen=true,error;
 int padBits;
#if !GEN345
 readonly List<Button> padButtons=new List<Button>();
#endif
 Panel header,topLine,rail,stage,pad,heading,footLine;
 PictureBox ball;
 Label title,stageTitle,trainerInfo,detail,resultsTitle,dot,status,rangeLabel;
 readonly Font deskTitle=Skin.Font(16,true),regularRow=Skin.Font(11),smallRow=Skin.Font(9);
 ProgressBar progress;
 ActionButton open,import,read,start,stop,apply,history,closeGame,controller,exportNow,more,areaButton,seedButton,guide,land,water;
 readonly Button[] tabs=new Button[4];
 Picker method,rodChoice,special,game;
 CheckBox shiny;
 TextBox range,tid,sid;
 Card right,grid,idTop,idBottom;
 Label idHeader,idHelp,idGuide,idStep,idLimit,tidLabel,sidLabel;
 CheckBox anyTid,anySid;
 ListView table;
 int sort=-1;
 bool descending;
 List<Target> rows=new List<Target>(),actuals=new List<Target>();
 string script;
 Route route;
 string message="就绪";
#if GEN345
 readonly string record=Path.Combine(Environment.GetEnvironmentVariable("SHINYPILOT_QA_ROOT")??Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ShinyPilot5","history.txt");
#else
 readonly string record=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ShinyPilot5","history.txt");
#endif
 static readonly string[] titles={"野生刷闪","定点刷闪","孵蛋刷闪","表里 ID"};
 static readonly string[] codes={"IRBJ","IRAJ","IREJ","IRDJ","IRBO","IRAO","IREO","IRDO"};
 string Code="IRDJ",saveInfo="",resultNote="";
 readonly Dictionary<string,string> library=new Dictionary<string,string>();
 void Safe(Action a){try{a();}catch(Exception ex){Note(ex.Message,true);if(!hiddenEmulator)MessageBox.Show(this,ex.Message,"操作提示",MessageBoxButtons.OK,MessageBoxIcon.Information);}}
 Panel Box(Control c,Color color){var x=new Panel{BackColor=color};c.Controls.Add(x);return x;}
 Card Frame(Control c){var a=new Card();c.Controls.Add(a);return a;}
 Label LabelOn(Control c,float sz=11,bool bold=false){
  var a=new CaptionLabel{Font=Skin.Font(sz,bold),ForeColor=Skin.Ink,BackColor=Color.Transparent,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,UseMnemonic=false};
  if(c!=null)c.Controls.Add(a);return a;
 }
 ActionButton Btn(Control c,string icon,Action f,bool main=false){
  var b=new ActionButton{Symbol=icon,Font=Skin.Font(11,true),Primary=main,BackColor=main?Skin.Blue:Color.White,ForeColor=main?Color.White:Skin.Ink};
  b.Click+=(s,e)=>Safe(f);
  if(c!=null)c.Controls.Add(b);return b;
 }
 Picker List(Control c,int size=11,int h=32){
  var l=new Picker{Font=Skin.Font(size),ItemHeight=h-6,Width=200};
  if(c!=null)c.Controls.Add(l);return l;
 }
 static void Fill(ComboBox c,IEnumerable<string> items,int index=0){
  c.BeginUpdate();
  try{c.Items.Clear();c.Items.AddRange(items.ToArray());c.SelectedIndex=index>=0&&index<c.Items.Count?index:0;}finally{c.EndUpdate();}
 }
 TextBox Entry(Control c,string t){
  var b=new TextBox{Text=t,BorderStyle=BorderStyle.FixedSingle,Font=new Font("Consolas",11),AutoSize=false,ForeColor=Skin.Ink};
  c.Controls.Add(b);return b;
 }

 public Window():this(false){}
 internal static Size InitialClient(Size work){
  // Reserve title bar and borders, but avoid switching to compact mode
  // just because the shell takes a few extra pixels on a laptop.
  return new Size(Math.Min(1240,work.Width-(work.Width>=1016&&work.Width<1040?16:40)),
                  Math.Min(820,work.Height-48));
 }
 System.Collections.Generic.IEnumerable<int> BuildDesktop(){
  Text="Shiny Pilot Gen5 · 中文版 "+Release.Name;
  AutoScaleMode=AutoScaleMode.None;Font=Skin.Font(11);BackColor=Skin.Page;DoubleBuffered=true;
  Skin.Blue=Skin.C(0x4662b5);
  var screen=Screen.PrimaryScreen.WorkingArea;
  StartPosition=FormStartPosition.Manual;
  ClientSize=InitialClient(screen.Size);
  MinimumSize=SizeFromClientSize(new Size(Math.Min(SmallClient.Width,ClientSize.Width),Math.Min(SmallClient.Height,ClientSize.Height)));
  Location=new Point(screen.Left+(screen.Width-Width)/2,screen.Top+9);
  SuspendLayout();
  LoadSettings();yield return 1;
  header=Box(this,Color.White);topLine=Box(this,Skin.Line);
  ball=new PictureBox{SizeMode=PictureBoxSizeMode.CenterImage};
  using(var s=new MemoryStream(Pilot.Resource("ball.png")))using(var img=Image.FromStream(s))ball.Image=new Bitmap(img);
  header.Controls.Add(ball);title=LabelOn(header,19,true);
  game=List(header,12,33);game.DropDownWidth=222;tips.SetToolTip(game,rom);
  Fill(game,codes.Select(Pilot.VersionName).Concat(new[]{"选择游戏文件…"}),Array.IndexOf(codes,Code));
  game.SelectionChangeCommitted+=(s,e)=>Safe(ChangeGame);
  import=Btn(header,"⤒",ChooseSave);open=Btn(header,"🎮",OpenGame);open.Text="打开游戏";
  exportNow=Btn(header,"",Export);exportNow.Text="一键导出";
  rail=Box(this,Skin.Navy);
  for(int i=0;i<4;i++){int n=i;var b=Btn(rail,"",()=>Switch(n));tabs[i]=b;b.Tab=true;}
  history=Btn(rail,"",History);history.Text="历史记录";
  BuildKeyGuide();keyButton.Parent=rail;yield return 2;boostHint.Visible=false;
  stage=Box(this,Skin.C(0x121d30));ds.Font=Skin.Font(10);stage.Controls.Add(ds);
  stageTitle=LabelOn(stage,10,true);stageTitle.ForeColor=Color.White;
  pad=Box(stage,Skin.C(0x1c2d46));
#if GEN345
  CreateDsPad();
#else
  for(int i=0;i<12;i++){
   int k=i;
   var b=Btn(pad,"",()=>{});b.Text=i<4?new[]{"↑","↓","←","→"}[i]:GameKeys.Buttons[i];
   b.Name="pad"+GameKeys.Buttons[i];b.AccessibleName=GameKeys.Buttons[i];
   b.Font=Skin.Font(9,true);b.BackColor=Skin.Head;
   b.MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Left&&!busy&&!p.Held){padBits|=1<<k;Tick();}};
   b.MouseCaptureChanged+=(s,e)=>{if(!b.Capture)ReleaseButton(k);};
   b.MouseUp+=(s,e)=>{ReleaseButton(k);ds.Focus();};padButtons.Add(b);
  }
#endif
  controller=Btn(stage,"",()=>{controllerOpen=!controllerOpen;padBits=0;Arrange();ds.Focus();});
  controller.BackColor=Skin.Head;controller.Font=Skin.Font(10,true);
  closeGame=Btn(stage,"",CloseGame);closeGame.Text="关闭游戏";closeGame.Font=Skin.Font(10,true);
  yield return 3;trainerInfo=LabelOn(header,10,true);trainerInfo.ForeColor=Skin.Navy;
  detail=LabelOn(this,10);detail.TextAlign=ContentAlignment.TopLeft;detail.Click+=(s,e)=>Safe(Details);
  method=List(this);method.DropDownWidth=264;
  findTarget=Btn(this,"",FindTarget);findTarget.Text="查找定点";findTarget.BackColor=Skin.Head;findTarget.Font=Skin.Font(10,true);findTarget.ForeColor=Skin.Blue;tips.SetToolTip(findTarget,"搜索本版全部定点  Ctrl+F");
  method.SelectedIndexChanged+=(s,e)=>{if(!filling&&method.SelectedItem!=null)SetRoute((Route)method.SelectedItem);};
  special=List(this,10);
  special.SelectedIndexChanged+=(s,e)=>{if(!filling&&page==1)FillMethods();};
  land=Btn(this,"🌸",()=>WildMenu());water=Btn(this,"wave",()=>method.SelectedIndex=2);
  land.Font=water.Font=Skin.Font(11);
#if GEN345
  scentButton=Btn(this,"🌸",()=>method.SelectedIndex=3);
  scentButton.Text="甜甜香气";scentButton.Soft=true;scentButton.Font=Skin.Font(11);
  scentButton.Name="sweetScent";scentButton.Visible=false;
  tips.SetToolTip(scentButton,"使用队首的甜甜香气，不需要来回走动。");
#endif
  rodChoice=List(this,10);Fill(rodChoice,new[]{"钓鱼","普通钓鱼","水面波纹 · 钓鱼"});rodChoice.DropDownWidth=182;
  rodChoice.SelectionChangeCommitted+=(s,e)=>{method.SelectedIndex=rodChoice.SelectedIndex==2?11:4;PaintMethod();};
  yield return 4;rangeLabel=LabelOn(this);rangeLabel.Text="最大推进";range=Entry(this,"300000");
  range.KeyDown+=(s,e)=>{if(ready&&!busy&&e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Safe(Refilter);}};
  shiny=new CheckBox{Checked=true,Font=Skin.Font(11),ForeColor=Skin.Ink,Text=" 仅闪光"};Controls.Add(shiny);
  shiny.CheckedChanged+=(s,e)=>{if(!filling){criteria.Flash=shiny.Checked?1:0;shiny.Text=" 仅闪光";if(HasWild&&!busy)Safe(Refilter);}};
  read=Btn(this,"◎",ReadPlace,true);apply=Btn(this,"",FilterWithSeed,true);apply.Text="重新筛选";apply.Name="refilter";
  tips.SetToolTip(apply,"使用当前读取点，按新条件筛选。不会移动角色或再次试跑。");
  start=Btn(this,"▶",Execute,true);start.Text="开始刷取";
  stop=Btn(this,"■",()=>{if(busy)Stop();else Resume();});
  guide=Btn(this,"",ShowGuide);guide.Text="查看站位图";guide.ForeColor=Skin.C(0x1764e8);
  more=Btn(this,"",MoreFilters);more.Text="筛选条件";
  areaButton=Btn(this,"",AreaInfo);
  seedButton=Btn(this,"",()=>{if(SeedWild)FindWildNear();else if(CheckWild)VerifyWild();else if(CanContinueWild)ContinueWild();else if(CanForecast)ForecastSelection();else if(CanFindNear)FindNear();else Restart();});seedButton.Text="重新启动";
  foreach(var b in new[]{areaButton,more,guide,seedButton,exportNow,apply})b.Font=Skin.Font(10,true);
  footLine=Box(this,Skin.Line);dot=LabelOn(this,12);dot.Text="●";dot.ForeColor=Skin.Green;
  status=LabelOn(this);status.Text=message;
  progress=new ProgressBar{Maximum=1000,Style=ProgressBarStyle.Continuous};Controls.Add(progress);
  yield return 5;BuildResults();yield return 6;BuildWild();BuildId();yield return 7;InitCompact();InitFlow();yield return 8;
  tips.SetToolTip(land,"草丛、洞穴、甜甜香气、深色草丛和特殊现象");
  tips.SetToolTip(water,"读取时自动判断普通冲浪或相邻波纹");tips.SetToolTip(more,"闪光类型、种类、形态、个体值、性格及推进范围");
  tips.SetToolTip(exportNow,"回到能自由走动的地图，选好位置后会自动在游戏内保存，核对成功后导出新的 .sav 文件。");
  tips.SetToolTip(ds,"点击后用键盘或手柄操作，按住空格加速，下屏可触控。");
  tips.SetToolTip(range,"从读取点开始的 PID 乱数推进次数，不等于模拟器帧数。");
#if !GEN345
  layoutReady=true;
#endif
  Switch(0);ActiveControl=tabs[0];
  // Child.Visible also reflects the form's visibility during construction.
  // Lay out the route hint once the first window is actually visible.
  Shown+=(s,e)=>Sync();
  yield return 9;InitWorkspace();yield return 10;
  SaveDrop.Attach(this,path=>Safe(()=>DropSave(path)));
#if GEN345
  // Apply the restored task and starter once, after the shared workspace
  // has finished selecting the initial generation, version and route.
  layoutReady=true;Sync();
#endif
  Resize+=(s,e)=>{Arrange();Invalidate(true);};
  ResumeLayout(true);timer.Tick+=(s,e)=>Tick();Shown+=(s,e)=>timer.Start();
  Deactivate+=(s,e)=>{padBits=mask=0;boost=false;};
  ds.LostFocus+=(s,e)=>{mask=0;};
  ds.GotFocus+=(s,e)=>UpdateStage();
  FormClosing+=(s,e)=>{
   if(busy){
    e.Cancel=true;
    if(canStop){closeAfterStop=true;Stop();}
    return;
   }
   if(p.Live&&!ConfirmClose(true)){e.Cancel=true;return;}
   if(p.Live){
    // Closing the owned emulator may require an exit timeout. Keep
    // pumping the window and do not ask for confirmation twice.
    e.Cancel=true;closing=true;closeAfterStop=true;
    Work(p.Responsive?"正在关闭游戏":"正在关闭未响应的游戏",p.Dispose,()=>{});
    return;
   }
   timer.Stop();SaveSettings();p.Dispose();
  };
  FormClosed+=(s,e)=>{timer.Dispose();tips.Dispose();
    // Release the picker handles before the parent window is destroyed.
    game.Dispose();method.Dispose();special.Dispose();rodChoice.Dispose();wildChoice.Dispose();
    ball.Image.Dispose();regularRow.Dispose();smallRow.Dispose();deskTitle.Dispose();smallHeader.Dispose();largeHeader.Dispose();};
 }
 void BuildId(){
  idTop=Frame(this);idBottom=Frame(this);idHeader=LabelOn(idTop,13,true);idHeader.Text="目标 ID";
  tidLabel=LabelOn(idTop,11,true);tidLabel.Text="表 ID (TID)";sidLabel=LabelOn(idTop,11,true);sidLabel.Text="里 ID (SID)";
  tid=Entry(idTop,"");sid=Entry(idTop,"");
  anyTid=new CheckBox{Text="不限",Font=Skin.Font(10),Checked=true};idTop.Controls.Add(anyTid);
  anySid=new CheckBox{Text="不限",Font=Skin.Font(10),Checked=true};idTop.Controls.Add(anySid);
  anyTid.CheckedChanged+=(s,e)=>tid.Enabled=!anyTid.Checked;anySid.CheckedChanged+=(s,e)=>sid.Enabled=!anySid.Checked;
  tid.Enabled=sid.Enabled=false;
  idHelp=LabelOn(idBottom,13,true);idHelp.Text="主角取名";
  idGuide=LabelOn(idBottom,10,true);idGuide.Text="查看停手位置与说明";idGuide.ForeColor=Skin.Blue;idGuide.Cursor=Cursors.Hand;idGuide.Click+=(s,e)=>Safe(ShowGuide);
  idStep=LabelOn(idBottom,10);idStep.TextAlign=ContentAlignment.TopLeft;
  idStep.Text="输入主角名字，第一次询问是否确定时停在「是」，不要确认。";
  idLimit=LabelOn(idBottom,10,true);idLimit.Text="最大重选次数";
 }
 void Switch(int index){
  if(busy)return;
  if(route!=null&&page==index){Sync();return;}
  if(p.Held){Note("请先恢复手动操作，再切换任务。",true);return;}
  if(page==3&&index!=3){range.Text=criteria.To.ToString();}
  if(page!=3&&index==3){int max;if(int.TryParse(range.Text,out max)&&max>=0&&max<=3000000)criteria.To=max;range.Text="300000";}
  page=index;expanded=false;
  filling=true;special.SelectedIndex=-1;filling=false;
  FillMethods();
 }
 void FillMethods(){
  filling=true;
  var items=page==1?Route.ForVersion(Code):Route.List(page);
  if(page==1){
   string current=special.SelectedItem as string;
   var groups=items.Select(i=>i.Group).Distinct().OrderBy(i=>i=="剧情说明"?1:0).ToArray();
   Fill(special,groups,Array.IndexOf(groups,current));
   items=items.Where(i=>i.Group==(string)special.SelectedItem).ToArray();
  }
  method.DropDownWidth=page==1?498:264;
  method.Items.Clear();method.Items.AddRange(items.ToArray());method.SelectedIndex=0;filling=false;
  SetRoute((Route)method.SelectedItem);
 }
 void SetRoute(Route r){
#if GEN345
  if(route!=null&&(route.Name!=r.Name||route.Key!=r.Key)&&!busy)ClearTaskFilters();
#endif
  resultNote="";route=r;script=r.InputFor(Code);Clear();PaintMethod();SyncTarget();
  Note(route.Disabled?route.Guide:ForceOrdinary?(route.Fixed?"固定个体，只能核验。":"锁闪，临时包含普通个体。切换目标后恢复。"):p.Held?"已更换方式，请重新读取或恢复手动操作。":p.Live?"请按提示站好位置。":"就绪");Sync();
 }
#if GEN345
 ActionButton scentButton;
 bool ScentTab{get{return !compact&&page==0&&right.Width>=580;}}
 void PaintScentTab(){
  if(scentButton==null||page!=0||route==null)return;
  bool selected=method.SelectedIndex==3;
  scentButton.BackColor=selected?Skin.Blue:Skin.Sub;
  scentButton.ForeColor=selected?Color.White:Skin.Ink;
  if(!ScentTab)return;
  land.Symbol="";int idx=method.SelectedIndex;
  if(idx==0||selected||idx==2||idx==4||idx==10||idx==11)land.Text=idx==0?"草丛走动 ▾":"草丛 / 洞穴 ▾";
  if(selected){land.BackColor=Skin.Sub;land.ForeColor=Skin.Ink;}
 }
#endif
 void WildMenu(){
  var menu=new ContextMenuStrip{Font=Font};
  foreach(int i in new[]{0,1,3,5,6,7,8,9}){
   int index=i;var a=new ToolStripMenuItem(method.Items[index].ToString()){Checked=method.SelectedIndex==index};
   a.Click+=(s,e)=>method.SelectedIndex=index;menu.Items.Add(a);
  }
  ShowMenu(menu,land);
 }
 void PaintMethod(){
  int i=method.SelectedIndex;
  bool rod=i==4||i==11,surf=i==2||i==10;
  rodChoice.SelectedIndex=i==11?2:i==4?1:0;
  land.Text=rod||surf||i==0?"草丛/洞穴":route.Name.Replace(" · 走动","").Replace(" · ","");
  water.Text="水面";
  land.BackColor=!rod&&!surf?Skin.Blue:Skin.Sub;water.BackColor=surf?Skin.Blue:Skin.Sub;
  land.ForeColor=!rod&&!surf?Color.White:Skin.Ink;water.ForeColor=surf?Color.White:Skin.Ink;
#if GEN345
  PaintScentTab();
#endif
 }
 void Clear(){
#if GEN345
  nearPage=null;
#endif
  moreWild=false;ready=false;expanded=false;actuals.Clear();table.SelectedIndices.Clear();table.VirtualListSize=0;rows.Clear();detail.Text="";
 }
 void Note(string s,bool err=false){
  error=err;message=status.Text=s;status.ForeColor=err?Skin.Error:Skin.Ink;
  dot.ForeColor=err?Skin.Error:Skin.Green;tips.SetToolTip(status,s);
 }
 void UpdateStage(){
  stageTitle.Text=Pilot.VersionName(Code)+(busy?stopRequested?"   ·   正在停止":"   ·   自动操作中":p.Live&&!p.Responsive?"   ·   未响应":p.Held?"   ·   已暂停":p.Live?ds.Focused||controllerOpen?"   ·   手动操作":"   ·   点击画面操作":"   ·   未启动");
 }
 int ticks,previousMask=-1,previousX=-1,previousY=-1;
 void ReleaseButton(int key){
  if((padBits&(1<<key))==0)return;
  padBits&=~(1<<key);Tick();
 }
 readonly Stopwatch padWatch=Stopwatch.StartNew();
 void Tick(){
  if(!closing)ds.UpdateFrame(p.Feed);
  if(!p.Live){if(!busy&&live){live=false;Clear();Note("模拟器已关闭，工作副本保留。",true);Sync();}return;}
#if GEN345
  if(busy||p.Held||!p.Responsive||closing)RefreshSound45(true);
#endif
  if(!busy&&!p.Responsive){
   if(!watchingReply)AwaitRecovery(p);
   return;
  }
  if(!busy&&!p.Held){
#if GEN345
   bool focus=GameHasFocus&&ds.Focused;
#else
   bool focus=Enabled&&ContainsFocus&&ds.Focused;
#endif
   int bits=0;
   if(focus){
    for(int k=0;k<12;k++)if((GetAsyncKeyState((int)GameKeys.Keyboard[k])&0x8000)!=0)bits|=1<<k;
    bits|=ReadPad();if((GetAsyncKeyState((int)Keys.Space)&0x8000)!=0)bits|=4096;
   }else mask=0;
   int input=(focus?mask|bits:0)|padBits|(boost?4096:0);
#if GEN345
   RefreshSound45((input&4096)!=0);
#endif
#if GEN345
   if(dsPad!=null)dsPad.Feedback(input);
#endif
   int x=focus?ds.TouchX:-1,y=focus?ds.TouchY:-1;
   if(input!=previousMask||x!=previousX||y!=previousY||((input!=0||x>=0)&&padWatch.ElapsedMilliseconds>=48)){
    if(p.Pad(input,x,y)){previousMask=input;previousX=x;previousY=y;padWatch.Restart();}
   }
  }
  if(++ticks%7==0){UpdateStage();if(busy)DisplayProgress();}
 }
 protected override bool ProcessCmdKey(ref Message m,Keys keyData){
  if(keyData==(Keys.Control|Keys.F)&&page==1&&!busy){FindTarget();return true;}
  if(keyData==Keys.Escape&&busy){Stop();return true;}
  if(ds.Focused&&(Array.IndexOf(GameKeys.Keyboard,keyData&Keys.KeyCode)>=0||keyData==Keys.Space))return true;
  return base.ProcessCmdKey(ref m,keyData);
 }
 protected override bool ProcessKeyPreview(ref Message m){
  if(ds.Focused&&(m.Msg==256||m.Msg==257)){
   Keys key=(Keys)(int)m.WParam;
   int index=key==Keys.Space?12:Array.IndexOf(GameKeys.Keyboard,key);
   if(index>=0){
    if(m.Msg==256)mask|=1<<index;else mask&=~(1<<index);
    return true;
   }
  }
  return base.ProcessKeyPreview(ref m);
 }
}
