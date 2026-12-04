// 圣诞桌面 XmasDesk —— 第四版加的东西（照着 Mac 上 SnowTale 的源码逐项补齐）：
//  · 彩灯：屏幕顶 + 窗口顶（最多 8 个窗口），鼠标经过会变亮、顺着鼠标方向左右摇晃、掉金粉；灯泡大小/配色/闪烁可选
//  · 礼物：一次撒一串、落地弹一下、点开有动画和小奖品（小熊/拐杖糖/金星/铃铛），放久了慢慢消失
//  · 小伙伴会搬礼物：挂到圣诞树上（树会长大，挂满 9 个“砰”地炸开）、送给雪人、自己拆开
//  · 圣诞树：点一下摇一摇掉雪冒爱心，连点三下放极光圈和星星
//  · 小伙伴：点一下轮流三种反应（转圈跳/压扁弹/扔雪球），连点三下放烟花大家一起跳
//  · 小伙伴数量可以按屏幕大小自动定；流星彩蛋；暴雪一阵；一键堆雪人；统计
// 只用 C# 5 语法（朋友电脑用系统自带 csc 编译）。
using System;
using System.Collections.Generic;
using System.Drawing;

namespace XmasDesk
{
    public class Bulb { public float Ang, AngV, Boost, Phase, Touch; public int Color; public bool Vis; public float PX, PY; }
    public class Garland
    {
        public long Id; public bool Top; public int Z; public bool Alive;
        public float Left, Right, Y, Sag, SwagW, K;
        public readonly List<Bulb> Bulbs = new List<Bulb>();
    }
    // 拆开礼物冒出来的小奖品：0 小熊 1 拐杖糖 2 金星 3 铃铛
    public class Prize { public float X, Y0, T, Life; public int Kind; }

    public partial class Sim
    {
        // ---- 第四版的设置 ----
        public bool WinLights = true;        // 窗口顶上也挂彩灯
        public int LightSize = 1;            // 0 小 1 中 2 大
        public int LightPalette;             // 0 经典 1 暖光 2 冰晶 3 糖果
        public int Twinkle = 1;              // 0 慢呼吸 1 微暖（Mac 默认） 2 欢快 3 派对
        public bool PetAuto = true;          // 小伙伴数量按屏幕大小自动定
        public int PetSize;                  // 小伙伴大小 0 自动（按分辨率） 1 小 2 中 3 大
        public static readonly float[] PetHs = { 36, 44, 36, 42 }, PetWs = { 28, 36, 28, 44 };   // 设计尺寸（1080p、100% 缩放时的像素）
        public int SnowDepth = 1;            // 积雪厚度 0 薄 1 中 2 厚
        public int FlakeSize = 1;            // 雪花大小 0 小 1 中 2 大
        public int SantaFreq = 1;            // 圣诞老人 0 很少 1 偶尔 2 常来
        public bool Jingle;                  // 圣诞老人来时响铃铛（默认关）
        public bool JinglePending;           // 外面（Windows 部分）看到就播一下声音
        public bool Meteors = true;          // 流星彩蛋
        public int PlowStyle;                // 0 随机 1 经典黄 2 圣诞红 3 姜饼糖 4 冰晶雪
        public int PlowSpeed = 1;            // 0 慢 1 中 2 快
        // 统计
        public int StatMen, StatPlows, StatGifts, StatBalls;

        public readonly List<Garland> Garlands = new List<Garland>();
        public readonly List<Prize> Prizes = new List<Prize>();
        public const int MaxWinGarlands = 8;

        public float LightK { get { return LightSize == 0 ? 0.78f : (LightSize == 2 ? 1.32f : 1f); } }
        public float DepthK { get { return SnowDepth == 0 ? 0.55f : (SnowDepth == 2 ? 1.7f : 1f); } }
        public float FlakeK { get { return FlakeSize == 0 ? 0.75f : (FlakeSize == 2 ? 1.4f : 1f); } }
        public float PlowSpeedPx { get { return (PlowSpeed == 0 ? 2.2f : (PlowSpeed == 2 ? 4.8f : 3.2f)) * S; } }

        // ================= 小伙伴数量：按屏幕大小 =================
        // 按“逻辑面积”（物理像素 ÷ 缩放²）算：1366×768 两只、1920×1080 四只、2K 七只、两块 1080p 八只，最多 12 只
        // 小伙伴大小倍数（在系统缩放 S 之外再乘）：
        // 自动 = 按主屏“逻辑高度”（物理像素 ÷ 缩放）：768 → 0.85，1080 → 1，1440 → 1.33，2160 及以上 → 1.6
        public float PetK
        {
            get
            {
                if (PetSize == 1) return 0.8f;
                if (PetSize == 2) return 1f;
                if (PetSize == 3) return 1.3f;
                var r = Screens.Count > 0 ? Screens[Math.Max(0, Math.Min(Screens.Count - 1, PrimaryGround))] : VS;
                float h = Math.Min(r.Width, r.Height) / Math.Max(0.5f, S);
                return Clamp(h / 1080f, 0.85f, 1.6f);
            }
        }

        // 改了分辨率/大小设置：现有的小伙伴按新尺寸变大变小（脚底位置不动）
        public void ApplyPetSize()
        {
            float k = PetK;
            foreach (var p in Pets) { p.H = PetHs[p.Kind] * S * k; p.W = PetWs[p.Kind] * S * k; }
        }

        public int AutoPetTotal()
        {
            double area = 0;
            foreach (var r in Screens) area += (double)r.Width * r.Height;
            if (area <= 0) area = (double)VS.Width * VS.Height;
            area /= Math.Max(0.25, S * S);
            return (int)Math.Max(2, Math.Min(12, Math.Round(area / 520000.0)));
        }

        public int[] EffPetCounts()
        {
            if (!PetAuto) return PetCounts;
            int total = AutoPetTotal();
            var c = new int[4];
            for (int i = 0; i < total; i++) c[i % 4]++;
            return c;
        }

        // ================= 关窗口/最小化：积雪马上“啪”地掉下来 =================
        readonly Dictionary<long, float> releasedUntil = new Dictionary<long, float>();

        // Windows 部分一收到“窗口要最小化/隐藏/关掉”的系统通知就调这个，不等下一次扫描窗口列表
        public void ReleaseWindow(long id)
        {
            Ledge led;
            if (!WinLedges.TryGetValue(id, out led)) return;      // 不认识的窗口（提示框、菜单等）不管
            releasedUntil[id] = T + 0.9f;
            ShakeOff(led, true);
            Detach(led);
            WinLedges.Remove(id);
            Active.Remove(led);
        }

        bool RecentlyReleased(long id)
        {
            float until;
            if (!releasedUntil.TryGetValue(id, out until)) return false;
            if (T < until) return true;
            releasedUntil.Remove(id);
            return false;
        }

        // ================= 彩灯 =================
        float garPrevX, garPrevY; bool garInit;
        internal float meteorTimer = 50f;
        float blizzardT;

        public bool Blizzard { get { return blizzardT > 0; } }
        public int EffTarget { get { return blizzardT > 0 ? Math.Min(2000, TargetCount * 3 + 300) : TargetCount; } }
        public void StartBlizzard() { blizzardT = 25f; WindTarget = (Rnd.Next(2) == 0 ? -1 : 1) * 1.8f; }

