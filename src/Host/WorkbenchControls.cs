using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// PredictionTable and ColumnSettings are compiled from the same sources
// as the DS engines. This assembly owns the single visible table.
static class Skin {
 internal static Color C(int rgb){return Color.FromArgb(255,(rgb>>16)&255,(rgb>>8)&255,rgb&255);}
 internal static Font Font(int size){return new Font("Microsoft YaHei UI",size);}
}

internal sealed partial class ResidentHost {
 internal sealed class DeskButton : Control {
    bool hot,down;
    int shade=0xffffff;
    string kind="button";
    bool on;
    internal string Command;
    internal DeskButton(){
       SetStyle(ControlStyles.Selectable|ControlStyles.StandardClick|ControlStyles.ResizeRedraw|
          ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint,true);
       SetStyle(ControlStyles.StandardDoubleClick,false);
       Cursor=Cursors.Hand;BackColor=Color.White;TabStop=true;
       AccessibleRole=AccessibleRole.PushButton;
    }
    internal void Bind(string title,string style,int rgb,bool check){
       if(title==Text&&kind==style&&shade==rgb&&check==on)return;
       if(title!=Text)Text=title;
       AccessibleName=title;
       AccessibleRole=style=="check"?AccessibleRole.CheckButton:style=="dropdown"?AccessibleRole.ButtonDropDown:AccessibleRole.PushButton;
       if(style=="check")AccessibleDescription=check?"已选":"未选";else AccessibleDescription=null;
       kind=style;shade=rgb;on=check;Invalidate();
    }
    protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hot=true;Invalidate();}
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hot=false;Invalidate();}
    protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);down=e.Button==MouseButtons.Left;Invalidate();}
    protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);if(!Capture&&down){down=false;Invalidate();}}
    protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);down=false;Invalidate();}
    protected override void OnClick(EventArgs e){
       var mouse=e as MouseEventArgs;
       if(Enabled&&(mouse==null||mouse.Button==MouseButtons.Left))base.OnClick(e);
    }
    protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
    protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
    protected override bool ProcessCmdKey(ref Message m,Keys key){
       if(key==Keys.Space||key==Keys.Enter||kind=="dropdown"&&(key==Keys.Down||key==Keys.F4)){
          OnClick(EventArgs.Empty);return true;
       }
       return base.ProcessCmdKey(ref m,key);
    }
    internal static void Rounded(Graphics g,Rectangle r,int radius,int color,int line){
       if(r.Width<2||r.Height<2)return;
       int d=Math.Min(Math.Max(2,radius*2),Math.Min(r.Width,r.Height)-1);
       using(var path=new GraphicsPath()){
          int x=r.Left,y=r.Top,right=r.Right-1-d,bottom=r.Bottom-1-d;
          path.AddArc(x,y,d,d,180,90);path.AddArc(right,y,d,d,270,90);
          path.AddArc(right,bottom,d,d,0,90);path.AddArc(x,bottom,d,d,90,90);path.CloseFigure();
          using(var brush=new SolidBrush(Skin.C(color)))g.FillPath(brush,path);
          if(line>=0)using(var pen=new Pen(Skin.C(line)))g.DrawPath(pen,path);
       }
    }
    protected override void OnPaint(PaintEventArgs e){
       var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(BackColor);
       bool over=Enabled&&(hot||down),light=shade==0xffffff;
       int ink=0x20252e,mid=Height/2,dim=0x657082;
       int color=!Enabled?0x9098a5:ink;
       var flags=TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.VerticalCenter|
          TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis;
       var rect=ClientRectangle;
       if(kind=="check"){
          int d=Math.Min(18,Math.Max(12,(int)Font.Size+2)),y=mid-d/2;
          Rounded(g,new Rectangle(0,y,d,d),2,on?0x24262b:0xffffff,over?0xffb900:on?0x24262b:0xc3c6ca);
          if(on)using(var p=new Pen(Color.White,1.8f))
             g.DrawLines(p,new[]{new Point(3,mid),new Point(d*2/5,mid+d/4),new Point(d-3,y+d/4)});
          rect.X+=d+8;rect.Width-=d+8;
       }else if(kind=="plain"||kind=="help"){
          if(Enabled)color=over?ink:dim;
          if(kind=="help"){
             int q=Math.Min(16,Math.Max(12,Height/2));
             using(var pen=new Pen(Skin.C(color),1.2f))g.DrawEllipse(pen,2,mid-q/2,q,q);
             TextRenderer.DrawText(g,"?",Font,new Rectangle(2,mid-q/2,q,q),Skin.C(color),flags|TextFormatFlags.HorizontalCenter);
             rect.X+=q+4;rect.Width-=q+4;
          }
          flags|=TextFormatFlags.HorizontalCenter;
       }else if(kind=="link"){
          if(Enabled)color=over?ink:dim;
          int left=Math.Max(2,Width/12);
          using(var pen=new Pen(Skin.C(color),1.3f)){
             for(int i=0;i<3;i++){
                int y=mid-5+i*5,x=left+(i%2==0?4:10);
                g.DrawLine(pen,left,y,left+14,y);g.DrawEllipse(pen,x-1.5f,y-1.5f,3,3);
             }
          }
          rect.Width-=2;flags|=TextFormatFlags.Right;
       }else{
          bool reverse=shade==0x24262b||shade==0xb93838;
          int bg=!Enabled?0xeff0f1:!over?shade:light?0xfffaeb:shade==0xffcf42?0xffc026:shade==0x24262b?0x3b404a:0xa53131;
          if(reverse&&Enabled)color=0xffffff;
          Rounded(g,rect,6,bg,shade==0xfffaed?(over?0xffb900:0xffdf83):light&&Enabled?(over?0xffb900:0xdddeda):-1);
          if(kind=="dropdown"){
             int x=Width-Math.Max(15,Math.Min(22,Width/6));
             using(var pen=new Pen(Skin.C(dim),1.6f))
                g.DrawLines(pen,new[]{new Point(x-4,mid-2),new Point(x,mid+2),new Point(x+4,mid-2)});
             rect.X+=Math.Max(8,Math.Min(14,Width/9));rect.Width-=rect.X+28;
          }else flags|=TextFormatFlags.HorizontalCenter;
       }
       if(down)rect.Y++;
       TextRenderer.DrawText(g,Text,Font,rect,Skin.C(color),flags);
       if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-3,-3));
    }
 }
 sealed class GridPanel : Panel {
    public GridPanel(){DoubleBuffered=true;BackColor=Color.White;Name="resultGrid";TabStop=false;}
    protected override void OnPaint(PaintEventArgs e){
       base.OnPaint(e);using(var p=new Pen(Skin.C(0xe5e5e2)))e.Graphics.DrawRectangle(p,0,0,Math.Max(0,Width-1),Math.Max(0,Height-1));
    }
 }
 sealed class DeskLabel:Label {
    public DeskLabel(){DoubleBuffered=true;AutoSize=false;UseMnemonic=false;TabStop=false;BackColor=Color.White;}
 }
}
