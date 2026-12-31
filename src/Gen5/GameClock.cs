using System;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using System.Drawing;

partial class Window {
 bool customClock;
 DateTime? clockChoice;
 const string ClockFormat="yyyyMMddHHmmss";
 string ClockPreference(){
  return (customClock?"1":"0")+"|"+(clockChoice.HasValue?clockChoice.Value.ToString(ClockFormat,CultureInfo.InvariantCulture):"-");
 }
 void LoadClock(string text){
  DateTime value;
  var parts=text.Split('|');
  if(parts.Length!=2||(parts[0]!="0"&&parts[0]!="1")||
    !DateTime.TryParseExact(parts[1],ClockFormat,CultureInfo.InvariantCulture,DateTimeStyles.None,out value)||
    value.Year<2000||value.Year>2099){customClock=false;clockChoice=null;return;}
  clockChoice=value;customClock=parts[0]=="1";
 }
 string ClockSummary(){
  return customClock?"下次启动    "+clockChoice.Value.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture):"下次启动    跟随系统时间";
 }
 void AdjustClock(){ShowClock(this);}
 void ShowClock(IWin32Window owner){
  using(var d=Popup("调节时间",544,240)){
   var card=Frame(d);card.SetBounds(12,12,520,84);
   var rbSys=new RadioButton{Name="clockSys",Text="跟随系统时间",Checked=!customClock,Font=Skin.Font(10),ForeColor=Skin.Ink,AutoSize=true,Location=new Point(16,10)};
   var rbManual=new RadioButton{Name="frameTime",Text="手动指定日期和时间",Checked=customClock,Font=Skin.Font(10,true),ForeColor=Skin.Ink,AutoSize=true,Location=new Point(142,10)};
   card.Controls.AddRange(new Control[]{rbSys,rbManual});
   var when=clockChoice??DateTime.Now;
   var date=new DateTimePicker{Name="startDate",AccessibleName="自选日期",Font=Skin.Font(10),Format=DateTimePickerFormat.Custom,
    CustomFormat="yyyy-MM-dd",MinDate=new DateTime(2000,1,1),MaxDate=new DateTime(2099,12,31,23,59,59),Value=when.Date};
   date.SetBounds(16,42,140,28);card.Controls.Add(date);
   var time=new DateTimePicker{Name="startTime",AccessibleName="启动时间",Font=Skin.Font(10),Format=DateTimePickerFormat.Custom,
    CustomFormat="HH:mm:ss",ShowUpDown=true,Value=when};
   time.SetBounds(166,42,120,28);card.Controls.Add(time);
   var hint=Caption(card,"仅影响模拟器游戏时钟，绝不修改电脑系统时间。",296,42,218,28);hint.ForeColor=Skin.Muted;
   Action refresh=()=>{date.Enabled=time.Enabled=rbManual.Checked;};
   rbSys.CheckedChanged+=(s,e)=>refresh();rbManual.CheckedChanged+=(s,e)=>refresh();refresh();
   var seedPanel=Frame(d);seedPanel.SetBounds(12,104,520,66);
   var pref=new CheckBox{Name="preferSeeds",Text="优先反查 Seed",Font=Skin.Font(10,true),Checked=preferSeeds,ForeColor=Skin.Ink};
   bool localShadow=BridgeShadowPage5;
   pref.SetBounds(16,10,168,28);seedPanel.Controls.Add(pref);
   if(localShadow){
    pref.Visible=false;pref.TabStop=false;
    Caption(seedPanel,"仅筛选当前鸟影",16,10,180,28);
   }
   var chatot=new CheckBox{Name="useChatot",Text="聒噪鸟",Checked=advanceStyle==2,Font=Skin.Font(10),ForeColor=Skin.Ink,AutoSize=true,Location=new Point(210,12)};
   seedPanel.Controls.Add(chatot);
   Caption(seedPanel,localShadow?"调整搜索范围后重新筛选。":"未勾选「聒噪鸟」时默认按独立式推进，不自动启用聒噪鸟。",16,40,496,22).ForeColor=Skin.Muted;
   var cancel=Btn(d,"",d.Close);cancel.Text="取消";cancel.SetBounds(292,184,104,38);d.CancelButton=cancel;
   var ok=Btn(d,"",()=>d.DialogResult=DialogResult.OK,true);
   ok.Text="保存设置";ok.Name="saveClock";ok.SetBounds(407,184,125,38);d.AcceptButton=ok;
   if(d.ShowDialog(owner)!=DialogResult.OK)return;
   var dt=date.Value.Date.Add(new TimeSpan(time.Value.Hour,time.Value.Minute,time.Value.Second));
   if(rbManual.Checked||clockChoice.HasValue)clockChoice=dt;
   customClock=rbManual.Checked;
   UnifiedSettings.Current.DateMode45=rbManual.Checked?1:0;
   UnifiedSettings.Current.ManualDate45=dt.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture);
   UnifiedSettings.Current.Save();
   if(!localShadow&&!BridgeShadowPage5)preferSeeds=pref.Checked;
   int wantAdv=chatot.Checked?2:1;
   if(wantAdv!=advanceStyle)SetExplicitAdvance(wantAdv);
   SaveSettings();Note("游戏时间已保存，下次打开游戏生效。");
  }
 }
}

partial class Pilot {
 public DateTime? RtcStart;
 Guid? clockId;
 void PrepareClockAndBattery(byte[] save){
  clockId=null;
  var sram=save==null?null:Dsv(save);
  if(sram!=null)File.WriteAllBytes(PathIn(@"Battery\game.dsv"),sram);
  if(!RtcStart.HasValue)return;
  DateTime at=RtcStart.Value;
  Require(at.Year>=2000&&at.Year<=2099,"游戏日期应在 2000 至 2099 年之间。");
  if(Fast)return; // FastDS receives the same epoch through GameArgs.
  clockId=Guid.NewGuid();
  if(sram==null){
   sram=Dsv(Enumerable.Repeat((byte)255,N).ToArray());
   File.WriteAllBytes(PathIn(@"Battery\game.dsv"),sram);
  }
  // One neutral movie frame starts the bundled emulator's DS clock. Inputs
  // thereafter remain manual. Export reads the live cartridge, not this header.
  var movie="version 2\nemuVersion 91300\nrerecordCount 0\nromFilename game.nds\nromSerial TWL-"+Code+"-"+(Code[3]=='J'?"JPN":"USA")+"\n"+
    "guid "+clockId.Value.ToString("D").ToUpperInvariant()+"\nuseExtBios 0\nuseExtFirmware 0\nfirmLanguage 1\nadvancedTiming 0\njitBlockSize 75\n"+
    "rtcStart "+at.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'",CultureInfo.InvariantCulture)+"\nsavestate 0\nsram base64:"+
    Convert.ToBase64String(sram)+"\n|0|.............000 000 0 000|\n";
  File.WriteAllText(PathIn("clock.dsm"),movie,A);
 }
}
