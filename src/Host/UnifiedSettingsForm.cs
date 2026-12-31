using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal sealed partial class ResidentHost {
    internal void ShowSettingsCenter(Action taskSpecificCallback = null) {
        using (var dlg = new UnifiedSettingsForm(this, taskSpecificCallback)) {
            if (dlg.ShowDialog(this) == DialogResult.OK) {
                SyncUnifiedSettings();
                if (bench != null) bench.RefreshSafe();
            }
        }
    }

    internal void SyncUnifiedSettings() {
        var s = UnifiedSettings.Current;
        s.PublishToAppDomain();
        perfMode = s.PerfTier;
        apiGen6 = s.ApiGen6;
        apiGen7 = s.ApiGen7;
    }

    sealed class UnifiedSettingsForm : Form {
        readonly ResidentHost host;
        readonly UnifiedSettings s;
        readonly Action taskCallback;

        // Tab 1: Emulator & Perf
        readonly ComboBox cbPerf, cbSpeed, cbApi6, cbApi7;
        readonly CheckBox chkRememberBounds;
        readonly Label lblGpuProbe;

        // Tab 2: Audio & Hotkeys
        readonly CheckBox chkSound;
        readonly TrackBar tbVolume;
        readonly Label lblVolVal;
        readonly TextBox[] hkBoxes = new TextBox[6];
        readonly string[] hkLabels = { "暂停 / 继续", "单帧推进", "读取当前位置", "刷选中目标", "停止当前任务", "切换全屏" };
        readonly Dictionary<string, TextBox> padBoxes = new Dictionary<string, TextBox>();

        // Tab 3: Gen4/5 Date & Live Resource Monitor
        readonly RadioButton rbDateSys, rbDateManual;
        readonly DateTimePicker dtDate45, dtTime45;
        readonly Label lblMonitor;
        readonly Timer monTimer;

        static Font F(float px, bool bold = false) {
            return new Font("Microsoft YaHei UI", px, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
        }

        public UnifiedSettingsForm(ResidentHost owner, Action taskSpecific) {
            host = owner;
            taskCallback = taskSpecific;
            UnifiedSettings.Reload();
            s = UnifiedSettings.Current;

            Text = "Shiny Pilot 统一设置中心";
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.FromArgb(246, 246, 245);
            Font = F(13);
            ClientSize = new Size(640, 520);

            var tabs = new TabControl { Bounds = new Rectangle(14, 12, 612, 444), Font = F(13) };
            Controls.Add(tabs);

            // ========== TAB 1: 模拟器与性能 ==========
            var t1 = new TabPage("模拟器与性能") { BackColor = Color.White };
            tabs.TabPages.Add(t1);

            AddSection(t1, "性能与自动刷取", 16, 14);
            AddLbl(t1, "性能档位", 24, 46, 110);
            cbPerf = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Bounds = new Rectangle(146, 42, 200, 26), Font = F(13) };
            cbPerf.Items.AddRange(new object[] { "高性能（高效率，保留画质）", "标准（默认，速度与占用均衡）", "低占用（1x分辨率，严控内存）" });
            cbPerf.SelectedIndex = Math.Max(0, Math.Min(2, s.PerfTier));
            t1.Controls.Add(cbPerf);

            AddLbl(t1, "自动刷取倍率", 24, 84, 110);
            cbSpeed = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Bounds = new Rectangle(146, 80, 200, 26), Font = F(13) };
            cbSpeed.Items.AddRange(new object[] { "1倍", "2倍", "4倍", "8倍（推荐默认）", "不限速" });
            int spIdx = Array.IndexOf(UnifiedSettings.SpeedChoices, s.AutoSpeed);
            cbSpeed.SelectedIndex = spIdx >= 0 ? spIdx : 3;
            t1.Controls.Add(cbSpeed);
            var lblSpeedNote = new Label {
                Text = "注：仅限自动刷取阶段上限（末段自动减速校准）；手动游玩倍率请在模拟器左上角「选项 → 加速」单独设置。",
                Bounds = new Rectangle(24, 112, 550, 34), Font = F(11), ForeColor = Color.FromArgb(100, 108, 120)
            };
            t1.Controls.Add(lblSpeedNote);

            AddSection(t1, "六七代原生 Azahar 图形渲染接口（独立保存）", 16, 156);
            AddLbl(t1, "第六世代 (XY/ORAS)", 24, 188, 146);
            cbApi6 = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Bounds = new Rectangle(176, 184, 200, 26), Font = F(13) };
            cbApi6.Items.AddRange(new object[] { "自动选择（推荐）", "OpenGL", "Vulkan" });
            cbApi6.SelectedIndex = Math.Max(0, Math.Min(2, s.ApiGen6));
            t1.Controls.Add(cbApi6);

            AddLbl(t1, "第七世代 (US/UM)", 24, 224, 146);
            cbApi7 = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Bounds = new Rectangle(176, 220, 200, 26), Font = F(13) };
            cbApi7.Items.AddRange(new object[] { "自动选择（推荐）", "OpenGL", "Vulkan" });
            cbApi7.SelectedIndex = Math.Max(0, Math.Min(2, s.ApiGen7));
            t1.Controls.Add(cbApi7);

            string vkDev, vkWhy, glWhy;
            bool hasVk = GraphicsProbe.HasVulkan(out vkDev, out vkWhy);
            bool hasGl = GraphicsProbe.HasOpenGL(out glWhy);
            lblGpuProbe = new Label {
                Text = "本机检测：OpenGL " + (hasGl ? "支持" : "不可用") + "   |   Vulkan " + (hasVk ? "支持（" + vkDev + "）" : "不支持（" + vkWhy + "）") +
                    "\r\n游戏运行中修改渲染接口将在下次启动游戏时生效，不会丢失当前进度。",
                Bounds = new Rectangle(24, 256, 550, 40), Font = F(11), ForeColor = Color.FromArgb(80, 90, 105)
            };
            t1.Controls.Add(lblGpuProbe);

            AddSection(t1, "窗口行为", 16, 310);
            chkRememberBounds = new CheckBox {
                Text = "默认游戏窗口停靠在工具左侧，并记忆上次关闭时的窗口大小与位置（切屏自动防遮挡）",
                Checked = s.RememberWindowBounds,
                Bounds = new Rectangle(24, 342, 550, 26), Font = F(13)
            };
            t1.Controls.Add(chkRememberBounds);

            // ========== TAB 2: 声音与快捷键 ==========
            var t2 = new TabPage("声音与快捷键") { BackColor = Color.White };
            tabs.TabPages.Add(t2);

            AddSection(t2, "模拟器声音（自动刷取时自动静音，恢复手动时还原，不改系统音量）", 16, 12);
            chkSound = new CheckBox { Text = "开启声音", Checked = s.SoundEnabled, Bounds = new Rectangle(24, 42, 92, 26), Font = F(13) };
            tbVolume = new TrackBar { Minimum = 0, Maximum = 100, Value = s.Volume, TickFrequency = 10, Bounds = new Rectangle(126, 38, 220, 34) };
            lblVolVal = new Label { Text = s.Volume + "%", Bounds = new Rectangle(356, 44, 52, 24), Font = F(13, true) };
            tbVolume.Scroll += (o, e) => lblVolVal.Text = tbVolume.Value + "%";
            t2.Controls.AddRange(new Control[] { chkSound, tbVolume, lblVolVal });

            AddSection(t2, "工具快捷键（点击输入框按新键修改，全世代统一）", 16, 86);
            string[] hkVals = { s.KeyPause, s.KeyStep, s.KeyRead, s.KeyRun, s.KeyStop, s.KeyFullscreen };
            for (int i = 0; i < 6; i++) {
                int col = i % 2, row = i / 2;
                int x = 24 + col * 284, y = 116 + row * 34;
                AddLbl(t2, hkLabels[i], x, y + 3, 108);
                var tb = hkBoxes[i] = new TextBox {
                    Text = hkVals[i], ReadOnly = true, BackColor = Color.FromArgb(248, 249, 251),
                    Bounds = new Rectangle(x + 114, y, 136, 25), Font = F(12, true), TextAlign = HorizontalAlignment.Center
                };
                tb.KeyDown += (o, e) => {
                    e.SuppressKeyPress = true;
                    e.Handled = true;
                    if (e.KeyCode == Keys.ControlKey || e.KeyCode == Keys.ShiftKey || e.KeyCode == Keys.Menu) return;
                    tb.Text = new KeysConverter().ConvertToInvariantString(e.KeyData);
                };
                t2.Controls.Add(tb);
            }

            AddSection(t2, "游戏按键映射（键盘 → 掌机按键）", 16, 226);
            string[] padOrder = { "Up", "Down", "Left", "Right", "A", "B", "X", "Y", "L", "R", "Start", "Select" };
            string[] padCap = { "上", "下", "左", "右", "A", "B", "X", "Y", "L", "R", "Start", "Select" };
            for (int i = 0; i < padOrder.Length; i++) {
                int col = i % 4, row = i / 4;
                int x = 24 + col * 142, y = 256 + row * 36;
                AddLbl(t2, padCap[i], x, y + 3, 46);
                string curVal;
                s.GameKeys.TryGetValue(padOrder[i], out curVal);
                var pb = new TextBox {
                    Text = curVal ?? "", ReadOnly = true, BackColor = Color.FromArgb(248, 249, 251),
                    Bounds = new Rectangle(x + 48, y, 78, 25), Font = F(12), TextAlign = HorizontalAlignment.Center
                };
                pb.KeyDown += (o, e) => {
                    e.SuppressKeyPress = true;
                    e.Handled = true;
                    pb.Text = e.KeyCode.ToString();
                };
                padBoxes[padOrder[i]] = pb;
                t2.Controls.Add(pb);
            }

            // ========== TAB 3: 世代专属与监控 ==========
            var t3 = new TabPage("世代专属与资源监控") { BackColor = Color.White };
            tabs.TabPages.Add(t3);

            AddSection(t3, "第四 / 第五世代日期设置（反查自动调时保持内置，不改电脑系统时间）", 16, 14);
            rbDateSys = new RadioButton { Text = "跟随系统时间", Checked = s.DateMode45 == 0, Bounds = new Rectangle(24, 46, 130, 26), Font = F(13) };
            rbDateManual = new RadioButton { Text = "手动指定日期和时间", Checked = s.DateMode45 == 1, Bounds = new Rectangle(168, 46, 170, 26), Font = F(13) };
            DateTime initDt;
            if (!DateTime.TryParse(s.ManualDate45, out initDt) || initDt.Year < 2000 || initDt.Year > 2099) initDt = DateTime.Now;
            dtDate45 = new DateTimePicker { Format = DateTimePickerFormat.Short, Value = initDt, MinDate = new DateTime(2000, 1, 1), MaxDate = new DateTime(2099, 12, 31), Bounds = new Rectangle(24, 80, 140, 26), Font = F(13) };
            dtTime45 = new DateTimePicker { Format = DateTimePickerFormat.Time, ShowUpDown = true, Value = initDt, Bounds = new Rectangle(174, 80, 120, 26), Font = F(13) };
            Action syncDateEnabled = () => { dtDate45.Enabled = dtTime45.Enabled = rbDateManual.Checked; };
            rbDateSys.CheckedChanged += (o, e) => syncDateEnabled();
            rbDateManual.CheckedChanged += (o, e) => syncDateEnabled();
            syncDateEnabled();
            t3.Controls.AddRange(new Control[] { rbDateSys, rbDateManual, dtDate45, dtTime45 });

            if (taskCallback != null) {
                var btnTask = new Button {
                    Text = "打开当前世代专属选项…", FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(246, 246, 245),
                    Bounds = new Rectangle(320, 78, 220, 30), Font = F(12), Cursor = Cursors.Hand
                };
                btnTask.FlatAppearance.BorderColor = Color.FromArgb(215, 218, 224);
                btnTask.Click += (o, e) => { Close(); taskCallback(); };
                t3.Controls.Add(btnTask);
            }

            AddSection(t3, "实时性能与内存监控", 16, 130);
            lblMonitor = new Label {
                Bounds = new Rectangle(24, 162, 556, 228),
                BackColor = Color.FromArgb(248, 249, 251),
                BorderStyle = BorderStyle.FixedSingle,
                Padding = new Padding(12),
                Font = new Font("Consolas", 12, GraphicsUnit.Pixel),
                ForeColor = Color.FromArgb(32, 36, 44)
            };
            t3.Controls.Add(lblMonitor);

            monTimer = new Timer { Interval = 1000 };
            monTimer.Tick += (o, e) => RefreshMonitor();
            monTimer.Start();
            RefreshMonitor();

            // Footer
            var btnCancel = new Button {
                Text = "取消", FlatStyle = FlatStyle.Flat, BackColor = Color.White,
                Bounds = new Rectangle(406, 468, 96, 36), Font = F(13), Cursor = Cursors.Hand
            };
            btnCancel.FlatAppearance.BorderColor = Color.FromArgb(215, 218, 224);
            btnCancel.Click += (o, e) => { DialogResult = DialogResult.Cancel; Close(); };

            var btnSave = new Button {
                Text = "保存设置", FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(255, 207, 66),
                ForeColor = Color.FromArgb(30, 34, 42), Bounds = new Rectangle(514, 468, 112, 36),
                Font = F(14, true), Cursor = Cursors.Hand
            };
            btnSave.FlatAppearance.BorderColor = Color.FromArgb(230, 178, 36);
            btnSave.Click += (o, e) => { if (ApplyAndSave()) { DialogResult = DialogResult.OK; Close(); } };

            Controls.AddRange(new Control[] { btnCancel, btnSave });
            AcceptButton = btnSave;
            CancelButton = btnCancel;
        }

        static void AddSection(Control parent, string text, int x, int y) {
            parent.Controls.Add(new Label {
                Text = text, Location = new Point(x, y), AutoSize = true,
                Font = F(13, true), ForeColor = Color.FromArgb(32, 36, 44)
            });
        }

        static void AddLbl(Control parent, string text, int x, int y, int w) {
            parent.Controls.Add(new Label {
                Text = text, Bounds = new Rectangle(x, y, w, 22),
                Font = F(13), ForeColor = Color.FromArgb(75, 84, 96), TextAlign = ContentAlignment.MiddleLeft
            });
        }

        void RefreshMonitor() {
            if (IsDisposed) return;
            lblMonitor.Text = host.FormatResourceMonitor();
        }

        bool ApplyAndSave() {
            // Validate hotkey uniqueness
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < 6; i++) {
                string v = (hkBoxes[i].Text ?? "").Trim();
                if (v.Length == 0 || !used.Add(v)) {
                    MessageBox.Show(this, "工具快捷键存在重复或为空（" + hkLabels[i] + "），请修改后再保存。", "快捷键冲突", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return false;
                }
            }
            // Warn if manually selecting unsupported Vulkan
            string vkDev, vkWhy;
            if ((cbApi6.SelectedIndex == 2 || cbApi7.SelectedIndex == 2) && !GraphicsProbe.HasVulkan(out vkDev, out vkWhy)) {
                MessageBox.Show(this, "当前电脑不支持 Vulkan（" + vkWhy + "）。手动指定 Vulkan 时不会自动切换接口，启动游戏可能会失败。", "渲染接口提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            bool apiChanged = s.ApiGen6 != cbApi6.SelectedIndex || s.ApiGen7 != cbApi7.SelectedIndex;
            bool live3ds = ResidentHost.ActiveEmulatorInfo() != null;

            s.PerfTier = cbPerf.SelectedIndex;
            s.AutoSpeed = UnifiedSettings.SpeedChoices[Math.Max(0, Math.Min(UnifiedSettings.SpeedChoices.Length - 1, cbSpeed.SelectedIndex))];
            s.ApiGen6 = cbApi6.SelectedIndex;
            s.ApiGen7 = cbApi7.SelectedIndex;
            s.RememberWindowBounds = chkRememberBounds.Checked;
            s.SoundEnabled = chkSound.Checked;
            s.Volume = tbVolume.Value;
            s.KeyPause = hkBoxes[0].Text.Trim();
            s.KeyStep = hkBoxes[1].Text.Trim();
            s.KeyRead = hkBoxes[2].Text.Trim();
            s.KeyRun = hkBoxes[3].Text.Trim();
            s.KeyStop = hkBoxes[4].Text.Trim();
            s.KeyFullscreen = hkBoxes[5].Text.Trim();
            foreach (var kv in padBoxes) s.GameKeys[kv.Key] = kv.Value.Text.Trim();
            s.DateMode45 = rbDateManual.Checked ? 1 : 0;
            var dt = dtDate45.Value.Date + dtTime45.Value.TimeOfDay;
            s.ManualDate45 = dt.ToString("yyyy-MM-dd HH:mm:ss");
            s.Save();

            if (apiChanged && live3ds) {
                MessageBox.Show(this, "图形渲染接口设置已保存，将在下次启动游戏时生效。当前正在运行的游戏进度不受影响。", "下次启动生效", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            return true;
        }

        protected override void Dispose(bool disposing) {
            if (disposing && monTimer != null) { monTimer.Stop(); monTimer.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
