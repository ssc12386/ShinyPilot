using System;
using System.Linq;
using System.Drawing;

// Continuous fishing runs forward only. Never feed a sampled frame back into
// this path. Every decision below belongs to one cast on the original bank.
partial class Hunt {
 internal sealed class Chain28 {
    internal int Hooked,Escaped;
    internal int LastBonus=-1;
    internal string Rod,LastVerified;
    internal Monster Kept;
    internal string Progress {
       get {return "本次核实普通 "+Hooked+" 只，已逃跑 "+Escaped+" 次";}
    }
    internal string StopText(string why){
       return why+"  ·  "+Progress+"。";
    }
 }
 // Require two independent, settled player records, the actual submap,
 // and the direction used on the walked bank. Save coordinates alone are stale.
 internal struct Bank28 {
    internal int Room,X,Y,Face;
    internal static Bank28 Read(byte[] image,int off,bool kalos){
       var unknown=new Bank28{Room=-1};
       if(image==null||off<0||off>image.Length-84620)return unknown;
       int p=off+(kalos?84132:84380);
       int room=BitConverter.ToUInt16(image,p-14),face=BitConverter.ToUInt16(image,p-10);
       float x=BitConverter.ToSingle(image,p),y=BitConverter.ToSingle(image,p+8);
       if(!(x>=9&&x<=18432&&y>=9&&y<=18432)||face>7||
          room!=BitConverter.ToUInt16(image,p+212)||face!=BitConverter.ToUInt16(image,p+214)||
          x!=BitConverter.ToSingle(image,p+228)||y!=BitConverter.ToSingle(image,p+236)||
          (x-9)%18!=0||(y-9)%18!=0)return unknown;
       return new Bank28{Room=room,Face=face,X=((int)x-9)/18,Y=((int)y-9)/18};
    }
    internal bool Same(Bank28 b){
       return Room>0&&Room==b.Room&&X==b.X&&Y==b.Y&&Face==b.Face;
    }
    static Bank28 Walked(int v,int language){
       if(v<2)return new Bank28{Room=275,Face=3,X=499,Y=v==1&&language==1?468:469};
       return new Bank28{Room=33,Face=1,X=v==3?25:language==1?27:26,Y=35};
    }
    internal bool Reviewed(int v,int language,int map,int zone){
       return v>=0&&v<=3&&(language==1||language==2)&&(v<2?map==74&&zone==275:map==222)&&
          Same(Walked(v,language));
    }
    internal string Help(int v,int language){
       Bank28 target=Walked(v,language);
       if(Room!=target.Room)return ShoreHint28(v);
       int dx=target.X-X,dy=target.Y-Y;
       if(Math.Abs(dx)+Math.Abs(dy)>6)return ShoreHint28(v);
       string adjust=dx==0&&dy==0?"站位已对齐，":("实拍点在主角"+
          (dx==0?"":(dx<0?"左":"右"))+(dy==0?"":(dy<0?"上":"下"))+"方，");
       return adjust+(v<2?"请朝右面向水面。":"请朝下面向水面。")+"确认后重新开始。";
    }
 }
 static bool Frame28(VideoFrame f){
    return f!=null&&(f.Width==400||f.Width==800)&&f.Height*5==f.Width*6;
 }
 // The generic red Fight sample can also occur on a starter screen. Here
 // require the full HP bar plus all four corners of the normal battle menu,
 // with blue on both sides of the actual Run touch target.
 internal static bool FishMenu28(VideoFrame f){
    if(!Frame28(f)||!FightMenu(f)||FiveBars(f))return false;
    int hp=0;
    for(int x=333;x<=376;x+=3){
       for(int y=17;y<=24;y++){
          var c=Pixel(f,x,y);
          if(c.G>=140&&c.G>c.R+36&&c.G>c.B+32){hp++;break;}
       }
    }
    if(hp<13)return false;
    int bag=0,party=0,l=0,r=0;
    for(int y=447;y<=475;y+=2)for(int i=0;i<17;i++){
       var a=Pixel(f,49+2*i,y);
       var b=Pixel(f,317+2*i,y);
       if(a.R>165&&a.G>100&&a.R>a.B+75&&a.G>a.B+26)bag++;
       if(b.G>115&&b.G>b.R+25&&b.G>b.B+14)party++;
       if(i>=10)continue;
       if(FishBlue28(Pixel(f,166+i,y)))l++;
       if(FishBlue28(Pixel(f,224+i,y)))r++;
    }
    if(bag<=75||party<=75||l<=46||r<=46)return false;
    // During the exit transition XY still shows the same red button and
    // all four menu colours. Its labels have already gone out of focus.
    int edges=0;
    for(int y=329;y<=352;y++){
       var a=Pixel(f,150,y);
       for(int x=151;x<=247;x++){
          var b=Pixel(f,x,y);
          if(Math.Abs(a.R-b.R)+Math.Abs(a.G-b.G)+Math.Abs(a.B-b.B)>210)edges++;
          a=b;
       }
    }
    return edges>=84;
 }
 static bool FishBlue28(Color c){
    return c.B>127&&c.B>c.R+37&&c.G>c.R+18&&c.B>c.G+8;
 }
 static bool Player28(Profile a,Profile b){
    return a!=null&&b!=null&&a.Id!=0&&a.Id==b.Id&&a.OT==b.OT&&a.Gender==b.Gender&&
           a.V==b.V&&a.Language==b.Language;
 }
 internal static bool SameBoat28(State a,State b){
    if(a==null||b==null||!Player28(a.Player,b.Player)||a.Zone!=b.Zone||a.MapId!=b.MapId||
       a.FavoriteCount!=1||b.FavoriteCount!=1||a.Rod!=b.Rod||Route.RodName(a.Rod)==""||
       a.Party[0]==null||!SameSlots(a.Party,b.Party))return false;
    int count=a.Party.TakeWhile(m=>m!=null).Count();
    return !a.Party.Skip(count).Any(m=>m!=null)&&Enumerable.Range(0,count).All(i=>
       a.Party[i].IsEgg==b.Party[i].IsEgg&&a.Party[i].Item==b.Party[i].Item&&
       a.Party[i].Ability==b.Party[i].Ability&&a.Party[i].Experience==b.Party[i].Experience);
 }
 internal static bool Stars28(State s){
    return s!=null&&(s.Foe!=null&&s.Foe.Shiny||s.Opponents.Any(m=>m!=null&&m.Shiny));
 }
 internal static bool CleanAfter28(State s,Monster last){
    if(s==null||Stars28(s)||s.Opponents.Skip(1).Any(m=>m!=null)||!SameRecord(s.Foe,s.Opponents[0]))return false;
    // Some maps retain the last opponent after leaving a battle. It must
    // be the one we watched leave. Never infer a battle from this slot.
    return s.Foe==null||SameFullFish29(last,s.Foe);
 }
 internal static bool OneFish28(State before,State now,Monster previous){
    if(!SameBoat28(before,now)||Stars28(before)||Stars28(now)||!FreshSingle(before,now))return false;
    Monster fish=now.Foe;
    if(fish==null||fish.IsEgg||fish.Owner!=before.Player.Id||fish.Species<1||fish.Species>721||
       fish.MetLevel<1||fish.MetLevel>100||fish.IV==null||fish.IV.Length!=6||
       !SameRecord(fish,now.Opponents[0])||SameRecord(fish,previous)||SameRecord(fish,before.Foe))return false;
    return before.Party.All(m=>m==null||!SameRecord(m,fish));
 }
 internal static bool RepeatFish28(Monster a,Monster b){
    return a!=null&&b!=null&&!a.Shiny&&!b.Shiny&&SameRecord(a,b)&&a.Form==b.Form&&
           a.Item==b.Item&&a.MetLevel==b.MetLevel&&a.Ability==b.Ability&&Search.Equal(a,b);
 }
 // The normal PID must be the last draw. Verify its unique position and
 // reproduce the full result, including IVs. A reset after a miss is terminal.
 internal static int Bonus28(Route route,State before,Monster fish,bool charm,int lastBonus,out int frame){
    frame=-1;
    if(route==null||route.Task!=0||route.Kind!="连锁钓鱼"||route.Locked||before==null||
       before.Player==null||route.V!=before.Player.V||fish==null||fish.Shiny||fish.IsEgg||
       before.MT==null||before.MT.Length!=624||before.Index<0||before.Index>624||
       !WildPlaces.Local(route,before.MapId,before.Rod).Contains(fish.Species))return -1;
    uint[] seq=new MT(before).Take(6500);
    frame=Array.IndexOf(seq,fish.EC);
    if(frame<0||frame>6100||Array.LastIndexOf(seq,fish.EC)!=frame)return -1;
    int bonus=FishingBonus(seq,frame,fish.PID,charm);
    if(bonus<0||lastBonus>=0&&bonus!=Math.Min(40,lastBonus+2))return -1;
    var model=TrialSpread(route,before,fish,seq,frame,charm);
    if(model==null||model.Rolls!=bonus+(charm?3:1)||!model.Matches(seq,frame,fish))return -1;
    return bonus;
 }
}
