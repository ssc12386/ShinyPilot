using System;
using System.Drawing;

// The two Kecleon on Route 120 share the same map name and the same
// localized attack message. Check both copies of the player's position
// from a single frame before accepting the message. The ball lookalikes
// similarly need a particular tile, not just a similar floor texture.
sealed class HoennTile {
 internal int Room,X,Y,Face;
 internal static HoennTile Read(byte[] data,int origin){
    if(data==null||origin<0||origin>data.Length-84620)return null;
    int p=origin+84380;
    int room=BitConverter.ToUInt16(data,p-14),face=BitConverter.ToUInt16(data,p-10);
    float x=BitConverter.ToSingle(data,p),y=BitConverter.ToSingle(data,p+8);
    if(!(x>=9&&x<=18432&&y>=9&&y<=18432)||face>7||room!=BitConverter.ToUInt16(data,p+212)||
       face!=BitConverter.ToUInt16(data,p+214)||x!=BitConverter.ToSingle(data,p+228)||y!=BitConverter.ToSingle(data,p+236)||
       (x-9)%18!=0||(y-9)%18!=0)return null;
    return new HoennTile{Room=room,Face=face,X=((int)x-9)/18,Y=((int)y-9)/18};
 }
 internal bool At(int room,int x,int y,int direction){
    return Room==room&&X==x&&Y==y&&Face==direction;
 }
 internal static bool Needed(Route route){
    return route!=null&&route.Task==1&&route.V>=2&&
       (route.Number==100||route.Number==101||route.Number==442||route.Number==352&&!route.StoryBridge);
 }
 internal static bool Correct(Route route,State s){
    if(!Needed(route))return true;
    if(s==null||s.Player==null||s.Player.V!=route.V||s.Ground==null)return false;
    var t=s.Ground;
    if(route.Number==100)return s.MapId==302&&t.At(139,12,21,0);
    if(route.Number==101)return route.V==2?s.MapId==292&&t.At(97,29,51,0):s.MapId==314&&t.At(174,13,51,0);
    if(route.Number==442)return s.MapId==304&&t.At(155,1,23,1);
    if(route.Place=="釜炎镇")return s.MapId==176&&t.At(9,83,133,0);
    if(route.Place=="绿岭市")return s.MapId==196&&t.At(337,12,22,0);
    if(route.Place.EndsWith("栏杆"))return s.MapId==240&&t.At(46,97,116,3);
    if(route.Place.EndsWith("楼梯"))return s.MapId==242&&t.At(48,118,114,2);
    if(route.Place.EndsWith("迷宫"))return s.MapId==242&&t.At(48,125,177,0);
    return false;
 }
 internal static string Reason(Route r){
    if(r.Number==442)return "请在海紫堇舱室左上角打开队伍再返回地图。略过省略号，停在花岩怪的叫声，先别确认。";
    if(r.Number==352)return "请选择与当前位置一致的变隐龙站位。使用得文侦测镜，等它现身并显示袭击台词和红箭头，先别确认。";
    return "请站在图中那颗道具球正下方，面朝上，先别拾取。已停止输入。";
 }
}
partial class Hunt {
 // The stone is already visible on the preceding ellipsis page. Only
 // accept the *next* localized cry, with no red continuation arrow.
 internal static bool SpiritombCry(Func<int,int,Color> live,Bitmap sample,int language){
    if(live==null||sample==null||language!=1&&language!=2)return false;
    int ink=0,width=language==1?78:54;
    for(int y=24;y<=40;y++)for(int x=20;x<20+width;x++){
       var c=live(x,y);
       if(c.R+c.G+c.B<320)ink++;
    }
    return ink>=65&&Diff(live,sample,new Rectangle(18,22,width,20))<9&&
       Diff(live,sample,new Rectangle(19,43,206,17))<10&&
       Diff(live,sample,new Rectangle(149,129,26,25))<21&&!Red(live,382,57);
 }
 internal static bool KecleonLine(Func<int,int,Color> live,Bitmap sample){
    if(live==null||sample==null||Diff(live,sample,new Rectangle(21,182,201,18))>=12||
       Diff(live,sample,new Rectangle(20,201,247,19))>=12)return false;
    int red=0;
    for(int y=205;y<=223;y++)for(int x=378;x<=391;x++){
       var c=live(x,y);
       if(c.R>150&&c.G<85&&c.B<90)red++;
    }
    return red>=15;
 }
}
