using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

// Azahar's OpenGL cache only. Never reuse NAND, SD, RTC or game state.
// Match the compiled cache to the actual renderer, driver, core and game,
// and to the exact transferable file. Failure just gives a cold start.
sealed class LaunchCache {
    readonly string catalog,session,compiled;
    string driverFile;
    const long Max=12*1024*1024;
    [DllImport("opengl32",ExactSpelling=true)]static extern IntPtr glGetString(int name);
    internal LaunchCache(string root,int version,string gameFile){
        string file="00040000"+DB.TitlesId[version].ToString("X8")+".bin";
        string gl=Path.Combine(root,"Azahar","shaders","opengl");
        session=Path.Combine(gl,"transferable",file);
        compiled=Path.Combine(gl,"precompiled","separable",file);
        var input=new FileInfo(gameFile);
        string stamp=input.FullName+"|"+input.Length+"|"+input.CreationTimeUtc.Ticks+"|"+input.LastWriteTimeUtc.Ticks;
        string imageKey;
        using(var sha=new SHA256Cng())imageKey=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(stamp)),0,12).Replace("-","");
        catalog=Path.Combine(DB.Store,"ShaderCache","Local",imageKey,Path.GetFileName(NativeRuntime.DirectoryPath),file);
    }
    static long Length(string path){
        var f=new FileInfo(path);
        return f.Exists&&f.Length>4&&f.Length<=Max?f.Length:0;
    }
    static string Digest(string path){
        using(var file=File.OpenRead(path))
        using(var sha=new SHA256Cng())return BitConverter.ToString(sha.ComputeHash(file)).Replace("-","");
    }
    static string Driver(){
        var info=new StringBuilder();
        foreach(var key in new[]{0x1F00,0x1F01,0x1F02}){
            var value=Marshal.PtrToStringAnsi(glGetString(key));
            if(String.IsNullOrEmpty(value))return null;
            info.AppendLine(value);
        }
        using(var sha=new SHA256Cng())
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(info.ToString())),0,12).Replace("-","");
    }
    internal void Load(){
        try{
            string key=Driver();
            if(key!=null)driverFile=Path.Combine(Path.GetDirectoryName(catalog),key,Path.GetFileName(catalog));
            if(Length(catalog)==0||File.Exists(session))return;
            Directory.CreateDirectory(Path.GetDirectoryName(session));
            File.Copy(catalog,session,false);
            Console.WriteLine("Video cache loaded "+Length(session));
            if(driverFile==null||Length(driverFile)==0||Length(driverFile+".pair")!=128)return;
            using(var source=File.OpenRead(driverFile)){
                if(File.ReadAllText(driverFile+".pair")!=Digest(session)+Digest(driverFile))return;
                Directory.CreateDirectory(Path.GetDirectoryName(compiled));
                using(var target=new FileStream(compiled,FileMode.CreateNew,FileAccess.Write))source.CopyTo(target);
                Console.WriteLine("Driver shader cache loaded "+source.Length);
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}catch(CryptographicException){}
    }
    static void Store(string dest,Action<string> write){
        Directory.CreateDirectory(Path.GetDirectoryName(dest));
        string temp=Path.Combine(Path.GetDirectoryName(dest),Path.GetRandomFileName()+".tmp");
        try{
            write(temp);
            if(File.Exists(dest))File.Replace(temp,dest,null);
            else File.Move(temp,dest);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    internal void Commit(){
        try{
            long size=Length(session),previous=Length(catalog);
            if(size==0||previous>size)return;
            // The engine can refresh a transfer file without changing its
            // size. Persist the exact data used to identify the driver pair.
            string common=size==previous?Digest(session):null;
            if(common==null||Digest(catalog)!=common)Store(catalog,tmp=>File.Copy(session,tmp,false));
            if(driverFile==null||Length(compiled)==0)return;
            string pair=(common??Digest(session))+Digest(compiled);
            if(Length(driverFile)>0&&Length(driverFile+".pair")==128&&File.ReadAllText(driverFile+".pair")==pair&&
                pair.EndsWith(Digest(driverFile),StringComparison.Ordinal))return;
            Store(driverFile,tmp=>File.Copy(compiled,tmp,false));
            Store(driverFile+".pair",tmp=>File.WriteAllText(tmp,pair,Encoding.ASCII));
        }catch(IOException){}catch(UnauthorizedAccessException){}catch(CryptographicException){}
    }
}
