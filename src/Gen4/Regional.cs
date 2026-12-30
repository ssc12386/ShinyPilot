using System;
using System.Linq;
using System.Collections.Generic;

sealed partial class StaticEncounter {
 static readonly Dictionary<string,StaticEncounter[]> versions=new Dictionary<string,StaticEncounter[]>();
 public static StaticEncounter Ruins(){
  return new StaticEncounter(Kind.Grass,201,315,0,"ruins","阿露福遗迹 · 地下大厅","Ruins of Alph","","");
 }
 public static StaticEncounter Park(int area,bool water=false){
  if(area<0||area>=Area4.Parks.Length)throw new ArgumentOutOfRangeException("area");
  return new StaticEncounter(water?Kind.Surf:Kind.Grass,area+1,357,0,"park","狩猎地带 · "+Area4.Parks[area],"Safari Zone","","");
 }
 public static StaticEncounter Marsh(int area){
  if(area<0||area>=6)throw new ArgumentOutOfRangeException("area");
  return new StaticEncounter(Kind.Grass,0,504+area,0,"marsh","大湿地","Great Marsh","","");
 }
 public static StaticEncounter[] GuideFor(Game4 game){
  var items=For(game);
  if(game.Johto)items=items.Concat(new[]{243,244}.Select(n=>new StaticEncounter(Kind.Roamer,n,217,40,"roamer",
   "烧焦塔 · 地下一层","Burned Tower · B1F","从楼梯向左走一至两格，在图示位置停下。可先在这里保存并重启，再用预约读档。工具向左触发首次放出，核对所选目标。",
   "Step one or two tiles west from the ladder before the first release. Read here to verify your selected roamer."))).ToArray();
  var delivery=new StaticEncounter(Kind.Delivery,0,game.Johto?157:4,0,"delivery",
   game.Johto?"桔梗市 · 友好商店":"祝庆市 · 友好商店",game.Johto?"Violet City · Poké Mart":"Jubilife City · Poké Mart",
   "队伍留一个空位。站在绿色制服的配送员面前，不要先按 A。选择「读取当前位置」，试领后会自动回退。",
   "Leave one party slot free. Face the courier before talking. Read the position to preview the delivery.");
  items=items.Concat(new[]{delivery}).ToArray();
  if(game.Johto)return items.Concat(new[]{new StaticEncounter(Kind.Roamer,game.Version==Edition.HeartGold?380:381,362,35,"roamer",
   "枯叶市 · 宝可梦同好会","Vermilion · Pokémon Fan Club","取回皮皮玩偶后不要出门。站在出口内侧一格面朝下，工具出门后自动与大吾对话。市内人物移动可能影响生成时机。",
   "After retrieving the doll, face down one step before the exit. The tool leaves the club and talks to Steven.")}).ToArray();
  return items.Concat(new[]{
   new StaticEncounter(Kind.Roamer,481,313,50,"roamer","心齐湖 · 心齐湖洞窟","Verity Cavern","解决枪之柱事件后，站在艾姆利多正下方，面朝它。请在对话前读取。","Face Mesprit in Verity Cavern before interacting."),
   new StaticEncounter(Kind.Roamer,488,261,50,"roamer","满月岛 · 森林深处","Fullmoon Island Forest","在满月岛面朝克雷色利亚，调查前读取。","Face Cresselia before interacting on Fullmoon Island.")
  }).Concat(ReleaseList.For(game).Where(n=>n>=144&&n<=146).Select(n=>new StaticEncounter(Kind.Roamer,n,82,60,"roamer","百代市 · 南侧民宅","Eterna City · South house",
   "取得全国图鉴并见过大木博士后，在百代市民宅面朝他。首次对话会共同放出三圣鸟，先指定一只核验。","Face Professor Oak before the first release. Choose one of the three birds to verify."))).ToArray();
 }
 public static StaticEncounter[] For(Game4 game){
  if(game==null||game.Version==Edition.Platinum)return All;
  lock(versions){
   StaticEncounter[] list;
   if(!versions.TryGetValue(game.Code,out list))versions[game.Code]=list=Build(game).ToArray();
   return list;
  }
 }
 static StaticEncounter Gift(int species,int map,int level,string place,string hint,bool egg=false,string group="gift"){
  return new StaticEncounter(Kind.Gift,species,map,level,group,place,place,hint,hint,egg);
 }
 static StaticEncounter Change(StaticEncounter c,int lv,string place=null,string hint=null,int map=-1){
  return new StaticEncounter(c.Mode,c.Species,map<0?c.Map:map,lv,c.Group,place??c.place,place??c.placeEn,hint??c.step,hint??c.stepEn,c.Egg);
 }
 static IEnumerable<StaticEncounter> Build(Game4 game){
  var list=game.Johto?Johto(game):Sinnoh(game);
  foreach(var t in list)yield return t;
  foreach(var t in All.Where(x=>x.Group=="fossil"))
   yield return game.Johto?Change(t,20,"深灰市 · 深灰科学博物馆",game.Jp?"站在研究员正上方，面朝下，队伍留一格。选择种类后读取，工具会交付化石、出入博物馆并试领。":"请先复原化石，再面对研究员读取，队伍留一格。",471):t;
  foreach(var t in All.Where(x=>x.Auto))yield return t;
 }
 static IEnumerable<StaticEncounter> Sinnoh(Game4 game){
  foreach(var c in All){
   if(c.Mode==Kind.Starter)yield return Change(c,5,"心齐湖 · 公文包","公文包打开后，看到三枚精灵球和下方的白色对话框时停手。不要再按 A，点击「读取当前位置」。",311);
   else if(c.Auto||c.Group=="fossil")continue;
   else switch(c.Species){
    case 425:yield return Change(c,22);break;
    case 479:yield return Change(c,15,null,"获得全国图鉴后，在夜间面朝二楼电视。");break;
    case 442:case 447:case 493:yield return c;break;
    case 480:case 482:yield return Change(c,50,null,"完成枪之柱剧情，进入湖心洞窟，站到目标面前。");break;
    case 487:if(!c.Origin)yield return Change(c,70,null,"取得全国图鉴后，前往归途洞窟最深处，面朝骑拉帝纳。");break;
    case 483:case 484:
     if((c.Species==483)==(game.Version==Edition.Diamond))
      yield return Change(c,47,"天冠山 · 枪之柱","完成银河队剧情后向前走，等白色对话框里出现"+Dex.Name(c.Species)+"的叫声。停在这一页，按 A 前读取。",220);
     break;
    case 485:case 486:yield return Change(c,70);break;
    case 133:yield return Change(c,5,null,"取得全国图鉴后，队伍留空位，面朝水木。");break;
    case 491:case 492:yield return Change(c,c.Species==491?40:30,null,"钻石／珍珠未正式配信对应活动道具。仅限已可进入并触发事件的存档，面朝目标。");break;
   }
  }
  yield return Gift(440,86,1,"家缘市 · 旅行者","队伍留空位，面对送蛋的旅行者。",true);
 }
 static StaticEncounter K(int id,int map,int level,string place,string steps,bool special=false){
  return Battle(id,map,level,special?"event":"battle",place,place,steps,steps);
 }
 static IEnumerable<StaticEncounter> Johto(Game4 game){
  bool gold=game.Version==Edition.HeartGold;
  foreach(var id in new[]{152,155,158})
   yield return new StaticEncounter(Kind.Starter,id,61,5,"starter","若叶镇 · 空木研究所","New Bark · Elm’s Lab","站在装置正下方，面朝上。先在游戏内保存，重新打开该存档，读取后可选「预约读档」筛选闪光。","Face the starter machine before examining it.");
  foreach(var id in new[]{1,4,7})
   yield return Gift(id,505,5,"真新镇 · 大木研究所","击败赤红并与大木博士对话后，面朝"+(id==1?"最右侧":id==4?"最左侧":"中间")+"的精灵球，队伍留一个空位。",false,"starter");
  foreach(var id in new[]{252,255,258})
   yield return Gift(id,402,5,"金黄市 · 西尔佛公司",game.Jp?"面朝大吾，在开始对话前读取。工具将选择"+(id==252?"绿色":id==255?"红色":"蓝色")+"。":"和大吾对话，选择"+(id==252?"绿色":id==255?"红色":"蓝色")+"。等他说出要送的宝可梦名字，先别按 A。",false,"starter");
  yield return K(250,340,gold?45:70,"铃铛塔 · 顶层","完成凤王登场剧情后面朝凤王。正中央楼梯口向上三格内也可自动靠近。");
  yield return K(249,244,gold?70:45,"漩涡岛 · 洛奇亚所在洞窟","完成登场剧情后，在水面面朝洛奇亚。");
  yield return K(245,29,40,"25 号道路","完成水君追踪剧情，站在水君面前，互动前读取。");
  yield return K(245,217,40,"烧焦塔 · 地下一层","未捕获并再次进入名人堂后，在地下室面朝重新出现的水君。");
  yield return K(144,456,50,"双子岛 · 地下四层","在洞窟深处面朝急冻鸟。");
  yield return K(145,18,50,"10 号道路 · 发电厂外","集齐 16 枚徽章，面朝发电厂门外的闪电鸟。");
  yield return K(146,462,50,"白银山 · 火焰鸟房间","深入白银山洞窟，站到火焰鸟面前。");
  yield return K(150,451,70,"华蓝洞窟 · 地下一层","集齐 16 枚徽章后，面朝超梦。");
  yield return K(gold?381:380,51,40,"深灰市 · 博物馆外","需要谜之水晶活动。在馆外面朝目标，互动前读取。",true);
  yield return K(gold?382:383,gold?525:524,50,"埋藏之塔",gold?"带上蓝色宝珠，站到盖欧卡面前。":"带上朱红色宝珠，站到固拉多面前。");
  yield return K(384,526,50,"埋藏之塔","取得翠绿宝珠后，面朝烈空坐。");
  yield return K(185,40,20,"36 号道路","带上杰尼龟喷壶，面对挡路的树才怪，调查前读取。");
  yield return K(130,88,30,"愤怒之湖","冲浪至红色暴鲤龙面前。该事件必定闪光，可筛选性格和个体值。");
  yield return K(131,154,20,"互连洞 · 地下二层","周五在水面上靠近并面朝拉普拉斯。");
  yield return K(101,248,23,"火箭队基地 · 地下二层","面朝为发电机供电的顽皮雷弹，开战前读取。");
  yield return K(143,19,50,"11 号道路",game.Jp?"取得收音机卡、恢复供电并领取扩充卡后，关闭菜单，面朝卡比兽。工具会自动调到宝可梦之笛频道。":"用宝可齿轮播放宝可梦之笛后，面朝卡比兽。");
  foreach(int id in new[]{100,74,109})
   yield return K(id,247,id==100?23:21,"火箭队基地 · 地下一层","站在对应陷阱的正下方一格，朝上。工具向上走一步，试遇不符会回退。");
  yield return Gift(133,203,5,"满金市 · 正辉家","先在缘朱市见过正辉，再到他家面朝他。");
  yield return Gift(147,288,15,"龙穴 · 龙之祠","完成长老的考验，领取迷你龙前读取。");
  yield return Gift(236,252,10,"擂钵山 · 地下一层","击败空手道王后，面朝他，在交付前读取。");
  yield return Gift(72,236,15,"湛蓝市 · 宝可梦中心","仅在满足防止滞留岛上的赠送条件时可领取。");
  yield return Gift(175,157,1,"桔梗市 · 友好商店","取得第一枚徽章后，面朝空木博士的助手。",true);
  foreach(var n in new[]{179,194,218})yield return Gift(n,158,1,"桔梗市 · 宝可梦中心",game.Jp?"请面朝电脑旁边的暗语赠蛋人，不要先对话。工具根据训练家编号自动填写两组暗语。":"与电脑旁的赠蛋人交谈，输入对应暗语。看到「You take good care of it!」时先别按 A。",true);
  foreach(var n in new[]{63,gold?23:27,147})yield return Gift(n,game.Jp?183:536,15,"满金市 · 游戏城",game.Jp?"站在奖品柜台前，不要先按 A。工具会检查代币并选择奖品。":"准备足够代币。和右边两位男士中靠左的一位对话，选好奖品，在确认兑换前读取。",false,"prize");
  foreach(var n in new[]{122,133,137})yield return Gift(n,382,15,"玉虹市 · 游戏城奖品",game.Jp?"站在奖品柜台前，不要先按 A。工具会检查代币并选择奖品。":"进入游戏城旁的奖品屋，和右侧柜台的店员对话。选好奖品，在确认兑换前读取。",false,"prize");
  foreach(var n in new[]{483,484,487})yield return Gift(n,522,1,"神都遗迹 · 三幻舞台",game.Jp?"首次需能触发剧情的阿尔宙斯。竹兰引导后，队伍只带它。站在所选法阵正下方一格，朝上保存并重新读档。点读取后，工具会走一步并等待确认选项。":"需已开启阿尔宙斯剧情。选择对应法阵，在确认前读取。",false,"event");
  if(game.Jp)foreach(var n in new[]{483,484,487})yield return Gift(n,521,1,"神都遗迹 · 门外出发","仅适用于已完成引导的门外存档。站在入口外一格，面朝上，队伍仅带阿尔宙斯。首次剧情请用场内法阵，不用退回门外。",false,"event");
 }
}
