using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Collections.Generic;

partial class Window {
 bool CanFindNear{get{return ready&&h!=null&&h.BoxMode&&h.Model&&h.Cal==0&&!p.NewGame&&p.Held;}}
 bool ConfirmNear(){
  using(var d=Popup("寻找近程御三家闪光",482,232)){
   d.Name="nearConfirmation";
   Caption(d,"请先确认游戏内已保存在礼物盒正上方",20,12,445,36,true).Font=Skin.Font(12,true);
   Caption(d,"将按键软复位，最多尝试 200 次，寻找符合筛选且推进不超过 128 的闪光。找到后由你重新选行，之前的列表将被替换。停止或未找到会回到原读取点。",20,50,440,115).ForeColor=Skin.Muted;
   var no=B(d,"取消",208,177,104,()=>d.DialogResult=DialogResult.Cancel,38);
   var yes=B(d,"开始寻找",329,177,131,()=>d.DialogResult=DialogResult.Yes,38,Skin.Blue);
   no.Name="cancelNear";yes.Name="confirmNear";d.CancelButton=no;d.AcceptButton=no;d.ActiveControl=no;
   return d.ShowDialog(this)==DialogResult.Yes;
  }
 }
 static bool NearbyPid(ulong s,uint id,int flash){
  // A real reset generates a new initial state. Only use it to skip boots
  // with no plausible short-range shiny. Re-read after loading the save.
  for(int i=0;i<=256;i++){
   s=Gen5.Next(s);
   int x=Gen5.X(Gen5.Make((uint)(s>>32),id,false),id);
   if(x<8&&(flash!=2||x==0)&&(flash!=3||x!=0))return true;
  }
  return false;
 }
 void FindNear(){
  Pilot.Require(ready&&h.Model&&h.BoxMode&&p.Held&&!p.NewGame&&h.Cal==0,"请在礼物盒正上方重新读取。");
  var f=Criteria().Copy();
  Pilot.Require(f.From<=128,"近程搜索最多推进 128，请先调低搜索下限。");
  if(f.Flash==0)f.Flash=1;
  if(!ConfirmNear())return;
  Hunt old=h,next=null;var r=route;var keys=script;
  int attempts=0;
  Work("正在寻找近程闪光",()=>{
   old.Begin();
   bool commit=false;
   try{
    p.Call("KEEPBOX");
    try{
     while(attempts<200){
      if(stopRequested)throw new OperationCanceledException();
      ++attempts;Report("按键软复位  "+attempts+" / 200");
      ulong s=Convert.ToUInt64(p.Call("RESETBOX"),16);
      if(!NearbyPid(s,old.Field.ID,f.Flash))continue;
      var field=new Field(p.Call("OPENBOX"));
      Pilot.Require(field.ID==old.Field.ID&&field.Map==391&&field.X==5&&field.Y==7&&field.Count==0,
        "上次游戏内存档不在礼物盒正上方。请先保存，再试一次。");
      bool close=false;ulong state=field.Seed;
      for(int i=0;i<=Math.Min(f.To,128);i++,state=Gen5.Next(state)){
       var mon=Hunt.Predict(field,old.Sample.P,state,false);
       if(f.Allow(new Target{P=mon,Id=field.ID,Advance=i})){close=true;break;}
      }
      if(!close)continue;
      if(stopRequested)throw new OperationCanceledException();
      next=new Hunt(p);next.Report=Report;next.Capture(r,keys);
      Pilot.Require(next.Model&&next.BoxMode&&next.Cal==0&&next.Field.ID==old.Field.ID&&next.Field.Seed==field.Seed&&next.Predictions(f.From,Math.Min(f.To,128)).Any(f.Allow),"近程现场复核未通过，已回退。");
      if(stopRequested)throw new OperationCanceledException();
      commit=true;return;
     }
     throw new IOException("200 次内未找到符合筛选的近程闪光，保留原读取点。");
    }finally{
     if(!commit){
      var restored=new Field(p.Call("RESTOREBOX"));
      Pilot.Require(restored.Seed==old.Field.Seed&&restored.ID==old.Field.ID,"回退校验失败，请重新读取。");
      p.Hold();
     }
    }
   }finally{if(stopRequested&&p.Live)File.Delete(p.PathIn("cancel"));}
  },()=>{
   h=next;Clear();ready=true;criteria.Flash=f.Flash;SyncFilters();ShowRows(f);
   Log("近程搜索  "+attempts+" 次  "+h.Field.Describe()+"\r\n"+h.Sample.Details());
   Note("已核对新的读取点。请自行选择目标，再点「开始刷取」。");
  },true);
 }
}
