using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;

// Decode the first 32x32 frame only, directly from the active game's icon archive.
sealed class AreaIcons {
 readonly byte[] archive;
 readonly int count,data;
 static readonly byte[] palettes=Pilot.Resource("iconpalette");
 public AreaIcons(Pilot p){
  using(var reader=new BinaryReader(File.OpenRead(p.PathIn("game.nds")))){
   var stream=reader.BaseStream;
   stream.Position=72;long fat=reader.ReadUInt32(),size=reader.ReadUInt32();
   Pilot.Require(fat>=512&&size<=1048576&&fat+size<=stream.Length,"目录边界错误。");
   for(long pos=fat;pos<fat+size;pos+=8){
    stream.Position=pos;long start=reader.ReadUInt32(),stop=reader.ReadUInt32();
    if(stop>stream.Length||stop-start<500000||stop-start>700000)continue;
    stream.Position=start;if(reader.ReadUInt32()!=0x4352414E)continue;
    stream.Position=start+24;int n=reader.ReadInt32();
    if(n<501||n>560||reader.ReadUInt32()!=0||reader.ReadUInt32()!=552)continue;
    stream.Position=start;archive=reader.ReadBytes((int)(stop-start));
    int names=checked(16+Read(20));
    data=checked(names+Read(names+4)+8);count=n;
    if(Read(data-8)==0x46494D47&&Read(Entry(0,552))==0x4E434C52&&Read(Entry(8,1072))==0x4E434752)return;
   }
   throw new InvalidDataException("未能定位图标资源。");
  }
 }
 int Read(int at){
  if(at<0||at>archive.Length-4)throw new InvalidDataException("图标目录无效。");
  return BitConverter.ToInt32(archive,at);
 }
 int Entry(int n,int len){
  int at=28+n*8,x=Read(at);
  if(n<0||n>=count||x<0||data<0||x>archive.Length-data-len||Read(at+4)-x!=len)
   throw new InvalidDataException("图标长度不符。");
  return data+x;
 }
 public Bitmap ImageOf(int species){
  Pilot.Require(species>=1&&species<=493,"无效的图鉴编号。");
  int start=Entry(species+7,1072)+48,baseColor=Entry(0,552)+40+32*palettes[species];
  var colors=new Color[16];colors[0]=Color.Transparent;
  for(int i=1;i<16;i++){
   int c=BitConverter.ToUInt16(archive,baseColor+2*i);
   colors[i]=Color.FromArgb((c&31)*255/31,(c>>5&31)*255/31,(c>>10&31)*255/31);
  }
  var image=new Bitmap(32,32,PixelFormat.Format32bppArgb);
  for(int y=0;y<32;y++)for(int x=0;x<32;x++){
   int pixel=((y/8)*4+(x/8))*64+(y%8)*8+(x%8);
   image.SetPixel(x,y,colors[(archive[start+pixel/2]>>(4*(x&1)))&15]);
  }
  return image;
 }
}
partial class Window {
 // Build this once from the actual catalog, including rare characters
 // outside GB2312. Match spelling and initials independently of the names.
 static class Spelling {
  internal static readonly string[] Full=new string[494],Initials=new string[494];
  static Spelling(){
   var keys=("一yi 丁ding 七qi 三san 下xia 不bu 丑chou 丘qiu 东dong 丝si 丽li 乌wu 乐le 乙yi 九jiu 亚ya"
   +" 亮liang 人ren 仙xian 代dai 伊yi 优you 伦lun 佛fo 你ni 使shi 信xin 假jia 偶ou 催cui 傲ao 儿er"
   +" 光guang 克ke 兔tu 公gong 六liu 兰lan 兵bing 兹zi 兽shou 冰bing 冲chong 冻dong 凤feng 凯kai 击ji 刀dao"
   +" 利li 刺ci 力li 加jia 动dong 勃bo 勇yong 勒le 勾gou 化hua 北bei 匙shi 千qian 卡ka 卢lu 卷juan"
   +" 叉cha 双shuang 变bian 口kou 古gu 叭ba 可ke 台tai 叶ye 合he 吉ji 后hou 向xiang 君jun 吞tun 含han"
   +" 吼hou 呆dai 咒zhou 咕gu 咩mie 咪mi 咬yao 哈ha 响xiang 哑ya 哥ge 唇chun 啦la 喇la 喵miao 喷pen"
   +" 嘎ga 嘟du 嘴zui 噗pu 噪zao 固gu 图tu 圆yuan 圈quan 土tu 地di 坐zuo 坦tan 型xing 城cheng 基ji"
   +" 墙qiang 墨mo 士shi 壮zhuang 壳ke 壶hu 夕xi 多duo 夜ye 大da 天tian 太tai 头tou 奇qi 奈nai 女nv"
   +" 奶nai 妇fu 妖yao 妙miao 妞niu 姆mu 姐jie 娃wa 娜na 子zi 字zi 守shou 安an 宙zhou 宝bao 实shi"
   +" 宫gong 小xiao 尔er 尖jian 尼ni 尾wei 居ju 属shu 山shan 岩yan 巡xun 巨ju 巴ba 布bu 师shi 希xi"
   +" 帕pa 帝di 带dai 席xi 帽mao 幕mu 幸xing 幻huan 幼you 引yin 弟di 弹dan 影ying 彷pang 徨huang 心xin"
   +" 忍ren 快kuai 念nian 急ji 怨yuan 怪guai 恐kong 恩en 恰qia 惊jing 懒lan 战zhan 戴dai 手shou 才cai 托tuo"
   +" 护hu 拉la 拍pai 拳quan 拿na 掌zhang 摇yao 摩mo 斑ban 斗dou 斩zhan 斯si 施shi 无wu 日ri 时shi"
   +" 星xing 晃huang 普pu 暗an 暴bao 曼man 月yue 朗lang 朝chao 木mu 未wei 朵duo 杰jie 林lin 果guo 柏bai"
   +" 树shu 桂gui 桶tong 梦meng 梭suo 棉mian 棘ji 森sen 椰ye 榛zhen 槌chui 樱ying 橡xiang 欧ou 歌ge 正zheng"
   +" 母mu 毒du 比bi 毛mao 毽jian 水shui 沙sha 河he 沼zhao 法fa 泡pao 波bo 泥ni 泰tai 泳yong 洛luo"
   +" 派pai 浮fu 海hai 溜liu 溶rong 漠mo 潜qian 火huo 灯deng 灵ling 炎yan 炭tan 炮pao 烈lie 热re 焰yan"
   +" 然ran 煤mei 熊xiong 熔rong 燕yan 爆bao 爱ai 牙ya 牛niu 特te 犀xi 犬quan 狂kuang 狃niu 狗gou 狡jiao"
   +" 狩shou 独du 狮shi 狸li 狼lang 猎lie 猛meng 猪zhu 猫mao 猴hou 猾hua 猿yuan 獭ta 王wang 玛ma 珊shan"
   +" 珍zhen 珠zhu 班ban 球qiu 琴qin 瑙nao 瑚hu 瓢piao 瓦wa 甜tian 由you 甲jia 电dian 畏wei 白bai 百bai"
   +" 皇huang 皮pi 盆pen 盔kui 盖gai 直zhi 盾dun 眠mian 眼yan 知zhi 石shi 磁ci 祈qi 福fu 种zhong 秤cheng"
   +" 稚zhi 空kong 穿chuan 立li 章zhang 童tong 竺zhu 笠li 笼long 箭jian 箱xiang 篮lan 米mi 粉fen 糖tang 纳na"
   +" 纹wen 绅shen 结jie 绵mian 绿lv 罐guan 罗luo 羊yang 美mei 羞xiu 羽yu 翁weng 翅chi 翼yi 老lao 者zhe"
   +" 耳er 耿geng 聒guo 肯ken 胖pang 胡hu 脱tuo 腕wan 腾teng 腿tui 自zi 臭chou 舌she 舔tian 舞wu 良liang"
   +" 色se 艾ai 芭ba 花hua 芽ya 苗miao 苞bao 茧jian 茸rong 草cao 荧ying 莉li 莱lai 莲lian 菇gu 菊ju"
   +" 萤ying 落luo 葱cong 葵kui 蒂di 蓝lan 蔓man 蔷qiang 薇wei 藤teng 蘑mo 虫chong 虹hong 虾xia 蚁yi 蚊wen"
   +" 蚪dou 蛇she 蛋dan 蛙wa 蛛zhu 蛹yong 蛾e 蜂feng 蜓ting 蜗wo 蜜mi 蜥xi 蜴yi 蜻qing 蝌ke 蝎xie"
   +" 蝠fu 蝶die 螂lang 螯ao 螳tang 蟀shuai 蟹xie 袋dai 西xi 角jiao 触chu 诅zu 请qing 诺nuo 谢xie 象xiang"
   +" 豪hao 豹bao 貘mo 贝bei 负fu 贵gui 赫he 走zou 超chao 跃yue 路lu 跳tiao 边bian 达da 过guo 远yuan"
   +" 迷mi 通tong 速su 那na 郎lang 金jin 针zhen 钟zhong 钢gang 钳qian 钻zuan 铁tie 铃ling 铛dang 铜tong 锯ju"
   +" 镜jing 镰lian 长chang 闪shan 阳yang 阿a 陆lu 隆long 随sui 隐yin 雀que 雅ya 雨yu 雪xue 雳li 雷lei"
   +" 霏fei 霓ni 露lu 霸ba 霹pi 青qing 面mian 音yin 顽wan 顿dun 颚e 风feng 飘piao 飞fei 食shi 饭fan"
   +" 香xiang 马ma 驼tuo 骑qi 骨gu 骷ku 鬼gui 魂hun 魅mei 魔mo 鱼yu 鲁lu 鲤li 鲨sha 鲶nian 鲸jing"
   +" 鳄e 鳅qiu 鸟niao 鸡ji 鸥ou 鸦ya 鸭ya 鹰ying 鹿lu 麒qi 麟lin 黑hei 鼠shu 鼬you 鼻bi 龙long"
   +" 龟gui ２2").Split(' ').ToDictionary(v=>v[0],v=>v.Substring(1));
   for(int n=1;n<=493;n++){
    foreach(char c in Dex.Name(n)){
     string syllable;
     if(!keys.TryGetValue(c,out syllable))continue;
     Full[n]+=syllable;Initials[n]+=syllable[0];
    }
   }
  }
 }
 internal static bool SearchSpecies(int species,string q){
  q=q.Normalize(System.Text.NormalizationForm.FormKC).Trim().TrimStart('#').Replace(" ","");
  if(q.Length==0)return true;
  if(species<1||species>493)return false;
  if(species.ToString("D3").Contains(q))return true;
  if(species==487)q=q.Replace('其','骑').Replace('蒂','帝').Replace('那','纳');
  if(q.All(c=>c>='A'&&c<='Z'||c>='a'&&c<='z')){
   string folded=q.ToLowerInvariant();
   if(Spelling.Initials[species].Contains(folded)||Spelling.Full[species].Contains(folded))return true;
  }
  foreach(bool english in new[]{false,true}){
   string name=DisplayDex.Name(species,english).Normalize(System.Text.NormalizationForm.FormKC).Replace(" ","");
   int i=0;
   foreach(char c in name)if(char.ToUpperInvariant(c)==char.ToUpperInvariant(q[i])&&++i==q.Length)return true;
  }
  return false;
 }
 static readonly System.Collections.Generic.Dictionary<string,string> mapNames=System.Text.Encoding.UTF8.GetString(Pilot.Resource("locations")).Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)
  .Select(line=>line.Split('\t')).ToDictionary(fields=>fields[0]+fields[1],fields=>fields[2]);
 internal static string AreaLabel(HuntPosition h){
  if(h.Area!=null&&h.Area.Safari)return "狩猎地带 · "+Area4.Parks[h.Area.SafariArea];
  if(h.Encounter!=null)return h.Encounter.Place(false);
  string value;
  if(!h.Game.DP&&mapNames.TryGetValue((h.Game.Johto?"J":"P")+h.Map,out value))return value;
  return "地图 "+h.Map;
 }
}
