using System;
using System.Linq;
using System.Collections.Generic;

partial class Route {
 public string GiftRegion{get{return !BirchGift?"":Number<=158?"Johto":Number>=495?"Unova":"Sinnoh";}}
 public string GiftRegionZh{get{return GiftRegion=="Johto"?"城都":GiftRegion=="Unova"?"合众":"神奥";}}
}
partial class Hunt {
 // Keep the language variants separate. Each mask is sampled from the
 // text area of an original capture followed by a verified receipt.
 sealed class BirchLine {
    public string Region;
    public int Lang,Stage,Last,Count;
    public byte[] Ink;
    public BirchLine(string text){
       var a=text.Split('\t');
       Region=a[0];Lang=a[1]=="en"?2:1;
       Stage=int.Parse(a[2]);Last=int.Parse(a[3]);Ink=Convert.FromBase64String(a[4]);
       if(Ink.Length!=1710||Stage<1||Stage>Last||Last>7)throw new FormatException("博士对话资料不完整。");
       Count=Ink.Sum(x=>(int)Bits[x]);
    }
    static readonly byte[] Bits=Enumerable.Range(0,256).Select(x=>(byte)Convert.ToString(x,2).Count(c=>c=='1')).ToArray();
    public bool Matches(byte[] mask){
       int distance=0;
       for(int i=0;i<mask.Length;i++){
          distance+=Bits[mask[i]^Ink[i]];
          if(distance*100>Count*18)return false;
       }
       return Count>=140;
    }
 }
 static readonly Lazy<BirchLine[]> BirchMessages=new Lazy<BirchLine[]>(()=>DB.Lines("birch-lines.tsv").Select(x=>new BirchLine(x)).ToArray());
 static BirchLine BirchMessage(VideoFrame frame,Route route,int map,int lang,int stage=0){
    if(frame==null||route==null||!route.BirchGift||map!=204||(lang!=1&&lang!=2))return null;
    if(!Red((x,y)=>Pixel(frame,x,y),379,50))return null;
    var white=Pixel(frame,14,34);
    if(white.R<210||white.G<210||white.B<210)return null;
    var pane=Pixel(frame,176,330);
    if(pane.R<90||pane.R>180||pane.G<52||pane.G>130||pane.B>90)return null;
    var ink=new byte[1710];int n=0;
    for(int y=22;y<60;y++)for(int x=17;x<377;x++,n++){
       var c=Pixel(frame,x,y);
       if(c.R+c.G+c.B<465)ink[n>>3]|=(byte)(1<<(n&7));
    }
    BirchLine found=null;
    foreach(var l in BirchMessages.Value){
       if(l.Lang!=lang||l.Region!=route.GiftRegion||stage!=0&&stage!=l.Stage||!l.Matches(ink))continue;
       if(found!=null&&(found.Stage!=l.Stage||found.Last!=l.Last))return null;
       found=l;
    }
    return found;
 }
 internal static bool BirchFinal(VideoFrame picture,Route route,int map,int lang){
    var line=BirchMessage(picture,route,map,lang);
    return line!=null&&line.Stage==line.Last;
 }
 void PrepareBirch(){
    if(Start.MapId!=204)throw new Exception("请到 101 号道路，在博士的包里选好"+DB.Name(trial.Number)+"，停在「是」。");
    if(Start.Opponents.Any(m=>m!=null&&m.Shiny))throw new Exception("读到闪光对手记录，已暂停，请先核对现场。");
    int lang=Start.Player.Language;
    var line=BirchMessage(game.Frame,trial,204,lang);
    if(line==null&&!BirchReady(game.Frame,trial,204,lang))
       throw new Exception("请在博士的包里选"+DB.Name(trial.Number)+"，停在「是」。如果已显示领取或取昵称，请保留现场。");
    // Do not send a second confirmation until the next exact line is
    // visible. Unknown text, a menu or a result can never skip a stage.
    while(line==null||line.Stage<line.Last){
       int next=line==null?1:line.Stage+1;
       tell("核对"+trial.GiftRegionZh+"赠送第 "+next+" 段对话，停在生成前…");
       Check();Run(8,256);
       BirchLine seen=null;
       for(int ticks=0;ticks<(next==1?2100:720);ticks+=24){
          Run(24);
          seen=BirchMessage(game.Frame,trial,204,lang,next);
          if(seen!=null)break;
       }
       if(seen==null)throw new Exception("未认出博士的下一句对话，已停止输入。请核对版本、地区和停手画面。");
       line=seen;
    }
    var point=game.Snapshot();var now=State.Decode(point);
    if(now.Player.Id!=Start.Player.Id||now.Player.V!=Version||now.Player.OT!=Start.Player.OT||now.Player.Language!=lang||
       now.MapId!=204||!SameSlots(now.Party,Start.Party)||!SameSlots(now.Opponents,Start.Opponents)||
       !BirchFinal(game.Frame,trial,now.MapId,lang))
       throw new Exception("博士对话中队伍或现场发生变化，已停止，未再次确认。");
    // Selecting and waiting are both based on this final line, not YES.
    Point=point;Start=now;
    tell("已核对博士最后一句，正在试领"+DB.Name(trial.Number)+"…");
 }
}
