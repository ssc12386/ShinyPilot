using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

// ORAS stores the location ID for the current field separately from the saved
// coordinates. Require the allocation signature as well as the adjacent links.
static class ScentMap {
 public const string Auto="自动识别当前位置";
 internal static int KalosZone(byte[] b,int off){
   // Cross-check the loaded field descriptor with a separate scene object.
   if(b==null||off<0||off>b.Length-630098)return -1;
   int z=off+589880;
   if(BitConverter.ToUInt32(b,z+8)!=0x08CEB9D0)return -1;
   int id=BitConverter.ToUInt16(b,z);
   return id==BitConverter.ToUInt16(b,off+630096)?id:-1;
 }
 internal static int ReadKalos(byte[] b,int off){
   int id=KalosZone(b,off);
   switch(id){
     case 262:return 28;
     case 264:return 38;
     case 266:return 42;
     case 268:return 50;
     case 269:return 54;
     case 270:return 62;
     case 273:return 68;
     case 275:return 74;
     case 276:return 78;
     case 279:return 88;
     case 281:return 92;
     case 282:return 96;
     case 283:return 100;
     case 305:case 306:case 307:case 308:return 56;
     case 314:case 315:case 316:case 317:return 82;
     case 318:return 98;
     case 322:case 324:case 326:case 328:return 104;
     case 334:return 134;
     case 343:case 344:case 345:case 347:case 348:return 140;
     case 357:return 112;
     default:return WildPlaces.Kalos(id);
   }
 }
 public static int Read(byte[] bytes,int offset){
   int p=offset+0xe0950;
   if(p<12||p>bytes.Length-20||
      BitConverter.ToUInt32(bytes,p+4)!=0x5544||BitConverter.ToUInt32(bytes,p+8)!=0x78||
      BitConverter.ToUInt32(bytes,p+12)!=0x08D36734||BitConverter.ToUInt32(bytes,p+16)!=0x08D36800)return -1;
   int id=BitConverter.ToInt32(bytes,p);
   // A subarea descriptor can replace the empty slot. Accept the pair
   // seen in Meteor Falls only, never a free-form location hint.
   uint sub=BitConverter.ToUInt32(bytes,p-4);
   if(sub!=uint.MaxValue&&!(id==272&&sub==0x000A006B))return -1;
   return id>=170&&id<=354&&(id&1)==0?id:-1;
 }
 // Only locations with a horde table. Indoor floors can share a location ID.
 public static string Place(int id){
   if((id&1)!=0)return null;
   if(id>=204&&id<=248&&!(id>=212&&id<=220)&&id!=246)return (101+(id-204)/2)+"号道路(丰缘)";
   switch(id){
    case 28:return "5号道路";
    case 38:return "7号道路";
    case 42:return "8号道路";
    case 50:return "10号道路";
    case 54:return "11号道路";
    case 62:return "12号道路";
    case 68:return "14号道路";
    case 74:return "15号道路";
    case 78:return "16号道路";
    case 88:return "18号道路";
    case 92:return "19号道路";
    case 96:return "20号道路";
    case 100:return "21号道路";
    case 56:return "镜穴";
    case 82:return "冰结洞窟";
    case 98:return "宝可梦村";
    case 104:return "冠军之路";
    case 134:return "串连地洞";
    case 140:return "终结洞窟";
    case 112:return "蔚蓝湾";
    case 272:return "流星瀑布";case 274:return "卡绿隧道";case 280:return "石之洞窟";
    case 282:return "橙华森林";case 286:return "凹凸山道";case 288:return "烈焰小径";
    case 290:return "送神山";case 294:return "海底洞窟";case 296:return "觉醒神殿";
    case 298:return "冠军之路";case 300:return "浅滩洞穴";case 302:return "新紫堇";
    case 312:return "天旱石窟";case 316:return "天空之柱";case 324:return "狩猎地带";
    default:return null;
   }
 }
 public static string Short(string place){return (place??"").Replace("(丰缘)","");}
 public static string Area(string place){return place.Split('·')[0].Trim();}
 public static readonly string[] Areas=Enumerable.Range(170,185).Select(Place).Where(x=>x!=null).ToArray();
 static readonly string[] KalosAreas=Enumerable.Range(1,169).Select(Place).Where(x=>x!=null).ToArray();
 public static string[] AreasFor(int version){return version<2?KalosAreas:Areas;}
 public static int[] DexAt(int v,string place){
    return Route.All.Where(r=>r.V==v&&r.Kind=="群战"&&Area(r.Place)==place&&!r.Locked)
           .Select(r=>r.Number).Distinct().ToArray();
 }
 public static string SpeciesList(int version,string place){
    return string.Join("、",DexAt(version,place).Select(i=>DB.Name(i)));
 }
 // One field ID can span different floors, both halves of a road or a tide.
 // Omit duplicate, area-wide rows when explaining where a species can occur.
 public static string LocationHint(int version,string place,int id){
    var zones=Route.All.Where(r=>r.V==version&&r.Kind=="群战"&&!r.Locked&&r.Place.Contains("·")&&Area(r.Place)==place)
                   .GroupBy(r=>r.Place.Split('·')[1].Trim()).ToArray();
    if(zones.Length==0)return "";
    if(id==0)return zones.Length==1?zones[0].Key:"按地图汇总，具体种类随分区或楼层变化";
    var where=zones.Where(g=>g.Any(r=>r.Number==id)).Select(g=>g.Key).ToArray();
    return where.Length==0||where.Length==zones.Length&&zones.Length>1?"":string.Join("、",where);
 }
}

