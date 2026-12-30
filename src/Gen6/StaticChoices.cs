using System;
using System.Drawing;

partial class Hunt {
 // A Yes/No question is often displayed for an entire page without a
 // selector. Only the next page can be calibrated. Restrict the sample
 // to the interior of the menu so that daylight and moving water do not
 // affect the stop check. The triangular cursor bobs horizontally.
 internal static bool StationChoice(Route r,Func<int,int,Color> f,Bitmap sample,int language){
    if(r==null||r.Task!=1||f==null||sample==null||language!=1&&language!=2)return false;
    if(r.Place=="高空"){
       // The soaring interface uses four red corners instead of an arrow.
       return Red(f,272,68)&&Red(f,349,68)&&Red(f,272,93)&&Red(f,349,93)&&
          !Red(f,274,120)&&Diff(f,sample,new Rectangle(281,77,68,45))<14&&
          Diff(f,sample,new Rectangle(12,190,311,36))<12;
    }
    bool lapras=r.Number==131;
    int left=lapras?(language==1?239:289):(language==1?315:341);
    if(Diff(f,sample,new Rectangle(left+4,101,371-left,37))>12)return false;
    var text=lapras?new Rectangle(41,22,285,40):new Rectangle(16,182,345,40);
    if(Diff(f,sample,text)>12)return false;
    return MenuArrow(f,left,110)&&!MenuArrow(f,left,130);
 }
 // The cursor is white with a dark outline. Inspect both edges rather
 // than assuming the background behind the other row is dark.
 static bool MenuArrow(Func<int,int,Color> f,int left,int cy){
    for(int start=left-20;start<=left-14;start++){
       int strong=0;
       for(int i=start+2;i<=start+9;i++){
          int peak=0,top=765,bottom=765;
          for(int j=-7;j<=7;j++){
             Color c=f(i,cy+j);int b=c.R+c.G+c.B;
             if(j>=-1&&j<=1)peak=Math.Max(peak,b);
             if(j<=-2)top=Math.Min(top,b);
             if(j>=2)bottom=Math.Min(bottom,b);
          }
          if(peak>=590&&top<=280&&bottom<=280)strong++;
       }
       if(strong>=6)return true;
    }
    return false;
 }
 // For both resort gifts and Beldum the first Yes leads to a receipt and
 // no new party member until that message is dismissed. Only continue
 // from this one-step transition while the complete party is unchanged.
 bool onGiftReceipt;
 internal static bool HasGiftReceipt(Route r){
    return r!=null&&r.Task==1&&r.V>=2&&r.Gift&&(r.Number==319||r.Number==323||r.Number==374);
 }
 void PrepareGiftReceipt(){
    int room=trial.Number==374?335:521,map=trial.Number==374?196:318;
    if(Start.MapId!=map||Start.Ground==null||Start.Ground.Room!=room)
       throw new StopScreenException("请在"+(trial.Number==374?"大吾家中对着桌上的精灵球":"对战度假地的赠送小屋中")+
          "确认领取对象，光标停在「はい / Yes」。未确认当前位置，已停止。");
    // The timing of the jingle before the red arrow varies with loading.
    // Sample only after that same receipt is stable, never repeat the jingle.
    tell("已确认领取对象，正在核对收到"+trial.Title+"的提示…");
    Run(8,256);Run(350);
    for(int i=0;i<10&&!Red((x,y)=>Pixel(game.Frame,x,y),381,211);i++)Run(60);
    var snap=game.Snapshot();var now=State.Decode(snap);
    if(now.Player.Id!=Start.Player.Id||now.Player.OT!=Start.Player.OT||now.Player.V!=Version||
       now.Player.Language!=Start.Player.Language||now.Player.Gender!=Start.Player.Gender||!GiftReceipt(now))
       throw new StopScreenException("未确认收到"+trial.Title+"的红箭头，已停止。请检查队伍和当前对话。");
    CheckReview(trial,now);Point=snap;Start=now;onGiftReceipt=true;
 }
 bool GiftReceipt(State current){
    if(!HasGiftReceipt(trial)||Start==null||current==null)return false;
    int map=trial.Number==374?196:318,room=trial.Number==374?335:521;
    if(Start.MapId!=map||current.MapId!=map||Start.Ground==null||Start.Ground.Room!=room||current.Ground==null||
       !current.Ground.At(room,Start.Ground.X,Start.Ground.Y,Start.Ground.Face)||
       !SameSlots(Start.Party,current.Party)||!SameSlots(Start.Opponents,current.Opponents)||
       game.Frame==null||FightMenu(game.Frame))return false;
    Func<int,int,Color> f=(x,y)=>Pixel(game.Frame,x,y);
    if(!Red(f,381,211))return false;
    int outline=0,letters=0;
    for(int x=24;x<368;x+=8){
       Color top=f(x,177),bottom=f(x,226);
       if(top.R>135&&top.R>top.G+48&&bottom.R>135&&bottom.R>bottom.G+48)outline++;
    }
    for(int y=185;y<=198;y++)for(int x=22;x<=200;x+=2){
       var c=f(x,y);if(c.R>207&&c.G>207&&c.B>207)letters++;
    }
    return outline>28&&letters>24;
 }
}
