using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

internal sealed partial class ResidentHost {
 // The desk is owned by the host for its whole lifetime. Generation-specific
 // controllers own data and commands, never these controls or their handles.
 ResidentWorkbench bench;
 void ConnectWorkbench(Module m,Type type){
    var bind=type.GetMethod("BindWorkbench");
    if(bind==null)throw new InvalidOperationException(names[m.Generation]+"的工作台组件版本不匹配。");
    m.Bind=(Func<string,object,object>)bind.Invoke(m.Body,new object[]{new Action(()=>WorkbenchChanged(m))});
 }
 void WorkbenchChanged(Module m){
    if(m==null||!IsHandleCreated||IsDisposed||Disposing||closing)return;
    if(Interlocked.Exchange(ref m.RefreshPending,1)!=0)return;
    try{
       BeginInvoke(new Action(()=>{
          Interlocked.Exchange(ref m.RefreshPending,0);
          #if LOCAL_IMPORT
          if(localDialog!=null||readingLocal)return;
#endif
          if(!IsDisposed&&!Disposing&&!closing&&Active==m&&bench!=null&&bench.Source==m)bench.RefreshSafe();
       }));
    }catch(InvalidOperationException){Interlocked.Exchange(ref m.RefreshPending,0);}
 }
 void UseWorkbench(Module m){
    if(bench==null)bench=new ResidentWorkbench(this);
    bench.Attach(m);
 }
 protected override bool ProcessCmdKey(ref Message msg,Keys keys){
#if LOCAL_IMPORT
    if(keys==(Keys.Control|Keys.Shift|Keys.R)){EditLocal();return true;}
    if(localDialog!=null||readingLocal)return base.ProcessCmdKey(ref msg,keys);
#endif
    if(bench!=null&&bench.Forward(keys))return true;
    return base.ProcessCmdKey(ref msg,keys);
 }
 // The same two physical controls stay next to the key guide, including on
 // the first settings page before a generation has connected its controller.
 static Rectangle WildButtonBox(Size client,bool picker){
    double scale=Math.Max(.75,Math.Min(1,Math.Min(client.Width/1108.0,client.Height/766.0)));
    int launch=Math.Max(112,(int)Math.Round(137*scale));
    int pick=Math.Max(96,(int)Math.Round(122*scale));
    int gap=Math.Max(6,(int)Math.Round(10*scale));
    int settingsW=Math.Max(74,(int)Math.Round(84*scale));
    int x=client.Width-22-settingsW-gap-launch;
    int y=client.Height-Math.Max(37,(int)Math.Round(28*scale)+16);
    return new Rectangle(picker?x-gap-pick:x,y,picker?pick:launch,33);
 }
 static Rectangle BottomSettingsBox(Size client){
    double scale=Math.Max(.75,Math.Min(1,Math.Min(client.Width/1108.0,client.Height/766.0)));
    int settingsW=Math.Max(74,(int)Math.Round(84*scale));
    int x=client.Width-22-settingsW;
    int y=client.Height-Math.Max(37,(int)Math.Round(28*scale)+16);
    return new Rectangle(x,y,settingsW,33);
 }
 sealed class ResidentWorkbench : IDisposable {
    readonly ResidentHost host;
    readonly Panel parent;
    readonly GridPanel grid=new GridPanel();
    readonly Panel heading=new Panel{Name="resultHeading",TabStop=false};
    readonly DeskLabel empty=new DeskLabel{Name="emptyResults",TextAlign=ContentAlignment.MiddleCenter,Padding=new Padding(16,4,16,4)};
    readonly DeskLabel status=new DeskLabel{Name="operationStatus",TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
    readonly DeskButton generation=new DeskButton{Name="generationMenu",TabIndex=0};
    readonly DeskButton bottomSettings=new DeskButton{Name="unifiedSettingsBtn",TabIndex=95};
    readonly DeskHeader header=new DeskHeader();
    readonly PredictionTable list;
    readonly TextBox[] boxes=new TextBox[4];
    // The native edit keeps a single parent and handle. On a Tk page its
    // clipped original cannot draw a frame, so draw just that frame behind it.
    readonly FieldFrame[] outlines=new FieldFrame[4];
    sealed class FieldFrame:Control {
       internal TextBox Editor;
       internal FieldFrame(){
          TabStop=false;
          SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
          SetStyle(ControlStyles.Selectable,false);
       }
       protected override void OnMouseDown(MouseEventArgs e){
          if(Editor.CanFocus)Editor.Focus();
       }
       protected override void OnPaint(PaintEventArgs e){
          var g=e.Graphics;g.Clear(Color.White);
          g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
          DeskButton.Rounded(g,ClientRectangle,Math.Max(3,Height/7),
             Editor.Enabled?0xffffff:0xf6f6f5,Editor.Focused?0xedb931:0xdddeda);

       }
    }
    readonly List<DeskButton> actions=new List<DeskButton>();
    readonly List<Control> controls=new List<Control>();
    readonly Dictionary<int,Font> fonts=new Dictionary<int,Font>();
    readonly ToolTip tips=new ToolTip{InitialDelay=520,AutoPopDelay=9500,ReshowDelay=100};
    static readonly string[] keys={"range","tid","sid","trainerName"};
    static readonly string[] titles={"搜索范围","表 ID","里 ID","主角名"};
    static readonly string[] ids={"searchRange","trainerID","secretID","trainerName"};
    static readonly Dictionary<string,object>[] none=new Dictionary<string,object>[0];
    static readonly int[] noInts=new int[0];
    internal Module Source{get;private set;}
    int sort=-1,total,paintSerial;
    float unit=1;
    bool reverse,writing,locked,multi,restoring,failed;
    string version;
    Func<int,ListViewItem> getter;
    Func<int,bool> disabled;
    ContextMenuStrip menu;
    object selectionTicket;
    internal ResidentWorkbench(ResidentHost owner){
       host=owner;parent=host.view;
       Add(header);header.Command=key=>{
          if(key=="settings"){
             var current=Source;
             if(Active&&!writing&&menu==null&&current!=null)
                host.ShowSettingsCenter(()=>{
                    if(Active&&!writing&&Source==current&&!current.Busy)Invoke("action","settings");
                });
          }else if(key=="shinyRecords"){
             if(Active&&!writing&&menu==null)host.ShowShinyRecords();
          }else if(key=="addTask"){
             if(Active&&!writing&&menu==null)host.ShowTaskAdd(Source);
          }else Invoke("action",key);
       };
       Add(bottomSettings);
       bottomSettings.Click+=(s,e)=>{
          var current=Source;
          if(Active&&!writing&&menu==null&&current!=null)
             host.ShowSettingsCenter(()=>{
                 if(Active&&!writing&&Source==current&&!current.Busy)Invoke("action","settings");
             });
       };
       Add(generation);generation.Click+=(s,e)=>SelectGeneration();
       for(int i=0;i<boxes.Length;i++){
          int k=i;
          var field=boxes[i]=new TextBox{Name=ids[i],AccessibleName=titles[i],BorderStyle=BorderStyle.None,
            ForeColor=Skin.C(0x20252e),BackColor=Color.White,TabIndex=i+1,AutoSize=false};
          var outline=outlines[k]=new FieldFrame{Editor=field};
          Add(field);Add(outline);
          field.GotFocus+=(s,e)=>{if(outline.Visible)outline.Invalidate();if(!writing)Invoke("inputFocus",keys[k]);};
          field.LostFocus+=(s,e)=>{if(outline.Visible)outline.Invalidate();if(!writing)Invoke("inputFocus","");};
          field.KeyPress+=(s,e)=>{if(k==0&&Source!=null&&Source.Generation==7&&e.KeyChar=='-')return;
             if(k<3&&!Char.IsControl(e.KeyChar)&&(e.KeyChar<'0'||e.KeyChar>'9'))e.Handled=true;};
          field.KeyDown+=(s,e)=>{
             if(e.KeyCode!=Keys.Enter&&e.KeyCode!=Keys.Escape)return;
             e.SuppressKeyPress=true;e.Handled=true;
             bool search=k==0||Source!=null&&Source.Generation==6;
             Invoke(search&&e.KeyCode==Keys.Enter?"enterRange":"escape",null);
          };
          field.TextChanged+=(s,e)=>{
             if(writing||!field.Visible||!field.Enabled)return;
             Invoke("edit",new[]{keys[k],field.Text});
          };
       }
       Add(status);status.Click+=(s,e)=>{if(status.Cursor==Cursors.Hand)Invoke("action","status");};
       Add(grid);grid.TabIndex=10;grid.Controls.Add(heading);
       list=new PredictionTable(heading,grid,false,()=>sort,()=>reverse,i=>{if(!locked)Invoke("sort",i);})
           {Name="predictions",VirtualMode=true,TabIndex=0};
       grid.Controls.Add(list);grid.Controls.Add(empty);
       empty.ForeColor=Skin.C(0x657082);
       empty.Click+=(s,e)=>{if(empty.Cursor==Cursors.Hand)Invoke("empty",null);};
       list.DisabledRow=i=>i>=0&&i<total&&disabled!=null&&disabled(i);
       list.RetrieveVirtualItem+=(s,e)=>{
          var row=getter==null||e.ItemIndex<0||e.ItemIndex>=total?null:getter(e.ItemIndex);
          e.Item=row??new ListViewItem("");
       };
       list.Enter+=(s,e)=>{if(!writing)Invoke("focus",null);};
       list.SelectedIndexChanged+=(s,e)=>ScheduleSelection();
       list.ItemActivate+=(s,e)=>{
          if(writing||locked)return;
          SendSelection();
          if(list.SelectedIndices.Count==1)Invoke("activate",list.SelectedIndices[0]);
       };
       host.FormClosed+=(s,e)=>Dispose();
    }
    void Add(Control c){c.Visible=false;controls.Add(c);parent.Controls.Add(c);}
    Font Face(int size,bool bold=false){
       int pixels=Math.Max(10,(int)Math.Round(size*unit)),id=bold?-pixels:pixels;
       Font font;
       if(!fonts.TryGetValue(id,out font))
          fonts[id]=font=new Font("Microsoft YaHei UI",pixels,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
       return font;
    }
    static T Get<T>(Dictionary<string,object> d,string key,T fallback){
       object o;
       if(d!=null&&d.TryGetValue(key,out o)&&o is T)return (T)o;
       return fallback;
    }
    static bool Place(Control c,Rectangle rect){
       bool shown=rect.Width>1&&rect.Height>1;
       if(shown&&c.Bounds!=rect)c.Bounds=rect;
       if(c.Visible!=shown)c.Visible=shown;
       return shown;
    }
    bool Active {get{return Source!=null&&Source.Bind!=null&&!host.moving&&!host.closing&&!host.disposedOnce&&
       host.Active==Source&&!Source.Body.IsDisposed&&Source.Body.Visible&&host.Enabled;}}
    object Invoke(string op,object value){
       if(writing||!Active)return null;
       var m=Source;
       try{
          if((op=="action"||op=="sort"||op=="activate")&&selectionTicket!=null)SendSelection();
          if(!Active||Source!=m)return null;
          object response=m.Bind(op,value);
          if(op!="key"&&op!="focus")host.WorkbenchChanged(m);
          return response;
       }catch(Exception e){host.Report(e);return null;}
    }
    bool forwarding;
    public bool Forward(Keys k){
       if(forwarding||!Active)return false;
       var cfg=UnifiedSettings.Current;
       try{
          forwarding=true;
          if(UnifiedSettings.MatchesKey(k,cfg.KeyPause,Keys.F6)){
             if(Object.Equals(Invoke("action","game"),true))return true;
             return Object.Equals(Invoke("key",(int)Keys.F6),true);
          }
          if(UnifiedSettings.MatchesKey(k,cfg.KeyStep,Keys.F7)){
             if(Object.Equals(Invoke("key",(int)Keys.F7),true))return true;
             return Object.Equals(Invoke("action","step"),true);
          }
          if(UnifiedSettings.MatchesKey(k,cfg.KeyRead,Keys.F8)){
             if(Object.Equals(Invoke("action","read"),true))return true;
             return Object.Equals(Invoke("key",(int)Keys.F8),true);
          }
          if(UnifiedSettings.MatchesKey(k,cfg.KeyRun,Keys.F9)){
             return Object.Equals(Invoke("action","run"),true);
          }
          if(UnifiedSettings.MatchesKey(k,cfg.KeyStop,Keys.F10)){
             return Object.Equals(Invoke("action","stop"),true);
          }
          if(UnifiedSettings.MatchesKey(k,cfg.KeyFullscreen,Keys.F11)){
             return Object.Equals(Invoke("key",(int)Keys.F11),true);
          }
          if(!(k==Keys.F1||k==(Keys.Control|Keys.O)))return false;
          if(!header.Focused&&!grid.ContainsFocus&&!boxes.Any(t=>t.Focused)&&!generation.Focused&&!actions.Any(b=>b.Focused))return false;
          return Object.Equals(Invoke("key",(int)k),true);
       }finally{forwarding=false;}
    }
    void SelectGeneration(){
       if(!Active||Source.Busy||menu!=null)return;
       var m=Source;
       menu=new ContextMenuStrip{ShowImageMargin=false,ShowCheckMargin=true,MinimumSize=new Size(generation.Width,0),
           Font=Face(14)};
       for(int i=3;i<names.Length;i++){
          int n=i;
          var option=new ToolStripMenuItem(names[i]){Checked=i==m.Generation,Name="generation"+n};
          option.Click+=(s,e)=>{if(Source==m&&m.Generation!=n)host.Request(n,null);};
          menu.Items.Add(option);
       }
       var opened=menu;
       menu.Closed+=(s,e)=>{
          Trace("selector closed "+e.CloseReason);
          if(ReferenceEquals(menu,opened)){menu=null;host.choosingGeneration=false;}
          if(host.IsDisposed||!host.IsHandleCreated||host.Disposing)opened.Dispose();
          else host.BeginInvoke(new Action(opened.Dispose));
       };
       host.choosingGeneration=true;
#if HAS_STANDBY && SESSION_SETUP
       if(!m.Live)host.PrepareOfflineIndex();
#endif
       try{opened.Show(generation,new Point(0,generation.Height+2));}
       finally{
          if(ReferenceEquals(menu,opened)&&!opened.Visible){
             host.choosingGeneration=false;menu=null;opened.Dispose();
          }
       }
    }
    void ScheduleSelection(){
       if(writing||locked||!Active||restoring||selectionTicket!=null)return;
       var ticket=selectionTicket=new object();
       host.BeginInvoke(new Action(()=>{if(selectionTicket==ticket)SendSelection();}));
    }
    void SendSelection(){
       if(selectionTicket==null)return;
       selectionTicket=null;
       if(!Active||writing||locked)return;
       var selected=list.SelectedIndices.Cast<int>().Where(i=>i>=0&&i<total).ToArray();
       // A delayed click from an older preview must never pick the same
       // numeric index in a newly filtered list.
       var state=(Dictionary<string,object>)Source.Bind("state",null);
       if(Get(state,"version","")!=version){host.WorkbenchChanged(Source);return;}
       if(multi)Invoke("selection",selected);
       else Invoke("select",selected.Length>0?selected[0]:-1);
    }
    internal void Flush(){if(selectionTicket!=null)SendSelection();}
    internal void Attach(Module m){
       if(Source==m){RefreshSafe();return;}
       if(menu!=null)menu.Close();
       if(Source!=null&&grid.Visible&&list.IsHandleCreated&&total>0){
          Source.ScrollX=list.ScrollX;
          var top=list.TopItem;
          Source.Top=top==null?0:top.Index;
          Source.ScrollVersion=version;
       }
       selectionTicket=null;
       wildEpoch++;pressedSource=null;
       Source=m;version=null;failed=false;
       if(m==null||m.Bind==null){Hide();return;}
       RefreshNow();
    }
    internal void Raise(){
       if(Source==null||Source.Body.Parent!=parent)return;
       // One move keeps the settings panel below the common controls,
       // including new action buttons first created on this task.
       if(parent.Controls.GetChildIndex(Source.Body)!=parent.Controls.Count-1)Source.Body.SendToBack();
    }
    void Hide(){
       writing=true;
       try{
          foreach(var c in controls)c.Visible=false;
          list.SelectedIndices.Clear();list.VirtualListSize=total=0;
          getter=null;disabled=null;
       }finally{writing=false;}
    }
    internal void RefreshSafe(){
       if(writing||Source==null||Source.Bind==null||Source.Body.IsDisposed||Source.Body.Disposing||host.Disposing)return;
       try{RefreshNow();failed=false;}
       catch(Exception ex){
          Hide();
          if(!failed){failed=true;host.Report(ex);}
       }
    }
    void RefreshNow(){
       if(writing)return;
       if(selectionTicket!=null)SendSelection();
       var current=Source;
       var state=(Dictionary<string,object>)current.Bind("state",null);
       if(state==null){Hide();return;}
       if(current!=Source||current!=host.Active||parent.IsDisposed)return;
       unit=Math.Max(0.4f,Math.Min(2f,Get(state,"unit",1f)));
       bool attach=version==null;
       writing=true;parent.SuspendLayout();
       try{
          int height=Get(state,"headerHeight",(int)Math.Round(65*unit));
          header.Configure(Get(state,"task",1),Get(state,"busy",false),unit);
          Place(header,Get(state,"commonHeader",false)?new Rectangle(0,0,parent.ClientSize.Width,height):Rectangle.Empty);
          var gen=Get(state,"genBox",Rectangle.Empty);
          generation.Font=Face(15,true);
          generation.Bind(names[current.Generation],"dropdown",0xffffff,false);
          generation.Enabled=!Get(state,"busy",false);
          Place(generation,gen);
          Inputs(Get(state,"inputs",none));
          Grid(state,attach);
          Buttons(Get(state,"buttons",none),Get(state,"task",-1)==0,Get(state,"busy",false));
          var setBox=BottomSettingsBox(parent.ClientSize);
          bottomSettings.Font=Face(13,false);
          bottomSettings.Bind("⚙ 设置","outline",0xffffff,false);
          bottomSettings.Enabled=!Get(state,"busy",false);
          tips.SetToolTip(bottomSettings,"打开统一设置中心（模拟器、渲染接口、性能档位、倍率、声音与快捷键）");
          Place(bottomSettings,setBox);
          if(bottomSettings.Visible)bottomSettings.BringToFront();
          status.Text=Get(state,"status","");status.ForeColor=Skin.C(Get(state,"statusColor",0x657082));
          status.Font=Face(13);status.Cursor=Get(state,"statusLink",false)?Cursors.Hand:Cursors.Default;
          Place(status,Get(state,"statusBox",Rectangle.Empty));
          Raise();
       }finally{parent.ResumeLayout(false);writing=false;}
    }
    void Inputs(Dictionary<string,object>[] fields){
       int shown=0;
       foreach(var spec in fields){
          int i=Array.IndexOf(keys,Get(spec,"key",""));if(i<0)continue;
          var f=boxes[i];shown|=1<<i;
          f.Enabled=Get(spec,"enabled",true);
          f.ReadOnly=Get(spec,"readOnly",false);
          f.Font=Face(15);
          f.BackColor=Skin.C(f.Enabled?0xffffff:0xf6f6f5);
          int max=Get(spec,"max",i==0?10:i==3?12:5);
          if(max>0&&max<256&&f.MaxLength!=max)f.MaxLength=max;
          string value=Get(spec,"text","");
          if(value!=f.Text){
             int cursor=f.SelectionStart;
             f.Text=value;
             if(f.Focused)f.SelectionStart=Math.Min(cursor,f.TextLength);
          }
          var outline=outlines[i];
          Rectangle frame=Get(spec,"outline",Rectangle.Empty),area=Get(spec,"box",Rectangle.Empty);
          bool moved=!f.Visible||!outline.Visible||outline.Bounds!=frame||f.Bounds!=area;
          Place(outline,frame);
          Place(f,area);
          // A field may have its HWND before the backing control is first
          // shown. Keep the editor above the frame, including after a task change.
          if(moved&&outline.Visible&&f.Visible)f.BringToFront();
       }
       for(int i=0;i<boxes.Length;i++)if((shown&(1<<i))==0){outlines[i].Visible=false;boxes[i].Visible=false;}
    }
    string ButtonName(string key,string label,Rectangle box){
       if(key=="filter"||key=="filters"||label=="筛选条件")return "filters";
       if(key=="columns"||label=="表格设置")return "columns";
       if(key=="shiny"||label=="仅闪光")return "shiny";
       if(label.Contains("刷选中")||label=="开始刷取"||key=="run")return "run";
       if(label=="停止"||key=="stop")return "stop";
       if(label.Contains("读取")||key=="read")return "read";
       if(label=="导入存档"||label=="更换存档"||key=="import")return "import";
       if(label=="一键导出"||key=="export")return "export";
       if(label=="恢复手动"||key=="manual")return "manual";
       if(key=="showGame"&&Source!=null&&Source.Generation==7)return "showGame";
       if(label=="游戏窗口")return "game";
       if(label=="重新读档")return "reload";
       if(label=="一键反查")return "reverse";
       if(key=="search"&&label=="查询")return "search";
       if(WildKey(key))return key;
       if(Source!=null&&Source.Generation==7&&(key=="open"||key=="closeGame"||key=="game"||key=="help"||key=="readInfo7"||key=="clearRow7"||key=="offline7"||key=="lookup7"||key=="guide7"||key=="log7"||key=="note7"))return key;
       if(key=="target"||key=="guide"||key=="details"||key=="clock"||key=="seed"||key=="source"||key=="hatch"||key=="collect"||key=="chatot")return key;
       return "action"+Math.Round(box.X/unit)+"_"+Math.Round(box.Y/unit);
    }
    static bool WildKey(string key){return key=="ballKind"||key=="oneClickCatch";}
    static Dictionary<string,object> UnavailableBall(bool picker){
       return new Dictionary<string,object>{
          {"key",picker?"ballKind":"oneClickCatch"},{"label",picker?"选择球种":"一键捕捉"},
          {"tip","进入野生战斗后，在战斗菜单投球。"},{"enabled",false}
       };
    }
    static readonly Dictionary<string,object> noPicker=UnavailableBall(true),noCatch=UnavailableBall(false);
    Module pressedSource;
    int wildEpoch,pressedEpoch;
    bool showWild,throwing;
    long nextThrow;
    void Buttons(Dictionary<string,object>[] specs,bool wild,bool busy){
       if(showWild!=wild){showWild=wild;wildEpoch++;}
       var inUse=new HashSet<DeskButton>();
       // On other pages discard even delayed capture commands. A preloaded page
       // without its own binding has no executable action.
       bool hasPicker=false,hasCatch=false;
       for(int i=0;i<specs.Length+(wild?2:0);i++){
          var b=i<specs.Length?specs[i]:i==specs.Length?noPicker:noCatch;
          string key=Get(b,"key",""),title=Get(b,"label",""),style=Get(b,"kind","button");
          // Spec: remove old "选项" next to "刷选中目标" and remove all UI "运行日志" toggles/entries.
          if(key=="log7"||title.Contains("运行日志")||(key=="details"&&title=="任务选项"))continue;
          var box=Get(b,"box",Rectangle.Empty);
          bool ball=WildKey(key),picker=key=="ballKind";
          if(ball){
             if(!wild||(picker?hasPicker:hasCatch))continue;
             if(picker){hasPicker=true;title=title.TrimEnd(' ','▾');style="dropdown";}
             else hasCatch=true;
             box=WildButtonBox(parent.ClientSize,picker);
          }
          if(box.Width<=0||box.Height<=0||key=="")continue;
          string id=ButtonName(key,title,box);
          var action=actions.FirstOrDefault(x=>x.Name==id&&!inUse.Contains(x));
          if(action==null){
             action=new DeskButton{Name=id,TabIndex=20+actions.Count};actions.Add(action);Add(action);
             action.Click+=OnButton;
             if(ball)action.MouseDown+=(s,e)=>{pressedSource=Source;pressedEpoch=wildEpoch;};
          }
          action.Command=key;
          int rgb=ball?(picker?0xffffff:0xffcf42):Get(b,"color",0xffffff);
          action.Font=Face(style=="outline"||style=="link"||style=="help"||style=="plain"?13:14,rgb!=0xffffff);
          action.Bind(title,style,rgb,Get(b,"on",false));
          action.Enabled=Get(b,"enabled",!ball)&&(!ball||!busy);
          string tip=Get(b,"tip","");
          if(tips.GetToolTip(action)!=tip)tips.SetToolTip(action,tip);
          bool expose=ball&&(!action.Visible||action.Bounds!=box);
          Place(action,box);
          if(expose)action.BringToFront();
          inUse.Add(action);
       }
       foreach(var other in actions)if(!inUse.Contains(other)){other.Visible=false;other.Command=null;}
    }
    void OnButton(object sender,EventArgs e){
       var b=(DeskButton)sender;
       if(!b.Visible||!b.Enabled||!Active||b.Command==null)return;
       if(WildKey(b.Command)){
          if(throwing||writing||!showWild||e is MouseEventArgs&&(Source!=pressedSource||pressedEpoch!=wildEpoch))return;
          var m=Source;
          string key=b.Command;
          try{
             if(selectionTicket!=null)SendSelection();
             if(!Active||Source!=m)return;
             var current=(Dictionary<string,object>)m.Bind("state",null);
             if(!Active||Source!=m||Get(current,"task",-1)!=0||Get(current,"busy",false)||
                !Get(current,"buttons",none).Any(spec=>Get(spec,"key","")==key&&Get(spec,"enabled",false)))return;
             if(key=="oneClickCatch"){
                long now=System.Diagnostics.Stopwatch.GetTimestamp();
                if(now<nextThrow)return;
                nextThrow=now+System.Diagnostics.Stopwatch.Frequency*SystemInformation.DoubleClickTime/1000;
             }
             throwing=true;
             Invoke("action",key);
          }catch(Exception ex){host.Report(ex);}
          finally{throwing=false;}
          return;
       }
       if(b.Name=="columns"){if(!locked)list.ChooseColumns();return;}
       Invoke("action",b.Command);
    }
    void Grid(Dictionary<string,object> d,bool attaching){
       var box=Get(d,"grid",Rectangle.Empty);
       // After a resize the embedded results table can report its previous
       // height for one refresh. Never cover the wild battle controls.
       if(Get(d,"task",-1)==0&&box.Height>0){
          int bottom=WildButtonBox(parent.ClientSize,false).Top-2;
          if(box.Bottom>bottom)box.Height=Math.Max(0,bottom-box.Top);
       }
       var columns=Get(d,"labels",new string[0]);
       int n=Get(d,"count",0);
       string rev=Get(d,"version",""),message=Get(d,"empty","");
       if(n<0||columns.Length>96)throw new InvalidOperationException("预测结果超出显示范围。");
       bool nextMulti=Get(d,"multi",false),changed=version!=rev||n!=total||multi!=nextMulti||attaching;
       var picked=Get(d,"selected",-1);
       int[] picks=nextMulti?Get(d,"selection",noInts):picked>=0?new[]{picked}:noInts;
       int[] valid=picks.Where(i=>i>=0&&i<n).Distinct().OrderBy(i=>i).ToArray();
       if(changed)list.BeginUpdate();
       try{
          if(changed){
             list.SelectedIndices.Clear();selectionTicket=null;
             if(list.VirtualListSize!=0)list.VirtualListSize=0;
          }
          multi=nextMulti;
          if(list.MultiSelect!=multi)list.MultiSelect=multi;
          version=rev;
          locked=Get(d,"locked",false);
          sort=Get(d,"sortIndex",-1);reverse=Get(d,"descending",false);
          getter=Get<Func<int,ListViewItem>>(d,"row",null);
          disabled=Get<Func<int,bool>>(d,"disabled",null);
          total=n;
          if(columns.Length==0||!Place(grid,box)){grid.Visible=false;return;}
          list.BindColumns(Source.Generation,columns,Get(d,"ids",false),Get(d,"longSeed",false),
            Get(d,"widths",noInts),Get(d,"headHeight",0));
          list.GroupLines(Source.Generation==3?Get(d,"groups",1):1);
          list.PickingLocked=locked;
          if(list.VirtualListSize!=total)list.VirtualListSize=total;
          list.Fit();
          bool showEmpty=total==0||message.Length>0;
          if(list.Visible==showEmpty)list.Visible=!showEmpty;
          if(showEmpty){
             empty.Text=message;empty.Font=Face(13);empty.Bounds=list.Bounds;
             empty.Cursor=Get(d,"emptyLink",false)?Cursors.Hand:Cursors.Default;
             if(!empty.Visible){empty.Visible=true;empty.BringToFront();}
          }else if(empty.Visible)empty.Visible=false;
          if(!list.SelectedIndices.Cast<int>().SequenceEqual(valid)){
             list.SelectedIndices.Clear();
             foreach(int i in valid)list.SelectedIndices.Add(i);
             if(valid.Length>0&&list.Visible){
                var index=valid[0];list.Items[index].Focused=true;
                if(!attaching||Source.ScrollVersion!=version)list.EnsureVisible(index);
             }
          }
       }finally{if(changed)list.EndUpdate();}
       if(attaching){
          restoring=true;
          try{
             bool resume=Source.ScrollVersion==version;
             if(total>0&&list.Visible&&resume&&Source.Top>=0&&Source.Top<total)
                list.TopItem=list.Items[Source.Top];
             list.ScrollX=resume?Source.ScrollX:0;
          }finally{restoring=false;}
       }
       int serial=Get(d,"paint",0);
       if(changed||paintSerial!=serial){paintSerial=serial;heading.Invalidate();list.Invalidate();}
    }
    public void Dispose(){
       if(menu!=null){host.choosingGeneration=false;menu.Dispose();}
       tips.Dispose();
       foreach(var f in fonts.Values)f.Dispose();
       fonts.Clear();
       Source=null;getter=null;disabled=null;
    }
 }
}
