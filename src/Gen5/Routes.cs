using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Threading;

sealed partial class Route {
 public string Name,Kind,Guide,Input;
 public int Species;
 public bool Surf,Scent;
 public const string AutoCast="fish";
 public bool Rod{get{return Input==AutoCast;}}
 public string EditorText(string script){
  return Rod&&script==AutoCast?"自动收竿":Surf&&script==Input?"自动识别水面":script;
 }
 public bool Model,Locked,Guaranteed,Deep;
 public bool Starter{get{return Species==495||Species==498||Species==501;}}
 public bool JapaneseBox(string code){return Starter&&(code=="IRBJ"||code=="IRAJ");}
 public string InputFor(string code){
  if(Name=="洞穴尘土")return (code[2]=='A'?"right":code[2]=='E'?"up":"down")+":18:0;wait:480:0";
  if(Name=="摇动草丛")return "down:18:0;wait:480:0";
  if(Name=="桥上鸟影")return (code[2]=='A'?"right":"down")+":18:0;wait:480:0";
  if(Species==498||(!JapaneseBox(code)&&!(Starter&&(code=="IRBO"||code=="IRAO"))))return Input;
  return "A:350:14;wait:1300:0;"+(Species==495?"63":"188")+",100:4;wait:178:0;A:1900:14";
 }
 public override string ToString(){return compactTitle??Name;}
 public Route(string name,string kind,string guide,string input,int species=0,bool model=false){
  Name=name;Kind=kind;Guide=guide;Input=input;Species=species;Model=model;
 }
 public static Route[] List(int page){
  const string a="A:2:0;wait:11:0;A:3600:14";
  const string grass="在有遇敌判定的区域站好，左右两侧各留至少两格。不要开启喷雾。";
  const string fixedGuide="面对目标，保持一步内可直接对话，退出菜单。请关闭 C 装置并移除影响遭遇的领队。";
  const string start="黑白２在眺望台站在白露身旁并面向她，尚未对话。黑白站到礼物盒正上方，面朝下，先别按 A。";
  const string pool="先让现象出现在相邻格，再对准它。按图中方向站好，其他方位请在「触发按键」调整。";
  const string surf="使用冲浪后停稳，再读取当前位置。上下左右紧邻波纹时自动走入，否则左右冲浪。普通水面两侧各留两格，关闭喷雾。";
  const string walk="left:30:0;right:60:0;left:60:0;right:60:0;left:60:0;right:60:0;left:60:0;right:60:0;left:60:0;right:60:0;wait:360:0";
  const string up="up:18:0;wait:480:0";
  if(page==0)return new[]{
   new Route("普通草丛 · 走动","FOE",grass,walk),
   new Route("洞穴 · 走动","FOE",grass,walk),
   new Route("水面 · 冲浪","FOE",surf,walk){Surf=true},
   new Route("甜甜香气","FOE","队首只带一个场外招式「甜甜香气」。长距离请在可遇敌的地图上关菜单，再读取。也可手动停在招式上。","A:5:0;wait:960:0"){Scent=true},
   new Route("钓鱼","FOE","面对水面，把钓竿登记到 Y 键。工具会自动选竿、抛竿和收竿。",AutoCast),
   new Route("深色草丛 · 单遇","FOE",grass,walk){Deep=true},
   new Route("深色草丛 · 双遇","FOE",grass+" 队伍需有两只可战斗的宝可梦。",walk){Deep=true},
   new Route("摇动草丛","FOE",pool,up),
   new Route("洞穴尘土","FOE",pool+" 可能获得道具。",up),
   new Route("桥上鸟影","FOE",pool+" 可能获得羽毛。",up),
   new Route("水面波纹 · 冲浪","FOE",surf,walk){Surf=true},
   new Route("水面波纹 · 钓鱼","FOE","面对波纹，把钓竿登记到 Y 键。工具会自动选竿、抛竿和收竿。",AutoCast)};
  if(page==1)return new[]{
   new Route("御三家 · 暖暖猪","GIFT",start,a,498,true),
   new Route("御三家 · 藤藤蛇","GIFT",start,"A:2:0;wait:11:0;A:1687:14;wait:890:0;left:7:0;wait:106:0;left:5:0;wait:74:0;A:1900:14",495,true),
   new Route("御三家 · 水水獭","GIFT",start,"A:2:0;wait:11:0;A:1687:14;wait:890:0;right:7:0;wait:106:0;right:5:0;wait:74:0;A:1900:14",501,true),
   new Route("普通定点 · 战斗","FOE",fixedGuide,a,0,true),
   new Route("普通赠送 · 领取","GIFT","面对赠送者，队伍留空位。仅普通随机特性礼物可用解析预测。",a,0,true),
   new Route("化石复活","GIFT","先交付化石，再站到博物馆研究员面前，队伍留空位。",a,0,true),
   new Route("游走 · 黑白","ROAM","在 7 号道路屋内，向下出门前读取。仅黑白雷电云或龙卷云。","down:30:0;A:2700:14"),
   new Route("自然保护区 · 必闪","FOE",fixedGuide,a,612){Guaranteed=true},
   new Route("黑２白２ · 必闪赠送","GIFT","通关黑色摩天楼或白色树洞后领取圆陆鲨或迷你龙。",a){Guaranteed=true},
   new Route("隐藏洞穴 · 锁闪","FOE","隐藏洞穴内部的定点个体锁闪。",a){Locked=true},
   new Route("剧情传说 · 锁闪","FOE","比克提尼、莱希拉姆、捷克罗姆等锁闪，不生成刷闪候选。",a){Locked=true}};
  if(page==2)return new[]{new Route("培育屋 · 生蛋与领取","EGG","寄放双亲，队伍留出空位。站在 3 号道路培育屋老爷爷正下方，面朝上，关闭菜单。",a)};
  return new[]{new Route("新游戏 · 确认名字","ID","不要导入存档。输入主角名字后，在第一次确认名字的「是／否」选框停下，选中「是」。黑２和白２会确认默认劲敌名。先验证重选一次的实际 ID，再生成列表。","A:320:14;wait:175:0;200,173:4;wait:153:0;A:1800:14")};
 }
 public void Validate(Field f,Target t){
  Mon m=t.P;
  if(m==null)return;
  if(Species>0)Pilot.Require(Species==m.Species,"试跑实际生成了"+Gen5.Name(m.Species)+"，与所选方式不同。请核对光标和触发时机。");
  if(Named){CheckActual(t);return;}
  if(Guaranteed)Pilot.Require(t.Shiny<8&&(Species==612||m.Species==443||m.Species==147),"回读与必闪场景不符，请核对站位。");
  if(new[]{494,643,644,647,648,649}.Contains(m.Species))throw new InvalidDataException("目标属于锁闪或特殊配信，已停用预测。");
  if(Kind=="GIFT"&&m.Species==570)throw new InvalidDataException("特殊赠送索罗亚不使用普通生成流程。");
 }
}



