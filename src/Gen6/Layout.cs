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

[assembly:System.Reflection.AssemblyVersion("1.0.15.5")]
[assembly:System.Reflection.AssemblyFileVersion("1.0.15.5")]
[assembly:System.Reflection.AssemblyProduct("Shiny Pilot")]
partial class Pilot {
 const string Example=@"LocalData\ShinyPilot-Gen6-Lab\ASbag.main";
 const string Every="全部定点";
 readonly Panel ds=new Panel{BackColor=Skin.C(0x121d30)};
 PictureBox screen;
 bool highResolution=true;
 bool syncing;
 readonly ToolTip tips=new ToolTip{AutoPopDelay=12000,InitialDelay=450,ReshowDelay=150};

 bool layoutReady,arranging,controllerOpen;
 volatile int padBits;
 readonly List<Button> padButtons=new List<Button>();
 Panel header,topLine,rail,stage,pad,heading,footLine;
 PictureBox ball;
 Label title,stageTitle,profile,detail,resultsTitle,dot,message,rangeLabel;
 readonly Font deskTitle=Skin.Font(16,true),regularRow=Skin.Font(11),smallRow=Skin.Font(9);
 ProgressBar progress;
 ActionButton open,import,read,start,stop,apply,history,closeGame,controller,exportNow,more,areaButton,seedButton,guide,land,water;
 readonly Button[] nav=new Button[4];
 ActionButton findTarget,assist,exportFolder;
 Picker target,rodChoice,kind,version;
 CheckBox shiny,hatchEgg;
 TextBox range,tid,sid;
 Card right,grid,idTop,idBottom;
  Label idHeader,idHelp,idGuide,idLimit,tidLabel,sidLabel;
 CheckBox anyTid,anySid;
#if SIX_DESK
 PredictionTable table;
#else
 Results table;
#endif
 static readonly string[] pages={"野生刷闪","定点刷闪","孵蛋刷闪","表里 ID"};

 void Safe(Action a){try{a();}catch(Exception ex){Status(ex.Message);Warn(this,ex.Message);}}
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

 internal static Size InitialClient(Size work){
  // Reserve title bar and borders, but avoid switching to compact mode
  // just because the shell takes a few extra pixels on a laptop.
  return new Size(Math.Min(1660,work.Width-(work.Width>=1016&&work.Width<1040?16:40)),
                  Math.Min(1146,work.Height-48));
 }

