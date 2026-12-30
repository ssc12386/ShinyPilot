using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal sealed partial class ResidentHost {
    static string ModePath {get{return Path.Combine(Path.GetDirectoryName(lastFile),"performance-v1.txt");}}
    static int LoadMode(){
        try{int x;if(int.TryParse(File.ReadAllText(ModePath),out x)&&x>=0&&x<=2)return x;}
        catch(IOException){}catch(UnauthorizedAccessException){}
        return 1;
    }
    // Called on the UI thread after the host has initialized its data paths.
    int perfMode=-1;
    int ModeValue {get{return perfMode<0?(perfMode=LoadMode()):perfMode;}}
    bool LowResource {get{return ModeValue==2;}}
    readonly string[] profileNames={"高性能   ·   原刷新频率   ·   每批最多恢复 6 次","均衡   ·   30 帧/秒   ·   每批最多恢复 4 次","低占用   ·   15 帧/秒   ·   单模拟器，最多试遇 4 次"};
    readonly PaintBudget budget=new PaintBudget();
    readonly Timer health=new Timer{Interval=10000};
    ContextMenuStrip performancePopup;
    void StartPerformance(){
        AppDomain.CurrentDomain.SetData("ShinyPilot.Trials7.Mode",ModeValue);
        budget.SetMode(ModeValue);
        Application.AddMessageFilter(budget);
        health.Tick+=(s,e)=>NoteMemory();
        health.Start();
        NoteMemory();
    }
    void EndPerformance(){
        if(performancePopup!=null)performancePopup.Dispose();
        health.Dispose();
        Application.RemoveMessageFilter(budget);
        budget.Dispose();
    }
    void ApplyProfile(int value){
        if(value==ModeValue)return;
        string path=ModePath,temp=path+"."+Guid.NewGuid().ToString("N");
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(temp,value.ToString());
            if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
        }catch(Exception ex){
            MessageBox.Show(this,"未能保存设置，维持原模式。\n"+ex.Message,"性能模式");return;
        }finally{try{if(File.Exists(temp))File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}}
        bool resume=LowResource&&value!=2;
        perfMode=value;AppDomain.CurrentDomain.SetData("ShinyPilot.Trials7.Mode",value);budget.SetMode(value);NoteMemory();
        if(resume&&CanPrime&&!preparing)PrepareControllers();
    }
    void ShowPerformance(Control anchor,Action task){
        if(performancePopup!=null)return;
        var pop=performancePopup=new ContextMenuStrip{ShowCheckMargin=true,ShowImageMargin=false};
        pop.Closed+=(s,e)=>{performancePopup=null;if(!IsDisposed&&IsHandleCreated)BeginInvoke(new Action(pop.Dispose));else pop.Dispose();};
        pop.Items.Add("当前任务设置…",null,(s,e)=>BeginInvoke(task));
        pop.Items.Add(new ToolStripSeparator());
        pop.Items.Add("性能模式   ·   画面刷新与七代试遇").Enabled=false;
        for(int i=0;i<3;i++){
            int n=i;
            var option=new ToolStripMenuItem(profileNames[i]){Checked=ModeValue==n};
            option.Click+=(s,e)=>ApplyProfile(n);
            pop.Items.Add(option);
        }
        pop.Items.Add(new ToolStripSeparator());
        pop.Items.Add("七代从下次试遇生效。低占用每次最多恢复 6 次。").Enabled=false;
        string reading=MemoryLine();
        pop.Items.Add(reading).Enabled=false;
        pop.Items.Add("查看内存用量…",null,(s,e)=>BeginInvoke(new Action(ShowUsage)));
        pop.Show(anchor,Math.Max(0,anchor.Width-pop.GetPreferredSize(System.Drawing.Size.Empty).Width),anchor.Height);
    }
    [StructLayout(LayoutKind.Sequential)] struct MemoryInfo {
        internal uint size,load;
        internal ulong physical,available,limit,remaining,virtualTotal,virtualFree,extra;
    }
    [DllImport("kernel32.dll")]static extern bool GlobalMemoryStatusEx(ref MemoryInfo info);
    static string MemoryLine(){
        var m=new MemoryInfo();m.size=(uint)Marshal.SizeOf(m);
        return GlobalMemoryStatusEx(ref m)?String.Format("可用内存 {0:N0} MiB   ·   可提交 {1:N0} MiB",m.available>>20,m.remaining>>20):"暂无系统内存数据";
    }
    readonly Queue<string> readings=new Queue<string>();
    void NoteMemory(){
        using(var p=Process.GetCurrentProcess()){
            if(readings.Count>=180)readings.Dequeue();
            readings.Enqueue(DateTime.Now.ToString("HH:mm:ss")+"   "+MemoryLine()+"   ·   主窗私有 "+(p.PrivateMemorySize64>>20)+" MiB   ·   工作集 "+(p.WorkingSet64>>20)+" MiB");
        }
    }
    void ShowUsage(){
        NoteMemory();
        using(var pane=new Form{Text="性能与内存",StartPosition=FormStartPosition.CenterParent,MinimizeBox=false,ClientSize=new System.Drawing.Size(740,390),Font=Font}){
            var desc=new Label{Dock=DockStyle.Top,Height=100,Padding=new Padding(12),Text=profileNames[ModeValue]+"\n四至七代调整画面刷新上限。七代从下次试遇生效。低占用按需加载，单次最多试遇 4 次、恢复 6 次。均衡和高性能按设置试遇，分批释放后台内存。\n以下为最近 30 分钟的采样。主窗用量不含独立模拟器，可提交量表示系统还能分配的内存。"};
            var rows=readings.ToArray();Array.Reverse(rows);
            pane.Controls.Add(new TextBox{Multiline=true,ReadOnly=true,Dock=DockStyle.Fill,ScrollBars=ScrollBars.Both,WordWrap=false,Lines=rows});
            pane.Controls.Add(desc);pane.ShowDialog(this);
        }
    }
    // Coalesce only invalidations of the game surface. Always deliver the last
    // frame, including when the emulator is paused immediately after a change.
    sealed class PaintBudget:IMessageFilter, IDisposable{
        [DllImport("user32.dll")]static extern bool ValidateRect(IntPtr window,IntPtr rect);
        readonly Timer tail=new Timer();
        readonly WeakReference surface=new WeakReference(null);
        Control last {get{return surface.Target as Control;} set{surface.Target=value;}}
        long next;
        int period;
        internal PaintBudget(){tail.Tick+=(s,e)=>Flush();}
        internal void SetMode(int mode){Flush();last=null;period=mode==2?67:mode==1?34:0;next=0;}
        void Flush(){
            tail.Stop();
            var c=last;
            if(c!=null&&c.IsHandleCreated&&!c.IsDisposed)c.Invalidate();
        }
        public bool PreFilterMessage(ref Message m){
            if(period==0||m.Msg!=0x000f)return false;
            var c=Control.FromHandle(m.HWnd);
            if(c==null||c.IsDisposed)return false;
            if(last!=c){
                string name=c.GetType().Name;
                if(name!="DSView"&&name!="GameScreen")return false;
                var form=c.FindForm();
                if(form==null||form.Name!="GameWindow")return false;
                if(tail.Enabled)Flush();
                last=c;next=0;
            }
            long now=clock.ElapsedMilliseconds;
            if(now>=next){tail.Stop();next=now+period;return false;}
            if(!ValidateRect(m.HWnd,IntPtr.Zero))return false;
            if(!tail.Enabled){tail.Interval=(int)(next-now);tail.Start();}
            return true;
        }
        public void Dispose(){tail.Dispose();last=null;}
    }
}

