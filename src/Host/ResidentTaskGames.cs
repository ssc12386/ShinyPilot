using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Reflection;
using System.Windows.Forms;
using System.Collections.Generic;

internal sealed partial class ResidentHost {
#if !LOCAL_IMPORT
    static readonly LocalCatalog localFiles=new LocalCatalog();
#endif
    static void OpenTaskLibrary(){
#if !LOCAL_IMPORT
        localFiles.ReadSaved();
        var result=localFiles.StartupImport();
        if(result.Length!=0){
            Trace(result);
            EventHandler ready=null;
            ready=delegate{
                Application.Idle-=ready;
                var main=Application.OpenForms.OfType<ResidentHost>().FirstOrDefault();
                if(main!=null&&main.Visible&&!main.IsDisposed)main.FolderNotice(result);
            };
            Application.Idle+=ready;
        }
        localFiles.Apply();
#endif
        AppDomain.CurrentDomain.SetData("ShinyPilot.RememberLocal",(Action<string,string>)RememberTaskGame);
    }

    void FolderNotice(string text){
        var tip=new ToolTip{ShowAlways=true};
        var timer=new System.Windows.Forms.Timer{Interval=7000};
        EventHandler close=null;
        close=delegate{
            Disposed-=close;timer.Stop();timer.Dispose();tip.Dispose();
        };
        Disposed+=close;timer.Tick+=close;timer.Start();
        tip.Show(text,this,25,80,6500);
    }
    static bool IsUltra7(string key){return key=="US"||key=="UM";}
    internal static string LocalGamePath7(string key){
        if(!IsUltra7(key))return "";
        var file=AppDomain.CurrentDomain.GetData("ShinyPilot.Local."+key) as string;
        return File.Exists(file)?file:"";
    }

    static void RememberTaskGame(string key,string path){
        if(!IsUltra7(key)){
#if LOCAL_IMPORT
            RememberLocal(key,path);
#endif
            return;
        }
        if(String.IsNullOrWhiteSpace(path)||!Path.IsPathRooted(path)||path.StartsWith(@"\\",StringComparison.Ordinal)||
           path.IndexOfAny(new[]{'\t','\r','\n'})>=0)throw new InvalidDataException("请选择本机游戏文件。");
        using(var guard=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
            var g=LocalCatalog.Inspect(path,"已选");
            if(g.Gen!=7||g.Key!=key)throw new InvalidDataException("游戏版本不符，请选择"+(key=="US"?"究极之日":"究极之月")+"。");
            localFiles.Register(g);
        }
        localFiles.Apply();
    }

    internal bool SelectLocalGame7(string key){
        if(!IsUltra7(key)||choosingGeneration||!Enabled||InvokeRequired||Current!=7)return false;
        var source=Active;
        choosingGeneration=true;
        try{
            string block=TaskAddBlock(source);
            if(block.Length!=0)throw new InvalidOperationException(block);
            var nav=source.Call("nav");
            if(!nav.EndsWith(key=="US"?":2":":3",StringComparison.Ordinal))return false;
            using(var d=new OpenFileDialog{Title="选择"+(key=="US"?"究极之日":"究极之月")+"游戏本体",
                Filter="3DS 游戏 (*.3ds;*.cci;*.cxi)|*.3ds;*.cci;*.cxi",CheckFileExists=true,
                Multiselect=false,RestoreDirectory=true}){
                if(d.ShowDialog(this)!=DialogResult.OK)return false;
                if(TaskAddBlock(source).Length!=0||Current!=7||source.Call("nav")!=nav)return false;
                RememberTaskGame(key,d.FileName);
                return true;
            }
        }catch(Exception error){Report(error);return false;}
        finally{choosingGeneration=false;}
    }

    sealed class ReviewedGame {
        internal int Generation,Version=-1,Region=-1,Required=-1;
        internal string File,Key,Label,Stamp;
        internal long Size,Written;
        internal bool Manual;
        internal bool SameFile(FileInfo f){
            return Size==f.Length&&Written==f.LastWriteTimeUtc.Ticks&&
                LocalCatalog.PathComparer.Equals(File,f.FullName);
        }
    }

