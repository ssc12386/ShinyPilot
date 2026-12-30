using System;

partial class Window {
 void DropSave(string path){
  if(busy||exporting||closingSession||confirmingClose){Note("请等当前操作结束后再拖入存档。",true);return;}
#if GEN345
  int gen=Gen34Save.Generation(path);
  if(gen!=4){OfferReplacement(()=>RequestGeneration(gen,path));return;}
#elif GEN34
  if(Gen34Save.Generation(path)==3){SwitchToThird(path);return;}
#else
  int gen=SaveDrop.Generation(path);
  if(gen!=4){SaveDrop.OtherGeneration(path,gen);return;}
#endif
  Pilot.ReadUserSave(path);
  Action open=()=>{
   if(page==3)ShowPage(0);
   ImportFile(false,path);
  };
#if GEN345
  OfferReplacement(open);
#else
  if(!p.Live){open();return;}
  if(ConfirmClose(false,false,true))CloseSession(false,open);
#endif
 }
}
