using System;
using System.Drawing;
sealed partial class FieldHunt7 {
    public int Stride=28, MoveBudget=1080;
    public bool Vertical, Reverse, Run;
    public int Brake;
    public int Moved;
    static int Pixels(VideoFrame f,int x0,int y0,int x1,int y1,int stride,Func<Color,bool> yes){
        if(f==null||f.Width!=400||f.Height!=480)return 0;
        int n=0;
        for(int y=y0;y<y1;y+=stride)for(int x=x0;x<x1;x+=stride)if(yes(f.GetPixel(x,y)))n++;
        return n;
    }
    public static bool OnMap(VideoFrame f){
        return Pixels(f,40,240,360,320,8,c=>c.R>150&&c.R>c.G*1.6&&c.B<150)>65 &&
               Pixels(f,40,240,360,320,8,c=>c.R>=208&&c.G>=224&&c.B>=224)>22;
    }
    public static bool AtBattle(VideoFrame f){
        return Matches(f,new[]{50,337,0x001708,66,321,0x97f3e8,50,380,0xf7e42f,91,399,0xf7eb28,124,468,0xa8eff7,
                    191,447,0x0095f7,205,469,0x173f77,230,475,0x488aef,82,256,0x108aad},6,22);
    }
    public static bool Dark(VideoFrame f){
        return f!=null&&Pixels(f,0,0,400,232,10,c=>c.R+c.G+c.B>110)<11;
    }
    public void Move(int n,bool positive){
        int dir=positive?32000:-32000;
        Step(n,Run?1:0,Vertical?0:dir,Vertical?dir:0);
    }
    public static void Walk(FieldHunt7 h){
        bool go=h.Reverse;
        int n=Math.Max(8,Math.Min(150,h.Stride)),used=0;
        while(used<h.MoveBudget) {
            int next=used==0?n:2*n;
            h.Move(next,go);used+=next;
            if(!OnMap(h.Frame) || Dark(h.Frame))break;
            if(h.Brake>0){
                h.Step(h.Brake);
                if(!OnMap(h.Frame)||Dark(h.Frame))break;
            }
            go=!go;
        }
        h.Moved=used;
        h.Step(12);
    }
}
