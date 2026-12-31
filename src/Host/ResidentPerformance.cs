using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

internal sealed partial class ResidentHost {
    static string ModePath { get { return Path.Combine(Path.GetDirectoryName(lastFile), "performance-v2.txt"); } }
    static string LegacyModePath { get { return Path.Combine(Path.GetDirectoryName(lastFile), "performance-portable-low-v1.txt"); } }
    static string GraphicsApiPath { get { return Path.Combine(Path.GetDirectoryName(lastFile), "graphics-api-v1.txt"); } }

    static int LoadMode() {
        UnifiedSettings.Reload();
        return UnifiedSettings.Current.PerfTier;
    }

    static void LoadGraphicsApis(out int g6, out int g7) {
        var s = UnifiedSettings.Current;
        g6 = s.ApiGen6;
        g7 = s.ApiGen7;
    }

    int perfMode = -1;
    int apiGen6 = -1, apiGen7 = -1;
    int ModeValue { get { return perfMode < 0 ? (perfMode = LoadMode()) : perfMode; } }
    bool LowResource { get { return ModeValue >= UnifiedSettings.TierLow; } }

    int GetGraphicsApi(int gen) {
        if (apiGen6 < 0 || apiGen7 < 0) LoadGraphicsApis(out apiGen6, out apiGen7);
        return gen == 6 ? apiGen6 : apiGen7;
    }

    readonly string[] profileNames = {
        "高性能   ·   优先刷闪效率   ·   保留自定义图形",
        "标准（默认）   ·   速度与资源占用均衡",
        "低占用   ·   单核心 1x 分辨率   ·   主动释放内存"
    };
    readonly string[] profileShort = { "高性能", "标准", "低占用" };
    readonly string[] apiNames = { "自动选择（推荐）", "OpenGL", "Vulkan" };

    readonly PaintBudget budget = new PaintBudget();
    readonly Timer health = new Timer { Interval = 5000 };
    ContextMenuStrip performancePopup;

    long lastCpuTicks;
    TimeSpan lastHostCpu, lastEmuCpu;
    int lastEmuPid;
    double hostCpuPct, emuCpuPct;

    void StartPerformance() {
        int m = ModeValue;
        LoadGraphicsApis(out apiGen6, out apiGen7);
        UnifiedSettings.Current.PublishToAppDomain();
        budget.SetMode(m);
        Application.AddMessageFilter(budget);
        health.Tick += (s, e) => NoteMemory();
        health.Start();
        NoteMemory();
    }

    void EndPerformance() {
        if (performancePopup != null) performancePopup.Dispose();
        health.Dispose();
        Application.RemoveMessageFilter(budget);
        budget.Dispose();
    }

