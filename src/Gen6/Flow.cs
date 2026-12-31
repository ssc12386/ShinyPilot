using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;
using System.Collections.Generic;
partial class Pilot {
 uint? verifiedID;
 Profile verifiedName;
 bool staleRows;
 Save SavedProgress(){
   string path=DB.SavePath(root,v);
   if(!File.Exists(path))throw new FileNotFoundException("请先在游戏里正常保存，完成后再导出。");
   var s=Save.Read(path);
   CheckPlayer(s.Player);
   if(save!=null&&(s.Player.Country!=save.Player.Country||s.Player.Region!=save.Player.Region||
      s.Player.ConsoleRegion!=save.Player.ConsoleRegion||s.Player.Pattern!=save.Player.Pattern))
      throw new InvalidDataException("游戏内保存的主机地区或彩粉蝶花纹已变化，已停止导出，原档未改动。");
   if(save==null&&verifiedID.HasValue)ConsoleLocale.Check(s.Player,newLanguage,newPlace);
   return s;
 }
 void CheckPlayer(Profile p){
   if(save!=null&&!SamePlayer(p,save.Player))
     throw new InvalidDataException("本局存档与导入的训练家不符，已停止导出。");
   if(p.V!=v||verifiedID.HasValue&&(p.Id!=verifiedID.Value||verifiedName!=null&&
      (p.OT!=verifiedName.OT||p.Gender!=verifiedName.Gender||p.Language!=verifiedName.Language)))
     throw new InvalidDataException("保存的版本、主角或表里 ID 与本次命中不符。未导出。");
 }
 static bool SamePlayer(Profile a,Profile b){
    return a.V==b.V&&a.OT==b.OT&&a.Id==b.Id&&a.Language==b.Language&&a.Gender==b.Gender;
 }
 void WriteExport(Save s,string path){
    DB.Fresh(path,s.Bytes);
    var check=Save.Read(path);
    if(!check.Bytes.SequenceEqual(s.Bytes))throw new Exception("导出后复读内容不符，请检查文件。");
    idOutput=path;savedIdentity=check.Player;
    profile.Text=check.Player+"   ·   "+check.Player.LocaleText+"   ·   已导出，点击定位存档";
    tips.SetToolTip(profile,check.Player.LocaleText+"\r\n"+path);
    if(page==3)NameHint();
    Status(save!=null&&save.Bytes.SequenceEqual(s.Bytes)
      ?"已另存上次存档，进度与导入时相同。"
      :"已导出并核对。"+check.Player.LocaleText+"。点击主角名定位存档。");
 }

