using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

// A photo belongs to a ROM code and an encounter, including the location
// when the same species appears at multiple sites. No cross-ROM fallback.
sealed class GameShot {
 public readonly Game4 Game;
 public readonly Kind Mode;
 public readonly StaticEncounter Entry;
 public readonly string Caption,Key;
 public GameShot(Game4 game,StaticEncounter e,Kind mode,string caption){
  Game=game;Entry=e;Mode=mode;Caption=caption;
  Key=game.Code+"_"+(e==null?mode.ToString():mode+"_"+e.Map+"_"+e.Species)+".png";
 }
 public string DirectoryName {get{return Path.Combine(Pilot.Root,"站位图",Game.Code);}}
 public string FileName {get{return Path.Combine(DirectoryName,Key);}}
 static Bitmap Read(Stream s){
  if(s==null)return null;
  using(var b=new Bitmap(s)){
   if(b.Width!=256||b.Height!=192||b.RawFormat.Guid!=ImageFormat.Png.Guid)return null;
   return new Bitmap(b);
  }
 }
 public Bitmap Load(){
  try{
   if(File.Exists(FileName)&&new FileInfo(FileName).Length<1048576)
    using(var s=File.OpenRead(FileName)){var pic=Read(s);if(pic!=null)return pic;}
  }catch(IOException){}catch(ArgumentException){}catch(UnauthorizedAccessException){}
   catch(OutOfMemoryException){} // GDI+ also reports invalid image data this way.
  using(var s=typeof(GameShot).Assembly.GetManifestResourceStream(Key))return Read(s);
 }
 public void Store(Bitmap b){
  Pilot.Require(b.Width==256&&b.Height==192,"只保存游戏上屏原图。");
  Directory.CreateDirectory(DirectoryName);
  string tmp=FileName+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   b.Save(tmp,ImageFormat.Png);
   if(File.Exists(FileName))File.Replace(tmp,FileName,null);
   else File.Move(tmp,FileName);
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 public Bitmap Take(Pilot session){
  Pilot.Require(session.Game==Game&&session.Live&&!session.Held,"请先打开对应的游戏并恢复手动操作。");
  Pilot.Require(session.NewTrainer==(Mode==Kind.Id),"请切换到该指南对应的游戏模式。");
  if(Mode==Kind.Id)session.Call("SCREEN");
  else {
   bool park=Entry!=null&&Entry.Group=="park";
   string[] info=session.Call(park?"PARK_SCREEN":"GUIDE_SCREEN").Split(' ');
   int map=int.Parse(info[0]);
   if(park)Pilot.Require(info.Length==3&&info[1]=="PARK"&&int.Parse(info[2])==Entry.Species-1,"请站到所选的狩猎地带区域再截图。");
   if(Entry!=null)Entry.RequireMap(map);
   if(Mode==Kind.Generate||Mode==Kind.Egg)
    Pilot.Require(map==(Game.Johto?38:433),"请先到培育屋外，当前地图不符。");
  }
  return Evidence.ReadScreen(session.PathIn("screen.gd"),true);
 }
}

partial class Window {
 PictureBox Picture(Control parent,Rectangle bounds){
  var pic=new PictureBox{Name="position",SizeMode=PictureBoxSizeMode.Zoom,BackColor=Skin.Navy,Bounds=bounds};
  parent.Controls.Add(pic);
  pic.Disposed+=(s,e)=>{if(pic.Image!=null)pic.Image.Dispose();};
  pic.Click+=(s,e)=>ViewShot(pic);
  pic.Paint+=(s,e)=>{
   if(pic.Image!=null||pic.Tag==null)return;
   TextRenderer.DrawText(e.Graphics,T("此版本暂无该位置的游戏截图\n打开游戏到达该位置后，可截取上屏。","No game capture here yet.\nOpen the game and capture the top screen."),Font,pic.ClientRectangle,Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.WordBreak);
  };
  return pic;
 }
 void ShowPicture(PictureBox pic,Button open,Button capture,StaticEncounter entry,Kind kind,string name){
  var shot=new GameShot(p.Game,entry,kind,p.Game.Label(en)+" · "+name);
  pic.Tag=shot;pic.AccessibleName=shot.Caption;
  var old=pic.Image;pic.Image=shot.Load();if(old!=null)old.Dispose();
  open.Enabled=pic.Image!=null;pic.Cursor=open.Enabled?Cursors.Hand:Cursors.Default;
  capture.Enabled=!busy&&p.Live&&!p.Held&&p.NewTrainer==(kind==Kind.Id);
  capture.Visible=true;pic.Invalidate();
 }
 void ViewShot(PictureBox pic){
  if(pic.Image!=null)ShowOriginal(pic,pic.Image,false);
 }
 bool ShowOriginal(PictureBox pic,Image img,bool confirm){
  var shot=(GameShot)pic.Tag;
  var area=Screen.FromControl(pic).WorkingArea;
  int scale=Math.Max(1,Math.Min(3,Math.Min((area.Width-32)/256,(area.Height-132)/192)));
  int w=256*scale,h=192*scale;
  using(var d=Popup(shot.Caption+" · "+T("游戏截图","Game capture"),w,h+63)){
   var panel=Box(d,Skin.Navy);panel.SetBounds(0,0,w,h);
   panel.Paint+=(s,e)=>{
    e.Graphics.InterpolationMode=InterpolationMode.NearestNeighbor;
    e.Graphics.PixelOffsetMode=PixelOffsetMode.Half;
    e.Graphics.DrawImage(img,panel.ClientRectangle,0,0,256,192,GraphicsUnit.Pixel);
   };
   var close=Btn(d,"",d.Close,!confirm);close.Text=confirm?T("取消","Cancel"):T("关闭","Close");
   close.SetBounds(w-(confirm?213:109),h+11,95,40);d.CancelButton=close;
   if(confirm){
    var savePhoto=Btn(d,"",()=>{d.DialogResult=DialogResult.OK;},true);
    savePhoto.Text=T("保存截图","Save");savePhoto.SetBounds(w-111,h+11,99,40);
   }
   if(w>=512)Caption(d,confirm?T("确认站位正确后保存到当前条目。","Check the position before saving."):T("游戏上屏原图  ·  256 × 192","Top screen  ·  256 × 192"),13,h+10,w-(confirm?230:131),43);
   return d.ShowDialog(pic.FindForm())==DialogResult.OK;
  }
 }
 void CaptureShot(PictureBox pic,Button open){
  var shot=pic.Tag as GameShot;if(shot==null||busy)return;
  try{
   using(var img=shot.Take(p)){
    if(!ShowOriginal(pic,img,true))return;
    shot.Store(img);
    var old=pic.Image;pic.Image=new Bitmap(img);if(old!=null)old.Dispose();
    open.Enabled=true;pic.Cursor=Cursors.Hand;
    Note("已保存游戏截图  "+shot.FileName);
   }
  }catch(Exception ex){MessageBox.Show(pic.FindForm(),ex.Message,shot.Caption,MessageBoxButtons.OK,MessageBoxIcon.Information);}
 }
}
