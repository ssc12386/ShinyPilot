using System;
using System.Linq;

static partial class Nursery {
 // This is a feasibility check, not a prediction. Only rule out a filter if
 // every legal combination of inherited slots fails, even with ideal rolls.
 internal static string TraitConflict(Pair pair,int wanted,Filter f){
    var a=pair.Male;var b=pair.Female;
    if(f.Natures.Count!=0&&(a.Item==229||b.Item==229)&&
        !(a.Item==229&&f.Natures.Contains(a.Nature))&&!(b.Item==229&&f.Natures.Contains(b.Nature))){
       var nature=String.Join("或",new[]{a,b}.Where(m=>m.Item==229).Select(m=>DB.Natures[m.Nature]).Distinct());
       return "不变之石会让子代继承"+nature+"性格。请调整性格筛选或更换携带道具。";
    }
    if(f.Gender>=0){
       bool split=wanted==0&&(pair.Species==29||pair.Species==32||pair.Species==313||pair.Species==314);
       int ratio=int.Parse(DB.Dex[wanted==0?pair.Species:wanted][3]);
       bool ok=split?f.Gender<2:ratio==255?f.Gender==2:ratio==254?f.Gender==1:ratio==0?f.Gender==0:f.Gender<2;
       if(!ok)return "这组双亲无法生出所选性别的目标。请调整性别筛选或子代种类。";
    }
    if(f.MinPerfect==0&&f.Type<0&&f.Low.All(v=>v==0)&&f.High.All(v=>v==31))return "";
    int count=a.Item==280||b.Item==280?5:3;
    int forcedA=PowerStat(a),forcedB=PowerStat(b);
    int best=-1;
    for(int inherit=1;inherit<64;inherit++){
       int n=0;
       for(int j=inherit;j!=0;j&=j-1)n++;
       if(n!=count)continue;
       for(int parity=f.Type<0?-1:0;parity<(f.Type<0?0:64);parity++){
          if(parity>=0&&parity*15/63!=f.Type)continue;
          if(forcedA<0&&forcedB<0)
             best=Math.Max(best,BestPerfect(f,inherit,parity,a,b,-1,null));
          if(forcedA>=0&&(inherit&(1<<forcedA))!=0)
             best=Math.Max(best,BestPerfect(f,inherit,parity,a,b,forcedA,a));
          if(forcedB>=0&&(inherit&(1<<forcedB))!=0)
             best=Math.Max(best,BestPerfect(f,inherit,parity,a,b,forcedB,b));
          if(best>=f.MinPerfect)return "";
       }
    }
    string note=count==5?"红线会让子代继承 5 项个体值。":"子代会继承 3 项个体值。";
    if(best>=0)return note+"按当前双亲和筛选，最多 "+best+" 项能达到 31。请放宽满值项数。";
    if(forcedA>=0||forcedB>=0)note+="力量道具指定了遗传项。";
    return note+"现有双亲无法满足"+(f.Type<0?"个体值":"个体值和觉醒力量")+"条件，请调整筛选或双亲。";
 }
 // Power items and egg rolls use display order. Stored IVs put Speed fourth.
 static int PowerIndex(Monster m){return m.Item>=289&&m.Item<=294?(m.Item-288)%6:-1;}
 static int PowerStat(Monster m){int i=PowerIndex(m);return i<0?-1:order[i];}
 static bool InRange(int value,int lo,int hi,int odd){
    return lo<=value&&value<=hi&&(odd<0||(value&1)==odd);
 }
 static int BestPerfect(Filter f,int inherit,int parity,Monster a,Monster b,int fixedIndex,Monster holder){
    int count=0;
    for(int j=0;j<6;j++){
       int p=Filter.DisplayOrder[j],lo=f.Low[j],hi=f.High[j],odd=parity<0?-1:(parity>>p)&1;
       if((inherit&(1<<p))==0){
          if(lo==hi&&!InRange(lo,lo,hi,odd))return -1;
          if(hi==31&&odd!=0)count++;
       }else{
          int x=(p==fixedIndex?holder:a).IV[p],y=(p==fixedIndex?holder:b).IV[p];
          bool left=InRange(x,lo,hi,odd),right=InRange(y,lo,hi,odd);
          if(!left&&!right)return -1;
          if(left&&x==31||right&&y==31)count++;
       }
    }
    return count;
 }
}
