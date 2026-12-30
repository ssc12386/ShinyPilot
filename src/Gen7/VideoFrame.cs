using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

// OpenGL supplies bottom-up BGRA. Neither the live frame nor the saved read point
// shares a GDI+ bitmap with the UI.
sealed class VideoFrame {
 public readonly int Width,Height;
 public readonly byte[] Bytes;
 public Size Size { get { return new Size(Width,Height); } }
 public VideoFrame(int width,int height){
   Width=width;Height=height;Bytes=new byte[checked(width*height*4)];
 }
 public Color GetPixel(int x,int y){
   if((uint)x>=(uint)Width||(uint)y>=(uint)Height)throw new ArgumentOutOfRangeException();
   int i=((Height-1-y)*Width+x)*4;
   return Color.FromArgb(Bytes[i+2],Bytes[i+1],Bytes[i]);
 }
 public VideoFrame Copy(VideoFrame destination=null){
   if(destination==null||destination.Size!=Size||destination==this)destination=new VideoFrame(Width,Height);
   Buffer.BlockCopy(Bytes,0,destination.Bytes,0,Bytes.Length);
   return destination;
 }
 // The caller owns an unpublished bitmap. Never lock the one currently being painted.
 public unsafe void WriteBitmap(Bitmap bitmap){
   if(bitmap.Size!=Size)throw new ArgumentException("画面尺寸不匹配。");
   var data=bitmap.LockBits(new Rectangle(Point.Empty,Size),ImageLockMode.WriteOnly,PixelFormat.Format32bppRgb);
   try{
      int row=Width*4;
      if(Math.Abs(data.Stride)<row)throw new InvalidOperationException("图像缓冲区过小。");
      fixed(byte* source=Bytes){
         byte* dst=(byte*)data.Scan0;
         byte* src=source+(Height-1)*row;
         for(int y=0;y<Height;y++,src-=row,dst+=data.Stride)
            Buffer.MemoryCopy(src,dst,row,row);
      }
   }finally{bitmap.UnlockBits(data);}
 }
 public void Save(string path){using(var b=new Bitmap(Width,Height,PixelFormat.Format32bppRgb)){WriteBitmap(b);b.Save(path,ImageFormat.Png);}}
}
