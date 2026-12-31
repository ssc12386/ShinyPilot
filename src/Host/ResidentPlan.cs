// The no-game editor belongs to the same desk as the running game. It owns
// actual search settings, never a simulated result, a timer-driven takeover
// or a copy of a previous session. Only an explicit operation attaches a game.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;
using Bag=System.Collections.Generic.Dictionary<string,object>;

internal sealed partial class ResidentHost {
    PlanPanel setupView;
    void CheckSetupEngine(int n){
        // The configuration contains only the host's own declarative data.
        // Never load a byte of engine code before checking the whole module.
        var path=Path.Combine(Data,"ShinyPilot.Gen"+n+".dll");
        if(new FileInfo(path).Length!=Parts.Sizes[n])throw new InvalidDataException(names[n]+"组件大小不正确。");
        WatchSetup(n,Warm(n));
#if HAS_STANDBY
        if(firstDesk==0){firstDesk=n;primingEnded=true;}
#endif
    }
    async void WatchSetup(int n,Task<Assembly> work){
        try{await work;}
        catch(Exception ex){
            if(ExitRequested||IsDisposed||Disposing)return;
            Trace("verify failed "+n+" "+ex.GetBaseException().Message);
            var m=Page(n);
            if(m==null||m.Setup==null)return;
            m.Setup.Error=names[n]+"组件校验未通过，请重新安装。";
            m.Setup.Update();
        }
    }
    void PrepareSettings(){
#if HAS_STANDBY && SESSION_SETUP
        PrepareControllers();
#endif
    }
    // Manage the empty configuration on one surface. Navigation and actual
    // display state still flow through exactly the same Module contract.
    Module CreatePlan(int n,string nav){
        if(setupView==null){
            setupView=new PlanPanel(this){Visible=false,Dock=DockStyle.Fill,Name="sessionSettings"};
            view.Controls.Add(setupView);
        }
        var m=new Module{Generation=n,Body=setupView};
        var plan=new SessionPlan(this,m,nav);
        m.Setup=plan;m.Send=plan.Event;m.Bind=plan.Dispatch;
        return m;
    }
    bool CanPlan(int n,string nav,string save){
#if SESSION_SETUP
        return save==null&&n>=3&&n<=6&&nav!=null&&(n==3||!nav.Contains(":3:"));
#else
        return false;
#endif
    }
    // Protect against a late event from an inactive session and wait for
    // the real controller and its current task before dispatching a command.
    async Task TransferPlan(Module m,SessionPlan start){
        string nav=m.Call("nav");
        if(nav!=start.Navigation){
            throw new InvalidOperationException("游戏版本与所选配置不一致，已停止操作。请核对游戏版本和语言。");
        }
        if(m.Generation!=3){
            string[] args=(m.Generation==4||m.Generation==5)?
                new[]{start.Page.ToString(),start.Range,start.Shiny?"1":"0",start.Hatch?"1":"0",start.Collect?"1":"0",start.Game.ToString(),start.Chatot?"1":"0"}:
                new[]{start.Page.ToString(),start.Range,start.Shiny?"1":"0",start.Hatch?"1":"0",start.Collect?"1":"0",start.Game.ToString()};
            if(!Object.Equals(m.Bind("plan",args),true))throw new InvalidOperationException("无法同步搜索条件，请核对任务后重试。");
        }else{
            var begin=clock.ElapsedMilliseconds;
            Bag state;
            while((state=(Bag)m.Bind("state",null))==null||!state.ContainsKey("task")||(int)state["task"]!=start.Page){
                if(Active!=m||ExitRequested||clock.ElapsedMilliseconds-begin>6000)throw new InvalidOperationException("未收到第三世代任务状态。");
                await Task.Delay(12);
            }
            if(start.Page==1&&(!state.ContainsKey("starter")||!Object.Equals(state["starter"],start.Starter)))
                m.Bind("edit",new[]{"starter",start.Starter.ToString()});
            if(!((Bag[])state["inputs"]).Any(b=>(string)b["key"]=="range"&&(string)b["text"]==start.Range))
                m.Bind("edit",new[]{"range",start.Range});
            if(!((Bag[])state["buttons"]).Any(b=>(string)b["key"]=="shiny"&&Object.Equals(b["on"],start.Shiny)))
                m.Bind("edit",new[]{"shiny",start.Shiny?"1":"0"});
            // Use the model's acknowledgement, not an optimistic mirror.
            while(!Object.Equals(m.Bind("acknowledged",null),true)){
                if(Active!=m||ExitRequested||clock.ElapsedMilliseconds-begin>8500)throw new InvalidOperationException("第三世代没有确认搜索条件，已停止操作。");
                await Task.Delay(12);
            }
            state=(Bag)m.Bind("state",null);
            if(start.Page==1&&(!state.ContainsKey("starter")||!Object.Equals(state["starter"],start.Starter)))
                throw new InvalidOperationException("御三家与选择不符，未执行任务。");
            var range=((Bag[])state["inputs"]).FirstOrDefault(b=>(string)b["key"]=="range");
            var shiny=((Bag[])state["buttons"]).FirstOrDefault(b=>(string)b["key"]=="shiny");
            if(range==null||(string)range["text"]!=start.Range||shiny==null||!Object.Equals(shiny["on"],start.Shiny))
                throw new InvalidOperationException("第三世代的搜索范围或闪光设置不符，已保留现场。");
            if(start.ShowIds||start.EditedIds)await ApplyThirdIds(m,start);
        }
        Trace("settings connected "+m.Generation+" "+nav);
        bench.RefreshSafe();
    }
    // This handshake never starts a game. Keep the last search page intact
    // when an import or a different task initiates the first connection.
    async Task ApplyThirdIds(Module m,SessionPlan p){
        string region=p.Region==0?"jp":"us", game=p.Game.ToString();
        string girl=p.Girl?"1":"0";
        string expected=String.Join(":",region,game,p.Tid,p.Sid,p.AutoSid?"1":"0",girl,p.HeroName,p.OtherName);
        long begin=clock.ElapsedMilliseconds;
        if(ExitRequested||Active!=m||m.Call("nav")!=p.Navigation)
            throw new InvalidOperationException("游戏或任务已切换，未提交 ID 设置。");
        m.Bind("draftIds",new[]{region,game,p.Tid,p.Sid,p.RandomSid?"1":"0",girl,p.HeroName,p.OtherName});
        while(!Object.Equals(m.Bind("acknowledged",null),true)){
            if(Active!=m||ExitRequested||clock.ElapsedMilliseconds-begin>6000)
                throw new InvalidOperationException("第三世代未确认 ID 设置，请重新核对。");
            await Task.Delay(12);
        }
        var state=(Bag)m.Bind("state",null);
        object receipt;
        if(state==null||!state.TryGetValue("idReceipt",out receipt)||!Object.Equals(receipt,expected)||
           Active!=m||ExitRequested||m.Call("nav")!=p.Navigation)
            throw new InvalidOperationException("第三世代的游戏、语言或 ID 设置与输入不一致，已停止操作。");
        // A save dropped on ID must reach the original new-game warning.
        if(!p.ShowIds)return;
        // Keep the original tab handler and read back both IDs and the actual naming model.
        m.Bind("action","tab3");
        string target=region+":3:"+game;
        for(;;){
            if(Active!=m||ExitRequested||clock.ElapsedMilliseconds-begin>9000)
                throw new InvalidOperationException("未收到第三世代的表里 ID 页面。");
            state=(Bag)m.Bind("state",null);
            if(state!=null&&Object.Equals(state["task"],3)&&m.Call("nav")==target&&
               Object.Equals(m.Bind("acknowledged",null),true)){
                var boxes=(Bag[])state["inputs"];
                object described;
                var names=state.TryGetValue("idProfile",out described)?described as object[]:null;
                if(boxes.Length==2&&names!=null){
                    if(!boxes.Any(b=>(string)b["key"]=="tid"&&(string)b["text"]==p.Tid)||
                       !boxes.Any(b=>(string)b["key"]=="sid"&&(string)b["text"]==p.Sid&&Object.Equals(b["enabled"],!p.AutoSid))||
                       !names.SequenceEqual(new object[]{region,game,girl,p.HeroName,p.OtherName}))
                        throw new InvalidOperationException("表里 ID 或姓名与输入不符，请核对后再开始。");
                    return;
                }
            }
            await Task.Delay(12);
        }
    }
    void FinishOption(Module m,string key){
        if(ExitRequested||Active!=m||moving||m.Busy||m.Live||m.Body.IsDisposed||!m.Body.Visible)return;
        try{
            if(key=="details"||key=="")return;
            if(m.Generation==3||key=="settings"||key=="saves"||key=="tab3"){
               m.Bind("action",key=="filters"?"filter":key);
            }else if(!Object.Equals(m.Bind("startOption",key),true))
               throw new InvalidOperationException("请先查看当前任务条件，确认站位后再操作。");
        }catch(Exception ex){Report(ex);}
        finally{if(!ExitRequested&&Active==m)WorkbenchChanged(m);}
    }
    internal sealed class SessionPlan {
        internal static readonly string[][] Titles={null,null,null,
          new[]{"红宝石","蓝宝石","绿宝石","火红","叶绿"},
          new[]{"钻石","珍珠","白金","心金","魂银"},
          new[]{"黑","白","黑２","白２"},
          new[]{"X","Y","阿尔法蓝宝石","欧米伽红宝石"}};
        internal static readonly string[] Tasks={"遇敌方式","定点目标","孵蛋目标"};
        internal static readonly string[] RegionNames={"日版","美版"};
        internal static readonly string[] Fields={"帧数","Seed","PID","性格","性别","异色","HP","攻击","防御","特攻","特防","速度","PSV","特性","种类","等级"};
        internal static readonly string[] Fields6={"帧数","EC","PID","性格","性别","异色","HP","攻击","防御","特攻","特防","速度","PSV","特性","种类","等待","觉醒"};
        readonly ResidentHost host;
        readonly Module self;
        internal int Gen,Page,Game,Region,Starter;
        internal bool Shiny=true,Hatch,Collect,Chatot,Reverse=true,AutoClock=true;
        internal string Range="300000",Waiting,Error="";
        internal bool Active {get{return host.Active==self&&!host.moving&&!host.ExitRequested;}}
        internal string Navigation{get{return (Region==0?"jp":"us")+":"+Page+":"+Game;}}
        internal string GameTitle{get{return Titles[Gen][Game]+" · "+RegionNames[Region];}}
        internal bool GbaStarter{get{return Page==1&&Gen==3;}}
        internal bool ShowIds, EditedIds, RandomSid, Girl;
        internal string Tid="12345", Sid="54321";
        internal bool RandomOnly {get{return Game<2;}}
        internal bool AutoSid {get{return RandomOnly||RandomSid;}}
        readonly string[] savedHero={"",""},savedRival={"",""};
        internal string HeroName{get{return savedHero[Region].Length==0?ThirdNames.DefaultHero(Region==0,Game,Girl):savedHero[Region];}}
        internal string OtherName{get{return Game>=3?savedRival[Region]:"";}}
        void ChooseThirdName(){
            int game=Game,region=Region;
            var result=ThirdNames.Edit(host,region==0?"jp":"us",game,Girl,HeroName,OtherName);
            if(result==null||!Active||!ShowIds||region!=Region||game!=Game)return;
            Girl=result[2]=="1";
            savedHero[region]=result[3]==ThirdNames.DefaultHero(region==0,game,Girl)?"":result[3];
            if(game>=3)savedRival[region]=result[4];
            EditedIds=true;Update();
        }
        static bool NumberOrBlank(string s){
            return s!=null&&(s.Length==0||(s.Length<=5&&s.All(c=>c>='0'&&c<='9')&&int.Parse(s)<=65535));
        }
        internal bool EditId(string key,string value){
            if(!ShowIds)return false;
            if(key!="tid"&&(key!="sid"||AutoSid))return true;
            if(NumberOrBlank(value)){
                if(key=="tid")Tid=value;else Sid=value;
                EditedIds=true;
            }
            Update();
            return true;
        }
        internal bool IdAction(string key){
            if(Gen!=3)return false;
            if(key=="tab3"){if(!ShowIds){ShowIds=true;Update();}return true;}
            if(!ShowIds)return false;
            switch(key){
                case "randomSid":if(!RandomOnly){RandomSid=!RandomSid;EditedIds=true;Update();}return true;
                case "nameOptions":ChooseThirdName();return true;
                case "checkIds":Connect("details");return true;
                case "tab0":case "tab1":case "tab2":ShowIds=false;Page=key[3]-'0';Update();return true;
            }
            return false;
        }
        internal SessionPlan(ResidentHost owner,Module module,string nav){
            host=owner;self=module;Gen=module.Generation;Hatch=Gen==6;Collect=Gen==5;
            string[] args=nav.Split(':');Page=int.Parse(args[1]);Region=args[0]=="us"?1:0;
            if(Gen==3&&Page==3){ShowIds=true;Page=1;}
            Game=Gen==5?3:2;
            ReadPreferences();
            int picked;
            if(int.TryParse(args[2],out picked)&&picked>=0&&picked<Titles[Gen].Length)Game=picked;
        }
        void ReadPreferences(){
            if(Gen!=4&&Gen!=5)return;
            string root=String.IsNullOrEmpty(QA)?Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData):QA;
            try{
                if(Gen==4){
                    string path=Path.Combine(String.IsNullOrEmpty(QA)?Path.Combine(root,"ShinyPilotGen4","Stage1-JP"):root,"seed-search.ini");
                    if(!File.Exists(path))return;
                    var lines=File.ReadLines(path).Take(2).ToArray();
                    Reverse=lines.Length==0||lines[0]!="current";
                    AutoClock=Reverse&&(lines.Length<2||lines[1]=="allow");
                }else{
                    string path=Path.Combine(root,"ShinyPilot5","workspace5.ini");
                    if(!File.Exists(path))return;
                    foreach(string line in File.ReadLines(path).Take(40)){
                        if(line.StartsWith("seed5="))Reverse=line=="seed5=1";
                        if(line=="fast=0"||line=="fast=1")AutoClock=line=="fast=1";
                        if(line.StartsWith("last=")&&line.Length==9){
                            int i=Array.IndexOf(new[]{"IRB","IRA","IRE","IRD"},line.Substring(5,3));
                            if(i>=0)Game=i;
                        }
                    }
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        internal string Event(string op,string arg){
            switch(op){
                case "setup":return "1";
                case "nav":return ShowIds?(Region==0?"jp:3:":"us:3:")+Game:Navigation;
                case "enter":
                    host.setupView.Use(this);
                    if(host.gba!=null&&host.Page(3)!=null&&host.Page(3).Setup!=null)
                        host.gba.Prefer(host.Page(3).Setup.Region==1?"us":"jp");
                    break;
                case "close":host.OnChildClosed(self);break;
                case "save":return "请重新选择要导入的存档。";
            }
            return "";
        }
        internal void Update(){
            if(self!=host.Active)return;
            host.setupView.Changed(this);
            host.WorkbenchChanged(self);
        }
        internal void Select(int game,int region){
            if(!Active||game<0||game>=Titles[Gen].Length||region<0||region>1)return;
            if(game==Game&&region==Region)return;
            Game=game;Region=region;
            if(host.gba!=null&&(Gen==3||host.Page(3)==null))host.gba.Prefer(region==1?"us":"jp");
            Update();
        }
        internal void SelectStarter(int n){if(Active&&GbaStarter&&n>=0&&n<3){Starter=n;Update();}}
        internal void Connect(string op){
            if(!Active||Waiting!=null)return;
            if(Error!=""){host.Report(new InvalidDataException(Error));return;}
            Waiting=op;
            host.Navigate(Gen);
        }
        internal void Import(){
            if(!Active)return;
            using(var d=new OpenFileDialog{Title="导入游戏内存档",Filter="游戏存档|main;*.main;*.sav;*.dsv;*.srm|所有文件|*.*",CheckFileExists=true,Multiselect=false})
                if(d.ShowDialog(host)==DialogResult.OK&&Active)host.RouteSave(d.FileName);
        }
        internal object Dispatch(string op,object value){
            if(op=="state")return host.setupView.State(this);
            if(!Active)return null;
            if(op=="key"){
                var k=(Keys)(int)value;
                if(k==(Keys.Control|Keys.O)){Import();return true;}
                if(k==Keys.F1){Connect("keys");return true;}
                return false;
            }
            if(op=="escape"||op=="enterRange"){host.setupView.Focus();return null;}
            if(op=="empty"){Import();return null;}
            if(op=="edit"){
                var pair=(string[])value;
                if(EditId(pair[0],pair[1]))return null;
                if(pair[0]=="range"){Range=pair[1];Update();}
                return null;
            }
            if(op!="action")return null;
            string key=value as string;
            if(IdAction(key))return null;
            switch(key){
                case "tab0":case "tab1":case "tab2":
                    int next=key[3]-'0';
                    if(Page!=next){Page=next;Update();}
                    break;
                case "shiny":Shiny=!Shiny;Update();break;
                case "hatch":Hatch=!Hatch;Update();break;
                case "collect":Collect=!Collect;Update();break;
                case "chatot":Chatot=!Chatot;Update();break;
                case "import":Import();break;
                case "target":Connect(Gen==3&&Page!=1?"guide":key);break;
                case "eggCount":if(Gen==5&&Page==2)Connect(key);break;
                case "tab3":case "keys":case "seed":case "clock":
                case "saves":case "settings":case "filters":case "options":
                case "lookup":case "guide":case "source":case "note":
                case "catalog":case "details":Connect(key);break;
            }
            return null;
        }
    }
}
