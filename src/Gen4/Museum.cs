using System;
using System.Threading;
using System.Linq;
using System.IO;
partial class Pilot {
 int[] MuseumState(){return Call("MUSEUM").Split(' ').Select(int.Parse).ToArray();}
 void MuseumWalk(int x,int z,int team,CancellationToken token){
  var now=Walk("none",0,20,token);
  for(int step=0;step<18;step++){
   int dx=x-int.Parse(now[1]),dz=z-int.Parse(now[2]);
   Require(now[0]==(Game.Johto?"471":"59")&&int.Parse(now[3])==team&&Math.Abs(dx)+Math.Abs(dz)<=12,"博物馆路线或队伍与预期不符。");
   if(dx==0&&dz==0)return;
   int distance=Math.Abs(dx!=0?dx:dz);
   int press=Game.Johto?8+16*Math.Min(5,distance-1):8;
   now=Walk(dx!=0?(dx>0?"right":"left"):(dz>0?"down":"up"),press,24,token);
  }
  throw new InvalidDataException("博物馆内有障碍，请重新站位。");
 }
 bool FossilMenu(int[] options,CancellationToken token){
  string list=Call("FOSSIL_LIST");
  if(!list.StartsWith(string.Join(" ",options),StringComparison.Ordinal))return false;
  token.WaitHandle.WaitOne(205);token.ThrowIfCancellationRequested();
  Call("SCREEN");
  using(var picture=Evidence.ReadScreen(PathIn("screen.gd"),false)){
   var edge=picture.GetPixel(4,214);
   var panel=picture.GetPixel(12,215);
   return edge.R>170&&edge.G<115&&panel.R>210&&panel.G>210;
  }
 }
 void JohtoMuseum(int[] before,int species,CancellationToken token,Action<string> report){
  if(before[0]!=471)return;
  Require(before[3]<6,"请先留一个队伍空位。");
  Require(before[1]==26&&before[2]==8,"请在深灰科学博物馆走到研究员正上方，面朝下。");
  int pending=before[4];
  if(pending!=0){
   Require(species==0||pending==species,"待领取的化石与所选目标不符。");
   if(before[6]==0)return;
   species=pending;
  }
  int[] pokemon={345,347,138,140,142,410,408};
  int[] options=new[]{103,101,102,99,100,104,105}.Where(v=>before.Skip(7).Contains(v)).ToArray();
  int index=Array.FindIndex(options,v=>pokemon[v-99]==species);
  Require(species!=0,"请先从定点列表选择要复原的化石。");
  Require(pending!=0||index>=0,"背包中没有所选种类对应的化石。");
  Call("MUSEUM_BEFORE");
  try{
   if(pending==0){
    report("正在交付化石 · "+Dex.Name(species));
    Walk("down",3,24,token);
    bool menu=false;
    for(int i=0;i<16;i++){
     Walk("A",4,81,token);
     var state=MuseumState();
     Require(state[4]==0||state[4]==species,"化石种类与所选不一致。");
     if(state[6]!=0)break;
     if(options.Length>1&&!menu&&state[4]==0&&FossilMenu(options,token)){
      Walk("none",0,45,token);
      for(int k=0;k<index/2;k++)Walk("down",6,27,token);
      if(index%2!=0)Walk("right",6,27,token);
      menu=true;
     }
    }
    var given=MuseumState();
    Require((options.Length==1||menu)&&given[4]==species&&given[6]!=0,"未确认交付所选化石。");
    for(int i=0;i<7;i++)Walk("B",4,41,token);
   }
   report("正在离开深灰科学博物馆");
   // Stay above the counter, then follow the open aisles between exhibits.
   int[,] path={{26,7},{21,7},{21,10},{16,10},{16,13},{10,13},{10,18}};
   for(int k=0;k<path.GetLength(0);k++)MuseumWalk(path[k,0],path[k,1],before[3],token);
   for(int i=0;i<4&&MuseumState()[0]==471;i++)Walk("down",13,60,token);
   Walk("none",0,90,token);Walk("none",0,90,token);
   var outside=MuseumState();
   Require(outside[0]==51&&outside[1]==1048&&outside[2]==79&&outside[3]==before[3],"未能确认到达深灰科学博物馆门口。");
   report("正在返回研究员处核对化石");
   for(int i=0;i<4&&MuseumState()[0]==51;i++)Walk("up",12,62,token);
   Walk("none",0,90,token);Walk("none",0,90,token);
   for(int k=path.GetLength(0)-2;k>=0;k--)MuseumWalk(path[k,0],path[k,1],before[3],token);
   MuseumWalk(26,8,before[3],token);Walk("down",3,25,token);
   var ready=MuseumState();
   Require(ready[0]==471&&ready[1]==26&&ready[2]==8&&ready[4]==species&&ready[6]==0,"未能确认复原状态。");
  }catch(OperationCanceledException){throw;}
  catch(Exception ex){Call("MUSEUM_UNDO");throw new InvalidDataException(ex.Message+" 已回到操作前的研究员旁。");}
 }
 internal void Museum(int species,CancellationToken token,Action<string> report){
  var before=MuseumState();
  if(Game.Johto){JohtoMuseum(before,species,token,report);return;}
  if(before[0]!=59)return;
  Require(before[3]<6,"请先留一个队伍空位。");
  Require(before[1]==6&&before[2]==5,"请到黑金炭坑博物馆柜台，站在研究员正下方。");
  Require(before[5]!=0,"请先在百代市取得探险套装。");
  int pending=before[4];
  if(pending!=0){
   Require(species==0||pending==species,"正在复原的是"+Dex.Name(pending)+"，与所选目标不同。");
   if(before[6]==0)return;
  }else{
   Require(species!=0,"还没有待领的化石，请先从定点列表选择要复原的宝可梦。");
  }
  int[] pokemon={345,347,138,140,142,410,408};
  var options=new[]{103,101,102,99,100,104,105}.Where(v=>before.Skip(7).Contains(v)).ToArray();
  int index=Array.FindIndex(options,v=>pokemon[v-99]==species);
  Require(pending!=0||index>=0,"背包中没有所选种类对应的化石。");
  Call("MUSEUM_BEFORE");
  try{
   if(pending==0){
    report("正在向研究员交付化石");
    Walk("up",3,18,token);
    bool menu=false;
    for(int i=0;i<15;i++){
     Walk("A",4,54,token);
     if(options.Length>1&&!menu){
      Walk("none",0,60,token);token.WaitHandle.WaitOne(265);
      Call("SCREEN");byte[] gd=File.ReadAllBytes(PathIn("screen.gd"));
#if CHECK_MUSEUM
      Console.WriteLine("pixel "+gd[12+(9+46*256)*4]+" "+gd[12+(12+51*256)*4]+" "+gd[12+(12+19*256)*4]);
#endif
      if(gd.Length==11+256*384*4&&gd[12+(9+46*256)*4]>247&&gd[12+(12+51*256)*4]>247&&gd[12+(12+19*256)*4]>247){
       Walk("none",0,50,token);
       for(int k=0;k<index;k++)Walk("down",6,32,token);
#if CHECK_MUSEUM
       Console.WriteLine("menu "+index+" "+i);token.WaitHandle.WaitOne(220);Call("SCREEN");Evidence.ImageFile(PathIn("screen.gd"),Path.Combine(Root,"menu.png"));
#endif
       menu=true;
      }
     }
     var state=MuseumState();
#if CHECK_MUSEUM
     Console.WriteLine("Museum "+string.Join(" ",state));Call("SCREEN");Evidence.ImageFile(PathIn("screen.gd"),Path.Combine(Root,"m"+i+".png"));
#endif
     if(state[4]!=0)break;
    }
    Require((options.Length==1||menu)&&MuseumState()[4]==species,"未确认所选化石已交付。");
    for(int i=0;i<11;i++)Walk("B",4,31,token);
   }
   report("正在离开博物馆");
   MuseumWalk(5,12,before[3],token);
   for(int i=0;i<5&&MuseumState()[0]==59;i++)Walk("down",12,62,token);
   Walk("none",0,90,token);
   var outside=MuseumState();
   Require(outside[0]==45&&outside[1]==305&&outside[2]>=747&&outside[2]<=750,"没有确认到达博物馆门口。");
   report("正在返回柜台核对化石");
   for(int i=0;i<5&&MuseumState()[0]==45;i++)Walk("up",10,62,token);
   Walk("none",0,90,token);
   MuseumWalk(5,5,before[3],token);MuseumWalk(6,5,before[3],token);Walk("up",3,25,token);
   var ready=MuseumState();
   Require(ready[4]==(pending==0?species:pending)&&ready[6]==0,"未能确认复原状态。");
  }catch(OperationCanceledException){throw;}
  catch(Exception ex){Call("MUSEUM_UNDO");throw new InvalidDataException(ex.Message+" 已回到操作前的柜台。");}
 }
}
