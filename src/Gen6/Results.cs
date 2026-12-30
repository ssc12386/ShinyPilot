using System;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;

partial class Pilot {
 bool rendering,dirty;
 Picker idPages;
 Label scentSummary;
 readonly List<ActionButton> speciesRows=new List<ActionButton>();
 void SelectSpeciesRow(int id){
    var data=rows as ScentRows;
    if(busy||!ready||dirty||!ActionsOpen||!MatchingRead)return;
    if(WildList){
       if(hunt.Wanted!=0&&hunt.Wanted!=id){hunt.Wanted=0;RefreshRows();}
       if(!hunt.Measured(id)){
          hunt.Wanted=id;RefreshRows();if(hunt.CanSample)AnotherWild();
          return;
       }
    }
    int index=WildList?WildFirst(id):data==null?-1:data.FirstFor(id);
    if(index<0)return;
    table.SelectedIndices.Clear();
    table.Items[index].Selected=true;table.Items[index].Focused=true;
    table.EnsureVisible(index);manualTarget=Current;UpdateDetail();
    Status("已选 "+DB.Name(id)+" +"+Current.Advance+"，可直接开始刷取。");
 }
 int WildFirst(int id){
    for(int i=0;i<rows.Count;i++)if(rows[i].P!=null&&rows[i].P.Species==id)return i;
    return -1;
 }
 void LayoutSpeciesRows(ScentRows data,bool visible,bool scanning){
    bool wild=visible&&WildList;
    var catalog=wild?hunt.LocalWild:visible&&data!=null?data.Catalog:new int[0];
    int count=catalog.Length;
    int cols=count>3?3:Math.Max(1,count);
    int h=compact?32:39,added=h*((count+cols-1)/cols)+3;
    if(wild&&grid.Height<added+68&&grid.Height>=h+71){
       count=Math.Min(cols*Math.Max(1,(grid.Height-71)/h),count);
       added=h*((count+cols-1)/cols)+3;
    }
    if(grid.Height<added+68)count=0;
    scentSummary.Visible=count!=0;
    foreach(var b in speciesRows)b.Visible=false;
    if(count==0)return;
    int x=compact?74:84,w=(right.Width-x-8)/cols;
    scentSummary.SetBounds(10,grid.Top,x-10,h);
    scentSummary.Text=scanning?"校准中":wild?(count<catalog.Length?"筛选看全":"当地种类"):"可刷种类";
    for(int i=0;i<count;i++){
       int id=catalog[i],idx=wild?WildFirst(id):data.FirstFor(id);
       if(i==speciesRows.Count){
          int k=i;
          var b=Btn(right,"",()=>SelectSpeciesRow((int)speciesRows[k].Tag));
          b.Soft=true;b.Font=smallRow;b.ForeColor=Skin.Blue;b.BackColor=Skin.Head;
          speciesRows.Add(b);
       }
       var button=speciesRows[i];button.Tag=id;button.Name="jumpSpecies"+id;
       button.SetBounds(x+i%cols*w,grid.Top+i/cols*h+1,w-5,h-5);
       if(wild){
          bool known=hunt.Measured(id);
          string display=idx>=0?"+"+rows[idx].Advance:known?"已测":hunt.CanSample?"待测":"未测";
          button.Text=DB.Name(id)+" · "+display;
          button.Enabled=ActionsOpen&&MatchingRead&&!busy&&ready&&!dirty&&(idx>=0||known&&hunt.Wanted>0||!known&&hunt.CanSample);
          button.Visible=true;
          tips.SetToolTip(button,idx>=0?"定位到首条实测目标。":known?"本路线已核实，点击可取消种类限制。":selected.SeekSpecies?"从原读取点自动寻找该种类，每轮最多测试 13 条路线。闪光或现场不明即停。不同楼层、时段或分区会影响结果。":"地点资料包含此种，可能分布在不同楼层或分区。点击将试测一次，尚无可选帧。");
          continue;
       }
       string info=idx>=0?data.CountFor(id).ToString("N0")+" 行":!data.Verified(id)?(scanning?"校准中":"未校准"):"0 行";
       button.Text=DB.Name(id)+" · "+info;button.Enabled=ActionsOpen&&MatchingRead&&!busy&&ready&&!dirty&&idx>=0;
       button.Visible=true;
       tips.SetToolTip(button,idx>=0?"定位到 "+DB.Name(id)+" 的首条目标 +"+data[idx].Advance+"，不改变筛选条件。":data.Verified(id)?"当前范围或条件下没有匹配帧。":"尚未核实这个种类。");
    }
    grid.SetBounds(grid.Left,grid.Top+added,grid.Width,grid.Height-added);
    table.Height=Math.Max(1,grid.Height-table.Top-1);
    if(rows.Count==0)emptyResults.Bounds=table.Bounds;
 }
 Target manualTarget;
 Target Current{get{
   if(table.SelectedIndices.Count!=1)return null;
   int i=table.SelectedIndices[0];return i>=0&&i<rows.Count?rows[i]:null;
 }}
 void BuildResults(){
   idPages=List(this,10,28);idPages.Visible=false;
   idPages.SelectedIndexChanged+=(s,e)=>{
     var data=rows as IdResults;
     if(rendering||data==null||busy||!ready||idPages.SelectedIndex<0||idPages.SelectedIndex==data.Page)return;
     data.SetPage(idPages.SelectedIndex);manualTarget=null;
     ShowRows(data,0,null);
     if(data.Count>0)table.EnsureVisible(0);
   };
   right=Frame(this);resultsTitle=LabelOn(right,12,true);grid=Frame(right);
   scentSummary=LabelOn(right,10,true);scentSummary.Name="scentSummary";scentSummary.ForeColor=Skin.Navy;scentSummary.Visible=false;
   heading=Box(grid,Skin.Head);
#if SIX_DESK
   table=new PredictionTable(heading,grid,false,()=>deskSort,()=>deskReverse,DeskSort){VirtualMode=true};grid.Controls.Add(table);
#else
   table=new Results{Font=smallRow,VirtualMode=true};grid.Controls.Add(table);
#endif
   emptyResults=LabelOn(grid,10);emptyResults.TextAlign=ContentAlignment.MiddleCenter;emptyResults.ForeColor=Skin.Muted;
   table.RetrieveVirtualItem+=(s,e)=>{
#if SIX_DESK
     if(e.ItemIndex==0&&SingleIdHit){
        var owner=savedIdentity??verifiedName;
        var item=new ListViewItem(new[]{directIdResult.Wait.ToString(),owner.TID.ToString("D5"),owner.SID.ToString("D5"),owner.TSV.ToString("D4"),idOutput==null?"已命中":"已导出"});
        item.Name="verified";item.ToolTipText=owner+"\r\n"+owner.LocaleText;e.Item=item;return;
     }
#endif
     if(e.ItemIndex>=rows.Count){e.Item=new ListViewItem("");return;}
     var t=rows[e.ItemIndex];var p=t.P;
     var cells=p==null?new[]{t.Wait.ToString(),(t.Id&65535).ToString("D5"),(t.Id>>16).ToString("D5"),(((t.Id>>16)^(t.Id&65535))>>4).ToString("D4"),t.Wait==0?"直接确认":v<2?"等候确认":"反查时间"}:
       new[]{t.Advance.ToString(),(t.Path!=null?t.Path.Index+"/":"")+t.Wait.ToString(),(p.Shiny?"★ ":"")+DB.Name(p.Species)+(t.Slot>0?"①②③④⑤"[t.Slot-1].ToString():""),DB.Natures[p.Nature],p.Gender==2?"—":p.Gender==0?"♂":"♀",p.IvText,Filter.Types[Filter.Hidden(p)]};
#if SIX_DESK
     if(p!=null)cells=DeskCells(t);
#elif GEN3456
     if(p!=null)cells=SuiteCells(t);
#endif
     e.Item=new ListViewItem(cells){Tag=t,ToolTipText=t.Summary};
   };
   table.SelectedIndexChanged+=(s,e)=>{if(!rendering){if(Current!=null)manualTarget=Current;UpdateDetail();}};
   table.MouseClick+=(s,e)=>{if(Current!=null)manualTarget=Current;};
   table.KeyUp+=(s,e)=>{if(Current!=null)manualTarget=Current;};
#if SIX_DESK
   // PredictionTable owns the header and the horizontal slider.
#elif GEN3456
   heading.Paint+=(s,e)=>DrawSuiteHeader(e.Graphics);
#else
   heading.Paint+=(s,e)=>{
     int x=5;
     foreach(ColumnHeader col in table.Columns){
        TextRenderer.DrawText(e.Graphics,col.Text,smallRow,new Rectangle(x,0,col.Width-4,heading.Height),Skin.Muted,Skin.Flags);
        x+=col.Width;
     }
   };
#endif
 }
 void SetColumns(){
#if SIX_DESK
   deskSort=-1;deskReverse=false;
   table.Configure(page==3?new[]{v<2?"额外推进":"重输次数","表 ID","里 ID","TSV","操作"}:DeskColumns(),page==3);table.Fit();
#else
   table.Columns.Clear();
#if GEN3456
   if(page!=3){foreach(var col in SuiteColumns())table.Columns.Add(col);LayoutColumns();return;}
#endif
   foreach(var title in page==3?new[]{v<2?"额外推进":"重输次数","表 ID","里 ID","TSV","操作"}:new[]{"目标帧",selected.FromField?"路/等":"等待","宝可梦","性格","性别","HP / 攻 / 防 / 特攻 / 特防 / 速","觉醒"})table.Columns.Add(title);
   LayoutColumns();
#endif
 }
 void LayoutColumns(){
#if SIX_DESK
   table.Fit();
#else
   if(table.Width<100||table.Columns.Count==0)return;
#if GEN3456
   if(table.Columns.Count>5){MeasureSuiteColumns();return;}
#endif
   int w=table.Width-SystemInformation.VerticalScrollBarWidth-3;
   var widths=table.Columns.Count==5?new[]{18,20,20,18,24}:new[]{12,11,16,10,8,34,9};
   for(int i=0;i<widths.Length;i++){
      int n=w*widths[i]/100;if(table.Columns[i].Width!=n)table.Columns[i].Width=n;
   }
   heading.Invalidate();
#endif
 }
 void Details(){if(Current!=null)Warn(this,detail.Text);}
 void UpdateDetail(){
   var t=Current;
   detail.Text=t==null?"":t.Summary+(t.P==null?"":"    觉醒力量 · "+Filter.Types[Filter.Hidden(t.P)]);
   string limit=t!=null&&ready&&!busy?hunt.ExecutionLimit(t):null;
#if GEN3456
   if(t!=null&&t.P!=null)detail.Text=SuiteSummary(t,limit);
   else
#endif
   if(limit!=null)detail.Text+="\r\n"+limit;
   start.Enabled=ActionsOpen&&MatchingRead&&!busy&&(CanBeginId?HasName:ready&&!dirty&&t!=null&&limit==null);
   if(ready)seedButton.Enabled=ActionsOpen&&MatchingRead&&t!=null&&!busy&&!dirty;
   if(page==3&&v>=2&&ready&&!busy&&!DirectTid){
     bool selectedLookup=t!=null&&t.Wait>0&&!dirty;
     if(t!=null&&t.Wait==0&&!dirty)detail.Text+="\r\n点「开始刷取」直接确认本局编号。";
     if(selectedLookup){
       var request=RowLookup(filter,t.Id);
       start.Enabled=opened&&paused&&HasName&&save==null&&!verifiedID.HasValue;
       detail.Text="反查  "+LookupScope(request)+"\r\n只取名一次，命中后自动保存并导出。本局用 a 推进则按所选行执行。";
     }
     read.Visible=ShowingFilters&&opened&&HasName&&!idPages.Visible&&(selectedLookup||HasIdRequest);
     read.Enabled=selectedLookup?limit==null:HasIdRequest;
     read.Text=selectedLookup?"本局用 a 推进":"按条件反查";
   }
   tips.SetToolTip(detail,detail.Text);
#if SIX_DESK
   if(workspace!=null)workspace.Invalidate();
#endif
 }
 void RefreshRows(){
   if(!ready||busy||!ActionsOpen||!MatchingRead)return;
   if(DirectTid){expanded=false;NameHint();Buttons();return;}
   var keep=manualTarget;
   if(page==2||page==3&&filter.Max>IdResults.PageSize){
      runCaption=page==2?"正在搜索符合条件的蛋":"正在查找表里 ID";
      IReadOnlyList<Target> output=null;
      Submit(()=>{output=hunt.Rows(filter);},()=>AcceptRows(output,keep));
   }else AcceptRows(hunt.Rows(filter),keep);
 }
 void AcceptRows(IReadOnlyList<Target> found,Target keep){
   var data=found as IdResults;
   var list=found as List<Target>;
   var scent=found as ScentRows;
   int index=keep==null?0:data!=null?data.SelectAdvance(keep.Advance):scent!=null?scent.IndexOf(keep):list.FindIndex(t=>t.Advance==keep.Advance&&t.Slot==keep.Slot&&t.Path==keep.Path&&(page!=2||t.Egg!=null&&keep.Egg!=null&&t.Egg.Next==keep.Egg.Next&&t.PendingPid==keep.PendingPid&&Hunt.ExactChild(t.P,keep.P)));

   // A selection past the starter display cap still belongs to this exact paused search.
   if(page!=2&&list!=null&&index<0&&(!WildList||hunt.Wanted==0||hunt.Wanted==keep.P.Species)&&list.Count==1500&&(keep.Advance>list[1499].Advance||keep.Advance==list[1499].Advance&&keep.Slot>list[1499].Slot)&&keep.Advance<=filter.Max
       &&keep.Advance>=filter.Min&&filter.Matches(keep.P)){
      list[1499]=keep;index=1499;
   }
   if((scent!=null||WildList)&&index<0&&found.Count>0){index=0;keep=manualTarget=null;}
   rendering=true;
   try{
      idPages.Items.Clear();
      if(data!=null&&data.Pages>1){
         Fill(idPages,Enumerable.Range(1,data.Pages).Select(i=>"第 "+i+" / "+data.Pages+" 页"),data.Page);
      }
   }finally{rendering=false;}
   ShowRows(found,index,keep);
 }
 void ShowRows(IReadOnlyList<Target> found,int index,Target keep){
   rendering=true;table.BeginUpdate();
   try{
     table.SelectedIndices.Clear();table.VirtualListSize=0;rows=found;table.VirtualListSize=rows.Count;

     dirty=false;
   }finally{table.EndUpdate();rendering=false;}
   Buttons();
   rendering=true;
   try{
     if(index>=0&&rows.Count>0&&(page!=3||keep!=null)){
         table.Items[index].Selected=true;table.Items[index].Focused=true;
      }
   }finally{rendering=false;}
   table.Invalidate();
   if(Current!=null)table.EnsureVisible(index);
   if(ReadingScent){UpdateDetail();return;}
   if(page==2&&rows.Count==0)Status(hunt.NoEggText);
   else if(page==2&&hunt.ProtectFirst)Status("当前蛋已是闪光，已单独保留。确认后领入队伍。");
   else if(page==2&&index<0)Status("筛选条件已变化，请在新列表重新选择一颗蛋。");
   else if(page==2&&rows.Count!=0)Status(hunt.EggSummary+"  ·  "+rows.Count.ToString("N0")+" 个目标"+(rows[0].Egg.SecondTiming?"，下一颗生成后再定位 PID。":"。"));
   else if(page==1&&rows.Count==0)Status(filter.Max<hunt.Delay?"已读取，最大推进小于实测偏移 +"+hunt.Delay+"。":"已读取，当前筛选无匹配目标。");
   else if(index<0)Status("原目标 +"+keep.Advance+" 已被筛掉，请重新选择。");
   else if(keep!=null)Status("已保留手选目标 +"+keep.Advance+"。");
   else if(page==1)Status("已读取 "+rows.Count.ToString("N0")+" 行。选一行，点「开始刷取」。");
   else if(LocatedScent)Status(ScentResultStatus());
   else if(WildList)Status(hunt.WildStatus);
   else Status(page==3&&v<2?"选择目标 ID。+0 直接确认，其他行等待开场推进。":page==3?"选一行反查启动时间。也可留在本局用 a 逐次推进。":"已暂停    ·    实测偏移 +"+hunt.Delay+"    ·    请选择目标帧。");
   UpdateDetail();
 }
}
