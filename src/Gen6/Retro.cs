using System;
using System.Diagnostics;
using System.IO;

// Unified native Azahar Qt frontend adapter for Gen 6.
// All calls including snapshots run serialized on one emulation STA thread.
class Retro {
    internal readonly GameAudio3DS Audio = new GameAudio3DS();
    internal string RuntimeFolder;
    public string Error = "";
#if !STANDALONE
    internal int BenchPercent = 100;
    internal bool BenchChange;
    internal bool TraceSteps;
    internal bool BatchFrames { get; set; }
    internal readonly Stopwatch timeline = Stopwatch.StartNew();
#endif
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

    public void Open(string file, string dir) {
        if (NativeVersion < 0 || NativeVersion >= DB.TitlesId.Length)
            throw new InvalidOperationException("未指定有效的第六世代游戏版本。");
        Directory.CreateDirectory(dir);
        string exe = NativeLink3DS.FindAzaharExe(dir);
        ulong titleId = 0x0004000000000000UL | (uint)DB.TitlesId[NativeVersion];
        int requestedApi = GraphicsProbe.ReadConfiguredApi(6);
        int perfMode = GraphicsProbe.ReadPerfMode();
        int regionVal = Place != null ? Place.ConsoleId : (NewLanguage != 0 ? ConsolePlace.Default(NewLanguage).ConsoleId : -1);
        PilotWindow = NativeLink3DS.Open(exe, file, dir, titleId, 6, requestedApi, perfMode, regionVal, Resolution >= 2);
        PilotWindow.AccountFrames = n => { Ticks += n; Updated = false; };
        // Capture initial frame so downstream checks have a valid frame handle once game renders.
        Step(0, true);
    }

    public void Step(int keys, bool capture) {
        Updated = false;
        Capture = capture;
        Keys = keys;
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
        // Native Azahar Qt window renders directly at full speed — never waste GPU readbacks when idle.
        Step(keys, false);
        long now = Stopwatch.GetTimestamp();
        if (now >= nextPreview) nextPreview = now + Stopwatch.Frequency / 60;
    }

    public byte[] Snapshot() {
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

// Native Azahar Qt owns audio output directly. Retain stub for source compatibility.
sealed class GameAudio3DS {
    internal volatile bool Active;
    internal int Rate;
    internal void Configure(double hz) { Rate = (int)Math.Round(hz); }
    internal void Enable(bool on) { Active = on; }
    internal void Flush() { }
    internal void Close() { Active = false; }
}
