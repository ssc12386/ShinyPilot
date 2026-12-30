using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;
// Shared desktop metrics, type, icons, commands and navigation for 4, 5 and 6.
// Only the game-specific actions and content belong in each task page.
#if SIX_DESK
partial class Pilot {
#else
partial class Window {
#endif
 sealed partial class PilotWorkspace {
  const int Ink=0x20252e, Dim=0x657082, Dark=0x24262b, Gold=0xffcf42, Edge=0xe5e5e2,
   Line=0xdddeda, Paper=0xf6f6f5, White=0xffffff, Selected=0xfffaeb, Amber=0xffb900;
  static readonly string[] tasks={"野生刷闪","定点刷闪","孵蛋刷闪","表里 ID"};
  static readonly string[] icons={"Leaf","Crosshair","Egg","IdCard"};
  readonly Dictionary<string,Bitmap> images=new Dictionary<string,Bitmap>();
  readonly Dictionary<string,Font> fonts=new Dictionary<string,Font>();
  readonly List<Spot> spots=new List<Spot>();
  Graphics g;
  float unit=1;
  int w,h,over=-1,key=-1,anchorX,anchorY;
  string prior;
#if !SIX_DESK
  string notice="";
#endif
  bool setting,layout,focusKeys;
  readonly List<string> log=new List<string>();
  class Spot{public Rectangle Area; public Action Run; public string Label;}
  void Remember(string s){
   if(string.IsNullOrWhiteSpace(s)||s=="就绪"||s==prior)return;
   prior=s;log.Add(DateTime.Now.ToString("HH:mm:ss")+"    "+s);
   if(log.Count>300)log.RemoveAt(0);
  }
  protected override void Dispose(bool disposing){
   if(disposing){foreach(var f in fonts.Values)f.Dispose();foreach(var b in images.Values)b.Dispose();}
   base.Dispose(disposing);
  }
  int X(int x){return (int)Math.Round(x*unit);}
  Rectangle R(int x,int y,int width,int height){return Rectangle.FromLTRB(X(x),X(y),X(x+width),X(y+height));}
  static Color C(int c){return Color.FromArgb(255,(c>>16)&255,(c>>8)&255,c&255);}
  Font FontAt(int px,bool bold){
   int actual=Math.Max(10,X(px));string k=actual+(bold?"b":"");
   Font f;if(!fonts.TryGetValue(k,out f))fonts[k]=f=new Font("Microsoft YaHei UI",actual,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
   return f;
  }
  void OperationLine(string text,int x,int y,int width,int height,int color){
#if GEN345
    if(SharedDesk){
      commonStatus=text??"";
      commonColor=color;
      commonLine=R(x,y,width,Math.Min(height,app.busy?34:38));
      return;
    }
#endif
    TextAt(text,x,y,width,height,13,color);
  }
  void TextAt(string s,int x,int y,int width,int height,int size=14,int color=Ink,bool bold=false,int align=0,bool wrap=false){
#if GEN345
   if(SharedDesk){
    if(s=="表格设置"||s=="筛选条件")return;
   }
#endif
   var flags=TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.PreserveGraphicsClipping;
   flags|=wrap?TextFormatFlags.WordBreak:TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine;
   if(align==1)flags|=TextFormatFlags.HorizontalCenter;
   if(align==2)flags|=TextFormatFlags.Right;
   TextRenderer.DrawText(g,s,FontAt(size,bold),R(x,y,width,height),C(color),flags);
  }
  void Box(int x,int y,int width,int height,int color,int radius=0,int border=-1){
#if GEN345
   if(SharedDesk&&x==w-236&&y==229&&width==92&&height==32)return;
#endif
   var r=R(x,y,width,height);
   if(r.Width<1||r.Height<1)return;
   using(var b=new SolidBrush(C(color))){
    if(radius==0){g.FillRectangle(b,r);return;}
    float d=Math.Max(2,2*X(radius)-1),l=r.Left+.5f,t=r.Top+.5f,rt=r.Right-.5f,bt=r.Bottom-.5f;
    using(var path=new GraphicsPath()){
     path.AddArc(l,t,d,d,180,90);path.AddArc(rt-d,t,d,d,270,90);
     path.AddArc(rt-d,bt-d,d,d,0,90);path.AddArc(l,bt-d,d,d,90,90);path.CloseFigure();
     g.FillPath(b,path);if(border>=0)using(var pen=new Pen(C(border),1.12f))g.DrawPath(pen,path);
    }
   }
  }
  Bitmap ImageFor(string name){
   Bitmap b;if(images.TryGetValue(name,out b))return b;
#if SIX_DESK
   using(var stream=typeof(Pilot).Assembly.GetManifestResourceStream("suite."+name+".png"))
#else
   using(var stream=typeof(Window).Assembly.GetManifestResourceStream("workspace."+name+".png"))
#endif
   using(var raw=Image.FromStream(stream))return images[name]=new Bitmap(raw);
  }
  void Art(string name,int x,int y,int width=18,int height=18,bool pixel=false){
#if GEN345
   if(SharedDesk&&name=="SlidersHorizontalmuted"&&x==282&&y==412)return;
#endif
   var b=ImageFor(name);var rect=R(x,y,width,height);
   if(rect.Size==b.Size){g.DrawImageUnscaled(b,rect.Location);return;}
   g.InterpolationMode=pixel?InterpolationMode.NearestNeighbor:InterpolationMode.HighQualityBicubic;
   g.PixelOffsetMode=PixelOffsetMode.Half;g.DrawImage(b,rect,0,0,b.Width,b.Height,GraphicsUnit.Pixel);g.PixelOffsetMode=PixelOffsetMode.Default;
  }
  void TickMark(int x,int y,int color){
   using(var pen=new Pen(C(color),Math.Max(1.3f,unit*1.8f))){pen.LineJoin=LineJoin.Round;
    g.DrawLines(pen,new[]{new Point(X(x+4),X(y+8)),new Point(X(x+7),X(y+11)),new Point(X(x+12),X(y+5))});}
  }
  bool Hit(string name,int x,int y,int width,int height,Action run,bool active=true){
#if GEN345
   if(CollectHit(name,x,y,width,height,run,active))return false;
#endif
   if(!active||!EnabledNow&&!WhenBusy(name))return false;
   spots.Add(new Spot{Label=name,Area=R(x,y,width,height),Run=run});
   return over==spots.Count-1;
  }
  static bool WhenBusy(string name){return name=="停止"||name=="游戏窗口"||name=="用已测种类";}
  void ActionBox(string label,int x,int y,int width,int height,int color,Action action,bool enabled=true){
#if SIX_DESK
   enabled=enabled&&(EnabledNow||WhenBusy(label));
#endif
#if GEN345
   if(SharedDesk){SharedCommand("button",label,R(x,y,width,height),color,action,enabled,"button");return;}
#endif
   bool hot=Hit(label,x,y,width,height,action,enabled);
   bool reverse=color==Dark||color==0xb93838;
   int shade=!enabled?0xeff0f1:!hot?color:color==Gold?0xffc026:color==Dark?0x3b404a:color==White?Selected:0xa53131;
   Box(x,y,width,height,shade,6,enabled&&color==White?(hot?Amber:Line):-1);
   TextAt(label,x+3,y,width-6,height,14,!enabled?0x9098a5:reverse?White:Ink,color!=White,1);
  }
  void Choice(string label,string value,int y,Action run,bool active=true){
   TextAt(label,53,y,117,37);
   bool hot=Hit(label,176,y,193,37,run,active);
   Box(176,y,193,37,active?White:Paper,5,hot?Amber:Line);
   TextAt(value,187,y,157,37,14,active?Ink:Dim);
   if(active)Art("ChevronDownmuted",341,y+10,16,16);
  }
  void DrawCheck(string label,int x,int y,int width,int height,bool on,bool enabled,bool hover){
#if GEN345
   if(SharedDesk&&label=="仅闪光")return;
#endif
   int py=y+(height-16)/2;
   Box(x,py,16,16,on?Dark:White,2,hover?Amber:on?Dark:0xc3c6ca);
   if(on)TickMark(x,py,White);
   TextAt(label,x+25,y,width-25,height,14,enabled?Ink:Dim);
  }

  // Logical positions are also used for the native edit controls and hit testing.
  const int IdTop=246,IdBottom=303,IdAdvice=395,IdRange=468;
  void IdLabels(){
   TextAt("表 ID (TID)",53,IdTop,100,40);
   TextAt("里 ID (SID)",53,IdBottom,100,40);
  }
  void EntryFrame(int i){
   var t=edits[i];int y=EntryY(i);
#if GEN345
   if(SharedDesk){Box(221,y,148,40,t.Enabled?White:Paper,6,commonFocus==i?Amber:Line);return;}
#endif
   Box(221,y,148,40,t.Enabled?White:Paper,6,t.Focused?Amber:Line);
   Hit(t.AccessibleName,221,y,148,40,()=>{t.Focus();t.SelectAll();},t.Enabled);
  }
  int FindSpot(Point p){return spots.FindIndex(a=>a.Area.Contains(p));}
  protected override void OnMouseMove(MouseEventArgs e){
   base.OnMouseMove(e);int hover=FindSpot(e.Location);
   if(over!=hover){over=hover;Cursor=hover<0?Cursors.Default:Cursors.Hand;Invalidate();}
  }
  protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);over=-1;Invalidate();}
  protected override void OnMouseClick(MouseEventArgs e){
   base.OnMouseClick(e);if(e.Button!=MouseButtons.Left)return;
   int i=FindSpot(e.Location);focusKeys=false;Focus();if(i>=0)ActivateSpot(i);
  }
  void ActivateSpot(int i){
   if(i<0||i>=spots.Count)return;
   var s=spots[i];anchorX=s.Area.Left;anchorY=s.Area.Bottom;
   if(!EnabledNow){if(WhenBusy(s.Label))s.Run();return;}
   SafeRun(s.Run);
  }
  void Header(bool live){
#if GEN345
   if(SharedDesk)return;
#endif
   Box(0,0,w,65,Dark);Art("brand",30,14,36,36);TextAt("Shiny Pilot",75,0,150,65,22,White,true);
   int space=Math.Min(134,(w-(live?620:430))/4);
   for(int i=0;i<4;i++){
    int n=i,x=232+i*space;bool on=i==Page;
    bool hover=Hit(tasks[i],x-10,0,Math.Min(space,121),65,()=>ChooseTask(n));
    if(hover)Box(x-8,8,Math.Min(110,space-5),49,0x30333a,6);
    if(on)Box(x,62,100,3,Gold);
    Art(icons[i]+(on?"on":"dark"),x+6,24);
    TextAt(tasks[i],x+34,0,73,65,15,on?Gold:0xe5e7eb,on);
   }
#if !SIX_DESK
   if(live){
    bool clock=Hit("调节时间",w-364,5,88,55,app.AdjustClock);
    TextAt("调节时间",w-364,0,88,65,14,clock?Gold:0xe5e7eb,false,1);
    string caption="键位对照";Action next=KeysGuide;
    bool keys=Hit(caption,w-270,5,88,55,next);
    TextAt(caption,w-270,0,88,65,14,keys||caption=="返回列表"?Gold:0xe5e7eb,false,1);
   }
#endif
   bool saves=Hit("存档管理",w-175,5,105,55,SaveMenu);
   Art("FolderOpendark",w-164,24);TextAt("存档管理",w-138,0,68,65,14,saves?Gold:0xf1f2f4);
   if(Hit("设置",w-69,9,44,47,SettingsMenu))Box(w-68,12,40,41,0x383b40,7);
   Art("Settings2dark",w-58,24);
  }
  // Use opaque area for optical size, then center the visible bounds in the card.
  sealed class VersionSprite {
      static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Bitmap,VersionSprite> cache=
          new System.Runtime.CompilerServices.ConditionalWeakTable<Bitmap,VersionSprite>();
      readonly Rectangle crop;
      readonly double factor;
      VersionSprite(Bitmap b){
          if(b.Width==b.Height){
              crop=new Rectangle(0,0,b.Width,b.Height);
              factor=36.0/b.Width;return;
          }
          int l=b.Width,t=b.Height,r=0,d=0,area=0;
          for(int y=0;y<b.Height;y++)for(int x=0;x<b.Width;x++){
              if(b.GetPixel(x,y).A<80)continue;
              l=Math.Min(l,x);t=Math.Min(t,y);r=Math.Max(r,x+1);d=Math.Max(d,y+1);area++;
          }
          if(area==0)return;
          crop=Rectangle.FromLTRB(l,t,r,d);
          factor=Math.Min(Math.Sqrt(760.0/area),Math.Min(46.0/crop.Width,40.0/crop.Height));
      }
      static readonly string face=PickFace();
      static string PickFace(){
          using(var f=new Font("Noto Sans SC",16f,GraphicsUnit.Pixel))
              return f.Name=="Noto Sans SC"?"Noto Sans SC":"Microsoft YaHei";
      }
      public static void Caption(Graphics g,string title,Rectangle label,bool on,Color color){
          int px=Math.Max(10,Math.Min(16,(int)Math.Round(label.Height*.65)));
          var saved=g.Save();
          try{
              g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
              using(var f=new Font(face,px,on?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
              using(var ink=new SolidBrush(color))
              using(var align=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap})
                  g.DrawString(title,f,ink,label,align);
          }finally{g.Restore(saved);}
      }
      public static void Draw(Graphics g,Bitmap b,Rectangle slot){
          var item=cache.GetValue(b,key=>new VersionSprite(key));
          if(item.factor==0||slot.Height<=0)return;
          double s=item.factor*slot.Height/40.0;
          int w=Math.Max(1,(int)Math.Round(item.crop.Width*s)),h=Math.Max(1,(int)Math.Round(item.crop.Height*s));
          var dest=new Rectangle(slot.X+(slot.Width-w)/2,slot.Y+(slot.Height-h)/2,w,h);
          var saved=g.Save();
          try{
              g.InterpolationMode=InterpolationMode.NearestNeighbor;
              g.PixelOffsetMode=PixelOffsetMode.Half;
              g.DrawImage(b,dest,item.crop,GraphicsUnit.Pixel);
          }finally{g.Restore(saved);}
      }
  }
  Bitmap VersionImage(int speciesId){
   string key="cart"+speciesId;
   Bitmap result;
   if(images.TryGetValue(key,out result))return result;
   var host=System.Reflection.Assembly.GetEntryAssembly();
   if(host!=null)using(var stream=host.GetManifestResourceStream("ui."+key+".png")){
    if(stream!=null)using(var raw=Image.FromStream(stream))return images[key]=new Bitmap(raw);
   }
   return ImageFor("p"+speciesId);
  }
  void Versions(){
   Box(0,65,w,85,White);Box(0,149,w,1,Edge);
#if GEN345
   if(!SharedDesk){
   bool overGen=Hit("切换世代",27,87,138,40,GenerationMenu);
   Box(27,87,138,40,overGen?0xfffaeb:White,7,overGen?Amber:Line);
   TextAt(GenerationName(Gen),42,87,84,40,15,Ink,true);
   Art("ChevronDownmuted",134,99,16,16);
   }
   Box(181,93,1,28,Edge);
#if SIX_DESK
   int start=196;
#else
   int start=196,stride=Math.Min(131,(w-349)/titles.Length);
#endif
#elif GEN34
   Box(27,89,164,36,0xf1f1ef,7);
   bool swap=Hit("第三世代",29,91,80,32,()=>app.SwitchToThird(null));
   if(swap)Box(29,91,80,32,Paper,6);
   TextAt("第三世代",29,91,80,32,14,swap?Ink:Dim,false,1);
   Box(109,91,80,32,White,6,Edge);
   TextAt("第四世代",109,91,80,32,14,Ink,true,1);
   Box(207,93,1,28,Edge);
   int start=222,stride=Math.Min(131,(w-375)/titles.Length);
#else
   bool hover=Hit("切换世代",28,81,106,52,GenerationMenu);
   if(hover)Box(28,81,106,52,Paper,7);
   TextAt(Gen==4?"第四世代":"第五世代",40,65,68,84,15,Ink,true);
   Art("ChevronDownmuted",107,98,16,16);Box(145,94,1,26,Edge);
   int start=168,stride=Math.Min(131,(w-342)/titles.Length);
#endif
   for(int i=0;i<titles.Length;i++){
#if SIX_DESK
    int n=i,x=start,cell=121;
    start+=cell+10;
#else
    int n=i,x=start+i*stride,cell=121;
#endif
    bool on=i==GameIndex&&!Pair,can=Permitted(i)&&(!Live||on);
    bool hot=Hit(titles[i],x,71,cell,72,()=>ChooseVersion(n,Jp,true),can&&!Live);
    if(on||hot||(Pair&&can))Box(x,71,cell,72,on?0xfff4d3:hot?Paper:Selected,7,on||Pair?Amber:Edge);
    VersionSprite.Draw(g,VersionImage(species[i]),R(x,74,cell,40));
    VersionSprite.Caption(g,titles[i],R(x+2,114,cell-4,25),on,C(can?Ink:0xaaaeb5));
   }
#if SIX_DESK
   if(ShowOtherLocale())return;
#endif
   Box(w-145,90,114,34,0xf0f0ef,9);
   for(int i=0;i<2;i++){
    bool jp=i==0,on=jp==Jp;int x=w-142+54*i;
    string region=jp?"日版":"美版";
    bool hot=Hit(region,x,92,54,30,()=>ChooseVersion(GameIndex,jp,false),!Live);
    if(on||hot)Box(x,93,54,28,on?White:Paper,6);
    TextAt(region,x,92,54,30,14,on?Ink:Dim,on,1);
   }
  }
  ContextMenuStrip Menu(){
   var m=new ContextMenuStrip{Font=FontAt(14,false),ShowImageMargin=false,ShowCheckMargin=true,BackColor=Color.White,ForeColor=C(Ink)};
   m.Closed+=(s,e)=>{if(!IsDisposed&&IsHandleCreated)BeginInvoke((Action)(()=>m.Dispose()));else m.Dispose();};
   return m;
  }
  void Pop(ContextMenuStrip m){
   m.Show(this,new Point(Math.Max(0,Math.Min(anchorX,Width-m.PreferredSize.Width-8)),anchorY));
  }
  ToolStripMenuItem Add(ToolStripItemCollection list,string name,Action action=null,bool check=false,bool enabled=true){
   var item=new ToolStripMenuItem(name.Replace("&","&&")){Checked=check,Enabled=enabled,Padding=new Padding(5,5,9,5)};
   if(action!=null)item.Click+=(s,e)=>SafeRun(action);
   list.Add(item);return item;
  }
#if GEN345
  static string GenerationName(int n){return n==3?"第三世代":n==4?"第四世代":n==5?"第五世代":"第六世代";}
  void GenerationMenu(){
   var menu=Menu();
   menu.MinimumSize=new Size(138,0);
   for(int n=3;n<=(Gen34Save.Six?6:5);n++){
    int next=n;
    Add(menu.Items,GenerationName(n),()=>app.RequestGeneration(next,null),n==Gen);
   }
   Pop(menu);
  }
#endif
 }
}
