using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// Keep the entire 3DS canvas intact. At 2x on a 1440p desktop this is a straight blit.
sealed class GameScreen:PictureBox {
 protected override void OnPaint(PaintEventArgs e){
   var b=Image;
   if(b==null||Width<=0||Height<=0)return;
   var g=e.Graphics;
   g.CompositingMode=CompositingMode.SourceCopy;
   if(b.Width==Width&&b.Height==Height)g.DrawImageUnscaled(b,0,0);
   else{
      g.InterpolationMode=Width%b.Width==0?InterpolationMode.NearestNeighbor:InterpolationMode.Bilinear;
      g.PixelOffsetMode=PixelOffsetMode.Half;
      g.DrawImage(b,ClientRectangle,0,0,b.Width,b.Height,GraphicsUnit.Pixel);
   }
 }
}
