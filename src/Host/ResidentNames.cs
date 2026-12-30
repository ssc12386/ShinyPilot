using System;
using System.Drawing;
using System.Windows.Forms;
using System.Text;

internal sealed partial class ResidentHost {
    // Keep names for generation three on the existing game-specific path.
    static class ThirdNames {
        internal static string DefaultHero(bool jp,int game,bool girl){return ResidentNames.DefaultHero(jp,game,girl);}
        internal static string Clean(string input,bool jp){return ResidentNames.Clean(input,jp);}
        internal static bool Valid(string text,bool jp){return ResidentNames.Valid(text,jp);}
        internal static string[] Edit(Form parent,string region,int game,bool girl,string current,string other){
            return ResidentNames.EditCore(parent,region,game,girl,current,other,false);
        }
    }
    static class ResidentNames {
        internal static string[] Plan(Form parent,string language,int game,bool live,string[] codes,string[] labels,Func<string,string[]> load){
            if(codes==null||labels==null||load==null||codes.Length!=labels.Length||Array.IndexOf(codes,language)<0)return null;
            return EditCore(parent,language,game,false,"","",true,live,codes,labels,load);
        }
        const string Letters="ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
        const string Hira="あいうえおかきくけこさしすせそたちつてとなにぬねのはひふへほまみむめもやゆよらりるれろわをんぁぃぅぇぉゃゅょっ";
        const string Kata="アイウエオカキクケコサシスセソタチツテトナニヌネノハヒフヘホマミムメモヤユヨラリルレロワヲンァィゥェォャュョッ";
        const string Voiced="がぎぐげござじずぜぞだぢづでどばびぶべぼぱぴぷぺぽガギグゲゴザジズゼゾダヂヅデドバビブベボパピプペポ";
        const string JpSymbols="ー！？。・…『』「」♂♀／　";
        const string UsSymbols="!?.,-/'‘“”…♂♀";

