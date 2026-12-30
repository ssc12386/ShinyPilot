using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed partial class ResidentHost {
    string TaskAddBlock(Module source){
        if(IsDisposed||Disposing||ExitRequested||moving||source==null||source!=Active)
            return "工作台已变化，请重新打开「添加 ROM」。";
#if LOCAL_IMPORT
        if(localDialog!=null||readingLocal)return "请先完成本机游戏管理。";
#endif
        foreach(var page in pages.Values)
            if(page.Busy||page.Live)return "请先结束任务，保存并关闭正在运行的游戏，再添加 ROM。";
        return "";
    }
    void ShowTaskAdd(Module source){
        if(choosingGeneration||!Enabled||ExitRequested)return;
        choosingGeneration=true;
        try{
            var block=TaskAddBlock(source);
            if(block.Length!=0){
                MessageBox.Show(this,block,"添加 ROM",MessageBoxButtons.OK,MessageBoxIcon.Information);
                return;
            }
            string file=PickRom(this);
            if(file==null)return;
            block=TaskAddBlock(source);
            if(block.Length!=0){MessageBox.Show(this,block,"添加 ROM",MessageBoxButtons.OK,MessageBoxIcon.Information);return;}
            using(var dialog=new AddTaskPanel(this,source,file))dialog.ShowDialog(this);
        }catch(Exception error){Report(error);}
        finally{choosingGeneration=false;}
    }

    static string PickRom(IWin32Window owner){
        using(var dialog=new OpenFileDialog{Title="添加 ROM",
            Filter="游戏文件|*.gba;*.nds;*.3ds;*.cci;*.cxi;*.cia;*.rom;*.bin|所有文件 (*.*)|*.*",AddExtension=false,
            Multiselect=false,CheckFileExists=true,CheckPathExists=true,RestoreDirectory=true,ValidateNames=true}){
            return dialog.ShowDialog(owner)==DialogResult.OK?dialog.FileName:null;
        }
    }

    sealed class AddTaskPanel : Form {
        const int ink=0x20252e, muted=0x5e6877, paper=0xf6f6f5, gold=0xffcf42;
        static readonly string[] alola={"太阳","月亮","究极之日","究极之月"};
        static readonly int[][] sprites={null,null,null,
            new[]{383,382,384,6,3},new[]{483,484,487,250,249},
            new[]{643,644,10022,10023},new[]{716,717,10077,10078},new[]{791,792,10155,10156}};
        readonly ResidentHost host;
        readonly Module source;
        readonly float scale;
        readonly Dictionary<int,Font> fonts=new Dictionary<int,Font>();
        readonly Dictionary<string,Bitmap> icons=new Dictionary<string,Bitmap>();
        readonly Label message=new Label(),heading=new Label(),result=new Label();
        readonly RomPath path=new RomPath();
        readonly ToolTip fullPath=new ToolTip{AutoPopDelay=15000};
        ReviewedGame reviewed;
        readonly DeskButton browse=new DeskButton(),add=new DeskButton(),cancel=new DeskButton();
        Tile[] generations,versions,regions;
        int gen,game=-1,region=-1,required=-1;
        bool choosing,checking,saving,done;
        int revision;

        // Keep the original filename available even when its containing directory is long.
        sealed class RomPath:Label {
            protected override void OnPaint(PaintEventArgs e){
                TextRenderer.DrawText(e.Graphics,Text,Font,ClientRectangle,ForeColor,
                    TextFormatFlags.NoPadding|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|
                    TextFormatFlags.SingleLine|TextFormatFlags.PathEllipsis|TextFormatFlags.EndEllipsis);
            }
        }
        sealed class Tile:Button {
            internal Bitmap Icon;
            internal bool Selected;
            bool hot;
            protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hot=true;Invalidate();}
            protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hot=false;Invalidate();}
            protected override void OnPaint(PaintEventArgs e){
                var g=e.Graphics;g.Clear(BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;
                bool hover=Enabled&&hot;
                DeskButton.Rounded(g,ClientRectangle,6,Selected?0xfff4d3:hover?0xfffbef:Enabled?0xffffff:paper,
                    Selected||hover?0xe8aa00:Enabled?0xdadce0:0xeeeeec);
                var color=Skin.C(Enabled||Selected?ink:0x868e99);
                if(Icon!=null){
                    VersionSprite.Draw(g,Icon,new Rectangle(0,Height/13,Width,Height*51/100));
                    VersionSprite.Caption(g,Text,new Rectangle(1,Height*58/100,Width-2,Height/3),Selected,color);
                }else TextRenderer.DrawText(g,Text,Font,ClientRectangle,color,TextFormatFlags.NoPadding|
                    TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
                if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-4,-4));
            }
        }

        int X(int n){return (int)Math.Round(n*scale);}
        Rectangle R(int x,int y,int w,int h){return Rectangle.FromLTRB(X(x),X(y),X(x+w),X(y+h));}
        Font Face(int size,bool bold=false){
            Font f;int id=bold?-size:size;
            if(!fonts.TryGetValue(id,out f))
                fonts[id]=f=new Font("Microsoft YaHei UI",Math.Max(11,X(size)),bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
            return f;
        }
        Bitmap IconFor(int number){
            string key="ui."+(gen==3?"p":"cart")+sprites[gen][number]+".png";
            Bitmap image;
            if(!icons.TryGetValue(key,out image)){
                using(var s=typeof(ResidentHost).Assembly.GetManifestResourceStream(key)){
                    if(s==null)return null;
                    using(var raw=Image.FromStream(s))icons[key]=image=new Bitmap(raw);
                }
            }
            return image;
        }
        string[] Titles {get{return gen==7?alola:SessionPlan.Titles[gen];}}
        void Caption(Label label,string text,Rectangle rect,int size=14,bool bold=false){
            label.Text=text;label.Font=Face(size,bold);label.Bounds=rect;label.ForeColor=Skin.C(bold?ink:muted);
            label.UseMnemonic=false;label.TextAlign=ContentAlignment.MiddleLeft;Controls.Add(label);
        }
        void ActionButton(DeskButton b,string id,string text,Rectangle r,int color,Action click){
            b.Name=id;b.Bounds=r;b.Font=Face(14,color==gold);b.Bind(text,"button",color,false);
            b.Click+=(s,e)=>click();Controls.Add(b);
        }
        Tile[] Tiles(string prefix,int count,Action<int> choose){
            var result=new Tile[count];
            for(int i=0;i<count;i++){
                int k=i;
                var tile=result[i]=new Tile{Name=prefix+i,UseMnemonic=false,AutoSize=false,FlatStyle=FlatStyle.Flat,
                    Font=Face(14),Cursor=Cursors.Hand,BackColor=Color.White,UseVisualStyleBackColor=false};
                tile.Click+=(s,e)=>{if(!saving&&!checking&&!choosing&&!done)choose(k);};
                Controls.Add(tile);
            }
            return result;
        }
        void Row(Tile[] group,int x,int y,int w,int h,int gap,string[] labels,int start,int chosen,bool enable){
            int count=labels.Length-start;
            for(int i=0;i<group.Length;i++){
                var b=group[i];
                if(i>=count){b.Visible=false;continue;}
                int a=(w+gap)*i/count,z=(w+gap)*(i+1)/count-gap;
                int index=group==versions&&gen==6&&i>=2?5-i:i;
                b.Bounds=R(x+a,y,z-a,h);
                b.Selected=index==chosen;
                b.Font=Face(14,b.Selected);b.Text=labels[start+index];b.AccessibleName=b.Text;
                b.AccessibleDescription=b.Selected?"已选":"未选";
                b.Icon=group==versions?IconFor(index):null;
                b.Enabled=enable&&!saving&&!checking&&!done;
                b.Visible=true;b.Invalidate();
            }
        }

        internal AddTaskPanel(ResidentHost owner,Module origin,string file){
            host=owner;source=origin;
            var work=Screen.FromControl(owner).WorkingArea;
            using(var dc=owner.CreateGraphics())
                scale=Math.Max(.75f,Math.Min(dc.DpiX/96f,Math.Min((work.Width-50)/700f,(work.Height-70)/408f)));
            Name="addTaskPanel";Text="添加 ROM";StartPosition=FormStartPosition.CenterParent;
            ShowInTaskbar=false;ShowIcon=false;MaximizeBox=false;MinimizeBox=false;
            FormBorderStyle=FormBorderStyle.FixedDialog;AutoScaleMode=AutoScaleMode.None;
            Font=Face(14);BackColor=Color.White;ClientSize=new Size(X(700),X(294));DoubleBuffered=true;
            SuspendLayout();
            Caption(new Label(),"ROM 文件   ·   放在程序旁的 ROM 文件夹里，启动时自动添加",R(28,16,644,26),15,true);
            path.Name="taskRomPath";path.AccessibleName="所选 ROM 文件路径";path.UseMnemonic=false;
            path.BackColor=Skin.C(paper);path.Font=Face(14);path.TabStop=false;
            path.Bounds=R(40,53,490,34);Controls.Add(path);
            path.Click+=(s,e)=>{if(browse.Enabled)Browse();};
            ActionButton(browse,"browseTaskRom","重新选择",R(554,51,118,38),0xffffff,Browse);
            Caption(heading,"正在识别游戏…",R(28,105,458,32),15,true);heading.Name="romHeading";
            Caption(result,"",R(28,143,644,45),16,true);result.Name="romResult";
            result.BackColor=Skin.C(0xfff4d3);result.TextAlign=ContentAlignment.MiddleCenter;
            generations=Tiles("taskGen",5,i=>{if(gen!=3+i){gen=3+i;game=region=-1;Choose();}});
            regions=Tiles("taskRegion",2,i=>{if(region!=i){region=i;Choose();}});
            versions=Tiles("taskGame",5,i=>{
                int index=gen==6&&i>=2?5-i:i;
                if(game!=index){game=index;Choose();}
            });
            Caption(message,"",R(28,190,644,38),13);message.Name="taskMessage";
            message.AutoEllipsis=true;message.AccessibleRole=AccessibleRole.StatusBar;
            ActionButton(cancel,"cancelTask","取消",R(433,240,101,38),0xffffff,Close);
            ActionButton(add,"confirmTask","确认添加",R(546,240,126,38),gold,Confirm);
            add.BackColor=cancel.BackColor=Skin.C(paper);
            ShowState();
            ResumeLayout();
            Shown+=(s,e)=>Review(file,false);
        }
        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var f=new SolidBrush(Skin.C(paper)))g.FillRectangle(f,0,ClientSize.Height-X(66),ClientSize.Width,X(66));
            DeskButton.Rounded(g,R(28,51,514,38),6,paper,0xe6e7e8);
        }
        void ShowState(){
            bool manual=required>=0;
            int height=manual?(required==0?392:344):294;
            SuspendLayout();
            try{
                if(ClientSize.Height!=X(height)){
                    ClientSize=new Size(X(700),X(height));
                    var area=Screen.FromControl(host).WorkingArea;
                    Top=Math.Max(area.Top,Math.Min(area.Bottom-Height,host.Top+(host.Height-Height)/2));
                }
                heading.Text=!manual?(checking?"正在识别游戏…":reviewed==null?"无法添加这个文件":"自动识别结果"):
                    required==0?"请选择游戏世代和版本":names[gen]+"  ·  请选择游戏版本";
                if(required==0)Row(generations,28,146,644,36,9,names,3,gen-3,true);
                else foreach(var b in generations)b.Visible=false;
                if(manual&&gen>=3&&gen<=5)Row(regions,508,106,164,32,6,SessionPlan.RegionNames,0,region,true);
                else foreach(var b in regions)b.Visible=false;
                if(manual&&gen>=3)Row(versions,28,height-198,644,76,9,Titles,0,game,true);
                else foreach(var b in versions)b.Visible=false;
                result.Visible=!manual&&reviewed!=null;
                result.Text=reviewed==null?"":reviewed.Label;
                message.Bounds=R(28,manual?height-119:reviewed==null?140:height-106,644,manual?49:reviewed==null?72:38);
                add.Bounds=R(546,height-54,126,38);cancel.Bounds=R(433,height-54,101,38);
                browse.Enabled=!choosing&&!checking&&!saving&&!done;
                path.Cursor=browse.Enabled?Cursors.Hand:Cursors.Default;
                add.Enabled=reviewed!=null&&browse.Enabled;
                cancel.Enabled=!saving;
                Invalidate();
            }finally{ResumeLayout();}
        }
        void Tell(string text,int color=muted){
            message.ForeColor=Skin.C(color);message.Text=text;message.AccessibleName=text;
            fullPath.SetToolTip(message,text);
        }
        void Choose(){
            reviewed=null;
            if(gen>=3&&game>=0&&(gen>5||region>=0)){Review(path.Text,true);return;}
            Tell(gen>=3&&gen<=5&&region<0?"请选择游戏版本和日版或美版，再核对文件。":"请选择文件对应的游戏版本。");
            ShowState();
        }
        void Browse(){
            if(choosing||saving||checking||done)return;
            string file;
            choosing=true;
            try{file=PickRom(this);}
            catch(Exception e){Tell("无法打开文件选择器。"+e.Message,0xb33526);return;}
            finally{choosing=false;}
            if(file!=null&&!IsDisposed&&!Disposing)Review(file,false);
        }
        async void Review(string file,bool manual){
            if(IsDisposed||Disposing||!Visible||checking||saving||done)return;
            if(!manual){required=game=region=-1;gen=0;}
            int token=++revision;
            checking=true;reviewed=null;path.Text=file;path.ForeColor=Skin.C(ink);fullPath.SetToolTip(path,file);
            Tell(manual?"正在核对所选版本…":"正在读取 ROM 信息…");ShowState();
            var item=new ReviewedGame{Generation=gen,Version=game,Region=region,Manual=manual};
            string error;
            try{error=await Task.Run(()=>host.CheckTaskRom(file,item,false));}
            catch(Exception e){error=String.IsNullOrWhiteSpace(e.Message)?"无法读取该游戏文件。":e.Message;}
            if(token!=revision||IsDisposed||Disposing||!Visible)return;
            checking=false;
            if(item.Required==0||item.Required>=3&&item.Required<=7){
                required=gen=item.Required;
                Tell("未能自动识别。请选择对应的游戏版本"+(gen>=3&&gen<=5?"和地区":"")+"，核对后再添加。");
            }else if(!String.IsNullOrEmpty(error))Tell(error,0xb33526);
            else{
                reviewed=item;gen=item.Generation;game=item.Version;region=item.Region;
                var previous=AppDomain.CurrentDomain.GetData("ShinyPilot.Local."+item.Key) as string;
                bool replace=!String.IsNullOrEmpty(previous)&&!LocalCatalog.PathComparer.Equals(previous,item.File);
                string note=gen==7&&game<2?"仅登记文件，当前版本暂不支持启动。":"已识别基础版本。汉化或改版可能影响读数和自动操作。";
                if(replace)note="将更新路径，原文件保留。"+(gen==7&&game<2?"暂不支持启动。":"汉化或改版可能影响自动操作。");
                Tell((manual?"已核对 "+item.Label+"。":"")+note,replace||gen==7&&game<2?0x875300:0x16734d);
            }
            ShowState();
        }
        void Confirm(){
            if(done||checking||choosing||saving||reviewed==null||path.Text!=reviewed.File)return;
            saving=true;ShowState();
            try{
                string error=host.TaskAddBlock(source);
                if(String.IsNullOrEmpty(error))error=host.CheckTaskRom(reviewed.File,reviewed,true);
                if(!String.IsNullOrEmpty(error)){reviewed=null;Tell(error,0xb33526);return;}
                done=true;
            }catch(Exception e){reviewed=null;Tell("未能添加。"+e.Message,0xb33526);}
            finally{saving=false;if(!done)ShowState();}
            DialogResult=DialogResult.OK;
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys key){
            if(key==Keys.Escape){if(!saving)Close();return true;}
            return base.ProcessCmdKey(ref msg,key);
        }
        protected override void OnFormClosing(FormClosingEventArgs e){
            if(saving)e.Cancel=true;else revision++;
            base.OnFormClosing(e);
        }
        protected override void Dispose(bool disposing){
            base.Dispose(disposing);
            if(disposing){
                foreach(var icon in icons.Values)icon.Dispose();
                foreach(var face in fonts.Values)face.Dispose();
                fullPath.Dispose();icons.Clear();fonts.Clear();
            }
        }
    }
}