        Garland FindGarland(long id)
        {
            foreach (var g in Garlands) if (g.Id == id) return g;
            return null;
        }

        void LayoutGarland(long id, bool top, float left, float right, float y, int z)
        {
            float k = LightK;
            float w = right - left;
            if (w < 40 * S) return;
            var g = FindGarland(id);
            if (g == null) { g = new Garland(); g.Id = id; Garlands.Add(g); }
            g.Top = top; g.Z = z; g.Alive = true; g.K = k;
            g.Left = left; g.Right = right; g.Y = y;
            g.Sag = (top ? 18f : 11f) * S * k;
            int n = Math.Max(1, (int)Math.Round(w / (112f * S * k)));
            g.SwagW = w / n;
            int want = n * 4;
            while (g.Bulbs.Count > want) g.Bulbs.RemoveAt(g.Bulbs.Count - 1);
            while (g.Bulbs.Count < want)
            {
                var b = new Bulb();
                b.Color = g.Bulbs.Count;
                b.Phase = (float)(Rnd.NextDouble() * Math.PI * 2);
                g.Bulbs.Add(b);
            }
            for (int i = 0; i < g.Bulbs.Count; i++)
            {
                var b = g.Bulbs[i];
                int s = i / 4, j = i % 4;
                float t = (j + 0.5f) / 4f;
                b.PX = left + g.SwagW * (s + t);
                b.PY = y + g.Sag * (float)Math.Sin(Math.PI * t);
            }
        }

        // 灯泡挂点往下 len 处是灯泡中心
        public static float BulbLen(Garland g, float S) { return 9.5f * S * g.K; }

        public bool OccludedPublic(float x, float y, int z) { return Occluded(x, y, z); }

        bool Occluded(float x, float y, int z)
        {
            for (int k = 0; k < z && k < Occluders.Count; k++)
            {
                var o = Occluders[k];
                if (x >= o.Left && x < o.Right && y >= o.Top && y < o.Bottom) return true;
            }
            return false;
        }

        void StepGarlands(float dt)
        {
            float sec = dt / 60f;
            foreach (var g in Garlands) g.Alive = false;
            if (Lights)
                for (int i = 0; i < Screens.Count; i++)
                {
                    var r = Screens[i];
                    LayoutGarland(-100 - i, true, r.Left + 14 * S, r.Right - 14 * S, r.Top + 1 * S, 0);
                }
            if (WinLights)
            {
                int n = 0;
                foreach (var l in Active)                          // Active 已经是从上到下排好的
                {
                    if (n >= MaxWinGarlands) break;
                    if (l.Rect.Width < 140 * S) continue;
                    int mid = l.Rect.Width / 2;
                    if (l.In(mid) && !l.Vis[mid]) continue;         // 窗口顶的中间被挡住了就不挂
                    LayoutGarland(l.Id, false, l.Rect.Left + 14 * S, l.Rect.Right - 14 * S, l.Rect.Top + 1.5f * S, l.Z);
                    n++;
                }
            }
            Garlands.RemoveAll(x => !x.Alive);

            // 鼠标经过：变亮 + 顺着鼠标方向晃（旁边的灯泡跟着轻轻晃）
            float mx = Cursor.X, my = Cursor.Y;
            if (!garInit) { garPrevX = mx; garPrevY = my; garInit = true; }
            float mvx = mx - garPrevX, mvy = my - garPrevY;
            float speed = (float)Math.Sqrt(mvx * mvx + mvy * mvy);
            garPrevX = mx; garPrevY = my;
            float rest = Clamp(Wind * 0.05f, -0.12f, 0.12f);
            foreach (var g in Garlands)
            {
                float len = BulbLen(g, S), reach = 20f * S * g.K;
                bool near = speed > 0.6f && mx > g.Left - reach && mx < g.Right + reach && my > g.Y - reach && my < g.Y + g.Sag + len + reach;
                for (int i = 0; i < g.Bulbs.Count; i++)
                {
                    var b = g.Bulbs[i];
                    b.Touch = Math.Max(0, b.Touch - sec);
                    if (near && b.Touch <= 0 && b.Vis)
                    {
                        float cx = b.PX + (float)Math.Sin(b.Ang) * len, cy = b.PY + (float)Math.Cos(b.Ang) * len;
                        if (D2(mx, my, cx, cy) < reach * reach)
                        {
                            float dir = Math.Abs(mvx) > 0.3f ? Math.Sign(mvx) : (Rnd.Next(2) == 0 ? -1 : 1);
                            float kick = dir * Math.Min(6.5f, 3.0f + speed * 0.12f / S);
                            TouchBulb(b, kick, 1f);
                            if (i > 0) TouchBulb(g.Bulbs[i - 1], kick * 0.45f, 0.55f);
                            if (i + 1 < g.Bulbs.Count) TouchBulb(g.Bulbs[i + 1], kick * 0.45f, 0.55f);
                            for (int k = 0; k < 2; k++) Spark(cx + (float)(Rnd.NextDouble() - 0.5) * 8 * S, cy + (float)(Rnd.NextDouble() * 6) * S, (2.5f + (float)Rnd.NextDouble() * 2) * S, 2);
                        }
                    }
                    // 阻尼弹簧：晃几下慢慢停（和 Mac 版 0.44 → -0.28 → 0.14 → -0.05 → 0 差不多）
                    float target = rest + 0.025f * (float)Math.Sin(T * 1.1f + b.Phase);
                    b.AngV += (-36f * (b.Ang - target) - 2.4f * b.AngV) * sec;
                    b.Ang = Clamp(b.Ang + b.AngV * sec, -0.95f, 0.95f);
                    b.Boost = Math.Max(0, b.Boost - 1.65f * sec);
                    b.Vis = g.Top || !(Occluded(b.PX, b.PY, g.Z) || Occluded(b.PX + (float)Math.Sin(b.Ang) * len, b.PY + len, g.Z));
                }
            }
        }

        void TouchBulb(Bulb b, float kick, float boost)
        {
            b.AngV += kick;
            b.Boost = Math.Max(b.Boost, boost);
            if (boost >= 1f) b.Touch = 0.22f;
        }

        public bool GarlandsBusy
        {
            get
            {
                foreach (var g in Garlands) foreach (var b in g.Bulbs) if (b.Boost > 0.02f || Math.Abs(b.AngV) > 0.08f) return true;
                return false;
            }
        }

        // ================= 礼物：拆开 / 小奖品 =================
        public static readonly object TreeTok = new object();

        public void OpenGift(Gift g, Pet by)
        {
            if (g.State == 2 || g.Dead) return;
            ReleaseGift(g);
            g.State = 2; g.OpenT = 0; g.VX = 0; g.VY = 0; g.Rot = 0;
            StatGifts++;
            var pz = new Prize(); pz.X = g.X; pz.Y0 = g.Y - g.H * 0.2f; pz.Kind = Rnd.Next(4); pz.Life = 2.8f;
            if (Prizes.Count < 12) Prizes.Add(pz);
            for (int i = 0; i < 5; i++) Spark(g.X + (float)(Rnd.NextDouble() - 0.5) * g.W * 1.6f, g.Y - g.H * (0.4f + (float)Rnd.NextDouble() * 0.6f), (6 + (float)Rnd.NextDouble() * 4) * S, 1);
            for (int i = 0; i < 7; i++)
            {
                double a = -Math.PI * (0.1 + Rnd.NextDouble() * 0.8);
                Spark(g.X + (float)Math.Cos(a) * g.W, g.Y + (float)Math.Sin(a) * g.W, (5 + (float)Rnd.NextDouble() * 5) * S, 0);
            }
            BurstN(g.X, g.Y - g.H * 0.3f, 18);
            if (by != null) { by.JoyT = 1.6f; }
        }

