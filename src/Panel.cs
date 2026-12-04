// 圣诞桌面 XmasDesk —— 控制窗口：开关下雪 / 显示或隐藏装扮 / 选屏幕 / 各种设置；关掉 = 藏到托盘。C# 5 语法。
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace XmasDesk
{
    class ControlForm : Form
    {
        readonly App app;
        readonly Overlay ov;
        Sim S { get { return ov.Sim; } }
        readonly float dpi = 1f;
        CheckBox snowBtn, showBtn;
        bool syncing;
        FlowLayoutPanel screensBox;
        readonly List<CheckBox> screenBoxes = new List<CheckBox>();
        string screensSig = "";

        static string ScreensSignature()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var scr in Screen.AllScreens) sb.Append(scr.DeviceName).Append(scr.Primary ? "*" : "").Append(scr.Bounds.ToString()).Append('|');
            return sb.ToString();
        }

        // 屏幕列表：插拔显示器、改主屏、改分辨率后重新生成（每次打开窗口、显示设置变了都会核对一遍）
        public void RebuildScreens()
        {
            string sig = ScreensSignature();
            if (sig == screensSig) return;
            screensSig = sig;
            screensBox.SuspendLayout();
            var oldCtl = new List<Control>();
            foreach (Control c in screensBox.Controls) oldCtl.Add(c);
            screensBox.Controls.Clear(); screenBoxes.Clear();
            foreach (var c in oldCtl) c.Dispose();
            var screens = Screen.AllScreens;
            bool anyOn = false;
            foreach (var scr in screens) if (!ov.OffScreens.Contains(scr.DeviceName)) anyOn = true;
            for (int i = 0; i < screens.Length; i++)
            {
                var scr = screens[i];
                var cb = new CheckBox
                {
                    Text = "屏幕 " + (i + 1) + (scr.Primary ? "（主屏）" : "") + "   " + scr.Bounds.Width + "×" + scr.Bounds.Height,
                    AutoSize = true, Checked = anyOn ? !ov.OffScreens.Contains(scr.DeviceName) : scr.Primary, Margin = new Padding(D(14), D(2), D(3), D(2))
                };
                string dev = scr.DeviceName;
                cb.CheckedChanged += (s, e) =>
                {
                    if (syncing) return;
                    var me = (CheckBox)s;
                    bool any = false; foreach (var b in screenBoxes) if (b.Checked) any = true;
                    if (!any)
                    {
                        syncing = true; me.Checked = true; syncing = false;
                        MessageBox.Show(this, "至少要留一块屏幕。想全部藏起来，点上面的“装扮”按钮就行。", "圣诞桌面", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }
                    // 一次把所有勾选状态写进设置（拔掉的屏幕记录保留，下次插上还按原来的选择）
                    foreach (var b in screenBoxes)
                    {
                        string d = (string)b.Tag;
                        if (b.Checked) ov.OffScreens.Remove(d); else ov.OffScreens.Add(d);
                    }
                    ov.ApplyScreens(); app.Save();
                };
                cb.Tag = dev;
                screenBoxes.Add(cb); screensBox.Controls.Add(cb);
            }
            screensBox.ResumeLayout(true);
        }

        int D(float v) { return (int)Math.Round(v * dpi); }

        static readonly Color SnowOn = Color.FromArgb(28, 128, 76), ShowOn = Color.FromArgb(192, 34, 46), OffColor = Color.FromArgb(226, 226, 230);
        static readonly Color Paper = Color.FromArgb(252, 248, 242), Berry = Color.FromArgb(168, 28, 40), Pine = Color.FromArgb(24, 104, 64);
        XmasBanner banner;
        CandyStripe stripe;
        Label statsLabel, petAutoNote;
        readonly List<NumericUpDown> petNuds = new List<NumericUpDown>();
        readonly Timer statsTimer = new Timer();

        public ControlForm(App app, Icon icon)
        {
            this.app = app; ov = app.Overlay;
            using (var gr = CreateGraphics()) dpi = Math.Max(1f, gr.DpiX / 96f);
            SuspendLayout();
            Text = "圣诞桌面 · 控制窗口";
            Icon = icon;
            try { Font = new Font("Microsoft YaHei UI", 9f); } catch { }
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false; MinimizeBox = true; ShowInTaskbar = true;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(D(10));
            BackColor = Paper;

            var root = Flow(FlowDirection.TopDown);
            Controls.Add(root);

            // ---- 顶上：会动的圣诞横幅（下雪、彩灯会被鼠标拨动、圣诞树、雪橇飞过月亮）+ 拐杖糖条纹 ----
            banner = new XmasBanner(dpi) { Margin = new Padding(D(4), 0, D(4), 0) };
            stripe = new CandyStripe(dpi) { Margin = new Padding(D(4), 0, D(4), D(6)) };
            banner.Stripe = stripe;
            root.Controls.Add(banner);
            root.Controls.Add(stripe);

            // ---- 一排大按钮 ----
            var top = Flow(FlowDirection.LeftToRight);
            snowBtn = Toggle(v => app.SetSnowing(v));
            showBtn = Toggle(v => app.SetShown(v));
            top.Controls.Add(snowBtn);
            top.Controls.Add(showBtn);
            top.Controls.Add(BigButton("藏到托盘", (s, e) => HideToTray()));
            top.Controls.Add(BigButton("退出程序", (s, e) => app.AskExit()));
            root.Controls.Add(top);

            // 三列：矮一点，小屏幕笔记本（1366×768）也尽量放得下（放不下会出滚动条）
            var cols = Flow(FlowDirection.LeftToRight);
            var col1 = Flow(FlowDirection.TopDown); var col2 = Flow(FlowDirection.TopDown); var col3 = Flow(FlowDirection.TopDown);
            cols.Controls.Add(col1); cols.Controls.Add(col2); cols.Controls.Add(col3);
            root.Controls.Add(cols);

            // ---- 显示范围 ----
            var g1 = Grid();
            var rbAll = new RadioButton { Text = "盖在所有窗口上面（整个屏幕都下雪）", AutoSize = true, Checked = !ov.DesktopOnly, Margin = M() };
            var rbDesk = new RadioButton { Text = "只下在桌面上（被打开的窗口挡住）", AutoSize = true, Checked = ov.DesktopOnly, Margin = M() };
            rbDesk.CheckedChanged += (s, e) => { if (syncing) return; ov.DesktopOnly = rbDesk.Checked; ov.ApplyLayer(); app.Save(); };
            Full(g1, rbAll); Full(g1, rbDesk);
            Full(g1, Note("在哪几块屏幕上显示："));
            screensBox = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0) };
            Full(g1, screensBox);
            RebuildScreens();
            Full(g1, Check("全屏看视频、打游戏时自动隐藏", ov.AutoHideFull, v => ov.AutoHideFull = v));
            col1.Controls.Add(Group("❄ 显示范围", g1));

            // ---- 雪 ----
            var g2 = Grid();
            int[] amounts = { 80, 180, 400, 900 };
            Row(g2, "雪量", Combo(new[] { "小雪", "中雪", "大雪", "暴雪" }, Nearest(amounts, S.TargetCount), i => S.TargetCount = amounts[i]));
            Row(g2, "雪花大小", Combo(new[] { "小", "中", "大" }, S.FlakeSize, i => S.FlakeSize = i));
            Row(g2, "积雪厚度", Combo(new[] { "薄", "中", "厚" }, S.SnowDepth, i => { S.SnowDepth = i; S.ApplyDepth(); }));
            Row(g2, "风", Combo(new[] { "随机", "无风", "往左吹", "往右吹" }, Math.Max(0, Math.Min(3, S.WindMode)), i => S.WindMode = i));
            Full(g2, Check("雪会积在任务栏和窗口顶上", S.Accumulate, v => S.Accumulate = v));
            Full(g2, Check("有六角形的大雪花", S.Crystals, v => S.Crystals = v));
            Full(g2, Buttons(Btn("❄ 来一阵暴雪", (s, e) => S.StartBlizzard()), Btn("抖掉窗口上的雪", (s, e) => S.ShakeAll())));
            Full(g2, Buttons(Btn("清除全部积雪", (s, e) => S.ClearSnow())));
            col2.Controls.Add(Group("❄ 雪", g2));

            // ---- 彩灯 ----
            var g7 = Grid();
            Full(g7, Check("屏幕顶上挂彩灯", S.Lights, v => S.Lights = v));
            Full(g7, Check("窗口顶上也挂彩灯（最多 8 个窗口）", S.WinLights, v => S.WinLights = v));
            Row(g7, "灯泡大小", Combo(new[] { "小", "中", "大" }, S.LightSize, i => S.LightSize = i));
            Row(g7, "颜色", Combo(new[] { "经典", "暖光", "冰晶", "糖果" }, S.LightPalette, i => S.LightPalette = i));
            Row(g7, "闪烁", Combo(new[] { "慢呼吸", "微暖", "欢快", "派对" }, S.Twinkle, i => S.Twinkle = i));
            Full(g7, Note("鼠标划过灯泡：会变亮、左右摇晃、掉金粉"));
            col2.Controls.Add(Group("✦ 彩灯", g7));

            // ---- 装饰和惊喜 ----
            var g4 = Grid();
            Full(g4, Check("任务栏右边的圣诞树（点它会摇）", S.Tree, v => S.Tree = v));
            Full(g4, Check("圣诞老人飞过撒礼物", S.Santa, v => S.Santa = v));
            Row(g4, "圣诞老人", Combo(new[] { "很少来", "偶尔来", "常来" }, S.SantaFreq, i => S.SantaFreq = i));
            Full(g4, Check("圣诞老人来时响铃铛 ♪", S.Jingle, v => S.Jingle = v));
            Full(g4, Check("偶尔有流星划过", S.Meteors, v => S.Meteors = v));
            int[] plows = { 0, 5, 10, 30 };
            Row(g4, "铲雪车出车", Combo(new[] { "不出车", "每 5 分钟", "每 10 分钟", "每 30 分钟" }, Nearest(plows, S.PlowMinutes), i => S.PlowMinutes = plows[i]));
            Row(g4, "铲雪车样子", Combo(new[] { "随机", "经典黄", "圣诞红", "姜饼糖", "冰晶雪" }, S.PlowStyle, i => S.PlowStyle = i));
            Row(g4, "铲雪车速度", Combo(new[] { "慢", "中", "快" }, S.PlowSpeed, i => S.PlowSpeed = i));
            Full(g4, Buttons(Btn("召唤圣诞老人", (s, e) => S.CallSanta()), Btn("叫铲雪车", (s, e) => S.CallPlow())));
            Full(g4, Buttons(Btn("★ 放烟花", (s, e) => S.FireworkShow())));
            col3.Controls.Add(Group("★ 装饰和惊喜", g4));

            // ---- 小伙伴 ----
            var g3 = Grid();
            string[] petNames = { "企鹅", "北极熊", "姜饼人", "小鹿" };
            Full(g3, Check("按屏幕大小自动定数量", S.PetAuto, v => { S.PetAuto = v; S.SyncPets(); UpdatePetUi(); }));
            petAutoNote = Note("");
            Full(g3, petAutoNote);
            Row(g3, "小伙伴大小", Combo(new[] { "按分辨率自动", "小", "中", "大" }, S.PetSize, i => { S.PetSize = i; S.ApplyPetSize(); }));
            for (int k = 0; k < 4; k++)
            {
                int kind = k;
                var nud = new NumericUpDown { Minimum = 0, Maximum = 3, Value = Math.Max(0, Math.Min(3, S.PetCounts[k])), Width = D(56), Margin = M() };
                nud.ValueChanged += (s, e) => { if (syncing) return; S.PetCounts[kind] = (int)nud.Value; S.SyncPets(); app.Save(); };
                petNuds.Add(nud);
                Row(g3, petNames[k] + "（只）", nud);
            }
            Full(g3, Check("可以用鼠标玩雪、拎小伙伴", S.Play, v => S.Play = v));
            Full(g3, Buttons(Btn("☃ 堆个雪人", (s, e) => S.MakeSnowmanNow()), Btn("打碎雪球和雪人", (s, e) => S.ClearObjects())));
            col3.Controls.Add(Group("☃ 圣诞小伙伴", g3));

            // ---- 壁纸 ----
            var g5 = Grid();
            Full(g5, Buttons(
                Btn("换成圣诞壁纸", (s, e) => Tell(App.SafeRun(Wallpaper.ApplyChristmas) ? "已换成圣诞壁纸（原来的备份在 图片\\圣诞桌面-原壁纸备份）" : "没找到圣诞壁纸文件")),
                Btn("恢复原来的壁纸", (s, e) =>
                {
                    string why = ""; bool ok = false;
                    try { ok = Wallpaper.Restore(false, out why); } catch (Exception ex) { Program.Log(ex); why = "出错了，详细信息记在 error.log"; }
                    Tell(ok ? "已恢复原来的壁纸" : "没有恢复：" + why);
                })));
            col1.Controls.Add(Group("✿ 壁纸", g5));

            // ---- 其他 ----
            var g6 = Grid();
            Full(g6, Check("开机自动启动", Startup.IsOn(), v => Startup.Set(v)));
            Full(g6, Check("一直省电（降低帧率）", ov.LowPower, v => ov.LowPower = v));
            Full(g6, Check("用电池时自动省电", ov.AutoBattery, v => ov.AutoBattery = v));
            Full(g6, Buttons(Btn("玩法说明", (s, e) => App.ShowHelp())));
            col1.Controls.Add(Group("⚙ 其他", g6));

            // ---- 统计 ----
            var g8 = Grid();
            statsLabel = new Label { AutoSize = true, Margin = M(), ForeColor = Color.FromArgb(60, 60, 66) };
            Full(g8, statsLabel);
            col1.Controls.Add(Group("♪ 今年的雪", g8));

            var tip = new Label
            {
                AutoSize = true, ForeColor = Color.FromArgb(110, 90, 80), Margin = new Padding(D(4), D(6), D(4), 0),
                MaximumSize = new Size(D(980), 0),
                Text = "点右上角 ✕、最小化或“藏到托盘”都不会退出：雪花图标在屏幕右下角托盘里（可能藏在 ^ 里），双击它就能再打开这个窗口。\n" +
                       "鼠标贴着积雪左右划就能滚雪球，点一下雪球拿起来。点礼物会打开，点圣诞树会摇，点小伙伴有三种反应。"
            };
            root.Controls.Add(tip);

            ResumeLayout(true);
            // 横幅和条纹跟下面三列一样宽
            int w = Math.Max(cols.PreferredSize.Width, top.PreferredSize.Width) - D(8);
            banner.Width = w; stripe.Width = w;
            UpdatePetUi(); UpdateStats();
            SyncState();
            statsTimer.Interval = 1000;
            statsTimer.Tick += (s, e) => { if (Visible) { UpdateStats(); UpdatePetUi(); } };
            statsTimer.Start();
            VisibleChanged += (s, e) => banner.Running = Visible;
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
            FormClosed += (s, e) => { Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnDisplayChanged; statsTimer.Stop(); banner.Running = false; };
        }

        void UpdateStats()
        {
            statsLabel.Text = "堆了 " + S.StatMen + " 个雪人 · 捏/滚了 " + S.StatBalls + " 个雪球\n拆了 " + S.StatGifts + " 个礼物 · 铲雪车出动 " + S.StatPlows + " 次";
        }

        void UpdatePetUi()
        {
            var c = S.EffPetCounts();
            int total = c[0] + c[1] + c[2] + c[3];
            petAutoNote.Text = S.PetAuto ? "现在按屏幕大小一共 " + total + " 只（大屏多、小屏少）" : "自己定每种几只：";
            foreach (var n in petNuds) n.Enabled = !S.PetAuto;
        }

        void OnDisplayChanged(object sender, EventArgs e)
        {
            try { if (IsHandleCreated && !IsDisposed) BeginInvoke(new MethodInvoker(RebuildScreens)); } catch { }
        }

        // ---- 和外面（托盘菜单）同步按钮状态 ----
        public void SyncState()
        {
            if (screensBox != null) RebuildScreens();
            syncing = true;
            snowBtn.Checked = S.Snowing;
            snowBtn.Text = S.Snowing ? "❄ 下雪：开" : "❄ 下雪：关";
            snowBtn.BackColor = S.Snowing ? SnowOn : OffColor;
            snowBtn.ForeColor = S.Snowing ? Color.White : Color.FromArgb(70, 70, 75);
            showBtn.Checked = !ov.Paused;
            showBtn.Text = ov.Paused ? "✨ 装扮：已隐藏" : "✨ 装扮：显示中";
            showBtn.BackColor = ov.Paused ? OffColor : ShowOn;
            showBtn.ForeColor = ov.Paused ? Color.FromArgb(70, 70, 75) : Color.White;
            snowBtn.FlatAppearance.CheckedBackColor = snowBtn.BackColor;   // 按下状态也用同一个颜色（不然 Flat 按钮会自己变浅蓝）
            showBtn.FlatAppearance.CheckedBackColor = showBtn.BackColor;
            syncing = false;
        }

        void HideToTray() { Hide(); app.PanelHidden(); }

        // 屏幕太小放不下：改成可以滚动
        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            var wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            if (Width > wa.Width || Height > wa.Height)
            {
                AutoSize = false; AutoScroll = true;
                FormBorderStyle = FormBorderStyle.Sizable;
                Size = new Size(Math.Min(Width, wa.Width), Math.Min(Height, wa.Height));
                Location = new Point(wa.Left + (wa.Width - Width) / 2, wa.Top + (wa.Height - Height) / 2);
            }
        }

        void Tell(string text) { MessageBox.Show(this, text, "圣诞桌面", MessageBoxButtons.OK, MessageBoxIcon.Information); }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // 点 ✕ 只是藏起来；退出程序要点“退出程序”
            if (!app.Exiting && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; HideToTray(); return; }
            base.OnFormClosing(e);
        }

        protected override void WndProc(ref Message m)
        {
            // 最小化 = 藏到托盘
            if (m.Msg == 0x0112 && ((int)m.WParam & 0xFFF0) == 0xF020) { HideToTray(); return; }
            base.WndProc(ref m);
        }

        // ---------- 搭界面的小工具 ----------
        Padding M() { return new Padding(D(3), D(3), D(3), D(3)); }

        FlowLayoutPanel Flow(FlowDirection dir)
        {
            return new FlowLayoutPanel
            {
                FlowDirection = dir, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0), Padding = new Padding(0)
            };
        }

        TableLayoutPanel Grid()
        {
            var t = new TableLayoutPanel
            {
                ColumnCount = 2, RowCount = 0, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                GrowStyle = TableLayoutPanelGrowStyle.AddRows, Margin = new Padding(0), Padding = new Padding(0)
            };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            return t;
        }

        void Row(TableLayoutPanel t, string label, Control c)
        {
            int r = t.RowCount++;
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var l = new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(D(3), D(6), D(10), D(3)) };
            t.Controls.Add(l, 0, r);
            c.Anchor = AnchorStyles.Left;
            t.Controls.Add(c, 1, r);
        }

        void Full(TableLayoutPanel t, Control c)
        {
            int r = t.RowCount++;
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            c.Anchor = AnchorStyles.Left;
            t.Controls.Add(c, 0, r);
            t.SetColumnSpan(c, 2);
        }

        GroupBox Group(string title, Control content)
        {
            var gb = new GroupBox
            {
                Text = title, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(D(8), D(6), D(8), D(6)), Margin = new Padding(D(4)),
                MinimumSize = new Size(D(300), 0),
                BackColor = Color.White, ForeColor = Berry, Font = new Font(Font, FontStyle.Bold)
            };
            content.Dock = DockStyle.Fill;
            content.Font = Font; content.ForeColor = Color.FromArgb(40, 40, 46);
            gb.Controls.Add(content);
            return gb;
        }

        Label Note(string text) { return new Label { Text = text, AutoSize = true, ForeColor = Color.DimGray, Margin = new Padding(D(3), D(8), D(3), D(1)) }; }

        CheckBox Check(string text, bool on, Action<bool> set)
        {
            var cb = new CheckBox { Text = text, AutoSize = true, Checked = on, Margin = M() };
            cb.CheckedChanged += (s, e) => { if (syncing) return; set(cb.Checked); app.Save(); };
            return cb;
        }

        ComboBox Combo(string[] items, int index, Action<int> set)
        {
            var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = D(120), Margin = M() };
            c.Items.AddRange(items);
            c.SelectedIndex = Math.Max(0, Math.Min(items.Length - 1, index));
            c.SelectedIndexChanged += (s, e) => { if (syncing || c.SelectedIndex < 0) return; set(c.SelectedIndex); app.Save(); };
            return c;
        }

        Button Btn(string text, EventHandler click)
        {
            var b = new Button { Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(D(6), D(2), D(6), D(2)), Margin = M(), UseVisualStyleBackColor = true };
            b.Click += click;
            return b;
        }

        Button BigButton(string text, EventHandler click)
        {
            var b = Btn(text, click);
            b.MinimumSize = new Size(D(110), D(40));
            b.FlatStyle = FlatStyle.Flat; b.UseVisualStyleBackColor = false;
            b.BackColor = Color.White; b.ForeColor = Pine;
            b.FlatAppearance.BorderColor = Color.FromArgb(214, 170, 60);
            b.FlatAppearance.MouseOverBackColor = Color.FromArgb(255, 246, 220);
            return b;
        }

        CheckBox Toggle(Action<bool> set)
        {
            var cb = new CheckBox
            {
                Appearance = Appearance.Button, AutoSize = true, MinimumSize = new Size(D(150), D(40)),
                TextAlign = ContentAlignment.MiddleCenter, FlatStyle = FlatStyle.Flat, Margin = M(),
                Font = new Font(Font.FontFamily, 10.5f, FontStyle.Bold), Padding = new Padding(D(6), 0, D(6), 0)
            };
            cb.FlatAppearance.BorderColor = Color.FromArgb(214, 170, 60);
            cb.FlatAppearance.BorderSize = 2;
            cb.CheckedChanged += (s, e) => { if (syncing) return; set(cb.Checked); };
            return cb;
        }

        FlowLayoutPanel Buttons(params Button[] bs)
        {
            var f = Flow(FlowDirection.LeftToRight);
            f.Margin = new Padding(0, D(4), 0, 0);
            f.Controls.AddRange(bs);
            return f;
        }

        static int Nearest(int[] values, int v)
        {
            int best = 0;
            for (int i = 1; i < values.Length; i++) if (Math.Abs(values[i] - v) < Math.Abs(values[best] - v)) best = i;
            return best;
        }
    }

    // ---- 控制窗口顶上的圣诞横幅：夜空、星星、下雪、一串会被鼠标拨动的彩灯、月亮前飞过的雪橇、圣诞树、小雪人 ----
    // 点一下会炸出一团星星。只在控制窗口显示时才动（藏到托盘就停，不耗电）。
    class XmasBanner : Control
    {
        readonly float dpi;
        readonly Timer tm = new Timer();
        readonly Random rnd = new Random();
        float t;
        public Control Stripe;
        class Flk { public float X, Y, R, V, Ph; }
        class Spk { public float X, Y, VX, VY, Life; public Color C; }
        readonly List<Flk> flakes = new List<Flk>();
        readonly List<Spk> sparks = new List<Spk>();
        readonly List<PointF> stars = new List<PointF>();
        float[] ang = new float[0], vel = new float[0], boost = new float[0];
        Point mouse = new Point(-9999, -9999), prevMouse = new Point(-9999, -9999);
        float sleighX = -9999, sleighWait = 2.5f;
        static readonly Color[] bulbColors = { Color.FromArgb(240, 50, 60), Color.FromArgb(40, 200, 95), Color.FromArgb(255, 200, 45), Color.FromArgb(60, 140, 255), Color.FromArgb(255, 130, 40) };

        int D(float v) { return (int)Math.Round(v * dpi); }

        public XmasBanner(float dpi)
        {
            this.dpi = dpi;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Height = D(104); Width = D(900);
            Cursor = Cursors.Hand;
            tm.Interval = 33;
            tm.Tick += (s, e) => Step();
            for (int i = 0; i < 70; i++) flakes.Add(NewFlake(true));
            for (int i = 0; i < 40; i++) stars.Add(new PointF((float)rnd.NextDouble(), (float)rnd.NextDouble() * 0.6f));
        }

        public bool Running
        {
            set { if (value) { if (!tm.Enabled) tm.Start(); } else tm.Stop(); }
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); tm.Start(); }
        protected override void Dispose(bool disposing) { if (disposing) tm.Dispose(); base.Dispose(disposing); }

        Flk NewFlake(bool anywhere)
        {
            var f = new Flk();
            f.X = (float)rnd.NextDouble() * Math.Max(100, Width);
            f.Y = anywhere ? (float)rnd.NextDouble() * Height : -4;
            f.R = (0.8f + (float)rnd.NextDouble() * 1.8f) * dpi;
            f.V = (0.35f + f.R / dpi * 0.25f) * dpi;
            f.Ph = (float)(rnd.NextDouble() * 6.28);
            return f;
        }

        void Step()
        {
            var form = FindForm();
            if (form == null || !form.Visible || form.WindowState == FormWindowState.Minimized) return;
            t += 0.033f;
            foreach (var f in flakes)
            {
                f.Ph += 0.04f; f.Y += f.V; f.X += (float)Math.Sin(f.Ph) * 0.35f * dpi;
                if (f.Y > Height + 4) { var n = NewFlake(false); f.X = n.X; f.Y = n.Y; f.R = n.R; f.V = n.V; }
            }
            for (int i = sparks.Count - 1; i >= 0; i--)
            {
                var s = sparks[i];
                s.X += s.VX; s.Y += s.VY; s.VY += 0.12f * dpi; s.VX *= 0.97f; s.Life -= 0.033f;
                if (s.Life <= 0) sparks.RemoveAt(i);
            }
            // 彩灯：鼠标划过就顺着方向晃、变亮（和桌面上的一样）
            int nb = BulbCount();
            if (ang.Length != nb) { ang = new float[nb]; vel = new float[nb]; boost = new float[nb]; }
            float mvx = mouse.X - prevMouse.X, mvy = mouse.Y - prevMouse.Y;
            bool moved = prevMouse.X > -9000 && mouse.X > -9000 && (Math.Abs(mvx) + Math.Abs(mvy)) > 0.5f;
            for (int i = 0; i < nb; i++)
            {
                PointF p = BulbPivot(i);
                float cx = p.X + (float)Math.Sin(ang[i]) * D(8), cy = p.Y + D(8);
                if (moved && Math.Abs(mouse.X - cx) < D(13) && Math.Abs(mouse.Y - cy) < D(14) && boost[i] < 0.7f)
                {
                    vel[i] += Math.Sign(mvx == 0 ? 1 : mvx) * 4.5f; boost[i] = 1;
                    Burst(cx, cy, 3, bulbColors[i % bulbColors.Length], 0.6f);
                }
                vel[i] += (-36f * ang[i] - 2.4f * vel[i]) * 0.033f;
                ang[i] = Math.Max(-0.9f, Math.Min(0.9f, ang[i] + vel[i] * 0.033f));
                boost[i] = Math.Max(0, boost[i] - 1.65f * 0.033f);
            }
            prevMouse = mouse;
            // 雪橇：每隔一会儿从左往右飞过月亮
            if (sleighX < -9000) { sleighWait -= 0.033f; if (sleighWait <= 0) sleighX = -D(120); }
            else { sleighX += 2.2f * dpi; if (sleighX > Width + D(120)) { sleighX = -9999; sleighWait = 9 + (float)rnd.NextDouble() * 8; } }
            Invalidate();
            if (Stripe != null) Stripe.Invalidate();
        }

        int BulbCount() { int swags = Math.Max(1, (int)Math.Round((Width - D(16)) / (float)D(74))); return swags * 3; }
        PointF BulbPivot(int i)
        {
            int swags = BulbCount() / 3;
            float sw = (Width - D(16)) / (float)swags;
            int s = i / 3, j = i % 3;
            float u = (j + 0.5f) / 3f;
            return new PointF(D(8) + sw * (s + u), D(2) + D(11) * (float)Math.Sin(Math.PI * u));
        }

        void Burst(float x, float y, int n, Color c, float life)
        {
            for (int i = 0; i < n && sparks.Count < 300; i++)
            {
                double a = rnd.NextDouble() * Math.PI * 2; float sp = (1 + (float)rnd.NextDouble() * 3) * dpi;
                var s = new Spk(); s.X = x; s.Y = y; s.VX = (float)Math.Cos(a) * sp; s.VY = (float)Math.Sin(a) * sp - 1.5f * dpi;
                s.Life = life * (0.6f + (float)rnd.NextDouble() * 0.6f); s.C = c;
                sparks.Add(s);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); mouse = e.Location; }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); mouse = new Point(-9999, -9999); prevMouse = mouse; }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            for (int k = 0; k < 4; k++) Burst(e.X, e.Y, 8, bulbColors[rnd.Next(bulbColors.Length)], 1.1f);
            for (int i = 0; i < 12; i++) { var f = NewFlake(false); f.X = e.X + (float)(rnd.NextDouble() - 0.5) * D(40); f.Y = e.Y; flakes.Add(f); }
            while (flakes.Count > 140) flakes.RemoveAt(0);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int W = Width, H = Height;
            using (var bg = new LinearGradientBrush(new Rectangle(0, 0, W, H), Color.FromArgb(14, 26, 60), Color.FromArgb(22, 74, 70), 90f))
                g.FillRectangle(bg, 0, 0, W, H);
            // 星星
            for (int i = 0; i < stars.Count; i++)
            {
                float a = 0.35f + 0.65f * (0.5f + 0.5f * (float)Math.Sin(t * 1.7 + i * 2.3));
                using (var b = new SolidBrush(Color.FromArgb((int)(200 * a), 255, 250, 220)))
                    g.FillEllipse(b, stars[i].X * W, stars[i].Y * H, 1.6f * dpi, 1.6f * dpi);
            }
            // 月亮
            float mx = W - D(230), my = D(36), mr = D(17);
            using (var b = new SolidBrush(Color.FromArgb(40, 255, 245, 200))) g.FillEllipse(b, mx - mr * 1.8f, my - mr * 1.8f, mr * 3.6f, mr * 3.6f);
            using (var b = new SolidBrush(Color.FromArgb(255, 250, 238, 190))) g.FillEllipse(b, mx - mr, my - mr, mr * 2, mr * 2);
            using (var b = new SolidBrush(Color.FromArgb(60, 210, 195, 140))) { g.FillEllipse(b, mx - mr * 0.4f, my - mr * 0.2f, mr * 0.5f, mr * 0.5f); g.FillEllipse(b, mx + mr * 0.2f, my + mr * 0.3f, mr * 0.35f, mr * 0.35f); }
            // 雪橇（剪影）
            if (sleighX > -9000) DrawSleigh(g, sleighX, D(44) + (float)Math.Sin(t * 2) * D(4));
            // 雪地 + 圣诞树 + 小雪人
            var hill = new List<PointF>();
            for (int x = 0; x <= W + 8; x += 8) hill.Add(new PointF(x, H - D(13) - (float)(Math.Sin(x * 0.012) * 4 + Math.Sin(x * 0.031 + 1) * 2) * dpi));
            hill.Add(new PointF(W, H)); hill.Add(new PointF(0, H));
            using (var b = new SolidBrush(Color.FromArgb(245, 250, 255))) g.FillPolygon(b, hill.ToArray());
            DrawTree(g, W - D(56), H - D(12));
            DrawSnowman(g, W - D(128), H - D(12));
            // 标题
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            using (var f1 = new Font("Microsoft YaHei UI", 20f, FontStyle.Bold))
            using (var f2 = new Font("Microsoft YaHei UI", 9.5f))
            {
                float tx = D(22), ty = D(20);
                using (var sh = new SolidBrush(Color.FromArgb(150, 170, 20, 30))) g.DrawString("圣诞桌面", f1, sh, tx + 2 * dpi, ty + 2 * dpi);
                using (var wb = new SolidBrush(Color.White)) g.DrawString("圣诞桌面", f1, wb, tx, ty);
                var sz = g.MeasureString("圣诞桌面", f1);
                // 标题旁边一颗闪闪的星
                float sp = 0.6f + 0.4f * (float)Math.Sin(t * 3);
                DrawStar(g, tx + sz.Width + D(8), ty + D(12), D(7) * sp + D(2), Color.FromArgb(255, 255, 214, 90));
                using (var cb = new SolidBrush(Color.FromArgb(225, 255, 236, 200))) g.DrawString("Merry Christmas · 让桌面下一场雪", f2, cb, tx + 2, ty + sz.Height - D(2));
            }
            // 雪花
            foreach (var f in flakes)
                using (var b = new SolidBrush(Color.FromArgb(220, 255, 255, 255))) g.FillEllipse(b, f.X - f.R, f.Y - f.R, f.R * 2, f.R * 2);
            // 彩灯
            DrawLights(g);
            foreach (var s in sparks)
                using (var b = new SolidBrush(Color.FromArgb((int)(255 * Math.Max(0, Math.Min(1, s.Life * 1.5f))), s.C))) g.FillEllipse(b, s.X - 1.6f * dpi, s.Y - 1.6f * dpi, 3.2f * dpi, 3.2f * dpi);
        }

        void DrawLights(Graphics g)
        {
            int nb = BulbCount(), swags = nb / 3;
            float sw = (Width - D(16)) / (float)swags;
            var pts = new List<PointF>();
            for (float x = D(8); x <= Width - D(8) + 0.5f; x += 4)
            {
                float u = ((x - D(8)) % sw) / sw;
                pts.Add(new PointF(x, D(2) + D(11) * (float)Math.Sin(Math.PI * u)));
            }
            using (var p = new Pen(Color.FromArgb(255, 20, 80, 45), 1.4f * dpi)) if (pts.Count > 1) g.DrawLines(p, pts.ToArray());
            for (int i = 0; i < nb && i < ang.Length; i++)
            {
                var pv = BulbPivot(i);
                Color c = bulbColors[i % bulbColors.Length];
                float lit = 0.6f + 0.4f * (float)Math.Sin(t * 2.6 + i * 1.3) + boost[i] * 0.6f;
                lit = Math.Max(0.3f, Math.Min(1.4f, lit));
                var st = g.Save();
                g.TranslateTransform(pv.X, pv.Y);
                g.RotateTransform(-ang[i] * 57.3f);
                float k = dpi * (1 + 0.25f * boost[i]);
                using (var b = new SolidBrush(Color.FromArgb((int)(Math.Min(1, lit) * (70 + 80 * boost[i])), c))) g.FillEllipse(b, -8 * k, 1 * k, 16 * k, 16 * k);
                using (var b = new SolidBrush(Color.FromArgb(255, 200, 165, 70))) g.FillRectangle(b, -2.2f * k, 0, 4.4f * k, 3.4f * k);
                float dim = Math.Min(1, 0.5f + 0.5f * lit);
                using (var b = new SolidBrush(Color.FromArgb(255, (int)(c.R * dim), (int)(c.G * dim), (int)(c.B * dim)))) g.FillEllipse(b, -3.4f * k, 3f * k, 6.8f * k, 9f * k);
                using (var b = new SolidBrush(Color.FromArgb(210, 255, 255, 255))) g.FillEllipse(b, -2f * k, 4.6f * k, 1.6f * k, 2.6f * k);
                g.Restore(st);
            }
        }

        void DrawTree(Graphics g, float x, float by)
        {
            float k = dpi;
            using (var b = new SolidBrush(Color.FromArgb(110, 70, 40))) g.FillRectangle(b, x - 4 * k, by - 10 * k, 8 * k, 10 * k);
            float[] tw = { 28, 22, 16 }, ty = { -8, -28, -46 }, th = { 26, 24, 22 };
            using (var dk = new SolidBrush(Color.FromArgb(22, 110, 55)))
            using (var sn = new SolidBrush(Color.FromArgb(250, 252, 255)))
                for (int i = 0; i < 3; i++)
                {
                    g.FillPolygon(dk, new[] { new PointF(x - tw[i] * k, by + ty[i] * k), new PointF(x + tw[i] * k, by + ty[i] * k), new PointF(x, by + (ty[i] - th[i]) * k) });
                    g.FillPolygon(sn, new[] { new PointF(x - tw[i] * 0.4f * k, by + (ty[i] - th[i] * 0.55f) * k), new PointF(x, by + (ty[i] - th[i] - 1) * k), new PointF(x + tw[i] * 0.4f * k, by + (ty[i] - th[i] * 0.55f) * k), new PointF(x, by + (ty[i] - th[i] * 0.45f) * k) });
                }
            float[] ox = { -16, 12, -4, 18, -10, 6, 0 }, oy = { -14, -16, -24, -10, -36, -38, -54 };
            for (int i = 0; i < ox.Length; i++)
            {
                float b2 = 0.5f + 0.5f * (float)Math.Sin(t * 3 + i * 1.9);
                Color c = bulbColors[i % bulbColors.Length];
                using (var gb = new SolidBrush(Color.FromArgb((int)(90 * b2), c))) g.FillEllipse(gb, x + (ox[i] - 5) * k, by + (oy[i] - 5) * k, 10 * k, 10 * k);
                using (var ob = new SolidBrush(c)) g.FillEllipse(ob, x + (ox[i] - 2.4f) * k, by + (oy[i] - 2.4f) * k, 4.8f * k, 4.8f * k);
            }
            float sp = 0.8f + 0.2f * (float)Math.Sin(t * 2.5);
            DrawStar(g, x, by - 72 * k, 7 * k * sp + 1 * k, Color.FromArgb(255, 255, 210, 60));
        }

        void DrawSnowman(Graphics g, float x, float by)
        {
            float k = dpi, bob = (float)Math.Abs(Math.Sin(t * 1.6)) * 1.5f * k;
            using (var w = new SolidBrush(Color.FromArgb(252, 253, 255)))
            using (var sh = new SolidBrush(Color.FromArgb(70, 150, 180, 220)))
            {
                g.FillEllipse(sh, x - 13 * k, by - 22 * k, 26 * k, 22 * k);
                g.FillEllipse(w, x - 12 * k, by - 23 * k, 24 * k, 22 * k);
                g.FillEllipse(w, x - 8.5f * k, by - 38 * k - bob, 17 * k, 16 * k);
            }
            using (var bk = new SolidBrush(Color.FromArgb(40, 40, 50)))
            {
                g.FillEllipse(bk, x - 4 * k, by - 32 * k - bob, 2.2f * k, 2.2f * k);
                g.FillEllipse(bk, x + 2 * k, by - 32 * k - bob, 2.2f * k, 2.2f * k);
                g.FillRectangle(bk, x - 8 * k, by - 42 * k - bob, 16 * k, 3 * k);
                g.FillRectangle(bk, x - 5.5f * k, by - 52 * k - bob, 11 * k, 10 * k);
            }
            using (var rb = new SolidBrush(Color.FromArgb(200, 30, 40))) g.FillRectangle(rb, x - 5.5f * k, by - 45 * k - bob, 11 * k, 2.4f * k);
            using (var ob = new SolidBrush(Color.FromArgb(245, 140, 40))) g.FillPolygon(ob, new[] { new PointF(x, by - 29.5f * k - bob), new PointF(x + 7 * k, by - 28 * k - bob), new PointF(x, by - 27 * k - bob) });
            using (var sc = new SolidBrush(Color.FromArgb(200, 30, 40))) g.FillRectangle(sc, x - 8 * k, by - 24 * k, 16 * k, 3 * k);
            // 挥手
            float wave = (float)Math.Sin(t * 4) * 0.4f;
            using (var arm = new Pen(Color.FromArgb(110, 70, 40), 1.6f * k))
                g.DrawLine(arm, x + 10 * k, by - 15 * k, x + 10 * k + (float)Math.Cos(-0.8 + wave) * 12 * k, by - 15 * k + (float)Math.Sin(-0.8 + wave) * 12 * k);
        }

        void DrawSleigh(Graphics g, float x, float y)
        {
            float k = dpi;
            using (var sil = new SolidBrush(Color.FromArgb(230, 20, 24, 40)))
            using (var rein = new Pen(Color.FromArgb(200, 20, 24, 40), 1 * k))
            {
                // 雪橇
                g.FillPolygon(sil, new[] { new PointF(x - 18 * k, y), new PointF(x - 16 * k, y - 10 * k), new PointF(x + 8 * k, y - 6 * k), new PointF(x + 14 * k, y - 11 * k), new PointF(x + 16 * k, y + 2 * k) });
                using (var run = new Pen(Color.FromArgb(230, 20, 24, 40), 1.4f * k)) g.DrawArc(run, x - 20 * k, y, 40 * k, 6 * k, 0, 180);
                g.FillEllipse(sil, x - 10 * k, y - 18 * k, 9 * k, 10 * k);   // 圣诞老人
                g.FillEllipse(sil, x - 18 * k, y - 16 * k, 8 * k, 8 * k);    // 礼物袋
                // 驯鹿
                for (int i = 0; i < 3; i++)
                {
                    float dx = x + (26 + i * 18) * k, dy = y - 6 * k + (float)Math.Sin(t * 8 + i) * 1.5f * k;
                    g.DrawLine(rein, x + 12 * k, y - 8 * k, dx, dy - 2 * k);
                    g.FillEllipse(sil, dx - 6 * k, dy - 3 * k, 12 * k, 5 * k);
                    g.FillEllipse(sil, dx + 4 * k, dy - 8 * k, 4 * k, 4 * k);
                    float leg = (float)Math.Sin(t * 10 + i) * 2 * k;
                    g.DrawLine(rein, dx - 4 * k, dy + 1 * k, dx - 6 * k + leg, dy + 5 * k);
                    g.DrawLine(rein, dx + 4 * k, dy + 1 * k, dx + 6 * k - leg, dy + 5 * k);
                    g.DrawLine(rein, dx + 6 * k, dy - 8 * k, dx + 8 * k, dy - 12 * k);
                }
                // 鲁道夫的红鼻子
                float nx = x + (26 + 2 * 18 + 8) * k, ny = y - 12 * k + (float)Math.Sin(t * 8 + 2) * 1.5f * k;
                using (var rn = new SolidBrush(Color.FromArgb(255, 240, 50, 50))) g.FillEllipse(rn, nx - 1.6f * k, ny - 1.6f * k, 3.2f * k, 3.2f * k);
            }
        }

        static void DrawStar(Graphics g, float x, float y, float r, Color c)
        {
            var pts = new PointF[10];
            for (int i = 0; i < 10; i++)
            {
                double a = -Math.PI / 2 + i * Math.PI / 5; float rr = i % 2 == 0 ? r : r * 0.45f;
                pts[i] = new PointF(x + (float)Math.Cos(a) * rr, y + (float)Math.Sin(a) * rr);
            }
            using (var glow = new SolidBrush(Color.FromArgb(70, c))) g.FillEllipse(glow, x - r * 1.6f, y - r * 1.6f, r * 3.2f, r * 3.2f);
            using (var b = new SolidBrush(c)) g.FillPolygon(b, pts);
        }
    }

    // ---- 拐杖糖条纹（红白斜纹，慢慢往右滚） ----
    class CandyStripe : Control
    {
        readonly float dpi;
        readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        public CandyStripe(float dpi)
        {
            this.dpi = dpi;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Height = (int)Math.Round(7 * dpi); Width = 900;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.White);
            float w = 12 * dpi, h = Height, off = (float)(clock.Elapsed.TotalSeconds * 18 * dpi % (w * 2));
            using (var r = new SolidBrush(Color.FromArgb(205, 32, 44)))
                for (float x = -w * 2 + off; x < Width + w; x += w * 2)
                    g.FillPolygon(r, new[] { new PointF(x, h), new PointF(x + w, h), new PointF(x + w + h, 0), new PointF(x + h, 0) });
            using (var p = new Pen(Color.FromArgb(60, 0, 0, 0), 1)) g.DrawLine(p, 0, h - 1, Width, h - 1);
        }
    }
}
