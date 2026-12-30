using System;
using System.Windows.Forms;
using System.Linq;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Diagnostics;
using System.Threading;
using System.Collections.Generic;
using System.Collections.Concurrent;

// All native calls including save states are serialized on a single STA thread.
sealed class Engine {
 public Retro Core;
 public string Root,Rom;public int Version,Language;
 public volatile bool Open,Exit,Pause,Fast,Touch,WatchBattle;
 public Action<Mon7> Detected;
 Mon7 previous,previousAlly;long nextWatch;
 public void BeginWatch(){
    var raw=MainRng.Unpack(Core.Snapshot());var r=MainRng.FromImage(raw);
    if(Field7.Party(raw,r,Version)==null)throw new Exception("请进入游戏后再开启开战暂停。");
    previous=Field7.BattleRecord(raw,r,Version);previousAlly=previous==null?null:Field7.AllyRecord(raw,r,Version);nextWatch=Core.Ticks+180;WatchBattle=true;
 }
 void CheckBattle(){
    if(!WatchBattle||Core.Ticks<nextWatch)return;
    nextWatch=Core.Ticks+180;
    try{
      var raw=MainRng.Unpack(Core.Snapshot());var r=MainRng.FromImage(raw);
      var m=Field7.BattleRecord(raw,r,Version);
      if(m==null)return;
      var ally=Field7.AllyRecord(raw,r,Version);
      bool fresh=previous==null||m.EC!=previous.EC||m.PID!=previous.PID;
      bool joined=ally!=null&&(previousAlly==null||previousAlly.EC!=ally.EC||previousAlly.PID!=ally.PID);
      if(!fresh&&!joined)return;
      previous=m;previousAlly=ally;
      if(joined&&(!fresh||!m.Shiny))m=ally;
      WatchBattle=false;Pause=true;Release();Detected(m);
    }catch(Exception ex){WatchBattle=false;Pause=true;Release();Progress("战斗检测已中止，游戏已暂停。"+ex.Message);Detected(null);}
 }
 public volatile int Keys,Px,Py;
 public volatile short Ax,Ay;
 public Action<VideoFrame> Paint;
 public Action<string> Stopped;
 public Action Ready;
 public Action<string> Progress;
 public Thread Worker;
 public Save7 Save;
 public readonly ConcurrentQueue<Action> Queue=new ConcurrentQueue<Action>();
#if GEN7_LIVE
 public Func<string> PrepareSession;
 internal string RuntimeFolder;
#endif
 public void Start(){
#if !GEN7_LIVE
   Root=DB.StartFolder(Version,Save,Language);
#endif
   Worker=new Thread(Loop){IsBackground=true};Worker.SetApartmentState(ApartmentState.STA);Worker.Start();
 }
 public void Release(){Keys=0;Touch=Fast=false;Ax=Ay=0;}
 public string MainFile{get{return DB.SavePath(Root,Version);}}
 public Save7 ReadDisk(){
    if(!File.Exists(MainFile))throw new Exception("还没有正式进度，请先在游戏内保存。");
    var data=Save7.Read(MainFile);
    if(data.Version!=Version||Save!=null&&(data.Id!=Save.Id||data.OT!=Save.OT))throw new Exception("训练家或版本出现变化，已停止导出。");
    return data;
 }
 public static bool Lit(VideoFrame f){
   if(f==null)return false;
   int bright=0;for(int i=0;i<f.Bytes.Length-4;i+=404)if((f.Bytes[i]|f.Bytes[i+1]|f.Bytes[i+2])>36&&++bright>=24)return true;return false;
 }
 void Loop(){
   string reason=null;
   ConsoleGuard7 console=null;
   try{
     console=ConsoleGuard7.Enter();
#if GEN7_LIVE
     if(Exit)return;
     Root=PrepareSession();
     if(Exit)return;
#else
     NativeRuntime.Initialize();
     if(GameImage.Inspect(Rom).Version!=Version)throw new Exception("游戏和版本选择不一致。");
#endif
     Core=new Retro{Resolution=1,NewLanguage=Save==null?Language:0,Place=Save==null?ConsolePlace.Default(Language):null};
#if GEN7_LIVE
     Core.RuntimeFolder=RuntimeFolder;
#endif
     Core.Open(Rom,Root);
     for(int i=1;i<=18000&&!Exit;i++){
       Core.Step(0,i%60==0);
       if(Core.Updated&&Lit(Core.Frame))break;
       if(i%1500==0)Progress("正在加载 "+DB.Titles[Version]+" 的首个画面…  "+i+" 帧");
     }
     if(Exit)return;
     if(Core.Frame==null)throw new Exception("未收到双屏画面，请检查本机 OpenGL 和游戏文件。");
     Paint(Core.Frame);Open=true;Ready();
     var clock=Stopwatch.StartNew();long next=0;
     while(!Exit){
       Action a;
       if(Queue.TryDequeue(out a)){Core.Audio.Enable(false);a();next=clock.ElapsedTicks;continue;}
       Core.Audio.Enable(!Pause&&!Fast&&!Exit);
       if(Pause){Thread.Sleep(5);next=clock.ElapsedTicks;continue;}
       if(!Fast&&clock.ElapsedTicks<next){Thread.Sleep(1);continue;}
       next=Fast?clock.ElapsedTicks:Math.Max(next+Stopwatch.Frequency/60,clock.ElapsedTicks-Stopwatch.Frequency/30);
       Core.StickX=Ax;Core.StickY=Ay;Core.Pointer(Px,Py,Touch);
       Core.StepLive(Keys,!Fast,()=>Paint(Core.Frame));CheckBattle();
     }
   }catch(Exception e){reason=e.Message;}
   finally{
     Open=false;try{if(Core!=null)Core.Close();}catch(Exception e){reason=e.Message;}
     if(console!=null)console.Dispose();Stopped(reason);
   }
 }
 public void Clear(){Release();Core.StickX=Core.StickY=0;Core.Pointer(200,240,false);}
 public void Tick(int key,bool show){Core.Step(key,show);if(show&&Core.Updated)Paint(Core.Frame);}
}
sealed class PlayWindow:Form {
 static readonly Color ChassisBg=Color.FromArgb(0x11,0x13,0x18),
   Hairline=Color.FromArgb(0x22,0x26,0x30),
   ScreenWell=Color.FromArgb(0x08,0x09,0x0c),
   InkBright=Color.FromArgb(0xee,0xf1,0xf6),
   InkSub=Color.FromArgb(0xae,0xb6,0xc4),
   InkMuted=Color.FromArgb(0x7e,0x87,0x96),
   KeyBg=Color.FromArgb(0x1c,0x20,0x28),
   KeyHot=Color.FromArgb(0x27,0x2d,0x39),
   KeyLine=Color.FromArgb(0x2a,0x30,0x3d),
   KeyGold=Color.FromArgb(0xff,0xcf,0x42),
   KeyMuted=Color.FromArgb(0x55,0x5e,0x6e),
   GhostHover=Color.FromArgb(0x1d,0x21,0x2b),
   GhostDangerBg=Color.FromArgb(0x2d,0x1c,0x20),
   GhostDangerFg=Color.FromArgb(0xff,0x7b,0x7b),
   GoldSoftBg=Color.FromArgb(0x2a,0x25,0x19),
   GoldHot=Color.FromArgb(0xff,0xd9,0x66),
   StopRed=Color.FromArgb(0xd9,0x46,0x46),
   StopHot=Color.FromArgb(0xe5,0x56,0x56),
   DotGreen=Color.FromArgb(0x34,0xd3,0x99),
   DotSlate=Color.FromArgb(0x94,0xa3,0xb8),
   DotAmber=Color.FromArgb(0xf5,0xb7,0x42),
   DotRose=Color.FromArgb(0xf4,0x3f,0x5e),
   WarnBg=Color.FromArgb(0x25,0x20,0x17),
   WarnFg=Color.FromArgb(0xf6,0xd3,0x8b),
   ErrBg=Color.FromArgb(0x29,0x19,0x1d),
   ErrFg=Color.FromArgb(0xff,0xb3,0xb3);

