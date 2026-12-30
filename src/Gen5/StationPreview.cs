using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.IO;
using System.Linq;

// The walkthrough owns this view. Hiding it for results or automation hides
// the photo as well. Only the selected 256 x 192 capture is kept in memory.
sealed class StationPreview : Control {
 readonly Font title=Skin.Font(12,true),note=Skin.Font(10);
 Bitmap photo;
 string key,stop,source;
 Rectangle picture;
 bool thumbnail;
 public StationPreview(){
  Cursor=Cursors.Hand;Name="stationPreview";BackColor=Color.White;Visible=false;
  DoubleBuffered=true;ResizeRedraw=true;TabStop=false;
  AccessibleRole=AccessibleRole.Graphic;
 }
 public void Clear(){
  Visible=false;key=null;picture=Rectangle.Empty;
  if(photo!=null){photo.Dispose();photo=null;}
 }
 protected override void Dispose(bool disposing){
  if(disposing){if(photo!=null)photo.Dispose();photo=null;title.Dispose();note.Dispose();}
  base.Dispose(disposing);
 }
 public void SelectPhoto(string id,string instruction,string credit,Func<Bitmap> read){
  if(key==id)return;
  Clear();key=id;stop=instruction;source=credit;
  try{photo=read();}
  catch(InvalidDataException){}catch(IOException){}catch(ArgumentException){}catch(UnauthorizedAccessException){}
  if(photo==null)source="本位置暂无实拍";
  AccessibleName="停留画面　"+stop+"　"+source;
  Invalidate();
 }
 public bool HasPhoto {get{return photo!=null;}}
 public void Reference(string label,Func<Bitmap> read){
  photo=read();
  if(photo!=null){source=label;AccessibleName="停留画面　"+stop+"　"+source;Invalidate();}
 }
 public void Arrange(Panel card,int top,int room,int pad,Label heading,Label body){
  int h=room-top-5;
  thumbnail=h<60;
  if(photo==null){
   Visible=false;
   string label=stop+(photo==null?" · "+source:"");
   if(heading.Visible&&Skin.Measure(heading.Text+"　"+label,heading.Font)<heading.Width)
    heading.Text+="　"+label;
   else body.Text=label+"。"+body.Text;
   return;
  }
  card.Height=room;
  if(thumbnail){
   // Even at the minimum window height keep an uncropped, clickable
   // thumbnail. The full directions remain in the tooltip and guide.
   int width=Math.Min((room-8)/3*4,(card.Width-2*pad)/3);
   heading.Visible=false;
   int textLeft=pad+width+10,textWidth=Math.Max(1,card.Width-textLeft-pad);
   int lineHeight=room<60?21:26;
   SetBounds(pad,3,width,room-6);
   heading.SetBounds(textLeft,2,textWidth,lineHeight);
   heading.Text=stop;heading.Visible=true;
   body.SetBounds(textLeft,2+lineHeight,textWidth,Math.Max(18,room-lineHeight-4));
   if(source.Contains("参考"))body.Text=source+"。"+body.Text;
   Visible=true;
   return;
  }
  SetBounds(pad,top-4,Math.Max(1,card.Width-pad*2),h+4);
  Visible=true;
 }
 static Rectangle Fit(Rectangle box){
  int unit=Math.Max(1,Math.Min(box.Width/4,box.Height/3));
  return new Rectangle(box.X+(box.Width-4*unit)/2,box.Y+(box.Height-3*unit)/2,4*unit,3*unit);
 }
 static void Draw(Graphics g,Bitmap b,Rectangle rect){
  var state=g.Save();
  g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;
  g.DrawImage(b,rect,0,0,b.Width,b.Height,GraphicsUnit.Pixel);
  g.Restore(state);
  using(var pen=new Pen(Skin.Line))g.DrawRectangle(pen,rect.X-1,rect.Y-1,rect.Width+1,rect.Height+1);
 }
 protected override void OnPaint(PaintEventArgs e){
  base.OnPaint(e);if(photo==null)return;
  var g=e.Graphics;
  if(thumbnail){
   picture=Fit(new Rectangle(1,1,Width-2,Height-2));Draw(g,photo,picture);return;
  }
  using(var pen=new Pen(Skin.Line))g.DrawLine(pen,0,0,Width,0);
  bool side=Height<164;
  int band=Height>=360?54:38;
  picture=Fit(side?new Rectangle(2,6,Math.Min(Width/3,204),Height-12):
                   new Rectangle(2,band,Width-4,Math.Min(Height-band-(Height>=360?16:7),960)));
  if(!side)picture.Y=band+(Height-band-picture.Height)/2-2;
  Draw(g,photo,picture);
  int x=side?picture.Right+14:Math.Max(0,(Width-Math.Max(550,picture.Width))/2);
  int right=side?Width:Width-x;
  int y=side?Math.Max(1,Height/2-24):0;
  var font=Width<500||Height<170?note:title;
  var flags=Skin.Flags;
  string hint=source+"  ·  点击放大";
  int n=Skin.Measure(hint,note),w=right-x;
  bool nextLine=side&&Height>=53;
  if(!nextLine&&Skin.Measure(stop,font)+n+20>w){hint=source;n=Skin.Measure(hint,note);}
  if(!nextLine&&Skin.Measure(stop,font)+n+10>w&&source=="游戏实拍"){hint="";n=0;}
  int line=side?(nextLine?25:Height):band;
  TextRenderer.DrawText(g,stop,font,new Rectangle(x,y,Math.Max(1,nextLine?w:w-n-6),line),Skin.Navy,flags);
  if(hint!="")TextRenderer.DrawText(g,hint,note,new Rectangle(nextLine?x:right-n,nextLine?y+24:y,nextLine?w:n,line),
    source.Contains("参考")?Skin.C(0x945912):Skin.Blue,flags);
 }
 protected override void OnClick(EventArgs e){
  base.OnClick(e);if(photo==null)return;
  var area=Screen.FromControl(this).WorkingArea;
  using(var dialog=new Form()){
   dialog.Text=stop+"　·　"+source;dialog.BackColor=Skin.Navy;
   dialog.StartPosition=FormStartPosition.CenterParent;dialog.ShowInTaskbar=false;
   dialog.ClientSize=new Size(Math.Min(1024,area.Width-32),Math.Min(768,area.Height-60));
   dialog.Resize+=(s,a)=>dialog.Invalidate();
   dialog.Paint+=(s,a)=>{if(photo!=null)Draw(a.Graphics,photo,Fit(dialog.ClientRectangle));};
   dialog.Click+=(s,a)=>dialog.Close();
   dialog.KeyDown+=(s,a)=>{if(a.KeyCode==Keys.Escape||a.KeyCode==Keys.Enter)dialog.Close();};
   dialog.ShowDialog(FindForm());
  }
 }
}

