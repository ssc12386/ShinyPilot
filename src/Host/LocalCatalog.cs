// The host never loads an assembly from a folder being scanned. Only the
// selected data files are used. Gen VI uses the same parser as its game module.
using System;
using System.Linq;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Threading;

static class DB {
   public static readonly string[] Games={"X","Y","AS","OR","SN","MN","US","UM"};
   public static readonly int[] TitlesId={0x55d00,0x55e00,0x11c500,0x11c400,0x164800,0x175e00,0x1b5000,0x1b5100};
   public static readonly string[] Titles={"X","Y","阿尔法蓝宝石","欧米伽红宝石","太阳","月亮","究极之日","究极之月"};
   public static string Store{get{return Path.Combine(LocalCatalog.Base,"ShinyPilot6");}}
}
internal sealed class LocalCatalog {
    internal sealed class Game {
        internal string Key,Title,Language,File,Source;
        internal int Gen;
        internal long Size;
        internal bool Saved,Variant=false;
        internal string Stamp;
        internal string Name{get{return "第"+Gen+"世代 · "+Title+(Language.Length>0?" · "+Language:"")+(Variant?" · 改版待验证":"");}}
        internal string Searchable{get{return Name+" "+Key+" "+File;}}
        public override string ToString(){return Name+"  "+Path.GetFileName(File);}
    }
    internal sealed class ScanReport {
        internal readonly List<Game> Games=new List<Game>();
        internal readonly List<string> Invalid=new List<string>();
        internal bool Truncated;
        internal int Visited;
    }
    internal static readonly StringComparer PathComparer=StringComparer.OrdinalIgnoreCase;
    static readonly string[] prefixes={"AXV","AXP","BPE","BPR","BPG","ADA","APA","CPU","IPK","IPG","IRB","IRA","IRE","IRD"};
    static readonly string[] names={"红宝石","蓝宝石","绿宝石","火红","叶绿","钻石","珍珠","白金","心金","魂银","黑","白","黑２","白２"};
    static readonly string[] gbaKeys={"ruby","sapphire","emerald","firered","leafgreen"};
    static readonly string[] allowed={".gba",".nds",".cci",".cxi",".3ds",".cia"};
    internal static string Base{get{
        string qa=ResidentHost.QA;
        return String.IsNullOrWhiteSpace(qa)?Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData):Path.GetFullPath(qa);
    }}
#if LOCAL_IMPORT
    const string StorageName="roms.tsv",ThirdProfile="Gen3LocalNoGamesMgbaWorkbenchCardsQuickSaveGen3456";
#else
    const string StorageName="added-roms.tsv",ThirdProfile="Gen3LocalMgbaWorkbenchCardsQuickSaveGen3456";
