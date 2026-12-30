using System;
using System.Linq;
using System.Windows.Forms;
using System.IO;
using System.IO.Compression;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Collections.Generic;

sealed class Position {
 public string Game,Photo,Place,Stop,Group;
 public int Page,Index;
 public Route Task;
 public string Label {get{return new[]{"黑","白","黑２","白２"}["BAED".IndexOf(Game)];}}
 public string Title {get{return Page==1?Gen5.Name(Task.Species)+"    "+Task.Level+"   ·   "+Task.Badge:Task.Name;}}
 public override string ToString(){return Label+"　"+(Page==1?Gen5.Name(Task.Species)+"  ·  "+Place:Task.Name);}
 public bool Matches(string text){
  var s=(Group+" "+Place+" "+Task.Name).ToLowerInvariant();
  int id;
  if(Page==1&&int.TryParse(text.Trim().TrimStart('#'),out id))return Task.Species==id;
  return text.ToLowerInvariant().Replace('２','2').Split(new[]{' ','　'},StringSplitOptions.RemoveEmptyEntries)
   .All(q=>s.Replace('２','2').Contains(q)||Task.Search(q));
 }
 // Keep the main screen, target picker and photo instructions on the same entry.
 static readonly Lazy<Dictionary<string,string[]>> indexRows=new Lazy<Dictionary<string,string[]>>(()=>{
  using(var packed=typeof(Position).Assembly.GetManifestResourceStream("atlas.index")){
   if(packed!=null)return ParseIndex(packed);
  }
  return ReadArchivedIndex();
 });
 static Dictionary<string,string[]> ReadArchivedIndex(){
  using(var file=typeof(Position).Assembly.GetManifestResourceStream("atlas.zip"))
  using(var zip=new ZipArchive(file,ZipArchiveMode.Read))
    return ParseIndex(zip.GetEntry("index.tsv").Open());
 }
 static Dictionary<string,string[]> ParseIndex(Stream input){
  using(var stream=new StreamReader(input)){
   var data=new Dictionary<string,string[]>();
   string line;
   while((line=stream.ReadLine())!=null){var f=line.Split('\t');data.Add(f[0],f);}
   return data;
  }
 }
 public static string[] Fixed(char game,int index,string species,string place){
  var f=indexRows.Value[game+"-1-"+index];
  bool ball=place.Contains("·伪装球 ")&&f[2].StartsWith(place.Split(' ')[0]+"·");
  Pilot.Require(f[1]==species&&(f[2]==place||ball),"站位与目标不一致。");
  return f;
 }
 public static List<Position> Read(ZipArchive zip){
   var all=new List<Position>();var data=indexRows.Value;
   foreach(char game in "BAED")for(int page=0;page<=3;page++){
    Route[] tasks=page==1?Route.ForVersion("IR"+game+"J"):Route.List(page);
    for(int i=0;i<tasks.Length;i++){
     var t=tasks[i];int index=page==1?t.CatalogIndex:i;
     var f=data[game+"-"+page+"-"+index];
     Pilot.Require(f[1]==t.Species.ToString()&&(page!=1||t.Place==f[2])&&zip.GetEntry(f[3])!=null,"站位与目标不一致。");
     all.Add(new Position{Game=game.ToString(),Page=page,Index=index,Task=t,Photo=f[3],Place=f[2],Stop=t.Surf&&i==10?"冲浪到波纹的上下左右任一相邻格，停稳后读取。工具会自动朝波纹移动。":f[4],
       Group=page==1?t.Group:page==0?"野生刷闪":page==2?"孵蛋刷闪":"表里 ID"});
    }
   }
   Pilot.Require(data.Count==all.Count,"站位目录需要更新。");
   return all;
 }
}
sealed class PixelPhoto:Control {
 public Image Photo;
 public PixelPhoto(){DoubleBuffered=true;ResizeRedraw=true;BackColor=Skin.Head;Cursor=Cursors.Hand;}
 protected override void OnPaint(PaintEventArgs e){
  base.OnPaint(e);if(Photo==null)return;
  double scale=Math.Min(Width/(double)Photo.Width,Height/(double)Photo.Height);
  int w=(int)(scale*Photo.Width),h=(int)(scale*Photo.Height);
  e.Graphics.InterpolationMode=InterpolationMode.NearestNeighbor;
  e.Graphics.PixelOffsetMode=PixelOffsetMode.Half;
  e.Graphics.DrawImage(Photo,new Rectangle((Width-w)/2,(Height-h)/2,w,h),0,0,Photo.Width,Photo.Height,GraphicsUnit.Pixel);
 }
}
sealed class Album:Form {
 readonly ZipArchive archive;
 readonly List<Position> all;
 readonly Position original;
 readonly bool allow;
 readonly Picker version=new Picker(),category=new Picker(),badge=new Picker();
 readonly TextBox query=new TextBox();
 readonly ListBox choices=new ListBox();
 readonly PixelPhoto photo=new PixelPhoto();
 readonly Label title=new Label(),place=new Label(),instructions=new Label(),total=new Label(),hint=new Label(),prompt=new Label();
 readonly ActionButton reset,home,zoom,use,close;
 bool changing;
 public Position Current{get{return choices.SelectedItem as Position;}}
 static ActionButton ButtonOn(Control parent,string name,string text,Action click,bool main=false){
  var b=new ActionButton{Name=name,Text=text,Font=Skin.Font(10,true),Soft=true,Primary=main,BackColor=main?Skin.Blue:Color.White,ForeColor=main?Color.White:Skin.Blue};
  parent.Controls.Add(b);b.Click+=(s,e)=>click();return b;
 }
 public Album(ZipArchive zip,string code,int page,int index,bool canUse,Rectangle area){
  archive=zip;allow=canUse;
  all=Position.Read(zip);
  original=all.Single(a=>a.Game[0]==code[2]&&a.Page==page&&a.Index==index);
  Name="stationAlbum";Text="站位图册  ·  日版";Font=Skin.Font(10);ForeColor=Skin.Ink;
  AutoScaleMode=AutoScaleMode.None;StartPosition=FormStartPosition.CenterParent;
  BackColor=Color.White;MinimizeBox=false;ShowInTaskbar=false;
  MinimumSize=new Size(716,494);ClientSize=new Size(Math.Min(1000,area.Width-60),Math.Min(664,area.Height-78));
  reset=ButtonOn(this,"all","全部站位",()=>ResetList(false),true);
  home=ButtonOn(this,"home","当前目标",()=>ResetList(true));
  zoom=ButtonOn(this,"enlarge","放大查看",Zoom);
  use=ButtonOn(this,"use","选用此目标",()=>{if(use.Enabled)DialogResult=DialogResult.OK;},true);
  close=ButtonOn(this,"close","返回",()=>DialogResult=DialogResult.Cancel);CancelButton=close;
  Controls.AddRange(new Control[]{version,category,badge,query,choices,photo,title,place,instructions,total,hint,prompt});
  version.Name="version";category.Name="category";badge.Name="badge";choices.Name="choices";query.Name="query";photo.Name="picture";
  version.Items.AddRange(new[]{"全部版本","黑","白","黑２","白２"});
  category.Items.Add("全部分类");category.Items.AddRange(all.Select(a=>a.Group).Distinct().ToArray());
  badge.Items.AddRange(Route.Badges);
  foreach(var c in new[]{version,category,badge}){c.ItemHeight=24;c.DropDownWidth=145;c.SelectedIndexChanged+=(s,e)=>RefreshList(null);}
  prompt.Text="搜索";prompt.TextAlign=hint.TextAlign=place.TextAlign=total.TextAlign=title.TextAlign=ContentAlignment.MiddleLeft;
  title.Font=Skin.Font(14,true);place.ForeColor=Skin.Blue;
  total.ForeColor=hint.ForeColor=Skin.Muted;hint.Text="点击图片可放大";
  instructions.Font=Skin.Font(11);instructions.UseMnemonic=false;instructions.Name="steps";
  choices.IntegralHeight=false;choices.BorderStyle=BorderStyle.FixedSingle;choices.DrawMode=DrawMode.OwnerDrawFixed;choices.ItemHeight=45;
  choices.DrawItem+=DrawChoice;choices.SelectedIndexChanged+=(s,e)=>ShowSelection();
  query.BorderStyle=BorderStyle.FixedSingle;query.Font=Skin.Font(11);query.TextChanged+=(s,e)=>RefreshList(null);
  query.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Down&&choices.Items.Count>0){choices.Focus();e.SuppressKeyPress=true;}};
  photo.Click+=(s,e)=>Zoom();
  Resize+=(s,e)=>Arrange();Arrange();ResetList(true);ActiveControl=choices;
 }
 void Arrange(){
  int w=ClientSize.Width,h=ClientSize.Height,left=Math.Min(340,Math.Max(296,w*35/100)),x=left+21,r=w-x-16;
  reset.SetBounds(14,12,104,34);home.SetBounds(125,12,98,34);total.SetBounds(229,12,left-226,34);
  version.SetBounds(14,56,86,32);category.SetBounds(106,56,left-199,32);badge.SetBounds(left-87,56,87,32);
  prompt.SetBounds(14,94,39,28);query.SetBounds(54,94,left-54,28);
  choices.SetBounds(14,130,left-14,h-145);
  title.SetBounds(x,9,r,35);place.SetBounds(x,43,r,28);
  int ih=h<550?118:102;
  photo.SetBounds(x,78,r,h-147-ih);instructions.SetBounds(x,h-58-ih,r,ih);
  hint.Visible=r>=422;hint.SetBounds(x,h-50,Math.Max(0,r-306),36);zoom.SetBounds(x+r-302,h-50,94,36);
  use.SetBounds(x+r-200,h-50,113,36);close.SetBounds(x+r-79,h-50,79,36);
  choices.Invalidate();
 }
 void DrawChoice(object sender,DrawItemEventArgs e){
  if(e.Index<0)return;
  var row=(Position)choices.Items[e.Index];var b=e.Bounds;
  bool selected=(e.State&DrawItemState.Selected)!=0;
  using(var brush=new SolidBrush(selected?Skin.Select:Color.White))e.Graphics.FillRectangle(brush,b);
  TextRenderer.DrawText(e.Graphics,row.Label,Font,new Rectangle(7,b.Y+2,39,40),Skin.Blue,Skin.Flags);
  TextRenderer.DrawText(e.Graphics,row.Page==1?Gen5.Name(row.Task.Species)+"   "+row.Task.Level+"   "+row.Task.Badge:row.Task.Name,Font,new Rectangle(50,b.Y+2,b.Width-54,21),Skin.Ink,Skin.Flags);
  TextRenderer.DrawText(e.Graphics,row.Place,Font,new Rectangle(50,b.Y+22,b.Width-54,20),Skin.Muted,Skin.Flags);
 }
 void ResetList(bool current){
  changing=true;query.Clear();category.SelectedIndex=badge.SelectedIndex=0;
  version.SelectedIndex=current?"BAED".IndexOf(original.Game)+1:0;changing=false;
  RefreshList(current?original:Current);if(!current)query.Focus();
 }
 void RefreshList(Position want){
  if(changing)return;
  string filter=query.Text.Trim();int game=version.SelectedIndex;
  var found=all.Where(a=>(game==0||a.Game[0]=="BAED"[game-1])&&(category.SelectedIndex==0||category.Text==a.Group)&&
   (badge.SelectedIndex==0||a.Page==1&&badge.Text==a.Task.Badge)&&a.Matches(filter)).ToArray();
  changing=true;choices.BeginUpdate();choices.Items.Clear();choices.Items.AddRange(found);
  if(found.Length!=0){choices.SelectedIndex=Math.Max(0,Array.IndexOf(found,want));choices.TopIndex=Math.Max(0,choices.SelectedIndex-2);}
  choices.EndUpdate();changing=false;total.Text=found.Length+" 项";ShowSelection();
 }
 void ShowSelection(){
  if(changing)return;
  var a=Current;var old=photo.Photo;photo.Photo=null;if(old!=null)old.Dispose();
  use.Enabled=allow&&a!=null&&a.Game==original.Game&&a!=original&&!a.Task.Disabled;
  zoom.Enabled=a!=null;
  use.Text=a==original?"当前目标":a!=null&&a.Game!=original.Game?"跨版本浏览":!allow||a!=null&&a.Task.Disabled?"仅供浏览":"选用此目标";
  if(a==null){title.Text="没有匹配的站位";place.Text="试试其他关键词或点击「全部站位」";instructions.Text="";}
  else{
   title.Text=a.Title;place.Text=a.Label+"    /    "+a.Group+"    /    "+a.Place;
   instructions.Text=a.Stop;
   using(var s=archive.GetEntry(a.Photo).Open())using(var pic=Image.FromStream(s))photo.Photo=new Bitmap(pic);
  }
  photo.Invalidate();
 }
 protected override void Dispose(bool disposing){
  if(disposing&&photo.Photo!=null){photo.Photo.Dispose();photo.Photo=null;}
  base.Dispose(disposing);
 }
 void Zoom(){
  if(photo.Photo==null)return;
  using(var d=new Form{Text=Current.Title+"  ·  "+Current.Place,Name="zoom",AutoScaleMode=AutoScaleMode.None,
   StartPosition=FormStartPosition.CenterParent,BackColor=Color.White,MinimumSize=new Size(480,340),WindowState=FormWindowState.Maximized,KeyPreview=true,ShowInTaskbar=false}){
   var panel=new Panel{AutoScroll=true,BackColor=Skin.Navy};d.Controls.Add(panel);
   var big=new PixelPhoto{Photo=photo.Photo,BackColor=Skin.Navy};panel.Controls.Add(big);
   int scale=0;
   Action position=()=>{
    panel.AutoScrollPosition=Point.Empty;
    int w=panel.Width,h=panel.Height;
    var size=scale==0?new Size(w,h):new Size(scale*256,scale*192);
    big.SetBounds(Math.Max(0,(w-size.Width)/2),Math.Max(0,(h-size.Height)/2),size.Width,size.Height);
    panel.AutoScrollPosition=new Point(Math.Max(0,(size.Width-w)/2),Math.Max(0,(size.Height-h)/2));
   };
   var fit=ButtonOn(d,"fit","适应窗口",()=>{scale=0;position();},true);
   var minus=ButtonOn(d,"minus","缩小",()=>{scale=Math.Max(1,(scale==0?Math.Min(panel.Width/256,panel.Height/192):scale)-1);position();});
   var plus=ButtonOn(d,"plus","放大",()=>{scale=Math.Min(12,(scale==0?Math.Min(panel.Width/256,panel.Height/192):scale)+1);position();});
   var back=ButtonOn(d,"back","返回图册",d.Close);d.CancelButton=back;
   big.Click+=(s,e)=>d.Close();
   Action arrange=()=>{int w=d.ClientSize.Width;panel.SetBounds(0,0,w,d.ClientSize.Height-54);
    fit.SetBounds(12,panel.Bottom+9,105,36);minus.SetBounds(124,panel.Bottom+9,80,36);plus.SetBounds(211,panel.Bottom+9,80,36);back.SetBounds(w-122,panel.Bottom+9,110,36);position();};
   d.Resize+=(s,e)=>arrange();d.Shown+=(s,e)=>arrange();arrange();d.ShowDialog(this);
  }
 }
}
partial class Window {
 void ShowGuide(){
  if(busy||route==null)return;
  using(var archive=new ZipArchive(new MemoryStream(Pilot.Resource("atlas.zip")),ZipArchiveMode.Read))
  using(var d=new Album(archive,Code,page,page==1?route.CatalogIndex:method.SelectedIndex,!p.Held,Screen.FromControl(this).WorkingArea)){
   if(d.ShowDialog(this)!=DialogResult.OK||p.Held||busy)return;
   var a=d.Current;
   if(a==null||a.Game[0]!=Code[2]||a.Task.Disabled)return;
   if(page!=a.Page)Switch(a.Page);
   if(page==1)SelectFixed(a.Task);else method.SelectedIndex=a.Task.Surf?2:a.Index;
  }
 }
}
