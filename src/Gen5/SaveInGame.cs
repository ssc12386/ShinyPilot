using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Text;

partial class Pilot {
 internal int ExportSpecies;
 internal static string WithSaveCommand(string source){
  const string entry="local function command(op)";
  Require(source.Contains(entry),"没有加载游戏存档组件。");
  var script=Encoding.UTF8.GetString(Resource("save5")).TrimStart('\ufeff');
  return source.Replace(entry,script+"\n"+entry+"\n if op==\"FIELD_SAVE5\" then return fieldSave5() end");
 }

 // The save footer in both Unova releases holds the update counter in the
 // word immediately before this block's checksum. No save bytes are edited.
 static int SaveNumber(byte[] data){
  return BitConverter.ToUInt16(data,data[0x1941f]>=22?0x194b0:0x19468);
 }
 internal byte[] SaveAndRead(){return VerifiedSave5(false);}
 internal byte[] SaveForClock5(){return VerifiedSave5(true);}
 byte[] VerifiedSave5(bool temporary){
  Require(Live&&!Held,"请先恢复手动操作，再点「一键导出」。");
  byte[] before=CartBytes();
  bool blank=NewGame&&(before.All(b=>b==255)||before.All(b=>b==0));
  if(!blank)Require(Identify(before)==Code,"当前存档与游戏不符，已停止导出。");
  string reply=Call("FIELD_SAVE5");
  if(reply=="WAIT")throw new InvalidDataException("还没确认游戏内保存完成。请不要关闭游戏，等回到地图再试。");
  if(reply=="MENU")throw new InvalidDataException("请关闭游戏菜单，回到能走动的地图后再导出。");
  if(reply=="PROMPT")throw new InvalidDataException("游戏没有显示保存确认框。请先退出对话或剧情，再重试。");
  Require(reply=="SAVED","当前无法在游戏里保存。请先结束战斗或对话，关闭菜单，回到能自由走动的地图。");
  Require(Live,"游戏已关闭，无法确认是否保存。");
  var data=CheckedCartridge5();
  Thread.Sleep(220);
  Require(data.SequenceEqual(CheckedCartridge5()),"存档仍在写入，请等待保存完成再试。");
  Require(blank||(!data.SequenceEqual(before)&&SaveNumber(data)!=SaveNumber(before)),
    "没有检测到新的游戏内存档，请回到地图后重试。");
  var field=new Field(Call("READ"));
  Require(BitConverter.ToUInt32(data,0x19414)==field.ID&&data[0x18e04]==field.Count&&
     BitConverter.ToUInt16(data,0x19580)==field.Map&&BitConverter.ToUInt16(data,0x19586)==field.X&&
     BitConverter.ToUInt16(data,0x1958e)==field.Y,"游戏位置或队伍和刚保存的进度不符，请在地图上重试。");
#if GEN345
  if(!temporary)BindSavedClock5(data,field);
#endif
  return data;
 }
 internal static void PublishSave(byte[] data,string path){
  Require(!File.Exists(path)&&!Directory.Exists(path),"这个文件名已使用。请换一个新名字，不会覆盖已有存档。");
  string scratch=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path)),"."+Guid.NewGuid().ToString("N")+".tmp");
  bool created=false;
  try{
   using(var file=new FileStream(scratch,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    created=true;file.Write(data,0,data.Length);file.Flush(true);
   }
   Require(File.ReadAllBytes(scratch).SequenceEqual(data),"写入的存档不完整，已取消导出。");
   File.Move(scratch,path);created=false;
  }finally{if(created)try{File.Delete(scratch);}catch(IOException){}catch(UnauthorizedAccessException){}}
 }
}
