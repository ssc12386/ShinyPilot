using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Bag = System.Collections.Generic.Dictionary<string,object>;

namespace ShinyPilot.Gen7 {
    // Each title keeps its own imported snapshot, inputs, selection and result set.
    // State contains copies of the descriptors. A UI cannot mutate the model by
    // retaining an array returned in a previous state.
    internal sealed partial class Options7 {
        internal static readonly string[] Games = {"S","M","US","UM"};
        internal static readonly string[] Languages = {"","JP","EN","FR","IT","DE","","ES","KO","ZH-CN","ZH-TW"};
        static readonly string[] Ways = {"walk","ride","honey","fish","bubble","sos"};
        static readonly string[] WayNames = {"走路","水上骑乘","甜甜蜜","普通钓鱼","水花钓鱼","首次闯入"};
        static readonly string[] NatureKeys = Enumerable.Range(-1,26).Select(x=>x.ToString()).ToArray();
        readonly Dictionary<string,string> input = new Dictionary<string,string> {
            {"range","100000"},{"trainerName",""},{"tid","0"},{"sid","0"},
            {"day","day"},{"method","walk"},{"species","0"},{"place","0"},{"shiny","1"},
            {"charm","0"},{"nature","-1"},{"sync","-1"},{"ability","-1"},{"gender","-1"},
            {"ivs",""},{"minv","0"},{"extra","0"},{"showId",""},{"wantT",""},{"wantS",""},{"tsv",""},{"eggSeed",""}
        };
        internal readonly int Game;
        internal int Task;
        internal string Language = "ZH-CN";
        internal int Look = 0; // 0..3 protagonist appearance variant for Gen 7 New Game
        internal string PlannedName = "";
        internal int PlannedGender = 0;
        internal ConsolePlace PreferredPlace;
        internal ConsolePlace SelectedPlace {
            get {
                int langId = Array.IndexOf(Languages, Language);
                if (langId <= 0) langId = 1;
                return PreferredPlace ?? ConsolePlace.Default(langId);
            }
        }
        internal Save7 Save;
        internal string SaveName = "";
        internal string Status;
        internal readonly Results7 Result = new Results7();
        readonly Site[] sites;
        string siteKey;
        Area[] areas;
        int[] species;
        string EggError;
        Egg7 nursery;

