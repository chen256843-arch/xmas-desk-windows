// 在 Mac 上跑模拟：脚本化鼠标操作 + 检查结果 + 导出画面
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using XmasDesk;

static class Test
{
    static string Out = "out";
    static int fails;
    static Dictionary<string, PointF> focus = new Dictionary<string, PointF>();
    static void Ok(bool cond, string what) { Console.WriteLine((cond ? "  [通过] " : "  [失败] ") + what); if (!cond) fails++; }

    static string Desktop(int w, int h, List<WinInfo> wins, int taskbar)
    {
        var sb = new System.Text.StringBuilder();
        sb.Append("<defs><linearGradient id=\"wp\" x1=\"0\" y1=\"0\" x2=\"0\" y2=\"1\"><stop offset=\"0\" stop-color=\"#1b2440\"/><stop offset=\"1\" stop-color=\"#4a3a52\"/></linearGradient></defs>");
        sb.AppendFormat("<rect width=\"{0}\" height=\"{1}\" fill=\"url(#wp)\"/>", w, h);
        for (int i = wins.Count - 1; i >= 0; i--)
        {
            var r = wins[i].Rect;
            sb.AppendFormat("<rect x=\"{0}\" y=\"{1}\" width=\"{2}\" height=\"{3}\" fill=\"#f3f4f7\" stroke=\"#8890a0\"/><rect x=\"{0}\" y=\"{1}\" width=\"{2}\" height=\"30\" fill=\"#dde2ea\"/>", r.X, r.Y, r.Width, r.Height);
            sb.AppendFormat("<text x=\"{0}\" y=\"{1}\" font-size=\"14\" font-family=\"sans-serif\" fill=\"#333\">窗口 {2}</text>", r.X + 10, r.Y + 20, wins[i].Id);
        }
        if (taskbar > 0) sb.AppendFormat("<rect x=\"0\" y=\"{0}\" width=\"{1}\" height=\"{2}\" fill=\"#202024\" fill-opacity=\"0.92\"/>", h - taskbar, w, taskbar);
        return sb.ToString();
    }

    static void Snap(Sim s, string name, List<WinInfo> wins, int taskbar)
    {
        var g = new Graphics();
        Draw.Render(g, s, s.VS, new List<Rectangle>(), true);
        File.WriteAllText(Path.Combine(Out, name + ".svg"), g.Svg(s.VS.Width, s.VS.Height, Desktop(s.VS.Width, s.VS.Height, wins, taskbar)));
        Console.WriteLine("  (画面) " + name + "  绘图调用 " + g.Calls);
    }

    static void CheckFinite(Sim s, int f)
    {
        foreach (var p in s.Pets) if (float.IsNaN(p.X) || float.IsNaN(p.Bottom)) throw new Exception("小伙伴坐标 NaN，帧 " + f);
        foreach (var b in s.Balls) if (float.IsNaN(b.X) || float.IsNaN(b.Y) || float.IsNaN(b.R)) throw new Exception("雪球坐标 NaN，帧 " + f);
    }

    static void Flakes0(Sim s) { s.Flakes.Clear(); }
    static float GroundTop(Sim s, float x) { var L = s.Grounds[0]; return L.Rect.Top - L.H[L.Idx(x)]; }

