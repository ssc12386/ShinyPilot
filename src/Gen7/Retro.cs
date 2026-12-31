using System;
using System.Diagnostics;
using System.IO;

// Unified native Azahar Qt frontend adapter for Gen 7.
class Retro {
    internal readonly GameAudio3DS Audio = new GameAudio3DS();
    internal string RuntimeFolder;
    public string Error = "";
    public int Resolution = 1;
    public int NewLanguage;
    internal ConsolePlace Place;
    public int Keys;
    public short X, Y, StickX = 0, StickY = 0;
    public void Pointer(int x, int y, bool down) { X = (short)((x - 200) * 163); Y = (short)((y - 240) * 136); Touch = down; }
    public bool Touch, Capture, Updated;
    public VideoFrame Frame;
    public long Ticks;
    internal Action ContextReady;
    internal NativeLink3DS PilotWindow;
    internal int NativeVersion = -1;

#if GEN7_LIVE
    internal Action<int, bool> TrialStep;
    internal int SessionLoads;
    internal byte[] PendingTrial;
    internal void CompleteTrial() {
        if (PendingTrial == null) return;
        try { Restore(PendingTrial); PendingTrial = null; }
        catch (Exception ex) { throw new IOException("试遇进度仍保留，已锁定输入。请在当前窗口按 F8 重试恢复。", ex); }
    }
#endif

    public void Open(string file, string dir) {
        if (NativeVersion < 0 || NativeVersion >= DB.TitlesId.Length)
            throw new InvalidOperationException("未指定有效的第七世代游戏版本。");
        Directory.CreateDirectory(dir);
        string exe = NativeLink3DS.FindAzaharExe(dir);
        ulong titleId = 0x0004000000000000UL | (uint)DB.TitlesId[NativeVersion];
        int requestedApi = GraphicsProbe.ReadConfiguredApi(7);
        int perfMode = GraphicsProbe.ReadPerfMode();
        int regionVal = Place != null ? Place.ConsoleId : (NewLanguage != 0 ? ConsolePlace.Default(NewLanguage).ConsoleId : -1);
        PilotWindow = NativeLink3DS.Open(exe, file, dir, titleId, 7, requestedApi, perfMode, regionVal, Resolution >= 2);
        PilotWindow.AccountFrames = n => { Ticks += n; Updated = false; };
    }

    public void Step(int keys, bool capture) {
        Updated = false;
        Capture = capture;
        Keys = keys;
#if GEN7_LIVE
        if (PendingTrial != null) return;
        if (TrialStep != null) { TrialStep(keys, capture); Ticks++; return; }
#endif
        if (PilotWindow == null) throw new InvalidOperationException("原生模拟器会话未打开。");
        PilotWindow.Step(this, keys, capture);
        if (!PilotWindow.NativePaused) Ticks++;
    }

    long nextPreview;
    public void StepLive(int keys, bool checkpoint, Action present) {
        if (checkpoint) {
            Step(keys, true);
            if (Updated && present != null) present();
            return;
        }
        // Native Azahar renders directly — zero GPU readback during manual play.
        Step(keys, false);
        long now = Stopwatch.GetTimestamp();
        if (now >= nextPreview) nextPreview = now + Stopwatch.Frequency / 60;
    }

    public byte[] Snapshot() {
#if GEN7_LIVE
        CompleteTrial();
#endif
        if (PilotWindow == null) throw new InvalidOperationException("原生模拟器会话未打开。");
        return PilotWindow.Snapshot();
    }

    public void Restore(byte[] data) {
        if (PilotWindow == null) throw new InvalidOperationException("原生模拟器会话未打开。");
        PilotWindow.Restore(data);
    }

    public void Close() {
        Audio.Close();
        if (PilotWindow != null) {
            PilotWindow.Dispose();
            PilotWindow = null;
        }
        Frame = null;
    }
}

sealed class GameAudio3DS {
    internal volatile bool Active;
    internal int Rate;
    internal void Configure(double hz) { Rate = (int)Math.Round(hz); }
    internal void Enable(bool on) { Active = on; }
    internal void Flush() { }
    internal void Close() { Active = false; }
}