        internal static string DefaultHero(bool jp,int game,bool girl){
            if(!jp)return game<3?(girl?"MAY":"BRENDAN"):(girl?"LEAF":"RED");
            return game<3?(girl?"ハルカ":"ユウキ"):(girl?"リーフ":"レッド");
        }
        internal static string Clean(string input,bool jp){
            if(input==null)return "";
            string text=input.Trim();
            try{text=text.Normalize(NormalizationForm.FormC);}
            catch(ArgumentException){return "";}
            // Match normalize_name in the Japanese worker. Do not apply
            // FormKC to the entire string: it would expand the ellipsis.
            if(jp)text=text.Replace(' ','　').Replace('!','！').Replace('?','？').Replace('/','／');
            return text;
        }
        internal static bool Valid(string text,bool jp){
            if(String.IsNullOrEmpty(text)||text.Length>(jp?5:7))return false;
            string allowed=jp?Letters+Hira+Kata+Voiced+JpSymbols:Letters+UsSymbols;
            foreach(char ch in text)if(allowed.IndexOf(ch)<0)return false;
            return true;
        }
        // Match the touch targets in IdFlow7.Locate. The Chinese game stores
        // letters and digits at full width, even when entered from an ASCII key.
        const string PlanSymbols="!♂♀+-*/=%()";
        static string PlanText(string text,string region){
            var buf=(text??"").ToCharArray();
            for(int i=0;i<buf.Length;i++){
                char ch=buf[i];
                if(ch>='！'&&ch<='～')ch=(char)(ch-0xfee0);
                if(region=="ZH-CN"&&Letters.IndexOf(ch)>=0)ch=(char)(ch+0xfee0);
                buf[i]=ch;
            }
            return new string(buf);
        }
        static bool TooManyDigits(string normalized){
            int digits=0;
            foreach(char ch in normalized)if(char.IsDigit(ch)&&++digits>5)return true;
            return false;
        }
        static bool PlanValid(string text,string region){
            if(String.IsNullOrEmpty(text))return true;
            if(text.Length>(region=="EN"?12:6))return false;
            string allowed=region=="JP"?Hira:region=="EN"?Letters+PlanSymbols:
                region=="ZH-CN"?PlanText(Letters,region):"";
            string normalized=PlanText(text,region);
            foreach(char ch in normalized)if(allowed.IndexOf(ch)<0)return false;
            return !TooManyDigits(normalized);
        }
        // The result is a five-field message. Region and version are checked
        // again by the Tk thread before any variables are changed.
        internal static string[] EditCore(Form parent,string region,int game,bool girl,string current,string other,bool plan,bool live=false,string[] codes=null,string[] labels=null,Func<string,string[]> load=null){
            bool jp=region==(plan?"JP":"jp"),hasRival=!plan&&game>=3;
            if(plan ? game<0||game>=4 : !jp&&region!="us"||game<0||game>=5)return null;
            int limit=plan?(region=="EN"?12:6):jp?5:7;
            bool supported=!plan||jp||region=="ZH-CN"||region=="EN";
            Color ink=Color.FromArgb(32,37,46),muted=Color.FromArgb(94,102,119);
            Color paper=Color.FromArgb(244,245,247),gold=Color.FromArgb(255,207,66);
            using(var normal=new Font("Microsoft YaHei UI",10f))
            using(var large=new Font(normal.FontFamily,12f))
            using(var d=new Form{Text="主角起名",Name="trainerNames",StartPosition=FormStartPosition.CenterParent,
              FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,ShowInTaskbar=false,
              AutoScaleDimensions=new SizeF(96f,96f),AutoScaleMode=AutoScaleMode.Dpi,
              ClientSize=new Size(570,470),BackColor=Color.White,ForeColor=ink,Font=normal}){
                d.SuspendLayout();
                Func<string,int,int,int,Label> caption=(label,x,y,w)=>{
                    var l=new Label{Text=label,UseMnemonic=false,TextAlign=ContentAlignment.MiddleLeft,Bounds=new Rectangle(x,y,w,30)};
                    d.Controls.Add(l);return l;
                };
                Func<string,int,int,int,Button> button=(label,x,y,w)=>{
                    var b=new Button{Text=label,UseMnemonic=false,BackColor=paper,Cursor=Cursors.Hand,FlatStyle=FlatStyle.Flat,
                                     UseVisualStyleBackColor=false,Bounds=new Rectangle(x,y,w,36)};
                    b.FlatAppearance.BorderSize=0;b.FlatAppearance.MouseOverBackColor=Color.FromArgb(255,234,171);
                    d.Controls.Add(b);return b;
                };
                ComboBox language=null;
                if(plan){
                    caption(live?"游戏语言（已锁定）":"游戏语言",22,12,154);
                    language=new ComboBox{Name="nameLanguage",AccessibleName="游戏语言",DropDownStyle=ComboBoxStyle.DropDownList,
                        Enabled=!live,Bounds=new Rectangle(22,47,144,32),TabIndex=0};
                    language.Items.AddRange(labels);
                    language.SelectedIndex=Array.IndexOf(codes,region);
                    d.Controls.Add(language);
                }
                caption("主角名字",plan?181:22,12,165);
                if(hasRival)caption("劲敌名字",207,12,151);
                var hero=new TextBox{Name="heroName",AccessibleName="主角名字",Text=current,Font=large,MaxLength=plan?32767:limit,Bounds=new Rectangle(plan?181:22,46,plan?197:168,32),TabIndex=plan?1:0};
                var rival=new TextBox{Name="friendName",AccessibleName="劲敌名字",Text=hasRival?other:"",
                    Visible=hasRival,TabStop=hasRival,Font=large,MaxLength=limit,Bounds=new Rectangle(207,46,157,32),TabIndex=1};
                var boy=new RadioButton{Name="boy",Text="男主角",Checked=!girl,Bounds=new Rectangle(390,41,84,37),TabIndex=2};
                var female=new RadioButton{Name="girl",Text="女主角",Checked=girl,Bounds=new Rectangle(474,41,86,37),TabIndex=3};
                d.Controls.AddRange(new Control[]{hero,rival,boy,female});
                var focus=hero;
                hero.GotFocus+=(s,e)=>focus=hero;rival.GotFocus+=(s,e)=>focus=rival;
                female.CheckedChanged+=(s,e)=>{
                    if(!plan&&hero.Text==DefaultHero(jp,game,!female.Checked))
                        hero.Text=DefaultHero(jp,game,female.Checked);
                };
                ComboBox bank=null;
                string[] pages=null;
                if(!plan){
                    bank=new ComboBox{Name="letterBank",AccessibleName="字符类型",DropDownStyle=ComboBoxStyle.DropDownList,
                        Bounds=new Rectangle(22,102,167,32),TabIndex=4};
                    d.Controls.Add(bank);
                    bank.Items.Add("字母和数字");
                    if(jp)bank.Items.AddRange(new[]{"平假名","片假名","浊音和半浊音"});
                    bank.Items.Add("符号");
                    pages=jp?new[]{Letters,Hira,Kata,Voiced,JpSymbols}:new[]{Letters,UsSymbols};
                }
                var back=button("退格",385,97,78);back.Name="backspaceName";
                var reset=button("清空",471,97,77);reset.Name="clearName";
                back.Click+=(s,e)=>{
                    if(focus.SelectionLength==0&&focus.SelectionStart>0)focus.Select(focus.SelectionStart-1,1);
                    focus.SelectedText="";focus.Focus();
                };
                reset.Click+=(s,e)=>{focus.Clear();focus.Focus();};
                var keys=new Button[65];
                for(int k=0;k<keys.Length;k++){
                    var b=keys[k]=button("",22+k%13*41,148+k/13*41,35);
                    b.Name="letter"+k;b.TabStop=false;
                    b.Click+=(s,e)=>{
                        if(focus.TextLength-focus.SelectionLength<limit)focus.SelectedText=(string)b.Tag;
                        focus.Focus();focus.SelectionLength=0;
                    };
                }
                Action<int> refresh=i=>{
                    if(i<0||pages==null||i>=pages.Length)return;
                    string page=pages[i];
                    for(int k=0;k<keys.Length;k++){
                        string ch=k<page.Length?page[k].ToString():"";
                        var b=keys[k];b.Tag=ch;b.Text=ch=="　"?"空":ch;b.Visible=ch.Length>0;
                        b.AccessibleName=ch=="　"?"空格":ch;
                    }
                };
                if(!plan){
                    bank.SelectedIndexChanged+=(s,e)=>refresh(bank.SelectedIndex);
                    bank.SelectedIndex=0;
                }
                var advice=caption("",22,354,526);advice.Height=56;advice.Name="nameHint";
                string format=jp?"日版限 1–5 个字符，可用假名、英文字母、数字和符号。":"美版限 1–7 个字符，可用英文字母、数字和符号。";
                string initial=format+"\r\n"+(hasRival?"劲敌名字留空时使用游戏默认名。":"开始刷取后会自动填写主角名字。");
                var defaults=button("恢复默认",22,417,105);defaults.Visible=!plan;defaults.Name="defaultNames";
                defaults.Click+=(s,e)=>{hero.Text=DefaultHero(jp,game,female.Checked);rival.Clear();hero.Focus();hero.SelectAll();};
                var cancel=button("取消",328,417,84);cancel.Name="cancelNames";cancel.DialogResult=DialogResult.Cancel;d.CancelButton=cancel;
                var save=button(plan?"保存计划":"保存设置",420,417,128);save.Name="saveNames";save.BackColor=gold;d.AcceptButton=save;
                EventHandler restore=(s,e)=>{
                    bool valid=!plan||PlanValid(hero.Text,region);
                    save.Enabled=valid;
                    advice.Text=valid?initial:
                        hero.TextLength>limit?"名字过长。"+format:
                        !jp&&supported&&TooManyDigits(PlanText(hero.Text,region))?
                            "名字中最多能用 5 个数字。请删掉多出的数字，或改成字母。":
                            "名字含不支持的字符。"+format;
                    advice.ForeColor=valid?muted:Color.FromArgb(178,51,41);
                };
                hero.TextChanged+=restore;rival.TextChanged+=restore;
                if(plan){
                    var tabs=new Button[4];
                    var tabNames=new[]{"Letters","Numbers","Hira","Symbols"};
                    var tabText=new[]{"字母","数字","平假名","符号"};
                    Action<int> showPage=index=>{
                        for(int i=0;i<tabs.Length;i++){
                            tabs[i].BackColor=i==index?gold:paper;
                            tabs[i].AccessibleDescription=i==index?"已选":"未选";
                        }
                        refresh(index);
                        hero.Focus();
                    };
                    for(int i=0;i<tabs.Length;i++){
                        int index=i;
                        var tab=tabs[i]=button(tabText[i],22,97,98);
                        tab.Name="page"+tabNames[i];tab.TabIndex=4+i;
                        tab.Click+=(s,e)=>showPage(index);
                    }
                    back.TabIndex=8;reset.TabIndex=9;cancel.TabIndex=10;save.TabIndex=11;
                    var manual=caption("请在游戏中手动起名。",22,170,490);
                    var drafts=new System.Collections.Generic.Dictionary<string,string[]>();
                    Action populate=()=>{
                        jp=region=="JP";supported=jp||region=="EN"||region=="ZH-CN";
                        limit=region=="EN"?12:6;
                        format=jp?"自动起名支持平假名，最多 6 个字符。":
                            region=="EN"?"字母、数字和符号共限 12 个字符，数字最多 5 个。":
                            region=="ZH-CN"?"字母和数字共限 6 个字符，数字最多 5 个。游戏中显示为全角。":
                            "当前语言不支持自动起名。请在游戏内手动输入。";
                        initial=format+"\r\n"+(live?"游戏运行中，语言跟随游戏。":"保存后会同步游戏语言。")+
                            (supported?"清空并保存可手动起名。":"");
                        pages=new[]{supported&&!jp?PlanText(Letters.Substring(0,52),region):"",
                            supported&&!jp?PlanText(Letters.Substring(52),region):"",jp?Hira:"",region=="EN"?PlanSymbols:""};
                        int slot=0;
                        for(int i=0;i<tabs.Length;i++){
                            bool visible=pages[i].Length>0;
                            tabs[i].Visible=visible;
                            if(visible)tabs[i].Left=22+slot++*110;
                        }
                        manual.Visible=!supported;
                        hero.ReadOnly=!supported;hero.ImeMode=jp?ImeMode.NoControl:ImeMode.Disable;
                        string[] old;
                        if(!drafts.TryGetValue(region,out old))old=load(region);
                        bool present=old!=null&&old.Length>=4&&old[0]==region;
                        female.Checked=present&&old[2]=="1";boy.Checked=!female.Checked;
                        hero.Text=present?old[3]:"";
                        showPage(jp?2:0);hero.SelectAll();restore(null,EventArgs.Empty);
                    };
                    language.SelectedIndexChanged+=(s,e)=>{
                        int index=language.SelectedIndex;
                        if(index<0||index>=codes.Length||codes[index]==region)return;
                        if(live){language.SelectedIndex=Array.IndexOf(codes,region);return;}
                        drafts[region]=new[]{region,game.ToString(),female.Checked?"1":"0",hero.Text};
                        region=codes[index];populate();
                    };
                    populate();
                }else restore(null,EventArgs.Empty);
                string[] result=null;
                save.Click+=(s,e)=>{
                    string first=plan?PlanText(hero.Text,region):Clean(hero.Text,jp),second=hasRival?Clean(rival.Text,jp):"";
                    bool heroOk=plan?PlanValid(first,region):Valid(first,jp);
                    if(!heroOk||second.Length>0&&!Valid(second,jp)){
                        advice.Text=plan?format:"请检查"+(heroOk?"劲敌":"主角")+"名字。"+format;
                        advice.ForeColor=Color.FromArgb(178,51,41);
                        var bad=heroOk?rival:hero;bad.Focus();bad.SelectAll();return;
                    }
                    result=new[]{region,game.ToString(),female.Checked?"1":"0",first,second};
                    d.DialogResult=DialogResult.OK;
                };
                d.Shown+=(s,e)=>{hero.Focus();hero.SelectAll();};
                d.ResumeLayout(true);
                return d.ShowDialog(parent)==DialogResult.OK?result:null;
            }
        }
    }
}
