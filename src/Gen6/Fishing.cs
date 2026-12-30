using System;
using System.Linq;

partial class Route {
 public bool Fishing{get{return Task==0&&(Kind.EndsWith("钓竿")||Kind=="连锁钓鱼");}}
 public bool OrdinaryRod{get{return Fishing&&Kind!="连锁钓鱼";}}
 public bool SeekSpecies{get{return Walking||OrdinaryRod;}}
 public bool FromField{get{return Walking||Fishing||Approach;}}
 public static string RodName(int item){
    return item==445?"破旧钓竿":item==446?"好钓竿":item==447?"厉害钓竿":"";
 }
}

partial class Hunt {
 internal static int RegisteredRod(byte[] bytes,int p){
    int count;
    return RegisteredRod(bytes,p,out count);
 }
 internal static int RegisteredRod(byte[] bytes,int p,out int count){
    count=-1;
    if(bytes==null||p<10||p>bytes.Length-8)return 0;
    for(int i=0;i<5;i++)if(BitConverter.ToUInt16(bytes,p-10+i*2)!=i)return 0;
    // A single registered item is activated by Y in any of the four
    // directions. With multiple items Y opens the wheel instead.
    int item=0;count=0;
    for(int i=0;i<4;i++){
       int value=BitConverter.ToUInt16(bytes,p+2*i);
       if(value==0)continue;
       item=value;count++;
    }
    return count==1&&Route.RodName(item)!=""?item:0;
 }
 internal static void RequireRod(Route route,State live){
    if(!route.Fishing)return;
    string expected=route.OrdinaryRod?route.Kind:"一根钓竿";
    if(live.FavoriteCount<0)throw new Exception("暂时读不到 Y 快捷栏。请回到能走动的地图再读取，未抛竿。");
    if(live.FavoriteCount>1)throw new Exception("Y 键登记了 "+live.FavoriteCount+" 件道具。请在背包取消其他登记，只留"+expected+"，四个方向均可。未抛竿。");
    if(live.Rod==0)throw new Exception((live.FavoriteCount==0?"Y 快捷栏为空。":"Y 键当前登记的道具不是钓竿。")+"请在背包登记"+expected+"，面向水面再读。未抛竿。");
    if(route.OrdinaryRod&&route.Kind!=Route.RodName(live.Rod))
       throw new Exception("Y 键登记的是"+Route.RodName(live.Rod)+"，当前选择了"+route.Kind+"。请更换钓竿或修改工具选项。未抛竿。");
 }
 // Two orange-red strokes, two dots, a white centre and white outer margins.
 // Only look for the bubble while waiting after a verified Y cast.
 internal static bool Bite(VideoFrame frame){
    if(frame==null)return false;
    for(int y=42;y<155;y++)for(int x=144;x<=255;x++){
       var c=Pixel(frame,x,y);
       if(c.R<202||c.G>145||c.B>105)continue;
       if(LargeBite(frame,x,y)||ShoreBite(frame,x,y))return true;
       int red=0,white=0;
       for(int k=0;k<6;k++){
          foreach(int dx in new[]{0,1,5,6}){
             var a=Pixel(frame,x+dx,y+k);
             if(a.R>201&&a.G<147&&a.B<110)red++;
          }
       }
       if(red<19)continue;
       for(int k=3;k<=7;k++)foreach(int dx in new[]{-4,-3,3,8,9}){
          var w=Pixel(frame,x+dx,y+k);
          if(w.R>200&&w.G>198&&w.B>182)white++;
       }
       if(white<19)continue;
       for(int k=9;k<=10;k++)foreach(int dx in new[]{0,1,5,6}){
          var a=Pixel(frame,x+dx,y+k);
          if(a.R>201&&a.G<147&&a.B<110)red++;
       }
       if(red>=26)return true;
    }
    return false;
 }
 // On the Route 110 bank the two strokes are eight native pixels apart,
 // followed by two white rows and a pair of small, separate dots.
 static bool ShoreBite(VideoFrame frame,int x,int y){
    if(!BubbleWhite(Pixel(frame,x+6,y+6))||!BubbleOrange(Pixel(frame,x+9,y+6)))return false;
    int left=0,right=0,light=0;
    for(int k=1;k<12;k+=2){
       for(int dx=0;dx<4;dx++){
          if(BubbleOrange(Pixel(frame,x+dx,y+k)))left++;
          if(BubbleOrange(Pixel(frame,x+dx+8,y+k)))right++;
       }
       if(BubbleWhite(Pixel(frame,x-3,y+k)))light++;
       if(BubbleWhite(Pixel(frame,x+6,y+k)))light++;
       if(BubbleWhite(Pixel(frame,x+15,y+k)))light++;
    }
    if(left<19||right<19||light<15)return false;
    for(int n=0;n<=8;n+=8){
       if(!BubbleWhite(Pixel(frame,x+n+2,y+12))&&!BubbleWhite(Pixel(frame,x+n+2,y+13)))return false;
       int dots=0;
       for(int dx=1;dx<=3;dx++)for(int dy=14;dy<=17;dy++)
          if(BubbleOrange(Pixel(frame,x+n+dx,y+dy)))dots++;
       if(dots<7)return false;
    }
    return BubbleWhite(Pixel(frame,x+6,y+15))&&BubbleWhite(Pixel(frame,x-2,y+15))&&BubbleWhite(Pixel(frame,x+14,y+15));
 }
 static bool BubbleWhite(System.Drawing.Color p){return p.R>200&&p.G>198&&p.B>182;}
 static bool BubbleOrange(System.Drawing.Color p){return p.R>201&&p.G<150&&p.B<110;}
 static bool LargeBite(VideoFrame frame,int x,int y){
    var mid=Pixel(frame,x+5,y+5);
    if(mid.R<198||mid.B<177||mid.G<198)return false;
    int orange=0,light=0,dot=0;
    for(int k=0;k<12;k+=2){
       for(int dx=0;dx<4;dx++)for(int i=0;i<2;i++){
          var a=Pixel(frame,x+dx+i*9,y+k);
          if(a.R>200&&a.G<150&&a.B<107)orange++;
       }
    }
    if(orange<41)return false;
    for(int k=2;k<13;k+=2)foreach(int dx in new[]{-5,-4,5,6,16,17}){
       var w=Pixel(frame,x+dx,y+k);
       if(w.R>200&&w.G>198&&w.B>182)light++;
    }
    for(int k=17;k<=19;k++)foreach(int dx in new[]{0,1,2,9,10,11}){
       var a=Pixel(frame,x+dx,y+k);
       if(a.R>200&&a.G<150&&a.B<107)dot++;
    }
    return light>=27&&dot>=12;
 }
 sealed class EmptyRod:Exception {}
 internal static string NoBiteFile(int version,int lang){
    return "field-no-bite-"+(version<2?"xy":"ao")+(lang==1?"-jp":"-en")+".png";
 }
 // The text is white on a translucent panel. Match the actual localized
 // glyphs at native resolution, not the animated water behind the panel.
 static bool RodLetters(System.Drawing.Color p){
    return p.R>165&&p.G>172&&p.B>172&&Math.Abs(p.G-p.R)<52&&Math.Abs(p.B-p.R)<52;
 }
 internal static bool NoBite(VideoFrame frame,int version,int language){
    if(frame==null||version<0||version>3||(language!=1&&language!=2)||FightMenu(frame))return false;
    int x0=version<2?43:23;
    int letters=0,wrong=0,background=0;
    using(var file=DB.Open(NoBiteFile(version,language)))using(var original=new System.Drawing.Bitmap(file)){
       for(int y=183;y<203;y++)for(int x=x0;x<x0+213;x++){
          bool ink=RodLetters(original.GetPixel(x,y));
          if(ink)letters++;
          if(ink!=RodLetters(Pixel(frame,x,y)))wrong++;
       }
       for(int x=260;x<=340;x+=4)for(int y=188;y<=212;y+=4){
          var c=Pixel(frame,x,y);
          if(version<2?c.R<86&&c.G<88&&c.B<92:c.R<150&&c.G>c.R+8&&c.B>c.R+8)background++;
       }
    }
    return background>118&&letters>100&&wrong*100<letters*24;
 }
 void Cast(){
    if(Bite(game.Frame)||NoBite(game.Frame,Version,Start.Player.Language))throw new Exception("抛竿前已看到相似提示，已暂停。");
    tell("正在用"+Route.RodName(Start.Rod)+"抛竿，等待咬钩…");
    Run(8,2);Run(64);
    for(int ticks=72;ticks<=780;ticks+=6){
       if(Bite(game.Frame)){
          Run(2);
          if(Bite(game.Frame)){
             tell("确认咬钩，正在收竿…");Run(6,256);return;
          }
       }
       Run(6);
    }
    if(NoBite(game.Frame,Version,Start.Player.Language)){
       if(trial.Kind=="连锁钓鱼")throw new Exception("这竿没有咬钩，连锁已暂停。请核对连锁后再开始。");
       var now=Current();
       if(now.MapId==Start.MapId&&now.Player.Language==Start.Player.Language&&now.Rod==Start.Rod&&
          SameSlots(now.Party,Start.Party)&&SameSlots(now.Opponents,Start.Opponents)&&SameRecord(now.Foe,Start.Foe)&&
          !now.Opponents.Any(m=>m!=null&&m.Shiny)&&NoBite(game.Frame,Version,Start.Player.Language))
             throw new EmptyRod();
    }
    throw new Exception("未确认咬钩或空竿，已暂停。请核对水面、朝向、钓竿和当前画面。");
 }
}
