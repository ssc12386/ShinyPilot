using System;
using System.Collections.Generic;
using System.Linq;

partial class Route {
 public int V,Number,Task;
 public string Kind,Place,Level;
 public bool Locked;
 public bool Legendary{get{return Task==1&&(Number>=144&&Number<=146||Number==150||Number>=243&&Number<=245||Number==249||Number==250||Number>=377&&Number<=386||Number>=480&&Number<=488||Number>=638&&Number<=646||Number>=716&&Number<=718);}}
 public int Priority{get{return Live?0:Legendary?1:Kind=="定点"||Kind=="隐形定点"?2:Kind=="御三家"?3:Kind=="化石复活"?5:Kind=="游戏内交换"?7:Kind=="垃圾桶"?6:4;}}
 public bool Chain{get{return Kind=="连锁钓鱼"||Kind=="宝可追踪"||Kind=="图鉴导航";}}
 public bool KalosStarter{get{return V<2&&Task==1&&Kind=="御三家"&&(Number==650||Number==653||Number==656);}}
 public static readonly Route ScentGroup=new Route{Task=0,Kind="群战",V=2,Place=ScentMap.Auto};
 static readonly Route RubyGroup=new Route{Task=0,Kind="群战",V=3,Place=ScentMap.Auto};
 static readonly Route[] Groups={new Route{Task=0,Kind="群战",V=0,Place=ScentMap.Auto},new Route{Task=0,Kind="群战",V=1,Place=ScentMap.Auto},ScentGroup,RubyGroup};
 public static Route Horde(int version){return Groups[version];}
 public bool Scent{get{return Task==0&&Kind=="群战"&&!Locked;}}
 public bool CanRead{get{return Task==2||Live||Scent||Calibrate;}}
 public bool Live{get{return KalosStarter||Task==3||V>=2&&Kind=="御三家"&&new[]{252,255,258}.Contains(Number);}}
 public static string MethodLabel(string kind){return kind=="突袭"?"鸟影突袭":kind;}
 public string DisplayKind{get{return MethodLabel(Kind);}}
 public string Title{get{return Task==3?"表里 ID":Scent&&Number==0?"本次群战":Number==0?Kind:DB.Name(Number);}}
 public string Status{get{return Locked?"锁闪":Scent||Calibrate?"现场校准":Live?"可准确预测¹":Kind=="连锁钓鱼"||Kind=="图鉴导航"||Kind=="朋友狩猎"?"概率辅助":Kind=="宝可追踪"?"条件推算":Task==2?"自动孵蛋":"尚未验证";}}
 public override string ToString(){return (Number>0?Title+(Bin?" "+Level+" 级":"")+"   ·   ":"")+DisplayKind+"   /   "+Place+(Locked?"    [锁闪]":"");}
 public string Reason{get{return DB.Titles[V]+" · "+Place+" · "+Kind+"的"+Title+"锁闪，不能选择为闪光目标。其他来源请查站位总表。";}}
 public string Hint{
   get{
    if(FromField||WaterScent||Smash||Berry)return TrialHint;
    if(KalosStarter)return "美川镇和伙伴们坐到桌边，点下屏"+(Number==650?"左边":Number==653?"中间":"右边")+"的球选"+Title+"，再按一次 X。停在 YES / はい，先别确认。";
    if(Task==1&&!Live){
       var scene=StationScene.For(this);
       return scene!=null&&scene.DualScreen?scene.Note:Position();
    }
    if(Locked)return Reason;
    if(Task==3)return V>=2?"填表 ID、里 ID 或两项都填，点「开始刷取」。留空或勾「不限」的编号由游戏生成。两项都留空时可先列出 ID，再手选目标。":"选好语言、性别和形象，输入名字，点「开始刷取」。手动操作时，确认名字后停在博士称赞名字的对话，再点「读取当前位置」。";
    if(Task==2)return (Nursery.NeedsIncense(Number)?"需对应薰香。":"")+"在"+Place+"寄放屋外，步行站在领蛋人正下方一格。建议队伍留两格，先别对话。";
    if(Scent)return (Place==ScentMap.Auto?"在地图上点「读取当前位置」查看群战种类。":"此处可能出现"+ScentMap.SpeciesList(V,ScentMap.Area(Place))+"。")+"要算闪光帧，先让红框停在甜甜香气（あまいかおり / Sweet Scent），别确认，再点读取。";
    if(Live)return "101号道路面向地上的背包，按 X 打开。下屏点"+Title+"，按一次 X。停在 YES / はい，先别确认。";
    switch(Kind){
     case "连锁钓鱼":return "面向靠岩石的水面，保持原地和朝向。连续成功钓起才计数，漏竿、过早收竿或移动时暂停。";
     case "宝可追踪":return "先击倒或捕获首只，确认已起链。留在大片草地中央，打开背包，记录队伍和连锁数。勿踩边界或空草。";
     case "图鉴导航":case "剧情导航":return "到目标地图，打开下屏图鉴导航，停在搜寻前。出现目标后轻推摇杆潜行，避免跑步惊走。";
     case "灌木突袭":return "沿道路观察两侧灌木，等灌木摇动，停在靠近范围外。";
     case "落影突袭":return "找准洞顶投下的深色圆影，停在阴影边缘外，先别踩进去。";
     case "沙土突袭":return "留在沙地空处观察移动的土堆。靠近时先停下，移动可能触发遭遇。";
     case "突袭":return "在室外留意俯冲鸟影，停在阴影边缘，避免提前触发。";
     case "隐形定点":return "持有得文侦测镜，面向挡路的隐形目标，停在使用道具前。剧情点需等大吾演示。";
     case "冲浪":return "在所选区域水面停稳，远离岸边和地图出口。先别移动。";
     case "碎岩":return "正对可击碎的小岩石，确认能交互，停在使用碎岩前。";
     case "朋友狩猎":return "进入已解锁且有该种类的朋友狩猎区，在草地内停稳，先核实朋友栏位。";
     case "翱翔":return "在高空对准目标鸟影，留出接近距离，先不要接触。";
     case "御三家":return "推进到对应的领取剧情，选中目标，停在领取确认前。先别继续对话。";
     case "化石复活":return "交付对应化石，队伍留空，回来后面向复活人员，在领取前停手。";
     case "赠送":case "剧情赠送":case "赠送蛋":return "队伍留空，面向赠送者。停在最后一次领取确认前，避免提前生成。";
     case "无限船票":return "需持有无限船票。在南方孤岛与目标互动，停在叫声气泡和红箭头，别再确认。";
     case "幻之地点":return "先核对队伍、日期及幻之地点的出现条件，面向入口或圆环，停在触发前。";
     case "垃圾桶":return "找到正在晃动的垃圾桶，面向它，不要按 A。";
     case "定点":return "对准目标正面，确认画面里只有该交互对象。剧情触发型停在进入触发区之前。";
    }
    if(Kind.EndsWith("钓竿"))return "面向可钓鱼的水面，选好"+Kind+"，停在抛竿之前。";
    return "在"+Place+"的目标区域停稳，核对地形和遭遇方法。先别移动或触发战斗。";
   }
 }
 public string Instructions{get{
   string more="";
   if(Locked)return Hint+"\r\n\r\n"+(Task==1?Reason:"");
   if(Kind=="连锁钓鱼")return TrialHint+" 每次只钓一竿，保留战斗。请自行处理对手，并在连锁助手核对计数。";
   if(Calibrate)return TrialHint+"\r\n\r\n先点「读取当前位置」。将用正常游戏输入试测一次，核对生成过程后恢复读取点，供你筛选、选帧和开始刷取。遇到闪光或结果不确定会保留现场。"+(Walking?"只计算本次实测路线遇到的种类。请避开门、台阶、剧情和训练家。":"");
   if(Scent)return Hint+"\r\n\r\n在队伍中选会甜甜香气的宝可梦，再选「わざをつかう / USE A MOVE」。识别日语或英语招式后才会试按、核对五只并返回菜单。选一行后点「开始刷取」。\r\n\r\n遇到任意闪光或现场不明就暂停。地点下拉框仅供预览，读到的实际地图优先。";
   if(Task==2)return Hint+"\r\n\r\n也可以停在领蛋问题的「はい / Yes」上。点「读取当前位置」，工具会核对现场双亲，在必要时先走步等蛋、试领并还原。\r\n\r\n同语且无闪耀护符时先找当前蛋的闪光帧。若性格等条件不符，会先选下一颗的属性，等它生成后再定位 PID。异语或有闪耀护符时优先保护已固定的闪光蛋，其他情况按下一颗选帧。\r\n\r\n选择下一颗会把首蛋一并领进队伍。请先将已有的蛋放入电脑。可关闭「领到后自动孵化」，由你自己走步。命中后请在游戏里保存。";
   if(Task==3&&V<2)return Hint+"\r\n\r\n会试跑并返回原画面。+0 是立即确认可得的编号，其他行按开场乱数推进。越远越慢，部分位置会跳过。游戏内保存后可导出。";
   if(Live)more=Task==3?"+0 表示直接确认。最大重选次数默认 300000，搜索和自动刷取共用这个范围。重输次数越多，等待越久。命中后点「继续游戏」，正常保存后可导出。":KalosStarter?"使用 X／Y 日语或英语原版，初次领取时队伍应为空。上屏核对名字，下屏选中 YES / はい。点「读取当前位置」后会试按确认，核对队员并回到读取点。遇到闪光会直接暂停。":"使用丰缘原版日语或英语游戏。读取会试按确认，核对后回到读取点。选一行开始，战斗交由你接手。";
   var shot=Task==1?StationScene.For(this):null;
   if(shot!=null&&shot.PositionOnly)return Hint+"\r\n\r\n本图仅核对位置，未确认目标的最后一步，请手动操作。";
   if(!Live&&shot!=null&&shot.DualScreen)
      return Hint+"\r\n\r\n本机已核对停手画面和之后的结果。乱数预测和自动执行尚未验证，请手动操作。";
   return Hint+"\r\n\r\n"+more+(Live||Locked?"":"\r\n\r\n仅提供站位或辅助。此来源尚未通过实机流程核对，自动执行关闭。");
 }}
 static readonly HashSet<string> wildMethods=new HashSet<string>("草丛 洞穴 突袭 树果摇动 灌木突袭 落影突袭 沙土突袭 图鉴导航 群战 高草丛 紫花丛 红花丛 黄花丛 骑乘 碎岩 冲浪 沼泽 破旧钓竿 好钓竿 厉害钓竿 朋友狩猎 区域记录 翱翔 剧情首遇 剧情导航".Split(),StringComparer.Ordinal);
 static bool Wild(string type){return wildMethods.Contains(type);}
#if SIX_DESK
 public static readonly List<Route> All=DeskCatalog6.Routes(Load);
#else
 public static readonly List<Route> All=Load();
#endif
 static List<Route> Load(){
    var all=new List<Route>();
    var hatches=Nursery.Hatches().ToArray();
    foreach(var line in DB.Lines("routes.tsv")){
       var f=line.Split('\t');int v=Array.IndexOf(DB.Games,f[0]);
       var r=new Route{V=v,Number=int.Parse(f[1]),Kind=f[2],Place=f[3],Level=f[4],Locked=f[5]=="锁闪",Task=Wild(f[2])?0:1};all.Add(r);
       string extra=null;
       if(r.Kind.EndsWith("钓竿"))extra="连锁钓鱼";
       if(v<2&&"草丛 红花丛 黄花丛 紫花丛".Split().Contains(r.Kind))extra="宝可追踪";
       if(v>=2&&"草丛 洞穴 高草丛 冲浪".Split().Contains(r.Kind))extra="图鉴导航";
       if(extra!=null)all.Add(new Route{V=v,Number=r.Number,Kind=extra,Place=r.Place+" · "+r.Kind});
    }
    for(int v=0;v<4;v++){
       all.Add(new Route{V=v,Task=0,Kind="水面甜甜香气",Place="冲浪中"});
       all.Add(new Route{V=v,Task=3,Kind="表里 ID",Place="新游戏开场"});
       all.Add(new Route{V=v,Task=2,Kind="孵蛋",Place=v<2?"7号道路":"117号道路"});
       foreach(int id in hatches){
          all.Add(new Route{V=v,Number=id,Task=2,Kind="孵蛋",Place=v<2?"7号道路":"117号道路",Level="1"});
          if(v>=2)all.Add(new Route{V=v,Number=id,Task=2,Kind="孵蛋",Place="对战度假地",Level="1"});
       }
       if(v>=2)all.Add(new Route{V=v,Task=2,Kind="孵蛋",Place="对战度假地"});
    }
    return all.GroupBy(r=>new{r.V,r.Number,r.Place,r.Kind,r.Level,r.Locked}).Select(g=>g.First()).ToList();
 }
 public bool Match(string q){
    return q.Length==0||Number.ToString("D3")==q.TrimStart('#').PadLeft(3,'0')||
      (Title+" "+DB.Dex[Number][1]+" "+DB.Dex[Number][2]+" "+DisplayKind+" "+Place+" "+(Kind=="群战"?"甜甜香气 蜂蜜":"")+(Legendary?" 传说 神兽 ":"")+Status).IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0;
 }
}
