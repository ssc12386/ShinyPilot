using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

// Only the receiving trainer changes. The unhatched egg keeps its final PID.
static class Manaphy {
 internal static int[] Sids(uint pid,int tid){
  if(tid<0||tid>65535)throw new ArgumentOutOfRangeException("tid");
  int basis=StarterTarget.PidXor(pid)^tid;
  return Enumerable.Range(basis&~7,8).ToArray();
 }
 internal static Func<StarterTarget,bool> ForEgg(uint pid){
  int value=StarterTarget.PidXor(pid);
  return row=>row.IsId&&(value^row.Tid^row.Sid)<8;
 }
 internal static string Record(uint pid,int tid){
  return "玛纳霏跨档孵闪  ·  表 ID  "+tid.ToString("D5")+
   "\r\n里 ID 任选一个  "+string.Join("  ",Sids(pid,tid).Select(v=>v.ToString("D5")))+
   "\r\n把未孵化的蛋交换到匹配的另一份第四世代存档后再孵化。";
 }
 internal sealed class Egg {
  internal readonly uint Pid;
  internal readonly string Label;
  internal Egg(StarterTarget egg,string location){Pid=egg.Pid;Label=location+"   ·   "+egg.Nature+"   ·   "+egg.Stats;}
 }
 internal static List<Egg> ReadEggs(string file){
  byte[] data=Pilot.ReadUserSave(file);
  var profile=Save4.Identify(data);
  var game=profile.Choices[0];
  var eggs=new List<Egg>();
  int count=profile.MainBlock+(game.Version==Edition.Platinum?0x9c:0x94);
  int size=data[count];
  Pilot.Require(size<=6,"队伍数量异常，请在游戏内保存后重新选择。");
  for(int i=0;i<size;i++)CheckSlot(data,count+4+i*236,"队伍第 "+(i+1)+" 位",eggs);
  // PC and party may use different valid save slots. Sinnoh starts after
  // the current box index. Johto aligns each group of 30 records to 4 KiB.
  for(int i=0;i<18;i++){
   int box=profile.StorageBlock+(game.Johto?i*0x1000:4+i*30*136);
   for(int j=0;j<30;j++)CheckSlot(data,box+j*136,"盒子 "+(i+1)+" · 第 "+(j+1)+" 格",eggs);
  }
  return eggs;
 }
 static void CheckSlot(byte[] data,int at,string location,List<Egg> eggs){
  if(BitConverter.ToUInt64(data,at)==0 && Enumerable.Range(at+8,128).All(i=>data[i]==0))return;
  StarterTarget mon;
  try{mon=Starter.ReadParty(BitConverter.ToString(data,at,136).Replace("-",""));}
  catch(InvalidDataException){return;} // A damaged record must never supply a PID.
  if(mon.ManaphyEgg)eggs.Add(new Egg(mon,location));
 }
}

