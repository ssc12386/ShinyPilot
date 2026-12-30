using System;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;

partial class Window {
#if !FOURTH
 bool autoNames,heroGirl;
 string heroName="Pilot";
#endif
 bool JapaneseName {
  get{
#if FOURTH
   return p.Game.Jp;
#else
   return Code.EndsWith("J");
#endif
  }
 }
 bool WantsRival {
  get{
#if FOURTH
   return !p.Game.Johto;
#else
   return false;
#endif
  }
 }
 bool CanFillNow{
  get{
#if FOURTH
   return p.Live&&p.NewTrainer&&!p.Held&&!busy;
#else
   return p.Live&&p.NewGame&&!p.Held&&!busy;
#endif
  }
 }
 bool NameValid(string value){
#if FOURTH
  return IntroNames.ValidFor(p.Game,value);
#else
  return IntroName5.ValidFor(value,JapaneseName);
#endif
 }
 bool AutoNameReady{
  get{
   if(!autoNames||!NameValid(heroName))return false;
#if FOURTH
   if(WantsRival&&!NameValid(friendName))return false;
#endif
   return true;
  }
 }
 void EditTrainer(){
  if(busy)return;
  bool jp=JapaneseName,second=WantsRival,live=CanFillNow;
  int limit=jp?5:7;
  var ink=Color.FromArgb(32,37,46);var grey=Color.FromArgb(94,102,119);
  var yellow=Color.FromArgb(255,207,66);var paper=Color.FromArgb(244,245,247);
  using(var d=new Form{Text="主角起名",Name="trainerNames",StartPosition=FormStartPosition.CenterParent,
    FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,ShowInTaskbar=false,
    AutoScaleDimensions=new SizeF(96,96),AutoScaleMode=AutoScaleMode.Dpi,ClientSize=new Size(570,470),
    BackColor=Color.White,ForeColor=ink,Font=new Font("Microsoft YaHei UI",10f)}){
   Func<string,int,int,int,Label> caption=(s,x,y,w)=>{
    var label=new Label{Text=s,TextAlign=ContentAlignment.MiddleLeft,Bounds=new Rectangle(x,y,w,30)};
    d.Controls.Add(label);return label;
   };
   Func<string,int,int,int,Button> button=(text,x,y,w)=>{
    var btn=new Button{Text=text,FlatStyle=FlatStyle.Flat,BackColor=paper,Cursor=Cursors.Hand,
      UseVisualStyleBackColor=false,Bounds=new Rectangle(x,y,w,36),UseMnemonic=false};
    btn.FlatAppearance.BorderSize=0;btn.FlatAppearance.MouseOverBackColor=Color.FromArgb(255,234,171);
    d.Controls.Add(btn);return btn;
   };
   caption("主角名字",22,12,190);
   var hero=new TextBox{Name="heroName",Text=heroName,Bounds=new Rectangle(22,46,168,32),MaxLength=limit,Font=new Font(d.Font.FontFamily,12f)};
   var rival=new TextBox{Name="friendName",Bounds=new Rectangle(207,46,157,32),MaxLength=limit,Visible=second,Font=hero.Font};
   var focus=hero;
#if FOURTH
   rival.Text=friendName;
#endif
   if(second)caption("劲敌名字",207,12,145);
   var boy=new RadioButton{Name="boy",Text="男主角",Checked=!heroGirl,Bounds=new Rectangle(390,41,84,37)};
   var girl=new RadioButton{Name="girl",Text="女主角",Checked=heroGirl,Bounds=new Rectangle(474,41,86,37)};
   d.Controls.AddRange(new Control[]{hero,rival,boy,girl});
   hero.GotFocus+=(s,e)=>focus=hero;rival.GotFocus+=(s,e)=>focus=rival;
   var bank=new ComboBox{Name="letterBank",DropDownStyle=ComboBoxStyle.DropDownList,Bounds=new Rectangle(22,102,167,32)};
   d.Controls.Add(bank);bank.Items.Add("字母和数字");
   if(jp)bank.Items.AddRange(new[]{"平假名","片假名"});
   var back=button("退格",385,97,78);var reset=button("清空",471,97,77);
   back.Click+=(s,e)=>{
    if(focus.SelectionLength==0&&focus.SelectionStart>0)focus.Select(focus.SelectionStart-1,1);
    focus.SelectedText="";focus.Focus();
   };
   reset.Click+=(s,e)=>{focus.Clear();focus.Focus();};
#if FOURTH
   string[] keys={IntroNames.Alpha,IntroNames.Hira,IntroNames.Kata};
#else
   string[] keys={IntroName5.Letters,IntroName5.Kana,IntroName5.Katakana};
#endif
   var letters=new Button[65];
   for(int i=0;i<letters.Length;i++){
    var key=letters[i]=button("",22+i%13*41,148+i/13*41,35);key.TabStop=false;
    key.Click+=(s,e)=>{
     if(focus.TextLength-focus.SelectionLength<limit)focus.SelectedText=key.Text;
     focus.Focus();focus.SelectionLength=0;
    };
   }
   bank.SelectedIndexChanged+=(s,e)=>{
    var alphabet=keys[bank.SelectedIndex];
    for(int i=0;i<letters.Length;i++){
     letters[i].Text=i<alphabet.Length?alphabet[i].ToString():"";
     letters[i].Visible=letters[i].Text.Trim().Length>0;
    }
   };
   bank.SelectedIndex=0;
   var hint=caption("",22,354,526);hint.Height=56;hint.ForeColor=grey;
   string format=jp?"日版限 1–5 个字符，可用字母、数字和上方假名。":"美版限 1–7 个英文字母或数字。";
   hint.Text=format+"\r\n"+(live?"当前游戏仅可填写空白的主角键盘。角色性别在下次开局生效。":"打开独立新游戏后自动起名，并停在表里 ID 读取位置。");
   string instruction=hint.Text;
   EventHandler edited=(s,e)=>{if(hint.ForeColor!=grey){hint.ForeColor=grey;hint.Text=instruction;}};
   hero.TextChanged+=edited;rival.TextChanged+=edited;
   if(autoNames){
    var disable=button("关闭自动起名",22,417,120);disable.Name="disableAutoNaming";
    disable.Click+=(s,e)=>{autoNames=false;d.DialogResult=DialogResult.OK;};
   }
   var close=button("取消",328,417,84);close.DialogResult=DialogResult.Cancel;d.CancelButton=close;
   var saveButton=button("保存设置",420,417,128);saveButton.BackColor=yellow;saveButton.Name="saveNames";d.AcceptButton=saveButton;
   bool typeNow=false;
   Action<bool> accept=now=>{
    string hname=hero.Text.Trim().Normalize(NormalizationForm.FormKC);
    string fname=rival.Text.Trim().Normalize(NormalizationForm.FormKC);
    if(!NameValid(hname)||second&&!NameValid(fname)){
     hint.Text="请检查"+(!NameValid(hname)?"主角":"劲敌")+"名字。"+format;hint.ForeColor=Color.FromArgb(178,51,41);
     (NameValid(hname)?rival:hero).Focus();return;
    }
    heroName=hname;heroGirl=girl.Checked;
#if FOURTH
    if(second)friendName=fname;
#endif
    autoNames=true;typeNow=now;d.DialogResult=DialogResult.OK;
   };
   if(live){
    var now=button("填写当前键盘",151,417,143);now.Name="fillNames";now.Click+=(s,e)=>accept(true);
   }
   saveButton.Click+=(s,e)=>accept(false);
   d.Shown+=(s,e)=>{hero.Focus();hero.SelectAll();};
   if(d.ShowDialog(FindForm())!=DialogResult.OK)return;
   Sync();RefreshWorkspace();
   if(typeNow&&CanFillNow){
#if FOURTH
    cancel=new CancellationTokenSource();var token=cancel.Token;
    Run("正在输入主角名字",()=>{new IntroNames(p,token).FillBlank(heroName);return "主角名字已填写，请按游戏提示继续。";},x=>Note(x));
#else
    Work("正在输入主角名字",()=>new IntroName5(p,()=>stopRequested).Run(heroName,heroGirl,true),
      ()=>Note("已停在名字确认处。请点击「读取当前位置」。"),true);
#endif
    return;
   }
   Note(!autoNames?"已关闭自动起名。":p.Live?"已保存，下次打开独立新游戏时自动起名。":"已保存。打开独立新游戏后自动起名。");
  }
 }
}
