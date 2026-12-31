using System;
using System.Windows.Forms;
using System.Linq;
using System.IO;
using System.Drawing;
using System.Diagnostics;
using System.Threading;
using System.Collections.Concurrent;

// All native Azahar calls including save states are serialized on a single STA thread.
sealed class Engine {
    public Retro Core;
    public string Root, Rom;
    public int Version, Language;
    public volatile bool Open, Exit, Pause, Fast, Touch, WatchBattle, AutoEnteredMap;
    public Action<Mon7> Detected;
    Mon7 previous, previousAlly;
    long nextWatch;

    public void BeginWatch() {
        var raw = MainRng.Unpack(Core.Snapshot());
        var r = MainRng.FromImage(raw);
        if (Field7.Party(raw, r, Version) == null) throw new Exception("请进入游戏后再开启开战暂停。");
        previous = Field7.BattleRecord(raw, r, Version);
        previousAlly = previous == null ? null : Field7.AllyRecord(raw, r, Version);
        nextWatch = Core.Ticks + 180;
        WatchBattle = true;
    }

    void CheckBattle() {
        if (!WatchBattle || Core.Ticks < nextWatch) return;
        nextWatch = Core.Ticks + 180;
        try {
            var raw = MainRng.Unpack(Core.Snapshot());
            var r = MainRng.FromImage(raw);
            var m = Field7.BattleRecord(raw, r, Version);
            if (m == null) return;
            var ally = Field7.AllyRecord(raw, r, Version);
            bool fresh = previous == null || m.EC != previous.EC || m.PID != previous.PID;
            bool joined = ally != null && (previousAlly == null || previousAlly.EC != ally.EC || previousAlly.PID != ally.PID);
            if (!fresh && !joined) return;
            previous = m; previousAlly = ally;
            if (joined && (!fresh || !m.Shiny)) m = ally;
            WatchBattle = false; Pause = true; Release(); Detected(m);
        } catch (Exception ex) {
            WatchBattle = false; Pause = true; Release();
            Progress("战斗检测已中止，游戏已暂停。" + ex.Message);
            Detected(null);
        }
    }

    public volatile int Keys, Px, Py;
    public volatile short Ax, Ay;
    public Action<VideoFrame> Paint;
    public Action<string> Stopped;
    public Action Ready;
    public Action<string> Progress;
    public Thread Worker;
    public Save7 Save;
    internal ConsolePlace Place;
    public readonly ConcurrentQueue<Action> Queue = new ConcurrentQueue<Action>();
#if GEN7_LIVE
    public Func<string> PrepareSession;
    internal string RuntimeFolder;
#endif

    public void Start() {
#if !GEN7_LIVE
        Root = DB.StartFolder(Version, Save, Language);
#endif
        Worker = new Thread(Loop) { IsBackground = true };
        Worker.SetApartmentState(ApartmentState.STA);
        Worker.Start();
    }

    public void Release() { Keys = 0; Touch = Fast = false; Ax = Ay = 0; }
    public string MainFile { get { return DB.SavePath(Root, Version); } }

    public Save7 ReadDisk() {
        if (!File.Exists(MainFile)) throw new Exception("还没有正式进度，请先在游戏内保存。");
        var data = Save7.Read(MainFile);
        if (data.Version != Version || Save != null && (data.Id != Save.Id || data.OT != Save.OT))
            throw new Exception("训练家或版本出现变化，已停止导出。");
        return data;
    }

    public static bool Lit(VideoFrame f) {
        if (f == null) return false;
        int bright = 0;
        for (int i = 0; i < f.Bytes.Length - 4; i += 404)
            if ((f.Bytes[i] | f.Bytes[i + 1] | f.Bytes[i + 2]) > 36 && ++bright >= 24) return true;
        return false;
    }

    void Loop() {
        string reason = null;
        ConsoleGuard7 console = null;
        try {
            console = ConsoleGuard7.Enter();
#if GEN7_LIVE
            if (Exit) return;
            Root = PrepareSession();
            if (Exit) return;
#endif
            int perfTier = UnifiedSettings.Current.PerfTier;
            Core = new Retro {
                Resolution = perfTier == UnifiedSettings.TierHigh ? 0 : 1,
                NewLanguage = Save == null ? Language : 0,
                Place = Save == null ? (Place ?? ConsolePlace.Default(Language)) : null,
                NativeVersion = Version
            };
#if GEN7_LIVE
            Core.RuntimeFolder = RuntimeFolder;
#endif
            Core.Open(Rom, Root);
            // Step until the first non-black rendered frame arrives (polling every 30 frames to minimize readbacks).
            for (int i = 1; i <= 18000 && !Exit; i++) {
                if (Core.PilotWindow != null && Core.PilotWindow.Ended) { Exit = true; break; }
                Core.Step(0, i % 30 == 0);
                if (Core.Updated && Lit(Core.Frame)) break;
                if (i % 1500 == 0) Progress("正在加载 " + DB.Titles[Version] + " 的首个画面…  " + i + " 帧");
            }
            if (Exit) return;
            if (Core.Frame == null) throw new Exception("未收到双屏画面，请检查显卡驱动、渲染接口设置和游戏文件。");
            // When loading an imported save for US/UM, automatically advance past title/White7 & Continue into overworld.
            if (Save != null && (Version == 2 || Version == 3)) {
                AutoEnteredMap = Boot7.AutoEnterMap(this, () => Exit, Progress);
            }
            if (Paint != null) Paint(Core.Frame);
            Open = true;
            Ready();

            var clock = Stopwatch.StartNew();
            long next = 0;
            while (!Exit) {
                if (Core.PilotWindow != null && Core.PilotWindow.Ended) {
                    reason = "原版 Azahar 窗口已关闭。";
                    Exit = true;
                    break;
                }
                Action a;
                if (Queue.TryDequeue(out a)) {
                    a();
                    next = clock.ElapsedTicks;
                    continue;
                }
                if (Pause) {
                    Thread.Sleep(5);
                    next = clock.ElapsedTicks;
                    continue;
                }
                if (!Fast && clock.ElapsedTicks < next) {
                    Thread.Sleep(1);
                    continue;
                }
                next = Fast ? clock.ElapsedTicks : Math.Max(next + Stopwatch.Frequency / 60, clock.ElapsedTicks - Stopwatch.Frequency / 30);
                // Native Azahar owns rendering, audio, and manual input directly.
                // Never capture 768 KB frames during manual play!
                Core.Step(0, false);
                CheckBattle();
            }
        } catch (Exception e) {
            reason = e.Message;
        } finally {
            Open = false;
            try { if (Core != null) Core.Close(); } catch (Exception e) { if (reason == null) reason = e.Message; }
            if (console != null) console.Dispose();
            Stopped(reason);
        }
    }

    public void Clear() { Release(); Core.StickX = Core.StickY = 0; Core.Pointer(200, 240, false); }
    public void Tick(int key, bool show) { Core.Step(key, show); if (show && Core.Updated && Paint != null) Paint(Core.Frame); }
}

// Legacy PlayWindow stub retained only if any compiled reference checks the type.
// Gen 7 uses the real native Azahar Qt window exclusively.
sealed class PlayWindow : Form {
    public PlayWindow(Engine e) { }
    public void Place(Form owner) { }
    public void Release() { }
}
