using System;

partial class Hunt {
 // A green lid on its own is ambiguous: the Lost Hotel has several cans
 // and the Village has green terrain. Bind the selected route to the exact
 // square that was walked. The trial still has to prove species AND level.
 internal static bool Bin44Point(Route route,int zone,int map,byte[] data,int off){
    if(route==null||!route.Bin||data==null||off<0||off>data.Length-84372)return false;
    int x,y,face;
    if(route.Place=="荒废酒店"&&zone==349&&map==142){
       if(route.Number==479&&route.Level=="38"){x=29;y=23;face=0;}
       else if((route.Number==568&&route.Level=="35")||
         (route.Number==569&&(route.Level=="36"||route.Level=="37"||route.Level=="38"))){
          x=21;y=38;face=2;
       }else return false;
    }else if(route.Place=="宝可梦村"&&zone==318&&map==98){
       if(route.Number!=569&&route.Number!=354)return false;
       if(route.Level!="46"&&route.Level!="47"&&route.Level!="48"&&route.Level!="49"&&route.Level!="50")return false;
       x=route.Number==569?37:44;y=route.Number==569?60:58;face=0;
    }else return false;
    // Both player records must identify the same zone, direction and
    // settled world coordinates. In transit, stale or contradictory = stop.
    for(int k=0;k<2;k++){
       int p=off+(k==0?84132:84360);
       if(BitConverter.ToUInt16(data,p-(k==0?14:16))!=zone||
          BitConverter.ToUInt16(data,p-(k==0?10:14))!=face||
          BitConverter.ToSingle(data,p)!=x*18+9||BitConverter.ToSingle(data,p+8)!=y*18+9)return false;
    }
    return true;
 }
 internal static bool Bin44AtStop(VideoFrame frame,Route route,State state,byte[] point){
    if(point==null||state==null||route==null||state.Player==null||state.Player.V!=route.V||
       !BinAt(frame,state.MapId,route))return false;
    var data=State.Unpack(point,true);
    int off=State.RngOffset(data);
    return Bin44Point(route,state.Zone,state.MapId,data,off)&&ScentMap.KalosZone(data,off)==state.Zone;
 }
 internal static string Bin44StopReason(Route route){
    string where=route.Number==479?"周二，到荒废酒店北侧的桶下方，面朝上":
       route.Number==354?"周四，到宝可梦村大轮胎左下方的桶前，面朝上":
       route.Place=="荒废酒店"?"到荒废酒店西侧的桶右边，面朝左":"到宝可梦村南侧紧挨灌木的中间那个桶下方，面朝上";
    return "未确认桶前站位。下屏切到黄色的 PSS 好友列表。"+where+"。等桶摇动，松开方向键后再读取，先别调查。";
 }

 // Occupancy profiles measured on actual localized XY screens. Counts
 // cover each half-line's 12-pixel bands and all 36 horizontal scanlines.
 // Ignore the blinking arrow. Mismatches keep the full observation time.
 static readonly byte[][] bin44Columns={
    new byte[]{15,12,9,20,31,10,30,20,7,16,25,25,23,22,27,25,17,17,13,13,11,17,19,21,7},
    new byte[]{10,11,25,16,18,25,23,32,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,22,26,27,25,17,7,3,15,23,25,27,9,24,14,11,17,23,10},
    new byte[]{12,13,11,10,19,15,6,18,2},
    new byte[]{3,28,25,11,26,9,29,0,24,18,32,9}
 };
 static readonly byte[][] bin44Rows={
    new byte[]{0,0,6,9,7,6,68,50,42,51,46,34,47,73,4,4,5},
    new byte[]{0,1,4,11,10,21,16,13,15,13,10,8,11,14,13,0,0,0,0,0,2,6,33,49,21,24,24,18,15,19,22,23,38,31},
    new byte[]{0,0,2,2,2,12,24,5,7,10,7,6,13,16},
    new byte[]{0,5,16,32,18,12,12,19,12,10,11,11,23,31,2}
 };
 static bool Bin44Profile(int[] observed,byte[] sample,int tolerance){
    int total=0,error=0;
    for(int i=0;i<observed.Length;i++){
       int n=i<sample.Length?sample[i]:0;
       total+=n;error+=Math.Abs(observed[i]-n);
    }
    return error*100<=tolerance*total;
 }
 // 0 = no safe shortcut, 1 = black shadow message, 2 = ordinary bin text.
 // Only use after checking the starting position and sending one inspection.
 internal static int Bin44Caption(VideoFrame frame,int language){
    if(frame==null||language!=1&&language!=2||frame.Width!=400&&frame.Width!=800||
       frame.Height*5!=frame.Width*6||FightMenu(frame))return 0;
    var gold=Pixel(frame,220,300);var baseGold=Pixel(frame,220,410);var strip=Pixel(frame,80,253);
    if(Math.Abs(gold.R-175)>17||Math.Abs(gold.G-154)>17||Math.Abs(gold.B-69)>17||
       Math.Abs(baseGold.R-175)>17||Math.Abs(baseGold.G-148)>17||Math.Abs(baseGold.B-58)>17||
       strip.R>26||strip.G>44||strip.B<36||strip.B>78)return 0;
    var region=Pixel(frame,290,215);
    bool white=region.R>224&&region.G>224&&region.B>224;
    if(!white&&(region.R>75||region.G>75||region.B>75))return 0;
    int which=(white?0:2)+(language==1?1:0),tolerance=frame.Width==400?6:12;
    var cols=new int[52];var rows=new int[36];
    for(int y=0;y<36;y++)for(int x=0;x<312;x+=2){
       var p=Pixel(frame,36+x,184+y);
       if(white?p.R<128&&p.G<128&&p.B<128:p.R>145&&p.G>145&&p.B>145){
          cols[(y<18?0:26)+x/12]++;rows[y]++;
       }
    }
    return Bin44Profile(cols,bin44Columns[which],tolerance)&&Bin44Profile(rows,bin44Rows[which],tolerance)?(white?1:2):0;
 }
 int bin44Seen;
 internal void Bin44Wait(int checks){
    bin44Seen=0;
    int previous=0;
    for(int i=0;i<checks&&!FightMenu(game.Frame);i++){
       Run(90);
       if(i<1||Start==null||Start.Player==null)continue;
       int current=Bin44Caption(game.Frame,Start.Player.Language);
       if(current!=0&&current==previous){bin44Seen=current;return;}
       previous=current;
    }
 }
 internal string Bin44NoBattle(){
    // TrialOutcome still reads the actual opponent and protects shiny
    // encounters after the shortened wait. Never send another input here.
    if(bin44Seen!=0&&Start!=null&&Start.Player!=null&&bin44Seen==Bin44Caption(game.Frame,Start.Player.Language)){
       if(bin44Seen==1)return "调查后未确认战斗。画面提示黑影已跳出，已保留对话。请手动查看后续提示。";
       if(bin44Seen==2)return "调查后未确认战斗。画面只显示垃圾桶说明。已保留对话，请等桶晃动后再读取。";
    }
    return "调查后未确认战斗。可能是空桶或道具，已保留现场。";
 }
}
