using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

// Unified cross-generation settings persisted across restarts (filters intentionally excluded).
internal sealed class UnifiedSettings {
    // 3 performance tiers per spec: 0=High, 1=Standard (default), 2=Low
    internal const int TierHigh = 0;
    internal const int TierStandard = 1;
    internal const int TierLow = 2;

    // Auto-hunt speed multipliers: 1, 2, 4, 8 (default), 0=Unlimited
    internal static readonly int[] SpeedChoices = { 1, 2, 4, 8, 0 };

    internal int PerfTier = TierStandard;
    internal int ApiGen6 = GraphicsProbe.ApiAuto;
    internal int ApiGen7 = GraphicsProbe.ApiAuto;
    internal int AutoSpeed = 8; // default 8x
    internal int ManualSpeed = 1; // manual play speed (1,2,4,8,0)
    internal bool SoundEnabled = true;
    internal int Volume = 80; // 0..100
    internal bool RememberWindowBounds = true;

    // Tool hotkeys (F6..F11 defaults, user editable)
    internal string KeyPause = "F6";
    internal string KeyStep = "F7";
    internal string KeyRead = "F8";
    internal string KeyRun = "F9";
    internal string KeyStop = "F10";
    internal string KeyFullscreen = "F11";

    // Gen 4/5 date setting: 0=Follow system clock, 1=Manual date/time
    internal int DateMode45 = 0;
    internal string ManualDate45 = "";

    // Saved emulator window bounds keyed by "Gen3", "Gen45", "Gen6", "Gen7"
    internal readonly Dictionary<string, Rectangle> WindowBounds = new Dictionary<string, Rectangle>(StringComparer.OrdinalIgnoreCase);