    static void AtomicWrite(string path, string content) {
        string temp = path + "." + Guid.NewGuid().ToString("N");
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(temp, content, new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        } finally {
            try { if (File.Exists(temp)) File.Delete(temp); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    void ApplyProfile(int value) {
        if (value < 0 || value > 2 || value == ModeValue) return;
        bool resume = LowResource && value < UnifiedSettings.TierLow;
        perfMode = value;
        UnifiedSettings.Current.PerfTier = value;
        UnifiedSettings.Current.Save();
        budget.SetMode(value);
        NoteMemory();
        if (resume && CanPrime && !preparing) PrepareControllers();
        var live = ActiveEmulatorInfo();
        if (live != null) {
            MessageBox.Show(this,
                "已切换为「" + profileShort[value] + "」模式。\n部分内存与恢复策略立即生效，分辨率相关设置将在下次启动游戏时生效，当前进度不受影响。",
                "性能模式", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    void ApplyGraphicsApi(int gen, int api) {
        if (gen != 6 && gen != 7) return;
        if (api < GraphicsProbe.ApiAuto || api > GraphicsProbe.ApiVulkan) return;
        if (GetGraphicsApi(gen) == api) return;

        if (api == GraphicsProbe.ApiVulkan) {
            string dev, why;
            if (!GraphicsProbe.HasVulkan(out dev, out why)) {
                var ans = MessageBox.Show(this,
                    "检测到当前设备可能不支持 Vulkan：\n" + why + "\n\n手动指定 Vulkan 启动失败时不会自动切换。确定仍要选择 Vulkan 吗？",
                    "图形渲染接口", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                if (ans != DialogResult.Yes) return;
            }
        } else if (api == GraphicsProbe.ApiOpenGL) {
            string why;
            if (!GraphicsProbe.HasOpenGL(out why)) {
                MessageBox.Show(this, "当前设备不支持 OpenGL：" + why, "图形渲染接口", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
        }

        int next6 = gen == 6 ? api : GetGraphicsApi(6);
        int next7 = gen == 7 ? api : GetGraphicsApi(7);
        try {
            AtomicWrite(GraphicsApiPath, "gen6=" + next6 + "\r\ngen7=" + next7 + "\r\n");
        } catch (Exception ex) {
            MessageBox.Show(this, "未能保存图形渲染接口设置。\n" + ex.Message, "图形渲染接口");
            return;
        }
        apiGen6 = next6;
        apiGen7 = next7;
        AppDomain.CurrentDomain.SetData("ShinyPilot.GraphicsApi.6", apiGen6);
        AppDomain.CurrentDomain.SetData("ShinyPilot.GraphicsApi.7", apiGen7);
        NoteMemory();
        if (Active != null) WorkbenchChanged(Active);

        var live = ActiveEmulatorInfo();
        bool runningThisGen = live != null && live.ContainsKey("generation") && live["generation"] is int && (int)live["generation"] == gen;
        if (runningThisGen) {
            MessageBox.Show(this,
                "第" + (gen == 6 ? "六" : "七") + "世代图形渲染接口已保存为「" + apiNames[api] + "」。\n将在下次启动游戏时生效，不会中断或丢失当前游戏进度。",
                "图形渲染接口", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    internal static Dictionary<string, object> ActiveEmulatorInfo() {
        return AppDomain.CurrentDomain.GetData("ShinyPilot.ActiveEmulator") as Dictionary<string, object>;
    }

    internal string ActiveRendererSummary(int forGen) {
        var live = ActiveEmulatorInfo();
        if (live != null && live.ContainsKey("generation") && live["generation"] is int && (int)live["generation"] == forGen) {
            string api = live.ContainsKey("actualApiName") ? live["actualApiName"] as string : "";
            string gpu = live.ContainsKey("actualGpu") ? live["actualGpu"] as string : "";
            bool fb = live.ContainsKey("usedFallback") && live["usedFallback"] is bool && (bool)live["usedFallback"];
            if (!string.IsNullOrEmpty(api))
                return api + (fb ? "(自动回退)" : "") + (string.IsNullOrEmpty(gpu) ? "" : " · " + gpu);
        }
        return GraphicsProbe.ApiLabel(GetGraphicsApi(forGen));
    }

    void AddGraphicsMenuItems(ToolStripItemCollection items, int gen, bool prefixGen) {
        int cur = GetGraphicsApi(gen);
        string vkDev, vkWhy;
        bool hasVk = GraphicsProbe.HasVulkan(out vkDev, out vkWhy);
        string title = prefixGen
            ? "图形渲染接口 · 第" + (gen == 6 ? "六" : "七") + "世代"
            : "图形渲染接口（第" + (gen == 6 ? "六" : "七") + "世代 · 启动前可切换）";
        items.Add(title).Enabled = false;
        for (int i = 0; i < 3; i++) {
            int choice = i;
            string label = apiNames[i];
            if (i == GraphicsProbe.ApiVulkan) label += hasVk ? (string.IsNullOrEmpty(vkDev) ? "   ·   已检测可用" : "   ·   " + vkDev) : "   ·   本机未检测到支持";
            var opt = new ToolStripMenuItem(label) { Checked = cur == choice };
            opt.Click += (s, e) => ApplyGraphicsApi(gen, choice);
            items.Add(opt);
        }
    }

    void ShowPerformance(Control anchor, Action task) {
        if (performancePopup != null) return;
        var pop = performancePopup = new ContextMenuStrip { ShowCheckMargin = true, ShowImageMargin = false };
        pop.Closed += (s, e) => {
            performancePopup = null;
            if (!IsDisposed && IsHandleCreated) BeginInvoke(new Action(pop.Dispose));
            else pop.Dispose();
        };
        pop.Items.Add("打开统一设置中心…", null, (s, e) => BeginInvoke(new Action(() => ShowSettingsCenter(task))));
        pop.Items.Add("当前世代专属设置…", null, (s, e) => BeginInvoke(task));
        pop.Items.Add(new ToolStripSeparator());

        // Graphics Rendering API section (Gen 6 & Gen 7 independently saved)
        int focusGen = (Current == 6 || Current == 7) ? Current : 7;
        AddGraphicsMenuItems(pop.Items, focusGen, false);
        int otherGen = focusGen == 6 ? 7 : 6;
        var otherSub = new ToolStripMenuItem("第" + (otherGen == 6 ? "六" : "七") + "世代渲染接口（当前：" + GraphicsProbe.ApiLabel(GetGraphicsApi(otherGen)) + "）");
        AddGraphicsMenuItems(otherSub.DropDownItems, otherGen, true);
        pop.Items.Add(otherSub);

        var live = ActiveEmulatorInfo();
        if (live != null) {
            string apiName = live.ContainsKey("actualApiName") ? (live["actualApiName"] as string ?? "") : "";
            string gpu = live.ContainsKey("actualGpu") ? (live["actualGpu"] as string ?? "") : "";
            int g = live.ContainsKey("generation") && live["generation"] is int ? (int)live["generation"] : 0;
            pop.Items.Add("当前运行：第" + (g == 6 ? "六" : "七") + "世代 · " + apiName + (string.IsNullOrEmpty(gpu) ? "" : " (" + gpu + ")")).Enabled = false;
        }

        pop.Items.Add(new ToolStripSeparator());
        pop.Items.Add("性能档位   ·   与渲染接口独立设置").Enabled = false;
        int[] order = { UnifiedSettings.TierLow, UnifiedSettings.TierStandard, UnifiedSettings.TierHigh };
        foreach (int n in order) {
            int mode = n;
            var option = new ToolStripMenuItem(profileNames[mode]) { Checked = ModeValue == mode };
            option.Click += (s, e) => ApplyProfile(mode);
            pop.Items.Add(option);
        }

        pop.Items.Add(new ToolStripSeparator());
        pop.Items.Add(StatusSummaryLine()).Enabled = false;
        pop.Items.Add("查看性能与内存监控…", null, (s, e) => BeginInvoke(new Action(ShowUsage)));
        pop.Show(anchor, Math.Max(0, anchor.Width - pop.GetPreferredSize(System.Drawing.Size.Empty).Width), anchor.Height);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MemoryInfo {
        internal uint size, load;
        internal ulong physical, available, limit, remaining, virtualTotal, virtualFree, extra;
    }
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MemoryInfo info);

    static bool ReadMemory(out ulong availPhysMiB, out ulong availCommitMiB) {
        var m = new MemoryInfo();
        m.size = (uint)Marshal.SizeOf(m);
        if (GlobalMemoryStatusEx(ref m)) {
            availPhysMiB = m.available >> 20;
            availCommitMiB = m.remaining >> 20;
            return true;
        }
        availPhysMiB = availCommitMiB = 0;
        return false;
    }

    static string MemoryLine() {
        ulong phys, commit;
        return ReadMemory(out phys, out commit)
            ? String.Format("可用内存 {0:N0} MiB   ·   可提交 {1:N0} MiB", phys, commit)
            : "暂无系统内存数据";
    }

    string StatusSummaryLine() {
        ulong phys, commit;
        string sys = ReadMemory(out phys, out commit)
            ? String.Format("可用 {0:N0} MiB / 可提交 {1:N0} MiB", phys, commit)
            : "内存未知";
        string emuPart = "";
        var live = ActiveEmulatorInfo();
        if (live != null && live.ContainsKey("pid") && live["pid"] is int) {
            try {
                using (var ep = Process.GetProcessById((int)live["pid"])) {
                    emuPart = String.Format("   ·   Azahar {0:N0} MiB", ep.PrivateMemorySize64 >> 20);
                }
            } catch { }
        }
        return sys + emuPart + String.Format("   ·   CPU {0:F1}%", hostCpuPct + emuCpuPct);
    }

    readonly Queue<string> readings = new Queue<string>();

    void NoteMemory() {
        long nowTicks = Stopwatch.GetTimestamp();
        double dtSec = lastCpuTicks > 0 ? (double)(nowTicks - lastCpuTicks) / Stopwatch.Frequency : 0;
        int cores = Math.Max(1, Environment.ProcessorCount);

        long hostPriv = 0, hostWs = 0, emuPriv = 0, emuWs = 0;
        int emuPid = 0;
        string emuTag = "未运行";

        using (var p = Process.GetCurrentProcess()) {
            hostPriv = p.PrivateMemorySize64 >> 20;
            hostWs = p.WorkingSet64 >> 20;
            var curCpu = p.TotalProcessorTime;
            if (dtSec > 0.2) hostCpuPct = Math.Max(0, Math.Min(100, (curCpu - lastHostCpu).TotalSeconds / (dtSec * cores) * 100.0));
            lastHostCpu = curCpu;
        }

        var live = ActiveEmulatorInfo();
        if (live != null && live.ContainsKey("pid") && live["pid"] is int) {
            emuPid = (int)live["pid"];
            string api = live.ContainsKey("actualApiName") ? (live["actualApiName"] as string ?? "") : "";
            try {
                using (var ep = Process.GetProcessById(emuPid)) {
                    emuPriv = ep.PrivateMemorySize64 >> 20;
                    emuWs = ep.WorkingSet64 >> 20;
                    var curEmuCpu = ep.TotalProcessorTime;
                    if (emuPid == lastEmuPid && dtSec > 0.2)
                        emuCpuPct = Math.Max(0, Math.Min(100, (curEmuCpu - lastEmuCpu).TotalSeconds / (dtSec * cores) * 100.0));
                    else emuCpuPct = 0;
                    lastEmuCpu = curEmuCpu;
                    lastEmuPid = emuPid;
                    emuTag = String.Format("{0} 私有 {1} MiB / 工作集 {2} MiB / CPU {3:F1}%", api, emuPriv, emuWs, emuCpuPct);
                }
            } catch {
                emuCpuPct = 0;
                lastEmuPid = 0;
            }
        } else {
            emuCpuPct = 0;
            lastEmuPid = 0;
        }
        lastCpuTicks = nowTicks;

        if (readings.Count >= 240) readings.Dequeue();
        readings.Enqueue(String.Format("{0}   {1}   ·   主程序 {2}/{3} MiB ({4:F1}%)   ·   Azahar: {5}",
            DateTime.Now.ToString("HH:mm:ss"), MemoryLine(), hostPriv, hostWs, hostCpuPct, emuTag));
    }

    internal string FormatResourceMonitor() {
        NoteMemory();
        var live = ActiveEmulatorInfo();
        string emuLine = live == null
            ? "3DS 模拟器：未运行（六代预设 " + GraphicsProbe.ApiLabel(GetGraphicsApi(6)) + " / 七代预设 " + GraphicsProbe.ApiLabel(GetGraphicsApi(7)) + "）"
            : "3DS 模拟器：第" + ((int)live["generation"] == 6 ? "六" : "七") + "世代 · " + (live["actualApiName"] as string ?? "") +
              (string.IsNullOrEmpty(live["actualGpu"] as string) ? "" : " (" + live["actualGpu"] + ")") +
              " · " + live["resolution"] + "x · 启动 " + live["bootMs"] + " ms";
        ulong phys, commit;
        string memLine = ReadMemory(out phys, out commit)
            ? "系统可用物理内存：" + phys + " MiB   |   可提交内存：" + commit + " MiB"
            : "系统内存：读取中…";
        long hostPriv = 0;
        try { using (var me = Process.GetCurrentProcess()) hostPriv = me.PrivateMemorySize64 >> 20; } catch { }
        long emuPriv = 0;
        int emuPid = 0;
        if (live != null && live.ContainsKey("pid") && live["pid"] is int) {
            emuPid = (int)live["pid"];
            try { using (var ep = Process.GetProcessById(emuPid)) emuPriv = ep.PrivateMemorySize64 >> 20; } catch { }
        }
        return "性能档位：" + profileShort[Math.Max(0, Math.Min(2, ModeValue))] +
               "   |   自动刷取倍率上限：" + UnifiedSettings.SpeedLabel(UnifiedSettings.Current.AutoSpeed) + "\r\n" +
               emuLine + "\r\n" +
               memLine + "\r\n" +
               "主程序内存：" + hostPriv + " MiB (CPU " + hostCpuPct.ToString("F1") + "%)" +
               (emuPid > 0 ? "   |   Azahar 内存：" + emuPriv + " MiB (CPU " + emuCpuPct.ToString("F1") + "%)" : "") + "\r\n" +
               "声音设置：" + (UnifiedSettings.Current.SoundEnabled ? "开启 (" + UnifiedSettings.Current.Volume + "%)" : "静音") +
               "（自动刷取时自动静音，恢复手动时还原）";
    }

    void ShowUsage() {
        NoteMemory();
        using (var pane = new Form {
            Text = "性能、渲染与实时资源监控",
            StartPosition = FormStartPosition.CenterParent,
            MinimizeBox = false,
            ClientSize = new System.Drawing.Size(840, 440),
            Font = Font
        }) {
            var desc = new Label { Dock = DockStyle.Top, Height = 128, Padding = new Padding(12) };
            var box = new TextBox {
                Multiline = true, ReadOnly = true, Dock = DockStyle.Fill,
                ScrollBars = ScrollBars.Both, WordWrap = false
            };
            Action refresh = () => {
                NoteMemory();
                var live = ActiveEmulatorInfo();
                string activeLine = live == null
                    ? "当前未运行 3DS 原生模拟器。六代预设：" + GraphicsProbe.ApiLabel(GetGraphicsApi(6)) + "，七代预设：" + GraphicsProbe.ApiLabel(GetGraphicsApi(7))
                    : "当前运行：第" + ((int)live["generation"] == 6 ? "六" : "七") + "世代 · 实际渲染 " + (live["actualApiName"] as string ?? "") +
                      (string.IsNullOrEmpty(live["actualGpu"] as string) ? "" : " (" + live["actualGpu"] + ")") +
                      " · 分辨率 " + live["resolution"] + "x · 启动耗时 " + live["bootMs"] + " ms";
                ulong phys, commit;
                string pressure = ReadMemory(out phys, out commit) && (phys < 800 || commit < 1400)
                    ? "  【警告：系统可用内存偏低，自动化将优先保护进度并自动暂停】" : "";
                desc.Text =
                    "当前性能模式：" + profileNames[ModeValue] + "\n" +
                    activeLine + "\n" +
                    StatusSummaryLine() + pressure + "\n" +
                    "说明：六代与七代均使用原生 Azahar Qt 独立窗口，渲染接口与性能模式相互独立。下方每 5 秒采样一次。";
                var rows = readings.ToArray();
                Array.Reverse(rows);
                box.Lines = rows;
            };
            refresh();
            var liveTimer = new Timer { Interval = 2000 };
            liveTimer.Tick += (s, e) => { if (!pane.IsDisposed) refresh(); };
            pane.FormClosed += (s, e) => liveTimer.Dispose();
            liveTimer.Start();
            pane.Controls.Add(box);
            pane.Controls.Add(desc);
            pane.ShowDialog(this);
        }
    }

    // Coalesce only invalidations of the legacy DS game surface (Gen 4/5).
    // Gen 6/7 run in native Azahar Qt windows and are unaffected.
    sealed class PaintBudget : IMessageFilter, IDisposable {
        [DllImport("user32.dll")] static extern bool ValidateRect(IntPtr window, IntPtr rect);
        readonly Timer tail = new Timer();
        readonly WeakReference surface = new WeakReference(null);
        Control last { get { return surface.Target as Control; } set { surface.Target = value; } }
        long next;
        int period;
        internal PaintBudget() { tail.Tick += (s, e) => Flush(); }
        internal void SetMode(int mode) { Flush(); last = null; period = mode >= 3 ? 100 : mode == 2 ? 67 : mode == 1 ? 34 : 0; next = 0; }
        void Flush() {
            tail.Stop();
            var c = last;
            if (c != null && c.IsHandleCreated && !c.IsDisposed) c.Invalidate();
        }
        public bool PreFilterMessage(ref Message m) {
            if (period == 0 || m.Msg != 0x000f) return false;
            var c = Control.FromHandle(m.HWnd);
            if (c == null || c.IsDisposed) return false;
            if (last != c) {
                string name = c.GetType().Name;
                if (name != "DSView" && name != "GameScreen") return false;
                var form = c.FindForm();
                if (form == null || form.Name != "GameWindow") return false;
                if (tail.Enabled) Flush();
                last = c; next = 0;
            }
            long now = clock.ElapsedMilliseconds;
            if (now >= next) { tail.Stop(); next = now + period; return false; }
            if (!ValidateRect(m.HWnd, IntPtr.Zero)) return false;
            if (!tail.Enabled) { tail.Interval = (int)(next - now); tail.Start(); }
            return true;
        }
        public void Dispose() { tail.Dispose(); last = null; }
    }
}
