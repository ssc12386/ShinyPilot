using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

internal sealed partial class ResidentHost {
    internal void ShowShinyRecords() {
        using (var dlg = new ShinyRecordForm()) {
            dlg.ShowDialog(this);
        }
    }

    sealed class ShinyRecordForm : Form {
        readonly List<ShinyArchive.ShinyEntry> allRecords;
        readonly Label lblStats;
        readonly ComboBox cbDate, cbVersion;
        readonly TextBox txtName;
        readonly ListView lv;
        readonly PictureBox pic;
        readonly Label lblDetail;
        readonly Button btnOpenBackup;

        static Font F(float px, bool bold = false) {
            return new Font("Microsoft YaHei UI", px, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
        }

        public ShinyRecordForm() {
            allRecords = ShinyArchive.LoadRecords();
            allRecords.Reverse(); // newest first

            Text = "闪光记录";
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.Sizable;
            MinimumSize = new Size(920, 560);
            ClientSize = new Size(980, 610);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.FromArgb(246, 246, 245);
            Font = F(13);

            // Top summary strip
            var topBar = new Panel { Dock = DockStyle.Top, Height = 56, BackColor = Color.White, Padding = new Padding(16, 8, 16, 8) };
            topBar.Paint += (s, e) => {
                using (var pen = new Pen(Color.FromArgb(228, 230, 234)))
                    e.Graphics.DrawLine(pen, 0, topBar.Height - 1, topBar.Width, topBar.Height - 1);
            };
            lblStats = new Label { Dock = DockStyle.Fill, Font = F(13, true), ForeColor = Color.FromArgb(34, 38, 46), TextAlign = ContentAlignment.MiddleLeft };
            topBar.Controls.Add(lblStats);
            Controls.Add(topBar);

            // Filter bar
            var filterBar = new Panel { Dock = DockStyle.Top, Height = 46, BackColor = Color.FromArgb(246, 246, 245) };
            var l1 = new Label { Text = "日期", Location = new Point(16, 13), AutoSize = true, ForeColor = Color.FromArgb(80, 88, 100) };
            cbDate = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Bounds = new Rectangle(52, 9, 132, 26), Font = F(13) };
            cbDate.Items.Add("全部日期");
            foreach (var d in allRecords.Select(r => r.Date).Where(d => !string.IsNullOrEmpty(d)).Distinct().OrderByDescending(d => d))
                cbDate.Items.Add(d);
            cbDate.SelectedIndex = 0;

            var l2 = new Label { Text = "版本", Location = new Point(200, 13), AutoSize = true, ForeColor = Color.FromArgb(80, 88, 100) };
            cbVersion = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Bounds = new Rectangle(238, 9, 148, 26), Font = F(13) };
            cbVersion.Items.Add("全部版本");
            foreach (var v in allRecords.Select(r => r.GameName).Where(v => !string.IsNullOrEmpty(v)).Distinct().OrderBy(v => v))
                cbVersion.Items.Add(v);
            cbVersion.SelectedIndex = 0;

            var l3 = new Label { Text = "名称", Location = new Point(402, 13), AutoSize = true, ForeColor = Color.FromArgb(80, 88, 100) };
            txtName = new TextBox { Bounds = new Rectangle(440, 10, 160, 25), Font = F(13) };

            var btnReset = new Button {
                Text = "清除筛选", FlatStyle = FlatStyle.Flat, BackColor = Color.White,
                Bounds = new Rectangle(614, 9, 86, 27), Font = F(12), Cursor = Cursors.Hand
            };
            btnReset.FlatAppearance.BorderColor = Color.FromArgb(215, 218, 224);
            btnReset.Click += (s, e) => { cbDate.SelectedIndex = 0; cbVersion.SelectedIndex = 0; txtName.Text = ""; };

            filterBar.Controls.AddRange(new Control[] { l1, cbDate, l2, cbVersion, l3, txtName, btnReset });
            Controls.Add(filterBar);

