using System;
using System.Linq;
using System.Collections.Generic;

// Only observations. No restore, controller input or game clock writes.
// A save records prior chains even after the game has been reloaded.
// They are never a substitute for a confirmed active chain.
static class Radar45 {
 internal static bool Route15(Route r,int language){
    return r!=null&&r.Task==0&&!r.Locked&&r.Kind=="宝可追踪"&&
       (r.V==0||r.V==1)&&(language==1||language==2)&&
       r.Place=="15号道路 · 草丛"&&r.Number>0;
 }
 internal static bool Approved(Route r,int language){
    return Route15(r,language);
 }
 internal static State Read(Route r,Save save,byte[] snapshot,VideoFrame screen){
    if(save==null||!Approved(r,save.Player.Language))throw new Exception("请在已核对的 X／Y 站位打开背包。");
    return Observe(r,save,snapshot,screen);
 }
 internal static bool Bag(VideoFrame frame){
    if(frame==null||!((frame.Width==400&&frame.Height==480)||(frame.Width==800&&frame.Height==960)))return false;
    int orange=0,cyan=0,red=0,blue=0;
    for(int x=20;x<380;x+=19){
       var a=Hunt.Pixel(frame,x,10);
       if(a.B>a.R+34&&a.G>a.R+22&&a.B>77)cyan++;
       for(int y=40;y<211;y+=20){
          var b=Hunt.Pixel(frame,x,y);
          if(b.R>88&&b.R>b.G+33&&b.G>b.B+9)orange++;
       }
    }
    for(int y=457;y<=473;y++)for(int x=292;x<=308;x++){
       var pixel=Hunt.Pixel(frame,x,y);
       if(pixel.R>165&&pixel.R>pixel.G+64&&pixel.R>pixel.B+56)red++;
       pixel=Hunt.Pixel(frame,x+40,y);
       if(pixel.B>153&&pixel.B>pixel.R+55&&pixel.B>pixel.G+19)blue++;
    }
    if(cyan<14||orange<99||red<30||blue<30)return false;
    // After using an item the X/arrow controls remain visible, but the
    // message covers the row of pocket tabs. Do not read during a prompt.
    int tabs=0;
    for(int y=250;y<=270;y+=2)for(int x=78;x<=192;x+=2){
       var c=Hunt.Pixel(frame,x,y);
       if(c.R>=100&&c.G>=75&&c.R>=c.B+46&&c.G>=c.B+36)tabs++;
    }
    return tabs>=64;
 }
 internal static int Party(State s){
    int n=s.Party.TakeWhile(m=>m!=null).Count();
    if(n<1||n>6||s.Party.Skip(n).Any(m=>m!=null))throw new Exception("没有读全队伍，请停在背包首页再读。");
    return n;
 }
 internal static State Observe(Route r,Save save,byte[] snapshot,VideoFrame screen){
    if(save==null||!Route15(r,save.Player.Language)||save.Player.V!=r.V)
       throw new Exception("请先载入所选 X／Y 的日文或英文存档。");
    if(!Bag(screen)||Hunt.FightMenu(screen)||Hunt.PssWalkNotice(screen))
       throw new Exception("请打开背包的道具页，关闭道具提示后再读。");
    if(snapshot==null||snapshot.Length<=256)throw new Exception("没有读到当前游戏画面。");
    var raw=State.Unpack(snapshot,true);var s=State.Read(raw);
    if(s.Player.V!=r.V||s.Player.Language!=save.Player.Language||s.Player.OT!=save.Player.OT||s.Player.Id!=save.Player.Id)
       throw new Exception("当前游戏与载入的存档不一致，请重新读取。");
    int off=State.RngOffset(raw);
    if(s.MapId!=74||s.Zone!=275||!VerifiedSquare(raw,off,r.V,s.Player.Language))
       throw new Exception("请回到 15 号道路站位图所示的草丛中央，再打开背包读取。");
    Party(s);
    if(s.Tiny==null||s.Tiny.Length!=4||s.Tiny.All(n=>n==0))throw new Exception("读取失败，未列出候选闪草。");
    return s;
 }
 internal static bool VerifiedSquare(byte[] raw,int off,int v,int lang){
    if(v<0||v>1||lang<1||lang>2||ScentMap.KalosZone(raw,off)!=275)return false;
    const int x=466,y=461;
    return BitConverter.ToUInt16(raw,off+84118)==275&&BitConverter.ToUInt16(raw,off+84344)==275&&
       BitConverter.ToSingle(raw,off+84132)==18*x+9&&BitConverter.ToSingle(raw,off+84140)==18*y+9&&
       BitConverter.ToSingle(raw,off+84360)==18*x+9&&BitConverter.ToSingle(raw,off+84368)==18*y+9;
 }
}
