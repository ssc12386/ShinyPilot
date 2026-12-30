using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

partial class Pilot {
 // Only an observation from this session can enable a field method. A saved
 // location, a catalogue species and a matching example photo are not observations.
 int placeGeneration;
 volatile bool trackField;
 bool checkingPlace;
 string fieldPlace="",fieldLabel="";
 // A preview is display-only. Never use it for the live review or for target selection.
 string areaPreview;
 string PreviewArea{get{return checkingPlace?"":CheckedAreas.Contains(fieldPlace)?fieldPlace:areaPreview??"";}}
 bool CanRefreshArea{get{return page==0&&!busy&&!exit&&opened&&game!=null&&save!=null&&
    selected!=null&&!selected.Locked&&selected.V==v&&!ready&&rows.Count==0&&!checkingPlace&&LocateHelper28;}}
 bool CanReadArea{get{return CanRefreshArea&&watching==null&&!entering&&!preparingGame&&!askingReload;}}
 bool CanPreviewArea{get{return CanRefreshArea&&!HelperOnly28&&wantedWild==0&&
    CheckedAreas.Length>0&&!CheckedAreas.Contains(fieldPlace);}}
 void PreviewAreaOnly(string name){
    if(!CanPreviewArea||name!=""&&!CheckedAreas.Contains(name))return;
    areaPreview=name;
    BindScentArea();Buttons();
    Status(name==""?"读取当前位置时自动识别地点。":"预览"+name+"的站位，读取时会核对实际地点。");
 }
 ActionButton checkPlace;
 string[] CheckedAreas{
    get{return selected==null||page!=0?new string[0]:SiteReview.Areas(v,GuideLanguage,selected.Kind);}
 }
 bool Visit{get{return SiteReview.IsVisit(selected);}}
 string BlockedBy{
    get{
       if(!Visit)return "";
       if(page==0&&!selected.Locked&&CheckedAreas.Length>0){
          if(!opened||save==null)return "等待载入存档";
          if(checkingPlace)return "正在核对地点";
          if(fieldPlace=="")return fieldLabel==""?"地点未确认":SiteReview.Pending;
          if(wantedWild>0&&SiteReview.Area(selected)!=fieldPlace)return "与所选地点不符";
       }
       string reason=SiteReview.Block(selected,GuideLanguage,page==0?fieldPlace:null);
       if(reason!="")return reason;
       if(page==1&&selected.Missing(save)!="")return "缺少必要条件";
       return "";
    }
 }
 bool ActionsOpen{get{return !Visit||BlockedBy=="";}}
 string BlockHelp(string why){
    if(HelperOnly28)return HelperNote28();
    if(why=="缺少必要条件")return selected.Missing(save)+"。请先核对条件，读取和刷取已停用。";
    if(page==0&&CheckedAreas.Length>0&&!selected.Locked){
       var known="已复核"+string.Join("、",CheckedAreas)+(v==0&&selected.Kind=="好钓竿"?"（21 号道路限西侧）":"")+"。";
       if(checkingPlace)return "正在核对游戏中的地点，不会按键。";
       if(!opened||save==null)return known+"载入存档后自动核对地点。";
       if(why=="与所选地点不符")return "所选目标在"+SiteReview.Area(selected)+"。到达后点「读取当前位置」。";
       return (fieldLabel==""?"未能确认所在地图。":fieldLabel+"的这处站位未复核。")+known+"到达站位后点「读取当前位置」。";
    }
    if(page==1&&why==SiteReview.Pending){
       if(v<2)return "此处还没有完整的实走记录，暂不能自动读取。";
       return SiteReview.Explain(selected,why)+" 在「查找定点」里勾选「只看可选」可查看已复核项目。";
    }
    return SiteReview.Explain(selected,why);
 }
 void ShowReview(){
    string why=BlockedBy;
    string title=page==0?(selected.Scent?"甜甜香气":selected.DisplayKind):selected.Title;
    string place=page==0?fieldLabel:SiteReview.Area(selected);
    desc.Text=title+(place==""?"":"  ·  "+place)+"  ·  "+(HelperOnly28?"只读助手":why);
    desc.ForeColor=selected.Locked?Color.Firebrick:Skin.Muted;
    hint.Text=BlockHelp(why);
    tips.SetToolTip(desc,desc.Text);
 }
 void ClearPlace(){
    ++placeGeneration;trackField=checkingPlace=false;fieldPlace=fieldLabel="";areaPreview=null;
 }
 void AcceptPlace(State s){
    bool same=save!=null&&s!=null&&s.Player!=null&&SamePlayer(s.Player,save.Player);
    fieldLabel=same?SiteReview.MapName(s.MapId):"";
    fieldPlace=same&&(!HelperOnly28||ChainAccess28.AtMap(selected,save,s))?SiteReview.Field(s,selected):"";
    if(page==0&&selected!=null&&selected.Scent&&!LocatedScent)BindScentArea();
 }
 void RefreshPlace(){RefreshAreaAndThen(null);}
 void RefreshAreaAndThen(Action next){
    if(!CanRefreshArea||next!=null&&!CanReadArea)return;
    bool held=paused;
    int ticket=++placeGeneration;
    checkingPlace=true;trackField=false;fieldPlace=fieldLabel="";
    var live=game;var owner=save;var choice=selected;
    DescribeRoute(choice);Buttons();
    jobs.Enqueue(()=>{
       State now=null;
       try{if(live==game&&!exit)now=State.Decode(live.Snapshot());}
       catch(Exception ex){Console.Error.WriteLine(ex);}
       Post(()=>{
          if(ticket!=placeGeneration||owner!=save||choice!=selected||live!=game||exit||page!=0||IsDisposed||Disposing)return;
          checkingPlace=false;
          if(!opened||ready||busy){if(!ready)DescribeRoute(choice);Buttons();return;}
          AcceptPlace(now);trackField=true;
          DescribeRoute(choice);
          Status(ActionsOpen?fieldPlace+"  ·  请按站位提示停好，再读取当前位置。":BlockHelp(BlockedBy));
          Buttons();
          if(next==null||ticket!=placeGeneration||owner!=save||choice!=selected||live!=game||
             !CanReadArea||held!=paused||!(HelperOnly28?CanAssist28:ActionsOpen))return;
#if GEN3456
          if(suiteAway)return;
#endif
          Safe(next);
       });
    });
 }
 // A map transition blanks both screens. Invalidate the old approval on the
 // fade, then sample the next stable field once. Never poll large snapshots.
 int darkFrames,returnFrames;
 void TrackTransition(){
    if(!trackField||!game.Updated){if(!trackField)darkFrames=returnFrames=0;return;}
    int ticket=System.Threading.Volatile.Read(ref placeGeneration);
    var frame=game.Frame;
    if(frame==null)return;
    bool dark=true;
    for(int y=24;y<480&&dark;y+=62)for(int x=70;x<350;x+=64){
        var c=Hunt.Pixel(frame,x,y);
        if(c.R+c.G+c.B>86){dark=false;break;}
    }
    if(dark){
       returnFrames=0;
       if(++darkFrames==4)Post(()=>{
          if(ticket==placeGeneration&&trackField&&!busy&&!ready&&page==0&&rows.Count==0){
             AcceptPlace(null);DescribeRoute(selected);Buttons();
          }
       });
    }else if(darkFrames>=4){
       if(++returnFrames>=30){
          darkFrames=returnFrames=0;
          Post(()=>{if(ticket==placeGeneration&&trackField&&!busy&&!ready&&page==0)RefreshPlace();});
       }
    }else darkFrames=0;
 }
 string ReviewTag(Route r){
    if(r.Task!=1)return "";
    var tag=SiteReview.Catalogue(r,GuideLanguage);
    return tag==""?"":"   ["+tag+"]";
 }
 void InitReview(){
    checkPlace=Btn(walkthrough,"",RefreshPlace);
    checkPlace.Name="checkPlace";checkPlace.Text="核对地点";checkPlace.Soft=true;
    checkPlace.Font=Skin.Font(10,true);checkPlace.ForeColor=Skin.Blue;checkPlace.BackColor=Skin.Head;
    tips.SetToolTip(checkPlace,"只核对本局地图，不按键、不试跑。");
    target.IsMuted=o=>{var r=o as Route;return r!=null&&r.Task==1&&SiteReview.Catalogue(r,GuideLanguage)!="";};
    rodChoice.IsMuted=o=>o.ToString()!="钓鱼"&&SiteReview.Areas(v,GuideLanguage,o.ToString()).Length==0;
 }
 void LayoutReview(int pad,int tw){
    checkPlace.Visible=page==0&&opened&&save!=null&&!ready&&!selected.Locked&&LocateHelper28;
    if(!checkPlace.Visible)return;
    checkPlace.Enabled=!busy&&!checkingPlace;
    checkPlace.SetBounds(pad+tw-99,desc.Visible?(compact?4:10):5,99,compact?30:34);
    if(desc.Visible)desc.Width=Math.Max(10,tw-110);
    else hint.Width=Math.Max(10,tw-110);
    checkPlace.BringToFront();
 }
 void ApplyReview(bool ui){
    bool blocked=!ActionsOpen;
    if(blocked){
       read.Enabled=compactRead.Enabled=more.Enabled=range.Enabled=shiny.Enabled=false;
       start.Enabled=seedButton.Enabled=apply.Enabled=assist.Enabled=useMeasured.Enabled=false;
       scentArea.Enabled=CanPreviewArea&&selected.Scent;
       read.Text="读取当前位置";
       compactRead.Text=BlockedBy;
       read.Visible=ui;
       start.Visible=ui;
       read.AccessibleDescription=start.AccessibleDescription=BlockHelp(BlockedBy);
    }else{
       read.AccessibleDescription=start.AccessibleDescription="";
       assist.Enabled=apply.Enabled=!busy;
    }
    assist.Text=HelperOnly28?HelperTitle28:"连锁助手";
    if(selected.Chain)assist.Enabled=CanAssist28;
    if(page==2&&!blocked){
       start.AccessibleDescription="领取选中的蛋"+(hatchEgg.Checked?"并自动孵化":"，核对后暂停");
       compactRead.Text=read.Text;
    }
    watchButton.Enabled=watching!=null||!blocked&&!busy;
    guide.Enabled=!blocked||BlockedBy=="缺少必要条件"||BlockedBy=="等待载入存档"||
       page==0&&CheckedAreas.Length>0&&!selected.Locked&&SiteReview.Catalogue(GuideRoute,GuideLanguage)=="";
    if(!guide.Enabled)guide.Text=compact?"站位图":"查看站位图";
    if(page==0){
       land.Enabled=kind.Items.Cast<string>().Any(k=>!Water(k)&&SiteReview.Areas(v,GuideLanguage,k).Length>0);
       if(land.Enabled&&selected.Scent&&CheckedAreas.Length==0){
          land.Text="草丛/洞穴";land.ForeColor=Skin.Ink;land.BackColor=Skin.Sub;
       }
       water.Enabled=kind.Items.Cast<string>().Any(k=>Water(k)&&SiteReview.Areas(v,GuideLanguage,k).Length>0);
       rodChoice.Enabled=rodChoice.Items.Cast<string>().Any(k=>SiteReview.Areas(v,GuideLanguage,k).Length>0);
    }
 }
}
