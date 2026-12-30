using System;
using System.IO;
using System.Drawing;
using System.Threading;
using System.Text;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using Bag = System.Collections.Generic.Dictionary<string,object>;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32 | DllImportSearchPath.UserDirectories)]

// Only the existing game surface needs these two captions. No desktop
// controls, settings forms, launch code or test harness are compiled here.
static class UI {
    internal static readonly Color Dark=Color.FromArgb(35,38,43),Yellow=Color.FromArgb(255,206,65);
    internal static Label Label(Control parent,string text,int x,int y,int w,int h,int size,bool bold){
        var l=new Label{Text=text,AutoSize=false,UseMnemonic=false,AutoEllipsis=true,
            Font=new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular)};
        l.SetBounds(x,y,w,h);parent.Controls.Add(l);
        return l;
    }
}

namespace ShinyPilot.Gen7 {
    // The host remains responsible for all permission, validation and loading.
    // No assembly probing, extraction, path registration or direct load here.
    internal sealed class Runtime7 {
        internal readonly Form Owner;
        internal readonly Func<IDisposable> Acquire;
        readonly Func<string> native;
        readonly string store;
        readonly int ui;
        Runtime7(Form form,Func<IDisposable> lease,Func<string> init,string root){
            Owner=form;Acquire=lease;native=init;store=root;ui=Thread.CurrentThread.ManagedThreadId;
        }
        internal bool OnUI {get{return Thread.CurrentThread.ManagedThreadId==ui;}}
        static bool LocalPath(string p){
            return !string.IsNullOrWhiteSpace(p)&&p.Length>=3&&p[1]==':'&&(p[2]=='\\'||p[2]=='/');
        }
        internal static Runtime7 Bind(Bag settings){
            object f,l,n,s;
            if(settings==null||!settings.TryGetValue("owner",out f)||!settings.TryGetValue("lease",out l)||
               !settings.TryGetValue("native",out n))return null;
            var form=f as Form;var lease=l as Func<IDisposable>;var init=n as Func<string>;
            if(form==null||form.IsDisposed||form.Disposing||form.InvokeRequired||lease==null||init==null)return null;
            string path=null;
            if(settings.TryGetValue("store",out s)){
                if(!LocalPath(s as string))return null;
                path=Path.GetFullPath((string)s);
            }
            return new Runtime7(form,lease,init,path);
        }
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern IntPtr GetModuleHandleW(string module);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern int GetModuleFileNameW(IntPtr module,StringBuilder path,int max);
        static void RequireModule(string root,string name){
            var module=GetModuleHandleW(name);
            var path=new StringBuilder(1024);
            int size=module==IntPtr.Zero?0:GetModuleFileNameW(module,path,path.Capacity);
            if(size==0||size>=path.Capacity||
               !string.Equals(Path.GetFullPath(path.ToString()),Path.Combine(root,name),StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("共用运行库尚未加载或与指定目录不一致。"+name);
        }
        internal static void CheckGame(string path,int version){
            if(version<2||version>3)throw new InvalidOperationException("现场仅支持究极之日和究极之月。");
            if(!File.Exists(path))throw new FileNotFoundException("所选游戏文件不存在。");
            GameImage g;
            try{g=GameImage.Inspect(path);}
            catch(InvalidDataException){
                throw new InvalidDataException("无法读取所选游戏。请选择与存档一致、可直接运行的究极日月游戏本体。");
            }
            if(g.Version!=version||g.Offset!=0)throw new InvalidDataException("需要与存档相符的 "+DB.Titles[version]+" 本体（.3ds、.cci 或 .cxi）。");
        }
        internal string Prepare(Engine e,bool freshTrainer=false){
            if(OnUI||Thread.CurrentThread.GetApartmentState()!=ApartmentState.STA)
                throw new InvalidOperationException("游戏需要独立的 STA 工作线程。");
            if(freshTrainer){
                if(e.Save!=null||e.Version<2||e.Version>3||(e.Language!=1&&e.Language!=2&&e.Language!=9))
                    throw new InvalidDataException("请使用究极日月的日文、英文或简体中文开局。");
            }else if(e.Save==null||e.Save.Version!=e.Version)throw new InvalidDataException("请先导入本版本的游戏进度。");
            CheckGame(e.Rom,e.Version);
            if(e.Exit)return null;
            string folder=native();
            if(e.Exit)return null;
            if(!LocalPath(folder))throw new InvalidOperationException("宿主未提供共用运行库的有效目录。");
            folder=Path.GetFullPath(folder);
            RequireModule(folder,"libzstd.dll");
            // Retro owns and verifies the exact core image for this session.
            // Never keep its cached SD directory across two players.
            if(!File.Exists(Path.Combine(folder,"azahar_libretro.dll")))throw new InvalidDataException("缺少共用游戏组件。");
            e.RuntimeFolder=folder;
            var root=store;
            if(root==null){
                var runtime=Directory.GetParent(folder.TrimEnd('\\','/'));
                if(runtime==null||runtime.Parent==null||!string.Equals(runtime.Name,"Runtime",StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("请为七代指定独立的进度目录。");
                root=Path.Combine(runtime.Parent.FullName,"Seven");
            }
            if(e.Exit)return null;
            return DB.StartFolder(e.Version,e.Save,e.Language,root);
        }
    }
}
