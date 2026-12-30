using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// Relative positions and menu landmarks only. No map coordinates or timing claims.
sealed class PositionGuide : Control {
 sealed class Step {
   public readonly string From,Action,To,Stop;
   public Step(string from,string action,string to,string stop){From=from;Action=action;To=to;Stop=stop;}
 }
 static Step Face(string what,string stop){return new Step("你","面向",what,stop);}
 static Step Approach(string what,string stop){return new Step("你","靠近前",what,stop);}
 static Step For(Route r){
   if(r.Task==3)return new Step("选目标 ID","自动","开场取名","核对命中后，点「继续游戏」接手");
   if(r.Task==2)return Face("寄放屋外的领蛋人","队伍留一个空位，先别对话");
   switch(r.Kind){
     case "群战":return new Step("队伍菜单","光标停在","甜甜香气","先别使用招式");
     case "宝可追踪":return new Step("草地中央","打开","背包","停在背包界面，核对连锁数");
     case "图鉴导航":case "剧情导航":return new Step("下屏图鉴导航","停在","搜寻前","先别开始搜寻");
     case "连锁钓鱼":return Face("岩石附近的水面","保持站位和朝向，先别抛竿");
     case "碎岩":return Face("可击碎的岩石","先别使用碎岩");
     case "树果摇动":return Face("调查摇动的树","停在出现提示");
     case "落影突袭":case "突袭":return Approach("地面阴影","停在阴影外，先别踩进去");
     case "灌木突袭":return Approach("摇动的灌木","先别走进触发范围");
     case "沙土突袭":return Approach("移动的土堆","在沙地空处停下");
     case "翱翔":return Face("高空鸟影","留出距离，先别接触");
     case "冲浪":return new Step("你","停在","水面","远离岸边和出口，先别移动");
     case "朋友狩猎":return new Step("你","停在","狩猎区草地","先核对朋友栏位");
     case "区域记录":return new Step("目标地图","核对","遭遇方式","只有区域记录，具体站位待确认");
   }
   if(r.Kind.EndsWith("钓竿"))return Face("可垂钓的水面","选好"+r.Kind+"，先别抛竿");
   return new Step("你","停在",r.Kind=="骑乘"?"骑乘区域":r.Kind,"核对地形，先别移动");
 }
 Step current;
 Route shown;
 bool directTid;
 public PositionGuide(){DoubleBuffered=true;ResizeRedraw=true;BackColor=Color.White;AccessibleRole=AccessibleRole.Graphic;}
 public void SetRoute(Route r,bool direct=false){
   if(shown==r&&directTid==direct)return;
   shown=r;directTid=direct;
   current=r==null?null:direct?new Step("填写表 ID","自动取名","保存并导出","里 ID 由游戏生成，无需手选"):For(r);
   AccessibleName=current==null?"":current.From+current.Action+current.To+"，"+current.Stop;
   Invalidate();
 }
 protected override void OnPaint(PaintEventArgs e){
   if(current==null||Width<260||Height<70)return;
   var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
   int w=Width,h=Height,pad=w/20,span=Math.Min(114,w/4),a=(w-span)/2;
   int row=Math.Min(66,h/2),y=(h-row-34)/2-2,m=y+row/2;
   Skin.Surface(g,ClientRectangle,Skin.Page,Skin.Page,7);
   Skin.Surface(g,new Rectangle(pad,y,a-pad,row),Color.White,Skin.Line,7);
   Skin.Surface(g,new Rectangle(a+span,y,w-a-span-pad,row),Skin.Select,Skin.C(0xa7c3f7),7);
   var flags=Skin.Flags|TextFormatFlags.HorizontalCenter;
   using(var bold=Skin.Font(w>=480?12:10,true))using(var normal=Skin.Font(w>=480?11:10)){
     TextRenderer.DrawText(g,current.From,bold,new Rectangle(pad,y,a-pad,row),Skin.Navy,flags);
     TextRenderer.DrawText(g,current.To,bold,new Rectangle(a+span,y,w-a-span-pad,row),Skin.Blue,flags);
     TextRenderer.DrawText(g,current.Action,normal,new Rectangle(a,m-21,span,22),Skin.Muted,flags);
     using(var pen=new Pen(Skin.Blue,1.6f)){
       g.DrawLine(pen,a+10,m+8,a+span-11,m+8);
       g.DrawLine(pen,a+span-17,m+3,a+span-11,m+8);
       g.DrawLine(pen,a+span-17,m+13,a+span-11,m+8);
     }
     TextRenderer.DrawText(g,current.Stop,normal,new Rectangle(6,y+row+4,w-12,31),Skin.Navy,flags);
   }
 }
}
