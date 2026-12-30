using System;
using System.Drawing;
using System.Collections.Generic;
using System.Linq;

sealed class NameChoice {
 public readonly NameKeys Keys;
 public readonly int Gender,Appearance;
 public readonly string OT;
 public NameChoice(int lang,int gender,string name,int appearance=0){
   if(appearance<0||appearance>2)throw new ArgumentOutOfRangeException("appearance");
   Appearance=appearance;
   Keys=new NameKeys(lang);Gender=gender;OT=Keys.Encode(name);
 }
 public void Check(Profile p,string expectedName){
   if(p.OT!=expectedName||p.Language!=Keys.Language||p.Gender!=Gender||p.Id!=0)
     throw new Exception("姓名、语言或主角与工具设置不符，已停在确认前。请核对游戏画面。");
 }
}

partial class Hunt {
 // Keep only the pixels needed for each checkpoint, in native 400 x 480 coordinates.
 static readonly Dictionary<string,Color[]> refs=new Dictionary<string,Color[]>();
 bool Near(string name,int x,int y,int w,int h,int tolerance,int dx=0,int dy=0){
   if(game.Frame==null)return false;
   string key=name+"-"+x+"-"+y+"-"+w+"-"+h;
   Color[] pattern;
   lock(refs){
    if(!refs.TryGetValue(key,out pattern)){
      pattern=new Color[w*h];
      using(var stream=DB.Open("intro-"+name+".png"))using(var b=new Bitmap(stream)){
        Func<int,int,Color> pixel=b.GetPixel;
        for(int j=0;j<h;j++)for(int i=0;i<w;i++)pattern[j*w+i]=Sample(b.Width,pixel,x+i,y+j);
      }
      refs.Add(key,pattern);
    }
   }
   int diff=0,limit=tolerance*3*w*h;
   Func<int,int,Color> read=game.Frame.GetPixel;
   for(int j=0;j<h;j++)for(int i=0;i<w;i++){
     Color a=Sample(game.Frame.Width,read,x+i+dx,y+j+dy),b=pattern[j*w+i];
     diff+=Math.Abs(a.R-b.R)+Math.Abs(a.G-b.G)+Math.Abs(a.B-b.B);
     if(diff>limit)return false;
   }
   return true;
 }
 int Portrait(){
   if(game.Frame==null||!Near("boy",125,196,160,25,16))return -1;
   if(RedAt(119,69,12,11)&&Near("boy",133,86,58,58,42))return 0;
   if(RedAt(216,70,14,13)&&Near("girl",232,87,53,59,42))return 1;
   return -1;
 }
 bool RedAt(int x,int y,int w,int h){
   if(game.Frame==null)return false;
   int count=0;
   for(int j=0;j<h;j++)for(int i=0;i<w;i++){
     var c=Pixel(game.Frame,x+i,j+y);
     if(c.R>138&&c.R>c.G*2&&c.B<99&&++count>=4)return true;
   }
   return false;
 }
 public bool AtNameYes(Profile p){
   if(!NameKeys.Available(p.Language)||p.OT.Length==0||p.Id!=0||p.V!=Version)return false;
   if(p.Language==2&&!Screen(game.Frame,0))return false;
   return RedAt(311,108,12,10)&&RedAt(388,131,12,12)
     &&Near("yes"+p.Language,316,115,78,16,11)
     &&Near("yes"+p.Language,316,148,78,14,14)
     &&Near(p.Gender==0?"boy":"girl",p.Gender==0?135:232,91,50,52,42);
 }
 bool BlankKeyboard(){
    if(!Near("hira",88,53,240,76,15)||!Near("hira",73,196,241,31,19))return false;
    // The first blinking caret is immediately to the left of the first glyph.
    for(int j=250;j<=268;j++)for(int i=104;i<315;i++){
       var c=Pixel(game.Frame,i,j);
       if(c.G<150||c.B<140)return false;
    }
    return true;
 }
 bool KeyLayout(NameKeys keys){
    string img=keys.Japanese?"hira":keys.Language==8?"hangul":"letters";
    return Near(img,93,296,161,22,15)&&Near(img,90,327,46,16,18);
 }
 void EnterName(NameKeys keys,string ot){
   if(!BlankKeyboard())throw new Exception("没有检测到空白取名页。请检查画面，已停止输入。");
   if(!KeyLayout(keys)){
     // A tapped page arrow changes the same in-game keyboard, never the save.
     if(!Near("qwerty",40,361,16,38,44)){
       var a=Pixel(game.Frame,50,376);
       if(a.R<184||a.G<177||a.B<155)throw new Exception("键盘布局未识别，已暂停。");
     }
     Tap(50,380);Run(35);
   }
   if(!KeyLayout(keys)||!BlankKeyboard())throw new Exception("游戏键盘和所选语言不符，已暂停。");
   foreach(var point in keys.Sequence(ot)){Check();Tap(point.X,point.Y);}
   Run(8,8);Run(24);Run(6,256);Run(280);
   if(keys.Language==8&&NameKeys.Hangul(ot.Last())&&Near("hangul",250,444,75,21,28)){
     Run(8,256);Run(280);
   }
   // The game may still be fading in after accepting the keyboard. Never send
   // confirmation during that transition. The caller checks the full prompt,
   // name, language, trainer and RNG again after this bounded wait.
   for(int n=0;n<12&&!RedAt(311,108,12,10);n++)Run(30);
 }
 // The keyboard, portraits and confirmation prompt can render well after
 // the game has committed the corresponding text. Wait with neutral input.
 bool WaitForIntroFrame(Func<bool> visible,string message){
    if(visible())return true;
    tell(message);
    for(int i=0;i<96;i++){
       if(i>=12&&OpeningBlack())Settle(3);
       Run(i<16?12:48);
       if(visible())return true;
    }
    return false;
 }
 void PickTrainer(int gender){
   int current=Portrait();
   if(current<0)throw new Exception("没有检测到主角选择画面，已暂停。");
   if(current!=gender){Run(8,gender==1?128:64);Run(80);}
   if(!WaitForIntroFrame(()=>Portrait()==gender,"正在核对所选主角…"))throw new Exception("主角选择未核准，已暂停。");
   Run(6,256);Run(214);Run(6,256);Run(239);
   // The keyboard can still be fading in on a cold language/portrait change.
   WaitForIntroFrame(BlankKeyboard,"等待空白取名键盘显示…");
 }
 // ID candidates are relative to the first completed name entry. The state
 // itself stays untouched until the player explicitly selects a row.
 enum Intro { Unknown, Language, Begin, Portrait, Keyboard, Confirmation }
 Intro intro;
 NameChoice namePlan;
 bool OpeningBlack(){
    if(game.Frame==null)return true;
    for(int y=28;y<465;y+=45)for(int x=55;x<350;x+=47){
       var p=Pixel(game.Frame,x,y);
       if(p.R+p.G+p.B>48)return false;
    }
    return true;
 }
 // Clock and portrait checks must only run once the game is rendering.
 // Do not send any keys while a cold game is still on a black frame.
 void AwaitOpening(bool restored=false){
    bool launch=restored||game.Ticks<1600;
    if(launch&&Version>=2){
       // A repeated clock check often reaches the language selector much
       // earlier. Only finish this neutral wait after two stable readings.
       int remaining=restored?1600:1600-(int)game.Ticks;
       while(remaining>0){
          int ticks=Math.Min(remaining,remaining>1150?240:90);
          Idle(ticks);remaining-=ticks;
          if(remaining>60&&LanguageMenu()&&FirstLanguage()){
             Idle(60);remaining-=60;
             if(LanguageMenu()&&FirstLanguage())return;
          }
       }
    }else if(restored)Idle(1600);
    else if(game.Ticks<1600)Idle(1600-(int)game.Ticks);
    if(OpeningBlack()){
       tell("正在等待开场画面…");
       // A slow read can leave the video thread producing black frames
       // extremely quickly. Yield time to the loader instead of consuming
       // the entire frame budget in a couple of seconds.
       for(int i=0;i<400&&OpeningBlack();i++){
          if(i>=8)Settle(6);
          Idle(i<8?100:45);
       }
       if(OpeningBlack())throw new Exception("游戏尚未显示开场画面，未发送按键。");
       Idle(160);
    }
    // On first launch the SD data creation message can outlast 1600 frames.
    // Only a fresh Hoenn boot is expected to reach the language menu by itself.
    if(launch&&Version>=2&&!LanguageMenu()){
       tell("正在等待新游戏准备完成，尚未按键…");
       for(int i=0;i<180&&!LanguageMenu();i++){
          if(i>=20)Settle(5);
          Idle(60);
       }
       if(!LanguageMenu())throw new Exception("未等到新游戏语言菜单，已暂停，未发送按键。");
    }
 }
 bool JapaneseSystem{get{return game.NewLanguage==1;}}
 bool ConfirmedLanguage(int lang){
    return JapaneseSystem?lang==NameKeys.MenuIndex(1)&&Near("jpsys-as-begin",48,118,172,22,9):
                         Near("begin"+lang,46,118,78,21,8);
 }
 bool LanguageMenu(){
    if(JapaneseSystem)return Near("jpsys-as-lang",53,275,263,40,17)&&
       Near("jpsys-as-lang",54,330,268,42,17)&&RedAt(36,113,13,121);
    return Near("language",53,286,263,35,17)&&Near("language",54,342,268,37,17)
       &&RedAt(36,113,13,121);
 }
 bool FirstLanguage(){
    if(JapaneseSystem)return Near("jpsys-as-lang",46,118,178,21,13)&&RedAt(36,113,12,12);
    return Near("language",46,118,77,21,12)&&RedAt(36,113,12,12);
 }
 bool BeginMenu(){
    if(JapaneseSystem)return Near("jpsys-as-begin",49,163,146,22,14)&&RedAt(36,159,13,11)&&
                            Near("jpsys-as-begin",53,321,230,43,15);
    return Near("begin0",49,167,82,14,15)&&RedAt(36,159,13,11)
       &&Near("begin0",58,333,230,36,16);
 }
 Intro DetectIntro(){
    if(LanguageMenu())return Intro.Language;
    if(BeginMenu())return Intro.Begin;
    if(Portrait()>=0)return Intro.Portrait;
    if(BlankKeyboard())return Intro.Keyboard;
    return Intro.Unknown;
 }
 Tiny PortraitState(){
    var tiny=new Tiny(Start.Tiny);
    // On retail OR/AS, ten calls through the intro, then one when
    // entering the name keyboard. Verify both before confirming any ID.
    if(intro==Intro.Language||intro==Intro.Begin)
       for(int i=0;i<10;i++)tiny.Next();
    return tiny;
 }
 Tiny FirstIdState(){
    var tiny=PortraitState();
    if(intro==Intro.Language||intro==Intro.Begin||intro==Intro.Portrait)tiny.Next();
    return tiny;
 }
 public void PrepareId(NameChoice plan){PrepareId(plan,null);}
 void PrepareId(NameChoice plan,State justRead){
    if(Version<2){Species=0;Ready=false;KalosOpening(plan);return;}
    Ready=false;Species=0;namePlan=null;
    tell("正在读取新游戏开场，暂不操作游戏…");
    if(justRead==null)AwaitOpening();
    Check();
    intro=DetectIntro();
    if(intro==Intro.Unknown){
       // An already typed name is still supported. Never advance an unknown scene.
       if(game.Frame==null||!RedAt(311,108,12,10)||!RedAt(388,131,12,12))
          throw new Exception("无法识别新游戏开场，已暂停。可从「更多工具」另开独立新游戏。");
       Read(0);Ready=false;plan.Check(Start.Player,plan.OT);Check();Ready=true;return;
    }
    if(intro==Intro.Begin&&!ConfirmedLanguage(NameKeys.MenuIndex(plan.Keys.Language)))
       throw new Exception("游戏中所选的语言与工具不同，已在开始前暂停。");
    Start=justRead??State.Decode(game.Snapshot());
    var p=Start.Player;
    if(p.V!=Version||p.Id!=0||p.OT.Length!=0||Start.Starter!=null||Start.Foe!=null)
       throw new Exception("没有识别到独立新游戏，已暂停。请用「另开独立新游戏」。");
    if(((intro==Intro.Portrait||intro==Intro.Keyboard)&&p.Language!=plan.Keys.Language)||
       (intro==Intro.Keyboard&&p.Gender!=plan.Gender))
       throw new Exception("游戏里的语言或主角和设置不一致，已暂停。");
    Check();namePlan=plan;
    Key="开场 · "+new Tiny(Start.Tiny);
    Ready=true;
 }
 void PlayOpening(string temporaryName){
    var plan=namePlan;
    string firstName=temporaryName??plan.OT;
    var expected=FirstIdState();
    if(DetectIntro()!=intro||!new Tiny(Start.Tiny).Same(Current().Tiny))
       throw new Exception("开场画面或乱数已变化，已在按键前暂停。");
    if(intro==Intro.Language||intro==Intro.Begin){
       int lang=NameKeys.MenuIndex(plan.Keys.Language);
       if(intro==Intro.Language){
         tell("正在选择游戏语言…");
         for(int i=0;i<6&&!FirstLanguage();i++){Run(8,16);Run(34);}
         if(!FirstLanguage())throw new Exception("无法核对语言菜单，已在选择前暂停。");
         for(int i=0;i<(JapaneseSystem?0:lang);i++){Run(8,32);Run(34);}
         Run(65);Run(9,256);Run(159);
       }
       if(!WaitForIntroFrame(()=>BeginMenu()&&ConfirmedLanguage(lang),"等待游戏确认语言…"))
          throw new Exception("游戏语言未核准，已在开始前暂停。");
       tell("正在通过开场剧情，等待选择主角…");
       Run(2460,256,true,"开场剧情");
       // When loading is slow, thousands of neutral frames can pass on a
       // black screen. Never keep pressing A against a newly shown menu.
       // Count emulated inputs rather than real seconds. A busy system
       // must not time out halfway through an otherwise healthy cutscene.
       for(int j=0;j<245;j++){
          if(Portrait()>=0){
             Run(60);
             if(Portrait()>=0)break;
             continue;
          }
          if(BlankKeyboard())break;
          if(j==15||j==70||j==145)tell("正在等主角选择画面，尚未取名…");
          if(OpeningBlack()){Run(100);continue;}
          Run(6,256);Run(88);
       }
       if(Portrait()<0)throw new OpeningNotReadyException("主角选择画面尚未就绪，未输入名字。");
    }
    if(intro!=Intro.Keyboard){
       var now=Current();
       if(!PortraitState().Same(now.Tiny)||now.Player.Language!=plan.Keys.Language)
          throw new Exception("开场推进或语言不符，已在选择主角前暂停。");
       tell("正在选择"+(plan.Gender==0?"男":"女")+"主角…");
       PickTrainer(plan.Gender);
    }
    tell(temporaryName!=null?"正在输入临时名 a，最后一次会换回正式名字。":"正在输入正式名字 "+plan.Keys.Display(firstName));
    EnterName(plan.Keys,firstName);
    var entered=State.Decode(game.Snapshot());
    plan.Check(entered.Player,firstName);
    // The red border can become visible before the whole confirmation
    // panel and portrait. Wait without keys, then re-read the exact state.
    if(!AtNameYes(entered.Player)){
       WaitForIntroFrame(()=>AtNameYes(entered.Player),"等待姓名确认画面，未按确认…");
       entered=State.Decode(game.Snapshot());
       plan.Check(entered.Player,firstName);
    }
    if(!AtNameYes(entered.Player))
       throw new Exception("未能核对名字确认画面，已停在确认前。");
    if(!expected.Same(entered.Tiny))
       throw new Exception("取名后开场推进与预测不符，已暂停，未确认编号。");
    Start=entered;intro=Intro.Confirmation;namePlan=null;
 }
 void RepeatName(NameKeys keys,string nextName){
   if(!AtNameYes(Start.Player))throw new Exception("名字确认位置已变化。");
   Run(8,1);Run(238);Run(6,256);Run(110);
   PickTrainer(Start.Player.Gender);
   EnterName(keys,nextName);
 }
}
