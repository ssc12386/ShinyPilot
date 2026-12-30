using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.ComponentModel;

#if STANDALONE
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32 | DllImportSearchPath.UserDirectories)]
#endif

static class NativeRuntime {
    public static string DirectoryPath = AppDomain.CurrentDomain.BaseDirectory;
#if STANDALONE
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, ExactSpelling=true, SetLastError=true)]
    static extern IntPtr AddDllDirectory(string path);
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, ExactSpelling=true, SetLastError=true)]
    static extern IntPtr LoadLibraryExW(string path, IntPtr reserved, uint flags);

    static string Digest(Stream data){
        using(var sha=new SHA256Cng()) return BitConverter.ToString(sha.ComputeHash(data)).Replace("-","");
    }
    static Stream Resource(string name){
        var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("native."+name);
        if(stream==null)throw new FileNotFoundException("程序中缺少 "+name);
        return stream;
    }
    static bool Valid(string path,string digest){
        if(!File.Exists(path))return false;
        using(var file=File.OpenRead(path))return Digest(file)==digest;
    }
    static void Extract(string name,string path,string digest){
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var source=Resource(name))
            using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                source.CopyTo(file);
            if(!Valid(temp,digest))throw new InvalidDataException(name+" 写入校验失败。");
            try{
                if(File.Exists(path))File.Replace(temp,path,null);
                else File.Move(temp,path);
            }catch(IOException){
                // A second window may have installed the same file first.
                if(!Valid(path,digest))throw;
            }
        }finally{File.Delete(temp);}
    }
    internal static string LoadedCoreDigest{get;private set;}
    static readonly Lazy<bool> initialized=new Lazy<bool>(()=>{LoadCore();return true;});
    public static void Initialize(){var loaded=initialized.Value;}
    public static void Warm(){
        System.Threading.ThreadPool.QueueUserWorkItem(ignored=>{
            try{
                Initialize();
#if SIX_DESK
                BundledGames.WarmIndex();
#endif
            }catch(Exception){/* Launch observes and reports the original Lazy exception. */}
        });
    }
    static void LoadCore(){
        string[] names={"libzstd.dll","azahar_libretro.dll"};
        // The host validates the whole managed module. Avoid scanning the
        // embedded native payloads a second time every time the app starts.
        string[] hashes;
        using(var list=Assembly.GetExecutingAssembly().GetManifestResourceStream("native.digests")){
            if(list==null)hashes=Array.ConvertAll(names,name=>{using(var s=Resource(name))return Digest(s);});
            else using(var r=new StreamReader(list))hashes=Array.ConvertAll(names,name=>r.ReadLine());
        }
        if(Array.Exists(hashes,h=>h==null||h.Length!=64||!Array.TrueForAll(h.ToCharArray(),Uri.IsHexDigit)))
            throw new InvalidDataException("缺少模拟器组件校验信息。");
        // Different builds may run concurrently. Never replace another build's loaded DLLs.
        DirectoryPath=Path.Combine(DB.Store,"Runtime",hashes[0].Substring(0,16)+"-"+hashes[1].Substring(0,16));
        Directory.CreateDirectory(DirectoryPath);
        if(AddDllDirectory(DirectoryPath)==IntPtr.Zero)throw new Win32Exception(Marshal.GetLastWin32Error());
        for(int i=0;i<names.Length;i++){
            string path=Path.Combine(DirectoryPath,names[i]);
            if(!TryLoad(path,hashes[i])){
                Extract(names[i],path,hashes[i]);
                if(!TryLoad(path,hashes[i]))throw new InvalidDataException(names[i]+" 校验失败。");
            }
        }
        // TryLoad verified the open file immediately before loading its image.
        LoadedCoreDigest=hashes[1];
    }
    static bool TryLoad(string path,string digest){
        if(!File.Exists(path))return false;
        using(var file=File.OpenRead(path)){
            if(Digest(file)!=digest)return false;
#if SIX_DESK
            // Keep the shared compression dependency resident. Retro revalidates
            // and owns the actual core only for the active console session.
            if(Path.GetFileName(path)=="azahar_libretro.dll")return true;
#endif
            const uint dllLoadDir=0x100, system32=0x800;
            if(LoadLibraryExW(path,IntPtr.Zero,dllLoadDir | system32)==IntPtr.Zero)
                throw new Win32Exception(Marshal.GetLastWin32Error());
            return true;
        }
    }
#endif
}
