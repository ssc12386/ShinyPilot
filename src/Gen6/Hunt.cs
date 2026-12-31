using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;

// Only public core snapshots and ordinary button / touchscreen input.
partial class Hunt {
 readonly Retro game;
 readonly Action<string> tell;
 readonly Action paint;
 public volatile bool Stop;
 public State Start;
 public int Delay,Species,Version;
 public bool Ready;
 public byte[] Point;
 public string Key;
 public Hunt(Retro c,int version,Action<string> status,Action render){
    game=c;Version=version;tell=status;paint=render;
 }
 public static string ImageKey(int id){
    if(id==650||id==653||id==656)return id==650?"ches.png":id==653?"fox.png":"froak.png";
    return id==252?"tree.png":id==255?"torch.png":id==258?"mud.png":id==0?"id.png":null;
 }
 static double Diff(Func<int,int,Color> frame,Bitmap sample,Rectangle rect){
    double delta=0;
    for(int y=rect.Top;y<rect.Bottom;y++)for(int x=rect.Left;x<rect.Right;x++){
      var a=frame(x,y);var b=sample.GetPixel(x,y);
      delta+=Math.Abs(a.R-b.R)+Math.Abs(a.G-b.G)+Math.Abs(a.B-b.B);
    }
    return delta/(3*rect.Width*rect.Height);
 }
 // The reference artwork and pointer coordinates are always on the native 400 × 480 canvas.
 public static Color Pixel(VideoFrame frame,int x,int y){return Sample(frame.Width,frame.GetPixel,x,y);}
 static Color Sample(int width,Func<int,int,Color> sample,int x,int y){
    if(width==400)return sample(x,y);
    if(width!=800)throw new ArgumentException("不支持的双屏尺寸。");
    // Match the reference at native pixel centers, without changing the displayed image.
    x*=2;y*=2;
    Color a=sample(x,y),b=sample(x+1,y),c=sample(x,y+1),d=sample(x+1,y+1);
    return Color.FromArgb((a.R+b.R+c.R+d.R+2)/4,(a.G+b.G+c.G+d.G+2)/4,(a.B+b.B+c.B+d.B+2)/4);
 }
 public static bool Screen(Bitmap b,int id){return b!=null&&Matches(b.Size,b.GetPixel,id);}
 public static bool Screen(VideoFrame b,int id){return b!=null&&Matches(b.Size,b.GetPixel,id);}
 static bool Matches(Size size,Func<int,int,Color> read,int id){
    var key=ImageKey(id);
    if(key==null||!(size==new Size(400,480)||size==new Size(800,960)))return false;
    Func<int,int,Color> frame=(x,y)=>Sample(size.Width,read,x,y);
    if(id!=0&&Red(frame,269,307)){
       string file="stop-view-"+(id>=650?"x":"as")+"-jp-initial-yes"+id+".png";
       using(var stream=DB.Open(file))using(var b=new Bitmap(stream)){
          if(Diff(frame,b,new Rectangle(115,191,170,37))<9&&Diff(frame,b,new Rectangle(276,314,75,19))<12&&
             Diff(frame,b,new Rectangle(48,428,230,28))<12)return true;
       }
    }
    if(id==650||id==653||id==656){
       if(!Red(frame,269,307))return false;
       // A fresh boot and an emulator restore can rasterize the text differently.
       foreach(string prefix in new[]{"stop-","kalos-native-"})
         using(var stream=DB.Open(prefix+key))using(var hd=new Bitmap(stream)){
           Func<int,int,Color> original=hd.GetPixel;
           if(KalosDiff(frame,original,121,189,158,39)<9&&KalosDiff(frame,original,275,315,73,20)<12&&
              KalosDiff(frame,original,52,428,149,27)<12)return true;
         }
       return false;
    }
    using(var st=DB.Open(key))using(var refImg=new Bitmap(st)){
      if(id==0)return Diff(frame,refImg,new Rectangle(318,117,72,16))<12&&Diff(frame,refImg,new Rectangle(15,182,47,24))<9&&Red(frame,312,109);
      return Diff(frame,refImg,new Rectangle(123,192,154,36))<10&&Diff(frame,refImg,new Rectangle(280,317,69,16))<12&&Red(frame,273,309);
    }
 }
 static double KalosDiff(Func<int,int,Color> read,Func<int,int,Color> reference,int x,int y,int w,int h){
    long sum=0;
    for(int j=y;j<y+h;j++)for(int i=x;i<x+w;i++){
       var a=read(i,j);var b=Sample(800,reference,i,j);
       sum+=Math.Abs(a.R-b.R)+Math.Abs(a.G-b.G)+Math.Abs(a.B-b.B);
    }
    return (double)sum/(3*w*h);
 }
 static bool Red(Func<int,int,Color> image,int x,int y){
    for(int j=y;j<y+9;j++)for(int i=x;i<x+9;i++){var p=image(i,j);if(p.R>120&&p.R>p.G*2&&p.B<95)return true;}return false;
 }
 void Check(){if(Stop)throw new OperationCanceledException("已停止按键，当前画面已暂停。");}
 void Run(int n,int key=0,bool mash=false,string phase="正在推进"){
    for(int i=0;i<n;i++){
      Check();
      game.StepLive(mash&&i%12>=6?0:key,i==n-1,paint);
      if(i%300==0&&n>1200)tell(phase+"    "+i.ToString("N0")+" / "+n.ToString("N0")+"    可随时停止");
    }
 }
 State Current(){
   var s=State.Decode(game.Snapshot());
   if(s.Player.V!=Version||s.Player.Id!=Start.Player.Id||s.Player.OT!=Start.Player.OT)throw new Exception("训练家或版本有变，已暂停。");
   return s;
 }
 State Trigger(int wait){
    if(wait>0)Run(wait);
    Check();
    if(!Screen(game.Frame,Species))throw new Exception("确认画面发生变化，已在按键前暂停。");
    Run(6,256);
    if(Version<2){
       // The model appears asynchronously. Pace only the transition, with
       // the same neutral input length for calibration and the chosen row.
       PaceFieldLoad(360,90,"STARTER");
       Run(120);
    }else Run(870);
    State s=Current();
    if(Version<2){
       // In Kalos the model and text can still be loading after the fade.
       // Only observe. Do not confirm twice or roll back an unverified gift.
       for(int i=0;i<10&&s.Starter==null&&QuickEntry.Black(game.Frame);i++){
          if(i==0)tell("正在等待领取画面加载，暂不按键…");
          Run(90);s=Current();
       }
       if(s.Starter==null||s.Starter.Owner!=Start.Player.Id)
         throw new Exception("未能核对领取的伙伴，已留在当前画面。请手动检查。");
       return s;
    }
    for(int j=0;j<3&&(s.Starter==null||s.Foe==null);j++){Run(250);s=Current();}
    if(s.Starter==null||s.Foe==null||s.Starter.Owner!=Start.Player.Id||s.Foe.Species!=261)
       throw new Exception("无法确认完整的队伍和对手，已留在现场。请手动检查。");
    return s;
 }
 string Caution(State s){
    if(s.Foe!=null&&s.Foe.Shiny)return "对手土狼犬为闪光！已暂停，未进行任何战斗操作。";
    if(s.Starter.Shiny)return "发现闪光，已暂停并保留现场。"+s.Starter.Detail;
    if(s.Starter.Species!=Species)return "实际种类不符，已暂停。"+s.Starter.Detail;
    return null;
 }
 public void Read(int id){
    Species=id;Ready=false;namePlan=null;intro=id==0?Intro.Confirmation:Intro.Unknown;
    if(Version<2&&id==0){ReadKalos();return;}
    if(Version<2&&(id!=650&&id!=653&&id!=656)||id!=0&&!Screen(game.Frame,id))throw new Exception("请点击「查看站位图」，停在最终确认的 YES / はい 上。不要按确定。");
    tell("正在保留读取点，核对训练家和乱数状态…");
    Point=game.Snapshot();Start=State.Decode(Point);
    if(id!=0)CheckReview(approvedRoute,Start);
    if(id==0&&!AtNameYes(Start.Player))throw new Exception("请核对取名画面。名字被游戏拒绝或未停在最终确认选项，已暂停。");
    if(Start.Player.V!=Version||id!=0&&Start.Player.Language!=2&&Start.Player.Language!=1||Start.Player.OT.Length==0)throw new Exception("请核对游戏版本、语言和训练家。");
    Key=Start.MT[0].ToString("X8")+" / "+Start.Index+" · "+new Tiny(Start.Tiny);
    if(id==0){
      if(Start.Player.Id!=0)throw new Exception("表里 ID 已生成。请另开独立新游戏。");
      Ready=true;return;
    }
    if(Start.Starter!=null||Start.Foe!=null||Start.Player.Id==0)throw new Exception("该现场已有宝可梦或缺少训练家信息，无法确认初次领取。");
    tell("试按确认，测量生成偏移…");
    var result=Trigger(0);
    if(result.Starter==null||result.Starter.Species!=id)throw new Exception("实际种类不符，已暂停。"+(result.Starter==null?"":result.Starter.Detail));
    if(result.Starter.Shiny||result.Foe!=null&&result.Foe.Shiny)tell("校准试领期间遇到偶发闪光，已正常回档继续校准…");
    var values=new MT(Start).Take(550);
    int n=Array.IndexOf(values,result.Starter.EC);
    if(n<90||n>(Version<2?430:300)||!Search.Equal(result.Starter,Search.Starter(values,n,id,Start.Player.Id)))
       throw new Exception("试跑与主乱数不符，已暂停。请手动检查当前画面。");
    Delay=n;
    tell("已核对 "+DB.Name(id)+"，正在恢复确认画面…");
    Check();game.Restore(Point);
    // The framebuffer remains on the trial until the next frame. Restore the
    // captured source picture separately, without consuming another RNG call.
    var now=Current();
    if(now.Index!=Start.Index||!now.MT.SequenceEqual(Start.MT)||!now.Tiny.SequenceEqual(Start.Tiny))
       throw new Exception("恢复后现场不一致，已停用执行。");
    Ready=true;
 }
 public IReadOnlyList<Target> Rows(Filter f){
   if(!Ready)throw new Exception("请先读取当前位置。");
    if(HasNursery)return NurseryRows(f);
    if(HasWild)return WildRows(f);
    if(HasTrial)return spread.Rows(Start,Delay,f).Take(1500).ToList();
    if(ScentPlace!=null)return new ScentRows(menus.ToArray(),Species,f);
    if(Species==0&&Version<2){var seed=new Tiny(Start.Tiny);seed.Skip(Delay);return new IdResults(seed,f,n=>Check());}
    if(Species==0)return new IdResults(FirstIdState(),f,n=>{
       Check();
       if(f.Max>IdResults.PageSize)tell("正在搜索    "+n.ToString("N0")+" / "+f.Max.ToString("N0"));
    });
    return Search.Starters(Start,Species,Delay,f).Take(1500).ToList();
 }
 public string ExecutionLimit(Target target){
   if(Scent!=null||Species!=0||target.Wait==0)return null;
   if(Version<2)return null;
   if(namePlan==null&&(!NameKeys.Available(Start.Player.Language)||!new NameKeys(Start.Player.Language).CanRepeat(Start.Player.OT)))
      return "当前键盘不能可靠重输这个名字，仅可直接确认。";
   return null;
 }
 public string Execute(Target target,VideoFrame source){
   if(!Ready||target==null)throw new Exception("请重新读取并选择目标。");
   CheckReviewedRead();
   var limit=ExecutionLimit(target);if(limit!=null)throw new Exception(limit);
   Ready=false;
   if(HasNursery)return ExecuteNursery(target);
   if(HasTrial)return RunTrial(target);
   if(ScentPlace!=null)return RunScentRow(target);
   if(Species==0)return Version<2?ExecuteKalosId(target,source):ExecuteId(target);
   int wait=target.Wait;
   int attempts=50;
   // Keep a second, nearby checkpoint on long Kalos waits.
   int prefix=Version<2?Math.Max(0,wait-140):0;
   byte[] retry=Point;
   var picture=source;
   if(prefix>0){
     Run(prefix);
     if(!Screen(game.Frame,Species))throw new Exception("停手画面发生变化，未确认。");
     retry=game.Snapshot();picture=game.Frame.Copy();wait-=prefix;
   }
   var tried=new HashSet<int>();
   var values=new MT(Start).Take(target.Advance+90);
   for(int trial=0;trial<attempts;trial++){
     tell("第 "+(trial+1)+" / 50 次 · 正在等待原目标 "+target.Advance);
     tried.Add(wait);
     var s=Trigger(wait);
     if(Search.Equal(s.Starter,target.P))return "已命中并核对  "+s.Starter.Detail+(s.Foe!=null&&s.Foe.Shiny?"  对手也为闪光！":"");
     if(s.Starter.Species!=Species)return "实际种类不符，已暂停。"+s.Starter.Detail;
     if(s.Starter.Shiny||s.Foe!=null&&s.Foe.Shiny)tell("遇到确认非目标闪光，已回档继续刷取原目标…");

     int got=Array.IndexOf(values,s.Starter.EC),delta=target.Advance-got;
     Console.WriteLine("wait="+(wait+prefix)+" got="+got+" expected="+target.Advance);
     if(got<0||Math.Abs(delta)>(Version<2?64:16)||delta==0||!Search.Equal(s.Starter,Search.Starter(values,got,Species,Start.Player.Id)))
         return "偏移无法安全修正，保留现场。实际 "+s.Starter.Detail;
     Check();
     if(trial==attempts-1||wait+delta<0){
        if(Version>=2)return "偏移无法安全修正，保留现场。实际 "+s.Starter.Detail;
        game.Restore(Point);RestoreImage(source);
        var back=Current();
        if(back.Starter!=null||back.Index!=Start.Index||!back.MT.SequenceEqual(Start.MT)||!back.Tiny.SequenceEqual(Start.Tiny))
           throw new Exception("未能核对原读取点，已暂停。");
        Ready=true;
        return "目标 +"+target.Advance+" 未命中，实测 +"+got+"。已回到 YES 并保留原目标。";
     }
     wait+=delta;
     if(Version<2&&trial==7)tried.Clear();
     if(Version<2&&tried.Contains(wait)){
       int center=wait;
       for(int k=1;k<=attempts*2;k++){
         int candidate=center+(k%2==1?1:-1)*((k+1)/2);
         if(candidate>=0&&!tried.Contains(candidate)){wait=candidate;break;}
       }
     }
     game.Restore(retry);RestoreImage(picture);
   }
   throw new Exception("已暂停。");
 }
 public void RestoreImage(VideoFrame source){
    game.Frame=source.Copy(game.Frame);paint();
 }
 void Tap(int x,int y){
   game.Pointer(x,y,true);
   try{Run(8);}finally{game.Touch=false;}Run(14);
 }
 internal static bool WalkId(Tiny tiny,Target target,Action<int,Tiny> repeat){
    for(int i=0;i<target.Wait;i++){
       tiny.Next();
       repeat(i+1,tiny);
    }
    return tiny.Next()==target.Id;
 }
 string ExecuteId(Target t){
    // Preserve the requested name independently of each in-game confirmation.
    // A target at +N rejects N entries. Only entry N is accepted.
    var keys=namePlan!=null?namePlan.Keys:new NameKeys(Start.Player.Language);
    string finalName=namePlan!=null?namePlan.OT:Start.Player.OT;
    string shortName=keys.Encode("a");
    if(namePlan!=null)PlayOpening(t.Wait>0?shortName:null);
    bool matched=WalkId(new Tiny(Start.Tiny),t,(count,expected)=>{
       bool last=count==t.Wait;
       string nextName=last?finalName:shortName;
       tell((last?"正在输入正式名字":"正在用「a」推进")+"    "+count+" / "+t.Wait);
       RepeatName(keys,nextName);
       WaitForIntroFrame(()=>AtNameYes(Start.Player),"正在等重输后的姓名确认画面…");
       var s=State.Decode(game.Snapshot());
       if(!expected.Same(s.Tiny)||s.Player.OT!=nextName||s.Player.Gender!=Start.Player.Gender||
          s.Player.Language!=keys.Language||!AtNameYes(s.Player))
          throw new Exception("名字、主角或推进不符，已在确认前暂停。");
       Start=s;
    });
    if(!matched||Start.Player.OT!=finalName||!AtNameYes(Start.Player))throw new Exception("现场校验失败，未继续。");
    Check();IdConfirmStarted=true;
    Run(2550,256,true,"确认名字并生成ID");var end=State.Decode(game.Snapshot());
    // Some machines finish the cutscene asynchronously. After committing a
    // name, only wait for the game, never start another ID search.
    for(int n=0;n<5&&end.Player.Id==0&&t.Id!=0&&end.Player.V==Version&&
        end.Player.Language==Start.Player.Language&&end.Player.OT==finalName&&end.Player.Gender==Start.Player.Gender;n++){
       if(n==0)tell("正在等待游戏写入训练家编号…");
       Run(360);end=State.Decode(game.Snapshot());
    }
    if(end.Player.Id!=t.Id||end.Player.V!=Version||end.Player.OT!=finalName||end.Player.Language!=Start.Player.Language||end.Player.Gender!=Start.Player.Gender)
       return "编号或训练家未核准，已暂停。实际 "+end.Player;
    return "已命中并核对  "+end.Player;
 }
}
