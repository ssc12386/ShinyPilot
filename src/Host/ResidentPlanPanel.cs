using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Windows.Forms;
using Bag=System.Collections.Generic.Dictionary<string,object>;

internal sealed partial class ResidentHost {
    // Use opaque area for optical size, then center the visible bounds in the card.
    sealed class VersionSprite {
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Bitmap,VersionSprite> cache=
            new System.Runtime.CompilerServices.ConditionalWeakTable<Bitmap,VersionSprite>();
        readonly Rectangle crop;
        readonly double factor;
        VersionSprite(Bitmap b){
            if(b.Width==b.Height){
                crop=new Rectangle(0,0,b.Width,b.Height);
                factor=36.0/b.Width;return;
            }
            int l=b.Width,t=b.Height,r=0,d=0,area=0;
            for(int y=0;y<b.Height;y++)for(int x=0;x<b.Width;x++){
                if(b.GetPixel(x,y).A<80)continue;
                l=Math.Min(l,x);t=Math.Min(t,y);r=Math.Max(r,x+1);d=Math.Max(d,y+1);area++;
            }
            if(area==0)return;
            crop=Rectangle.FromLTRB(l,t,r,d);
            factor=Math.Min(Math.Sqrt(760.0/area),Math.Min(46.0/crop.Width,40.0/crop.Height));
        }
        static readonly string face=PickFace();
        static string PickFace(){
            using(var f=new Font("Noto Sans SC",16f,GraphicsUnit.Pixel))
                return f.Name=="Noto Sans SC"?"Noto Sans SC":"Microsoft YaHei";
        }
        public static void Caption(Graphics g,string title,Rectangle label,bool on,Color color){
            int px=Math.Max(10,Math.Min(16,(int)Math.Round(label.Height*.65)));
            var saved=g.Save();
            try{
                g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                using(var f=new Font(face,px,on?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
                using(var ink=new SolidBrush(color))
                using(var align=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap})
                    g.DrawString(title,f,ink,label,align);
            }finally{g.Restore(saved);}
        }
        public static void Draw(Graphics g,Bitmap b,Rectangle slot){
            var item=cache.GetValue(b,key=>new VersionSprite(key));
            if(item.factor==0||slot.Height<=0)return;
            double s=item.factor*slot.Height/40.0;
            int w=Math.Max(1,(int)Math.Round(item.crop.Width*s)),h=Math.Max(1,(int)Math.Round(item.crop.Height*s));
            var dest=new Rectangle(slot.X+(slot.Width-w)/2,slot.Y+(slot.Height-h)/2,w,h);
            var saved=g.Save();
            try{
                g.InterpolationMode=InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode=PixelOffsetMode.Half;
                g.DrawImage(b,dest,item.crop,GraphicsUnit.Pixel);
            }finally{g.Restore(saved);}
        }
    }
    // The viewport, search inputs, toolbar, status, actions, grid and menus
    // are supplied by ResidentWorkbench. This is one reusable options surface
    // for all games that have no active save, not a second application.
    sealed class PlanPanel:Panel{
        const int Ink=0x20252e,Muted=0x657082,Paper=0xf6f6f5,Edge=0xe5e5e2,Gold=0xffcf42,White=0xffffff;
        static readonly int[][] Monsters={null,null,null,
            new[]{383,382,384,6,3},new[]{483,484,487,250,249},
            new[]{643,644,10022,10023},new[]{716,717,10077,10078}};
        static readonly string[] Hoenn={"木守宫","火稚鸡","水跃鱼"},Kanto={"妙蛙种子","小火龙","杰尼龟"};
        static readonly int[] Regular={0,1,2,3,4},Remakes={0,1,3,2};
        readonly ResidentHost host;
        readonly Dictionary<string,Bitmap> art=new Dictionary<string,Bitmap>();
        readonly Dictionary<int,Font> faces=new Dictionary<int,Font>();
        readonly Rectangle[] hits=new Rectangle[10];
        readonly List<Bag> buttons=new List<Bag>(18);
        SessionPlan model;
        int w,h,gen,page,game,hover=-1;
        float unit;
        Bag state;
        bool revised=true;
        internal PlanPanel(ResidentHost owner){
            host=owner;BackColor=Skin.C(Paper);
            DoubleBuffered=true;TabStop=false;
            SetStyle(ControlStyles.UserPaint|ControlStyles.ResizeRedraw|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);
        }
        internal void Use(SessionPlan p){model=p;hover=-1;Changed(p);}
        internal void Changed(SessionPlan p){
            if(model!=p)return;
            revised=true;Invalidate();
        }
        protected override void OnSizeChanged(EventArgs e){
            base.OnSizeChanged(e);revised=true;
            if(host!=null&&host.Active!=null&&host.Active.Body==this)host.WorkbenchChanged(host.Active);
        }
        protected override void Dispose(bool disposing){
            if(disposing&&faces!=null){
                foreach(var face in faces.Values)face.Dispose();
                foreach(var image in art.Values)image.Dispose();
                faces.Clear();art.Clear();
            }
            base.Dispose(disposing);
        }
        int X(int v){return (int)Math.Round(v*unit);}
        Rectangle R(int x,int y,int width,int height){return Rectangle.FromLTRB(X(x),X(y),X(x+width),X(y+height));}
        Font Face(int size,bool bold=false){
            int px=Math.Max(10,X(size)),key=bold?-px:px;Font f;
            if(!faces.TryGetValue(key,out f))faces[key]=f=new Font("Microsoft YaHei UI",px,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
            return f;
        }
        void Label(Graphics g,string title,Rectangle area,int size=14,int ink=Ink,bool bold=false,int align=0){
            var flags=TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter;
            if(align==2)flags|=TextFormatFlags.Right;else if(align==1)flags|=TextFormatFlags.HorizontalCenter;
            TextRenderer.DrawText(g,title,Face(size,bold),area,Skin.C(ink),flags);
        }
        void Picture(Graphics g,string key,Rectangle box,bool version=false){
            Bitmap image;
            if(!art.TryGetValue(key,out image)){
                using(var s=typeof(ResidentHost).Assembly.GetManifestResourceStream("ui."+key+".png")){
                    if(s==null)throw new InvalidDataException("工作台缺少图标 "+key);
                    using(var raw=Image.FromStream(s))art[key]=image=new Bitmap(raw);
                }
            }
            if(version){VersionSprite.Draw(g,image,box);return;}
            if(key.Length>1&&key[0]=='p'&&char.IsDigit(key[1])){
                var saved=g.Save();
                try{
                    g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;
                    g.DrawImage(image,box,0,0,image.Width,image.Height,GraphicsUnit.Pixel);
                }finally{g.Restore(saved);}
                return;
            }
            int width=Math.Min(image.Width,box.Width),height=Math.Min(image.Height,box.Height);
            float scale=Math.Min((float)width/image.Width,(float)height/image.Height);
            width=(int)Math.Round(image.Width*scale);height=(int)Math.Round(image.Height*scale);
            int x=box.X+(box.Width-width)/2,y=box.Y+(box.Height-height)/2;
            if(image.Width==width&&image.Height==height)g.DrawImageUnscaled(image,x,y);
            else g.DrawImage(image,x,y,width,height);
        }
        void Box(Graphics g,Rectangle r,int fill,int edge=-1,int radius=6){
            float d=Math.Max(4f,Math.Min(Math.Min(r.Width-2,r.Height-2),X(radius*2)));
            if(r.Width<5||r.Height<5)return;
            float x=r.Left+.5f,y=r.Top+.5f,right=r.Right-1.5f,bottom=r.Bottom-1.5f;
            using(var path=new GraphicsPath()){
                path.AddArc(x,y,d,d,180,90);path.AddArc(right-d,y,d,d,270,90);
                path.AddArc(right-d,bottom-d,d,d,0,90);path.AddArc(x,bottom-d,d,d,90,90);path.CloseFigure();
                using(var brush=new SolidBrush(Skin.C(fill)))g.FillPath(brush,path);
                if(edge>=0)using(var line=new Pen(Skin.C(edge)))g.DrawPath(line,path);
            }
        }
        string Target {
            get{
                if(page==0)return gen==3?"甜甜香气":gen==4?"甜甜香气 · 草丛 / 洞穴":gen==5?"草丛走动":"好钓竿";
                if(page==2)return gen==3?"培育屋 · 孵蛋":gen==4?(game<3?"随意镇 · 培育屋":"34 号道路 · 培育屋"):gen==5?"培育屋 · 生蛋与领取":"根据双亲判断子代";
                if(gen==3)return game<3?"御三家（小田卷博士的背包）":"御三家（大木博士研究所）";
                if(gen==4)return game<3?"草苗龟":"菊草叶";
                if(gen==5)return "藤藤蛇";
                return game<2?"呱呱泡蛙":game==2?"拉帝亚斯":"拉帝欧斯";
            }
        }
        string PlaceName {
            get{
                if(page==0)return gen==6?(game<2?"21 号道路 · 西岸":"110 号道路"):"读取后可选";
                if(page==2)return gen==3?(game<3?"117 号道路":"四之岛"):gen==4?(game<3?"随意镇":"34 号道路"):gen==5?"3 号道路":game<2?"7 号道路":"117 号道路";
                if(gen==3)return game<3?"101 号道路":"真新镇";
                if(gen==4)return (game<2?"心齐湖":game==2?"201号道路":"空木研究所")+"   ·   可闪";
                if(gen==5)return (game<2?"主角房间":"桧扇市眺望台")+"   ·   可闪";
                return game<2?"美川镇   ·   可预测":"南方孤岛   ·   现场校准";
            }
        }
        string Hint {
            get{
                if(page==0){
                    if(gen==6)return "把好钓竿设为唯一的 Y 键道具。\n"+(game<2?"21 号道路站西岸，先别抛竿。":"面向水面站稳，先别抛竿。");
                    if(gen==5)return "站在能左右走动的普通草丛中。\n关掉喷雾和菜单，再读取。";
                    if(gen==4&&game==2&&model.Region==1)return "队首带甜甜香气，在草丛中存档。\n201、202 号道路可兼带清除浓雾。";
                    if(gen==4&&game==2&&model.Region==0)return "队首带甜甜香气，在草丛中存档。\n心齐湖、201 和 202 可兼带清除浓雾。";
                    return "在草地或洞穴打开队伍菜单。\n把光标停在「甜甜香气」，先别按 A。";
                }
                if(page==2)return gen==6?"步行站在领蛋人正下方一格。\n建议留两格，先把其他蛋存进电脑。":
                    gen==5?"先寄放双亲，队伍留出空位。\n在老爷爷正下方，面朝上，关闭对话。":
                    "有蛋待领时，面向培育屋外的领蛋人。\n队伍留一个空位，先别对话。";
                if(gen==3)return game<3?"101 号道路，面向小田卷博士的背包。\n先别按 A。":"真新镇，在大木博士研究所选球。\n按站位说明停好，先别确认。";
                if(gen==4)return game<2?"在心齐湖打开公文包，看到三枚球\n和下方的白色对话框时停手。":game==2?"201 号道路，面朝未打开的公文包。\n停在地图画面，先别按 A。":"站在领取装置正下方，面朝上。\n先保存，再重新打开存档。";
                if(gen==5)return game<2?"站在礼物盒正上方，面朝下。\n停在房间画面，先别按 A。":"在眺望台站到白露身旁，面向她。\n停在地图画面，先别对话。";
                return game<2?"在下屏选右边的球，再按一次 X。\n停在「是 / Yes / はい」，先别确认。":"队伍留一格。战后等到「加入队伍」。\n看到红箭头就停，先别按 A。";
            }
        }
        void Add(string key,string text,int x,int y,int width,int height,string kind="plain",bool on=false,bool enabled=true,int color=White){
            buttons.Add(new Bag{{"key",key},{"label",text},{"box",R(x,y,width,height)},{"enabled",enabled},{"on",on},{"color",color},{"kind",kind}});
        }
        Bag IdEdit(string key,string value,int y,bool enabled=true){
            var frame=R(221,y,148,40);
            var area=ThirdIdText(frame,unit);
            return new Bag{{"key",key},{"text",value},{"max",5},{"outline",frame},{"box",area},{"enabled",enabled}};
        }
        Bag ThirdIds(SessionPlan p,bool ok){
            Add("randomSid","不限",148,305,71,36,"check",p.AutoSid,ok&&!p.RandomOnly);
            Add("nameOptions","主角起名",53,351,151,38,"button",false,ok,Gold);
            Add("checkIds","核对并继续",53,h-119,316,43,"button",false,ok,Gold);
            state=new Bag{
                {"version","plan:3:id:"+p.Region+":"+game},{"count",0},{"busy",false},{"locked",false},{"ids",true},
                {"task",3},{"commonHeader",true},{"headerHeight",X(65)},{"genBox",R(27,87,138,40)},
                {"inputs",new[]{IdEdit("tid",p.Tid,246),IdEdit("sid",p.Sid,303,!p.AutoSid)}},
                {"buttons",buttons.ToArray()},{"unit",unit},{"grid",Rectangle.Empty},
                {"labels",new string[0]},{"selected",-1},{"statusColor",ok?Muted:0xb23329},
                {"status",ok?"等待核对设置":p.Error},
                {"statusBox",R(525,h-155,w-576,38)},{"gameIndex",game},{"region",p.Region}
            };
            revised=false;
            return state;
        }
        void PaintThirdIds(Graphics g){
            Label(g,"目标 ID",R(52,190,123,35),18,Ink,true);
            Label(g,"表 ID (TID)",R(53,246,100,40));
            Label(g,"里 ID (SID)",R(53,303,100,40));
            Label(g,(model.Girl?"女":"男")+"   ·   "+model.HeroName,R(212,351,157,38),14,Muted,false,1);
            Box(g,R(53,395,316,59),Paper);
            Picture(g,"MapPinmuted",R(65,407,17,17));
            Label(g,model.RandomOnly?"红宝石、蓝宝石只能指定表 ID。":"表 ID、里 ID 可填 0 到 65535。",R(91,402,266,21),13,Muted);
            Label(g,model.AutoSid?"里 ID 由游戏随机生成。":"勾选「不限」可随机生成里 ID。",R(91,424,266,21),13,Muted);
            Label(g,"表 ID 搜索上限",R(53,468,165,40));
            Label(g,model.RandomOnly?"3,000,000 帧":"90 分钟",R(221,468,148,40),14,Muted,false,2);
            if(!model.AutoSid){
                Label(g,"里 ID 搜索上限",R(53,510,165,40));
                Label(g,model.Region==1&&game>=3?"600,000 帧":"4,000,000 帧",R(221,510,148,40),14,Muted,false,2);
            }
            if(game>=3){
                Label(g,"劲敌名字",R(53,552,165,40));
                Label(g,model.OtherName==""?"游戏默认":model.OtherName,R(221,552,148,40),14,Muted,false,2);
            }
            Label(g,"刷取进度",R(435,190,118,35),18,Ink,true);
            Label(g,model.GameTitle,R(w-308,190,257,35),14,Muted,false,2);
            int middle=(230+h-155)/2;
            Label(g,"设置新游戏的表里 ID",R(435,middle-54,w-486,42),21,Ink,true,1);
            Label(g,"核对设置后点击「开始刷取」，已有存档会保留。",R(435,middle-6,w-486,30),14,Muted,false,1);
            Label(g,"运行状态",R(435,h-155,88,38),13,Muted);
            using(var edge=new Pen(Skin.C(Edge)))g.DrawLine(edge,X(435),X(h-112),X(w-51),X(h-112));
            Label(g,"独立新游戏",R(435,h-106,w-670,39),13,Muted);
        }
        internal Bag State(SessionPlan p){
            if(p!=model)return null;
            if(!revised&&state!=null)return state;
            gen=p.Gen;game=p.Game;page=p.Page;
            unit=Math.Max(.4f,Math.Min(1f,Math.Min(ClientSize.Width/1108f,ClientSize.Height/766f)));
            w=(int)Math.Round(ClientSize.Width/unit);h=(int)Math.Round(ClientSize.Height/unit);
            bool ok=p.Error=="",special=p.GbaStarter;
            buttons.Clear();
            if(p.ShowIds)return ThirdIds(p,ok);
            if(gen==5&&page==2){
                Add("hatchParty","孵化队伍",265,234,104,41,"outline",false,false);
            }else Add("target",Target,53,234,316,41,"dropdown",false,ok,0xfffaed);
            Add("guide",gen==3?"操作说明":"查看站位图",276,190,93,35,"help",false,ok);
            if(gen>=4&&page==1)
                Add("lookup","查找定点",164,190,91,35,"plain",false,ok);
            Add("shiny","仅闪光",53,403,116,34,"check",p.Shiny);
            Add("filters","筛选条件",271,403,98,34,"link",false,ok&&!(page==0&&gen==6));
            if(gen==6){
                if(page==1){
                    Add("source","全部定点",177,489,192,38,"dropdown",false,ok);
                    Add("note","查看停手要求",53,534,112,35,"plain",false,ok);
                }else if(page==2){
                    Add("source",PlaceName,177,446,192,38,"dropdown",false,ok);
                    Add("hatch","领到后自动孵化",53,489,188,36,"check",p.Hatch);
                }
            }else if(gen==4||gen==5){
                if(gen==4&&page==2){
                    Add("collect","自动领蛋",53,446,143,36,"check",p.Collect);
                    Add("hatch","自动孵化",216,446,153,36,"check",p.Hatch);
                }
                if(gen==5&&page==2){
                    Add("collect","自动生蛋",53,446,105,37,"check",p.Collect);
                    Add("hatch","自动孵化",160,446,106,37,"check",p.Hatch);
                    Add("eggCount","领 1 颗",270,446,99,37,"dropdown",false,ok);
                }
                if(page==0)Add("details","推进方式",53,486,316,36,"outline",false,ok);
                Add("seed",p.AutoClock&&(gen==4||p.Region==0)?"优先反查 Seed · 自动调时":"优先反查 Seed",53,534,226,36,"check",p.Reverse,ok);
                Add("clock","调节时间",281,534,88,36,"plain",false,ok);
            }else if(special){
                Add("catalog","定点一览",53,542,98,33,"plain",false,ok);
            }
            Add("import","导入存档",53,h-119,316,42,"button",false,ok,Gold);
            Add("columns","表格设置",w-143,229,92,33,"outline");
            Add("details","任务选项",w-294,h-106,103,39,"link",false,ok);
            string execute=page==2&&gen==5?(p.Hatch?"领取并孵化":"领取目标蛋"):"刷选中目标";
            Add("run",execute,w-177,h-106,126,39,"button",false,false);
            int tall=Face(15).Height+1;
            var box=R(221,356,148,40);
            box=new Rectangle(box.X+X(11),box.Y+(box.Height-tall)/2,box.Width-X(22),tall);
            var edit=new Bag{{"key","range"},{"text",p.Range},{"max",gen==3?7:10},{"box",box},{"enabled",true}};
            var labels=gen==6?(string[])SessionPlan.Fields6.Clone():SessionPlan.Fields;
            if(gen==6&&page==0)labels[15]="路/等";
            string status=ok?"":p.Error;
            state=new Bag{
                {"version","plan:"+gen+":"+p.Navigation},{"count",0},{"busy",false},{"locked",false},{"ids",false},
                {"task",page},{"commonHeader",true},{"headerHeight",X(65)},{"genBox",R(27,87,138,40)},
                {"inputs",new[]{edit}},{"buttons",buttons.ToArray()},{"unit",unit},{"longSeed",gen==5},
                {"grid",R(435,269,w-486,h-429)},{"labels",labels},{"selected",-1},{"sortIndex",-1},{"descending",false},
                {"empty",ok?"拖入存档，或点击「导入存档」开始":p.Error},{"emptyLink",ok},{"statusColor",ok?Muted:0xb23329},
                {"status",status},{"statusBox",ok?Rectangle.Empty:R(435,h-155,w-486,38)},{"gameIndex",game},{"region",p.Region},
                {"starter",p.Starter},{"hatch",p.Hatch},{"shiny",p.Shiny}
            };
            revised=false;
            return state;
        }
        void PaintCartridges(Graphics g){
            g.FillRectangle(Brushes.White,R(0,65,w,85));
            using(var p=new Pen(Skin.C(Edge))){
                g.DrawLine(p,0,X(149),Width,X(149));g.DrawLine(p,X(181),X(93),X(181),X(121));
            }
            Array.Clear(hits,0,hits.Length);
            int x=196;
            for(int pos=0;pos<SessionPlan.Titles[gen].Length;pos++){
                int k=(gen==6?Remakes:Regular)[pos];
                string title=SessionPlan.Titles[gen][k];int width=121;
                var r=hits[k]=R(x,71,width,72);
                if(game==k||hover==k)Box(g,r,game==k?0xfff4d3:Paper,game==k?0xffb900:Edge);
                Picture(g,(gen==3?"p":"cart")+Monsters[gen][k],R(x,74,width,40),true);
                VersionSprite.Caption(g,title,R(x+2,114,width-4,25),k==game,Skin.C(Ink));
                x+=width+10;
            }
            Box(g,R(w-145,90,114,34),0xf0f0ef,-1,9);
            for(int i=0;i<2;i++){
                var r=hits[5+i]=R(w-142+i*54,93,54,28);bool selected=i==model.Region;
                if(selected||hover==5+i)Box(g,r,selected?White:Paper);
                Label(g,SessionPlan.RegionNames[i],r,14,selected?Ink:Muted,selected,1);
            }
        }
        void Starters(Graphics g){
            bool hoenn=game<3;
            for(int i=0;i<3;i++){
                int x=53+i*108;
                var r=hits[7+i]=R(x,446,100,88);bool selected=i==model.Starter;
                Box(g,r,selected||hover==7+i?0xfffaed:White,selected?0xffb900:Edge);
                Picture(g,"p"+((hoenn?252:1)+i*3),R(x+22,451,55,45));
                Label(g,(hoenn?Hoenn:Kanto)[i],R(x,494,100,32),14,Ink,selected,1);
            }
        }
        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);
            if(model==null)return;
            if(revised)State(model);
            if(w<800)return;
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            PaintCartridges(g);
            Box(g,R(29,173,364,h-228),White,Edge,11);Box(g,R(413,173,w-442,h-228),White,Edge,11);
            if(model.ShowIds)PaintThirdIds(g);
            else{
            Label(g,SessionPlan.Tasks[page],R(52,190,110,35),18,Ink,true);
            if(gen==5&&page==2){
                Box(g,R(53,234,203,41),0xfffaed,0xffdf83);
                Label(g,Target,R(66,234,183,41),14,Ink,true);
            }
            Box(g,R(53,285,316,59),Paper);
            Picture(g,"MapPinmuted",R(65,297,17,17));
            var lines=Hint.Split('\n');
            for(int i=0;i<lines.Length;i++)Label(g,lines[i],R(91,292+22*i,270,21),13,Muted);
            Label(g,gen<=4?"搜索范围（帧）":"搜索范围（次）",R(53,356,163,40));
            Box(g,R(221,356,148,40),White,0xdddeda);
            if(model.GbaStarter)Starters(g);
            else if(page==2&&gen==6)Label(g,"寄放屋",R(53,446,120,38));
            else if(page!=2||gen!=4&&gen!=5){
                Label(g,page==0?"种类":page==2?"培育屋":"地点",R(53,446,88,37));
                Label(g,page==0?"读取后可选":PlaceName,R(146,446,223,37),14,Muted,false,2);
                if(page==1&&gen==6)Label(g,"来源",R(53,489,84,38));
                if(page==0&&gen==6){
                    Label(g,"地点",R(53,489,84,38));Label(g,PlaceName,R(146,489,223,38),14,Muted,false,2);
                }
            }
            Label(g,"预测目标",R(435,190,84,35),18,Ink,true);
            Box(g,R(521,196,28,23),Paper);Label(g,"0",R(521,195,28,25),13,Muted,true,1);
            using(var p=new Pen(Skin.C(Edge)))g.DrawLine(p,X(435),X(h-112),X(w-51),X(h-112));
            }
            Label(g,"●",R(30,h-46,18,38),9,0x279b75);
            Label(g,model.GameTitle,R(53,h-46,269,38),13,Muted);
        }
        int At(Point at){
            for(int i=0;i<hits.Length;i++)if(hits[i].Contains(at))return i;
            return -1;
        }
        protected override void OnMouseMove(MouseEventArgs e){
            base.OnMouseMove(e);int i=At(e.Location);if(i==hover)return;
            hover=i;Cursor=i>=0?Cursors.Hand:Cursors.Default;Invalidate();
        }
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=-1;Invalidate();}
        protected override void OnMouseClick(MouseEventArgs e){
            base.OnMouseClick(e);if(e.Button!=MouseButtons.Left||model==null||!model.Active)return;
            int i=At(e.Location);
            if(i<0)return;
            if(i<5)model.Select(i,model.Region);
            else if(i<7)model.Select(model.Game,i-5);
            else if(i<10)model.SelectStarter(i-7);
            else model.Connect("keys");
        }
    }
}