        internal Options7(int game) {
            Game=game;
            Status=BeforePlay;
            sites=Site.For(game);
            siteKey=SiteKey(sites[0]);
            UpdateAreas();
            EggError="请导入已寄放两只亲本的游戏存档。";
        }
        internal void Import(Save7 s,string name) {
            Egg7 model=null;
            string error=null;
            try { model=Egg7.FromSave(s); } catch (Exception e) { error=e.Message; }
            Language=Languages[s.Language];
            Save=s;
            SaveName=name;
            RefreshLocation(FieldPosition.Saved(s),false);
            input["trainerName"]=s.OT;
            input["tid"]=s.TID.ToString();
            input["sid"]=s.SID.ToString();
            input["charm"]=s.Charm?"1":"0";
            input["eggSeed"]=Egg7.FormatSeed(s.EggSeed);
            nursery=model;
            EggError=error;
            Result.Clear();
            Status=DB.Titles[Game]+" · "+s.OT+" · ID "+s.DisplayId.ToString("D6")+" · TSV "+s.TSV.ToString("D4")+" · 只读导入成功";
        }
        string Key(string key) {
            if(Task==3 && (key=="tid"||key=="sid"))return key=="tid"?"wantT":"wantS";
            return key;
        }
        static string SiteKey(Site s) {
            return s.Partner?"25:cap":s.SurfGift?"25:surf":s.Id.ToString();
        }
        Site Source { get { return sites.First(s=>SiteKey(s)==siteKey); } }
        bool Sos {get{return Task==0 && input["method"]=="sos";}}
        // Ultra Sun and Ultra Moon share the same map geometry. Match a map and
        // subarea first, then the position in the field's horizontal plane.
        // The catalog is already filtered by game, time and encounter method.
        internal sealed class FieldPosition {
            internal readonly uint Code;
            internal readonly double X,Y;
            FieldPosition(uint code,double x,double y){Code=code;X=x;Y=y;}
            static FieldPosition Get(byte[] b,int at,int xyz){
                if(b==null||at<0||xyz<0||at>b.Length-4||xyz>b.Length-12)return null;
                double x=BitConverter.ToSingle(b,xyz),y=BitConverter.ToSingle(b,xyz+8);
                if(!(Math.Abs(x)<1000000&&Math.Abs(y)<1000000)||(x==0&&y==0))return null;
                return new FieldPosition(BitConverter.ToUInt32(b,at),x,y);
            }
            internal static FieldPosition Saved(Save7 s){
                return s==null||s.Version<2||s.Version>3||s.Bytes==null||s.Bytes.Length!=Save7.USUM?null:Get(s.Bytes,0x1000,0x1008);
            }
            internal static FieldPosition Current(MainRng r,byte[] b){
                if(r==null||!r.Ultra||b==null||r.Offset<0x2d2e024||r.Offset>b.Length-0xedaadc)return null;
                int o=r.Offset,at=o+0xe9a17c;
                var p=Get(b,at,at+4);
                if(p==null||p.Code!=BitConverter.ToUInt32(b,o+0xe94bf4)||(p.Code&65535)!=BitConverter.ToUInt32(b,o+0xedaad8))return null;
                foreach(int other in new[]{o-0x2d2e024,o-0x2d2daf8})
                    for(int k=0;k<12;k+=4)
                        if(!(Math.Abs(BitConverter.ToSingle(b,at+4+k)-BitConverter.ToSingle(b,other+k))<=0.25f))return null;
                return p;
            }
        }
        sealed class FieldBox {
            internal readonly uint Code;
            internal readonly string Name;
            internal readonly bool Rod;
            readonly double x,y,w,h,c,s;
            readonly bool round;
            internal FieldBox(uint code,string name,bool rod=false){Code=code;Name=name;Rod=rod;}
            internal FieldBox(uint code,string name,double x,double y,double width,double height,int shape,double z,double q)
                :this(code,name){
                this.x=x;this.y=y;round=shape==0;w=round?width:width/2;h=height/2;
                c=1-2*z*z;s=2*q*z;
            }
            internal bool Contains(FieldPosition p){
                if(w==0)return true;
                double a=p.X-x,b=p.Y-y;
                if(round)return a*a+b*b<w*w;
                return Math.Abs(c*a-s*b)<w&&Math.Abs(s*a+c*b)<h;
            }
        }
        // Validated against the day and night area tables of both titles.
        static readonly FieldBox[] regionIndex={
            new FieldBox(0x00000000u,"1号道路"),
            new FieldBox(0x00030000u,"1号道路 1",27045.65,14346.92,584.677,735.629,1,0.216,-0.976),
            new FieldBox(0x00030000u,"1号道路 1",28504.02,15106.28,770.21,758.004,1,0.284,0.959),
            new FieldBox(0x00030000u,"1号道路 2",17877.369,15091.2,555.947,542.122,1,0,1),
            new FieldBox(0x00030000u,"1号道路 2",20044.15,14908.38,754.747,488.101,1,0,1),
            new FieldBox(0x00030000u,"1号道路 2",23497.98,15764.7,621.476,870.873,1,0.038,0.999),
            new FieldBox(0x00030000u,"1号道路 3",20125.641,17026.26,600,600,1,0,1),
            new FieldBox(0x00030000u,"1号道路 3",21475.289,16763.279,493.29,575.846,1,0,1),
            new FieldBox(0x00030000u,"1号道路 3",23893.359,17129.77,418.127,480.829,1,0,1),
            new FieldBox(0x00030000u,"1号道路 · 初始区",23497.98,13835.43,688.182,449.893,1,0.131,0.991),
            new FieldBox(0x00050004u,"1号道路 · 剧情区"),
            new FieldBox(0x00060000u,"3号道路 1",17563.18,3577.043,746.526,700.921,1,-0.003,0.999),
            new FieldBox(0x00060000u,"3号道路 1",21578.939,7188.503,451.325,630.911,1,0,1),
            new FieldBox(0x00060000u,"3号道路 2",21085.67,11528.39,798.903,624.387,1,0,1),
            new FieldBox(0x00070000u,"2号道路 1",6788.833,13906.68,653.781,858.887,1,0,1),
            new FieldBox(0x00070000u,"2号道路 1",8108.952,13330.58,311.105,393.251,1,0.113,0.994),
            new FieldBox(0x00070000u,"2号道路 1",8903.637,13006.5,400,550,1,0,1),
            new FieldBox(0x00070000u,"2号道路 2",10354.43,7865.919,946.338,633.635,1,0.148,0.989),
            new FieldBox(0x00070000u,"2号道路 2",11600.22,8714.198,661.903,552.934,1,-0.025,0.999),
            new FieldBox(0x00070000u,"2号道路 3",13527.67,6120.281,500,500,0,0,1),
            new FieldBox(0x00080000u,"卡拉蔚湾 1 · 草地",21840.211,11523.74,454.312,573.784,1,0,1),
            new FieldBox(0x00080000u,"卡拉蔚湾 2 · 水面",29790.84,9730.919,10942.68,7241.799,1,0,1),
            new FieldBox(0x00090000u,"美乐美乐海 2 · 西"),
            new FieldBox(0x000A0000u,"美乐美乐海 1 · 东"),
            new FieldBox(0x000C0000u,"好奥乐市"),
            new FieldBox(0x000D0000u,"商业区 1",13004.94,21771.08,1090.942,536.464,1,0,1),
            new FieldBox(0x000D0000u,"商业区 1",14633.98,19762.26,542.808,1043.82,1,0,1),
            new FieldBox(0x000D0000u,"商业区 2",9085.853,19099.211,838.055,226.974,1,0,1),
            new FieldBox(0x000D0000u,"商业区 2",11148.04,19256.35,519.496,424.549,1,0,1),
            new FieldBox(0x001A000Du,"十克拉山丘 1 · 洞穴",5023.211,2221.62,5731.305,1751.449,1,0.138,0.99),
            new FieldBox(0x001A000Du,"十克拉山丘 1 · 洞穴",6000.583,6348.229,877.239,645.817,1,0.462,0.887),
            new FieldBox(0x001A000Du,"十克拉山丘 3 · 水面",872.534,3629.718,483.199,559.567,1,0.131,0.991),
            new FieldBox(0x001A000Du,"十克拉山丘 3 · 水面",6743.479,6824.274,701.432,781.603,1,0.462,0.887),
            new FieldBox(0x001B000Eu,"十克拉山丘 2 · 草地"),
            new FieldBox(0x001C000Fu,"好奥乐墓园"),
            new FieldBox(0x001D0010u,"美乐美乐花园"),
            new FieldBox(0x001E0011u,"通海洞穴 1 · 洞穴",4151.333,4059.941,4286.894,4157.214,1,0,1),
            new FieldBox(0x001E0011u,"通海洞穴 2 · 水面",2012.223,3591.02,952.552,858.018,1,0.216,-0.976),
            new FieldBox(0x00200013u,"海滩洞穴"),
            new FieldBox(0x00210014u,"葱郁洞窟"),
            new FieldBox(0x003E0028u,"训练家学校"),
            new FieldBox(0x0050003Au,"4号道路"),
            new FieldBox(0x0051003Au,"5号道路 1",17490.551,18120.42,612,612,0,0,1),
            new FieldBox(0x0051003Au,"5号道路 1",18780.961,17676.221,778.311,778.311,0,0,1),
            new FieldBox(0x0051003Au,"5号道路 1",20562.17,16312.17,450,610.615,1,0,1),
            new FieldBox(0x0051003Au,"5号道路 1",22625.189,17291.43,800,800,1,0,1),
            new FieldBox(0x0051003Au,"5号道路 2",18962.189,14982.62,450,500,1,0,1),
            new FieldBox(0x0052003Au,"6号道路 1",20403.1,23369.59,600,600,1,0,1),
            new FieldBox(0x0052003Au,"6号道路 2",20219.74,27162.26,500,600,1,0,1),
            new FieldBox(0x0052003Au,"6号道路 2",21708.84,26311.381,442.545,1200,1,0,1),
            new FieldBox(0x0053003Au,"7号道路 · 水面"),
            new FieldBox(0x0054003Au,"8号道路 1 · 草地",20067.67,6545.182,500,600,1,0,1),
            new FieldBox(0x0054003Au,"8号道路 1 · 草地",21746.74,6140.162,479.649,479.649,0,0,1),
            new FieldBox(0x0054003Au,"8号道路 1 · 草地",22628.1,7985.062,567.643,567.643,0,0,1),
            new FieldBox(0x0054003Au,"8号道路 1 · 草地",23654.16,6362.942,450,450,0,0,1),
            new FieldBox(0x0054003Au,"8号道路 1 · 草地",25406.32,6512.166,650,650,0,0,1),
            new FieldBox(0x0054003Au,"8号道路 2 · 水面",15474.53,13706.31,2414.661,2424.924,1,0,1),
            new FieldBox(0x0057003Au,"豪诺豪诺海滩 · 水面"),
            new FieldBox(0x0061003Fu,"回忆之丘"),
            new FieldBox(0x0062003Fu,"阿卡拉岛郊外"),
            new FieldBox(0x00630040u,"地鼠隧道"),
            new FieldBox(0x00640041u,"维拉火山公园"),
            new FieldBox(0x00660043u,"潺潺之丘 1 · 草地",6094.15,4382.465,600,600,1,0,1),
            new FieldBox(0x00660043u,"潺潺之丘 2 · 水面",8061.815,2749.721,1400,1400,0,0,1),
            new FieldBox(0x00670043u,"潺潺之丘 1 · 草地",5080.937,8642.697,500,351,1,0,1),
            new FieldBox(0x00670043u,"潺潺之丘 1 · 草地",5224.876,9257.875,400,300,1,0,1),
            new FieldBox(0x00670043u,"潺潺之丘 1 · 草地",6003.92,12209.63,497.593,391.254,1,0,1),
            new FieldBox(0x00670043u,"潺潺之丘 2 · 水面",4052.036,6774.452,1800,1800,0,0,1),
            new FieldBox(0x00670043u,"潺潺之丘 2 · 水面",5178.511,10937.71,1500,1100,1,0,1),
            new FieldBox(0x00680044u,"潺潺之丘 · 霸主居处"),
            new FieldBox(0x00690045u,"树荫丛林 1 · 南"),
            new FieldBox(0x006A0046u,"树荫丛林 2 · 西"),
            new FieldBox(0x006B0047u,"树荫丛林 3 · 北"),
            new FieldBox(0x006D0049u,"树荫丛林 4 · 洞穴"),
            new FieldBox(0x00960067u,"欧哈纳牧场"),
            new FieldBox(0x00A40075u,"10号道路"),
            new FieldBox(0x00A50075u,"11号道路"),
            new FieldBox(0x00A80075u,"卡璞村"),
            new FieldBox(0x00A90075u,"14号道路 · 水面"),
            new FieldBox(0x00AA0075u,"15号水路 1 · 草地",10256.26,32604.551,600,600,1,0,1),
            new FieldBox(0x00AA0075u,"15号水路 2 · 水面",9469.928,32885.66,8000,9000,1,0,1),
            new FieldBox(0x00AA0075u,"15号水路 · 另一侧",6268.019,32374.07,497.248,444.721,1,0,1),
            new FieldBox(0x00AB0075u,"16号道路"),
            new FieldBox(0x00AC0075u,"17号道路 1",9116.96,14750.1,1103.652,1103.652,0,0,1),
            new FieldBox(0x00AC0075u,"17号道路 1",11264.3,8944.699,666,1017.756,1,0.102,-0.995),
            new FieldBox(0x00AC0075u,"17号道路 2",9981.901,11396.81,462.219,462.219,0,0,1),
            new FieldBox(0x00AC0075u,"17号道路 2",11170.43,12171.07,500,500,0,0,1),
            new FieldBox(0x00AC0075u,"17号道路 2",11415.29,13435.28,800,800,0,0,1),
            new FieldBox(0x00AC0075u,"17号道路 2",12202.66,11778.55,438.242,438.242,0,0,1),
            new FieldBox(0x00AC0075u,"17号道路 2",12817.83,9788.792,800,568.089,1,0.282,-0.959),
            new FieldBox(0x00AC0075u,"17号道路 2",13289.58,11180.74,753.773,753.773,0,0,1),
            new FieldBox(0x00AD0075u,"12号道路"),
            new FieldBox(0x00AF0075u,"马利埃静市"),
            new FieldBox(0x00B10077u,"哈伊纳沙漠"),
            new FieldBox(0x00B20077u,"哈伊纳沙漠"),
            new FieldBox(0x00B30077u,"哈伊纳沙漠"),
            new FieldBox(0x00B40077u,"哈伊纳沙漠"),
            new FieldBox(0x00B50078u,"哈伊纳沙漠 · 深处"),
            new FieldBox(0x00B60078u,"哈伊纳沙漠 · 深处"),
            new FieldBox(0x00B70078u,"哈伊纳沙漠 · 深处"),
            new FieldBox(0x00B80078u,"哈伊纳沙漠 · 深处"),
            new FieldBox(0x00B90079u,"乌拉乌拉花园"),
            new FieldBox(0x00BA007Au,"马利埃庭园"),
            new FieldBox(0x00BB007Bu,"辉克拉尼山 1",6309.949,5620.261,550,1000,1,-0.467,-0.884),
            new FieldBox(0x00BB007Bu,"辉克拉尼山 2",4186.752,10318.18,800,1200,1,-0.309,0.951),
            new FieldBox(0x00BB007Bu,"辉克拉尼山 2",4545.946,12116.09,500,500,0,0,1),
            new FieldBox(0x00BB007Bu,"辉克拉尼山 2",5829.87,12234.56,500,500,0,0,1),
            new FieldBox(0x00BC007Cu,"火特力山"),
            new FieldBox(0x00C80088u,"拉纳基拉山 1 · 山脚"),
            new FieldBox(0x00C90089u,"拉纳基拉山 2 · 山坡"),
            new FieldBox(0x00CA008Au,"拉纳基拉山 6 · 山腰"),
            new FieldBox(0x00CC008Cu,"拉纳基拉山 4 · 外部"),
            new FieldBox(0x00CD008Du,"拉纳基拉山 5 · 洞穴"),
            new FieldBox(0x00CE008Eu,"拉纳基拉山 3 · 西侧房间"),
            new FieldBox(0x00DE009Eu,"超值超市"),
            new FieldBox(0x010800C5u,"波尼原野"),
            new FieldBox(0x010900C5u,"波尼古道"),
            new FieldBox(0x010A00C5u,"波尼鼓浪岩岸 · 水面"),
            new FieldBox(0x010B00C5u,"波尼树林"),
            new FieldBox(0x010C00C5u,"波尼旷野 1",33405.078,13441.2,424.765,424.765,0,0,1),
            new FieldBox(0x010C00C5u,"波尼旷野 1",33692.602,15963.51,653.755,886.903,1,0,1),
            new FieldBox(0x010C00C5u,"波尼旷野 1",33985.211,11706.17,455.195,455.195,0,0,1),
            new FieldBox(0x010C00C5u,"波尼旷野 2",29756.41,15349.51,288.823,288.823,0,0,1),
            new FieldBox(0x010C00C5u,"波尼旷野 2",29993.24,14620.2,254.66,254.66,0,0,1),
            new FieldBox(0x010C00C5u,"波尼旷野 2",30171.52,15781.46,255.153,255.153,0,0,1),
            new FieldBox(0x010C00C5u,"波尼旷野 2",30527.91,13885.5,464.206,464.206,0,0,1),
            new FieldBox(0x010C00C5u,"波尼旷野 2",31107.5,15364.92,375.699,375.699,0,0,1),
            new FieldBox(0x010C00C5u,"波尼旷野 2",32224.43,13793.35,312.993,312.993,0,0,1),
            new FieldBox(0x010C00C5u,"波尼旷野 2",32675.631,14232.65,265.995,265.995,0,0,1),
            new FieldBox(0x010C00C5u,"波尼旷野 3",32104.811,14673.84,504.327,504.327,0,0,1),
            new FieldBox(0x010C00C5u,"波尼旷野 3",32464.619,12477.61,767.97,500,1,0,1),
            new FieldBox(0x010C00C5u,"波尼旷野 4",29121.59,13793.72,500,300,1,0,1),
            new FieldBox(0x010C00C5u,"波尼旷野 4",29124,12952.57,595.68,595.68,0,0,1),
            new FieldBox(0x010C00C5u,"波尼旷野 4",29950.631,12377.45,371,371,0,0,1),
            new FieldBox(0x010E00C5u,"波尼险路"),
            new FieldBox(0x011100C6u,"波尼花园"),
            new FieldBox(0x011200C7u,"波尼大峡谷 2 · 顶部"),
            new FieldBox(0x011300C8u,"波尼大峡谷 5 · 树下"),
            new FieldBox(0x011400C9u,"波尼大峡谷 1 · 内部"),
            new FieldBox(0x011500CAu,"波尼大峡谷 3 · 2F"),
            new FieldBox(0x011600CBu,"波尼大峡谷 4 · 3F",4170.362,3988.488,3000,3000,1,0,1),
            new FieldBox(0x011600CBu,"波尼大峡谷 · 地下一层水面",4888.792,2515.32,2000,1500,1,0,1),
            new FieldBox(0x011F00D4u,"终结洞窟 1 · 1F"),
            new FieldBox(0x012000D5u,"终结洞窟 2 · B1F"),
            new FieldBox(0x012200D7u,"椰蛋树岛"),
            new FieldBox(0x00080000u,"卡拉蔚湾",true),
            new FieldBox(0x00090000u,"美乐美乐海 · 西",true),
            new FieldBox(0x000A0000u,"美乐美乐海 · 东",true),
            new FieldBox(0x001E0011u,"通海洞穴",true),
            new FieldBox(0x0053003Au,"7号道路",true),
            new FieldBox(0x0054003Au,"8号道路",true),
            new FieldBox(0x0055003Au,"9号道路",true),
            new FieldBox(0x0059003Au,"欧哈纳镇",true),
            new FieldBox(0x0062003Fu,"阿卡拉岛郊外",true),
            new FieldBox(0x00660043u,"潺潺之丘",true),
            new FieldBox(0x00670043u,"潺潺之丘",true),
            new FieldBox(0x00680044u,"潺潺之丘 · 霸主居处",true),
            new FieldBox(0x00A70075u,"13号道路",true),
            new FieldBox(0x00A90075u,"14号道路",true),
            new FieldBox(0x00AA0075u,"15号水路",true),
            new FieldBox(0x00BA007Au,"马利埃庭园",true),
            new FieldBox(0x010A00C5u,"波尼鼓浪岩岸",true),
            new FieldBox(0x010E00C5u,"波尼险路",true),
            new FieldBox(0x011000C5u,"海洋居民之村",true),
            new FieldBox(0x011100C6u,"波尼花园",true),
            new FieldBox(0x011600CBu,"波尼大峡谷",true),
        };
        FieldPosition position;
        bool positionIsLive;
        string placeLabel="地点";
        bool speciesReset;
        internal void RefreshLocation(FieldPosition point,bool live){
            position=point;positionIsLive=live;
            placeLabel=Game<2||Save==null?"地点":"手选地点";
            if(Game<2||Game>3||point==null||areas.Length==0)return;
            bool rod=input["method"]=="fish"||input["method"]=="bubble";
            int found=-1;
            foreach(var box in regionIndex){
                if(box.Code!=point.Code||box.Rod!=rod||!box.Contains(point))continue;
                int i=Array.FindIndex(areas,a=>a.Place==box.Name);
                if(i<0)continue;
                if(found>=0&&found!=i)return;
                found=i;
            }
            if(found<0)return;
            placeLabel=live?"当前位置":"存档地点";
            if(input["place"]==found.ToString())return;
            string previous=input["species"];
            input["place"]=found.ToString();
            UpdateSpecies();
            if(species.Any(n=>n.ToString()==previous))input["species"]=previous;
            else speciesReset=true;
            Result.Clear();
        }
        internal string Method { get { return input["method"]; } }
        internal double WildRate = -1;
        internal string WildTrialNote;
        internal bool SetDayNight(bool night) {
            string val = night ? "night" : "day";
            if (input["day"] == val) return false;
            input["day"] = val;
            UpdateAreas();
            return true;
        }
        internal bool MatchAreaByTrial(int speciesId, int level, out string detail) {
            detail = null;
            if (Task != 0 || Game < 2 || Game > 3 || speciesId <= 0) return true;
            // Check if current area already contains the trial species.
            if (areas.Length > 0 && placeLabel == "当前位置") {
                var cur = areas[int.Parse(input["place"])];
                if (cur.Map.Any(x => (x & 2047) == speciesId) && level >= cur.Min && level <= cur.Max)
                    return true;
                // Check opposite day/night at the same place name.
                bool oppNight = input["day"] != "night";
                var opp = DB.Areas.FirstOrDefault(a => a.Version == Game && a.Night == oppNight && a.Place == cur.Place &&
                    a.Map.Any(x => (x & 2047) == speciesId) && level >= a.Min && level <= a.Max);
                if (opp != null) {
                    SetDayNight(oppNight);
                    detail = "已根据实机试遇自动切换为" + (oppNight ? "夜晚" : "白天") + "遭遇表（" + opp.Place + "）。";
                    return true;
                }
            }
            // If subarea was ambiguous or not yet locked, try matching by position.Code + trial species/level.
            if (position != null) {
                var boxNames = new HashSet<string>(regionIndex.Where(b => b.Code == position.Code && !b.Rod).Select(b => b.Name));
                if (boxNames.Count > 0) {
                    bool curNight = input["day"] == "night";
                    foreach (bool tryNight in new[] { curNight, !curNight }) {
                        var matches = DB.Areas.Where(a => a.Version == Game && a.Night == tryNight &&
                            boxNames.Contains(a.Place) && a.Map.Any(x => (x & 2047) == speciesId) &&
                            level >= a.Min && level <= a.Max).ToArray();
                        if (matches.Length == 1) {
                            if (tryNight != curNight) SetDayNight(tryNight);
                            int idx = Array.FindIndex(areas, a => a.Place == matches[0].Place);
                            if (idx >= 0) {
                                input["place"] = idx.ToString();
                                placeLabel = "当前位置";
                                UpdateSpecies();
                                detail = "已根据实机试遇锁定分区：" + matches[0].Place + "（" + (tryNight ? "夜晚" : "白天") + "）。";
                                return true;
                            }
                        } else if (matches.Length > 1) {
                            detail = "当前地图有多个包含" + DB.Name(speciesId) + "的分区，存在歧义，请在左侧手动确认分区后再执行。";
                            return false;
                        }
                    }
                }
            }
            return placeLabel == "当前位置";
        }
        internal string LocationSummary {
            get {
                if(Task!=0||Sos||areas.Length==0)return "";
                return (placeLabel=="当前位置"?" · "+areas[int.Parse(input["place"])].Place:" · 请确认地点")+(speciesReset?" · 当地无原种类，请重新选择":"");
            }
        }
        void UpdateAreas() {
            string oldName=areas==null||areas.Length==0?null:areas[int.Parse(input["place"])].Place;
            bool manual=placeLabel=="已手选";
            string way=input["method"];
            bool rod=way=="fish"||way=="bubble";
            areas=(rod?DB.Fishing:DB.Areas).Where(a=>a.Version==Game && a.Night==(input["day"]=="night") &&
                (Game<2 || way=="honey" || (way=="walk" && !a.Surf) || (way=="ride" && a.Surf) || (rod && a.Mode==way))).ToArray();
            int same=oldName==null?-1:Array.FindIndex(areas,a=>a.Place==oldName);
            string previous=input["species"];
            input["place"]=Math.Max(0,same).ToString();
            UpdateSpecies();
            if(same>=0&&species.Any(n=>n.ToString()==previous))input["species"]=previous;
            else if(previous!="0")speciesReset=true;
            if(!manual||same<0)RefreshLocation(position,positionIsLive);
        }
        void UpdateSpecies() {
            species=areas.Length==0 ? new[]{0} : new[]{0}.Concat(areas[int.Parse(input["place"])].Map.Distinct()).ToArray();
            input["species"]="0";
        }
        internal const string Unsupported="《太阳》和《月亮》支持原生启动与存档查看，自动化乱数暂未开放。";
        internal const string EggNotice="请导入已寄放两只亲本的存档，并在寄放屋领蛋人前按 F8 读取。";
        internal string BeforePlay {
            get{
                if(Game<2)return Unsupported;
                if(Task==3)return "设定语言、地区、性别、形象与目标 ID，点「开始新游戏」即可全自动开局刷号。";
                if(Task==2)return Save==null?"导入已寄放双亲的存档后打开游戏，在寄放屋领蛋人前按 F8 读取。":(nursery==null?EggError:"在寄放屋领蛋人前按 F8 读取，选中目标蛋后点「刷选中目标」。");
                return Save==null?"请先导入游戏内保存的 main，再打开游戏。":"打开游戏，在目标位置按 F8 读取。";
            }
        }
        internal string LiveReason {
            get {return Game<2?Unsupported:"请先打开游戏并按 F8 读取当前位置。";}
        }
        internal bool OnlyShiny {
            get { return input["shiny"]=="1" && !(Task==1 && Source.Locked); }
        }
        internal string Block {
            get {
                if(Game<2)return Unsupported;
                if(Sos)return "首次闯入需要战斗现场校准，暂不支持。";
                if(Task==1) {
                    int t,s;
                    if(Source.Partner && OnlyShiny && int.TryParse(input["tid"],out t) && int.TryParse(input["sid"],out s)
                        && ((t^s)>>4)==1009)return "训练家 TSV 与小智相同（1009），搭档帽皮卡丘无法出闪。";
                }
                if(Task==2){
                    if(Save==null)return "请先导入已寄放两只亲本的存档。";
                    if(nursery==null)return EggError??"存档中未识别到可繁殖的双亲。";
                }
                return null;
            }
        }
        internal string Hint {
            get {
                if(Game>=2&&Task==2){
                    if(nursery==null)return EggError;
                    return DB.Name(nursery.Male.Species)+" × "+DB.Name(nursery.Female.Species)+
                        (nursery.Masuda?" · 国际孵化":" · 同语言")+(Save.EggReady?" · 已有待领蛋":" · 待生蛋")+
                        " · 在寄放屋领蛋人前按 F8 读取。";
                }
                if(Block!=null)return Block;
                string source=BeforePlay;
                if(Task==3)return source+" 显示 ID 为六位，表里 ID 各为 0–65535，空白不限。";
                if(Task==1 && Source.Partner)return source+" 搭档帽按小智的 ID 判断，先检查玩家 TSV。";
                return source+" 个体值按 HP、攻、防、特攻、特防、速填写，可用 * 或区间。";
            }
        }
        Bag Field(string key,string label,string kind,bool enabled,int max=0,string[] names=null,string[] values=null) {
            string value=key=="species" && Task==1?siteKey:input[Key(key)];
            var item=new Bag{{"key",key},{"label",label},{"kind",kind},{"value",value},{"enabled",enabled}};
            if(max>0)item["max"]=max;
            if(names!=null)item["options"]=names.ToArray();
            if(values!=null)item["values"]=values.ToArray();
            return item;
        }
        internal IEnumerable<Bag> Fields(bool ready) {
            if(Task==0) {
                yield return Field("method","遭遇方式","choice",ready && Game>=2,0,
                    Game<2?new[]{"常规遭遇"}:WayNames,Game<2?new[]{"walk"}:Ways);
                if(!Sos){
                    yield return Field("day","时段","choice",ready,0,new[]{"白天","夜晚"},new[]{"day","night"});
                    yield return Field("place",placeLabel,"choice",ready,0,areas.Select(a=>a.ToString()).ToArray(),Enumerable.Range(0,areas.Length).Select(n=>n.ToString()).ToArray());
                    yield return Field("species","宝可梦","choice",ready,0,species.Select(n=>n==0?"不限":DB.Name(n)).ToArray(),species.Select(n=>n.ToString()).ToArray());
                }
            }
            if(Task==1)yield return Field("species","定点来源","choice",ready,0,sites.Select(s=>s.ToString()).ToArray(),sites.Select(SiteKey).ToArray());
            if(Task==2)yield return Field("eggSeed","蛋种子","text",false,48);
            yield return Field("range","推进范围","text",ready,17);
            if(Task==3)yield return Field("showId","显示 ID","number",ready,6);
            yield return Field("tid","表 ID","number",ready&&Task==3,5);
            yield return Field("sid","里 ID","number",ready&&Task==3,5);
            if(Task==3) {
                yield return Field("tsv","TSV","number",ready,4);
                yield break;
            }
            bool lockedStatic = Task==1 && Source.Locked;
            if(lockedStatic) input["shiny"]="0";
            yield return Field("shiny","仅闪光","check",ready && !lockedStatic);
            yield return Field("charm","闪耀护符","check",ready && (Task!=1 || !Source.Gift));
            yield return Field("nature","性格","choice",ready,0,new[]{"不限"}.Concat(DB.Natures).ToArray(),NatureKeys);
            yield return Field("gender","性别","choice",ready,0,new[]{"不限","雄性","雌性","无性别"},new[]{"-1","0","1","2"});
            yield return Field("ability","特性","choice",ready,0,Task==2?new[]{"不限","特性 1","特性 2","隐藏"}:new[]{"不限","特性 1","特性 2"},
                Task==2?new[]{"-1","1","2","3"}:new[]{"-1","1","2"});
            yield return Field("ivs","六项个体值","text",ready,64);
            yield return Field("minv","最少满值","number",ready,1);
            if(Task!=2){
                yield return Field("sync","同步性格","choice",ready && !Sos && (Task!=1 || !(Source.Partner||Source.Starter)),0,new[]{"不使用"}.Concat(DB.Natures).ToArray(),NatureKeys);
                yield return Field("extra","附加消耗","number",ready && !Sos,5);
            }
            yield return Field("trainerName","训练家","text",false,12);
        }
        internal bool Edit(string key,string value) {
            if(value==null)return false;
            if(key=="task") {
                int task=Array.IndexOf(new[]{"0","1","2","3"},value);
                if(task<0 || Task==task)return false;
                Task=task;
                if(task!=2 && input["ability"]=="3")input["ability"]="-1";
            }else if(key=="language"){
                if(value==""||!Languages.Contains(value)||value==Language)return false;
                Language=value;
            }else if(key=="look"){
                int lk;
                if(!int.TryParse(value,out lk)||lk<0||lk>3)return false;
                Look=lk;
                return true;
            }else if(key=="planGender"){
                int g;
                if(!int.TryParse(value,out g)||(g!=0&&g!=1))return false;
                PlannedGender=g;
                return true;
            }else if(key=="planName"){
                PlannedName=value??"";
                return true;
            }else if(key=="consolePlace"){
                var parts=value.Split(',');
                int country,reg;
                if(parts.Length!=2||!int.TryParse(parts[0],out country)||!int.TryParse(parts[1],out reg))return false;
                var found=ConsolePlace.Find(country,reg);
                if(found==null)return false;
                PreferredPlace=found;
                Status="新游戏 · "+Language+" · "+found.ConsoleName+" · "+found.Title+" · 彩粉蝶"+found.Form;
                return true;
            }else{
                var desc=Fields(true).FirstOrDefault(d=>(string)d["key"]==key);
                if(desc==null || !(bool)desc["enabled"] || (string)desc["value"]==value)return false;
                if(key=="nature"){
                    if(value!="-1"){
                        var parts=value.Split(new[]{','},StringSplitOptions.RemoveEmptyEntries);
                        if(parts.Length==0)value="-1";
                        else{
                            foreach(var p in parts){
                                int nv;
                                if(!int.TryParse(p,out nv)||nv<0||nv>=25)return false;
                            }
                        }
                    }
                    input["nature"]=value;
                }else{
                    if(desc.ContainsKey("max") && value.Length>(int)desc["max"])return false;
                    if(desc.ContainsKey("values") && !((string[])desc["values"]).Contains(value))return false;
                    if((string)desc["kind"]=="check" && value!="0" && value!="1")return false;
                    if(Task==1 && key=="species"){
                        siteKey=value;
                        if(Source.Locked)input["shiny"]="0";
                    }else input[Key(key)]=value;
                }
                if(key=="method" || key=="day")UpdateAreas();
                if(key=="place"){if(input["species"]!="0")speciesReset=true;UpdateSpecies();placeLabel="已手选";}
                if(key=="species"&&Task==0)speciesReset=false;
            }
            Result.Clear();
            Status=Block??BeforePlay;
            return true;
        }
        int Number(string key,string label,int max,int empty=-1) { return DB.Number(input[key],label,max,empty); }
        Criteria Filter() {
            var filter=new Criteria {Gender=int.Parse(input["gender"]),Ability=int.Parse(input["ability"]),MinV=Number("minv","最少满值",6,0)};
            string natRaw = input["nature"] ?? "-1";
            if (natRaw.IndexOf(',') >= 0) {
                filter.Natures = natRaw.Split(new[]{','}, StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).Distinct().ToArray();
                filter.Nature = -1;
            } else {
                filter.Nature = int.Parse(natRaw);
                filter.Natures = null;
            }
            var stats=input["ivs"].Split(new[]{' ','\t',',','，','/','、'},StringSplitOptions.RemoveEmptyEntries);
            if(stats.Length==0)return filter;
            if(stats.Length!=6)throw new FormatException("个体值按 HP、攻、防、特攻、特防、速填六项，如 31 * 0-15 31 31 0。");
            for(int i=0;i<6;i++){
                if(stats[i]=="*")continue;
                var pair=stats[i].Split('-','~','–');
                int pos=DB.Order[i];
                int lo=filter.Low[pos]=DB.Number(pair[0],DB.Stats[i],31,-2);
                int hi=filter.High[pos]=DB.Number(pair[pair.Length-1],DB.Stats[i],31,-2);
                if(pair.Length>2 || hi<lo)throw new FormatException(DB.Stats[i]+" 个体值区间无效。");
            }
            return filter;
        }
        // Clone the current inputs into a complete search. Workers never consult
        // the active page, host controls, or a subsequent imported save.
        Search7 Query(MainRng source) {
            if(source==null)throw new InvalidOperationException("请先按 F8 读取游戏现场。");
            if(Block!=null)throw new InvalidOperationException(Block);
            var bounds=input["range"].Replace("..","-").Split('-','~','–','至');
            if(bounds.Length>2)throw new FormatException("推进范围请填上限或起点-上限，例如 0-100000。");
            var q=new Search7 {Low=bounds.Length==1?0:DB.Number(bounds[0],"起点",2000000,-2),High=DB.Number(bounds[bounds.Length-1],"上限",2000000,-2),Live=true,Source=source,Model=null};
            if(q.High<q.Low)throw new FormatException("推进起点不能大于上限。");
            if(Task==3){
                q.Plan=new MainPlan {Kind=MainKind.Id};
                string rawShow=(input["showId"]??"").Trim();
                if(rawShow.Length>0){
                    if(rawShow.Length!=6||rawShow.Any(c=>c<'0'||c>'9'))
                        throw new FormatException("六位显示 ID 必须输入完整 6 位数字（可保留前导 0，不支持通配符）。");
                    q.WantShow=int.Parse(rawShow,CultureInfo.InvariantCulture);
                }
                q.WantT=Number("wantT","表 ID",65535);
                q.WantS=Number("wantS","里 ID",65535);
                q.WantTSV=Number("tsv","TSV",4095);
                if(q.WantT>=0 && q.WantS>=0) {
                    if(q.WantTSV>=0 && q.WantTSV!=((q.WantT^q.WantS)>>4))throw new FormatException("表里 ID 与 TSV 不一致。");
                    if(q.WantShow>=0 && q.WantShow!=(((uint)q.WantS<<16)|(uint)q.WantT)%1000000)throw new FormatException("表里 ID 与显示 ID 不一致。");
                }
                return q;
            }
            if(Task==2){
                var liveEgg=nursery??(Save!=null?Egg7.FromSave(Save):null);
                if(liveEgg==null)throw new InvalidOperationException(EggError??"请先在寄放屋寄放两只可生蛋的亲本。");
                q.Eggs=liveEgg;
                q.Filter=Filter();
                q.Only=OnlyShiny;
                return q;
            }
            int t=Number("tid","表 ID",65535,-2),s=Number("sid","里 ID",65535,-2);
            q.Filter=Filter();
            q.Only=OnlyShiny;
            var plan=q.Plan=new MainPlan {TID=t,SID=s,Charm=input["charm"]=="1",Extra=Number("extra","附加消耗",10000,0),SyncNature=int.Parse(input["sync"])};
            if(Task==1){
                q.Site=Source;
                q.Site.Configure(plan);
            }else{
                plan.Kind=MainKind.Wild;
                q.Area=areas[int.Parse(input["place"])];
                q.WildId=int.Parse(input["species"]);
                plan.LevelMin=q.Area.Min;
                plan.LevelMax=q.Area.Max;
            }
            return q;
        }
    }
}
