using System;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Globalization;
using System.Text;

sealed class NameDialog:UI {
 readonly TextBox field;
 readonly Label counter,note;
 readonly ComboBox language,gender;
 readonly Panel panel;
 readonly Button[] tabs=new Button[4];
 readonly Button alternate;
 bool caps=true;
 readonly Button accept;
 readonly bool wasNamed;
 readonly ToolTip help=new ToolTip();
 NameKeys keyboard;
 int page;
 public int Lang{get{return language.SelectedIndex;}}
 public int Gender{get{return gender.SelectedIndex;}}
 public string Value{get{return field.Text;}}
 public NameDialog(string input,int index,int trainer,bool lockLanguage=false){
    wasNamed=!string.IsNullOrEmpty(input);Name="trainerNames";
    Text="主角起名";ClientSize=new Size(664,494);MaximizeBox=MinimizeBox=false;
    FormBorderStyle=FormBorderStyle.FixedDialog;StartPosition=FormStartPosition.CenterParent;
    L(this,"主角起名",22,10,174,40,20,true);
    L(this,"游戏语言",250,14,88,34,15);
    language=Combo(this,341,18,163,NameKeys.Labels);language.Name="gameLanguage";language.SelectedIndex=index;language.Enabled=!lockLanguage;
    gender=Combo(this,514,18,127,new[]{"男主角","女主角"});gender.Name="trainerGender";gender.SelectedIndex=trainer;
    field=Put(this,new TextBox{Text=input,Font=FontAt(21),BorderStyle=BorderStyle.FixedSingle,Name="trainerText"},23,63,529,34);
    counter=L(this,"",553,63,88,34,15,true);counter.TextAlign=ContentAlignment.MiddleRight;
    for(int i=0;i<tabs.Length;i++){
       int t=i;tabs[i]=B(this,"",23+127*i,111,121,34,()=>ShowPage(t));
    }
    alternate=B(this,"QWERTY",539,111,102,34,()=>ShowPage(-1));
    panel=Put(this,new Panel{BackColor=Page},23,155,620,215);
    B(this,"空格",23,378,166,35,()=>Insert(" "));
    B(this,"退格",197,378,93,35,Back);
    B(this,"清空",298,378,91,35,()=>{field.Clear();field.Focus();});
    var cancel=B(this,"取消",423,378,85,35,()=>{DialogResult=DialogResult.Cancel;});
    cancel.Name="cancelNames";CancelButton=cancel;
    accept=B(this,"保存设置",516,378,125,35,()=>{if(Value!=""||!wasNamed)keyboard.Encode(Value);DialogResult=DialogResult.OK;},true);
    accept.Name="saveNames";
    AcceptButton=accept;
    note=L(this,"",24,420,615,64,14);
    field.TextChanged+=(s,e)=>UpdateNote();
    language.SelectedIndexChanged+=(s,e)=>ResetKeys();
    ResetKeys();Shown+=(s,e)=>{field.SelectionStart=field.TextLength;field.Focus();};
    FormClosed+=(s,e)=>help.Dispose();
 }
 void ResetKeys(){
    keyboard=new NameKeys(NameKeys.Languages[Lang]);
    alternate.Text=keyboard.Language==3?"AZERTY":keyboard.Language==5?"QWERTZ":"QWERTY";
    for(int i=0;i<tabs.Length;i++){
      tabs[i].Visible=i<keyboard.Pages.Length;
      if(i<keyboard.Pages.Length)tabs[i].Text=keyboard.Pages[i];
    }
    ShowPage(0);UpdateNote();
 }
 void RomanLayout(){
    string[] rows=keyboard.Language==3?new[]{"1234567890","AZERTYUIOP","QSDFGHJKLM","WXCVBN"}:
       keyboard.Language==5?new[]{"1234567890","QWERTZUIOP","ASDFGHJKL","YXCVBNM"}:
       new[]{"1234567890","QWERTYUIOP","ASDFGHJKL","ZXCVBNM"};
    for(int y=0;y<4;y++){
       string row=caps?rows[y]:rows[y].ToLowerInvariant();
       for(int x=0;x<row.Length;x++){
         string s=row[x].ToString();
         B(panel,s,(620-58*row.Length)/2+x*58,y*43,53,39,()=>Insert(s)).Font=FontAt(17);
       }
    }
    B(panel,caps?"切换小写":"切换大写",20,172,141,39,()=>{caps=!caps;ShowPage(-1);},true);
    string extra=keyboard.Japanese?"ー、。！？★♪♥":".,!?-★♪♥";
    for(int i=0;i<extra.Length;i++){
       string s=extra[i].ToString();
       B(panel,s,166+i*55,172,50,39,()=>Insert(s)).Font=FontAt(17);
    }
 }
 void UpdateNote(){
   counter.Text=new StringInfo(Value).LengthInTextElements+" / "+keyboard.Limit;
   accept.Enabled=false;accept.Text=wasNamed&&Value==""?"关闭自动起名":"保存设置";
   try{
     if(Value!=""){keyboard.Encode(Value);accept.Enabled=true;}
     else if(wasNamed){accept.Enabled=true;note.ForeColor=Muted;note.Text="保存后清除已设的主角名。下次可在游戏内手动起名。";return;}
     note.ForeColor=Muted;
     note.Text=keyboard.Japanese?"假名、英文和符号可以混用。先选假名，再点浊音或半浊音。英文字母和数字会按游戏规则转为全角。":
       keyboard.Language==8?"按韩文键盘顺序组合音节，或直接粘贴韩文名字。可混用英文、数字和符号。":
       "可直接打字或粘贴，保留大小写。最多使用 5 个数字，游戏还会检查名字是否可用。";
   }catch(Exception ex){note.Text=ex.Message;note.ForeColor=Color.Firebrick;}
 }
 void ShowPage(int p){
    page=p;panel.SuspendLayout();
    try{
      while(panel.Controls.Count>0)panel.Controls[0].Dispose();
      for(int j=0;j<tabs.Length;j++){
        tabs[j].BackColor=j==page?Skin.Blue:Color.White;tabs[j].ForeColor=j==page?Color.White:Skin.Ink;
      }
      alternate.BackColor=p<0?Skin.Blue:Color.White;alternate.ForeColor=p<0?Color.White:Skin.Ink;
      if(p<0){RomanLayout();return;}
      foreach(var k in keyboard.Keys.Where(x=>x.Page==p&&x.Column>=0&&x.Label!=" ")){
        string s=k.Label;
        var b=B(panel,s,k.Column*48,k.Row*43,43,39,()=>Insert(s));b.Font=FontAt(s.Length>1?15:17);
        b.AccessibleName=s;
      }
      if(keyboard.Japanese&&page<2){
        var dak=B(panel,"゛",576,0,43,39,()=>Mark('\u3099'));
        var han=B(panel,"゜",576,43,43,39,()=>Mark('\u309a'));
        help.SetToolTip(dak,"浊音");help.SetToolTip(han,"半浊音");
      }
    }finally{panel.ResumeLayout();}
 }
 void Mark(char mark){
   int n=field.SelectionStart;
   if(n==0)return;
   string v=(field.Text[n-1].ToString()+mark).Normalize(NormalizationForm.FormC);
   if(v.Length==1&&keyboard.Keys.Any(k=>k.Label==v)){field.Select(n-1,1);Insert(v);}
   else{note.Text="请先选能加这个音标的假名。";note.ForeColor=Color.Firebrick;}
 }
 string strokes="";
 int strokeStart,strokeEnd;
 void Insert(string s){
    int start=field.SelectionStart,length=field.SelectionLength;
    field.Focus();field.Select(start,length);
    if(keyboard.Language==8&&s.Length==1&&s[0]>='ㄱ'&&s[0]<='ㅣ'){
      if(field.SelectionLength!=0||strokes==""||field.SelectionStart!=strokeEnd||
         field.Text.Substring(strokeStart,strokeEnd-strokeStart)!=NameKeys.JoinKorean(strokes)){
        strokeStart=field.SelectionStart;strokes="";
      }else field.Select(strokeStart,strokeEnd-strokeStart);
      strokes+=s;field.SelectedText=NameKeys.JoinKorean(strokes);strokeEnd=field.SelectionStart;
    }else{strokes="";field.SelectedText=s;}
    field.Focus();
 }
 void Back(){
    strokes="";
    if(field.SelectionLength==0&&field.SelectionStart>0){
       int end=field.SelectionStart;
       int i=StringInfo.ParseCombiningCharacters(Value.Substring(0,end)).Last();
       field.Select(i,end-i);
    }
    field.SelectedText="";field.Focus();
 }
}

