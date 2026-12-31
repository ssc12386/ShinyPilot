using System;
using System.IO;
using System.Drawing;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Globalization;

#if !GEN7_DATA_ONLY
// The existing console locale component uses this view when checking exported metadata.
class Profile {
 public int Language {get;set;} public int ConsoleRegion {get;set;} public int Country {get;set;}
 public int Region {get;set;} public int Pattern {get;set;}
 public string LocaleText {get{return Country+" / "+Region;}}
 public string PatternText {get{return Pattern.ToString();}}
}
#endif
static class DB {
 public static readonly string[] Games={"SN","MN","US","UM"}, Titles={"太阳","月亮","究极之日","究极之月"};
 public static readonly int[] TitlesId={0x164800,0x175e00,0x1b5000,0x1b5100};
 public static readonly string[] Natures="勤奋 怕寂寞 勇敢 固执 顽皮 大胆 坦率 悠闲 淘气 乐天 胆小 急躁 认真 爽朗 天真 内敛 慢吞吞 冷静 害羞 马虎 温和 温顺 自大 慎重 浮躁".Split();
 public static readonly string[] Stats="HP 攻击 防御 特攻 特防 速度".Split(), Gender={"♂","♀","—"};
 public static readonly int[] Order={0,1,2,4,5,3};
#if !GEN7_DATA_ONLY
 public static string Store=Directory.Exists(@"LocalData\ShinyPilot-Gen7")?@"LocalData\ShinyPilot-Gen7\run":Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ShinyPilot7");
 public static Image Icon(string name){using(var s=Resource(name+".png"))using(var i=Image.FromStream(s))return new Bitmap(i);}
#endif
 public static Stream Resource(string name){return Assembly.GetExecutingAssembly().GetManifestResourceStream(name);}
 public static IEnumerable<string> Lines(string name){using(var r=new StreamReader(Resource(name))){string s;while((s=r.ReadLine())!=null)yield return s;}}
 public static readonly string[][] Dex=Lines("dex.tsv").Select(l=>l.Split('\t')).ToArray();
 public static readonly Area[] Areas=Lines("areas.tsv").Where(l=>l[0]=='0'||l[0]=='1').Concat(Lines("alola-field.tsv")).Select(l=>new Area(l)).ToArray();
 public static readonly Area[] Fishing=Lines("alola-fish.tsv").Select(l=>new Area(l)).ToArray();
 public static string Name(int id){
   int species=id&2047,form=id>>11;
   if(species>=Dex.Length)return "#"+species;
   string s=Dex[species][0];
   if(form==0)return s;
   if(species==25 && form==7)return "搭档帽皮卡丘";
   if(species==423 || species==422)return s+"·东海";
   if(species==745)return s+(form==1?"·黑夜":"·黄昏");
   if(species==741 && form<=3)return s+new[]{"","·啪滋","·呼拉","·轻盈"}[form];
   if(species>=669&&species<=671&&form<=4)return s+new[]{"","·黄花","·橙花","·蓝花","·白花"}[form];
   if(form==1 && Array.IndexOf(new[]{19,20,26,27,28,37,38,50,51,52,53,74,75,76,88,89,103,105},species)>=0)return s+"·阿罗拉";
   return s+"·形态"+form;
 }
 public static int Ratio(int id){return int.Parse(Dex[id&2047][1]);}
 public static int Perfect(int id){return int.Parse(Dex[id&2047][2]);}
 public static string IVs(int[] iv){return string.Join(" / ",Order.Select(i=>iv[i].ToString()));}
#if !GEN7_DATA_ONLY
 public static string SavePath(string root,int v){
   string z=new string('0',32);
   return Path.Combine(root,"Azahar","sdmc","Nintendo 3DS",z,z,"title","00040000",TitlesId[v].ToString("x8"),"data","00000001","main");
 }
 public static void Fresh(string path,byte[] data){using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))f.Write(data,0,data.Length);}