 IEnumerable<int> BuildLayoutSteps(){
  Text="Shiny Pilot Gen6 · 中文版 0.9.47";
 AutoScaleMode=AutoScaleMode.None;Font=Skin.Font(11);BackColor=Skin.Page;DoubleBuffered=true;
  Skin.Blue=Skin.C(0x4662b5);
  var work=Screen.PrimaryScreen.WorkingArea;
  StartPosition=FormStartPosition.Manual;
  ClientSize=InitialClient(work.Size);
  MinimumSize=SizeFromClientSize(new Size(Math.Min(SmallClient.Width,ClientSize.Width),Math.Min(SmallClient.Height,ClientSize.Height)));
  Location=new Point(work.Left+(work.Width-Width)/2,work.Top+9);
  SuspendLayout();
  header=Box(this,Color.White);topLine=Box(this,Skin.Line);
  ball=new PictureBox{SizeMode=PictureBoxSizeMode.CenterImage};
  using(var s=DB.Open("ball.png"))using(var img=Image.FromStream(s))ball.Image=new Bitmap(img);
  header.Controls.Add(ball);title=LabelOn(header,19,true);
  version=List(header,12,33);version.DropDownWidth=222;tips.SetToolTip(version,BundledGames.Enabled?"已内置 X、Y、阿尔法蓝宝石、欧米伽红宝石。导入存档自动匹配版本。":rom);

  Fill(version,DB.Titles.Concat(new[]{"选择游戏文件…"}),v);
  version.SelectedIndexChanged+=(s,e)=>{
    if(building)return;
    if(version.SelectedIndex==DB.Titles.Length){version.SelectedIndex=v;Safe(PickRom);return;}
    if(version.SelectedIndex==v||version.SelectedIndex<0)return;
    if(save!=null&&save.Player.V!=version.SelectedIndex){save=null;profile.Text="";}
    v=version.SelectedIndex;rom=null;Change(page,null);
  };
  import=Btn(header,"⤒",PickSave);open=Btn(header,"🎮",()=>{if(page!=3)PickRom();else if(DirectTid&&HasName)BeginId();else NewGame();});
  exportNow=Btn(header,"",SaveAndExport,true);exportNow.Text="一键导出";exportNow.Name="exportNow";
  exportFolder=Btn(header,"",OpenExports);exportFolder.Text="导出目录";exportFolder.Name="exportFolder";
  reloadSave=Btn(header,"",ReloadSave);reloadSave.Text="重新读档";reloadSave.Name="reloadSave";
  tips.SetToolTip(reloadSave,"重启并读取本局最近一次游戏内存档。保留任务和筛选条件，未保存的进度会丢失。");
  tips.SetToolTip(exportFolder,"打开存放已导出存档的文件夹。"+ExportDirectory);
  yield return 1;
  rail=Box(this,Skin.Navy);
  for(int i=0;i<4;i++){int n=i;var b=Btn(rail,"",()=>{if(n!=page)Change(n,null);});nav[i]=b;b.Tab=true;}
  history=Btn(rail,"",()=>Tools(1));history.Text="历史记录";
  BuildKeyGuide();keyButton.Parent=rail;
  stage=Box(this,Skin.C(0x121d30));ds.Font=Skin.Font(10);stage.Controls.Add(ds);
  screen=new GameScreen{BackColor=ds.BackColor};ds.Controls.Add(screen);
  ds.Resize+=(s,e)=>{
    int unit=Math.Min(ds.Width/5,ds.Height/6);
    screen.SetBounds((ds.Width-unit*5)/2,(ds.Height-unit*6)/2,unit*5,unit*6);
  };
  stageTitle=LabelOn(stage,10,true);stageTitle.ForeColor=Color.White;
  yield return 2;
  pad=Box(stage,Skin.C(0x1c2d46));
  for(int i=0;i<12;i++){
   int k=new[]{4,5,6,7,8,0,9,1,10,11,3,2}[i];
   var b=Btn(pad,"",()=>{});b.Text=i<4?new[]{"↑","↓","←","→"}[i]:GameKeys.Buttons[i];
   b.Font=Skin.Font(9,true);b.BackColor=Skin.Head;
   b.MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Left){if(opened&&!busy&&!paused)padBits=1<<k;}};
   b.MouseCaptureChanged+=(s,e)=>{if(!b.Capture)padBits&=~(1<<k);};
   b.MouseUp+=(s,e)=>{padBits&=~(1<<k);FocusGame();};padButtons.Add(b);
  }
  controller=Btn(stage,"",()=>{controllerOpen=!controllerOpen;Arrange();FocusGame();});
  controller.BackColor=Skin.Head;controller.Font=Skin.Font(10,true);
  closeGame=Btn(stage,"",CloseGame);closeGame.Text="关闭游戏";closeGame.Font=Skin.Font(10,true);
  yield return 3;
  profile=LabelOn(header,10,true);profile.ForeColor=Skin.Navy;profile.Cursor=Cursors.Hand;profile.Click+=(s,e)=>Safe(OpenIdOutput);
  detail=LabelOn(this,10);detail.TextAlign=ContentAlignment.TopLeft;detail.Click+=(s,e)=>Safe(Details);
  target=List(this);target.DropDownWidth=264;
  findTarget=Btn(this,"",FindTarget);findTarget.Text="查找定点";findTarget.BackColor=Skin.Head;findTarget.Font=Skin.Font(10,true);findTarget.ForeColor=Skin.Blue;tips.SetToolTip(findTarget,"搜索本版全部定点  Ctrl+F");

  kind=List(this,10);
 target.FormattingEnabled=kind.FormattingEnabled=true;

   target.Format+=(s,e)=>{
     var r=e.ListItem as Route;if(r==null)return;
     e.Value=r.Task==2?(r.Number==0?"根据双亲判断子代":r.Title):r.Title+(r.Bin?"  "+r.Level+" 级":"")+"    ·    "+r.Place.Replace("(丰缘)","")+ReviewTag(r);
   };
   kind.SelectedIndexChanged+=(s,e)=>{if(!building)FillTargets(null);};
   target.SelectedIndexChanged+=(s,e)=>{if(!building&&target.SelectedItem!=null)SelectRoute((Route)target.SelectedItem);};

  target.DropDownWidth=482;
  land=Btn(this,"🌸",()=>WildMenu(false));water=Btn(this,"wave",()=>WildMenu(true));
  land.Font=water.Font=Skin.Font(11);
  yield return 4;BuildScentArea();BuildWatch();
  rodChoice=List(this,10);rodChoice.DropDownWidth=182;
  rodChoice.SelectionChangeCommitted+=(s,e)=>{if(rodChoice.SelectedIndex>0&&SiteReview.Areas(v,GuideLanguage,rodChoice.Text).Length>0)ChooseKind(rodChoice.Text);else PaintMethod();};
  rangeLabel=LabelOn(this);rangeLabel.Text="最大推进";range=Entry(this,"300000");
  shiny=new CheckBox{Checked=true,Font=Skin.Font(11),ForeColor=Skin.Ink,Text=" 仅闪光"};Controls.Add(shiny);
  hatchEgg=new CheckBox{Checked=false,Font=Skin.Font(10),ForeColor=Skin.Ink,Text="领到后自动孵化",Visible=false};Controls.Add(hatchEgg);
  tips.SetToolTip(hatchEgg,"勾选后在寄放屋前往返走步。取消勾选会在核对目标蛋后停下。");

  shiny.CheckedChanged+=(s,e)=>{
    if(syncing||selected==null)return;
    if(selected.Locked){if(shiny.Checked){shiny.Checked=false;Status(selected.Reason);Warn(this,selected.Reason);}return;}
    if(LocatedScent&&!busy&&!dirty){filter.OnlyShiny=shiny.Checked;RefreshRows();return;}
    Changed();
  };
  range.TextChanged+=(s,e)=>Changed();
  yield return 5;
  read=Btn(this,"◎",ReadHere,true);apply=Btn(this,"🔍",()=>{if(ActionsOpen){ReadCriteria();RefreshRows();}});apply.Text="重新筛选";
  start=Btn(this,"▶",()=>{if(!ActionsOpen)return;if(CanBeginId)BeginId();else if(page==3&&v>=2&&ready&&Current!=null&&Current.Wait>0)LookupSelected();else Execute();},true);start.Text="开始刷取";
  useMeasured=Btn(this,"",()=>{if(hunt!=null&&hunt.Calibrating){hunt.UseMeasured=true;useMeasured.Enabled=false;Status("正在安全结束当前校准…");}});useMeasured.Text="用已测种类";useMeasured.Visible=false;
  stop=Btn(this,"■",()=>{if(busy)Cancel();else Toggle();});
  guide=Btn(this,"",()=>ShowGuide(this,GuideRoute,false,trainerGender.SelectedIndex,appearance,GuideLanguage));guide.Text="查看站位图";guide.ForeColor=Skin.C(0x1764e8);
  more=Btn(this,"",Settings);more.Text="筛选条件";
  areaButton=Btn(this,"",()=>Tools(0));
  seedButton=Btn(this,"",()=>{if(page==3&&(save!=null||verifiedID.HasValue))NewIDWindow();else Log("已选目标",Current,"");});seedButton.Text="记录目标帧";
  foreach(var b in new[]{areaButton,more,guide,seedButton,exportNow,exportFolder,reloadSave,apply})b.Font=Skin.Font(10,true);
  footLine=Box(this,Skin.Line);dot=LabelOn(this,12);dot.Text="●";dot.ForeColor=Skin.Green;
  message=LabelOn(this);
  assist=Btn(this,"",Assist);assist.Font=Skin.Font(10,true);assist.Text="连锁助手";
  progress=new ProgressBar{Maximum=1000,Style=ProgressBarStyle.Continuous};Controls.Add(progress);
  yield return 6;BuildResults();yield return 7;BuildId();yield return 8;InitCompact();InitFlow();yield return 9;

  guide.Name="guide";compactTools.Name="tools";
  tips.SetToolTip(ds,"点击游戏画面后用键盘操作，鼠标可触控下屏。");
  tips.SetToolTip(range,"相对读取点的推进数。丰缘表里 ID 按重输次数，卡洛斯按乱数推进数。");
