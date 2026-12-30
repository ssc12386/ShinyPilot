using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

partial class Pilot {
 internal string ExpectedHero,ExpectedRival;
 internal bool ExpectedFemale;
 internal void CheckIdentity(StarterTarget target){
  if(ExpectedHero==null)return;
  var fields=Call("IDENTITY").Split(' ');
  Require(fields.Length==(ExpectedRival==null?3:4)&&fields[0]==(((uint)target.Sid<<16)|(uint)target.Tid).ToString("X8")&&
    fields[1]==(ExpectedFemale?"1":"0"),
    "角色性别或训练家 ID 与选择不符，已回退。");
  Require(ReadName(fields[2])==ExpectedHero,"实际主角名字与设置不符，已回退。");
  if(ExpectedRival!=null)Require(ReadName(fields[3])==ExpectedRival,"实际劲敌名字与设置不符，已回退。");
 }
 static string ReadName(string raw){
  Require(raw.Length>0&&raw.Length<=28&&raw.Length%4==0,"读取名字失败。");
  byte[] name=Enumerable.Repeat((byte)255,14).ToArray();
  for(int i=0;i<raw.Length;i+=4)
   BitConverter.GetBytes(Convert.ToUInt16(raw.Substring(i,4),16)).CopyTo(name,i/2);
  return Save4.DecodeName(name,0).Normalize(System.Text.NormalizationForm.FormKC);
 }
}
// These layouts and prompt checks come from the Japanese game screens.
sealed class IntroNames {
 internal const string Alpha="ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
 internal const string Hira="あかさたなはまやらわぁゃ いきしちにひみ り ぃゅ うくすつぬふむゆるんぅょ えけせてねへめ れ ぇっ おこそとのほもよろ ぉ  ";
 internal static readonly string Kata=new string(Hira.Select(c=>c==' '?' ':(char)(c+96)).ToArray());
 internal static bool Supported(Game4 game){
#if GEN345
  return game!=null;
#else
  return game.Jp&&!game.DP;
#endif
 }
 internal static bool ValidFor(Game4 game,string s){
  return game.Jp?Valid(s):!string.IsNullOrEmpty(s)&&s.Length<=7&&s.All(c=>Alpha.Contains(c));
 }
 internal static bool Valid(string s){return s!=null&&s.Length>=1&&s.Length<=5&&s.All(c=>c!=' '&&(Alpha+Hira+Kata).Contains(c));}
 readonly Pilot p;
 readonly CancellationToken token;
 byte[] frame;
 internal IntroNames(Pilot pilot,CancellationToken cancel){p=pilot;token=cancel;}
 void Input(string k,int n,int x=0,int y=0){
  token.ThrowIfCancellationRequested();
  p.Call("INTROKEY "+k+" "+x+" "+y+" "+n);
 }
 int ColorAt(int x,int y){
  int i=12+4*(x+256*y);
  return (frame[i]<<16)|(frame[i+1]<<8)|frame[i+2];
 }
 void Read(){
  token.ThrowIfCancellationRequested();
  token.WaitHandle.WaitOne(125);
  p.Call("SCREEN");frame=File.ReadAllBytes(p.PathIn("screen.gd"));
  Pilot.Require(frame.Length==11+256*384*4,"无法识别剧情画面，已停止代输入。");
 }
 int Prompt(){
  long value=0;
  for(int y=152;y<=166;y++)for(int x=14;x<=158;x++)value=(31*value+(ColorAt(x,y)<0x8c0000?1:0))%1000000007;
  return (int)value;
 }
 bool Keyboard(){return ColorAt(100,250)==0x7ba5c6&&ColorAt(150,225)==0xf7f7e7&&ColorAt(147,257)==0x7b8cbd;}
 void Type(string name){
  if(!p.Game.Jp){TypeEnglish(name);return;}
  Input("none",64);int last=-1;
  foreach(char c in name){
   int layout=Alpha.Contains(c)?2:Hira.Contains(c)?0:1;
   if(layout!=last){
    Input("pen",38,37+24*layout,70);last=layout;Read();
    if(layout==2&&ColorAt(130,290)!=0xd6efff){Input("pen",44,85,70);Read();}
    Pilot.Require(Keyboard()&&(layout!=2||ColorAt(130,290)==0xd6efff),"未识别到取名键盘，已停止代输入。");
   }
   int i=(layout==2?Alpha:layout==0?Hira:Kata).IndexOf(c);
   Input("pen",19,34+(i%13)*16,100+(i/13)*19);
  }
  Input("pen",127,218,70);
  Read();if(Keyboard()){Input("none",80);Read();}Pilot.Require(!Keyboard(),"名字没有通过游戏确认，请手动完成取名。");
 }
 void TypeEnglish(string name){
  Input("none",56);
  int last=-1;
  foreach(char c in name){
   int layout=char.IsLower(c)?1:0;
   if(layout!=last){
    Input("pen",45,41+32*layout,70);Read();
    Pilot.Require(Keyboard(),"未能识别英文取名键盘，请在游戏内继续。");last=layout;
   }
   int n=char.IsDigit(c)?40+c-'0':char.ToUpperInvariant(c)-'A';
   Input("pen",24,34+16*(n%10),100+19*(n/10));
  }
  Input("pen",136,216,71);Read();
  if(Keyboard()){Input("none",99);Read();}
  Pilot.Require(!Keyboard(),"游戏没有接受这个名字，请手动检查。");
 }
 internal void FillBlank(string name){
  Pilot.Require(p.NewTrainer&&ValidFor(p.Game,name),"请在独立新游戏中输入键盘支持的名字。");
  Read();int ink=0;
  for(int y=218;y<230;y++)for(int x=80;x<164;x++)if(ColorAt(x,y)<0x840000)ink++;
  Pilot.Require(Keyboard()&&ink==0&&Prompt()==(p.Game.Jp?765339870:301681716),
    "请停在空白的主角取名键盘上，再点「填写当前键盘」。");
  Type(name);
 }
 bool TV(){
  if(ColorAt(130,290)!=0)return false;
  int white=0;
  for(int y=40;y<150;y++)for(int x=12;x<235;x++){
   int c=ColorAt(x,y);
   if((c>>16)>238&&((c>>8)&255)>238&&(c&255)>238)white++;
  }
  return white>=275&&white<10000;
 }
 internal void Enter(string hero,string rival,bool girl){
  p.ExpectedRival=p.ExpectedHero=null;
  bool hg=p.Game.Johto,gender=false,started=false,ball=false,help=false;
  int names=0,ballSteps=0;
  Pilot.Require(p.NewTrainer&&Supported(p.Game)&&ValidFor(p.Game,hero)&&(hg||ValidFor(p.Game,rival)),"请在「主角起名」检查当前版本的名字和长度。");
  Input("none",68);
  for(int i=0;i<148;i++){
   Read();
   int text=Prompt();
#if CHECK_INTRO
   Evidence.ImageFile(p.PathIn("screen.gd"),Path.Combine(Pilot.Root,"s"+i+".png"));
   Console.WriteLine(i+" "+text+" "+ColorAt(10,34).ToString("X")+" "+ColorAt(126,65).ToString("X")+" "+names);
#endif
   if(Keyboard()){
    Pilot.Require(gender&&names<(hg?1:2),"请在当前画面核对性别并完成取名。");
    Type(names==0?hero:rival);names++;continue;
   }
   if(hg){
    if(names==1&&(p.Game.Jp?text==951962073:text==809239542)){
     Input("none",111);Read();
     Pilot.Require(Prompt()==text,"博士确认画面已改变，请手动核对。");
     p.ExpectedHero=hero;p.ExpectedFemale=girl;return;
    }
    if(!started){
     if(ColorAt(95,225)==0x31dee7&&ColorAt(68,347)==0x089ca5){
      Input("pen",135,127,151);started=true;
     }else Input("none",45);
     continue;
    }
    if(!gender&&(text==131032125||text==901409068)){
     if(ColorAt(54,340)!=0||ColorAt(50,280)!=ColorAt(160,249)){Input("A",49);continue;}
     Input("none",35);Input("pen",65,girl?192:64,100);gender=true;continue;
    }
    if(!p.Game.Jp&&gender&&names==0&&ColorAt(100,250)==0x31dee7&&ColorAt(54,340)==0x089ca5){
     Input("pen",85,64,60);continue;
    }
    if(!p.Game.Jp&&names==1&&ColorAt(100,250)==0x31dee7&&ColorAt(54,340)==0x089ca5){
     Input("pen",85,64,60);continue;
    }
    if(gender&&ColorAt(160,249)==0x31dee7&&ColorAt(195,330)==0x31dee7){
     Input("pen",85,184,60);continue;
    }
   }else{
    if(names==2&&p.Game.Code!="CPUJ"&&TV()){
     Input("none",150);Read();
     Pilot.Require(TV(),"电视画面已改变，请停在白字出现时再读取。");
     p.ExpectedHero=hero;p.ExpectedFemale=girl;return;
    }
    if(names==2&&text==555942446&&ColorAt(130,290)==0){
     // The TV text appears before the game accepts the final A press.
     Input("none",150);Read();
     Pilot.Require(Prompt()==555942446,"电视页面改变，请确认剧情停在白字画面再读取。");p.ExpectedRival=rival;p.ExpectedHero=hero;p.ExpectedFemale=girl;return;
    }
    if(names==2&&ColorAt(130,290)==0){Input("none",70);continue;}
    if(!help&&ColorAt(10,34)==0xadbdbd&&ColorAt(126,65)==0xffffff){
     Input("none",34);Input("down",24);Input("down",24);Input("A",75);help=true;continue;
    }
    if(ColorAt(100,250)==0xde6363&&ColorAt(130,290)==0xd6e7ff){
     if(text==69108029||p.Game.Code!="CPUJ"&&ballSteps++%2==0)Input("A",65);
     else {Input("pen",125,128,96);ball=true;}
     continue;
    }
    if(gender&&names==0&&((girl&&text==41810228)||(!girl&&text==286881589)))
     throw new IOException("角色性别与预设不符，已在确认前停手。请手动选择。");
    if(!gender&&ball&&(text==232608963||text==191035400)){
     Input("none",86);
     if(girl)Input("left",58);
     Input("A",82);
     if(girl)Input("left",65);
     Input("A",62);
     gender=true;continue;
    }
    if(names==2&&ColorAt(10,34)==0&&ColorAt(126,65)==0){Input("none",115);continue;}
   }
   Input("A",51);
  }
  throw new IOException("剧情画面未通过识别，已停止按键。请对照停手画面手动继续。");
 }
}

