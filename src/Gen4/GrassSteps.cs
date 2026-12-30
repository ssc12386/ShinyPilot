using System;
using System.Threading;
using System.Collections.Generic;

partial class Pilot {
 internal bool StepGrass;
}

sealed partial class HuntPosition {
 internal bool StepGrass;
 internal bool PredictableGrass;
 const int TurnReserve=28;
 // The earlier draws can be covered by a recorded cry or by idle NPCs.
 // The final pair must be an actual encounter gate and a passing rate.
 void MovingTriggers(int start,int end,int[] inputs,CancellationToken token){
  int lo=Math.Max(start,TurnReserve+3);
  uint cur=Jump(Seed,lo-2);
  for(int n=lo;n<end;n++,cur=Starter.Next(cur)){
   if((n&1023)==0)token.ThrowIfCancellationRequested();
   uint rolls=cur;
   if(n!=Offset&&Percent(ref rolls)<40&&Percent(ref rolls)<Area.Rate)
    inputs[n-start]=n-2-TurnReserve+1;
  }
 }
 bool movingField;
 // Select by encounter mechanics. Other modes, Safari and radio have
 // different rules. A map number says nothing about current NPC activity.
 internal bool StandardField {get{return Mode==Kind.Grass&&Game!=null&&!Game.Johto&&!usingRadio&&
  Area!=null&&!Area.Safari&&Area.MarshSpecies==0&&Area.Rod==0&&Area.Rate>0&&Area.Rate<=100;}}
 bool ambientField;
 internal bool QuietScent {get{return StandardField&&Scent&&!ambientField;}}
 // PACE starts after the menu closes. Two independent changes are required:
 // a pending draw or the menu transition alone does not establish movement.
 void ReadFieldPace(string[] sample){
  int ticks=0,draws;
  Pilot.Require(sample.Length==8&&sample[6]=="FIELD"&&int.TryParse(sample[7],out ticks),
    "未能确认场地消耗，请重新读取当前位置。");
  uint value=Convert.ToUInt32(sample[1],16),end=Convert.ToUInt32(sample[2],16);
  for(draws=0;draws<=4096&&value!=end;draws++)value=Starter.Next(value);
  Pilot.Require(value==end&&ticks>=0&&ticks<=draws&&ticks<=int.Parse(sample[3]),
    "实测期间场地随机数不连续，已保留读取点。");
  ambientField=ticks>=2;
  movingField=StepGrass&&ambientField;
 }
 // Never use the calibration's amount of NPC movement as a prediction
 // for a different Continue. Reserve space to pass the encounter grace
 // period, then pick an actual pair of successful turn rolls.
 int FieldOffset(uint initial){
  if(!StepGrass)return 10+Offset;
  int extra=20;
  uint s=Jump(initial,Arrival(initial)+extra);
  for(int i=0;i<21;i++){
   uint check=s;
   if(Percent(ref check)<40&&Percent(ref check)<Area.Rate)return extra+i+2;
   s=Starter.Next(s);
  }
  return -1;
 }
 string FieldToken(uint initial){
  if(!movingField)return "";
  int goal=Arrival(initial)+FieldOffset(initial)-(StepGrass?2:Offset);
  return " FIELD"+goal.ToString(System.Globalization.CultureInfo.InvariantCulture);
 }
 // A turn sequence can hit the same enemy from more than one starting point.
 // Keep only inputs that correspond to results shown in the current search.
 Dictionary<int,int> turnInputs=new Dictionary<int,int>();
 internal int GrassTrigger(int advance){
  if(advance==Offset)return 0;
  int input;
  return turnInputs.TryGetValue(advance,out input)?input:-1;
 }
 int Percent(ref uint seed){
  seed=Starter.Next(seed);
  return Game.Johto?(int)(seed>>16)%100:(int)(seed>>16)/656;
 }
 // Keep the rate and the initial grace period independent. Only enable
 // look-ahead when the real field sample agrees with the slot, PID and IVs.
 int GrassRolls(uint seed){
  int rate=Area.Rate;
  // In Johto a succession of opposing taps increases the chance that a
  // turn will roll an encounter. In Sinnoh there is an initial grace period.
  int grace=Game.Johto?0:Math.Max(0,8-rate/10);
  int draws=0;
  for(int turn=0;turn<96;turn++){
   if(turn<grace){draws++;if(Percent(ref seed)>=5)continue;}
   int gate=Game.Johto?(turn<2?20:turn==2?50:turn==3?60:80):40;
   draws++;if(Percent(ref seed)>=gate)continue;
   draws++;if(Percent(ref seed)<rate)return draws;
  }
  return -1;
 }
 internal void CalibrateTurns(){
  PredictableGrass=Area!=null&&!Area.Safari&&GrassRolls(Seed)==Offset;
 }
 void PrepareGrassTriggers(int start,int end,CancellationToken token,out int[] inputs){
  // Per-batch storage keeps even a very large user maximum bounded. Include
  // the preceding turns at a block boundary, or that boundary loses results.
  inputs=new int[end-start];
  if(Offset>=start&&Offset<end)inputs[Offset-start]=1;
  if(movingField){MovingTriggers(start,end,inputs,token);return;}
  if(!PredictableGrass||!Birds&&secondsPerAdvance<=0)return;
  int lo=Math.Max(0,start-288);
  uint cur=Jump(Seed,lo);
  for(int n=lo;n<end;n++,cur=Starter.Next(cur)){
   if((n&1023)==0)token.ThrowIfCancellationRequested();
   int draw=GrassRolls(cur);
   if(draw<0||draw>=end-n||draw<start-n)continue;
   int slot=n+draw-start;
   if(inputs[slot]==0)inputs[slot]=n+1;
  }
 }
}