    // Unified game key map labels (shared across settings UI)
    internal readonly Dictionary<string, string> GameKeys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
        { "Up", "Up" }, { "Down", "Down" }, { "Left", "Left" }, { "Right", "Right" },
        { "A", "X" }, { "B", "Z" }, { "X", "S" }, { "Y", "A" },
        { "L", "Q" }, { "R", "W" }, { "Start", "Enter" }, { "Select", "RShift" }
    };

    static readonly object sync = new object();
    static UnifiedSettings cached;

    internal static string SuiteRoot() {
        string qa = Environment.GetEnvironmentVariable("SHINYPILOT_QA_ROOT");
        string baseDir = !string.IsNullOrEmpty(qa)
            ? qa
            : Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(baseDir, "ShinyPilotCombined", "Suite");
    }

    internal static string ConfigPath() {
        return Path.Combine(SuiteRoot(), "unified-settings-v1.ini");
    }

    internal static string PerfTierLabel(int tier) {
        switch (tier) {
            case TierLow: return "低占用";
            case TierHigh: return "高性能";
            default: return "标准";
        }
    }

    internal static string SpeedLabel(int mult) {
        return mult <= 0 ? "不限速" : mult + "倍";
    }

    // Map auto speed multiplier (1,2,4,8,0) to Azahar turbo_limit percentage (0 = unthrottled)
    internal static int AzaharTurboPercent(int mult) {
        switch (mult) {
            case 1: return 100;
            case 2: return 200;
            case 4: return 400;
            case 8: return 800;
            default: return 0; // unlimited
        }
    }

    internal static UnifiedSettings Current {
        get {
            lock (sync) {
                if (cached == null) cached = LoadInternal();
                return cached;
            }
        }
    }

    internal static void Reload() {
        lock (sync) {
            cached = LoadInternal();
            cached.PublishToAppDomain();
        }
    }

    static UnifiedSettings LoadInternal() {
        var s = new UnifiedSettings();
        string path = ConfigPath();
        if (!File.Exists(path)) return s;
        try {
            foreach (var raw in File.ReadAllLines(path, Encoding.UTF8)) {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string k = line.Substring(0, eq).Trim();
                string v = line.Substring(eq + 1).Trim();
                int n;
                bool b;
                if (k == "PerfTier" && int.TryParse(v, out n) && n >= 0 && n <= 2) s.PerfTier = n;
                else if (k == "ApiGen6" && int.TryParse(v, out n) && n >= 0 && n <= 2) s.ApiGen6 = n;
                else if (k == "ApiGen7" && int.TryParse(v, out n) && n >= 0 && n <= 2) s.ApiGen7 = n;
                else if (k == "AutoSpeed" && int.TryParse(v, out n) && Array.IndexOf(SpeedChoices, n) >= 0) s.AutoSpeed = n;
                else if (k == "ManualSpeed" && int.TryParse(v, out n) && Array.IndexOf(SpeedChoices, n) >= 0) s.ManualSpeed = n;
                else if (k == "SoundEnabled" && bool.TryParse(v, out b)) s.SoundEnabled = b;
                else if (k == "Volume" && int.TryParse(v, out n)) s.Volume = Math.Max(0, Math.Min(100, n));
                else if (k == "RememberWindowBounds" && bool.TryParse(v, out b)) s.RememberWindowBounds = b;
                else if (k == "KeyPause" && v.Length > 0) s.KeyPause = v;
                else if (k == "KeyStep" && v.Length > 0) s.KeyStep = v;
                else if (k == "KeyRead" && v.Length > 0) s.KeyRead = v;
                else if (k == "KeyRun" && v.Length > 0) s.KeyRun = v;
                else if (k == "KeyStop" && v.Length > 0) s.KeyStop = v;
                else if (k == "KeyFullscreen" && v.Length > 0) s.KeyFullscreen = v;
                else if (k == "DateMode45" && int.TryParse(v, out n) && (n == 0 || n == 1)) s.DateMode45 = n;
                else if (k == "ManualDate45") s.ManualDate45 = v;
                else if (k.StartsWith("Win.", StringComparison.OrdinalIgnoreCase)) {
                    var parts = v.Split(',');
                    int x, y, w, h;
                    if (parts.Length == 4 && int.TryParse(parts[0], out x) && int.TryParse(parts[1], out y) &&
                        int.TryParse(parts[2], out w) && int.TryParse(parts[3], out h) && w >= 200 && h >= 180)
                        s.WindowBounds[k.Substring(4)] = new Rectangle(x, y, w, h);
                } else if (k.StartsWith("Pad.", StringComparison.OrdinalIgnoreCase) && v.Length > 0) {
                    s.GameKeys[k.Substring(4)] = v;
                }
            }
        } catch { }
        return s;
    }

    internal void Save() {
        lock (sync) {
            cached = this;
            PublishToAppDomain();
            try {
                string path = ConfigPath();
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var sb = new StringBuilder();
                sb.AppendLine("# Shiny Pilot Unified Settings v1");
                sb.AppendLine("PerfTier=" + PerfTier);
                sb.AppendLine("ApiGen6=" + ApiGen6);
                sb.AppendLine("ApiGen7=" + ApiGen7);
                sb.AppendLine("AutoSpeed=" + AutoSpeed);
                sb.AppendLine("ManualSpeed=" + ManualSpeed);
                sb.AppendLine("SoundEnabled=" + SoundEnabled);
                sb.AppendLine("Volume=" + Volume);
                sb.AppendLine("RememberWindowBounds=" + RememberWindowBounds);
                sb.AppendLine("KeyPause=" + KeyPause);
                sb.AppendLine("KeyStep=" + KeyStep);
                sb.AppendLine("KeyRead=" + KeyRead);
                sb.AppendLine("KeyRun=" + KeyRun);
                sb.AppendLine("KeyStop=" + KeyStop);
                sb.AppendLine("KeyFullscreen=" + KeyFullscreen);
                sb.AppendLine("DateMode45=" + DateMode45);
                sb.AppendLine("ManualDate45=" + (ManualDate45 ?? ""));
                foreach (var kv in WindowBounds)
                    sb.AppendLine("Win." + kv.Key + "=" + kv.Value.X + "," + kv.Value.Y + "," + kv.Value.Width + "," + kv.Value.Height);
                foreach (var kv in GameKeys)
                    sb.AppendLine("Pad." + kv.Key + "=" + kv.Value);
                string tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(tmp, path, null);
                else File.Move(tmp, path);
            } catch { }
        }
    }

    internal void PublishToAppDomain() {
        // Map 3-tier PerfTier (0=High,1=Standard,2=Low) to legacy GraphicsProbe constants (0=High,1=Balanced,2=Low)
        AppDomain.CurrentDomain.SetData("ShinyPilot.PerfMode", PerfTier);
        AppDomain.CurrentDomain.SetData("ShinyPilot.Trials7.Mode", PerfTier);
        AppDomain.CurrentDomain.SetData("ShinyPilot.GraphicsApi.6", ApiGen6);
        AppDomain.CurrentDomain.SetData("ShinyPilot.GraphicsApi.7", ApiGen7);
        AppDomain.CurrentDomain.SetData("ShinyPilot.AutoSpeed", AutoSpeed);
        AppDomain.CurrentDomain.SetData("ShinyPilot.SoundEnabled", SoundEnabled);
        AppDomain.CurrentDomain.SetData("ShinyPilot.Volume", Volume);
        AppDomain.CurrentDomain.SetData("ShinyPilot.DateMode45", DateMode45);
        AppDomain.CurrentDomain.SetData("ShinyPilot.ManualDate45", ManualDate45 ?? "");
        AppDomain.CurrentDomain.SetData("ShinyPilot.Key.Pause", KeyPause);
        AppDomain.CurrentDomain.SetData("ShinyPilot.Key.Step", KeyStep);
        AppDomain.CurrentDomain.SetData("ShinyPilot.Key.Read", KeyRead);
        AppDomain.CurrentDomain.SetData("ShinyPilot.Key.Run", KeyRun);
        AppDomain.CurrentDomain.SetData("ShinyPilot.Key.Stop", KeyStop);
        AppDomain.CurrentDomain.SetData("ShinyPilot.Key.Fullscreen", KeyFullscreen);
    }

    internal static Rectangle? LoadWindowRect(string key) {
        var s = Current;
        if (!s.RememberWindowBounds) return null;
        Rectangle r;
        if (!s.WindowBounds.TryGetValue(key, out r)) return null;
        return ClampVisible(r);
    }

    internal static void SaveWindowRect(string key, Rectangle r) {
        if (r.Width < 200 || r.Height < 180) return;
        var s = Current;
        if (!s.RememberWindowBounds) return;
        Rectangle existing;
        if (s.WindowBounds.TryGetValue(key, out existing) && existing == r) return;
        s.WindowBounds[key] = r;
        s.Save();
    }

    // Ensure saved coordinates remain visible even after monitor topology changes.
    internal static Rectangle ClampVisible(Rectangle r) {
        var best = Screen.PrimaryScreen.WorkingArea;
        foreach (var scr in Screen.AllScreens) {
            if (scr.WorkingArea.IntersectsWith(r)) { best = scr.WorkingArea; break; }
        }
        int w = Math.Min(r.Width, best.Width);
        int h = Math.Min(r.Height, best.Height);
        int x = Math.Max(best.Left, Math.Min(r.X, best.Right - w));
        int y = Math.Max(best.Top, Math.Min(r.Y, best.Bottom - h));
        return new Rectangle(x, y, w, h);
    }

    internal static Keys ParseHotkey(string text, Keys fallback) {
        if (string.IsNullOrWhiteSpace(text)) return fallback;
        try {
            var conv = new KeysConverter();
            object k = conv.ConvertFromInvariantString(text.Trim());
            if (k is Keys && (Keys)k != Keys.None) return (Keys)k;
        } catch { }
        return fallback;
    }

    internal static bool MatchesKey(Keys pressed, string configured, Keys fallback) {
        return pressed == ParseHotkey(configured, fallback);
    }

    // Friendly deduplicated error dialog helper (never dumps internal stack traces).
    static string lastErrorKey;
    static long lastErrorTick;
    internal static void ShowFriendlyError(IWin32Window owner, string title, string message, bool statePreserved = true) {
        string clean = SanitizeMessage(message);
        string key = (title ?? "") + "|" + clean;
        long now = Environment.TickCount;
        lock (sync) {
            if (key == lastErrorKey && Math.Abs(now - lastErrorTick) < 3500) return;
            lastErrorKey = key;
            lastErrorTick = now;
        }
        string body = clean;
        if (statePreserved && !body.Contains("保留"))
            body += "\r\n\r\n当前游戏现场已安全保留，不会丢弃未保存进度。";
        try {
            if (owner != null) MessageBox.Show(owner, body, title ?? "操作提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            else MessageBox.Show(body, title ?? "操作提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        } catch { }
    }

    static string SanitizeMessage(string raw) {
        if (string.IsNullOrWhiteSpace(raw)) return "操作未能完成，请检查游戏画面后重试。";
        int idx = raw.IndexOf("\n   在 ", StringComparison.Ordinal);
        if (idx > 0) raw = raw.Substring(0, idx);
        idx = raw.IndexOf("\n   at ", StringComparison.Ordinal);
        if (idx > 0) raw = raw.Substring(0, idx);
        return raw.Trim();
    }
}