        void ReleaseGift(Gift g)
        {
            if (g.Carrier != null) { if (g.Carrier.Carry == g) g.Carrier.Carry = null; g.Carrier = null; }
            if (g.Claim != null) { if (g.Claim.Target == g) g.Claim.Target = null; g.Claim = null; }
        }

        // 彩纸：数量可调的版本（原来的 Burst 固定 8 颗星）
        void BurstN(float x, float y, int n)
        {
            for (int i = 0; i < n && Confettis.Count < 260; i++)
            {
                var c = new Confetti();
                double a = -Math.PI * (0.05 + Rnd.NextDouble() * 0.9), sp = (2.5 + Rnd.NextDouble() * 4.5) * S;
                c.X = x; c.Y = y; c.VX = (float)(Math.Cos(a) * sp); c.VY = (float)(Math.Sin(a) * sp) - 2f * S;
                c.Rot = (float)(Rnd.NextDouble() * 6.28); c.VR = (float)(Rnd.NextDouble() - 0.5) * 0.4f;
                c.Life = 1.8f + (float)Rnd.NextDouble(); c.Color = Rnd.Next(6);
                Confettis.Add(c);
            }
        }

        void StepPrizes(float dt)
        {
            float sec = dt / 60f;
            for (int i = Prizes.Count - 1; i >= 0; i--)
            {
                var p = Prizes[i];
                p.T += sec;
                if (p.T >= p.Life) Prizes.RemoveAt(i);
            }
        }

        // 奖品现在的位置：0.7 秒弹上去（带一点回弹），然后轻轻上下浮
        public float PrizeY(Prize p)
        {
            float t = Clamp(p.T / 0.7f, 0, 1);
            float e = 1 - (1 - t) * (1 - t) * (1 - t);
            return p.Y0 - (46f * e + (float)Math.Sin(p.T * 3) * 2.5f * Math.Min(1, p.T)) * S;
        }

        // ================= 小伙伴搬礼物 =================
        bool StartGiftErrand(Pet p, Ledge L)
        {
            Gift best = null; float bd = 650 * S;
            foreach (var g in Gifts)
            {
                if (g.State != 1 || g.On != L || g.Claim != null || g.Carrier != null || g.Dead) continue;
                float d = Math.Abs(g.X - p.X);
                if (d < bd) { bd = d; best = g; }
            }
            if (best == null) return false;
            best.Claim = p; p.Target = best;
            p.Act = Pet.GiftAct; p.Stage = 1; p.ActT = 14f;
            return true;
        }

        void EndErrand(Pet p, bool drop)
        {
            var g = p.Carry;
            if (g != null && drop) { g.State = 0; g.VY = -2f * S; g.VX = p.Dir * 0.6f * S; g.Bounced = true; }
            if (g != null) { g.Carrier = null; g.Claim = null; }
            if (p.Target != null) { p.Target.Claim = null; p.Target = null; }
            p.Carry = null; p.Stage = 0; p.GiftMan = null;
            p.Act = Pet.Idle; p.ActT = 1 + (float)Rnd.NextDouble() * 2;
        }

        // 走向 x；到了返回 true；走不过去（窗口边、屏幕边）就放弃
        bool WalkTo(Pet p, float x, float dt, Ledge L, out bool stuck)
        {
            stuck = false;
            float dx = x - p.X;
            if (Math.Abs(dx) < Math.Max(3f * S, p.W * 0.15f)) return true;
            p.Dir = dx > 0 ? 1 : -1;
            float step = Math.Min(Math.Abs(dx), PetSpeed(p) * dt * (p.Carry != null ? 0.85f : 1f));
            float nx = p.X + p.Dir * step;
            if (Blocked(p, nx, p.W / 2) || nx < L.Rect.Left + p.W * 0.3f || nx > L.Rect.Right - p.W * 0.3f) { stuck = true; return false; }
            p.X = nx; p.Moving = true; p.Walk += step;
            return false;
        }

        void PetGift(Pet p, float dt, Ledge L)
        {
            bool stuck;
            if (p.ActT <= 0) { EndErrand(p, true); return; }
            if (p.Stage == 1)
            {
                var g = p.Target;
                if (g == null || g.Dead || g.State != 1 || g.On != L) { EndErrand(p, false); return; }
                if (!WalkTo(p, g.X - p.Dir * p.W * 0.1f, dt, L, out stuck)) { if (stuck) EndErrand(p, false); return; }
                // 举起来
                g.State = 3; g.Carrier = p; g.Claim = null; g.On = null; g.Rot = 0;
                p.Carry = g; p.Target = null; p.Stage = 2; p.ActT = 14f;
                p.GiftMan = null;
                double r = Rnd.NextDouble();
                bool treeHere = Tree && Grounds.Count > 0 && L == Grounds[PrimaryGround];
                if (treeHere && r < 0.55) p.GiftPlan = 0;
                else
                {
                    Snowman m = null; float md = 700 * S;
                    foreach (var s in Men) if (s.State == 1 && s.On == L && Math.Abs(s.X - p.X) < md) { md = Math.Abs(s.X - p.X); m = s; }
                    if (m != null && r < 0.8) { p.GiftPlan = 1; p.GiftMan = m; }
                    else { p.GiftPlan = 2; p.ActT = 1.3f + (float)Rnd.NextDouble(); }
                }
                return;
            }
            if (p.Carry == null) { EndErrand(p, false); return; }
            if (p.GiftPlan == 0)
            {
                float tx = TreeX, side = p.X < tx ? -1 : 1;
                if (!WalkTo(p, tx + side * (30 * S * TreeScale + p.W * 0.5f), dt, L, out stuck)) { if (stuck) EndErrand(p, true); return; }
                p.Dir = -(int)side;
                var g = p.Carry; p.Carry = null; g.Carrier = null; g.Dead = true;
                HangGiftOnTree(g.Color);
                p.JoyT = 1.4f;
                EndErrand(p, false);
            }
            else if (p.GiftPlan == 1)
            {
                var m = p.GiftMan;
                if (m == null || m.Dead || m.State != 1 || !Men.Contains(m)) { p.GiftPlan = 2; p.ActT = 0.8f; return; }
                float side = p.X < m.X ? -1 : 1;
                if (!WalkTo(p, m.X + side * (m.RB + p.W * 0.55f), dt, L, out stuck)) { if (stuck) EndErrand(p, true); return; }
                // 放在雪人脚边，雪人高兴得跳舞
                var g = p.Carry; p.Carry = null; g.Carrier = null;
                g.State = 0; g.X = m.X + side * (m.RB * 0.6f); g.VX = 0; g.VY = -1.5f * S; g.Bounced = true; g.Life = 36;
                m.DanceT = Math.Max(m.DanceT, 3f); m.Wave = 2f;
                for (int i = 0; i < 4; i++) Spark(m.X + (float)(Rnd.NextDouble() - 0.5) * m.RB * 2, m.Bottom - m.RB * 2.2f - m.RH * (float)Rnd.NextDouble() * 2, (6 + (float)Rnd.NextDouble() * 3) * S, 1);
                p.JoyT = 1.4f;
                EndErrand(p, false);
            }
            else
            {
                if (p.ActT <= 0.35f)
                {
                    var g = p.Carry; p.Carry = null; g.Carrier = null;
                    g.X = p.X + p.Dir * p.W * 0.2f; g.Y = p.Bottom - g.H * 0.5f;
                    OpenGift(g, p);
                    EndErrand(p, false);
                }
            }
        }

