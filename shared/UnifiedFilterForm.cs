using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

// Unified Filter Popup Dialog shared across Gen 3-7:
// - 5x5 equal-width/height centered Nature grid + standalone "不限" button
// - Aligned 6-IV min/max rows
// - Clearly partitioned Shiny ("仅闪光", default checked), Gender, Ability, Species, Range, optional Hidden Power
internal sealed class UnifiedFilterForm : Form {
    public sealed class Spec {
        public bool OnlyShiny = true;
        public bool ShinyLocked = false;
        public int ShinyMode = 1; // 0=不限, 1=仅闪光, 2=星闪, 3=方闪 (when ShowShinyMode)
        public bool ShowShinyMode = false;
        public bool ShowSpecies = true;
        public string[] SpeciesOptions = { "不限" };
        public int SpeciesIndex = 0;
        public bool ShowGender = true;
        public string[] GenderOptions = { "不限", "雄性 ♂", "雌性 ♀" };
        public int GenderIndex = 0;
        public bool ShowAbility = true;
        public string[] AbilityOptions = { "不限", "特性 1", "特性 2", "隐藏特性" };
        public int AbilityIndex = 0;
        public bool ShowRange = true;
        public int MinAdvance = 0;
        public int MaxAdvance = 100000;
        public bool ShowHiddenPower = false;
        public string[] HiddenPowerOptions = { "不限", "格斗", "飞行", "毒", "地面", "岩石", "虫", "幽灵", "钢", "火", "水", "草", "电", "超能力", "冰", "龙", "恶" };
        public int HiddenPowerIndex = 0;
        public int[] IvMin = { 0, 0, 0, 0, 0, 0 }; // HP, Atk, Def, SpA, SpD, Spe
        public int[] IvMax = { 31, 31, 31, 31, 31, 31 };
        public bool[] Natures = new bool[25]; // all false == 不限
    }

    static readonly string[] NatureNames = {
        "勤奋","怕寂寞","勇敢","固执","顽皮",
        "大胆","坦率","悠闲","淘气","乐天",
        "胆小","急躁","认真","爽朗","天真",
        "内敛","慢吞吞","冷静","害羞","马虎",
        "温和","温顺","自大","慎重","浮躁"
    };
    static readonly string[] StatNames = { "HP", "攻击", "防御", "特攻", "特防", "速度" };

    readonly Spec spec;
    readonly CheckBox chkShiny;
    readonly ComboBox cbShinyMode, cbSpecies, cbGender, cbAbility, cbHP;
    readonly NumericUpDown numMinAdv, numMaxAdv;
    readonly NumericUpDown[] numLo = new NumericUpDown[6];
    readonly NumericUpDown[] numHi = new NumericUpDown[6];
    readonly Button btnNatureAny;
    readonly Button[] natureBtns = new Button[25];