#endif
    internal static string Profile{get{return Path.Combine(Base,"ShinyPilotCombined","Suite",StorageName);}}
    internal static string GbaHome{get{
        string suffix=String.IsNullOrEmpty(ResidentHost.QA)?"Desk":"QADesk";
        return Path.Combine(Base,"ShinyPilot",ThirdProfile+suffix);
    }}
    internal readonly Dictionary<string,Game> Selected=new Dictionary<string,Game>(StringComparer.Ordinal);
    internal readonly List<string> Lost=new List<string>();
    static bool Container(string path){
        string ext=Path.GetExtension(path);
        return String.Equals(ext,".bin",StringComparison.OrdinalIgnoreCase)||String.Equals(ext,".rom",StringComparison.OrdinalIgnoreCase);
    }
    static bool Eligible(string path){
        return Container(path)||allowed.Contains(Path.GetExtension(path),StringComparer.OrdinalIgnoreCase);
    }
    static int Crc(byte[] header){
        int crc=65535;
        for(int i=0;i<350;i++){
            crc^=header[i];
            for(int b=0;b<8;b++)crc=(crc&1)==0?crc>>1:(crc>>1)^40961;
        }
        return crc;
    }
    internal sealed class ManualRequiredException : IOException {
        internal readonly int Generation;
        internal ManualRequiredException(int gen):base("文件扩展名无法确定格式。请选择对应的游戏版本，添加前会再次核对文件。"){Generation=gen;}
    }
    internal static Game Inspect(string file,string origin){
        return ReadImage(file,origin,false);
    }
    internal static Game InspectAs(string file,string origin,int gen,int game,int region){
        var g=ReadImage(file,origin,true);
        int language=g.Gen>5?-1:g.Key[3]=='J'?0:1;
        if(gen!=g.Gen||game!=Index(g)||region!=language)
            throw new InvalidDataException("所选版本或地区与文件不符。请核对游戏本体。");
        return g;
    }
    // A manual choice selects the parser, never a substitute title ID.
    // Persist the normal key/path pair. Revalidate on every load and save.
    static Game Recheck(string file,string origin,string expected){
        var g=ReadImage(file,origin,true);
        if(g.Key!=expected)throw new InvalidDataException("游戏版本已变化，请重新选择。");
        return g;
    }
    // Registration and re-open use the same bounded checks. A title code alone
    // doesn't establish that there is a program or a usable game filesystem.
    sealed class Payload : IDisposable {
        readonly Stream stream;
        readonly SHA256 digest=new SHA256Cng();
        internal Payload(Stream input){stream=input;}
        public void Dispose(){stream.Dispose();digest.Dispose();}
        internal long Length{get{return stream.Length;}}
        internal byte[] Read(long at,int n){
            if(at<0||n<0||at>stream.Length-n)throw new InvalidDataException("游戏文件不完整。");
            stream.Position=at;
            var data=new byte[n];
            int got=0;
            while(got<n){
                int count=stream.Read(data,got,n-got);
                if(count<=0)throw new InvalidDataException("游戏文件不完整。");
                got+=count;
            }
            digest.TransformBlock(data,0,n,data,0);
            return data;
        }
        internal string Finish(){
            digest.TransformFinalBlock(new byte[0],0,0);
            return Hex(digest.Hash);
        }
        static string Hex(byte[] b){return BitConverter.ToString(b).Replace("-","");}
        static long U(byte[] b,int off){return BitConverter.ToUInt32(b,off);}
        static void Require(bool ok,string reason){if(!ok)throw new InvalidDataException(reason);}
        void Sample(long start){
            var sample=Read(start,512);
            Require(sample.Any(b=>b!=sample[0]),"游戏程序或资源为空，请重新选择完整的游戏文件。");
        }
        // Matching all ten practice images is deliberate. The US engine also
        // verifies the entire file. A translated US title cannot override this.
        static readonly string[] gbaImages={
            "E911CAA1FFBF8704CD45BBE064ADE40E24EFA50DFDCE82ADF4B2899B5F733852","53D591215DE2CAB847D14FBCF8C516F0128CFA8556F1236065E0535AA5936D4E",
            "6A5FF7656531AB41D1EA9CD8F2D045AB6228405B43F3EE09EA3FF5077C0F60C9","C36C1B899503E8823EE7EB607EEA583ADCEF7EA92FF804838B193C227F2C6657",
            "33F5610B9186B4ADD09FEF68895DEB00F552B997B3D133B5A961E5123506343C","A9DEC84DFE7F62AB2220BAFAEF7479DA0929D066ECE16A6885F6226DB19085AF",
            "1E4AF44B0C75CC8649BFB8649DC4AE5850BF5358BD6B9CD0BF779C99F9DB1486","3D0C79F1627022E18765766F6CB5EA067F6B5BF7DCA115552189AD65A5C3A8AC",
            "2957B392DC09FC8DF45A660AF5493368D7BD378D299862F4CC115998E9DA0BF2","78D310D557CEEBC593BD393ACC52D1B19A8F023FEC40BC200E6063880D8531FC"
        };
        // Japanese engine looks up species data in the ROM. For a non-retail
        // file require a matching entry, startup block and initial species
        // records. This detects the base, not compatibility of all RNG layouts.
        static readonly int[] jpStats={0x1d09cc,0x1d095c,0x2f0d54,0x21118c,0x211168};
        static readonly string[] jpBoot={
            "94DA903351FD33BF3BBD0BEE4F58398289831EE0F5539AF0A06EFF5DB567E924",
            "4F4AEEF5EE5D56A5214D6A7B3151E4279F1EF0D635B503BFCFEC5F727D4A7749",
            "544A8531EA1943633E43809B202378938922C9D2F862617AD9995AE728CE691E",
            "1324A690732D43263810A25B06421E761F68C81958AB6FBF23224692AE23474F",
            "CDF4DEC7317B327AB2BD254C71E5815DC5260C6C55DB30B087FB4A281A558141"
        };
        internal void Gba(Game g,int pos,bool jp,byte[] header){
            string mismatch="已识别"+g.Name+"，但内容与支持的 v1.0 不符。请检查版本、汉化补丁或文件完整性。";
            Require(header[0xb2]==0x96,mismatch);
            stream.Position=0;
            using(var sha=new SHA256Cng()){
                g.Stamp=Hex(sha.ComputeHash(stream));
                if(g.Stamp==gbaImages[2*pos+(jp?0:1)])return;
                Require(jp,mismatch);
                var boot=Read(0,4).Concat(Read(192,8192)).Concat(Read(jpStats[pos],56)).ToArray();
                Require(Hex(sha.ComputeHash(boot))==jpBoot[pos],mismatch);
                Sample(0x100000);Sample(0x180000);
#if LOCAL_IMPORT
                g.Variant=true;
#else
                // This edition restores the ten embedded work files itself.
                throw new InvalidDataException("已识别"+g.Name+"改版。完整版使用内置三代游戏，未替换。可用精简版单独核对。");
#endif
            }
        }
        internal void Ds(byte[] h){
            const string reason="NDS 程序段或文件表不完整，请检查文件。";
            long used=U(h,128),origin=U(h,132);
            Require(origin>=512&&origin<=used&&used<=Length&&h[20]>=8&&h[20]<=12&&used<=(131072L<<h[20]),reason);
            long arm9=U(h,32),len9=U(h,44),arm7=U(h,48),len7=U(h,60);
            long names=U(h,64),nameBytes=U(h,68),fat=U(h,72),bytes=U(h,76);
            long[] start={arm9,arm7,names,fat},size={len9,len7,nameBytes,bytes};
            for(int i=0;i<4;i++){
                Require(start[i]>=origin&&start[i]+size[i]<=used,reason);
                for(int j=0;j<i;j++)Require(start[i]+size[i]<=start[j]||start[j]+size[j]<=start[i],reason);
            }
            Require(len9>=1024&&len7>=1024&&nameBytes>=9&&bytes>=8&&bytes<=524288&&(bytes&7)==0,reason);
            Sample(arm9);Sample(arm9+len9/2);Sample(arm7);Sample(arm7+len7/2);
            var root=Read(names,8);
            int dirs=BitConverter.ToUInt16(root,6);
            Require(dirs>0&&U(root,0)>=8L*dirs&&U(root,0)<nameBytes&&BitConverter.ToUInt16(root,4)<bytes/8,reason);
            var table=Read(fat,(int)bytes);
            long biggest=0,asset=0;
            for(int i=0;i<table.Length;i+=8){
                long first=U(table,i),end=U(table,i+4);
                Require(first<=end&&end<=used&&(end==first||first>=origin),reason);
                if(end-first>biggest){biggest=end-first;asset=first;}
            }
            Require(biggest>=1024,reason);
            Sample(asset);Sample(asset+biggest/2);
        }
        internal void Ctr(byte[] header,GameImage info){
            const string reason="3DS 程序段或游戏资源不完整，请选择可直接加载的本体。";
            long start=info.Offset;
            if(Encoding.ASCII.GetString(header,256,4)=="NCSD"){
                start=U(header,0x120)*512;
                long part=U(header,0x124)*512;
                Require(part>=info.Length&&start+part<=Length,reason);
            }
            byte[] app=Read(start,512);
            long exe=U(app,0x1a0)*512,exSize=U(app,0x1a4)*512,rom=U(app,0x1b0)*512,romSize=U(app,0x1b4)*512;
            Require(exe>=512&&exSize>=1536&&exe+exSize<=rom&&romSize>=4608&&rom+romSize<=info.Length,reason);
            var entry=Read(start+exe,16);
            long code=U(entry,8)+512,count=U(entry,12);
            Require(count>=1024&&code+count<=exSize,reason);
            Sample(start+exe+code);Sample(start+exe+code+count/2);
            Require(Encoding.ASCII.GetString(Read(start+rom,4))=="IVFC",reason);
            Sample(start+rom+4096);
        }
    }
    static Game ReadImage(string file,string origin,bool manual){
        if(String.IsNullOrWhiteSpace(file)||file.Length<3||file[1]!=':'||(file[2]!='\\'&&file[2]!='/')||!Path.IsPathRooted(file)||file.IndexOfAny(new[]{'\t','\r','\n'})>=0)
           throw new InvalidDataException("请选择本机上的游戏文件。");
        string path=Path.GetFullPath(file);
        if(path.StartsWith(@"\\",StringComparison.Ordinal)||path.IndexOf(':',2)>=0)
            throw new InvalidDataException("请选择本机文件。");
        var info=new FileInfo(path);
        if(!info.Exists||(info.Attributes&(FileAttributes.ReparsePoint|FileAttributes.Offline))!=0)
           throw new InvalidDataException("文件不在本机或已移动。");
        string ext=info.Extension.ToLowerInvariant();
        if(new[]{".zip",".rar",".7z",".gz",".tar",".sav",".dsv",".sgm",".state",".exe",".dll",".lnk",".bat",".cmd",".ps1"}.Contains(ext))
            throw new InvalidDataException("请选择已解压的游戏本体，不能使用压缩包、存档或程序文件。");
        using(var p=new Payload(File.OpenRead(path))){
            var item=new Game{File=path,Source=origin,Language="",Size=p.Length};
            if(item.Size<512)throw new InvalidDataException("文件头不完整。");
            return ReadPayload(item,ext,p,manual);
        }
    }
    static Game ReadPayload(Game item,string ext,Payload p,bool manual){
        string path=item.File;
        byte[] data=p.Read(0,512);
        bool standard=Eligible(path)&&!Container(path);
        if(!standard){
           int gba=Array.IndexOf(prefixes,Encoding.ASCII.GetString(data,0xac,3));
           int nds=Array.IndexOf(prefixes,Encoding.ASCII.GetString(data,12,3));
           if(gba>=0&&gba<5&&item.Size<=16L*1048576)ext=".gba";
           else if(nds>=5)ext=".nds";
           else if(Encoding.ASCII.GetString(data,256,4)=="NCSD"||Encoding.ASCII.GetString(data,256,4)=="NCCH")ext=".3ds";
           else if(BitConverter.ToUInt32(data,0)==0x2020)ext=".cia";
           else throw new InvalidDataException("未识别到受支持的游戏本体。请确认文件已解压且完整。");
        }
        if(ext!=".gba"&&ext!=".nds"){
            GameImage image;
            try{image=GameImage.Inspect(path);}
            catch(InvalidDataException error){
               if(error.Message.Contains("为加密文件"))throw;
               throw new InvalidDataException("无法读取 3DS 游戏本体。请检查文件是否完整，安装包仅支持未加密的 X／Y 原版。",error);
            }
            if(image.Version>=4&&(image.Offset!=0||(ext!=".3ds"&&ext!=".cci"&&ext!=".cxi")))
                throw new InvalidDataException("七代请选 .3ds、.cci 或 .cxi 游戏本体。");
            p.Ctr(data,image);item.Stamp=p.Finish();
            item.Gen=image.Version>=4?7:6;item.Key=DB.Games[image.Version];item.Title=DB.Titles[image.Version];item.Language="多语言";
            if(!standard&&!manual&&!Container(path))throw new ManualRequiredException(item.Gen);
            return item;
        }
        item.Key=Encoding.ASCII.GetString(data,ext==".gba"?0xac:12,4);
        int pos=Array.IndexOf(prefixes,item.Key.Substring(0,3));
        if(pos<0||((pos<5)!=(ext==".gba")))throw new InvalidDataException("无法识别该版本。");
        bool jp=item.Key[3]=='J';
        if(!jp&&item.Key[3]!=(pos>=10?'O':'E'))throw new InvalidDataException("目前支持日版和美版。");
        item.Gen=pos<5?3:pos<10?4:5;
        item.Language=jp?"日版":"美版";item.Title=names[pos];
        if(item.Gen==3){
            int check=0x19;
            for(int i=0xa0;i<0xbe;i++)check+=data[i];
            if(data[0xbc]!=0||item.Size!=(long)(jp&&pos<2?8:16)*1048576L||(check&255)!=0)
                throw new InvalidDataException("已识别"+item.Name+"，大小、修订号或校验不符。三代需要完整的 v1.0。");
            p.Gba(item,pos,jp,data);
        }else{
            bool proper=item.Gen==4?item.Size>=32L*1048576&&item.Size<=128L*1048576:
                data[20]>=10&&data[20]<=12&&item.Size>=128L*1048576&&item.Size<=536870912L;
            if(!proper||item.Size<BitConverter.ToUInt32(data,128)||Crc(data)!=BitConverter.ToUInt16(data,350))
                throw new InvalidDataException("NDS 长度或文件头校验不通过。");
            p.Ds(data);item.Stamp=p.Finish();
        }
        if(!standard&&!manual&&!Container(path))throw new ManualRequiredException(item.Gen);
        return item;
    }
    static bool BadFile(Exception ex){
        return ex is IOException||ex is UnauthorizedAccessException||ex is InvalidDataException||
           ex is ArgumentException||ex is NotSupportedException||ex is OverflowException||ex is System.Security.SecurityException;
    }
    internal void ReadSaved(){
        Selected.Clear();Lost.Clear();
        try{
           foreach(string line in StoredRows()){
               string[] fields=line.Split('\t');
               if(fields.Length!=2||fields[0].Length>4){if(line.Length>0)Lost.Add("无效记录");continue;}
               try{
                   var g=Recheck(fields[1],"已选",fields[0]);
#if LOCAL_IMPORT
                   if(g.Gen==3&&!PathComparer.Equals(g.File,GbaPath(g)))
                       throw new InvalidDataException("三代工作路径已变化，请重新添加。");
#endif
                   g.Saved=true;Selected[g.Key]=g;
               }catch(Exception ex){if(!BadFile(ex))throw;Lost.Add(fields[0]);}
           }
        }catch(Exception ex){if(!BadFile(ex))throw;Lost.Add("文件列表");}
    }
    internal void Apply(){
#if LOCAL_IMPORT
        // Only game codes, never file paths, cross into the embedded Tk workspace.
        Environment.SetEnvironmentVariable("SHINYPILOT_LOCAL_GBA","|"+String.Join("|",Selected.Values.Where(g=>g.Gen==3).Select(g=>g.Key))+"|");
#endif
        foreach(var key in AllKeys()){
            Game g;
            AppDomain.CurrentDomain.SetData("ShinyPilot.Local."+key,Selected.TryGetValue(key,out g)?g.File:null);
        }
        ApplyOtherUltraGames();
    }
    // Borrow only validated Ultra titles. Keep them out of Selected so Save cannot
    // copy another edition's settings into this one.
    void ApplyOtherUltraGames(){
        if(Selected.ContainsKey("US")&&Selected.ContainsKey("UM"))return;
        var other=Path.Combine(Path.GetDirectoryName(Profile),StorageName=="roms.tsv"?"added-roms.tsv":"roms.tsv");
        try{
            if(!File.Exists(other)||new FileInfo(other).Length>262144)return;
            foreach(string line in File.ReadLines(other,new UTF8Encoding(false,true)).Take(64)){
                string[] fields=line.Split('\t');
                string key=fields[0];
                if(fields.Length!=2||(key!="US"&&key!="UM")||Selected.ContainsKey(key)||Lost.Contains(key))continue;
                try{
                    var g=Recheck(fields[1],"另一版本",key);
                    if(g.Gen==7&&g.Key==key)AppDomain.CurrentDomain.SetData("ShinyPilot.Local."+key,g.File);
                }catch(Exception ex){if(!BadFile(ex))throw;}
            }
        }catch(Exception ex){if(!BadFile(ex))throw;}
    }
    static IEnumerable<string> AllKeys(){
       foreach(string key in prefixes){yield return key+"J";yield return key+(key.StartsWith("IR")?"O":"E");}
       foreach(string key in DB.Games)yield return key;
    }
    internal static int Index(Game g){
        if(g.Gen>=6)return Array.IndexOf(DB.Games,g.Key)-(g.Gen==7?4:0);
        int i=Array.IndexOf(prefixes,g.Key.Substring(0,3));
        return i<5?i:i<10?i-5:i-10;
    }
    internal static IEnumerable<string> Roots(){
        string home=AppDomain.CurrentDomain.BaseDirectory;
        foreach(string n in new[]{"roms","ROM","游戏"})yield return Path.Combine(home,n);
        if(!String.IsNullOrEmpty(ResidentHost.QA)){
            yield return Path.Combine(Base,"游戏");
            yield break;
        }
        string desktop=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        yield return Path.Combine(desktop,"宝可梦游戏合集（第三至第五世代）");
        yield return Path.Combine(desktop,"ROM");
        yield return Path.Combine(desktop,"游戏");
        foreach(var n in new[]{"Gen3LocalMgbaWorkbenchCardsQuickSaveGen3456Desk","Gen3LocalNoGamesMgbaWorkbenchCardsQuickSaveGen3456Desk"})
            foreach(var lang in new[]{"jp","us"})yield return Path.Combine(Base,"ShinyPilot",n,lang,"work");
        yield return Path.Combine(Base,"ShinyPilot6","Games");
        yield return Path.Combine(Base,"ShinyPilot5","Cartridges");
        yield return Path.Combine(Base,"ShinyPilot4","游戏");
    }
    internal ScanReport Scan(IEnumerable<string> inputs,CancellationToken token){
        var r=new ScanReport();
        var files=new HashSet<string>(PathComparer);
        var folders=new HashSet<string>(PathComparer);
        var work=new Queue<KeyValuePair<string,int>>();
        foreach(var e in Selected.Values){r.Games.Add(e);files.Add(e.File);}
        bool defaults=inputs==null;
        Action<string,int> add=(name,depth)=>work.Enqueue(new KeyValuePair<string,int>(name,depth));
        foreach(string item in inputs??Roots())add(item,defaults?3:7);
        if(defaults){
            add(AppDomain.CurrentDomain.BaseDirectory,0);
            if(String.IsNullOrEmpty(ResidentHost.QA)){
               add(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),0);
               add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads"),0);
            }
        }
        while(work.Count>0){
           token.ThrowIfCancellationRequested();
           if(r.Visited>16000||r.Games.Count>=350){r.Truncated=true;break;}
           var node=work.Dequeue();string path=node.Key;
           try{
              path=Path.GetFullPath(path);
              if(path.StartsWith(@"\\",StringComparison.Ordinal))continue;
              if(Directory.Exists(path)){
                  if(!folders.Add(path)||(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)continue;
                  foreach(string f in Directory.EnumerateFileSystemEntries(path)){
                      token.ThrowIfCancellationRequested();
                      if(++r.Visited>16000){r.Truncated=true;break;}
                      if(Eligible(f)||node.Value>0&&Directory.Exists(f))add(f,node.Value-1);
                  }
              }else if(Eligible(path)&&files.Add(path)){
                  if(!File.Exists(path)&&defaults)continue;
                  var e=Inspect(path,"找到");r.Games.Add(e);
              }else if(!defaults&&!Eligible(path)&&File.Exists(path)){
                  r.Invalid.Add(Path.GetFileName(path)+"  请选择解压后的游戏文件。");
              }
           }catch(Exception ex){
             if(!BadFile(ex))throw;
             if(!defaults||Eligible(path))r.Invalid.Add(Path.GetFileName(path)+"  "+ex.Message);
           }
        }
        return r;
    }
    internal string StartupImport(){
        string root=String.IsNullOrEmpty(ResidentHost.QA)?AppDomain.CurrentDomain.BaseDirectory:Base;
        try{return ImportFolder(Path.Combine(root,"ROM"));}
        catch(Exception ex){if(!BadFile(ex))throw;return "ROM 目录未能自动导入。"+ex.Message;}
    }
    // Only dedicated folders next to the portable app are automatic.
    // The ordinary picker remains the only way to replace a binding.
    internal string ImportFolder(string folder){
        if(Lost.Contains("文件列表"))return "游戏列表无法读取，已保留原文件。";
        if(!Directory.Exists(folder))return "";
        var report=Scan(new[]{folder},CancellationToken.None);
        if(report.Truncated)return "ROM 目录过大，请按 Ctrl+Shift+R 分批导入。";
        int added=0,conflict=0,variant=0;
        var issues=new List<string>(report.Invalid);
        foreach(var set in report.Games.Where(x=>!x.Saved).GroupBy(x=>x.Key)){
            Game previous;
            if(set.Count()!=1||Lost.Contains(set.Key)){conflict++;continue;}
            var game=set.Single();
            if(Selected.TryGetValue(set.Key,out previous)){
                if(game.Gen!=3||previous.Stamp!=game.Stamp)conflict++;
                continue;
            }
            try{Register(game,true);added++;if(game.Variant)variant++;}
            catch(Exception ex){if(!BadFile(ex))throw;issues.Add(ex.Message);}
        }
        if(added+conflict+issues.Count==0)return "";
        string text="ROM 目录已添加 "+added+" 个版本。";
        if(conflict>0)text+=" "+conflict+" 个版本存在冲突，未替换。";
        if(variant>0)text+=" "+variant+" 份改版的自动操作尚未验证。";
        if(issues.Count>0)text+=" "+issues.Count+" 个文件未导入。"+issues[0];
#if LOCAL_IMPORT
        return text+"  Ctrl+Shift+R 管理本机游戏";
#else
        return text+"  可在右上角添加 ROM。";
#endif
    }
    static bool SameData(string a,string b){
       if(PathComparer.Equals(a,b))return true;
       using(var one=File.OpenRead(a))using(var two=File.OpenRead(b))
       using(var sha=new SHA256Cng())return one.Length==two.Length&&sha.ComputeHash(one).SequenceEqual(sha.ComputeHash(two));
    }
    static string GbaPath(Game g){
       string lang=g.Key[3]=='J'?"jp":"us";
       return Path.Combine(GbaHome,lang,"work",gbaKeys[Index(g)]+"_"+lang+".gba");
    }
    static string[] StoredRows(){
        if(!File.Exists(Profile))return new string[0];
        if(new FileInfo(Profile).Length>262144)throw new InvalidDataException("游戏列表过大，未修改原文件。");
        var rows=File.ReadAllLines(Profile,new UTF8Encoding(false,true));
        if(rows.Length>64)throw new InvalidDataException("游戏列表过长，未修改原文件。");
        return rows;
    }
    static FileStream BeginUpdate(){
        Directory.CreateDirectory(Path.GetDirectoryName(Profile));
        return new FileStream(Profile+".lck",FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None,1,FileOptions.DeleteOnClose);
    }
    static string Binding(Game g){
#if LOCAL_IMPORT
        if(g.Gen==3)return g.Key+"\t"+GbaPath(g);
#endif
        return g.Key+"\t"+g.File;
    }
    static void WriteRows(List<string> rows,IEnumerable<Game> additions){
        if(File.Exists(Profile)&&(File.GetAttributes(Profile)&(FileAttributes.ReparsePoint|FileAttributes.ReadOnly))!=0)
            throw new IOException("游戏列表不可写，原文件已保留。");
        if(rows.Count>64||Encoding.UTF8.GetByteCount(String.Join("\r\n",rows))>262140)
            throw new InvalidDataException("游戏列表过大，未修改原文件。");
        string tmp=Profile+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.WriteAllLines(tmp,rows,new UTF8Encoding(false));
            foreach(var game in additions)PrepareGba(game);
            if(File.Exists(Profile))File.Replace(tmp,Profile,null);else File.Move(tmp,Profile);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    static Game CheckedSelection(Game item){
        var g=Recheck(item.File,"已选",item.Key);
        if(g.Gen!=item.Gen||g.Size!=item.Size||g.Stamp!=item.Stamp)
            throw new InvalidDataException("文件已变化，请重新选择。");
        return g;
    }
    static void CheckGba(Game g){
        if(g.Gen!=3)return;
        string target=GbaPath(g);
        if(File.Exists(target)&&((File.GetAttributes(target)&FileAttributes.ReparsePoint)!=0||!SameData(g.File,target)))
            throw new InvalidDataException("该版本已有不同的三代工作副本，未覆盖。");
    }
    static void PrepareGba(Game g){
        if(g.Gen!=3)return;
        string target=GbaPath(g);
        if(!File.Exists(target)){
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            string copy=target+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                File.Copy(g.File,copy,false);
                if(!SameData(copy,g.File))throw new IOException("三代游戏副本校验失败。");
                File.Move(copy,target);
            }finally{if(File.Exists(copy))File.Delete(copy);}
        }else CheckGba(g);
#if LOCAL_IMPORT
        g.File=target;
#endif
    }
    // The automatic scanner is append-only. Take the profile lock before
    // staging a work file so a stale scan cannot install a conflicting copy.
    internal void Register(Game g){ Register(g,false); }
    void Register(Game g,bool onlyNew){
        using(var source=File.OpenRead(g.File)){
            var next=CheckedSelection(g);
            using(var mutex=BeginUpdate()){
                var lines=new List<string>();
                foreach(var line in StoredRows()){
                    if(line.StartsWith(next.Key+"\t",StringComparison.Ordinal)){
                        if(onlyNew)throw new IOException("版本已有记录，请通过添加 ROM 确认替换。");
                        Game previous;
                        if(Selected.TryGetValue(next.Key,out previous)&&
                           !PathComparer.Equals(previous.File,line.Substring(next.Key.Length+1)))
                            throw new IOException("游戏列表已变化，请重新打开。");
                    }else if(line.Length!=0)lines.Add(line);
                }
                lines.Add(Binding(next));
                WriteRows(lines,new[]{next});
            }
            g.File=next.File;g.Saved=true;Selected[g.Key]=g;Lost.RemoveAll(x=>x==g.Key);
        }
    }
    internal void Save(IEnumerable<Game> games){
        var chosen=new Dictionary<string,Game>();
        var guards=new List<FileStream>();
        try{
            foreach(var item in games){
                guards.Add(File.OpenRead(item.File));
                var g=CheckedSelection(item);
                if(chosen.ContainsKey(g.Key))throw new InvalidDataException("同一版本被选了两次。");
                CheckGba(g);chosen.Add(g.Key,g);
            }
            using(var mutex=BeginUpdate()){
                var lines=new List<string>();
                foreach(var line in StoredRows()){
                    if(line.Length==0)continue;
                    string[] fields=line.Split('\t');
                    Game old;
                    if(fields.Length==2&&Selected.TryGetValue(fields[0],out old)){
                        if(!PathComparer.Equals(old.File,fields[1]))throw new IOException("游戏列表已变化，请重新打开。");
                        continue; // An explicitly deselected, previously present item.
                    }
                    if(fields.Length==2&&chosen.ContainsKey(fields[0])){
                        if(!Lost.Contains(fields[0])&&!PathComparer.Equals(chosen[fields[0]].File,fields[1]))
                            throw new IOException("游戏列表已变化，请重新打开。");
                        continue;
                    }
                    lines.Add(line); // Keep unavailable or concurrently added paths.
                }
                lines.AddRange(chosen.Values.Select(Binding).OrderBy(s=>s));
                WriteRows(lines,chosen.Values);
                foreach(var g in chosen.Values)g.Saved=true;
            }
        }finally{foreach(var source in guards)source.Dispose();}
        Selected.Clear();foreach(var item in chosen)Selected.Add(item.Key,item.Value);
        Lost.RemoveAll(k=>chosen.ContainsKey(k));
    }
}
