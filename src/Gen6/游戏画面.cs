using System;
using System.Drawing;
using System.Windows.Forms;

partial class Pilot {
 // The same optional play surface as the NDS pages. It never owns a
 // session. Leaving the page hides the view and suspends the existing core.
 sealed class DeskScreen:Form {
   readonly Pilot app;
   readonly Label caption;
   readonly Button padToggle,saveNow,finish;
   readonly Font uiFont=new Font("Microsoft YaHei UI",14,FontStyle.Regular,GraphicsUnit.Pixel);
   readonly Font buttonFont=new Font("Microsoft YaHei UI",13,FontStyle.Bold,GraphicsUnit.Pixel);
   bool placing;
   readonly Timer progress=new Timer{Interval=500};
   readonly System.Diagnostics.Stopwatch elapsed=new System.Diagnostics.Stopwatch();
   protected override bool ShowWithoutActivation{get{return true;}}
   public DeskScreen(Pilot parent){
      app=parent;Name="GameWindow";Text="游戏画面";Icon=parent.Icon;Font=uiFont;
      StartPosition=FormStartPosition.Manual;AutoScaleMode=AutoScaleMode.None;
      MinimumSize=new Size(344,535);BackColor=Skin.C(0x131d2d);ShowInTaskbar=false;
      DoubleBuffered=true;KeyPreview=true;
      caption=new Label{BackColor=Color.White,ForeColor=Skin.Ink,TextAlign=ContentAlignment.MiddleCenter,AutoEllipsis=true};
      Controls.Add(caption);
      progress.Tick+=(s,e)=>UpdateCaption();
      app.ds.Parent=this;app.pad.Parent=this;app.pad.BackColor=BackColor;
      padToggle=Make("虚拟按键",()=>{app.controllerOpen=!app.controllerOpen;RefreshMode();app.FocusGame();});
      saveNow=Make("一键导出",()=>{if(!app.busy)app.Safe(app.SaveAndExport);});
      finish=Make("关闭游戏",()=>{
        if(app.busy){if(app.stop.Enabled&&app.stop.Visible)app.Cancel();return;}
        if(app.paused){app.Toggle();app.FocusGame();return;}
        app.Safe(app.CloseGame);
      });
      SizeChanged+=(s,e)=>RefreshMode();
      FormClosing+=(s,e)=>{
        if(e.CloseReason!=CloseReason.UserClosing||app.Disposing||app.IsDisposed||app.exit)return;
        e.Cancel=true;
        if(app.busy){if(Owner!=null)Owner.Activate();return;}
        // Closing this view alone never throws away the running game.
        app.screenHidden=true;Hide();if(Owner!=null)Owner.Activate();
        app.Status("游戏画面已收起，点「游戏窗口」可继续查看。");
      };
      Activated+=(s,e)=>app.FocusGame();
      Deactivate+=(s,e)=>{app.padBits=0;app.ReleaseKeys();};
      AllowDrop=true;
      DragEnter+=(s,e)=>app.OnDragEnter(e);
      DragDrop+=(s,e)=>app.OnDragDrop(e);
   }
   Button Make(string text,Action action){
      var b=new Button{Text=text,Font=buttonFont,FlatStyle=FlatStyle.Flat,ForeColor=Skin.Ink,BackColor=Color.White,TabStop=false,Cursor=Cursors.Hand};
      b.FlatAppearance.BorderSize=0;b.Click+=(s,e)=>action();Controls.Add(b);return b;
   }
   public void Place(Form owner){
      var area=Screen.FromControl(owner).WorkingArea;var parent=owner.Bounds;
      int width=Math.Min(470,Math.Max(352,Math.Min(area.Height/2,area.Width/3)));
      int height=Math.Min(area.Height,Math.Max(540,Math.Min(978,area.Height-24)));
      int right=area.Right-parent.Right,left=parent.Left-area.Left;
      int x=right>=width?parent.Right:left>=width?parent.Left-width:area.Right-width;
      if(Math.Max(left,right)<width&&owner.WindowState==FormWindowState.Normal&&area.Width-width>=Math.Max(920,owner.MinimumSize.Width)){
         int remain=area.Width-width;
         owner.SetBounds(area.Left,Math.Max(area.Top,Math.Min(area.Bottom-parent.Height,parent.Top)),Math.Min(parent.Width,remain),Math.Min(area.Height,parent.Height));
         x=owner.Right;
      }
      int y=Math.Max(area.Top,Math.Min(area.Bottom-height,parent.Top+(parent.Height-height)/2));
      Bounds=new Rectangle(Math.Max(area.Left,Math.Min(area.Right-width,x)),y,width,height);
   }
   void UpdateCaption(){
      if(!app.busy||!Visible||app.suiteAway||app.exit){
         progress.Stop();elapsed.Reset();
         caption.Text=app.stageTitle.Text;
         return;
      }
      if(!elapsed.IsRunning){elapsed.Start();progress.Start();}
      var status=app.message.Text;
      if(String.IsNullOrWhiteSpace(status)||status.Length>39)status=app.runCaption;
      caption.Text=status+(elapsed.ElapsedMilliseconds>=2000?"  ·  "+elapsed.ElapsedMilliseconds/1000+" 秒":"");
   }
   public void RefreshMode(){
      if(placing||IsDisposed||finish==null||WindowState==FormWindowState.Minimized)return;
      placing=true;SuspendLayout();
      try{
         int w=ClientSize.Width,h=ClientSize.Height;
         caption.SetBounds(0,0,w,46);UpdateCaption();
         int bw=(w-32)/3,by=h-45;
         padToggle.SetBounds(9,by,bw,36);saveNow.SetBounds(padToggle.Right+7,by,bw,36);finish.SetBounds(saveNow.Right+7,by,w-saveNow.Right-16,36);
         bool manual=app.opened&&!app.paused&&!app.busy;
         padToggle.Enabled=manual;padToggle.Text=app.controllerOpen&&manual?"收起按键":"虚拟按键";
         saveNow.Enabled=!app.busy&&app.exportNow.Enabled;
         finish.Text=app.busy?"停止":app.paused?"恢复手动":"关闭游戏";
         finish.BackColor=app.busy?Skin.C(0xb93838):Color.White;
       finish.ForeColor=app.busy?Color.White:Skin.Ink;
       finish.Enabled=!app.busy||app.stop.Enabled&&app.stop.Visible;
         int ph=manual&&app.controllerOpen?Math.Min(168,Math.Max(107,h/5)):0;
         app.ds.SetBounds(7,52,w-14,Math.Max(100,by-60-ph));
         app.ds.Visible=true;app.ds.Enabled=manual;app.pad.Visible=ph>0;app.pad.Enabled=manual;
         if(ph>0){app.pad.SetBounds(9,by-ph-5,w-18,ph);app.SuitePad(w-18,ph);}
      }finally{ResumeLayout(false);placing=false;}
   }
   protected override bool ProcessCmdKey(ref Message msg,Keys key){
      if(key==Keys.F6){if(app.opened&&!app.busy)app.Toggle();return true;}
      if(key==(Keys.Alt|Keys.F4))return base.ProcessCmdKey(ref msg,key);
      if(!app.busy&&app.opened&&!app.paused&&(key&(Keys.Control|Keys.Alt))==0){app.gameFocus=true;app.Key(key&Keys.KeyCode,true);return true;}
      return base.ProcessCmdKey(ref msg,key);
   }
   protected override void OnKeyDown(KeyEventArgs e){
      if(app.opened&&!app.busy&&!app.paused&&!e.Alt&&!e.Control){app.gameFocus=true;app.Key(e.KeyCode,true);e.Handled=true;}
      else base.OnKeyDown(e);
   }
   protected override void OnKeyUp(KeyEventArgs e){app.Key(e.KeyCode,false);base.OnKeyUp(e);}
   protected override void Dispose(bool disposing){if(disposing)progress.Dispose();base.Dispose(disposing);if(disposing){buttonFont.Dispose();uiFont.Dispose();}}
 }
}
