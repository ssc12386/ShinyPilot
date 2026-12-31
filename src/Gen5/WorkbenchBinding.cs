#if GEN345
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

// All cross-assembly values are framework types.  Every command is run by
// the original engine on the same UI thread as its local selection model.
#if SIX_DESK
partial class Pilot {
#else
partial class Window {
#endif
 // Resolve the task's first layout, images, hit targets and column captions
 // before a click. No Form.Show, activation or gameplay callback is involved.
 public void PrimeWorkbench(){
    if(workspace!=null&&!Visible&&!IsDisposed&&!Disposing)workspace.PrimeLayout();
 }
 public Func<string,object,object> BindWorkbench(Action changed){
    if(changed==null)throw new ArgumentNullException("changed");
    if(workspace==null||workspace.IsDisposed)throw new InvalidOperationException("工作台尚未就绪。");
    return workspace.BindCommon(changed);
 }
 sealed partial class PilotWorkspace {
    Action commonChanged;
    bool SharedDesk {get{return commonChanged!=null;}}
    readonly List<Dictionary<string,object>> commonButtons=new List<Dictionary<string,object>>(12);
    readonly Dictionary<string,Action> commonActions=new Dictionary<string,Action>();
    static readonly string[] commonKeys={"range","tid","sid","trainerName"};
    string commonStatus;
    int commonColor,commonPage=-1,commonFocus=-1;
    bool commonBusy;
    Rectangle commonLine;
    public Func<string,object,object> BindCommon(Action changed){
       if(SharedDesk)throw new InvalidOperationException("工作台已绑定。");
       commonChanged=changed;
       // The engine list stores domains' selection, including multi-egg
       // choices. It never displays or takes focus in a shared session.
       foreach(var edit in edits){edit.Visible=false;edit.TabStop=false;}
       app.grid.Visible=false;app.grid.TabStop=false;app.table.TabStop=false;
       app.table.Name="selectionModel";
       // A fresh lookup can select its first result before any manual click.
       // A virtual ListView cannot retain a native selection without a handle.
       if(!app.table.IsHandleCreated){var selectionHandle=app.table.Handle;}
       app.table.SelectedIndexChanged+=(s,e)=>{if(!IsDisposed&&!app.IsDisposed)NotifyCommon();};
       foreach(var input in inputs){
          input.TextChanged+=(s,e)=>NotifyCommon();
          input.EnabledChanged+=(s,e)=>NotifyCommon();
       }
       Invalidate();
       return DispatchCommon;
    }
    public void PrimeLayout(){
       if(!SharedDesk||app.busy||Live||IsDisposed||Width<1||Height<1||Width>2500||Height>1600)return;
       var native=Handle;
       using(var b=new Bitmap(Width,Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
       using(var g=Graphics.FromImage(b))
       using(var paint=new PaintEventArgs(g,ClientRectangle)){
          OnPaint(paint);CommonState();
       }
    }
    void NotifyCommon(){
       if(SharedDesk&&!IsDisposed&&!Disposing&&!app.IsDisposed&&!app.Disposing)commonChanged();
    }
    void StartCommon(){
       if(!SharedDesk)return;
       commonPage=Page;commonBusy=app.busy;
       commonButtons.Clear();commonActions.Clear();
       commonStatus="";commonColor=Dim;commonLine=Rectangle.Empty;
    }
    void SharedCommand(string id,string label,Rectangle box,int color,Action action,bool enabled,string kind){
       enabled=enabled&&(EnabledNow||WhenBusy(label));
       string name=id=="button"?Page+":"+box.Left+":"+box.Top+":"+label:id;
#if !FOURTH && !SIX_DESK
       if(id=="button"&&label=="一键反查")name="lookupNear5";
#endif
       var item=new Dictionary<string,object>{{"key",name},{"label",label},{"box",box},
           {"color",color},{"enabled",enabled},{"kind",kind}};
       if(kind=="check")item["on"]=app.shiny.Checked;
       commonButtons.Add(item);
       if(action!=null&&enabled)commonActions[name]=()=>{
          if(app.IsDisposed||IsDisposed||!Visible||Page!=commonPage||app.busy!=commonBusy)return;
          anchorX=box.Left;anchorY=box.Bottom;
          focusKeys=false;Focus();
          if(!EnabledNow){if(WhenBusy(label))action();return;}
          SafeRun(action);
       };
    }
    bool CollectHit(string name,int x,int y,int width,int height,Action run,bool enabled){
       if(!SharedDesk)return false;
       string id,kind="link";
       if(name=="筛选条件")id="filters";
       else if(name=="表格设置"){id="columns";kind="outline";}
       else if(name=="仅闪光"){id="shiny";kind="check";}
       else if(name=="查看完整提示"){commonActions["status"]=run;return true;}
       else return false;
       SharedCommand(id,name,R(x,y,width,height),White,run,enabled,kind);
       return true;
    }
    bool ShowCommonInput(int i){
#if SIX_DESK
       return EntryVisible(i);
#else
       return !Pair&&(i==0||Page==3);
#endif
    }
    Dictionary<string,object> CommonState(){
       var result=new Dictionary<string,object>();
#if SIX_DESK
       app.Describe6(result);
       result["empty"]=app.busy&&!app.ReadingScent||(int)result["count"]==0?EmptyHint():"";
       result["emptyLink"]=!Live&&Page!=3&&!app.busy&&!LockedSource;
#else
       app.Describe45(result);
#endif
       var fields=new List<Dictionary<string,object>>();
       for(int i=0;i<inputs.Length;i++)if(ShowCommonInput(i)){
          var e=edits[i];
          fields.Add(new Dictionary<string,object>{{"key",commonKeys[i]},{"box",e.Bounds},{"frame",EntryBounds(i)},
             {"text",inputs[i].Text},{"enabled",e.Enabled&&!app.busy},{"max",e.MaxLength}});
       }
       result["inputs"]=fields.ToArray();
       result["grid"]=R(435,269,w-486,h-429);
       result["unit"]=unit;
       result["task"]=Page;result["busy"]=app.busy;
       result["commonHeader"]=true;result["headerHeight"]=X(65);
       result["genBox"]=R(27,87,138,40);
       if(commonPage==Page&&commonBusy==app.busy){
          result["buttons"]=commonButtons.ToArray();
          result["statusBox"]=commonLine;
          if(!commonLine.IsEmpty)result["status"]=commonStatus;
          result["statusColor"]=commonColor;
          result["statusLink"]=commonActions.ContainsKey("status");
       }
       return result;
    }
    // Only used when the shared, pre-game configuration first connects to
    // this engine. No game command or encounter is started by these edits.
    bool ConfigureStart(string[] values){
       if(values==null||(values.Length!=6&&values.Length!=7)||app.busy||Live||Page>=3||values[0]!=Page.ToString())return false;
       string range=values[1];bool only=values[2]=="1";
       if(range==null||range.Length>edits[0].MaxLength||range.Any(c=>c<'0'||c>'9'))return false;
#if SIX_DESK
       int max;
       if(int.TryParse(range,out max)&&max<=300000)app.filter.Max=max;
       app.filter.OnlyShiny=only;
       if(Page==2)app.hatchEgg.Checked=values[3]=="1";
#elif FOURTH
       if(Page==2){
          app.collectEgg.Checked=values[4]=="1";app.hatchEgg.Checked=values[3]=="1";
       }
       if(values.Length>=7&&values[6]=="1")app.SetExplicitAdvance(2);
#else
       if(Page==2){
          app.makeEgg5=values[4]=="1";app.hatchEgg5=values[3]=="1";
          app.eggCount5=1;
       }
       if(values.Length>=7&&values[6]=="1")app.SetExplicitAdvance(2);
#endif
       if(inputs[0].Text!=range)inputs[0].Text=range;
       if(app.shiny.Checked!=only)app.shiny.Checked=only;
       Reflow();Invalidate();return true;
    }
    bool StartOption(string key){
       if(Live||app.busy||!Visible||IsDisposed)return false;
       Action run;
       anchorX=X(53);anchorY=X(275);
       switch(key){
          case "target":run=TargetMenu;break;
          case "guide":run=Guide;break;
          case "keys":run=KeysGuide;break;
          case "filters":
#if SIX_DESK
             if(!app.more.Enabled)return false;
             run=app.Settings;break;
          case "lookup":run=Page==1?(Action)app.FindTarget:()=>app.Tools(0);break;
          case "source":anchorY=X(Page==2?482:528);run=KindMenu;break;
          case "note":run=()=>ShowNote(app.desc.Text,Page==0?app.hint.Text:app.selected.Instructions);break;
#else
             run=app.MoreFilters;break;
#if !FOURTH
          case "eggCount":
             if(Page!=2)return false;
             anchorX=X(270);anchorY=X(483);run=NurseryCount;break;
#endif
          case "clock":run=app.AdjustClock;break;
          case "seed":run=ToggleSeed;break;
          case "chatot:1":run=()=>app.SetExplicitAdvance(2);break;
          case "chatot:0":run=()=>app.SetExplicitAdvance(1);break;
          case "options":run=app.Options;break;
          case "lookup":
#if !FOURTH
             if(Page==1){run=app.FindTarget;break;}
#endif
             if(Page==1){run=TargetMenu;break;}
             if(!app.areaButton.Enabled||!app.areaButton.Visible)return false;
             run=app.areaButton.PerformClick;break;
#endif
          default:return false;
       }
       focusKeys=false;Focus();SafeRun(run);return true;
    }
    object DispatchCommon(string op,object value){
       if(app.IsDisposed||app.Disposing||IsDisposed)return null;
       if(op=="state")return CommonState();
       if(op=="plan")return ConfigureStart(value as string[]);
       if(op=="startOption")return StartOption(value as string);
       if(op=="key"){
          var message=new Message();
          return ProcessCmdKey(ref message,(Keys)(int)value);
       }
       if(op=="inputFocus"){
          int next=Array.IndexOf(commonKeys,value as string);
          if(commonFocus!=next){commonFocus=next;Invalidate();}
          if(next<0)return null;
          focusKeys=false;op="focus";
       }
       if(op=="edit"){
          var pair=(string[])value;
          int i=Array.IndexOf(commonKeys,pair[0]);
          if(i<0||i>=inputs.Length||app.busy||!ShowCommonInput(i)||!edits[i].Enabled)return null;
          if(inputs[i].Text!=pair[1])inputs[i].Text=pair[1];
          Invalidate();return null;
       }
       if(op=="action"){
          Action run;
          string key=(string)value;
          if(key.Length==4&&key.StartsWith("tab",StringComparison.Ordinal)&&key[3]>='0'&&key[3]<='3'){
             SafeRun(()=>ChooseTask(key[3]-'0'));return null;
          }
          if(key=="saves"||key=="settings"){
             anchorX=X(w-(key=="saves"?175:69));anchorY=X(60);
             if(key=="saves")SafeRun(SaveMenu);else SafeRun(SettingsMenu);
             return null;
          }
          if(commonPage==Page&&commonBusy==app.busy&&commonActions.TryGetValue(key,out run))run();
          return null;
       }
       if(op=="escape"||op=="enterRange"){
          focusKeys=false;Focus();if(op=="escape")return null;
       }
#if SIX_DESK
       if(op=="empty"){
          if(!Live&&Page!=3&&!app.busy&&!LockedSource)SafeRun(Import);
       }else if(op=="focus"){app.ReleaseKeys();focusKeys=false;}
       else if(op=="enterRange"){
          if(app.ready&&app.apply.Enabled&&app.apply.Visible)SafeRun(app.apply.PerformClick);
       }else app.Command6(op,value);
#else
       app.Command45(op=="enterRange"?"enter":op,value);
#endif
       return null;
    }
 }
}
#endif
