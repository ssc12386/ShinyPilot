using System;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

sealed partial class Hunt {
 // A search must not save or reset the game. Only a confirmed row may
 // build a working cartridge from the checkpoint that supplied its table.
 internal bool WorkingField5 {get{
#if GEN345
  if(p==null||!p.Live||!p.Fast||p.NewGame||Field==null||Route==null||!Model||
     Field.LiveMap<=0||Field.RippleDirection!=null||Field.Count<0||Field.Count>6||
     Field.Count==0&&!Route.Starter||
     (Script!=Route.InputFor(p.Code)&&!(Route.Scent&&Script=="scent"))||BoxMode&&!CanBootBox5||(RoamList||InStorm)&&!StormClock5||Route.Deep||
     Route.Locked||Route.Guaranteed||Route.Ordinary||Route.Fixed||!SupportsAutoClock)return false;
  if(!(WildList&&(NormalSteps||Route.Scent||Route.Rod)||StaticClock5||StormClock5))return false;
  return !p.FreshForSearch||Field.LiveMap!=Field.Map||Field.LiveX!=Field.X||Field.LiveY!=Field.Y;
#else
  return false;
#endif
 }}
#if GEN345
 string StartCurrent5(ClockChoice plan,Func<bool> cancel,int limit){
  string key=plan.Seed.ToString("X16");
  string args=plan.Start.ToString("yyyyMMddHHmmss",CultureInfo.InvariantCulture)+" "+key+" "+plan.Buttons.ToString(CultureInfo.InvariantCulture)+WalkEntryHint5(plan,limit);
  if(!WorkingField5){
   Pilot.Require(p.FreshForSearch&&Field.LiveMap==Field.Map&&Field.LiveX==Field.X&&Field.LiveY==Field.Y,
     "当前进度已改变，已保留现场。请在站好位置后重新读取。");
   return p.Call("TIME5 "+args);
  }
  ClockCheck(cancel);
  var party=Field.Count==0?new Mon[0]:NurseryParty();
  Pilot.Require(party.Length==Field.Count,"队伍已经变化，请重新读取。");
  Report("正在保存当前站位到工作副本");
  var cart=p.SaveForClock5();
  ClockCheck(cancel);
  Pilot.Require(cart!=null&&cart.Length==524288&&cart[0x18e04]==party.Length&&
      BitConverter.ToUInt16(cart,0x19580)==Field.LiveMap&&BitConverter.ToUInt16(cart,0x19586)==Field.LiveX&&
      BitConverter.ToUInt16(cart,0x1958e)==Field.LiveY,"保存的副本站位或队伍数量不符，已取消调时。");
  Report("正在从当前站位核对启动时间 · "+plan.Start.ToString("HH:mm:ss"));
  string loaded=p.WithNurseryBoot(cart,()=>p.Call("NURSERY BOOT "+args),()=>ClockCheck(cancel));
  ClockCheck(cancel);
  var current=Field.Count==0?new Mon[0]:NurseryParty();
  Pilot.Require(current.Length==party.Length&&current.Select((m,i)=>SameEgg(party[i],m,false)&&
       m.Level==party[i].Level&&m.Item==party[i].Item&&m.Language==party[i].Language&&
       m.SweetScent==party[i].SweetScent&&m.HasChatter==party[i].HasChatter).All(v=>v),
       "副本重新进图后队伍已变化，已恢复读取点。");
  return loaded;
 }
#endif
}
#if GEN345
partial class Window {
 bool ConfirmField5(){
  return MessageBox.Show(this,"会先在工作副本中保存当前位置，再按选中的目标调整模拟器时钟。"+
    "\n原存档和电脑时间保持不变。取消后保留当前列表。",
    "按当前站位反查",MessageBoxButtons.OKCancel,MessageBoxIcon.Information,
    MessageBoxDefaultButton.Button2)==DialogResult.OK;
 }
}
#endif

