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
    Skin.Blue,flags);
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
 StaticEncounter StationEntry(StaticEncounter regular){
  if(regular!=null)return regular;
  int i=special.SelectedIndex;
  if(i<1)return null;
  var g=p.Game;
  var entries=StaticEncounter.GuideFor(g);
  if(i==1)return entries.FirstOrDefault(t=>t.Mode==Kind.Delivery);
  var ids=ReleaseList.For(g);
  int index=i==2?0:i-3;
  if(index>=ids.Length)return null;
  return entries.FirstOrDefault(t=>t.Mode==Kind.Roamer&&t.Species==ids[index]);
 }
 string StationStop(StaticEncounter t){
  if(t.Mode==Kind.Delivery)return "地图画面 · 面朝配送员，先别对话";
  if(t.Mode==Kind.Roamer){
   if(t.Map==217)return "地图画面 · 停在放出剧情触发前";
   if(t.Map==362)return "屋内画面 · 朝下，先别出门";
   return "地图画面 · 放出前，先别按 A";
  }
  if(t.Mode==Kind.Starter){
   if(p.Game.DP)return "公文包画面 · 停在三枚精灵球和白色对话框这页";
   return p.Game.Johto?"地图画面 · 面朝装置，先别按 A":"地图画面 · 先别打开公文包";
  }
  if(t.Map==522&&p.Game.Jp)return "法阵正下方一格朝上保存，重读后点读取";if(t.Map==522)return "法阵确认框 · 等选项出现，先别确认";
  if(t.Map==521)return "门外画面 · 朝上，先别进门";
  if(t.Map==220&&p.Game.DP)return "叫声对话框 · 停在这一页，先别按 A";
  if(t.Map==247||t.WalkUp)return "地图画面 · 朝上，先别向前走";
  if(!p.Game.Jp&&t.Map==158)return "赠蛋对话 · 停在这句话，先别按 A";
  if(!p.Game.Jp&&(t.Map==402||t.Group=="prize"))
   return t.Group=="prize"?"兑换确认框 · 选好奖品，先别确认":"领取确认框 · 先别按 A";
  if(t.Mode==Kind.Gift)return "地图画面 · 领取前，先别按 A";
  return "地图画面 · 面朝目标，先别按 A";
 }
 void ShowStation(StaticEncounter regular,int top,int room,int pad){
  if(page!=1||busy||(!p.Live&&NeedsVersion)||p.Live&&(completedHint!=null||p.NewTrainer)){
   station.Clear();return;
  }
  var t=StationEntry(regular);
  if(t==null){station.Clear();return;}
  var shot=new GameShot(p.Game,t,t.Mode,t.Name(false));
  bool generic=special.SelectedIndex==2;
  string stop=generic?t.Place(false)+" · 放出前，请选具体目标":StationStop(t);
  string label=p.Game.Jp&&t.Map==522?"法阵位置实拍":"游戏实拍";
  station.SelectPhoto((generic?"auto:":"")+shot.Key,stop,label,shot.Load);
  station.Arrange(walkthrough,top,room,pad,refTitle,refBody);
 }
}