partial class Window {
 Button setupNames;
 bool autoNames,heroGirl;
 string heroName="Pilot",friendName="Rival";
 void NameDialog(){
  using(var form=new Form{Text="新游戏角色 · "+p.Game.Label(false),StartPosition=FormStartPosition.CenterParent,
    FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,ClientSize=new Size(580,448),
    BackColor=Color.White,Font=Skin.Font(10)}){
   form.Load+=(s,e)=>FitPopup(form,Screen.FromControl(this).WorkingArea);
   var enable=new CheckBox{Text="打开独立新游戏后，自动选择角色、取名并推进剧情",Checked=autoNames};
   enable.SetBounds(22,15,530,31);form.Controls.Add(enable);
   var girl=new CheckBox{Text="女主角",Checked=heroGirl};
   girl.SetBounds(455,62,103,30);form.Controls.Add(girl);
   var hero=Entry(form,heroName);var rival=Entry(form,friendName);var focus=hero;
   hero.MaxLength=rival.MaxLength=5;
   hero.GotFocus+=(s,e)=>focus=hero;rival.GotFocus+=(s,e)=>focus=rival;
   hero.SetBounds(81,62,136,30);rival.SetBounds(302,62,130,30);
   var a=LabelOn(form,10,true);a.Text="主角";a.SetBounds(22,61,55,30);
   var b=LabelOn(form,10,true);b.Text="劲敌";b.SetBounds(243,61,55,30);
   rival.Visible=b.Visible=!p.Game.Johto;
   var bank=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};
   bank.Items.AddRange(new[]{"英文字母和数字","平假名","片假名"});bank.SetBounds(22,115,180,35);form.Controls.Add(bank);
   var clear=Btn(form,"",()=>focus.Clear());clear.Text="清空";clear.SetBounds(359,111,94,35);
   var back=Btn(form,"",()=>{if(focus.Text.Length>0)focus.Text=focus.Text.Substring(0,focus.Text.Length-1);});back.Text="退格";back.SetBounds(461,111,94,35);
   Button[] keys=new Button[65];
   for(int i=0;i<65;i++){
    int k=i;
    keys[i]=Btn(form,"",()=>{if(focus.Text.Length<5)focus.Text+=keys[k].Text;});
    keys[i].SetBounds(22+i%13*41,155+i/13*38,39,36);
   }
   bank.SelectedIndexChanged+=(s,e)=>{
    string letters=new[]{IntroNames.Alpha,IntroNames.Hira,IntroNames.Kata}[bank.SelectedIndex];
    for(int i=0;i<65;i++){
     keys[i].Visible=i<letters.Length&&letters[i]!=' ';
     keys[i].Text=i<letters.Length?letters[i].ToString():"";
    }
   };bank.SelectedIndex=0;
   var info=LabelOn(form,9);info.Text="点击名字再选字。日版限 1 至 5 字，心金和魂银的劲敌在后续剧情中取名。";info.SetBounds(22,345,545,32);
   var ok=Btn(form,"",()=>{
    if(enable.Checked&&(!IntroNames.Valid(hero.Text)||!p.Game.Johto&&!IntroNames.Valid(rival.Text))){
     MessageBox.Show(form,"名字请使用键盘上的 1 至 5 个字符。");return;
    }
    heroName=hero.Text;if(!p.Game.Johto)friendName=rival.Text;heroGirl=girl.Checked;autoNames=enable.Checked;
    form.DialogResult=DialogResult.OK;
   });
   ok.Text="保存设置";ok.SetBounds(423,387,130,42);form.Shown+=(s,e)=>hero.Focus();form.ShowDialog(this);Sync();
  }
 }
}