            // Split area: Left list, Right preview
            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 4, 16, 14) };
            Controls.Add(body);
            body.BringToFront();

            var right = new Panel { Dock = DockStyle.Right, Width = 300, BackColor = Color.White, Padding = new Padding(12) };
            right.Paint += (s, e) => {
                using (var pen = new Pen(Color.FromArgb(228, 230, 234)))
                    e.Graphics.DrawRectangle(pen, 0, 0, right.Width - 1, right.Height - 1);
            };

            pic = new PictureBox {
                Location = new Point(12, 12), Size = new Size(276, 240),
                SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.FromArgb(24, 27, 34),
                BorderStyle = BorderStyle.FixedSingle
            };
            lblDetail = new Label {
                Location = new Point(12, 262), Size = new Size(276, 170),
                Font = F(12), ForeColor = Color.FromArgb(46, 52, 62),
                Text = "选中左侧记录可查看命中实图与关联备份状态。"
            };
            btnOpenBackup = new Button {
                Text = "定位即时备份文件", FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(255, 207, 66),
                ForeColor = Color.FromArgb(30, 34, 42), Font = F(13, true),
                Location = new Point(12, 440), Size = new Size(276, 36), Enabled = false, Cursor = Cursors.Hand
            };
            btnOpenBackup.FlatAppearance.BorderColor = Color.FromArgb(230, 178, 36);
            btnOpenBackup.Click += (s, e) => OpenSelectedBackup();

            right.Controls.AddRange(new Control[] { pic, lblDetail, btnOpenBackup });

            lv = new ListView {
                Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true,
                MultiSelect = false, HideSelection = false, BackColor = Color.White, Font = F(12)
            };
            lv.Columns.Add("命中时间", 132);
            lv.Columns.Add("版本", 86);
            lv.Columns.Add("宝可梦", 98);
            lv.Columns.Add("类型", 48);
            lv.Columns.Add("性格", 56);
            lv.Columns.Add("个体值", 122);
            lv.Columns.Add("PID", 78);
            lv.Columns.Add("备份状态", 78);
            lv.SelectedIndexChanged += (s, e) => ShowSelected();

            var spacer = new Panel { Dock = DockStyle.Right, Width = 12 };
            body.Controls.Add(lv);
            body.Controls.Add(spacer);
            body.Controls.Add(right);

            cbDate.SelectedIndexChanged += (s, e) => RefreshList();
            cbVersion.SelectedIndexChanged += (s, e) => RefreshList();
            txtName.TextChanged += (s, e) => RefreshList();

            UpdateSummary();
            RefreshList();
        }

        void UpdateSummary() {
            string today = DateTime.Now.ToString("yyyy-MM-dd");
            int todayCount = allRecords.Count(r => r.Date == today);
            int total = allRecords.Count;
            var genCounts = Enumerable.Range(3, 5).Select(g => g + "代 " + allRecords.Count(r => r.Generation == g));
            lblStats.Text = "今日命中：" + todayCount + "   |   累计命中：" + total + "   |   分世代：" + string.Join(" · ", genCounts);
        }

        void RefreshList() {
            string wantDate = cbDate.SelectedIndex > 0 ? cbDate.SelectedItem.ToString() : "";
            string wantVer = cbVersion.SelectedIndex > 0 ? cbVersion.SelectedItem.ToString() : "";
            string wantName = (txtName.Text ?? "").Trim();
            lv.BeginUpdate();
            lv.Items.Clear();
            foreach (var r in allRecords) {
                if (wantDate.Length > 0 && r.Date != wantDate) continue;
                if (wantVer.Length > 0 && r.GameName != wantVer) continue;
                if (wantName.Length > 0 && r.SpeciesName.IndexOf(wantName, StringComparison.OrdinalIgnoreCase) < 0) continue;
                bool valid = !r.BackupExpired && !string.IsNullOrEmpty(r.BackupPath) && File.Exists(r.BackupPath);
                var item = new ListViewItem(new[] {
                    r.Timestamp, r.GameName, r.SpeciesName, r.ShinyType, r.Nature, r.IVs, r.PID,
                    valid ? "有效备份" : "备份已过期"
                }) { Tag = r };
                if (!valid) item.SubItems[7].ForeColor = Color.FromArgb(160, 165, 175);
                lv.Items.Add(item);
            }
            lv.EndUpdate();
            ShowSelected();
        }

        void ShowSelected() {
            if (pic.Image != null) { var old = pic.Image; pic.Image = null; old.Dispose(); }
            if (lv.SelectedItems.Count == 0) {
                lblDetail.Text = allRecords.Count == 0
                    ? "尚无正式命中的闪光记录。\r\n\r\n仅正式命中用户选中的目标闪光时自动记录（试遇、非目标闪光及普通个体不计入）。"
                    : "选中左侧记录可查看命中实图与关联备份状态。";
                btnOpenBackup.Enabled = false;
                return;
            }
            var r = (ShinyArchive.ShinyEntry)lv.SelectedItems[0].Tag;
            if (!string.IsNullOrEmpty(r.ShotPath) && File.Exists(r.ShotPath)) {
                try {
                    using (var fs = File.OpenRead(r.ShotPath))
                    using (var img = Image.FromStream(fs))
                        pic.Image = new Bitmap(img);
                } catch { }
            }
            bool valid = !r.BackupExpired && !string.IsNullOrEmpty(r.BackupPath) && File.Exists(r.BackupPath);
            lblDetail.Text =
                r.SpeciesName + "（" + r.ShinyType + "）\r\n" +
                "版本：" + r.GameName + "（第 " + r.Generation + " 世代）\r\n" +
                "时间：" + r.Timestamp + "\r\n" +
                "性格：" + r.Nature + "\r\n" +
                "个体值：" + r.IVs + "\r\n" +
                "PID：" + r.PID + (string.IsNullOrEmpty(r.EC) ? "" : "   EC：" + r.EC) + "\r\n" +
                "备份状态：" + (valid ? "有效（位于该游戏最近 50 份保留环内）" : "备份已过期（历史记录已保留，不可恢复）");
            btnOpenBackup.Enabled = valid;
            btnOpenBackup.Text = valid ? "定位即时备份文件" : "备份已过期（已禁用）";
        }

        void OpenSelectedBackup() {
            if (lv.SelectedItems.Count == 0) return;
            var r = (ShinyArchive.ShinyEntry)lv.SelectedItems[0].Tag;
            if (r.BackupExpired || string.IsNullOrEmpty(r.BackupPath) || !File.Exists(r.BackupPath)) {
                btnOpenBackup.Enabled = false;
                return;
            }
            try { Process.Start("explorer.exe", "/select,\"" + r.BackupPath + "\""); } catch { }
        }

        protected override void Dispose(bool disposing) {
            if (disposing && pic != null && pic.Image != null) { pic.Image.Dispose(); pic.Image = null; }
            base.Dispose(disposing);
        }
    }
}
