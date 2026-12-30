using System;
using System.IO;
using System.Text;
#if FOURTH
using System.Windows.Forms;
#endif

// File routing is read-only. Each engine revalidates the payload before import.
static class Gen34Save {
 internal const string Key="SHINYPILOT_GEN34_DROP";
 internal const string View="SHINYPILOT_GEN34_VIEW";
 internal static bool Six {get{return Environment.GetEnvironmentVariable("SHINYPILOT_GEN3456")=="1";}}
 internal static bool Seven {get{return Six&&Environment.GetEnvironmentVariable("SHINYPILOT_GEN34567")=="1";}}
 internal static bool SixthName(string path){
  return Six&&!String.IsNullOrWhiteSpace(path)&&(String.Equals(Path.GetFileName(path),"main",StringComparison.OrdinalIgnoreCase)
   ||path.EndsWith(".main",StringComparison.OrdinalIgnoreCase));
 }
 internal static int Generation(string path){
  if(String.IsNullOrWhiteSpace(path)||!File.Exists(path))throw new FileNotFoundException("找不到这个存档，请检查文件位置。");
  long size=new FileInfo(path).Length;
  if(Seven&&(size==0x6be00||size==0x6cc00)&&(SixthName(path)||path.EndsWith(".sav",StringComparison.OrdinalIgnoreCase))){
   // Only route here. The seventh-generation library verifies every save
   // block before it publishes a player or replaces prior search results.
   using(var f=new BinaryReader(File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read))){
    f.BaseStream.Position=(size==0x6be00?0x1200:0x1400)+4;
    int edition=f.ReadByte()-30;
    f.BaseStream.Position=size-496;
    if(edition>=0&&edition<=3&&(edition<2)==(size==0x6be00)&&f.ReadUInt32()==0x42454546)return 7;
   }
   throw new InvalidDataException("没有识别到完整的七代 main 存档。请先在游戏内保存，再导入。");
  }
  if(Six&&(SixthName(path)||((size==0x65600||size==0x76000)&&path.EndsWith(".sav",StringComparison.OrdinalIgnoreCase)))){
   if(size==0x65600||size==0x76000){
    using(var f=new BinaryReader(File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read))){
     f.BaseStream.Position=0x14004;
     int version=f.ReadByte()-24;
     f.BaseStream.Position=size-496;
     if(version>=0&&version<=3&&(version<2)==(size==0x65600)&&f.ReadUInt32()==0x42454546)return 6;
    }
   }
   throw new InvalidDataException("没有识别到完整的六代 main 存档。请先在游戏内保存，再导入。");
  }
  if(path.EndsWith(".sav",StringComparison.OrdinalIgnoreCase)&&(size==65536||size==65552||size==131072||size==131088)){
   // GBA saves rotate fourteen sectors per slot. A partial backup slot is normal.
   using(var r=new BinaryReader(File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read))){
    for(int start=0;start+0xe000<=size;start+=0xe000){
     int seen=0;uint counter=0;
     for(int n=0;n<14;n++){
      r.BaseStream.Position=start+n*4096+0xff4;
      int id=r.ReadUInt16();r.ReadUInt16();
      if(id>=14||(seen&(1<<id))!=0||r.ReadUInt32()!=0x08012025)break;
      uint current=r.ReadUInt32();
      if(n>0&&current!=counter)break;
      seen|=1<<id;counter=current;
     }
     if(seen==0x3fff)return 3;
    }
   }
   throw new InvalidDataException("没有找到完整的三代游戏存档，请在游戏内保存后再导入。");
  }
#if GEN345
  if(size!=524288&&size!=524410)throw new InvalidDataException("请选择三代 .sav 或四、五代 .sav、.dsv 存档。即时存档无法导入。");
#else
  if(size!=524288&&size!=524410)throw new InvalidDataException("请选择三代 .sav 或四代 .sav、.dsv 游戏存档。");
#endif
  return SaveDrop.Generation(path);
 }
}
#if FOURTH && !GEN345
partial class Window {
 void SwitchToThird(string path){
  if(p.Live||busy||exporting||closingSession||confirmingClose){
   var reason=p.Live?"请先保存并关闭当前游戏，再切换到第三世代。":"请先停止任务或等待保存完成，再切换世代。";
   if(p.Live)MessageBox.Show(this,reason,"切换世代",MessageBoxButtons.OK,MessageBoxIcon.Information);
   else Note(reason,true);
   return;
  }
  var drop=Environment.GetEnvironmentVariable(Gen34Save.Key);
  if(Environment.GetEnvironmentVariable("SHINYPILOT_GEN34")!="1"||String.IsNullOrEmpty(drop)){
   Note("请从三四代乱数工具切换世代。",true);return;
  }
  using(var stream=new FileStream(drop,FileMode.CreateNew,FileAccess.Write,FileShare.None))
  using(var writer=new StreamWriter(stream,new UTF8Encoding(false))){
   writer.WriteLine(workspace.Navigation);
   if(path!=null)writer.Write(Path.GetFullPath(path));
  }
  FormClosedEventHandler done=(s,e)=>Environment.ExitCode=43;
  FormClosed+=done;
  try{Close();}
  finally{
   if(!IsDisposed){
    FormClosed-=done;
    File.Delete(drop);
   }
  }
 }
}
#endif
