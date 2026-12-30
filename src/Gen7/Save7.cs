using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

// Read-only interoperability with the Gen 7 main format. Layout references
// https://github.com/kwsch/PKHeX/tree/master/PKHeX.Core/Saves
// Field offsets for game generations 6 and 7 are similar but not interchangeable.
public sealed class Save7 {
    public const int SM = 0x6be00, USUM = 0x6cc00;
    public byte[] Bytes;
    public int Version, Language, Gender, Region, Country, ConsoleRegion;
    public uint Id;
    public int TID { get { return (int)(Id & 65535); } }
    public int SID { get { return (int)(Id >> 16); } }
    public int TSV { get { return (TID ^ SID) >> 4; } }
    public int DisplayId { get { return (int)(Id % 1000000); } }
    public string OT;
    public bool Charm, EggReady;
    public uint[] EggSeed = new uint[4];
    public Mon7[] Parents = new Mon7[2], Party = new Mon7[0];
    public int Count { get { return Party.Length; } }
    public string Summary {
        get {
            string txt = new[]{"太阳","月亮","究极之日","究极之月"}[Version] + " · " + OT + "  ID " + DisplayId.ToString("D6")
                   + "  表 " + TID + "  里 " + SID + "  TSV " + TSV.ToString("D4");
            if (Bytes == null) return txt;
            return txt + "\r\n队伍 " + Count + "/6  " + (Charm ? "有" : "无") + "闪耀护符  寄放 " + Parents.Count(p=>p!=null) + "/2  " + (EggReady ? "有待领蛋" : "无待领蛋");
        }
    }

