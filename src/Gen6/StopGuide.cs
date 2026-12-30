using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// A reference image belongs only to this control, never to the emulator or detector.
sealed class StopPicture : Control {
 Bitmap picture;
 StationScene scene;
 string file;
 public string Key {get;private set;}
 public StopPicture(){
   DoubleBuffered=true;ResizeRedraw=true;BackColor=Color.White;
   AccessibleRole=AccessibleRole.Graphic;
 }
 public void SetRoute(Route route,int gender=0,int appearance=0,int language=2,bool showField=false){
   scene=StationScene.For(route,gender,appearance,language);
   if(showField&&scene!=null)scene=scene.BeforeMenu(route)??scene;
   string key=scene==null?null:route.Live&&route.Task==1?Hunt.ImageKey(route.Number):scene.File;
   AccessibleName=scene==null?"":route.Title+" · "+scene.VisibleHeading(route)+"，"+scene.ApproachText(route)+scene.Note+"  "+scene.Credit;
   if(key==Key&&file==(scene==null?null:scene.File))return;
   file=scene==null?null:scene.File;
   Bitmap next=null;
   if(scene!=null){
     using(var s=DB.Open(scene.File))using(var raw=new Bitmap(s))next=new Bitmap(raw);
   }
   if(picture!=null)picture.Dispose();
   picture=next;Key=key;
   Invalidate();
 }
 protected override void OnPaint(PaintEventArgs e){
   if(picture==null||Width<1||Height<1)return;
   var g=e.Graphics;
   bool local=scene.DualScreen;
   using(var note=Skin.Font(11))using(var credit=Skin.Font(9)){
     const TextFormatFlags flags=TextFormatFlags.NoPrefix|TextFormatFlags.HorizontalCenter|TextFormatFlags.WordBreak;
     int textHeight=local||Height<168?0:TextRenderer.MeasureText(g,scene.Note,note,new Size(Width-8,100),flags).Height+5;
     int caption=textHeight==0?0:textHeight+30;
     double scale=Math.Min(local?800.0/picture.Width:2,Math.Min((double)Width/picture.Width,(double)(Height-caption)/picture.Height));
     int w=Math.Max(1,(int)Math.Round(picture.Width*scale)),h=Math.Max(1,(int)Math.Round(picture.Height*scale));
     int y=Math.Max(0,(Height-h-caption)/2);
     g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.Half;
     using(var wrap=new System.Drawing.Imaging.ImageAttributes()){
        wrap.SetWrapMode(WrapMode.TileFlipXY);
        g.DrawImage(picture,new Rectangle((Width-w)/2,y,w,h),0,0,picture.Width,picture.Height,GraphicsUnit.Pixel,wrap);
     }
     if(caption>0){
       TextRenderer.DrawText(g,scene.Note,note,new Rectangle(4,y+h+7,Width-8,textHeight),Skin.Navy,flags);
       TextRenderer.DrawText(g,"游戏截图  ·  "+scene.Credit,credit,new Rectangle(0,y+h+textHeight+8,Width,21),Skin.Muted,flags);
     }
   }
 }
 protected override void Dispose(bool disposing){
   if(disposing&&picture!=null){picture.Dispose();picture=null;}
   base.Dispose(disposing);
 }
}

partial class Pilot {
 int GuideLanguage{get{
#if SIX_DESK
    if(save==null)return ChosenLanguage;
#endif
    return selected!=null&&selected.Task!=3?(save==null?2:save.Player.Language):ChosenLanguage;
 }}
 Route GuideRoute{get{
    if(selected!=null&&selected.Task==0&&CheckedAreas.Length>0){
       return GuideForField();
    }
    return selected;
 }}
 Card stopCard;
 StopPicture stopPicture;
 PositionGuide positionGuide;
 Label stopTitle,stopZoom;
 void BuildStopGuide(){
   stopCard=Frame(this);stopCard.Name="stopPreview";stopCard.Visible=false;
   stopTitle=LabelOn(stopCard,11,true);stopTitle.ForeColor=Skin.Navy;
   stopZoom=LabelOn(stopCard,10,true);stopZoom.ForeColor=Skin.Blue;stopZoom.Text="查看大图";
   stopZoom.TextAlign=ContentAlignment.MiddleRight;
   stopPicture=new StopPicture();stopCard.Controls.Add(stopPicture);
   positionGuide=new PositionGuide();stopCard.Controls.Add(positionGuide);
   foreach(Control c in new Control[]{stopZoom,stopPicture,positionGuide}){
     c.Cursor=Cursors.Hand;
     c.Click+=(s,e)=>{if(stopCard.Visible)ShowGuide(this,GuideRoute,false,trainerGender.SelectedIndex,appearance,GuideLanguage);};
   }
 }
 void SyncStopGuide(){
   if(Visit&&!guide.Enabled){
      stopPicture.SetRoute(null);positionGuide.SetRoute(null);stopCard.Visible=false;
      return;
   }
   var route=GuideRoute;
   stopPicture.SetRoute(route,trainerGender.SelectedIndex,appearance,GuideLanguage);
   var scene=StationScene.For(route,trainerGender.SelectedIndex,appearance,GuideLanguage);
   bool diagram=selected.Task!=1&&scene==null;
   positionGuide.SetRoute(diagram?selected:null,DirectTid);
   int gap=compact?5:10,y=walkthrough.Bottom+gap;
   int room=footLine.Top-gap-y;
   if(!walkthrough.Visible||!diagram&&scene==null||room<136||page==3&&!CanBeginId&&(v>=2||save!=null||verifiedID.HasValue)){stopCard.Visible=false;return;}
   bool name=selected.Task==3;
   int w=walkthrough.Width,h=diagram?Math.Min(room,229):room;
   stopCard.SetBounds(walkthrough.Left,y,w,h);
   stopTitle.Text=name&&diagram?"刷取流程":diagram?"站位示意   ·   "+selected.DisplayKind:scene.VisibleHeading(route)+"   ·   "+(page==0?selected.DisplayKind:selected.Title)+(selected.Locked?"   ·   锁闪":"");
   stopTitle.ForeColor=selected.Locked?Color.Firebrick:Skin.Navy;
   tips.SetToolTip(stopPicture,stopPicture.AccessibleName);
   stopZoom.Text=diagram?"查看说明":"查看大图";
   stopTitle.SetBounds(17,4,w-131,34);stopZoom.SetBounds(w-108,4,90,34);
   stopPicture.Visible=!diagram;positionGuide.Visible=diagram;
   (diagram?(Control)positionGuide:stopPicture).SetBounds(16,40,w-32,h-54);
   stopCard.Visible=true;
 }
}
