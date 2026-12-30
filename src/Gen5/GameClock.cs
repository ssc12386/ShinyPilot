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
  using(var d=Popup("调节时间",544,266)){
   var card=Frame(d);card.SetBounds(12,12,520,84);
   var use=new CheckBox{Name="frameTime",Text="自定时钟",Checked=customClock,Font=Skin.Font(10,true),ForeColor=Skin.Ink};
   use.SetBounds(16,9,113,30);card.Controls.Add(use);
   var when=clockChoice??DateTime.Now;
   var date=new DateTimePicker{Name="startDate",AccessibleName="自选日期",Font=Skin.Font(11),Format=DateTimePickerFormat.Custom,
    CustomFormat="yyyy-MM-dd",MinDate=new DateTime(2000,1,1),MaxDate=new DateTime(2099,12,31,23,59,59),Value=when.Date};
   date.SetBounds(134,10,161,30);card.Controls.Add(date);
   var weekday=Caption(card,"",296,7,60,32);weekday.Name="selectedWeekday";weekday.TextAlign=ContentAlignment.MiddleCenter;
   var time=new DateTimePicker{Name="startTime",AccessibleName="启动时间",Font=Skin.Font(11),Format=DateTimePickerFormat.Custom,
    CustomFormat="HH:mm:ss",ShowUpDown=true,Value=when};
   time.SetBounds(359,10,143,30);card.Controls.Add(time);
   var hint=Caption(card,"",16,44,494,32);hint.ForeColor=Skin.Muted;
   Action refresh=()=>{
    date.Enabled=weekday.Enabled=time.Enabled=use.Checked;weekday.Text="周"+"日一二三四五六"[(int)date.Value.DayOfWeek];
    hint.Text=use.Checked?"下次打开游戏时从所选时间开始。重启工具也会保留。":"下次打开游戏时跟随系统时间。不会修改电脑时间。";
   };
   use.CheckedChanged+=(s,e)=>refresh();date.ValueChanged+=(s,e)=>refresh();refresh();
   var seedPanel=Frame(d);seedPanel.SetBounds(12,104,520,94);
   var pref=new CheckBox{Name="preferSeeds",Text="优先反查 Seed",Font=Skin.Font(10,true),Checked=preferSeeds,ForeColor=Skin.Ink};
   bool localShadow=BridgeShadowPage5;
   pref.SetBounds(16,8,168,30);seedPanel.Controls.Add(pref);
   if(localShadow){
    pref.Visible=false;pref.TabStop=false;
    Caption(seedPanel,"仅筛选当前鸟影",16,8,180,30);
   }
   Caption(seedPanel,"推进方式",210,8,76,30);
   var style=new ComboBox{Name="advanceStyle",DropDownStyle=ComboBoxStyle.DropDownList,Font=Skin.Font(10)};
#if GEN345
   style.Items.AddRange(new string[]{"请选择推进方式",NoBird,YesBird});style.SelectedIndex=advanceStyle;
#else
   style.Items.AddRange(new string[]{"自动","场景推进","优先聒噪鸟"});style.SelectedIndex=advanceStyle;
#endif
   style.SetBounds(295,9,207,30);seedPanel.Controls.Add(style);
   Caption(seedPanel,localShadow?"调整搜索范围后重新筛选。更换游戏时间不会保留鸟影。":"仅闪光时可软复位，不改时钟。没找到就按原方式推进。",16,39,496,24);
#if GEN345
   Caption(seedPanel,"使用聒噪鸟推进需先录音。更换方式后请重新读取。",16,63,496,24);
#else
   Caption(seedPanel,"自动模式在静止场景尝试聒噪鸟。更改后请重新读取。",16,63,496,24);
#endif
   var cancel=Btn(d,"",d.Close);cancel.Text="取消";cancel.SetBounds(292,214,104,38);d.CancelButton=cancel;
   var ok=Btn(d,"",()=>d.DialogResult=DialogResult.OK,true);
   ok.Text="保存设置";ok.Name="saveClock";ok.SetBounds(407,214,125,38);d.AcceptButton=ok;
   if(d.ShowDialog(owner)!=DialogResult.OK)return;
   if(use.Checked||clockChoice.HasValue)clockChoice=date.Value.Date.Add(new TimeSpan(time.Value.Hour,time.Value.Minute,time.Value.Second));
   customClock=use.Checked;
   if(!localShadow&&!BridgeShadowPage5)preferSeeds=pref.Checked;
#if GEN345
   if(style.SelectedIndex>0&&style.SelectedIndex!=advanceStyle)SetExplicitAdvance(style.SelectedIndex);
#else
   advanceStyle=style.SelectedIndex;
#endif
   SaveSettings();Note(p.Live?"游戏时间已保存，下次打开游戏生效。当前游戏时间不变。":"游戏时间已保存，下次打开游戏生效。");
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