partial class Window {
 ActionButton manaphyButton;
 uint? receivedManaphy,manaphyFilter;
 ShineMode? beforeRanger;
 string manualTid,manualSid,manaphySource;
 bool manualAny;
 int ExampleTid(){
  int v;
  return int.TryParse(manaphyFilter.HasValue?manualTid:tidBox.Text,out v)&&v>=0&&v<=65535?v:12345;
 }
 void UseManaphy(uint? pid){
  if(busy||page!=3||manaphyFilter==pid)return;
  if(!manaphyFilter.HasValue){
   manualTid=tidBox.Text;manualSid=sidBox.Text;manualAny=anySid.Checked;
  }
  if(pid.HasValue){
   manaphyFilter=pid;tidBox.Text="任意";sidBox.Text="自动匹配";anySid.Checked=false;
  }else RestoreManualIds();
  SetResults(null);Sync();
  Note((pid.HasValue?"已按这颗玛纳霏蛋匹配表里 ID。":"已恢复普通表里 ID 条件。")+
   (position!=null?"点「重新筛选」查看结果。":"进入独立新游戏后按提示读取。"));
 }
 void RestoreManualIds(){
  if(!manaphyFilter.HasValue)return;
  manaphyFilter=null;manaphySource=null;tidBox.Text=manualTid;sidBox.Text=manualSid;anySid.Checked=manualAny;
 }
 string PickEggSave(IWin32Window owner){
  using(var file=new OpenFileDialog{Title="选择已领取玛纳霏蛋的第四世代存档",RestoreDirectory=true,
   Filter="第四世代游戏存档 (*.sav, *.dsv)|*.sav;*.dsv"})
   return file.ShowDialog(owner)==DialogResult.OK?file.FileName:null;
 }
 void OpenManaphy(){
  if(page!=3||busy)return;
  // Read the existing imported file if available. The egg source is never
  // imported into the receiver's session or passed to the emulator.
  string path=manaphySource??p.Save;
  if(!File.Exists(path)&&!manaphyFilter.HasValue)path=PickEggSave(this);
  if(path==null&&!manaphyFilter.HasValue)return;
  using(var d=ManaphyDialog(path,null,false))d.ShowDialog(this);
 }
 Form ManaphyDialog(string path,uint? previewPid,bool received){
  bool scan=!previewPid.HasValue;
  var d=Popup("玛纳霏 · 跨档孵闪",548,352);
  var file=Caption(d,"",20,12,390,34,true);file.Name="eggSource";
  var panel=Frame(d);panel.SetBounds(20,55,508,201);
  var location=Caption(panel,"",16,8,476,34,true);location.Name="eggLocation";
  var eggs=List(panel,10);eggs.Name="eggPicker";eggs.SetBounds(15,10,478,32);
  Caption(panel,"表 ID",16,55,56,30,true);
  var tid=Entry(panel,ExampleTid().ToString("D5"));tid.Name="exampleTid";tid.SetBounds(75,56,93,28);
  tid.TextAlign=HorizontalAlignment.Center;
  var hint=Caption(panel,"",189,54,307,32);hint.Name="eggHint";
  var values=new Label[8];
  for(int i=0;i<8;i++){
   var cell=Caption(panel,"",12+i%4*121,100+i/4*43,121,40,true);
   cell.Name="sid"+i;cell.Font=new Font("Consolas",15,FontStyle.Bold);
   cell.ForeColor=Skin.Blue;cell.TextAlign=ContentAlignment.MiddleCenter;values[i]=cell;
  }
  var empty=Caption(d,"",30,65,488,176,true);empty.Name="eggError";
  empty.TextAlign=ContentAlignment.MiddleCenter;
  var tip=Caption(d,"",20,260,508,34);tip.ForeColor=Skin.Muted;
  List<Manaphy.Egg> found=null;
  uint? selected=previewPid;
  var close=Btn(d,"",d.Close);close.Text="关闭";close.SetBounds(440,302,88,36);d.CancelButton=close;
  var copy=Btn(d,"",()=>{
   if(!selected.HasValue)return;
   Clipboard.SetText(Manaphy.Record(selected.Value,int.Parse(tid.Text)));
   tip.Text="已复制表 ID 和 8 个可选的里 ID。";
  },!scan);
  copy.Name="copyIds";copy.Text="复制组合";copy.SetBounds(scan?174:314,302,116,36);
  var apply=Btn(d,"",()=>{
   if(!selected.HasValue)return;
   UseManaphy(selected);manaphySource=path;d.Close();
  },true);
  apply.Name="applyEgg";apply.Text="按蛋筛选";apply.SetBounds(300,302,130,36);
  if(scan&&manaphyFilter.HasValue){
   var off=Btn(d,"",()=>{UseManaphy(null);d.Close();});off.Text="恢复普通筛选";off.Name="clearEgg";off.SetBounds(20,302,142,36);
  }
  Action refresh=()=>{
   int t;
   bool ok=int.TryParse(tid.Text.Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out t)&&t<=65535;
   var ids=ok&&selected.HasValue?Manaphy.Sids(selected.Value,t):null;
   copy.Enabled=ids!=null;
   hint.Text=ok?"里 ID 从下方任选一个":"表 ID 请输入 0 到 65535";
   for(int i=0;i<8;i++)values[i].Text=ids==null?"—":ids[i].ToString("D5");
   tip.Text=scan?"「按蛋筛选」会匹配所有可用表里 ID，不限上方表 ID。":
    received?"请在游戏内保存，再把蛋交换到匹配的另一份存档孵化。":"预览仅供参考。领蛋后请用保存的存档重新读取。";
  };
  Action load=()=>{
   selected=previewPid;found=null;
   file.Text=scan?Path.GetFileName(path):received?"已领取玛纳霏蛋":"玛纳霏蛋预览";
   eggs.Items.Clear();
   if(scan){
    try{
     found=Manaphy.ReadEggs(path);
     empty.Text="队伍和电脑盒子里没有找到未孵化的玛纳霏蛋。\r\n请先领蛋并在游戏内保存，再选择存档。";
     if(found.Count!=0){
      foreach(var egg in found)eggs.Items.Add(egg.Label);
      int index=found.FindIndex(e=>manaphyFilter==e.Pid);
      eggs.SelectedIndex=Math.Max(0,index);selected=found[eggs.SelectedIndex].Pid;
     }
    }catch(Exception ex){
     if(!(ex is IOException||ex is InvalidDataException||ex is UnauthorizedAccessException))throw;
     empty.Text=Journal.Notice(ex);
    }
   }
   bool multiple=found!=null&&found.Count>1;
   panel.Visible=copy.Visible=tip.Visible=selected.HasValue;
   empty.Visible=!selected.HasValue;apply.Visible=scan&&selected.HasValue;
   eggs.Visible=multiple;location.Visible=!multiple;
   location.Text=scan?(selected.HasValue?found[0].Label:""):"接收存档的表里 ID";
   refresh();
  };
  if(scan){
   var change=Btn(d,"",()=>{var next=PickEggSave(d);if(next!=null){path=next;load();}});
   change.Name="chooseEggSave";change.Text="更换存档";change.SetBounds(416,12,112,34);
  }
  eggs.SelectedIndexChanged+=(s,e)=>{
   if(found==null||eggs.SelectedIndex<0)return;
   selected=found[eggs.SelectedIndex].Pid;refresh();
  };
  tid.TextChanged+=(s,e)=>refresh();load();return d;
 }
}
