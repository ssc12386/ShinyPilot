using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// Draw the existing keyboard/mouse controls without replacing their handlers.
static class SuiteArt {
 internal static readonly Color Dark=Skin.C(0x24262b),Gold=Skin.C(0xffcf42),Ivory=Skin.C(0xfff4d3),Edge=Skin.C(0xe5e5e2);
 static readonly Dictionary<string,Bitmap> pictures=new Dictionary<string,Bitmap>();
 internal static Bitmap Icon(string key){
  Bitmap result;
  if(!pictures.TryGetValue(key,out result)){
   using(var stream=DB.Open("suite."+key+".png"))
   using(var image=Image.FromStream(stream))pictures[key]=result=new Bitmap(image);
  }
  return result;
 }
 static void ImageAt(Graphics g,string id,int x,int y,int w,int h,bool sprite=false){
  var state=g.Save();
  g.InterpolationMode=sprite?InterpolationMode.NearestNeighbor:InterpolationMode.HighQualityBicubic;
  g.PixelOffsetMode=PixelOffsetMode.Half;
  g.DrawImage(Icon(id),new Rectangle(x,y,w,h));
  g.Restore(state);
 }
 static void Label(Graphics g,Control b,Color fg,int x,int w){
  TextRenderer.DrawText(g,b.Text,b.Font,new Rectangle(x,0,w,b.Height),fg,
   TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.HorizontalCenter|
   TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
 }
 static void Fill(Graphics g,Color color,Rectangle r){
  using(var b=new SolidBrush(color))g.FillRectangle(b,r);
 }
 internal sealed class ImageKey {
  internal string Id;
  internal bool On;
  internal ImageKey(string id){Id=id;}
 }
 internal static bool Draw(ActionButton b,Graphics g,bool hover,bool down){
#if SIX_DESK
  if(b.Primary&&b.BackColor==Skin.Blue){
    var bg=!b.Enabled?Skin.Sub:down?Skin.C(0xffb900):hover?Skin.C(0xffc026):Gold;
    Fill(g,bg,b.ClientRectangle);
    Label(g,b,b.Enabled?Skin.Ink:Skin.Muted,1,b.Width-2);
    if(b.Focused&&b.KeyboardFocus)ControlPaint.DrawFocusRectangle(g,new Rectangle(2,2,b.Width-4,b.Height-4),Skin.Ink,bg);
    return true;
  }
#endif
  if(!b.Name.StartsWith("suite.",StringComparison.Ordinal))return false;
  var slot=b.Tag as ImageKey;
  bool on=slot!=null&&slot.On;
  int w=b.Width,h=b.Height;
  if(w<=0||h<=0)return true;
  g.Clear(b.Parent.BackColor);
  bool hot=b.Enabled&&hover;
  Color active=on?Gold:hot?Color.White:Skin.C(0xe8ebf0);
  var r=b.ClientRectangle;
  switch(b.Name){
   case "suite.gen":
    Skin.Surface(g,r,hot?Skin.C(0xfffaeb):Color.White,hot?Skin.C(0xefb321):Skin.C(0xd1d6dc),7);
    Label(g,b,Skin.Ink,1,w-29);
    ImageAt(g,"ChevronDownmuted",w-28,(h-16)/2,16,16);
    break;
   case "suite.game":
    if(on||hot)Skin.Surface(g,r,on?Ivory:Skin.C(0xf6f7fa),on?Skin.C(0xefb321):Edge,7);
    int ph=Math.Min(40,h-4),pw=ph*40/30;
    if(w<=54)ImageAt(g,slot.Id,(w-pw)/2,(h-ph)/2,pw,ph,true);
    else{
     int total=pw+Skin.Measure(b.Text,b.Font)+4;
     int x=Math.Max(1,(w-total)/2);
     ImageAt(g,slot.Id,x,(h-ph)/2,pw,ph,true);
     Label(g,b,Skin.Ink,x+pw+2,w-x-pw-8);
    }
    break;
   case "suite.tab":
    if(hot)Fill(g,Skin.C(0x30343a),r);
    bool icon=w>=100&&h>=40;
    int width=Skin.Measure(b.Text,b.Font)+(icon?25:0);
    if(icon)ImageAt(g,slot.Id+(on?"on":"dark"),(w-width)/2,(h-18)/2,18,18);
    Label(g,b,active,icon?23:0,w-(icon?23:0));
    if(on)Fill(g,Gold,new Rectangle(5,h-3,w-10,3));
    break;
   case "suite.util":
    if(hot)Skin.Surface(g,new Rectangle(1,4,w-2,h-8),Skin.C(0x393c43),Dark,6);
    if(slot!=null){
     if(b.Text.Length==0)ImageAt(g,slot.Id,(w-20)/2,(h-20)/2,20,20);
     else{
      ImageAt(g,slot.Id,8,(h-18)/2,18,18);
      Label(g,b,hot?Gold:active,23,w-23);
     }
    }else Label(g,b,hot?Gold:active,0,w);
    break;
   case "suite.key":
    var keyColor=down?Gold:hot?Skin.C(0x4a607b):Skin.C(0x34445a);
    var lineColor=down?Gold:Skin.C(0x536782);
    if(b.Text=="X"||b.Text=="Y"||b.Text=="A"||b.Text=="B"){
     g.SmoothingMode=SmoothingMode.AntiAlias;
     using(var brush=new SolidBrush(keyColor))g.FillEllipse(brush,1,1,w-3,h-3);
     using(var pen=new Pen(lineColor))g.DrawEllipse(pen,1,1,w-3,h-3);
    }else Skin.Surface(g,r,keyColor,lineColor,b.Text.Length>2?12:5);
    Label(g,b,down?Dark:b.Enabled?Color.White:Skin.C(0xb5c5d4),0,w);
    break;
   case "suite.gold":
   case "suite.dark":
   case "suite.white":
    bool gold=b.Name=="suite.gold",white=b.Name=="suite.white";
    var bg=!b.Enabled?Skin.C(0xe7eaf0):gold?(hot?Skin.C(0xffbf22):Gold):white?(hot?Skin.Head:Color.White):hot?Skin.C(0x383e48):Dark;
    var fg=!b.Enabled?Skin.Muted:gold||white?Skin.Ink:Color.White;
    Skin.Surface(g,r,bg,white?Edge:bg,6);
    Label(g,b,fg,0,w);
    break;
   default:return false;
  }
  if(b.Focused&&b.KeyboardFocus)ControlPaint.DrawFocusRectangle(g,new Rectangle(3,3,w-6,h-6),b.ForeColor,b.BackColor);
  return true;
 }
}