        // ================= 圣诞树 =================
        public int TreeGifts;
        public readonly List<int> TreeHung = new List<int>();
        public float TreeShakeT, TreeScale = 1f;
        readonly List<float> treeTaps = new List<float>();
        readonly List<float> petTaps = new List<float>();

        public float TreeX { get { if (Grounds.Count == 0) return VS.Right - 70 * S; var L = Grounds[PrimaryGround]; return L.Rect.Right - 70 * S; } }
        public float TreeBaseY
        {
            get
            {
                if (Grounds.Count == 0) return VS.Bottom;
                var L = Grounds[PrimaryGround];
                int i = Math.Max(0, Math.Min(L.H.Length - 1, L.Idx(TreeX)));
                return L.Rect.Top - L.H[i] * 0.6f + 2 * S;
            }
        }

        bool TreeHit(PointF p)
        {
            if (!Tree || Grounds.Count == 0) return false;
            float x = TreeX, by = TreeBaseY, k = TreeScale * S;
            if (p.Y > by || p.Y < by - 104 * k) return false;
            float up = (by - p.Y) / k;                  // 离地多高（设计单位）
            float half = up < 14 ? 8 : Math.Max(6, 38 - up * 0.33f);
            return Math.Abs(p.X - x) < half * k;
        }

        internal void HangGiftOnTree(int color)
        {
            TreeGifts++; TreeHung.Add(color);
            float x = TreeX, y = TreeBaseY - 60 * S * TreeScale;
            for (int i = 0; i < 6; i++) Spark(x + (float)(Rnd.NextDouble() - 0.5) * 50 * S, y + (float)(Rnd.NextDouble() - 0.5) * 60 * S, (3 + (float)Rnd.NextDouble() * 3) * S, 2);
            Spark(x, y - 40 * S, 9 * S, 1);
            if (TreeGifts >= 9) TreeBurst();
        }

        // 挂满了：“砰”一下，礼物全飞出去
        void TreeBurst()
        {
            float x = TreeX, by = TreeBaseY;
            float y = by - 60 * S * TreeScale;
            foreach (int c in TreeHung)
            {
                var g = NewGift(x + (float)(Rnd.NextDouble() - 0.5) * 40 * S, y + (float)(Rnd.NextDouble() - 0.5) * 40 * S, c);
                g.VX = (float)(Rnd.NextDouble() - 0.5) * 7 * S; g.VY = -(5 + (float)Rnd.NextDouble() * 4) * S; g.VR = (float)(Rnd.NextDouble() - 0.5) * 0.2f;
                if (Gifts.Count < MaxGifts) Gifts.Add(g);
            }
            TreeGifts = 0; TreeHung.Clear();
            BurstN(x, y, 50);
            AddFx(7, x, y, 30 * S, 1.2f);
            TreeShakeT = 1.2f;
        }

        void TapTree()
        {
            float x = TreeX, by = TreeBaseY, k = TreeScale * S;
            TreeShakeT = 0.9f;
            for (int i = 0; i < 4; i++) Spark(x + (float)(Rnd.NextDouble() - 0.5) * 40 * k, by - (70 + (float)Rnd.NextDouble() * 40) * k, (6 + (float)Rnd.NextDouble() * 4) * S, 1);
            // 树枝上的雪抖下来
            for (int i = 0; i < 14 && Flakes.Count < 2600; i++)
                Flakes.Add(Chunk(x + (float)(Rnd.NextDouble() - 0.5) * 60 * k, by - (float)(10 + Rnd.NextDouble() * 80) * k, (float)(1.2 + Rnd.NextDouble() * 1.4) * S, (float)(Rnd.NextDouble() - 0.5) * 1.6f * S, -(float)Rnd.NextDouble() * 1.2f * S));
            treeTaps.Add(T);
            treeTaps.RemoveAll(t => T - t > 1.4f);
            if (treeTaps.Count >= 3)
            {
                treeTaps.Clear();
                float cy = by - 55 * k;
                AddFx(7, x, cy, 30 * S, 1.6f);
                for (int i = 0; i < 16; i++)
                {
                    double a = i * Math.PI * 2 / 16;
                    float rr = (50 + (float)Rnd.NextDouble() * 40) * S;
                    Spark(x + (float)Math.Cos(a) * rr, cy + (float)Math.Sin(a) * rr * 0.8f, (6 + (float)Rnd.NextDouble() * 6) * S, 0);
                }
                for (int i = 0; i < 10; i++) Spark(x + (float)(Rnd.NextDouble() - 0.5) * 120 * S, cy + (float)(Rnd.NextDouble() - 0.5) * 100 * S, (3 + (float)Rnd.NextDouble() * 3) * S, 2);
            }
        }

        // ================= 点小伙伴：轮流三种反应；连点三下放烟花 =================
        void PetClicked(Pet pet)
        {
            pet.React = (pet.React + 1) % 3;
            pet.State = 0; pet.On = null;
            switch (pet.React)
            {
                case 1:   // 转圈跳 + 爱心
                    pet.VX = 0; pet.VY = -7f * S; pet.JoyT = 1.6f;
                    pet.SpinV = pet.Dir * 0.27f;
                    for (int i = 0; i < 4; i++) Spark(pet.X + (float)(Rnd.NextDouble() - 0.5) * pet.W, pet.Bottom - pet.H * (1.0f + (float)Rnd.NextDouble() * 0.3f), (6 + (float)Rnd.NextDouble() * 3) * S, 1);
                    break;
                case 2:   // 压扁再弹起来，扑起一团雪
                    pet.VX = 0; pet.VY = -4.2f * S; pet.SquashT = 0.25f; pet.JoyT = 1f;
                    for (int i = 0; i < 8 && Flakes.Count < 2600; i++)
                        Flakes.Add(Chunk(pet.X + (float)(Rnd.NextDouble() - 0.5) * pet.W, pet.Bottom - 2 * S, (float)(1.0 + Rnd.NextDouble() * 1.3) * S, (float)(Rnd.NextDouble() - 0.5) * 3.2f * S, -(float)(1.5 + Rnd.NextDouble() * 2.5) * S));
                    for (int i = 0; i < 5; i++) Spark(pet.X + (float)(Rnd.NextDouble() - 0.5) * pet.W * 1.4f, pet.Bottom - (float)Rnd.NextDouble() * pet.H * 0.4f, (4 + (float)Rnd.NextDouble() * 3) * S, 0);
                    break;
                default:  // 跳一下，往天上扔个雪球
                    pet.VX = 0; pet.VY = -4.5f * S; pet.JoyT = 1f;
                    if (Balls.Count + Men.Count < MaxObjects)
                    {
                        var b = new Ball();
                        b.R = 5.5f * S; b.X = pet.X + pet.Dir * pet.W * 0.4f; b.Y = pet.Bottom - pet.H * 0.95f;
                        b.VX = pet.Dir * (1.5f + (float)Rnd.NextDouble() * 2) * S; b.VY = -(9 + (float)Rnd.NextDouble() * 2) * S;
                        b.State = 0; b.Thrown = true; b.Owner = pet;
                        Balls.Add(b);
                    }
                    break;
            }
            petTaps.Add(T);
            petTaps.RemoveAll(t => T - t > 2f);
            if (petTaps.Count >= 3)
            {
                petTaps.Clear();
                Firework(pet.X, pet.Bottom - pet.H * 3.2f);
                Firework(pet.X + (Rnd.Next(2) == 0 ? -1 : 1) * (90 + (float)Rnd.NextDouble() * 60) * S, pet.Bottom - pet.H * 4.2f);
                foreach (var o in Pets)
                    if (o.State == 1) { AbortBuild(o); o.State = 0; o.On = null; o.VY = -(6 + (float)Rnd.NextDouble() * 2) * S; o.JoyT = 2f; }
            }
        }

