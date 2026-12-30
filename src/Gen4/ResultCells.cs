using System;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

// Conversion only. Each row carries its original target through selection,
// filtering and sorting. The ID page has a separate, shorter set of fields.
partial class Window {
 static readonly string[] resultLabels={"帧数","Seed","PID","性格","性别","异色","HP","攻击","防御","特攻","特防","速度","PSV","特性","种类","等级"};
 // Generations III–V use an eight-value shiny window. Keep all 13 bits.
 internal static int PsvNumber(uint pid){return (int)(((pid>>16)^(pid&65535u))>>3);}
 internal static string PsvText(uint pid){return PsvNumber(pid).ToString("D4",CultureInfo.InvariantCulture);}
 static string CountText(int n){return n.ToString("N0",CultureInfo.InvariantCulture);}
 static string RankText(int level){return level>0?level.ToString():"—";}
 static string IconForSex(string v){return v=="雄"?"♂":v=="雌"?"♀":"—";}
 void MakeResultTable(){
  grid.Edge=Skin.C(0xdedfe2);
#if FOURTH
  table=new PredictionTable(heading,grid,false,()=>sortedBy,()=>descending,i=>{if(!busy)SortResults(i);});
#else
  table=new PredictionTable(heading,grid,true,()=>sort,()=>descending,i=>{if(!busy)SortRows(i);});
#endif
  grid.Controls.Add(table);
 }
 void FitResultTable(){
  var view=table as PredictionTable;
  if(view==null)return;
  string[] names=resultLabels;
#if FOURTH
  if(page==3)names=new[]{"延迟帧","Seed","表 ID","里 ID","目标时间"};
  else if(position!=null&&position.TimedLab){
   names=names.Concat(new[]{"读档时间"}).ToArray();
   names[0]="延迟帧";
  }else if(position!=null&&position.Mode==Kind.Delivery){
   names=(string[])names.Clone();names[0]="试领次数";
  }
#else
  if(page==3)names=new[]{"重选","Seed","表 ID","里 ID","合并值"};
  else if(h!=null&&h.RoamList)names=names.Concat(new[]{"时机"}).ToArray();
  else if(h!=null&&h.BoxMode){names=(string[])names.Clone();names[0]="保存次数";}
#endif
  view.Configure(names,page==3);
  view.Fit();
 }
#if FOURTH
 static readonly int[] resultIvBits={0,5,10,20,25,15};
 static int StatOf(StarterTarget t,int i){return t.Pending||t.StoneDraw>0?-1:(int)((t.Ivs>>resultIvBits[i])&31);}
 long ResultSeed(StarterTarget t){
  if(t.IsId)return t.Pid;
  if(t.ContinueSeed.HasValue)return t.ContinueSeed.Value;
  if(position==null||position.Mode==Kind.Delivery||position.Mode==Kind.Generate)return -1;
  return HuntPosition.Jump(position.Seed,t.Advance);
 }
 ListViewItem ForecastRow(StarterTarget t){
  long s=ResultSeed(t);
  string seed=s<0?"—":s.ToString("X8");
  if(t.IsId){
   var c=new[]{CountText(t.Advance),seed,t.Tid.ToString("D5"),t.Sid.ToString("D5"),t.At.ToString("MM-dd HH:mm:ss")};
   return new ListViewItem(c){Tag=t,ToolTipText=t.Unavailable??string.Join("    ",c)};
  }
  string n=DisplayDex.Nature((int)(t.Pid%25),en),a=DisplayDex.AbilityName(DisplayDex.Ability(t),en);
  int number=position!=null&&position.Mode==Kind.Delivery?t.Advance+1:t.Advance;
  var cells=new string[t.Scheduled?17:16];
  cells[0]=CountText(number);cells[1]=seed;cells[2]=t.Pid.ToString("X8");cells[3]=n;
  cells[4]=IconForSex(t.Gender);cells[5]=t.ShineName;
  for(int j=0;j<6;j++){int iv=StatOf(t,j);cells[j+6]=iv<0?"—":iv.ToString();}
  cells[12]=PsvText(t.Pid);cells[13]=a;cells[14]=t.Name;cells[15]=RankText(t.Level);
  if(t.Scheduled)cells[16]=t.At.ToString("HH:mm:ss");
  var tip=t.Name+(t.Level>0?"   Lv. "+t.Level:"")+"    "+n+"    "+a+"    "+t.ShineName+"\n"+
   "PID  "+cells[2]+"    PSV  "+cells[12]+"    "+(s<0?"":(t.Scheduled?"读档 Seed  ":"Seed  ")+seed)+
   "\n"+(t.Pending||t.StoneDraw>0?"领蛋时确定个体值":t.Stats);
  bool confirmed=position!=null&&position.IsConfirmed(t);
  return new ListViewItem(cells){Tag=t,Name=confirmed?"verified":"",ToolTipText=t.Unavailable??((confirmed?"已核对  ":"")+tip)};
 }
 IComparable ColumnKey(StarterTarget t,int col){
  if(col==0)return t.Advance;
  if(col==1)return ResultSeed(t);
  if(t.IsId){if(col==2)return t.Tid;if(col==3)return t.Sid;return t.At;}
  if(col>=6&&col<=11)return StatOf(t,col-6);
  switch(col){
   case 2:return t.Pid;
   case 3:return DisplayDex.Nature((int)(t.Pid%25),en);
   case 4:return t.Gender;
   case 5:return !t.Shiny?2:t.ShinyXor==0?0:1;
   case 12:return PsvNumber(t.Pid);
   case 13:return DisplayDex.AbilityName(DisplayDex.Ability(t),en);
   case 14:return t.Name;
   case 15:return t.Level;
   case 16:return t.At;
   default:return t.Advance;
  }
 }
#else
 string SelectedDescription(Target t){
  if(t.P==null)return ShortRow(t);
  var v=t.Values();
  string name=v[2]+(t.P.Level>0?"  Lv."+t.P.Level:"");
  return name+"    "+v[5]+"    "+t.Flash+"    "+CountText(t.Advance)+(h.BoxMode?" 次保存":" 帧")+
   "    PSV "+PsvText(t.P.Pid)+(t.Other!=null?"    双遇 "+(t.Side+1):"")+"    查看详情 ›";
 }
 ListViewItem ForecastRow(Target t){
  string frames=CountText(t.Advance),seed=t.Start.ToString("X16");
  if(t.P==null){
   var v=new[]{frames,seed,(t.Id&65535).ToString("D5"),(t.Id>>16).ToString("D5"),t.Id.ToString("X8")};
   return new ListViewItem(v){Tag=t,ToolTipText=ShortRow(t)};
  }
  var m=t.P;
  var cells=new string[t.RoamPlan?17:16];
  cells[0]=frames;cells[1]=seed;cells[2]=m.Pid.ToString("X8");cells[3]=Gen5.Natures[m.Nature];
  cells[4]=IconForSex(Gen5.Sex[m.Gender]);cells[5]=t.Flash;
  for(int j=0;j<6;j++)cells[6+j]=m.IV[j].ToString();
  cells[12]=PsvText(m.Pid);cells[13]=Gen5.Abilities[m.Ability];cells[14]=Gen5.Name(m.Species)+(m.Form>0?"·"+m.Form:"");
  cells[15]=RankText(m.Level);
  if(t.RoamPlan)cells[16]=h.Timing(t.Advance);
  return new ListViewItem(cells){Tag=t,ToolTipText=ShortRow(t)+"\nSeed  "+seed+"     PSV  "+cells[12]};
 }
 IComparable ColumnKey(Target t,int col){
  if(col==0)return t.Advance;
  if(col==1)return t.Start;
  if(t.P==null){if(col==2)return t.Id&65535;if(col==3)return t.Id>>16;return t.Id;}
  if(col>=6&&col<=11)return t.P.IV[col-6];
  switch(col){
   case 2:return t.P.Pid;
   case 3:return Gen5.Natures[t.P.Nature];
   case 4:return t.P.Gender;
   case 5:return t.Shiny>=8?2:t.Shiny==0?0:1;
   case 12:return PsvNumber(t.P.Pid);
   case 13:return Gen5.Abilities[t.P.Ability];
   case 14:return Gen5.Name(t.P.Species)+(t.P.Form>0?"·"+t.P.Form:"");
   case 15:return t.P.Level;
   case 16:return h.Timing(t.Advance);
   default:return t.Advance;
  }
 }
#endif
}