    // Chinese glyph codes in the 3DS character set, in order from U+E800.
    const string Glyphs = "蛋妙蛙种子草花小火龙恐喷杰尼龟卡咪水箭绿毛虫铁甲蛹巴大蝶独角壳针蜂波比鸟拉达烈雀嘴阿柏蛇怪皮丘雷穿山鼠王多兰娜后朗力诺可西六尾九胖丁超音蝠走路臭霸派斯特球摩鲁蛾地三喵猫老鸭哥猴暴蒂狗风速蚊香蝌蚪君泳士凯勇基胡腕豪喇叭芽口呆食玛瑙母毒刺拳石隆岩马焰兽磁合一葱嘟利海狮白泥舌贝鬼通耿催眠貘引梦人钳蟹巨霹雳电顽弹椰树嘎啦飞腿郎快头瓦双犀牛钻吉蔓藤袋墨金鱼星宝魔墙偶天螳螂迷唇姐击罗肯泰鲤普百变伊布边菊化盔镰刀翼急冻闪你哈克幻叶月桂竺葵锯鳄蓝立咕夜鹰芭瓢安圆丝蛛叉字灯笼古然咩羊茸美丽露才皇毽棉长手向日蜻蜓乌沼太阳亮黑暗鸦妖未知图腾果翁麒麟奇榛佛托土弟蝎钢千壶赫狃熊圈熔蜗猪珊瑚炮章桶信使翅戴加象顿Ⅱ惊鹿犬无畏战舞娃奶罐幸福公炎帝幼沙班洛亚凤时木守宫森林蜥蜴稚鸡壮跃狼纹直冲茧狩猎盾粉莲童帽乐河橡实鼻狡猾傲骨燕鸥莉奈朵溜糖雨蘑菇斗笠懒獭过动猿请假居忍面者脱妞吼爆幕下掌朝北优雅勾魂眼那恰姆落正拍负萤甜蔷薇溶吞牙鲨鲸驼煤炭跳噗晃斑颚蚁漠仙歌青绵七夕鼬斩饭匙鳅鲶虾兵螯秤念触摇篮羽丑纳飘浮泡隐怨影诅咒巡灵彷徨热带铃勃梭雪冰护豹珍珠樱空棘爱心哑属艾欧盖固坐祈代希苗台猛曼拿儿狸法师箱蟀勒伦琴含羞苞槌城结贵妇绅蜜女帕兹潜兔随卷耳魅东施铛响坦铜镜钟盆聒噪陆尖咬不良骷荧光霓虹自舔狂远Ｚ由卢席恩骑色霏莱谢米尔宙提主暖炒武刃丸剑探步哨约扒酷冷蚀豆鸽高雉幔庞滚蝙螺钉差搬运匠修建蟾蜍投摔打包保足蜈蚣车轮精根裙野蛮鲈混流氓红倒狒殿滑巾征哭具死神棺原肋始祖破灰尘索沫栗德单卵细胞造鹅倍四季萌哎呀败轻蜘坚齿组麻鳗宇烛幽晶斧嚏几何敏捷功夫父赤驹劈司令炸雄秃丫首恶燃烧毕云酋迪耶塔赛里狐呱贺掘彩蓓洁能鞘芳芙妮好鱿贼脚铠垃藻臂枪伞咚碎黏钥朽南瓜嗡哲裴格枭狙射炽咆哮虎漾壬笃啄铳少强锹农胜虻鬃弱坏驴仔重挽滴伪睡罩盗着竹疗环智挥猩掷胆噬堡爷参性：银伴陨枕戈谜拟Ｑ磨舵鳞杖璞・鸣哞鳍科莫迦虚吾肌费束辉纸御机夏蛋妙蛙種子草花小火龍恐噴傑尼龜卡咪水箭綠毛蟲鐵甲蛹巴大蝶獨角殼針蜂波比鳥拉達烈雀嘴阿柏蛇怪皮丘雷穿山鼠王多蘭娜后朗力諾可西六尾九胖丁超音蝠走路臭霸派斯特球摩魯蛾地三喵貓老鴨哥猴爆蒂狗風速蚊香蝌蚪君泳士凱勇基胡腕豪喇叭芽口呆食瑪瑙母毒刺拳石隆岩馬焰獸磁合一蔥嘟利海獅白泥舌貝鬼通耿催眠貘引夢人鉗蟹巨霹靂電頑彈椰樹嘎啦飛腿郎快頭瓦雙犀牛鑽吉蔓藤袋墨金魚星寶魔牆偶天螳螂迷唇姐擊羅肯泰鯉暴普百變伊布邊菊化盔鐮刀翼急凍閃你哈克幻葉月桂竺葵鋸鱷藍立咕夜鷹芭瓢安圓絲蛛叉字燈籠古然咩羊茸美麗露才皇毽棉長手向日蜻蜓烏沼太陽亮黑暗鴉妖未知圖騰果翁麒麟奇榛佛托土弟蠍鋼千壺赫狃熊圈熔蝸豬珊瑚炮章桶信使翅戴加象頓Ⅱ驚鹿犬無畏戰舞娃奶罐幸福公炎帝幼沙班洛亞鳳時木守宮森林蜥蜴稚雞壯躍狼紋直衝繭狩獵盾粉蓮童帽樂河橡實鼻狡猾傲骨燕鷗莉奈朵溜糖雨蘑菇斗笠懶獺過動猿請假居忍面者脫妞吼幕下掌朝北優雅勾魂眼那恰姆落正拍負螢甜薔薇溶吞牙鯊鯨駝煤炭跳噗晃斑顎蟻漠仙歌青綿七夕鼬斬飯匙鰍鯰蝦兵螯秤念觸搖籃羽醜納飄浮泡隱怨影詛咒巡靈彷徨熱帶鈴勃梭雪冰護豹珍珠櫻空棘愛心啞屬艾歐蓋固坐祈代希苗台猛曼拿兒狸法師箱蟀勒倫琴含羞苞槌城結貴婦紳蜜女帕茲潛兔隨捲耳魅東施鐺響坦銅鏡鐘盆聒噪陸尖咬不良骷光霓虹自舔狂遠Ｚ由盧席恩騎色霏萊謝米爾宙提主暖炒武刃丸劍探步哨約扒酷冷蝕豆鴿高雉幔龐滾蝙螺釘差搬運匠修建蟾蜍投摔打包保足蜈蚣車輪毬精根裙野蠻鱸混流氓紅倒狒殿滑巾徵哭具死神棺原肋始祖破灰塵索沫栗德單卵細胞造鵝倍四季萌哎呀敗輕蜘堅齒組麻鰻宇燭幽晶斧嚏幾何敏捷功夫父赤駒劈司令炸雄禿丫首惡燃燒畢雲酋迪耶塔賽里狐呱賀掘彩蓓潔能鞘芳芙妮好魷賊腳鎧垃藻臂槍傘咚碎黏鑰朽南瓜嗡哲裴格梟狙射熾咆哮虎漾壬篤啄銃少強鍬農勝虻鬃弱壞驢仔重挽滴偽睡罩盜著竹療環智揮猩擲膽噬堡爺參性：銀伴隕枕戈謎擬Ｑ磨舵鱗杖璞・鳴哞鰭科莫迦虛吾肌費束輝紙御機夏垒磊砰奥壘磊砰丑奧";
    static string ReadName(byte[] data, int start) {
        var raw = new char[12];
        for (int i=0;i<=12;i++) {
            char c=(char)BitConverter.ToUInt16(data,start + 2*i);
            if (c==0) return i==0 ? null : new string(raw,0,i);
            if (i==12 || char.IsControl(c) || char.IsSurrogate(c) || c=='\uffff') return null;
            if (c>=0xe800 && c<0xe800+Glyphs.Length) c=Glyphs[c-0xe800];
            if (c==0xe08e) c='♂';
            if (c==0xe08f) c='♀';
            raw[i]=c;
        }
        return null;
    }
    internal static bool GoodLanguage(int l) { return l>=1 && l<=10 && l!=6; }
    public static Save7 ReadPlayer(byte[] b,int o) {
        if (b==null || o<0 || o>b.Length-0x52) return null;
        int ver=b[o+4]-30;
        if ((uint)ver>3 || b[o+5]>1 || !GoodLanguage(b[o+0x35]) || b[o+0x34]>6 || b[o+0x34]==3) return null;
        string name=ReadName(b,o+0x38);
        if (string.IsNullOrWhiteSpace(name)) return null;
        return new Save7 { Version=ver, Id=BitConverter.ToUInt32(b,o), Gender=b[o+5],
            Language=b[o+0x35], OT=name, Region=b[o+0x2e], Country=b[o+0x2f], ConsoleRegion=b[o+0x34] };
    }
    // CRC-16 with reflected 0x8005 polynomial, initial and final XOR 0xffff.
    // In the block table the signature field is reserved (zeroes). Do not alter
    // any input bytes. This checks consistency, not the authenticity of a file.
    internal static ushort Crc(byte[] data,int start,int length,bool signatureBlock) {
        int crc=0xffff;
        for (int i=0;i<length;i++) {
            if (!signatureBlock || i<0x100 || i>=0x180) crc ^= data[start+i];
            for (int k=0;k<8;k++) crc=(crc>>1)^((crc&1)==1?0xa001:0);
        }
        return (ushort)(crc^0xffff);
    }
    internal static readonly int[] SmLengths = {
        0xde0,0x7c,0x14,0xc0,0x61c,0xe00,0xf78,0x228,0x104,0x200,0x20,4,0x58,0x5e6,
        0x36600,0x572c,8,0x1080,0x1a08,0x6408,0x6408,0x3998,0x100,0x100,0x10528,
        0x204,0xb60,0x3f50,0x358,0x728,0x200,0x718,0x1fc,0x200,0x120,0x1c8,0x200
    };
    internal static readonly int[] UltraLengths = {
        0xe28,0x7c,0x14,0xc0,0x61c,0xe00,0xf78,0x228,0x30c,0x1fc,0x4c,4,0x58,0x5e6,
        0x36600,0x572c,8,0x1218,0x1a08,0x6408,0x6408,0x3998,0x100,0x100,0x10528,
        0x204,0xb60,0x3f50,0x358,0x728,0x200,0x718,0x1fc,0x200,0x120,0x1c8,0x200,0x39c,0x400
    };
    static void CheckLength(long len) {
        if (len!=SM && len!=USUM) throw new InvalidDataException("请选择日月或究极日月游戏内保存的 main 文件（"+SM+" 或 "+USUM+" 字节）。");
    }
    // Only count Shiny Charm in the key item pocket. The top twelve bits
    // of a 32-bit item also store UI and sorting flags.
    internal static bool HasCharm(byte[] data,int bag,bool ultra) {
        int start=bag+(ultra?0x6ac:0x6b8), end=bag+(ultra?0x9c4:0x998);
        for (int pos=start;pos<end;pos+=4) {
            uint item=BitConverter.ToUInt32(data,pos);
            if ((item&1023)==632 && ((item>>10)&1023)!=0) return true;
        }
        return false;
    }
    public static Save7 Read(string path) {
        using (var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
        using (var r=new BinaryReader(f)) {
            CheckLength(f.Length);
            return Parse(r.ReadBytes((int)f.Length));
        }
    }
    public static Save7 Parse(byte[] b) {
        CheckLength(b.Length);
        bool ultra=b.Length==USUM;
        int footer=b.Length-0x200;
        if (BitConverter.ToUInt32(b,footer+16)!=0x42454546)
            throw new InvalidDataException("缺少存档区块表。请在游戏内正式保存，写入完成后再导入 main。");
        var lengths=ultra?UltraLengths:SmLengths;
        int pos=0;
        for (int i=0;i<lengths.Length;i++) {
            int entry=footer+20+8*i;
            if (BitConverter.ToInt32(b,entry)!=lengths[i] || BitConverter.ToUInt16(b,entry+4)!=i ||
                BitConverter.ToUInt16(b,entry+6)!=Crc(b,pos,lengths[i],i==36))
                throw new InvalidDataException("存档区块 "+i+" 校验失败。请检查版本和文件是否完整，等待保存结束后重试。");
            pos+=(lengths[i]+511)&~511;
        }
        var s=ReadPlayer(b,ultra?0x1400:0x1200);
        if (s==null || (s.Version>=2)!=ultra) throw new InvalidDataException("训练家或游戏版本与存档不符。");
        s.Bytes=b;
        s.Charm=HasCharm(b,0,ultra);
        ReadTeam(s,b,ultra?0x1600:0x1400,ultra);
        ReadNursery(s,b,ultra?0x6ba00:0x6b400,ultra);
        return s;
    }
    static void ReadTeam(Save7 s,byte[] b,int party,bool ultra) {
        int count=b[party+6*260];
        if (count>6) throw new InvalidDataException("队伍数量异常。");
        s.Party=new Mon7[count];
        for (int i=0;i<count;i++) {
            var m=Mon7.Read(b,party+260*i);
            if (m==null || (!ultra && m.Species>802)) throw new InvalidDataException("队伍第 "+(i+1)+" 位数据异常。");
            s.Party[i]=m;
        }

    }
    internal static void ReadNursery(Save7 s,byte[] b,int nursery,bool ultra) {
        for (int i=0;i<2;i++) {
            int slot=nursery+233*i;
            if (b[slot]==0) continue;
            var parent=Mon7.Read(b,slot+1);
            if (b[slot]!=1 || parent==null || parent.IsEgg || (!ultra && parent.Species>802))
                throw new InvalidDataException("寄放屋第 "+(i+1)+" 位数据异常。");
            s.Parents[i]=parent;
        }
        s.EggReady=b[nursery+0x1d8]==1;
        for (int i=0;i<4;i++) s.EggSeed[i]=BitConverter.ToUInt32(b,nursery+0x1dc+4*i);

    }
}

// Same storage reader as Shiny Pilot Gen6 Game.cs (Monster.Read), adapted for
// Gen7 personal fields. The caller supplies ordinary game data, never a key.
// The original game buffer and save are always left untouched.
public class Mon7 {
    public int Species, Nature, Gender, Ability, Item, Language, Form, MetLevel, MetLocation, Ball, Version;
    public bool IsEgg;
    public uint EC, PID, Owner, Experience;
    public int[] IV=new int[6]; // Save order: HP / Atk / Def / Spe / SpA / SpD
    public bool PidKnown=true;
    public bool Shiny { get { uint x=PID^Owner; return PidKnown && ((x^(x>>16))&65535)<16; } }
    public string IvText { get { return string.Join(" / ",new[]{0,1,2,4,5,3}.Select(i=>IV[i])); } }
    public Mon7 Copy() { var copy=(Mon7)MemberwiseClone(); copy.IV=(int[])IV.Clone(); return copy; }
    static readonly int[,] Offsets=BlockOffsets();
    static int[,] BlockOffsets() {
        var table=new int[24,4];
        int[] divisors={6,2,1,1};
        for (int p=0;p<24;p++) {
            int n=p;
            var pool=new List<int>{0,1,2,3};
            for (int i=0;i<4;i++) {
                int k=n/divisors[i]; n%=divisors[i];
                table[p,pool[k]]=56*i;
                pool.RemoveAt(k);
            }
        }
        return table;
    }
    public static Mon7 Read(byte[] data,int offset) {
        return Read(data,offset,new byte[224]);
    }
    static Mon7 Read(byte[] data,int o,byte[] work) {
        if (data==null || o<0 || o>data.Length-232 || data[o+4]!=0 || data[o+5]!=0) return null;
        int check=BitConverter.ToUInt16(data,o+6);
        uint ec=BitConverter.ToUInt32(data,o);
        if (check==0 && ec==0) return null;
        // Some live records or PK7 files are already in plain block order.
        if (data[o+9]<=3 && data[o+28]<25 && (data[o+21]&7)!=0) {
            int raw=0;
            for (int k=8;k<232;k+=2) raw+=data[o+k]+(data[o+k+1]<<8);
            if ((ushort)raw==check) {
                var plain=Fields(data,o+8,o+64,o+176,ec);
                if (plain!=null) return plain;
            }
        }
        int perm=(int)((ec>>13)&31)%24, startA=Offsets[perm,0];
        uint state=ec;
        int sum=0;
        for (int i=0;i<224;i+=2) {
            state=unchecked(0x41c64e6d*state+0x6073);
            int word=(data[o+8+i]+(data[o+9+i]<<8))^(int)(state>>16);
            if (i==startA && (word<1 || word>807)) return null;
            work[i]=(byte)word;
            work[i+1]=(byte)(word>>8);
            sum+=word;
        }
        if ((ushort)sum!=check) return null;
        return Fields(work,Offsets[perm,0],Offsets[perm,1],Offsets[perm,3],ec);
    }
    static Mon7 Fields(byte[] b,int a,int v,int d,uint ec) {
        int sp=BitConverter.ToUInt16(b,a), ab=b[a+13]&7, gender=(b[a+21]>>1)&3;
        if (sp<1 || sp>807 || b[a+13]>4 || b[a+20]>=25 || gender>=3 || (ab!=1 && ab!=2 && ab!=4)) return null;
        uint iv=BitConverter.ToUInt32(b,v+52);
        var m=new Mon7{Species=sp,EC=ec,PID=BitConverter.ToUInt32(b,a+16),Owner=BitConverter.ToUInt32(b,a+4),
            Item=BitConverter.ToUInt16(b,a+2),Experience=BitConverter.ToUInt32(b,a+8),Nature=b[a+20],
            Gender=gender,Form=b[a+21]>>3,Ability=ab>>1,Language=b[d+51],MetLevel=b[d+45]&127,
            MetLocation=BitConverter.ToUInt16(b,d+42),Ball=b[d+44],Version=b[d+47],IsEgg=(iv&0x40000000)!=0};
        for (int k=0;k<6;k++) m.IV[k]=(int)((iv>>(5*k))&31);
        return m;
    }
    public static Dictionary<int,Mon7> Scan(byte[] raw,int step=1) {
        if (step<1 || step>4) throw new ArgumentOutOfRangeException("step");
        var result=new Dictionary<int,Mon7>();
        byte[] work=new byte[224];
        for (int o=0;o<=raw.Length-232;o+=step) {
            if ((raw[o+4]|raw[o+5])!=0 || (raw[o]|raw[o+1]|raw[o+2]|raw[o+3]|raw[o+6]|raw[o+7])==0) continue;
            var m=Read(raw,o,work);
            if (m!=null && m.MetLevel<=100 && m.Experience<=1640000 && m.Item<=959 && m.Version<=41 && m.Ball<=26 &&
                (m.Version==0 ? (m.Ball==0 && m.Owner!=0 && Save7.GoodLanguage(m.Language)) : (m.Language==0 || Save7.GoodLanguage(m.Language))))
                result.Add(o,m);
        }
        return result;
    }
}
