#if SIX_DESK
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

// Only immutable tables from the already checked managed component go here.
// The launcher carries the expected digest of EACH independently encoded table.
// Never cache paths, locale preferences, trainers, game saves, or executable code.
internal static class DeskCatalog6 {
 const int Version=1,MaxBytes=4*1024*1024;
 static string Hash(byte[] bytes){
    using(var h=new SHA256Cng())return BitConverter.ToString(h.ComputeHash(bytes)).Replace("-","");
 }
 static string[] Signatures(){
    var entry=Assembly.GetEntryAssembly();
    if(entry==null)return null;
    using(var s=entry.GetManifestResourceStream("desk.catalog6")){
       if(s==null||s.Length>256)return null;
       using(var reader=new StreamReader(s)){
          var a=reader.ReadToEnd().Trim().Split('|');
          return a.Length==3&&a[0]=="6.1"&&a.Skip(1).All(h=>h.Length==64&&h.All(Uri.IsHexDigit))?a:null;
       }
    }
 }
 static readonly string[] expected=Signatures();
 static string Root(){
    string dir=Environment.GetEnvironmentVariable("SHINYPILOT_QA_ROOT");
    if(String.IsNullOrEmpty(dir))dir=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    if(String.IsNullOrEmpty(dir)||!Path.IsPathRooted(dir))throw new IOException("Invalid static data directory");
    return Path.Combine(dir,"ShinyPilotCombined","Static","6");
 }
 static byte[] Read(string path,string digest){
    using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,65536,FileOptions.SequentialScan)){
       if(f.Length<=0||f.Length>MaxBytes)return null;
       byte[] bytes=new byte[(int)f.Length];
       for(int at=0;at<bytes.Length;){
          int got=f.Read(bytes,at,bytes.Length-at);
          if(got==0)return null;
          at+=got;
       }
       return Hash(bytes)==digest?bytes:null;
    }
 }
 static void Commit(string path,byte[] bytes){
    Directory.CreateDirectory(Path.GetDirectoryName(path));
    if(File.Exists(path)&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return;
    var tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
    try{
       using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))f.Write(bytes,0,bytes.Length);
       if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
    }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 static T Table<T>(string name,int index,Func<T> create,Func<T,byte[]> pack,Func<BinaryReader,T> unpack){
    if(expected==null)return create();
    string digest=expected[index],path=null;
    try{
       path=Path.Combine(Root(),name+"-"+digest+".idx");
       var bytes=File.Exists(path)?Read(path,digest):null;
       if(bytes!=null)using(var r=new BinaryReader(new MemoryStream(bytes,false),Encoding.UTF8)){
          if(r.ReadInt32()==Version&&r.ReadInt32()==index){
             var data=unpack(r);
             if(r.BaseStream.Position==r.BaseStream.Length)return data;
          }
       }
    }catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}
    var value=create();
    if(path!=null)try{
       var bytes=pack(value);
       if(Hash(bytes)==digest)Commit(path,bytes);
    }catch(IOException){}catch(UnauthorizedAccessException){}
    return value;
 }
 static byte[] Pack(int index,Action<BinaryWriter> emit){
    using(var stream=new MemoryStream()){
       using(var b=new BinaryWriter(stream,Encoding.UTF8,true)){b.Write(Version);b.Write(index);emit(b);}
       return stream.ToArray();
    }
 }
 static byte[] PackSpecies(string[][] entries){
    return Pack(1,b=>{
       b.Write(entries.Length);
       foreach(var row in entries){b.Write(row.Length);foreach(var v in row)b.Write(v);}
    });
 }
 internal static string[][] Species(Func<string[][]> create){
    return Table("species",1,create,PackSpecies,r=>{
        var entries=new string[r.ReadInt32()][];
        for(int i=0;i<entries.Length;i++){
           var row=entries[i]=new string[r.ReadInt32()];
           for(int j=0;j<row.Length;j++)row[j]=r.ReadString();
        }
        return entries;
    });
 }
 static byte[] PackRoutes(List<Route> routes){
    return Pack(2,b=>{
       // Number strings in first-occurrence order; zero is distinct from "".
       var ids=new Dictionary<string,int>(StringComparer.Ordinal);
       var strings=new List<string>();
       foreach(var row in routes)foreach(string s in new[]{row.Kind,row.Place,row.Level})
          if(s!=null&&!ids.ContainsKey(s)){strings.Add(s);ids.Add(s,strings.Count);}
       b.Write(strings.Count);
       foreach(var s in strings)b.Write(s);
       b.Write(routes.Count);
       foreach(var row in routes){
          b.Write(checked((byte)row.V));b.Write(checked((byte)row.Task));
          b.Write(checked((ushort)row.Number));b.Write(row.Locked);
          foreach(string s in new[]{row.Kind,row.Place,row.Level})b.Write(checked((ushort)(s==null?0:ids[s])));
       }
    });
 }
 internal static List<Route> Routes(Func<List<Route>> create){
    return Table("routes",2,create,PackRoutes,r=>{
       var strings=new string[r.ReadInt32()+1];
       for(int j=1;j<strings.Length;j++)strings[j]=r.ReadString();
       int count=r.ReadInt32();
       var entries=new List<Route>(count);
       for(int i=0;i<count;i++)entries.Add(new Route{
          V=r.ReadByte(),Task=r.ReadByte(),Number=r.ReadUInt16(),Locked=r.ReadBoolean(),
          Kind=strings[r.ReadUInt16()],Place=strings[r.ReadUInt16()],Level=strings[r.ReadUInt16()]
       });
       return entries;
    });
 }
 // Invoked by the clean build-time helper, which has no desk.catalog6.
 public static string Fingerprints(){
    return "6.1|"+Hash(PackSpecies(DB.Dex))+"|"+Hash(PackRoutes(Route.All));
 }
 public static int Prepare(){
    // Static table construction only, with no controls or game objects.
    int count=Route.All.Count+DB.Dex.Length+ConsolePlace.All.Length;
    var route=Route.All.First(r=>r.KalosStarter);
    if(StationScene.For(route,0,0,1)!=null)count++;
    return count+SiteReview.Areas(0,1,"好钓竿").Length;
 }
}
#endif