        // 控制窗口的“放烟花”按钮：主屏上方放三朵
        public void FireworkShow()
        {
            var r = Screens.Count > 0 ? Screens[Math.Min(PrimaryGround, Screens.Count - 1)] : VS;
            for (int i = 0; i < 3; i++)
                Firework(r.Left + r.Width * (0.25f + 0.25f * i) + (float)(Rnd.NextDouble() - 0.5) * 80 * S, r.Top + r.Height * (0.2f + (float)Rnd.NextDouble() * 0.15f));
        }

        public void Firework(float x, float y)
        {
            Spark(x, y, 16 * S, 0);   // 中间先亮一下
            int col = Rnd.Next(5);
            for (int i = 0; i < 34; i++)
            {
                double a = i * Math.PI * 2 / 34 + Rnd.NextDouble() * 0.1;
                float sp = (3.2f + (float)Rnd.NextDouble() * 2.6f) * S;
                var f = AddFx(8, x, y, 2.2f * S, 1.1f + (float)Rnd.NextDouble() * 0.5f);
                if (f == null) break;
                f.VX = (float)Math.Cos(a) * sp; f.VY = (float)Math.Sin(a) * sp; f.Color = Rnd.Next(3) == 0 ? Rnd.Next(5) : col;
            }
        }

        // ================= 每帧多做的事 =================
        void StepExtras(float dt)
        {
            float sec = dt / 60f;
            blizzardT = Math.Max(0, blizzardT - sec);
            TreeShakeT = Math.Max(0, TreeShakeT - sec);
            float want = 1f + 0.09f * TreeGifts;
            TreeScale += (want - TreeScale) * Math.Min(1, 4f * sec);
            StepGarlands(dt);
            StepPrizes(dt);
            if (Meteors)
            {
                meteorTimer -= sec;
                if (meteorTimer <= 0 && Screens.Count > 0)
                {
                    meteorTimer = 80 + (float)Rnd.NextDouble() * 140;
                    var r = Screens[Rnd.Next(Screens.Count)];
                    float dir = Rnd.Next(2) == 0 ? -1 : 1;
                    var f = AddFx(9, r.Left + r.Width * (dir > 0 ? 0.1f : 0.9f) * (float)(0.6 + Rnd.NextDouble() * 0.6), r.Top + (40 + (float)Rnd.NextDouble() * 160) * S, 3 * S, 1.3f);
                    if (f != null) { f.VX = dir * (13 + (float)Rnd.NextDouble() * 5) * S; f.VY = (4.5f + (float)Rnd.NextDouble() * 2.5f) * S; }
                }
            }
        }

        public void MakeSnowmanNow()
        {
            if (Grounds.Count == 0 || Men.Count >= MaxMen || Balls.Count + Men.Count + 2 > MaxObjects) return;
            var L = Grounds[PrimaryGround];
            float x = L.Rect.Left + L.Rect.Width * (0.25f + (float)Rnd.NextDouble() * 0.45f);
            float floor = FloorAt(x, L.Rect.Top - 10);
            var lower = new Ball(); lower.R = (20 + (float)Rnd.NextDouble() * 6) * S; lower.X = x; lower.Y = floor - lower.R * 0.97f; lower.On = L;
            var upper = new Ball(); upper.R = lower.R * 0.68f; upper.X = x; upper.Y = lower.Y - lower.R;
            MakeSnowman(lower, upper);
            var m = Men[Men.Count - 1];
            m.State = 0; m.Bottom -= 160 * S; m.VY = 0; m.VX = 0; m.On = null;   // 从上面“噗”地落下来
            AddFx(4, x, floor - 20 * S, 40 * S, 0.5f);
        }

        // 积雪厚度改了：现有的积雪也按新的上限
        public void ApplyDepth()
        {
            foreach (var l in Grounds) { l.Max = 20f * S * DepthK; for (int i = 0; i < l.H.Length; i++) l.H[i] = Math.Min(l.H[i], l.Max); }
            foreach (var l in WinLedges.Values) { l.Max = 14f * S * DepthK; for (int i = 0; i < l.H.Length; i++) l.H[i] = Math.Min(l.H[i], l.Max); }
        }
    }

    public static partial class Draw
    {
        // ---------- 彩灯：照 Mac 版画法——深绿电线、金色灯座、水滴灯泡、柔光、高光 ----------
        static readonly Color[][] Palettes = {
            new[] { Color.FromArgb(240, 50, 60), Color.FromArgb(40, 200, 95), Color.FromArgb(255, 200, 45), Color.FromArgb(60, 140, 255), Color.FromArgb(255, 130, 40) },
            new[] { Color.FromArgb(255, 214, 140), Color.FromArgb(255, 178, 86), Color.FromArgb(255, 238, 196), Color.FromArgb(255, 150, 70), Color.FromArgb(255, 200, 110) },
            new[] { Color.FromArgb(170, 225, 255), Color.FromArgb(110, 180, 255), Color.FromArgb(236, 248, 255), Color.FromArgb(160, 165, 255), Color.FromArgb(120, 235, 240) },
            new[] { Color.FromArgb(255, 120, 180), Color.FromArgb(110, 230, 185), Color.FromArgb(255, 235, 120), Color.FromArgb(190, 150, 255), Color.FromArgb(255, 165, 120) } };

