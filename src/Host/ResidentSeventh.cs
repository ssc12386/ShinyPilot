using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using System.Windows.Forms;
using Data = System.Collections.Generic.Dictionary<string,object>;

// A single runtime backs both sets of 3DS games. Its native callbacks and
// OpenGL context belong to one game thread at a time. Never lend it to
// another game when the owner is paused, hidden, stopping, or saving.
internal sealed partial class ResidentHost {
 internal sealed class ConsoleLease : IDisposable {
    internal const string SixthKey="ShinyPilot.Resident.Console6";
    static ConsoleLease current;
    readonly int generation;
    ConsoleLease(int gen){generation=gen;}
    internal static int Owner{get{var owner=Volatile.Read(ref current);return owner==null?0:owner.generation;}}
    internal static IDisposable Acquire(int gen){
       if(gen!=6&&gen!=7)throw new ArgumentOutOfRangeException("gen");
       var next=new ConsoleLease(gen);
       var prior=Interlocked.CompareExchange(ref current,next,null);
       if(prior!=null){
          string which=prior.generation==6?"六":"七";
          throw new InvalidOperationException("第"+which+"世代游戏仍在运行。请切回第"+which+"世代，保存并关闭游戏后再试。");
       }
       return next;
    }
    public void Dispose(){Interlocked.CompareExchange(ref current,null,this);}
 }
 static Assembly LoadSeventh(){
    using(var stream=typeof(ResidentHost).Assembly.GetManifestResourceStream("desk.seven")){
       if(stream==null||stream.Length<=0||stream.Length>4*1024*1024)throw new InvalidDataException("七代查询组件缺失。");
       byte[] bytes=new byte[(int)stream.Length];
       using(var reader=new BinaryReader(stream)){
          if(reader.Read(bytes,0,bytes.Length)!=bytes.Length)throw new EndOfStreamException();
       }
       using(var digest=new SHA256Cng()){
          if(BitConverter.ToString(digest.ComputeHash(bytes)).Replace("-","")!=SevenPart.Hash)
             throw new InvalidDataException("七代查询组件校验未通过。");
       }
       var a=Assembly.Load(bytes);
       if(a.EntryPoint!=null||a.GetName().Name!="Gen7")throw new InvalidDataException("七代查询组件不兼容。");
       return a;
    }
 }
 Module Seventh(Assembly code){
    var m=new Module{Generation=7};
    var options=new SeventhOptions(this,m,code);
    m.Body=options;m.Bind=options.Command;m.Send=options.Event;
    view.Controls.Add(options);
    options.Disposed+=(s,e)=>OnChildClosed(m);
    return m;
 }

