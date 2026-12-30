using System;
using System.Drawing;

// USUM no longer offers Sweet Scent on the party screen. Honey is still a
// usable field item. Time the wait in the first X-menu page, not the Bag.
sealed partial class FieldHunt7 {
    static bool Near(Color c,int rgb,int tolerance=18) {
        return Math.Abs(c.R-(rgb>>16))<=tolerance && Math.Abs(c.G-((rgb>>8)&255))<=tolerance && Math.Abs(c.B-(rgb&255))<=tolerance;
    }
    static bool Matches(VideoFrame f,int[] marks,int min,int tolerance) {
        if(f==null||f.Width!=400||f.Height!=480)return false;
        int found=0;
        for(int i=0;i<marks.Length;i+=3)if(Near(f.GetPixel(marks[i],marks[i+1]),marks[i+2],tolerance))found++;
        return found>=min;
    }
    public static bool FieldMenu(VideoFrame f){
        return Matches(f,new[]{76,347,0x512f1e,130,350,0xfff7e6,145,350,0xffe9d8,105,359,0xf65d08,93,346,0xffc46f,305,352,0xe24ea0},5,25);
    }
    public static bool HoneyIcon(VideoFrame f) {
        return Matches(f,new[]{194,56,0x212121,200,56,0xdeffff,206,56,0x212121,198,60,0xffbd4a,204,60,0xdeffff,
             194,62,0x63bdc6,200,62,0x529c9c,206,62,0x63bdc6,200,64,0x63bdc6,198,66,0xef9400,
             196,68,0xffbd4a,202,68,0xfff7bd,204,70,0xffbd4a,200,72,0xef9400,200,74,0x212121},13,16);
    }
    static bool Bag(VideoFrame f){
        return Matches(f,new[]{76,347,0xffc529,130,350,0xf7ad10,145,350,0xffb71a,105,359,0xffaf1a,93,346,0xfdbb1f},4,24);
    }
    public static void Honey(FieldHunt7 h){
        h.Step(8);
        if(!FieldMenu(h.Frame))throw new InvalidOperationException("请先停在 X 菜单第一页，确认能看到背包。");
        h.Tap(130,350,12);
        h.Step(95);
        for(int i=0;i<160&&!Bag(h.Frame);i++)h.Step(24);
        if(!Bag(h.Frame))throw new InvalidOperationException("未识别到背包，已暂停。");
        h.Step(26);
        if(!HoneyIcon(h.Frame)){
            h.Tap(223,468,12);h.Step(60);
        }
        if(!HoneyIcon(h.Frame))throw new InvalidOperationException("没有选中甜甜蜜，请把它移到道具口袋第一格，选中后退出背包。");
        h.Button(256,50);
        if(!HoneyIcon(h.Frame)||Bag(h.Frame)||!Matches(h.Frame,new[]{76,347,0x4b3a0c,145,350,0x4b3608,105,359,0x4b3308},2,22))
            throw new InvalidOperationException("未确认甜甜蜜操作菜单，未使用道具。");
        h.Button(256,640);
    }
}