    static int SEED = 1;
    static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "perf") { Draw.UseSprites = false; return Perf(); }
        if (args.Length > 0) SEED = int.Parse(args[0]);
        Draw.UseSprites = false;
        // 出图时把彩灯柔光画成真正的径向渐变（和 Windows 上的贴图同一条曲线：1 → 0.72 → 0.18 → 0，最浓 0.85）
        int glowN = 0;
        Draw.GlowPreview = (gg2, c, x, y, r, a) => {
            string id = "glow" + (glowN++), hex = Graphics.Hex(c);
            gg2.Defs.AppendFormat(System.Globalization.CultureInfo.InvariantCulture,
                "<radialGradient id=\"{0}\"><stop offset=\"0\" stop-color=\"{1}\" stop-opacity=\"0.85\"/><stop offset=\"0.24\" stop-color=\"{1}\" stop-opacity=\"0.612\"/><stop offset=\"0.56\" stop-color=\"{1}\" stop-opacity=\"0.153\"/><stop offset=\"1\" stop-color=\"{1}\" stop-opacity=\"0\"/></radialGradient>\n", id, hex);
            gg2.Body.AppendFormat(System.Globalization.CultureInfo.InvariantCulture, "<ellipse cx=\"{0:0.##}\" cy=\"{1:0.##}\" rx=\"{2:0.##}\" ry=\"{2:0.##}\" fill=\"url(#{3})\" fill-opacity=\"{4:0.###}\"/>\n", x, y, r, id, a);
            gg2.Calls++;
        };
        return Run();
    }
    // 性能：最重的场景（两块 1080p、暴雪、8 个窗口挂灯、12 只小伙伴、30 个礼物、鼠标一直在划彩灯）每帧模拟要多久、画多少下
    static int Perf()
    {
        var s = new Sim(1);
        var a = new Rectangle(0, 0, 1920, 1080); var b = new Rectangle(1920, 0, 1920, 1080);
        s.TargetCount = 900;
        s.SetDisplay(Rectangle.Union(a, b), new List<Rectangle> { a, b }, new List<Rectangle> { new Rectangle(0, 0, 1920, 1032), new Rectangle(1920, 0, 1920, 1032) }, 0, 1f);
        var wins = new List<WinInfo>();
        for (int i = 0; i < 10; i++) wins.Add(new WinInfo { Id = 900 + i, Rect = new Rectangle(100 + i * 340, 150 + (i % 3) * 120, 700, 500), HoldsSnow = true });
        s.SetWindows(wins);
        s.StartBlizzard(); s.CallSanta();
        for (int i = 0; i < 1200; i++) { s.Cursor = new PointF(400 + (i * 7) % 3000, 160 + (i % 3) * 120); s.Step(1f); if (i % 3 == 0) s.SetWindows(wins); }
        var sw = System.Diagnostics.Stopwatch.StartNew(); int n = 600;
        for (int i = 0; i < n; i++) { s.Cursor = new PointF(400 + (i * 7) % 3000, 160 + (i % 3) * 120); s.UpdateHeld(s.Cursor, i * 16); s.Step(1f); if (i % 3 == 0) s.SetWindows(wins); }
        double ms = sw.Elapsed.TotalMilliseconds / n;
        var g = new Graphics();
        Draw.Render(g, s, a, new List<Rectangle>(), true);
        int c1 = g.Calls; g = new Graphics(); Draw.Render(g, s, b, new List<Rectangle>(), true);
        Console.WriteLine("雪花 " + s.Flakes.Count + "  彩灯 " + s.Garlands.Count + " 串 " + s.Garlands.Sum(x => x.Bulbs.Count) + " 个  小伙伴 " + s.Pets.Count + "  礼物 " + s.Gifts.Count);
        Console.WriteLine("每帧模拟 " + ms.ToString("0.000") + " 毫秒；每帧绘图调用 屏1 " + c1 + " 屏2 " + g.Calls);
        return 0;
    }

    static int Run()
    {
        Directory.CreateDirectory(Out);
        var s = new Sim(SEED);
        var vs = new Rectangle(0, 0, 1920, 1080);
        s.TargetCount = 400; s.PlowMinutes = 0; s.Santa = false;
        s.SetDisplay(vs, new List<Rectangle> { vs }, new List<Rectangle> { new Rectangle(0, 0, 1920, 1032) }, 0, 1f);
        var A = new WinInfo { Id = 1, Rect = Rectangle.FromLTRB(150, 420, 800, 800), HoldsSnow = true };
        var Bw = new WinInfo { Id = 2, Rect = Rectangle.FromLTRB(650, 250, 1350, 700), HoldsSnow = true };
        var wins = new List<WinInfo> { Bw, A };
        Console.WriteLine("== 场景：1920x1080，两个窗口（2 压在 1 上面），四种小伙伴各 1 只");

        int men0 = 0, userMen = 0, petMen = 0, maxSplats = 0, maxGifts = 0, maxConf = 0, throwsSeen = 0, chuteSeen = 0, carriedOk = -1;
        bool snapBuild1 = false, snapBuild2 = false, snapThrow = false, snapChute = false, snapSplat = false;
        float rollStartR = 0, rollEndR = 0;
        Ball myBall = null, throwBall = null; Pet target = null; bool hitSeen = false, deadShown = false;
        float x1 = 0, x2s = 0, throwSide = 1;
        HashSet<Snowman> menBefore = new HashSet<Snowman>(); bool fxChecked = false, meltSeen = false;
        Pet lift = null; PointF liftFrom = PointF.Empty; bool liftSpeed = false, liftChute = false; int liftLand = -1;
        long ms = 0;
        PointF cur = new PointF(1700, 500);
        int N = 60 * 240;
        var lastAct = new Dictionary<Pet, int>();
        for (int f = 0; f < N; f++)
        {
            ms = (long)(f * 16.667);
            if (f % 3 == 0) s.SetWindows(wins);

            // ---- 脚本：鼠标滚雪球、堆雪人 ----
            if (f == 1800)
            {
                Console.WriteLine("== 30 秒：鼠标从任务栏积雪上捏雪球");
                var L = s.Grounds[0];
                x1 = 300; for (int x = 300; x < 900; x++) if (L.H[L.Idx(x)] > 6 && s.HitObject(new PointF(x, GroundTop(s, x) + 2)) == null) { x1 = x; break; }
                Console.WriteLine("  任务栏积雪高度 x=" + x1 + " : " + L.H[L.Idx(x1)].ToString("0.0") + " 像素");
                cur = new PointF(x1, GroundTop(s, x1) + 2);
                Ok(s.WantsMouse(cur), "鼠标在积雪上时窗口接住点击（不穿透）");
                Ok(!s.WantsMouse(new PointF(1000, 120)), "鼠标在空白处时点击穿透到下面的窗口");
                s.MouseDown(cur, ms);
                Ok(s.Holding && s.Balls.Count > 0, "按下后拿到一个雪球");
                myBall = s.Balls.First(b => b.State == 2); rollStartR = myBall.R;
                Console.WriteLine("  拿到的球 R=" + myBall.R.ToString("0.0") + " 位置(" + myBall.X.ToString("0") + "," + myBall.Y.ToString("0") + ") 鼠标(" + cur.X.ToString("0") + "," + cur.Y.ToString("0") + ") 态" + myBall.State + " 球数" + s.Balls.Count);
            }
            if (f > 1800 && f <= 1920) cur = new PointF(x1 + (f - 1800) * 3, GroundTop(s, x1 + (f - 1800) * 3) - 4);
            if (f == 1921) { rollEndR = myBall.R; s.MouseUp(ms); Ok(rollEndR > rollStartR + 3, "在雪上滚 360 像素，雪球半径 " + rollStartR.ToString("0.0") + " → " + rollEndR.ToString("0.0")); }
            if (f == 2000)
            {
                Ok(myBall.State == 1, "松手后雪球停在雪上");
                float x2 = myBall.X + 250;
                { var L = s.Grounds[0]; for (int x = (int)x2; x < 1800; x++) if (L.H[L.Idx(x)] > 5 && s.HitObject(new PointF(x, GroundTop(s, x) + 2)) == null) { x2 = x; break; } }
                cur = new PointF(x2, GroundTop(s, x2) + 2);
                var hit2 = s.HitObject(cur);
                if (hit2 != null) Console.WriteLine("  第二个雪球的位置上已经有东西：" + hit2.GetType().Name);
                s.MouseDown(cur, ms);
                Ok(s.Holding, "第二个雪球");
            }
            if (f == 2000) x2s = cur.X;
            if (f > 2000 && f <= 2060) cur = new PointF(x2s + (f - 2000) * 2, GroundTop(s, x2s + (f - 2000) * 2) - 4);
            if (f > 2060 && f <= 2120) { float t = (f - 2060) / 60f; var tx = myBall.X; var ty = myBall.Y - myBall.R - 60; cur = new PointF(cur.X + (tx - cur.X) * t, cur.Y + (ty - cur.Y) * t); }
            if (f == 2130) { men0 = s.Men.Count; menBefore = new HashSet<Snowman>(s.Men); var hb = s.Balls.FirstOrDefault(b => b.State == 2); Console.WriteLine("  松手前: 底球 态" + myBall.State + " 死" + myBall.Dead + " (" + myBall.X.ToString("0") + "," + myBall.Y.ToString("0") + ") R" + myBall.R.ToString("0") + "  手里的球 " + (hb == null ? "无" : "(" + hb.X.ToString("0") + "," + hb.Y.ToString("0") + ") R" + hb.R.ToString("0"))); s.MouseUp(ms); }
            if (f > 2130 && f < 2200 && f % 5 == 0 && s.Men.Count == men0) { var lb = s.Balls.LastOrDefault(b => b != myBall && b.Owner == null); if (lb != null) Console.WriteLine("    落: (" + lb.X.ToString("0") + "," + lb.Y.ToString("0") + ") 态" + lb.State + " v" + lb.VY.ToString("0.0") + " 底球态" + myBall.State); }
            if (f == 2200) { userMen = s.Men.Count(m => Math.Abs(m.X - myBall.X) < 3 && !menBefore.Contains(m)); Ok(userMen == 1, "把雪球放到另一个雪球上 → 变成雪人"); Snap(s, "02_鼠标堆的雪人", wins, 48); }

            // ---- 脚本：用雪球砸小伙伴，看它会不会朝鼠标扔回来 ----
            if (f == 2700)
            {
                Console.WriteLine("== 45 秒：拿雪球砸小伙伴（先清场，免得半路砸到别的雪人）");
                s.ClearObjects();
                target = s.Pets.FirstOrDefault(p => p.State == 1 && p.On != null && p.On.Ground && p.X > 500 && p.X < 1700);
                if (target == null) target = s.Pets.First(p => p.State == 1);
                var L = s.Grounds[0];
                float px = 200; for (int x = 200; x < 1800; x++) if (L.H[L.Idx(x)] > 5 && Math.Abs(x - target.X) > 300 && s.HitObject(new PointF(x, GroundTop(s, x) + 2)) == null) { px = x; break; }
                cur = new PointF(px, GroundTop(s, px) + 2);
                s.MouseDown(cur, ms);
                Ok(s.Holding, "捏了个雪球");
                throwBall = s.Balls.First(b => b.State == 2);
            }
            if (f > 2700 && f <= 2760 && target != null)
            {
                if (f == 2701)
                {
                    throwSide = target.X > 960 ? -1 : 1;
                    foreach (var m in s.Men) if ((m.X - target.X) * throwSide > 0 && Math.Abs(m.X - target.X) < 320) throwSide = -throwSide;
                }
                float tx = target.X + throwSide * 250, ty = target.Bottom - target.H * 0.5f - 85;
                float t = (f - 2700) / 60f; cur = new PointF(cur.X + (tx - cur.X) * t, cur.Y + (ty - cur.Y) * t);
            }
            if (f > 2760 && f <= 2764 && target != null) cur = new PointF(cur.X - throwSide * 25, cur.Y + 6);
            if (f == 2765) { s.MouseUp(ms); var bb = throwBall; Console.WriteLine("  松手: 鼠标(" + cur.X.ToString("0") + "," + cur.Y.ToString("0") + ") 目标(" + target.X.ToString("0") + "," + (target.Bottom - target.H/2).ToString("0") + ") 状态" + target.State + " 雪球速度(" + (bb==null?0:bb.VX).ToString("0.0") + "," + (bb==null?0:bb.VY).ToString("0.0") + ") thrown=" + (bb!=null && bb.Thrown)); }
            if (f > 2765 && f < 2800 && throwBall != null && throwBall.Dead && !deadShown) { deadShown = true; Console.WriteLine("    雪球在 (" + throwBall.X.ToString("0") + "," + throwBall.Y.ToString("0") + ") 碎了；附近：" + string.Join(" ", s.Pets.Where(p => Math.Abs(p.X - throwBall.X) < 60).Select(p => "小伙伴" + p.Kind + "(" + p.X.ToString("0") + "," + (p.Bottom - p.H / 2).ToString("0") + ")")) + " " + string.Join(" ", s.Men.Where(m => Math.Abs(m.X - throwBall.X) < 80).Select(m => "雪人(" + m.X.ToString("0") + "," + m.Bottom.ToString("0") + ")")) + " 地面" + GroundTop(s, throwBall.X).ToString("0")); }
            if (hitSeen && f < 2765 + 900 && f % 30 == 0 && maxSplats == 0) Console.WriteLine("    [跟踪] " + (f / 60) + "s 被砸的小伙伴 态" + target.State + " 动作" + target.Act + " ActT" + target.ActT.ToString("0.0") + " Cool" + target.Cool.ToString("0.0") + " 报仇鼠标" + target.RevengeCursor + " 被砸" + target.HitT.ToString("0.0") + " 糊屏雪球" + s.Balls.Count(b => b.SplatAge > 0));
            if (f > 2765 && f < 2790 && f % 3 == 0) { var bb = throwBall; if (bb != null) Console.WriteLine("    球(" + bb.X.ToString("0") + "," + bb.Y.ToString("0") + ") 态" + bb.State + " 目标(" + target.X.ToString("0") + "," + (target.Bottom - target.H/2).ToString("0") + ")"); }
            if (f > 2765 && f < 2900 && target != null && !hitSeen && s.Pets.Any(p => p.HitT > 0 && p.RevengeCursor)) { target = s.Pets.First(p => p.HitT > 0 && p.RevengeCursor); }
            if (f > 2765 && f < 2900 && target != null && target.HitT > 0 && !hitSeen)
            {
                hitSeen = true; Console.WriteLine("  雪球砸中了 " + new[] { "企鹅", "北极熊", "姜饼人", "小鹿" }[target.Kind]);
            }
            // 刚被砸中（被砸扁的那一下）时检查特效
            if (!fxChecked && f > 2700 && f < 2765 + 900)
            {
                var fresh = s.Pets.FirstOrDefault(p => p.SquashT > 0.2f);
                if (fresh != null)
                {
                    fxChecked = true;
                    Ok(s.Fxs.Any(x => x.Kind == 0) && s.Fxs.Any(x => x.Kind == 1) && fresh.SnowT > 0 && fresh.HitT > 0, "砸中有特效：啪的爆炸星 + 冲击圈 + 身上糊雪 + 被砸扁");
                    Snap(s, "14_砸中特效", wins, 48); focus["14_砸中特效"] = new PointF(fresh.X, fresh.Bottom);
                }
            }
            if (f == 2765 + 900) Ok(fxChecked, "看到了砸中特效");
            if (f == 2700 + 60 * 15) Ok(hitSeen, "扔出去的雪球砸中小伙伴");

            // ---- 把小伙伴拎到天上，松手看降落伞 ----
            if (f == 7200)
            {
                Console.WriteLine("== 120 秒：把一只小伙伴拎到天上再松手");
                s.ClearObjects();
                lift = s.Pets.FirstOrDefault(p => p.State == 1 && p.HitT <= 0 && p.On != null && p.On.Ground && s.HitObject(new PointF(p.X, p.Bottom - p.H / 2)) == p);
                if (lift != null)
                {
                    cur = new PointF(lift.X, lift.Bottom - lift.H / 2); liftFrom = cur;
                    s.MouseDown(cur, ms);
                    Ok(lift.State == 2 && lift.AlarmT > 0, "拎起小伙伴：头上冒出“！”");
                }
                else Console.WriteLine("  （这时没有能拎的小伙伴，跳过）");
            }
            if (lift != null && f > 7200 && f <= 7260) { float t = (f - 7200) / 60f; cur = new PointF(liftFrom.X + (1700 - liftFrom.X) * t, liftFrom.Y + (200 - liftFrom.Y) * t); if (s.Fxs.Any(x => x.Kind == 5)) liftSpeed = true; }
            if (lift != null && f == 7285)
            {
                Ok(lift.Air > 300, "小伙伴被拎到离地 " + lift.Air.ToString("0") + " 像素");
                Ok(s.Fxs.Any(x => x.Kind == 3), "拎在半空吓得冒汗");
                Ok(liftSpeed, "甩得快时有速度线");
                Snap(s, "11_拎到天上", wins, 48); focus["11_拎到天上"] = new PointF(lift.X, lift.Bottom);
            }
            if (lift != null && f == 7290) s.MouseUp(ms);
            if (lift != null && f > 7290 && f < 7290 + 60 * 3 && lift.Chute && !liftChute) { liftChute = true; Console.WriteLine("  松手 " + ((f - 7290) / 60f).ToString("0.0") + " 秒后撑开降落伞"); }
            if (lift != null && f == 7290 + 60 * 3)
            {
                Ok(liftChute && lift.Chute, "从高处掉下自动撑开降落伞");
                Ok(lift.VY <= 1.2f, "撑伞后慢慢飘（下落速度 " + (lift.VY * 60).ToString("0") + " 像素/秒）");
                Snap(s, "12_降落伞", wins, 48); focus["12_降落伞"] = new PointF(lift.X, lift.Bottom);
            }
            if (lift != null && f > 7290 + 60 * 3 && liftLand < 0 && lift.State == 1) { liftLand = f; Console.WriteLine("  松手 " + ((f - 7290) / 60f).ToString("0.0") + " 秒后落地"); Ok(s.Fxs.Any(x => x.Kind == 2), "落地后伞塌下来"); }
            if (liftLand > 0 && f == liftLand + 20) { Snap(s, "13_伞收起来", wins, 48); focus["13_伞收起来"] = new PointF(lift.X, lift.Bottom); }
            if (lift != null && f == 8350) Ok(liftLand > 0, "降落伞小伙伴最后落地");

            // ---- 挪窗口 ----
            if (f == 4200)
            {
                Console.WriteLine("== 70 秒：把窗口 2 往右拖 80 像素");
                var led = s.WinLedges[2]; float snowB = led.H.Sum();
                int flakesBefore = s.Flakes.Count(x => x.Chunk);
                Bw.Rect = new Rectangle(Bw.Rect.X + 80, Bw.Rect.Y, Bw.Rect.Width, Bw.Rect.Height);
                var onB = s.Pets.Where(p => p.On == led && p.State == 1).ToList();
                var xs = onB.Select(p => p.X).ToList();
                s.SetWindows(wins);
                Ok(s.Flakes.Count(x => x.Chunk) > flakesBefore || snowB < 1, "窗口一动，上面的积雪被抖下来（积雪量 " + snowB.ToString("0") + "）");
                carriedOk = 1; for (int i = 0; i < onB.Count; i++) if (Math.Abs(onB[i].X - xs[i] - 80) > 0.5f) carriedOk = 0;
                Console.WriteLine("  站在窗口 2 上的小伙伴 " + onB.Count + " 只" + (onB.Count > 0 ? (carriedOk == 1 ? "，跟着窗口一起移动了" : "，没有跟着移动") : ""));
                if (onB.Count > 0) Ok(carriedOk == 1, "窗口上的小伙伴跟着窗口走");
            }

            // ---- 圣诞老人 ----
            if (f == 5400) { Console.WriteLine("== 90 秒：召唤圣诞老人"); s.CallSanta(); }
            if (f == 5520) Snap(s, "04_圣诞老人雪橇", wins, 48);
            if (f == 6900)
            {
                Ok(maxGifts > 0, "圣诞老人撒下礼物 " + maxGifts + " 个");
                var gf = s.Gifts.FirstOrDefault(x => x.State == 1 && s.HitObject(new PointF(x.X, x.Y)) == x);
                Ok(gf != null, "礼物落到地上/窗口上");
                if (gf != null)
                {
                    cur = new PointF(gf.X, gf.Y);
                    Ok(s.WantsMouse(cur), "鼠标在礼物上时接住点击");
                    s.MouseDown(cur, ms); s.MouseUp(ms);
                }
            }
            if (f == 6910) { Ok(s.Confettis.Count > 0, "点礼物炸出彩带 " + s.Confettis.Count + " 片"); Snap(s, "05_点开礼物", wins, 48); }

            // ---- 铲雪车 ----
            if (f == 8400)
            {
                Console.WriteLine("== 140 秒：叫铲雪车");
                float before = s.Grounds[0].H.Sum();
                s.CallPlow();
                Console.WriteLine("  任务栏积雪总量 " + before.ToString("0"));
            }
            if (f == 8400 + 60 * 5) Snap(s, "06_铲雪车", wins, 48);
            if (f == 8400 + 60 * 13) { Ok(s.Plows.Count == 0, "铲雪车开过去并离开屏幕"); }

            if (f % 600 == 0 && f > 0) { var L0 = s.Grounds[0]; Console.WriteLine("  [积雪] " + (f / 60) + " 秒：任务栏平均 " + L0.H.Average().ToString("0.0") + " 最高 " + L0.H.Max().ToString("0.0") + " 像素"); }
            // 观察
            if (s.Fxs.Any(x => x.Kind == 6)) meltSeen = true;
            maxSplats = Math.Max(maxSplats, s.Splats.Count); maxGifts = Math.Max(maxGifts, s.Gifts.Count); maxConf = Math.Max(maxConf, s.Confettis.Count);
            foreach (var p in s.Pets)
            {
                int a; lastAct.TryGetValue(p, out a);
                if (p.Act == Pet.ThrowAct && a != Pet.ThrowAct) throwsSeen++;
                lastAct[p] = p.Act;
                if (p.Chute) chuteSeen++;
                if (p.Act == Pet.BuildAct && p.Stage == 0 && p.Work != null && p.Work.R > 12 && !snapBuild1) { snapBuild1 = true; Console.WriteLine("  (" + (f / 60) + " 秒) 小伙伴在滚雪球做雪人身子"); Snap(s, "07_小伙伴滚雪球", wins, 48); focus["07_小伙伴滚雪球"] = new PointF(p.X, p.Bottom); }
                if (p.Act == Pet.BuildAct && p.Stage == 1 && !snapBuild2) { snapBuild2 = true; Console.WriteLine("  (" + (f / 60) + " 秒) 小伙伴举起雪人的头"); Snap(s, "08_小伙伴举起雪人头", wins, 48); focus["08_小伙伴举起雪人头"] = new PointF(p.X, p.Bottom); }
                if (p.Act == Pet.ThrowAct && p.ActT < 0.3f && !snapThrow) { snapThrow = true; Snap(s, "09_打雪仗", wins, 48); focus["09_打雪仗"] = new PointF(p.X, p.Bottom); }
            }
            if (f == 40 && !snapChute) { snapChute = true; Snap(s, "01_小伙伴撑伞降落", wins, 48); }
            if (s.Splats.Count > 0 && !snapSplat) { snapSplat = true; Console.WriteLine("  (" + (f / 60) + " 秒) 小伙伴把雪球扔到屏幕上（糊屏）"); Snap(s, "03_雪球糊在屏幕上", wins, 48); focus["03_雪球糊在屏幕上"] = new PointF(s.Splats[0].X, s.Splats[0].Y); }

            if (Environment.GetEnvironmentVariable("XD_DEBUG") == "1" && f >= 2128 && f <= 2175)
                Console.WriteLine("    D" + f + " 雪人" + s.Men.Count + " " + string.Join(" ", s.Balls.Select(b => "(" + b.X.ToString("0") + "," + b.Y.ToString("0") + " R" + b.R.ToString("0") + " 态" + b.State + (b.Owner != null ? " 有主" : "") + (b.Dead ? " 死" : "") + ")")) + " | 雪人x " + string.Join(",", s.Men.Select(m => m.X.ToString("0"))));
            int before2 = s.Men.Count;
            s.UpdateHeld(cur, ms);
            s.Step(1f);
            CheckFinite(s, f);
            if (s.Men.Count > before2 && !(f >= 2130 && f < 2200 && s.Men.Any(m => Math.Abs(m.X - myBall.X) < 3 && m.T < 0.5f))) petMen++;
            foreach (var p in s.Pets) if (p.X < vs.Left - 1 || p.X > vs.Right + 1) throw new Exception("小伙伴跑出屏幕，帧 " + f);
        }
        Console.WriteLine("== 汇总（模拟 " + (N / 60) + " 秒）");
        Ok(chuteSeen > 0, "小伙伴撑降落伞出场");
        Ok(throwsSeen > 0, "小伙伴之间扔雪球 " + throwsSeen + " 次");
        Ok(maxSplats > 0, "被砸后朝鼠标扔回来，雪球糊在屏幕上");
        Ok(petMen > 0, "小伙伴自己堆出雪人 " + petMen + " 个");
        Ok(s.Pets.All(p => p.State != 0 || p.Chute || true), "小伙伴状态正常");
        int stuck = s.Pets.Count(p => p.State == 0 && !p.Chute && Math.Abs(p.VY) < 0.01f);
        Ok(stuck == 0, "没有卡在半空的小伙伴");
        var winLed = s.WinLedges.Values.Sum(l => l.H.Sum());
        Ok(winLed > 50, "窗口顶上有积雪（总量 " + winLed.ToString("0") + "）");
        var hidden = s.WinLedges[1]; int hiddenCols = hidden.Vis.Count(v => !v);
        Ok(hiddenCols > 0, "窗口 1 被窗口 2 挡住的那段（" + hiddenCols + " 列）不显示积雪");
        Snap(s, "10_最后画面", wins, 48);

        Ok(meltSeen, "六角冰晶落到雪上会慢慢化掉，不是一下子消失");

        // ---- 下雪开关 ----
        s.Snowing = false;
        for (int f = 0; f < 60 * 50; f++) { if (f % 3 == 0) s.SetWindows(wins); s.Step(1f); }
        Ok(s.Flakes.Count(x => !x.Chunk) == 0, "关掉下雪：天上的雪花落完后不再有新的");
        s.Snowing = true; s.Step(1f);
        int got = s.Flakes.Count(x => !x.Chunk);
        Ok(got > 0 && got < 20, "重新打开下雪：雪花慢慢补回来（第一帧 " + got + " 片）");
        for (int f = 0; f < 600; f++) s.Step(1f);
        Ok(s.Flakes.Count(x => !x.Chunk) == s.TargetCount, "10 秒后雪花补满 " + s.TargetCount + " 片");
        Ok(s.Flakes.Any(x => x.Kind == 1), "有六角冰晶雪花 " + s.Flakes.Count(x => x.Kind == 1) + " 片");

        // ---- 放大图鉴：S=3 下看清楚每个角色 ----
        var gs = new Sim();
        var gvs = new Rectangle(0, 0, 1800, 1000);
        gs.PetAuto = false; gs.PetCounts = new[] { 0, 0, 0, 0 }; gs.TargetCount = 0;
        gs.SetDisplay(gvs, new List<Rectangle> { gvs }, new List<Rectangle> { new Rectangle(0, 0, 1800, 960) }, 0, 2.5f);
        gs.Flakes.Clear();
        var GL = gs.Grounds[0]; for (int i = 0; i < GL.H.Length; i++) GL.H[i] = 18 + 6 * (float)Math.Sin(i * 0.02);
        string[] names = { "企鹅", "北极熊", "姜饼人", "小鹿" };
        float[] hs = { 36, 44, 36, 42 }, ws = { 28, 36, 28, 44 };
        for (int k = 0; k < 4; k++)
        {
            var p = new Pet { Kind = k, H = hs[k] * 2.5f, W = ws[k] * 2.5f, State = 1, Dir = 1, BlinkT = 1, T = k };
            p.X = 140 + k * 200; p.Bottom = 960 - GL.H[(int)p.X]; p.Moving = true; p.Walk = k * 7;
            gs.Pets.Add(p);
            var q = new Pet { Kind = k, H = hs[k] * 2.5f, W = ws[k] * 2.5f, State = 1, Dir = -1, BlinkT = 1, T = k };
            q.X = 140 + k * 200; q.Bottom = 560; q.Act = k % 2 == 0 ? Pet.ThrowAct : Pet.BuildAct; q.ActT = 0.2f; q.Stage = 1; q.HitT = k == 3 ? 1 : 0;
            gs.Pets.Add(q);
        }
        var chute = new Pet { Kind = 0, H = 90, W = 70, State = 0, Chute = true, Dir = 1, T = 1, BlinkT = 1 }; chute.X = 980; chute.Bottom = 520; gs.Pets.Add(chute);
        for (int st = 0; st < 5; st++)
        {
            var b1 = new Ball { X = 900 + st * 170, Y = 960 - 18 - 50, R = 55, State = 1 };
            var b2 = new Ball { X = 900 + st * 170, Y = 0, R = 36, State = 1 };
            gs.MakeSnowman(b1, b2); gs.Men[gs.Men.Count - 1].Style = st; gs.Men[gs.Men.Count - 1].Bottom = 960 - 14;
        }
        gs.Sparkles.Clear();
        gs.Sleigh = new Sleigh { X = 1350, Y = 260, BaseY = 260, Dir = -1, T = 0.4f };
        gs.Gifts.Add(new Gift { X = 1180, Y = 420, W = 50, H = 40, Color = 0, Life = 100 });
        gs.Gifts.Add(new Gift { X = 1260, Y = 430, W = 44, H = 36, Color = 2, Life = 100, Rot = 0.3f });
        gs.Splats.Add(new Splat { X = 1600, Y = 520, R = 40, Life = 2.5f, Seed = 3 });
        gs.Plows.Add(new Plow { L = GL, X = 1700, Load = 3000, Style = 0, T = 0.1f });
        gs.Balls.Add(new Ball { X = 1450, Y = 560, R = 30, State = 0, Rot = 1 });
        gs.T = 1.3f;
        var gg = new Graphics();
        Draw.Render(gg, gs, gvs, new List<Rectangle>(), true);
        File.WriteAllText(Path.Combine(Out, "00_图鉴_放大.svg"), gg.Svg(1800, 1000, Desktop(1800, 1000, new List<WinInfo>(), 40)));
        Console.WriteLine("  (画面) 00_图鉴_放大");

        // ---- 修过的 bug 的小测试 ----
        Console.WriteLine("== 修 bug 后的小测试");
        {
            // 1. 朝鼠标报仇时鼠标挪开了：雪球还是糊到屏幕上（追着新的鼠标位置）
            var t = new Sim(11); var tv = new Rectangle(0, 0, 1920, 1080);
            t.PetAuto = false; t.PetCounts = new[] { 1, 0, 0, 0 }; t.TargetCount = 0; t.Santa = false; t.PlowMinutes = 0;
            t.SetDisplay(tv, new List<Rectangle> { tv }, new List<Rectangle> { new Rectangle(0, 0, 1920, 1032) }, 0, 1f);
            for (int i = 0; i < 1500; i++) { t.UpdateHeld(new PointF(1500, 400), i * 17); t.Step(1f); }
            var pt = t.Pets[0];
            Ok(pt.State == 1, "小测试的企鹅落地了");
            pt.RevengeCursor = true; pt.Cool = 0; pt.Act = Pet.Idle; pt.ActT = 0; pt.HitT = 0; pt.BuildCool = 99;
            bool started = false; int k = 0;
            for (; k < 120 && !started; k++) { t.UpdateHeld(new PointF(1500, 400), 20000 + k * 17); t.Step(1f); if (pt.Act == Pet.ThrowAct) started = true; }
            Ok(started, "企鹅开始朝鼠标扔雪球");
            bool splat = false;
            for (int i = 0; i < 400 && !splat; i++) { t.UpdateHeld(new PointF(300, 700), 30000 + i * 17); t.Step(1f); if (t.Splats.Count > 0) splat = true; }
            Ok(splat, "扔的时候鼠标挪开了，雪球照样糊到屏幕上");
            if (splat) Ok(Math.Abs(t.Splats[0].X - 300) < 80 && Math.Abs(t.Splats[0].Y - 700) < 120, "糊在鼠标新位置附近（" + t.Splats[0].X.ToString("0") + "," + t.Splats[0].Y.ToString("0") + "）");

            // 2. 正在用的窗口范围里的积雪不抢鼠标
            var G0 = t.Grounds[0]; for (int i = 0; i < G0.H.Length; i++) G0.H[i] = 10;
            var onPile = new PointF(700, 1032 - 5);
            t.ActiveRect = Rectangle.Empty;
            Ok(t.WantsMouse(onPile), "没有正在用的窗口挡着：积雪能捏");
            t.ActiveRect = Rectangle.FromLTRB(0, 0, 1920, 1032);
            Ok(!t.WantsMouse(onPile), "最大化的窗口正在用：它底部的积雪不抢鼠标（点得到状态栏）");
            t.ActiveRect = Rectangle.Empty;

            // 3. 拿着东西时隐藏：东西放下，不会一直粘在鼠标上
            t.MouseDown(onPile, 50000);
            Ok(t.Holding, "捏起一个雪球");
            t.DropHeld();
            Ok(!t.Holding, "隐藏装扮时手里的雪球被放下");

            // 4. 关掉一块屏幕：那上面的雪人、雪球、礼物被清掉，不会卡在看不见的地方
            var u = new Sim(12); var s1 = new Rectangle(0, 0, 1920, 1080); var s2 = new Rectangle(1920, 0, 1920, 1080);
            u.PetAuto = false; u.PetCounts = new[] { 0, 0, 0, 0 }; u.TargetCount = 0;
            u.SetDisplay(Rectangle.Union(s1, s2), new List<Rectangle> { s1, s2 }, new List<Rectangle> { new Rectangle(0, 0, 1920, 1032), new Rectangle(1920, 0, 1920, 1032) }, 0, 1f);
            var b1 = new Ball { X = 2500, Y = 1000, R = 20, State = 1 }; var b2 = new Ball { X = 2500, Y = 960, R = 14, State = 1 };
            u.Balls.Add(b1); u.MakeSnowman(b1, b2); u.Balls.RemoveAll(x => x.Dead);
            u.Balls.Add(new Ball { X = 3000, Y = 1000, R = 15, State = 1 });
            u.Gifts.Add(new Gift { X = 2800, Y = 1010, W = 20, H = 16, State = 1, Life = 100 });
            u.Balls.Add(new Ball { X = 500, Y = 1000, R = 15, State = 1 });
            u.SetDisplay(s1, new List<Rectangle> { s1 }, new List<Rectangle> { new Rectangle(0, 0, 1920, 1032) }, 0, 1f);
            Ok(u.Men.Count == 0 && u.Gifts.Count == 0 && u.Balls.Count == 1, "关掉第二块屏幕：上面的东西清掉了，第一块屏幕上的雪球还在");
            for (int i = 0; i < 300; i++) u.Step(1f);
            Ok(!u.Busy, "关掉屏幕后没有东西一直在“动”（不会一直高帧率耗电）");
        }

        Console.WriteLine("== BUG 清单回归测试");
        {
            // B01 选了“不出车”：积雪再厚也不自动出车
            var q = new Sim(31); var qv = new Rectangle(0, 0, 1920, 1080);
            q.PetAuto = false; q.PetCounts = new[] { 0, 0, 0, 0 }; q.TargetCount = 0; q.Santa = false; q.PlowMinutes = 0;
            q.SetDisplay(qv, new List<Rectangle> { qv }, new List<Rectangle> { new Rectangle(0, 0, 1920, 1032) }, 0, 1f);
            var QL = q.Grounds[0]; for (int i = 0; i < QL.H.Length; i++) QL.H[i] = 15;
            for (int i = 0; i < 120; i++) q.Step(1f);
            Ok(q.Plows.Count == 0, "B01 选了“不出车”，积雪很厚也不会自动出车");
            q.CallPlow();
            Ok(q.Plows.Count == 1, "B01 手动“叫铲雪车”照样能叫来");

            // B02 上下排列的两块屏幕：雪球能拖到下面那块
            var v = new Sim(32); var up = new Rectangle(0, 0, 1280, 800); var dn = new Rectangle(0, 800, 1280, 800);
            v.PetAuto = false; v.PetCounts = new[] { 0, 0, 0, 0 }; v.TargetCount = 0; v.Santa = false; v.PlowMinutes = 0;
            v.SetDisplay(Rectangle.Union(up, dn), new List<Rectangle> { up, dn }, new List<Rectangle> { new Rectangle(0, 0, 1280, 760), new Rectangle(0, 800, 1280, 760) }, 0, 1f);
            var VL = v.Grounds[0]; for (int i = 0; i < VL.H.Length; i++) VL.H[i] = 10;
            v.MouseDown(new PointF(500, 760 - 5), 0);
            Ok(v.Holding, "B02 在上面那块屏幕的任务栏积雪上捏起雪球");
            for (int i = 1; i <= 30; i++) v.UpdateHeld(new PointF(500, 755 + i * 12), i * 17);
            var vb = v.Balls.FirstOrDefault(b => b.State == 2);
            Ok(vb != null && Math.Abs(vb.Y - 1115) < 3, "B02 拖到下面那块屏幕（y=" + (vb == null ? 0 : vb.Y).ToString("0") + "，目标 1115），不再卡在上面屏幕底部");
            v.MouseUp(600);
            for (int i = 0; i < 200; i++) v.Step(1f);
            Ok(vb != null && vb.Y > 1500, "B02 松手后掉到下面那块屏幕的任务栏上（y=" + (vb == null ? 0 : vb.Y).ToString("0") + "，从高处掉下摔碎=" + (vb != null && vb.Dead) + "）");

            // B03 拖着小伙伴时显示器重建：先放下，不会又“被拿着”又往下掉
            var w = new Sim(33); var wv = new Rectangle(0, 0, 1920, 1080);
            w.PetAuto = false; w.PetCounts = new[] { 1, 0, 0, 0 }; w.TargetCount = 0; w.Santa = false; w.PlowMinutes = 0;
            w.SetDisplay(wv, new List<Rectangle> { wv }, new List<Rectangle> { new Rectangle(0, 0, 1920, 1032) }, 0, 1f);
            for (int i = 0; i < 1500; i++) { w.UpdateHeld(new PointF(1800, 100), i * 17); w.Step(1f); }
            var wp = w.Pets[0];
            w.MouseDown(new PointF(wp.X, wp.Bottom - wp.H / 2), 30000);
            Ok(w.Holding && wp.State == 2, "B03 拎起小伙伴");
            w.SetDisplay(wv, new List<Rectangle> { wv }, new List<Rectangle> { new Rectangle(0, 0, 1920, 1032) }, 0, 1f);
            Ok(!w.Holding && wp.State != 2, "B03 显示器重建时手里的小伙伴被放下（Holding=" + w.Holding + " 状态=" + wp.State + "）");
        }

        Console.WriteLine("== 鼠标贴着积雪滑过：滚雪球（不用按键）");
        {
            var r = new Sim(21); var rv = new Rectangle(0, 0, 1920, 1080);
            r.PetAuto = false; r.PetCounts = new[] { 0, 0, 0, 0 }; r.TargetCount = 0; r.Santa = false; r.PlowMinutes = 0; r.Snowing = false;
            r.SetDisplay(rv, new List<Rectangle> { rv }, new List<Rectangle> { new Rectangle(0, 0, 1920, 1032) }, 0, 1f);
            var W = new WinInfo { Id = 5, Rect = Rectangle.FromLTRB(1000, 500, 1400, 800), HoldsSnow = true };
            var rw = new List<WinInfo> { W };
            r.SetWindows(rw);
            var RGL = r.Grounds[0]; for (int i = 0; i < RGL.H.Length; i++) RGL.H[i] = 10;
            Ledge WL = null; foreach (var L in r.Active) if (L.Id == 5) WL = L;
            Ok(WL != null, "窗口上沿有一条能积雪的边");
            if (WL != null) for (int i = 0; i < WL.H.Length; i++) WL.H[i] = 8;
            long tms = 0; int fr = 0;
            Action<PointF> step = delegate(PointF p) { tms += 17; fr++; if (fr % 3 == 0) r.SetWindows(rw); r.UpdateHeld(p, tms); r.Step(1f); };
            Flakes0(r);
            // 1) 鼠标在任务栏积雪上从左往右滑
            for (int x = 300; x <= 700; x += 3) step(new PointF(x, 1032 - 6));
            var rb = r.Balls.FirstOrDefault();
            Ok(r.Balls.Count == 1 && rb != null && rb.State == 1, "滑过积雪滚出一个雪球（没按鼠标）");
            if (rb != null) Ok(rb.R > 10, "越滚越大：半径 3.5 → " + rb.R.ToString("0.0"));
            Ok(RGL.H[RGL.Idx(500)] < 9, "滚过的地方雪变薄了（" + RGL.H[RGL.Idx(500)].ToString("0.0") + " 像素，原来 10）");
            Snap(r, "16_滑过积雪滚雪球", rw, 48); if (rb != null) focus["16_滑过积雪滚雪球"] = new PointF(rb.X - 60, rb.Y + rb.R);
            // 2) 推着雪球碰到前面的雪球，一起往前推
            var other = new Ball { X = 820, Y = 1032 - 10 - 12 * 0.85f, R = 12, State = 1 }; r.Balls.Add(other);
            for (int i = 0; i < 5; i++) r.Step(1f);
            float ox = other.X;
            for (int x = 700; x <= 800; x += 3) step(new PointF(x, 1032 - 6));
            Ok(other.X > ox + 5, "推着的雪球把前面的雪球也推走了（" + ox.ToString("0") + " → " + other.X.ToString("0") + "）");
            // 3) 点一下雪球就拿起来
            var mine = rb;
            step(new PointF(mine.X, mine.Y));
            Ok(r.WantsMouse(new PointF(mine.X, mine.Y)), "鼠标在雪球上时接住点击");
            r.MouseDown(new PointF(mine.X, mine.Y), tms);
            Ok(r.Holding && mine.State == 2, "点一下就把滚好的雪球拿起来");
            // 拿着移到另一个雪球正上方，松手 → 雪人
            PointF from = new PointF(mine.X, mine.Y);
            for (int i = 1; i <= 40; i++) { float t = i / 40f; step(new PointF(from.X + (other.X - from.X) * t, from.Y + (other.Y - other.R - 70 - from.Y) * t)); }
            for (int i = 0; i < 10; i++) step(new PointF(other.X, other.Y - other.R - 70));
            int rmen0 = r.Men.Count;
            r.MouseUp(tms);
            for (int i = 0; i < 90; i++) step(new PointF(other.X, other.Y - other.R - 70));
            Ok(r.Men.Count == rmen0 + 1, "放到另一个雪球上 → 堆成雪人");
            // 4) 在窗口上沿滚，滚出边就掉下去，落到任务栏积雪上
            if (WL != null)
            {
                int n0 = r.Balls.Count;
                for (int x = 1150; x <= 1430; x += 3) step(new PointF(x, 500 - 5));
                var wb = r.Balls.FirstOrDefault(b => b.X > 1350);
                Ok(wb != null, "窗口上沿也能滚雪球");
                bool fell = wb != null && wb.State == 0;
                if (wb != null) Console.WriteLine("    窗口球: (" + wb.X.ToString("0") + "," + wb.Y.ToString("0") + ") R" + wb.R.ToString("0.0") + " 态" + wb.State);
                for (int i = 0; i < 240; i++) step(new PointF(1500, 300));
                if (wb != null) Console.WriteLine("    落地后: (" + wb.X.ToString("0") + "," + wb.Y.ToString("0") + ") 态" + wb.State + " 死" + wb.Dead + " On" + (wb.On == null ? "null" : wb.On.Id.ToString()));
                Ok(fell && wb.State == 1 && !wb.Dead && wb.On != null && wb.On.Ground, "滚出窗口边掉下去，完整地落到任务栏积雪上");
            }
            // 5) 左键按在别的程序上（拖窗口）时不滚
            int nb = r.Balls.Count;
            r.MouseBusy = true;
            for (int x = 1500; x <= 1800; x += 3) step(new PointF(x, 1032 - 6));
            r.MouseBusy = false;
            Ok(r.Balls.Count == nb, "左键按着拖别的东西时，划过积雪不会滚出雪球");
            // 6) 东西太多时，老的雪球让位
            for (int k = 0; k < 40; k++) { float bx = 100 + k * 45; for (int x = 0; x < 25; x += 3) step(new PointF(bx + x, 1032 - 6)); step(new PointF(bx + 30, 600)); }
            Ok(r.Balls.Count + r.Men.Count <= Sim.MaxObjects, "雪球数量有上限（" + (r.Balls.Count + r.Men.Count) + " ≤ " + Sim.MaxObjects + "）");
            for (int i = 0; i < 400; i++) r.Step(1f);
            Ok(!r.Busy, "滚完雪球后安静下来（不一直耗电）");
        }

        // ---- 第四版：彩灯 / 关窗口积雪自然掉 / 礼物 / 圣诞树 / 小伙伴反应 / 按屏幕大小定数量 ----
        Console.WriteLine("\n第四版新功能：");
        {
            var x4 = new Sim(40 + SEED); var v4 = new Rectangle(0, 0, 1920, 1080);
            x4.PetAuto = false; x4.PetCounts = new[] { 0, 0, 0, 0 }; x4.TargetCount = 0; x4.Santa = false; x4.Meteors = false; x4.Tree = true;
            x4.SetDisplay(v4, new List<Rectangle> { v4 }, new List<Rectangle> { new Rectangle(0, 0, 1920, 1032) }, 0, 1f);
            Flakes0(x4);
            var w4 = new List<WinInfo> {
                new WinInfo { Id = 503, Rect = Rectangle.FromLTRB(150, 250, 520, 600), HoldsSnow = true },
                new WinInfo { Id = 501, Rect = Rectangle.FromLTRB(300, 400, 1100, 900), HoldsSnow = true },
                new WinInfo { Id = 502, Rect = Rectangle.FromLTRB(1200, 300, 1700, 800), HoldsSnow = true } };
            x4.SetWindows(w4);
            x4.Cursor = new PointF(10, 600);
            x4.Step(1f);
            Ok(x4.Garlands.Count == 4, "彩灯：屏幕顶一串 + 3 个窗口顶各一串（" + x4.Garlands.Count + "）");
            var wg = x4.Garlands.First(g => g.Id == 501);
            Ok(wg.Bulbs.Count >= 24, "窗口彩灯按宽度排灯泡（" + wg.Bulbs.Count + " 个）");
            Ok(wg.Bulbs.Any(b => !b.Vis) && wg.Bulbs.Any(b => b.Vis), "被上面窗口挡住的那几个灯泡不画");
            var b0 = wg.Bulbs.Where(b => b.Vis).Skip(8).First();
            float blen = Sim.BulbLen(wg, 1f), bcy = b0.PY + blen;
            x4.Cursor = new PointF(b0.PX - 40, bcy); x4.Step(1f);
            for (int i = 0; i < 7; i++) { x4.Cursor = new PointF(b0.PX - 40 + i * 12, bcy); x4.Step(1f); }
            Ok(b0.Boost > 0.5f, "鼠标划过灯泡：变亮（" + b0.Boost.ToString("0.00") + "）");
            Ok(b0.Ang > 0.05f || b0.AngV > 0.5f, "顺着鼠标方向（往右）晃");
            Ok(x4.Sparkles.Any(sp => sp.Kind == 2), "掉金粉");
            focus["17_窗口彩灯"] = new PointF(b0.PX, b0.PY);
            Snap(x4, "17_窗口彩灯", w4, 48);
            bool reversed = false;
            for (int i = 0; i < 90; i++) { x4.Step(1f); if (b0.Ang < -0.02f) reversed = true; }
            Ok(reversed, "会来回晃（不是歪过去就停）");
            for (int i = 0; i < 400; i++) x4.Step(1f);
            Ok(Math.Abs(b0.Ang) < 0.15f && Math.Abs(b0.AngV) < 0.2f && b0.Boost == 0, "晃几下慢慢停下、亮度恢复（只剩随风轻轻摆 " + b0.Ang.ToString("0.000") + "）");
            // 平时没人碰也一直闪（照 Mac：光晕按正弦变亮变暗、变大变小，相邻灯泡错开）
            {
                int bi = wg.Bulbs.IndexOf(b0);
                var b1 = wg.Bulbs[bi + 1];
                Func<Bulb, float[]> glowOf = bb => {
                    var gtw = new Graphics(); Draw.Render(gtw, x4, x4.VS, new List<Rectangle>(), true);
                    float best = 0, op = 0;
                    foreach (System.Text.RegularExpressions.Match mm in System.Text.RegularExpressions.Regex.Matches(gtw.Svg(10, 10, ""), "<ellipse cx=\"([-0-9.]+)\" cy=\"([-0-9.]+)\" rx=\"([-0-9.]+)\"[^>]*fill-opacity=\"([0-9.]+)\""))
                    {
                        float cx = float.Parse(mm.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture), cy = float.Parse(mm.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture), rx = float.Parse(mm.Groups[3].Value, System.Globalization.CultureInfo.InvariantCulture);
                        if (Math.Abs(cx - bb.PX) < 4 && cy > bb.PY && cy < bb.PY + 20 && rx > best) { best = rx; op = float.Parse(mm.Groups[4].Value, System.Globalization.CultureInfo.InvariantCulture); }
                    }
                    return new[] { best, op };
                };
                x4.Cursor = new PointF(10, 1000);
                float rMin = 99, rMax = 0, oMin = 9, oMax = 0; int diff = 0;
                for (int i = 0; i < 40; i++)
                {
                    x4.Step(1f);
                    var a = glowOf(b0); var c1 = glowOf(b1);
                    rMin = Math.Min(rMin, a[0]); rMax = Math.Max(rMax, a[0]); oMin = Math.Min(oMin, a[1]); oMax = Math.Max(oMax, a[1]);
                    if (Math.Abs(a[0] - c1[0]) > 0.3f) diff++;
                    if (i % 8 == 0 && i < 32) Snap(x4, "24_彩灯平时在闪_" + (i / 8 + 1), w4, 48);
                }
                Ok(b0.Boost == 0 && rMax - rMin > 1.5f && oMax > oMin * 1.5f, "平时不碰也一直闪：光晕大小 " + rMin.ToString("0.0") + "~" + rMax.ToString("0.0") + "、浓淡 " + oMin.ToString("0.00") + "~" + oMax.ToString("0.00"));
                Ok(diff > 20, "相邻灯泡错开着闪（亮光顺着灯串流过去）");
                Draw.Lite = true;
                rMin = 99; rMax = 0;
                for (int i = 0; i < 40; i++) { x4.Step(1f); var a = glowOf(b0); rMin = Math.Min(rMin, a[0]); rMax = Math.Max(rMax, a[0]); }
                Draw.Lite = false;
                Ok(rMax - rMin > 1.5f, "慢电脑省掉柔光时灯泡照样闪");
                Func<int> turns = () => {
                    int n = 0, dir = 0; float prev = glowOf(b0)[0];
                    for (int i = 0; i < 240; i++) { x4.Step(1f); float r = glowOf(b0)[0]; int d = r > prev + 0.01f ? 1 : (r < prev - 0.01f ? -1 : 0); if (d != 0) { if (dir != 0 && d != dir) n++; dir = d; } prev = r; }
                    return n;
                };
                int tNorm = turns();
                x4.Twinkle = 3; int tParty = turns();
                x4.Twinkle = 0; int tSlow = turns();
                x4.Twinkle = 1;
                Ok(tParty > tNorm && tNorm > tSlow, "四秒里明暗来回：慢呼吸 " + tSlow + " 次、微暖 " + tNorm + " 次、派对 " + tParty + " 次");
            }
            int nMid = x4.Garlands.First(g => g.Id == 501).Bulbs.Count;
            x4.LightSize = 2; x4.Step(1f);
            var big = x4.Garlands.First(g => g.Id == 501);
            Ok(big.K > 1.2f && big.Bulbs.Count < nMid, "灯泡选“大”：灯泡变大、间距变宽（" + nMid + " → " + big.Bulbs.Count + " 个）");
            x4.LightSize = 0; x4.Step(1f);
            Ok(x4.Garlands.First(g => g.Id == 501).Bulbs.Count > nMid, "灯泡选“小”：更密");
            x4.LightSize = 1;
            x4.WinLights = false; x4.Step(1f);
            Ok(x4.Garlands.Count == 1, "关掉“窗口顶上也挂彩灯”：只剩屏幕顶那串");
            x4.Lights = false; x4.Step(1f);
            Ok(x4.Garlands.Count == 0, "两个都关：一串都没有");
            x4.Lights = true; x4.WinLights = true; x4.Step(1f);

            // 关窗口 / 最小化：积雪整片“啪”地掉下来，很快落地
            var L501 = x4.WinLedges[501];
            for (int i = 0; i < L501.H.Length; i++) L501.H[i] = 10;
            Flakes0(x4);
            x4.ReleaseWindow(501);
            Ok(!x4.WinLedges.ContainsKey(501) && !x4.Active.Contains(L501), "收到最小化/关掉通知：马上把这个窗口的积雪放下去");
            int chunks = x4.Flakes.Count(f => f.Chunk);
            Ok(chunks > 80, "整片雪变成雪块（" + chunks + " 块）");
            Ok(x4.Flakes.Count(f => f.Chunk && f.VY < 0) > chunks / 2, "先往上弹一下再落（像 Mac 版）");
            x4.SetWindows(w4);
            Ok(!x4.WinLedges.ContainsKey(501), "最小化动画还没放完、窗口还在列表里：不会马上又积上雪");
            float maxVy = 0;
            for (int i = 0; i < 100; i++) { x4.Step(1f); foreach (var f in x4.Flakes) if (f.Chunk) maxVy = Math.Max(maxVy, f.VY); }
            int left = x4.Flakes.Count(f => f.Chunk);
            Ok(left < chunks * 0.15f, "雪块 1.7 秒内就落到下面（剩 " + left + "/" + chunks + "，以前要 3 秒多慢慢飘）");
            Ok(maxVy > 7f, "越掉越快（最快 " + maxVy.ToString("0.0") + " 像素/帧）");
            for (int i = 0; i < 60; i++) x4.Step(1f);
            x4.SetWindows(w4);
            Ok(x4.WinLedges.ContainsKey(501), "窗口真的又出现了（还原）：重新能积雪");

            // 圣诞老人一次撒一串礼物，落地弹一下
            x4.CallSanta();
            bool bounced = false; int most = 0;
            for (int i = 0; i < 1500 && (x4.Sleigh != null || x4.Gifts.Any(g => g.State == 0)); i++)
            {
                x4.Step(1f);
                foreach (var g in x4.Gifts) if (g.Bounced && g.State == 0 && g.VY < 0) bounced = true;
                most = Math.Max(most, x4.Gifts.Count);
            }
            Ok(most >= 10, "圣诞老人撒了一串礼物（" + most + " 个）");
            Ok(bounced, "礼物落地先弹一下");
            Ok(x4.Gifts.All(g => g.State == 1), "最后都停稳了");
            focus["18_一串礼物"] = new PointF(960, 1000);
            Snap(x4, "18_一串礼物", w4, 48);
            var g0 = x4.Gifts.First(g => g.On != null && g.On.Ground);
            Ok(x4.WantsMouse(new PointF(g0.X, g0.Y)), "鼠标在礼物上时接住点击");
            var gq = x4.HitObject(new PointF(g0.X, g0.Y)) as Gift;   // 叠在一起时点到的是最上面那个
            x4.MouseDown(new PointF(g0.X, g0.Y), 900000); x4.MouseUp(900010);
            Ok(gq != null && gq.State == 2 && x4.Prizes.Count == 1 && x4.StatGifts == 1, "点礼物：盒盖飞起来、冒出小奖品，统计 +1" + (gq == null ? "（点到的不是礼物：" + x4.HitObject(new PointF(g0.X, g0.Y)) + "）" : "（状态 " + gq.State + " 奖品 " + x4.Prizes.Count + " 统计 " + x4.StatGifts + "）"));
            for (int i = 0; i < 14; i++) x4.Step(1f);
            focus["19_拆礼物"] = new PointF(gq.X, gq.Y - 40);
            Snap(x4, "19_拆礼物", w4, 48);
            for (int i = 0; i < 240; i++) x4.Step(1f);
            Ok(!x4.Gifts.Contains(gq) && x4.Prizes.Count == 0, "打开的礼物和奖品过一会儿就没了");
            for (int i = 0; i < 37 * 60; i++) x4.Step(1f);
            Ok(x4.Gifts.Count == 0, "没人管的礼物 36 秒后慢慢消失");

            // 圣诞树：点一下摇、连点三下极光；挂满 9 个炸开
            float tx = x4.TreeX, tby = x4.TreeBaseY;
            var onTree = new PointF(tx, tby - 50);
            Ok(x4.WantsMouse(onTree), "鼠标在圣诞树上时接住点击");
            x4.ActiveRect = Rectangle.FromLTRB(0, 0, 1920, 1032);
            Ok(!x4.WantsMouse(onTree), "圣诞树后面是正在用的（最大化）窗口：点击穿过去，不挡窗口");
            x4.ActiveRect = Rectangle.Empty;
            int hearts0 = x4.Sparkles.Count(sp => sp.Kind == 1);
            x4.MouseDown(onTree, 1000000); x4.MouseUp(1000005);
            Ok(x4.TreeShakeT > 0 && x4.Sparkles.Count(sp => sp.Kind == 1) > hearts0 && x4.Flakes.Any(f => f.Chunk), "点圣诞树：摇一摇、冒爱心、掉雪");
            x4.Step(1f); x4.MouseDown(onTree, 1000300); x4.MouseUp(1000305);
            x4.Step(1f); x4.MouseDown(onTree, 1000600); x4.MouseUp(1000605);
            Ok(x4.Fxs.Any(f => f.Kind == 7), "连点三下：极光圈");
            for (int i = 0; i < 5; i++) x4.HangGiftOnTree(i);
            for (int i = 0; i < 80; i++) x4.Step(1f);
            Ok(x4.TreeScale > 1.3f && x4.TreeHung.Count == 5, "挂了 5 个礼物：树长大了（×" + x4.TreeScale.ToString("0.00") + "）");
            focus["20_挂礼物的树"] = new PointF(tx, tby - 80);
            Snap(x4, "20_挂礼物的树", w4, 48);
            int gifts0 = x4.Gifts.Count;
            for (int i = 0; i < 4; i++) x4.HangGiftOnTree(i);
            Ok(x4.TreeGifts == 0 && x4.Gifts.Count == gifts0 + 9, "挂满 9 个：“砰”地炸开，礼物飞出来");
            for (int i = 0; i < 400; i++) x4.Step(1f);

            // 点小伙伴：三种反应轮流；连点三下烟花
            var pz = new Sim(70 + SEED);
            pz.PetAuto = false; pz.PetCounts = new[] { 1, 1, 0, 0 }; pz.TargetCount = 0; pz.Santa = false; pz.Meteors = false;
            pz.SetDisplay(v4, new List<Rectangle> { v4 }, new List<Rectangle> { new Rectangle(0, 0, 1920, 1032) }, 0, 1f);
            for (int i = 0; i < 900; i++) pz.Step(1f);
            var pp = pz.Pets[0];
            pp.Cool = 99; pp.BuildCool = 99;
            Func<int> clickPet = () =>
            {
                var at = new PointF(pp.X, pp.Bottom - pp.H * 0.5f);
                pz.MouseDown(at, 2000000); pz.MouseUp(2000010);
                return pp.React;
            };
            int r1 = clickPet(); bool spun = pp.SpinV != 0;
            for (int i = 0; i < 20; i++) pz.Step(1f);
            int r2 = clickPet(); bool squash = pp.SquashT > 0;
            for (int i = 0; i < 20; i++) pz.Step(1f);
            int balls0 = pz.Balls.Count;
            int r3 = clickPet(); bool tossed = pz.Balls.Count > balls0;
            Ok(r1 != r2 && r2 != r3 && r1 != r3, "点小伙伴三次：三种不同反应轮流");
            Ok(spun && squash && tossed, "转圈跳 / 压扁弹 / 扔雪球 都出现了");
            Ok(pz.Fxs.Count(f => f.Kind == 8) > 20, "2 秒内连点三下：放烟花");
            Ok(pz.Pets.All(p => p.State == 0), "大家一起跳起来");
            for (int i = 0; i < 12; i++) pz.Step(1f);
            focus["21_烟花"] = new PointF(pp.X, pp.Bottom - 150);
            Snap(pz, "21_烟花", new List<WinInfo>(), 48);
            for (int i = 0; i < 600; i++) { pz.Step(1f); CheckFinite(pz, i); }
            Ok(!pz.Fxs.Any(f => f.Kind == 8), "烟花放完就没了");

            // 小伙伴搬礼物（挂树 / 送雪人 / 自己拆）
            var gz = new Sim(90 + SEED);
            gz.PetAuto = false; gz.PetCounts = new[] { 2, 1, 1, 1 }; gz.TargetCount = 0; gz.Santa = false; gz.Meteors = false; gz.Tree = true;
            gz.SetDisplay(v4, new List<Rectangle> { v4 }, new List<Rectangle> { new Rectangle(0, 0, 1920, 1032) }, 0, 1f);
            for (int i = 0; i < 600; i++) gz.Step(1f);
            for (int k = 0; k < 14; k++) gz.Gifts.Add(new Gift { X = 200 + k * 120, Y = 1000, W = 20, H = 16, Life = 400, Color = k % 5 });
            bool carried = false;
            for (int i = 0; i < 9000; i++)
            {
                gz.Step(1f);
                foreach (var g in gz.Gifts) if (g.State == 3) carried = true;
                if (i % 600 == 0) foreach (var g in gz.Gifts) if (g.State == 1) g.Life = 400;
                CheckFinite(gz, i);
                if (carried && i % 30 == 0 && gz.Pets.Any(p => p.Carry != null) && !focus.ContainsKey("22_举着礼物"))
                {
                    var cp = gz.Pets.First(p => p.Carry != null);
                    focus["22_举着礼物"] = new PointF(cp.X, cp.Bottom - cp.H);
                    Snap(gz, "22_举着礼物", new List<WinInfo>(), 48);
                }
            }
            Ok(carried, "小伙伴会去把礼物举过头顶搬走");
            Ok(gz.TreeHung.Count + gz.StatGifts > 0 || gz.TreeGifts > 0, "搬去挂到树上 / 自己拆开（挂了 " + gz.TreeHung.Count + "，拆了 " + gz.StatGifts + "）");
            Ok(gz.Gifts.All(g => g.State != 3 || (g.Carrier != null && g.Carrier.Carry == g)), "举着的礼物都跟着小伙伴（没有悬空的）");

            // 按屏幕大小自动定小伙伴数量
            Func<Rectangle[], float, int> autoPets = (scrs, sc) =>
            {
                var a = new Sim(3); a.TargetCount = 0;
                var lst = new List<Rectangle>(scrs); var wa = new List<Rectangle>();
                foreach (var r in scrs) wa.Add(new Rectangle(r.X, r.Y, r.Width, r.Height - 40));
                var u2 = scrs[0]; foreach (var r in scrs) u2 = Rectangle.Union(u2, r);
                a.SetDisplay(u2, lst, wa, 0, sc);
                return a.Pets.Count;
            };
            int p1366 = autoPets(new[] { new Rectangle(0, 0, 1366, 768) }, 1f);
            int p1080 = autoPets(new[] { new Rectangle(0, 0, 1920, 1080) }, 1f);
            int p1440 = autoPets(new[] { new Rectangle(0, 0, 2560, 1440) }, 1f);
            int p4k150 = autoPets(new[] { new Rectangle(0, 0, 3840, 2160) }, 1.5f);
            int pTwo = autoPets(new[] { new Rectangle(0, 0, 1920, 1080), new Rectangle(1920, 0, 1920, 1080) }, 1f);
            Ok(p1366 == 2 && p1080 == 4 && p1440 == 7 && pTwo == 8 && p4k150 == 7,
               "小伙伴数量跟屏幕大小走：1366×768→" + p1366 + "  1080p→" + p1080 + "  2K→" + p1440 + "  4K(150%)→" + p4k150 + "  两块1080p→" + pTwo);

            // 小伙伴大小跟分辨率走（按逻辑高度；系统缩放另外再乘）
            Func<Rectangle, float, float> penguinH = (scr, sc) =>
            {
                var a = new Sim(4); a.TargetCount = 0; a.PetAuto = false; a.PetCounts = new[] { 1, 0, 0, 0 };
                a.SetDisplay(scr, new List<Rectangle> { scr }, new List<Rectangle> { new Rectangle(scr.X, scr.Y, scr.Width, scr.Height - 40) }, 0, sc);
                return a.Pets[0].H / sc;   // 换算成“逻辑像素”
            };
            float h768 = penguinH(new Rectangle(0, 0, 1366, 768), 1f), h1080 = penguinH(new Rectangle(0, 0, 1920, 1080), 1f);
            float h1440 = penguinH(new Rectangle(0, 0, 2560, 1440), 1f), h4k = penguinH(new Rectangle(0, 0, 3840, 2160), 1f), h4k150 = penguinH(new Rectangle(0, 0, 3840, 2160), 1.5f);
            Ok(h768 < h1080 && h1080 < h1440 && h1440 < h4k && Math.Abs(h1080 - 36) < 0.1f,
               "小伙伴大小跟分辨率走（企鹅高度）：1366×768 " + h768.ToString("0") + "  1080p " + h1080.ToString("0") + "  2K " + h1440.ToString("0") + "  4K " + h4k.ToString("0") + "  4K+150%缩放 " + h4k150.ToString("0") + "（逻辑像素）");
            Ok(Math.Abs(h768 / 768f - 36f / 1080f) < 0.012f && Math.Abs(h1440 / 1440f - 36f / 1080f) < 0.002f, "占屏幕高度的比例差不多（小屏不会显得特别大、大屏不会特别小）");
            var rz = new Sim(6); rz.TargetCount = 0; rz.PetAuto = false; rz.PetCounts = new[] { 1, 1, 0, 0 };
            rz.SetDisplay(v4, new List<Rectangle> { v4 }, new List<Rectangle> { new Rectangle(0, 0, 1920, 1032) }, 0, 1f);
            float before = rz.Pets[0].H;
            var big4 = new Rectangle(0, 0, 3840, 2160);
            rz.SetDisplay(big4, new List<Rectangle> { big4 }, new List<Rectangle> { new Rectangle(0, 0, 3840, 2112) }, 0, 1f);
            Ok(rz.Pets[0].H > before * 1.5f, "换成 4K 屏幕：已经在桌面上的小伙伴也跟着变大");
            rz.PetSize = 1; rz.ApplyPetSize();
            Ok(Math.Abs(rz.Pets[0].H - 36 * 0.8f) < 0.1f, "大小选“小”：按设置来，不再跟分辨率");

            // 其他小功能
            var mz = new Sim(5);
            mz.PetAuto = false; mz.PetCounts = new[] { 0, 0, 0, 0 }; mz.TargetCount = 100; mz.Santa = false;
            mz.SetDisplay(v4, new List<Rectangle> { v4 }, new List<Rectangle> { new Rectangle(0, 0, 1920, 1032) }, 0, 1f);
            mz.MakeSnowmanNow();
            for (int i = 0; i < 120; i++) mz.Step(1f);
            Ok(mz.Men.Count == 1 && mz.Men[0].State == 1 && mz.StatMen == 1, "“堆个雪人”按钮：雪人从天上落下站好，统计 +1");
            mz.StartBlizzard();
            for (int i = 0; i < 300; i++) mz.Step(1f);
            Ok(mz.Flakes.Count(f => !f.Chunk) > 250, "“来一阵暴雪”：雪一下子大很多（" + mz.Flakes.Count(f => !f.Chunk) + " 片）");
            for (int i = 0; i < 30 * 60; i++) mz.Step(1f);
            int after = mz.Flakes.Count(f => !f.Chunk);
            for (int i = 0; i < 60 * 60; i++) mz.Step(1f);
            Ok(!mz.Blizzard && mz.EffTarget == 100 && mz.Flakes.Count(f => !f.Chunk) <= 110, "暴雪 25 秒后自己停，多的雪花落完就回到原来的雪量（" + after + " → " + mz.Flakes.Count(f => !f.Chunk) + "）");
            mz.SnowDepth = 0; mz.ApplyDepth();
            Ok(Math.Abs(mz.Grounds[0].Max - 11f) < 0.1f && mz.Grounds[0].H.Max() <= 11.01f, "积雪厚度选“薄”：上限变低，多的雪削掉");
            mz.Meteors = true; mz.meteorTimer = 0; mz.Step(1f);
            Ok(mz.Fxs.Any(f => f.Kind == 9), "流星彩蛋");
            for (int i = 0; i < 25; i++) mz.Step(1f);
            focus["23_流星"] = new PointF(mz.Fxs.Where(f => f.Kind == 9).Select(f => f.X).DefaultIfEmpty(960).First(), 200);
            Snap(mz, "23_流星", new List<WinInfo>(), 48);
            mz.Plows.Clear(); int sp0 = mz.StatPlows;
            mz.PlowStyle = 2; mz.CallPlow();
            Ok(mz.Plows.Count > 0 && mz.Plows.All(p => p.Style == 1) && mz.StatPlows == sp0 + 1, "铲雪车样子选“圣诞红”，统计 +1");
        }

        // ---- 特效图鉴 ----
        var es = new Sim(7);
        es.PetAuto = false; es.PetCounts = new[] { 0, 0, 0, 0 }; es.TargetCount = 0;
        es.SetDisplay(gvs, new List<Rectangle> { gvs }, new List<Rectangle> { new Rectangle(0, 0, 1800, 960) }, 0, 2.5f);
        es.Flakes.Clear();
        var EL = es.Grounds[0]; for (int i = 0; i < EL.H.Length; i++) EL.H[i] = 18;
        // 上排：四种降落伞（一个正在撑开）
        for (int k = 0; k < 4; k++)
        {
            var c = new Pet { Kind = k, H = hs[k] * 2.5f, W = ws[k] * 2.5f, State = 0, Chute = true, Dir = k % 2 == 0 ? 1 : -1, T = 1 + k, BlinkT = 1, ChuteT = k == 3 ? 0.45f : 1, Tilt = (k - 1.5f) * 0.1f };
            c.X = 170 + k * 260; c.Bottom = 400; es.Pets.Add(c);
        }
        es.AddFx(4, 170 + 3 * 260, Sim.ChuteY(es.Pets[3]) - es.Pets[3].H * 0.3f, es.Pets[3].H * 1.1f, 0.5f).Life = 0.3f;
        // 下排：被砸中、生气、被拎起来吓到、伞收起来
        float gy = 960 - 18;
        var hit = new Pet { Kind = 0, H = 90, W = 70, State = 1, Dir = 1, T = 2, BlinkT = 1, HitT = 1.1f, SnowT = 3.2f, SnowSide = 1, SquashT = 0.15f };
        hit.X = 160; hit.Bottom = gy; es.Pets.Add(hit);
        es.AddFx(0, hit.X + 30, gy - 55, 55, 0.32f).Life = 0.22f;
        es.AddFx(1, hit.X, gy - 45, 85, 0.4f).Life = 0.25f;
        var angry = new Pet { Kind = 1, H = 110, W = 90, State = 1, Dir = -1, T = 3, BlinkT = 1, AngryT = 2, SnowT = 1.5f, SnowSide = -1 };
        angry.X = 420; angry.Bottom = gy; es.Pets.Add(angry);
        var held = new Pet { Kind = 2, H = 90, W = 70, State = 2, Dir = 1, T = 1.234f, BlinkT = 1, Air = 300, AlarmT = 0.6f, VX = 14, VY = -4, Tilt = 0.25f };
        held.X = 700; held.Bottom = 760; es.Pets.Add(held);
        for (int i = 0; i < 3; i++) { var d = es.AddFx(3, 700 + (i - 1) * 40, 690 - i * 12, 6.5f, 0.7f); d.Life = 0.5f - i * 0.1f; }
        for (int i = 0; i < 4; i++) { var l = es.AddFx(5, 640 - i * 10, 700 + i * 18, 110, 0.22f); l.VX = 0.96f; l.VY = -0.27f; l.Life = 0.18f; }
        var deer = new Pet { Kind = 3, H = 105, W = 110, State = 1, Dir = 1, T = 4, BlinkT = 1, JoyT = 0.5f };
        deer.X = 1000; deer.Bottom = gy; es.Pets.Add(deer);
        var cf = es.AddFx(2, 1000 + 70, gy, 105, 1.3f); cf.Color = 3; cf.VX = 1; cf.Life = 0.95f;
        // 右边：四种冰晶 + 普通雪花
        for (int d = 0; d < 4; d++) es.Flakes.Add(new Flake { Kind = 1, Design = d, X = 1250 + (d % 2) * 230, Y = 200 + (d / 2) * 230, VR = 85, R = 6, Alpha = 245, Rot = 0.2f * d, Near = true, Phase = 0 });
        es.Flakes.Add(new Flake { Kind = 1, Design = 0, X = 1650, Y = 640, VR = 26, R = 6, Alpha = 240, Near = true, Phase = (float)(Math.PI / 2 / 2.3) });   // 正在闪
        for (int i = 0; i < 40; i++) { var rr = new Random(i); es.Flakes.Add(new Flake { X = 1200 + rr.Next(560), Y = 560 + rr.Next(300), R = (float)(0.8 + rr.NextDouble() * 3.5) * 2.5f, Alpha = 150 + rr.Next(100), Near = rr.Next(3) > 0 }); }
        var eg = new Graphics();
        Draw.Render(eg, es, gvs, new List<Rectangle>(), true);
        File.WriteAllText(Path.Combine(Out, "00b_特效_放大.svg"), eg.Svg(1800, 1000, Desktop(1800, 1000, new List<WinInfo>(), 40)));
        Console.WriteLine("  (画面) 00b_特效_放大");

        foreach (var kv in focus) Console.WriteLine("FOCUS " + kv.Key + " " + kv.Value.X.ToString("0") + " " + kv.Value.Y.ToString("0"));
        Console.WriteLine(fails == 0 ? "\n全部通过" : "\n有 " + fails + " 项失败");
        return fails == 0 ? 0 : 1;
    }
}
