using System;
using System.Drawing;
using System.Diagnostics;

// Only imported saves run this path. No movement, writes, clock changes or
// serialized read points. Verify the highlighted top card before confirming.
sealed class QuickEntry {
 readonly Retro game;
 readonly Action paint;
 readonly Action<string> tell;
 readonly Func<bool> cancel;
 readonly bool kalos;
 readonly Stopwatch timer=Stopwatch.StartNew();
 public int Confirmations,Skips,Messages;
 public bool Arrived;
 public QuickEntry(Retro core,int version,Action refresh,Action<string> status,Func<bool> stop){
   game=core;kalos=version<2;paint=refresh;tell=status;cancel=stop;
 }
 static Color At(VideoFrame frame,int x,int y){
   int s=frame.Width/400;
   return frame.GetPixel(x*s,y*s);
 }
 static bool Valid(VideoFrame f){
   return f!=null&&(f.Width==400&&f.Height==480||f.Width==800&&f.Height==960);
 }
 static bool Gold(Color c){return c.R>204&&c.G>141&&c.B+36<c.G&&c.R>c.B+62;}
 static bool Warm(Color c){return c.R>155&&c.G<c.R-34&&c.B<c.R-30;}
 static bool Corner(VideoFrame f,int x,int y){
   for(int j=y;j<y+13;j++)for(int i=x;i<x+13;i++){
      var c=At(f,i,j);if(c.R>160&&c.R>c.G+78&&c.B<85)return true;
   }
   return false;
 }
 internal static bool ContinueSelected(VideoFrame f){
   if(!Valid(f)||!Gold(At(f,303,41))||!Gold(At(f,306,77))||!Gold(At(f,66,72)))return false;
   if(!Warm(At(f,300,183))||!Warm(At(f,252,187)))return false;
   return Corner(f,34,3)&&Corner(f,352,3)&&Corner(f,34,126)&&Corner(f,352,126);
 }
 static bool Visible(VideoFrame f,int y){
   for(int b=y+9;b<y+238;b+=11)for(int x=49;x<354;x+=11){
      var c=At(f,x,b);if(c.R+c.G+c.B>180)return true;
   }
   return false;
 }
 internal static bool FriendsNotice(VideoFrame f){
   // First launch of an imported XY save can show a PSS friends update.
   // Check the dark blue panel, yellow trim, and both white edges.
   int blue=0,gold=0,white=0;
   for(int x=68;x<333;x+=12){
     var c=At(f,x,397);
     if(c.R<30&&c.G<75&&c.B>56&&c.B>c.G+28)blue++;
     if(Gold(At(f,x,307)))gold++;
   }
   for(int y=326;y<393;y+=5){
      foreach(int x in new[]{47,353}){var c=At(f,x,y);if(c.R>180&&c.G>180&&c.B>180)white++;}
   }
   return blue>=19&&gold>=16&&white>=14;
 }
 internal static bool InMap(VideoFrame f,bool xy){
   if(!Valid(f)||!Visible(f,0))return false;
   int gold=0,other=0;
   for(int x=64;x<=331;x+=8){
      var c=At(f,x,452);
      if(c.B>c.R+25||c.R>150&&c.G>150&&c.B>150)other++;
      var a=At(f,x,365);
      if(Gold(a))gold++;
   }
   if(xy){
      int keys=0;
      for(int y=457;y<475;y+=2)for(int x=66;x<218;x+=2){
          var c=At(f,x,y);if(c.R>160&&c.G>160&&c.B>160)keys++;
      }
      if(other<16||keys<=34)return false;
      if(gold>=21)return true;
      // A populated PSS covers the middle band with trainer portraits.
      // The two gold heading bands and blue toolbar remain visible.
      int top=0,first=0,second=0;
      for(int x=64;x<=331;x+=8){
          var bar=At(f,x,255);
          if(bar.B>bar.R+26)top++;
          if(Gold(At(f,x,277)))first++;
          if(Gold(At(f,x,337)))second++;
      }
      return top>=21&&first>=23&&second>=23;
   }
   int icons=0;
   for(int y=457;y<476;y+=2)for(int x=82;x<216;x+=3){
      var c=At(f,x,y);
      if(c.R>195&&c.G>195&&c.B>195)icons++;
   }
   // The navigation icons precede the actual map. Ignore the blank orange panel.
   int panel=0;
   for(int y=274;y<426;y+=12)for(int x=65;x<235;x+=12){
      var c=At(f,x,y);
      if(c.B>108||c.G>c.R+18)panel++;
   }
   return icons>25&&panel>22&&!ContinueSelected(f);
 }
 // Capture for display on a wall-clock cadence. Keep the last tick of each
 // exact input run as the only checkpoint inspected by Enter and Restart.
 long nextPreview;
 bool blankShown;
 // Only accelerated startup uses this budget. Live gameplay still presents
 // every emulated frame. Never discard an input boundary or a map probe.
 static readonly long PreviewStep=Math.Max(1,Stopwatch.Frequency/30);
 bool Run(int count,int key=0){
   for(int i=0;i<count;i++){
#if !STANDALONE
     if(game.BatchFrames){
        if(cancel()||timer.Elapsed.TotalSeconds>360)return false;
        game.Step(key,i==count-1);
        if(i==count-1&&game.Updated)blankShown=Black(game.Frame);
        continue;
     }
#endif
     if(cancel()||timer.Elapsed.TotalSeconds>150)return false;
     // OpenGL readback synchronizes the CPU and GPU even if no bitmap is
     // displayed. On black screens sample only at the regular checkpoints.
     bool due=!blankShown&&timer.ElapsedTicks>=nextPreview;
     game.Step(key,i==count-1||due);
     if(!game.Updated)continue;
     bool black=Black(game.Frame);
     if(black!=blankShown||!black&&timer.ElapsedTicks>=nextPreview){
        paint();
        nextPreview=timer.ElapsedTicks+PreviewStep;
     }
     blankShown=black;
   }
   return true;
 }
 // XY and ORAS both accept L + R + Start. Never try to skip an intro
 // until the game has actually blanked both displays after the chord.
 internal static bool Black(VideoFrame f){
   if(!Valid(f))return false;
   for(int y=6;y<480;y+=12)for(int x=46;x<360;x+=12){
      var c=At(f,x,y);if(c.R+c.G+c.B>36)return false;
   }
   return true;
 }
 public string Restart(){
   if(!Valid(game.Frame)||Black(game.Frame))return "请等游戏画面稳定后再重新读档。";
   tell("正在重新启动游戏，等待读取本局存档…");
   const int resetKeys=1024|2048|8;
   if(Run(16,resetKeys)&&Run(38)){
      int blank=0;
      for(int i=0;i<16&&Run(10);i++){
         blank=game.Updated&&Black(game.Frame)?blank+1:0;
         if(blank>=2)return Enter(game.Ticks);
      }
   }
   paint();
   return cancel()?"已停止重新读档，点「恢复手动」接管。":"未确认游戏重启，已暂停。请恢复手动，等画面稳定后再试。";
 }
 // The asynchronous reader may still be loading after the opening movie.
 // Only sustained, fully black screens before Continue get a bounded grace
 // period. A visible menu or an unknown prompt never earns more input.
 internal struct TitleWait {
    int previous,consecutive;
    long since;
    public int Grace {get;private set;}
    public bool Open(long elapsedTicks,int lastConfirmation){
       return elapsedTicks<Math.Max(16000+Grace,lastConfirmation+3600);
    }
    public bool Observe(int tick,long elapsedMs,bool black){
       int delta=tick-previous;
       previous=tick;
       if(!black){consecutive=0;return false;}
       if(consecutive==0)since=elapsedMs;
       consecutive+=delta;
       int excess=consecutive-800;
       if(excess<=0)return false;
       if(elapsedMs<60000)Grace=Math.Min(12000,Grace+Math.Min(delta,excess));
       return elapsedMs-since<excess*2L;
    }
 }
 public int LoadGrace {get;private set;}
 public string Enter(){return Enter(0);}
 string Enter(long origin){
   tell("正在加速开场，等待「继续游戏」…");
   int nextSkip=0,lastConfirmation=-1000,stable=0,loaded=0;
   bool confirmed=false,leaving=false,reported=false;
   var wait=new TitleWait();LoadGrace=0;
   // While waiting for the very first title image, check every 20 emulated
   // frames. Once it appears, keep the original input and screen checks.
   while(wait.Open(game.Ticks-origin,lastConfirmation)&&Run(!confirmed&&Skips==0?20:10)){
      var f=game.Frame;
      if(!Valid(f))continue;
      int t=(int)(game.Ticks-origin);
      if(!confirmed){
         bool yieldLoader=wait.Observe(t,timer.ElapsedMilliseconds,blankShown);
         LoadGrace=wait.Grace;
         if(blankShown){
            stable=0;
            if(!reported&&timer.ElapsedMilliseconds>=8000){
               reported=true;tell("正在等待游戏画面加载，暂不按键。可随时停止。");
            }
            if(yieldLoader)System.Threading.Thread.Sleep(8);
            continue;
         }
      }
      if(!leaving&&ContinueSelected(f)){
         if(++stable>=3&&t-lastConfirmation>=80){
            if(Confirmations>=3)break;
            if(!confirmed)tell("已识别「继续游戏」，正在加载存档…");
            confirmed=true;Confirmations++;lastConfirmation=t;stable=0;
            if(!Run(6,256))break;
         }
         continue;
      }
      stable=0;
      if(!confirmed){
         // Before the save menu only, skip movies when the upper screen is
         // showing the intro and the lower screen has not yet been activated.
         if(t>=nextSkip&&Visible(f,0)&&!Visible(f,240)){
            if(Skips++==0)tell("正在跳过片头…");
            nextSkip=t+48;
            if(!Run(5,256))break;
         }
         continue;
      }
      if(t-lastConfirmation<32)continue;
      if(!Visible(f,0)||!Visible(f,240))leaving=true;
      if(!leaving||t-lastConfirmation<80)continue;
      if(kalos&&Messages==0&&FriendsNotice(f)){
         Messages++;loaded=0;tell("正在确认好友列表更新提示…");
         // A goes to the field as well as to the PSS.  Dismiss this
         // overlay with B so loading beside an event never inspects it.
         if(!Run(6,1)||!Run(24))break;
         continue;
      }
      if(InMap(f,kalos)){
         // In XY the PSS can become visible well before the imported save
         // displays the friends-update dialog. Do not hand input to an
         // automated route during that interval.
         if(++loaded>=(kalos&&Messages==0?15:4)){
            paint();Arrived=true;
            return "已进入存档，恢复正常速度。可直接操作。";
         }
      }else loaded=0;
      if(t-lastConfirmation>3600)break;
   }
   paint();
   if(cancel())return "已停止快速进入，点「恢复手动」接管。";
   return origin>0?"未确认读档后的地图，已暂停。点「恢复手动」检查当前画面。":"未确认地图，已恢复正常速度，请按画面手动操作。";
 }
}