    static Font F(float px, bool bold = false) {
        return new Font("Microsoft YaHei UI", px, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
    }

    public UnifiedFilterForm(Spec initial, string title = "筛选条件") {
        spec = initial ?? new Spec();
        if (spec.IvMin == null || spec.IvMin.Length != 6) spec.IvMin = new int[6];
        if (spec.IvMax == null || spec.IvMax.Length != 6) spec.IvMax = new[] { 31, 31, 31, 31, 31, 31 };
        if (spec.Natures == null || spec.Natures.Length != 25) spec.Natures = new bool[25];

        Text = title;
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(246, 246, 245);
        Font = F(13);
        ClientSize = new Size(640, 616);

        // Card 1: Basic attributes (Shiny, Species, Gender, Ability, Range, HP)
        var card1 = MakeCard(16, 14, 608, 144, "基础筛选");
        Controls.Add(card1);

        chkShiny = new CheckBox {
            Text = spec.ShinyLocked ? "仅闪光（当前目标锁闪）" : "仅闪光",
            Checked = !spec.ShinyLocked && spec.OnlyShiny,
            Enabled = !spec.ShinyLocked,
            Font = F(13, true),
            AutoSize = true,
            Location = new Point(16, 36)
        };
        card1.Controls.Add(chkShiny);

        if (spec.ShowShinyMode) {
            cbShinyMode = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = F(13), Bounds = new Rectangle(120, 32, 110, 26) };
            cbShinyMode.Items.AddRange(new object[] { "全部", "仅闪光", "仅星闪", "仅方闪" });
            cbShinyMode.SelectedIndex = spec.ShinyLocked ? 0 : Math.Max(0, Math.Min(3, spec.ShinyMode));
            cbShinyMode.Enabled = !spec.ShinyLocked;
            cbShinyMode.SelectedIndexChanged += (s, e) => { chkShiny.Checked = cbShinyMode.SelectedIndex > 0; };
            card1.Controls.Add(cbShinyMode);
        }

        if (spec.ShowRange) {
            AddLbl(card1, "搜索范围", 268, 36, 66);
            numMinAdv = new NumericUpDown { Minimum = 0, Maximum = 10000000, Value = Math.Max(0, Math.Min(10000000, spec.MinAdvance)), Bounds = new Rectangle(338, 33, 108, 25), Font = F(13) };
            AddLbl(card1, "至", 452, 36, 20);
            numMaxAdv = new NumericUpDown { Minimum = 0, Maximum = 10000000, Value = Math.Max(0, Math.Min(10000000, spec.MaxAdvance)), Bounds = new Rectangle(476, 33, 114, 25), Font = F(13) };
            card1.Controls.Add(numMinAdv);
            card1.Controls.Add(numMaxAdv);
        }

        AddLbl(card1, "宝可梦种类", 16, 74, 74);
        cbSpecies = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = F(13), Bounds = new Rectangle(94, 70, 160, 26), Enabled = spec.ShowSpecies };
        cbSpecies.Items.AddRange((spec.SpeciesOptions ?? new[] { "不限" }).Cast<object>().ToArray());
        cbSpecies.SelectedIndex = Math.Max(0, Math.Min(cbSpecies.Items.Count - 1, spec.SpeciesIndex));
        card1.Controls.Add(cbSpecies);