partial class Window {
 string StationStop(Route r){
  if(r.Disabled)return "剧情画面 · 此处无法捕获";
  if(r.Starter)return r.CatalogIndex<3?"屋内画面 · 先别打开礼物盒":"眺望台画面 · 先别和白露对话";
  if(r.Kind=="ROAM")return "屋内画面 · 面朝出口，先别出门";
  if(r.Kind=="TRADE"&&r.CatalogIndex>=111)return "交换对话框 · 停在图中这一页，先别按 A";
  if(r.CatalogIndex==57||r.CatalogIndex==58)return "地图画面 · 朝右，先别走进触发格";
  if(r.CatalogIndex==72)return "地图画面 · 朝上，先别走进触发格";
  if(r.Kind=="TRADE")return "地图画面 · 面朝交换者，先别对话";
  if(r.Kind=="GIFT"||r.Kind=="GGEGG")return "地图画面 · 领取前，先别按 A";
  return "地图画面 · 面朝目标，先别按 A";
 }
 void ShowStation(int top,int room,int pad){
  if(page!=1||busy||route==null||!route.Named||p.Live&&p.NewGame||resultNote!=""){
   station.Clear();return;
  }
  station.SelectPhoto(Code+"-"+route.CatalogIndex,StationStop(route),route.Disabled?"剧情地点参考":route.CatalogIndex>=206?"洞内实拍参考":"游戏实拍",()=>{
   using(var file=typeof(Position).Assembly.GetManifestResourceStream("atlas.zip"))
   using(var zip=new System.IO.Compression.ZipArchive(file,System.IO.Compression.ZipArchiveMode.Read)){
    var entry=zip.GetEntry(route.Photo);
    if(entry==null)return null;
    using(var stream=entry.Open())
    using(var b=new Bitmap(stream))return new Bitmap(b);
   }
  });
  station.Arrange(walkthrough,top,room,pad,refTitle,refBody);
 }
}
