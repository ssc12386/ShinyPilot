using System;
using System.Drawing;
using System.Windows.Forms;

partial class Window {
 internal static readonly Size SmallClient=new Size(620,288);
 ActionButton compactGame,compactTools,compactRead,expandResults;
 bool compact,preview,split,expanded;
 bool ShowingFilters {get{return !preview&&!expanded;}}
 void ToggleResults(){
  expanded=!expanded;
  Arrange();Sync();
  if(table.SelectedIndices.Count>0){table.EnsureVisible(table.SelectedIndices[0]);table.Focus();}
 }
 void InitCompact(){
  expandResults=Btn(header,"",ToggleResults);
  expandResults.Font=Skin.Font(10,true);
  tips.SetToolTip(expandResults,"展开或收起预测列表，保留当前结果和所选目标。");
  compactGame=Btn(rail,"",()=>SetPreview(!preview));
  compactTools=Btn(rail,"",CompactMenu);compactTools.Text="工具 ▾";
  compactRead=Btn(stage,"◎",()=>{expanded=false;SetPreview(false);capture.PerformClick();},true);
  compactRead.Text="读取当前位置";
  tips.SetToolTip(compactGame,"切换游戏画面与目标列表，保留筛选条件和当前选择。");
  tips.SetToolTip(compactTools,"最近存档、历史记录、键位、选项和当前目标详情");
  table.DoubleClick+=(s,e)=>ShowSelectedTarget();
 }
 void ShowSelectedTarget(){
  if(busy||position==null||position.Id||table.SelectedIndices.Count!=1)return;
  using(var d=TargetDialog(matches[table.SelectedIndices[0]]))d.ShowDialog(this);
 }
 ActionButton[] ToolButtons {get{return new[]{recent,history,keyButton,mapKeys,options};}}
 void CompactMenu(){
  var menu=new ContextMenuStrip{Font=Font};
  foreach(var b in new ActionButton[]{recent,exportNow,history,keyButton,mapKeys,seedButton,options}){
   if(!compact&&(b==history||b==keyButton)||b==seedButton&&!p.Live)continue;
   var item=menu.Items.Add(b.Text);
   item.Enabled=b.Enabled;item.Click+=(s,e)=>b.InvokeFromMenu();
  }
  menu.Items.Add(new ToolStripSeparator());
  menu.Items.Add("当前存档与目标",null,(s,e)=>{
   if(position!=null&&!position.Id&&table.SelectedIndices.Count==1)ShowSelectedTarget();
   else MessageBox.Show(this,tips.GetToolTip(trainerInfo)+Environment.NewLine+detail.Text,"当前存档与目标",MessageBoxButtons.OK,MessageBoxIcon.Information);
  });
  menu.Closed+=(s,e)=>{if(IsHandleCreated&&!IsDisposed)BeginInvoke(new Action(menu.Dispose));else menu.Dispose();};
  menu.Show(compactTools,new Point(0,compactTools.Height));
 }
 void SetPreview(bool show){
  if(!compact||show==preview)return;
  preview=show;padBits=0;Arrange();Sync();
  if(show)ds.Focus();
  else if(table.SelectedIndices.Count>0)table.Focus();
 }
 void ShowGameIfNeeded(){
  if(compact&&!split)SetPreview(true);
 }
 protected override void WndProc(ref Message m){
  base.WndProc(ref m);
  if(m.Msg==0x007e&&layoutReady&&!Disposing&&IsHandleCreated){ // WM_DISPLAYCHANGE
   BeginInvoke(new Action(()=>{
    if(Disposing||IsDisposed||WindowState==FormWindowState.Minimized)return;
    var work=Screen.FromControl(this).WorkingArea;
    var min=SizeFromClientSize(SmallClient);
    MinimumSize=new Size(Math.Min(work.Width,min.Width),Math.Min(work.Height,min.Height));
    if(WindowState==FormWindowState.Normal)Bounds=FitWindow(Bounds,work,MinimumSize);
    Arrange();
   }));
  }
 }
 void ArrangeChrome(int w,int h){
  compact=w<1000||h<650;
  // The otherwise empty SmallImageList is the WinForms row-height spacer.
  // Always leave room for at least one complete row in the smallest view.
  int rowHeight=h<400?22:35;
  if(table.SmallImageList.ImageSize.Height!=rowHeight)table.SmallImageList.ImageSize=new Size(1,rowHeight);
  split=compact&&w>=860&&h>=410;
  if(!compact)preview=expanded=false;
  expandResults.Visible=compact&&!preview;
  expandResults.Text=expanded?"收起":"展开";
  expandResults.SetBounds(367,3,70,33);
  ball.Visible=title.Visible=gameLabel.Visible=!compact;
  foreach(var b in ToolButtons)b.Visible=!compact;
  compactTools.Visible=compactGame.Visible=compact;
  compactRead.Visible=preview;
  compactGame.Text=preview?"返回列表":split?"放大画面":"游戏画面";
  if(compact){
   header.SetBounds(0,0,w,39);topLine.SetBounds(0,39,w,2);
   import.SetBounds(5,3,116,33);exportNow.SetBounds(126,3,112,33);
   launch.SetBounds(243,3,119,33);
   rail.SetBounds(0,41,w,36);

   compactGame.SetBounds(w-196,2,111,32);compactTools.SetBounds(w-81,2,77,32);
  }else{
   header.SetBounds(0,65,w,62);topLine.SetBounds(0,127,w,1);
   ball.SetBounds(13,9,44,44);title.SetBounds(63,9,w-686,44);title.Font=deskTitle;
   gameLabel.SetBounds(w-250,16,71,30);
   launch.SetBounds(w-388,12,122,38);exportNow.SetBounds(w-512,12,114,38);
   import.SetBounds(w-643,12,121,38);
  }
  LayoutTasks(w,h);rail.Visible=compact;
  stage.Visible=!compact||split||preview;
  controller.Text=controllerOpen?"收起按键":"虚拟按键";
  pad.Visible=controllerOpen;
  if(preview){
   stage.SetBounds(6,81,w-12,h-125);
   compactRead.SetBounds(stage.Width-362,3,146,32);
   controller.SetBounds(stage.Width-210,3,100,32);
   closeGame.SetBounds(stage.Width-105,3,100,32);
   stageTitle.SetBounds(9,2,compactRead.Left-12,32);
   ds.SetBounds(3,37,stage.Width-6-(controllerOpen?208:0),stage.Height-40);
#if !GEN345
   pad.SetBounds(stage.Width-207,37+(stage.Height-141)/2,202,104);
#endif
  }else if(!compact||split){
   int sw=compact?Math.Min(350,w-580):Math.Max(232,Math.Min(440,Math.Min((h-224)*2/3+12,w-650)));
   if(compact)stage.SetBounds(7,82,sw,h-130);
   else stage.SetBounds(23,145,sw,h-162);
   stageTitle.SetBounds(12,0,sw-22,35);
   ds.SetBounds(3,34,sw-6,stage.Height-87-(controllerOpen?104:0));
#if !GEN345
   pad.SetBounds(5,ds.Bottom,sw-10,104);
#endif
   controller.SetBounds(8,stage.Height-44,(sw-22)/2,35);
   closeGame.SetBounds(controller.Right+6,controller.Top,controller.Width,35);
  }
#if GEN345
  if(!compact||split||preview)SizeDsPad();
#else
  if(!compact||split||preview)
   for(int j=0;j<12;j++)padButtons[j].SetBounds(j%4*(pad.Width/4)+2,j/4*34+2,pad.Width/4-4,30);
#endif
 }
 void ArrangeCompactId(int x,int y,int rw){
  idTop.SetBounds(x,y,310,69);idBottom.SetBounds(x+315,y,rw-315,69);
  tidLabel.SetBounds(7,3,85,30);sidLabel.SetBounds(7,35,85,30);
  tidBox.SetBounds(96,5,83,26);sidBox.SetBounds(96,36,83,26);
  setupNames.SetBounds(186,2,119,30);anySid.SetBounds(185,34,123,30);
  idGuide.SetBounds(7,2,idBottom.Width-14,30);
  idLimit.SetBounds(6,35,111,29);range.SetBounds(118,36,idBottom.Width-125,27);
  ArrangeIdActions(x,y+73,rw,32);
 }
 void ArrangeCompactResults(int w,int h,int x,int y,int rw){
  int footer=h-40;
  bool details=h>=350||expanded;
  if(expanded)y=81;
  right.SetBounds(x,y,rw,footer-y-(details?54:6));
  resultsTitle.Visible=false;refresh.Visible=false;
  int head=h<295?20:24;
  if(grid.Parent==right){grid.SetBounds(2,2,rw-4,right.Height-4);}
  LayoutColumns();
  if(!preview&&table.SelectedIndices.Count==1&&table.SelectedIndices[0]<table.VirtualListSize)table.EnsureVisible(table.SelectedIndices[0]);
  detail.Visible=details&&!preview;detail.SetBounds(x,right.Bottom+2,rw,45);
  footLine.SetBounds(6,footer-5,w-12,1);progress.SetBounds(6,footer-5,w-12,4);
  hit.SetBounds(w-140,footer+2,133,34);stop.SetBounds(hit.Left-98,footer+2,92,34);
  dot.SetBounds(7,footer+2,17,34);foot.SetBounds(26,footer,w-273,38);
  tips.SetToolTip(table,"双击选中的行可查看完整目标。");
 }
}
