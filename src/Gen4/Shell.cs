using System;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;
using System.Collections.Generic;
using System.IO;

partial class Window {
 bool en,folded,layoutReady;
 readonly int[] choices={0,0};
 string T(string zh,string eng){return en?eng:zh;}
 string Any{get{return T("任意","Any");}}
 readonly ToolTip tips=new ToolTip{AutoPopDelay=12000,InitialDelay=450,ReshowDelay=150};
 Panel header,topLine,divider,footLine,barLine,heading,idProgress;
 Card bar,right,logCard,logBorder,grid,idTop,idBottom,idStatus;
 PictureBox ball;
 Label title,credit,gameLabel,globe,methodTitle,resultsTitle,dot;
 Picker language,region,game;
 ActionButton land,water,refresh,options,logToggle;
 CheckBox anySid;
 Label idHeader,idNote,idStep,idLimit,idStateTitle,idGuide;
 readonly Label[] liveLabels=new Label[6],liveFields=new Label[6];
 string elapsed="",lastId="";
 DateTime began;
 string[] targets{get{return StaticEncounter.For(p.Game).Select(x=>x.Name(en)).ToArray();}}
 StaticEncounter SelectedEncounter {get{return page==1&&(special==null||special.SelectedIndex<=0)&&choice.SelectedIndex>=0?StaticEncounter.For(p.Game)[choice.SelectedIndex]:null;}}
 Panel Box(Control c,Color color){var x=new Panel{BackColor=color};c.Controls.Add(x);return x;}
 Card Frame(Control c){var a=new Card();c.Controls.Add(a);return a;}
 Label LabelOn(Control c,float sz=11,bool bold=false){
  var a=new CaptionLabel{Font=Skin.Font(sz,bold),ForeColor=Skin.Ink,BackColor=Color.Transparent,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,UseMnemonic=false};
  if(c!=null)c.Controls.Add(a);return a;
 }
 void TryAction(Action f){
  try{f();}catch(Exception ex){Note(ex.Message,true);if(!hiddenEmulator)MessageBox.Show(this,ex.Message,"操作提示",MessageBoxButtons.OK,MessageBoxIcon.Information);}
 }
 ActionButton Btn(Control c,string icon,Action f,bool main=false){
  var b=new ActionButton{Symbol=icon,Font=Skin.Font(11,true),Primary=main,BackColor=main?Skin.Blue:Color.White,ForeColor=main?Color.White:Skin.Ink};
  b.Click+=(s,e)=>TryAction(f);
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
 readonly bool hiddenEmulator;
 public Window():this(false){}
 System.Collections.Generic.IEnumerable<int> BuildDesktop(){
  AutoScaleMode=AutoScaleMode.None;Font=Skin.Font(11);BackColor=Skin.Page;DoubleBuffered=true;
  var screen=Screen.PrimaryScreen.WorkingArea;
  StartPosition=FormStartPosition.Manual;
  ClientSize=new Size(Math.Min(1240,screen.Width-40),Math.Min(820,screen.Height-48));
  MinimumSize=SizeFromClientSize(new Size(Math.Min(SmallClient.Width,ClientSize.Width),Math.Min(SmallClient.Height,ClientSize.Height)));
  Location=new Point(screen.Left+(screen.Width-Width)/2,screen.Top+9);
  SuspendLayout();
  BuildHeader();yield return 1;BuildKeyGuide();BuildBody();yield return 2;BuildFilters();yield return 3;BuildResults();yield return 4;BuildId();InitDesk();yield return 5;
#if GEN345
  page=-1;
#endif
  SelectTab(0);yield return 6;InitWorkspace();yield return 7;layoutReady=true;Arrange();Sync();
  Resize+=(s,e)=>{Arrange();Invalidate(true);};
  ResumeLayout(true);
  var timer=new Timer{Interval=400};timer.Tick+=(s,e)=>{if(IsDisposed||Disposing||exporting||closingSession||confirmingClose)return;if(!busy){Sync();AutoBackup();}else{if(page==3)UpdateId();ShowProgress();}};Shown+=(s,e)=>timer.Start();
  FormClosed+=(s,e)=>{
   timer.Stop();timer.Dispose();tips.Dispose();ball.Image.Dispose();smallRow.Dispose();regularRow.Dispose();
   foreach(Control b in new Control[]{pick,self,export,manual,restore,rom,save,ivCount})b.Dispose();
  };
  FormClosing+=WindowClosing;
  SaveDrop.Attach(this,path=>TryAction(()=>DropSave(path)));
 }
 void BuildHeader(){
  header=Box(this,Color.White);topLine=Box(this,Skin.Line);
  ball=new PictureBox{SizeMode=PictureBoxSizeMode.CenterImage};
  using(var s=new MemoryStream(Pilot.Resource("ball.png")))using(var img=Image.FromStream(s))ball.Image=new Bitmap(img);
  header.Controls.Add(ball);title=LabelOn(header,19,true);credit=LabelOn(header,16,true);credit.ForeColor=Skin.C(0x5b6478);
  globe=LabelOn(header);globe.Paint+=(s,e)=>Skin.Symbol(e.Graphics,"🌐",12,13,Skin.Ink);
  language=List(header);Fill(language,new[]{"简体中文"});
  language.SelectedIndexChanged+=(s,e)=>{
   if(!layoutReady||busy||language.SelectedIndex<0)return;
   en=language.SelectedIndex==1;Labels();Arrange();Sync();
  };
  region=List(header,11,33);region.Name="region";region.AccessibleName="游戏地区";
  Fill(region,new[]{"日版","美版"},p.Game.Jp?0:1);
  region.SelectionChangeCommitted+=(s,e)=>{
   if(filling||busy||p.Live||region.SelectedIndex<0)return;
   bool jp=region.SelectedIndex==0;
   if(jp==p.Game.Jp)return;
   // Do not resolve a shared save by changing the region alone.
   var selection=p.Game.InRegion(jp);
   if(choosePair&&imported!=null&&!imported.Accepts(selection))selection=imported.ChoicesFor(jp)[0];
   TryAction(()=>SelectGame(selection,null,false));
   FillGames();
  };
  gameLabel=LabelOn(header,12,true);game=List(header,11,33);
  game.Name="game";game.AccessibleName="游戏版本";game.DropDownWidth=LocalGame.Packaged?132:184;
  game.SelectionChangeCommitted+=(s,e)=>{
   if(filling||busy||p.Live||game.SelectedIndex<0)return;
   bool pair=NeedsVersion;
   var versions=GameChoices;
   int index=game.SelectedIndex-(pair?1:0);
   if(index<0)return;
   if(index==versions.Length&&!LocalGame.Packaged){
    game.SelectedIndex=pair?0:Array.IndexOf(versions,p.Game);
    BeginInvoke(new Action(()=>pick.PerformClick()));return;
   }
   TryAction(()=>{
    SelectGame(versions[index],null,true);
    if(pair)StartGame(null,true);
   });
  };

  for(int t=0;t<4;t++){int n=t;var tab=Btn(this,"",()=>SelectTab(n));tabs[t]=tab;tab.Tab=true;tab.Font=Skin.Font(12,true);tab.BringToFront();}
 }
 void BuildBody(){
  methodTitle=LabelOn(this,11,true);
#if GEN345
  SetupWalk();
  land=Btn(this,"",()=>PickGrass(false));
#else
  land=Btn(this,"🌸",()=>choice.SelectedIndex=0);
#endif
  water=Btn(this,"wave",()=>choice.SelectedIndex=1);land.Font=water.Font=Skin.Font(11);
  rom=LabelOn(null);save=LabelOn(null);
  pick=Btn(null,"",()=>Choose(true));self=Btn(null,"",Probe);
  export=Btn(null,"",Export);restore=Btn(null,"",Restore);
  manual=Btn(null,"",()=>Run(T("正在释放控制","Returning control"),()=>p.Call("RELEASE"),r=>{ResetValues();Note(T("按键与触屏已释放，已恢复正常速度。","Buttons and touch released. Normal speed restored."));}));
  import=Btn(this,"⤒",()=>Choose(false));launch=Btn(this,"🎮",OpenGame);
  capture=Btn(this,"◎",()=>Search(true),true);
  bar=Frame(this);state=LabelOn(bar,13,true);barLine=Box(bar,Skin.Line);
  tip=new Label{Font=Skin.Font(10),TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,UseMnemonic=false};bar.Controls.Add(tip);tip.ForeColor=Skin.C(0x374151);
  footLine=Box(this,Skin.Line);dot=LabelOn(this,12);dot.Text="●";
  foot=LabelOn(this);options=Btn(this,"⚙",Options);
  stop=Btn(this,"■",StopTask);
  hit=Btn(this,"▶",HitOrRetry,true);
 }
 void BuildResults(){
  right=Frame(this);resultsTitle=LabelOn(right,13,true);
  refresh=Btn(right,"↻",()=>Search(false));refresh.Font=Skin.Font(10,true);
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
    TextRenderer.DrawText(e.Graphics,col.Text+(col.Index==sortedBy?(descending?"↓":"↑"):""),heading.Font,new Rectangle(x+(grid.Width<660?5:12),1,col.Width-(grid.Width<660?5:12),heading.Height),Skin.Ink,Skin.Flags);
    x+=col.Width;
   }
  };
#endif
  table.RetrieveVirtualItem+=(s,e)=>e.Item=Row(matches[e.ItemIndex]);
  table.VirtualMode=true;
#if !GEN345
  heading.Cursor=Cursors.Hand;
  heading.MouseClick+=(s,e)=>{
   if(busy||e.Button!=MouseButtons.Left)return;
   int x=e.X;
   foreach(ColumnHeader col in table.Columns){x-=col.Width;if(x<0){SortResults(col.Index);break;}}
  };
#endif
  table.SelectedIndexChanged+=(s,e)=>TargetSelectionChanged();
  logCard=Frame(this);logToggle=Btn(logCard,"▾",()=>{folded=!folded;Arrange();});
  logToggle.LeftAligned=true;logToggle.Inset=12;
  logBorder=Frame(logCard);
  log=new RichTextBox{BorderStyle=BorderStyle.None,BackColor=Color.White,ReadOnly=true,Font=new Font("Consolas",10),DetectUrls=false,ScrollBars=RichTextBoxScrollBars.ForcedVertical};
  logBorder.Controls.Add(log);
 }
 void BuildId(){
  idTop=Frame(this);setupNames=Btn(idTop,"",NameDialog);setupNames.Font=Skin.Font(9,true);idHeader=LabelOn(idTop,13,true);tidLabel=LabelOn(idTop,11,true);sidLabel=LabelOn(idTop,11,true);
  tidBox=Entry(idTop,"12345");sidBox=Entry(idTop,"54321");
  foreach(var box in new[]{tidBox,sidBox}){
   foreach(int delta in new[]{1,-1}){
    var key=Btn(idTop,delta>0?"up":"▾",()=>{
     int v;if(!int.TryParse(box.Text,out v))v=0;
     box.Text=Math.Max(0,Math.Min(65535,(long)v+delta)).ToString();
    });
    key.TabStop=false;key.BackColor=Skin.Head;key.LeftAligned=true;key.Inset=1;
    key.SetBounds(175,(box==tidBox?55:89)+(delta==1?0:12),14,12);
    box.EnabledChanged+=(s,e)=>key.Enabled=box.Enabled;
    key.BringToFront();
   }
  }
  anySid=new CheckBox{Font=Skin.Font(10),Checked=true};idTop.Controls.Add(anySid);
  anySid.CheckedChanged+=(s,e)=>sidBox.Enabled=!busy&&!anySid.Checked;
  idNote=LabelOn(idTop,9);idNote.ForeColor=Skin.Muted;
  idBottom=Frame(this);manaphyButton=Btn(this,"",OpenManaphy);manaphyButton.Font=Skin.Font(10,true);
  tips.SetToolTip(manaphyButton,"从 .sav 或 .dsv 的队伍和电脑盒子中读取玛纳霏蛋，计算跨档孵闪所需的表里 ID。");
  idStep=LabelOn(idBottom,10);idStep.TextAlign=ContentAlignment.TopLeft;idGuide=LabelOn(idBottom,10,true);idGuide.ForeColor=Skin.Blue;idGuide.Cursor=Cursors.Hand;
  idGuide.Click+=(s,e)=>Guide();
  idLimit=LabelOn(idBottom,10,true);
  idStatus=Frame(this);idStateTitle=LabelOn(idStatus,13,true);idProgress=Box(idStatus,Skin.Head);divider=Box(idProgress,Skin.Blue);
  for(int i=0;i<6;i++){liveLabels[i]=LabelOn(idStatus,10,true);liveFields[i]=LabelOn(idStatus,10);}
 }
 void SelectTab(int n){
  if(busy)return;
  if(expanded)ToggleResults();
  if(preview)SetPreview(false);
  if(n==page&&table.Columns.Count>0)return;
  if(p.Live&&p.Held){
   // Keep the old selection until the emulator has really released its inputs.
#if GEN345
   bool menu=position!=null&&position.Scent;
   Run("正在恢复手动操作",()=>ReleaseReading(menu),s=>ShowPage(n));
#else
   Run("正在恢复手动操作",()=>{p.ResumeGame();return p.Call("STOP");},s=>ShowPage(n));
#endif
   return;
  }
  ShowPage(n);
 }
 void ShowPage(int n){
  if(preview)SetPreview(false);
#if GEN345
  if(page!=n)ClearTaskFilters();
#endif
  page=n;ResetValues();left.AutoScrollPosition=Point.Empty;
  Labels();Arrange();Sync();
  if(p.Live){
   if(p.NewTrainer!=(n==3))Note(n==3?"请先保存并关闭当前游戏，再打开表里 ID 新游戏。":"请先保存并关闭独立新游戏，再打开存档。");
   else{Note("已恢复手动操作。");if(ds.Visible&&ds.Enabled)ds.Focus();}
  }
 }
 bool NeedsVersion {get{return choosePair&&imported!=null&&page!=3;}}
 Game4[] GameChoices {get{return NeedsVersion?imported.ChoicesFor(p.Game.Jp):Game4.ForRegion(p.Game.Jp);}}
 void FillGames(){
  region.SelectedIndex=p.Game.Jp?0:1;
  var versions=GameChoices;
  var labels=versions.Select(g=>en?g.Version.ToString():g.Title);
  if(NeedsVersion)labels=new[]{T("请选择版本","Select version")}.Concat(labels);
  if(!LocalGame.Packaged)labels=labels.Concat(new[]{T("选择游戏文件…","Choose ROM…")});
  Fill(game,labels,NeedsVersion?0:Array.IndexOf(versions,p.Game));
 }
 void Labels(){
  filling=true;
  Text=title.Text="Shiny Pilot Gen4 · "+(en?(p.Game.Jp?"JP":"US"):p.Game.RegionTitle);
  credit.Text=T("b站Ja5sWi3","bilibili Ja5sWi3");gameLabel.Text=T("游戏版本","Game version");
  FillGames();
  string[] captions=en?new[]{"Wild shiny","Static shiny","Breeding","Trainer ID"}:tabNames;
  for(int i=0;i<4;i++){
   tabs[i].Text=captions[i];tabs[i].BackColor=page==i?Skin.Navy:Skin.C(0xe9ecf2);tabs[i].ForeColor=i==page?Color.White:Skin.Ink;
  }
  methodTitle.Text=T("刷闪方式","Method");land.Text=T("草丛/洞穴","Sweet Scent");water.Text=T("水面","Surf");
  tips.SetToolTip(land,T("陆地、草丛和洞窟使用甜甜香气","Sweet Scent on land or in caves"));
  tips.SetToolTip(water,T("冲浪时使用甜甜香气","Sweet Scent while surfing"));
  tips.SetToolTip(region,T("选择日版或美版，保留当前游戏名称。","Choose JP or US."));
  tips.SetToolTip(game,T("选择游戏版本","Choose game"));
  pick.Text=T("选择游戏","Choose game");self.Text=T("连接自检","Connection test");restore.Text=T("恢复位置","Restore position");
  export.Text=T("存档另存为…","Save as…");manual.Text=T("恢复手动操作","Return control");
  import.Text=T("导入存档","Import save");launch.Text=T("打开游戏","Open game");
  capture.Text=T("读取当前位置","Read current position");refresh.Text=T("刷新目标","Refresh targets");
  resultsTitle.Text=T("预测目标","Predicted targets");logToggle.Text=T("运行日志","Run log");
  options.Text=T("选项","Options");stop.Text=T("停止","Stop");hit.Text=page==3?T("开始刷取","Start"):T("开始刷取","Hunt selected target");
  if(foot.Text==""||foot.Text=="就绪"||foot.Text=="Ready")foot.Text=T("就绪","Ready");
  Fill(choice,page==0?new[]{land.Text,water.Text,"破旧钓竿","好钓竿","厉害钓竿"}:targets,choices[page==0?0:1]);
  PaintMethod();FilterLabels();IdLabels();SetAvailable(true);SetColumns();filling=false;
 }
 void PaintMethod(){
  land.BackColor=choice.SelectedIndex==0?Skin.Blue:Skin.Sub;water.BackColor=choice.SelectedIndex==1?Skin.Blue:Skin.Sub;
  if(page==0&&rodChoice!=null)rodChoice.SelectedIndex=Math.Max(0,choice.SelectedIndex-1);
  land.ForeColor=choice.SelectedIndex==0?Color.White:Skin.Ink;water.ForeColor=choice.SelectedIndex==1?Color.White:Skin.Ink;
#if GEN345
  PaintGrass4();
#endif
 }
 void IdLabels(){
  idHeader.Text=T("目标 ID","Target ID");tidLabel.Text=T("表 ID (TID)","Trainer ID");sidLabel.Text=T("里 ID (SID)","Secret ID");
  anySid.Text=T(" 随机里 ID（只要表 ID）"," Random SID (TID only)");
  idNote.Text=T("表里 ID 可填 0 到 65535，留空表示任意。","Enter 0–65535 or leave blank for any ID.");
  idStateTitle.Text=T("实时状态","Live status");
  idGuide.Text=T("查看停手画面与操作说明","View screen guide");
  idStep.Text=p.Game.Johto?"完成角色取名后，在博士最后一句对白、进入游戏前停手并读取。":T("取好主角和劲敌的名字。电视出现白字时停手，点「读取当前位置」。","Name the player and rival in game. Stop at the white text on the TV and click Read current position.");
  idLimit.Text=T("最大延迟帧数","Delay range");
  string[] a=en?new[]{"Phase","Frame limit","Initial seed","Trainer / Secret ID","Elapsed","Result"}:new[]{"当前阶段","最大帧数","初始种子","表 / 里 ID","运行时间","最终结果"};
  for(int i=0;i<6;i++)liveLabels[i].Text=a[i];
 }
 void UpdateId(){
  var t=table.SelectedIndices.Count==1?matches[table.SelectedIndices[0]] as StarterTarget:null;
  liveFields[0].Text=busy?tip.Text:position!=null?T("请选择目标","Select a target"):live?T("等待定位","Waiting for position"):T("就绪","Ready");
  liveFields[1].Text=position!=null?range.Text:"—";
  liveFields[2].Text=t!=null?t.Pid.ToString("X8"):"—";
  liveFields[3].Text=t!=null?t.Tid.ToString("D5")+" / "+t.Sid.ToString("D5"):"—";
  liveFields[4].Text=busy?(DateTime.Now-began).ToString(@"mm\:ss"):elapsed==""?"—":elapsed;
  liveFields[5].Text=lastId==""?"—":lastId;
  divider.Visible=busy;divider.Width=Math.Max(20,idProgress.Width/6);
  if(busy)divider.Left=(int)((DateTime.Now-began).TotalMilliseconds/4%Math.Max(1,idProgress.Width-divider.Width));
 }
 void PlaceStatus(){
  int width=Math.Min(Math.Max(110,Skin.Measure(state.Text,state.Font)-5),bar.Width/2);
  state.SetBounds(18,11,width+10,30);barLine.SetBounds(state.Right+6,13,1,26);
  tip.SetBounds(barLine.Right+14,3,bar.Width-barLine.Right-25,46);
 }
 void SetColumns(){
#if GEN345
  FitResultTable();
#else
  table.BeginUpdate();
  try{
   table.Columns.Clear();
   var names=page==3?(en?new[]{"Delay","TID","SID","Seed","Time","ETA"}:new[]{"延迟帧","表 ID","里 ID","初始种子","目标时间","预计"}):
    (en?new[]{"Frames","Species","Sex","Nature","Ability","IVs","ETA"}:new[]{"帧数","种类","性别","性格","特性","个体值","预计"});
   foreach(var s in names)table.Columns.Add(s);
   table.Invalidate();
   LayoutColumns();
  }finally{table.EndUpdate();}
#endif
 }
 readonly Font regularRow=Skin.Font(11),smallRow=Skin.Font(9);
 void LayoutColumns(){
#if GEN345
  FitResultTable();
#else
  if(table.Columns.Count==0)return;
  int w=grid.Width-2-SystemInformation.VerticalScrollBarWidth;
  table.Font=w<650&&!en?smallRow:regularRow;
  if(w<=0)return;
  bool id=page==3,egg=page==2;
  int[] normal=id?new[]{72,72,72,105,102,88}:egg?new[]{88,131,72,100,120,237}:new[]{90,149,58,98,124,231};
  if(en&&!id)normal=new[]{78,158,45,90,137,223};
  if(!id&&w<650)normal=egg?new[]{60,90,48,66,86,158}:new[]{56,95,42,63,82,170};
  if(!id)normal=w<660?new[]{63,110,46,59,80,145,81}:new[]{78,141,63,84,110,197,94};
  if(!id&&position!=null&&position.TimedLab){
   normal=w<660?new[]{54,94,39,53,68,143,112}:new[]{68,124,55,74,99,183,132};
  }
  int total=normal.Sum(),used=0;
  for(int i=0;i<normal.Length;i++){
   int size=i==normal.Length-1?w-used:normal[i]*w/total;
   if(table.Columns[i].Width!=size)table.Columns[i].Width=size;
   used+=size;
  }
  heading.Invalidate();
#endif
 }
 ListViewItem Row(StarterTarget t){
#if GEN345
  return ForecastRow(t);
#else
  string name=t.IsId?"":DisplayDex.Name(t.Species,en)+(t.Egg?T("的蛋"," Egg"):"");
  name+=t.Variant;
  if(t.Species==487)name+=t.Form==1?T("·起源"," (Origin)"):T("·别种"," (Altered)");
  var cells=t.IsId?new[]{t.Advance.ToString(),t.Tid.ToString("D5"),t.Sid.ToString("D5"),t.Pid.ToString("X8"),t.At.ToString("HH:mm:ss"),Eta(t)}:
    new[]{t.Advance.ToString(),t.ShineMark+name,t.Gender=="雄"?T("公 ♂","♂"):t.Gender=="雌"?T("母 ♀","♀"):"—",
      DisplayDex.Nature((int)(t.Pid%25),en),DisplayDex.AbilityName(DisplayDex.Ability(t),en),t.StoneDraw>0?(position!=null&&position.DirectStone(t)?T("持石 · 首轮候选","Everstone (first check)"):T("不变之石 · 待领","Everstone")):t.Pending?T("领蛋时确定","On pickup"):t.Stats,Eta(t)};
  if(!t.IsId&&position!=null&&position.PlatinumChoice(t))cells[cells.Length-1]=position.IsConfirmed(t)?T("已核对","Verified"):T("预测 ","Est. ")+cells[cells.Length-1];
  return new ListViewItem(cells){Tag=t,ToolTipText=t.Unavailable??string.Join("  ",cells)+(t.Scheduled&&position!=null?"   "+BookingEstimate(t):"")+(t.IsId?"":"\n"+t.ShineName+"    PID  "+t.Pid.ToString("X8")+"    "+t.ShineValues+(t.Level>0?"   Lv. "+t.Level:""))};
#endif
 }
}
