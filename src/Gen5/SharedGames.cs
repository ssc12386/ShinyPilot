// Shared edition only. The parent supplies read-only compressed cartridge
// resources. Never resolve code, a loose ROM or a directory from this path.
using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;

static class SharedGames {
 internal static Stream Open(string code){
  string parent=Environment.GetEnvironmentVariable("SHINYPILOT_GAME_LIBRARY");
  if(string.IsNullOrEmpty(parent)||!Path.IsPathRooted(parent)||!File.Exists(parent))
   throw new IOException("找不到整合版，请从整合版主程序打开。");
  var library=Assembly.ReflectionOnlyLoadFrom(parent);
  var stream=library.GetManifestResourceStream("game."+code);
  if(stream==null)throw new IOException("整合版缺少所选游戏数据。");
  if(Environment.GetEnvironmentVariable("SHINYPILOT_GEN3456")=="1"&&stream.Length<1048576)
   return new SharedDeflate(stream,library.GetManifestResourceStream("game.blocks"));
  return stream;
 }
 // Reassemble compressed blocks on demand. The normal per-game reader still
 // validates the complete, expanded file against its expected size and hash.
 sealed class SharedDeflate:Stream {
  readonly Stream source;
  readonly int[] offsets,counts;
  readonly long length;
  long position;
  int segment,used;
  public SharedDeflate(Stream map,Stream data){
   source=data;
   try{
    using(var input=new BinaryReader(map)){
     if(data==null||!data.CanSeek||map.Length<20||(map.Length-4)%8!=0||map.Length>1048576||
       input.ReadUInt32()!=0x31425053)throw new InvalidDataException("共享数据目录不完整。");
     int n=(int)((map.Length-4)/8);
     offsets=new int[n];counts=new int[n];
     for(int i=0;i<n;i++){
      int offset=input.ReadInt32(),count=input.ReadInt32();
      if(offset<0||count<=0||count>131072||(long)offset+count>data.Length)throw new InvalidDataException("共享数据块越界。");
      offsets[i]=offset;counts[i]=count;length+=count;
     }
    }
   }catch{if(source!=null)source.Dispose();throw;}
  }
  public override int Read(byte[] buffer,int offset,int count){
   if(buffer==null)throw new ArgumentNullException("buffer");
   if(offset<0||count<0||count>buffer.Length-offset)throw new ArgumentOutOfRangeException();
   int total=0;
   while(count>0&&segment<counts.Length){
    if(used==0)source.Position=offsets[segment];
    int n=source.Read(buffer,offset,Math.Min(count,counts[segment]-used));
    if(n<=0)throw new EndOfStreamException("共享数据缺失，请重新复制完整的工具。");
    used+=n;total+=n;offset+=n;count-=n;position+=n;
    if(used==counts[segment]){segment++;used=0;}
   }
   return total;
  }
  public override long Length{get{return length;}}
  public override long Position{get{return position;}set{throw new NotSupportedException();}}
  public override bool CanRead{get{return true;}}
  public override bool CanSeek{get{return false;}}
  public override bool CanWrite{get{return false;}}
  public override void Write(byte[] b,int o,int n){throw new NotSupportedException();}
  public override void SetLength(long value){throw new NotSupportedException();}
  public override long Seek(long offset,SeekOrigin origin){throw new NotSupportedException();}
  public override void Flush(){}
  protected override void Dispose(bool disposing){if(disposing)source.Dispose();base.Dispose(disposing);}
 }
#if FOURTH
 internal sealed class Info {
  public readonly string Hash;
  public readonly int Size;
  public Info(string hash,int size){Hash=hash;Size=size;}
 }
 internal static readonly Dictionary<string,Info> Games=new Dictionary<string,Info>{
  {"ADAJ",new Info("0ACAF112A5A307110FBC1C0CEDBD88BC7AB21DBACFF6406118CC2363A1C05063",134217728)},
  {"ADAE",new Info("E29BC6EBE431D7A6B238267B6B1521FEC4A3BC14F2FA348798062F870C738454",67108864)},
  {"APAJ",new Info("2D6C8376DD0B32B4DDDFEDEA268A5CA367356380D5C46B0D0775B677DFB348F2",134217728)},
  {"APAE",new Info("2DCC471033D1757EE572415F5773A77AF67B350AD59E2AEB3FC28C1402C3A84C",67108864)},
  {"CPUJ",new Info("532F3044B58CE5DA524ABF9B411150B25D445E371DEC1B19C5A091376C209182",134217728)},
  {"CPUE",new Info("FBCE4C4DEF0C7797F8DD238A3D7A5E48B4A7E3ABD86890AC65F6321CEF781BDB",134217728)},
  {"IPKJ",new Info("24AA2207ED9D6F44869197E8C70A580B738EBE4064A68C99105651D88453A0F1",134217728)},
  {"IPKE",new Info("65F02A56842B75AA92D775D56D657A56FE3FA993550B04DC20704AB82D760105",134217728)},
  {"IPGJ",new Info("A6ABAC6B4BADA789BDDF4A96FF63F1D1F3D99662F0976B088D3D035AC69BEAA0",134217728)},
  {"IPGE",new Info("51D0F94A16AF7D77C067B4CB7D821BA890A13203A2E2C76049623332C0582E20",134217728)},
 };
#endif
}
