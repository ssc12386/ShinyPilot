using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

internal sealed partial class ResidentHost {
 sealed class DeskHeader:Control {
    static readonly string[] captions={"野生刷闪","定点刷闪","孵蛋刷闪","表里 ID","存档管理","设置","闪光记录"};
    static readonly string[] icons={"Leaf","Crosshair","Egg","IdCard"};
    static readonly string[] commands={"tab0","tab1","tab2","tab3","saves","settings","shinyRecords"};
    readonly Dictionary<string,Bitmap> art=new Dictionary<string,Bitmap>();
    readonly Dictionary<int,Font> faces=new Dictionary<int,Font>();
    readonly Rectangle[] slots=new Rectangle[7];
    readonly DeskButton addTask=new DeskButton{Name="addTask",TabIndex=0};
    internal Action<string> Command;
    float unit=1;
    bool blocked;
    int task=-1,hot=-1,target;
    public DeskHeader(){
       Name="workbenchHeader";AccessibleName="切换任务";AccessibleRole=AccessibleRole.PageTabList;
       SetStyle(ControlStyles.Selectable|ControlStyles.StandardClick|ControlStyles.ResizeRedraw|
          ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint,true);
       TabStop=true;TabIndex=0;BackColor=Skin.C(0x24262b);
       addTask.BackColor=BackColor;
       addTask.Bind("＋ 添加 ROM","button",0xffcf42,false);
       addTask.AccessibleDescription="选择本机 ROM，自动识别游戏版本";
       addTask.Click+=(s,e)=>{if(!blocked)Command("addTask");};
       Controls.Add(addTask);
    }
    protected override void OnSizeChanged(EventArgs e){
       base.OnSizeChanged(e);PositionAddTask();
    }
    void PositionAddTask(){
       if(addTask==null||Width==0||unit<=0)return;
       addTask.Font=Face(14,true);
       addTask.Bounds=new Rectangle(Width-X(392),X(14),X(116),X(37));
    }
    internal void Configure(int page,bool busy,float scale){
       if(unit==scale&&page==task&&busy==blocked)return;
       unit=scale;if(task!=page)target=page;task=page;blocked=busy;
       addTask.Enabled=!busy;PositionAddTask();
       AccessibleName=(page>=0&&page<4?captions[page]:"任务")+" · 左右键切换，回车打开";
       Invalidate();
    }
    int X(int v){return (int)Math.Round(v*unit);}
    Rectangle R(int x,int y,int w,int h){return Rectangle.FromLTRB(X(x),X(y),X(x+w),X(y+h));}
    Font Face(int px,bool bold){
       int v=Math.Max(10,X(px)),i=bold?-v:v;
       Font f;if(!faces.TryGetValue(i,out f))faces[i]=f=new Font("Microsoft YaHei UI",v,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
       return f;
    }
    void Picture(Graphics g,string name,int x,int y,int d=18){
       Bitmap image;
       if(!art.TryGetValue(name,out image)){
          using(var s=typeof(ResidentHost).Assembly.GetManifestResourceStream("ui."+name+".png")){
             if(s==null)throw new InvalidDataException("缺少工作台图标。");
             using(var raw=Image.FromStream(s))art[name]=image=new Bitmap(raw);
          }
       }
       var r=R(x,y,d,d);
       if(image.Size==r.Size)g.DrawImageUnscaled(image,r.Location);
       else g.DrawImage(image,r);
    }
    void Label(Graphics g,string text,Rectangle area,int px,bool bold,int color){
       TextRenderer.DrawText(g,text,Face(px,bold),area,Skin.C(color),TextFormatFlags.NoPadding|
          TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
    }
    static FontFamily BrandFamily(){
       foreach(string name in new[]{"Segoe UI","Microsoft YaHei UI"}){
          try{var f=new FontFamily(name);if(f.IsStyleAvailable(FontStyle.Bold))return f;f.Dispose();}catch{}
       }
       return new FontFamily("Microsoft YaHei UI");
    }
    void DrawWordmark(Graphics g){
       var saved=g.Save();
       try{
          g.SmoothingMode=SmoothingMode.HighQuality;
          g.PixelOffsetMode=PixelOffsetMode.HighQuality;
          g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
          float s=unit;
          float em=21.5f*s;
          using(var fam=BrandFamily())
          using(var font=new Font(fam,em,FontStyle.Bold,GraphicsUnit.Pixel))
          using(var fmt=new StringFormat(StringFormat.GenericTypographic))
          using(var whiteBrush=new SolidBrush(Color.FromArgb(255,0xf6,0xf8,0xfb)))
          using(var goldBrush=new SolidBrush(Color.FromArgb(255,0xf2,0xca,0x66))){
             fmt.FormatFlags|=StringFormatFlags.NoWrap;
             var leftSize=g.MeasureString("Shiny",font,300,fmt);
             float x=70.5f*s;
             float y=(65f*s-leftSize.Height)*0.5f-1.8f*s;
             g.DrawString("Shiny",font,whiteBrush,x,y,fmt);
             g.DrawString("Pilot",font,goldBrush,x+leftSize.Width+0.6f*s,y,fmt);
          }
       }finally{g.Restore(saved);}
    }
    protected override void OnPaint(PaintEventArgs e){
       var g=e.Graphics;g.Clear(BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;
       g.InterpolationMode=InterpolationMode.HighQualityBicubic;
       int w=(int)Math.Round(Width/unit);
       Picture(g,"brand",24,13,38);DrawWordmark(g);
       bool compact=w<1060;
       int start=compact?192:226,space=Math.Min(128,(w-start-402)/4);
       for(int i=0;i<7;i++){
          int x=start+i*space;
          slots[i]=i==5?R(w-69,9,44,47):i==4?R(w-175,5,105,55):i==6?R(w-264,5,86,55):R(x-10,0,Math.Min(space,118),65);
          if(!blocked&&hot==i)using(var fill=new SolidBrush(Skin.C(0x353940)))
             g.FillRectangle(fill,Rectangle.Inflate(slots[i],-1,-5));
          if(i<4){
             if(task==i)using(var fill=new SolidBrush(Skin.C(0xffcf42)))g.FillRectangle(fill,R(x,62,Math.Min(100,space-12),3));
             if(!compact)Picture(g,icons[i]+(task==i?"on":"dark"),x+6,24);
             Label(g,captions[i],R(x+(compact?1:34),0,73,65),15,task==i,task==i?0xffcf42:0xe5e7eb);
          }else if(i==4){
             Picture(g,"FolderOpendark",w-164,24);Label(g,captions[i],R(w-138,0,68,65),14,false,0xf1f2f4);
          }else if(i==6){
             Label(g,"★ 闪光记录",R(w-258,0,78,65),13,false,0xf2ca66);
          }else Picture(g,"Settings2dark",w-58,24);
          if(Focused&&ShowFocusCues&&target==i)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(slots[i],-2,-7),Color.White,BackColor);
       }
    }
    int At(Point p){return blocked?-1:Array.FindIndex(slots,r=>r.Contains(p));}
    protected override void OnMouseMove(MouseEventArgs e){
       base.OnMouseMove(e);
       int i=At(e.Location);if(i!=hot){hot=i;Cursor=i<0?Cursors.Default:Cursors.Hand;Invalidate();}
    }
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hot=-1;Invalidate();}
    protected override void OnMouseClick(MouseEventArgs e){
       base.OnMouseClick(e);int i=At(e.Location);
       if(i>=0&&e.Button==MouseButtons.Left){target=i;Command(commands[i]);}
    }
    protected override bool ProcessCmdKey(ref Message m,Keys k){
       if(k==Keys.Left||k==Keys.Right){target=(target+(k==Keys.Left?6:1))%7;Invalidate();return true;}
       if(!blocked&&(k==Keys.Space||k==Keys.Enter)){Command(commands[target]);return true;}
       return base.ProcessCmdKey(ref m,k);
    }
    protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
    protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
    protected override void Dispose(bool b){
       if(b){foreach(var image in art.Values)image.Dispose();foreach(var f in faces.Values)f.Dispose();art.Clear();faces.Clear();}
       base.Dispose(b);
    }
 }
}
