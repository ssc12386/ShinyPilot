using System;
using System.Linq;
using System.Collections.Generic;

// Trigger and prerequisites belong to one acquisition method, not just to the species.
partial class Route {
 public bool Battle{get{return Task==1&&(Kind=="定点"||Kind=="隐形定点"||Kind=="幻之地点"||Kind=="无限船票"||Kind=="垃圾桶"||Kind=="游走后定点");}}
 static readonly Dictionary<int,string> Fossils=new Dictionary<int,string>{
   {138,"贝壳化石"},{140,"甲壳化石"},{142,"秘密琥珀"},{345,"根状化石"},{347,"爪子化石"},
   {408,"头盖化石"},{410,"盾甲化石"},{564,"背盖化石"},{566,"羽毛化石"},{696,"颚之化石"},{698,"鳍之化石"}
 };
 internal string SoaringGuide{get{return Position()+(Number==645?"若先遇到其他目标，请先移出飘浮泡泡。":"");}}
 string Position(){
   if(Kind=="游戏内交换"){
      string location;
      switch(Number){
        case 650:case 653:case 656:
          location="初始选"+(Number==650?"火狐狸":Number==653?"呱呱泡蛙":"哈力栗")+"。通关后在朝香镇家门口找莎娜，用任意宝可梦交换。";break;
        case 83:location="白檀市喷泉西侧屋内，找登山男用掘掘兔交换。";break;
        case 208:location="遥香市宝可梦中心内，找左侧的紫发男子用爱心鱼交换。";break;
        case 625:location="映雪市西北民居里，找女主人用胖丁交换。";break;
        case 280:location="通关后到密阿雷市南侧的咖啡馆，找卡露妮用任意宝可梦交换。";break;
        case 129:location="在卡洛斯各地旅馆多次遇到登山男后，用暴鲤龙交换。";break;
        case 133:location="在卡洛斯各地旅馆多次遇到女仆后，用任意宝可梦交换。";break;
        case 296:location="卡那兹市道馆东侧屋内，找小男孩用懒人獭交换。";break;
        case 300:location="茵郁市西北树屋里，找正电拍拍旁的女孩用晃晃斑交换。";break;
        case 222:location="暮水镇南侧中间的房子，找桌旁女孩用美丽花交换。";break;
        default:location="到"+Place+"找交换对象。";break;
      }
      return location+"停在答应交换前。此来源锁闪。";
   }
   if(Kind=="化石复活")return "携带"+Fossils[Number]+"到"+(V<2?"古香镇化石研究所的柜台":"卡那兹市得文公司二楼左下角的柜台")+"，队伍留空位。面向研究员，交出化石前先停下。";
   if(Kind=="御三家"){
      if(V<2)return Number<10?"在密阿雷市研究所打赢布拉塔诺博士。选中"+Title+"，停在确认领取前。":"在美川镇找伙伴，停在伙伴选择画面。选中"+Title+"，先别确认。";
      string unlock=Number<200?"首次登入名人堂并见过希嘉娜后":Number>=495?"完成 Episode Δ 且已领城都伙伴后":"第二次登入名人堂且已领合众伙伴后";
      return unlock+"，从家中出门，前往 101 号道路。在博士的背包里选中"+Title+"，先别确认。";
   }
   if(Kind=="垃圾桶"){
     string when=Number==479?"周二":Number==354?"周四":"";
     return when+"到"+Place+"找正在晃动的垃圾桶。正对桶身，先别交互。可能只有道具。";
   }
   if(Kind=="隐形定点"){
     if(Place.EndsWith("剧情"))return "木桥上答应大吾，等变隐龙现身。停在 The startled Pokémon attacked!（おどろいて おそいかかってきた！）的红箭头，别再按 X。";
     if(Place.EndsWith("迷宫"))return "120 号道路长草迷宫，找东端有灌木的横向小路。此处尚未触发。遇到变隐龙后，对照攻击台词和右下红箭头停手。";
     string landmark=Place.EndsWith("栏杆")?"119 号道路水边的自行车栏杆":Place.EndsWith("楼梯")?"120 号道路北湖边的楼梯下端":"120 号道路长草迷宫西北侧，东端有秘密基地灌木的横向小路西端";
     return "找到"+landmark+"。使用得文侦测镜后，停在 The startled Pokémon attacked! 的红箭头。";
   }
   if(Kind=="游走后定点")return "初始伙伴须为"+(Number==144?"哈力栗":Number==145?"火狐狸":"呱呱泡蛙")+"。通关后多次遭遇游走个体，等它进入海神之穴。在洞口停下，别走向中央。此处锁闪。";
   if(Kind=="无限船票")return "持无限船票，由千里带到南方孤岛。与"+Title+"互动，停在白色叫声气泡（"+(Number==380?"ひゅああーん！ / Hyahhn!":"しゅわーん！ / Shwahn!")+"）和红箭头，先别确认。";
   if(Kind=="剧情赠送")return "大吾带你上岛前请留一个队伍空位。剧情战后，停在"+Title+"加入队伍（手持ちに 加わった！ / てもちに くわわった！ / joined your team!）这句的红箭头，别再按确认。无需无限船票。";
   switch(Number){
     case 25:return "首次参加华丽大赛，回到大厅被工作人员叫住时先别继续对话。换装皮卡丘锁闪。";
     case 131:return "持有娑罗道馆徽章，队伍留空位。到 12 号道路靠近娑罗市的一侧，面向赠送者，先别对话。";
     case 143:return "取得宝可梦之笛后，停在 7 号道路桥边，唤醒前不要对话。桥上的这只锁闪。";
     case 448:return "精练之塔顶与可尔妮对战结束，停在询问是否带走路卡利欧的对话。剧情赠送锁闪。";
     case 150:return "登入名人堂后进入宝可梦村的无名洞窟。靠近超梦前停下，这只锁闪。";
     case 716:case 717:return "闪焰队秘密基地剧情中，进入传说宝可梦的触发区前停下。该版本剧情个体锁闪。";
     case 718:return "登入名人堂后前往终结洞窟最深处。正对目标，先别互动。这只锁闪。";
     case 100:return "新紫堇里的部分道具球是霹雳电球。正对地上的球，在捡取前停下。";
     case 101:return "到"+Place+"首领房间。四颗球中，"+(V==2?"左上和右下":"右上和左下")+"是顽皮雷弹。面向其中一颗，先别捡。";
     case 175:return "完成原始回归剧情，队伍留空位，找釜炎镇温泉旁的老婆婆。询问是否接过第二颗蛋时停在「是」，别确认。";
     case 360:return "队伍留空位，找釜炎镇温泉旁的老婆婆。询问是否接过第一颗蛋时停在「是」，别确认。";
     case 319:case 323:return "完成 Episode Δ 后到对战度假地右侧海滩小屋。看完剧情后再来，面向"+(Number==319?"海洋队":"熔岩队")+"成员，先别对话。";
     case 351:return "队伍留空位。天气研究所二楼剧情战后，停在收到飘浮泡泡的提示（received Castform!）和红箭头，别再按 X。";
     case 352:return V>=2&&Level=="40"?"完成原始回归剧情后，在釜炎镇女汤找到挡路的位置，停在使用得文侦测镜前。":"完成 Episode Δ 后到绿岭宇宙中心一楼，面向宇航员立牌后方的变隐龙，先别触发。";
     case 374:return "完成 Episode Δ 后去绿岭市大吾家。队伍留空位，面向桌上的精灵球，先别领取。";
     case 377:return "解开布告石室封印，再解开沙漠遗迹的盲文机关。进入内室，面向雷吉洛克，先别互动。";
     case 378:return "解除封印后到 105 号水路的小岛洞穴。读完盲文静候两分钟，进入内室，在目标面前停下。";
     case 379:return "解开布告石室封印，进入 120 号道路古代坟墓并解开机关。面向雷吉斯奇鲁停手。";
     case 486:return "白天带齐三神柱，雷吉艾斯需有昵称并携带冰系指定道具，如不融冰。在洞穴内室中央前停下。";
     case 382:case 383:return "进入觉醒神殿最深处，停在乘上"+Title+"前。此版本的原始回归战锁闪。";
     case 384:return "Episode Δ 期间登上天空之柱。走向顶层的希嘉娜前先停下，剧情烈空坐锁闪。";
     case 386:return Place.Contains("再战")?"首次未捕获时，再次登入名人堂后到天空之柱顶层。接近目标前先停下，再战同样锁闪。":"天空之柱顶，烈空坐学会画龙点睛后先别继续。之后与希嘉娜的对战和宇宙剧情连续触发，此战锁闪。";
     case 442:return "完成原始回归剧情后到海紫堇走廊东南房间，靠近左上角书架。看到被注视的提示后，先别打开菜单或存档。";
     case 485:return "完成原始回归剧情，进入天旱石窟最深处。面向传送圆环，先别触碰。";
     case 249:return "将海紫堇的探测器交给凯那市的馆长换取海声铃铛。潜水进入控制室，面向控制台的圆环停下。";
     case 250:return "将海紫堇的探测器交给凯那市的馆长换取透明铃铛。沿上层向西的横梁走到尽头，先别触碰圆环。";
     case 243:case 244:case 245:return "队伍带凤王或洛奇亚，在每小时第 "+(Number==243?"00–19":Number==244?"20–39":"40–59")+" 分钟降落原始森林。调查圆环，停在「是」，别确认。";
     case 480:case 481:case 482:return "带三只满亲密度的宝可梦，在 "+(Number==480?"20:00–20:59":Number==481?"04:00–19:59":"21:00–次日 03:59")+" 进入未知洞窟，面向圆环停下。";
     case 483:case 484:return "带齐由克希、艾姆利多和亚克诺姆，从武斗镇起飞。靠近空中裂缝，询问是否进入时停在「是」，别确认。";
     case 487:return "带齐帝牙卢卡和帕路奇亚，从武斗镇起飞。靠近空中裂缝，询问是否进入时停在「是」，别确认。";
     case 488:return "翱翔时确认当天出现弓形岛。登岛后面向圆环，先别互动。";
     case 638:case 639:case 640:return "带三只努力值总和各满 510 的宝可梦，"+(Number==638?"周三、五或日":Number==639?"周二或六":"周一或四")+"降落无名平原。调查北侧圆环，停在「是」，别确认。";
     case 641:case 642:return "带上飘浮泡泡，从茵郁市起飞。靠近雷云，询问是否进入时停在「是」，别确认。";
     case 645:return "带齐龙卷云和雷电云，从茵郁市起飞。靠近雷云，询问是否进入时停在「是」，别确认。";
     case 643:case 644:return "带一只 100 级宝可梦，翱翔到紫堇市东南的朦胧洞窟。进入洞内后面向圆环停下。";
     case 646:return "带齐莱希拉姆和捷克罗姆，翱翔到秋叶镇附近的歪曲洞穴。面向圆环，先别触碰。";
   }
   return "到"+Place+"核对剧情和交互对象，触发前停下。";
 }
 public string Missing(Save save){
   if(save==null||save.Player.V!=V||Task!=1||Locked)return "";
   if(Kind=="无限船票"&&!save.HasItem(726))return "存档中没有无限船票";
   if(Number==250&&!save.HasItem(474))return "存档中没有透明铃铛";
   if(Number==249&&!save.HasItem(503))return "存档中没有海声铃铛";
   if(Number>=243&&Number<=245&&!save.Party.Any(p=>p.Species==249||p.Species==250))return "存档队伍中缺少凤王或洛奇亚";
   int[] needed=null;
   switch(Number){
     case 486:needed=new[]{377,378,379};break;
     case 483:case 484:needed=new[]{480,481,482};break;
     case 487:needed=new[]{483,484};break;
     case 641:case 642:needed=new[]{351};break;
     case 645:needed=new[]{641,642};break;
     case 646:needed=new[]{643,644};break;
   }
   if(needed!=null){
     var lost=needed.Except(save.Party.Select(m=>m.Species)).Select(DB.Name).ToArray();
     if(lost.Length>0)return "存档队伍中缺少"+string.Join("、",lost);
   }
   return "";
 }
}
