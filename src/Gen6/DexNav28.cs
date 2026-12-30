using System;
using System.Linq;
using System.Drawing;

// ORAS assistant only. The species is selected in the tool, never inferred
// from the first entry in a map table. A seen count is not a chain length.
internal static class DexNav28 {
 internal sealed class Reading {
    internal int Species,Level;
    internal string Area,Note;
    internal bool LevelKnown;
 }
 // Each bit requires an independent walk and a checked live search page.
 // AS-JP=1, AS-EN=2, OR-JP=4, OR-EN=8. The navigation list alone is not proof.
 static readonly int Reviewed28=15;
 internal static bool Approved(Route r,int language){
    return r!=null&&r.Task==0&&r.Kind=="图鉴导航"&&!r.Locked&&(r.V==2||r.V==3)&&
       (language==1||language==2)&&r.Number==43&&!string.IsNullOrEmpty(r.Place)&&
       SiteReview.Area(r)=="110号道路"&&(Reviewed28&(1<<((r.V-2)*2+language-1)))!=0&&
       Route.All.Any(a=>a.Task==0&&a.V==r.V&&a.Kind==r.Kind&&a.Number==r.Number&&!a.Locked&&a.Place==r.Place);
 }
 internal static bool CanReadMap(Route r,Save save,State live){
    if(live==null||live.Player==null||save==null||save.Player==null||!Approved(r,save.Player.Language))return false;
    var p=live.Player;var q=save.Player;
    if(p.V!=q.V||p.V!=r.V||p.Id==0||p.Id!=q.Id||p.Gender!=q.Gender||p.OT!=q.OT||
       p.Language!=q.Language||live.Party[0]==null||live.Ground==null||live.Ground.Room!=33||
       (live.Foe!=null&&live.Foe.Shiny)||live.Opponents.Any(m=>m!=null&&m.Shiny))return false;
    string area=SiteReview.MapName(live.MapId);
    return area!=""&&area==SiteReview.Area(r);
 }
 static bool Sized(VideoFrame f){
    return f!=null&&(f.Width==400||f.Width==800)&&f.Height*5==f.Width*6;
 }
 internal static bool Overview(VideoFrame f){
    if(!Sized(f)||Hunt.FightMenu(f)||!QuickEntry.InMap(f,false))return false;
    // DexNav's red-and-white icon, its black/brown header, and the right tab.
    // AreaNav has a green header, other pages have no DexNav title here.
    int white=0,red=0,bar=0,tab=0;
    for(int x=43;x<=64;x++)for(int y=248;y<=264;y++){
       var c=Hunt.Pixel(f,x,y);
       if(c.R>200&&c.G>190&&c.B>180)white++;
       if(c.R>176&&c.G<c.R-75&&c.B<c.R-105)red++;
    }
    for(int x=141;x<168;x+=2)for(int y=249;y<264;y+=2){
       var c=Hunt.Pixel(f,x,y);
       if(c.R<165&&c.R>c.G+8&&c.B<35)bar++;
    }
    for(int x=295;x<354;x+=2)for(int y=270;y<317;y+=2){
       var c=Hunt.Pixel(f,x,y);
       if(c.G>c.R+28||c.B>c.R+30)tab++;
    }
    return white>=50&&red>=118&&bar>64&&tab>160;
 }
 internal static bool SearchPage(VideoFrame f){
    if(!Sized(f)||Hunt.FightMenu(f)||QuickEntry.Black(f))return false;
    int sides=0,tip=0,left=0,back=0;
    for(int y=423;y<=437;y++)for(int dx=0;dx<=12;dx++){
       foreach(int x in new[]{150+dx,238+dx}){
          var c=Hunt.Pixel(f,x,y);
          if(c.G>131&&c.G>c.R+96&&c.G>c.B+30)sides++;
       }
       var d=Hunt.Pixel(f,194+dx,y+6);
       if(d.G>110&&d.G>d.R+79&&d.G>d.B+32)tip++;
       var a=Hunt.Pixel(f,50+dx,y);
       if(a.G>145&&Math.Abs(a.R-a.G)<15&&Math.Abs(a.B-a.G)<15)left++;
       var b=Hunt.Pixel(f,330+dx,y+7);
       if(b.B>b.R+33&&b.B>b.G+16&&b.B>110)back++;
    }
    return sides>245&&tip>85&&left>72&&back>19;
 }
 // Do not read another species' selection as the tool target. These
 // checks are only for the stable, unobscured Oddish search page.
 internal static bool OddishPage(VideoFrame f){
    if(!SearchPage(f))return false;
    for(int dy=-3;dy<=3;dy++){
       int leaves=0,body=0,side=0;
       for(int x=193;x<=211;x++)for(int y=312;y<=321;y++){
          var p=Hunt.Pixel(f,x,y+dy);
          if(p.G>p.R+16&&p.G>p.B+20)leaves++;
       }
       for(int x=194;x<=205;x++)for(int y=329;y<=337;y++){
          var p=Hunt.Pixel(f,x,y+dy);
          if(p.B>p.R+18&&p.B>p.G+6)body++;
       }
       for(int x=176;x<=185;x++)for(int y=329;y<=344;y++){
          var a=Hunt.Pixel(f,x,y+dy);
          var b=Hunt.Pixel(f,400-x,y+dy);
          if(Math.Abs(a.R-a.B)<13&&Math.Abs(a.G-a.B)<13&&a.R>122)side++;
          if(Math.Abs(b.R-b.B)<13&&Math.Abs(b.G-b.B)<13&&b.R>122)side++;
       }
       if(leaves>164&&body>83&&side>286)return true;
    }
    return false;
 }
 // A real save supplies an identity check, never a fallback for a missing
 // live value. Unverified layouts, ambiguous tables and changed data fail closed.
 const int Book=0x15000;
 const int Seen=0x684;
 internal static bool Counter(byte[] bytes,int p,byte[] saved,int species,out int level){
    level=0;
    if(bytes==null||saved==null||saved.Length!=0x76000||p<0||p>bytes.Length-0x11cc||
       species<1||species>721||BitConverter.ToUInt32(bytes,p)!=0x2F120F17u||
       BitConverter.ToUInt32(saved,Book)!=0x2F120F17u||BitConverter.ToUInt16(bytes,p+Seen)!=0)return false;
    int total=0;
    for(int i=8;i<0x1e8;i++){
       int baseline=saved[Book+i],value=bytes[p+i];
       if((baseline&value)!=baseline)return false;
       if(baseline!=0)total++;
    }
    if(total<4)return false;
    int varied=0;
    for(int i=1;i<=721;i++){
       int before=BitConverter.ToUInt16(saved,Book+Seen+2*i);
       int now=BitConverter.ToUInt16(bytes,p+Seen+2*i);
       if(now<before)return false;
       if(before>0&&before==now)varied++;
    }
    if(varied<3)return false;
    level=Math.Min(999,(int)BitConverter.ToUInt16(bytes,p+Seen+2*species));
    return true;
 }
 // Use an offset only after checking the live allocation and the language-
 // specific search display. Until proven on a build, leave the manual value.
 internal static int BookAt(int origin,int v,int language){
    if(origin<0||origin>int.MaxValue-0x281D0||(v!=2&&v!=3)||(language!=1&&language!=2))return -1;
    return origin+0x281D0;
 }
 internal static Reading Read(Route r,Save save,byte[] snapshot,VideoFrame screen){
    if(save==null||save.Player==null||!Approved(r,save.Player.Language)||r.V!=save.Player.V)
       throw new InvalidOperationException("请在丰缘选择日语或英语存档，并选中要核对的图鉴导航目标。");
    bool map=Overview(screen);
    if(!map&&!SearchPage(screen))
       throw new InvalidOperationException("请打开下屏的图鉴导航，等地图或「搜寻」按钮稳定显示。");
    if(!map&&!OddishPage(screen))
       throw new InvalidOperationException("搜寻页与走路草实拍不符。请核对宝可梦，等画面稳定后再读取。");
    if(snapshot==null)throw new InvalidOperationException("没有读取到当前游戏画面。");
    byte[] raw=State.Unpack(snapshot,true);
    var live=State.Read(raw);
    if(!CanReadMap(r,save,live))
       throw new InvalidOperationException("请核对训练家、游戏位置与工具目标。需要在"+SiteReview.Area(r)+"打开图鉴导航。");
    var result=new Reading{Area=SiteReview.MapName(live.MapId),Species=r.Number};
    int p=BookAt(State.RngOffset(raw),r.V,live.Player.Language);
    result.LevelKnown=Counter(raw,p,save.Bytes,r.Number,out result.Level);
    result.Note=result.Area+" · 工具所选"+DB.Name(result.Species)+"。"+
       (result.LevelKnown?"现场搜索等级 "+result.Level+"。":"未核实现场等级，请按下屏填写。")+
       (map?"当前是导航地图，游戏内种类请自行核对。":"请核对下屏所选种类。")+"连锁数请手动确认。";
    return result;
 }
}