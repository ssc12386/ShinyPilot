using System;
using System.Linq;

partial class Hunt {
 internal static int FishingBonus(uint[] outputs,int start,uint lastPid,bool charm){
    int found=-1;
    for(int link=0;link<=20;link++){
       int index=start+(charm?3:1)+2*link;
       if(index>=outputs.Length)break;
       if(outputs[index]!=lastPid)continue;
       if(found>=0)return -1;
       found=link*2;
    }
    return found;
 }
 // A lead can replace the nature or gender draw. Accept that shorter call
 // sequence only when this lead permits it and the complete opponent matches.
 internal static Spread TrialSpread(Route route,State origin,Monster actual,uint[] stream,int frame,bool hasCharm){
    if(actual==null||frame<0||actual.Species<=0||actual.Species>721||actual.Owner!=origin.Player.Id)return null;
    int species=actual.Species;
    if(route.GiftEgg){
       if(!actual.IsEgg||actual.Species!=route.Number||actual.Ability!=0)return null;
       var egg=new Spread(species,origin.Player.Id,false,false,false,eggGift:true);
       return egg.Matches(stream,frame,actual)?egg:null;
    }
    if(route.Task==1&&route.Gift&&route.Number==species&&(species==131||species==374||species==319||species==323)){
       var gift=new Spread(species,origin.Player.Id,false,false,false,scriptedGift:species);
       return gift.Matches(stream,frame,actual)?gift:null;
    }
    bool bath=route.Task==1&&route.Number==352&&species==352&&route.Place=="釜炎镇";
    bool safari=route.Kind=="朋友狩猎";
    bool flawless=route.Legendary||Spread.FixedThree(origin.Player.V,species);
    var lead=origin.Party[0];
    string ability=lead==null?"":DB.Dex[lead.Species][4+lead.Ability];
    bool canSync=ability=="同步"&&actual.Nature==lead.Nature;
    bool canCharm=ability=="迷人之躯"&&lead.Gender<2&&actual.Gender==1-lead.Gender&&route.Task==0;
    int bonus=safari?4:0;
    if(route.Fishing){
       // Each completed link contributes two PID draws up to twenty links.
       // Only accept a unique count witnessed in the actual first catch.
       bonus=FishingBonus(stream,frame,actual.PID,hasCharm);
       if(bonus<0)return null;
    }
    int limit=safari?2:1;
    for(int modes=0;modes<limit;modes++){
       if(safari&&modes==0&&actual.Ability==2)continue;
       for(int behavior=0;behavior<=2;behavior++){
          if(behavior==1&&!canSync||behavior==2&&!canCharm)continue;
          var model=new Spread(species,origin.Player.Id,actual.Ability==2,flawless,!route.Gift&&hasCharm,
              route.Kind=="赠送"&&species==351,route.Kind=="剧情赠送",safari?2:-1,bonus,
              modes==1,behavior==1?lead.Nature:-1,bath?1:behavior==2?actual.Gender:-1);
          if(!model.Matches(stream,frame,actual))continue;
          if(safari&&modes==0){
             // A non-hidden first encounter can match both ability tables.
             // Only list rows where the two draws agree until disambiguated.
             var unlocked=new Spread(species,origin.Player.Id,false,flawless,hasCharm,
                   count:2,bonus:bonus,anyAbility:true,sync:behavior==1?lead.Nature:-1,cute:behavior==2?actual.Gender:-1);
             if(unlocked.Matches(stream,frame,actual))model.RequireAbilityAgreement();
          }
          return model;
       }
    }
    return null;
 }
}
