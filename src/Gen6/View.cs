using System;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

class UI:Form {
#if SIX_DESK
 public static Color Ink=Skin.C(0x20252e),Blue=Skin.C(0x30333a),Page=Skin.C(0xf6f6f5),Muted=Skin.C(0x657082),Green=Color.FromArgb(5,124,100),Pale=Skin.C(0xfff4d3);
#else
 public static Color Ink=Color.FromArgb(30,47,77),Blue=Color.FromArgb(26,97,221),Page=Color.FromArgb(242,245,250),Muted=Color.FromArgb(83,102,134),Green=Color.FromArgb(5,124,100),Pale=Color.FromArgb(228,238,255);
#endif
 public static Font FontAt(int size,bool bold=false){return new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);}
 public UI(){AutoScaleMode=AutoScaleMode.None;Font=FontAt(14);ForeColor=Ink;BackColor=Page;StartPosition=FormStartPosition.CenterScreen;}
 public static T Put<T>(Control host,T c,int x,int y,int w,int h)where T:Control{c.SetBounds(x,y,w,h);host.Controls.Add(c);return c;}
 public static Label L(Control host,string text,int x,int y,int w,int h,int size=14,bool bold=false){
    return Put(host,new Label{Text=text,Font=FontAt(size,bold),TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false,BackColor=Color.Transparent},x,y,w,h);
 }
 public static Button B(Control host,string text,int x,int y,int w,int h,Action click,bool accent=false){
    var b=Put(host,new Button{Text=text,BackColor=accent?Blue:Color.White,ForeColor=accent?Color.White:Ink,Font=FontAt(14,true),Cursor=Cursors.Hand,FlatStyle=FlatStyle.Flat,TabStop=false},x,y,w,h);
    b.FlatAppearance.BorderColor=Color.FromArgb(210,220,236);b.FlatAppearance.BorderSize=accent?0:1;
#if SIX_DESK
    if(accent){b.BackColor=SuiteArt.Gold;b.ForeColor=Ink;b.FlatAppearance.MouseOverBackColor=Skin.C(0xffc026);}
    b.FlatAppearance.BorderColor=Skin.Line;
#endif
    b.Click+=(s,e)=>{try{click();}catch(Exception ex){Warn(host,ex.Message);}};return b;
 }
 internal static Action<Control,string> Notice=(f,t)=>MessageBox.Show(f,t,"Shiny Pilot · 第六世代",MessageBoxButtons.OK,MessageBoxIcon.Information);
 public static void Warn(Control f,string text){Notice(f,text);}
 public static ComboBox Combo(Control host,int x,int y,int w,string[] list){
    var box=Put(host,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Font=FontAt(15),IntegralHeight=false,DropDownHeight=320},x,y,w,32);
    box.Items.AddRange(list);if(list.Length>0)box.SelectedIndex=0;return box;
 }
 public static DataGridView Grid(Control host,int x,int y,int w,int h,string[] titles,int[] widths){
    var g=Put(host,new DataGridView{BackgroundColor=Color.White,BorderStyle=BorderStyle.None,RowHeadersVisible=false,EnableHeadersVisualStyles=false,ColumnHeadersHeight=36,AllowUserToResizeRows=false,ReadOnly=true,SelectionMode=DataGridViewSelectionMode.FullRowSelect,AllowUserToAddRows=false,AllowUserToDeleteRows=false,MultiSelect=false,CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal,GridColor=Page,ColumnHeadersBorderStyle=DataGridViewHeaderBorderStyle.None},x,y,w,h);
    g.RowTemplate.Height=33;g.ColumnHeadersDefaultCellStyle=new DataGridViewCellStyle{BackColor=Color.FromArgb(232,238,247),ForeColor=Muted,Font=FontAt(13,true),Padding=new Padding(4,0,0,0),SelectionBackColor=Pale};
    g.DefaultCellStyle=new DataGridViewCellStyle{ForeColor=Ink,SelectionBackColor=Pale,SelectionForeColor=Blue,Font=FontAt(13),Padding=new Padding(4,0,0,0)};
    for(int i=0;i<titles.Length;i++){int j=g.Columns.Add("c"+i,titles[i]);g.Columns[j].SortMode=DataGridViewColumnSortMode.NotSortable;g.Columns[j].Width=widths[i];}
#if SIX_DESK
    g.ColumnHeadersDefaultCellStyle.BackColor=g.ColumnHeadersDefaultCellStyle.SelectionBackColor=Blue;
    g.ColumnHeadersDefaultCellStyle.ForeColor=g.ColumnHeadersDefaultCellStyle.SelectionForeColor=Color.White;
    g.Columns[0].HeaderCell.Style.BackColor=g.Columns[0].HeaderCell.Style.SelectionBackColor=SuiteArt.Gold;
    g.Columns[0].HeaderCell.Style.ForeColor=g.Columns[0].HeaderCell.Style.SelectionForeColor=Ink;
#endif
    g.Columns[titles.Length-1].AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill;
    return g;
 }
 public static DialogResult ShowGuide(Control parent,Route r,bool choose,int gender=0,int appearance=0,int language=2){
    if(SiteReview.Catalogue(r,language)!="")return DialogResult.Cancel;
    var scene=StationScene.For(r,gender,appearance,language);
    bool photo=scene!=null;
    var work=Screen.FromControl(parent).WorkingArea;
    int imageHeight=photo&&scene.DualScreen?960:584;
    double scale=Math.Max(0.1,Math.Min(1,Math.Min((work.Width-452)/800.0,(work.Height-126)/(double)imageHeight)));
    int width=!photo?455:410+(int)(800*scale);
    int height=!photo?390:Math.Max(410,38+(int)(imageHeight*scale));
    using(var d=new UI{Text=(r.Task==3?"表里 ID 刷取":"站位与操作")+"   ·   "+DB.Titles[r.V],FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,ClientSize=new Size(width,height),StartPosition=FormStartPosition.CenterParent}){
     var title=L(d,r.Title+(r.Locked?"  ·  锁闪":""),22,18,360,44,23,true);
     title.ForeColor=r.Locked?Color.Firebrick:Ink;
     var location=L(d,r.Kind+"   ·   "+r.Place+"   "+r.Level,22,66,365,52,15,true);
     location.ForeColor=Blue;
     var details=L(d,(photo?scene.ApproachText(r):r.Task==1?"停手画面待核实，以下为地点和条件。\r\n\r\n":"")+r.Instructions,22,124,photo?353:409,height-193,15);
     details.TextAlign=ContentAlignment.TopLeft;
     bool pair=photo&&r.Task==0&&scene.BeforeMenu(r)!=null;
     if(photo){
       var preview=Put(d,new StopPicture(),390,19,width-410,height-38);
       preview.SetRoute(r,gender,appearance,language);
       if(r.Task==0)WildGuide44.Add(d,choose,r,language,preview,title,location,details,pair);
       if(r.Task==1){
          var select=Combo(d,choose?310:142,d.ClientSize.Height-60,choose?77:120,new[]{"日语","英语"});
          select.SelectedIndex=language==1?0:1;
          select.SelectedIndexChanged+=(s,e)=>{
              int lang=select.SelectedIndex==0?1:2;
              preview.SetRoute(SiteReview.Catalogue(r,lang)==""?r:null,gender,appearance,lang);
           };
       }
     }
     B(d,"返回",22,d.ClientSize.Height-62,104,38,d.Close);
     if(choose)B(d,r.Locked?"查看锁闪来源":"选为目标",140,d.ClientSize.Height-62,pair?104:164,38,()=>{d.DialogResult=DialogResult.OK;},true);
     return d.ShowDialog(parent);
    }
 }
}
class Atlas:UI {
 public Route Selected;
 List<Route> rows=new List<Route>();
 public DataGridView Table;
 TextBox query;
 ComboBox versions,kind;
 public Atlas(int v,string keyword,int language=2){
   Text="全部站位  ·  双击一行查看站位和刷法";ClientSize=new Size(955,610);MinimumSize=new Size(830,500);
   L(this,"站位总表",20,10,180,46,22,true);
   L(this,"灰色条目仅供查阅，选择后可在下方查看原因。",185,15,440,39).ForeColor=Muted;
   var sort=Combo(this,691,20,244,new[]{"当前版本 · 已验证优先","当前版本 · 按地点","当前版本 · 按刷法"});
   query=Put(this,new TextBox{Text=keyword,Font=FontAt(16)},20,66,286,32);
   versions=Combo(this,317,66,150,new[]{"所有版本","宝可梦 X","宝可梦 Y","阿尔法蓝宝石","欧米伽红宝石"});
   kind=Combo(this,479,66,156,new[]{"全部刷法"}.Concat(Route.All.Select(r=>r.Kind).Distinct().OrderBy(x=>x)).ToArray());
   L(this,"搜索名称、图鉴号、地点或甜甜香气",650,61,295,36,13).ForeColor=Muted;
   Table=Grid(this,20,110,915,420,new[]{"版本","目标","等级","来源","地点","站位 / 朝向","刷闪状态"},new[]{55,136,50,111,162,266,110});
   Table.Columns[5].AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill;Table.Columns[6].AutoSizeMode=DataGridViewAutoSizeColumnMode.None;Table.Columns[6].Width=113;Table.Anchor=AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right;
   Func<Route,string> reason=r=>SiteReview.Catalogue(r,language);
    Table.VirtualMode=true;
   Table.CellValueNeeded+=(s,e)=>{if(e.RowIndex>=rows.Count)return;var r=rows[e.RowIndex];var why=reason(r);e.Value=new[]{DB.Games[r.V],r.Title+(r.Locked?" [锁闪]":""),string.IsNullOrEmpty(r.Level)?"—":r.Level,r.Kind,r.Place,why==""?r.Hint:SiteReview.Explain(r,why),why==""?r.Status:why}[e.ColumnIndex];};
   Table.CellFormatting+=(s,e)=>{if(e.RowIndex<rows.Count){var r=rows[e.RowIndex];if(reason(r)!="")e.CellStyle.SelectionForeColor=e.CellStyle.ForeColor=r.Locked?Color.Firebrick:Skin.Muted;else if(r.CanRead)e.CellStyle.ForeColor=Green;}};
   var info=L(this,"",20,542,525,49,13);info.ForeColor=Muted;info.Anchor=AnchorStyles.Left|AnchorStyles.Bottom;
   Func<Route> active=()=>Table.CurrentRow!=null&&Table.CurrentRow.Index>=0&&Table.CurrentRow.Index<rows.Count?rows[Table.CurrentRow.Index]:null;
    Action sync=()=>{
       var r=active();string why=r==null?"":reason(r);
       bool available=r!=null&&why=="";
       Controls["choose"].Enabled=Controls["preview"].Enabled=available;
       Controls["choose"].BackColor=available?Blue:Skin.Sub;
       Controls["preview"].BackColor=available?Color.White:Skin.Sub;
       info.Text=r==null?"未找到对应来源。未收录不代表锁闪。":!available?SiteReview.Explain(r,why):rows.Count+" 条来源   ·   当前版本在前，双击查看说明";
    };
    Action update=()=>{
     string q=query.Text.Trim();
     var matches=Route.All.Where(r=>(versions.SelectedIndex==0||r.V==versions.SelectedIndex-1)&&(kind.SelectedIndex==0||r.Kind==kind.Text)&&r.Match(q)).OrderBy(r=>r.V==v?0:1);
     var ordered=sort.SelectedIndex==0?matches.ThenBy(r=>reason(r)==""?0:r.Locked?2:1):sort.SelectedIndex==1?matches.ThenBy(r=>System.Text.RegularExpressions.Regex.Replace(r.Place,@"\d+",m=>m.Value.PadLeft(4,'0'))):matches.ThenBy(r=>r.Kind);
     rows=ordered.ThenBy(r=>r.Number).ToList();
     Table.RowCount=rows.Count;Table.Invalidate();if(rows.Count>0)Table.CurrentCell=Table[0,0];
     sync();
   };
   Action<bool> select=detail=>{
      var r=active();if(r==null||reason(r)!="")return;
       if(detail&&ShowGuide(this,r,true,0,0,language)!=DialogResult.OK)return;
      Selected=r;DialogResult=DialogResult.OK;
   };
   // SelectionChanged fires with the previous CurrentRow on keyboard and mouse navigation.
   Table.CurrentCellChanged+=(s,e)=>sync();
   Table.CellDoubleClick+=(s,e)=>{if(e.RowIndex>=0)select(true);};
   var preview=B(this,"查看站位",670,548,112,38,()=>select(true));preview.Name="preview";preview.Anchor=AnchorStyles.Bottom|AnchorStyles.Right;
   var use=B(this,"选为目标",794,548,140,38,()=>select(false),true);use.Name="choose";use.Anchor=AnchorStyles.Bottom|AnchorStyles.Right;
   sort.SelectedIndexChanged+=(s,e)=>update();query.TextChanged+=(s,e)=>update();kind.SelectedIndexChanged+=(s,e)=>update();versions.SelectedIndexChanged+=(s,e)=>update();
   Shown+=(s,e)=>{query.Focus();query.SelectAll();}; update();
 }
}
class IdConditions:UI {
 public Filter Result;
 public IdConditions(Filter f,string maximum,string tid,string sid,bool xy=false){
   Text="筛选条件";ClientSize=new Size(448,336);FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;
   L(this,"表里 ID  ·  TinyMT",23,12,370,40,19,true);
   Func<string,int,int,int,NumericUpDown> number=(title,x,y,value)=>{
      L(this,title,x,y,180,28);return Put(this,new NumericUpDown{Maximum=int.MaxValue,Value=value,Font=FontAt(15)},x,y+31,180,30);
   };
   var min=number(xy?"最小额外推进":"最小重选次数",23,64,f.Min);var max=number(xy?"最大额外推进":"最大重选次数",236,64,f.Max);
   int top;if(int.TryParse(maximum,out top)&&top>=0)max.Value=top;
   int i=0;Func<string,string,TextBox> field=(label,num)=>{
       int x=23+139*i++;L(this,label,x,147,121,30);return Put(this,new TextBox{Text=num},x,179,119,28);
     };
     var a=field("表 ID",tid);var b=field("里 ID",sid);var c=field("TSV",f.TSV<0?"":f.TSV.ToString());
     L(this,"编号留空表示不限。搜索和自动刷取都按上方范围执行。",23,214,410,40,13);
   B(this,"恢复默认",23,272,125,40,()=>{Result=new Filter();DialogResult=DialogResult.OK;});
   B(this,"应用筛选",274,272,144,40,()=>{
     if(min.Value>max.Value)throw new Exception("最小推进不能超过最大推进。");
     var r=new Filter{Min=(int)min.Value,Max=(int)max.Value,OnlyShiny=f.OnlyShiny};
     r.TID=Get(a,65535);r.SID=Get(b,65535);r.TSV=Get(c,4095);r.Validate(true);
     Result=r;DialogResult=DialogResult.OK;
   },true);
 }
 static int Get(TextBox b,int max){if(b.Text.Trim()=="")return -1;int n;if(!int.TryParse(b.Text,out n)||n<0||n>max)throw new Exception("请输入 0 到 "+max+" 的整数。");return n;}
}