        static void DrawGarland(Garland gl, Rectangle sf)
        {
            float k = gl.K, len = Sim.BulbLen(gl, S);
            if (!Hits(sf, (gl.Left + gl.Right) / 2, gl.Y, (gl.Right - gl.Left) / 2 + 30 * S)) return;
            // 电线：一段一段画，被挡住的地方断开
            var wire = P(C(235, 24, 70, 38), Math.Max(1.2f, 1.5f * S * Math.Min(1.2f, k)));
            var pts = new List<PointF>();
            float stepX = 6 * S;
            for (float x = gl.Left; ; x += stepX)
            {
                if (x > gl.Right) x = gl.Right;
                float f = ((x - gl.Left) % gl.SwagW) / gl.SwagW;
                if (x >= gl.Right) f = 1;
                float y = gl.Y + gl.Sag * Sin(Math.PI * f);
                bool vis = gl.Top || !sim.OccludedPublic(x, y, gl.Z);
                if (vis) pts.Add(new PointF(x, y));
                else { if (pts.Count >= 2) g.DrawLines(wire, pts.ToArray()); pts.Clear(); }
                if (x >= gl.Right) break;
            }
            if (pts.Count >= 2) g.DrawLines(wire, pts.ToArray());
            // 挂钩：每段的两头
            int n = (int)Math.Round((gl.Right - gl.Left) / gl.SwagW);
            for (int s2 = 0; s2 <= n; s2++)
            {
                float hx = gl.Left + gl.SwagW * s2;
                if (gl.Top || !sim.OccludedPublic(hx, gl.Y, gl.Z)) Ell(B(255, 20, 60, 32), hx, gl.Y, 2.2f * S * k, 2.2f * S * k);
            }

            var pal = Palettes[Math.Max(0, Math.Min(3, sim.LightPalette))];
            curPalette = sim.LightPalette;
            // 闪烁照 Mac 版 stepGarlands：每个灯泡一直按正弦明暗，相邻灯泡相位差 0.85，
            // 所以亮光会顺着灯串一波一波流过去；主要变的是外面那圈光晕（亮度和大小），灯泡本身跟着明暗
            float tw = TwinkleK(sim.Twinkle);
            float freq = 1.2f + tw * 7.8f, amp = 0.22f + tw * 0.65f;
            for (int i = 0; i < gl.Bulbs.Count; i++)
            {
                var b = gl.Bulbs[i];
                if (!b.Vis) continue;
                Color c = pal[b.Color % pal.Length];
                float s = 0.5f + 0.5f * Sin(sim.T * freq + i * 0.85f);
                float glowA = Sim.Clamp((1 - amp) + amp * s + b.Boost * 0.65f, 0.18f, 1f);
                float glowK = 0.85f + 0.28f * s + b.Boost * 0.55f;
                float core = Math.Min(1f, 0.55f + 0.45f * glowA + b.Boost * 0.35f);
                DrawBulb(b.PX, b.PY, b.Ang, k * (1 + 0.22f * b.Boost), c, glowA, glowK, core, b.Boost);
            }
            float ext = 32 * S * k;   // 柔光最大（鼠标划过时）半径约 27
            Dirty(gl.Left - ext, gl.Y - 4 * S, gl.Right - gl.Left + ext * 2, gl.Sag + len + ext * 2 + 6 * S);
        }

        static readonly PointF[] dropPts = new PointF[16];

