using System;
using System.Drawing;
using System.Windows.Forms;

partial class Window {
 // Zero means the player has not made a choice. It is never an auto mode.
 const string YesBird="聒噪鸟推进",NoBird="读内存推进";
#if FOURTH
 // This event accepts only Arceus. Temporarily select natural advancement,
 // including the read, booking, row availability and execution paths that
 // use advanceChoice/phoneRow directly. Restore the user's other route later.
 bool altarActive;
 int ordinaryChoice,ordinaryPhone;
 Game4 ordinaryGame;
 bool OnlyArceus {
  get {
   if(page!=1||!p.Game.Jp||!p.Game.Johto||choice==null||choice.SelectedIndex<0||
      special!=null&&special.SelectedIndex>0)return false;
   var catalog=StaticEncounter.For(p.Game);
   if(choice.SelectedIndex>=catalog.Length)return false;
   var a=catalog[choice.SelectedIndex];
   return a.Mode==Kind.Gift&&(a.Map==521||a.Map==522)&&(a.Species==483||a.Species==484||a.Species==487);
  }
 }
 void RestoreRouteAdvance(){
  if(OnlyArceus){
   if(!altarActive){
    ordinaryChoice=advanceChoice;ordinaryPhone=phoneRow;ordinaryGame=p.Game;altarActive=true;
   }
   advanceChoice=1;phoneRow=0;
  }else if(altarActive){
   advanceChoice=ordinaryChoice;phoneRow=p.Game==ordinaryGame?ordinaryPhone:0;
   altarActive=false;ordinaryGame=null;
  }
 }
#endif
 bool UsesAdvanceChoice {
  get {
#if FOURTH
   if(page==3||OnlyArceus||page==1&&special.SelectedIndex<=0&&SelectedEncounter==null)return false;
   return Mode!=Kind.Starter&&Mode!=Kind.Id&&Mode!=Kind.Delivery&&
       (Mode!=Kind.Egg||p.Game.Johto&&p.Game.Jp);
#else
   return Hunt.AcceptsBirds(route,script);
#endif
  }
 }
 string FixedAdvanceLabel {get{
  if(page==3)return "表里 ID 无需聒噪鸟";
#if FOURTH
  if(OnlyArceus)return "神都遗迹 · 队伍只带触发剧情的阿尔宙斯";
  if(page==2)return "生蛋和领蛋按培育屋流程推进";
  if(Mode==Kind.Delivery)return "配信领取无需聒噪鸟";
  if(Mode==Kind.Starter)return "御三家无需聒噪鸟";
#else
  if(route!=null&&route.Starter)return "御三家无需聒噪鸟";
  if(route!=null&&route.Kind=="ROAM")return "游走按出门剧情推进";
#endif
  return "此任务无需聒噪鸟";
 }}
 int ExplicitAdvance{get{
#if FOURTH
  return AdvanceIndex;
#else
  return advanceStyle;
#endif
 }}
 string AdvanceCaption{get{
  if(!UsesAdvanceChoice)return "";
  int n=ExplicitAdvance;
  return n==2?"聒噪鸟":"独立式推进";
 }}
 void SetExplicitAdvance(int n){
  if(busy||n<1||n==ExplicitAdvance)return;
#if FOURTH
  if(OnlyArceus||n>8||(n>2&&!p.Game.Johto))return;
  phoneRow=Math.Max(0,n-2);
  advanceChoice=n==2?2:1;
  bool had=position!=null&&UsesAdvanceChoice;
  if(had)ResetValues();
#else
  if(n>2)return;
  // A calibrated, stationary encounter may need Chatot to reach an exact roll
  // skipped by an NPC. Reuse that target only after the game validates the team.
  if(n==2&&advanceStyle==1&&ready&&p.Held&&h!=null&&Selected()!=null&&h.CanKeepFixedTarget(Selected())){
   var anchor=h;var saved=Selected();
   string problem=null;bool changed=false;
   Work("正在检查聒噪鸟和录音",()=>{
    changed=anchor.TryChangeAdvance(2,out problem);
   },()=>{
    if(!changed){
     Note(String.IsNullOrEmpty(problem)?"无法使用聒噪鸟，已保留原目标。":problem,true);
     return;
    }
    if(!Object.ReferenceEquals(h,anchor)||!ready||!p.Held)return;
    advanceStyle=2;
    int i=rows.IndexOf(saved);
    if(i>=0&&!Object.ReferenceEquals(Selected(),saved))SelectRow(i);
    Note("已切换到聒噪鸟。继续刷选中目标即可。");
    Sync();
   });
   return;
  }
  advanceStyle=n;
  bool had=ready&&UsesAdvanceChoice;
  if(had)Clear();
#endif
  // All other routes need a fresh calibration when the input method changes.
  string message=n==2?"聒噪鸟推进 · 将检查位置和录音。":n==1?"读内存推进 · 自动读乱数、控制等待和按键。":"电话推进 · 第 "+(n-2)+" 行。";
  Note(had?message+"请重新读取当前位置。":message);
  Sync();
  RefreshWorkspace();
 }
 bool EnsureAdvanceChoice(){
#if FOURTH
  RestoreRouteAdvance();
#endif
  if(!UsesAdvanceChoice)return true;
  // Unified Spec 5.4: Unchecked defaults directly to non-Chatot (independent) advance; never auto-checks Chatot.
  if(ExplicitAdvance==0)SetExplicitAdvance(1);
  return true;
 }
 sealed class PaceOption:Button {
  bool marked,over;
  public bool Marked{get{return marked;}set{if(value!=marked){marked=value;Invalidate();}}}
  public PaceOption(string name,Action action){
   Text=AccessibleName=name;Name="advance"+(name==YesBird?"WithChatot":"WithoutChatot");
   AccessibleRole=AccessibleRole.RadioButton;
   Font=Skin.Font(10,true);Cursor=Cursors.Hand;TabStop=true;DoubleBuffered=true;
   FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;UseVisualStyleBackColor=false;
   Click+=(s,e)=>action();
  }
  protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);over=true;Invalidate();}
  protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);over=false;Invalidate();}
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;int width=ClientSize.Width,height=ClientSize.Height;
   g.Clear(Skin.C(marked?0xfff4d3:over?0xfffaeb:0xffffff));
   using(var line=new Pen(Skin.C(marked||over?0xefad00:0xd6d9de)))g.DrawRectangle(line,0,0,width-1,height-1);
   int left=width<102?0:14,mid=height/2;
   if(left!=0){
    g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
    using(var pen=new Pen(Skin.C(marked?0x9c6b00:0x9ca3ad),1.2f))g.DrawEllipse(pen,9,mid-5,10,10);
    if(marked)using(var b=new SolidBrush(Skin.C(0x805600)))g.FillEllipse(b,11,mid-3,6,6);
   }
   TextRenderer.DrawText(g,Text,Font,new Rectangle(left,0,width-left,height),Skin.Ink,
     TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter);
   if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,new Rectangle(3,3,width-6,height-6));
  }
 }
 sealed partial class PilotWorkspace {
  Panel advanceBand;
  CheckBox chatotCheck;
  bool syncingChatot;
  void CreateAdvanceBand(){
   advanceBand=new Panel{BackColor=Color.White,Name="advanceChoices",AccessibleName="聒噪鸟"};
   chatotCheck=new CheckBox{
    Name="useChatot",Text="聒噪鸟",AutoSize=false,
    Font=FontAt(14,false),ForeColor=C(Ink),BackColor=Color.White,
    Cursor=Cursors.Hand,CheckAlign=ContentAlignment.MiddleLeft
   };
   chatotCheck.CheckedChanged+=(s,e)=>{
    if(syncingChatot)return;
    bool want=chatotCheck.Checked;
    SafeRun(()=>app.SetExplicitAdvance(want?2:1));
    syncingChatot=true;
    chatotCheck.Checked=app.ExplicitAdvance==2;
    syncingChatot=false;
   };
   advanceBand.Controls.Add(chatotCheck);
   app.tips.SetToolTip(chatotCheck,"手动勾选以使用录过音的聒噪鸟推进（默认不勾选，按独立式推进）。缺失聒噪鸟或录音时报错。");
  }
  void PlaceAdvanceBand(int cw,int ch,bool hidden){
   if(advanceBand==null)CreateAdvanceBand();
#if FOURTH
   app.RestoreRouteAdvance();
   app.advanceLabel.Visible=app.advancePicker.Visible=false;
#endif
   bool choose=app.UsesAdvanceChoice;
   if(hidden||Page==3||!choose){advanceBand.Visible=false;return;}
   advanceBand.Enabled=!app.busy;
   bool header=Live&&!desk;
   Rectangle bounds;
   Control owner;
   if(header){
    int right=cw-151;
    int width=116;
    owner=app.header;bounds=new Rectangle(Math.Max(8,right-width),app.compact?2:12,width,app.compact?35:38);
   }else{
    owner=this;bounds=R(53,desk?492:h-119,140,36);
   }
   if(advanceBand.Parent!=owner){advanceBand.Visible=false;advanceBand.Parent=owner;advanceBand.BringToFront();}
   if(advanceBand.Bounds!=bounds)advanceBand.Bounds=bounds;
   chatotCheck.SetBounds(0,0,bounds.Width,bounds.Height);
   syncingChatot=true;
   chatotCheck.Checked=app.ExplicitAdvance==2;
   syncingChatot=false;
   advanceBand.Visible=true;
  }
 }
}