 static void FillRounded(Graphics g,Rectangle r,int radius,Color fill,Color? edge=null){
   if(r.Width<2||r.Height<2)return;
   int d=Math.Min(Math.Max(2,radius*2),Math.Min(r.Width,r.Height)-1);
   using(var path=new GraphicsPath()){
     int x=r.Left,y=r.Top,right=r.Right-1-d,bottom=r.Bottom-1-d;
     path.AddArc(x,y,d,d,180,90);path.AddArc(right,y,d,d,270,90);
     path.AddArc(right,bottom,d,d,0,90);path.AddArc(x,bottom,d,d,90,90);path.CloseFigure();
     using(var b=new SolidBrush(fill))g.FillPath(b,path);
     if(edge.HasValue)using(var p=new Pen(edge.Value))g.DrawPath(p,path);
   }
 }

 sealed class PadKey:Control {
   internal readonly bool Round,Pill;
   bool hot,down;
   internal Action<bool> Press;
   internal PadKey(string label,bool round,bool pill){
     Text=label;Round=round;Pill=pill;TabStop=false;Cursor=Cursors.Hand;BackColor=ChassisBg;
     SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
   }
   internal void Reset(){if(down||hot){down=hot=false;Invalidate();}}
   protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hot=true;Invalidate();}
   protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);if(down){down=false;if(Press!=null)Press(false);}hot=false;Invalidate();}
   protected override void OnMouseDown(MouseEventArgs e){
     base.OnMouseDown(e);
     if(e.Button!=MouseButtons.Left||!Enabled)return;
     down=true;Capture=true;if(Press!=null)Press(true);Invalidate();
   }
   protected override void OnMouseUp(MouseEventArgs e){
     base.OnMouseUp(e);
     if(!down)return;
     down=false;Capture=false;if(Press!=null)Press(false);Invalidate();
   }
   protected override void OnMouseCaptureChanged(EventArgs e){
     base.OnMouseCaptureChanged(e);
     if(!Capture&&down){down=false;if(Press!=null)Press(false);Invalidate();}
   }
   protected override void OnPaint(PaintEventArgs e){
     var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(ChassisBg);
     var fill=down?KeyGold:(Enabled&&hot)?KeyHot:KeyBg;
     var edge=down?KeyGold:KeyLine;
     if(Round){
       using(var b=new SolidBrush(fill))g.FillEllipse(b,1,1,Width-3,Height-3);
       using(var p=new Pen(edge))g.DrawEllipse(p,1,1,Width-3,Height-3);
     }else FillRounded(g,ClientRectangle,Pill?Height/2:6,fill,edge);
     TextRenderer.DrawText(g,Text,Font,ClientRectangle,down?ChassisBg:Enabled?InkBright:KeyMuted,
       TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
   }
 }

 sealed class DockButton:Control {
   // 0: ghost, 1: ghost active gold, 2: ghost danger hover, 3: solid gold, 4: solid danger
   internal int Style;
   bool hot,down;
   internal Action Trigger;
   internal DockButton(string label){
     Text=label;TabStop=false;Cursor=Cursors.Hand;BackColor=ChassisBg;
     SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
   }
   internal void Set(string label,int style,bool enabled){
     bool dirty=Text!=label||Style!=style||Enabled!=enabled;
     Text=label;Style=style;Enabled=enabled;
     if(dirty)Invalidate();
   }
   protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hot=true;Invalidate();}
   protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hot=down=false;Invalidate();}
   protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(e.Button==MouseButtons.Left&&Enabled){down=true;Invalidate();}}
   protected override void OnMouseUp(MouseEventArgs e){
     base.OnMouseUp(e);
     bool fire=down&&Enabled&&ClientRectangle.Contains(e.Location);
     down=false;Invalidate();
     if(fire&&Trigger!=null)Trigger();
   }
   protected override void OnPaint(PaintEventArgs e){
     var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(ChassisBg);
     Color bg=ChassisBg,fg=InkSub;
     if(!Enabled){
       bg=Style>=3?KeyBg:ChassisBg;
       fg=KeyMuted;
     }else if(Style==3){
       bg=hot?GoldHot:KeyGold;fg=ChassisBg;
     }else if(Style==4){
       bg=hot?StopHot:StopRed;fg=Color.White;
     }else if(Style==1){
       bg=GoldSoftBg;fg=KeyGold;
     }else if(Style==2){
       bg=hot?GhostDangerBg:ChassisBg;fg=hot?GhostDangerFg:InkSub;
     }else{
       bg=hot?GhostHover:ChassisBg;fg=hot?InkBright:InkSub;
     }
     if(bg!=ChassisBg)FillRounded(g,new Rectangle(0,0,Width,Height),8,bg);
     var rect=ClientRectangle;if(down)rect.Y++;
     TextRenderer.DrawText(g,Text,Font,rect,fg,
       TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
   }
 }

 readonly Engine game;readonly GameScreen surface;
 readonly HashSet<Keys> held=new HashSet<Keys>();
 readonly Panel pad;
 readonly DockButton padToggle,saveNow,finish;
 readonly PadKey[] padButtons=new PadKey[12];
 readonly Font titleFont=new Font("Microsoft YaHei UI",13,FontStyle.Bold,GraphicsUnit.Pixel);
 readonly Font subFont=new Font("Microsoft YaHei UI",13,FontStyle.Regular,GraphicsUnit.Pixel);
 readonly Font noticeFont=new Font("Microsoft YaHei UI",12,FontStyle.Regular,GraphicsUnit.Pixel);
 readonly Font monoFont=new Font("Consolas",12,FontStyle.Regular,GraphicsUnit.Pixel);
 readonly Font buttonFont=new Font("Microsoft YaHei UI",13,FontStyle.Bold,GraphicsUnit.Pixel);
 readonly Font keyFont=new Font("Segoe UI",14,FontStyle.Bold,GraphicsUnit.Pixel);
 readonly Font smallKeyFont=new Font("Microsoft YaHei UI",11,FontStyle.Bold,GraphicsUnit.Pixel);
 readonly Stopwatch elapsed=new Stopwatch();
 static readonly Keys[] map={Keys.Z,Keys.A,Keys.Back,Keys.Enter,Keys.Up,Keys.Down,Keys.Left,Keys.Right,Keys.X,Keys.S,Keys.Q,Keys.W};
 Bitmap shown;
 Rectangle screenFrame,noticeRect;
 int noticeLevel; // 0: none, 1: warn, 2: error
 bool placing,controllerOpen=true,busyState,pausedState,exportReady,stopReady;
 int padBits,padDirBits;
 string baseCaption,noticeText="",stateShort="正在载入…",rightHint="F8 读取";
 public Action Toggle,Step,Read,ExportAction,FinishAction;
 protected override bool ShowWithoutActivation{get{return true;}}
 public PlayWindow(Engine e){
   game=e;Name="GameWindow";Text="游戏画面  ·  "+DB.Titles[e.Version];Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
   Font=subFont;AutoScaleMode=AutoScaleMode.None;StartPosition=FormStartPosition.Manual;
   ClientSize=new Size(396,592);MinimumSize=new Size(340,520);
   BackColor=ChassisBg;ForeColor=InkBright;ShowInTaskbar=false;DoubleBuffered=true;KeyPreview=true;
   baseCaption="正在载入游戏…";
   surface=new GameScreen{BackColor=ScreenWell,TabStop=false};Controls.Add(surface);
   pad=new Panel{BackColor=ChassisBg,Visible=false,TabStop=false};
   pad.Paint+=(s,a)=>{
     var up=padButtons[0];var dn=padButtons[1];
     if(up==null||dn==null||up.Width<=0)return;
     int x=up.Left,y=up.Bottom-1;
     using(var b=new SolidBrush(KeyBg))a.Graphics.FillRectangle(b,x,y,up.Width,dn.Top-y+2);
     using(var b=new SolidBrush(ChassisBg))a.Graphics.FillEllipse(b,x+up.Width/3,y+up.Width/3,up.Width/3,up.Width/3);
   };
   Controls.Add(pad);
   string[] keyLabels={"▲","▼","◀","▶","A","B","X","Y","L","R","START","SELECT"};
   int[] keyBits={-1,-2,-3,-4,8,0,9,1,10,11,3,2};
   for(int i=0;i<12;i++){
     int code=keyBits[i];
     var pk=padButtons[i]=new PadKey(keyLabels[i],i>=4&&i<8,i>=8){Font=i<8?keyFont:smallKeyFont};
     pk.Press=down=>{
       if(code<0){
         int bit=1<<(-code-1);
         if(down)padDirBits|=bit;else padDirBits&=~bit;
       }else{
         int bit=1<<code;
         if(down)padBits|=bit;else padBits&=~bit;
       }
       SyncInput();
     };
     pad.Controls.Add(pk);
   }
   padToggle=MakeButton("虚拟按键",()=>{controllerOpen=!controllerOpen;RefreshMode();Focus();});
   saveNow=MakeButton("一键导出",()=>{if(!busyState&&ExportAction!=null)ExportAction();});
   finish=MakeButton("关闭游戏",()=>{
     if(FinishAction!=null){FinishAction();return;}
     if(pausedState&&Toggle!=null){Toggle();Focus();}
     else{Release();Hide();}
   });
   SizeChanged+=(s,a)=>RefreshMode();
   Deactivate+=(s,a)=>Release();
   FormClosing+=(s,a)=>{if(a.CloseReason==CloseReason.UserClosing){a.Cancel=true;Release();Hide();}};
   surface.MouseDown+=(s,a)=>{surface.Capture=true;PointAt(a);};
   surface.MouseMove+=(s,a)=>{if(surface.Capture)PointAt(a);};
   surface.MouseUp+=(s,a)=>{surface.Capture=false;game.Touch=false;};
   RefreshMode();
 }
 DockButton MakeButton(string text,Action click){
   var b=new DockButton(text){Font=buttonFont,Trigger=click};
   Controls.Add(b);return b;
 }
 public void Place(Form owner){
   if(owner==null||owner.IsDisposed)return;
   var area=Screen.FromControl(owner).WorkingArea;var parent=owner.Bounds;
   int width=Math.Min(460,Math.Max(352,Math.Min(area.Height/2,area.Width/3)));
   int height=Math.Min(area.Height,Math.Max(540,Math.Min(960,area.Height-24)));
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
 static int ClassifyNotice(string s,bool busy){
   if(string.IsNullOrWhiteSpace(s))return 0;
   if(s.Contains("内存")||s.Contains("偏低")||s.Contains("未响应"))return 1;
   if(!busy&&(s.Contains("失败")||s.Contains("未能")||s.Contains("错误")||s.Contains("异常")||s.Contains("中止")||s.Contains("无法")||s.Contains("不一致")||s.Contains("变化")))return 2;
   return 0;
 }
 public void State(string value){
   baseCaption=string.IsNullOrWhiteSpace(value)?"":value.Trim();
   int nextNotice=ClassifyNotice(baseCaption,busyState);
   bool layoutChanged=(nextNotice>0)!=(noticeLevel>0)||nextNotice!=noticeLevel;
   noticeLevel=nextNotice;noticeText=nextNotice>0?baseCaption:"";
   UpdateHeaderText();
   if(layoutChanged)RefreshMode();else Invalidate(new Rectangle(0,0,ClientSize.Width,noticeRect.Bottom+8));
 }
 public void SyncMode(string status,bool busy,bool paused,bool canExport,bool canStop){
   string clean=string.IsNullOrWhiteSpace(status)?"":status.Trim();
   int nextNotice=ClassifyNotice(clean,busy);
   bool changed=busy!=busyState||paused!=pausedState||canExport!=exportReady||canStop!=stopReady||
     nextNotice!=noticeLevel||(nextNotice>0&&clean!=noticeText);
   busyState=busy;pausedState=paused;exportReady=canExport;stopReady=canStop;
   baseCaption=clean;noticeLevel=nextNotice;noticeText=nextNotice>0?clean:"";
   UpdateHeaderText();
   if(changed)RefreshMode();else Invalidate(new Rectangle(0,0,ClientSize.Width,44));
 }
 void UpdateHeaderText(){
   if(!busyState||!Visible){
     if(elapsed.IsRunning)elapsed.Reset();
   }else if(!elapsed.IsRunning)elapsed.Restart();
   bool opened=game!=null&&game.Open&&!game.Exit;
   if(busyState){
     stateShort=string.IsNullOrEmpty(baseCaption)?"自动刷闪中":(baseCaption.Length>16?baseCaption.Substring(0,16)+"…":baseCaption);
     long sec=elapsed.ElapsedMilliseconds/1000;
     rightHint=string.Format("{0:D2}:{1:D2}",sec/60,sec%60);
   }else if(noticeLevel==1){
     stateShort="已暂停";rightHint="内存偏低";
   }else if(noticeLevel==2){
     stateShort="操作中断";rightHint="已保护进度";
   }else if(!opened){
     stateShort="正在载入…";rightHint="";
   }else if(pausedState){
     stateShort="已暂停";rightHint="F6 继续";
   }else{
     stateShort="手动操作";rightHint="F8 读取";
   }
 }
 void LayoutPad(int w,int h){
   int shoulder=Math.Min(24,Math.Max(20,h/6)),sw=Math.Min(72,w/4);
   padButtons[8].SetBounds(12,6,sw,shoulder);
   padButtons[9].SetBounds(w-12-sw,6,sw,shoulder);
   int bodyY=shoulder+10,bodyH=Math.Max(60,h-bodyY-6);
   int unit=Math.Min(30,Math.Max(20,bodyH/3));
   int left=Math.Max(10,w/6-3*unit/2),top=bodyY+(bodyH-3*unit)/2;
   padButtons[0].SetBounds(left+unit,top,unit,unit);
   padButtons[1].SetBounds(left+unit,top+2*unit,unit,unit);
   padButtons[2].SetBounds(left,top+unit,unit,unit);
   padButtons[3].SetBounds(left+2*unit,top+unit,unit,unit);
   int d=Math.Min(unit+2,Math.Min(w/10,bodyH*3/8)),step=d-1,cx=w-w/6-4,cy=bodyY+bodyH/2;
   int[] xx={1,0,0,-1},yy={0,1,-1,0};
   for(int i=0;i<4;i++)padButtons[4+i].SetBounds(cx+xx[i]*step-d/2,cy+yy[i]*step-d/2,d,d);
   int bw=Math.Min(w/5,72),bh=Math.Min(24,Math.Max(20,bodyH/4));
   padButtons[10].SetBounds((w-bw)/2,cy-bh-4,bw,bh);
   padButtons[11].SetBounds((w-bw)/2,cy+4,bw,bh);
   pad.Invalidate();
 }
 public void RefreshMode(){
   if(placing||IsDisposed||finish==null||WindowState==FormWindowState.Minimized)return;
   placing=true;SuspendLayout();
   try{
     int w=ClientSize.Width,h=ClientSize.Height;
     UpdateHeaderText();
     int headerH=40;
     int noticeH=0;
     if(noticeLevel>0&&!string.IsNullOrEmpty(noticeText)){
       var measured=TextRenderer.MeasureText(noticeText,noticeFont,new Size(Math.Max(120,w-54),100),
         TextFormatFlags.NoPrefix|TextFormatFlags.WordBreak);
       noticeH=Math.Min(64,Math.Max(34,measured.Height+14));
       noticeRect=new Rectangle(16,headerH,w-32,noticeH);
     }else noticeRect=Rectangle.Empty;
     int dockH=48,by=h-dockH+8,bw=(w-36)/3;
     padToggle.SetBounds(12,by,bw,32);
     saveNow.SetBounds(padToggle.Right+6,by,bw,32);
     finish.SetBounds(saveNow.Right+6,by,w-saveNow.Right-18,32);
     bool opened=game!=null&&game.Open&&!game.Exit;
     bool manual=opened&&!pausedState&&!busyState;
     padToggle.Set(controllerOpen&&manual?"收起按键":"虚拟按键",controllerOpen&&manual?1:0,manual);
     saveNow.Set("一键导出",0,!busyState&&exportReady&&ExportAction!=null);
     finish.Set(busyState?"停止":pausedState?"恢复手动":"关闭游戏",
       busyState?4:pausedState?3:2,busyState?stopReady:(opened||pausedState));
     int ph=manual&&controllerOpen?Math.Min(156,Math.Max(112,h/5)):0;
     int topY=headerH+(noticeH>0?noticeH+10:4);
     int bottomLimit=h-dockH-(ph>0?ph+8:10);
     int availW=Math.Max(100,w-32),availH=Math.Max(100,bottomLimit-topY);
     int innerW=Math.Max(80,availW-10),innerH=Math.Max(80,availH-10);
     int sw=Math.Min(innerW,innerH*5/6),sh=sw*6/5;
     int sx=(w-sw)/2,sy=topY+(availH-sh)/2;
     surface.SetBounds(sx,sy,sw,sh);
     screenFrame=new Rectangle(sx-5,sy-5,sw+10,sh+10);
     surface.Visible=true;surface.Enabled=manual;
     pad.Visible=ph>0;pad.Enabled=manual;
     if(ph>0){pad.SetBounds(0,h-dockH-ph,w,ph);LayoutPad(w,ph);}
     else if(padBits!=0||padDirBits!=0){padBits=0;padDirBits=0;SyncInput();}
     Invalidate();
   }finally{ResumeLayout(false);placing=false;}
 }
 protected override void OnPaint(PaintEventArgs e){
   base.OnPaint(e);
   var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
   int w=ClientSize.Width,h=ClientSize.Height;
   // Minimalist top status line
   bool opened=game!=null&&game.Open&&!game.Exit;
   Color dot=busyState?KeyGold:noticeLevel==2?DotRose:noticeLevel==1?DotAmber:!opened||pausedState?DotSlate:DotGreen;
   using(var b=new SolidBrush(dot))g.FillEllipse(b,16,17,7,7);
   string title=DB.Titles[game.Version];
   int titleW=TextRenderer.MeasureText(g,title,titleFont,Size.Empty,TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix).Width;
   TextRenderer.DrawText(g,title,titleFont,new Rectangle(30,0,titleW+4,40),InkBright,
     TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
   int hintW=string.IsNullOrEmpty(rightHint)?0:TextRenderer.MeasureText(g,rightHint,monoFont,Size.Empty,TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix).Width+8;
   int stateX=30+titleW+10;
   TextRenderer.DrawText(g,"·  "+stateShort,subFont,new Rectangle(stateX,0,Math.Max(20,w-stateX-hintW-20),40),InkSub,
     TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
   if(hintW>0){
     TextRenderer.DrawText(g,rightHint,monoFont,new Rectangle(w-hintW-16,0,hintW,40),busyState?KeyGold:InkMuted,
       TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter|TextFormatFlags.Right|TextFormatFlags.SingleLine);
   }
   // Soft left-accented notice strip
   if(noticeLevel>0&&!noticeRect.IsEmpty){
     Color nBg=noticeLevel==2?ErrBg:WarnBg,nFg=noticeLevel==2?ErrFg:WarnFg,nBar=noticeLevel==2?DotRose:DotAmber;
     FillRounded(g,noticeRect,6,nBg);
     using(var b=new SolidBrush(nBar))g.FillRectangle(b,noticeRect.X,noticeRect.Y+2,3,noticeRect.Height-4);
     var textR=new Rectangle(noticeRect.X+12,noticeRect.Y+4,noticeRect.Width-18,noticeRect.Height-8);
     TextRenderer.DrawText(g,noticeText,noticeFont,textR,nFg,
       TextFormatFlags.NoPrefix|TextFormatFlags.WordBreak|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
   }
   // Precision bezel around screen
   if(!screenFrame.IsEmpty)FillRounded(g,screenFrame,10,ScreenWell,Hairline);
   // Subtle hairlines above pad & dock
   using(var p=new Pen(Hairline)){
     if(pad.Visible)g.DrawLine(p,0,pad.Top,w,pad.Top);
     g.DrawLine(p,0,h-48,w,h-48);
   }
 }
 void PointAt(MouseEventArgs e){
   if(surface.Width<=0||surface.Height<=0)return;
   int x=e.X*400/surface.Width,y=e.Y*480/surface.Height;
   game.Px=x;game.Py=y;game.Touch=e.Button==MouseButtons.Left&&!game.Pause&&x>=40&&x<360&&y>=240&&y<480;
 }
 public void Release(){
   held.Clear();padBits=0;padDirBits=0;
   foreach(var pk in padButtons)if(pk!=null)pk.Reset();
   game.Release();
 }
 protected override bool ProcessCmdKey(ref Message msg,Keys key){
   if(key==Keys.F6||key==Keys.F7||key==Keys.F8){
      if((msg.LParam.ToInt64()&0x40000000)==0){if(key==Keys.F6&&Toggle!=null)Toggle();else if(key==Keys.F7&&Step!=null)Step();else if(key==Keys.F8&&Read!=null)Read();}return true;
   }
   return base.ProcessCmdKey(ref msg,key);
 }
 protected override bool IsInputKey(Keys k){return true;}
 void SyncInput(){
   int bits=padBits;
   if(!game.Open||game.Pause){held.Clear();padBits=0;padDirBits=0;game.Release();return;}
   for(int i=0;i<map.Length;i++)if(held.Contains(map[i]))bits|=1<<i;
   int delta=held.Contains(Keys.ShiftKey)?12000:31200;
   int hx=(held.Contains(Keys.L)?1:0)-(held.Contains(Keys.J)?1:0);
   int hy=(held.Contains(Keys.K)?1:0)-(held.Contains(Keys.I)?1:0);
   if(hx==0)hx=((padDirBits&8)!=0?1:0)-((padDirBits&4)!=0?1:0);
   if(hy==0)hy=((padDirBits&2)!=0?1:0)-((padDirBits&1)!=0?1:0);
   game.Keys=bits;game.Fast=held.Contains(Keys.Space);
   game.Ax=(short)(delta*hx);
   game.Ay=(short)(delta*hy);
 }
 protected override void OnKeyDown(KeyEventArgs e){held.Add(e.KeyCode);SyncInput();e.Handled=true;}
 protected override void OnKeyUp(KeyEventArgs e){held.Remove(e.KeyCode);SyncInput();e.Handled=true;}
 readonly object paintLock=new object();VideoFrame pending;bool dirty;
 public void Frame(VideoFrame f){
   if(f==null)return;
   lock(paintLock){pending=f.Copy(pending);dirty=true;}
 }
 public void Present(){
   if(!Visible)return;
   lock(paintLock){
     if(!dirty||pending==null)return;
     if(shown==null||shown.Size!=pending.Size){
       if(shown!=null)shown.Dispose();
       shown=new Bitmap(pending.Width,pending.Height,System.Drawing.Imaging.PixelFormat.Format32bppRgb);surface.Image=shown;
     }
     pending.WriteBitmap(shown);dirty=false;
   }
   surface.Invalidate();
 }
 protected override void Dispose(bool disposing){
   if(disposing){
     if(shown!=null){shown.Dispose();shown=null;}
     titleFont.Dispose();subFont.Dispose();noticeFont.Dispose();monoFont.Dispose();
     buttonFont.Dispose();keyFont.Dispose();smallKeyFont.Dispose();
   }
   base.Dispose(disposing);
 }
}
