// Compare the whole component with the build, including the final short
// extent. The trusted directory lives in the compiled launcher, never in a
// local cache. A generation is not loaded until ALL its bytes have passed.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

internal static class ResidentVerifier {
    const int Width=2097152, MaxBytes=256*1024*1024;
    const string Format="SP-DESK-1";
    static string Hex(byte[] bytes){return BitConverter.ToString(bytes).Replace("-","");}
    static int Blocks(long size){
        if(size<=0||size>MaxBytes)throw new InvalidDataException("Invalid module size");
        return (int)((size+Width-1)/Width);
    }
    static void Fill(Stream stream,byte[] bytes,int count){
        int p=0;
        while(p<count){
            int read=stream.Read(bytes,p,count-p);
            if(read==0)throw new EndOfStreamException();
            p+=read;
        }
    }
    internal sealed class Index {
        internal int Version;
        internal long Length;
        internal string Identity;
        internal byte[][] Entries;
    }
    internal static Index[] Read(Stream source){
        var table=new Index[7];
        if(source==null||source.Length>65536)throw new InvalidDataException("Missing module directory");
        using(var r=new BinaryReader(source,Encoding.UTF8)){
            if(r.ReadString()!=Format||r.ReadInt32()!=Width)throw new InvalidDataException("Unexpected module directory");
            for(int gen=3;gen<=6;gen++){
                var entry=new Index();
                entry.Version=r.ReadByte();entry.Length=r.ReadInt64();
                entry.Identity=Hex(r.ReadBytes(32));
                if(entry.Version!=gen||entry.Identity.Length!=64)throw new InvalidDataException("Wrong assembly");
                entry.Entries=new byte[Blocks(entry.Length)][];
                for(int j=0;j<entry.Entries.Length;j++){
                    entry.Entries[j]=r.ReadBytes(32);
                    if(entry.Entries[j].Length!=32)throw new InvalidDataException("Incomplete module directory");
                }
                table[gen]=entry;
            }
            if(r.BaseStream.Position!=r.BaseStream.Length)throw new InvalidDataException("Extra module entry");
        }
        return table;
    }
    static readonly Lazy<Index[]> verified=new Lazy<Index[]>(()=>Read(typeof(ResidentVerifier).Assembly.GetManifestResourceStream("desk.modules")));
    internal static void Check(FileStream f,int gen,string identity,int readers){
        Check(f,gen,identity,readers,verified.Value);
    }
    internal static void Check(FileStream f,int gen,string identity,int readers,Index[] table){
        var item=table[gen];
        if(item.Version!=gen||item.Length!=f.Length||f.Position!=0||item.Identity!=identity||item.Entries.Length!=Blocks(f.Length))
            throw new InvalidDataException("组件与当前版本不匹配。");
        if(readers==1){
            using(var whole=new SHA256Cng())
                if(Hex(whole.ComputeHash(f))!=identity)throw new InvalidDataException("组件完整性校验失败。");
            return;
        }
        // Keep a single read handle open through Assembly.LoadFile. Serialize
        // the file reads, then let workers check their own disjoint buffers.
        int cursor=0,complete=0;
        int workers=Math.Min(item.Entries.Length,Math.Max(1,Math.Min(4,readers)));
        Action worker=()=>{
            byte[] data=new byte[Width];
            using(var sha=new SHA256Cng()){
                for(;;){
                    int k,count;
                    lock(f){
                        if(cursor==item.Entries.Length)return;
                        k=cursor++;
                        count=(int)Math.Min(Width,item.Length-(long)k*Width);
                        Fill(f,data,count);
                    }
                    var expected=item.Entries[k];
                    var actual=sha.ComputeHash(data,0,count);
                    for(int i=0;i<32;i++)if(actual[i]!=expected[i])throw new InvalidDataException("组件完整性校验失败。");
                    Interlocked.Increment(ref complete);
                }
            }
        };
        try{
            Parallel.For(0,workers,new ParallelOptions{MaxDegreeOfParallelism=workers},i=>worker());
        }catch(AggregateException e){throw new InvalidDataException("组件完整性校验失败。",e.GetBaseException());}
        if(complete!=item.Entries.Length||f.Position!=item.Length||f.Length!=item.Length)
            throw new InvalidDataException("组件读取不完整。");
    }
#if CREATE_DESK_INDEX
    // Build/QA only. Recompute the original canonical SHA-256 as well as
    // every segment under one lock. Both are committed to the executable.
    internal static byte[] Make(string folder,string[] expected){
        byte[] block=new byte[Width];
        using(var output=new MemoryStream()){
            using(var w=new BinaryWriter(output,Encoding.UTF8,true)){
                w.Write(Format);w.Write(Width);
                for(int gen=3;gen<=6;gen++){
                    var path=Path.Combine(folder,"ShinyPilot.Gen"+gen+".dll");
                    using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
                    using(var sha=new SHA256Cng())
                    using(var all=new SHA256Cng()){
                        var entries=new List<byte[]>();
                        int n=Blocks(f.Length);
                        for(int i=0;i<n;i++){
                            int count=(int)Math.Min(Width,f.Length-f.Position);
                            Fill(f,block,count);
                            all.TransformBlock(block,0,count,block,0);
                            entries.Add(sha.ComputeHash(block,0,count));
                        }
                        all.TransformFinalBlock(block,0,0);
                        if(f.Position!=f.Length||Hex(all.Hash)!=expected[gen-3])throw new IOException("Changed module "+gen);
                        w.Write((byte)gen);w.Write(f.Length);w.Write(all.Hash);
                        foreach(var part in entries)w.Write(part);
                    }
                }
            }
            return output.ToArray();
        }
    }
    public static void Main(string[] args){
        if(args.Length!=6)throw new ArgumentException("Expected directory, output and four SHA-256 digests");
        var data=Make(args[0],new[]{args[2],args[3],args[4],args[5]});
        var check=Read(new MemoryStream(data,false));
        for(int i=3;i<=6;i++)if(check[i].Identity!=args[i-1])throw new InvalidDataException("Bad entry "+i);
        File.WriteAllBytes(args[1],data);
    }
#endif
}
