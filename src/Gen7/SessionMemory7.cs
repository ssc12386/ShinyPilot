using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

sealed partial class FieldHunt7 {
    [StructLayout(LayoutKind.Sequential)]
    struct MemoryStatus {
        public uint Length, Load;
        public ulong TotalPhysical, AvailablePhysical, TotalCommit, AvailableCommit;
        public ulong TotalVirtual, AvailableVirtual, AvailableExtended;
    }
    [DllImport("kernel32.dll")]
    static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

    byte[] current;
    int loads;
    int readCount;
    int residentRestores;

    // 0=High, 1=Standard, 2=Low (from UnifiedSettings)
    readonly int mode7 = UnifiedSettings.Current.PerfTier;

    internal int Budget7(int requested) {
        return Math.Min(requested, 50);
    }

    int RestoreCap() {
        switch (mode7) {
            case UnifiedSettings.TierLow: return 64;
            case UnifiedSettings.TierStandard: return 128;
            default: return int.MaxValue;
        }
    }

    byte[] Snapshot() {
        int gcInterval = mode7 >= UnifiedSettings.TierLow ? 2 : mode7 == UnifiedSettings.TierStandard ? 4 : 6;
        long gcThreshold = mode7 >= UnifiedSettings.TierLow ? 180L * 1024 * 1024 : 300L * 1024 * 1024;
        if ((++readCount % gcInterval == 0 && GC.GetTotalMemory(false) >= gcThreshold) || UnderPressure())
            GC.Collect(2, GCCollectionMode.Forced, true);
        if (UnderPressure()) WaitForMemory();
        var bytes = Core.Snapshot();
        current = bytes;
        return bytes;
    }

    static bool UnderPressure() { return Low(false); }
    static bool Low(bool reserve) {
        var memory = new MemoryStatus { Length = (uint)Marshal.SizeOf(typeof(MemoryStatus)) };
        if (!GlobalMemoryStatusEx(ref memory)) return false;
        if (reserve) return memory.AvailableCommit < 2200UL * 1024 * 1024 || memory.AvailablePhysical < 1500UL * 1024 * 1024;
        return memory.AvailableCommit < 1100UL * 1024 * 1024 || memory.AvailablePhysical < 640UL * 1024 * 1024;
    }

    // Bounded low-memory wait: never blocks indefinitely! If memory remains critically
    // low beyond 12 seconds, safely pause and hand control back to the user with state intact.
    void WaitForMemory(bool reserve = false) {
        Release();
        Check();
        GC.Collect(2, GCCollectionMode.Forced, true);
        GC.WaitForPendingFinalizers();
        if (!Low(reserve)) { Check(); return; }
        say("系统可用内存偏低，正在尝试释放内存并保留当前进度…");
        int clear = 0;
        var watch = Stopwatch.StartNew();
        while (clear < 3) {
            Check();
            if (watch.ElapsedMilliseconds >= 12000) {
                throw new InvalidOperationException("系统可用内存持续不足，已安全暂停自动任务并保留当前游戏现场。请先保存游戏进度或关闭其他占用内存的程序。");
            }
            System.Threading.Thread.Sleep(250);
            if (watch.ElapsedMilliseconds % 3000 < 260) GC.Collect(2, GCCollectionMode.Forced, false);
            clear = Low(reserve) ? 0 : clear + 1;
        }
        Check();
        say("可用内存已恢复，继续当前任务。");
    }

    internal void FinishTrials() {
        // Under unified native Azahar Qt (single process + zero-copy save.patch),
        // there is no secondary hidden libretro child process to tear down.
        current = null;
        if (mode7 >= UnifiedSettings.TierLow && GC.GetTotalMemory(false) >= 220L * 1024 * 1024)
            GC.Collect(2, GCCollectionMode.Forced, false);
    }

    void Restore(byte[] bytes) {
        Check();
        if (ReferenceEquals(current, bytes)) return;
        if (UnderPressure()) WaitForMemory();
        else if (++loads % (mode7 >= UnifiedSettings.TierLow ? 2 : 5) == 0 ||
                 GC.GetTotalMemory(false) > (mode7 >= UnifiedSettings.TierLow ? 256L : 512L) * 1024 * 1024) {
            GC.Collect(2, GCCollectionMode.Forced, true);
            GC.WaitForPendingFinalizers();
            if (UnderPressure()) WaitForMemory();
        }
        Check();
        int cap = RestoreCap();
        if (residentRestores >= cap) {
            string modeLabel = mode7 == UnifiedSettings.TierLow ? "低占用" : "标准";
            throw new InvalidOperationException(modeLabel + "模式本次已恢复 " + cap + " 次，已安全暂停以控制内存占用。请核对画面，继续长任务可切换更高性能档位。");
        }
        // Check native Azahar process memory in Low mode.
        if (mode7 >= UnifiedSettings.TierLow && Core.PilotWindow != null && Core.PilotWindow.Pid > 0) {
            try {
                using (var ep = Process.GetProcessById(Core.PilotWindow.Pid)) {
                    long limitMiB = 2048L;
                    if ((ep.PrivateMemorySize64 >> 20) >= limitMiB)
                        throw new InvalidOperationException("模拟器进程内存已达到当前性能模式上限（" + (ep.PrivateMemorySize64 >> 20) + " MiB），已安全暂停并保护进度。请先在游戏内保存后重启游戏。");
                }
            } catch (ArgumentException) { } catch (InvalidOperationException ex) { if (ex.Message.Contains("安全暂停")) throw; }
        }
        residentRestores++;
        Core.SessionLoads++;
        Core.Restore(bytes);
        current = bytes;
    }
}

#if GEN7_LIVE
// Retained only so ResidentHost's legacy --sp-trials7 entry point stays link-compatible.
sealed class TrialSession7 {
    internal static int Run(string[] args) { return 0; }
}
#endif
