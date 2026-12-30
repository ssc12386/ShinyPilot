using System;
using System.Linq;

// A read of the active game's Day Care, not the potentially stale state in
// the imported main. All observations come from the same emulator snapshot.
sealed class DayCareInfo {
 internal int Map,X,Y;
 internal bool Ready,Stable;
 internal uint Low,High;
 internal Monster First,Second;
 internal string SeedText{get{return High.ToString("X8")+Low.ToString("X8");}}
 internal static int MapFor(Route r){return r.V<2?38:r.Place=="对战度假地"?318:236;}
 internal static int FrontX(int map){return map==38?574:map==318?75:189;}
 internal static int FrontY(int map){return map==38?510:96;}
 internal bool InFront{get{return Stable&&X==FrontX(Map)&&Y==FrontY(Map);}}
 internal static DayCareInfo Observe(State state,byte[] bytes,int off){
    bool xy=state.Player.V<2;
    if(xy?(state.Zone!=264||state.MapId!=38):state.MapId!=236&&state.MapId!=318)return null;
    int pos=off+(xy?84132:84380),baseIndex=off+(xy?186156:189284)+(state.MapId==318?496:0);
    float x=(BitConverter.ToSingle(bytes,pos)-9f)/18f,y=(BitConverter.ToSingle(bytes,pos+8)-9f)/18f;
    if(!(x>=0&&x<1024&&y>=0&&y<1024)||bytes[baseIndex]>1||bytes[baseIndex+240]>1||bytes[baseIndex+480]>1)return null;
    int i=(int)Math.Round(x),j=(int)Math.Round(y);
    bool stable=Math.Abs(i-x)<0.01&&Math.Abs(j-y)<0.01&&
       BitConverter.ToSingle(bytes,pos)==BitConverter.ToSingle(bytes,pos+228)&&
       BitConverter.ToSingle(bytes,pos+8)==BitConverter.ToSingle(bytes,pos+236);
    return new DayCareInfo{Map=state.MapId,X=i,Y=j,Stable=stable,Ready=bytes[baseIndex+480]==1,
        Low=BitConverter.ToUInt32(bytes,baseIndex+488),High=BitConverter.ToUInt32(bytes,baseIndex+492),
        First=bytes[baseIndex]==1?Monster.Read(bytes,baseIndex+8):null,
        Second=bytes[baseIndex+240]==1?Monster.Read(bytes,baseIndex+248):null};
 }
 internal bool SameParents(DayCareInfo other){
    return other!=null&&Map==other.Map&&Parent(First,other.First)&&Parent(Second,other.Second);
 }
 static bool Parent(Monster a,Monster b){
    return a!=null&&b!=null&&Search.Equal(a,b)&&a.Language==b.Language&&a.Item==b.Item&&a.Ability==b.Ability&&a.Form==b.Form;
 }
}

static partial class Nursery {
 internal static bool Reviewed(Route r,int lang){
    string key=DB.Games[r.V]+"\t"+(lang==1?"JP":"EN")+"\t"+DayCareInfo.MapFor(r)+"\t";
    return DB.Optional("walked-eggs44.tsv").Any(line=>line.StartsWith(key,StringComparison.Ordinal));
 }
 internal sealed class Pair {
    internal readonly Monster Male,Female;
    internal readonly int Species;
    internal readonly bool Charm,Foreign;
    internal bool FixedPid{get{return Foreign||Charm;}}
    internal string Title{get{return DB.Name(Male.Species)+" × "+DB.Name(Female.Species)+" · "+(Foreign?"异语":"同语")+(Charm?" · 闪耀护符":"");}}
    internal Pair(Monster p,Monster q,bool charm){
       if(p==null||q==null)throw new InvalidOperationException("寄放屋需要两只亲本。请确认寄放地点，放好双亲后再读取。");
       if(p.IsEgg||q.IsEgg||p.Language<=0||q.Language<=0||p.Species==132&&q.Species==132||
          DB.Dex[p.Species][7]=="15"||DB.Dex[q.Species][7]=="15")
          throw new InvalidOperationException("这对亲本无法产蛋，请核对两只宝可梦的蛋群和语言。");
       if(p.Gender==1||q.Gender==0||p.Species==132&&q.Gender==2){var tmp=p;p=q;q=tmp;}
       if(p.Species!=132&&q.Species!=132){
          string[] a=DB.Dex[p.Species],b=DB.Dex[q.Species];
          if(p.Gender!=0||q.Gender!=1||a[7]!=b[7]&&a[7]!=b[8]&&a[8]!=b[7]&&a[8]!=b[8])
             throw new InvalidOperationException("双亲的性别或蛋群不匹配，不能产蛋。");
       }
       Male=p;Female=q;Charm=charm;Foreign=p.Language!=q.Language;
       int id=Base((q.Species==132?p:q).Species);
       int[] inc;
       if(Incense.TryGetValue(id,out inc)&&p.Item!=inc[1]&&q.Item!=inc[1])id=inc[0];
       if(id<1||id>721||id==132)throw new InvalidOperationException("未能确认这对亲本的子代，请核对寄放屋。");
       Species=id;
    }
    internal bool CanProduce(int id){
       return id==0||id==Species||(id==29||id==32)&&(Species==29||Species==32)||
             (id==313||id==314)&&(Species==313||Species==314);
    }
    internal Monster Child(DayCareInfo d,uint owner){
       return Predict(d.Low,d.High,Species,owner,Male,Female,Charm);
    }
 }
}
