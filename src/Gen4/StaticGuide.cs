using System;
using System.Drawing;
using System.Windows.Forms;

partial class Window {
 static bool MatchesGuide(StaticEncounter entry,string query){
  if(string.IsNullOrWhiteSpace(query))return true;
  var words=query.Normalize(System.Text.NormalizationForm.FormKC).Trim().Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries);
  string text=entry.Name(false)+" "+entry.Name(true)+" "+entry.Hint(false)+" "+entry.Hint(true);
  foreach(string word in words){
   int number;
   if(int.TryParse(word.TrimStart('#'),out number)){
    if(entry.Auto||entry.Species!=number)return false;
   }else if(text.IndexOf(word,StringComparison.OrdinalIgnoreCase)<0&&(entry.Auto||!SearchSpecies(entry.Species,word)))return false;
  }
  return true;
 }
 string GroupName(string group){
  switch(group){
   case "starter":return T("御三家","Starters");
   case "battle":return T("固定战斗","Static battles");
   case "event":return T("特殊活动","Events");
   case "egg":return T("赠送蛋","Gift eggs");
   case "gift":return T("赠送与蛋","Gifts and eggs");
   case "fossil":return T("化石复原","Fossils");
   case "roamer":return T("游走放出","Roamers");
   case "prize":return T("游戏城奖品","Prizes");
   case "delivery":return T("神秘礼物","Mystery Gift");
   case "auto":return T("自动识别","Auto detect");
   default:return T("全部分类","All categories");
  }
 }
 internal Form StaticGuide(){
  int h=Math.Min(700,Math.Max(490,Screen.FromControl(this).WorkingArea.Height-65));
  var d=Popup(p.Game.Label(en)+"   "+T("定点站位图与刷法","All targets & how-to"),796,h);
  var catalog=StaticEncounter.GuideFor(p.Game);
  string[] groups={"","starter","battle","event","gift","prize","fossil","roamer","auto","delivery","egg"};
  var filterGroup=List(d,10);filterGroup.Name="category";
  foreach(var g in groups)filterGroup.Items.Add(GroupName(g));
  filterGroup.SelectedIndex=0;filterGroup.SetBounds(15,15,252,32);
  var search=Entry(d,"");search.Font=Font;search.Name="search";search.SetBounds(15,56,252,27);
  var info=Caption(d,T("支持拼音、简称、地点、图鉴编号","Search by name, place or Pokédex no."),15,85,252,26);
  info.ForeColor=Skin.Muted;
  var list=new ListBox{Name="encounters",IntegralHeight=false,BorderStyle=BorderStyle.FixedSingle,
    Font=Skin.Font(11),ForeColor=Skin.Ink,BackColor=Color.White};
  d.Controls.Add(list);TargetRows.FitList(list,15,116,252,h-132);
  var detail=Frame(d);detail.SetBounds(281,15,500,h-88);
  var heading=LabelOn(detail,15,true);heading.SetBounds(18,11,463,36);
  var place=Caption(detail,"",18,52,464,28,true);place.ForeColor=Skin.Blue;
  int ph=Math.Min(318,detail.Height-290);
  var preview=Picture(detail,new Rectangle(20,82,460,ph));
  var open=Btn(detail,"",()=>ViewShot(preview));open.Text=T("放大截图","Enlarge");open.ForeColor=Skin.Blue;
  open.SetBounds(16,preview.Bottom+3,124,30);open.Font=Skin.Font(10,true);
  var real=Btn(detail,"",()=>CaptureShot(preview,open));real.Name="capture";real.Text=T("截取上屏","Capture");real.ForeColor=Skin.Blue;
  real.SetBounds(145,open.Top,125,30);real.Font=Skin.Font(10,true);
  var steps=Caption(detail,"",20,open.Bottom+7,460,74);steps.TextAlign=ContentAlignment.TopLeft;
  var sep=Box(detail,Skin.Line);sep.SetBounds(20,steps.Bottom+1,460,1);
  var note=Caption(detail,"",20,sep.Bottom+11,460,detail.Height-sep.Bottom-16);note.ForeColor=Skin.Muted;note.TextAlign=ContentAlignment.TopLeft;
  var close=Btn(d,"",d.Close);close.Text=T("关闭","Close");close.SetBounds(531,h-59,94,42);d.CancelButton=close;
  var indices=new System.Collections.Generic.List<int>();
  var use=Btn(d,"",()=>{
   if(list.SelectedIndex<0)return;
   int row=indices[list.SelectedIndex];var selected=catalog[row];
   int mode=selected.Mode==Kind.Delivery?1:selected.Mode==Kind.Roamer?3+Array.IndexOf(ReleaseList.For(p.Game),selected.Species):0;
   if(special.SelectedIndex!=mode){
    special.SelectedIndex=mode;ResetValues();SetAvailable(false);
   }
   if(mode==0)choice.SelectedIndex=row;
   Arrange();Sync();d.Close();
  },true);
  use.Name="use";use.Text=T("选择目标","Use target");use.SetBounds(636,h-59,145,42);d.AcceptButton=use;
  var count=Caption(d,"",282,h-58,242,40);count.ForeColor=Skin.Muted;
  Action display=()=>{
   use.Enabled=list.SelectedIndex>=0;
   open.Enabled=preview.Visible=use.Enabled;real.Visible=false;
   if(!use.Enabled){
    preview.Tag=null;
    if(preview.Image!=null){var old=preview.Image;preview.Image=null;old.Dispose();}
    heading.Text=T("没有匹配的目标","No results");place.Text=steps.Text=note.Text="";return;
   }
   var entry=catalog[indices[list.SelectedIndex]];
   heading.Text=entry.Name(en)+(entry.Auto?"":"    Lv. "+entry.Level);
   place.Text=entry.Place(en);steps.Text=entry.Steps(en);
   if(entry.Mode==Kind.Delivery)note.Text=T("试领结果可以按性格、个体值和闪光筛选。部分固定 PID 礼物可预约读档重选个体值。","Filter actual results. For supported fixed PID gifts, schedule Continue to search IVs.");
   else if(entry.Mode==Kind.Starter)note.Text=T("按「读取当前位置」校准，选中预测表中的一行后再开始。","Read the position to calibrate, then choose a prediction before starting.");
   else if(p.Game.Jp&&entry.Map==522&&entry.Mode==Kind.Gift)note.Text="上方红色为骑拉帝纳，左下蓝色为帝牙卢卡，右下紫色为帕路奇亚。不要按 A。确认选项不会自然推进，勾选「优先反查」后按选定目标重新读档。";else if(entry.Map==521&&entry.Mode==Kind.Gift)note.Text=T("在门外用游戏菜单保存，再打开游戏并读取。预约成功后会自动进门、走到所选法阵并确认，演出期间无需操作。","Save outside the entrance and reopen the game. A scheduled run enters the ruins and selects the requested circle.");
   else if(entry.Egg)note.Text=T("可选择领蛋即停或自动孵化，自动行走需要左右有空地。若已经进入对话且乱数不再变化，请在进入对话前重新准备。","Checks the gifted egg on receipt. Hatching is manual. If the dialogue stops RNG advances, prepare before starting the dialogue.");
   else if(p.Game.Johto)note.Text="静止地图可带一只录好音的聒噪鸟和另一名队员，或在选项中指定游戏内电话联系人行。请先退出菜单，回到地图。电话推进量因联系人和剧情变化，跨过目标会回退。";
   else note.Text=T("静止地图可带一只录好音的聒噪鸟和另一名队员，位置不限，退出菜单前选中「宝可梦」。读取会试运行并回退，选择目标行后才开始刷取。","On quiet maps, bring a Chatot with a recorded cry and another party member in any order. Leave the menu on Pokémon. Reading performs a trial and rewinds. Select a prediction to begin.");
   if(entry.Mode==Kind.Roamer)note.Text="在目标首次放出前读取。核验通过后由你追踪捕捉。若已放出，请使用剧情前的存档。";
   else if(!en)note.Text+="\n"+(entry.Mode==Kind.Fixed?"命中后保留战斗现场，请手动捕捉。":"命中后请完成剩余对话，在游戏内保存。");
   ShowPicture(preview,open,real,entry,entry.Mode,entry.Name(en));
  };
  Action refreshList=()=>{
   int prior=list.SelectedIndex<0?choice.SelectedIndex:indices[list.SelectedIndex];
   string q=search.Text.Trim(),group=groups[filterGroup.SelectedIndex];
   list.BeginUpdate();
   try{
    list.Items.Clear();indices.Clear();
    for(int i=0;i<catalog.Length;i++){
     var entry=catalog[i];
     if(group=="egg"?entry.Mode!=Kind.Gift||!entry.Egg:group!=""&&entry.Group!=group)continue;
     if(!MatchesGuide(entry,q))continue;
     indices.Add(i);list.Items.Add(entry.Name(en));
    }
    if(indices.Count>0)list.SelectedIndex=Math.Max(0,indices.IndexOf(prior));
   }finally{list.EndUpdate();}
   count.Text=T("当前显示 "+indices.Count+" 项",indices.Count+" options shown");if(indices.Count==0)display();
  };
  list.SelectedIndexChanged+=(s,e)=>display();
  search.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Down&&list.Items.Count>0){list.Focus();e.SuppressKeyPress=true;}};
  list.MouseDoubleClick+=(s,e)=>{if(list.IndexFromPoint(e.Location)>=0)use.PerformClick();};
  filterGroup.SelectedIndexChanged+=(s,e)=>refreshList();search.TextChanged+=(s,e)=>refreshList();
  if(special.SelectedIndex==1&&Array.IndexOf(groups,"delivery")>=0){
   filterGroup.SelectedIndex=Array.IndexOf(groups,"delivery");
  }else if(Array.IndexOf(groups,"roamer")>=0&&special.SelectedIndex>=2){
   filterGroup.SelectedIndex=Array.IndexOf(groups,"roamer");
   if(special.SelectedIndex>=3){
    int species=ReleaseList.For(p.Game)[special.SelectedIndex-3];
    int i=indices.FindIndex(v=>catalog[v].Species==species);
    if(i>=0)list.SelectedIndex=i;
   }
  }else refreshList();
  d.Shown+=(s,e)=>search.Focus();
  return d;
 }
}
