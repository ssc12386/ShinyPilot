using System;
using System.Linq;

// CPUJ map IDs are the indices of the game's map headers. One encounter
// can have multiple locations, and several different gifts share one map.
sealed partial class StaticEncounter {
 public readonly Kind Mode;
 public readonly int Species,Map,Level;
 public readonly bool Egg;
 public readonly string Group;
 readonly string place,placeEn,step,stepEn;
 public bool Auto {get{return Species==0;}}
 public bool Origin {get{return Species==487&&(Map==582||Map==522||Map==521);}}
 public bool WalkUp {get{return Species==493;}}
 StaticEncounter(Kind mode,int species,int map,int level,string group,string zh,string en,string how,string howEn,bool egg=false){
  Mode=mode;Species=species;Map=map;Level=level;Group=group;place=zh;placeEn=en;step=how;stepEn=howEn;Egg=egg;
 }
 public string Place(bool en){return en?placeEn:place;}
 public string Steps(bool en){return en?stepEn:step;}
 public string Name(bool en){
  if(Mode==Kind.Delivery)return en?"Mystery Gift · Courier":"神秘礼物 · 配送员";
  if(Auto)return Mode==Kind.Fixed?(en?"Auto · Battle":"自动识别 · 固定战斗"):(en?"Auto · Gift":"自动识别 · 赠送");
  string name=DisplayDex.Name(Species,en);
  if(Species==245)return name+(Map==217?(en?" · Rematch":" · 再战"):(en?" · Route 25":" · 25号道路"));
  if(Map==522&&Mode==Kind.Gift)return name+(Species==487?(en?" · Origin":" · 起源"):"")+(en?" · Stage":" · 场内法阵");if(Map==521&&Mode==Kind.Gift)return name+(Species==487?(en?" · Origin":" · 起源"):"")+(en?" · Entrance":" · 门外出发");
  if(Species==487)return name+(Origin?(en?" · Origin":" · 起源"):(en?" · Altered":" · 别种"));
  if(WalkUp)return name+(en?" · Unreleased":" · 未配信");
  if(Egg)return name+(en?" Egg":"的蛋");
  if(Mode==Kind.Roamer)return name+(en?" · Roamer":" · 游走放出");
  if(Group=="prize")return name+(en?" · Prize":" · 奖品");
  if(Group=="fossil")return name+(en?" · Fossil":" · 化石");
  if(Mode==Kind.Gift)return name+(en?" · Gift":" · 赠送");
  return name;
 }
 public string Hint(bool en){
  return (Auto?"":Place(en)+(en?"   ":"　"))+Steps(en);
 }
 public void RequireMap(int map){
  if(Group=="marsh")Pilot.Require(Map==map,"请先到大湿地 "+(Map-503)+" 区再截取上屏。");
  else if(!Auto)Pilot.Require(Map==map,"所选"+Name(false)+"的地点是"+place+"。当前地图不符，未触发对话或战斗。");
 }
 public void RequireMatch(StarterTarget actual){
  Pilot.Require(actual.Species==Species&&actual.Egg==Egg&&(Species!=487||actual.Form==(Origin?1:0)),
   "所选目标是"+Name(false)+"，实际读到"+actual.Name+"。已回退，请核对地点和触发条件。");
 }
 public static StaticEncounter Find(Kind mode,int species,int map,Game4 game=null){
  return For(game).FirstOrDefault(x=>x.Mode==mode&&x.Species==species&&(x.Auto||x.Map==map));
 }
 static StaticEncounter Partner(int n){
  return new StaticEncounter(Kind.Starter,n,342,5,"starter","201 号道路","Route 201",
   "队伍为空时面朝未打开的公文包，不要按 A。","Face the unopened briefcase with an empty party. Do not press A.");
 }
 static StaticEncounter Battle(int n,int m,int lv,string group,string zh,string en,string hint,string hintEn){
  return new StaticEncounter(Kind.Fixed,n,m,lv,group,zh,en,hint,hintEn);
 }
 static StaticEncounter Fossil(int n,string item,string itemEn){
  return new StaticEncounter(Kind.Gift,n,59,20,"fossil","黑金市 · 黑金炭坑博物馆","Oreburgh Mining Museum",
   "白金请带上"+item+"并留一个队伍空位，站到柜台面朝研究员。读取时自动交付、出入并试领。钻石和珍珠请先复原再读取。",
   "Hand in the "+itemEn+", leave and return. With a free party slot, face the scientist before collecting the revived Pokémon.");
 }
 static StaticEncounter Giant(int n,string zh,string en){
  return Battle(n,n==377?592:n==378?590:588,30,"event",zh,en,
   "携带符合活动条件的雷吉奇卡斯，踩亮所有地板后面朝石像，调查前读取。",
   "Bring the event Regigigas. Light all the floor panels and face the statue before inspecting it.");
 }
 public static readonly StaticEncounter[] All={
  Partner(387),Partner(390),Partner(393),
  Battle(425,200,15,"battle","谷间发电厂 · 门外","Valley Windworks · Outside",
   "解决银河队事件后，周五在发电厂外面朝飘飘球。等它实际出现后再读取。",
   "After clearing Team Galactic, visit on Friday. Face Drifloon outside the building once it appears."),
  Battle(479,300,20,"battle","森之洋馆 · 二楼电视房","Old Chateau · TV room",
   "游戏内夜间进入二楼有电视的房间，面朝电视，调查前读取。",
   "At night, face the television in the upstairs room before examining it."),
  Battle(442,356,25,"battle","209 号道路 · 灵魂之塔","Route 209 · Hallowed Tower",
   "放入楔石并完成地下通道 32 次玩家交谈后，面朝塔，调查前读取。",
   "Insert the Odd Keystone and complete 32 player interactions underground. Face the tower before examining it."),
  Battle(480,319,50,"battle","睿智湖 · 睿智湖洞窟","Lake Acuity · Acuity Cavern",
   "完成毁坏的世界剧情后，进入湖心洞窟，紧邻由克希并面朝它。",
   "After the Distortion World story, enter the cavern and face Uxie from the adjacent tile."),
  Battle(482,316,50,"battle","立志湖 · 立志湖洞窟","Lake Valor · Valor Cavern",
   "完成毁坏的世界剧情后，进入湖心洞窟，紧邻亚克诺姆并面朝它。",
   "After the Distortion World story, enter the cavern and face Azelf from the adjacent tile."),
  Battle(487,582,47,"battle","毁坏的世界 · 骑拉帝纳所在平台","Distortion World · Final platform",
   "战胜赤日后，沿浮石向上走，等骑拉帝纳现身。关掉登场提示，在最前方的圆形浮石上面朝它，按 A 之前读取。",
   "After defeating Cyrus, face Origin Forme Giratina on the final platform before interacting."),
  Battle(487,270,47,"battle","归途洞窟 · 最深处","Turnback Cave · Final chamber",
   "此前没有捕获骑拉帝纳，等它在洞窟中出现后，面朝别种形态的骑拉帝纳。",
   "If Giratina was not caught earlier, face its Altered Forme when it appears in the final chamber."),
  Battle(483,584,70,"battle","枪之柱 · 蓝色时空裂缝","Spear Pillar · Blue portal",
   "取得全国图鉴和金刚宝珠，完成神和镇长老相关对话后，面朝蓝色裂缝。",
   "Obtain the National Pokédex and Adamant Orb, talk to the elder in Celestic Town, then face the blue portal."),
  Battle(484,585,70,"battle","枪之柱 · 粉色时空裂缝","Spear Pillar · Pink portal",
   "取得全国图鉴和白玉宝珠，完成长老对话。若蓝色裂缝在场，先完成该事件再重新进入。",
   "Obtain the National Pokédex and Lustrous Orb and speak to the elder. Resolve the blue portal first if present, then re-enter and face the pink portal."),
  Battle(485,265,50,"battle","严酷山 · 最深处","Stark Mountain · Inner chamber",
   "完成火山镇石剧情，再次进入最深处，面朝席多蓝恩。",
   "Finish the Magma Stone story, return to the innermost chamber and face Heatran."),
  Battle(486,283,1,"battle","雪峰神殿 · 地下五层","Snowpoint Temple · B5F",
   "队伍中同时带上雷吉洛克、雷吉艾斯和雷吉斯奇鲁，面朝中央石像。",
   "Bring Regirock, Regice and Registeel in your party. Face the central statue."),
  Giant(377,"228 号道路 · 岩山遗迹","Route 228 · Rock Peak Ruins"),
  Giant(378,"天冠山 · 冰山遗迹","Mt. Coronet · Iceberg Ruins"),
  Giant(379,"钢铁岛 · 黑金遗迹","Iron Island · Iron Ruins"),
  Battle(491,321,50,"event","新月岛 · 森林深处","Newmoon Island · Forest",
   "需要会员卡剧情。进入新月岛森林，在达克莱伊面前读取。",
   "Requires the Member Card event. Enter the forest and face Darkrai."),
  Battle(492,274,30,"event","花之乐园","Flower Paradise",
   "需要大木的信剧情。沿海上小径到达花之乐园，在谢米面前读取。",
   "Requires Oak’s Letter. Follow Seabreak Path to Flower Paradise and face Shaymin."),
  Battle(493,510,80,"event","初始之间 · 楼梯顶端","Hall of Origin · Top stair",
   "天界之笛未正式配信。仅限已能触发事件的存档。沿楼梯朝上，停在距平台触发线一步处，工具会上移一步。",
   "The Azure Flute was never distributed. Only for an already active event. Face north one step below the platform trigger. The tool will step up."),
  new StaticEncounter(Kind.Gift,133,115,20,"gift","家缘市 · 水木的家","Hearthome City · Bebe’s house",
   "队伍留一个空位，面朝水木，领取伊布前读取。","Leave a free party slot and face Bebe before accepting Eevee."),
  new StaticEncounter(Kind.Gift,137,147,25,"gift","帷幕市 · 宝可梦中心后方民宅","Veilstone City · Behind the Pokémon Center",
   "队伍留一个空位，面朝赠送多边兽的男子，对话前读取。","Leave a free party slot and face the man who offers Porygon."),
  new StaticEncounter(Kind.Gift,175,65,1,"gift","百代市 · 竹兰","Eterna City · Cynthia",
   "完成银河队大楼剧情。若之前未领蛋，空出一格队伍，面朝可再次交蛋的竹兰，按 A 前读取。",
   "After clearing the Galactic building, leave a party slot open. Read at Cynthia’s egg handoff when A continues the dialogue.",true),
  new StaticEncounter(Kind.Gift,447,293,1,"gift","钢铁岛 · 地下二层左侧房间","Iron Island · B2F left room",
   "与亚玄击败银河队。若之前因队满未领蛋，空出一格，面朝等待交蛋的亚玄，按 A 前读取。",
   "After defeating Team Galactic with Riley, leave a party slot open. Read when pressing A continues the egg handoff.",true),
  Fossil(138,"贝壳化石","Helix Fossil"),Fossil(140,"甲壳化石","Dome Fossil"),
  Fossil(142,"秘密琥珀","Old Amber"),Fossil(345,"根状化石","Root Fossil"),
  Fossil(347,"爪子化石","Claw Fossil"),Fossil(408,"头盖化石","Skull Fossil"),Fossil(410,"盾甲化石","Armor Fossil"),
  new StaticEncounter(Kind.Fixed,0,-1,0,"auto","固定战斗 · 自动识别","Static battle · Auto",
   "面朝已出现的固定目标，互动前读取。工具会根据地图和试遇结果识别目标。游走宝可梦在放出时生成。",
   "Face a stationary target. The map and trial encounter identify it. Roamers are generated on release."),
  new StaticEncounter(Kind.Gift,0,-1,0,"auto","赠送 · 自动识别","Gift · Auto",
   "队伍留一个空位，面朝赠送者，在可以按 A 领取前读取。仅限普通赠送、复原完成的化石和剧情赠送蛋。",
   "Leave an empty slot and face the giver. Supports regular gifts, revived fossils and story eggs.")
 };
}
