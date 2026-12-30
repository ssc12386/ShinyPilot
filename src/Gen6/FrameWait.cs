using System;
using System.Diagnostics;
using System.Threading;
using System.Runtime.InteropServices;

// Pace manual play and the short RTC settling interval. Inputs use exact core steps.
// A relative, per-thread wait avoids changing the system clock or timer resolution.
sealed class FrameWait:IDisposable {
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern IntPtr CreateWaitableTimerExW(IntPtr attributes,string name,uint flags,uint access);
 [DllImport("kernel32.dll")]static extern bool SetWaitableTimer(IntPtr timer,ref long time,int period,IntPtr cb,IntPtr data,bool resume);
 [DllImport("kernel32.dll")]static extern uint WaitForSingleObject(IntPtr handle,uint ms);
 [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr handle);
 IntPtr handle=CreateWaitableTimerExW(IntPtr.Zero,null,2,0x100002);
 public void Sleep(long ticks){
   if(ticks<=0)return;
   if(handle!=IntPtr.Zero){
     long due=-Math.Max(1,ticks*10000000/Stopwatch.Frequency);
     if(SetWaitableTimer(handle,ref due,0,IntPtr.Zero,IntPtr.Zero,false)&&WaitForSingleObject(handle,40)==0)return;
   }
   Thread.Sleep(1);
 }
 public void Dispose(){if(handle!=IntPtr.Zero)CloseHandle(handle);handle=IntPtr.Zero;}
}