 void Change(int task,Route choice){
   if(busy)return;
   if(page!=task)filter=new Filter();
   page=task;building=true;expanded=false;
   var options=Route.All.Where(r=>r.Task==page&&r.V==v).ToList();
#if SIX_DESK
   // Start at a verified site where there is one, retaining every catalogue
   // entry (including locked or unreviewed encounters) in the same picker.
   if(choice==null){
      int lang=save==null?ChosenLanguage:save.Player.Language;
      if(page==1&&v>=2)choice=options.FirstOrDefault(r=>r.Number==(v==2?380:381)&&r.Kind=="剧情赠送"&&SiteReview.Catalogue(r,lang)=="");
      if(page==0)choice=options.Where(r=>r.Kind=="好钓竿"&&SiteReview.Catalogue(r,lang)=="")
         .OrderByDescending(r=>v<2&&r.Place.Contains("21号道路")).FirstOrDefault();
   }
#endif
   if(page==0&&choice==null)choice=Route.Horde(v);
   if(choice==null)choice=options.FirstOrDefault(r=>page==1&&(r.Number==(v<2?656:255)&&r.Kind=="御三家")||page==0&&r.Kind=="群战")??options.First();

   kind.Items.Clear();
   if(page==1){kind.Items.Add(Every);kind.Items.Add("传说宝可梦");}
   kind.Items.AddRange(options.Select(r=>page==2?r.Place:r.Kind).Distinct().OrderBy(k=>k).ToArray());
   kind.SelectedItem=page==1?Every:page==2?choice.Place:choice.Kind;
   if(page==0)Fill(rodChoice,new[]{"钓鱼","破旧钓竿","好钓竿","厉害钓竿","连锁钓鱼"}.Where(k=>k=="钓鱼"||kind.Items.Contains(k)));
   FillTargets(choice);
 }
 IEnumerable<Route> FixedOptions(string category,string q){
   return Route.All.Where(r=>r.V==v&&r.Task==1&&(category==Every||r.Kind==category||category=="传说宝可梦"&&r.Legendary)
       &&(r.Match(q)||q=="传说"&&r.Legendary||q=="神兽"&&r.Legendary)).OrderBy(r=>r.Priority).ThenBy(r=>r.Number);
 }
 void FillTargets(Route choice){
   building=true;target.BeginUpdate();
   try{
     target.Items.Clear();
     var options=page==1?FixedOptions(kind.Text,""):Route.All.Where(r=>r.V==v&&r.Task==page&&(page==2?r.Place==kind.Text:r.Kind==(string)kind.SelectedItem)).OrderBy(r=>r.Number);
     if(page==0&&kind.Text=="群战"){
        target.Items.Add(Route.Horde(v));
        if(choice!=null&&choice!=Route.Horde(v)&&!Route.All.Contains(choice))target.Items.Add(choice);
        if(choice==null)choice=Route.Horde(v);
     }
     if(choice==null&&page==0&&v<2&&kind.Text=="高草丛")choice=options.FirstOrDefault(r=>r.Place=="6号道路"&&!r.Locked);
     if(page==0&&choice==null)choice=ChainAccess28.First(v,GuideLanguage,kind.Text);
     if(choice==null&&page==0)choice=options.FirstOrDefault(r=>r.ApproachReady&&!r.Locked);
     target.Items.AddRange(options.ToArray());
     target.SelectedItem=choice??options.FirstOrDefault(r=>!r.Locked)??options.First();
   }finally{target.EndUpdate();building=false;}
   SelectRoute((Route)target.SelectedItem);
 }
 void FindTarget(){
   using(var d=new UI{ClientSize=new Size(746,516),Text=DB.Titles[v]+" · 查找定点",FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false}){
     var category=List(d,10);category.SetBounds(16,16,190,34);Fill(category,kind.Items.Cast<string>());
     var q=Entry(d,"");q.Font=Skin.Font(11);q.SetBounds(216,17,376,31);
     var withImage=new CheckBox{Text="只看可选",Name="withImage",Font=Skin.Font(10),ForeColor=Skin.Navy};
     d.Controls.Add(withImage);withImage.SetBounds(609,16,116,34);
     var g=Grid(d,16,62,710,343,new[]{"宝可梦","等级","地点","来源","状态","停手图"},new[]{107,53,220,105,96,94});
     g.Columns[5].AutoSizeMode=DataGridViewAutoSizeColumnMode.None;g.Columns[4].AutoSizeMode=DataGridViewAutoSizeColumnMode.None;g.Columns[2].AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill;
     var label=LabelOn(d,10);label.TextAlign=ContentAlignment.TopLeft;label.SetBounds(16,411,710,44);
     var count=LabelOn(d,10);count.SetBounds(16,461,480,38);
     Func<Route> row=()=>g.CurrentRow==null?null:g.CurrentRow.Tag as Route;
     Func<Route,string> blocked=r=>SiteReview.Catalogue(r,GuideLanguage);
     var ok=Btn(d,"",()=>{if(row()!=null&&blocked(row())=="")d.DialogResult=DialogResult.OK;},true);ok.Name="chooseFixed";ok.Text="选择定点";ok.SetBounds(588,461,138,38);
     Action selection=()=>{
       var r=row();
       string why=r==null?"":blocked(r);
       ok.Enabled=r!=null&&why=="";
       label.Text=r==null?(withImage.Checked?"该分类暂时没有已复核的可选定点。":"未找到定点，请检查版本、名称或地点。"):
          why==""?r.Hint:SiteReview.Explain(r,why);
       label.ForeColor=ok.Enabled?Skin.Ink:Skin.Muted;
     };
     Action refresh=()=>{
       g.Rows.Clear();int index=0;
       foreach(var r in FixedOptions(category.Text,q.Text.Trim())){
         string why=blocked(r);
         if(withImage.Checked&&why!="")continue;
         int i=g.Rows.Add(r.Title,r.Level,r.Place.Replace("(丰缘)",""),r.Kind,Flag(r),why==""?"已复核":"—");var item=g.Rows[i];item.Tag=r;
         if(why!=""){item.DefaultCellStyle.ForeColor=Skin.Muted;item.DefaultCellStyle.SelectionForeColor=Skin.Muted;}
         item.Cells[5].Style.ForeColor=why==""?Green:Muted;
         item.Cells[5].Style.SelectionForeColor=item.Cells[5].Style.ForeColor;
         item.Cells[4].Style.ForeColor=r.Locked?Color.Firebrick:why==""?Green:Muted;
         item.Cells[4].Style.SelectionForeColor=item.Cells[4].Style.ForeColor;if(r==selected)index=i;
       }
       if(g.Rows.Count>0)g.CurrentCell=g[0,index];
       selection();
       count.Text=g.Rows.Count+" 项   ·   输入名称、图鉴号、地点或「神兽」";
     };
     g.CurrentCellChanged+=(s,e)=>selection();
     g.CellDoubleClick+=(s,e)=>{if(e.RowIndex>=0)ok.PerformClick();};
     q.TextChanged+=(s,e)=>refresh();category.SelectedIndexChanged+=(s,e)=>refresh();withImage.CheckedChanged+=(s,e)=>refresh();
     d.AcceptButton=ok;d.Shown+=(s,e)=>{refresh();q.Focus();};
     if(d.ShowDialog(this)==DialogResult.OK&&row()!=null&&blocked(row())=="")Change(1,row());
   }
 }
 bool Water(string k){return k=="水面甜甜香气"||k=="冲浪"||k.Contains("钓");}
 void ChooseKind(string k){
   if(k!=kind.Text&&kind.Items.Contains(k))kind.SelectedItem=k;
   else if(wantedWild!=0&&k==kind.Text)FillTargets(null);
 }
 void WildMenu(bool surf){
   var menu=new ContextMenuStrip{Font=Font};
   foreach(string name in kind.Items.Cast<string>().Where(k=>Water(k)==surf)){
      string k=name;var item=new ToolStripMenuItem(k=="群战"?"甜甜香气 · 自动识别当前位置":Route.MethodLabel(k)){Checked=k==kind.Text};
      var places=SiteReview.Areas(v,GuideLanguage,k);
      var extra=places.Length==0?ChainAccess28.First(v,GuideLanguage,k):null;
      item.Enabled=places.Length>0||extra!=null;
      if(extra!=null){item.Text+="  ·  只读助手";item.ToolTipText=SiteReview.Area(extra)+"，只读取现场，不自动移动。";}
      else if(!item.Enabled)item.Text=(k=="群战"?"甜甜香气":Route.MethodLabel(k))+"  ·  "+(GuideLanguage==1||GuideLanguage==2?SiteReview.Pending:SiteReview.Language);
      else item.ToolTipText="已复核  "+string.Join("、",places);
      item.Click+=(s,e)=>{if(!item.Enabled)return;if(k=="群战")Change(0,Route.Horde(v));else ChooseKind(k);};menu.Items.Add(item);
   }
   ShowMenu(menu,surf?water:land);
 }
 void PaintMethod(){
   if(page!=0)return;
   var k=selected.Kind;bool surf=Water(k);
   rodChoice.SelectedIndex=Math.Max(0,rodChoice.Items.IndexOf(k));
   land.Text=surf?"草丛/洞穴":k=="群战"?"甜甜香气":Route.MethodLabel(k);water.Text=selected.WaterScent?"甜甜香气":k=="冲浪"?"冲浪":"水面";
   land.BackColor=!surf?Skin.Blue:Skin.Sub;water.BackColor=surf?Skin.Blue:Skin.Sub;
   land.ForeColor=!surf?Color.White:Skin.Ink;water.ForeColor=surf?Color.White:Skin.Ink;
 }
 string Flag(Route r){
   var reason=SiteReview.Catalogue(r,GuideLanguage);
   if(reason!="")return reason;
   if(r.Missing(save)!="")return "缺条件";
   return r.CanRead?(r.Task!=3&&save!=null&&save.Player.Language!=2&&save.Player.Language!=1?(r.Scent?"只查地点":"需日语或英语"):r.Scent||r.Calibrate?"现场校准":"可预测"):r.Status;
 }
 int wantedWild;
 void SelectRoute(Route r){
   ClearPlace();wantedWild=0;
   if(chainWindow!=null&&!chainWindow.IsDisposed)chainWindow.Close();
   if(r.Scent)filter=new Filter{Max=filter.Max};
   else if(selected!=null&&selected.Scent&&r.Task==0)filter=new Filter();
   lastScentHit=null;selected=r;InvalidateRead();DisplayFilter();BindScentArea();PaintMethod();SetColumns();
    DescribeRoute(r);
    string missing=r.Missing(save);
    Status(!ActionsOpen?BlockHelp(BlockedBy):missing.Length!=0?missing+"。请按当前队伍复核。":r.Locked?"此来源锁闪，其他获得方式可在全部站位中查找。":page==3?save!=null?"当前进度已有编号。请先导出，再另开新游戏。":v<2?"先选择游戏语言和主角，再填写名字。":"表里 ID 仅在新游戏生成。":!opened?"导入存档后，在游戏画面中操作。":!r.CanRead?r.Task==0?"可在战斗中核对对手。该方式暂不支持选帧。":r.Task==1?"请按站位提示手动触发，尚无可复核的自动选帧流程。":"请先核对寄放屋和双亲。":"按站位提示停好，再读取当前位置。");
    Buttons();RefreshPlace();
 }
 void DescribeRoute(Route r){
   if(!ActionsOpen){ShowReview();return;}
   tips.SetToolTip(desc,"");
   desc.Text=page==3?(v>=2?"新游戏开场":"表里 ID  ·  确认名字后停手"):r.FromField||r.Smash||r.WaterScent||r.Berry?r.DisplayKind+"  ·  首遇校准  ·  "+Flag(r):r.Title+"  ·  "+r.Place.Replace("(丰缘)","")+"  ·  "+Flag(r);
   desc.ForeColor=r.Locked?Color.Firebrick:Skin.Navy;
   hint.Text=(page==1&&StationScene.For(r)==null?"停手画面待核实。":"")+(r.Scent?ScentHelp(r):r.Hint);
   if(page==2)hint.Text=r.Hint;
   if(page==0&&fieldPlace!=""&&!r.Scent){
      desc.Text=(wantedWild>0?r.Title+"  ·  ":"")+r.DisplayKind+"  ·  "+fieldPlace+"  ·  已复核";
      hint.Text=r.TrialHint;
   }
   if(page==3)NameHint();
 }

 void InvalidateRead(){
    ResetFixedNotice();
    System.Threading.Interlocked.Exchange(ref watching,null);
    hunt=null;expanded=false;dirty=false;staleRows=false;manualTarget=null;
    table.SelectedIndices.Clear();table.VirtualListSize=0;rows=new List<Target>();detail.Text="";
    source=null;
 }
 void MarkRowsStale(){
    ResetFixedNotice();
    System.Threading.Interlocked.Exchange(ref watching,null);
    hunt=null;expanded=false;dirty=false;manualTarget=null;
    staleRows=rows.Count>0;
    table.SelectedIndices.Clear();
    source=null;
 }
}
