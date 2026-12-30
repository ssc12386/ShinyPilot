using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

// Each localized reference is bound to its exact route and language.
sealed partial class StationScene {
 public readonly string File,Heading,Note,Credit;
 public bool PositionOnly{get{return Heading!="停手画面";}}
 public bool DualScreen{get{return File.StartsWith("nursery-",StringComparison.Ordinal)||File.StartsWith("stop-",StringComparison.Ordinal)||File.StartsWith("field44-",StringComparison.Ordinal);}}
 public StationScene(string file,string heading,string note,string credit){
    File=file;Heading=heading;Note=note;Credit=credit;
 }
 // Keep visual evidence and encounter permissions independent.
 static readonly Lazy<Dictionary<string,string>> walked=new Lazy<Dictionary<string,string>>(()=>
    DB.Lines("walked-banks.tsv").Concat(DB.Lines("walked-extra.tsv")).Concat(DB.Lines("walked-ruins.tsv")).Concat(DB.Lines("walked-bridge.tsv")).Concat(DB.Lines("walked-starters.tsv"))
      .Concat(DB.Optional("walked-static44.tsv")).Concat(DB.Optional("walked-bins44.tsv"))
      .Concat(DB.Optional("walked-wild44.tsv"))
      .Select(x=>x.Split('\t')).ToDictionary(a=>a[0],a=>a[3],StringComparer.OrdinalIgnoreCase));
 internal static bool Walked(string file){return walked.Value.ContainsKey(file);}
 public string WalkInfo{get{
    string note;
    var key=File.StartsWith("field44-stop-",StringComparison.Ordinal)?File.Substring("field44-".Length):File;
    return walked.Value.TryGetValue(key,out note)?note:"";
 }}
 public string VisibleHeading(Route route){
    if(route!=null&&route.Task==2)return "领蛋确认 · "+route.Place;
    if(WalkInfo!="")return Heading=="停手画面"?"停手画面 · 实走":Heading.Replace("站位实拍","实走").Replace("示例","实走示例");
    if(route==null||route.Task==3||route.Scent||route.WaterScent||route.Smash)return Heading;
    if(route.Task==1&&route.Gift)return "停手画面";
    return Heading.Replace("站位实拍","站位示例")+" · 路线待核";
 }
 public string ApproachText(Route route){
    if(route!=null&&route.Task==2)return "站在领蛋人正下方一格即可，工具会自动对话。也可以停在图中的第一项，再点读取。\r\n\r\n";
    if(WalkInfo!="")return "图中路线  "+WalkInfo+"\r\n\r\n";
    if(route==null||route.Task==3||route.Scent||route.WaterScent||route.Smash)return "";
    if(route.Task==1&&route.Gift)return "图片用于核对最后一步，不必照着剧情画面找落脚点。\r\n\r\n";
    return "这张实拍只用于核对停手时机。从入口到图中位置的走法还未复核。\r\n\r\n";
 }
 static readonly Dictionary<Route,StationScene> jp=new Dictionary<Route,StationScene>();
 static readonly Dictionary<Route,StationScene> scenes=Load();
 internal static string LookFile(int version,int gender,int appearance,int language=2){
    if(language!=2)return "stop-"+DB.Games[version].ToLowerInvariant()+"-id-"+language+"-"+gender+"-"+appearance+".png";
    string prefix=version==1?"stop-y-":"stop-";
    return prefix+(appearance==0?(gender==1?"kalos-girl":"kalos-id"):"look-"+gender+"-"+appearance)+".png";
 }
 public static string SmashFile(int v,int lang){
    return "stop-smash-"+DB.Games[v].ToLowerInvariant()+(lang==1?"-jp":"-en")+".png";
 }
 static readonly Dictionary<string,StationScene> walkScenes=ReadWalks();
 static string WalkKey(Route r,int language){
    return DB.Games[r.V]+"|"+(language==1?"JP":language==2?"EN":"-")+"|"+r.Kind;
 }
 static Dictionary<string,StationScene> ReadWalks(){
    var table=new Dictionary<string,StationScene>();
    // Each arrow describes the captured approach, never a direction to send automatically.
    var steps=DB.Lines("ambush-steps.tsv").Select(row=>row.Split('\t')).ToDictionary(a=>a[0]);
    foreach(string row in DB.Lines("wild-views.tsv")){
       var c=row.Split('\t');
       if(c.Length!=6||!c[4].StartsWith("stop-")||!c[4].EndsWith(".png")||Path.GetFileName(c[4])!=c[4])
          throw new InvalidDataException("野生站位图记录有误。");
       string note,caption="站位实拍 · "+c[3];
       string[] step;
       string example="";
       if(c[2].EndsWith("突袭")){
          if(!steps.TryGetValue(c[5],out step)||step.Length!=3||!new[]{"向上","向下","向左","向右"}.Contains(step[1]))
             throw new InvalidDataException("缺少实拍站位方向。");
          caption="示例 · "+step[2]+" · "+step[1];
          example="图中示例选「"+step[1]+"」。请按实际位置选方向。";
       }
       switch(c[2]){
          case "群战":note="站在图中位置，在队伍里选中甜甜香气，红框停在招式名上，先别确认。";break;
          case "碎岩":note="面朝可击碎的岩石调查，等游戏询问是否使用碎岩。光标停在第一项，先别确认。";break;
          case "水面甜甜香气":note="冲浪时红框停在甜甜香气，先别确认。";break;
          case "树果摇动":note="调查会摇动的树，停在提示宝可梦出现的对话，先别确认。";break;
          case "连锁钓鱼":note="将一根钓竿设为唯一 Y 快捷道具，面向水面停稳。只校准当前这一竿。";break;
          case "灌木突袭":note="在晃动灌木旁停稳。"+example;break;
          case "骑乘":note=c[3]=="17号道路"?"骑上象牙猪进入积雪，按图示方向留出往返空间。":"骑上独角犀牛进入碎石路，按图示方向留出往返空间。";break;
          case "朋友狩猎":note="站在朋友狩猎区的草里，留出左右往返空间，点「读取当前位置」。";break;
          case "落影突袭":note="停在洞顶阴影旁，先别踩上去。"+example;break;
          case "突袭":note="冠军之路室外，停在移动鸟影的路线旁。"+example;break;
          case "沙土突袭":note="停在移动土堆的路径前，先别靠近。"+example;break;
          default:note=c[2].EndsWith("钓竿")?"把"+c[2]+"设为唯一 Y 快捷道具，面向水面。":"在遇敌区域停稳，再点读取当前位置。";break;
       }
       string key=c[0]+"|"+c[1]+"|"+c[2];
       if(c[2]=="群战"||c[2]=="碎岩")caption="停手画面 · "+c[3];
       var view=new StationScene(c[4],c[2]=="树果摇动"?"停手画面 · "+c[3].Replace("7号道路 · ",""):caption,note,c[0]+(c[1]=="JP"?" · 日语":" · 英语")+" · 本机模拟器实录");
       table.Add(key+"|"+c[3],view);
       // The X Good Rod example follows the proved Route 21 walk even if the manifest is re-sorted.
       if(!table.ContainsKey(key)||c[0]=="X"&&c[2]=="好钓竿"&&c[3]=="21号道路")table[key]=view;
    }
    return table;
 }
 public static StationScene For(Route r,int gender=0,int appearance=0,int language=2){
    StationScene shot;
    if(r!=null&&r.Task==2&&(language==1||language==2))
       return new StationScene(Hunt.EggArt(DayCareInfo.MapFor(r),language),"停手画面",r.Hint,"寄放屋 · 本机游戏截图");
    if(r!=null&&r.Task==0){
       string key=WalkKey(r,language);
       string area=r.Berry?r.Place:SiteReview.SiteArea(r.Kind,r.Place);
       if(walkScenes.TryGetValue(key+"|"+area,out shot))return shot;
       // A route-specific trigger cannot be illustrated by a different
       // cave, mount or ambush. Other methods use labelled example sites.
       if(!r.Approach&&!r.Berry&&r.Kind!="骑乘"&&walkScenes.TryGetValue(key,out shot))
          return new StationScene(shot.File,shot.Heading.Replace("站位实拍","示例"),"本图为已复核地点示例，刷取前将核对当前地图。"+shot.Note,shot.Credit);
    }
    if(r!=null&&r.Smash)return new StationScene(SmashFile(r.V,language),"停手画面 · 碎岩",r.TrialHint,DB.Titles[r.V]+" · 本机游戏截图");
    if(r!=null&&(r.Scent||r.WaterScent)){
       string key="stop-horde-"+DB.Games[r.V].ToLowerInvariant()+(language==1?"-ja":"")+".png";
       return new StationScene(key,"停手画面 · 甜甜香气","红框选中 "+(language==1?"あまいかおり":"Sweet Scent")+"，未确认。",DB.Titles[r.V]+" · 本机游戏截图");
    }
    if(r!=null&&r.V<2&&r.Task==3)return new StationScene(LookFile(r.V,gender,appearance,language),
         "停手画面","确认名字后，停在博士称赞名字的对话框。","本机游戏截图");
    StationScene scene;
    return r!=null&&r.Task==1&&(language==1?jp:scenes).TryGetValue(r,out scene)?scene:null;
 }
 public static string Label(Route r){
    var scene=For(r);
    return scene==null?"待补":scene.PositionOnly?scene.Heading:"本机双屏";
 }
 static Dictionary<Route,StationScene> Load(){
    var en=new Dictionary<Route,StationScene>();
    var entries=Route.All.Where(r=>r.Task==1).ToLookup(r=>DB.Games[r.V]+"\t"+r.Number+"\t"+r.Kind+"\t"+r.Place);
    foreach(var line in DB.Lines("stop-views.tsv")){
       var f=line.Split('\t');
       if((f.Length!=9&&f.Length!=10)||f.Length==10&&(f[2]!="垃圾桶"||f[9]=="")||(f[4]!="JP"&&f[4]!="EN")||f[8].Length!=64||
          !f[5].StartsWith("stop-view-"+f[0].ToLowerInvariant()+"-"+f[4].ToLowerInvariant()+"-",StringComparison.Ordinal)||
          !f[5].EndsWith(".png",StringComparison.Ordinal)||Path.GetFileName(f[5])!=f[5])
          throw new InvalidDataException("定点截图索引格式有误。");
       var matches=entries[string.Join("\t",f,0,4)].ToList();
       if(f.Length==10)matches.RemoveAll(m=>m.Level!=f[9]);
       if(matches.Count==0||(matches.Count>1&&(f[2]!="垃圾桶"||f.Length==10||f[6]!="共用站位")))
          throw new InvalidDataException("定点截图的版本或来源不匹配，"+f[5]);
       var note=f[3]=="高空"?matches[0].SoaringGuide:f[7];
       if(matches[0].Number==442)note="在海紫堇舱室左上角打开队伍，再退出到地图。略过「…」，停在「Shahhh! / ユラーッ！」这一句。";
       if(Hunt.HasGiftReceipt(matches[0]))note+=" 工具会自动到收到提示再校准。";
       var image=new StationScene(f[5],f[6],note,f[0]+" · "+(f[4]=="JP"?"日语":"英语")+" · 本机模拟器实录");
       foreach(var r in matches)(f[4]=="JP"?jp:en).Add(r,image);
    }
    if(jp.Count!=en.Count||en.Keys.Any(r=>!jp.ContainsKey(r)))throw new InvalidDataException("定点截图缺少对应语言。");
    return en;
 }
}
