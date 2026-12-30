using System;
using System.Linq;
using System.Collections.Generic;

// Only the text rendered by the selectors is shortened. Keep the complete
// names, version-specific keys, levels and restrictions for search and checks.
sealed partial class Route {
 string compactTitle;
 static string StageName(string place){
  if(place.EndsWith("初遇"))return "初遇";
  if(place.EndsWith("再遇"))return "再遇";
  return place.Split('·')[0].Trim();
 }
 static void PrepareTitles(List<Route> items){
  foreach(var family in items.GroupBy(r=>r.Species)){
   var group=family.ToArray();
   var title=Gen5.Name(family.Key);
   if(group.Length==1){group[0].compactTitle=title;continue;}
   var stages=group.Select(r=>StageName(r.Place)).ToArray();
   for(int i=0;i<group.Length;i++){
    var entry=group[i];
    var label=stages[i];
    if(label==""||stages.Count(s=>s==label)>1)label=entry.Place;
    if(group.Count(r=>r.Place==entry.Place)>1)label+=" · "+entry.Group;
    entry.compactTitle=title+" · "+label;
   }
  }
 }
}

