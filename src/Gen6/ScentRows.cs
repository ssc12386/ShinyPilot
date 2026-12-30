using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

// A monster's species belongs to a measured TinyMT/menu state. The frame
// number is on the MT stream of the *first* read, shared by all these menus.
sealed class ScentPoint {
 public readonly byte[] Snapshot;
 public readonly VideoFrame Image;
 public readonly State State;
 public readonly ScentPlan Plan;
 public readonly int Offset,Index;
 public int First{get{return Offset+Plan.Delay;}}
 public ScentPoint(Hunt h,VideoFrame image,int index,State origin){
    Snapshot=h.Point;Image=image;State=h.Start;Plan=h.Scent;Index=index;
    if(index==0)return;
    var mt=new MT(origin);
    var check=new MT(State).Take(4);
    // Do not infer MT advances from emulator ticks or a cursor modulo 624.
    for(int n=0;n<=300000;n++){
       if(mt.Next()!=check[0])continue;
       var verify=new MT(origin);for(int i=0;i<n;i++)verify.Next();
       if(verify.Take(4).SequenceEqual(check)){Offset=n;return;}
    }
    throw new InvalidOperationException("无法将本次群战与读取时的乱数对应，已停止计算。");
 }
}

// Compact sorted keys, one per actual slot. The virtual list materializes
// only visible monsters, even for 300,000 advances with shiny filtering off.
sealed class ScentRows:IReadOnlyList<Target> {
 readonly ScentPoint[] menus;
 readonly List<int> keys=new List<int>();
 readonly uint[] values;
 public readonly int[] Catalog;
 readonly Dictionary<int,int> first=new Dictionary<int,int>(),counts=new Dictionary<int,int>();
 public int CountFor(int id){int value;return counts.TryGetValue(id,out value)?value:0;}
 public int FirstFor(int id){int value;return first.TryGetValue(id,out value)?value:-1;}
 public bool Verified(int id){return menus.Any(m=>m.Plan.Contains(id));}
 public int Count{get{return keys.Count;}}
 public int IndexOf(Target row){
    var m=row.Menu;
    if(m==null||m.Index>=menus.Length||menus[m.Index]!=m)return -1;
    int k=keys.BinarySearch((row.Advance<<8)+(m.Index<<3)+row.Slot-1);
    return k<0?-1:k;
 }
 public ScentRows(ScentPoint[] all,int species,Filter f){
    menus=all;
    if(all.Length==0||all.Length>32)throw new InvalidOperationException("未找到有效的群战校准点。");
    var state=all[0].State;
    Catalog=species==0?ScentMap.DexAt(state.Player.V,ScentMap.Place(state.MapId)).Concat(all.SelectMany(m=>m.Plan.Members)).Distinct().ToArray():new[]{species};
    values=new MT(all[0].State).Take(f.Max+256);
    var use=all.Where(m=>m.Plan.Contains(species)).ToArray();
    if(use.Length==0)return;
    bool any=!f.OnlyShiny&&f.Gender<0&&f.Type<0&&f.Natures.Count==0&&f.MinPerfect==0&&
       f.Low.All(x=>x==0)&&f.High.All(x=>x==31);
    var buffer=new Monster{IV=new int[6]};
    for(int n=f.Min;n<=f.Max;n++){
       foreach(var m in use){
          int wait=n-m.First;
          if(wait<0||(wait&1)!=0)continue;
          m.Plan.Collect(values,n,species,f,(n<<8)+(m.Index<<3),any,keys,buffer);
       }
    }
    // Count the actual matching slots, including a single member of a
    // mixed horde. Keep the original frame ordering and a direct row index.
    var bySlot=new int[all.Length*8];var earliest=new int[bySlot.Length];
    for(int i=0;i<keys.Count;i++){
       int slot=keys[i]&255;
       if(bySlot[slot]++==0)earliest[slot]=i;
    }
    for(int j=0;j<bySlot.Length;j++)if(bySlot[j]!=0){
       int id=menus[j>>3].Plan.SpeciesAt(j&7);
       counts[id]=CountFor(id)+bySlot[j];
       if(!first.ContainsKey(id)||earliest[j]<first[id])first[id]=earliest[j];
    }
 }
 public Target this[int index]{get{
    int k=keys[index],n=k>>8,i=k&7;
    var menu=menus[(k>>3)&31];
    return new Target{Menu=menu,Advance=n,Wait=n-menu.First,Slot=i+1,
      Id=menu.State.Player.Id,P=menu.Plan.Member(values,n,i)};
 }}
 public IEnumerator<Target> GetEnumerator(){for(int i=0;i<Count;i++)yield return this[i];}
 IEnumerator IEnumerable.GetEnumerator(){return GetEnumerator();}
}
