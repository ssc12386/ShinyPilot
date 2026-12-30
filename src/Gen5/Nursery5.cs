using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

// Nursery controls never press a button until the live location, both
// deposits and the actual free slots have been checked.
sealed partial class Hunt {
 internal bool AutoBreed=true;
 internal bool MadeEgg;
 internal bool NoNurseryWalk;
 internal int[] NurseryMT;
 internal ulong NextNursery;
 internal bool FutureEgg;
 internal bool EggMode {get{return Route!=null&&Route.Kind=="EGG";}}
 // Group pairs, indexed by the national species number. Hex D is Ditto,
 // F is the undiscovered group. Derived from the same local Unova data
 // as the other encounter and ability checks.
 const string EggGroups=
  "001717171e1e1e121212333333333333444444555544445e5e5656555515ffff151515666655556666444477777737373333"+
  "555555552525555555552222228888888888887777779999aaaaaa55551212aaaa4544442525bbbb9999bbbbbbaa88889999"+
  "aaaa77771111888811bbbb15156677112e2ecccc999988338888883355cece12dd55555555aa292929294411ffffff2e2e2e"+
  "ffff171717555555121212555544443333333344ccccffffffff464444151515772626aa2267676755777733252555554412"+
  "bbffbb5533335533aa5656cc333333555555bbbb5555292c2c25224455552e5555aa5555ff88ffffff5566ffffff111111ff"+
  "ffff1e1e1e55555512121255555555333333333327272757575744442424bbbbbb232367675555553333aa1515158888ffaa"+
  "56568856111111888855556666383867bbbbcccc5c5c55555555555833333378784e4e555eaaaacccc2929aaaa999999992e"+
  "2e6b55bbbbbbbb17bb55ff6a6a2525252222222ccceeeeeeaaaaaaffffffffffffffffffff17171758585825252544444425"+
  "253333555555ff6711111111333333333356252567672b2b55bbbb5858bb445555ff5555aaaaffffff44bb1e1e1effff5855"+
  "553939888877ccccff171755aa1115778888463355553355aabbaabb6abbffffffffffffffffff2626ffffffff5757575555"+
  "555555555555555555555555555555555555554444445555aaaaaa5454555566888888222222888833333333333376767777"+
  "cc5555555555773a3a5e5e44abab29294949aaaa55555555888888bbbbbb2424aaaaaa55555533337777bbbb2c33337a7aaa"+
  "aaaabbbbbb8888bbbbbb1e1e1e5555aa33332b5858e1aaaa888855444444445533eeeeee3333ffffffffffffffffffffffff";
 internal static string Incompatible(Mon a,Mon b){
  if(a==null||b==null)return "培育屋还没寄放两只宝可梦。请先寄放双亲，再到屋外读取。";
  if(a.Egg||b.Egg||a.Species<1||a.Species>649||b.Species<1||b.Species>649)return "未能核对寄放的双亲，请重新读取。";
  string x=EggGroups.Substring(a.Species*2,2),y=EggGroups.Substring(b.Species*2,2);
  if(x.Contains("f")||y.Contains("f"))return "寄放的宝可梦中有未发现组，无法生蛋。";
  if(a.Species==132&&b.Species==132)return "两只百变怪不能一起生蛋。";
  if(a.Species==132||b.Species==132)return null;
  if(a.Gender>1||b.Gender>1)return "无性别宝可梦需要和百变怪一起寄放。";
  if(a.Gender==b.Gender)return "寄放的两只宝可梦性别相同，请更换双亲。";
  if(y.IndexOfAny(x.ToCharArray())<0)return "寄放的两只宝可梦没有共同的蛋群。";
  return null;
 }
 string NurseryCall(string op){
  Check();
  try{var reply=p.Call("NURSERY "+op);Check();return reply;}
  catch(IOException ex){
   Check();
   if(ex.Message.Contains("NUR_STAND"))throw new IOException("请站在 3 号道路培育屋老爷爷正下方，面朝上，关闭菜单和对话。",ex);
   if(ex.Message.Contains("NUR_ROUTE")||ex.Message.Contains("NUR_BLOCKED"))
    throw new IOException("培育屋外的路走不通。请先关闭菜单和对话，步行站在老爷爷正下方。",ex);
   if(ex.Message.Contains("NUR_CLAIM"))throw new IOException("未能核实领蛋对话是否结束，已暂停。",ex);
   if(ex.Message.Contains("NUR_PARENTS"))throw new IOException("请核对寄放的双亲并给队伍留出空位。",ex);
   throw;
  }
 }
 Mon[] NurseryParty(){
  string data=NurseryCall("TEAM");
  Pilot.Require(data!="-"&&data.Length>0,"队伍正在变化，请在地图上站稳后重新读取。");
  return data.Split(' ').Select(Mon.Parse).ToArray();
 }
 internal static bool SameEgg(Mon goal,Mon now,bool allowHatch,uint? hatcher=null){
  // A traded egg takes the hatching trainer's ID. Only accept this change
  // while the egg flag actually switches off, never at pickup or a save.
  if(goal==null||now==null||goal.Pid!=now.Pid)return false;
  if(goal.Owner!=now.Owner&&!(allowHatch&&goal.Egg&&!now.Egg&&hatcher.HasValue&&now.Owner==hatcher.Value))return false;
  return goal.Species==now.Species&&
   goal.Form==now.Form&&goal.Gender==now.Gender&&goal.Nature==now.Nature&&goal.Hidden==now.Hidden&&
   goal.Ability==now.Ability&&goal.IV.SequenceEqual(now.IV)&&(goal.Egg==now.Egg||allowHatch&&goal.Egg&&!now.Egg);
 }
 static bool SameParents(Field a,Field b){
  return SameEgg(a.Mother,b.Mother,false)&&SameEgg(a.Father,b.Father,false)&&
   a.Mother.Item==b.Mother.Item&&a.Father.Item==b.Father.Item&&
   a.Mother.Language==b.Mother.Language&&a.Father.Language==b.Father.Language;
 }
 static bool SameNursery(Field first,Field next){
  return first.ID==next.ID&&first.Ver==next.Ver&&first.Lang==next.Lang&&first.Count==next.Count&&
   next.Charm==first.Charm&&next.LiveMap==321&&next.Ready&&SameParents(first,next)&&
   (first.Ver<22||first.EggSeed==next.EggSeed);
 }
 void PrepareEgg(string captured){
  var before=Field;
  string issue=Incompatible(Field.Mother,Field.Father);
  if(issue!=null)throw new NoAdvanceException(issue);
  if(Field.Count>=6)throw new NoAdvanceException("队伍已满，领蛋至少需要一个空位。");
  if(Field.Count<1||Field.LiveMap!=321||NurseryCall("HERE")!="OK")
   throw new NoAdvanceException("请站在 3 号道路培育屋老爷爷正下方，面朝上，关闭菜单和对话。");
  if(!Field.Ready){
   if(NoNurseryWalk||!AutoBreed)throw new NoAdvanceException("还没有待领蛋。勾选「自动生蛋」即可从这里开始。");
   int steps=0;
   p.Call("BACK");
   while(true){
    Report(steps==0?"正在培育屋外等蛋":"正在等蛋，已走 "+steps.ToString("N0")+" 步");
    var s=NurseryCall("MAKE 320").Split(' ');
    int n=int.Parse(s[0]);steps+=n;
    if(s[1]=="1")break;
    Pilot.Require(n>0,"原地没有移动，请关闭菜单并重新读取。");
   }
   Check();
   captured=p.Call("SNAP");Field=new Field(captured);
   Pilot.Require(SameNursery(before,Field),"生蛋后队伍或双亲发生变化，请重新读取。");
   MadeEgg=true;
   Report("已有待领蛋，正在核对双亲和遗传");
  }
  string mt=captured.Split(' ')[8];
  NurseryMT=Field.Ver>=22?null:Breeding.InitialIV(mt,Field.Index);
  NextNursery=Field.Ver>=22?Breeding.NextEgg(mt,Field.Index):0;
 }
 void LearnEgg(){
  var learned=new Breeding();
  if(!learned.Learn(Field,Sample.P,NurseryMT)){
   throw new NoAdvanceException("试领到的蛋与双亲、遗传或个体值不一致。已回到领蛋前，请重新读取。");
  }
  breed=learned;Cal=learned.Delay;Sample.Offset=Cal;
  Sample.Note+="\r\n"+learned.Evidence;Model=true;
  Still=BirdSlot==0&&NurseryCall("IDLE")=="STILL";
#if GEN345
  if(SupportsAutoClock)nearRtc=p.Call("RTC");
#endif
 }
 Target EggAt(ulong seed,int advance,int[] source,Filter f){
  var m=breed.Predict(Sample.P,Field.ID,Gen5.Jump(seed,Cal),source,f!=null&&f.Flash!=0);
  if(m==null)return null;
  var row=new Target{P=m,Id=Field.ID,Start=seed,Advance=advance,Offset=Cal,Script=Script,Kind="EGG",Note=Sample.Note};
  return f==null||f.Allow(row)?row:null;
 }
 internal bool EggPossible(Filter f){
  if(f==null||Sample==null||Sample.P==null)return false;
  if(!f.PossibleSpread())return false;
  if(!breed.Sequel)return true;
  var m=Sample.P;
  int a=Gen5.Gender(m.Species,0),b=Gen5.Gender(m.Species,255);
  return (f.Species==null||f.Species.Contains(m.Species))&&(f.Form<0||f.Form==m.Form)&&
   (f.Gender<0||f.Gender==a||f.Gender==b)&&(f.Natures.Count==0||f.Natures.Contains(m.Nature))&&
   (f.Ability<0||(f.Ability<3?f.Ability==m.Slot:f.Ability==m.Ability+2))&&f.AcceptIV(m.IV);
 }
 internal bool EggClockAvailable{
  get{return p!=null&&p.Fast&&TimeModel5.Supports(p.Code)&&!p.NewGame&&breed!=null&&Model&&
   Field!=null&&Field.Ready&&Field.LiveMap==321&&Sample!=null&&Sample.P!=null&&Script==Route.InputFor(p.Code);}
 }
}
