using System;
using System.Threading;

// Search windows can coexist. Only the thread that owns the console may
// enter the native core. An abandoned lease is recovered after a crash.
sealed class ConsoleGuard7 : IDisposable {
    Mutex gate;
    ConsoleGuard7(){}
    public static ConsoleGuard7 Enter(){
        var m=new Mutex(false,@"Local\ShinyPilot7.LiveConsole");
        bool taken=false;
        try{
            try{taken=m.WaitOne(0);}
            catch(AbandonedMutexException){taken=true;}
            if(!taken)throw new InvalidOperationException("已有一个七代游戏正在运行。请回到已打开的双屏窗口，其他窗口仍可以离线搜索。");
            return new ConsoleGuard7{gate=m};
        }finally{if(!taken)m.Dispose();}
    }
    public void Dispose(){
        if(gate==null)return;
        gate.ReleaseMutex();gate.Dispose();gate=null;
    }
}
