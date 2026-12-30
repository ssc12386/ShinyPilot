using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using System.Text;

partial class Window{
 bool useFast=true;
 string settings{get{return Path.Combine(Path.GetDirectoryName(record),"workspace5.ini");}}
 List<string> recent=new List<string>();
 const string LocalGame=@"LocalData\Gen5PilotLab\game.nds";
 const string LocalBlack2=@"LocalData\Gen5PilotLab\6042-IREJ.nds";
 void AddGame(string path){
  string desc;string code=Pilot.Header(path,out desc);library[code]=path;
 }
 void LoadSettings(){
  // Register by cartridge header. A user's saved selection overrides these defaults.
  if(!codes.All(code=>Pilot.Bundled(code)!=""))foreach(var local in new[]{Collection("IRDJ"),Collection("IREJ"),LocalGame,LocalBlack2,Collection("IRAJ"),Collection("IRBJ"),Collection("IRBO"),Collection("IRAO"),Collection("IREO"),Collection("IRDO")}){
   if(File.Exists(local))try{AddGame(local);}catch(IOException){}catch(InvalidDataException){}catch(UnauthorizedAccessException){}
  }
  try{
   if(!hiddenEmulator&&File.Exists(settings)){
    foreach(var s in File.ReadLines(settings).Take(40)){
     try{
      if(s.StartsWith("game=")){
       string saved=s.Substring(5);
       if(!codes.Any(code=>Pilot.Bundled(code)!=""&&(saved==Collection(code)||saved==(code=="IRDJ"?LocalGame:code=="IREJ"?LocalBlack2:null)))&&File.Exists(saved))AddGame(saved);
      }
      if(s.StartsWith("last=")&&codes.Contains(s.Substring(5)))Code=s.Substring(5);
      // A disconnected save folder must not block opening the desk.
      // Resolve recent paths only when the user opens a save picker.
      if(s.StartsWith("recent=")&&s.Length>7)recent.Add(s.Substring(7));
      if(s.StartsWith("clock="))LoadClock(s.Substring(6));
      if(s.StartsWith("seed5="))preferSeeds=s=="seed5=1";
#if !GEN345
      if(s=="advance5=0"||s=="advance5=1"||s=="advance5=2")advanceStyle=s[9]-48;
#endif
      if(s.StartsWith("fast="))useFast=s=="fast=1";
      if(s.StartsWith("keys=")){
       var keys=s.Substring(5).Split(',').Select(i=>(Keys)int.Parse(i)).ToArray();
       if(keys.Length==12&&keys.Distinct().Count()==12&&keys.All(k=>k>0&&(int)k<256&&k!=Keys.Space&&k!=Keys.Escape))
        Array.Copy(keys,GameKeys.Keyboard,12);
      }
      if(s.StartsWith("rect=")){
       int[] v=s.Substring(5).Split(',').Select(int.Parse).ToArray();
       var area=new Rectangle(v[0],v[1],v[2],v[3]);var work=Screen.FromRectangle(area).WorkingArea;
       if(area.IntersectsWith(work))Bounds=FitWindow(area,work,MinimumSize);
      }
     }catch(ArgumentException){}catch(FormatException){}catch(IOException){}catch(InvalidDataException){}
    }
   }
  }catch(Exception e){Log(e.Message);}
  rom=ResolveGame();
 }
 void SaveSettings(){
  if(hiddenEmulator)return;
  try{
   Directory.CreateDirectory(Path.GetDirectoryName(settings));
   var r=WindowState==FormWindowState.Normal?Bounds:RestoreBounds;
   var lines=new List<string>{"rect="+string.Join(",",r.X,r.Y,r.Width,r.Height),"keys="+string.Join(",",GameKeys.Keyboard.Select(k=>(int)k)),"last="+Code};
   lines.Add(useFast?"fast=1":"fast=0");
   lines.Add("clock="+ClockPreference());lines.Add("seed5="+(preferSeeds?"1":"0"));
#if !GEN345
   lines.Add("advance5="+advanceStyle);
#endif
   lines.AddRange(library.Values.Select(s=>"game="+s));lines.AddRange(recent.Take(8).Select(s=>"recent="+s));
   File.WriteAllLines(settings,lines,Encoding.UTF8);
  }catch(Exception ex){Log(ex.Message);}
 }
 bool PickGame(string required){
  using(var d=new OpenFileDialog{Filter="任天堂 DS 游戏 (*.nds)|*.nds",Title=required==null?"选择游戏":"请选择"+Pilot.VersionName(required)+"游戏文件"}){
   if(d.ShowDialog(this)!=DialogResult.OK)return false;
   string name,code=Pilot.Header(d.FileName,out name);
   Pilot.Require(required==null||code==required,"游戏与所选存档或版本不符。");
   library[code]=d.FileName;UseCode(code);return true;
  }
 }
 void UseCode(string code){
  bool changed=code!=Code;
  if(changed){if(route!=null)script=route.InputFor(code);saveInfo=save="";Clear();resultNote="";}
  Code=code;rom=ResolveGame();game.SelectedIndex=Array.IndexOf(codes,code);
  if(changed&&page==1){
   var prior=route;FillMethods();
   if(prior!=null&&prior.Named){
    int at=method.Items.Cast<Route>().ToList().FindIndex(i=>i.Key==prior.Key||prior.Starter&&i.Species==prior.Species);
    if(at>=0)method.SelectedIndex=at;
   }
  }
  tips.SetToolTip(game,rom);Note(rom==""?"请选择对应的 .nds 游戏文件。":"已选择"+Pilot.VersionName(Code)+"。");Sync();
  if(layoutReady)SaveSettings();
 }
 void ChangeGame(){
  try{
   if(game.SelectedIndex>=codes.Length)PickGame(null);
   else if(game.SelectedIndex>=0)UseCode(codes[game.SelectedIndex]);
  }finally{game.SelectedIndex=Array.IndexOf(codes,Code);}
 }
 void DropSave(string path){
  if(busy||closing||confirmingClose){Note("请等当前操作结束后再拖入存档。",true);return;}
#if GEN345
  int gen=Gen34Save.Generation(path);
  if(gen!=5){OfferReplacement(()=>RequestGeneration(gen,path));return;}
#else
  int gen=SaveDrop.Generation(path);
  if(gen!=5){SaveDrop.OtherGeneration(path,gen);return;}
#endif
  Pilot.ReadSave(path);
  Action open=()=>{
   if(page==3)Switch(0);
   ImportSave(path,true);
  };
#if GEN345
  OfferReplacement(open);
#else
  if(!p.Live){open();return;}
  if(!ConfirmClose(false,true))return;
  closing=true;
  Work("正在切换存档",()=>p.Dispose(),()=>{
   closing=false;preview=false;h=null;resultNote="";
   // Finish releases the busy flag after this completion callback.
   BeginInvoke((Action)(()=>Safe(open)));
  });
#endif
 }
 void ChooseSave(){
#if GEN345
  using(var d=new OpenFileDialog{Filter="游戏存档 (*.sav;*.dsv)|*.sav;*.dsv",Title="选择存档"}){
#else
  using(var d=new OpenFileDialog{Filter="五代存档 (*.sav;*.dsv)|*.sav;*.dsv",Title="选择存档"}){
#endif
   var lastSave=recent.FirstOrDefault(File.Exists);
   if(lastSave!=null)d.InitialDirectory=Path.GetDirectoryName(lastSave);
   else if(File.Exists(rom))d.InitialDirectory=Path.GetDirectoryName(rom);
#if GEN345
   if(d.ShowDialog(this)==DialogResult.OK)DropSave(d.FileName);
#else
   if(d.ShowDialog(this)==DialogResult.OK)ImportSave(d.FileName,true);
#endif
  }
 }
 void ImportSave(string path,bool launch){
  Pilot.Require(!p.Live&&!busy&&page!=3,"请先关闭游戏并选择刷闪任务。");
  var b=Pilot.ReadSave(path);string code=Pilot.Identify(b);
  UseCode(code);
#if GEN345
  ClearTaskFilters();
#endif
  save=path;saveInfo="";
  recent.RemoveAll(s=>string.Equals(s,path,StringComparison.OrdinalIgnoreCase));recent.Insert(0,path);
  Note("存档校验通过。");Sync();SaveSettings();
  if(launch)OpenGame();
 }
 string SelectedVersion(){
  if(Pilot.Internal(rom))return Pilot.Description(Code);
  if(p.Live&&p.Code==Code)return p.Title;
  if(!File.Exists(rom))return Pilot.VersionName(Code);
  string desc;
  Pilot.Require(Pilot.Header(rom,out desc)==Code,"当前游戏文件已变化，请重新选择。");
  return desc;
 }
 void OpenGame(){
  if(p.Live||busy)return;
  if(!Pilot.Available(rom)&&!PickGame(Code))return;
  SelectedVersion();
  StartSession(page==3?"":save);
 }
 void StartSession(string path){
  p.Dispose();p=new Pilot{UseFast=useFast,RtcStart=customClock?clockChoice:null};h=new Hunt(p);h.Report=Report;Clear();resultNote="";
  opening=true;preview=false;
  bool entered=false;string file=rom;
  Work("正在打开游戏",()=>{
   p.CancelPreparation=()=>stopRequested;
   p.Start(file,path);
#if GEN345
   if(p.NewGame&&page==3&&AutoNameReady&&!stopRequested){
    new IntroName5(p,()=>stopRequested).Enter(heroName,heroGirl);
   }
#endif
   if(!p.NewGame&&!stopRequested)entered=ContinueSave(Pilot.ReadSave(path));
   p.FreshForSearch=entered;
  },()=>{
   Log("工作目录  "+p.Dir+"   "+p.RomHash+(p.Fast?"  FastDS":"  DeSmuME"));
#if GEN345
   if(p.NewGame&&AutoNameReady&&!stopRequested){Note("已停在名字确认处。请点击「读取当前位置」。");return;}
#endif
   Note(stopRequested?"已停止跳过开场，请手动继续。":entered?"已进入游戏。":p.NewGame?"点击双屏，用 X 键确认。":"请点击双屏，按 X 选择继续。");
  },true);
 }
 bool ContinueSave(byte[] data){
  uint id=BitConverter.ToUInt32(data,0x19414);int map=BitConverter.ToUInt16(data,0x19580);
  try{
   if(p.Fast||data[0x1941e]==1&&data[0x1941f]<22){
    var f=new Field(p.Call(p.Fast?"ENTERFAST":"ENTERBW"));
    return f.Map==map&&f.ID==id&&f.Ver==data[0x1941f];
   }
   for(int i=0;i<940&&!stopRequested;i++){
    p.Pad(4096+(i%5==0?16:0),-1,-1);Thread.Sleep(25);
    if(i<180||i%12!=0)continue;
    try{var f=new Field(p.Call("READ"));if(f.Map==map&&f.ID==id&&f.Ver==data[0x1941f])return true;}
    catch(InvalidDataException){}catch(IOException){if(!p.Live)throw;}
   }
   return false;
  }finally{if(p.Live)p.Pad(0,-1,-1);previousMask=-1;}
 }
 bool confirmingClose;
 bool ConfirmClose(bool quit,bool replace=false){

  if(confirmingClose)return false;
  confirmingClose=true;
  try{
   string action=replace?"切换存档":quit?"关闭并退出":"关闭游戏";
   string prompt=
     replace?"关闭当前游戏并打开拖入的存档吗？":quit?"确定关闭游戏并退出工具吗？":"确定关闭游戏吗？";
   string detail=!p.Responsive?"模拟器未响应。关闭后会丢失未保存的进度。":
     (busy?"当前任务将停止。":"")+"尚未在游戏内保存的进度会丢失。";
   using(var d=Popup(quit?"退出工具":"关闭游戏",424,170)){
    d.Name="closeConfirmation";
    Caption(d,prompt,20,13,384,32,true).Font=Skin.Font(12,true);
    Caption(d,detail,20,48,384,49).ForeColor=Skin.Muted;
    var no=Btn(d,"",()=>d.DialogResult=DialogResult.Cancel);
    no.Name="cancelClose";no.Text="取消";no.SetBounds(166,111,104,39);
    var yes=Btn(d,"",()=>d.DialogResult=DialogResult.Yes,true);
    yes.Name="confirmClose";yes.Text=action;yes.SetBounds(282,111,122,39);

    d.CancelButton=no;d.AcceptButton=no;d.ActiveControl=no;
    return d.ShowDialog(this)==DialogResult.Yes;
   }
  }finally{confirmingClose=false;}
 }

 bool closing;
 void CloseGame(){
  if(!p.Live||busy||!ConfirmClose(false))return;
  closing=true;
  Work("正在关闭游戏",()=>p.Dispose(),()=>{closing=false;preview=false;h=null;resultNote="";Note("已关闭游戏。请在「最近存档」中选择进度。");});
 }
 void Restart(){
  if(!p.Live||busy)return;
  if(MessageBox.Show(this,"将从最近一次游戏内保存重新启动，未保存的进度会丢失。继续吗？","重新启动",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
  string path="";
  Work("正在重新启动",()=>{
   if(!p.NewGame){
    var b=p.Cartridge();path=p.PathIn("restart-"+Guid.NewGuid().ToString("N")+".dsv");
    using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write)){var bytes=Pilot.Dsv(b);f.Write(bytes,0,bytes.Length);}
    Pilot.ReadSave(path);
   }
   closing=true;p.Dispose();
  },()=>{closing=false;BeginInvoke((Action)(()=>Safe(()=>StartSession(path))));});
 }
 void ShowMenu(ContextMenuStrip menu,Control anchor){
  menu.Closed+=(s,e)=>{if(IsHandleCreated&&!IsDisposed)BeginInvoke(new Action(menu.Dispose));else menu.Dispose();};
  menu.Show(anchor,new Point(0,anchor.Height));
 }
 ToolStripMenuItem Item(ToolStripItemCollection list,string name,bool enabled,Action act){
  var item=new ToolStripMenuItem(name){Enabled=enabled};
  item.Click+=(s,e)=>Safe(act);list.Add(item);return item;
 }
 void CompactMenu(){
  if(busy)return;
  var menu=new ContextMenuStrip{Font=Font};
  bool on=p.Live,manual=on&&p.Responsive&&!p.Held;
  var m=menu.Items;
  if(!on){
   if(page!=3){
    if(page==1&&route.JapaneseBox(Code)){
     string demo=Path.Combine(Path.GetDirectoryName(LocalGame),"BW",Code+"-box.sav");
     if(File.Exists(demo))Item(m,"试用礼物盒存档 · "+Pilot.VersionName(Code),true,()=>ImportSave(demo,true));
    }
    var recentMenu=Item(m,"最近存档",true,()=>{});
    foreach(var path in recent.Where(File.Exists).Take(8)){
     string file=path;var entry=Item(recentMenu.DropDownItems,Path.GetFileName(file),true,()=>ImportSave(file,true));entry.ToolTipText=file;
    }
    Item(recentMenu.DropDownItems,"浏览存档…",true,ChooseSave);
   }
   Item(m,"选择游戏文件…",true,()=>PickGame(null));
   if(page!=3)Item(m,"从新游戏开始",true,()=>{save=saveInfo="";Sync();OpenGame();});
  }else{
   Item(m,"一键导出…",manual,Export);
   Item(m,"即时存档",manual,QuickSave);
   Item(m,"读取即时存档",manual&&File.Exists(p.PathIn(@"StateSlots\game.ds2")),QuickLoad);
   if(CanFindNear)Item(m,"寻找近程御三家闪光…",p.Responsive,FindNear);
   Item(m,"回到读取点",p.Responsive&&h!=null&&h.Field!=null,Restore);
   Item(m,boost?"关闭加速":"持续加速",manual,()=>{boost=!boost;ds.Focus();Note(boost?"已开启持续加速。":"已恢复正常速度。");});
   Item(m,"重新启动",p.Responsive,Restart);
   Item(m,"关闭游戏",true,CloseGame);
  }
  m.Add(new ToolStripSeparator());
  if(compact){Item(m,"历史记录",true,History);Item(m,"键位对照",true,keyButton.InvokeFromMenu);}
  Item(m,"按键设置",true,KeySettings);
  Item(m,"选项",true,Options);
  if(ready){
   Item(m,"重新筛选",true,()=>{expanded=false;SetPreview(false);Refilter();});
   Item(m,"导出列表…",rows.Count>0,ExportRows);
   Item(m,"查看现场",true,()=>TextDialog("现场校准",h.Field.Describe()+"\r\n"+h.Sample.Details()));
   Item(m,"目标详情",Selected()!=null,Details);
  }
  Item(m,"使用说明",true,HelpPage);
  ShowMenu(menu,compactTools);
 }
 void Options(){
  using(var d=Popup("选项",546,357)){
   // Closing a game keeps that session on disk. Never label a different game with it.
   string work=p.Code==Code?p.Dir:null;
   var files=Frame(d);files.SetBounds(12,12,522,150);
   Caption(files,"当前游戏",12,7,90,27,true);Caption(files,rom==""?"未选择":rom,100,7,403,27);
   Caption(files,"当前存档",12,42,90,27,true);Caption(files,page==3||save==""?"新游戏":save,100,42,403,27);
   Caption(files,"工作副本",12,77,90,27,true);Caption(files,work??"打开游戏后创建",100,77,403,27);
   Caption(files,"版本  "+Release.Name+"     "+SelectedVersion(),12,112,497,29,true);
   var b=Btn(d,"",EditSteps);b.Text="触发按键";b.SetBounds(12,174,151,37);
   var dir=Btn(d,"",()=>System.Diagnostics.Process.Start("explorer.exe","\""+work+"\""));dir.Text="打开工作目录";dir.Enabled=work!=null;dir.SetBounds(173,174,160,37);
   var reset=Btn(d,"",()=>{ResetFilters();if(ready)Refilter();d.Close();});reset.Enabled=page!=3;reset.Text="重置筛选";reset.SetBounds(344,174,190,37);
   var fast=new CheckBox{Text="支持的日版读档使用加速内核（下次打开游戏生效）",Checked=useFast,AutoSize=true};
   fast.Location=new Point(15,222);fast.CheckedChanged+=(s,e)=>{useFast=fast.Checked;SaveSettings();};d.Controls.Add(fast);
   var clockInfo=Caption(d,ClockSummary(),174,254,360,37);
   var clock=Btn(d,"",()=>{ShowClock(d);clockInfo.Text=ClockSummary();});
   clock.Text="调节时间";clock.Name="adjustClock";clock.SetBounds(12,254,151,37);
   if(p.Live)Caption(d,p.Fast?"当前内核    FastDS":"当前内核    DeSmuME",15,300,380,37);
   var done=Btn(d,"",d.Close,true);done.Text="关闭";done.SetBounds(412,300,122,40);d.CancelButton=done;d.ShowDialog(this);
  }
 }
 void History(){
  string text=File.Exists(record)?File.ReadAllText(record):"还没有执行记录。";
  using(var d=Popup("历史记录",792,512)){
   var log=new TextBox{ReadOnly=true,Multiline=true,Font=Skin.Font(10),ScrollBars=ScrollBars.Vertical,BackColor=Color.White,Text=text.Length>100000?text.Substring(text.Length-100000):text};
   d.Controls.Add(log);log.SetBounds(12,12,768,431);
   d.Shown+=(s,e)=>{log.Select(log.Text.Length,0);log.ScrollToCaret();};
   var export=Btn(d,"",()=>{
    using(var fd=new SaveFileDialog{FileName="ShinyPilot-记录.txt",Filter="文本文件 (*.txt)|*.txt"}){
     if(fd.ShowDialog(d)==DialogResult.OK)using(var w=new StreamWriter(new FileStream(fd.FileName,FileMode.CreateNew,FileAccess.Write),Encoding.UTF8))w.Write(text);
    }
   });export.Text="导出记录";export.SetBounds(12,458,116,39);
   var close=Btn(d,"",d.Close,true);close.Text="关闭";close.SetBounds(665,458,115,39);d.CancelButton=close;d.ShowDialog(this);
  }
 }
}
