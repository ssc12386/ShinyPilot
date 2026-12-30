using System;
using System.Drawing;

partial class Hunt {
 // The highlighted frame is brighter on both sides than the gray background.
 internal static int HighlightedLook(VideoFrame frame){
    int found=-1;
    for(int n=0;n<3;n++){
       int y=n==1?29:50,x=50+105*n;
       int bright=0;
       for(int j=0;j<86;j+=3)foreach(int side in new[]{-5,94}){
          var p=Pixel(frame,x+side,y+j);
          if(p.R+p.G+p.B>525)bright++;
       }
       if(bright<36)continue;
       if(found>=0)return -1;
       found=n;
    }
    return found;
 }
 // Recognize the icon on the blank keyboard or the portrait on the final line.
 // Reject ambiguous images. The trainer data itself only establishes gender.
 internal static int RecognizeLook(VideoFrame frame,int version,bool keyboard){
    if(frame==null||!(frame.Size==new Size(800,960)||frame.Size==new Size(400,480)))return -1;
    int match=-1;
    double best=double.MaxValue,second=double.MaxValue;
    Func<int,int,Color> read=(x,y)=>Pixel(frame,x,y);
    for(int i=0;i<6;i++){
       string file=keyboard?"intro-xy-icon-"+(i/3)+"-"+(i%3)+".png":StationScene.LookFile(version,i/3,i%3);
       using(var stream=DB.Open(file))using(var sample=new Bitmap(stream)){
           double score=keyboard?KalosDiff(read,sample.GetPixel,54,245,32,34):
               KalosDiff(read,sample.GetPixel,137,65,125,74);
           if(score<best){second=best;best=score;match=i;}else if(score<second)second=score;
       }
    }
    return best<16&&second-best>3?match:-1;
 }
 void CheckLook(NameChoice plan,bool keyboard){
    if(RecognizeLook(game.Frame,Version,keyboard)!=plan.Gender*3+plan.Appearance)
       throw new Exception("当前主角形象与选择不符或无法辨认，已暂停。修改开场形象需要重新开始新游戏。");
 }
 void ChooseLook(NameChoice plan){
    int current=HighlightedLook(game.Frame);
    if(current<0)throw new Exception("没有识别到选中画像，已在确认前暂停。");
    while(current!=plan.Appearance){
       int step=current<plan.Appearance?1:-1;
       Run(8,step>0?128:64);Run(72);
       current+=step;
       if(HighlightedLook(game.Frame)!=current)throw new Exception("外貌选择框未到达预期位置，已暂停。");
    }
 }
 bool KalosGenderScreen(){
    return Near("xy-boy",110,43,36,68,30)&&Near("xy-boy",253,55,44,60,30);
 }
 bool KalosKeyboard(){
    // Language labels differ. The lower edge of the dialogue and empty name field do not.
    if(!Near("xy-blank",51,218,282,12,15)||!Near("xy-blank",99,272,124,11,20))return false;
    for(int i=105;i<=319;i++)for(int j=249;j<269;j++){
       var c=Pixel(game.Frame,i,j);
       if(c.B>155||c.R>181)return false;
    }
    return true;
 }
 // A visible first frame can be the SD/extdata creation dialog. Its
 // lifetime depends on I/O. Confirm two separate observations, with no
 // button or touch input between them, even on a very fast first boot.
 internal static bool WaitKalosPage(Func<bool> matches,Action<int> neutral,int attempts){
    bool prior=false;
    for(int i=0;i<attempts;i++){
       bool hit=matches();
       if(hit&&prior)return true;
       prior=hit;
       if(i+1<attempts)neutral(i);
    }
    return false;
 }
 bool KalosLanguageMenu(){
    return JapaneseSystem?
       Near("jpsys-x-lang",41,116,185,25,15)&&Near("jpsys-x-lang",50,275,268,38,16)&&RedAt(32,113,14,14):
       Near("xy-lang",41,116,123,25,15)&&Near("xy-lang",50,283,251,38,16);
 }
 bool KalosBeginMenu(string prefix){
    return JapaneseSystem?
       Near("jpsys-x-begin",47,118,174,22,9)&&Near("jpsys-x-begin",42,163,159,25,14)&&Near("jpsys-x-begin",52,320,208,42,16):
       Near(prefix+"begin",47,118,96,22,8)&&Near("xy-begin",42,163,140,25,14);
 }
 void AwaitKalosMenu(){
    tell("正在等待 X／Y 完成开场准备，尚未按键…");
    if(!WaitKalosPage(KalosLanguageMenu,i=>{
        if(i==30)tell("游戏仍在准备新存档，正在等待语言菜单…");
        // A blank frame can run much faster than the SD worker.
        if(i>=24)Settle(5);
        Idle(i<12?100:60);
    },300))throw new Exception("未等到稳定的语言菜单，已在按键前暂停。等菜单出现后可再点「列出 ID」。");
    Check();
 }
 void KalosOpening(NameChoice plan){
    int language=plan.Keys.Language;
    string prefix=language==2?"xy-":"xy-"+language+"-";
    int menu=NameKeys.MenuIndex(language);
    if(menu<0)throw new Exception("该游戏语言暂不支持。");
    tell("正在核对新游戏语言…");
    // Only a newly opened, untouched game is expected to reach the
    // initial selector. Preserve manual keyboard, begin and name scenes.
    bool fresh=game.Ticks==0;
    if(fresh)AwaitKalosMenu();else AwaitOpening();
    if(KalosName(game.Frame,language)){
       CheckLook(plan,false);
       plan.Check(State.Decode(game.Snapshot()).Player,plan.OT);
       ReadKalos();return;
    }
    if(!KalosKeyboard()){
       if(JapaneseSystem&&language!=1)throw new InvalidOperationException("新游戏的系统语言已确定为日语，请选择日语或重新开始。");
       if(KalosLanguageMenu()){
          if(!JapaneseSystem)for(int i=0;i<menu;i++){Run(8,32);Run(34);}
          Run(70);Run(8,256);Run(180);
          if(!WaitKalosPage(()=>KalosBeginMenu(prefix),i=>Idle(30),48))
             throw new Exception("未核对到所选语言的开始画面，已在确认前暂停。请检查游戏语言。");
       }
       if(!KalosBeginMenu(prefix))
          throw new Exception("开场画面或所选语言不符。请停在初始语言菜单、空白取名页或博士称赞名字的画面。");
       string phase="正在进入"+NameKeys.Labels[Array.IndexOf(NameKeys.Languages,language)]+"开场";
       tell(phase+"…");
       Run(8,256);Run(2190,256,true,phase);Run(155);
       for(int i=0;i<32&&!KalosGenderScreen();i++){Run(7,256);Run(126);}
       if(!KalosGenderScreen())throw new Exception("没有识别到选择主角的画面。");
       Run(185);
       if(!Near("xy-boy",71,186,247,39,18)&&Near(prefix+"question",34,182,285,39,22)){Run(8,256);Run(140);}
       if(!KalosGenderScreen()||!Near("xy-boy",71,186,247,39,24))
          throw new Exception("尚未确认主角选择页，已暂停。");
       tell("正在选择主角与初始外貌…");
       if(plan.Gender==1){Run(8,128);Run(80);}
       Run(7,256);Run(135);
       if(!Near("xy-hair"+plan.Gender,60,50,67,82,28))throw new Exception("未核准主角性别或外貌，已暂停。");
       Run(7,256);Run(198);
       tell("正在选择第 "+(plan.Appearance+1)+" 种主角形象…");
       ChooseLook(plan);
       Run(7,256);Run(244);
       if(!Near(prefix+"ask",35,180,273,24,16))throw new Exception("未识别到博士询问名字，已暂停。");
       Run(7,256);Run(160);
       for(int n=0;n<6&&(!KalosKeyboard()||RecognizeLook(game.Frame,Version,true)<0);n++)Run(42);
    }
    if(!KalosKeyboard())throw new Exception("未找到空白取名键盘。");
    CheckLook(plan,true);
    tell("正在输入正式名字…");
    var now=State.Decode(game.Snapshot());
    if(now.Player.V!=Version||now.Player.Language!=language||now.Player.Gender!=plan.Gender||now.Player.Id!=0||now.Starter!=null)
        throw new Exception("游戏中的语言、性别或新游戏状态与选择不一致，未输入名字。");
    string layout=language==1?"xy-hira":language==8?"xy-hangul":"xy-alphabet";
    if(Near("xy-blank",70,297,225,87,18)){Tap(50,380);Run(48);}
    if(!Near(layout,70,294,196,84,16)||!KalosKeyboard())throw new Exception("无法核对当前语言的空白键盘。");
    foreach(var p in plan.Keys.Sequence(plan.OT)){Check();Tap(p.X,p.Y);}
    Run(8,8);Run(100);Run(6,256);Run(525);
    if(language==8&&NameKeys.Hangul(plan.OT[plan.OT.Length-1])&&Near("xy-blank",51,218,282,12,15)){
       Run(8,256);Run(525);
    }
    // The first line contains the player's name. Check the portrait and
    // dialogue frame instead, then read the actual name before accepting it.
    if(!Near(prefix+"done",21,172,353,11,17)||!Near(prefix+"done",22,221,356,10,18)||
       !Near(prefix+"done",6,37,25,91,27))
        throw new Exception("名字未通过游戏检查，已停止确认。");
    Run(6,256);Run(80);
    if(!RedAt(268,64,16,14)||!Near(prefix+"final",279,76,60,20,17))throw new Exception("未识别到名字确认，已暂停。");
    plan.Check(State.Decode(game.Snapshot()).Player,plan.OT);
    Run(7,256);Run(325);
    CheckLook(plan,false);
    ReadKalos();
 }
}
