using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.IO;

partial class Window {
 Form Popup(string caption,int w,int h){
  var dialog=new Form{Text=caption,ClientSize=new Size(w,h),StartPosition=FormStartPosition.CenterParent,
   AutoScaleMode=AutoScaleMode.None,BackColor=Skin.Page,ForeColor=Skin.Ink,Font=Font,ShowInTaskbar=false,
   FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false};
  dialog.Load+=(s,e)=>FitPopup(dialog,Screen.FromControl(this).WorkingArea);
  return dialog;
 }
 internal static void FitPopup(Form d,Rectangle area){
  // Use the requested size for layout first, then clamp the containing window.
  if(d.Width<=area.Width&&d.Height<=area.Height){
   d.Bounds=FitWindow(d.Bounds,area,Size.Empty);return;
  }
  var content=d.ClientSize;
  d.AutoScroll=true;d.AutoScrollMinSize=content;
  d.Size=new Size(Math.Min(area.Width,d.Width+SystemInformation.VerticalScrollBarWidth),
                  Math.Min(area.Height,d.Height+SystemInformation.HorizontalScrollBarHeight));
  d.Location=new Point(area.Left+(area.Width-d.Width)/2,area.Top+(area.Height-d.Height)/2);
 }
 Label Caption(Control c,string value,int x,int y,int w,int h,bool bold=false){
  var b=LabelOn(c,10,bold);b.Text=value;b.SetBounds(x,y,w,h);return b;
 }
 int phoneRow,advanceChoice;
 Picker advancePicker;
 Label advanceLabel;
 int AdvanceIndex {get{return phoneRow>0?2+phoneRow:advanceChoice;}}
 void FillAdvance(Picker picker){
  picker.Items.Clear();
#if GEN345
  picker.Items.Add("请选择推进方式");picker.Items.Add(NoBird);picker.Items.Add(YesBird);
#else
  picker.Items.Add("自动（推荐）");picker.Items.Add("自然推进");picker.Items.Add("聒噪鸟");
#endif
  if(p.Game.Johto)for(int i=1;i<=6;i++)picker.Items.Add("电话 · 第 "+i+" 行");
  picker.SelectedIndex=AdvanceIndex;
 }
 void SelectAdvance(int index){
#if GEN345
  SetExplicitAdvance(index);
#else
  if(index<0||busy)return;
  phoneRow=Math.Max(0,index-2);
  advanceChoice=phoneRow>0?0:index;
  if(position!=null){
   position.Natural=advanceChoice==1;
   position.PhoneRow=position.SupportsPhone?phoneRow:0;
   RefreshTargets();
  }else Sync();
#endif
 }
 void InitAdvance(){
  advanceLabel=LabelOn(header,10,true);advanceLabel.Text="推进方式";
  advancePicker=List(header,10,32);advancePicker.AccessibleName="推进方式";
  advancePicker.SelectionChangeCommitted+=(s,e)=>SelectAdvance(advancePicker.SelectedIndex);
 }
 void SyncAdvance(bool on){
#if GEN345
  advanceLabel.Visible=advancePicker.Visible=false;
#else
  bool show=on&&page!=3&&Mode!=Kind.Delivery;
  advancePicker.Visible=advanceLabel.Visible=show;
  if(!show)return;
  advancePicker.Enabled=!busy;
  if(advancePicker.Items.Count!=(p.Game.Johto?9:3))FillAdvance(advancePicker);
  bool regular=position!=null&&!position.TimedLab&&position.Mode!=Kind.Generate&&position.Mode!=Kind.Starter;
  string auto=regular?(position.HasBirds?"自动 · 聒噪鸟":"自动 · 自然推进"):"自动（推荐）";
  if(position!=null&&position.PtGrass&&position.TimedLab)auto="自动 · 预约读档";
  if((string)advancePicker.Items[0]!=auto)advancePicker.Items[0]=auto;
  if(advancePicker.SelectedIndex!=AdvanceIndex)advancePicker.SelectedIndex=AdvanceIndex;
  string tip="自动查找队伍中任意位置的聒噪鸟。自然推进不会打开聒噪鸟的能力页。";
  if(regular)tip=position.HasBirds?"已找到第 "+position.BirdSlots+" 位的聒噪鸟，优先用第 "+position.ActiveBirdSlots+" 位推进。":position.MissingBirds;
  if(Mode==Kind.Starter)tip="御三家领取前队伍为空。选择自动或自然推进即可。";
  tips.SetToolTip(advancePicker,tip);
  int x=compact?8:exportNow.Left-248;
  advanceLabel.SetBounds(x,compact?3:15,78,32);
  advancePicker.SetBounds(x+78,compact?3:15,154,32);
  if(compact)trainerInfo.Visible=false;
  else trainerInfo.Width=Math.Max(0,x-trainerInfo.Left-10);
#endif
 }
 void ExportFastSource(){
  using(var d=new SaveFileDialog{FileName="FastDS-source.zip",Filter="FastDS 源码及许可|*.zip"}){
   if(d.ShowDialog(this)!=DialogResult.OK)return;
   try{
    var source=Pilot.Resource("FastDS-source.zip");
    using(var f=new FileStream(d.FileName,FileMode.CreateNew,FileAccess.Write))f.Write(source,0,source.Length);
   }catch(Exception ex){
    Journal.Failure("快速内核源码导出失败",ex);
    MessageBox.Show(this,"请选择新的文件名，并确认目录可以写入。已有文件未被覆盖。","快速内核源码");
   }
  }
 }
 void Options(){
  Button action=null;
  using(var d=Popup(T("选项","Options"),544,639)){
   var files=Frame(d);files.SetBounds(12,12,520,135);
   Caption(files,T("游戏与存档","Game & save"),16,8,401,28,true);
   Caption(files,T("游戏文件","Game"),16,39,100,24);Caption(files,rom.Text,117,39,380,24);
   Caption(files,T("存档文件","Save"),16,66,100,24);Caption(files,save.Text,117,66,380,24);
   Caption(files,T("「一键导出」选好位置后自动存档。「存档另存为」只导出已有进度。","Uses a separate copy. Save in game before closing the emulator."),16,95,490,30).ForeColor=Skin.Muted;
   var commands=Frame(d);commands.SetBounds(12,159,520,155);
   Button[] actions=LocalGame.Packaged?new Button[]{self,export,restore,manual}:new Button[]{pick,self,export,restore,manual};
   for(int i=0;i<actions.Length;i++){
    Button current=actions[i];
    var btn=Btn(commands,"",()=>{action=current;d.Close();});btn.Text=current.Text;btn.Enabled=current.Enabled;
    btn.BackColor=Skin.Head;btn.Font=Skin.Font(10,true);btn.SetBounds(14+i%3*166,12+(i/3)*44,158,36);
   }
   var source=Btn(commands,"",ExportFastSource);
   source.Text="快速内核源码";source.SetBounds(346,56,158,36);source.BackColor=Skin.Head;source.Font=Skin.Font(10,true);
   var diag=Btn(commands,"",ExportLog);diag.SetBounds(14,102,158,36);diag.Text="导出诊断日志";
   Caption(commands,"双屏默认静音，手动游戏每两分钟留档。",182,101,329,39);
   Picker row=null;
   {
    var phone=Frame(d);phone.SetBounds(12,321,520,85);
    Caption(phone,"推进方式",16,9,130,32,true);
    row=List(phone,10);FillAdvance(row);row.SetBounds(161,9,335,32);
    Caption(phone,p.Game.Code=="CPUJ"&&page==1&&Mode==Kind.Starter?"允许调整模拟器时间后，可在副本中加速领取搭档。":p.Game.Johto?"生蛋默认自动选择电话联系人。也可以手动指定行号。":"聒噪鸟放任意位置即可。两只相邻更快，甜甜香气仍由队首使用。",16,44,495,31);
   }
   var saveSeeds=SeedPanel(d,414);
   var saveClock=ClockPanel(d,498);
   var done=Btn(d,"",d.Close,true);done.Text=T("关闭","Close");done.SetBounds(435,d.ClientSize.Height-54,97,39);d.CancelButton=done;
   d.ShowDialog(this);
   SelectAdvance(row.SelectedIndex);saveClock();saveSeeds();
  }
  if(action!=null)action.PerformClick();
 }
 void AdjustClock(){
  using(var d=Popup("调节时间",544,239)){
   var saveClock=ClockPanel(d,12);
   var saveSeeds=SeedPanel(d,96);
   var cancel=Btn(d,"",d.Close);cancel.Text="取消";cancel.SetBounds(292,186,104,38);d.CancelButton=cancel;
   var save=Btn(d,"",()=>{saveClock();saveSeeds();d.Close();},true);
   save.Text="保存设置";save.Name="saveClock";save.SetBounds(407,186,125,38);d.AcceptButton=save;
   d.ShowDialog(this);
  }
 }
 Action ClockPanel(Form d,int y){
   var clock=Frame(d);clock.SetBounds(12,y,520,76);
   var custom=new CheckBox{Text="自定时钟",Name="frameTime",Font=Skin.Font(10,true),Checked=p.RtcStart.HasValue,ForeColor=Skin.Ink};
   custom.SetBounds(16,7,123,30);clock.Controls.Add(custom);
   var weekdays=new[]{"周日","周一","周二","周三","周四","周五","周六"};
   var start=p.RtcStart??lastClockChoice??DateTime.Now;
   bool usedCustom=custom.Checked;
   var date=new DateTimePicker{Name="startDate",AccessibleName="自选日期",Format=DateTimePickerFormat.Custom,
    CustomFormat="yyyy-MM-dd",MinDate=new DateTime(2000,1,1),MaxDate=new DateTime(Pilot.ClockYearLimit,12,31,23,59,59),
    ShowUpDown=false,Font=Skin.Font(11),Value=start.Date};
   date.SetBounds(143,8,163,32);clock.Controls.Add(date);
   var weekday=Caption(clock,weekdays[(int)start.DayOfWeek],306,6,56,32);
   weekday.Name="selectedWeekday";weekday.TextAlign=ContentAlignment.MiddleCenter;
   date.ValueChanged+=(sender,e)=>weekday.Text=weekdays[(int)date.Value.DayOfWeek];
   var time=new DateTimePicker{Name="startTime",AccessibleName="启动时间",Format=DateTimePickerFormat.Custom,
    CustomFormat="HH:mm:ss",ShowUpDown=true,Font=Skin.Font(11),Value=start};
   time.SetBounds(362,8,137,32);clock.Controls.Add(time);
   var day=List(clock,10);day.Items.Add("系统日期");
   foreach(var label in weekdays)day.Items.Add("本周"+label);
   int customDate=day.Items.Add("自选日期…");
   day.Name="weekday";day.SelectedIndex=p.RtcDay+1;day.SetBounds(143,7,163,30);
   var hour=List(clock,10);hour.Items.Add("系统小时");
   for(int i=0;i<24;i++)hour.Items.Add(i.ToString("D2")+" 时");
   hour.Name="clockHour";hour.SelectedIndex=p.RtcHour+1;hour.SetBounds(324,7,175,30);
   var note=Caption(clock,"",16,41,495,28);
   Action mode=()=>{
    date.Visible=weekday.Visible=time.Visible=custom.Checked;day.Visible=hour.Visible=!custom.Checked;
    note.Text=custom.Checked?"点箭头选日期。下次打开游戏生效，重启工具也会保留。":"勾选「自定时钟」可自选日期和时间。只影响游戏时钟。";
   };
   custom.CheckedChanged+=(sender,e)=>{usedCustom|=custom.Checked;mode();};mode();
   if(!usedCustom&&!lastClockChoice.HasValue&&hour.SelectedIndex>0)time.Value=start.AddHours(hour.SelectedIndex-1-start.Hour);
   hour.SelectedIndexChanged+=(sender,e)=>{
    if(!usedCustom&&!lastClockChoice.HasValue&&hour.SelectedIndex>0)time.Value=time.Value.AddHours(hour.SelectedIndex-1-time.Value.Hour);
   };
   int previousDay=day.SelectedIndex;
   day.SelectedIndexChanged+=(sender,e)=>{
    if(day.SelectedIndex!=customDate){previousDay=day.SelectedIndex;return;}
    day.SelectedIndex=previousDay;
    custom.Checked=true;
    date.Focus();
   };
   return ()=>{
   var t=time.Value;
   if(usedCustom)lastClockChoice=date.Value.Date.Add(new TimeSpan(t.Hour,t.Minute,t.Second));
   p.RtcStart=custom.Checked?lastClockChoice:null;
   p.RtcDay=day.SelectedIndex-1;p.RtcHour=hour.SelectedIndex-1;
   SaveClockSettings();
   };
 }
 void Guide(){
  using(var dialog=page==1?StaticGuide():FieldGuide())dialog.ShowDialog(this);
  if(page==1){station.Clear();Sync();}
 }
 internal Form FieldGuide(){
  bool egg=page==2,id=page==3;
  var modes=egg?new[]{Kind.Generate,Kind.Egg}:id?new[]{Kind.Id}:new[]{Kind.Grass,Kind.Surf,Kind.OldRod,Kind.GoodRod,Kind.SuperRod};
  string[] items=egg?new[]{T("生蛋前","Before generation"),T("有蛋待领","Egg ready")}:id?new[]{T("表里 ID","Trainer ID")}:new[]{T("陆地 · 草丛","Land · Grass"),T("水面 · 冲浪","Water · Surf"),T("破旧钓竿","Old Rod"),T("好钓竿","Good Rod"),T("厉害钓竿","Super Rod")};
  bool marsh=!egg&&!id&&p.Game.Version==Edition.Platinum;
  bool park=!egg&&!id&&p.Game.Johto;
  int waterStart=5+Area4.Parks.Length,ruins=waterStart+Area4.WetParks.Length;
  var entries=new StaticEncounter[park?ruins+1:marsh?11:5];
  if(park){
   Array.Resize(ref modes,entries.Length);Array.Resize(ref items,entries.Length);
   for(int i=5;i<ruins;i++){
    bool water=i>=waterStart;
    int area=water?Area4.WetParks[i-waterStart]:i-5;
    entries[i]=StaticEncounter.Park(area,water);
    modes[i]=entries[i].Mode;items[i]="狩猎地带 · "+Area4.Parks[area]+(water?" · 水面":"");
   }
   entries[ruins]=StaticEncounter.Ruins();modes[ruins]=Kind.Grass;items[ruins]="阿露福遗迹 · 未知图腾";
  }
  if(marsh){
   Array.Resize(ref modes,11);Array.Resize(ref items,11);
   for(int area=1;area<=6;area++){
    entries[4+area]=StaticEncounter.Marsh(area-1);modes[4+area]=Kind.Grass;items[4+area]=T("大湿地 · "+area+" 区","Great Marsh · Area "+area);
   }
  }
  string label=egg?T("孵蛋站位图与刷法","Breeding positions"):id?T("表里 ID · 停手画面","Trainer ID · When to stop"):T("野生站位图与刷法","Wild positions");
  var d=Popup(p.Game.Label(en)+"   "+label,560,Math.Min(708,Math.Max(458,Screen.FromControl(this).WorkingArea.Height-65)));
  int height=d.ClientSize.Height;
  var item=List(d);item.Name="positionKind";
  Fill(item,items,egg?position!=null&&position.Mode==Kind.Egg?1:0:Math.Max(0,Array.IndexOf(modes,Mode)));
  if(park&&position!=null&&position.Area!=null){
   var area=position.Area;
   if(area.Safari){
    int water=Array.IndexOf(Area4.WetParks,area.SafariArea);
    item.SelectedIndex=position.Mode==Kind.Surf&&water>=0?waterStart+water:5+area.SafariArea;
   }else if(position.Map==315)item.SelectedIndex=ruins;
  }
  if(marsh&&position!=null&&position.Mode==Kind.Grass&&position.Map>=504&&position.Map<=509)item.SelectedIndex=position.Map-499;
  item.SetBounds(15,12,530,32);item.Enabled=!id;
  var card=Frame(d);card.SetBounds(12,55,536,height-125);
  var picture=Picture(card,new Rectangle(12,12,512,height-328));
  var open=Btn(card,"",()=>ViewShot(picture));open.Text=T("放大截图","Enlarge");open.ForeColor=Skin.Blue;
  open.SetBounds(10,picture.Bottom+4,122,31);
  var real=Btn(card,"",()=>CaptureShot(picture,open));real.Name="capture";real.Text=T("截取上屏","Capture");real.ForeColor=Skin.Blue;
  real.SetBounds(141,open.Top,129,31);
  var place=Caption(card,"",18,open.Bottom+8,500,30,true);
  var how=Caption(card,"",18,place.Bottom+6,500,104);how.TextAlign=ContentAlignment.TopLeft;
  var help=Caption(d,T("站好后，回到工具点击「读取当前位置」。","Return and click Read current position."),15,height-60,419,45,true);
  var close=Btn(d,"",d.Close,true);close.Text=T("关闭","Close");close.SetBounds(449,height-55,98,40);d.CancelButton=close;
  Action update=()=>{
   int i=item.SelectedIndex;
   if(i<0)return;
   ShowPicture(picture,open,real,entries[i],modes[i],items[i]);
   if(id){
    place.Text=p.Game.Johto?T("新游戏 · 博士对话","New game · Professor"):T("新游戏 · 电视画面","New game · TV");
    how.Text=p.Game.Johto?T("打开独立新游戏，选择开始冒险，完成取名。停在博士最后一句对白，先不要按 A。未匹配实际生成时机会停止。","Start a new adventure. Finish naming and stop at the professor’s final line before pressing A."):Hint();
   }else if(egg){
    place.Text=p.Game.Johto?T("34 号道路 · 培育屋外","Route 34 · Day Care"):T("随意镇 · 培育屋外","Solaceon Town · Day Care");
    how.Text=i==1?T("队伍留一个空位，面朝培育屋爷爷，不要按 A。读取后选取满意的个体值再刷取。","Keep a free slot and face the Day-Care Man without pressing A. Read, then choose the desired IVs."):
     T("寄放相容的亲代，站在图示空地。不变之石会改变生蛋消耗，工具按实际 PID 核验。","Deposit compatible parents. Everstones may change the number of PID draws. Leave space to walk in both directions. ")+
     (p.Game.Johto?T("默认自动选择电话联系人，也可在选项中指定。跨过目标会回退。","Phone contacts are tried automatically unless you select a row. "):T("宝可表切换到抛硬币。","Select Coin Toss on the Pokétch. "))+T("生蛋后面朝爷爷再读取。","Read again at the Day-Care Man after generation.");
   }else if(park&&i==ruins){
    place.Text=items[i]+" · 地下大厅";
    how.Text="先解开至少一块拼图。关闭收音机后站在大厅地板上，将队首的光标停在甜甜香气上。选择陆地模式读取，再从高级筛选中选择已解锁的形态。";
   }else if(park&&i>=waterStart){
    place.Text=items[i]+" · 甜甜香气";
    how.Text="入场并留有狩猎球，在图示区域使用冲浪进入水面。携带会甜甜香气的队首，将光标停在招式上。选择水面模式后读取。";
   }else if(park&&i>=5){
    place.Text=items[i]+" · 甜甜香气";
    how.Text="先入场并留有狩猎球。区域位置可调整，请按地形和区域名找草地。队首的场外招式只留甜甜香气，打开队伍，光标停在招式上再读取。出现种类按当前区块、放置天数和时段计算。";
   }else if(marsh&&i>=5){
    place.Text=items[i]+" · 甜甜香气";
    how.Text="入场后确认还有狩猎球。站在图示草地，选择陆地模式。队首的场外招式只保留甜甜香气，打开队伍，把光标停在招式上后读取。每日出现的种类以读取结果为准。";
   }else if(i>=2){
    place.Text=p.Game.Johto?T("水边 · 图中为 34 号道路","Shore · Route 34 shown"):T("水边或冲浪中 · 图中为 219 号道路","Shore or surfing · Route 219 shown");
    how.Text=T("将「"+items[i]+"」登记到 Y 键"+(p.Game.Johto?"的第一快捷栏":"")+"。面朝可钓鱼的水面，关闭菜单后读取。工具会试钓并回退，选定目标后自动抛竿和收竿。","Register the "+items[i]+" to Y"+(p.Game.Johto?" in the first slot":"")+". Face fishable water and close the menu. Read to test and rewind, then select a target for automatic casting and reeling.");
   }else{
    place.Text=i==0?T("进入能遇敌的草丛或洞窟","Enter grass or a cave"):T("使用冲浪，进入能遇敌的水面","Surf on encounter water");
    how.Text=T("队首只带「甜甜香气」这一个场外招式。到达目标位置后，打开队伍菜单，把光标停在「甜甜香气」上，先不要按 A。回到工具选择对应的陆地或水面，再读取。","Sweet Scent should be the lead’s only field move. Open the party menu and highlight it without pressing A. Select Land or Surf on the main page, then read.");
    if(p.Game.Johto&&!en)how.Text+=" 选用电话时，在选项指定联系人行号。基础用时不含遇敌回退。";
   }
  };
  item.SelectedIndexChanged+=(s,e)=>update();update();
  return d;
 }
}
