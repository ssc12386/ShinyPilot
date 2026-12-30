using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

partial class Pilot {
 PilotWorkspace workspace;
 DeskScreen screenPane;
 bool screenHidden;
 bool IdConfirmed{get{return verifiedID.HasValue;}}
 bool SingleIdHit{get{return page==3&&rows.Count==0&&directIdResult!=null&&verifiedID.HasValue&&directIdResult.Id==verifiedID.Value;}}
 void RequestGeneration(int next,string file){SwitchGeneration(next,file);}
 void InstallWorkspace(){
   if(workspace!=null)return;
   SuspendLayout();
   try{
     // Keep the task handlers, validators, and virtual results of the original
     // engine. These controls hold task state but never form another window.
     preview=compact=split=expanded=false;
     var model=new Panel{Bounds=new Rectangle(-32,-32,1,1),TabStop=false,Name="TaskModel"};
     var old=Controls.Cast<Control>().ToArray();
     Controls.Add(model);model.SuspendLayout();
     foreach(Control child in old){child.TabStop=false;child.Parent=model;}
     model.ResumeLayout(false);
     stage.SetBounds(25,175,420,622);standby.Bounds=stage.ClientRectangle;
     right.SetBounds(470,264,752,475);
     walkthrough.SetBounds(470,264,752,475);footLine.Top=750;
     preview=false;ActiveControl=null;
     workspace=new PilotWorkspace(this);
     Controls.Add(workspace);workspace.BringToFront();
     FormClosed+=(s,e)=>{if(screenPane!=null&&!screenPane.IsDisposed)screenPane.Dispose();};
     trainerLang.SelectedIndexChanged+=(s,e)=>{if(save==null&&!launched)suiteRegion=ChosenLanguage==2?"us":"jp";};
     message.TextChanged+=(s,e)=>{if(!workspace.IsDisposed)workspace.Notice();};
     detail.TextChanged+=(s,e)=>{if(!workspace.IsDisposed)workspace.Invalidate();};
     VisibleChanged+=(s,e)=>{if(Visible&&!suiteAway)Arrange();};
   }finally{ResumeLayout(false);}
   Arrange();
 }
 partial void SuiteHideScreen(){
   showOnTool=false;if(keyGuide!=null)keyGuide.Hide();
   if(screenPane!=null&&!screenPane.IsDisposed)screenPane.Hide();
 }
 void SyncScreen(bool focus){
   if(focus)screenHidden=false;
   if(screenHidden||suiteAway||!opened||IsDisposed||Disposing||!Visible||workspace==null)return;
   var owner=TopLevelControl as Form;
   if(owner==null||owner==this||!owner.Visible)return;
   if(screenPane==null||screenPane.IsDisposed)screenPane=new DeskScreen(this);
   if(!screenPane.Visible){screenPane.Place(owner);screenPane.Show(owner);}
   screenPane.RefreshMode();
   if(focus){
      if(screenPane.WindowState==FormWindowState.Minimized)screenPane.WindowState=FormWindowState.Normal;
      screenPane.BringToFront();screenPane.Activate();FocusGame();
   }
 }
 sealed partial class PilotWorkspace:Control {
   const int Gen=6;
   readonly Pilot app;
   readonly string[] titles={"X","Y","欧米伽红宝石","阿尔法蓝宝石"};
   readonly int[] species={716,717,10078,10077};
   readonly TextBox[] edits=new TextBox[4];
   readonly TextBox[] inputs;
   readonly string[] taskNames={"遇敌方式","定点目标","孵蛋目标","目标 ID"};
   int Page{get{return app.page;}}
   bool Live{get{return app.launched;}}
   bool LockedSource{get{return Page==1&&app.selected!=null&&app.selected.Locked;}}
   bool EnabledNow{get{return !app.busy;}}
   bool Pair{get{return false;}}
   bool Permitted(int n){return true;}
   int GameIndex{get{return Array.IndexOf(app.suiteOrder,app.v);}}
   Profile Player{get{return app.savedIdentity??(app.save!=null?app.save.Player:app.verifiedName);}}
   int Language{get{return Player!=null?Player.Language:app.newLanguage!=0&&Live?app.newLanguage:app.ChosenLanguage;}}
   bool Jp{get{return Language==1;}}
   string Lang{get{int idx=Array.IndexOf(NameKeys.Languages,Language);return idx>=0?NameKeys.Labels[idx]:"未知语言";}}
   string State{get{return app.busy?"运行中":app.opened?app.paused?"已暂停":"手动操作":"未启动";}}
   string DeskText(string text){
     string value=(text??"").Replace("最大推进","搜索范围");
     if(Page!=3)return value.Replace("「开始刷取」","「刷选中目标」");
     if(app.ready||app.IdConfirmed)return value.Replace("「开始刷取」","「刷选中 ID」");
     if(!app.HasIdRequest)return value.Replace("「开始刷取」列出 ID","「列出 ID」");
     return value;
   }
   string Status{get{return Clean(DeskText(app.message.Text));}}
   static string Clean(string s){return (s??"").Replace("\r","").Replace("\n","  ").Trim();}
   public PilotWorkspace(Pilot a){
     app=a;Name="PilotWorkspace";AccessibleName="Shiny Pilot 任务工作台";
     DoubleBuffered=true;TabStop=true;BackColor=C(Paper);
     SetStyle(ControlStyles.ResizeRedraw|ControlStyles.Selectable|ControlStyles.OptimizedDoubleBuffer,true);
     inputs=new[]{a.range,a.tid,a.sid,a.trainerName};
     for(int i=0;i<4;i++){
        int k=i;
        var t=edits[i]=new TextBox{BorderStyle=BorderStyle.None,BackColor=Color.White,ForeColor=C(Ink),
          Name=new[]{"searchRange","trainerID","secretID","trainerName"}[i],
          AccessibleName=new[]{"搜索范围","表 ID","里 ID","主角名"}[i],MaxLength=new[]{10,5,5,12}[i],TabIndex=i};
        t.KeyPress+=(s,e)=>{if(k!=3&&!Char.IsControl(e.KeyChar)&&(e.KeyChar<'0'||e.KeyChar>'9'))e.Handled=true;};
        t.KeyDown+=(s,e)=>{
          if(e.KeyCode!=Keys.Enter&&e.KeyCode!=Keys.Escape)return;
          Focus();e.SuppressKeyPress=true;
          if(e.KeyCode==Keys.Enter&&app.ready&&app.apply.Enabled&&app.apply.Visible)SafeRun(app.apply.PerformClick);
        };
        t.TextChanged+=(s,e)=>{if(!setting&&inputs[k].Text!=t.Text){inputs[k].Text=t.Text;Invalidate();}};
        t.GotFocus+=(s,e)=>{app.ReleaseKeys();focusKeys=false;Invalidate();};
        t.LostFocus+=(s,e)=>Invalidate();
        Controls.Add(t);
     }
     a.grid.Parent=this;a.grid.TabStop=false;
     a.table.Name="predictions";a.table.TabStop=true;
     a.table.Enter+=(s,e)=>{app.ReleaseKeys();focusKeys=false;};
     a.table.MouseDown+=(s,e)=>app.ReleaseKeys();
     MouseDown+=(s,e)=>app.ReleaseKeys();
     a.grid.MouseDown+=(s,e)=>app.ReleaseKeys();
     a.emptyResults.MouseDown+=(s,e)=>app.ReleaseKeys();
     a.emptyResults.AutoEllipsis=false;
     a.emptyResults.TextAlign=ContentAlignment.MiddleCenter;
     a.emptyResults.BackColor=C(White);a.emptyResults.ForeColor=C(Dim);
     a.emptyResults.Padding=new Padding(18,4,18,4);
     a.emptyResults.Click+=(s,e)=>{if(!Live&&Page!=3&&!app.busy&&!LockedSource)SafeRun(Import);};
     Remember("等待选择存档");
   }
   public void ShowDeskMenu(ContextMenuStrip menu){
     menu.Font=FontAt(14,false);menu.BackColor=C(White);menu.ForeColor=C(Ink);
     menu.Closed+=(s,e)=>{if(!IsDisposed&&IsHandleCreated)BeginInvoke(new Action(menu.Dispose));else menu.Dispose();};
     Pop(menu);
   }
   void SafeRun(Action a){
     if(IsDisposed||app.IsDisposed||app.busy||!Visible||app.suiteAway)return;
     app.ReleaseKeys();app.Safe(a);
     if(IsDisposed||app.IsDisposed)return;
     over=-1;Cursor=Cursors.Default;Reflow();Invalidate();
   }
   protected override bool ProcessCmdKey(ref Message m,Keys k){
     if(k==(Keys.Control|Keys.O)&&!Live){SafeRun(Import);return true;}
     if(k==Keys.F1){SafeRun(Guide);return true;}
     if(k==Keys.F6&&app.opened&&!app.busy){SafeRun(app.Toggle);return true;}
     if(k==Keys.Tab||k==(Keys.Shift|Keys.Tab)){
       if(!Focused)return base.ProcessCmdKey(ref m,k);
       if(spots.Count!=0){
          focusKeys=true;key=(key+(k==Keys.Tab?1:spots.Count-1)+spots.Count)%spots.Count;Invalidate();return true;
       }
     }
     if(Focused&&focusKeys&&key>=0&&(k==Keys.Enter||k==Keys.Space)){ActivateSpot(key);return true;}
     return base.ProcessCmdKey(ref m,k);
   }
   public void Notice(){
     if(IsDisposed||app.IsDisposed)return;
     string text=Status;
     if(!String.IsNullOrEmpty(text)&&(!app.busy||!text.Contains(" / ")&&!text.EndsWith("%")))Remember(text);
     if(app.busy&&app.grid.Visible&&app.emptyResults.Visible)app.emptyResults.Text=EmptyHint();
     Invalidate();
   }
   const int NameY=518;
   int EntryY(int i){
     return i==0?(Page==3?IdRange:356):i==1?IdTop:i==2?IdBottom:NameY;
   }
   Rectangle EntryBounds(int i){
     return i==3?R(126,NameY,173,40):R(221,EntryY(i),148,40);
   }
   bool EntryVisible(int i){return i==0?!app.HelperOnly28&&(Page!=3||!app.DirectTid&&app.directIdResult==null):Page==3&&(i==1||i==2);}
   void LayoutInputs(){
     setting=true;
     try{
       for(int i=0;i<4;i++){
         var t=edits[i];bool visible=EntryVisible(i);
         if(t.Visible!=(visible&&!SharedDesk))t.Visible=visible&&!SharedDesk;
         if(!visible)continue;
         bool enabled=!app.busy&&inputs[i].Enabled&&(i!=1&&i!=2||app.idTop.Enabled);
         t.Enabled=enabled;
         var r=EntryBounds(i);t.Font=FontAt(15,false);
         t.BackColor=C(enabled?White:Paper);
         t.SetBounds(r.X+X(11),r.Y+(r.Height-t.PreferredHeight)/2,Math.Max(22,r.Width-X(22)),t.PreferredHeight);
         if(t.Text!=inputs[i].Text)t.Text=inputs[i].Text;
       }
     }finally{setting=false;}
   }
   public void Reflow(){
     if(layout||IsDisposed||app.IsDisposed||app.Disposing||app.selected==null)return;
     int cw=app.ClientSize.Width,ch=app.ClientSize.Height;
     if(cw<300||ch<200)return;
     layout=true;SuspendLayout();
     try{
        float factor=Math.Min(1f,Math.Min(cw/1108f,ch/766f));
        if(unit!=factor){unit=factor;over=key=-1;}
        w=(int)Math.Round(cw/unit);h=(int)Math.Round(ch/unit);
        if(Bounds!=app.ClientRectangle)Bounds=app.ClientRectangle;
        if(app.busy||Page==0||picker!=null&&pickerPage!=Page)ClosePicker();
        LayoutInputs();PlaceResults();Notice();
        if(Visible&&!app.suiteAway)app.SyncScreen(false);
     }finally{ResumeLayout(false);layout=false;}
     NotifyCommon();
     Invalidate();
   }
   void PlaceResults(){
      var box=R(435,269,w-486,h-429);
      if(app.grid.Bounds!=box)app.grid.Bounds=box;
      app.heading.Visible=true;app.grid.Visible=!SharedDesk;
      int n=app.SingleIdHit?1:app.rows.Count;
      if(app.table.VirtualListSize!=n)app.table.VirtualListSize=n;
      app.table.Fit();app.table.PickingLocked=app.busy;
      bool empty=n==0||app.busy&&!app.ReadingScent;
      // An empty native list can cover the text that explains a pause.
      // Keep its column heading but give the body to the guidance label.
      app.table.Visible=!empty;
      var label=app.emptyResults;
      if(empty){
         label.Bounds=app.table.Bounds;label.Font=FontAt(13,false);
         label.Cursor=Page!=3&&!Live&&!app.busy&&!LockedSource?Cursors.Hand:Cursors.Default;
         label.Text=EmptyHint();label.BringToFront();
      }
      label.Visible=empty;
   }
   string EmptyHint(){
      if(app.busy){
         string note=Status;
         if(app.preparingGame&&note.StartsWith("首次准备"))return note+"\r\n\r\n只需准备一次，下次打开时会直接使用已核对的文件。";
         return app.runCaption+"\r\n\r\n"+note;
      }
      if(Page==3){
        if(Player!=null)return Player+"\r\n\r\n"+Player.LocaleText+(Player.Pattern>=0?" · 彩粉蝶"+Player.PatternText:"")+"\r\n"+(app.idOutput==null?(app.save==null?"等能在地图上走动后，点「一键导出」。":"当前存档已有编号。新开游戏前请先导出进度。"):"已导出并复读核对，点下方主角名定位存档。");
        if(app.ready)return "当前条件没有匹配的编号，请调整筛选条件。";
        if(app.opened&&!app.CanBeginId)return Status;
        string instruction=app.HasIdRequest?(app.HasName?"点「开始刷取」匹配指定编号":"填写主角名，点「开始刷取」匹配指定编号"):
            app.HasName?"点「列出 ID」，再从列表中选择一组编号":"填好主角名可自动列出 ID，也可以打开新游戏手动取名";
        var place=Live?app.newPlace:app.SelectedPlace;
        return place==null?instruction:instruction+"\r\n\r\n"+Lang+" · "+place.ConsoleName+"主机 · "+place.Title+" · 彩粉蝶"+place.Form;
      }
      if(LockedSource)return DB.Name(app.selected.Number)+" · "+app.selected.Place+" · 锁闪\r\n\r\n"+
         "这个来源无法刷出闪光。点左侧「查找定点」，勾选「只看可选」查看可刷取的目标。";
      if(!Live)return "拖入存档，或点击「导入存档」开始";
      if(!app.ActionsOpen||app.selected.Locked)return Clean(app.desc.Text)+"\r\n\r\n"+Clean(app.hint.Text);
      if((Page==1||Page==2)&&!String.IsNullOrEmpty(app.fixedNotice))return Clean(app.desc.Text)+"\r\n\r\n"+app.hint.Text;
       if(Page==2&&app.ready)return app.hunt.NoEggText;
      if(app.ready)return app.selected.Task==1?DeskText(Pilot.EmptyFixedRows(app.filter.Max,app.hunt.Delay,app.filter.OnlyShiny)):DeskText(app.ScentEmpty());
      if(!String.IsNullOrEmpty(Status)&&app.paused)return Status;
      return Clean(app.desc.Text)+"\r\n\r\n"+Clean(app.hint.Text);
   }
   void Import(){if(!Live)app.SuiteImport();}
   protected override void OnVisibleChanged(EventArgs e){
     if(!Visible)ClosePicker();
     base.OnVisibleChanged(e);
   }
   void ChooseTask(int n){if(n!=Page)app.Change(n,null);}
   void ChooseVersion(int i,bool jp,bool game){
     if(Live)return;
     if(game)app.ChooseSuiteGame(app.suiteOrder[i]);
     else {
       lastChosenPlace=app.preferredPlace=null;
       app.trainerLang.SelectedIndex=Array.IndexOf(NameKeys.Languages,jp?1:2);
       app.suiteRegion=jp?"jp":"us";
       app.Status("新游戏使用"+app.SelectedPlace.Title+" · 彩粉蝶"+app.SelectedPlace.Form+"。可在「表里 ID」单独选择主机地区。");
       app.DescribeRoute(app.selected);app.Buttons();
     }
   }
   bool ShowOtherLocale(){
      Profile p=Player;
      if((Language==1||Language==2)&&(p==null||p.LocaleTag=="JP"||p.LocaleTag=="US"))return false;
      string shown=p==null?Lang:p.LanguageText+" · "+p.ConsoleText;
      bool hot=Hit("游戏语言",w-175,90,144,34,p==null?(Action)LanguageMenu:app.Info);
      Box(w-175,90,144,34,Paper,8,hot?Amber:Edge);
      TextAt(shown,w-175,90,144,34,14,Ink,true,1);return true;
   }
   void Guide(){
     if(app.Visit&&!app.guide.Enabled){
        ShowNote(app.desc.Text,app.hint.Text);return;
     }
     ShowGuide(app,Page==3?app.selected:app.GuideRoute,false,app.trainerGender.SelectedIndex,app.appearance,app.GuideLanguage);
   }
   void SaveMenu(){
     var m=Menu();
     if(!Live)Add(m.Items,"导入存档…",Import);
     if(app.opened){
       Add(m.Items,"重新读档",app.ReloadSave,false,app.reloadSave.Enabled);
       Add(m.Items,"一键导出",app.SaveAndExport,false,app.exportNow.Enabled);
       Add(m.Items,"另存上次存档…",app.SaveLastAs);
     }
     Add(m.Items,"打开导出目录",app.OpenExports);
     if(app.idOutput!=null)Add(m.Items,"定位上次导出的存档",app.OpenIdOutput);
     if(Player!=null||app.opened)Add(m.Items,"查看存档信息",app.Info);
     m.Items.Add(new ToolStripSeparator());
     Add(m.Items,"历史记录",()=>app.Tools(1));
     Add(m.Items,"运行日志",RunLog);
     Pop(m);
   }
   void SettingsMenu(){
     var m=Menu();
     Add(m.Items,"键位对照",KeysGuide);
     if(!Live){
       Add(m.Items,"高清双屏（2 倍渲染）",()=>{
         app.highResolution=!app.highResolution;
         app.Status(app.highResolution?"下次启动使用 2 倍分辨率。":"下次启动使用原生分辨率。");
       },app.highResolution);
       Add(m.Items,"选择本地游戏文件…",app.PickRom);
     }
     Add(m.Items,"全部站位与宝可梦",()=>app.Tools(0));
     Add(m.Items,"选项",app.CompactMenu);
     Pop(m);
   }
   void KeysGuide(){app.Tools(2);}
   void RunLog(){
     using(var f=new Form{Text="运行日志  ·  "+titles[GameIndex],StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(630,410),MinimizeBox=false,ShowInTaskbar=false,BackColor=Color.White,Padding=new Padding(20)}){
        var t=new TextBox{Font=FontAt(14,false),Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,BackColor=C(White),ForeColor=C(Ink),Dock=DockStyle.Fill,BorderStyle=BorderStyle.None};
        t.Text=String.Join(Environment.NewLine,log);f.Controls.Add(t);
        f.Shown+=(s,e)=>{t.Select(t.TextLength,0);t.ScrollToCaret();};f.ShowDialog(app.TopLevelControl);
     }
   }
   protected override void OnPaint(PaintEventArgs e){
     if(app.selected==null||w<1)return;
     g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(C(Paper));spots.Clear();
     StartCommon();Header(false);Versions();Filters();Forecast();Footer();NotifyCommon();
     if(Focused&&focusKeys&&key>=0&&key<spots.Count){
       var r=spots[key].Area;r.Inflate(-2,-2);ControlPaint.DrawFocusRectangle(g,r,C(Amber),C(White));
     }
     g=null;
   }
 }
 void SuiteImport(){
   using(var d=new OpenFileDialog{Title="导入游戏内存档",Filter="游戏内存档|main;*.main;*.sav;*.dsv|全部文件|*.*",Multiselect=false})
     if(d.ShowDialog(TopLevelControl)==DialogResult.OK)Import(d.FileName);
 }
}
