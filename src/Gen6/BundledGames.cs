using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

// The compressed data follows the PE image. Only the requested version is
// materialized, on the emulator thread, before handing Azahar a normal path.
static class BundledGames {
    public static bool Enabled {
        get {
#if LOCAL_GAMES
            return true;
#else
            return false;
#endif
        }
    }
    const int Footer=52, MaxBlock=131072;
    [DllImport("libzstd.dll")]
    static extern long ZSTD_decompress(byte[] dst,long cap,byte[] src,long size);
    static InvalidDataException Damaged(){
        return new InvalidDataException("内置游戏数据校验失败。请检查 EXE 是否复制完整，或在右上角选择游戏文件。");
    }
    static string Hex(byte[] bytes){return BitConverter.ToString(bytes).Replace("-","");}
    static string Hash(Stream file){
        using(var sha=new SHA256CryptoServiceProvider())return Hex(sha.ComputeHash(file));
    }
    sealed class GameIndex {
        public string Path;
        public long Length,Stamp,Start,DataLength;
        public byte[] Table;
    }
    static volatile GameIndex cached;
#if SIX_DESK
    // Preload only the small verified directory of the game pack, not a ROM.
    // No file handles are retained. Opening a replaced pack revalidates it.
    internal static void WarmIndex(){
        if(!Enabled||cached!=null)return;
        string image=SuiteLibrary.GamePack();
        long start,length;
        using(var input=new FileStream(image,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete,65536,FileOptions.RandomAccess))
        using(var index=ReadIndex(input,out start,out length)){}
    }
#endif
    static BinaryReader ReadIndex(FileStream input,out long dataStart,out long dataLength){
        var stamp=File.GetLastWriteTimeUtc(input.Name).Ticks;
        var hit=cached;
        if(hit!=null&&hit.Length==input.Length&&hit.Stamp==stamp&&hit.Path==input.Name){
            dataStart=hit.Start;dataLength=hit.DataLength;
            return new BinaryReader(new MemoryStream(hit.Table,false));
        }
        if(input.Length<Footer)throw Damaged();
        input.Position=input.Length-Footer;
        var reader=new BinaryReader(input,Encoding.ASCII,true);
        string checksum=Hex(reader.ReadBytes(32));
        dataLength=reader.ReadInt64();
        int length=reader.ReadInt32();
        if(Encoding.ASCII.GetString(reader.ReadBytes(8))!="SP6ROM01"||
           length<=0||length>32*1024*1024||dataLength<=0||dataLength>=input.Length-length-Footer)
            throw Damaged();
        dataStart=input.Length-Footer-length-dataLength;
        input.Position=dataStart+dataLength;
        var bytes=reader.ReadBytes(length);
        var table=new MemoryStream(bytes,false);
        if(bytes.Length!=length||Hash(table)!=checksum)throw Damaged();
        cached=new GameIndex{Path=input.Name,Length=input.Length,Stamp=stamp,Start=dataStart,DataLength=dataLength,Table=bytes};
        table.Position=0;
        return new BinaryReader(table);
    }
    static string Identity(FileInfo f,string digest){
        return digest+"|"+f.LastWriteTimeUtc.Ticks+"|"+f.CreationTimeUtc.Ticks;
    }
    static void Remember(string path,string identity){
        try{File.WriteAllText(path+".checked",identity);}catch(IOException){}catch(UnauthorizedAccessException){}
    }
    static bool Verified(string path,int v,long size,string digest,Func<bool> stop,Action<string> report){
        try{
            var f=new FileInfo(path);
            if(!f.Exists||f.Length!=size||GameImage.Inspect(path).Version!=v)return false;
            string stamp=path+".checked";
            string identity=Identity(f,digest);
            if(File.Exists(stamp)&&new FileInfo(stamp).Length<256&&File.ReadAllText(stamp)==identity)return true;
            // An existing cache with a missing or outdated verification stamp
            // needs a full read. Keep that read cancellable as well.
            using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,131072,FileOptions.SequentialScan))
            using(var sha=new SHA256CryptoServiceProvider()){
                var buffer=new byte[2097152];
                int n,last=-1;
                while((n=file.Read(buffer,0,buffer.Length))!=0){
                    if(stop())throw new OperationCanceledException();
                    sha.TransformBlock(buffer,0,n,null,0);
                    int pct=(int)(file.Position*100/size);
                    if(last!=pct){last=pct;report("正在核对已有游戏 · "+DB.Titles[v]+"  "+pct+"%");}
                }
                sha.TransformFinalBlock(new byte[0],0,0);
                if(Hex(sha.Hash)!=digest)return false;
            }
            Remember(path,identity);
            return true;
        }catch(IOException){return false;}catch(InvalidDataException){return false;}
    }
    public static string Prepare(int version,Action<string> report,Func<bool> stop){
        if(!Enabled||version<0||version>=4)throw Damaged();
        string dir=Path.Combine(DB.Store,"Games");
        Directory.CreateDirectory(dir);
        long origin,length;
#if GEN3456
        string image=SuiteLibrary.GamePack();
#else
        string image=typeof(BundledGames).Assembly.Location;
#endif
        using(var input=new FileStream(image,FileMode.Open,FileAccess.Read,
                                       FileShare.Read|FileShare.Delete,262144,FileOptions.SequentialScan))
        using(var index=ReadIndex(input,out origin,out length)){
            for(int v=0;v<4;v++){
                long size=index.ReadInt64();
                string digest=Hex(index.ReadBytes(32));
                int count=index.ReadInt32();
                if(size<=0||size>4294967296L||count<=0||count>524288||
                   index.BaseStream.Length-index.BaseStream.Position<count*16L)throw Damaged();
                if(v!=version){index.BaseStream.Position+=count*16L;continue;}
                string ext=v<2?".cxi":".cci";
                string target=Path.Combine(dir,DB.Games[v]+"-Packed-"+digest.Substring(0,24)+ext);
                report("正在检查内置游戏 · "+DB.Titles[v]);
                if(Verified(target,v,size,digest,stop,report)){report("使用已核对的游戏文件 · "+DB.Titles[v]);return target;}
                foreach(var old in Directory.GetFiles(dir,DB.Games[v]+"-*"+ext)){
                    if(stop())throw new OperationCanceledException();
                    if(!old.Equals(target,StringComparison.OrdinalIgnoreCase)&&Verified(old,v,size,digest,stop,report)){
                        report("使用已核对的游戏文件 · "+DB.Titles[v]);return old;
                    }
                }
                string temp=target+"."+Guid.NewGuid().ToString("N")+".tmp";
                try{
                    var compressed=new byte[MaxBlock*2];var block=new byte[MaxBlock];
                    using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,131072,FileOptions.SequentialScan))
                    using(var sha=new SHA256CryptoServiceProvider()){
                        // Two 2 MiB buffers bound the overlap. Only the previous
                        // batch may be hashing/writing while we unpack the next.
                        var batch=new byte[2097152];var spare=new byte[batch.Length];
                        Task write=null;
                        int used=0;
                        long processed=0;
                        try{
                            int last=-1;
                            for(int i=0;i<count;i++){
                                if(stop())throw new OperationCanceledException();
                                long pos=index.ReadInt64();
                                int packed=index.ReadInt32(),n=index.ReadInt32();
                                if(pos<0||packed<=0||packed>compressed.Length||pos>length-packed||
                                   n<=0||n>MaxBlock||processed>size-n)throw Damaged();
                                if(input.Position!=origin+pos)input.Position=origin+pos;
                                for(int got=0;got<packed;){
                                    int bytes=input.Read(compressed,got,packed-got);
                                    if(bytes==0)throw Damaged();
                                    got+=bytes;
                                }
                                if(ZSTD_decompress(block,n,compressed,packed)!=n)throw Damaged();
                                Buffer.BlockCopy(block,0,batch,used,n);
                                used+=n;processed+=n;
                                if(used>batch.Length-MaxBlock||i==count-1){
                                    if(write!=null)write.GetAwaiter().GetResult();
                                    var buffer=batch;int bytes=used;
                                    write=Task.Run(()=>{
                                        sha.TransformBlock(buffer,0,bytes,null,0);
                                        output.Write(buffer,0,bytes);
                                    });
                                    batch=spare;spare=buffer;used=0;
                                }
                                int percent=(int)(processed*100/size);
                                if(percent!=last){last=percent;report("首次准备内置游戏 · "+DB.Titles[v]+"  "+percent+"%");}
                            }
                        }finally{
                            if(write!=null)write.GetAwaiter().GetResult();
                        }
                        if(stop())throw new OperationCanceledException();
                        sha.TransformFinalBlock(new byte[0],0,0);
                        if(output.Position!=size||Hex(sha.Hash)!=digest)throw Damaged();
                    }
                    if(GameImage.Inspect(temp).Version!=v)throw Damaged();
                    try{
                        if(File.Exists(target))File.Replace(temp,target,null);
                        else File.Move(temp,target);
                    }catch(IOException){if(!Verified(target,v,size,digest,stop,report))throw;}
                    Remember(target,Identity(new FileInfo(target),digest));
                    report("游戏已准备好，下次可直接使用 · "+DB.Titles[v]);
                    return target;
                }finally{File.Delete(temp);}
            }
        }
        throw Damaged();
    }
}