    // No registration until the user confirms the exact reviewed file and version.
    string CheckTaskRom(string path,ReviewedGame item,bool commit){
        if(String.IsNullOrWhiteSpace(path)||!Path.IsPathRooted(path)||path.IndexOfAny(new[]{'\t','\r','\n'})>=0)
            return "请选择本机的 ROM 文件。";
        if(commit&&InvokeRequired)return "请在当前工作台确认添加。";
        try{
            var info=new FileInfo(path);
            if(info.FullName.StartsWith(@"\\",StringComparison.Ordinal)||!info.Exists||
               (info.Attributes&(FileAttributes.Offline|FileAttributes.ReparsePoint))!=0)
                return "文件不在本机或已移动，请重新选择。";
            using(var guard=new FileStream(info.FullName,FileMode.Open,FileAccess.Read,FileShare.Read)){
                info.Refresh();
                if(commit&&(String.IsNullOrEmpty(item.Key)||!item.SameFile(info)))return "文件已变化，请重新选择。";
                var g=item.Manual?LocalCatalog.InspectAs(info.FullName,"添加 ROM",item.Generation,item.Version,item.Region)
                    :LocalCatalog.Inspect(info.FullName,"添加 ROM");
                int version=LocalCatalog.Index(g),region=g.Gen>5?-1:g.Key.EndsWith("J",StringComparison.Ordinal)?0:1;
                if(g.Gen<3||g.Gen>7||version<0||version>=(g.Gen==7?4:SessionPlan.Titles[g.Gen].Length))
                    return "暂不支持这个游戏版本。";
                if((item.Manual||commit)&&(item.Generation!=g.Gen||item.Version!=version||item.Region!=region))
                    return "文件与选择的游戏版本或地区不符。";
                if(!commit){
                    item.Generation=g.Gen;item.Version=version;item.Region=region;item.Key=g.Key;item.Label=g.Name;item.Stamp=g.Stamp;
                    item.File=info.FullName;item.Size=info.Length;item.Written=info.LastWriteTimeUtc.Ticks;
                    return "";
                }
                if(g.Key!=item.Key||g.Stamp!=item.Stamp)return "识别结果已变化，请重新选择。";
                localFiles.Register(g);
            }
            localFiles.Apply();
            try{RefreshTaskGame(item.Generation);}
            catch(Exception e){Trace("refresh task game "+e.GetBaseException().Message);return "已添加 ROM。当前页面未能刷新，请重新打开工具。";}
            return "";
        }catch(LocalCatalog.ManualRequiredException e){
            if(!item.Manual&&!commit)item.Required=e.Generation;
            return e.Message;
        }
        catch(InvalidDataException e){return e.Message;}
        catch(UnauthorizedAccessException){return "文件或本机游戏列表无法访问，请检查文件权限。";}
        catch(IOException){return "文件正在使用、已变化或无法保存路径，请检查后重试。";}
        catch(ArgumentException){return "路径无效，请重新选择游戏文件。";}
        catch(NotSupportedException){return "请选择可在本机直接读取的游戏文件。";}
    }

    void RefreshTaskGame(int n){
        if(n==3||n==7)return;
        var page=Page(n);
        if(page!=null&&!page.Body.IsDisposed&&!page.Live&&!page.Busy&&page.Call("setup")!="1"){
            var f=page.Body;
            var t=f.GetType();
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
            if(n==6)t.GetField("rom",flags).SetValue(f,null);
            else{
                if(n==4)t.GetMethod("LocateGame",flags).Invoke(f,null);
                else{
                    var library=(Dictionary<string,string>)t.GetField("library",flags).GetValue(f);
                    foreach(var g in localFiles.Selected.Values.Where(g=>g.Gen==5))library[g.Key]=g.File;
                    t.GetField("rom",flags).SetValue(f,t.GetMethod("ResolveGame",flags).Invoke(f,null));
                }
                t.GetMethod("RefreshWorkspace",flags).Invoke(f,null);
            }
        }
#if HAS_STANDBY
        DisposeUnvisited();
#if SESSION_SETUP
        PrepareControllers();
#endif
#endif
    }
}
