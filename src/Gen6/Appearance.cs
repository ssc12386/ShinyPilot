using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// Draw the same three portraits, in the same order, as the original selector.
sealed class PortraitButton:Button {
 readonly int slot;
 readonly bool hoenn;
 Bitmap portrait;
 int gender=-1;
 bool chosen,hover;
 public PortraitButton(int index,bool isHoenn=false){
   slot=index;hoenn=isHoenn;
   if(hoenn)Font=Skin.Font(10,true);
   Cursor=Cursors.Hand;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;
   BackColor=Color.White;AccessibleRole=AccessibleRole.RadioButton;
   SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
 }
 public void UpdatePortrait(int sex,bool active){
   if(gender==sex&&chosen==active)return;
   if(gender!=sex){
      using(var stream=DB.Open(hoenn?(sex==0?"intro-boy.png":"intro-girl.png"):"intro-xy-hair"+sex+".png"))
      using(var frame=new Bitmap(stream)){
         int k=frame.Width/400;
         var src=hoenn?new Rectangle((sex==0?129:223)*k,(sex==0?80:84)*k,72*k,72*k):
             new Rectangle((60+105*slot)*k,(slot==1?25:45)*k,70*k,88*k);
         if(portrait!=null)portrait.Dispose();
         portrait=frame.Clone(src,frame.PixelFormat);
      }
      gender=sex;
   }
   chosen=active;
   AccessibleName=(sex==1?"女":"男")+"主角"+(hoenn?"":" · 形象 "+(slot+1))+(chosen?" · 已选":"");
   Invalidate();
 }
 protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}
 protected override void OnMouseLeave(EventArgs e){hover=false;Invalidate();base.OnMouseLeave(e);}
 protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;g.Clear(Color.White);
   if(portrait==null||Height<12||Width<12)return;
   Skin.Surface(g,ClientRectangle,chosen||hover?Skin.Select:Skin.Head,chosen||Focused?Skin.Blue:Skin.Line,6,chosen?2:1);
   bool mini=hoenn&&Height<40;
   int h=hoenn?Math.Min(Width-8,Height-23):Math.Min(Height-8,(Width-8)*88/70),w=hoenn?h:h*70/88;
   g.InterpolationMode=InterpolationMode.HighQualityBicubic;
   if(!mini)g.DrawImage(portrait,(Width-w)/2,hoenn?4:(Height-h)/2,w,h);
   if(hoenn){
      string label=(gender==0?"男":"女")+(mini?"":"主角");
      var bounds=mini?ClientRectangle:new Rectangle(0,Height-20,Width,19);
      TextRenderer.DrawText(g,label,Font,bounds,chosen?Skin.Blue:Skin.Navy,Skin.Flags|TextFormatFlags.HorizontalCenter);
   }
   if(chosen&&!mini){
      var state=g.Save();
      if(hoenn)g.TranslateTransform(0,-18);
      g.SmoothingMode=SmoothingMode.AntiAlias;
      using(var b=new SolidBrush(Skin.Blue))g.FillEllipse(b,Width-17,Height-17,16,16);
      using(var pen=new Pen(Color.White,2))g.DrawLines(pen,new[]{new Point(Width-13,Height-9),new Point(Width-10,Height-6),new Point(Width-5,Height-12)});
      g.Restore(state);
   }
 }
 protected override void Dispose(bool disposing){
   if(disposing&&portrait!=null){portrait.Dispose();portrait=null;}
   base.Dispose(disposing);
 }
}

partial class Pilot {
 int appearance;
 readonly PortraitButton[] looks=new PortraitButton[3];
 readonly PortraitButton[] hoennGender=new PortraitButton[2];
 ActionButton compactLook;
 void BuildLooks(){
    for(int i=0;i<3;i++){
       int index=i;
       var b=looks[i]=new PortraitButton(index){Name="appearance"+index};
       idBottom.Controls.Add(b);
       tips.SetToolTip(b,"选择游戏中"+new[]{"左边","中间","右边"}[index]+"的形象");
       b.Click+=(s,e)=>{if(!CanBeginId||busy)return;appearance=index;NameChanged();};
    }
    for(int i=0;i<2;i++){
       int sex=i;
       var b=hoennGender[i]=new PortraitButton(i,true){Name=i==0?"hoennBoy":"hoennGirl"};
       idBottom.Controls.Add(b);
       tips.SetToolTip(b,i==0?"选择男主角":"选择女主角");
       b.Click+=(s,e)=>{if(CanBeginId&&!busy)trainerGender.SelectedIndex=sex;};
    }
    compactLook=Btn(idBottom,"",ChooseCompactLook);
    compactLook.Name="changeAppearance";compactLook.Soft=true;compactLook.Font=Skin.Font(10,true);
 }
 void ChooseCompactLook(){
   if(!CanBeginId||busy||v>=2)return;
   using(var d=new UI{Text="选择主角形象",ClientSize=new Size(442,273),FormBorderStyle=FormBorderStyle.FixedDialog,
      MaximizeBox=false,MinimizeBox=false,StartPosition=FormStartPosition.CenterParent}){
      int choice=-1;
      for(int g=0;g<2;g++){
         int top=12+g*131;
         L(d,g==0?"男主角":"女主角",15,top+35,75,44,16,true);
         for(int i=0;i<3;i++){
            int value=g*3+i;
            var b=new PortraitButton(i){Name="look"+value,Bounds=new Rectangle(92+115*i,top,101,118)};
            b.UpdatePortrait(g,g==trainerGender.SelectedIndex&&i==appearance);
            b.Click+=(s,e)=>{choice=value;d.DialogResult=DialogResult.OK;};
            d.Controls.Add(b);
         }
      }
      if(d.ShowDialog(this)==DialogResult.OK&&choice>=0){
         appearance=choice%3;trainerGender.SelectedIndex=choice/3;NameChanged();
      }
   }
 }
 void LayoutLooks(int width,bool ok){
    bool xy=v<2;
    int sex=trainerGender.SelectedIndex==1?1:0;
    compactLook.Visible=xy&&compact;
    compactLook.Enabled=ok;
    compactLook.Text=(sex==0?"男":"女")+" · 形象 "+(appearance+1);
    int slot=Math.Min(61,(width-114)/3);
    int left=width-10-3*slot;
    for(int i=0;i<looks.Length;i++){
       var b=looks[i];b.Visible=xy&&!compact;b.Enabled=ok;
       if(xy&&!compact){
          b.SetBounds(left+i*slot+2,6,slot-4,58);
          b.UpdatePortrait(sex,appearance==i);
       }
    }
    if(xy){
       trainerGender.SetBounds(12,36,Math.Min(125,left-18),27);
       trainerLang.SetBounds(12,5,Math.Min(125,left-18),27);
       compactLook.SetBounds(width-101,35,93,28);
    }
    int region=Math.Min(185,width-110);
    for(int i=0;i<2;i++){
       var b=hoennGender[i];b.Visible=!xy;b.Enabled=ok;
       if(!xy){
          if(compact)b.SetBounds(width-100+i*48,35,43,28);
          else b.SetBounds(width-region-10+i*(region/2),6,region/2-5,58);
          b.UpdatePortrait(i,sex==i);
       }
    }
    if(!xy){
       idHelp.SetBounds(12,5,100,28);
       trainerLang.SetBounds(12,36,width-region-30,27);
    }
    if(idGuide.Parent!=idTop)idGuide.Parent=idTop;
    idGuide.SetBounds(idTop.Width-107,9,100,28);
 }
}
