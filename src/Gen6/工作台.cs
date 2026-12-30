using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using System.Linq;
using System.Diagnostics;
using System.Reflection;

partial class Pilot {
 ActionButton suiteGen,suiteSaves;
 readonly ActionButton[] suiteGames=new ActionButton[4];
 readonly int[] suiteOrder={0,1,3,2};
 readonly Font suiteTitleFont=new Font("Segoe UI",22,FontStyle.Bold,GraphicsUnit.Pixel);
 readonly Font suiteTabFont=new Font("Microsoft YaHei UI",15,FontStyle.Bold,GraphicsUnit.Pixel);
 readonly Font suiteGameFont=new Font("Microsoft YaHei UI",14,FontStyle.Bold,GraphicsUnit.Pixel);
 readonly Font suiteKeyFont=new Font("Segoe UI",15,FontStyle.Bold,GraphicsUnit.Pixel);
 Panel suiteRule;
 Label suiteLanguage;
 void BuildSuite(){
#if !SIX_DESK
  try{Icon=Icon.ExtractAssociatedIcon(SuiteLibrary.Launcher);}catch(Exception){}
#endif
  Text+="  ·  三四五六代乱数工具";
  Skin.Navy=SuiteArt.Dark;Skin.Page=Skin.C(0xf6f6f5);Skin.Head=Skin.C(0xf0f0ef);
  Skin.Line=SuiteArt.Edge;Skin.Select=Skin.C(0xfff4d3);
  Skin.Ink=Skin.C(0x20252e);Skin.Muted=Skin.C(0x657082);Skin.Edge=Skin.C(0xdddeda);
  Skin.Sub=Skin.C(0xeff0f1);Skin.Blue=Skin.C(0x30333a);
  BackColor=Skin.Page;header.BackColor=Color.White;rail.BackColor=SuiteArt.Dark;
  ball.Parent=rail;title.Parent=rail;title.ForeColor=Color.White;ball.BackColor=SuiteArt.Dark;
  ball.Image.Dispose();ball.Image=new Bitmap(SuiteArt.Icon("brand"));ball.SizeMode=PictureBoxSizeMode.Zoom;
  suiteRule=Box(header,SuiteArt.Edge);
  suiteGen=Btn(header,"",GenerationMenu);suiteGen.Text="第六世代";suiteGen.Name="suite.gen";
  suiteGen.AccessibleName="切换世代";suiteGen.Font=suiteTabFont;
  suiteGen.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Down){e.Handled=true;GenerationMenu();}};
  suiteGen.PreviewKeyDown+=(s,e)=>{if(e.KeyCode==Keys.Down)e.IsInputKey=true;};
  suiteLanguage=LabelOn(header,10);suiteLanguage.ForeColor=Skin.Muted;
  suiteSaves=Btn(rail,"",SuiteSaveMenu);suiteSaves.Text="存档管理";suiteSaves.Tag=new SuiteArt.ImageKey("FolderOpendark");
  suiteSaves.Name=history.Name=keyButton.Name=compactTools.Name="suite.util";
  compactTools.Tag=new SuiteArt.ImageKey("Settings2dark");
  history.Text="目标记录";compactTools.AccessibleName="设置";
  tips.SetToolTip(compactTools,"设置和更多工具");
  for(int i=0;i<4;i++){
   var tab=(ActionButton)nav[i];
   tab.Name="suite.tab";tab.Font=suiteTabFont;tab.Tag=new SuiteArt.ImageKey(new[]{"Leaf","Crosshair","Egg","IdCard"}[i]);
   int n=i;
   var btn=suiteGames[i]=Btn(header,"",()=>ChooseSuiteGame(n));
   btn.Name="suite.game";btn.Text=new[]{"X","Y","阿尔法蓝宝石","欧米伽红宝石"}[i];
   btn.Font=suiteGameFont;btn.AccessibleName=DB.Titles[i];
   btn.Tag=new SuiteArt.ImageKey(new[]{"p716","p717","p10077","p10078"}[i]);
   tips.SetToolTip(btn,DB.Titles[i]+" · "+new[]{"哲尔尼亚斯","伊裴尔塔尔","原始盖欧卡","原始固拉多"}[i]);
  }
  tips.SetToolTip(suiteGen,"切换到第三、第四、第五或第六世代");
  for(int i=0;i<padButtons.Count;i++){
   var b=padButtons[i];b.Name="suite.key";
   b.Text=new[]{"▲","▼","◀","▶","A","B","X","Y","L","R","START","SELECT"}[i];
   b.Font=i<8?suiteKeyFont:smallRow;b.TabStop=false;b.AccessibleName=GameKeys.Buttons[i];
   b.MouseLeave+=(s,e)=>{if(b.Capture)b.Capture=false;};
  }
  pad.BackColor=stage.BackColor;
  pad.Paint+=(s,e)=>{
   if(!compact&&padButtons.Count==12){
    var a=padButtons[0];var b=padButtons[1];
    int x=a.Left,y=a.Bottom-1;
    using(var p=new SolidBrush(Skin.C(0x34445a)))e.Graphics.FillRectangle(p,x-1,y,a.Width+2,b.Top-y+2);
    using(var p=new SolidBrush(Skin.C(0x23324a)))e.Graphics.FillEllipse(p,x+a.Width/3,y+a.Width/3,a.Width/3,a.Width/3);
   }
  };
  controllerOpen=true;
  start.Name="suite.dark";read.Name=compactRead.Name="suite.gold";
  controller.Name=closeGame.Name=more.Name="suite.white";
  version.TabStop=false;
  FormClosed+=(s,e)=>{suiteTitleFont.Dispose();suiteGameFont.Dispose();suiteKeyFont.Dispose();suiteTabFont.Dispose();};
  InitSuiteTable();
 }
 void ChooseSuiteGame(int index){
  if(index==v)return;
  if(busy||launched){Status("请先在游戏内保存并导出，再关闭当前游戏并切换版本。");return;}
  filter=new Filter();version.SelectedIndex=index;
 }
 void LayoutSuite(int w,int h){
  railHeading.Visible=false;
  if(compact)return;
  // The same visual order as the handheld: top controls, screen, L/R, D-pad and A/B/X/Y.
  int top=h>=800?65:h>=660?54:45,row=h>=800?68:h>=660?60:49;
  rail.SetBounds(0,0,w,top);header.SetBounds(0,top,w,row);topLine.SetBounds(0,header.Bottom,w,1);
  ball.SetBounds(w>=1150?27:15,(top-34)/2,34,34);title.Font=suiteTitleFont;
  title.SetBounds(ball.Right+9,0,135,top);
  int first=w>=1150?217:196;
  int gap=Math.Min(131,(w-first-354)/4);
  for(int i=0;i<nav.Length;i++)nav[i].SetBounds(first+i*gap,0,gap,top);
  int border=w>=1150?21:11;
  compactTools.SetBounds(w-border-42,(top-42)/2,42,42);
  suiteSaves.SetBounds(compactTools.Left-113,(top-45)/2,108,45);
  keyButton.SetBounds(suiteSaves.Left-93,(top-45)/2,91,45);
  history.SetBounds(keyButton.Left-93,(top-45)/2,91,45);
  int padX=w>=1150?26:14,sy=header.Bottom+(h>=660?15:7);
  int sw=Math.Min(w-661,Math.Max(306,Math.Min((int)(w*.345),(h-sy-72)*5/6+11)));
  stage.SetBounds(padX,sy,sw,h-sy-(h>=660?17:9));
  stageTitle.SetBounds(12,0,sw-24,34);
  int hh=stage.Height,ph=controllerOpen&&!busy?Math.Min(151,Math.Max(102,hh/5)):0;
  int fh=busy?2:h>=660?48:40;
  ds.SetBounds(8,34,sw-16,Math.Max(90,hh-35-fh-ph));
  pad.SetBounds(6,ds.Bottom,sw-12,Math.Max(1,ph));
  controller.SetBounds(9,hh-fh+3,(sw-24)/2,fh-11);
  closeGame.SetBounds(controller.Right+6,controller.Top,controller.Width,controller.Height);
  if(ph>0)SuitePad(pad.Width,ph);
 }
 void SuitePad(int w,int h){
  int shoulder=Math.Min(27,h/5),unit=Math.Min(34,(h-shoulder-10)/3),left=Math.Max(3,w/6-3*unit/2),top=shoulder+4+(h-shoulder-4-3*unit)/2;
  padButtons[8].SetBounds(5,1,Math.Min(80,w/4),shoulder);
  padButtons[9].SetBounds(w-5-padButtons[8].Width,1,padButtons[8].Width,shoulder);
  padButtons[0].SetBounds(left+unit,top,unit,unit);
  padButtons[1].SetBounds(left+unit,top+2*unit,unit,unit);
  padButtons[2].SetBounds(left,top+unit,unit,unit);
  padButtons[3].SetBounds(left+2*unit,top+unit,unit,unit);
  int d=Math.Min(unit+5,Math.Min(w/10,(h-shoulder-6)*4/11)),step=d-3,cx=w-w/6-4,cy=shoulder+(h-shoulder)/2;
  int[] xx={1,0,0,-1},yy={0,1,-1,0};
  for(int i=0;i<4;i++)padButtons[4+i].SetBounds(cx+xx[i]*step-d/2,cy+yy[i]*step-d/2,d,d);
  int bw=Math.Min(w/5,82),bh=Math.Min(24,(h-shoulder)/3);
  padButtons[10].SetBounds((w-bw)/2,cy-bh-3,bw,bh);
  padButtons[11].SetBounds((w-bw)/2,cy+4,bw,bh);
  pad.Invalidate();
 }
 void UpdateSuite(int w,int h){
  version.Visible=profile.Visible=railHeading.Visible=exportFolder.Visible=false;
  suiteSaves.Visible=!compact;suiteSaves.Enabled=suiteGen.Enabled=!busy;
  suiteGen.Visible=true;
  compactTools.Text=compact?"工具":"";
  compactTools.Tag=compact?null:compactTools.Tag??new SuiteArt.ImageKey("Settings2dark");
  history.Font=keyButton.Font=suiteSaves.Font=regularRow;
  suiteGen.Font=compact?suiteGameFont:suiteTabFont;
  int row=header.Height,wide=w>=1150?1:0;
  suiteGen.SetBounds(compact?5:wide==1?27:14,(row-(compact?33:40))/2,compact?103:wide==1?138:116,compact?33:40);
  suiteRule.Visible=!compact;suiteRule.SetBounds(suiteGen.Right+(wide==1?16:9),(row-28)/2,1,28);
  int x=compact?suiteGen.Right+3:suiteRule.Right+(wide==1?12:6);
  int bh=compact?35:Math.Min(53,row-5);
  foreach(int n in suiteOrder){
   var b=suiteGames[n];
   int width=compact?(w>=830?(n>=2?150:77):45):n<2?(wide==1?95:78):wide==1?168:150;
   b.SetBounds(x,(row-bh)/2,width,bh);
   b.Enabled=!busy;x+=width+(compact?1:4);
   SuiteSelected(b,n==v);
  }
  for(int i=0;i<4;i++){
    nav[i].Font=compact?suiteGameFont:suiteTabFont;
    SuiteSelected(nav[i],page==i);
  }
  int rightEdge=w-(compact?6:wide==1?24:14),height=compact?32:38,aw=compact?94:114;
  foreach(var b in new[]{exportNow,reloadSave,open,import,expandResults}){
   if(b.Parent!=header||!b.Visible)continue;
   int width=b==expandResults?64:aw;
   if(b==open&&page==3&&!compact)width=152;
   b.SetBounds(rightEdge-width,(row-height)/2,width,height);
   rightEdge=b.Left-6;
  }
  suiteLanguage.Visible=!compact&&rightEdge-x>98;
  suiteLanguage.SetBounds(x+9,0,Math.Max(0,rightEdge-x-11),row);
  suiteLanguage.Text=save==null?"":save.Player.Language==1?"日文":save.Player.Language==2?"英文":"";
  if(!compact){
   import.Name=import.Parent==standby?"suite.gold":"suite.white";
   open.Name=open.Parent==standby?"suite.gold":"suite.white";
   if(standby.Visible&&standby.Height<390){
    int y=standby.Height/2;
    standbyName.Top=y-19;standbyNote.Top=y+13;
    var action=page!=3&&save==null?import:open;
    action.Top=Math.Min(standby.Height-48,y+59);
   }
   ball.BringToFront();title.BringToFront();
   if(!busy&&opened)controller.Text=controllerOpen?"收起按键":"显示按键";
  }else{
   import.Name=open.Name="suite.white";
   if(preview&&controllerOpen)pad.Visible=true;
  }
  if(!busy&&right.Visible&&rows.Count==0){emptyResults.Text="未搜索到";resultsTitle.Text="预测目标";}
  UpdateSuiteTable();
 }
 void SuiteSelected(Button b,bool selectedState){
  var k=(SuiteArt.ImageKey)b.Tag;
  if(k.On==selectedState)return;k.On=selectedState;
  b.AccessibleDescription=selectedState?"已选中":"";b.Invalidate();
 }
}