partial class Pilot {
 TextBox trainerName;
 Picker trainerLang,trainerGender;
 ActionButton typeName;
 NameChoice pendingName;
 bool CanBeginId{get{return page==3&&save==null&&!verifiedID.HasValue&&!firstSaveReady&&(!ready&&rows.Count==0||DirectTid)&&(!launched||opened);}}
 bool HasName{get{return trainerName!=null&&trainerName.TextLength>0;}}
 void BuildNameInput(){
    trainerName=Entry(idBottom,"");trainerName.Name="trainerName";trainerName.Font=Skin.Font(11);
    trainerLang=List(idBottom,10,28);trainerLang.Name="trainerLang";Fill(trainerLang,NameKeys.Labels);
    trainerLang.SelectedIndex=Array.IndexOf(NameKeys.Languages,1);
    trainerLang.AccessibleName="新游戏语言";
    trainerGender=List(idBottom,10,28);trainerGender.Name="trainerGender";Fill(trainerGender,new[]{"男主角","女主角"});
    typeName=Btn(idBottom,"",OpenKeyboard);typeName.Name="keyboard";typeName.Font=Skin.Font(10,true);typeName.Soft=true;
    tips.SetToolTip(trainerName,"键盘输入、粘贴或点右边的虚拟键盘。留空时手动开始。");
    tips.SetToolTip(trainerLang,"新游戏选日语时使用日本主机和东京都，选英语时使用美区主机和美国。开局后固定。");
    BuildLooks();
    trainerName.TextChanged+=(s,e)=>NameChanged();
    trainerLang.SelectedIndexChanged+=(s,e)=>NameChanged();
    trainerGender.SelectedIndexChanged+=(s,e)=>NameChanged();
 }
 void OpenKeyboard(){
    using(var d=new NameDialog(trainerName.Text,trainerLang.SelectedIndex,trainerGender.SelectedIndex,launched)){
      if(d.ShowDialog(TopLevelControl??this)!=DialogResult.OK)return;
      trainerLang.SelectedIndex=d.Lang;trainerGender.SelectedIndex=d.Gender;trainerName.Text=d.Value;
#if SIX_DESK
      if(!launched)suiteRegion=ChosenLanguage==2?"us":"jp";
      Status(HasName?"已保存主角名。":"已关闭自动起名。");Buttons();
#endif
    }
 }
 void NameChanged(){
   if(building||busy||page!=3||!layoutReady)return;
   if(DirectTid){
      expanded=false;
      Status(HasName?"点「开始刷取」即可。":"请填写主角名。");
   }
   NameHint();Buttons();
 }
 void NameHint(){
   if(v>=2)desc.Text="新游戏开场";
   if(v<2&&!verifiedID.HasValue&&save==null){
      hint.Text=HasName?"用"+trainerLang.Text+"开始新游戏。点「开始刷取」自动取名，列出编号后手选一行。":"选择游戏语言、性别和形象，填写名字。新游戏确认语言后不能中途更改。";
      return;
   }
   if(opened&&save!=null){hint.Text="当前进度已有编号。点「另开新游戏」使用独立进度。";return;}
   if(verifiedID.HasValue){
      if(directIdResult!=null)desc.Text="已命中  ·  "+directIdResult.Label;
      hint.Text=idOutput!=null?"已导出。点主角名定位存档。":firstSaveReady?"游戏内存档已核对。点「一键导出」另存到新文件。":
          paused?"已命中。点「继续游戏」，等能自由走动后点「一键导出」。":SaveKeys;
      return;
   }
   if(DirectTid){
      desc.Text="目标表 ID  ·  "+tid.Text.Trim();
      hint.Text=(HasName?"点「开始刷取」，自动取名、核对并导出存档。":"填好主角名，再点「开始刷取」。")+
         (filter.TSV<0?"里 ID 不限。":"同时匹配 TSV "+filter.TSV.ToString("D4")+"。");
      return;
   }
   if(HasIdRequest&&CanBeginId){
      hint.Text="点「开始刷取」，按填写的编号反查启动时间，命中后自动保存并导出。";
      return;
   }
   hint.Text=HasName?"点「开始刷取」列出 ID。选中一行后再点「开始刷取」，命中后自动导出。":
       "选好语言，点选男主角或女主角，填名字后点「开始刷取」。无需操作游戏。";
 }
 void LayoutNameInput(){
   int w=idBottom.Width;
   bool ok=CanBeginId;
   trainerName.Enabled=trainerGender.Enabled=typeName.Enabled=ok;
   trainerLang.Enabled=ok&&!launched;
   idLimit.Text=v<2?"最大额外推进":"最大重选次数";
   idHelp.Text="游戏语言";idHelp.Visible=!compact&&v>=2;
   trainerLang.Visible=true;trainerGender.Visible=!compact&&v<2;
   idGuide.Text=v<2?"查看停手画面":"刷取说明";
   int y=compact?3:70,bw=compact?61:80;
   int left=compact?97:12;
   trainerName.SetBounds(left,y,w-left-18-bw,27);typeName.SetBounds(w-bw-12,y-1,bw,30);
   typeName.Text="键盘";
   idGuide.Visible=!compact;
   LayoutLooks(w,ok&&!busy);
   if(compact)trainerLang.SetBounds(9,3,82,27);
 }
 int ChosenLanguage{get{return trainerLang==null||trainerLang.SelectedIndex<0?1:NameKeys.Languages[trainerLang.SelectedIndex];}}
 NameChoice GetName(){
    return new NameChoice(ChosenLanguage,trainerGender.SelectedIndex,trainerName.Text,v<2?appearance:0);
 }
 void BeginId(){
    if(busy||!CanBeginId||!HasName)return;
    if(!launched){NewGame(HasIdRequest);return;}
    if(HasIdRequest){LookupCriteria();return;}
    var plan=GetName();ReadCriteria();PrepareIdList(plan);
 }
 void PrepareIdList(NameChoice plan){
    InvalidateRead();hunt=new Hunt(game,v,Tell,PaintFrame);
    runCaption="正在查找表里 ID";
    Submit(()=>hunt.PrepareId(plan),()=>{
       if(v<2)source=game.Frame.Copy();
       profile.Text=trainerName.Text+"    ·    "+trainerLang.Text+"    ·    "+trainerGender.Text+"    ·    待选 ID";
       RefreshRows();
    });
 }
 void ShowTrainer(){
   var p=hunt.Start.Player;
   if(v<2)appearance=hunt.KalosAppearance;
   trainerName.Text=new NameKeys(p.Language).Display(p.OT);
   trainerLang.SelectedIndex=Array.IndexOf(NameKeys.Languages,p.Language);trainerGender.SelectedIndex=p.Gender;
   profile.Text=trainerName.Text+"    ·    "+trainerLang.Text+"    ·    "+trainerGender.Text+"    ·    待选 ID";
 }
}
