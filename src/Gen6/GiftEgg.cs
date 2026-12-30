using System;
using System.Drawing;
using System.Linq;

partial class Hunt {
 // The two offers and their Yes selections can be told apart here. The
 // subsequent receipt is identical, so only accept it after this check.
 internal static bool EggOffer(VideoFrame frame,Route offer,int language){
    if(frame==null||offer==null||!offer.GiftEgg||language!=1&&language!=2)return false;
    int left=language==1?292:317;
    Func<int,int,Color> read=(x,y)=>Pixel(frame,x,y);
    var refShot=StationScene.For(offer,0,0,language);
    using(var stream=DB.Open(refShot.File))using(var photo=new Bitmap(stream)){
       if(Diff(read,photo,new Rectangle(18,23,248,39))>11)return false;
       // Include the word for "another", also present in the Japanese text.
       var words=language==1?new Rectangle(90,23,54,18):new Rectangle(99,43,137,19);
       if(Diff(read,photo,words)>12)return false;
       // The cursor slides horizontally during its animation. Test its
       // whole travel range on both answers, across the two languages.
       int white=0,below=0;
       for(int y=107;y<=112;y++)for(int x=left+5;x<=left+19;x++){
          var a=read(x,y);var b=read(x,y+20);
          if(a.R>194&&a.G>194&&a.B>194)white++;
          if(b.R>194&&b.G>194&&b.B>194)below++;
       }
       return white>=24&&below<16&&Diff(read,photo,new Rectangle(left+25,101,34,37))<20;
    }
 }
 static bool EggLine(VideoFrame frame,int language){
    if(frame==null||language!=1&&language!=2)return false;
    Func<int,int,Color> read=(x,y)=>Pixel(frame,x,y);
    using(var s=DB.Open("field-egg-answer-"+(language==1?"jp":"en")+".png"))
    using(var photo=new Bitmap(s))
       return Red(read,379,50)&&Diff(read,photo,new Rectangle(18,23,254,37))<11;
 }
 internal static bool EggReceipt(VideoFrame frame,int language){
    if(frame==null||language!=1&&language!=2)return false;
    Func<int,int,Color> read=(x,y)=>Pixel(frame,x,y);
    if(!Red(read,379,211))return false;
    using(var s=DB.Open("field-egg-received-"+(language==1?"jp":"en")+".png"))
    using(var photo=new Bitmap(s)){
       if(Diff(read,photo,new Rectangle(4,175,389,9))>24||Diff(read,photo,new Rectangle(42,290,310,140))>8)return false;
       if(language==1)return Diff(read,photo,new Rectangle(22,203,154,18))<18;
       // The trainer name is variable. Match the unchanging words only.
       for(int start=28;start<230;start++)
          if(Diff((x,y)=>read(x+start-82,y),photo,new Rectangle(82,185,98,15))<11)return true;
       return false;
    }
 }
 void PrepareEggGift(Save save){
    var current=State.Decode(game.Snapshot());var p=save.Player;
    CheckReview(trial,current);
    if(current.MapId!=176||current.Player.Id!=p.Id||current.Player.V!=Version||
       current.Player.Language!=p.Language||current.Player.OT!=p.OT||
       current.Party[0]==null||current.Party[5]!=null||current.Opponents.Any(m=>m!=null&&m.Shiny))
       throw new Exception("请在釜炎镇核对训练家、队伍空位和现场。没有接蛋。");
    if(!EggOffer(game.Frame,trial,p.Language))throw new Exception("请对照"+trial.Title+"的赠蛋询问，停在「是 / はい / Yes」，先别按确认。");
    tell("已认出"+trial.Title+"的赠蛋询问，正在核对下一句…");
    Run(8,256);Run(204);
    for(int i=0;i<6&&!EggLine(game.Frame,p.Language);i++)Run(30);
    if(!EggLine(game.Frame,p.Language))throw new Exception("未核实赠蛋对话，已停在当前画面。");
    Run(8,256);Run(281);
    for(int i=0;i<12&&!EggReceipt(game.Frame,p.Language);i++)Run(35);
    if(!EggReceipt(game.Frame,p.Language))throw new Exception("没有确认收到蛋的提示，已暂停。");
    var now=State.Decode(game.Snapshot());
    if(now.Player.Id!=p.Id||now.MapId!=current.MapId||!SameSlots(current.Party,now.Party)||
       !SameSlots(current.Opponents,now.Opponents))throw new Exception("队伍或地图已经变化，已保留赠蛋现场。");
 }
}