        AddLbl(card1, "性别", 274, 74, 38);
        cbGender = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = F(13), Bounds = new Rectangle(318, 70, 114, 26), Enabled = spec.ShowGender };
        cbGender.Items.AddRange((spec.GenderOptions ?? new[] { "不限" }).Cast<object>().ToArray());
        cbGender.SelectedIndex = Math.Max(0, Math.Min(cbGender.Items.Count - 1, spec.GenderIndex));
        card1.Controls.Add(cbGender);

        AddLbl(card1, "特性", 446, 74, 38);
        cbAbility = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = F(13), Bounds = new Rectangle(488, 70, 102, 26), Enabled = spec.ShowAbility };
        cbAbility.Items.AddRange((spec.AbilityOptions ?? new[] { "不限" }).Cast<object>().ToArray());
        cbAbility.SelectedIndex = Math.Max(0, Math.Min(cbAbility.Items.Count - 1, spec.AbilityIndex));
        card1.Controls.Add(cbAbility);

        if (spec.ShowHiddenPower) {
            AddLbl(card1, "觉醒力量", 16, 110, 74);
            cbHP = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = F(13), Bounds = new Rectangle(94, 106, 160, 26) };
            cbHP.Items.AddRange((spec.HiddenPowerOptions ?? new[] { "不限" }).Cast<object>().ToArray());
            cbHP.SelectedIndex = Math.Max(0, Math.Min(cbHP.Items.Count - 1, spec.HiddenPowerIndex));
            card1.Controls.Add(cbHP);
        }

        // Card 2: Aligned 6-IV grid (2 rows x 3 cols, perfectly aligned)
        var card2 = MakeCard(16, 168, 608, 128, "六项个体值（0 – 31）");
        Controls.Add(card2);

        var btn6V = MakeMiniBtn("一键 6V", 446, 8, 68, 24);
        btn6V.Click += (s, e) => { for (int i = 0; i < 6; i++) { numLo[i].Value = 31; numHi[i].Value = 31; } };
        var btnIvReset = MakeMiniBtn("重置个体", 522, 8, 70, 24);
        btnIvReset.Click += (s, e) => { for (int i = 0; i < 6; i++) { numLo[i].Value = 0; numHi[i].Value = 31; } };
        card2.Controls.Add(btn6V);
        card2.Controls.Add(btnIvReset);

        for (int i = 0; i < 6; i++) {
            int col = i % 3, row = i / 3;
            int x = 16 + col * 196;
            int y = 46 + row * 38;
            AddLbl(card2, StatNames[i], x, y + 3, 40);
            numLo[i] = new NumericUpDown { Minimum = 0, Maximum = 31, Value = Math.Max(0, Math.Min(31, spec.IvMin[i])), Bounds = new Rectangle(x + 44, y, 56, 26), Font = F(13), TextAlign = HorizontalAlignment.Center };
            AddLbl(card2, "–", x + 104, y + 3, 14);
            numHi[i] = new NumericUpDown { Minimum = 0, Maximum = 31, Value = Math.Max(0, Math.Min(31, spec.IvMax[i])), Bounds = new Rectangle(x + 120, y, 56, 26), Font = F(13), TextAlign = HorizontalAlignment.Center };
            int idx = i;
            numLo[idx].ValueChanged += (s, e) => { if (numLo[idx].Value > numHi[idx].Value) numHi[idx].Value = numLo[idx].Value; };
            numHi[idx].ValueChanged += (s, e) => { if (numHi[idx].Value < numLo[idx].Value) numLo[idx].Value = numHi[idx].Value; };
            card2.Controls.Add(numLo[i]);
            card2.Controls.Add(numHi[i]);
        }

        // Card 3: 5x5 Equal-Width/Height Centered Nature Grid + Standalone "不限"
        var card3 = MakeCard(16, 306, 608, 246, "性格筛选（5×5 网格，可多选）");
        Controls.Add(card3);

        btnNatureAny = new Button {
            Text = "不限",
            FlatStyle = FlatStyle.Flat,
            Font = F(13, true),
            Bounds = new Rectangle(514, 7, 78, 26),
            Cursor = Cursors.Hand
        };
        btnNatureAny.FlatAppearance.BorderSize = 1;
        btnNatureAny.Click += (s, e) => {
            for (int i = 0; i < 25; i++) spec.Natures[i] = false;
            RefreshNatureButtons();
        };
        card3.Controls.Add(btnNatureAny);

        int cellW = 108, cellH = 34, gapX = 9, gapY = 6;
        int startX = 16, startY = 42;
        for (int i = 0; i < 25; i++) {
            int r = i / 5, c = i % 5;
            int idx = i;
            var btn = natureBtns[i] = new Button {
                Text = NatureNames[i],
                FlatStyle = FlatStyle.Flat,
                Font = F(13),
                TextAlign = ContentAlignment.MiddleCenter,
                Bounds = new Rectangle(startX + c * (cellW + gapX), startY + r * (cellH + gapY), cellW, cellH),
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderSize = 1;
            btn.Click += (s, e) => {
                spec.Natures[idx] = !spec.Natures[idx];
                RefreshNatureButtons();
            };
            card3.Controls.Add(btn);
        }
        RefreshNatureButtons();

        // Footer buttons
        var btnClear = new Button {
            Text = "恢复默认筛选",
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.White,
            ForeColor = Color.FromArgb(40, 45, 55),
            Font = F(13),
            Bounds = new Rectangle(16, 566, 118, 36),
            Cursor = Cursors.Hand
        };
        btnClear.FlatAppearance.BorderColor = Color.FromArgb(216, 219, 224);
        btnClear.Click += (s, e) => ResetAll();
        Controls.Add(btnClear);

        var btnApply = new Button {
            Text = "应用并重新筛选",
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(255, 207, 66),
            ForeColor = Color.FromArgb(30, 34, 42),
            Font = F(14, true),
            Bounds = new Rectangle(466, 566, 158, 36),
            Cursor = Cursors.Hand
        };
        btnApply.FlatAppearance.BorderColor = Color.FromArgb(232, 180, 38);
        btnApply.Click += (s, e) => { Commit(); DialogResult = DialogResult.OK; Close(); };
        Controls.Add(btnApply);

        AcceptButton = btnApply;
        // Per spec: closing the filter dialog also applies current choices immediately!
        FormClosing += (s, e) => { Commit(); };
    }

    static Panel MakeCard(int x, int y, int w, int h, string title) {
        var p = new Panel {
            Bounds = new Rectangle(x, y, w, h),
            BackColor = Color.White
        };
        p.Paint += (s, e) => {
            using (var pen = new Pen(Color.FromArgb(228, 230, 234)))
                e.Graphics.DrawRectangle(pen, 0, 0, p.Width - 1, p.Height - 1);
        };
        var lbl = new Label {
            Text = title,
            Font = F(13, true),
            ForeColor = Color.FromArgb(36, 40, 48),
            AutoSize = true,
            Location = new Point(16, 10)
        };
        p.Controls.Add(lbl);
        return p;
    }

    static void AddLbl(Control parent, string text, int x, int y, int w) {
        parent.Controls.Add(new Label {
            Text = text,
            Font = F(13),
            ForeColor = Color.FromArgb(80, 88, 100),
            Bounds = new Rectangle(x, y, w, 22),
            TextAlign = ContentAlignment.MiddleLeft
        });
    }

    static Button MakeMiniBtn(string text, int x, int y, int w, int h) {
        var b = new Button {
            Text = text,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(246, 246, 245),
            ForeColor = Color.FromArgb(46, 52, 62),
            Font = F(12),
            Bounds = new Rectangle(x, y, w, h),
            Cursor = Cursors.Hand
        };
        b.FlatAppearance.BorderColor = Color.FromArgb(215, 218, 224);
        return b;
    }

    void RefreshNatureButtons() {
        bool any = !spec.Natures.Any(x => x);
        btnNatureAny.BackColor = any ? Color.FromArgb(255, 207, 66) : Color.FromArgb(246, 246, 245);
        btnNatureAny.ForeColor = Color.FromArgb(30, 34, 42);
        btnNatureAny.FlatAppearance.BorderColor = any ? Color.FromArgb(228, 178, 36) : Color.FromArgb(210, 214, 220);
        for (int i = 0; i < 25; i++) {
            bool on = spec.Natures[i];
            natureBtns[i].BackColor = on ? Color.FromArgb(255, 244, 204) : Color.White;
            natureBtns[i].ForeColor = on ? Color.FromArgb(28, 32, 40) : Color.FromArgb(60, 68, 78);
            natureBtns[i].Font = F(13, on);
            natureBtns[i].FlatAppearance.BorderColor = on ? Color.FromArgb(232, 180, 38) : Color.FromArgb(222, 225, 230);
        }
    }

    void ResetAll() {
        if (!spec.ShinyLocked) {
            chkShiny.Checked = true;
            if (cbShinyMode != null) cbShinyMode.SelectedIndex = 1;
        }
        if (cbSpecies != null && cbSpecies.Items.Count > 0) cbSpecies.SelectedIndex = 0;
        if (cbGender != null && cbGender.Items.Count > 0) cbGender.SelectedIndex = 0;
        if (cbAbility != null && cbAbility.Items.Count > 0) cbAbility.SelectedIndex = 0;
        if (cbHP != null && cbHP.Items.Count > 0) cbHP.SelectedIndex = 0;
        for (int i = 0; i < 6; i++) { numLo[i].Value = 0; numHi[i].Value = 31; }
        for (int i = 0; i < 25; i++) spec.Natures[i] = false;
        RefreshNatureButtons();
    }

    void Commit() {
        spec.OnlyShiny = !spec.ShinyLocked && chkShiny.Checked;
        if (cbShinyMode != null) spec.ShinyMode = spec.ShinyLocked ? 0 : cbShinyMode.SelectedIndex;
        if (numMinAdv != null && numMaxAdv != null) {
            int lo = (int)numMinAdv.Value, hi = (int)numMaxAdv.Value;
            if (hi < lo) hi = lo;
            spec.MinAdvance = lo;
            spec.MaxAdvance = hi;
        }
        if (cbSpecies != null) spec.SpeciesIndex = Math.Max(0, cbSpecies.SelectedIndex);
        if (cbGender != null) spec.GenderIndex = Math.Max(0, cbGender.SelectedIndex);
        if (cbAbility != null) spec.AbilityIndex = Math.Max(0, cbAbility.SelectedIndex);
        if (cbHP != null) spec.HiddenPowerIndex = Math.Max(0, cbHP.SelectedIndex);
        for (int i = 0; i < 6; i++) {
            int lo = (int)numLo[i].Value, hi = (int)numHi[i].Value;
            spec.IvMin[i] = Math.Min(lo, hi);
            spec.IvMax[i] = Math.Max(lo, hi);
        }
    }
}