 // Draw just the version choices and task-specific settings. The selection
 // list, entries, toolbar and all actions live in ResidentWorkbench.
 sealed partial class SeventhOptions:Panel {
    // Styled Gen-6-matching ComboBox that preserves real ComboBox semantics.
    sealed class ChoiceBox7:ComboBox {
       internal bool Highlight;
       bool hot;
       internal ChoiceBox7(){
          DropDownStyle=ComboBoxStyle.DropDownList;
          DrawMode=DrawMode.OwnerDrawFixed;
          FlatStyle=FlatStyle.Flat;
          BackColor=Color.White;
          ForeColor=Skin.C(0x20252e);
          MaxDropDownItems=14;
          IntegralHeight=false;
          Cursor=Cursors.Hand;
       }
       protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hot=true;Invalidate();}
       protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hot=false;Invalidate();}
       protected override void OnEnabledChanged(EventArgs e){base.OnEnabledChanged(e);Invalidate();}
       protected override void OnDrawItem(DrawItemEventArgs e){
          if(e.Index<0||e.Index>=Items.Count)return;
          bool edit=(e.State&DrawItemState.ComboBoxEdit)!=0;
          bool sel=(e.State&DrawItemState.Selected)!=0&&!edit;
          int bg=sel?0xfff4d3:edit?(Highlight?0xfffaed:Enabled?0xffffff:0xf6f6f5):0xffffff;
          using(var b=new SolidBrush(Skin.C(bg)))e.Graphics.FillRectangle(b,e.Bounds);
          var r=e.Bounds;r.Inflate(-8,0);
          TextRenderer.DrawText(e.Graphics,GetItemText(Items[e.Index]),Font,r,
             Skin.C(Enabled||Highlight?0x20252e:0x657082),
             TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.Left|
             TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
       }
       protected override void WndProc(ref Message m){
          base.WndProc(ref m);
          if(m.Msg!=0x000F&&m.Msg!=0x0317&&m.Msg!=0x0318)return;
          if(Width<4||Height<4)return;
          if(m.Msg==0x000F){
             using(var g=Graphics.FromHwnd(Handle))PaintFace(g);
          }else if(m.WParam!=IntPtr.Zero){
             using(var g=Graphics.FromHdc(m.WParam))PaintFace(g);
          }
       }
       void PaintFace(Graphics g){
          g.SmoothingMode=SmoothingMode.AntiAlias;
          g.Clear(Parent!=null?Parent.BackColor:Color.White);
          bool over=Enabled&&(hot||Focused||DroppedDown);
          int fill=Highlight?(over?0xfff4d3:0xfffaed):Enabled?(over?0xfffaeb:0xffffff):0xf6f6f5;
          int edge=Highlight?(over?0xffb900:0xffdf83):Enabled?(over?0xffb900:0xdddeda):0xe5e5e2;
          DeskButton.Rounded(g,new Rectangle(0,0,Width,Height),6,fill,edge);
          string text=SelectedIndex>=0&&SelectedIndex<Items.Count?GetItemText(Items[SelectedIndex]):"";
          int arrowX=Width-Math.Max(16,Math.Min(22,Width/6)),mid=Height/2;
          var rect=new Rectangle(Math.Max(8,Math.Min(13,Width/12)),0,Math.Max(8,arrowX-22),Height);
          TextRenderer.DrawText(g,text,Font,rect,Skin.C(Enabled||Highlight?0x20252e:0x657082),
             TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.Left|
             TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
          if(Enabled){
             using(var p=new Pen(Skin.C(0x657082),1.6f))
                g.DrawLines(p,new[]{new Point(arrowX-4,mid-2),new Point(arrowX,mid+2),new Point(arrowX+4,mid-2)});
          }
       }
    }

    static readonly string[] games={"S","M","US","UM"},titles={"太阳","月亮","究极之日","究极之月"};
    static readonly string[] taskNames={"遇敌方式","定点目标","孵蛋目标","目标 ID"};
    static readonly string[] langKeys={"JP","EN","FR","IT","DE","ES","KO","ZH-CN","ZH-TW"},
       languages={"日文","英文","法文","意大利文","德文","西班牙文","韩文","简体中文","繁体中文"};
    readonly ResidentHost host;
    readonly Module module;
    readonly Func<string,object,object> adapter;
    readonly Dictionary<int,Font> faces=new Dictionary<int,Font>();
    readonly Dictionary<string,Bitmap> icons=new Dictionary<string,Bitmap>();
    readonly Dictionary<string,Control> options=new Dictionary<string,Control>();
    readonly Dictionary<string,string[]> choiceValues=new Dictionary<string,string[]>();
    readonly List<KeyValuePair<string,Rectangle>> labels=new List<KeyValuePair<string,Rectangle>>();
    readonly List<KeyValuePair<Rectangle,bool>> frames=new List<KeyValuePair<Rectangle,bool>>();
    readonly List<string> log=new List<string>();
    readonly Rectangle[] gamesBox=new Rectangle[4];
    readonly Bitmap[] covers=new Bitmap[4];
    static readonly int[] coverIcons={791,792,10155,10156};
    readonly ToolTip tips=new ToolTip{InitialDelay=500,AutoPopDelay=12000};
    Data state;
    Data[] fields;
    Rectangle noteBox,keysBox,saveBox,summaryBox,emuBox;
    bool noteHover,keysHover,saveHover,summaryHover,emuHover;
    ContextMenuStrip emuMenu;
    string note="",save="",region="JP",game="US",selectedLine1="",selectedLine2="",eggBanner="";
    bool observed;
    string requestedEC="",requestedPID="",checkCaption="";
    bool warnIdentity;

    void Remember(string text){
       if(string.IsNullOrWhiteSpace(text))return;
       string line=DateTime.Now.ToString("HH:mm:ss")+"  "+text.Replace("\r","").Replace("\n","  ").Trim();
       if(log.Count>0&&log[log.Count-1].EndsWith("  "+text.Replace("\r","").Replace("\n","  ").Trim(),StringComparison.Ordinal))return;
       log.Add(line);
       if(log.Count>200)log.RemoveAt(0);
    }
    Bitmap Icon(string name){
       Bitmap img;
       if(!icons.TryGetValue(name,out img)){
          using(var s=typeof(ResidentHost).Assembly.GetManifestResourceStream("ui."+name+".png")){
             if(s!=null)using(var raw=Image.FromStream(s))icons[name]=img=new Bitmap(raw);
          }
       }
       return img;
    }
    static bool HasReadInfo(Data d){
       object v;
       return d!=null&&d.TryGetValue("readInfo7",out v)&&!String.IsNullOrWhiteSpace(v as string);
    }
    static string ReadTitle(Data d){
       object v;
       return d!=null&&d.TryGetValue("readTitle7",out v)&&!String.IsNullOrWhiteSpace(v as string)?(string)v:"读数";
    }
    void ShowNote(string title,string detail){
       MessageBox.Show(host,detail??"",String.IsNullOrWhiteSpace(title)?"操作说明":title,MessageBoxButtons.OK,MessageBoxIcon.Information);
    }
    void RunLog(){
       using(var f=new Form{Text="运行日志  ·  "+titles[Array.IndexOf(games,game)],StartPosition=FormStartPosition.CenterParent,
          ClientSize=new Size(630,410),MinimizeBox=false,ShowInTaskbar=false,BackColor=Color.White,Padding=new Padding(20)}){
          var t=new TextBox{Font=Face(14),Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,
             BackColor=Color.White,ForeColor=Skin.C(0x20252e),Dock=DockStyle.Fill,BorderStyle=BorderStyle.None,
             Text=log.Count==0?"暂无运行日志。":String.Join(Environment.NewLine,log)};
          f.Controls.Add(t);
          f.Shown+=(s,e)=>{t.Select(t.TextLength,0);t.ScrollToCaret();};
          f.ShowDialog(host);
       }
    }
    void ShowEmulatorMenu(){
       if(emuMenu!=null||busy||exitPending)return;
       var menu=new ContextMenuStrip{Name="emuMenu7",ShowImageMargin=false,Font=Face(14)};
       emuMenu=menu;
       string bound=CanPlay?ResidentHost.LocalGamePath7(game):"";
       var pick=new ToolStripMenuItem("选择本地游戏文件…"){Name="selectLocalGame7",Enabled=CanPlay&&!live&&!busy&&!exitPending&&!host.moving};
       pick.Click+=(s,e)=>Command("action","selectLocalGame7");
       var view=new ToolStripMenuItem(bound.Length>0?"查看当前游戏路径 · "+Path.GetFileName(bound):"查看当前游戏路径（未绑定）"){Name="viewLocalGame7",Enabled=CanPlay};
       view.Click+=(s,e)=>Command("action","viewLocalGame7");
       var keys=new ToolStripMenuItem("键位对照"){Name="keysGuide7"};
       keys.Click+=(s,e)=>KeysGuide();
       menu.Items.Add(pick);
       menu.Items.Add(view);
       menu.Items.Add(new ToolStripSeparator());
       menu.Items.Add(keys);
       menu.Closed+=(s,e)=>{
          if(emuMenu==menu)emuMenu=null;
          if(!IsDisposed&&IsHandleCreated&&!Disposing)BeginInvoke(new Action(menu.Dispose));else menu.Dispose();
       };
       try{menu.Show(this,new Point(emuBox.Left,emuBox.Top-2),ToolStripDropDownDirection.AboveRight);}
       finally{if(emuMenu==menu&&!menu.Visible){emuMenu=null;menu.Dispose();}}
    }
    void KeysGuide(){
       ShowNote("第七世代 · 键位对照",
          "方向与摇杆\r\n  I / J / K / L    类比摇杆（按住 Shift 慢走）\r\n  ↑ / ↓ / ← / →    十字键（骑行登录）\r\n\r\n"+
          "功能键\r\n  X    确定 (A)        Z    返回 (B)\r\n  S    菜单 (X)        A    道具 / 投球 (Y)\r\n  Q / W    L / R       Enter / Back    START / SELECT\r\n  空格    按住加速      下屏支持鼠标点击触摸\r\n\r\n"+
          "乱数快捷键\r\n  F6    暂停 / 继续游戏\r\n  F7    单帧推进\r\n  F8    读取当前位置");
    }

    // The result table records verified game data. Even with the same
    // PID draw, a different event origin can give a different EC.
    void CaptureChoice(Data d){
       requestedEC=requestedPID=checkCaption="";
       warnIdentity=false;
       if(observed||selected<0||selected>=count)return;
       var cols=(string[])d["labels"];
       var row=((Func<int,ListViewItem>)d["row"])(selected);
       int ec=Array.IndexOf(cols,"EC"),pid=Array.IndexOf(cols,"PID");
       if(ec<0||pid<0||Math.Max(ec,pid)>=row.SubItems.Count)return;
       requestedEC=row.SubItems[ec].Text;requestedPID=row.SubItems[pid].Text;
    }
    void ShowCheck(Data d,string[] cols){
       if(!observed){checkCaption="";warnIdentity=false;return;}
       if(cols.Length<8||cols[3]!="闪光"||cols[5]!="PID"||cols[6]!="EC")return;
       if(cols[7]=="核对"){
          var names=(string[])cols.Clone();names[7]="数据校验";d["labels"]=names;
       }
       if(busy||count==0||checkCaption.Length>0)return;
       var get=(Func<int,ListViewItem>)d["row"];
       for(int i=0;i<count;i++){
          var row=get(i);
          if(row==null||row.SubItems.Count<8||row.SubItems[3].Text!="★")continue;
          string ec=row.SubItems[6].Text,pid=row.SubItems[5].Text;
          if(requestedEC.Length>0&&ec!=requestedEC){
             warnIdentity=true;
             checkCaption="其他闪光，已保留   ·   所选 EC "+requestedEC+"   ·   实遇 "+ec;
          }else if(requestedPID.Length>0&&pid!=requestedPID){
             warnIdentity=true;
             checkCaption="其他闪光，已保留   ·   所选 PID "+requestedPID+"   ·   实遇 "+pid;
          }else{
             string msg=(string)d["status"]??"";
             bool byRow=requestedPID.Length>0||requestedEC.Length>0;
             bool compared=cols[7]=="所选比对";
             string verdict=row.SubItems[7].Text;
             bool checkedRoll=cols.Length>24&&cols[24]=="数据核对"&&row.SubItems.Count>24&&row.SubItems[24].Text=="已核实";
             warnIdentity=!msg.Contains("命中并复核")||
                (compared&&(!checkedRoll||verdict!=(byRow?"符合所选":"按范围")));
             checkCaption=(warnIdentity?"已保留闪光，请核对":"闪光已复核")+"   ·   PID "+pid+"   ·   EC "+ec;
          }
          break;
       }
    }
    void FormatSelection(Data d,string[] cols){
       selectedLine1=selectedLine2="";
       if(selected<0||selected>=count||cols==null)return;
       var item=((Func<int,ListViewItem>)d["row"])(selected);
       if(item==null||item.SubItems.Count==0)return;
       Func<string,string> col=name=>{
          int i=Array.IndexOf(cols,name);
          return i>=0&&i<item.SubItems.Count?item.SubItems[i].Text:"";
       };
       if(page==3){
          string show=col("显示 ID"),t=col("表 ID"),s=col("里 ID"),tsv=col("TSV"),trv=col("TRV"),adv=col("推进");
          selectedLine1="显示 "+show+"     表 "+t+"     里 "+s+"     TSV "+tsv;
          selectedLine2="推进 "+adv+(trv.Length>0?"     TRV "+trv:"");
          return;
       }
       string sp=col("宝可梦"),nat=col("性格"),pid=col("PID"),ec=col("EC"),sh=col("闪光");
       string[] st={"HP","攻击","防御","特攻","特防","速度"};
       string ivs=String.Join("   ",st.Select(k=>k+" "+col(k)).Where(x=>!x.EndsWith(" ",StringComparison.Ordinal)));
       if(sp.Length>0||pid.Length>0){
          selectedLine1=(sh=="★"?"★ ":"")+sp+(nat.Length>0?"    "+nat:"")+(pid.Length>0?"     PID  "+pid:"")+(ec.Length>0?"     EC  "+ec:"");
          selectedLine2=ivs.Length>0?ivs:String.Join("   ·   ",item.SubItems.Cast<ListViewItem.ListViewSubItem>().Take(6).Select(x=>x.Text));
       }else{
          selectedLine1=String.Join("   ·   ",item.SubItems.Cast<ListViewItem.ListViewSubItem>().Take(5).Select(x=>x.Text));
       }
    }

    bool editing,busy;
    readonly bool linked;
    bool live,held,asking;
    volatile bool exitPending;
    bool CanPlay{get{return linked&&(game=="US"||game=="UM");}}
    int checkingExit;
    System.Threading.Tasks.Task<Assembly> runtime;
    IDisposable RequestConsole(){
       if(host.InvokeRequired||IsDisposed||host.ExitRequested||host.Active!=module||host.moving)
          throw new InvalidOperationException("请回到七代页面，等切换结束后再打开游戏。");
       var lease=ConsoleLease.Acquire(7);
       try{
          // Begin the same full module verification a Gen 6 request would
          // use, on the UI dispatcher. Wait only on the engine thread.
          runtime=host.Warm(6);
          return lease;
       }catch{lease.Dispose();throw;}
    }
    string PrepareRuntime(){
       if(!host.InvokeRequired||Thread.CurrentThread.GetApartmentState()!=ApartmentState.STA||
          ConsoleLease.Owner!=7||runtime==null)
          throw new InvalidOperationException("尚未取得七代游戏运行许可。");
       var code=runtime.GetAwaiter().GetResult();
       // Seven can be first. Set up the same data root before the native
       // loader runs, even when the Gen 6 workspace does not exist yet.
       if(!String.IsNullOrWhiteSpace(QA))
          code.GetType("SuiteLibrary",true).GetMethod("Configure",BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public).Invoke(null,null);
       var core=code.GetType("NativeRuntime",true);
       core.GetMethod("Initialize",BindingFlags.Public|BindingFlags.Static).Invoke(null,null);
       string path=(string)core.GetField("DirectoryPath",BindingFlags.Public|BindingFlags.Static).GetValue(null);
       if(ConsoleLease.Owner!=7||String.IsNullOrEmpty(path)||!Path.IsPathRooted(path)||
          !File.Exists(Path.Combine(path,"libzstd.dll")))
          throw new InvalidDataException("共用运行库未完成校验（缺少 libzstd.dll）。");
       return path;
    }
    int page,selected=-1,count,over=-1,w,h;
    int revision,rendered=-1;
    Size renderedSize;
    float unit=1;
    internal SeventhOptions(ResidentHost owner,Module m,Assembly code){
       host=owner;module=m;Name="Gen7";Dock=DockStyle.Fill;Visible=false;
       DoubleBuffered=true;BackColor=Skin.C(0xf6f6f5);
       var connect=code.GetType("ShinyPilot.Gen7.Workbench7",true).GetMethod("Connect");
       adapter=(Func<string,object,object>)connect.Invoke(null,new object[]{new Action(Changed)});
       // Opening the workbench alone does not start a game.
       string store=Path.Combine(String.IsNullOrEmpty(QA)?Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData):QA,"ShinyPilot7");
       linked=Object.Equals(adapter("host",new Data{
          {"owner",owner},{"store",store},{"lease",new Func<IDisposable>(RequestConsole)},{"native",new Func<string>(PrepareRuntime)}
       }),true);
       Remember("第七世代就绪");
    }
    void Changed(){
       Interlocked.Increment(ref revision);
       if(exitPending)CheckEnd();
       host.WorkbenchChanged(module);
    }
    protected override void OnSizeChanged(EventArgs e){
       base.OnSizeChanged(e);
       if(host!=null&&!IsDisposed)host.WorkbenchChanged(module);
    }
    protected override void Dispose(bool disposing){
       if(disposing){
          SetStationPhoto("");
          if(ballMenu!=null){ballMenu.Dispose();ballMenu=null;}
          if(emuMenu!=null){emuMenu.Dispose();emuMenu=null;}
          foreach(var cover in covers)if(cover!=null)cover.Dispose();
          foreach(var icon in icons.Values)if(icon!=null)icon.Dispose();
          icons.Clear();
          if(adapter!=null)adapter("dispose",null);
          if(tips!=null)tips.Dispose();
          if(faces!=null){foreach(var f in faces.Values)f.Dispose();faces.Clear();}
       }
       base.Dispose(disposing);
    }
    static bool Flag(Data values,string name){
       object value;
       return values.TryGetValue(name,out value)&&Object.Equals(value,true);
    }
    bool CanUse(Data d,string key){
       return ((Data[])d["actions"]).Any(b=>(string)b["key"]==key&&Flag(b,"enabled"));
    }
    // Ball choices are inventory item IDs from this paused battle, not
    // entries in the trainer's original save. The adapter owns all inputs.
    static T BallField<T>(Data d,string key,T fallback){
       object v;
       return d!=null&&d.TryGetValue(key,out v)&&v is T?(T)v:fallback;
    }
    sealed class Pocket {
       internal readonly string[] values,labels;
       internal readonly string id,stamp;
       internal readonly int index;
       internal readonly bool choose,ready;
       internal Pocket(Data d){
          id=BallField(d,"ballKind","");
          stamp=BallField(d,"catchKey","");
          values=BallField(d,"ballValues",noBalls);
          labels=BallField(d,"ballOptions",noBalls);
          index=Array.IndexOf(values,id);
          bool valid=BallField(d,"task",-1)==0&&Flag(d,"live")&&Flag(d,"paused")&&!Flag(d,"busy")&&
             !Flag(d,"closing")&&stamp.Length!=0&&values.Length>0&&values.Length==labels.Length&&
             values.All(v=>!String.IsNullOrEmpty(v))&&labels.All(t=>!String.IsNullOrEmpty(t))&&values.Distinct().Count()==values.Length;
          choose=valid&&Flag(d,"ballEnabled");
          ready=valid&&index>=0&&Flag(d,"oneClickCatch");
       }
       static readonly string[] noBalls=new string[0];
       internal bool Same(Pocket p){
          return p!=null&&stamp.Length!=0&&stamp==p.stamp&&id==p.id&&
             values.SequenceEqual(p.values)&&labels.SequenceEqual(p.labels);
       }
    }
    Pocket shownPocket;
    ContextMenuStrip ballMenu;
    void CatchButtons(Data d){
       Pocket p=shownPocket=new Pocket(d);
       string reason=BallField(d,"catchHint","");
       string current=(p.choose||p.ready)&&p.index>=0?p.labels[p.index]:"选择球种";
       string label=current.Split(new[]{'×','（','('},2)[0].Trim();
       if(reason.Length==0)reason=!CanPlay?"本版本暂不支持启动。":!live?"打开游戏后，在单只野生战斗中投球。":"在野生战斗菜单按 F8 读取。每次投一球。";
       Button("ballKind",label,0,0,100,33,0xffffff,CanPlay&&live&&p.choose,"dropdown");
       drawing.buttons.Last()["tip"]=p.index>=0&&p.choose?current:reason;
       Button("oneClickCatch","一键捕捉",0,0,137,33,0xffcf42,CanPlay&&live&&p.ready);
       drawing.buttons.Last()["tip"]=p.ready?"回档变帧自动捕捉，直至成功或点击停止（净耗 1 球）。":reason;
    }
    bool CheckPocket(Pocket before,bool pick){
       if(IsDisposed||Disposing||!Visible||!host.Enabled||host.ExitRequested||host.Active!=module||host.moving||
          exitPending||asking||!CanPlay||busy||page!=0||!live||before==null||!before.Same(shownPocket))return false;
       var current=new Pocket((Data)adapter("state",null));
       return before.Same(current)&&(pick?current.choose:current.ready);
    }
    object CatchCommand(string command){
       bool pick=command=="ballKind";
       var shown=shownPocket;
       if(ballMenu!=null||!CheckPocket(shown,pick))return false;
       if(pick){
          var menu=new ContextMenuStrip{Name="ballMenu7",ShowImageMargin=false,ShowCheckMargin=true,Font=Face(14)};
          ballMenu=menu;
          bool valid=true;
          for(int i=0;i<shown.values.Length;i++){
             string id=shown.values[i];
             var entry=new ToolStripMenuItem(shown.labels[i]){Name="ball7_"+id,Checked=id==shown.id};
             entry.Click+=(s,e)=>{
                if(!valid||menu.IsDisposed||!CheckPocket(shown,true))return;
                valid=false;
                Edit("ballKind",id);Changed();
             };
             menu.Items.Add(entry);
          }
          menu.Closed+=(s,e)=>{
             if(e.CloseReason!=ToolStripDropDownCloseReason.ItemClicked)valid=false;
             if(ballMenu==menu)ballMenu=null;
             if(!IsDisposed&&IsHandleCreated&&!Disposing)BeginInvoke(new Action(menu.Dispose));else menu.Dispose();
          };
          var box=WildButtonBox(ClientSize,true);
          try{menu.Show(this,new Point(box.Left,box.Top-2),ToolStripDropDownDirection.AboveRight);}
          finally{if(ballMenu==menu&&!menu.Visible){ballMenu=null;menu.Dispose();}}
          return true;
       }
       if(!CheckPocket(shown,false))return false;
       return adapter("action","oneClickCatch");
    }
    bool ConfirmEnd(){
       if(asking)return false;
       asking=true;
       try{
          return MessageBox.Show(host,"要关闭第七世代游戏吗？\r\n\r\n还没在游戏内保存并导出的进度可能丢失。需要保留进度时，请先取消，保存并导出。","关闭第七世代游戏",
             MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
       }finally{asking=false;}
    }
    // The adapter can finish closing on its own STA. Never destroy a
    // loaded core or wait for that thread on the message pump.
    void EndPage(){
       if(exitPending||asking)return;
       var d=(Data)adapter("state",null);
       if(Flag(d,"busy"))return;
       if(!Flag(d,"closing")){
          if(Flag(d,"live")&&!ConfirmEnd())return;
          if(Object.Equals(adapter("close",null),true)){
             if(linked&&ConsoleLease.Owner==7)throw new InvalidOperationException("七代游戏未完全关闭，请稍后重试。");
             Dispose();return;
          }
       }
       exitPending=true;
       CheckEnd();
    }
    void CheckEnd(){
       if(!exitPending||!host.IsHandleCreated||Interlocked.Exchange(ref checkingExit,1)!=0)return;
       try{host.BeginInvoke(new Action(()=>{
          Interlocked.Exchange(ref checkingExit,0);
          if(!exitPending||host.IsDisposed||IsDisposed||host.Page(7)!=module)return;
          try{
             var d=(Data)adapter("state",null);
             if(Flag(d,"busy")||Flag(d,"closing")&&Flag(d,"live"))return;
             if(!Flag(d,"live")&&ConsoleLease.Owner!=7&&Object.Equals(adapter("close",null),true)){
                exitPending=false;
                Dispose();return;
             }
             // A failed unload leaves the same session available. No
             // automatic retry and no second unsaved-data dialog.
             exitPending=false;
             if(host.closingPage==7)host.closingPage=0;
             host.WorkbenchChanged(module);
          }catch(Exception e){
             exitPending=false;
             if(host.closingPage==7)host.closingPage=0;
             host.Report(e);
          }
       }));}catch(InvalidOperationException){Interlocked.Exchange(ref checkingExit,0);}
    }
    internal string Event(string op,string value){
       if(IsDisposed)return "";
       switch(op){
          case "nav":return (region=="JP"?"jp":"us")+":"+page+":"+Array.IndexOf(games,game);
          case "live":return linked&&(Flag(DataState(),"live")||ConsoleLease.Owner==7)?"1":"";
          case "busy":return Flag(DataState(),"busy")?"1":"";
          case "closing":return exitPending?"1":"";
          case "stop":return CanUse(DataState(),"stop")&&Object.Equals(adapter("action","stop"),true)?"1":"";
          case "leave":
             if(ballMenu!=null)ballMenu.Close();
             if(emuMenu!=null)emuMenu.Close();
             return !exitPending&&!asking&&Object.Equals(adapter("leave",null),true)?"":"请先停止七代任务或等写入完成。";
          case "enter":adapter("enter",null);Changed();break;
          case "save":
             if(live||busy||exitPending||ConsoleLease.Owner==7)return "请先保存并关闭当前七代游戏，再导入其他存档。";
             return Object.Equals(adapter("import",value),true)?"":"未能打开存档。";
          case "close":EndPage();break;
       }
       return "";
    }
    internal object Command(string op,object value){
       if(IsDisposed)return null;
       if(op=="state")return DataState();
       if(exitPending||asking||host.closingPage==7)return null;
       if(op=="key"){
          var k=(Keys)(int)value;
          if(k==(Keys.Control|Keys.O)){Import();return true;}
          if(k==Keys.F1){Guide();return true;}
          return false;
       }
       if(op=="escape"){Focus();return null;}
       if(op=="inputFocus"&&page==3){
          string key=value as string;
          string current=key=="tid"||key=="sid"?key:"";
          if(editingId!=current){editingId=current;Changed();}
          return null;
       }
       if((op=="action"&&Object.Equals(value,"search"))||op=="enterRange"||op=="empty"){
          var snapshot=DataState();
          if(!live||!CanPlay||!held||!CanUse(snapshot,"search"))return false;
       }
       if(op=="action"){
          string command=(string)value;
          if(command=="ballKind"||command=="oneClickCatch")return CatchCommand(command);
          if(command=="lookup7")return StationLookup();
          if(command=="guide7")return ShowStation();
          if(command=="note7"){ShowNote("停手要求",note);return true;}
          if(command=="log7")return false;
       if(command=="idModeShow7"){idMode7=0;Edit("tid","");Edit("sid","");Edit("tsv","");Changed();return true;}
       if(command=="idModePair7"){idMode7=1;Edit("showId","");Changed();return true;}
       if(command=="lockTid7"){lockTid7=!lockTid7;Changed();return true;}
       if(command=="lockSid7"){lockSid7=!lockSid7;Changed();return true;}
       if(command=="solveTsv7"){SolveTsv16();return true;}
       if(command=="placeRegion7"){OpenPlacePicker7(false);return true;}
       if(command=="placePattern7"){OpenPlacePicker7(true);return true;}
          if(command=="selectLocalGame7"){
             if(!CanPlay||live||busy||exitPending||host.moving)return false;
             if(host.SelectLocalGame7(game)){Changed();return true;}
             return false;
          }
          if(command=="viewLocalGame7"){
             string label=titles[Array.IndexOf(games,game)];
             if(!CanPlay){ShowNote("本地游戏本体",label+" 暂不支持启动，可查看存档资料。");return true;}
             string bound=ResidentHost.LocalGamePath7(game);
             ShowNote("本地游戏本体",bound.Length>0?label+" 已绑定本地游戏本体：\r\n\r\n"+bound:
                "尚未绑定 "+label+" 本地游戏本体。\r\n\r\n点底栏「3DS Azahar ▾」→「选择本地游戏文件…」，或打开游戏时直接选择并记住。");
             return true;
          }
          if(command=="readInfo7"){
             // Read fresh values when the user clicks. Never reopen a cached
             // trainer snapshot after a frame step or control handoff.
             var current=(Data)adapter("state",null);
             object value7,title7;
             if(Flag(current,"busy")||!current.TryGetValue("readInfo7",out value7)||String.IsNullOrWhiteSpace(value7 as string))return false;
             string title=current.TryGetValue("readTitle7",out title7)?title7 as string:null;
             MessageBox.Show(host,(string)value7,title??"读数",MessageBoxButtons.OK,MessageBoxIcon.Information);
             return true;
          }
          if(command=="clearRow7"){
             DataState();
             if(!CanClearRow)return false;
             return adapter("select",-1);
          }
          if(command=="saves"||command=="import"){Import();return null;}
          if(command=="showGame"){
             var d=DataState();
             if(!CanPlay||!live||!CanUse(d,"showGame"))return false;
             return adapter("action","showGame");
          }
          if(command=="open"||command=="manual"||command=="export"||command=="game"||
             command=="read"||command=="run"||command=="closeGame"){
             var d=DataState();
             if(!CanPlay||busy||!CanUse(d,command)||(command=="open"?live:!live))return false;
             if(command=="closeGame"&&(!ConfirmEnd()||!CanUse((Data)adapter("state",null),command)))return false;
             if(command=="run"&&page==3&&Flag(d,"newTrainer7")){
                string[] plan;
                if(plans.TryGetValue(game+":"+region,out plan)&&plan.Length>=4&&plan[3].Length!=0)
                   return adapter("runId7",new[]{game,region,(string)d["version"],((int)d["selected"]).ToString(),plan[2],plan[3]});
                return adapter("action","run");
             }
             if(command=="run"&&page==0){
                object text;
                var field=Find("place");
                if(field!=null&&field.TryGetValue("confirmArea7",out text)){
                   object stamp=d["version"],picked=d["selected"];
                   if(MessageBox.Show(host,(string)text,"确认野生地点",MessageBoxButtons.YesNo,MessageBoxIcon.Question,
                       MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return false;
                   d=DataState();
                   if(page!=0||!live||busy||exitPending||!Object.Equals(stamp,d["version"])||
                      !Object.Equals(picked,d["selected"])||!CanUse(d,command))return false;
                }
             }
             if(command=="run")CaptureChoice(d);
             return adapter("action",command);
          }
          if(command=="settings"||command=="filters"){if(page==3)Guide();else MoreOptions();return null;}
          if(command=="help"){Guide();return null;}
          if(command=="status"){
             MessageBox.Show(host,(string)DataState()["status"],"运行提示",MessageBoxButtons.OK,MessageBoxIcon.Information);
             return null;
          }
          if(command=="nameOptions"){PlanTrainer();return null;}
          if(command=="anyTid"||command=="anySid"){ToggleNumber(command=="anyTid"?"tid":"sid");return null;}
          if(command=="shiny"||command=="charm"){
             var f=Find(command);if(f!=null&&(bool)f["enabled"])Edit(command,(string)f["value"]=="1"?"0":"1");return null;
          }
          if(command!=null&&command.Length==4&&command.StartsWith("tab",StringComparison.Ordinal)){
             Edit("task",command.Substring(3));return null;
          }
       }
       if(op=="enterRange")Focus();
       return adapter(op,value);
    }
    void Import(){
       if(Flag(DataState(),"busy")||live||exitPending||ConsoleLease.Owner==7||!CanUse(state,"import"))return;
       using(var dialog=new OpenFileDialog{Title="导入游戏内存档",Filter="游戏存档|main;*.main;*.sav;*.dsv|所有文件|*.*",Multiselect=false})
          if(dialog.ShowDialog(host)==DialogResult.OK)host.RouteSave(dialog.FileName);
    }
    void Guide(){
       if(!CanPlay){
          MessageBox.Show(host,"《太阳》和《月亮》支持原生 Azahar 窗口启动与存档读数查看；自动化刷闪目前仅对《究极之日》《究极之月》完整开放，避免套用不兼容地址。\r\n\r\n如需完整自动化刷闪，请选择《究极之日》或《究极之月》。","七代版本说明",MessageBoxButtons.OK,MessageBoxIcon.Information);
          return;
       }
       if(page==3){
          MessageBox.Show(host,"开局刷表里 ID 会独立开启新游戏，不改动已有存档。\r\n\r\n"+
             "先选好语言、主机地区、性别、形象与主角名，设定目标显示 ID 或表里 ID / TSV，点击「打开游戏」或自动刷号即可开始。\r\n\r\n"+
             "命中目标 ID 并核对无误后，工具会自动推进至首个可保存地图并执行游戏内保存、重读核验后暂停，由你接手或手动导出。","七代表里 ID",MessageBoxButtons.OK,MessageBoxIcon.Information);
          return;
       }
          MessageBox.Show(host,"究极之日 / 究极之月（1.0.15.5）\r\n\r\n"+
             "导入游戏内保存的 main 存档后会自动打开原生 Azahar 窗口并进入地图；六、七代共用原生模拟器，换代前请先保存进度并关闭当前游戏。\r\n\r\n"+
             "到达草丛、水面、钓点、寄放屋或定点站位后，按 F8 读取当前位置并自动生成预测列表，选中目标行后点击「刷选中目标」即可执行。遇到其他未选中的闪光会自动按未命中回档继续，仅在命中已选目标后停手并自动生成正式备份与闪光记录。\r\n\r\n"+
             "「野生刷闪」页右下提供一键捕捉：进入单只野生战斗指令菜单后按 F8 读取，选好背包已有球种即可自动回档变帧捕捉（净消耗 1 球）。\r\n\r\n"+
             "钓鱼已开放全阿罗拉普通钓点与水花钓点：面向钓点等黄色 A 标志出现后按 F8 读取并选中目标行执行。\r\n\r\n"+
             "孵蛋页支持根据寄放屋蛋种子规划领拒路线、自动领蛋核验，正式领到目标蛋后将弹窗询问是否立即一键孵化。\r\n\r\n"+
             "默认热键：F6 暂停/继续、F7 单帧、F8 读取、F9 开始、F10 停止、F11 模拟器全屏（均可在设置中自定义）。","七代操作说明",MessageBoxButtons.OK,MessageBoxIcon.Information);
    }
    void Edit(string key,string value){if(!editing&&!busy)adapter("edit",new[]{key,value});}
    Data Find(string name){return fields.FirstOrDefault(f=>(string)f["key"]==name);}
    int X(int n){return (int)Math.Round(n*unit);}
    Rectangle R(int x,int y,int width,int height){return Rectangle.FromLTRB(X(x),X(y),X(x+width),X(y+height));}
    Font Face(int size,bool bold=false){
       int px=Math.Max(10,X(size)),id=bold?-px:px;
       Font face;if(!faces.TryGetValue(id,out face))faces[id]=face=new Font("Microsoft YaHei UI",px,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
       return face;
    }
    DataStateBuilder drawing;
    sealed class DataStateBuilder{
       internal readonly List<Data> inputs=new List<Data>(),buttons=new List<Data>();
       internal readonly HashSet<string> visible=new HashSet<string>();
    }
    bool CanClearRow {get{return live&&!busy&&!observed&&selected>=0&&selected<count;}}
    void RangeRow(int top){
       var f=Find("range");if(f==null)return;
       labels.Add(new KeyValuePair<string,Rectangle>("搜索范围（次）",R(53,top,163,40)));
       var r=R(221,top,148,40);
       int tall=Math.Min(r.Height-4,Face(15).Height+1);
       var inner=new Rectangle(r.X+X(9),r.Y+(r.Height-tall)/2,r.Width-X(18),tall);
       drawing.inputs.Add(new Data{{"key","range"},{"box",inner},{"outline",r},{"text",(string)f["value"]??""},{"enabled",(bool)f["enabled"]&&!busy},{"max",f.ContainsKey("max")?f["max"]:17}});
    }
    void PrimaryChoice(string id,string[] labelsIn,string[] values,string value,bool enabled){
       Choice(id,labelsIn,values,value,enabled,53,234,316,41,true);
    }
    void MainAction(Data d){
       var offered=(Data[])d["actions"];
       Func<string,Data> act=k=>offered.FirstOrDefault(b=>(string)b["key"]==k);
       Func<string,bool> ok=k=>{var b=act(k);return b!=null&&(bool)b["enabled"];};
       Action<string> copyTip=k=>{var b=act(k);if(b!=null&&b.ContainsKey("tip")&&drawing.buttons.Count>0)drawing.buttons.Last()["tip"]=b["tip"];};
       int top=h-119;
       if(busy){
          bool canStop=ok("stop");
          Button("stop",canStop?"停止":"正在处理",53,top,316,43,canStop?0xb93838:0xffffff,canStop);
          copyTip("stop");
          return;
       }
       if(live&&CanPlay){
          if(held){
             Button("read","读取当前位置",53,top,153,43,0x24262b,ok("read"));copyTip("read");
             Button("manual","恢复手动",216,top,153,43,0xffffff,ok("manual"));copyTip("manual");
          }else{
             Button("read","读取当前位置",53,top,316,43,0xffcf42,ok("read"));copyTip("read");
          }
          return;
       }
       if(CanPlay&&page==3){
          Button("open","打开新游戏",53,top,316,43,0xffcf42,ok("open"));copyTip("open");
          return;
       }
       if(CanPlay&&save.Length>0&&page!=3){
          Button("import","更换存档",53,top-44,316,36,0xffffff,ok("import"),"outline");copyTip("import");
          Button("open","打开游戏",53,top,316,43,0xffcf42,ok("open"));copyTip("open");
          string boundRom=ResidentHost.LocalGamePath7(game);
          if(drawing.buttons.Count>0)drawing.buttons.Last()["tip"]=boundRom.Length>0?
             "已绑定本地游戏："+Path.GetFileName(boundRom)+"（点底栏 3DS Azahar ▾ 可更换）":
             "尚未绑定本地游戏，点击后选择本机 .3ds / .cci / .cxi 并自动记住。";
          return;
       }
       Button("import",save.Length==0?"导入存档":"更换存档",53,top,316,43,0xffcf42,ok("import"));copyTip("import");
    }
    Data DataState(){
       int tick=Volatile.Read(ref revision);
       if(state!=null&&rendered==tick&&ClientSize==renderedSize)return state;
       var d=(Data)adapter("state",null);
       fields=(Data[])d["fields"];page=(int)d["task"];busy=(bool)d["busy"];
       live=linked&&Flag(d,"live");held=live&&Flag(d,"paused");
       count=(int)d["count"];selected=(int)d["selected"];game=(string)d["game"];
       region=(string)d["language"];note=(string)d["hint"]??"";save=(string)d["saveName"]??"";
       if(live)d["status"]=((string)d["status"]??"").Replace("点手动操作","点「恢复手动」");
       if(!CanPlay)note="当前版本暂不支持启动，可查看存档资料。";
       string status=(string)d["status"]??"";
       Remember(status);
       var headers=d["labels"] as string[];
       // Fit all six ID columns on a small display without overriding
       // any widths the player has chosen in table settings.
       if(page==3&&headers!=null&&headers.Length==6)d["widths"]=new[]{78,87,73,73,60,55};
       observed=live&&headers!=null&&headers.Length>0&&headers[0]=="实际推进";
       ShowCheck(d,headers);
       // Live observations arrive one by one. Keep the rows visible while
       // controls and row selection remain locked during an active hunt.
       if(count>0&&(!busy||observed))d["empty"]="";
       FormatSelection(d,headers);
       unit=Math.Max(.4f,Math.Min(1f,Math.Min(ClientSize.Width/1108f,ClientSize.Height/766f)));
       w=(int)Math.Round(ClientSize.Width/unit);h=(int)Math.Round(ClientSize.Height/unit);
       d["unit"]=unit;d["commonHeader"]=true;d["headerHeight"]=X(65);d["genBox"]=R(27,87,138,40);
       d["grid"]=R(435,269,w-486,h-429);d["statusBox"]=R(435,h-155,w-486,38);d["statusLink"]=false;
       d["statusColor"]=warnIdentity||status.Contains("未能")||status.Contains("失败")||status.Contains("锁闪")?0xb23329:0x657082;
       drawing=new DataStateBuilder();frames.Clear();labels.Clear();editing=true;SuspendLayout();
       try{
          if(page!=3)Choice("language",languages,langKeys,region,!busy&&!live,w-156,90,126,34,false);
          for(int i=0;i<4;i++)gamesBox[i]=R(196+i*131,71,121,72);
          SetStationPhoto(page==1?SiteText(d,"stationPhoto7"):"");
          eggBanner="";
          if(page==1){
             editingId="";
             StationPanel(d);
          }else if(page==3){
             IdPanel(d);
          }else if(page==0){
             editingId="";
             Button("help","查看说明",268,190,101,35,0xffffff,!busy,"help");
             var method=Find("method");
             if(method!=null)PrimaryChoice("method",(string[])method["options"],(string[])method["values"],(string)method["value"],(bool)method["enabled"]);
             noteBox=R(53,285,316,59);
             RangeRow(356);
             Check("shiny",53,403,113);
             Button("filters",live?"筛选设置":"筛选条件",271,403,98,34,0xffffff,!busy,"link");
             Row(Find("species"),53,445,316,36);
             Row(Find("place"),53,487,316,36);
             var day=Find("day");
             if(day!=null)Row(day,53,529,316,36);
             if(HasReadInfo(d)&&live)Button("readInfo7",ReadTitle(d),53,569,112,29,0xffffff,!busy,"plain");
          }else{
             editingId="";
             Button("help","查看说明",268,190,101,35,0xffffff,!busy,"help");
             int dot=note.IndexOf(" · ",StringComparison.Ordinal);
             eggBanner=note.Contains("×")&&dot>0?note.Substring(0,dot):(save.Length>0?"根据寄放屋双亲判断":"请先导入寄放屋存档");
             noteBox=R(53,285,316,59);
             RangeRow(356);
             Check("shiny",53,403,113);
             Button("filters",live?"筛选设置":"筛选条件",271,403,98,34,0xffffff,!busy,"link");
             labels.Add(new KeyValuePair<string,Rectangle>("寄放屋",R(53,445,84,36)));
             Row(Find("eggSeed"),53,487,316,36);
             if(HasReadInfo(d)&&live)Button("readInfo7",ReadTitle(d),53,530,112,30,0xffffff,!busy,"plain");
          }
          foreach(var kv in options)kv.Value.Visible=drawing.visible.Contains(kv.Key);
          MainAction(d);

          // Right forecast card actions (aligned with Gen 6 预测卡.cs)
          int right=w-51;
          var offered=(Data[])d["actions"];
          Func<string,Data> act=k=>offered.FirstOrDefault(b=>(string)b["key"]==k);
          Func<string,bool> ok=k=>{var b=act(k);return b!=null&&(bool)b["enabled"];};
          Action<string> copyTip=k=>{var b=act(k);if(b!=null&&b.ContainsKey("tip")&&drawing.buttons.Count>0)drawing.buttons.Last()["tip"]=b["tip"];};
          if(live&&CanPlay){
             if(!busy){
                Button("closeGame","关闭游戏",right-392,190,86,35,0xffffff,ok("closeGame"),"outline");copyTip("closeGame");
                Button("game",held?"继续游戏":"暂停游戏",right-298,190,88,35,0xffffff,ok("game"),"outline");copyTip("game");
                Button("export","一键导出",right-202,190,96,35,0xffffff,ok("export"),"outline");copyTip("export");
             }
             Button("showGame","游戏窗口",right-96,190,96,35,0xffffff,ok("showGame"),"outline");copyTip("showGame");
          }else{
             if(HasReadInfo(d))Button("readInfo7",ReadTitle(d),right-98,190,98,35,0xffffff,!busy,"outline");
          }
          Button("columns","表格设置",right-185,229,92,33,0xffffff,!busy,"outline");
          if(live&&CanPlay){
             bool canRunSelected=selected>=0&&!observed&&ok("run")&&!busy;
             Button("run",page==3?"刷选中 ID":"刷选中目标",right-138,h-106,138,39,0x24262b,canRunSelected);
             copyTip("run");
             if(selected>=0&&!observed&&!busy&&!canRunSelected){
                var runAct=act("run");
                string runTip=runAct!=null&&runAct.ContainsKey("tip")?(string)runAct["tip"]:null;
                if(!string.IsNullOrEmpty(runTip)){
                   d["status"]=runTip;
                   d["statusColor"]=0xb23329;
                }
             }
          }else{
             Button("run",page==3?"刷选中 ID":"刷选中目标",right-138,h-106,138,39,0x24262b,false);
          }
          if(page==0)CatchButtons(d);else shownPocket=null;
          keysBox=Rectangle.Empty;
          emuBox=R(195,h-47,160,38);
          saveBox=HasReadInfo(d)?R(364,h-47,160,38):Rectangle.Empty;
          summaryBox=selected>=0&&selected<count?R(435,h-109,right-148-435,46):Rectangle.Empty;
          d["buttons"]=drawing.buttons.ToArray();d["inputs"]=drawing.inputs.ToArray();
       }finally{drawing=null;editing=false;ResumeLayout(false);}
       tips.SetToolTip(this,note);
       rendered=tick;state=d;renderedSize=ClientSize;Invalidate();
       return d;
    }
    void Button(string key,string label,int x,int y,int width,int height,int color,bool enabled,string kind="button"){
       drawing.buttons.Add(new Data{{"key",key},{"label",label},{"box",R(x,y,width,height)},{"color",color},{"enabled",enabled},{"kind",kind}});
    }
    void Check(string key,int x,int y,int width){
       var f=Find(key);if(f==null)return;
       Button(key,(string)f["label"],x,y,width,34,0xffffff,(bool)f["enabled"],"check");
       drawing.buttons.Last()["on"]=(string)f["value"]=="1";
    }
    // Each edition owns a separate search. A blank predicate means "any".
    // Do not disable the editor while the user is replacing its contents.
    string editingId="";
    int idMode7=1; // 1=表里 ID（默认，与第六世代布局对齐）, 0=六位显示 ID
    bool lockTid7,lockSid7;
    int idGender7=0; // 0=男主角, 1=女主角
    int idLook7=0;   // 0..3 主角形象（4种肤色/发色）
    void SolveTsv16(){
       if(busy)return;
       var fTid=Find("tid");var fSid=Find("sid");var fTsv=Find("tsv");
       string tidStr=fTid!=null?(string)fTid["value"]??"":"";
       string sidStr=fSid!=null?(string)fSid["value"]??"":"";
       string tsvStr=fTsv!=null?(string)fTsv["value"]??"":"";
       int tVal,sVal;
       bool hasT=int.TryParse(tidStr.Trim(),out tVal)&&tVal>=0&&tVal<=65535;
       bool hasS=int.TryParse(sidStr.Trim(),out sVal)&&sVal>=0&&sVal<=65535;
       bool bothLocked=lockTid7&&lockSid7;
       if(hasT&&hasS&&bothLocked)tsvStr=((tVal^sVal)>>4).ToString("D4");
       using(var dlg=new Form{
          Text="筛选 TSV 与 16 组反算候选",
          FormBorderStyle=FormBorderStyle.FixedDialog,StartPosition=FormStartPosition.CenterParent,
          MaximizeBox=false,MinimizeBox=false,AutoScaleMode=AutoScaleMode.None,ClientSize=new Size(440,468),Font=Face(13),BackColor=Color.White
       }){
          var topPanel=new Panel{Dock=DockStyle.Top,Height=76,Padding=new Padding(14,10,14,6),BackColor=Color.White};
          var lbl=new Label{Text="目标 TSV (0–4095)：",Left=14,Top=14,Width=150,Height=26,TextAlign=ContentAlignment.MiddleLeft};
          var box=new TextBox{Left=168,Top=13,Width=96,Height=26,MaxLength=4,Text=tsvStr,Enabled=!bothLocked};
          var applyTsv=new Button{Text="仅设 TSV",Left=276,Top=11,Width=72,Height=30,FlatStyle=FlatStyle.Flat,BackColor=Skin.C(0xffcf42),Enabled=!bothLocked};
          var clearTsv=new Button{Text="不限",Left=354,Top=11,Width=66,Height=30,FlatStyle=FlatStyle.Flat,BackColor=Skin.C(0xf6f6f5),Enabled=!bothLocked};
          var tip=new Label{Left=14,Top=46,Width=408,Height=24,ForeColor=Skin.C(0x657082),Font=Face(12)};
          topPanel.Controls.AddRange(new Control[]{lbl,box,applyTsv,clearTsv,tip});

          var lv=new ListView{Dock=DockStyle.Fill,View=View.Details,FullRowSelect=true,GridLines=true,MultiSelect=false,Font=Face(13)};
          lv.Columns.Add("k",36);lv.Columns.Add("表 ID (TID)",106);lv.Columns.Add("里 ID (SID)",106);lv.Columns.Add("六位显示 ID",130);
          var pickBtn=new Button{Text="选用所选候选（填入表/里 ID）",Dock=DockStyle.Bottom,Height=38,FlatStyle=FlatStyle.Flat,BackColor=Skin.C(0xffcf42),Font=Face(14,true),Enabled=false};

          Action refresh=()=>{
             lv.Items.Clear();pickBtn.Enabled=false;
             if(bothLocked){
                tip.Text="表 ID 与里 ID 均已固定，TSV 为只读："+(hasT&&hasS?((tVal^sVal)>>4).ToString("D4"):"—");
                return;
             }
             if(!lockTid7&&!lockSid7){
                tip.Text="可直接设 TSV 筛选；若需反算 16 组候选，请先勾选固定表 ID 或里 ID 其一。";
                return;
             }
             bool fixedIsTid=lockTid7;
             int fixedVal=fixedIsTid?tVal:sVal;
             bool fixedValid=fixedIsTid?hasT:hasS;
             int tv;
             if(!fixedValid){
                tip.Text="请先在已固定的 "+(fixedIsTid?"表 ID":"里 ID")+" 中填入 0–65535 的整数。";
                return;
             }
             if(!int.TryParse(box.Text.Trim(),out tv)||tv<0||tv>4095){
                tip.Text="已固定 "+(fixedIsTid?"表 ID "+fixedVal.ToString("D5"):"里 ID "+fixedVal.ToString("D5"))+"，输入 TSV (0–4095) 列出全部 16 组候选：";
                return;
             }
             tip.Text="已按 "+(fixedIsTid?"表 ID "+fixedVal.ToString("D5"):"里 ID "+fixedVal.ToString("D5"))+" + TSV "+tv.ToString("D4")+" 反算出全部 16 组候选：";
             for(int k=0;k<16;k++){
                int other=fixedVal^((tv<<4)|k);
                int tid=fixedIsTid?fixedVal:other;
                int sid=fixedIsTid?other:fixedVal;
                uint show=((uint)sid*65536u+(uint)tid)%1000000u;
                lv.Items.Add(new ListViewItem(new[]{k.ToString(),tid.ToString("D5"),sid.ToString("D5"),show.ToString("D6")}){Tag=other});
             }
             if(lv.Items.Count>0){lv.Items[0].Selected=true;pickBtn.Enabled=true;}
          };
          box.TextChanged+=(s,e)=>refresh();
          applyTsv.Click+=(s,e)=>{
             string t=box.Text.Trim();
             int tv;
             if(t.Length>0&&(!int.TryParse(t,out tv)||tv<0||tv>4095)){
                UnifiedSettings.ShowFriendlyError(dlg,"TSV 格式提示","TSV 请输入 0–4095 的整数，或留空表示不限。",false);return;
             }
             Edit("tsv",t);dlg.DialogResult=DialogResult.OK;dlg.Close();
          };
          clearTsv.Click+=(s,e)=>{Edit("tsv","");dlg.DialogResult=DialogResult.OK;dlg.Close();};
          Action pick=()=>{
             if(lv.SelectedItems.Count==0)return;
             int chosen=(int)lv.SelectedItems[0].Tag;
             Edit("tsv",box.Text.Trim());
             Edit(lockTid7?"sid":"tid",chosen.ToString());
             dlg.DialogResult=DialogResult.OK;dlg.Close();
          };
          pickBtn.Click+=(s,e)=>pick();
          lv.ItemActivate+=(s,e)=>pick();
          dlg.Controls.Add(lv);dlg.Controls.Add(topPanel);dlg.Controls.Add(pickBtn);
          refresh();
          dlg.ShowDialog(host);
       }
    }
    void OpenPlacePicker7(bool patterns){
       if(busy)return;
       var d=DataState();
       string area=d.ContainsKey("consoleArea")?(string)d["consoleArea"]:"未设置";
       string pat=d.ContainsKey("consolePattern")?(string)d["consolePattern"]:"未读取";
       string title=d.ContainsKey("consoleTitle")?(string)d["consoleTitle"]:"未设置";
       string currentKey=d.ContainsKey("consoleKey")?(string)d["consoleKey"]:"";
       if(live){
          ShowNote("主机地区与彩粉蝶",area+" · "+title+"\r\n彩粉蝶 · "+pat+"\r\n\r\n新游戏启动后主机地区与花纹已固定。关闭游戏另开新游戏可重新选择。");
          return;
       }
       var raw=adapter("places",null) as string[][];
       if(raw==null||raw.Length==0){
          UnifiedSettings.ShowFriendlyError(host,"主机地区","未能读取 3DS 主机地区列表。",false);return;
       }
       // raw[i]: 0=ConsoleId, 1=Country, 2=Region, 3=Pattern, 4=ConsoleName, 5=Nation, 6=City, 7=Form, 8=CountryEn, 9=CityEn, 10=Aliases
       var ordered=raw.OrderBy(r=>patterns?int.Parse(r[3]):int.Parse(r[0]))
          .ThenBy(r=>int.Parse(r[1])).ThenBy(r=>int.Parse(r[2])).ToArray();
       using(var dlg=new Form{
          Text=patterns?"选择彩粉蝶花纹":"选择主机地区",
          FormBorderStyle=FormBorderStyle.FixedDialog,StartPosition=FormStartPosition.CenterParent,
          MaximizeBox=false,MinimizeBox=false,AutoScaleMode=AutoScaleMode.None,
          ClientSize=new Size(480,500),Font=Face(13),BackColor=Color.White
       }){
          var top=new Panel{Dock=DockStyle.Top,Height=48,Padding=new Padding(10,8,10,6),BackColor=Color.White};
          var group=new ComboBox{Left=10,Top=10,Width=120,DropDownStyle=ComboBoxStyle.DropDownList};
          group.Items.Add("全部主机");
          foreach(var z in raw.Select(r=>r[4]).Distinct())group.Items.Add(z);
          group.SelectedIndex=0;
          var search=new TextBox{Left=138,Top=10,Width=330};
          top.Controls.AddRange(new Control[]{group,search});

          var lb=new ListBox{Dock=DockStyle.Fill,BorderStyle=BorderStyle.FixedSingle,IntegralHeight=false,ItemHeight=26,Font=Face(13)};
          var okBtn=new Button{Text="确定选择",Dock=DockStyle.Bottom,Height=38,FlatStyle=FlatStyle.Flat,BackColor=Skin.C(0xffcf42),Font=Face(14,true)};
          var shown=new List<string[]>();

          Action fill=()=>{
             string g=group.SelectedIndex<=0?"":group.SelectedItem.ToString();
             string q=search.Text.Trim();
             lb.BeginUpdate();lb.Items.Clear();shown.Clear();
             int selIdx=-1;
             foreach(var r in ordered){
                if(g.Length>0&&r[4]!=g)continue;
                string loc=r[5]+(r[6].Length>0?" / "+r[6]:"");
                string display=patterns?(r[7]+" · "+loc+" · "+r[4]):(loc+" · "+r[4]+" · "+r[7]);
                if(q.Length>0){
                   string hay=display+" "+r[8]+" "+r[9]+" "+r[10];
                   if(hay.IndexOf(q,StringComparison.OrdinalIgnoreCase)<0)continue;
                }
                if((r[1]+","+r[2])==currentKey)selIdx=shown.Count;
                shown.Add(r);
                lb.Items.Add(display);
             }
             lb.EndUpdate();
             if(selIdx>=0)lb.SelectedIndex=selIdx;
             else if(lb.Items.Count>0)lb.SelectedIndex=0;
          };
          group.SelectedIndexChanged+=(s,e)=>fill();
          search.TextChanged+=(s,e)=>fill();
          Action commit=()=>{
             if(lb.SelectedIndex<0||lb.SelectedIndex>=shown.Count)return;
             var chosen=shown[lb.SelectedIndex];
             Edit("consolePlace",chosen[1]+","+chosen[2]);
             dlg.DialogResult=DialogResult.OK;dlg.Close();
          };
          okBtn.Click+=(s,e)=>commit();
          lb.DoubleClick+=(s,e)=>commit();
          dlg.Controls.Add(lb);dlg.Controls.Add(top);dlg.Controls.Add(okBtn);
          fill();
          dlg.ShowDialog(host);
       }
    }
    readonly Dictionary<string,string> previousIds=new Dictionary<string,string>();
    readonly Dictionary<string,string[]> plans=new Dictionary<string,string[]>();
    void ToggleNumber(string id){
       DataState();
       var f=Find(id);
       if(busy||page!=3||f==null||!(bool)f["enabled"])return;
       string current=(string)f["value"]??"",token=game+":"+id,previous;
       editingId="";
       if(current.Length!=0){
          previousIds[token]=current;
          Edit(id,"");
       }else{
          Edit(id,previousIds.TryGetValue(token,out previous)?previous:"0");
          host.BeginInvoke(new Action(()=>{
             if(host.IsDisposed||IsDisposed||host.Active!=module||host.moving||busy||page!=3||token!=game+":"+id)return;
             var editor=host.view.Controls.Find(id=="tid"?"trainerID":"secretID",false).FirstOrDefault() as TextBox;
             if(editor!=null&&editor.CanFocus){editor.Focus();editor.SelectAll();}
          }));
       }
    }
    void PlanTrainer(){
       DataState();
       if(!CanPlay||page!=3||busy||asking||host.Active!=module||host.moving||host.ExitRequested)return;
       string title=game,language=region;
       int index=Array.IndexOf(games,title);
       bool inGame=live;
       asking=true;
       try{
          var picked=ResidentNames.Plan(host,language,index,inGame,langKeys,languages,delegate(string code){
             string[] saved;
             return plans.TryGetValue(title+":"+code,out saved)?(string[])saved.Clone():null;
          });
          if(picked==null||host.IsDisposed||IsDisposed||host.Active!=module||host.moving||host.ExitRequested)return;
          DataState();
          if(!CanPlay||page!=3||busy||live!=inGame||game!=title||region!=language||picked.Length!=5||
             picked[1]!=index.ToString()||Array.IndexOf(langKeys,picked[0])<0||picked[3]==null)return;
          if(picked[0]!=language){
             if(inGame||!Object.Equals(adapter("edit",new[]{"language",picked[0]}),true))return;
             DataState();
             if(!CanPlay||live||busy||game!=title||page!=3||region!=picked[0])return;
          }
          string key=title+":"+picked[0];
          if(picked[3].Length==0)plans.Remove(key);else plans[key]=picked;
          Edit("planGender",picked[2]);
          Edit("planName",picked[3]);
          Changed();
       }finally{asking=false;}
    }
    void NumberBox(string id,string label,int top){
       var f=Find(id);if(f==null)return;
       string value=(string)f["value"]??"";
       bool ok=!busy&&(bool)f["enabled"],on=id!="range"&&value==""&&editingId!=id;
       labels.Add(new KeyValuePair<string,Rectangle>(label,R(53,top,id=="range"?163:100,40)));
       if(id!="range"){
          Button(id=="tid"?"anyTid":"anySid","不限",148,top+2,71,36,0xffffff,ok,"check");
          drawing.buttons.Last()["on"]=on;
       }
       var r=R(221,top,148,40);
       int tall=Math.Min(r.Height-4,Face(15).Height+1);
       var inner=new Rectangle(r.X+X(9),r.Y+(r.Height-tall)/2,r.Width-X(18),tall);
       drawing.inputs.Add(new Data{{"key",id},{"box",inner},{"outline",r},{"text",value},{"enabled",ok&&!on},{"max",f["max"]}});
    }
    void IdPanel(Data d){
       Button("help","刷取说明",268,190,101,35,0xffffff,!busy,"help");
       // Mode switcher aligned to Gen 6 left-card geometry (表里 ID default matches Gen 6)
       Button("idModePair7","表里 ID",53,228,154,28,idMode7==1?0xffcf42:0xffffff,!busy,idMode7==1?"button":"outline");
       Button("idModeShow7","六位显示 ID",215,228,154,28,idMode7==0?0xffcf42:0xffffff,!busy,idMode7==0?"button":"outline");

       var fTsv=Find("tsv");
       string tsvStr=fTsv!=null?(string)fTsv["value"]??"":"";
       if(idMode7==0){
          // Mode 1: exact 6-digit Display ID (leading zeros preserved, no wildcards)
          Row(Find("showId"),53,276,316,38,96);
          note=CanPlay?"「六位显示 ID」模式：只接受完整 6 位数字（含前导零），不支持通配符。\n打开新游戏，在起名确认页停在「是」按 F8。":"《太阳》和《月亮》暂不支持启动。";
       }else{
          // Mode 2: Gen 6-identical TID / SID rows + lock checkbox + live TSV / 16-candidate link
          var fTid=Find("tid");var fSid=Find("sid");
          string tidStr=fTid!=null?(string)fTid["value"]??"":"";
          string sidStr=fSid!=null?(string)fSid["value"]??"":"";
          bool tidOk=fTid!=null&&(bool)fTid["enabled"]&&!busy;
          bool sidOk=fSid!=null&&(bool)fSid["enabled"]&&!busy;

          labels.Add(new KeyValuePair<string,Rectangle>("表 ID",R(53,262,92,36)));
          Button("lockTid7","固定",148,264,68,32,0xffffff,tidOk,"check");drawing.buttons.Last()["on"]=lockTid7;
          var rT=R(221,262,148,36);int tall=Math.Min(rT.Height-4,Face(15).Height+1);
          drawing.inputs.Add(new Data{{"key","tid"},{"box",new Rectangle(rT.X+X(9),rT.Y+(rT.Height-tall)/2,rT.Width-X(18),tall)},{"outline",rT},{"text",tidStr},{"enabled",tidOk},{"max",5}});

          labels.Add(new KeyValuePair<string,Rectangle>("里 ID",R(53,302,92,36)));
          Button("lockSid7","固定",148,304,68,32,0xffffff,sidOk,"check");drawing.buttons.Last()["on"]=lockSid7;
          var rS=R(221,302,148,36);
          drawing.inputs.Add(new Data{{"key","sid"},{"box",new Rectangle(rS.X+X(9),rS.Y+(rS.Height-tall)/2,rS.Width-X(18),tall)},{"outline",rS},{"text",sidStr},{"enabled",sidOk},{"max",5}});

          int tVal,sVal;
          if(int.TryParse(tidStr.Trim(),out tVal)&&tVal>=0&&tVal<=65535&&int.TryParse(sidStr.Trim(),out sVal)&&sVal>=0&&sVal<=65535){
             string liveTsv=((tVal^sVal)>>4).ToString("D4");
             if(lockTid7&&lockSid7&&tsvStr!=liveTsv){Edit("tsv",liveTsv);tsvStr=liveTsv;}
             else if(tsvStr.Length==0)tsvStr=liveTsv;
          }
          note=CanPlay?(live?"在起名确认页停在「是」按 F8 读取，再选目标刷号。\n修改条件后自动重筛。":"设置主角名、语言、性别与主机地区。\n点击「打开新游戏」，在起名确认页按 F8。"):"《太阳》和《月亮》暂不支持启动。";
       }

       // Row at y=348: exact Gen 6 主角起名 gold button + TSV link
       Button("nameOptions","主角起名",53,348,151,38,0xffcf42,CanPlay&&!busy);
       drawing.buttons.Last()["tip"]="开局前选择语言、性别和姓名。各语言分别保留计划，姓名留空则手动确认。";
       if(idMode7==1){
          string tsvCaption=tsvStr.Length>0?("TSV "+tsvStr.PadLeft(4,'0')+(lockTid7^lockSid7?" · 16候选":"")):((lockTid7^lockSid7)?"反算 16 候选":"筛选 TSV");
          Button("solveTsv7",tsvCaption,215,348,154,38,0xffffff,!busy,"link");
       }

       // Shared lower card geometry: 100% aligned to Gen 6 任务卡.cs (IdAdvice=395, IdRange=468, NameY=518, Lang/Gender=568, PlaceRow=613)
       noteBox=R(53,395,316,59);
       RangeRow(468);

       string[] plan;
       bool hasPlan=plans.TryGetValue(game+":"+region,out plan)&&plan!=null&&plan.Length>=4&&plan[3].Length>0;
       if(hasPlan)idGender7=plan[2]=="1"?1:0;
       labels.Add(new KeyValuePair<string,Rectangle>("主角",R(53,518,54,40)));
       labels.Add(new KeyValuePair<string,Rectangle>(hasPlan?plan[3]:"未设置",R(106,518,132,40)));
       Choice("idLook7",new[]{"形象 1","形象 2","形象 3","形象 4"},new[]{"0","1","2","3"},idLook7.ToString(),!busy&&!live,242,520,127,34,false);

       // Language & Gender row (y=568, exact Gen 6 positions)
       Choice("idLanguage7",languages,langKeys,region,!busy&&!live,53,568,151,38,false);
       Choice("idGender7",new[]{"男主角","女主角"},new[]{"0","1"},idGender7==1?"1":"0",!busy&&!live,215,568,154,38,false);

       // Console Region & Vivillon Pattern row (y=613, exact Gen 6 PlaceRow positions!)
       string area=d.ContainsKey("consoleArea")?(string)d["consoleArea"]:"未设置";
       string pat=d.ContainsKey("consolePattern")?((string)d["consolePattern"]).Replace("花纹",""):"未读取";
       Button("placeRegion7","主机地区 · "+area+(live?"":" ▾"),53,613,151,31,0xf6f6f5,!busy,"outline");
       Button("placePattern7","彩粉蝶 · "+pat+(live?"":" ▾"),215,613,154,31,0xf6f6f5,!busy,"outline");
    }
    void Row(Data f,int x,int y,int span,int height=36,int titleWidth=-1){
       if(f==null)return;
       string id=(string)f["key"],kind=(string)f["kind"],label=(string)f["label"],value=(string)f["value"]??"";
       bool enabled=(bool)f["enabled"];
       if(id=="species"&&page==0)label="种类";
       else if(id=="place"&&page==0&&String.IsNullOrWhiteSpace(label))label="地点";
       else if(id=="direction"&&page==0)label="方向";
       int title=titleWidth>0?titleWidth:(span<180?53:78);
       labels.Add(new KeyValuePair<string,Rectangle>(label,R(x,y,title,height)));
       x+=title;span-=title;
       if(kind=="choice"){
          Choice(id,(string[])f["options"],(string[])f["values"],value,enabled,x,y,span,height,false);
          return;
       }
       int limit=f.ContainsKey("max")?(int)f["max"]:32;
       var rect=R(x,y,span,height);frames.Add(new KeyValuePair<Rectangle,bool>(rect,enabled));
       int tall=Math.Min(rect.Height-4,Face(15).Height+1);
       var box=new Rectangle(rect.X+X(9),rect.Y+(rect.Height-tall)/2,Math.Max(1,rect.Width-X(18)),tall);
       if(id=="range"||id=="tid"||id=="sid"){
          drawing.inputs.Add(new Data{{"key",id},{"box",box},{"text",value},{"enabled",enabled},{"max",limit}});
          return;
       }
       Control control;
       if(!options.TryGetValue(id,out control)){
          var field=new TextBox{Name=id,AccessibleName=label,BorderStyle=BorderStyle.None,AutoSize=false,ForeColor=Skin.C(0x20252e),BackColor=Color.White};
          field.TextChanged+=(s,e)=>Edit(id,field.Text);
          field.KeyDown+=(s,e)=>{
             if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Command("enterRange",null);}
             if(e.KeyCode==Keys.Escape){e.SuppressKeyPress=true;Focus();}
          };
          control=options[id]=field;Controls.Add(field);
       }
       var entry=(TextBox)control;
       drawing.visible.Add(id);entry.Enabled=enabled;entry.MaxLength=limit;entry.Font=Face(14);entry.Bounds=box;
       entry.BackColor=Skin.C(enabled?0xffffff:0xf6f6f5);
       if(entry.Text!=value)entry.Text=value;
       tips.SetToolTip(entry,value);
    }
    void Choice(string id,string[] labelsIn,string[] values,string value,bool enabled,int x,int y,int width,int height=36,bool highlight=false){
       Control control;
       if(!options.TryGetValue(id,out control)){
          var item=new ChoiceBox7{Name=id};
          item.SelectionChangeCommitted+=(s,e)=>{
             string[] keys;
             if(item.SelectedIndex>=0&&choiceValues.TryGetValue(id,out keys)&&item.SelectedIndex<keys.Length){
                string val=keys[item.SelectedIndex];
                if(id=="idLanguage7")Edit("language",val);
                else if(id=="idLook7"){
                   int lk;if(int.TryParse(val,out lk)&&lk>=0&&lk<=3){idLook7=lk;Edit("look",val);}
                   Changed();
                }else if(id=="idGender7"){
                   idGender7=val=="1"?1:0;
                   string[] p;
                   if(plans.TryGetValue(game+":"+region,out p)&&p!=null&&p.Length>=4)p[2]=val;
                   Edit("planGender",val);
                   Changed();
                }else Edit(id,val);
             }
          };
          control=options[id]=item;Controls.Add(item);
       }
       var picker=(ChoiceBox7)control;
       picker.Highlight=highlight;
       picker.Font=Face(14,highlight);
       var desc=id=="language"||id=="idLanguage7"||id=="idGender7"||id=="idLook7"?null:Find(id);
       picker.AccessibleName=id=="language"||id=="idLanguage7"?"游戏语言":id=="idGender7"?"主角性别":id=="idLook7"?"主角形象":desc!=null?(string)desc["label"]:id;
       drawing.visible.Add(id);choiceValues[id]=values;
       if(!picker.Items.Cast<string>().SequenceEqual(labelsIn)){
          picker.BeginUpdate();
          try{picker.Items.Clear();picker.Items.AddRange(labelsIn);}
          finally{picker.EndUpdate();}
       }
       int index=Array.IndexOf(values,value);
       if(picker.SelectedIndex!=index)picker.SelectedIndex=index;
       picker.Enabled=enabled;
       picker.DropDownWidth=Math.Max(X(width),Math.Min(570,38+(labelsIn.Length==0?30:labelsIn.Max(s=>s.Length))*14));
       var rect=R(x,y,width,height);
       int itemH=Math.Max(14,rect.Height-6);
       if(picker.ItemHeight!=itemH)picker.ItemHeight=itemH;
       picker.SetBounds(rect.X,rect.Y+(rect.Height-picker.Height)/2,rect.Width,picker.Height);
       picker.Invalidate();
       if(index>=0)tips.SetToolTip(picker,labelsIn[index]);
    }
    void MoreOptions(){
       if(busy)return;
       var fShiny=Find("shiny");var fNature=Find("nature");var fGender=Find("gender");
       var fAbility=Find("ability");var fIvs=Find("ivs");var fRange=Find("range");
       var fSpecies=Find("species");
       var spec=new UnifiedFilterForm.Spec{
          OnlyShiny=fShiny==null||((string)fShiny["value"]??"1")=="1",
          ShinyLocked=fShiny!=null&&!(bool)fShiny["enabled"]&&((string)fShiny["value"]??"")=="0",
          ShowSpecies=fSpecies!=null,
          SpeciesOptions=fSpecies!=null?(string[])fSpecies["options"]:new[]{"不限"},
          SpeciesIndex=fSpecies!=null?Math.Max(0,Array.IndexOf((string[])fSpecies["values"],(string)fSpecies["value"]??"")):0,
          ShowGender=fGender!=null,
          GenderOptions=fGender!=null?(string[])fGender["options"]:new[]{"不限"},
          GenderIndex=fGender!=null?Math.Max(0,Array.IndexOf((string[])fGender["values"],(string)fGender["value"]??"")):0,
          ShowAbility=fAbility!=null,
          AbilityOptions=fAbility!=null?(string[])fAbility["options"]:new[]{"不限"},
          AbilityIndex=fAbility!=null?Math.Max(0,Array.IndexOf((string[])fAbility["values"],(string)fAbility["value"]??"")):0,
          ShowRange=fRange!=null,
          ShowHiddenPower=false
       };
       if(fRange!=null){
          string rv=((string)fRange["value"]??"").Trim();
          var rp=rv.Split('-');
          int lo=0,hi=100000;
          if(rp.Length==2){int.TryParse(rp[0].Trim(),out lo);int.TryParse(rp[1].Trim(),out hi);}
          else if(int.TryParse(rv,out hi))lo=0;
          spec.MinAdvance=lo;spec.MaxAdvance=hi;
       }
       if(fNature!=null){
          string nv=(string)fNature["value"]??"";
          foreach(var tok in nv.Split(new[]{',',' '},StringSplitOptions.RemoveEmptyEntries)){
             int idx;if(int.TryParse(tok,out idx)&&idx>=0&&idx<25)spec.Natures[idx]=true;
          }
       }
       if(fIvs!=null){
          var parts=((string)fIvs["value"]??"").Split(new[]{' ','/','\t'},StringSplitOptions.RemoveEmptyEntries);
          for(int i=0;i<Math.Min(6,parts.Length);i++){
             string t=parts[i];if(t=="*")continue;
             var ab=t.Split('-');int a,b;
             if(ab.Length==2&&int.TryParse(ab[0],out a)&&int.TryParse(ab[1],out b)){spec.IvMin[i]=a;spec.IvMax[i]=b;}
             else if(int.TryParse(t,out a)){spec.IvMin[i]=a;spec.IvMax[i]=a;}
          }
       }
       using(var dlg=new UnifiedFilterForm(spec,"筛选条件")){
          dlg.ShowDialog(host);
          if(fShiny!=null&&!spec.ShinyLocked)Edit("shiny",spec.OnlyShiny?"1":"0");
          if(fSpecies!=null){var vals=(string[])fSpecies["values"];if(spec.SpeciesIndex>=0&&spec.SpeciesIndex<vals.Length)Edit("species",vals[spec.SpeciesIndex]);}
          if(fGender!=null){var vals=(string[])fGender["values"];if(spec.GenderIndex>=0&&spec.GenderIndex<vals.Length)Edit("gender",vals[spec.GenderIndex]);}
          if(fAbility!=null){var vals=(string[])fAbility["values"];if(spec.AbilityIndex>=0&&spec.AbilityIndex<vals.Length)Edit("ability",vals[spec.AbilityIndex]);}
          if(fNature!=null){
             var picked=Enumerable.Range(0,25).Where(i=>spec.Natures[i]).Select(i=>i.ToString()).ToArray();
             Edit("nature",picked.Length==0?"":string.Join(",",picked));
          }
          if(fIvs!=null){
             var ivStr=Enumerable.Range(0,6).Select(i=>spec.IvMin[i]==0&&spec.IvMax[i]==31?"*":spec.IvMin[i]==spec.IvMax[i]?spec.IvMin[i].ToString():spec.IvMin[i]+"-"+spec.IvMax[i]);
             Edit("ivs",string.Join(" ",ivStr));
          }
          if(fRange!=null)Edit("range",spec.MinAdvance+"-"+spec.MaxAdvance);
          if(live&&held)Command("enterRange",null);
       }
    }
    void TextOn(Graphics g,string text,Rectangle rect,int px=14,int color=0x20252e,bool bold=false,bool wrap=false,TextFormatFlags align=TextFormatFlags.Left){
       var flags=TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter|align|
           (wrap?TextFormatFlags.WordBreak:TextFormatFlags.SingleLine);
       TextRenderer.DrawText(g,text??"",Face(px,bold),rect,Skin.C(color),flags);
    }
    void Card(Graphics g,Rectangle r,int fill=0xffffff,int outline=0xe5e5e2,int radius=6){
       float d=Math.Max(3,X(radius*2)),x=r.Left+.5f,y=r.Top+.5f,right=r.Right-1.5f,bottom=r.Bottom-1.5f;
       if(r.Width<d+2||r.Height<d+2)return;
       using(var path=new GraphicsPath()){
          path.AddArc(x,y,d,d,180,90);path.AddArc(right-d,y,d,d,270,90);
          path.AddArc(right-d,bottom-d,d,d,0,90);path.AddArc(x,bottom-d,d,d,90,90);path.CloseFigure();
          using(var a=new SolidBrush(Skin.C(fill)))g.FillPath(a,path);
          if(outline>=0)using(var p=new Pen(Skin.C(outline)))g.DrawPath(p,path);
       }
    }
    void PaintHintBox(Graphics g,Rectangle box,string value,bool hot){
       if(box.Width<=0||box.Height<=0)return;
       Card(g,box,hot?0xfff4d3:0xf6f6f5,-1,7);
       var pin=Icon("MapPinmuted");
       if(pin!=null)g.DrawImage(pin,new Rectangle(box.X+X(12),box.Y+X(12),X(17),X(17)));
       string s=(value??"").Trim().Replace("\r","");
       int textColor=s.Contains("锁闪")?0xb23329:0x657082;
       int next=s.IndexOf('\n');
       int limit=Math.Min(s.Length,32);
       if(next>=0)limit=Math.Min(next,limit);
       int maxW=Math.Max(40,box.Width-X(50));
       while(limit>1&&TextRenderer.MeasureText(s.Substring(0,limit),Face(13),Size.Empty,TextFormatFlags.NoPadding|TextFormatFlags.SingleLine).Width>maxW)limit--;
       if(next<0||next>limit){
          next=limit;
          if(limit<s.Length)for(int i=limit-1;i>=Math.Max(6,limit-7);i--){
             if("。，；、！？ ".IndexOf(s[i])>=0){next=i+1;break;}
          }
       }
       string a=s.Substring(0,next),b=s.Substring(next).Replace("\n"," ").Trim();
       int tx=box.X+X(38),tw=Math.Max(40,box.Width-X(48));
       TextOn(g,a,new Rectangle(tx,box.Y+X(b.Length>0?7:18),tw,X(21)),13,textColor);
       if(b.Length>0)TextOn(g,b,new Rectangle(tx,box.Y+X(29),tw,X(21)),13,textColor);
    }
    protected override void OnPaint(PaintEventArgs e){
       base.OnPaint(e);
       if(state==null||w<850)return;
       var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
       g.InterpolationMode=InterpolationMode.HighQualityBicubic;
       g.FillRectangle(Brushes.White,R(0,65,w,85));
       using(var p=new Pen(Skin.C(0xe5e5e2))){
          g.DrawLine(p,0,X(149),Width,X(149));g.DrawLine(p,X(181),X(93),X(181),X(121));
       }
       for(int i=0;i<4;i++){
          var box=gamesBox[i];bool current=games[i]==game;
          if(current||i==over)Card(g,box,current?0xfff4d3:0xf6f6f5,current?0xffb900:0xdddeda);
          Cover(g,box,i);
          VersionSprite.Caption(g,titles[i],R(198+i*131,114,117,25),current,Skin.C(live&&!current?0xaaaeb5:0x20252e));
       }
       // Left & right Gen 6 cards
       Card(g,R(29,173,364,h-228),0xffffff,0xe5e5e2,11);
       Card(g,R(413,173,w-442,h-228),0xffffff,0xe5e5e2,11);
       TextOn(g,taskNames[page],R(52,190,118,35),18,0x20252e,true);
       if(page==2){
          Card(g,R(53,234,316,41),0xfffaed,0xffdf83,6);
          TextOn(g,eggBanner,R(66,234,290,41),14,0x20252e,true);
          TextOn(g,"欧哈纳牧场",R(145,445,224,36),14,0x657082,false,false,TextFormatFlags.Right);
       }
       if(page==1)PaintStation(g);else PaintHintBox(g,noteBox,note,noteHover);
       foreach(var r in frames)Card(g,r.Key,r.Value?0xffffff:0xf6f6f5,0xdddeda,6);
       foreach(var t in labels)TextOn(g,t.Key,t.Value,14);

       // Right card header & status (exact Gen 6 预测卡.cs)
       int right=w-51;
       TextOn(g,observed?"实遇核对":"预测目标",R(435,190,84,35),18,0x20252e,true);
       string nums=count.ToString("N0");
       int countW=Math.Max(34,nums.Length*9+14);
       Card(g,R(521,196,countW,23),0xf6f6f5,-1,4);
       TextOn(g,nums,R(521,195,countW,25),13,0x657082,true,false,TextFormatFlags.HorizontalCenter);
       string context=checkCaption.Length>0?checkCaption:(save.Length==0?"未导入存档":save)+"   ·   "+(observed?"游戏实测":live?"游戏现场":!CanPlay?"暂不支持启动":page==2?"寄放屋":"准备中");
       TextOn(g,context,R(435,229,right-196-435,33),14,warnIdentity?0xa34b05:0x657082,warnIdentity);
       using(var dot=new SolidBrush(Skin.C(busy?0xffb900:live?0x47a279:0xbabec7)))g.FillEllipse(dot,R(right-77,242,7,7));
       string stateText=busy?"运行中":live?(held?"已暂停":"手动操作"):CanPlay?"未启动":"暂不支持";
       TextOn(g,stateText,R(right-68,229,68,33),13,0x657082,false,false,TextFormatFlags.Right);

       if(busy){
          Card(g,R(435,h-119,right-435,4),0xe5e5e2,-1,2);
          Card(g,R(435,h-119,(right-435)/3,4),0xffcf42,-1,2);
       }
       using(var p=new Pen(Skin.C(0xe5e5e2)))g.DrawLine(p,X(435),X(h-112),X(right),X(h-112));

       int available=right-(CanClearRow?256:148)-435;
       if(selectedLine1.Length>0){
          TextOn(g,selectedLine1,R(435,h-109,available,24),14,summaryHover?0x906500:0x20252e,true);
          if(selectedLine2.Length>0)TextOn(g,selectedLine2,R(435,h-86,available,24),13,0x657082);
       }else{
          string instruction=!CanPlay?"本版本可查看存档，暂不支持启动。":
             page==3?(live?"起名确认页按 F8 读取，确认后再按 F8 核对 ID。":"开始新游戏后，在起名确认页选中「是」，先别确认。"):
             page==2?"可查看寄放屋和蛋种子资料，暂不支持现场领蛋。":
             !live?"导入存档后打开游戏，按 F8 读取当前位置。":
             observed?(busy?"正在核对实遇，按停止可保留画面。":"按实遇结果确认，恢复手动后请在游戏内保存。"):
             "按站位提示读取现场，再选择可刷取的目标。";
          TextOn(g,instruction,R(435,h-106,available,40),13,0x657082);
       }

       // Footer (exact Gen 6 Footer() layout)
       int cy=h-28;
       using(var dot=new SolidBrush(Skin.C(0x45a37a)))g.FillEllipse(dot,R(31,cy-3,7,7));
       int gi=Array.IndexOf(games,game),li=Array.IndexOf(langKeys,region);
       string langLabel=li>=0?languages[li]:region;
       string verLabel=(gi>=0?titles[gi]:game)+" · "+langLabel;
       TextOn(g,verLabel,R(47,cy-18,136,36),13,0x657082);
       TextOn(g,"/",R(183,cy-18,12,36),13,0xb6b9be);
       string apiTag="Azahar · "+GraphicsProbe.ApiLabel(host.GetGraphicsApi(7));
       var emuLive=ResidentHost.ActiveEmulatorInfo();
       if(emuLive!=null&&emuLive.ContainsKey("generation")&&emuLive["generation"] is int&&(int)emuLive["generation"]==7&&emuLive.ContainsKey("actualApiName")){
          apiTag="Azahar · "+(emuLive["actualApiName"] as string??"");
       }
       TextOn(g,apiTag+" ▾",R(199,cy-18,136,36),13,emuHover?0x20252e:0x657082);
       string boundFooter=CanPlay?ResidentHost.LocalGamePath7(game):"";
       if(save.Length>0||boundFooter.Length>0){
          TextOn(g,"|",R(338,cy-18,12,36),13,0xb6b9be);
          string rightNote=save.Length>0?save:Path.GetFileName(boundFooter);
          TextOn(g,rightNote,R(352,cy-18,155,36),13,saveHover?0x20252e:0x657082);
       }
    }
    void Cover(Graphics g,Rectangle box,int index){
       if(covers[index]==null){
          using(var data=typeof(ResidentHost).Assembly.GetManifestResourceStream("ui.cart"+coverIcons[index]+".png")){
             if(data!=null)using(var img=Image.FromStream(data))covers[index]=new Bitmap(img);
          }
       }
       var cover=covers[index];
       if(cover!=null){
          VersionSprite.Draw(g,cover,new Rectangle(box.Left,X(74),box.Width,X(114)-X(74)));
          return;
       }
       // Keep older test hosts usable without optional resources.
       int x=box.X+box.Width/2,y=X(94),d=X(index<2?11:13);
       using(var ink=new SolidBrush(Skin.C(index%2==0?0xd68831:0x54639e))){
          g.FillEllipse(ink,x-d,y-d,d*2,d*2);
          if(index%2!=0)using(var cut=new SolidBrush(Skin.C(games[index]==game?0xfff4d3:over==index?0xf6f6f5:0xffffff)))
             g.FillEllipse(cut,x-d/2,y-d-1,d*2-3,d*2-3);
          else using(var pen=new Pen(ink.Color,2))for(int z=0;z<8;z++){
             double t=z*Math.PI/4;
             g.DrawLine(pen,x+(d+2)*(float)Math.Cos(t),y+(d+2)*(float)Math.Sin(t),x+(d+5)*(float)Math.Cos(t),y+(d+5)*(float)Math.Sin(t));
          }
       }
    }
    protected override void OnMouseMove(MouseEventArgs e){
       base.OnMouseMove(e);
       int n=busy||live?-1:Array.FindIndex(gamesBox,r=>r.Contains(e.Location));
       bool nh=!busy&&noteBox.Contains(e.Location);
       bool kh=keysBox.Contains(e.Location);
       bool eh=!busy&&emuBox.Contains(e.Location);
       bool sh=!busy&&!saveBox.IsEmpty&&saveBox.Contains(e.Location);
       bool smh=!busy&&!summaryBox.IsEmpty&&summaryBox.Contains(e.Location);
       if(n!=over||nh!=noteHover||kh!=keysHover||eh!=emuHover||sh!=saveHover||smh!=summaryHover){
          over=n;noteHover=nh;keysHover=kh;emuHover=eh;saveHover=sh;summaryHover=smh;
          Invalidate();
       }
       Cursor=(n>=0||nh||kh||eh||sh||smh)?Cursors.Hand:Cursors.Default;
    }
    protected override void OnMouseLeave(EventArgs e){
       base.OnMouseLeave(e);
       over=-1;noteHover=keysHover=emuHover=saveHover=summaryHover=false;
       Cursor=Cursors.Default;Invalidate();
    }
    protected override void OnMouseClick(MouseEventArgs e){
       base.OnMouseClick(e);
       if(e.Button!=MouseButtons.Left)return;
       if(keysBox.Contains(e.Location)){KeysGuide();return;}
       if(!busy&&emuBox.Contains(e.Location)){ShowEmulatorMenu();return;}
       if(!busy&&!saveBox.IsEmpty&&saveBox.Contains(e.Location)){Command("action","readInfo7");return;}
       if(!busy&&!summaryBox.IsEmpty&&summaryBox.Contains(e.Location)){
          ShowNote("选中目标详情",selectedLine1+(selectedLine2.Length>0?"\r\n"+selectedLine2:""));return;
       }
       if(!busy&&noteBox.Contains(e.Location)){
          if(page==1&&stationImage!=null)ShowStation();else ShowNote("操作提示",note);
          return;
       }
       int n=Array.FindIndex(gamesBox,r=>r.Contains(e.Location));
       if(n>=0&&!busy&&!live)Edit("game",games[n]);
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key){
       if(key==Keys.F1||key==(Keys.Control|Keys.O))return Object.Equals(Command("key",(int)key),true);
       return base.ProcessCmdKey(ref msg,key);
    }
 }
}
