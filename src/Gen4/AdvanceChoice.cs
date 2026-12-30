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
  if(!UsesAdvanceChoice)return FixedAdvanceLabel;
  int n=ExplicitAdvance;
  return n==2?YesBird:n==1?NoBird:n>2?"电话 · 第 "+(n-2)+" 行":"选择推进方式";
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
 }
 bool EnsureAdvanceChoice(){
#if FOURTH
  RestoreRouteAdvance();
#endif
  if(!UsesAdvanceChoice||ExplicitAdvance!=0)return true;
  using(var d=new Form{Text="选择推进方式",BackColor=Color.White,FormBorderStyle=FormBorderStyle.FixedDialog,
    ClientSize=new Size(522,224),StartPosition=FormStartPosition.CenterParent,ShowInTaskbar=false,MaximizeBox=false,MinimizeBox=false}){
   var title=new Label{Text="这次用哪种方式推进？",Font=Skin.Font(13,true),ForeColor=Skin.Ink,AutoSize=false};
   title.SetBounds(22,20,480,32);d.Controls.Add(title);
   var help=new Label{Text="聒噪鸟推进　带一只录过音的聒噪鸟和任意另一只，位置不限。\r\n读内存推进　自动读乱数、等候和按键，不用聒噪鸟，不改内存。",
    Font=Skin.Font(10),ForeColor=Skin.Muted,AutoSize=false};
   help.SetBounds(23,65,481,63);d.Controls.Add(help);
   int choice=0;
   var a=new PaceOption(YesBird,()=>{choice=2;d.DialogResult=DialogResult.OK;});
   var b=new PaceOption(NoBird,()=>{choice=1;d.DialogResult=DialogResult.OK;});
   a.SetBounds(23,143,230,51);b.SetBounds(269,143,230,51);
   d.Controls.Add(a);d.Controls.Add(b);
   if(d.ShowDialog(this)!=DialogResult.OK||choice==0)return false;
   SetExplicitAdvance(choice);
   return true;
  }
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
  Label paceHeading;
  PaceOption withBird,withoutBird;
  void CreateAdvanceBand(){
   advanceBand=new Panel{BackColor=Color.White,Name="advanceChoices",AccessibleName="推进方式"};
   paceHeading=new Label{ForeColor=C(Ink),Font=FontAt(14,false),TextAlign=ContentAlignment.MiddleLeft};
   withBird=new PaceOption(YesBird,()=>SafeRun(()=>app.SetExplicitAdvance(2)));
   withoutBird=new PaceOption(NoBird,()=>SafeRun(()=>app.SetExplicitAdvance(1)));
   advanceBand.Controls.AddRange(new Control[]{paceHeading,withBird,withoutBird});
   app.tips.SetToolTip(withBird,"只需一只录过音的聒噪鸟和任意另一只，位置不限。工具会切换能力页并核对实际乱数。");
   app.tips.SetToolTip(withoutBird,"自动读取实际乱数，根据场景等候或按键。不用聒噪鸟，不改写内存。静止场景可能无法推进。");
  }
  void PlaceAdvanceBand(int cw,int ch,bool hidden){
   if(advanceBand==null)CreateAdvanceBand();
#if FOURTH
   app.RestoreRouteAdvance();
   app.advanceLabel.Visible=app.advancePicker.Visible=false;
#endif
   if(hidden||Page==3){advanceBand.Visible=false;return;}
   advanceBand.Enabled=!app.busy;
   bool header=Live&&!desk,choose=app.UsesAdvanceChoice;
   Rectangle bounds;
   Control owner;
   if(header){
    int right=app.continueBalls.Visible?app.continueBalls.Left-12:cw-151;
    bool mini=app.compact;
    if(mini&&app.expandResults.Visible)right=Math.Min(right,app.expandResults.Left-8);
    int left=mini?8:231;
    int width=Math.Min(308,right-left);
    if(width<184){advanceBand.Visible=false;return;}
    int x=mini?left:right-width;
    if(mini&&app.trainerInfo.Visible){
     app.trainerInfo.Left=x+width+8;
     app.trainerInfo.Width=Math.Max(0,right-app.trainerInfo.Left);
    }else if(app.trainerInfo.Right>x-8)app.trainerInfo.Width=Math.Max(0,x-8-app.trainerInfo.Left);
    if(app.trainerInfo.Width<75)app.trainerInfo.Visible=false;
    owner=app.header;bounds=new Rectangle(x,mini?2:12,width,mini?35:38);
   }else{
    owner=this;bounds=R(53,desk?492:h-119,316,40);
   }
   if(advanceBand.Parent!=owner){advanceBand.Visible=false;advanceBand.Parent=owner;advanceBand.BringToFront();}
   if(advanceBand.Bounds!=bounds)advanceBand.Bounds=bounds;
   int n=app.ExplicitAdvance;
   int label=choose?(bounds.Width>=286?70:bounds.Width>=260?52:0):bounds.Width;
   int half=(bounds.Width-label-6)/2;
   paceHeading.Text=!choose?app.FixedAdvanceLabel:n>2?"电话 "+(n-2):label>=70?"推进方式":"推进";
   paceHeading.SetBounds(0,0,label,bounds.Height);
   paceHeading.ForeColor=C(choose?Ink:Dim);
   withBird.Visible=withoutBird.Visible=choose;
   if(choose){
    withBird.Marked=n==2;withoutBird.Marked=n==1||n>2;
    withBird.SetBounds(label,1,half,bounds.Height-2);
    withoutBird.SetBounds(label+half+6,1,bounds.Width-label-half-6,bounds.Height-2);
   }
   advanceBand.Visible=true;
  }
 }
}