#if GEN3456
  BuildSuite();
#endif
  layoutReady=true;ActiveControl=nav[0];
  Shown+=(s,e)=>Arrange();
  ResumeLayout(true);
  FormClosed+=(s,e)=>{tips.Dispose();ball.Image.Dispose();regularRow.Dispose();smallRow.Dispose();deskTitle.Dispose();};
 }
 void BuildId(){
  idTop=Frame(this);idBottom=Frame(this);idHeader=LabelOn(idTop,13,true);idHeader.Text="目标 ID";
  tidLabel=LabelOn(idTop,11,true);tidLabel.Text="表 ID (TID)";sidLabel=LabelOn(idTop,11,true);sidLabel.Text="里 ID (SID)";
  tid=Entry(idTop,"");sid=Entry(idTop,"");
  anyTid=new CheckBox{Text="不限",Font=Skin.Font(10)};idTop.Controls.Add(anyTid);
  anySid=new CheckBox{Text="不限",Font=Skin.Font(10)};idTop.Controls.Add(anySid);
  anyTid.CheckedChanged+=(s,e)=>tid.Enabled=!anyTid.Checked;anySid.CheckedChanged+=(s,e)=>sid.Enabled=!anySid.Checked;
  tips.SetToolTip(tid,"留空时不限制表 ID，勾选「不限」可暂时忽略已填数字。");
  tips.SetToolTip(sid,"留空时不限制里 ID，勾选「不限」可暂时忽略已填数字。");
  EventHandler checkId=(s,e)=>{if(syncing||building)return;Changed();NameChanged();};
  tid.TextChanged+=checkId;sid.TextChanged+=checkId;anyTid.CheckedChanged+=checkId;anySid.CheckedChanged+=checkId;
  idHelp=LabelOn(idBottom,13,true);idHelp.Text="主角取名";
  idGuide=LabelOn(idBottom,10,true);idGuide.Text="刷取说明";idGuide.ForeColor=Skin.Blue;idGuide.Cursor=Cursors.Hand;idGuide.Click+=(s,e)=>ShowGuide(this,selected,false,trainerGender.SelectedIndex,appearance,GuideLanguage);
  BuildNameInput();
  idLimit=LabelOn(idBottom,10,true);idLimit.Text="最大重选次数";
 }

 void FocusGame(){
   if(!opened||paused||busy)return;
   ActiveControl=null;gameFocus=true;
   if(game!=null&&game.PilotWindow!=null){
      var owner=TopLevelControl as Form??this;
      docking.Show(owner,game.PilotWindow);
   }
 }
 void CloseGame(){
   if(busy||!launched)return;
    if(!ConfirmGameClose())return;
#if GEN3456
   SwitchGeneration(6,null,true);
#else
   FormClosing-=ClosingApp;exit=true;ReleaseKeys();if(worker!=null)worker.Join(5000);
   Process.Start(Application.ExecutablePath);Close();
#endif
 }
 void UseSample(){
   if(launched||!File.Exists(Example))return;
   version.SelectedIndex=2;Change(1,Route.All.First(r=>r.V==2&&r.Live&&r.Number==258));
   Import(Example);
 }
 void CompactMenu(){
   var menu=new ContextMenuStrip{Font=Font};
   Action<string,Action> add=(name,click)=>menu.Items.Add(name,null,(s,e)=>Safe(click));
   if(!launched&&File.Exists(Example)){
       var sample=Route.All.First(r=>r.V==2&&r.Live&&r.Number==258);
       string why=SiteReview.Catalogue(sample,2);
       var entry=menu.Items.Add("101 号道路样例 · 水跃鱼"+(why==""?"":" · "+why),null,(s,e)=>Safe(UseSample));
       entry.Enabled=why=="";
    }
   if(!launched){
      var hd=new ToolStripMenuItem("高清双屏（2 倍渲染）"){Checked=highResolution};
      hd.Click+=(s,e)=>{highResolution=!highResolution;Status(highResolution?"下次启动使用 2 倍分辨率。":"下次启动使用原生分辨率。");};
      menu.Items.Add(hd);
   }
#if GEN3456
   if(!launched)add("选择游戏文件…",PickRom);
#endif
   add("全部站位与宝可梦",()=>Tools(0));
   if(page==3&&(!opened||save==null&&!verifiedID.HasValue))add("筛选条件 · TSV",Settings);
   if(CanBeginId&&opened&&!HasName)add("读取手动取名结果",ReadHere);
   if(page==3&&opened)add("另开独立新游戏",NewIDWindow);
   if(!DirectTid&&page==3&&v>=2&&ready&&!busy&&Current!=null&&Current.Wait>0&&!dirty)add("本局用 a 推进",Execute);
   if(!DirectTid&&page==3&&ready&&HasIdRequest&&HasName)add("仅按填写条件反查",LookupCriteria);
   if(compact){add("历史记录",()=>Tools(1));add("键位对照",()=>{showOnTool=!showOnTool;PlaceKeyGuide();});}
   if(!DirectTid&&Current!=null&&ActionsOpen&&MatchingRead){add("查看目标详情",Details);add("记录目标帧",()=>Log("已选目标",Current,""));}
   if(opened){add(paused?"恢复手动":"暂停游戏",Toggle);add("推进一帧",Single);}
   if(opened){
      add("一键导出",SaveAndExport);
      add("另存上次存档…",SaveLastAs);
   }
   if(idOutput!=null)add("定位导出的存档",OpenIdOutput);
   add("打开导出目录",OpenExports);
   add("存档信息",Info);add("工作目录",()=>Tools(3));
   ShowMenu(menu,compactTools);
 }
 void ShowMenu(ContextMenuStrip m,Control c){
#if SIX_DESK
    if(workspace!=null){workspace.ShowDeskMenu(m);return;}
#endif
    m.Closed+=(s,e)=>BeginInvoke(new Action(()=>m.Dispose()));m.Show(c,new Point(0,c.Height));}
}