#if GEN7_LIVE
 public static string StartFolder(int v,Save7 save,int language,string store,ConsolePlace place=null){
#else
 public static string StartFolder(int v,Save7 save,int language,ConsolePlace place=null){
   string store=Store;
#endif
   string root=Path.Combine(store,"Sessions",DateTime.Now.ToString("yyMMdd-HHmmss")+"-"+Games[v]+"-"+Guid.NewGuid().ToString("N").Substring(0,6));
   string file=SavePath(root,v);
   if(file.Length>246)throw new IOException("存档路径过长，请将程序移至短路径。");
   Directory.CreateDirectory(root);
   if(save==null)ConsoleLocale.Prepare(root,language,place);
   else {
     if(v!=save.Version)throw new InvalidDataException("存档与游戏版本不符。");
     Directory.CreateDirectory(Path.GetDirectoryName(file));Fresh(file,save.Bytes);
     Fresh(Path.GetDirectoryName(file)+".metadata",new byte[]{0,0,4,0,1,0,0,0,1,0,0,0,1,0,0,0});
   }
   return root;
 }
 public static string Find(int v){
   string cfg=Path.Combine(Store,Games[v]+".txt");
   try{if(File.Exists(cfg)){var path=File.ReadAllText(cfg);if(File.Exists(path)&&GameImage.Inspect(path).Version==v)return path;}}catch(Exception){}
   foreach(var dir in new[]{Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Games"),@"Games\第七世代（3DS）",@"Games\第七世代（3DS）"}){
     if(!Directory.Exists(dir))continue;
     foreach(string pattern in new[]{"*.cci","*.cxi","*.3ds"})
       foreach(string file in Directory.GetFiles(dir,pattern))
         try{if(GameImage.Inspect(file).Version==v)return file;}catch(IOException){}catch(InvalidDataException){}catch(UnauthorizedAccessException){}
   }
   return null;
 }
#endif
 public static int Number(string text,string name,int max,int empty=-1){
   int value;
   if(string.IsNullOrWhiteSpace(text)&&empty>=-1)return empty;
   if(!int.TryParse(text.Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out value)||value<0||value>max)throw new Exception(name+" 请输入 0 至 "+max+" 的整数。");
   return value;
 }
 public static uint Hex(string text){
   uint seed;string input=text.Trim();if(input.StartsWith("0x",StringComparison.OrdinalIgnoreCase))input=input.Substring(2);
   if(input.Length>8||!uint.TryParse(input,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out seed))throw new Exception("请填写 1 至 8 位十六进制种子，或打开游戏后读取当前位置。");return seed;
 }
}
sealed class Area {
 public readonly int Version,Min,Max;public readonly bool Night;
 public readonly string Mode;
 public bool Fishing{get{return Mode=="fish"||Mode=="bubble";}}
 public bool Surf{get{return Mode=="water";}}
 public readonly string Place;public readonly int[] Slots,Map=new int[100];
 public Area(string text){
   var a=text.Split('\t');Version=int.Parse(a[0]);Night=a[1]=="1";Place=a[2];Min=int.Parse(a[3]);Max=int.Parse(a[4]);
   Slots=a.Skip(6).Select(int.Parse).ToArray();
   var header=a[5].Split(':');
   Mode=header.Length==2?header[0]:"legacy";
   int[] weights=header.Length==2?header[1].Split(',').Select(int.Parse).ToArray():
       a[5]=="1"?new[]{10,10,20,20,10,10,10,5,4,1}:new[]{20,20,10,10,10,10,10,5,4,1};
   if(weights.Length!=Slots.Length||weights.Any(x=>x<=0)||weights.Sum()!=100||Slots.Any(x=>x<=0||(x&2047)>807)||
      Min<1||Max<Min||Max>100)throw new InvalidDataException("遇敌表的等级、概率或物种编号无效。"+Place);
   int p=0;
   for(int i=0;i<weights.Length;i++)for(int j=0;j<weights[i];j++)Map[p++]=Slots[i];
 }
 public override string ToString(){return Place+"   Lv."+Min+"–"+Max;}
}
sealed class Site {
 public int Id;public string Group;public bool Gift,Locked;
 public bool Starter{get{return Id==722||Id==725||Id==728;}}
 public bool Partner{get{return Id==25 && Group=="搭档帽 · 小智";}}
 public bool SurfGift{get{return Id==25 && Group=="冲浪";}}
 public bool Berry{get{return Id==739 && Group=="树果堆";}}
 public int Perfect{get{return SurfGift?3:DB.Perfect(Id);}}
 // Only the Ultra games have verified live station profiles. A different
 // source of the same species is not necessarily the same encounter.
 bool ultra;
 internal int StationLevel(int location,bool poniBattle){
    if(!ultra||Locked)return 0;
    switch(Group){
      case "究极空间":case "究极异兽":case "波尼树林 · 异兽":return 60;
      case "搭档帽 · 小智":return Partner?21:0;
      case "冲浪":return SurfGift?40:0;
      case "树果堆":return Berry&&(location==158||poniBattle)?43:0; // Poni Wilds only
      case "初始伙伴":return Starter?5:0;
      case "化石复活":return 15;
      case "赠送":return Id==137?30:Id==772?60:Id==142||Id==803?40:0;
      default:return 0;
    }
 }
 internal bool MatchesStation(int species,int form,int level,int location,bool egg,bool poniBattle){
    return !egg&&Id==species&&form==(Partner?7:0)&&level>0&&level==StationLevel(location,poniBattle);
 }
 public void Configure(MainPlan plan){
    plan.Kind=Gift?MainKind.Gift:MainKind.Stationary;
    plan.Ability=Gift||Berry?0:1;plan.Locked=Locked;plan.GenderRatio=DB.Ratio(Id);plan.Perfect=Perfect;
    plan.PartnerCap=Partner;
    if(Partner||Starter)plan.SyncNature=-1;
 }
 public override string ToString(){return DB.Name(Id)+"   ·   "+Group+(Locked?"  [锁闪]":"");}
 public static Site[] For(int v){
    var list=new List<Site>();
    Action<string,bool,bool,int[]> add=(name,g,l,ids)=>{foreach(var n in ids)list.Add(new Site{Id=n,Group=name,Gift=g,Locked=l,ultra=v==2||v==3});};
    add("初始伙伴",true,false,new[]{722,725,728});
    if(v>1){
      add("搭档帽 · 小智",true,false,new[]{25});
      add("冲浪",true,false,new[]{25});
      add("树果堆",false,false,new[]{739});
    }
    add("赠送",true,false,v>1?new[]{803,772,137,142}:new[]{772,137,142});
    add("化石复活",true,false,new[]{408,410,564,566,138,140,345,347,696,698});
    if(v>1){
      add("究极空间",false,false,new[]{144,145,146,150,245,377,378,379,384,480,481,482,487,488,638,639,640,645,646});
      add("究极空间",false,false,v==2?new[]{243,250,381,383,483,485,641,643,716}:new[]{244,249,380,382,484,486,642,644,717});
      add("究极异兽",false,false,v==2?new[]{793,794,796,798,799}:new[]{793,795,796,797,799});
      add("波尼树林 · 异兽",false,false,new[]{v==2?806:805});
    }else add("异兽事件",false,true,v==0?new[]{793,794,796,798,799}:new[]{793,795,796,797,799});
    add("剧情",false,true,new[]{785,786,787,788,789,718,v%2==0?791:792,800,801});
    return list.ToArray();
 }
}
sealed class Criteria {
 public int Nature=-1,MinV,Gender=-1,Ability=-1;
 public int[] Natures;
 public int[] Low=new int[6],High=Enumerable.Repeat(31,6).ToArray();
 public bool Pass(int[] iv,int nature,int gender,int ability){
    if(Natures!=null&&Natures.Length>0){
      if(Array.IndexOf(Natures,nature)<0)return false;
    }else if(Nature!=-1&&Nature!=nature)return false;
    if((Gender!=-1&&Gender!=gender)||(Ability!=-1&&Ability!=ability))return false;
    int n=0;for(int i=0;i<6;i++){if(iv[i]<Low[i]||iv[i]>High[i])return false;if(iv[i]==31)n++;}return n>=MinV;
 }
 public bool Active{get{return (Natures!=null&&Natures.Length>0)||Nature!=-1||Gender!=-1||Ability!=-1||MinV!=0||Low.Any(n=>n!=0)||High.Any(n=>n!=31);}}
}
sealed class Hit {
 public int Frame,Id;public MainRow Main;public EggRow7 Egg;public string[] Cells;
 public int WalkRoll=-1;
 public string WalkStatus="";
#if !GEN7_DATA_ONLY
 public int? TrialOffset;
#endif
 public uint PID{get{return Egg==null?Main.PID:Egg.PID;}}
 public uint EC{get{return Egg==null?Main.EC:Egg.EC;}}
 public bool Shiny{get{return Egg==null?Main.Shiny:Egg.Shiny;}}
 public static Hit FromMain(int frame,int id,MainRow r,bool isId,bool wild){
    var h=new Hit{Frame=frame,Id=id,Main=r};
    if(isId){h.Cells=new[]{"+"+frame,r.ShowID.ToString("D6"),r.TID.ToString("D5"),r.SID.ToString("D5"),r.TSV.ToString("D4"),((r.SID^r.TID)&15).ToString("X")};return h;}
    h.Make(r.IV,r.Nature,r.Gender,r.Ability,true,wild?r.LevelRoll.ToString():"");return h;
 }
#if !GEN7_DATA_ONLY
 public static Hit FromTrial(FieldTrial7 t,bool wild,int wanted=0){
    var m=t.Monster;
    var r=new MainRow{TID=(int)(m.Owner&65535),SID=(int)(m.Owner>>16),Index=t.PID,Nature=m.Nature,Ability=m.Ability+1,Gender=m.Gender,IV=m.IV,EC=m.EC,PID=m.PID,Shiny=m.Shiny,LevelRoll=m.MetLevel};
    var h=FromMain(t.PID,m.Species|(m.Form<<11),r,false,wild);
    if(m.IsEgg){h.Cells[14]=t.EggUse.ToString();if(t.PID<0)h.Cells[0]="蛋种子";}
    if(t.Target>=0&&t.PID>=0)h.TrialOffset=t.PID-t.Target;
    string target=wanted!=0?DB.Name(wanted):wild?"不限":h.Cells[2];
    h.Cells=h.Cells.Take(wild||m.IsEgg?15:14).Concat(new[]{t.Target<0?"试遇":"+"+t.Target,h.TrialOffset.HasValue?h.TrialOffset.Value.ToString("+0;-0;0"):"—",t.Attempt.ToString(),t.Wait.ToString(),m.IsEgg?"+0":"+"+t.EC,
        t.Pressed<0?"—":"+"+t.Pressed,t.Delay<0?"—":t.Delay.ToString(),t.Movement==0?"—":t.Movement.ToString(),
        t.Hook<0?"—":t.Hook.ToString(),t.Matched?"一致":"待确认",target}).ToArray();
    return h;
 }
#endif
 public static Hit FromEgg(EggRow7 r){var h=new Hit{Frame=r.Frame,Egg=r};h.Make(r.IV,r.Nature,r.Gender,r.Ability+1,r.PidKnown,r.Used.ToString());return h;}
 void Make(int[] iv,int nature,int gender,int ability,bool known,string end){
    var data=new List<string>{"+"+Frame,known?(Shiny?"★":"—"):"待领",Egg!=null?(Egg.Species>0?DB.Name(Egg.Species):"蛋"):DB.Name(Id),known?PID.ToString("X8"):"领取决定",DB.Natures[nature],DB.Gender[gender],ability==3?"隐藏":ability.ToString()};
    data.AddRange(DB.Order.Select(i=>iv[i].ToString()));data.Add(EC.ToString("X8"));data.Add(end);Cells=data.ToArray();
 }
}
sealed class Search7 {
 public Blink7 Model;public int Skipped;
 public MainRng Source;public MainPlan Plan;public Egg7 Eggs;public Area Area;public Site Site;
 public int Low,High,WildId,WantShow=-1,WantT=-1,WantS=-1,WantTSV=-1;
 public int WalkMode; // 0=none/honey/fish/static, 1=walk, 2=ride
 public int WalkPreferred,WalkSecondary,WalkSkipped;
 public bool Only,Live;public Criteria Filter=new Criteria();
 public List<Hit> Hits=new List<Hit>();public int Count;
 public const int MaxRows=3000;
 public bool IsId{get{return Plan!=null&&Plan.Kind==MainKind.Id;}}
 public void Run(Func<bool> cancel){
   WalkPreferred=WalkSecondary=WalkSkipped=0;
   if(High<Low)throw new Exception("上限不能小于起点。");
   if(Site!=null&&Site.Locked)Only=false;
   if(Site!=null&&Site.Partner&&Only&&((Plan.TID^Plan.SID)>>4)==1009)
       throw new Exception("玩家 TSV 与小智相同（1009），此进度的搭档帽皮卡丘无法出闪。");
   if(Eggs!=null){
     if(Only&&!Eggs.Charm&&!Eggs.Masuda)throw new Exception("无国际孵蛋和闪耀护符时，PID 由领取时的主随机数决定。请取消「仅闪光」查看蛋属性。");
     foreach(var r in Eggs.Search(High)){
       if((r.Frame&1023)==0&&cancel())throw new OperationCanceledException();
       if(r.Frame<Low||(Only&&(!r.PidKnown||!r.Shiny))||!Filter.Pass(r.IV,r.Nature,r.Gender,r.Ability+1))continue;
       if(++Count<=MaxRows)Hits.Add(Hit.FromEgg(r));
     }return;
   }
   var pool=Source.Take(High+Plan.Extra+512);int extra=Plan.Extra;
   int[] ratio=DB.Dex.Select(i=>int.Parse(i[1])).ToArray(),perfect=DB.Dex.Select(i=>int.Parse(i[2])).ToArray();
   for(int i=Low;i<=High;i++){
      if((i&2047)==0&&cancel())throw new OperationCanceledException();
      int id=Site==null?0:Site.Id;
      if(Area!=null){
         id=Area.Map[pool[i+1]%100];if(WildId!=0&&WildId!=id)continue;
         Plan.GenderRatio=ratio[id&2047];Plan.Perfect=perfect[id&2047];Plan.Extra=extra+((id&2047)==774?1:0);
      }
      MainRow r=Plan.Roll(pool,i);
      if(IsId){
        if((WantShow!=-1&&WantShow!=r.ShowID)||(WantT!=-1&&WantT!=r.TID)||(WantS!=-1&&WantS!=r.SID)||(WantTSV!=-1&&WantTSV!=r.TSV))continue;
      }else if((Only&&!r.Shiny)||!Filter.Pass(r.IV,r.Nature,r.Gender,r.Ability))continue;
      if(Model!=null&&Model.Press(i)<0){Skipped++;continue;}
      var hit=Hit.FromMain(i,id,r,IsId,Area!=null);
      if(Area!=null&&WalkMode>0){
        int roll=(int)(pool[i]%100);
        hit.WalkRoll=roll;
        bool reachable=r.PIDIndex>=96&&(WalkMode==2?roll==0:roll<=15);
        if(!reachable){
          WalkSkipped++;
          continue;
        }
        if(WalkMode==2){
          hit.WalkStatus="推荐(0)";WalkPreferred++;
        }else if(roll<=8){
          hit.WalkStatus="推荐("+roll+")";WalkPreferred++;
        }else{
          hit.WalkStatus="可试("+roll+")";WalkSecondary++;
        }
      }
      if(++Count<=MaxRows)Hits.Add(hit);
   }
   Plan.Extra=extra;
 }
}
