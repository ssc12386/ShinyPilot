using System;
using System.IO;
using System.Text;
using System.Globalization;
using System.Threading;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Drawing;
using System.Threading.Tasks;

static class Journal {
 public static string PathIn(string file){return Path.Combine(Pilot.Root,file);}
 public static void Write(string target,string[] lines){
  Directory.CreateDirectory(Path.GetDirectoryName(target));
  string tmp=target+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   File.WriteAllLines(tmp,lines,Encoding.UTF8);
   if(File.Exists(target))File.Replace(tmp,target,null);
   else File.Move(tmp,target);
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 // The launcher owns a per-region mutex. A left-over open marker can
 // therefore only describe an earlier run. Never infer the cause of exit.
 static string SessionFile {get{return PathIn("运行状态.txt");}}
 public static void Session(bool active){
  try{
   if(active&&File.Exists(SessionFile)&&new FileInfo(SessionFile).Length<128){
    string previous=File.ReadAllText(SessionFile,Encoding.UTF8).Trim();
    if(previous.StartsWith("OPEN ",StringComparison.Ordinal))
     Event("上次未正常退出","可以在历史记录中检查最近的定时快照。");
   }
   Write(SessionFile,new[]{(active?"OPEN ":"CLOSED ")+DateTime.UtcNow.ToString("s")});
   Event(active?"启动":"正常退出",Game4.Region+" "+(Environment.Is64BitProcess?"x64":"x86"));
  }catch(IOException){}catch(UnauthorizedAccessException){}
 }
 public static void Failure(string action,Exception error){
  // Table names, method names and offsets suffice for debugging. Paths,
  // save metadata and exception arguments are deliberately kept out.
  try{
   var trace=new System.Diagnostics.StackTrace(error,false);
   Event(action,error.GetType().Name+" "+error.HResult.ToString("X8")+" "+trace.ToString());
  }catch(Exception){Event(action,"异常信息不可用");}
 }
 public static string Notice(Exception ex){
  string message=ex.Message;
  if((ex is InvalidDataException||ex is IOException)&&
   !string.IsNullOrEmpty(message)&&message.Length<=200&&message.IndexOfAny(new[]{'\\','/','\n','\r'})<0&&
   message.Any(c=>c>='\u4e00'&&c<='\u9fff'))return message;
  if(ex is IOException||ex is UnauthorizedAccessException)return "无法访问文件，请检查保存位置、文件占用和目录权限。";
  return "操作未完成，请在历史记录中导出诊断日志。";
 }
 public static void ExportLog(string target){
  lock(typeof(Journal)){
   using(var source=new FileStream(PathIn("运行记录.log"),FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
   using(var output=new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None))source.CopyTo(output);
  }
 }
 public static void Event(string action,string detail){
  try{
   lock(typeof(Journal)){
    Directory.CreateDirectory(Pilot.Root);
    var name=PathIn("运行记录.log");
    if(File.Exists(name)&&new FileInfo(name).Length>2000000)File.WriteAllText(name,"");
    File.AppendAllText(name,DateTime.Now.ToString("s")+"\t"+action+"\t"+detail.Replace("\r"," ").Replace("\n"," ")+"\r\n",Encoding.UTF8);
   }
  }catch(IOException){}catch(UnauthorizedAccessException){}
 }
 public static string[] Recent(){
  try{return File.Exists(PathIn("最近.txt"))?File.ReadAllLines(PathIn("最近.txt")).Where(f=>Pilot.IsSaveFile(f)&&File.Exists(f)).Take(10).ToArray():new string[0];}
  catch(IOException){return new string[0];}
 }
 public static void Remember(string file){
  try{Write(PathIn("最近.txt"),new[]{file}.Concat(Recent()).Distinct(StringComparer.OrdinalIgnoreCase).Take(10).ToArray());}
  catch(Exception ex){Event("最近",ex.GetType().Name);}
 }
 public static string Archive {get{return PathIn("历史");}}
 public static IEnumerable<string> Entries(){
  if(!Directory.Exists(Archive))yield break;
  foreach(var dir in Directory.GetDirectories(Archive).OrderByDescending(x=>x)){
   if(!System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(dir),@"^\d{8}-\d{6}-\d{3}-[a-f0-9]{8}$")||
     (File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)continue;
   if(File.Exists(Path.Combine(dir,"记录.tsv")))yield return dir;
  }
 }
 public static void Remove(string dir,bool stateOnly){
  string leaf=Path.GetFileName(dir);
  if(Path.GetFullPath(dir)!=Path.GetFullPath(Path.Combine(Archive,leaf))||
    (File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("记录目录不符。");
  foreach(string name in new[]{"即时.ds8","备份.dsv","记录.tsv","对照.txt","画面.png","实际.hex","时钟.txt"}){
   if(stateOnly&&name!="即时.ds8"&&name!="备份.dsv")continue;
   string path=Path.Combine(dir,name);
   if(File.Exists(path)&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)==0)File.Delete(path);
  }
  if(!stateOnly&&Directory.GetFileSystemEntries(dir).Length==0)Directory.Delete(dir);
 }
 static string Context(Pilot p,HuntPosition position,StarterTarget target){
  string text=p.Game.Label(false)+(p.Game.Jp?" · 日语":" · 英语");
  if(p.RunningClock.HasValue)text+="    模拟器启动 "+p.RunningClock.Value.ToString("yyyy-MM-dd HH:mm:ss");
  if(position!=null)text+="\r\n"+Window.TargetRoute(position);
  if(position!=null&&position.StarterRecovery!=null)text+="\r\n"+position.StarterRecovery;
  if(target!=null&&target.Scheduled){
   text+="\r\n预约 "+target.At.ToString("yyyy-MM-dd HH:mm:ss")+
    "    延迟 "+target.Advance+"    初始种子 "+target.ContinueSeed.Value.ToString("X8");
  }else if(target!=null&&target.IsId)text+="\r\n预约 "+target.At.ToString("yyyy-MM-dd HH:mm:ss")+"    初始种子 "+target.Pid.ToString("X8");
  return text;
 }
 public static void Incomplete(Pilot p,HuntPosition position,StarterTarget selected,string trainer,int retries,TimeSpan elapsed,Exception error){
  try{
   var now=DateTime.Now;
   var result=error is OperationCanceledException?"停止":"失败";
   var dir=Path.Combine(Archive,now.ToString("yyyyMMdd-HHmmss-fff")+"-"+Guid.NewGuid().ToString("N").Substring(0,8));
   var reason=result=="停止"?"用户停止任务，当前游戏状态已保留。":Notice(error);
   string[] cells={now.ToString("yyyy-MM-dd HH:mm:ss"),p.Game.Title,p.Game.Code,selected.Name,trainer,selected.Advance.ToString(),"-",
    retries.ToString(),Math.Max(0,(long)elapsed.TotalSeconds).ToString(),result,p.RomHash??"-","-","-",p.NewTrainer?"1":"0",position.Mode.ToString()};
   Write(Path.Combine(dir,"对照.txt"),new[]{Context(p,position,selected),"选中目标",Describe(selected),reason});
   Write(Path.Combine(dir,"记录.tsv"),new[]{string.Join("\t",cells.Select(v=>v.Replace("\t"," ").Replace("\r"," ").Replace("\n"," ")))});
   Event(result,p.Game.Code+" "+position.Mode+" "+error.GetType().Name+" "+reason);
  }catch(Exception ex){Event("记录未保存",ex.GetType().Name);}
 }
 static string Describe(StarterTarget t){
  if(t.IsId)return "表 ID "+t.Tid.ToString("D5")+"    里 ID "+t.Sid.ToString("D5");
  return t.Name+"  "+t.ShineName+"   "+t.Nature+"  "+t.Gender+"  "+
   DisplayDex.AbilityName(t.Ability>0?t.Ability:DisplayDex.Ability(t),false)+"\r\nPID  "+t.Pid.ToString("X8")+"    "+(t.Pending?"个体值待领取":t.Stats)+
   (t.Item>0?"   携带 "+Personal4.ItemName(t.Item):"")+(t.Level>0?"   Lv."+t.Level:"")+"\r\n"+t.ShineValues;
 }
 public static string Compare(StarterTarget t,StarterTarget received){
  return "选中目标\r\n"+Describe(t)+"\r\n\r\n"+(t.Pending?"已核对待领蛋 PID，属性为预测":"实际结果")+"\r\n"+Describe(received);
 }
 public static string Save(Pilot p,HuntPosition position,StarterTarget t,string trainer,int retries,TimeSpan elapsed,string queueInfo=null){
  bool auto=t==null;
  var now=DateTime.Now;
  string dir=Path.Combine(Archive,now.ToString("yyyyMMdd-HHmmss-fff")+"-"+Guid.NewGuid().ToString("N").Substring(0,8));
  Directory.CreateDirectory(dir);
  string source=auto?p.PathIn(@"StateSlots\game.ds9"):p.PathIn(@"StateSlots\game.ds8");
  string snap=Path.Combine(dir,"即时.ds8"),battery=Path.Combine(dir,"备份.dsv");
  File.Copy(source,snap);
  if(p.RunningClock.HasValue){
   p.SyncClockBattery(snap);
   Write(Path.Combine(dir,"时钟.txt"),new[]{p.ClockRecord});
  }
  string bh="-";
  if(File.Exists(p.Battery)&&new FileInfo(p.Battery).Length>0){File.Copy(p.Battery,battery);bh=Pilot.Hash(battery);}
  string name=auto?"定时快照":t.IsId?"表里 ID":t.Name;
  string text=Context(p,position,t)+(queueInfo==null?"":"\r\n"+queueInfo)+"\r\n"+(auto?"游戏现场快照":Compare(t,position.Received));
  if(!auto){
   if(position.Mode==Kind.Delivery&&position.Received.ManaphyEgg)
    text+="\r\n\r\n"+Manaphy.Record(position.Received.Pid,12345);
   if(File.Exists(p.PathIn("hit.gd")))Evidence.ImageFile(p.PathIn("hit.gd"),Path.Combine(dir,"画面.png"));
   if(position.Received.Raw!=null)File.WriteAllText(Path.Combine(dir,"实际.hex"),position.Received.Raw);
  }
  Write(Path.Combine(dir,"对照.txt"),new[]{text});
  string[] cells={now.ToString("yyyy-MM-dd HH:mm:ss"),p.Game.Title,p.Game.Code,name,trainer,
   auto?"-":t.Advance.ToString(),auto?"-":position.MeasuredAdvance<0?"未独立测出":position.MeasuredAdvance.ToString(),
   retries.ToString(),Math.Max(0,(long)elapsed.TotalSeconds).ToString(),auto?"快照":t.Pending?"生蛋":t.Shiny?"闪光":"核验",
   p.RomHash,Pilot.Hash(snap)+(p.RunningClock.HasValue?"."+Pilot.Hash(Path.Combine(dir,"时钟.txt")):""),bh,p.NewTrainer?"1":"0",auto?"-":position.Mode.ToString()};
  Write(Path.Combine(dir,"记录.tsv"),new[]{string.Join("\t",cells.Select(v=>v.Replace("\t"," ").Replace("\r"," ").Replace("\n"," ")))});
  foreach(var old in Entries().Where(k=>File.Exists(Path.Combine(k,"即时.ds8"))).Skip(50))Remove(old,true);
  return dir;
 }
 // Keep existing history files intact while presenting the current detail format.
 public static string Comparison(string dir){
  var text=File.ReadAllText(Path.Combine(dir,"对照.txt"));
#if GEN345
  return text;
#else
  return System.Text.RegularExpressions.Regex.Replace(text,@"\bPSV[ \t]+\d{4}[ \t]+(?=TSV\b)","");
#endif
 }
 static string Cell(string value){
  var clean=value.Replace("\r","").Replace("\n","  ").Replace("\t"," ");
  return clean.Length>0&&"=+@-".IndexOf(clean[0])>=0&&clean!="-"?"'"+clean:clean;
 }
 public static void Export(string file,IEnumerable<string> paths){
  var rows=new List<string>{"时间\t版本\t目标\t结果\t目标帧\t实测帧\t重试\t秒\t游戏代码\t训练家\t核对详情"};
  foreach(var dir in paths){
   var a=Values(dir);
   Pilot.Require(a.Length==15,"记录缺少必要字段。");
   rows.Add(string.Join("\t",new[]{a[0],a[1],a[3],a[9],a[5],a[6],a[7],a[8],a[2],a[4],
    Comparison(dir)}.Select(Cell)));
  }
  using(var stream=new FileStream(file,FileMode.CreateNew,FileAccess.Write))
  using(var writer=new StreamWriter(stream,Encoding.UTF8))foreach(var row in rows)writer.WriteLine(row);
 }
 public static string[] Values(string path){return File.ReadAllText(Path.Combine(path,"记录.tsv"),Encoding.UTF8).TrimEnd('\r','\n').Split('\t');}
 public static void Restore(Pilot p,string dir,string[] fields){
  string snap=Path.Combine(dir,"即时.ds8"),battery=Path.Combine(dir,"备份.dsv");
  Pilot.Require(!p.Live&&p.Game.Code==fields[2]&&p.Rom!=null&&Pilot.Hash(p.Rom)==fields[10],"请先匹配创建该记录时使用的同一游戏文件。");
  var hashes=fields[11].Split('.');
  string metadata=Path.Combine(dir,"时钟.txt"),record="";
  Pilot.Require(File.Exists(snap)&&Pilot.Hash(snap)==hashes[0],"快照已过期或校验失败。");
  if(fields[12]!="-")Pilot.Require(File.Exists(battery)&&Pilot.Hash(battery)==fields[12],"快照配套存档校验失败。");
  if(hashes.Length>1||File.Exists(metadata)){
   Pilot.Require(hashes.Length==2&&File.Exists(metadata)&&new FileInfo(metadata).Length<=128,"历史时钟标记缺失或不匹配，无法恢复。");
   byte[] raw=File.ReadAllBytes(metadata);
   using(var sha=System.Security.Cryptography.SHA256.Create()){
    Pilot.Require(BitConverter.ToString(sha.ComputeHash(raw)).Replace("-","")==hashes[1],"历史时钟校验失败，无法恢复。");
   }
   record=Encoding.UTF8.GetString(raw).TrimStart('\uFEFF').Trim();
   Pilot.Require(record.Length==51,"历史时钟格式异常。");
  }
  p.Save=null;p.Isolated=true;p.NewTrainer=fields[13]=="1";
  p.RestoreBattery=fields[12]=="-"?null:battery;
  p.RestoreClock=record;p.RestoreFast=Pilot.IsFastState(snap);
  try{
   p.Start(true);p.ConnectDisplay();
   File.Copy(snap,p.Snapshot,true);
   Pilot.Require(Pilot.Hash(p.Snapshot)==hashes[0],"回读校验失败。");
   p.Call("ID_LOAD");p.Call("RELEASE");
   // Use only a known species for filenames, never a path from an imported record.
   string target=fields[3].Split('·','（')[0];
   p.ExportSpecies=Enumerable.Range(1,493).FirstOrDefault(id=>target==Dex.Name(id)||target==Dex.Name(id)+"的蛋");
  }finally{p.RestoreBattery=null;p.RestoreClock=null;p.RestoreFast=false;}
 }
}
partial class Window {
 DateTime nextAuto;
 void Recent(){
  var files=Journal.Recent();
  if(files.Length==0){Note("还没有可用的最近存档，请先导入 .sav 或 .dsv。");return;}
  using(var d=Popup("最近导入的存档",630,360)){
   var list=new ListBox{HorizontalScrollbar=true,BorderStyle=BorderStyle.FixedSingle};
   list.SetBounds(14,14,602,278);d.Controls.Add(list);list.Items.AddRange(files);list.SelectedIndex=0;
   var b=Btn(d,"",()=>d.DialogResult=DialogResult.OK,true);b.Text="导入并打开";b.SetBounds(478,303,138,41);
   d.AcceptButton=b;list.DoubleClick+=(s,e)=>d.DialogResult=DialogResult.OK;
   if(d.ShowDialog(this)==DialogResult.OK&&list.SelectedIndex>=0)ImportFile(false,files[list.SelectedIndex]);
  }
 }
 void ExportLog(){
  Journal.Event("诊断",p.Game.Code+" "+Environment.OSVersion.Version+" "+Environment.ProcessorCount);
  using(var d=new SaveFileDialog{FileName="ShinyPilot-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".log",Filter="诊断日志|*.log"}){
   if(d.ShowDialog(this)!=DialogResult.OK)return;
   try{Journal.ExportLog(d.FileName);}
   catch(Exception ex){Journal.Failure("诊断导出失败",ex);MessageBox.Show(this,"请选择新的文件名，并确认目录可以写入。已有文件未被覆盖。","导出诊断");}
  }
 }
 void AutoBackup(){
  if(hiddenEmulator||!p.Live||p.Held||busy||p.Feed==null||!Enabled||DateTime.Now<nextAuto)return;
  nextAuto=DateTime.Now.AddMinutes(2);
  try{
   if(p.Call("AUTO_SAVE")=="SAVED")Journal.Save(p,null,null,Profile(),0,TimeSpan.Zero);
  }catch(Exception ex){Journal.Event("定时快照",ex.GetType().Name);}
 }
 void History(){
  string restoreDir=null;
  using(var d=Popup("历史记录与即时恢复",910,624)){
   int w=d.ClientSize.Width,h=d.ClientSize.Height;
   var search=Entry(d,"");search.SetBounds(14,15,313,29);
   var total=Caption(d,"",341,12,w-358,34,true);
   var list=new ListView{View=View.Details,FullRowSelect=true,HideSelection=false,MultiSelect=false,BorderStyle=BorderStyle.FixedSingle};
   list.SetBounds(14,57,w-28,h-282);d.Controls.Add(list);
   string[] titles={"时间","版本","目标","结果","目标帧","实测帧","重试","秒"};
   int[] widths={179,80,155,78,94,110,62,65};
   for(int i=0;i<titles.Length;i++)list.Columns.Add(titles[i],widths[i]);
   var preview=new TextBox{ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,BorderStyle=BorderStyle.None,
    Font=Skin.Font(10),BackColor=Skin.Page,ForeColor=Skin.Ink,Text="选择记录查看预测与实际数据。按游戏、名称、日期或训练家搜索。"};
   preview.SetBounds(16,list.Bottom+5,w-32,154);d.Controls.Add(preview);
   var msg=Caption(d,"",14,12,202,30);msg.Visible=false;
   var action=Btn(d,"",()=>{
    if(list.SelectedItems.Count!=1)return;
    restoreDir=(string)list.SelectedItems[0].Tag;d.Close();
   },true);action.Text="恢复到独立副本";action.SetBounds(w-190,h-56,175,40);action.Enabled=false;
   Action fill=()=>{
    list.BeginUpdate();list.Items.Clear();int count=0,success=0,shinyCount=0;long spent=0;
    try{
     foreach(var path in Journal.Entries()){
      string[] a=Journal.Values(path);if(a.Length!=15)continue;
      if(string.Join(" ",a.Take(5)).IndexOf(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)<0)continue;
      if(a[9]!="快照"){count++;if(a[9]!="失败"&&a[9]!="停止")success++;long sec;if(long.TryParse(a[8],out sec))spent+=sec;}
      if(a[9]=="闪光")shinyCount++;
      list.Items.Add(new ListViewItem(new[]{a[0],a[1],a[3],a[9],a[5],a[6],a[7],a[8]}){Tag=path});
     }
    }finally{list.EndUpdate();}
    total.Text="共 "+count+"   成功 "+success+"   闪光 "+shinyCount+"   用时 "+spent+" 秒";
    tips.SetToolTip(total,"统计当前筛选的任务。定时快照不计次数，保留最近 50 份现场。");
    if(list.Items.Count>0)list.Items[0].Selected=true;else{preview.Text="暂无记录。可按游戏、名称、日期或训练家搜索。";action.Enabled=false;}
   };
   list.SelectedIndexChanged+=(s,e)=>{
    action.Enabled=false;if(list.SelectedItems.Count!=1)return;
    var dir=(string)list.SelectedItems[0].Tag;
    var a=Journal.Values(dir);
    preview.Text=a[4]+"   "+a[2]+(p.Live?"    关闭当前游戏后可恢复":"")+"\r\n"+Journal.Comparison(dir);
    action.Enabled=!p.Live&&File.Exists(Path.Combine(dir,"即时.ds8"));
   };
   search.TextChanged+=(s,e)=>fill();d.Shown+=(s,e)=>fill();
   var dump=Btn(d,"",()=>{
    using(var fd=new SaveFileDialog{Filter="表格|*.tsv",FileName="命中记录-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".tsv"}){
     if(fd.ShowDialog(d)!=DialogResult.OK)return;
     try{Journal.Export(fd.FileName,list.Items.Cast<ListViewItem>().Select(record=>(string)record.Tag));}
     catch(Exception ex){Journal.Event("导出失败",ex.GetType().Name);MessageBox.Show(d,"未能导出记录，请换用新的文件名并检查目录权限。","导出记录");}
    }
   });dump.Text="导出列表";dump.SetBounds(14,h-56,113,40);
   for(int i=0;i<2;i++){
    bool all=i==1;
    var remove=Btn(d,"",()=>{
     if(!all&&list.SelectedItems.Count!=1)return;
     if(MessageBox.Show(d,all?"永久删除本地区全部新版历史和快照？":"永久删除所选记录及快照？","确认删除",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
     var dirs=all?Journal.Entries().ToArray():new[]{(string)list.SelectedItems[0].Tag};
     foreach(var dir in dirs)Journal.Remove(dir,false);fill();
    });
    remove.Text=all?"清空历史":"删除所选";remove.SetBounds(138+120*i,h-56,111,40);
   }
   var logBtn=Btn(d,"",ExportLog);logBtn.Text="导出诊断";logBtn.SetBounds(383,h-56,118,40);
   d.ShowDialog(this);
  }
  if(restoreDir==null)return;
  var row=Journal.Values(restoreDir);
  var game4=Game4.FromCode(row[2]);Pilot.Require(game4!=null,"无法识别记录的游戏版本。");
  SelectGame(game4,null,true);
  Action loadGame=null;
#if GEN345
  if(PrepareBundledInWorker)loadGame=LoadBundledInWorker;
#endif
  Pilot.Require(p.Rom!=null||loadGame!=null,"需要先选择该版本的游戏文件。");
  Run("正在验证快照",()=>{
   if(loadGame!=null)loadGame();
   Journal.Restore(p,restoreDir,row);return "";
  },s=>{
   imported=null;ResetValues();nextAuto=DateTime.Now.AddMinutes(2);ShowGameIfNeeded();ds.Focus();Note("已恢复到独立副本，原始存档未改动。");
  });
 }
}