        // ---------- 彩灯柔光贴图 ----------
        // Mac 的 makeBulbTexture：白色径向渐变，透明度 1 → 0.72（24% 处）→ 0.18（56% 处）→ 0（边上）。
        // Windows 上按当前配色的每种颜色、12 档浓淡各预先画一张，画的时候直接缩放贴上去（不用每帧算渐变）
        const int GlowLv = 12;
        static Bitmap[] glowSprites; static Color[] glowPal; static int glowPx;
        static int curPalette;
        public static Action<Graphics, Color, float, float, float, float> GlowPreview;   // 只给 Mac 上的出图检查用
        static float GlowProfile(float d)
        {
            if (d >= 1) return 0;
            if (d < 0.24f) return 1 - (1 - 0.72f) * d / 0.24f;
            if (d < 0.56f) return 0.72f - (0.72f - 0.18f) * (d - 0.24f) / 0.32f;
            return 0.18f * (1 - (d - 0.56f) / 0.44f);
        }
        static void BuildGlow(Color[] pal)
        {
            if (glowSprites != null) foreach (var b in glowSprites) if (b != null) b.Dispose();
            glowPal = pal; glowPx = 32;   // 贴的时候会放大到 28~54 像素，渐变很平滑，看不出差别；小一点第一次生成更快
            glowSprites = new Bitmap[pal.Length * GlowLv];
            float h = glowPx * 0.5f;
            for (int ci = 0; ci < pal.Length; ci++)
                for (int lv = 0; lv < GlowLv; lv++)
                {
                    var bmp = new Bitmap(glowPx, glowPx, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                    float k = 0.85f * (lv + 1) / GlowLv;     // 叠在桌面上不是 Mac 的“相加”混合，最浓压到 0.85，免得一团实色
                    for (int y = 0; y < glowPx; y++)
                        for (int x = 0; x < glowPx; x++)
                        {
                            float dx = x + 0.5f - h, dy = y + 0.5f - h;
                            int a = (int)(255 * k * GlowProfile((float)Math.Sqrt(dx * dx + dy * dy) / h));
                            bmp.SetPixel(x, y, Color.FromArgb(Math.Max(0, Math.Min(255, a)), pal[ci].R, pal[ci].G, pal[ci].B));
                        }
                    glowSprites[ci * GlowLv + lv] = bmp;
                }
        }
        static void DrawGlow(Color c, float x, float y, float r, float a)
        {
            if (a <= 0.01f || r < 1) return;
            if (UseSprites)
            {
                var pal = Palettes[Math.Max(0, Math.Min(3, curPalette))];
                if (glowSprites == null || glowPal != pal) BuildGlow(pal);
                int ci = Array.IndexOf(pal, c);
                if (ci >= 0)
                {
                    int lv = Math.Max(0, Math.Min(GlowLv - 1, (int)Math.Round(a * GlowLv) - 1));
                    g.DrawImage(glowSprites[ci * GlowLv + lv], x - r, y - r, r * 2, r * 2);
                    return;
                }
            }
            // 出图检查（没有贴图）时：检查程序能画真渐变就交给它；不然四圈叠起来，叠出来的浓淡接近上面那条渐变
            if (GlowPreview != null) { GlowPreview(g, c, x, y, r, a); return; }
            float k = 0.85f * a;
            Ell(B((int)(255 * k * 0.09f), c.R, c.G, c.B), x, y, r, r);
            Ell(B((int)(255 * k * 0.29f), c.R, c.G, c.B), x, y, r * 0.56f, r * 0.56f);
            Ell(B((int)(255 * k * 0.31f), c.R, c.G, c.B), x, y, r * 0.36f, r * 0.36f);
            Ell(B((int)(255 * k * 0.67f), c.R, c.G, c.B), x, y, r * 0.24f, r * 0.24f);
        }

        // 四档对应 Mac“闪烁频率”滑条的四段（慢呼吸 / 微暖 / 欢快 / 派对），中间那档 0.45 是 Mac 的默认值
        public static float TwinkleK(int level) { return level <= 0 ? 0.12f : (level == 1 ? 0.45f : (level == 2 ? 0.68f : 0.92f)); }

        static void DrawBulb(float px, float py, float ang, float k, Color c, float glowA, float glowK, float core, float boost)
        {
            float sa = Sin(ang), ca = Cos(ang);
            float cap = 3.4f * S * k, rb = 3.5f * S * k;
            // 局部坐标 (lx 向右, ly 沿着灯泡往下) → 屏幕坐标
            // 灯座
            float cw = 2.3f * S * k;
            Poly(B(255, 196, 160, 64),
                px + ca * -cw, py - sa * -cw,
                px + ca * cw, py - sa * cw,
                px + ca * cw + sa * cap, py - sa * cw + ca * cap,
                px + ca * -cw + sa * cap, py - sa * -cw + ca * cap);
            // 灯泡中心
            float cy0 = cap + rb * 0.95f;
            float bx = px + sa * cy0, by = py + ca * cy0;
            // 光晕：和 Mac 一样是一张径向柔光贴图（中间亮、往外慢慢淡没，没有硬边），染成灯泡的颜色，
            // 大小 = 灯泡宽的 4.6 倍 × 闪烁缩放，浓淡 = 闪烁亮度。一个灯泡只贴一张图，慢电脑上也照样画
            float gx = bx, gy = by + ca * rb * 0.3f, gr = rb * 4.6f * glowK;
            DrawGlow(c, gx, gy, gr, glowA);
            float l = core;
            // 水滴形灯泡：上半圆 + 往下收成尖
            int n = 0;
            for (int i = 0; i <= 8; i++)
            {
                double ph = Math.PI + Math.PI * i / 8.0;          // 从左边经过上面到右边
                float lx = (float)Math.Cos(ph) * rb, ly = (float)Math.Sin(ph) * rb * 0.9f;
                dropPts[n++] = new PointF(bx + ca * lx + sa * ly, by - sa * lx + ca * ly);
            }
            float[] tx = { 0.82f, 0.5f, 0f, -0.5f, -0.82f }, ty = { 0.95f, 1.6f, 1.95f, 1.6f, 0.95f };
            for (int i = 0; i < tx.Length; i++)
            {
                float lx = tx[i] * rb, ly = ty[i] * rb;
                dropPts[n++] = new PointF(bx + ca * lx + sa * ly, by - sa * lx + ca * ly);
            }
            var pts = new PointF[n]; Array.Copy(dropPts, pts, n);
            // 灯泡本身：Mac 是透明度 0.55~1 盖在背景上，这里直接按这个比例压暗；最亮的时候往白里提一点（像灯芯发光）
            float dim = l, up = Math.Max(0, glowA - 0.9f) * 1.6f + boost * 0.25f;
            g.FillPolygon(B(255, (int)Math.Min(255, c.R * dim + (255 - c.R) * up), (int)Math.Min(255, c.G * dim + (255 - c.G) * up), (int)Math.Min(255, c.B * dim + (255 - c.B) * up)), pts);
            // 高光
            Ell(B((int)(220 * Math.Min(1, 0.4f + l * 0.6f)), 255, 255, 255), bx - ca * rb * 0.38f - sa * rb * 0.2f, by + sa * rb * 0.38f - ca * rb * 0.2f, rb * 0.24f, rb * 0.36f);
        }

        // ---------- 礼物（4 种包装：盒盖、圆点/条纹、十字丝带、蝴蝶结） ----------
        static readonly Color[,] giftTheme = {
            { Color.FromArgb(220, 40, 50), Color.FromArgb(255, 214, 72), Color.FromArgb(255, 255, 255) },     // 红盒金带白点
            { Color.FromArgb(36, 150, 80), Color.FromArgb(228, 40, 50), Color.FromArgb(200, 240, 200) },      // 绿盒红带条纹
            { Color.FromArgb(56, 112, 220), Color.FromArgb(235, 240, 255), Color.FromArgb(255, 230, 120) },   // 蓝盒银带星星
            { Color.FromArgb(245, 186, 40), Color.FromArgb(205, 30, 45), Color.FromArgb(255, 245, 200) },     // 金盒红带
            { Color.FromArgb(150, 70, 200), Color.FromArgb(255, 214, 72), Color.FromArgb(240, 210, 255) } };  // 紫盒金带

        static void GiftBox(float w, float h, int theme, int a, float lidUp, float lidRot)
        {
            theme = ((theme % 5) + 5) % 5;
            Color body = giftTheme[theme, 0], rib = giftTheme[theme, 1], dec = giftTheme[theme, 2];
            float lidH = h * 0.26f;
            // 盒身
            g.FillRectangle(B(a, body.R, body.G, body.B), -w / 2, -h / 2 + lidH * 0.6f, w, h - lidH * 0.6f);
            g.FillRectangle(B(a * 2 / 5, 0, 0, 0), -w / 2, h / 2 - h * 0.12f, w, h * 0.12f);
            // 花纹
            if (theme == 0 || theme == 4)
            {
                for (int i = 0; i < 4; i++) Ell(B(a * 3 / 4, dec.R, dec.G, dec.B), -w * 0.33f + (i % 2) * w * 0.62f, -h * 0.02f + (i / 2) * h * 0.28f, w * 0.055f, w * 0.055f);
            }
            else if (theme == 1)
            {
                var sp = P(C(a * 3 / 5, dec.R, dec.G, dec.B), Math.Max(1, w * 0.06f));
                for (int i = 0; i < 3; i++) { float x = -w * 0.38f + i * w * 0.31f; Line(sp, x, -h * 0.15f, x + w * 0.12f, h * 0.38f); }
            }
            else if (theme == 2)
            {
                Star(-w * 0.3f, h * 0.15f, w * 0.09f, B(a, dec.R, dec.G, dec.B)); Star(w * 0.3f, h * 0.05f, w * 0.07f, B(a, dec.R, dec.G, dec.B));
            }
            var rb = B(a, rib.R, rib.G, rib.B);
            g.FillRectangle(rb, -w * 0.09f, -h / 2 + lidH * 0.6f, w * 0.18f, h - lidH * 0.6f);
            // 盒盖（打开时往上飞、歪一下）
            var st = g.Save();
            g.TranslateTransform(0, -h / 2 + lidH * 0.3f - lidUp);
            g.RotateTransform(lidRot);
            Color lid = Mix(body, Color.White, 0.12f);
            g.FillRectangle(B(a, lid.R, lid.G, lid.B), -w * 0.56f, -lidH * 0.5f, w * 1.12f, lidH);
            g.FillRectangle(B(a / 4, 0, 0, 0), -w * 0.56f, lidH * 0.3f, w * 1.12f, lidH * 0.2f);
            g.FillRectangle(rb, -w * 0.09f, -lidH * 0.5f, w * 0.18f, lidH);
            // 蝴蝶结
            Poly(rb, 0, -lidH * 0.5f, -w * 0.36f, -lidH * 0.5f - h * 0.24f, -w * 0.4f, -lidH * 0.5f + h * 0.02f);
            Poly(rb, 0, -lidH * 0.5f, w * 0.36f, -lidH * 0.5f - h * 0.24f, w * 0.4f, -lidH * 0.5f + h * 0.02f);
            Color kn = Mix(rib, Color.Black, 0.2f);
            Ell(B(a, kn.R, kn.G, kn.B), 0, -lidH * 0.5f, w * 0.08f, w * 0.08f);
            g.Restore(st);
        }

        static void DrawGift(Gift gf)
        {
            int a = 255;
            if (gf.State == 1 && gf.Life < 3) a = (int)(255 * Math.Max(0, gf.Life / 3));
            float sc = 1, lidUp = 0, lidRot = 0;
            if (gf.State == 2)
            {
                float t = Sim.Clamp(gf.OpenT / 0.45f, 0, 1);
                sc = 1 + 0.35f * t; a = (int)(255 * (1 - t * t));
                lidUp = gf.H * 1.2f * t; lidRot = 35 * t;
            }
            if (a <= 0) return;
            var st = g.Save();
            g.TranslateTransform(gf.X, gf.Y);
            g.RotateTransform(gf.Rot * 57.3f);
            g.ScaleTransform(sc, sc);
            GiftBox(gf.W, gf.H, gf.Color, a, lidUp, lidRot);
            g.Restore(st);
            float r = Math.Max(gf.W, gf.H) * sc;
            Dirty(gf.X - r, gf.Y - r * 1.2f - lidUp * sc, r * 2, r * 2.3f + lidUp * sc);
        }

        // ---------- 小奖品 ----------
        static void DrawPrize(Prize pz)
        {
            float y = sim.PrizeY(pz), x = pz.X;
            float fade = pz.T > pz.Life - 0.6f ? (pz.Life - pz.T) / 0.6f : 1;
            int a = (int)(255 * Sim.Clamp(fade, 0, 1));
            if (a <= 0) return;
            float wig = Sin(pz.T * 13) * 14 * (float)Math.Exp(-pz.T * 1.4f);
            float pop = Math.Min(1, pz.T / 0.25f);
            var st = g.Save();
            g.TranslateTransform(x, y);
            g.RotateTransform(wig);
            g.ScaleTransform(S * pop, S * pop);
            Ell(B(a / 4, 255, 240, 170), 0, 0, 17, 17);
            switch (pz.Kind)
            {
                case 0:   // 小熊
                    var fur = B(a, 170, 115, 70); var lt = B(a, 225, 185, 140);
                    Ell(fur, -6.5f, -8, 3.6f, 3.6f); Ell(fur, 6.5f, -8, 3.6f, 3.6f);
                    Ell(fur, 0, 5, 8, 7.5f); Ell(fur, 0, -3, 7.5f, 7);
                    Ell(lt, 0, 6, 4.5f, 4); Ell(lt, 0, -1, 3.4f, 2.6f);
                    Ell(B(a, 40, 30, 25), -2.8f, -4.5f, 1.1f, 1.1f); Ell(B(a, 40, 30, 25), 2.8f, -4.5f, 1.1f, 1.1f);
                    Ell(B(a, 40, 30, 25), 0, -1.8f, 1.3f, 1);
                    Poly(B(a, 220, 40, 50), -4, 1.5f, 0, 3, -4, 4.5f); Poly(B(a, 220, 40, 50), 4, 1.5f, 0, 3, 4, 4.5f);
                    break;
                case 1:   // 拐杖糖
                    var w = P(C(a, 250, 250, 250), 4.2f); var rd = P(C(a, 225, 35, 50), 4.2f);
                    Line(w, 2, 12, 2, -4); g.DrawArc(w, -6, -10, 8, 9, 0, -180);
                    for (int i = 0; i < 4; i++) Line(rd, 2, 11 - i * 4.5f, 2, 9.5f - i * 4.5f);
                    g.DrawArc(rd, -6, -10, 8, 9, -40, -40); g.DrawArc(rd, -6, -10, 8, 9, -130, -35);
                    break;
                case 2:   // 金星
                    Star(0, 0, 13, B(a, 255, 205, 50));
                    Star(0, 0, 7, B(a, 255, 238, 150));
                    Ell(B(a, 120, 80, 20), -2.5f, -1, 0.9f, 0.9f); Ell(B(a, 120, 80, 20), 2.5f, -1, 0.9f, 0.9f);
                    break;
                default:  // 铃铛
                    var gold = B(a, 245, 190, 50);
                    Poly(gold, -9, 7, -7, -2, -4, -8, 4, -8, 7, -2, 9, 7);
                    Ell(gold, 0, -8, 4, 2.6f);
                    g.FillRectangle(B(a, 205, 150, 30), -10, 6, 20, 2.6f);
                    Ell(B(a, 150, 100, 20), 0, 10, 2.4f, 2.4f);
                    Ell(B(a, 40, 160, 80), -3, -11, 3, 1.5f); Ell(B(a, 40, 160, 80), 3, -11, 3, 1.5f);
                    Ell(B(a * 3 / 4, 255, 245, 200), -3.5f, -1, 1.2f, 3);
                    break;
            }
            g.Restore(st);
            Dirty(x - 22 * S, y - 22 * S, 44 * S, 44 * S);
        }

        // ---------- 烟花火星 / 极光圈 / 流星 ----------
        static readonly Color[] fwColors = { Color.FromArgb(255, 90, 90), Color.FromArgb(255, 220, 80), Color.FromArgb(110, 230, 140), Color.FromArgb(120, 180, 255), Color.FromArgb(255, 130, 220) };

        static bool DrawFxExtra(Fx f)
        {
            float k = f.Life / Math.Max(0.01f, f.Max);
            if (f.Kind == 8)
            {
                Color c = fwColors[f.Color % fwColors.Length];
                int a = (int)(255 * Math.Min(1, k * 1.6f));
                Line(P(C(a / 2, c.R, c.G, c.B), f.R * 0.9f), f.X, f.Y, f.X - f.VX * 2.5f, f.Y - f.VY * 2.5f);
                Ell(B(a, Math.Min(255, c.R + 60), Math.Min(255, c.G + 60), Math.Min(255, c.B + 60)), f.X, f.Y, f.R, f.R);
                float ex = Math.Abs(f.VX) * 2.5f + f.R * 2, ey = Math.Abs(f.VY) * 2.5f + f.R * 2;
                Dirty(f.X - ex, f.Y - ey, ex * 2, ey * 2);
                return true;
            }
            if (f.Kind == 7)
            {
                // 极光圈：几圈彩色光环往外扩散
                float t = 1 - k, r = f.R + t * 120 * S;
                Color[] cs = { Color.FromArgb(120, 255, 200), Color.FromArgb(120, 200, 255), Color.FromArgb(200, 140, 255), Color.FromArgb(255, 160, 210) };
                for (int i = 0; i < cs.Length; i++)
                {
                    float rr = r * (1 - i * 0.12f);
                    int a = (int)(170 * k);
                    EllO(P(C(a, cs[i].R, cs[i].G, cs[i].B), (4.5f - i * 0.6f) * S), f.X, f.Y, rr, rr * 0.82f);
                }
                Ell(B((int)(50 * k), 200, 255, 230), f.X, f.Y, r * 0.7f, r * 0.58f);
                Dirty(f.X - r - 6 * S, f.Y - r - 6 * S, r * 2 + 12 * S, r * 2 + 12 * S);
                return true;
            }
            if (f.Kind == 9)
            {
                // 流星：亮头 + 渐隐的尾巴
                float sp = (float)Math.Sqrt(f.VX * f.VX + f.VY * f.VY);
                float ux = f.VX / sp, uy = f.VY / sp, tail = 130 * S;
                int a0 = (int)(255 * Math.Min(1, k * 2));
                for (int i = 0; i < 6; i++)
                {
                    float t0 = i / 6f, t1 = (i + 1) / 6f;
                    Line(P(C((int)(a0 * (1 - t0) * 0.8f), 220, 235, 255), (2.6f - i * 0.35f) * S), f.X - ux * tail * t0, f.Y - uy * tail * t0, f.X - ux * tail * t1, f.Y - uy * tail * t1);
                }
                Ell(B(a0 / 3, 200, 225, 255), f.X, f.Y, 7 * S, 7 * S);
                Ell(B(a0, 255, 255, 255), f.X, f.Y, 2.4f * S, 2.4f * S);
                float x0 = Math.Min(f.X, f.X - ux * tail), y0 = Math.Min(f.Y, f.Y - uy * tail);
                Dirty(x0 - 10 * S, y0 - 10 * S, Math.Abs(ux * tail) + 20 * S, Math.Abs(uy * tail) + 20 * S);
                return true;
            }
            return false;
        }
    }
}
