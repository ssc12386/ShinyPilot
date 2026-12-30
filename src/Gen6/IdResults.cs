using System;
using System.Collections;
using System.Collections.Generic;

// A row number in the Windows list is page-relative. Wait and Advance always
// refer to the same paused game, including when the lower bound is non-zero.
sealed class IdResults : IReadOnlyList<Target> {
 public const int PageSize=1000000;
 const int Block=1024;
 readonly List<Target> matches;
 readonly Tiny[] states;
 readonly int lower;
 public readonly long Total;
 public int Page {get;private set;}
 public int Pages {get{return (int)((Total+PageSize-1)/PageSize);}}
 int Offset {get{return Page*PageSize;}}
 public int Count {get{return (int)Math.Min(PageSize,Total-Offset);}}

 public IdResults(Tiny seed,Filter filter,Action<int> progress){
    filter.Validate(true);
    lower=filter.Min;
    // An unconstrained search includes every index. Store a small checkpoint
    // per block instead of allocating an object for every possible ID.
    if(filter.TID<0&&filter.SID<0&&filter.TSV<0){
       Total=(long)filter.Max-lower+1;
       states=new Tiny[(Total+Block-1)/Block];
    }else matches=new List<Target>();

    for(int n=0;;n++){
       if(progress!=null&&(n&1048575)==0)progress(n);
       if(states!=null&&n>=lower&&(n-lower)%Block==0)states[(n-lower)/Block]=seed;
       uint id=seed.Next();
       if(matches!=null&&n>=lower&&filter.IdOK(id))matches.Add(Row(n,id));
       if(n==filter.Max)break; // inclusive, even for Int32.MaxValue
    }
    if(matches!=null)Total=matches.Count;
 }
 static Target Row(int n,uint id){return new Target{Advance=n,Wait=n,Id=id};}
 public void SetPage(int page){
    if(page<0||page>=Pages)throw new ArgumentOutOfRangeException("page");
    Page=page;
 }
 public int SelectAdvance(int advance){
    int index=matches==null?advance-lower:matches.FindIndex(t=>t.Advance==advance);
    if(index<0||index>=Total)return -1;
    SetPage(index/PageSize);
    return index%PageSize;
 }
 public Target this[int index]{get{
    if(index<0||index>=Count)throw new ArgumentOutOfRangeException("index");
    int absolute=Offset+index;
    if(matches!=null)return matches[absolute];
    Tiny t=states[absolute/Block];
    for(int i=0;i<absolute%Block;i++)t.Next();
    return Row(lower+absolute,t.Next());
 }}
 public IEnumerator<Target> GetEnumerator(){
    if(matches!=null){
       for(int i=0;i<Count;i++)yield return matches[Offset+i];
    }else{
       Tiny t=states[Offset/Block];
       for(int i=0;i<Offset%Block;i++)t.Next();
       for(int i=0;i<Count;i++)yield return Row(lower+Offset+i,t.Next());
    }
 }
 IEnumerator IEnumerable.GetEnumerator(){return GetEnumerator();}
}
