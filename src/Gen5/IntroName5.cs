using System;
using System.IO;
using System.Linq;
using System.Text;

// Only DS buttons and stylus input. No offsets are patched. End at the
// first Yes/No menu: confirming it belongs exclusively to ID calibration.
sealed class IntroName5 {
 internal const string Letters="ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
 // BW/B2W2 use を in the third row and ん in the fifth. The DP/HGSS
 // keyboard has ん in the third row instead.
 internal const string Kana="あかさたなはまやらわぁゃ "+
                           "いきしちにひみ り ぃゅ "+
                           "うくすつぬふむゆるをぅょ "+
                           "えけせてねへめ れ ぇっ "+
                           "おこそとのほもよろんぉ  ";
 internal static readonly string Katakana=new string(Kana.Select(c=>c==' '?' ':(char)(c+96)).ToArray());
 readonly Pilot p;
 readonly Func<bool> cancelled;
 byte[] screen;
 string phase;
 int applied;
 void Phase(string text){phase=text;p.Preparing=text+"…";}
 internal IntroName5(Pilot pilot,Func<bool> stop){p=pilot;cancelled=stop;}
 internal static bool Valid(string s){return !string.IsNullOrEmpty(s)&&s.Length<=5&&s.All(c=>c!=' '&&(Letters+Kana+Katakana).Contains(c));}
 void Press(string key,int ticks,int repeat=0,int x=0,int y=0){
  if(cancelled())throw new OperationCanceledException();
  Pilot.Require(p.NewGame&&!p.Held,"只能在独立新游戏中起名。");
  p.Call("INTRO5 "+key+" "+x+" "+y+" "+ticks+" "+repeat);
  if(cancelled())throw new OperationCanceledException();
  applied+=ticks;
  p.Preparing=phase+" · 已运行 "+applied.ToString("N0")+" 游戏帧";
  screen=p.ReadIntroScreen();
  Pilot.Require(screen.Length==11+256*384*4,"没有读到完整的起名画面，请手动继续。");
 }
 int Color(int x,int y){
  int i=12+4*(x+256*y);
  return (screen[i]<<16)|(screen[i+1]<<8)|screen[i+2];
 }
 int Prompt(){
  long v=0;
  for(int y=152;y<=166;y++)for(int x=14;x<=158;x++)v=(31*v+(Color(x,y)<0x8c0000?1:0))%1000000007;
  return (int)v;
 }
 bool Japanese{get{return p.Code.EndsWith("J");}}
 int GenderQuestion{get{return Japanese?648032354:269134578;}}
 internal static bool ValidFor(string value,bool japanese){
  return japanese?Valid(value):!string.IsNullOrEmpty(value)&&value.Length<=7&&value.All(c=>Letters.Contains(c));
 }
 bool Keyboard(){return Color(62,227)==0x081829&&Color(72,226)==0x081829&&Color(204,361)==0x182939&&Color(25,274)==0x182939;}
 // The cursor blinks. While the answer box is visible, never send
 // another A merely because a screenshot missed the pointer.
 bool YesBox(){return Color(170,99)==0&&Color(253,100)==0&&Color(173,115)==0xffffff&&
    Color(222,99)==0x515151&&Color(220,109)==0xffffff&&Color(190,136)==0xffffff;}
 bool Yes(){
  for(int i=0;i<=6&&YesBox();i++){
   if(Color(180,112)==0x595151)return true;
   if(i<6)Press("none",11);
  }
  return false;
 }
 bool Dark(bool left){
  int x=left?10:244;
  if(p.Code[2]=='B'||p.Code[2]=='A')return left?(Color(x,42)&255)<136:(Color(x,42)>>16)<150;
  // The white and black sequels dim different backgrounds on selection.
  return (Color(x,42)&255)<(p.Code[2]=='D'?190:24);
 }
 void Gender(bool girl){
  Phase("正在选择主角");Press("none",60);
  for(int i=0;i<2&&!Dark(true)&&!Dark(false)&&Prompt()==GenderQuestion;i++)Press("A",87);
  Pilot.Require(Prompt()==GenderQuestion,"未能识别主角选择页，已停手。请手动完成起名。");
  // The last dialogue may still be dismissing when the first direction arrives.
  for(int i=0;i<3;i++){
   Press(girl?"right":"left",64);
   if(Dark(girl)&&!Dark(!girl)||Prompt()!=GenderQuestion)break;
   Press("none",12);
  }
  Pilot.Require(Dark(girl)&&!Dark(!girl),"没有确认所选主角，已停在选择页。");
  Press("A",108);
  for(int i=0;i<3&&!YesBox();i++)Press("A",85);
  Pilot.Require(Yes(),"未识别到主角确认提示，请手动完成起名。");
  for(int i=0;i<7&&!Keyboard();i++)Press("A",145);
 }
 int Count(){
  int n=0;
  int left=Japanese?94:80;
  for(int i=0;i<(Japanese?5:7);i++){
   int ink=0;
   for(int x=left+i*14;x<left+13+i*14;x++)for(int y=208;y<222;y++){
    int c=Color(x,y);
    if((c>>16)>155&&((c>>8)&255)>155&&(c&255)>155)ink++;
   }
   if(ink>3)n++;
  }
  return n;
 }
 void Type(string name){
  Pilot.Require(Keyboard()&&Count()==0,"请停在空白的主角取名键盘上，再点「主角起名」。");
  Phase("正在填写主角名字");int bank=-1,typed=0;
  foreach(char c in name){
   int next=Japanese?(Letters.Contains(c)?2:Kana.Contains(c)?0:1):(char.IsLower(c)?1:0);
   int tab=Japanese?31+next*16:31+next*24;
   if(next!=bank){
    Press("pen",58,0,tab,172);
    for(int wait=0;wait<3&&(!Keyboard()||Color(tab,369)!=0x636b7b);wait++)Press("none",40);
    Pilot.Require(Keyboard()&&Color(tab,369)==0x636b7b,"键盘没有切换成功，请手动继续输入。");
    bank=next;
   }
   int index=Japanese?(bank==2?Letters:bank==1?Katakana:Kana).IndexOf(c):
     char.IsDigit(c)?40+c-'0':char.ToUpperInvariant(c)-'A';
   int cols=Japanese?13:10;
   Press("pen",22,0,32+index%cols*16,52+index/cols*24);
   typed++;
   if(Count()!=typed)Press("none",30);
   Pilot.Require(Keyboard()&&Count()==typed,"游戏没有接收完整的名字，请在键盘上检查。");
  }
  Press("pen",139,0,202,172);
  Press("none",94);
  Pilot.Require(!Keyboard(),"游戏没有接受这个名字，请修改后重试。");
  if(!YesBox())Press("A",82);
  Pilot.Require(Yes(),"没有识别到名字确认选项，请停在第一次「是／否」再读取。");
 }
 internal void Enter(string hero,bool girl){Run(hero,girl,false);}
 internal void Run(string hero,bool girl,bool keyboardOnly){
  Pilot.Require(p.NewGame&&ValidFor(hero,Japanese),Japanese?"日版姓名限 1 至 5 个键盘上的字符。":"美版姓名限 1 至 7 个英文字母或数字。");
  applied=0;Phase("正在进入角色选择页");
  try{Choose(hero,girl,keyboardOnly);}
  finally{p.Preparing="";}
 }
 void Choose(string hero,bool girl,bool keyboardOnly){
  p.NameExpected=null;p.GenderExpected=null;
  if(keyboardOnly){Press("none",20);Type(hero);p.NameExpected=hero;return;}
  for(int i=0;i<58;i++){
   if(i<11)Press("A",166,14);else Press("A",81);
   if(Keyboard()||YesBox())break;
   if(Prompt()==GenderQuestion){
    Gender(girl);Type(hero);p.NameExpected=hero;p.GenderExpected=girl;return;
   }
  }
  throw new IOException("没有识别到角色选择画面，已停止按键。请手动继续。");
 }
}
partial class Pilot {
 internal string NameExpected;
 internal bool? GenderExpected;
 internal void ValidateIntro(uint actualId){
  if(!NewGame||NameExpected==null)return;
  string data=Call("TRAINER5");
  Require(data.Length==64,"未能回读主角名字，请在第一次确认名字时重新读取。");
  var bytes=new byte[32];
  for(int i=0;i<bytes.Length;i++)bytes[i]=Convert.ToByte(data.Substring(i*2,2),16);
  int n=0;
  while(n<16&&BitConverter.ToUInt16(bytes,n)!=0xffff&&BitConverter.ToUInt16(bytes,n)!=0)n+=2;
  string got=Encoding.Unicode.GetString(bytes,0,n).Normalize(NormalizationForm.FormKC);
  Require(BitConverter.ToUInt32(bytes,16)==actualId&&got==NameExpected&&
   (!GenderExpected.HasValue||bytes[29]==(GenderExpected.Value?1:0)),
   "游戏中的主角名字、性别或表里 ID 与目标不符，请检查名字确认画面。");
 }
 internal byte[] ReadIntroScreen(){
  for(int i=0;;i++){
   try{return File.ReadAllBytes(PathIn("intro.gd"));}
   catch(IOException){if(i>=30)throw;System.Threading.Thread.Sleep(20);}
  }
 }
}
