using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Text;

static class Evidence {
 public static Bitmap ReadScreen(string source,bool topOnly){
  var data=File.ReadAllBytes(source);
  Pilot.Require(data.Length==11+256*384*4&&data[0]==255&&data[1]==254&&data[2]==1&&data[3]==0&&data[4]==1&&data[5]==128,"未取得完整双屏截图。");
  int h=topOnly?192:384;
  var bitmap=new Bitmap(256,h,PixelFormat.Format24bppRgb);
  for(int y=0,i=11;y<h;y++)for(int x=0;x<256;x++,i+=4)
   bitmap.SetPixel(x,y,Color.FromArgb(data[i+1],data[i+2],data[i+3]));
  return bitmap;
 }
 public static void ImageFile(string source,string output){
  using(var bitmap=ReadScreen(source,false))bitmap.Save(output,ImageFormat.Png);
 }
 static string Describe(StarterTarget t){
  if(t.IsId)return t.Tid.ToString("D5")+" / "+t.Sid.ToString("D5")+"  初始种子 "+t.Pid.ToString("X8");
  return t.Name+"  PID "+t.Pid.ToString("X8")+"  闪光 "+(t.Shiny?"是":"否")+"  个体值 "+(t.Pending?"待领取":t.Stats)+"  表里 ID "+t.Tid+" / "+t.Sid;
 }
 public static string Write(Pilot p,StarterTarget predicted,StarterTarget received,Kind mode,string route=null){
  Pilot.Require(predicted.Matches(received)&&predicted.Shiny==received.Shiny,"核对未通过，未写入命中记录。");
  var dir=p.PathIn(Path.Combine(p.Demo?"自制程序测试":"核对记录",DateTime.Now.ToString("yyyyMMdd-HHmmss-fff",CultureInfo.InvariantCulture)));
  Directory.CreateDirectory(dir);
  File.Copy(p.Snapshot,Path.Combine(dir,"操作前.ds7"));
  File.Copy(p.PathIn(@"StateSlots\game.ds8"),Path.Combine(dir,"操作后.ds8"));
  var backup=p.PathIn("before.dsv");
  if(File.Exists(backup))File.Copy(backup,Path.Combine(dir,"启动时存档.dsv"));
  if(received.Raw!=null)File.WriteAllText(Path.Combine(dir,"实际记录.hex"),received.Raw,Encoding.ASCII);
  File.WriteAllLines(Path.Combine(dir,"核对结果.txt"),new[]{
   p.Demo?"自制测试程序 · 不作为游戏验收":p.Game.Title+" "+p.Game.Code+" · "+mode,
   "游戏 SHA256  "+p.RomHash,"起点 SHA256  "+Pilot.Hash(p.Snapshot),
   "选中推进次数  "+predicted.Advance,"个体值顺序  HP / 攻击 / 防御 / 特攻 / 特防 / 速度",
   "选中  "+Describe(predicted),"实测  "+Describe(received),
   mode==Kind.Generate?"待领蛋乱数已核对，子代信息为预测值，实际入队数据需在领取后核验。":"结果一致"
  },Encoding.UTF8);
  if(!received.IsId&&!received.Pending){
   string item=mode==Kind.Roamer?"放出记录未存储":Personal4.ItemName(received.Item);
   File.AppendAllText(Path.Combine(dir,"核对结果.txt"),
    "性格  "+received.Nature+"  特性  "+DisplayDex.AbilityName(DisplayDex.Ability(received),false)+
    "  性别  "+received.Gender+"  等级  "+received.Level+"  形态  "+received.Form+"  携带  "+item+
    (mode==Kind.Roamer?"  性别与特性由种类和 PID 推算":"")+Environment.NewLine,Encoding.UTF8);
  }
  if(route!=null)File.AppendAllText(Path.Combine(dir,"核对结果.txt"),route+Environment.NewLine,Encoding.UTF8);
  ImageFile(p.PathIn("hit.gd"),Path.Combine(dir,"命中画面.png"));
  return dir;
 }
}