partial class Pilot {
 Picker scentArea;
 Label scentNow;
 string ScentHelp(Route route){
    string text=route.Hint;
    if(save==null)return text;
    if(save.Player.Language!=1&&save.Player.Language!=2)
       return "点「读取当前位置」查看当前地图的群战种类。自动校准仅支持日语和英语。";
    return text.Replace("あまいかおり / Sweet Scent",save.Player.Language==1?"あまいかおり":"Sweet Scent");
 }
 // A field snapshot lists the local horde table only. Timed inputs still
 // require the move cursor, a measured group and a verified RNG sequence.
 void ShowFieldHordes(State observed,bool wasPaused){
    AcceptPlace(observed);
    int map=observed==null?-1:observed.MapId;
    string place=ActionsOpen?ScentMap.Place(map):null;
    if(place==null){
       desc.Text="本次群战  ·  "+(map<0?"地图未识别":"地点编号 "+map);
       hint.Text=map<0?"未读到地图，请等画面稳定后再读。":"此处没有已核实的群战资料，请换到可发动甜甜香气的地点再读。";
       Status(hint.Text);
    }else{
       string area=ScentMap.Short(place),species=ScentMap.SpeciesList(v,place);
       desc.Text="上次读取  ·  "+area+"  ·  群战";
       string nextStep=save.Player.Language==1?"わざをつかう → あまいかおり":"USE A MOVE → Sweet Scent";
       hint.Text="可遇到"+species+"。"+(save.Player.Language==1||save.Player.Language==2?
         "打开队伍，选 "+nextStep+"。红框停在招式上，先别确认，再点「读取当前位置」算闪光帧。":"此语言暂时只查地点。");
       Status(area+"  ·  "+species+"。换地方后请重新读取。");
    }
    paused=wasPaused;
    if(!paused)FocusGame();
 }
 bool LocatedScent{get{return ready&&hunt.ScentPlace!=null;}}
 bool ReadingScent{get{return busy&&rows is ScentRows&&hunt!=null&&hunt.Calibrating;}}
 int[] LocalSpecies(){
    if(!LocatedScent)return new int[0];
    var local=ScentMap.DexAt(v,hunt.ScentPlace);
    return local.Concat(hunt.VerifiedSpecies).Distinct().ToArray();
 }
 void BuildScentArea(){
    scentArea=List(this,10);scentArea.Name="scentArea";scentArea.DropDownWidth=436;
    scentArea.SelectionChangeCommitted+=(s,e)=>Safe(()=>ChooseScentArea(scentArea.SelectedIndex));
    scentNow=LabelOn(this,10,true);scentNow.ForeColor=Skin.Navy;scentNow.Name="scentNow";
 }
 void BindScentArea(){
    if(selected==null||!selected.Scent)return;
    if(LocatedScent){
       string label=ScentMap.Short(hunt.ScentPlace);
       scentNow.Text=label+(hunt.Species>0?" · "+DB.Name(hunt.Species):"");
       tips.SetToolTip(scentNow,label+" · "+string.Join("、",LocalSpecies().Select(DB.Name)));
       return;
    }
    var places=AvailableScentSites;
    string preview=PreviewArea;
    int chosen=opened||preview!=""||areaPreview!=null?
       Array.FindIndex(places,p=>ScentMap.Short(p)==preview)+1:
       Array.IndexOf(places,ScentMap.Area(selected.Place))+1;
    Fill(scentArea,new[]{ScentMap.Auto}.Concat(places.Select(p=>ScentMap.Short(p)+" · "+ScentMap.SpeciesList(v,p))),chosen);
    tips.SetToolTip(scentArea,"下拉预览已复核地点的群战种类，读取时核对当前地图。");
 }
 void ChooseScentArea(int index){
    var places=AvailableScentSites;
    if(busy||!selected.Scent||LocatedScent||index<0||index>places.Length)return;
    if(opened&&save!=null){
       PreviewAreaOnly(index==0?"":ScentMap.Short(places[index-1]));return;
    }
    Change(0,index==0?Route.Horde(v):new Route{V=v,Task=0,Kind="群战",Place=places[index-1]});
 }
 void SetScentResult(){
    selected=hunt.MeasuredHorde();
    BindScentArea();
 }
 void ApplySpecies(int id){
    if(!LocatedScent||busy||!paused)return;
    if(id!=0&&!LocalSpecies().Contains(id))throw new InvalidOperationException("当前地点没有该群战种类，请重新选择。");
    if(id!=0&&manualTarget!=null&&manualTarget.P.Species!=id)manualTarget=null;
    hunt.Species=id;
    SetScentResult();
    RefreshRows();
 }
 string ScentResultStatus(){
    if(hunt.Species>0&&!hunt.VerifiedSpecies.Contains(hunt.Species))
       return DB.Name(hunt.Species)+"未校准，未操作游戏。可重新读取。";
    if(hunt.MissingSpecies.Length>0)return "未校准："+hunt.MissingSpecies+"。仅列已核实的目标。";
    return ScentMap.Short(hunt.ScentPlace)+" · "+string.Join("、",hunt.VerifiedSpecies.Select(DB.Name));
 }
 string ScentEmpty(){
    if(WildList&&hunt.Wanted>0&&!hunt.Measured(hunt.Wanted))return hunt.WildStatus;
    if(!LocatedScent)return "暂无匹配目标，请调整条件后重新筛选。";
    if(hunt.Species!=0&&!hunt.VerifiedSpecies.Contains(hunt.Species))return ScentResultStatus();
    return ScentResultStatus()+"\r\n没有符合条件的帧，请调整筛选条件。";
 }
}
