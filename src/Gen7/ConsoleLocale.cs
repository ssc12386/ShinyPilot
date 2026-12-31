using System;
using System.IO;
using System.Text;
using System.Linq;

// Azahar's core region option selects a console region. The default NAND
// has an independent country and language. Seed ONLY an empty session's
// CFG with the user's locale. All other CFG blocks belong to Azahar.
// https://github.com/azahar-emu/azahar/blob/master/src/core/hle/service/cfg/cfg.cpp
// Geographic facts from abcboy101/vivillon data_points.json (3DS).
// Coordinates are signed fractions of a turn, latitude first (CFG B0003).
sealed class ConsolePlace {
 internal readonly int ConsoleId,Country,Region,Pattern,Coordinates;
 internal readonly string Nation,City,CountryEn,CityEn;
 internal string Title{get{return Nation+(City.Length>0?" · "+City:"");}}
 internal string Form{get{return Patterns[Pattern]+"花纹";}}
 internal string SearchAliases{get{
    // Preserve the names in the 3DS table. Accept simplified keyboard input
    // for subdivisions which the console labels in traditional Chinese.
    if(ConsoleId==6)return City.Replace('臺','台').Replace('縣','县').Replace('義','义')
       .Replace('園','园').Replace('雲','云').Replace('東','东').Replace('蘭','兰')
       .Replace('蓮','莲').Replace('門','门').Replace('連','连');
    if(Country==1&&Region==2)return "東京都";
    return "";
 }}
 internal string ConsoleName{get{return Zones[ConsoleId];}}
 internal string CoreName{get{return Core[ConsoleId];}}
 internal static readonly string[] Zones={"日区","美区","欧区","","中国大陆","韩区","港台区"};
 static readonly string[] Core={"Japan","USA","Europe","","China","Korea","Taiwan"};
 internal static readonly string[] Patterns="冰雪 雪国 雪原 大陆 庭园 高雅 花园 摩登 大海 群岛 荒野 沙尘 大河 骤雨 热带草原 太阳 大洋 热带雨林".Split();
 ConsolePlace(string line){
    var a=line.Split('\t');
    ConsoleId=int.Parse(a[0]);Country=int.Parse(a[1]);Region=int.Parse(a[2]);Pattern=int.Parse(a[3]);
    Coordinates=(int.Parse(a[4])&65535)|(int.Parse(a[5])<<16);
    Nation=a[6];City=a[7];CountryEn=a[8];CityEn=a[9];
 }
 internal static readonly ConsolePlace[] All=DB.Lines("console-locations.tsv").Select(s=>new ConsolePlace(s)).ToArray();
 internal static readonly ConsolePlace[] Selectable=All.GroupBy(p=>p.Country).SelectMany(g=>g.Where(p=>p.Region!=0||g.Count()==1)).ToArray();
 internal static ConsolePlace Find(int country,int region){return All.FirstOrDefault(p=>p.Country==country&&p.Region==region);}
 internal static ConsolePlace FromSave(Profile player){
    var place=Find(player.Country,player.Region);
    if(place!=null&&place.ConsoleId==player.ConsoleRegion)return place;
    // Older emulator saves can have unset or unusual subdivisions. Reuse
    // their recorded numeric fields without changing the original bytes.
    if(player.ConsoleRegion<0||player.ConsoleRegion>=Core.Length||Core[player.ConsoleRegion]=="")return null;
    return new ConsolePlace(player,place??Find(player.Country,0));
 }
 ConsolePlace(Profile p,ConsolePlace reference){
    ConsoleId=p.ConsoleRegion;Country=p.Country;Region=p.Region;
    Pattern=p.Pattern;Coordinates=reference==null?0:reference.Coordinates;
    Nation=reference==null?"":reference.Nation;City=reference==null?"":reference.City;
    CountryEn=reference==null?"":reference.CountryEn;CityEn=reference==null?"":reference.CityEn;
 }
 internal static ConsolePlace Default(int language){
   if(language==1)return Find(1,2);
   if(language==8)return Find(136,2)??All.First(p=>p.Country==136);
   if(language==9)return All.FirstOrDefault(p=>p.ConsoleId==4)??Find(1,2);
   if(language==10)return All.FirstOrDefault(p=>p.ConsoleId==6)??Find(1,2);
   return Find(49,2);
 }
}
static class ConsoleLocale {
 static byte[] Names(string local,string english){
    var names=new byte[0x800];
    for(int i=0;i<16;i++)Encoding.Unicode.GetBytes(i==0?local:english).CopyTo(names,i*0x80);
    return names;
 }
 internal static void Prepare(string root,int language,ConsolePlace place=null){
    if(language==0)return;
    place=place??ConsolePlace.Default(language);
    string data=Path.Combine(root,"Azahar","nand","data",new string('0',32),"sysdata","00010017","00000000");
    string file=Path.Combine(data,"config");
    // Each launch owns a fresh empty directory. Never overwrite a
    // user's NAND, an existing session, a game save or an imported file.
    if(File.Exists(file)||Directory.Exists(Path.Combine(root,"Azahar","sdmc")))
        throw new InvalidOperationException("新游戏的系统目录已在使用，请重新打开独立进度。");
    byte[] cfg=new byte[0x8000];
    const int offset=0x455c;
    using(var w=new BinaryWriter(new MemoryStream(cfg,true))){
        w.Write((ushort)5);w.Write((ushort)offset);
        Action<int,int,int> put=(key,value,size)=>{w.Write(key);w.Write(value);w.Write((ushort)size);w.Write((ushort)14);};
        put(0xA0002,language==1?0:1,1);
        put(0xB0000,place.Country<<24|place.Region<<16,4);
        put(0xB0001,offset,0x800);
        put(0xB0002,offset+0x800,0x800);
        put(0xB0003,place.Coordinates,4);
        w.Seek(offset,SeekOrigin.Begin);
        w.Write(Names(place.Nation,place.CountryEn));w.Write(Names(place.City,place.CityEn));
    }
    Directory.CreateDirectory(data);
    DB.Fresh(file,cfg);
 }
 internal static void Check(Profile p,int language,ConsolePlace place=null){
    if(language==0)return;
    if(p.Language!=language)
        throw new InvalidDataException("新档的游戏语言与开场选择不符，未自动导出。");
    place=place??ConsolePlace.Default(language);
    if(p.ConsoleRegion!=place.ConsoleId||p.Country!=place.Country||p.Region!=place.Region)
        throw new InvalidDataException("新档实际为 "+p.LocaleText+"，与所选主机地区不符，未自动导出。");
    if(p.Pattern!=place.Pattern)
        throw new InvalidDataException("彩粉蝶实际为"+p.PatternText+"，与所选"+place.Form+"不符，未自动导出。");
 }
}
