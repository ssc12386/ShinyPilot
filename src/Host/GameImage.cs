using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Security.Cryptography;

// Only accept clear applications. No installation into a user's emulator profile.
sealed class GameImage {
 public int Version;
 public long Offset,Length;
 static long Align(long n){return (n+63)&~63L;}
 static byte[] Read(FileStream f,long start,int size){
    if(start<0||start>f.Length-size)throw new InvalidDataException("游戏文件不完整。");
    var b=new byte[size];f.Position=start;
    for(int i=0,n;i<size;i+=n){n=f.Read(b,i,size-i);if(n==0)throw new EndOfStreamException();}
    return b;
 }
 static bool Tag(byte[] b,int pos,string text){return Encoding.ASCII.GetString(b,pos,text.Length)==text;}
 static long Big(byte[] b,int p,int count){long v=0;while(count-->0)v=checked(v*256+b[p++]);return v;}
 static InvalidDataException Unsupported(){return new InvalidDataException("请选择自备的六代未加密游戏本体。安装包目前支持 X / Y 的未加密原版，不支持更新包。");}
 public static GameImage Inspect(string path){
    using(var input=File.OpenRead(path))return Inspect(input);
 }
 static GameImage Inspect(FileStream f){
    var header=Read(f,0,512);long start=0,declared=0,program=0;
    bool cart=Tag(header,256,"NCSD");
    bool cia=!cart&&!Tag(header,256,"NCCH");
    if(cart){
       start=(long)BitConverter.ToUInt32(header,0x120)*512;
       if(start<512)throw Unsupported();
    }else if(cia){
       if(BitConverter.ToUInt32(header,0)!=0x2020||(header[32]&128)==0)throw Unsupported();
       long meta=Align(0x2020)+Align(BitConverter.ToUInt32(header,8))+Align(BitConverter.ToUInt32(header,12));
       long metaLength=BitConverter.ToUInt32(header,16);
       if(metaLength<0xb34||metaLength>0x400000)throw Unsupported();
       start=meta+Align(metaLength);
       byte[] t=Read(f,meta,0xb34);
       if(Big(t,0,4)!=0x10004||Big(t,0x1de,2)<1||Big(t,0x1e0,2)!=0||Big(t,0xb08,2)!=0)throw Unsupported();
       if((Big(t,0xb0a,2)&1)!=0)throw Unsupported();
       program=Big(t,0x18c,8);declared=Big(t,0xb0c,8);
       long total=BitConverter.ToInt64(header,24);
       if(total<declared||total>f.Length-start||declared<0x800)throw Unsupported();
    }
    byte[] app=Read(f,start,512);
    if(!Tag(app,256,"NCCH")||BitConverter.ToUInt32(app,0x11c)!=0x40000)throw Unsupported();
    int version=Array.IndexOf(DB.TitlesId,BitConverter.ToInt32(app,0x118));
    if(version<0||cia&&(version>=2||program!=BitConverter.ToInt64(app,0x118)))throw Unsupported();
    if((app[0x18f]&4)==0)throw new InvalidDataException(DB.Titles[version]+" 为加密文件。请选择已解密的游戏本体。");
    long size=(long)BitConverter.ToUInt32(app,260)*512;
    long exe=(long)BitConverter.ToUInt32(app,0x1a0)*512;
    if(size>f.Length-start||size<0x800||cia&&declared!=size||exe<512||exe>size-512||!Tag(Read(f,start+exe,8),0,".code"))throw Unsupported();
    return new GameImage{Version=version,Length=size,Offset=cia?start:0};
 }
 public static string Prepare(string path,int expected,Action<string> progress,Func<bool> stopped){
    using(var input=File.OpenRead(path)){
       var app=Inspect(input);
       if(app.Version!=expected)throw new InvalidDataException("游戏版本已改变，请重新选择。");
       var dir=Path.Combine(DB.Store,"Games");
       string identity=Path.GetFullPath(path)+"|"+input.Length+"|"+File.GetLastWriteTimeUtc(path).Ticks;
       string tag;
       using(var hash=SHA256.Create())tag=BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(identity)),0,12).Replace("-","");
       if(app.Offset==0){
          string cached=Path.Combine(dir,DB.Games[expected]+"-"+tag+".cci");
          try{
             if(File.Exists(cached)&&new FileInfo(cached).Length==input.Length&&Inspect(cached).Version==expected)
                return cached;
          }catch(IOException){}catch(UnauthorizedAccessException){}catch(InvalidDataException){}
          return path;
       }
       Directory.CreateDirectory(dir);
       string target=Path.Combine(dir,DB.Games[expected]+"-"+tag+".cxi");
       if(File.Exists(target)&&new FileInfo(target).Length==app.Length&&Inspect(target).Version==expected)return target;
       string tmp=target+"."+Guid.NewGuid().ToString("N")+".tmp";
       try{
         progress("首次准备游戏副本，请稍候…");
         input.Position=app.Offset;
         using(var output=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
           var buf=new byte[4194304];long remaining=app.Length;int last=-1;
           while(remaining>0){
             if(stopped())throw new OperationCanceledException("已取消准备。");
             int n=input.Read(buf,0,(int)Math.Min(buf.Length,remaining));
             if(n==0)throw new EndOfStreamException();
             output.Write(buf,0,n);remaining-=n;
             int percent=(int)(100*(app.Length-remaining)/app.Length);
             if(percent!=last){progress("首次准备 "+DB.Titles[expected]+" 游戏副本    "+percent+"%");last=percent;}
           }
         }
         if(Inspect(tmp).Version!=expected)throw Unsupported();
         try{File.Move(tmp,target);}catch(IOException){
           if(!File.Exists(target)||new FileInfo(target).Length!=app.Length||Inspect(target).Version!=expected)throw;
         }
         return target;
       }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
 }
}
