using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;

internal sealed class NativeLink3DS : IDisposable {
    const uint Magic = 0x37414e53;
    const int MaxState = 512 * 1024 * 1024;
    const int ExitOpenGLFailed = 74;
    const int ExitVulkanFailed = 75;
    const int ExitLoadFailed = 76;

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool GetNamedPipeClientProcessId(IntPtr handle, out uint id);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool PeekNamedPipe(IntPtr pipe, IntPtr buffer, uint size, IntPtr read, out uint available, IntPtr left);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr LoadLibraryW(string lpLibFileName);

    static IntPtr zstdHandle;
    internal static void EnsureZstdLoaded(string azaharExe = null) {
        if (zstdHandle != IntPtr.Zero) return;
        try {
            string dir = !string.IsNullOrEmpty(azaharExe) ? Path.GetDirectoryName(azaharExe)
                : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "组件", "Azahar");
            if (!string.IsNullOrEmpty(dir)) {
                string dll = Path.Combine(dir, "libzstd.dll");
                if (File.Exists(dll)) zstdHandle = LoadLibraryW(dll);
            }
        } catch { }
    }

    sealed class NativePause : IOException {
        public NativePause() : base("原版模拟器已暂停，请先从模拟菜单继续。") { }
    }

    sealed class RendererBootFailure : IOException {
        internal readonly int ExitCode;
        internal readonly int FailedApi;
        internal readonly string Detail;
        public RendererBootFailure(int exitCode, int failedApi, string detail)
            : base(BuildMessage(failedApi, detail)) {
            ExitCode = exitCode;
            FailedApi = failedApi;
            Detail = detail ?? "";
        }
        static string BuildMessage(int api, string detail) {
            string name = GraphicsProbe.ApiLabel(api);
            string baseMsg = name + " 渲染初始化失败。";
            if (!string.IsNullOrWhiteSpace(detail)) baseMsg += "（" + detail.Trim() + "）";
            return baseMsg + "请检查显卡驱动，或在「存档管理」右侧设置菜单切换图形渲染接口。";
        }
    }

    NamedPipeServerStream pipe;
    Process emu;
    uint seq;
    bool held;
    string sessionRoot;
    string profileDir;
    string backupsDir;
    int generation;
    ulong expectedTitleId;

    internal Action<int> AccountFrames;
    internal long SnapshotFrames, DiscardedFrames, Restores, Snapshots;
    internal bool NativePaused;
    internal bool ConfirmedClose;

    internal int RequestedApi { get; private set; }
    internal int ActualApi { get; private set; }
    internal string ActualGpu { get; private set; }
    internal int ActualResolution { get; private set; }
    internal bool UsedFallback { get; private set; }
    internal string FallbackMessage { get; private set; }
    internal long BootElapsedMs { get; private set; }

    readonly byte[] pixels = new byte[400 * 480 * 4];

    internal int Pid { get { return emu == null ? 0 : emu.Id; } }
    internal IntPtr Window {
        get {
            if (emu == null || emu.HasExited) return IntPtr.Zero;
            emu.Refresh();
            return emu.MainWindowHandle;
        }
    }
    internal bool Ended {
        get {
            if (emu == null || emu.HasExited || pipe == null || !pipe.IsConnected) return true;
            uint bytes;
            return !PeekNamedPipe(pipe.SafePipeHandle.DangerousGetHandle(), IntPtr.Zero, 0, IntPtr.Zero, out bytes, IntPtr.Zero);
        }
    }

    internal static string FindAzaharExe(string sessionDir) {
        string qa = Environment.GetEnvironmentVariable("SHINYPILOT_QA_ROOT");
        string overrideExe = Environment.GetEnvironmentVariable("SP7_NATIVE_EXE");
        if (!string.IsNullOrWhiteSpace(overrideExe) && File.Exists(overrideExe)) {
            if (!string.IsNullOrWhiteSpace(qa) && Path.IsPathRooted(qa) && !string.IsNullOrEmpty(sessionDir)) {
                string fullQa = Path.GetFullPath(qa).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                if (Path.GetFullPath(sessionDir).StartsWith(fullQa, StringComparison.OrdinalIgnoreCase))
                    return Path.GetFullPath(overrideExe);
            } else if (Environment.GetEnvironmentVariable("SP_ALLOW_NATIVE_OVERRIDE") == "1") {
                return Path.GetFullPath(overrideExe);
            }
        }
        string exe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "组件", "Azahar", "azahar.exe");
        if (!File.Exists(exe)) {
            string alt = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Azahar", "azahar.exe");
            if (File.Exists(alt)) exe = alt;
        }
        return exe;
    }

    internal static string ProfileFolder(int generation) {
        string qa = Environment.GetEnvironmentVariable("SHINYPILOT_QA_ROOT");
        string baseDir = !string.IsNullOrWhiteSpace(qa)
            ? Path.Combine(Path.GetFullPath(qa), "AzaharProfile")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ShinyPilotCombined", "AzaharProfile");
        return Path.Combine(baseDir, "Gen" + generation);
    }

    internal static NativeLink3DS Open(
        string exe, string rom, string sessionFolder, ulong titleId,
        int generation, int requestedApi, int perfMode,
        int consoleRegionValue = -1, bool highResPreference = false) {
        if (string.IsNullOrEmpty(exe) || !Path.IsPathRooted(exe) || !File.Exists(exe))
            throw new IOException("未找到原版 Azahar 模拟器组件（组件\\Azahar\\azahar.exe）。请确保组件目录完整。");
        EnsureZstdLoaded(exe);
        if (string.IsNullOrEmpty(rom) || !File.Exists(rom))
            throw new FileNotFoundException("所选游戏文件不存在。", rom);
        if (requestedApi < GraphicsProbe.ApiAuto || requestedApi > GraphicsProbe.ApiVulkan)
            requestedApi = GraphicsProbe.ApiAuto;

        var link = new NativeLink3DS {
            generation = generation,
            expectedTitleId = titleId,
            RequestedApi = requestedApi,
            ActualGpu = "",
            FallbackMessage = ""
        };
        try {
            link.StartWithFallback(exe, rom, sessionFolder, requestedApi, perfMode, consoleRegionValue, highResPreference);
            return link;
        } catch {
            link.Dispose();
            throw;
        }
    }

    void StartWithFallback(
        string exe, string rom, string sessionFolder,
        int requestedApi, int perfMode, int consoleRegionValue, bool highResPreference) {
        var watch = Stopwatch.StartNew();
        sessionRoot = Path.Combine(Path.GetFullPath(sessionFolder), "Azahar");
        Directory.CreateDirectory(sessionRoot);
        profileDir = ProfileFolder(generation);
        Directory.CreateDirectory(profileDir);
        backupsDir = Path.Combine(Directory.GetParent(Path.GetFullPath(sessionFolder)).FullName, "即时备份");

        // Pre-check Vulkan / OpenGL support before launching Azahar.
        string vkDev, vkWhy, glWhy;
        bool hasVk = GraphicsProbe.HasVulkan(out vkDev, out vkWhy);
        bool hasGl = GraphicsProbe.HasOpenGL(out glWhy);

        if (requestedApi == GraphicsProbe.ApiVulkan && !hasVk) {
            throw new IOException("当前设备不支持 Vulkan 渲染接口：" + vkWhy + " 请在「存档管理」右侧设置菜单改选「自动选择」或「OpenGL」。");
        }
        if (requestedApi == GraphicsProbe.ApiOpenGL && !hasGl) {
            throw new IOException("当前设备不支持 OpenGL 渲染接口：" + glWhy + " 请在「存档管理」右侧设置菜单改选「自动选择」或「Vulkan」。");
        }

        int primaryApi;
        int fallbackApi = -1;
        if (requestedApi == GraphicsProbe.ApiAuto) {
            // Auto mode: prefer OpenGL when Vulkan unavailable; if Vulkan is detected, try OpenGL or Vulkan?
            // Prefer Vulkan if hardware supports it (avoids legacy Windows WGL white-screen issues),
            // with automatic safe fallback to OpenGL if Vulkan init fails!
            if (hasVk) {
                primaryApi = GraphicsProbe.ApiVulkan;
                fallbackApi = hasGl ? GraphicsProbe.ApiOpenGL : -1;
            } else {
                primaryApi = GraphicsProbe.ApiOpenGL;
                fallbackApi = -1;
            }
        } else {
            primaryApi = requestedApi;
        }

        SyncShaderCacheIn();

        try {
            LaunchOnce(exe, rom, primaryApi, perfMode, consoleRegionValue, highResPreference);
        } catch (RendererBootFailure firstFail) {
            if (requestedApi != GraphicsProbe.ApiAuto || fallbackApi < 0)
                throw;
            CleanupProcessOnly();
            try {
                LaunchOnce(exe, rom, fallbackApi, perfMode, consoleRegionValue, highResPreference);
                UsedFallback = true;
                FallbackMessage = GraphicsProbe.ApiLabel(primaryApi) + " 初始化失败，自动切换为 " + GraphicsProbe.ApiLabel(fallbackApi) + " 运行。";
            } catch (Exception secondFail) {
                throw new IOException(
                    "自动选择模式下 " + GraphicsProbe.ApiLabel(primaryApi) + " 与 " + GraphicsProbe.ApiLabel(fallbackApi) +
                    " 均未能成功初始化。\n" + firstFail.Message + "\n备选错误：" + secondFail.Message, secondFail);
            }
        }

        BootElapsedMs = watch.ElapsedMilliseconds;
        PublishTelemetry();
    }

    void LaunchOnce(string exe, string rom, int apiToUse, int perfMode, int consoleRegionValue, bool highResPreference) {
        string id = Guid.NewGuid().ToString("N");
        string leasePath = Path.Combine(sessionRoot, "pilot.session");
        File.WriteAllBytes(leasePath, Encoding.ASCII.GetBytes(id));
        string errPath = Path.Combine(sessionRoot, "pilot.error");
        try { if (File.Exists(errPath)) File.Delete(errPath); } catch (IOException) { }

        PrepareConfig(apiToUse, perfMode, consoleRegionValue, highResPreference);

        var acl = new PipeSecurity();
        acl.SetAccessRuleProtection(true, false);
        acl.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User, PipeAccessRights.FullControl, AccessControlType.Allow));
        pipe = new NamedPipeServerStream("sp7-" + id, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 65536, 65536, acl);

        var start = new ProcessStartInfo(exe, "\"" + Path.GetFullPath(rom) + "\"") {
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(exe)
        };
        start.EnvironmentVariables["SHINYPILOT7_PIPE"] = id;
        start.EnvironmentVariables["SHINYPILOT7_USER"] = sessionRoot.Replace('\\', '/') + "/";
        // Ensure Azahar uses its bundled qt.conf / plugins cleanly without host PATH pollution.
        start.EnvironmentVariables["QT_LOGGING_RULES"] = "qt.multimedia.*=false";

        seq = 0;
        emu = Process.Start(start);
        var task = pipe.BeginWaitForConnection(null, null);
        using (var w = task.AsyncWaitHandle) {
            for (int n = 0; !w.WaitOne(100); ++n) {
                if (emu.HasExited) {
                    int code = emu.ExitCode;
                    string detail = ReadBootError(errPath);
                    if (code == ExitOpenGLFailed || code == ExitVulkanFailed)
                        throw new RendererBootFailure(code, apiToUse, detail);
                    throw new IOException("独立模拟器未能正常启动（退出代码 0x" + code.ToString("X") + "）。" +
                        (string.IsNullOrEmpty(detail) ? "请检查游戏文件与显卡驱动。" : detail));
                }
                if (n > 899)
                    throw new IOException("等待原版 Azahar 连接超时（90 秒），请查看模拟器窗口提示。");
            }
            pipe.EndWaitForConnection(task);
        }

        uint pid;
        if (!GetNamedPipeClientProcessId(pipe.SafePipeHandle.DangerousGetHandle(), out pid) || pid != emu.Id)
            throw new IOException("连接的模拟器和当前会话不同。");

        var hello = Receive(8);
        ulong actualTitle = BitConverter.ToUInt64(hello, 0);
        if (actualTitle != expectedTitleId)
            throw new IOException("原版模拟器加载的游戏（" + actualTitle.ToString("X16") + "）与当前选择版本不一致。");

        // Query actual active graphics API, GPU name, and resolution scale via op=8.
        ActualApi = apiToUse;
        ActualResolution = perfMode >= GraphicsProbe.PerfLow ? 1 : (highResPreference ? 2 : 1);
        QueryRuntimeInfo();
    }

    static string ReadBootError(string path) {
        try {
            if (!File.Exists(path)) return "";
            var lines = File.ReadAllLines(path, Encoding.UTF8);
            if (lines.Length >= 2) return string.Join(" ", lines, 1, lines.Length - 1).Trim();
            return lines.Length == 1 ? lines[0].Trim() : "";
        } catch { return ""; }
    }

    void QueryRuntimeInfo() {
        try {
            byte[] raw = Call(8, -1);
            string text = Encoding.UTF8.GetString(raw);
            foreach (var rawLine in text.Split('\n')) {
                var line = rawLine.Trim();
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string k = line.Substring(0, eq), v = line.Substring(eq + 1);
                int n;
                if (k == "api" && int.TryParse(v, out n)) ActualApi = n;
                else if (k == "res" && int.TryParse(v, out n)) ActualResolution = n;
                else if (k == "gpu") ActualGpu = v;
            }
        } catch {
            // Backwards compatibility if an older binary lacks op=8.
        }
    }

    void PrepareConfig(int apiToUse, int perfMode, int consoleRegionValue, bool highResPreference) {
        string cfgDir = Path.Combine(sessionRoot, "config");
        Directory.CreateDirectory(cfgDir);
        string sessionIni = Path.Combine(cfgDir, "qt-config.ini");
        string savedIni = Path.Combine(profileDir, "qt-config.ini");

        var sections = LoadIni(File.Exists(savedIni) ? savedIni : null);
        bool isFirstConfig = !File.Exists(savedIni);

        // Enforce requested graphics API (always set \default=false so QtConfig honors it!).
        SetIni(sections, "Renderer", "graphics_api", apiToUse.ToString());
        SetIni(sections, "Renderer", @"graphics_api\default", "false");
        SetIni(sections, "Renderer", "use_disk_shader_cache", "true");
        SetIni(sections, "Renderer", @"use_disk_shader_cache\default", "false");
        // Avoid black/duplicate-skipping issues during capture; keep normal speed.
        SetIni(sections, "Renderer", "use_skip_duplicate_frames", "false");
        SetIni(sections, "Renderer", @"use_skip_duplicate_frames\default", "false");
        // Disable host VSync unless the user explicitly customized it, so automated Turbo mode
        // runs at configured AutoSpeed cap instead of 60 Hz, while manual play stays at 100% (frame_limit=100).
        bool vsyncDefault = isFirstConfig || !HasIniKey(sections, "Renderer", "use_vsync") ||
            GetIni(sections, "Renderer", @"use_vsync\default") == "true";
        if (vsyncDefault) {
            SetIni(sections, "Renderer", "use_vsync", "false");
            SetIni(sections, "Renderer", @"use_vsync\default", "false");
        }
        // Apply unified AutoSpeed cap (1x/2x/4x/8x/Unlimited -> 100/200/400/800/0%)
        var cfg = UnifiedSettings.Current;
        int autoMult = cfg.AutoSpeed;
        object spObj = AppDomain.CurrentDomain.GetData("ShinyPilot.AutoSpeed");
        if (spObj is int) autoMult = (int)spObj;
        int turboTarget = UnifiedSettings.AzaharTurboPercent(autoMult);
        SetIni(sections, "Renderer", "turbo_limit", turboTarget.ToString());
        SetIni(sections, "Renderer", @"turbo_limit\default", "false");

        // Apply unified ManualSpeed cap to normal gameplay frame_limit
        int manMult = cfg.ManualSpeed;
        if (manMult <= 0) {
            SetIni(sections, "Renderer", "use_frame_limit", "false");
            SetIni(sections, "Renderer", @"use_frame_limit\default", "false");
        } else {
            SetIni(sections, "Renderer", "use_frame_limit", "true");
            SetIni(sections, "Renderer", @"use_frame_limit\default", "false");
            SetIni(sections, "Renderer", "frame_limit", (manMult * 100).ToString());
            SetIni(sections, "Renderer", @"frame_limit\default", "false");
        }

        // Sync UnifiedSettings.GameKeys to Azahar [Controls] profile 1 so custom keys work in native Azahar!
        ApplyAzaharControls(sections, cfg.GameKeys);

        // Apply unified Audio volume & mute state (never modifies Windows master volume)
        bool soundOn = true;
        object sndObj = AppDomain.CurrentDomain.GetData("ShinyPilot.SoundEnabled");
        if (sndObj is bool) soundOn = (bool)sndObj;
        int vol = 80;
        object volObj = AppDomain.CurrentDomain.GetData("ShinyPilot.Volume");
        if (volObj is int) vol = Math.Max(0, Math.Min(100, (int)volObj));
        SetIni(sections, "Audio", "audio_muted", soundOn ? "false" : "true");
        SetIni(sections, "Audio", @"audio_muted\default", "false");
        SetIni(sections, "Audio", "volume", vol.ToString());
        SetIni(sections, "Audio", @"volume\default", "false");

        // Performance-mode resolution policy:
        // UltraLow / Low: force 1x native internal resolution.
        // Balanced: default 1x (or user's choice if already configured <= 2).
        // High: preserve user's custom graphics settings from native Azahar menu.
        if (perfMode >= GraphicsProbe.PerfLow) {
            SetIni(sections, "Renderer", "resolution_factor", "1");
            SetIni(sections, "Renderer", @"resolution_factor\default", "false");
        } else if (isFirstConfig || !HasIniKey(sections, "Renderer", "resolution_factor")) {
            int res = (perfMode == GraphicsProbe.PerfHigh && highResPreference) ? 2 : 1;
            SetIni(sections, "Renderer", "resolution_factor", res.ToString());
            SetIni(sections, "Renderer", @"resolution_factor\default", "false");
        }

        // Prevent pausing when user clicks back into Shiny Pilot window.
        SetIni(sections, "UI", "pause_when_in_background", "false");
        SetIni(sections, "UI", @"pause_when_in_background\default", "false");
        SetIni(sections, "UI", "confirmClose", "false");
        SetIni(sections, "UI", @"confirmClose\default", "false");
        SetIni(sections, "UI", "check_for_update_on_start", "false");
        SetIni(sections, "UI", @"check_for_update_on_start\default", "false");
        SetIni(sections, "UI", "firstStart", "false");
        SetIni(sections, "UI", @"firstStart\default", "false");

        if (consoleRegionValue >= 0) {
            SetIni(sections, "System", "region_value", consoleRegionValue.ToString());
            SetIni(sections, "System", @"region_value\default", "false");
        }

        if (Environment.GetEnvironmentVariable("SP7_QA_QUIET") == "1") {
            SetIni(sections, "Audio", "volume", "0");
            SetIni(sections, "Audio", @"volume\default", "false");
        }

        SaveIni(sessionIni, sections);
    }

    static int QtKeyCode(string name) {
        if (string.IsNullOrWhiteSpace(name)) return 0;
        string k = name.Trim();
        if (k.Length == 1) {
            char c = char.ToUpperInvariant(k[0]);
            if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')) return (int)c;
        }
        switch (k.ToUpperInvariant()) {
            case "UP": return 0x01000013;
            case "DOWN": return 0x01000015;
            case "LEFT": return 0x01000012;
            case "RIGHT": return 0x01000014;
            case "ENTER": case "RETURN": return 0x01000004;
            case "SPACE": return 0x20;
            case "BACK": case "BACKSPACE": return 0x01000003;
            case "TAB": return 0x01000001;
            case "ESCAPE": case "ESC": return 0x01000000;
            case "LSHIFT": case "RSHIFT": case "SHIFT": case "SHIFTKEY": case "RSHIFTKEY": case "LSHIFTKEY": return 0x01000020;
            default: return 0;
        }
    }

    static void ApplyAzaharControls(Dictionary<string, List<KeyValuePair<string, string>>> sections, Dictionary<string, string> keys) {
        if (keys == null) return;
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
            { "A", "button_a" }, { "B", "button_b" }, { "X", "button_x" }, { "Y", "button_y" },
            { "Up", "button_up" }, { "Down", "button_down" }, { "Left", "button_left" }, { "Right", "button_right" },
            { "L", "button_l" }, { "R", "button_r" }, { "Start", "button_start" }, { "Select", "button_select" }
        };
        foreach (var kv in map) {
            string val;
            if (!keys.TryGetValue(kv.Key, out val)) continue;
            int qt = QtKeyCode(val);
            if (qt <= 0) continue;
            string setting = string.Format("\"code:{0},engine:keyboard\"", qt);
            SetIni(sections, "Controls", @"profiles\1\" + kv.Value, setting);
            SetIni(sections, "Controls", @"profiles\1\" + kv.Value + @"\default", "false");
        }
    }

    void SyncConfigBack() {
        try {
            if (string.IsNullOrEmpty(sessionRoot) || string.IsNullOrEmpty(profileDir)) return;
            string sessionIni = Path.Combine(sessionRoot, "config", "qt-config.ini");
            if (!File.Exists(sessionIni)) return;
            // Don't overwrite persistent audio volume with 0 from headless QA quiet mode.
            if (Environment.GetEnvironmentVariable("SP7_QA_QUIET") == "1") return;
            Directory.CreateDirectory(profileDir);
            string target = Path.Combine(profileDir, "qt-config.ini");
            string tmp = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
            File.Copy(sessionIni, tmp, true);
            if (File.Exists(target)) File.Replace(tmp, target, null);
            else File.Move(tmp, target);
        } catch { }
    }

    void SyncShaderCacheIn() {
        try {
            string src = Path.Combine(profileDir, "shaders");
            string dst = Path.Combine(sessionRoot, "shaders");
            if (Directory.Exists(src)) CopyDirectoryIfNewer(src, dst, 32 * 1024 * 1024);
        } catch { }
    }

    void SyncShaderCacheOut() {
        try {
            if (string.IsNullOrEmpty(sessionRoot) || string.IsNullOrEmpty(profileDir)) return;
            string src = Path.Combine(sessionRoot, "shaders");
            string dst = Path.Combine(profileDir, "shaders");
            if (Directory.Exists(src)) CopyDirectoryIfNewer(src, dst, 32 * 1024 * 1024);
        } catch { }
    }

    static void CopyDirectoryIfNewer(string srcDir, string dstDir, long maxFileBytes) {
        foreach (var file in Directory.GetFiles(srcDir, "*", SearchOption.AllDirectories)) {
            var fi = new FileInfo(file);
            if (fi.Length <= 0 || fi.Length > maxFileBytes) continue;
            string rel = file.Substring(srcDir.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string target = Path.Combine(dstDir, rel);
            if (File.Exists(target)) {
                var ti = new FileInfo(target);
                if (ti.Length >= fi.Length && ti.LastWriteTimeUtc >= fi.LastWriteTimeUtc) continue;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            File.Copy(file, target, true);
        }
    }

    static Dictionary<string, List<KeyValuePair<string, string>>> LoadIni(string path) {
        var data = new Dictionary<string, List<KeyValuePair<string, string>>>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return data;
        string section = "";
        foreach (var raw in File.ReadAllLines(path, Encoding.UTF8)) {
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
            if (line.StartsWith("[") && line.EndsWith("]")) {
                section = line.Substring(1, line.Length - 2).Trim();
                if (!data.ContainsKey(section)) data[section] = new List<KeyValuePair<string, string>>();
                continue;
            }
            int eq = line.IndexOf('=');
            if (eq <= 0) continue;
            string k = line.Substring(0, eq).Trim();
            string v = line.Substring(eq + 1).Trim();
            List<KeyValuePair<string, string>> list;
            if (!data.TryGetValue(section, out list)) data[section] = list = new List<KeyValuePair<string, string>>();
            SetKeyInList(list, k, v);
        }
        return data;
    }

    static void SetKeyInList(List<KeyValuePair<string, string>> list, string key, string val) {
        for (int i = 0; i < list.Count; i++) {
            if (string.Equals(list[i].Key, key, StringComparison.OrdinalIgnoreCase)) {
                list[i] = new KeyValuePair<string, string>(key, val);
                return;
            }
        }
        list.Add(new KeyValuePair<string, string>(key, val));
    }

    static bool HasIniKey(Dictionary<string, List<KeyValuePair<string, string>>> data, string section, string key) {
        return GetIni(data, section, key) != null;
    }

    static string GetIni(Dictionary<string, List<KeyValuePair<string, string>>> data, string section, string key) {
        List<KeyValuePair<string, string>> list;
        if (!data.TryGetValue(section, out list)) return null;
        foreach (var kv in list)
            if (string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase)) return kv.Value;
        return null;
    }

    static void SetIni(Dictionary<string, List<KeyValuePair<string, string>>> data, string section, string key, string val) {
        List<KeyValuePair<string, string>> list;
        if (!data.TryGetValue(section, out list)) data[section] = list = new List<KeyValuePair<string, string>>();
        SetKeyInList(list, key, val);
    }

    static void SaveIni(string path, Dictionary<string, List<KeyValuePair<string, string>>> data) {
        var sb = new StringBuilder();
        foreach (var sec in data) {
            if (!string.IsNullOrEmpty(sec.Key)) sb.Append('[').Append(sec.Key).Append("]\r\n");
            foreach (var kv in sec.Value) sb.Append(kv.Key).Append('=').Append(kv.Value).Append("\r\n");
            sb.Append("\r\n");
        }
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
    }

    void PublishTelemetry() {
        var info = new Dictionary<string, object> {
            { "pid", Pid },
            { "generation", generation },
            { "requestedApi", RequestedApi },
            { "actualApi", ActualApi },
            { "actualApiName", GraphicsProbe.ApiLabel(ActualApi) },
            { "actualGpu", ActualGpu ?? "" },
            { "resolution", ActualResolution },
            { "usedFallback", UsedFallback },
            { "fallbackMessage", FallbackMessage ?? "" },
            { "bootMs", BootElapsedMs }
        };
        AppDomain.CurrentDomain.SetData("ShinyPilot.ActiveEmulator", info);
    }

    void ClearTelemetry() {
        var cur = AppDomain.CurrentDomain.GetData("ShinyPilot.ActiveEmulator") as Dictionary<string, object>;
        if (cur != null && cur.ContainsKey("pid") && cur["pid"] is int && (int)cur["pid"] == Pid)
            AppDomain.CurrentDomain.SetData("ShinyPilot.ActiveEmulator", null);
    }

    void Transfer(byte[] b, bool writing) {
        int pos = 0;
        while (pos < b.Length) {
            int size = Math.Min(1024 * 1024, b.Length - pos);
            IAsyncResult ar = writing ? pipe.BeginWrite(b, pos, size, null, null) : pipe.BeginRead(b, pos, size, null, null);
            using (var w = ar.AsyncWaitHandle) {
                if (!w.WaitOne(30000)) {
                    pipe.Dispose();
                    throw new TimeoutException("Azahar 未响应，已中止自动操作。");
                }
                if (writing) { pipe.EndWrite(ar); pos += size; }
                else {
                    int n = pipe.EndRead(ar);
                    if (n <= 0) throw new EndOfStreamException("与原版 Azahar 的连接已断开。");
                    pos += n;
                }
            }
        }
    }

    byte[] Receive(int expect, uint op = 0) {
        byte[] header = new byte[32];
        Transfer(header, false);
        if (BitConverter.ToUInt32(header, 0) != Magic || BitConverter.ToUInt32(header, 4) != seq)
            throw new IOException("原版窗口回执与当前操作不一致。");
        uint status = BitConverter.ToUInt32(header, 8);
        uint elapsed = BitConverter.ToUInt32(header, 16);
        if (elapsed > 65535 || (op != 2 && op != 3 && elapsed != 0) || ((status == 12) != (op == 2 && elapsed > 0)))
            throw new IOException("回执中的过帧数异常，已停止。");
        if (status == 12) status = 0;
        if (status == 11) throw new NativePause();
        if (status == 13) throw new IOException("原版模拟器已暂停，尚有读写未完成，未保存或回退。");
        if (status == 14) throw new IOException("模拟器正在停止，未保存或回退。");
        if (status == 15 || status == 16) throw new IOException((status == 15 ? "生成读取点" : "回退") + "等待游戏读写超过 5 秒，已停止。");
        if (status == 17) throw new IOException("等待期间画面计数不连续，已停止。");
        if (status != 0) throw new IOException("模拟器未完成操作，错误码 " + status + "。已停止，未重发。");
        int n = BitConverter.ToInt32(header, 12);
        if (expect >= 0 ? n != expect : (n <= 0 || n > MaxState))
            throw new IOException("原版窗口返回的数据长度异常。");
        var b = expect == pixels.Length ? pixels : new byte[n];
        Transfer(b, false);
        if (op == 2) {
            Snapshots++;
            if (elapsed != 0) {
                SnapshotFrames += elapsed;
                if (AccountFrames == null) throw new IOException("读取时发生过帧，请从当前位置重新读取。");
                AccountFrames((int)elapsed);
            }
        } else if (op == 3) {
            Restores++;
            DiscardedFrames += elapsed;
        }
        return b;
    }

    byte[] Call(uint op, int expect, byte[] payload = null, int keys = 0, uint axis = 0, uint touch = 0, bool capture = false) {
        if (payload != null && (payload.Length == 0 || payload.Length > MaxState)) throw new InvalidDataException();
        var fields = new uint[] { Magic, ++seq, op, (uint)(payload == null ? 0 : payload.Length), (uint)keys, axis, touch, capture ? 1u : 0u };
        var hdr = new byte[32];
        Buffer.BlockCopy(fields, 0, hdr, 0, 32);
        Transfer(hdr, true);
        if (payload != null) Transfer(payload, true);
        return Receive(expect, op);
    }

    internal void Step(Retro r, int keys, bool capture) {
        uint touch = 0;
        if (r.Touch) {
            int x = Math.Max(0, Math.Min(319, 160 + r.X / 163));
            int y = Math.Max(0, Math.Min(239, r.Y / 136));
            touch = 0x80000000u | (uint)x | ((uint)y << 16);
        }
        byte[] b;
        try {
            b = Call(1, capture ? 768000 : 0, null, keys, (ushort)r.StickX | ((uint)(ushort)r.StickY << 16), touch, capture);
            NativePaused = false;
        } catch (NativePause) {
            if (held) throw;
            NativePaused = true;
            Thread.Sleep(25);
            return;
        }
        if (capture) {
            if (r.Frame == null) r.Frame = new VideoFrame(400, 480);
            lock (r.Frame) Buffer.BlockCopy(b, 0, r.Frame.Bytes, 0, b.Length);
            r.Updated = true;
        }
    }

    internal void Lock(bool on) {
        if (held == on) return;
        Call(on ? 4u : 5u, 0);
        held = on;
    }

    internal byte[] Snapshot() { return Call(2, -1); }
    internal void Restore(byte[] data) {
        if (data == null) throw new ArgumentNullException("data");
        Call(3, 0, data);
    }

    internal string Backup(uint titleLow, uint pid) {
        var b = Snapshot();
        ulong fullId = 0x0004000000000000UL | titleLow;
        if (b.Length < 256 || b[0] != 'C' || b[1] != 'S' || b[2] != 'T' || b[3] != 27 || BitConverter.ToUInt64(b, 4) != fullId)
            throw new InvalidDataException("即时备份格式不匹配。");
        string gameKey = GameKeyForTitle(titleLow);
        return ShinyArchive.SaveOfficialBackup(gameKey, ".cst", b, pid.ToString("X8"));
    }

    static string GameKeyForTitle(uint titleLow) {
        switch (titleLow) {
            case 0x055d00: return "X";
            case 0x055e00: return "Y";
            case 0x11c400: return "OR";
            case 0x11c500: return "AS";
            case 0x164800: return "Sun";
            case 0x175e00: return "Moon";
            case 0x1b5000: return "US";
            case 0x1b5100: return "UM";
            default: return "3DS_" + titleLow.ToString("X6");
        }
    }

    void CleanupProcessOnly() {
        try {
            if (pipe != null) {
                if (pipe.IsConnected) {
                    try { Call(7u, 0); } catch { }
                }
                pipe.Dispose();
                pipe = null;
            }
        } catch { }
        try {
            if (emu != null) {
                if (!emu.HasExited && !emu.WaitForExit(2500)) {
                    try { emu.Kill(); emu.WaitForExit(2000); } catch { }
                }
                emu.Dispose();
                emu = null;
            }
        } catch { }
    }

    public void Dispose() {
        ClearTelemetry();
        if (pipe == null && emu == null) return;
        try {
            if (pipe != null && pipe.IsConnected) {
                Lock(false);
                Call(ConfirmedClose ? 7u : 6u, 0);
            }
        } catch (IOException) { }
          catch (ObjectDisposedException) { }
          catch (TimeoutException) { }
        finally {
            if (pipe != null) { pipe.Dispose(); pipe = null; }
            if (emu != null) {
                try {
                    if (ConfirmedClose && !emu.HasExited) {
                        // Wait cleanly for Azahar to flush config and exit (never force-kill unconfirmed sessions).
                        emu.WaitForExit(6000);
                    }
                } catch { }
                emu.Dispose();
                emu = null;
            }
            SyncConfigBack();
            SyncShaderCacheOut();
        }
    }
}