#if GEN345
partial class Pilot {
 // Only remember the current preview and the last verified in-game save.
 // Do not retain the session, the raw save, any path or any emulator state.
 sealed class ManualClock5 {
  internal uint Owner;
  internal int Map,X,Y,Counter=-1;
  internal string Code,Rom;
  internal byte[] Stamp;
  internal readonly System.Collections.Generic.Dictionary<DateTime,Hunt.ClockChoice> Rows=
      new System.Collections.Generic.Dictionary<DateTime,Hunt.ClockChoice>();
 }
 internal Hunt.ClockChoice ReplayedClock5;
 ManualClock5 previewClock5;
 static volatile ManualClock5 savedClock5;
 internal void RememberPreview5(Hunt.NearPage page){
  previewClock5=null;
  var f=page.Anchor;
  if(!Fast||NewGame||f==null||page.Choices.Count==0||string.IsNullOrEmpty(RomHash))return;
  var table=new ManualClock5{Owner=f.ID,Map=f.LiveMap,X=f.LiveX,Y=f.LiveY,Code=Code,Rom=RomHash};
  foreach(var row in page.Rows){
   Hunt.ClockChoice plan;
   if(!row.WildPlan||!page.Choices.TryGetValue(row,out plan)||plan.Preview!=row)continue;
   // A manual clock is not sufficient to select between different rows
   // scheduled at the same second. Never guess which row the user meant.
   table.Rows[plan.Start]=table.Rows.ContainsKey(plan.Start)?null:plan;
  }
  if(table.Rows.Count==0)return;
  // FastDS also flushes an in-game save into its working battery. A
  // second read during Restart would see the *new* counter twice.
  try{
   byte[] before=File.ReadAllBytes(PathIn(@"Battery\game.dsv"));
   if(before.Length==N+122)table.Counter=SaveNumber(before);
  }catch(IOException){}catch(UnauthorizedAccessException){}
  previewClock5=table;
 }
 static byte[] ReplayStamp5(byte[] data){
  using(var sha=System.Security.Cryptography.SHA256.Create())return sha.ComputeHash(data,0,N);
 }
 internal void BindSavedClock5(byte[] data,Field field){
  var table=previewClock5;
  if(table==null||field.ID!=table.Owner||field.Map!=table.Map||field.X!=table.X||field.Y!=table.Y)return;
  table.Stamp=ReplayStamp5(data);
  savedClock5=table;previewClock5=null;
 }
 void BindRestart5(byte[] data){
  // The tool's Restart option is also valid after saving from the game
  // menu. Only bind a new, stable battery from this very session.
  var table=previewClock5;
  if(!Fast||NewGame||table==null||data.Length!=N||BitConverter.ToUInt32(data,0x19414)!=table.Owner||
     BitConverter.ToUInt16(data,0x19580)!=table.Map||BitConverter.ToUInt16(data,0x19586)!=table.X||
     BitConverter.ToUInt16(data,0x1958e)!=table.Y)return;
  if(table.Counter<0||table.Counter==SaveNumber(data))return;
  System.Threading.Thread.Sleep(220);
  Require(data.SequenceEqual(CheckedCartridge5()),"存档仍在写入，请等待保存完成后再重新启动。");
  table.Stamp=ReplayStamp5(data);
  savedClock5=table;previewClock5=null;
 }
 string ResumeClock5(){
  var table=savedClock5;
  Hunt.ClockChoice row;
  if(!Fast||NewGame||!RtcStart.HasValue||table==null||Code!=table.Code||RomHash!=table.Rom||
     !table.Rows.TryGetValue(RtcStart.Value,out row)||row==null)return null;
  var data=File.ReadAllBytes(PathIn(@"Battery\game.dsv"));
  if(data.Length!=N+122||!ReplayStamp5(data).SequenceEqual(table.Stamp))return null;
  var expected=row.Seed.ToString("X16")+" ";
  var result=CallCore("TIME5 REPLAY "+RtcStart.Value.ToString("yyyyMMddHHmmss",CultureInfo.InvariantCulture)+" "+
    expected+row.Buttons.ToString(CultureInfo.InvariantCulture));
  Require(result.StartsWith(expected,StringComparison.Ordinal),"重新载入后未能核对原启动种子，请检查调时设置。");
  ReplayedClock5=row;
  return result.Substring(17);
 }
}
#endif
