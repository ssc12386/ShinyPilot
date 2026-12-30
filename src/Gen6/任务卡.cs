using System;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

partial class Pilot {
 sealed partial class PilotWorkspace {
   void Link(string text,int x,int y,int width,Action action,bool enabled=true,int align=2){
     bool hot=Hit(text,x,y,width,35,action,enabled);
     TextAt(text,x,y,width,35,13,!enabled?0x979da6:hot?Ink:Dim,false,align);
   }
   void Check(string caption,int x,int y,int width,CheckBox c,int height=36){
     bool enabled=c.Enabled&&EnabledNow;
     bool hot=Hit(caption,x,y,width,height,()=>c.Checked=!c.Checked,enabled);
     DrawCheck(caption,x,y,width,height,c.Checked,enabled,hot);
   }
   void Drop(string name,string value,int x,int y,int width,Action show,bool enabled=true,bool selected=false){
     bool hot=Hit(name,x,y,width,41,show,enabled);
     Box(x,y,width,41,selected?Selected:enabled?White:Paper,6,hot?Amber:selected?0xffdf83:Line);
     TextAt(value,x+13,y,width-(enabled?44:20),41,14,enabled||selected?Ink:Dim,selected);
     if(enabled)Art("ChevronDownmuted",x+width-28,y+12,16,16);
   }
   void MainAction(){
     int top=h-119;
     bool on=app.opened;
     if(app.busy){
        if(app.stop.Visible)ActionBox("停止",53,top,316,43,0xb93838,app.Cancel,app.stop.Enabled);
        else ActionBox("正在准备…",53,top,316,43,Gold,()=>{},false);
        return;
     }
     if(Page==3){
       if(Player!=null||app.firstSaveReady){
          ActionBox("另开新游戏",53,top,316,43,Gold,app.NewIDWindow,on);return;
       }
       if(app.CanBeginId){
          if(!app.HasName&&!on){
             ActionBox("打开新游戏",53,top,316,43,Gold,()=>app.NewGame());return;
          }
          if(!app.HasName&&on){ActionBox("读取取名结果",53,top,316,43,Gold,app.ReadHere,app.read.Enabled||app.v>=2);return;}
          ActionBox(app.HasIdRequest?"开始刷取":"列出 ID",53,top,316,43,Gold,app.BeginId,app.start.Enabled);return;
       }
       ActionBox("重新筛选",53,top,316,43,Gold,app.apply.PerformClick,app.apply.Visible&&app.apply.Enabled);return;
     }
     if(!Live){ActionBox("导入存档",53,top,316,43,Gold,Import);return;}
     if(app.HelperOnly28){
        ActionBox("打开"+app.HelperTitle28,53,top,316,43,Gold,()=>app.RefreshAreaAndThen(app.Assist),app.CanReadArea);return;
     }
     if(app.CanReadArea&&app.selected.CanRead&&!app.ActionsOpen){
        ActionBox("读取当前位置",53,top,316,43,Gold,app.ReadHere);return;
     }
     bool completed=!app.ready&&app.rows.Count>0;
     if(completed&&app.paused){
        ActionBox("查看选中目标",53,top,316,43,White,app.Details,app.Current!=null);
        return;
     }
     if(app.ready&&app.apply.Visible){
       ActionBox("重新筛选",53,top-45,316,38,Gold,app.apply.PerformClick,app.apply.Enabled);
       bool reread=app.read.Visible&&app.read.Text!="重新筛选";
       if(reread)ActionBox(app.read.Text,53,top,app.paused?153:316,43,Dark,app.ReadHere,app.read.Enabled);
       if(app.paused)ActionBox("恢复手动",reread?216:53,top,reread?153:316,43,White,app.Toggle);
       return;
     }
     string label=!app.ActionsOpen?app.BlockedBy:app.selected.Locked?"已锁闪":app.read.Text;
     ActionBox(label,53,top,316,43,Gold,app.ReadHere,app.ActionsOpen&&app.read.Enabled&&app.read.Visible);
   }
   void Filters(){
     Box(29,173,364,h-228,White,11,Edge);
     TextAt(taskNames[Page],52,190,123,35,18,Ink,true);
     if(Page==1)Link("查找定点",168,190,88,app.FindTarget);
     bool guide=Hit("查看站位图",268,190,101,35,Guide);
     string guideLabel=Page==3?app.v<2?"停手画面":"刷取说明":app.Visit&&!app.guide.Enabled||Page==1&&StationScene.For(app.selected)==null?"查看说明":"查看站位图";
     Art("CircleHelpmuted",272,199,17,17);TextAt(guideLabel,291,190,78,35,13,guide?Ink:Dim,false,2);
     if(Page==3){IdPanel();MainAction();return;}
     var r=app.selected;
     string text=Page==1?r.Title+(r.Bin?" · "+r.Level+" 级":""):Page==2?r.Number==0?"根据双亲判断子代":r.Title:r.Kind=="群战"?"甜甜香气 · 群战":r.DisplayKind;
     if(Page==1&&r.Locked)text+="   ·   锁闪";
     Drop("选择目标",text,53,234,316,TargetMenu,true,true);
     string note=app.hint.Text;
     if(Page==1&&r.Kind=="剧情赠送")
        note="队伍留一格。战后等到「加入队伍」。\n看到红箭头就停，先别按 A。";
     else if(Page==1&&r.Kind=="无限船票")
        note="用无限船票上岛，和"+r.Title+"互动。\n停在白色叫声气泡和红箭头处。";
     else if(Page==1&&r.BirchGift)
        note="队伍留一格，在包里选"+r.Title+"。\n停在「是 / Yes / はい」，先别按 A。";
     else if(Page==1&&r.Place=="高空")
        note=(r.Number>=641?"从茵郁市起飞，靠近雷云。":"从武斗镇起飞，靠近时空裂缝。")+"\n停在「是 / Yes / はい」，先别确认。";
     else if(Page==1&&(r.Kind=="化石复活"||r.Kind=="御三家"&&r.V<2&&r.Number<10))
        note=(r.Kind=="化石复活"?"交付化石再回来，留一个空位。":"留一格，回研究所三楼补领。")+"\n停在嘱咐你照顾"+r.Title+"的那句话。";
     else if(Page==1&&r.Number==131)
        note="12 号道路领拉普拉斯，停在「是」。\n性格固定坦率，HP 31，其余 20。";
     else if(Page==1&&r.Number==352)
        note="等变隐龙现身，看到「发动袭击」\n那句的红箭头就停，先别确认。";
     else if(Page==1&&(r.Number==249||r.Number==250||r.Number==485||r.Kind=="幻之地点"))
        note=(r.Number==249?"从海紫堇西侧水面潜到控制室。":r.Number==250?"沿海紫堇上层横梁走到尽头。":"到指定地点调查圆环。")+"\n停在「是 / Yes / はい」，先别确认。";
     else if(Page==0&&r.Kind.EndsWith("钓竿"))
        note="把"+r.Kind+"设为唯一的 Y 键道具。\n"+(app.v==0&&r.Kind=="好钓竿"?"面向水面。21 号道路请站西岸。":"面向水面站稳，先别抛竿。");
     if(!app.ActionsOpen&&app.BlockedBy!="等待载入存档"&&app.BlockedBy!=SiteReview.Pending)note=app.BlockHelp(app.BlockedBy);
     if(!app.ActionsOpen&&app.BlockedBy==SiteReview.Pending)note="此位置暂不支持自动读取。\n点击查看说明，或选择其他目标。";
     if(app.HelperOnly28)note=app.HelperNote28();
     if(r.Locked)note="这个来源锁闪，已停用刷取。\n其他来源可在「查找定点」中查看。";
     if(Page==2&&app.ActionsOpen)note=app.ready?app.hunt.PairText+"\n"+(app.hunt.CanRefilterEgg?"保留首蛋，按选中时机领第二颗。":app.hunt.ProtectFirst?"当前蛋已闪光，优先保留。":app.hunt.NeedsSecondEgg?"刷下一颗，首蛋一并保留。":"按选中时机领取当前蛋。"):"步行站在领蛋人正下方一格。\n建议留两格，先把队里的蛋存入电脑。";
     if(Page==2&&app.ready&&app.rows.Count==0&&!String.IsNullOrEmpty(app.hunt.NoEggText))note=app.hunt.NoEggText;
     if(Page==2&&app.ready&&app.hunt.CanRefilterEgg&&app.rows.Count==0)
        note="首蛋已保留，第二颗还没领。\n调整范围或条件，点「重新筛选」。";
     if((Page==1||Page==2)&&!String.IsNullOrEmpty(app.fixedNotice))note=app.hint.Text;
     string extra=Page==2&&app.ready&&app.rows.Count==0?app.hunt.NoEggText:null;
     Hint(note,285,()=>ShowNote(app.desc.Text,!String.IsNullOrEmpty(extra)?extra:
          Page==1&&app.ActionsOpen&&String.IsNullOrEmpty(app.fixedNotice)?r.Instructions:app.hint.Text));
     if(app.HelperOnly28){
        string approved=SiteReview.Area(r);
        string seen=app.checkingPlace?"正在核对":app.fieldLabel==""?"尚未确认":app.fieldLabel;
        Choice("已核地点",approved,357,()=>{},false);
        Choice("当前位置",seen,402,()=>{},false);
        bool radar=r.Kind=="宝可追踪";
        TextAt(radar?"读取队伍和闪草候选位置":"读取"+DB.Name(r.Number)+"的搜索等级",53,493,316,35,15,Ink,true);
        TextAt(radar?"连锁数和音乐需自己确认。":"搜索等级和连锁数分开计算。",53,531,316,31,14,Dim);
        TextAt("只读取现场，不会自动移动或战斗。",53,562,316,31,14,Dim);
        MainAction();return;
     }
     TextAt("搜索范围（次）",53,356,163,40);EntryFrame(0);
     Check("仅闪光",53,403,113,app.shiny,34);
     bool more=Hit("筛选条件",271,403,98,34,app.Settings,app.more.Enabled);
     Art("SlidersHorizontalmuted",282,412,16,16);
     TextAt("筛选条件",306,403,63,34,13,more?Ink:Dim,false,2);
     if(Page==0){
       string place=app.PreviewArea;
       if(place=="")place=app.checkingPlace?"正在识别":app.fieldLabel!=""?app.fieldLabel:app.CanPreviewArea?"未确认，点此手选":app.opened?"未确认":"进入游戏后识别";
       if(r.Scent&&app.LocatedScent)place=app.hunt.ScentPlace;
       else if(r.Scent&&!app.checkingPlace&&app.scentArea.SelectedIndex>0)place=app.scentArea.Text;
       Choice("地点",place,489,AreaMenu,app.CanPreviewArea);
       bool speciesOk=app.WildList||app.rows is ScentRows;
       string name=app.WildList?(app.hunt.Wanted>0?DB.Name(app.hunt.Wanted):"全部已测种类"):
          app.wantedWild>0?DB.Name(app.wantedWild):app.Current!=null&&app.Current.P!=null?DB.Name(app.Current.P.Species):speciesOk?"选择可刷种类":"读取后可选";
       Choice("种类",name,446,SpeciesMenu,speciesOk&&app.ready&&!app.dirty);
       if(r.Chain)ActionBox("连锁助手",53,535,144,37,White,app.Assist,app.assist.Enabled);
       else if(app.WildList&&app.hunt.CanSample)ActionBox(app.hunt.MoreCasts?"继续试钓":"再测一条路线",53,535,144,37,White,app.AnotherWild,app.ready&&!app.dirty);
       if(app.CheckedAreas.Length==0)Link("可用地点",230,536,139,()=>app.Tools(0));
       if(app.opened&&!r.Locked&&!app.ready&&!r.Scent&&!r.WaterScent&&app.rows.Count==0)
         Link(app.watching==null?"开战自动暂停":"取消监测",53,579,154,app.WatchBattle,app.watchButton.Enabled,0);
     }else{
       if(Page==2){
          Choice("寄放屋",r.Place,446,KindMenu);
          Check("领到后自动孵化",53,489,180,app.hatchEgg);
          Link("查看双亲",239,489,130,app.Assist,app.save!=null);
       }
       else{
          string flag=r.Locked?"锁闪":app.Flag(r);
          TextAt("地点",53,446,72,37);TextAt(r.Place.Replace("(丰缘)","")+"  ·  "+flag,124,446,245,37,14,Dim,false,2);
          Choice("来源",app.kind.Text,489,KindMenu);
       }
       string check=r.Missing(app.save);
       if(Page==1&&r.Locked)Link("查看锁闪说明",53,533,126,()=>ShowNote(r.Title+" · 锁闪",r.Reason),true,0);
       else if(check!=""&&app.save!=null)TextAt(check,53,533,316,51,13,0x99610d,false,0,true);
       else if(Page==1)Link("查看停手要求",53,533,126,()=>ShowNote(app.desc.Text,app.hint.Text),true,0);
     }
     MainAction();
   }
   void Hint(string value,int y,Action details){
     string s=(value??"").Trim().Replace("\r","");
     bool hot=Hit("操作提示",53,y,316,59,details);
     Box(53,y,316,59,hot?Selected:Paper,7);
     Art("MapPinmuted",65,y+12,17,17);
     int next=s.IndexOf('\n');
     int limit=Math.Min(s.Length,32);
     if(next>=0)limit=Math.Min(next,limit);
     int width=R(0,0,264,21).Width;
     while(limit>1&&TextRenderer.MeasureText(s.Substring(0,limit),FontAt(13,false),Size.Empty,TextFormatFlags.NoPadding|TextFormatFlags.SingleLine).Width>width)limit--;
     if(next<0||next>limit){
        next=limit;
        if(limit<s.Length)for(int i=limit-1;i>=Math.Max(6,limit-7);i--){
           if("。，；、！？ ".IndexOf(s[i])>=0){next=i+1;break;}
        }
     }
     string a=s.Substring(0,next),b=Clean(s.Substring(next));
     TextAt(a,91,y+(b.Length>0?7:18),266,21,13,Dim);
     if(b.Length>0)TextAt(b,91,y+29,266,21,13,Dim);
   }
   void ShowNote(string title,string detail){
     MessageBox.Show(app.TopLevelControl,detail??"",String.IsNullOrWhiteSpace(title)?"操作说明":Clean(title),MessageBoxButtons.OK,MessageBoxIcon.Information);
   }
   void IdPanel(){
     IdLabels();
     EntryFrame(1);EntryFrame(2);
     Check("不限",148,248,71,app.anyTid);
     Check("不限",148,305,71,app.anySid);
     ActionBox("主角起名",53,351,151,38,Gold,app.OpenKeyboard,EnabledNow&&app.CanBeginId&&app.typeName.Enabled);
     Link(app.filter.TSV<0?"筛选 TSV":"TSV "+app.filter.TSV.ToString("D4"),262,353,107,app.Settings,!app.IdConfirmed&&app.save==null);
     string note=app.IdConfirmed||app.save!=null?app.hint.Text:
       app.ready?"选中右侧一行，再点「刷选中 ID」。\n修改条件后请重新筛选。":
       app.HasIdRequest?"设置好主角名后点「开始刷取」。\n命中后自动保存并导出。":
       app.v<2?"设置主角名、语言和形象。\n点「列出 ID」，再选中目标。":
       "设置主角名、语言和性别。\n点「列出 ID」，再选中目标。";
     Hint(note,IdAdvice,()=>ShowNote("表里 ID",DeskText(app.hint.Text)));
     if(EntryVisible(0)){
        TextAt(app.v<2?"最大额外推进":"最大重选次数",53,IdRange,163,40);EntryFrame(0);
     }else TextAt("按表 ID 反查开局时间",53,IdRange,316,40,14,Dim);
     string chosen=app.HasName?app.trainerName.Text:"未设置";
     TextAt("主角",53,NameY,72,40,14,Dim);
     TextAt(chosen,123,NameY,246,40,14,app.HasName?Ink:Dim,app.HasName,2);




     bool xy=app.v<2;
     Drop("游戏语言",Lang,53,568,xy?98:151,LanguageMenu,app.trainerLang.Enabled);
     Drop("主角性别",app.trainerGender.Text,xy?159:215,568,xy?103:154,GenderMenu,app.trainerGender.Enabled);
     if(xy)Drop("主角形象","形象 "+(app.appearance+1),270,568,99,app.ChooseCompactLook,app.CanBeginId);
     if(!xy&&app.opened&&app.ready&&app.read.Visible&&!app.idPages.Visible)
       Link(app.read.Text,53,609,316,app.read.PerformClick,app.read.Enabled,0);
     else PlaceRow();
   }
   void PlaceRow(){
     var p=Player;
     var place=Live?app.newPlace:app.SelectedPlace;
     string area=p!=null?p.ConsoleText:place!=null?place.ConsoleName:"未设置";
     string pattern=p!=null&&p.Pattern>=0?p.PatternText:place!=null?place.Form:"未读取";
     PlaceButton("主机地区","主机地区 · "+area,53,151,false);
     PlaceButton("彩粉蝶","彩粉蝶 · "+pattern.Replace("花纹",""),215,154,true);
   }
   void PlaceButton(string label,string caption,int x,int width,bool patterns){
     bool hot=Hit(label,x,613,width,31,()=>PlaceMenu(patterns),!app.busy);
     Box(x,613,width,31,hot?Selected:Paper,6);
     TextAt(caption,x+9,613,width-28,31,13,hot?Ink:Dim);
     if(!Live)Art("ChevronDownmuted",x+width-20,622,13,13);
   }
   void PlaceMenu(bool patterns){
     var p=Player;
     if(Live||p!=null){
       string desc=p!=null?p.LocaleText:app.newPlace!=null?app.newPlace.Title:"未设置";
       string pattern=p!=null&&p.Pattern>=0?p.PatternText:app.newPlace!=null?"预计"+app.newPlace.Form:"未读取";
       ShowNote("主机地区与彩粉蝶",desc+"\r\n彩粉蝶 · "+pattern+"\r\n\r\n已有进度保留原花纹。另开新游戏可重新选择。");return;
     }
     ClosePicker();pickerPage=3;
     var entries=new List<TargetPicker.Entry>();
     var current=app.SelectedPlace;
     IEnumerable<ConsolePlace> locations=ConsolePlace.Selectable;
     var order=locations.OrderBy(l=>patterns?l.Pattern:l.ConsoleId)
         .ThenBy(l=>!patterns?0:l==current?0:l.Country==current.Country?1:l.ConsoleId==current.ConsoleId?2:3)
         .ThenBy(l=>l.Country).ThenBy(l=>l.Region);
     foreach(var item in order){
       var place=item;
       string title=place.Nation+(place.City.Length==0?"":" / "+place.City);
       string detail=place.ConsoleName+" · "+place.Form;
       string words=title+" "+detail+" "+place.CountryEn+" "+place.CityEn+" "+place.SearchAliases;
       entries.Add(new TargetPicker.Entry{Title=patterns?place.Form+" · "+title:title+" · "+detail,Group=place.ConsoleName,ChoiceKey=patterns?place.Form:null,Current=place==current,
         Matches=q=>words.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0,
         Select=()=>{lastChosenPlace=app.preferredPlace=place;app.Status("新游戏 · "+Lang+" · "+place.ConsoleName+" · "+place.Title+" · 彩粉蝶"+place.Form);PlaceResults();Invalidate();}});
     }
     var anchor=RectangleToScreen(R(53,613,316,31));anchor.Width=Math.Max(anchor.Width,445);
     picker=new TargetPicker(entries,anchor,run=>{
       if(Visible&&Page==3&&!Live&&!app.suiteAway)SafeRun(run);
     },"全部主机",patterns?"按花纹或地点搜索":"搜索国家、城市或花纹");
     picker.Text=patterns?"选择彩粉蝶花纹":"选择主机地区";
     picker.Controls["category"].AccessibleName="主机分区";
     picker.Controls["targets"].AccessibleName="地区与花纹";
     picker.Controls["query"].AccessibleName="搜索国家、城市或花纹";
     picker.Show(app.TopLevelControl);
   }
   void PickerMenu(ComboBox picker,Action<int> selected){
      var menu=Menu();menu.MinimumSize=new Size(X(150),0);
      for(int n=0;n<picker.Items.Count;n++){
         int i=n;Add(menu.Items,picker.GetItemText(picker.Items[i]),()=>selected(i),picker.SelectedIndex==n);
      }
      Pop(menu);
   }
   void KindMenu(){PickerMenu(app.kind,i=>app.kind.SelectedIndex=i);}
   void AreaMenu(){
      if(!app.CanPreviewArea)return;
      int ticket=app.placeGeneration;
      var old=app.selected;var owner=app.save;
      Func<bool> current=()=>ticket==app.placeGeneration&&old==app.selected&&owner==app.save&&app.CanPreviewArea;
      if(old.Scent){PickerMenu(app.scentArea,i=>{if(current())app.ChooseScentArea(i);});return;}
      var menu=Menu();
      foreach(string key in new[]{""}.Concat(app.CheckedAreas)){
         string name=key;
         Add(menu.Items,name==""?ScentMap.Auto:name,()=>{if(current())app.PreviewAreaOnly(name);},app.PreviewArea==name);
      }
      Pop(menu);
   }
   void GenderMenu(){if(app.CanBeginId)PickerMenu(app.trainerGender,i=>app.trainerGender.SelectedIndex=i);}
   void LanguageMenu(){
     if(Live){app.Status("新游戏启动后语言已固定，请另开新游戏切换。");return;}
     PickerMenu(app.trainerLang,i=>app.trainerLang.SelectedIndex=i);
   }
   void PageMenu(){PickerMenu(app.idPages,i=>app.idPages.SelectedIndex=i);}
   TargetPicker picker;
   int pickerPage;
   void ClosePicker(){
     if(picker!=null&&!picker.IsDisposed)picker.Close();
     picker=null;
   }
   void TargetMenu(){
     if(Page==0){
       var m=Menu();m.MinimumSize=new Size(X(316),0);
       foreach(bool water in new[]{false,true}){
          if(water)m.Items.Add(new ToolStripSeparator());
          foreach(string k in app.kind.Items.Cast<string>().Where(t=>app.Water(t)==water)){
             string caption=k=="群战"?"甜甜香气 · 群战":Route.MethodLabel(k);
             var places=SiteReview.Areas(app.v,app.GuideLanguage,k);
             var extra=places.Length==0?ChainAccess28.First(app.v,app.GuideLanguage,k):null;
             var item=Add(m.Items,caption+(extra!=null?"  ·  只读助手":places.Length==0?"  ·  "+SiteReview.Pending:""),()=>{
               if(k=="群战")app.Change(0,Route.Horde(app.v));else app.ChooseKind(k);
             },app.kind.Text==k,places.Length>0||extra!=null);
             item.ToolTipText=extra!=null?SiteReview.Area(extra)+"，只读取现场，不自动移动。":places.Length>0?String.Join("、",places):"该方式暂无可用地点";
          }
       }
       Pop(m);return;
     }
     if(picker!=null&&!picker.IsDisposed){ClosePicker();return;}
     int page=Page,version=app.v;pickerPage=page;
     var entries=new List<TargetPicker.Entry>();
     // Bind by route, not by text. Several gifts have the same species and place.
     foreach(var option in app.target.Items.Cast<Route>()){
        Route r=option;
        string title=page==2&&r.Number<=0?"根据双亲判断子代":r.Title+(r.Bin?" "+r.Level+" 级":"");
        string group=page==1?r.Kind:r.Number<=0?"自动判断":((r.Number-1)/50*50+1)+" — "+((r.Number-1)/50+1)*50;
        string detail=page==1?r.Place.Replace("(丰缘)",""):r.Number>0?"#"+r.Number.ToString("D3"):"";
        if(page==1){
          string flag=r.Locked?"锁闪":SiteReview.Catalogue(r,app.GuideLanguage);
          if(flag.Length>0)detail=flag+" · "+detail;
        }
        string label=detail==""?title:title+" · "+detail;
        entries.Add(new TargetPicker.Entry{Title=label,Group=group,Current=app.selected==r,
          Matches=q=>label.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0||r.Number>0&&r.Match(q),
          Select=()=>{if(app.target.Items.Contains(r))app.target.SelectedItem=r;}});
     }
     picker=new TargetPicker(entries,RectangleToScreen(R(53,234,316,41)),run=>{
       if(Page==page&&app.v==version&&Visible&&!app.suiteAway)SafeRun(run);
     });
     if(page==2){
        picker.Text="选择孵蛋目标";
        picker.Controls["category"].AccessibleName="图鉴分组";
        picker.Controls["targets"].AccessibleName="孵蛋目标";
     }
     picker.Show(app.TopLevelControl);
   }
   void SpeciesMenu(){
     var data=app.rows as ScentRows;
     if(!app.WildList&&data==null)return;
     var list=app.WildList?app.hunt.LocalWild:data.Catalog;
     var m=Menu();
     if(app.WildList){
        Add(m.Items,"全部已测种类",()=>ChooseWild(0),app.hunt.Wanted==0);
        m.Items.Add(new ToolStripSeparator());
     }
     foreach(int species in list){
       int id=species;int i=app.WildList?app.WildFirst(id):data.FirstFor(id);
       bool known=app.WildList&&app.hunt.Measured(id);
       bool more=app.WildList&&!known&&app.hunt.CanSample;
       string info=i>=0?"+"+app.rows[i].Advance:more?"待测":known&&app.hunt.Wanted!=id?"已测":
           app.WildList&&!known?"未测":data!=null&&!data.Verified(id)?"未校准":"无匹配";
       if(app.WildList)Add(m.Items,DB.Name(id)+"  ·  "+info,()=>ChooseWild(id),app.hunt.Wanted==id,known||more);
       else Add(m.Items,DB.Name(id)+"  ·  "+info,()=>app.SelectSpeciesRow(id),false,i>=0);
     }
     if(m.Items.Count>0)Pop(m);
   }
   void ChooseWild(int id){
     if(!app.WildList||app.busy||app.dirty||!app.ActionsOpen||!app.MatchingRead)return;
     var h=app.hunt;
     bool seek=id>0&&!h.Measured(id);
     if(id!=0&&(!h.LocalWild.Contains(id)||seek&&!h.CanSample))return;
     if(h.Wanted!=id)app.manualTarget=null;
     app.wantedWild=h.Wanted=id;
     app.RefreshRows();
     if(seek)app.AnotherWild();
   }
 }
}
