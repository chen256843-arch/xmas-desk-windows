// 圣诞桌面 XmasDesk —— 模拟逻辑（不依赖 Windows，可以单独测试）
// 写法参考：kunmumu/desktop-snow (MIT)、zeyu-snowtale/SnowTale (MIT)
// 注意：Windows 自带的 csc 只支持 C# 5，这里不要用 $"", ?. , => 成员, nameof 等新语法。
using System;
using System.Collections.Generic;
using System.Drawing;

namespace XmasDesk
{
    public class Flake
    {
        public float X, Y, VX, VY, R, Fall, Phase, Sway, Rot, Spin, VR;   // VR = 冰晶雪花看起来的半径
        public int Alpha, Kind, Design;                                     // Kind 0 圆点 1 六角冰晶
        public bool Near, Chunk;
    }

    // 一条能积雪的边：任务栏上沿（Ground）或某个窗口的上沿
    public class Ledge
    {
        public long Id; public Rectangle Rect; public bool Ground; public int Z; public float Max; public bool Seen;
        public float[] H; public bool[] Vis;
        public Ledge(long id, Rectangle r, bool ground, float max) { Id = id; Ground = ground; Max = max; Reset(r); }
        public void Reset(Rectangle r)
        {
            Rect = r;
            int n = Math.Max(1, r.Width);
            H = new float[n]; Vis = new bool[n];
            for (int i = 0; i < n; i++) Vis[i] = true;
        }
        public int Idx(float x) { return (int)Math.Floor(x) - Rect.Left; }
        public bool In(int i) { return i >= 0 && i < H.Length; }
    }

    public class WinInfo { public long Id; public Rectangle Rect; public bool HoldsSnow; }

    // State: 0 空中  1 静止  2 鼠标拿着  3 小动物在推/举
    // Soft = 从窗口边滚下去的：落地不摔碎
    public class Ball { public float X, Y, R, VX, VY, Rot, Age, SplatAge; public int State; public bool Thrown, Dead, Soft; public Pet Owner; public Ledge On; }

    public class Snowman
    {
        public float X, Bottom, RB, RH, VX, VY, Tilt, T, BlinkT, DanceT, Wave, Surprise;
        public int State, Style; public bool Thrown, Dead; public Ledge On;
    }

    // 小伙伴：0 企鹅 1 北极熊 2 姜饼人 3 小鹿
    public class Pet
    {
        public int Kind, State, Dir = 1, Act, Stage;      // State: 0 空中 1 站着 2 被拿着
        public float X, Bottom, VX, VY, H, W, T, ActT, BlinkT, HitT, JoyT, Cool, BuildCool, Tilt, Walk, ThrowT, LiftT, BuildR;
        public bool Chute, Brave, Moving;
        // 特效用：SnowT 脸上糊着雪 / AngryT 生气 / SquashT 被砸扁 / SpinV 被砸飞时转圈 / ChuteT 开伞动画 / Air 被拎起来离地多高 / AlarmT 刚被拎起来
        public float SnowT, SnowSide, AngryT, SquashT, SpinV, ChuteT = 1, Air, AlarmT, SweatCool, HeldT;
        public Ball Work, Base; public Ledge On;
        public object Revenge; public bool RevengeCursor;
        // 搬礼物：Target 要去拿的 / Carry 举着的 / GiftPlan 0 挂树 1 送雪人 2 自己拆；React 点一下的反应轮到第几种
        public Gift Target, Carry; public int GiftPlan, React; public Snowman GiftMan;
        public const int Idle = 0, WalkAct = 1, ThrowAct = 2, BuildAct = 3, GiftAct = 4;
    }

    // State: 0 空中 1 落地 2 正在拆开 3 被小伙伴举着
    public class Gift { public float X, Y, VX, VY, Rot, VR, W, H, Life, OpenT; public int State, Color; public bool Dead, Bounced; public Ledge On; public Pet Carrier, Claim; }
    public class Sparkle { public float X, Y, Life, Size, VY; public int Kind; }   // Kind 0 星光 1 爱心 2 金粉
    public class Splat { public float X, Y, R, Life; public int Seed; }
    public class Confetti { public float X, Y, VX, VY, Rot, VR, Life; public int Color; }
    // 短暂特效：0 砸中的“啪”星形 1 冲击圈 2 落地收起的降落伞 3 汗珠 4 开伞的一圈烟 5 速度线 6 落地慢慢化掉的冰晶
    public class Fx { public int Kind, Color; public float X, Y, VX, VY, R, Rot, Life, Max; }
    public class Plow { public Ledge L; public float X, Load, T; public int Style; }
    public class Sleigh { public float X, Y, BaseY, Dir, T, DropT; }

    public partial class Sim
    {
        public readonly Random Rnd;
        public Rectangle VS = new Rectangle(0, 0, 1920, 1080);
        public float S = 1f;
        public float T;                      // 总时间（秒）
        public float Wind, WindTarget;

        public readonly List<Flake> Flakes = new List<Flake>();
        public readonly List<Ball> Balls = new List<Ball>();
        public readonly List<Snowman> Men = new List<Snowman>();
        public readonly List<Pet> Pets = new List<Pet>();
        public readonly List<Gift> Gifts = new List<Gift>();
        public readonly List<Sparkle> Sparkles = new List<Sparkle>();
        public readonly List<Splat> Splats = new List<Splat>();
        public readonly List<Confetti> Confettis = new List<Confetti>();
        public readonly List<Fx> Fxs = new List<Fx>();
        public readonly List<Plow> Plows = new List<Plow>();
        public Sleigh Sleigh;

        public readonly List<Ledge> Grounds = new List<Ledge>();
        public readonly List<Ledge> Active = new List<Ledge>();
        public readonly Dictionary<long, Ledge> WinLedges = new Dictionary<long, Ledge>();
        public readonly List<Rectangle> Occluders = new List<Rectangle>();
        public readonly List<Rectangle> Screens = new List<Rectangle>();
        public int PrimaryGround;

        // ---- 设置 ----
        public int TargetCount = 180;
        public bool Accumulate = true, Play = true, Lights = true, Santa = true, Tree = true;
        public bool Snowing = true;          // 关掉 = 不再落新雪花（已经积的雪还在）
        public bool Crystals = true;         // 有没有六角冰晶大雪花
        public int WindMode;                 // 0 随机 1 无风 2 往左 3 往右
        public int PlowMinutes = 10;         // 0 = 不自动
        public int[] PetCounts = new int[] { 1, 1, 1, 1 };
        public const int MaxObjects = 24, MaxMen = 8, MaxGifts = 30;

        float santaTimer = 25f, plowTimer, plowFullCool;

        public Sim() { Rnd = new Random(); }
        public Sim(int seed) { Rnd = new Random(seed); }

        public float G { get { return 0.55f * S; } }

        // ================= 显示器 / 窗口 =================
        public void SetDisplay(Rectangle vs, List<Rectangle> screens, List<Rectangle> workAreas, int primary, float s)
        {
            // 正拿着东西时显示器变了（改分辨率、插拔屏幕）：先轻轻放下，免得又“被拿着”又在往下掉
            if (held != null) { hist.Clear(); moved = true; MouseUp(0); }
            rolling = null;
            VS = vs; S = Math.Max(0.5f, s);
            Screens.Clear(); Screens.AddRange(screens);
            Grounds.Clear();
            for (int i = 0; i < workAreas.Count; i++)
            {
                var wa = workAreas[i];
                var gl = new Ledge(-(i + 1), new Rectangle(wa.Left, wa.Bottom, wa.Width, 0), true, 20f * S * DepthK);
                // 一打开就有一层薄雪（像已经下了一阵子），马上就能捏雪球
                for (int j = 0; j < gl.H.Length; j++) gl.H[j] = (6f + 2.5f * (float)Math.Sin(j * 0.013 / S) + 1.5f * (float)Math.Sin(j * 0.051 / S + 1)) * S;
                Grounds.Add(gl);
            }
            PrimaryGround = Math.Max(0, Math.Min(Grounds.Count - 1, primary));
            Plows.Clear();
            foreach (var p in Pets) { p.On = null; p.State = 0; p.VX = 0; p.VY = 0; if (p.X < VS.Left || p.X > VS.Right) p.X = VS.Left + VS.Width / 2f; }
            // 关掉的屏幕上留下的雪球/雪人/礼物：直接去掉（不然会卡在看不见的地方）
            Balls.RemoveAll(b => !OnSomeScreen(b.X, b.Y));
            Men.RemoveAll(m => !OnSomeScreen(m.X, m.Bottom - m.RB));
            Gifts.RemoveAll(g => !OnSomeScreen(g.X, g.Y));
            if (held != null && !Balls.Contains(held as Ball) && !Men.Contains(held as Snowman) && !(held is Pet)) held = null;
            foreach (var b in Balls) b.On = null;
            foreach (var m in Men) m.On = null;
            foreach (var g in Gifts) g.On = null;
            if (Flakes.Count == 0) for (int i = 0; i < TargetCount; i++) Flakes.Add(NewFlake(true));
            SyncPets();
            ApplyPetSize();
        }

        bool OnSomeScreen(float x, float y)
        {
            foreach (var r in Screens) if (x >= r.Left && x < r.Right && y >= r.Top - 400 * S && y < r.Bottom) return true;
            return false;
        }

        // wins：从最上层到最下层
        public void SetWindows(List<WinInfo> wins)
        {
            Occluders.Clear(); Active.Clear();
            foreach (var l in WinLedges.Values) l.Seen = false;
            for (int z = 0; z < wins.Count; z++)
            {
                var w = wins[z];
                Occluders.Add(w.Rect);
                Ledge led;
                bool known = WinLedges.TryGetValue(w.Id, out led);
                if (!w.HoldsSnow || RecentlyReleased(w.Id))   // 刚收到“最小化/关掉”通知的窗口：动画放完之前别再积雪
                {
                    if (known) { ShakeOff(led); Detach(led); WinLedges.Remove(w.Id); }
                    continue;
                }
                if (!known) { led = new Ledge(w.Id, w.Rect, false, 14f * S * DepthK); WinLedges[w.Id] = led; }
                else if (led.Rect != w.Rect)
                {
                    int dx = w.Rect.Left - led.Rect.Left, dy = w.Rect.Top - led.Rect.Top;
                    bool sameWidth = w.Rect.Width == led.Rect.Width;
                    ShakeOff(led);                         // 一动窗口，上面的雪就被抖下来
                    if (sameWidth) Carry(led, dx, dy);      // 站在上面的雪人、小伙伴跟着窗口走
                    else Detach(led);
                    led.Reset(w.Rect);
                }
                led.Z = z; led.Seen = true;
                Active.Add(led);
            }
            var gone = new List<long>();
            foreach (var kv in WinLedges) if (!kv.Value.Seen) { ShakeOff(kv.Value); Detach(kv.Value); gone.Add(kv.Key); }
            foreach (var id in gone) WinLedges.Remove(id);

            // 被上层窗口挡住的那一段不显示、不积雪
            foreach (var l in Active)
            {
                for (int i = 0; i < l.Vis.Length; i++) l.Vis[i] = true;
                int y = l.Rect.Top - 1;
                for (int k = 0; k < l.Z && k < Occluders.Count; k++)
                {
                    var o = Occluders[k];
                    if (y < o.Top || y >= o.Bottom) continue;
                    int a = Math.Max(o.Left, l.Rect.Left) - l.Rect.Left, b = Math.Min(o.Right, l.Rect.Right) - l.Rect.Left;
                    for (int i = Math.Max(0, a); i < b && i < l.Vis.Length; i++) l.Vis[i] = false;
                }
            }
        }

        void Carry(Ledge l, int dx, int dy)
        {
            foreach (var b in Balls) if (b.On == l && b.State == 1) { b.X += dx; b.Y += dy; }
            foreach (var m in Men) if (m.On == l && m.State == 1) { m.X += dx; m.Bottom += dy; }
            foreach (var p in Pets) if (p.On == l && p.State == 1)
                {
                    p.X += dx; p.Bottom += dy;
                    if (p.Work != null && p.Work.State == 3) { p.Work.X += dx; p.Work.Y += dy; }
                }
            foreach (var g in Gifts) if (g.On == l && g.State == 1) { g.X += dx; g.Y += dy; }
        }

        void Detach(Ledge l)
        {
            foreach (var b in Balls) if (b.On == l) b.On = null;
            foreach (var m in Men) if (m.On == l) m.On = null;
            foreach (var p in Pets) if (p.On == l) p.On = null;
            foreach (var g in Gifts) if (g.On == l) g.On = null;
        }

        // x 处、fromY 往下最近的雪面
        public float SurfaceUnder(float x, float fromY, out Ledge best)
        {
            best = null;
            float bs = float.MaxValue;
            for (int pass = 0; pass < 2; pass++)
            {
                var list = pass == 0 ? Grounds : Active;
                foreach (var L in list)
                {
                    int idx = L.Idx(x);
                    if (!L.In(idx)) continue;
                    if (!L.Ground && !L.Vis[idx]) continue;
                    float s = L.Rect.Top - L.H[idx];
                    if (s < fromY || s >= bs) continue;
                    bs = s; best = L;
                }
            }
            return bs;
        }

        // (x, y) 所在那块屏幕的地面高度。上下排列的两块屏幕横坐标一样，所以必须看 y，不然拖不到下面那块屏幕。
        public float FloorAt(float x, float y)
        {
            Ledge best = null; float bestD = float.MaxValue;
            for (int i = 0; i < Grounds.Count; i++)
            {
                var G0 = Grounds[i];
                Rectangle scr = i < Screens.Count ? Screens[i] : Rectangle.FromLTRB(G0.Rect.Left, VS.Top, G0.Rect.Right, Math.Max(VS.Top + 1, G0.Rect.Top + 1));
                float dx = x < scr.Left ? scr.Left - x : (x >= scr.Right ? x - scr.Right + 1 : 0);
                float dy = y < scr.Top ? scr.Top - y : (y >= scr.Bottom ? y - scr.Bottom + 1 : 0);
                float d = dx * dx + dy * dy;
                if (d < bestD) { bestD = d; best = G0; }
            }
            if (best == null) return VS.Bottom;
            int idx = Math.Max(0, Math.Min(best.H.Length - 1, best.Idx(x)));
            return best.Rect.Top - best.H[idx];
        }

        public float ScreenTopAt(float x)
        {
            foreach (var r in Screens) if (x >= r.Left && x < r.Right) return r.Top;
            return VS.Top;
        }

        // ================= 雪花 / 积雪 =================
        Flake NewFlake(bool anywhere)
        {
            var f = new Flake();
            f.X = VS.Left + (float)(Rnd.NextDouble() * (VS.Width + 300) - 150);
            f.Y = anywhere ? VS.Top + (float)(Rnd.NextDouble() * VS.Height) : VS.Top - (float)(Rnd.NextDouble() * 40) - 5;
            int layer = Rnd.Next(10);
            if (layer < 5)      { f.Near = true;  f.R = (float)(1.8 + Rnd.NextDouble() * 2.4) * S; f.Fall = (float)(1.0 + f.R / S * 0.3 + Rnd.NextDouble() * 0.4) * S; f.Alpha = 220 + Rnd.Next(35); }
            else if (layer < 8) { f.Near = true;  f.R = (float)(1.2 + Rnd.NextDouble() * 1.0) * S; f.Fall = (float)(0.7 + Rnd.NextDouble() * 0.4) * S; f.Alpha = 170 + Rnd.Next(50); }
            else                { f.Near = false; f.R = (float)(0.7 + Rnd.NextDouble() * 0.7) * S; f.Fall = (float)(0.4 + Rnd.NextDouble() * 0.35) * S; f.Alpha = 100 + Rnd.Next(60); }
            f.R *= FlakeK;
            f.Phase = (float)(Rnd.NextDouble() * Math.PI * 2);
            f.Sway = (float)(0.25 + Rnd.NextDouble() * 0.55) * S;
            if (Crystals && layer < 5 && Rnd.Next(4) == 0)
            {
                // 近处的大片六角冰晶：飘得慢、晃得多、慢慢转
                f.Kind = 1; f.Design = Rnd.Next(4);
                f.VR = (float)(4.5 + Rnd.NextDouble() * 5.5) * S * FlakeK; f.R = 2.4f * S * FlakeK;
                f.Fall = (float)(0.65 + Rnd.NextDouble() * 0.4) * S;
                f.Sway = (float)(0.55 + Rnd.NextDouble() * 0.5) * S;
                f.Alpha = 215 + Rnd.Next(40);
                f.Rot = (float)(Rnd.NextDouble() * Math.PI);
                f.Spin = (float)(Rnd.NextDouble() - 0.5) * 0.035f;
            }
            f.VY = f.Fall;
            return f;
        }

        Flake Chunk(float x, float y, float r, float vx, float vy)
        {
            var f = new Flake();
            f.Near = true; f.Chunk = true; f.R = r; f.X = x; f.Y = y; f.VX = vx; f.VY = vy;
            f.Fall = (float)(8.0 + Rnd.NextDouble() * 3.0) * S; f.Alpha = 240; f.Sway = 0.06f * S;   // 雪块是“掉”下去的：越掉越快，不是飘
            return f;
        }

        void ShakeOff(Ledge l) { ShakeOff(l, false); }

        // release = 窗口没了（关掉/最小化）：整片雪先往上一弹再加速落下，像 Mac 版那样
        void ShakeOff(Ledge l, bool release)
        {
            const int cap = 450;
            int total = 0;
            for (int j = 0; j < l.H.Length; j += 3) if (l.H[j] >= 0.8f * S) total += (int)(l.H[j] / (4 * S)) + 1;
            if (total == 0) { Array.Clear(l.H, 0, l.H.Length); return; }
            double keep = Math.Min(1.0, (double)cap / total);
            float grow = (float)Math.Min(1.8, Math.Sqrt(1.0 / keep));
            for (int j = 0; j < l.H.Length; j += 3)
            {
                float h = l.H[j];
                if (h < 0.8f * S) continue;
                int n = (int)(h / (4 * S)) + 1;
                for (int k = 0; k < n; k++)
                {
                    if (keep < 1.0 && Rnd.NextDouble() > keep) continue;
                    Flakes.Add(Chunk(l.Rect.Left + j + (float)(Rnd.NextDouble() * 3), l.Rect.Top - (float)(Rnd.NextDouble() * h),
                        (float)(1.4 + Rnd.NextDouble() * 1.8) * S * grow, (float)(Rnd.NextDouble() - 0.5) * (release ? 2.4f : 1.6f) * S,
                        release ? -(float)(0.4 + Rnd.NextDouble() * 2.2) * S : (float)(Rnd.NextDouble() * 0.5) * S));
                }
            }
            Array.Clear(l.H, 0, l.H.Length);
        }

        void Deposit(Ledge l, int i, float r)
        {
            int rad = (int)(r * 1.7f) + 1;
            for (int d = -rad; d <= rad; d++)
            {
                int j = i + d;
                if (!l.In(j)) continue;
                float t = (float)d / rad;
                l.H[j] = Math.Min(l.Max, l.H[j] + (1 - t * t) * r * 0.75f);
            }
        }

        static void Settle(Ledge l, bool forward, float S)
        {
            var h = l.H; int n = h.Length;
            float slope = 1.1f * S;
            if (n < 2) return;
            if (h[0] > slope) h[0] -= (h[0] - slope) * 0.5f;
            if (h[n - 1] > slope) h[n - 1] -= (h[n - 1] - slope) * 0.5f;
            int start = forward ? 0 : n - 2, end = forward ? n - 1 : -1, step = forward ? 1 : -1;
            for (int j = start; j != end; j += step)
            {
                float d = h[j] - h[j + 1];
                if (d > slope) { float t = (d - slope) * 0.5f; h[j] -= t; h[j + 1] += t; }
                else if (d < -slope) { float t = (-d - slope) * 0.5f; h[j] += t; h[j + 1] -= t; }
            }
        }

        bool TryLand(List<Ledge> ledges, Flake f, float nx, float ny)
        {
            foreach (var l in ledges)
            {
                int idx = l.Idx(nx);
                if (!l.In(idx)) continue;
                float surface = l.Rect.Top - l.H[idx];
                if (f.Y <= surface + 0.5f && ny >= surface)
                {
                    if (!l.Ground && !l.Vis[idx]) continue;
                    Deposit(l, idx, f.Chunk ? f.R * 0.6f : f.R);
                    return true;
                }
            }
            return false;
        }

        // 从 x 附近的雪面上取雪（滚雪球用），返回取到的量
        float TakeSnow(Ledge L, float x, float halfW, float per)
        {
            if (L == null) return 0;
            int c0 = L.Idx(x - halfW), c1 = L.Idx(x + halfW);
            float taken = 0;
            for (int c = Math.Max(0, c0); c <= Math.Min(L.H.Length - 1, c1); c++)
            {
                float t = Math.Min(L.H[c], per);
                L.H[c] -= t; taken += t;
            }
            return taken;
        }

        // ================= 特效 =================
        public void Shatter(float x, float y, float r, float vx, float vy)
        {
            int n = (int)Math.Min(160, Math.Max(12, r * r / (2.5f * S * S)));
            for (int i = 0; i < n; i++)
            {
                var f = Chunk(x + (float)(Rnd.NextDouble() - 0.5) * r * 1.4f, y + (float)(Rnd.NextDouble() - 0.5) * r * 1.4f,
                    (float)(1.2 + Rnd.NextDouble() * 2.2) * S,
                    vx * 0.25f + (float)(Rnd.NextDouble() - 0.5) * 9f * S, -(float)Rnd.NextDouble() * 8f * S + Math.Min(0, vy * 0.1f));
                Flakes.Add(f);
            }
            for (int i = 0; i < 4; i++) Spark(x + (float)(Rnd.NextDouble() - 0.5) * r * 2, y + (float)(Rnd.NextDouble() - 0.5) * r * 2, (4 + (float)Rnd.NextDouble() * 4) * S, 0);
        }

        public void Spark(float x, float y, float size, int kind)
        {
            if (Sparkles.Count > 300) return;
            var sp = new Sparkle(); sp.X = x; sp.Y = y; sp.Size = size; sp.Life = 1f; sp.Kind = kind;
            sp.VY = kind == 1 ? -0.9f * S : (kind == 2 ? 0.6f * S : -0.25f * S);
            Sparkles.Add(sp);
        }

        public Fx AddFx(int kind, float x, float y, float r, float life)
        {
            if (Fxs.Count > 200) return null;
            var f = new Fx(); f.Kind = kind; f.X = x; f.Y = y; f.R = r; f.Life = life; f.Max = life;
            f.Rot = (float)(Rnd.NextDouble() * Math.PI);
            Fxs.Add(f);
            return f;
        }

        void StepFx(float dt)
        {
            float sec = dt / 60f;
            for (int i = Fxs.Count - 1; i >= 0; i--)
            {
                var f = Fxs[i];
                f.Life -= sec;
                if (f.Kind == 3) { f.VY += G * 0.45f * dt; f.X += f.VX * dt; f.Y += f.VY * dt; }
                else if (f.Kind == 8) { float drag = (float)Math.Pow(0.965, dt); f.VX *= drag; f.VY = f.VY * drag + G * 0.1f * dt; f.X += f.VX * dt; f.Y += f.VY * dt; }
                else if (f.Kind == 9)
                {
                    f.X += f.VX * dt; f.Y += f.VY * dt;
                    if (Rnd.NextDouble() < 0.5 * dt) Spark(f.X - f.VX * 2, f.Y - f.VY * 2, (2 + (float)Rnd.NextDouble() * 2.5f) * S, 0);
                }
                if (f.Life <= 0) Fxs.RemoveAt(i);
            }
        }

        static float NormAngle(float a) { return (float)Math.Atan2(Math.Sin(a), Math.Cos(a)); }

        // 降落伞挂点（伞面底边中心）：在小伙伴脚下往上 2.3 个身高
        public static float ChuteY(Pet p) { return p.Bottom - p.H * 2.3f; }

        void OpenChute(Pet p)
        {
            if (p.Chute) return;
            p.Chute = true; p.ChuteT = 0; p.SpinV = 0; p.Tilt = NormAngle(p.Tilt) * 0.4f;
            AddFx(4, p.X, ChuteY(p) - p.H * 0.3f, p.H * 1.1f, 0.5f);
        }

        void Burst(float x, float y, int n)
        {
            for (int i = 0; i < n; i++)
            {
                var c = new Confetti();
                double a = Rnd.NextDouble() * Math.PI * 2, sp = (2 + Rnd.NextDouble() * 6) * S;
                c.X = x; c.Y = y; c.VX = (float)(Math.Cos(a) * sp); c.VY = (float)(Math.Sin(a) * sp) - 5f * S;
                c.Rot = (float)(Rnd.NextDouble() * 6.28); c.VR = (float)(Rnd.NextDouble() - 0.5) * 0.4f;
                c.Life = 2.5f + (float)Rnd.NextDouble(); c.Color = Rnd.Next(6);
                Confettis.Add(c);
            }
            for (int i = 0; i < 8; i++) Spark(x + (float)(Rnd.NextDouble() - 0.5) * 50 * S, y + (float)(Rnd.NextDouble() - 0.5) * 40 * S, (5 + (float)Rnd.NextDouble() * 5) * S, 0);
        }

        // ================= 鼠标 =================
        object held;
        float holdDX, holdDY, heldPrevX;
        PointF downPos;
        bool moved;
        readonly List<KeyValuePair<long, PointF>> hist = new List<KeyValuePair<long, PointF>>();
        public PointF Cursor;
        public bool Holding { get { return held != null; } }
        public Rectangle ActiveRect;   // 当前正在用的窗口：它上面的积雪不抢鼠标（免得点不到状态栏、滚动条）

        static float D2(float ax, float ay, float bx, float by) { float dx = ax - bx, dy = ay - by; return dx * dx + dy * dy; }

        // 线段 (x0,y0)-(x1,y1) 到点 (cx,cy) 的最近距离平方：快速飞的雪球不会“穿过去”
        static float SegD2(float x0, float y0, float x1, float y1, float cx, float cy)
        {
            float dx = x1 - x0, dy = y1 - y0, len = dx * dx + dy * dy;
            float t = len < 1e-4f ? 0 : Clamp(((cx - x0) * dx + (cy - y0) * dy) / len, 0, 1);
            return D2(x0 + dx * t, y0 + dy * t, cx, cy);
        }

        public object HitObject(PointF p)
        {
            for (int i = Pets.Count - 1; i >= 0; i--)
            {
                var pt = Pets[i];
                float cy = pt.Bottom - pt.H * 0.5f;
                if (Math.Abs(p.X - pt.X) < pt.W * 0.55f && Math.Abs(p.Y - cy) < pt.H * 0.55f) return pt;
            }
            for (int i = Men.Count - 1; i >= 0; i--)
            {
                var m = Men[i];
                float bcY = m.Bottom - m.RB, hcY = m.Bottom - m.RB * 1.84f - m.RH * 0.85f;
                if (D2(p.X, p.Y, m.X, bcY) < m.RB * m.RB || D2(p.X, p.Y, m.X, hcY) < m.RH * m.RH * 1.4f) return m;
            }
            for (int i = Balls.Count - 1; i >= 0; i--)
            {
                var b = Balls[i];
                float r = b.R + 2 * S;
                if (D2(p.X, p.Y, b.X, b.Y) < r * r) return b;
            }
            for (int i = Gifts.Count - 1; i >= 0; i--)
            {
                var g = Gifts[i];
                if (g.State == 2) continue;
                if (Math.Abs(p.X - g.X) < g.W * 0.6f && Math.Abs(p.Y - g.Y) < g.H * 0.8f) return g;
            }
            if (TreeHit(p)) return TreeTok;
            return null;
        }

        bool PileHit(Ledge L, PointF p)
        {
            int i = L.Idx(p.X);
            if (!L.In(i)) return false;
            if (!L.Ground && !L.Vis[i]) return false;
            float h = L.H[i];
            if (h < 3f * S) return false;
            return p.Y >= L.Rect.Top - h - 2f * S && p.Y <= L.Rect.Top + 1f * S;
        }

        public Ledge PileAt(PointF p)
        {
            foreach (var L in Grounds) if (PileHit(L, p)) return L;
            foreach (var L in Active) if (PileHit(L, p)) return L;
            return null;
        }

        // 鼠标在这个位置时要不要“接住”点击（否则点击穿透到下面的窗口）
        public bool WantsMouse(PointF p)
        {
            if (!Play) return false;
            if (held != null) return true;
            bool inActive = !ActiveRect.IsEmpty && ActiveRect.Contains((int)p.X, (int)p.Y);
            var o = HitObject(p);
            if (o != null && !(o == TreeTok && inActive)) return true;   // 圣诞树挡在正在用的窗口上时不抢点击（比如最大化窗口右下角）
            if (inActive) return false;
            return PileAt(p) != null;
        }

        public void MouseDown(PointF p, long ms)
        {
            if (!Play || held != null) return;
            rolling = null;
            downPos = p; moved = false;
            hist.Clear(); hist.Add(new KeyValuePair<long, PointF>(ms, p));
            var o = HitObject(p);
            var pet = o as Pet; var sm = o as Snowman; var b = o as Ball; var gift = o as Gift;
            if (pet != null)
            {
                AbortBuild(pet);
                if (pet.Chute) AddFx(4, pet.X, ChuteY(pet) - pet.H * 0.3f, pet.H * 0.9f, 0.4f);
                held = pet; pet.State = 2; pet.Chute = false; pet.On = null;
                pet.AlarmT = 0.9f; pet.HeldT = 0; pet.SpinV = 0; pet.Tilt = NormAngle(pet.Tilt) * 0.3f;
                holdDX = pet.X - p.X; holdDY = pet.Bottom - p.Y; heldPrevX = p.X;
                return;
            }
            if (sm != null) { held = sm; sm.State = 2; sm.On = null; holdDX = sm.X - p.X; holdDY = sm.Bottom - p.Y; heldPrevX = p.X; return; }
            if (b != null)
            {
                foreach (var pt in Pets) if (pt.Work == b || pt.Base == b) AbortBuild(pt);
                held = b; b.State = 2; b.On = null; b.Owner = null; b.SplatAge = 0; b.Soft = false; holdDX = b.X - p.X; holdDY = b.Y - p.Y;
                return;
            }
            if (gift != null) { OpenGift(gift, null); return; }
            if (o == TreeTok) { TapTree(); return; }
            var L = PileAt(p);
            if (L != null && Balls.Count + Men.Count < MaxObjects)
            {
                float r0 = 7f * S;
                TakeSnow(L, p.X, r0 * 1.5f, r0 * 0.7f);
                var nb = new Ball(); nb.X = p.X; nb.Y = p.Y; nb.R = r0; nb.State = 2; StatBalls++;
                Balls.Add(nb);
                held = nb; holdDX = 0; holdDY = 0;
            }
        }

        PointF Velocity()
        {
            if (hist.Count < 2) return PointF.Empty;
            var last = hist[hist.Count - 1]; var first = hist[0];
            for (int i = hist.Count - 1; i >= 0; i--) { first = hist[i]; if (last.Key - hist[i].Key >= 70) break; }
            float dtm = Math.Max(1, last.Key - first.Key);
            return new PointF((last.Value.X - first.Value.X) / dtm * 16.67f, (last.Value.Y - first.Value.Y) / dtm * 16.67f);
        }

        public void MouseUp(long ms)
        {
            if (held == null) return;
            var v = Velocity();
            float sp = (float)Math.Sqrt(v.X * v.X + v.Y * v.Y), cap = 45f * S;
            if (sp > cap) { v = new PointF(v.X * cap / sp, v.Y * cap / sp); sp = cap; }
            var b = held as Ball; var m = held as Snowman; var pet = held as Pet;
            held = null;
            if (b != null) { b.State = 0; b.VX = v.X; b.VY = v.Y; b.Thrown = sp > 7f * S; b.Owner = null; }
            else if (m != null)
            {
                m.State = 0;
                if (!moved) { m.VX = 0; m.VY = -6f * S; m.Wave = 2.5f; }
                else { m.VX = v.X * 0.8f; m.VY = v.Y * 0.8f; m.Thrown = sp > 14f * S; }
            }
            else if (pet != null)
            {
                pet.State = 0;
                if (!moved) PetClicked(pet);   // 三种反应轮流；连点三下放烟花
                else { pet.VX = v.X * 0.8f; pet.VY = v.Y * 0.8f; }
            }
        }

        public void UpdateHeld(PointF p, long ms)
        {
            Cursor = p;
            if (held == null) { HoverRoll(p); return; }
            hist.Add(new KeyValuePair<long, PointF>(ms, p));
            while (hist.Count > 2 && ms - hist[0].Key > 250) hist.RemoveAt(0);
            if (!moved && D2(p.X, p.Y, downPos.X, downPos.Y) > 25f * S * S) moved = true;

            var b = held as Ball; var m = held as Snowman; var pet = held as Pet;
            if (b != null)
            {
                float tx = p.X + holdDX, ty = p.Y + holdDY, dx = tx - b.X;
                b.X = tx; b.Y = ty;
                float floor = FloorAt(b.X, ty);
                if (b.Y > floor - b.R * 0.8f) b.Y = floor - b.R * 0.8f;
                Ledge L;
                float s = SurfaceUnder(b.X, b.Y + b.R * 0.2f, out L);
                if (L != null && b.Y + b.R > s - Math.Max(1.5f * S, b.R * 0.6f))
                {
                    // 贴着雪面滚，雪球越滚越大
                    b.Y = s - b.R * 0.8f;
                    float adx = Math.Abs(dx);
                    if (adx > 0.3f && b.R < 48f * S)
                    {
                        float taken = TakeSnow(L, b.X, b.R * 0.6f, adx * 0.05f);
                        b.R = (float)Math.Sqrt(b.R * b.R + taken * 1.1f * S);
                    }
                    b.Rot += dx / Math.Max(1f, b.R);
                }
            }
            else if (m != null && moved)
            {
                float dx = p.X - heldPrevX; heldPrevX = p.X;
                m.X = p.X + holdDX; m.Bottom = p.Y + holdDY;
                float floor = FloorAt(m.X, m.Bottom - m.RB) + m.RB * 0.12f;
                if (m.Bottom > floor) m.Bottom = floor;
                m.Tilt = m.Tilt * 0.8f + Clamp(dx * 0.03f / S, -0.5f, 0.5f) * 0.2f;
            }
            else if (pet != null)
            {
                float dx = p.X - heldPrevX; heldPrevX = p.X;
                float oldBottom = pet.Bottom;
                pet.X = p.X + holdDX; pet.Bottom = p.Y + holdDY;
                float floor = FloorAt(pet.X, pet.Bottom - pet.H * 0.5f);
                if (pet.Bottom > floor) pet.Bottom = floor;
                pet.Tilt = pet.Tilt * 0.75f + Clamp(dx * 0.04f / S, -0.6f, 0.6f) * 0.25f;
                pet.VX = dx; pet.VY = pet.Bottom - oldBottom;
                Ledge under;
                float sfc = SurfaceUnder(pet.X, pet.Bottom - 4f * S, out under);
                pet.Air = under == null ? 0 : Math.Max(0, sfc - pet.Bottom);
            }
        }

        // 外面要暂停/隐藏时：把手里拿着的东西放下
        public void DropHeld()
        {
            if (held == null) return;
            hist.Clear();
            MouseUp(0);
        }

        // ================= 鼠标贴着积雪滑过：滚雪球（不用按键） =================
        // 和 Mac 上的 SnowTale 一样：鼠标在雪面上左右移动，就会滚出一个小雪球，越滚越大，
        // 前面的雪球会被推着走，滚出窗口边会掉下去；点一下雪球就能拿起来扔，放到另一个雪球上就堆成雪人。
        public bool MouseBusy;                   // 鼠标左键正按在别的程序上（拖窗口、选文字），这时不滚
        Ball rolling;
        float lastHoverX; bool hoverInit;
        public Ball Rolling { get { return rolling; } }
        public const float RollMaxR = 30f;       // 滚出来的雪球最大半径（再乘 S）；拿在手里贴雪面滚还能更大

        // 鼠标是不是在这条边的“雪带”里：边线往下一点，到雪面往上一点
        bool InBand(Ledge L, PointF p)
        {
            int i = L.Idx(p.X);
            if (!L.In(i)) return false;
            if (!L.Ground && !L.Vis[i]) return false;
            return p.Y <= L.Rect.Top + 6f * S && p.Y >= L.Rect.Top - L.H[i] - 14f * S;
        }

        // 鼠标下面是哪一片雪：停着的雪球也算（大雪球比雪带高，不然推大雪球时一抬高就断）
        public Ledge SurfaceAtMouse(PointF p)
        {
            foreach (var b in Balls)
            {
                if (b.State != 1 || b.On == null || b.Owner != null || b.Dead) continue;
                if (Math.Abs(p.X - b.X) < b.R + 8f * S && p.Y <= b.On.Rect.Top + 6f * S && p.Y >= b.Y - b.R - 8f * S) return b.On;
            }
            Ledge best = null; float bd = float.MaxValue;
            for (int pass = 0; pass < 2; pass++)
                foreach (var L in pass == 0 ? Active : Grounds)
                {
                    if (!InBand(L, p)) continue;
                    float d = Math.Abs(p.Y - (L.Rect.Top - L.H[L.Idx(p.X)]));
                    if (d < bd) { bd = d; best = L; }
                }
            return best;
        }

        void HoverRoll(PointF p)
        {
            float dx = hoverInit ? p.X - lastHoverX : 0;
            lastHoverX = p.X; hoverInit = true;
            if (!Play || MouseBusy) { rolling = null; return; }
            if (rolling != null && (rolling.Dead || rolling.State != 1 || rolling.On == null || !Balls.Contains(rolling))) rolling = null;

            // 正在推的雪球：鼠标稍微离开雪带也继续推（不然推大雪球很容易断）
            Ledge L;
            if (rolling != null && Math.Abs(p.Y - (rolling.On.Rect.Top - rolling.R)) < rolling.R + 30f * S
                && Math.Abs(p.X - (rolling.X - dx)) < rolling.R + 36f * S)
                L = rolling.On;
            else L = SurfaceAtMouse(p);
            if (L == null) { rolling = null; return; }
            if (Math.Abs(dx) < 0.2f) return;

            var b = rolling;
            if (b == null || b.On != L || Math.Abs(b.X - (p.X - dx)) >= b.R + 32f * S)
            {
                b = null;
                foreach (var o in Balls)
                    if (o.State == 1 && o.On == L && o.Owner == null && !o.Dead && Math.Abs(o.X - p.X) < o.R + 10f * S) { b = o; break; }
                if (b == null)
                {
                    int c = L.Idx(p.X);
                    if (!L.In(c) || L.H[c] < 1.5f * S || (!L.Ground && !L.Vis[c])) { rolling = null; return; }
                    if (Balls.Count + Men.Count >= MaxObjects && !TrimOldBall()) { rolling = null; return; }
                    b = new Ball(); b.R = 3.5f * S; b.X = p.X; b.State = 1; b.On = L; StatBalls++;
                    b.Y = L.Rect.Top - L.H[c] - b.R * 0.85f;
                    TakeSnow(L, p.X, b.R, 1.2f * S);
                    Balls.Add(b);
                }
                rolling = b;
            }

            float oldX = b.X;
            if (L.Ground)
            {
                float lo = L.Rect.Left + b.R, hi = L.Rect.Right - b.R;
                float nx = lo < hi ? Clamp(p.X, lo, hi) : b.X;
                if (Math.Abs(nx - b.X) < 0.01f) return;
                RollTo(b, L, nx);
                PushBalls(b, oldX, nx > oldX ? 1 : -1, L);
            }
            else
            {
                // 窗口上沿：可以从左右两头滚下去
                float nx = Clamp(p.X, L.Rect.Left - 2, L.Rect.Right + 2);
                if (Math.Abs(nx - b.X) > 0.01f) { RollTo(b, L, nx); PushBalls(b, oldX, nx > oldX ? 1 : -1, L); }
                if (p.X < L.Rect.Left + 1 || p.X > L.Rect.Right - 1)
                {
                    bool offLeft = p.X < L.Rect.Left + 1;
                    b.X = offLeft ? L.Rect.Left - 2 : L.Rect.Right + 2;
                    RollOff(b, Clamp(dx * 0.35f, -4f * S, 4f * S) + (offLeft ? -0.8f : 0.8f) * S);
                    rolling = null;
                }
            }
        }

        void RollOff(Ball b, float vx)
        {
            b.State = 0; b.On = null; b.VX = vx; b.VY = -0.3f * S; b.Thrown = false; b.Soft = true;
        }

        // 把雪球滚到 nx：经过的地方的雪被卷进雪球，雪球按卷起的雪量变大，路上留下一道浅沟
        void RollTo(Ball b, Ledge L, float nx)
        {
            float moved = nx - b.X;
            if (Math.Abs(moved) < 0.01f) return;
            float maxR = RollMaxR * S;
            if (b.R < maxR)
            {
                float from = Math.Min(b.X, nx) - b.R * 0.8f, to = Math.Max(b.X, nx) + b.R * 0.8f;
                float frac = Math.Min(0.6f, 0.6f * Math.Abs(moved) / (1.6f * b.R));
                int c0 = Math.Max(0, L.Idx(from)), c1 = Math.Min(L.H.Length - 1, L.Idx(to));
                float got = 0;
                for (int c = c0; c <= c1; c++)
                {
                    if (!L.Ground && !L.Vis[c]) continue;
                    float t = L.H[c] * frac; L.H[c] -= t; got += t;
                }
                float area = (float)Math.PI * b.R * b.R + got * 0.8f;
                b.R = Math.Min(maxR, (float)Math.Sqrt(area / Math.PI));
            }
            b.X = nx;
            b.Rot += moved / Math.Max(1f, b.R);
            Ledge under;
            float s = SurfaceUnder(b.X, b.Y + b.R * 0.85f - Math.Max(12f * S, b.R * 0.6f), out under);
            if (under == L) b.Y = s - b.R * 0.85f;
            // 滚动时带起一点雪沫
            if (Rnd.Next(3) == 0)
            {
                float dir = moved > 0 ? -1 : 1;
                var f = Chunk(b.X + dir * b.R * 0.7f, b.Y + b.R * 0.6f, (float)(0.8 + Rnd.NextDouble() * 1.2) * S,
                    dir * (float)(0.4 + Rnd.NextDouble()) * S, -(float)(0.6 + Rnd.NextDouble() * 1.2) * S);
                Flakes.Add(f);
            }
        }

        // 推着的雪球碰到前面的雪球就一起推；推出窗口边就掉下去
        void PushBalls(Ball b, float oldX, int dir, Ledge L)
        {
            var ahead = new List<Ball>();
            foreach (var o in Balls)
                if (o != b && !o.Dead && o.State == 1 && o.On == L && o.Owner == null && (o.X - oldX) * dir > 0) ahead.Add(o);
            if (ahead.Count == 0) return;
            ahead.Sort(delegate(Ball a, Ball c) { return Math.Abs(a.X - oldX).CompareTo(Math.Abs(c.X - oldX)); });
            var pusher = b;
            foreach (var o in ahead)
            {
                float need = pusher.X + dir * (pusher.R + o.R) * 0.95f;
                if ((need - o.X) * dir <= 0) break;
                float lo = L.Ground ? L.Rect.Left + o.R : L.Rect.Left, hi = L.Ground ? L.Rect.Right - o.R : L.Rect.Right;
                if (need < lo || need > hi)
                {
                    if (L.Ground) break;
                    o.X = need; RollOff(o, dir * 2.2f * S);
                }
                else RollTo(o, L, need);
                pusher = o;
            }
        }

        // 东西太多时：把最早停在那儿、没人管的一个雪球“噗”地散掉，给新雪球腾位置
        bool TrimOldBall()
        {
            Ball old = null;
            foreach (var b in Balls)
                if (b.State == 1 && b.Owner == null && b != rolling && !b.Dead && (old == null || b.Age > old.Age)) old = b;
            if (old == null) return false;
            Shatter(old.X, old.Y, old.R * 0.6f, 0, 0);
            Balls.Remove(old);
            return true;
        }

        public static float Clamp(float v, float lo, float hi) { return v < lo ? lo : (v > hi ? hi : v); }

        // ================= 雪球 / 雪人 =================
        public void MakeSnowman(Ball lower, Ball upper)
        {
            var m = new Snowman();
            float big = Math.Max(lower.R, upper.R), small = Math.Min(lower.R, upper.R);
            m.RB = big; m.RH = Math.Max(big * 0.55f, Math.Min(small, big * 0.8f));
            m.X = lower.X; m.Bottom = lower.Y + lower.R * 0.97f;
            m.State = 1; m.Style = Rnd.Next(5); m.On = lower.On;
            m.T = (float)Rnd.NextDouble() * 10; m.BlinkT = 2 + (float)Rnd.NextDouble() * 3;
            m.DanceT = 5 + (float)Rnd.NextDouble() * 6; m.Wave = 2f;
            lower.Dead = upper.Dead = true;
            Men.Add(m); StatMen++;
            float hy = m.Bottom - m.RB * 1.84f - m.RH * 0.85f;
            for (int i = 0; i < 10; i++)
            {
                double a = Rnd.NextDouble() * Math.PI * 2;
                Spark(m.X + (float)Math.Cos(a) * m.RH * 1.8f, hy + (float)Math.Sin(a) * m.RH * 1.8f, (4 + (float)Rnd.NextDouble() * 5) * S, 0);
            }
        }

        void StepBalls(float dt)
        {
            for (int bi = 0; bi < Balls.Count; bi++)
            {
                var b = Balls[bi];
                if (b.Dead || b.State == 2 || b.State == 3) continue;
                b.Age += dt;
                Ledge L;
                if (b.State == 1)
                {
                    float contact = b.Y + b.R * 0.85f;
                    float s = SurfaceUnder(b.X, contact - Math.Max(12f * S, b.R * 0.6f), out L);
                    if (L == null || s > contact + 3f * S) { b.State = 0; b.VY = 0; b.On = null; }
                    else { b.Y = s - b.R * 0.85f; b.On = L; continue; }
                }

                float prevBottom = b.Y + b.R, px0 = b.X, py0 = b.Y;
                b.VY += G * dt;
                if (b.Owner == null) b.VX *= (float)Math.Pow(0.995, dt);
                b.X += b.VX * dt; b.Y += b.VY * dt;
                b.Rot += b.VX * dt / Math.Max(1f, b.R);
                if (b.SplatAge > 0)
                {
                    // 小伙伴朝屏幕（你）扔的雪球：往屏幕外飞，不撞场景里的东西，到了就啪一下糊在屏幕上
                    if (b.Age >= b.SplatAge)
                    {
                        var sp = new Splat(); sp.X = b.X; sp.Y = b.Y; sp.R = b.R * 2.6f * 2.5f; sp.Life = 3.5f; sp.Seed = Rnd.Next(1000);
                        Splats.Add(sp); b.Dead = true;
                    }
                    continue;
                }
                if (b.X - b.R < VS.Left) { b.X = VS.Left + b.R; b.VX = Math.Abs(b.VX) * 0.75f; }
                if (b.X + b.R > VS.Right) { b.X = VS.Right - b.R; b.VX = -Math.Abs(b.VX) * 0.75f; }
                if (b.Y - b.R < VS.Top && b.VY < 0 && b.Owner == null) { b.Y = VS.Top + b.R; b.VY = Math.Abs(b.VY) * 0.5f; }
                float spd = (float)Math.Sqrt(b.VX * b.VX + b.VY * b.VY);

                // 放到静止的雪球上 → 雪人
                if (b.Owner == null)
                    foreach (var o in Balls)
                    {
                        if (o == b || o.Dead || o.State != 1) continue;
                        float topO = o.Y - o.R * 0.7f;
                        if (Math.Abs(b.X - o.X) < o.R * 0.8f && b.VY > 0 && b.Y + b.R >= topO && prevBottom <= topO + 6f * S + b.VY * dt)
                        {
                            if (b.Thrown && spd > 9f * S) { Shatter(b.X, b.Y, b.R, b.VX, b.VY); b.Dead = true; }
                            else MakeSnowman(o, b);
                            break;
                        }
                    }
                if (b.Dead) continue;

                if (b.Thrown && spd > 5f * S)
                {
                    // 砸中小伙伴
                    foreach (var p in Pets)
                    {
                        if (p == b.Owner || p.State == 2) continue;
                        float cy = p.Bottom - p.H * 0.5f, rr = p.H * 0.5f + b.R;
                        if (SegD2(px0, py0, b.X, b.Y, p.X, cy) < rr * rr)
                        {
                            Shatter(b.X, b.Y, b.R, b.VX, b.VY); b.Dead = true;
                            HitPet(p, b);
                            break;
                        }
                    }
                    if (b.Dead) continue;
                    // 砸中雪人
                    foreach (var m in Men)
                    {
                        if (m.State == 2 || m.Dead) continue;
                        float bcY = m.Bottom - m.RB, hcY = m.Bottom - m.RB * 1.84f - m.RH * 0.85f;
                        if (SegD2(px0, py0, b.X, b.Y, m.X, bcY) < (m.RB + b.R) * (m.RB + b.R) || SegD2(px0, py0, b.X, b.Y, m.X, hcY) < (m.RH + b.R) * (m.RH + b.R))
                        {
                            Shatter(b.X, b.Y, b.R, b.VX, b.VY); b.Dead = true;
                            m.Surprise = 1.5f; m.Wave = 1.5f;
                            if (m.State == 1 && b.Owner == null) { m.State = 0; m.VY = -4f * S; m.VX = b.VX * 0.12f; }
                            break;
                        }
                    }
                    if (b.Dead) continue;
                }

                float s2 = SurfaceUnder(b.X, Math.Min(prevBottom, b.Y + b.R) - Math.Max(6f * S, b.R * 0.3f), out L);
                if (L != null && b.Y + b.R >= s2)
                {
                    if (!b.Soft && ((b.Thrown && spd > 8f * S) || b.VY > 20f * S || b.Owner != null)) { Shatter(b.X, s2 - b.R * 0.5f, b.R, b.VX, b.VY); b.Dead = true; }
                    else
                    {
                        if (b.Soft && b.VY > 6f * S)
                            for (int k = 0; k < 6; k++)   // 噗地落进雪里，溅起一点雪
                                Flakes.Add(Chunk(b.X + (float)(Rnd.NextDouble() - 0.5) * b.R * 1.6f, s2 - 1, (float)(1 + Rnd.NextDouble() * 1.5) * S,
                                    (float)(Rnd.NextDouble() - 0.5) * 3f * S, -(float)(1 + Rnd.NextDouble() * 2) * S));
                        b.Y = s2 - b.R * 0.85f; b.VX = 0; b.VY = 0; b.State = 1; b.Thrown = false; b.Soft = false; b.On = L;
                    }
                }
                if (!b.Dead && b.Owner == null && !b.Thrown)
                {
                    float fl = FloorAt(b.X, b.Y);
                    if (b.Y > fl) { b.Y = fl - b.R * 0.85f; b.VX = 0; b.VY = 0; b.State = 1; b.Soft = false; }
                }
                if (b.Y - b.R > VS.Bottom || b.Y + b.R < VS.Top - 600 * S) b.Dead = true;
            }
            Balls.RemoveAll(x => x.Dead);
        }

        void StepMen(float dt)
        {
            float sec = dt / 60f;
            foreach (var m in Men)
            {
                m.T += sec;
                m.Wave = Math.Max(0, m.Wave - sec);
                m.Surprise = Math.Max(0, m.Surprise - sec);
                m.BlinkT -= sec; if (m.BlinkT < -0.15f) m.BlinkT = 2.5f + (float)Rnd.NextDouble() * 3.5f;
                m.DanceT -= sec; if (m.DanceT < -3f) m.DanceT = 7 + (float)Rnd.NextDouble() * 10;
                if (m.State == 2) continue;
                Ledge L;
                if (m.State == 1)
                {
                    float contact = m.Bottom - m.RB * 0.12f;
                    float s = SurfaceUnder(m.X, contact - Math.Max(12f * S, m.RB * 0.5f), out L);
                    if (L == null || s > contact + 3f * S) { m.State = 0; m.VY = 0; m.On = null; }
                    else { m.Bottom = s + m.RB * 0.12f; m.Tilt *= 0.9f; m.On = L; continue; }
                }
                float prev = m.Bottom - m.RB * 0.12f;
                m.VY += G * dt;
                m.X += m.VX * dt; m.Bottom += m.VY * dt;
                m.Tilt = Clamp(m.VX * 0.02f / S, -0.5f, 0.5f);
                if (m.X - m.RB < VS.Left) { m.X = VS.Left + m.RB; m.VX = Math.Abs(m.VX) * 0.6f; }
                if (m.X + m.RB > VS.Right) { m.X = VS.Right - m.RB; m.VX = -Math.Abs(m.VX) * 0.6f; }
                float topY = m.Bottom - m.RB * 2 - m.RH * 2;
                if (topY < VS.Top) { m.Bottom += VS.Top - topY; m.VY = Math.Abs(m.VY) * 0.4f; }
                float s2 = SurfaceUnder(m.X, Math.Min(prev, m.Bottom - m.RB * 0.12f) - Math.Max(6f * S, m.RB * 0.3f), out L);
                if (L != null && m.Bottom - m.RB * 0.12f >= s2)
                {
                    float sp = (float)Math.Sqrt(m.VX * m.VX + m.VY * m.VY);
                    if ((m.Thrown && sp > 10f * S) || m.VY > 24f * S)
                    {
                        Shatter(m.X, s2 - m.RB, m.RB, m.VX, m.VY);
                        Shatter(m.X, s2 - m.RB * 2.2f, m.RH, m.VX, m.VY);
                        m.Dead = true;
                    }
                    else { m.Bottom = s2 + m.RB * 0.12f; m.VX = 0; m.VY = 0; m.State = 1; m.Thrown = false; m.On = L; }
                }
                if (!m.Dead && m.Bottom - m.RB * 0.5f > FloorAt(m.X, m.Bottom - m.RB)) { m.Bottom = FloorAt(m.X, m.Bottom - m.RB) + m.RB * 0.12f; m.VX = 0; m.VY = 0; m.State = 1; }
                if (m.Bottom - m.RB * 3 > VS.Bottom) m.Dead = true;
            }
            Men.RemoveAll(x => x.Dead);
        }

        // ================= 圣诞小伙伴 =================
        public void SyncPets()
        {
            var counts = EffPetCounts();
            for (int k = 0; k < 4; k++)
            {
                int want = Math.Max(0, Math.Min(3, counts[k])), have = 0;
                foreach (var p in Pets) if (p.Kind == k) have++;
                for (; have < want; have++) Pets.Add(NewPet(k));
                for (int i = Pets.Count - 1; i >= 0 && have > want; i--)
                    if (Pets[i].Kind == k && Pets[i].State != 2) { AbortBuild(Pets[i]); Pets.RemoveAt(i); have--; }
            }
        }

        Pet NewPet(int kind)
        {
            var p = new Pet();
            p.Kind = kind;
            p.H = PetHs[kind] * S * PetK; p.W = PetWs[kind] * S * PetK;
            // 撑着降落伞从天上飘下来
            var sc = Screens.Count > 0 ? Screens[Math.Min(PrimaryGround, Screens.Count - 1)] : VS;
            p.X = sc.Left + (float)(0.15 + Rnd.NextDouble() * 0.7) * sc.Width;
            p.Bottom = sc.Top - p.H - (float)Rnd.NextDouble() * 200 * S;
            p.State = 0; p.Chute = true; p.VY = 1f * S;
            p.Dir = Rnd.Next(2) == 0 ? -1 : 1;
            p.BlinkT = 1 + (float)Rnd.NextDouble() * 3; p.T = (float)Rnd.NextDouble() * 10;
            p.Cool = 6 + (float)Rnd.NextDouble() * 10; p.BuildCool = 12 + (float)Rnd.NextDouble() * 20;
            return p;
        }

        void HitPet(Pet p, Ball b)
        {
            AbortBuild(p);
            p.HitT = 1.3f;
            // 特效：撞击处“啪”一下 + 冲击圈，身上糊一块雪，被砸扁一下，被打飞时转圈
            float side = b.X < p.X ? -1f : 1f;
            float cy = Clamp(b.Y, p.Bottom - p.H * 0.95f, p.Bottom - p.H * 0.25f);
            AddFx(0, p.X + side * p.W * 0.4f, cy, b.R * 1.6f + 10f * S, 0.32f);
            AddFx(1, p.X, p.Bottom - p.H * 0.5f, p.H * 0.95f, 0.4f);
            for (int i = 0; i < 5; i++) Spark(p.X + side * p.W * 0.4f + (float)(Rnd.NextDouble() - 0.5) * p.W, cy + (float)(Rnd.NextDouble() - 0.5) * p.H * 0.6f, (3 + (float)Rnd.NextDouble() * 3) * S, 0);
            p.SnowT = 3.5f; p.SnowSide = side * p.Dir; p.SquashT = 0.25f; p.AngryT = 3f;
            if (p.Chute) { p.Chute = false; AddFx(4, p.X, ChuteY(p), p.H, 0.4f); }
            if (p.State == 1) { p.State = 0; p.On = null; p.VY = -3.5f * S; }
            float bsp = Math.Abs(b.VX) / S;
            p.SpinV = (b.VX >= 0 ? 1f : -1f) * (0.10f + Math.Min(0.14f, bsp * 0.006f));
            p.VX = b.VX * 0.15f;
            // 被砸了要报仇：下一个动作扔回去（被你用鼠标扔的就扔向你的鼠标）
            // 被你（鼠标）砸过的优先朝你扔回来
            if (b.Owner == null) { p.Revenge = null; p.RevengeCursor = true; }
            else if (!p.RevengeCursor) p.Revenge = b.Owner;
            p.Cool = 0;
        }

        void AbortBuild(Pet p)
        {
            if (p.Work != null) { if (p.Work.State == 3) { p.Work.State = 0; p.Work.Owner = null; } p.Work = null; }
            p.Base = null; p.Stage = 0;
            if (p.Act == Pet.GiftAct || p.Carry != null || p.Target != null) { EndErrand(p, true); p.ActT = 0.5f; }   // 举着的礼物掉下来
            if (p.Act == Pet.BuildAct || p.Act == Pet.ThrowAct) { p.Act = Pet.Idle; p.ActT = 0.5f; }
            pendingTargets.Remove(p); screenThrows.Remove(p);
        }

        float PetSpeed(Pet p) { return (p.Kind == 1 ? 0.8f : (p.Kind == 3 ? 1.25f : 1.0f)) * S * (float)Math.Sqrt(PetK); }

        bool Blocked(Pet p, float x, float halfW)
        {
            if (x - halfW < VS.Left || x + halfW > VS.Right) return true;
            return false;
        }

        void StepPets(float dt)
        {
            float sec = dt / 60f;
            foreach (var p in Pets)
            {
                p.T += sec;
                p.BlinkT -= sec; if (p.BlinkT < -0.15f) p.BlinkT = 2 + (float)Rnd.NextDouble() * 4;
                p.HitT = Math.Max(0, p.HitT - sec); p.JoyT = Math.Max(0, p.JoyT - sec);
                p.Cool -= sec; p.BuildCool -= sec;
                p.ThrowT = Math.Max(0, p.ThrowT - sec);
                p.SnowT = Math.Max(0, p.SnowT - sec); p.AngryT = Math.Max(0, p.AngryT - sec);
                p.SquashT = Math.Max(0, p.SquashT - sec); p.AlarmT = Math.Max(0, p.AlarmT - sec);
                p.ChuteT = Math.Min(1, p.ChuteT + sec / 0.4f);
                p.Moving = false;
                if (p.State == 2) { HeldFx(p, sec); continue; }
                p.Air = 0; p.HeldT = 0;

                if (p.State == 0) { StepPetAir(p, dt); continue; }

                // 站着：脚下还有没有雪面
                Ledge L;
                float s = SurfaceUnder(p.X, p.Bottom - 20f * S, out L);
                if (L == null || s > p.Bottom + 4f * S) { p.State = 0; p.VY = 0; p.On = null; AbortBuild(p); continue; }
                p.Bottom = s; p.On = L;
                p.Tilt *= 0.85f;

                if (p.HitT > 0.6f) continue;   // 被砸晕了
                p.ActT -= sec;
                switch (p.Act)
                {
                    case Pet.WalkAct: PetWalk(p, dt, L); if (p.ActT <= 0) PetDecide(p, L); break;
                    case Pet.ThrowAct: PetThrow(p); break;
                    case Pet.BuildAct: PetBuild(p, dt, L); break;
                    case Pet.GiftAct: PetGift(p, dt, L); break;
                    default: if (p.ActT <= 0) PetDecide(p, L); break;
                }
            }
        }

        // 被拎着：吓得冒汗，甩得快有速度线
        void HeldFx(Pet p, float sec)
        {
            p.HeldT += sec;
            if (p.Air > 70f * S)
            {
                p.SweatCool -= sec;
                if (p.SweatCool <= 0)
                {
                    p.SweatCool = 0.16f + (float)Rnd.NextDouble() * 0.12f;
                    float sd = Rnd.Next(2) == 0 ? -1f : 1f;
                    var f = AddFx(3, p.X + sd * p.W * 0.45f, p.Bottom - p.H * 0.92f, 2.6f * S, 0.7f);
                    if (f != null) { f.VX = sd * (0.8f + (float)Rnd.NextDouble()) * S; f.VY = -(1.2f + (float)Rnd.NextDouble()) * S; }
                }
            }
            float sp = (float)Math.Sqrt(p.VX * p.VX + p.VY * p.VY);
            if (sp > 7f * S && Rnd.NextDouble() < 0.7)
            {
                float len = Math.Min(60f * S, sp * 3f);
                var f = AddFx(5, p.X - p.VX * 1.5f + (float)(Rnd.NextDouble() - 0.5) * p.W, p.Bottom - p.H * (0.15f + 0.8f * (float)Rnd.NextDouble()), len, 0.22f);
                if (f != null) { f.VX = p.VX / sp; f.VY = p.VY / sp; }
            }
        }

        void StepPetAir(Pet p, float dt)
        {
            float prev = p.Bottom;
            p.VY += G * dt;
            if (p.Chute)
            {
                // 伞撑开后慢慢减速，然后晃晃悠悠飘下来，跟着风走
                float cap = 1.15f * S;
                if (p.VY > cap) p.VY = Math.Max(cap, p.VY - 0.9f * S * dt);
                float drift = Wind * 0.6f * S + (float)Math.Sin(p.T * 0.8 + p.Kind) * 0.35f * S;
                p.VX += (drift - p.VX) * 0.03f * dt;
                float swing = (float)Math.Sin(p.T * 1.6 + p.Kind) * 0.17f + Clamp(p.VX * 0.05f / S, -0.12f, 0.12f);
                p.Tilt += (swing - p.Tilt) * 0.12f * dt;
            }
            p.X += p.VX * dt; p.Bottom += p.VY * dt;
            if (p.X - p.W / 2 < VS.Left) { p.X = VS.Left + p.W / 2; p.VX = Math.Abs(p.VX) * 0.5f; }
            if (p.X + p.W / 2 > VS.Right) { p.X = VS.Right - p.W / 2; p.VX = -Math.Abs(p.VX) * 0.5f; }
            if (p.Bottom - p.H < VS.Top - 400 * S && p.VY < 0) p.VY = 0;
            if (!p.Chute)
            {
                if (p.SpinV != 0) { p.Tilt += p.SpinV * dt; p.SpinV *= (float)Math.Pow(0.985, dt); }
                else p.Tilt = Clamp(p.VX * 0.03f / S, -0.5f, 0.5f);
            }
            Ledge L;
            // 从高处掉下来：自动撑开降落伞
            if (!p.Chute && p.VY > 3f * S)
            {
                float below = SurfaceUnder(p.X, p.Bottom, out L);
                if (below - p.Bottom > 140f * S) OpenChute(p);
            }
            float s2 = SurfaceUnder(p.X, Math.Min(prev, p.Bottom) - 8f * S, out L);
            if (L != null && p.Bottom >= s2)
            {
                if (p.VY > 20f * S && !p.Chute) p.HitT = 1.5f;     // 摔晕
                if (p.Chute)
                {
                    // 落地：伞塌下来盖在旁边慢慢消失，脚下溅起一点雪，开心地蹦一下
                    var cf = AddFx(2, p.X + (p.VX >= 0 ? 1 : -1) * p.H * 0.5f, s2, p.H, 1.3f);
                    if (cf != null) { cf.Color = p.Kind; cf.VX = p.VX >= 0 ? 1 : -1; }
                    for (int i = 0; i < 7; i++) Flakes.Add(Chunk(p.X + (float)(Rnd.NextDouble() - 0.5) * p.W, s2 - 2f * S, (1.0f + (float)Rnd.NextDouble()) * S, (float)(Rnd.NextDouble() - 0.5) * 3f * S, -(1.5f + (float)Rnd.NextDouble() * 1.5f) * S));
                    p.JoyT = 0.7f;
                }
                p.Tilt = NormAngle(p.Tilt); p.SpinV = 0;
                p.Bottom = s2; p.State = 1; p.VX = 0; p.VY = 0; p.Chute = false; p.On = L;
                p.Act = Pet.Idle; p.ActT = 0.6f + (float)Rnd.NextDouble();
            }
            if (p.Bottom - p.H > VS.Bottom + 50 * S) { p.Bottom = FloorAt(p.X, VS.Bottom); p.State = 1; p.VY = 0; p.VX = 0; p.Chute = false; }
        }

        void PetDecide(Pet p, Ledge L)
        {
            double r = Rnd.NextDouble();
            if (p.Cool <= 0 && (p.Revenge != null || p.RevengeCursor || r < 0.22) && StartThrow(p)) return;
            if (Gifts.Count > 0 && r < 0.6 && Rnd.NextDouble() < 0.6 && StartGiftErrand(p, L)) return;   // 去搬礼物
            if (p.BuildCool <= 0 && r < 0.45 && StartBuild(p, L)) return;
            if (r < 0.75)
            {
                p.Act = Pet.WalkAct; p.ActT = 2 + (float)Rnd.NextDouble() * 5;
                if (Rnd.NextDouble() < 0.5) p.Dir = -p.Dir;
                p.Brave = Rnd.NextDouble() < 0.3;
            }
            else { p.Act = Pet.Idle; p.ActT = 1.5f + (float)Rnd.NextDouble() * 3; }
        }

        void PetWalk(Pet p, float dt, Ledge L)
        {
            float nx = p.X + p.Dir * PetSpeed(p) * dt;
            if (Blocked(p, nx, p.W / 2)) { p.Dir = -p.Dir; return; }
            // 窗口边缘：胆小的掉头，胆大的直接走下去（会掉下来）
            if (!L.Ground && (nx < L.Rect.Left + 4 * S || nx > L.Rect.Right - 4 * S) && !p.Brave) { p.Dir = -p.Dir; return; }
            if (L.Ground && (nx < L.Rect.Left + p.W / 2 || nx > L.Rect.Right - p.W / 2))
            {
                // 多屏时任务栏之间不一定连着：在边上掉头
                Ledge L2; float s = SurfaceUnder(nx + p.Dir * p.W / 2, p.Bottom - 20 * S, out L2);
                if (L2 == null || Math.Abs(s - p.Bottom) > 30 * S) { p.Dir = -p.Dir; return; }
            }
            p.X = nx; p.Moving = true; p.Walk += PetSpeed(p) * dt;
        }

        // ---- 打雪仗 ----
        bool StartThrow(Pet p)
        {
            float tx = 0, ty = 0; bool found = false;
            var rp = p.Revenge as Pet;
            if (rp != null && Pets.Contains(rp) && rp.State != 2) { tx = rp.X; ty = rp.Bottom - rp.H * 0.5f; found = true; }
            else if (p.RevengeCursor && Cursor.X > VS.Left && Cursor.X < VS.Right) { tx = Cursor.X; ty = Cursor.Y; found = true; }
            else
            {
                var cands = new List<PointF>();
                foreach (var o in Pets) if (o != p && o.State == 1 && Math.Abs(o.X - p.X) < 900 * S && Math.Abs(o.X - p.X) > 60 * S && Math.Abs(o.Bottom - p.Bottom) < 400 * S) cands.Add(new PointF(o.X, o.Bottom - o.H * 0.5f));
                foreach (var m in Men) if (m.State == 1 && Math.Abs(m.X - p.X) < 700 * S && Math.Abs(m.X - p.X) > 50 * S) cands.Add(new PointF(m.X, m.Bottom - m.RB));
                if (cands.Count > 0) { var c = cands[Rnd.Next(cands.Count)]; tx = c.X; ty = c.Y; found = true; }
            }
            bool atCursor = rp == null && p.RevengeCursor && found;
            p.Revenge = null; p.RevengeCursor = false;
            if (!found) return false;
            if (atCursor) screenThrows.Add(p); else screenThrows.Remove(p);
            p.Dir = tx >= p.X ? 1 : -1;
            p.Act = Pet.ThrowAct; p.ActT = 0.7f; p.ThrowT = 0.7f;
            p.LiftT = 0;
            p.BuildR = 0;
            pendingTargets[p] = new PointF(tx, ty);
            return true;
        }

        readonly Dictionary<Pet, PointF> pendingTargets = new Dictionary<Pet, PointF>();
        readonly HashSet<Pet> screenThrows = new HashSet<Pet>();   // 这一下是朝屏幕（鼠标）扔的

        void PetThrow(Pet p)
        {
            if (p.ActT <= 0.35f && pendingTargets.ContainsKey(p))
            {
                var tgt = pendingTargets[p]; pendingTargets.Remove(p);
                bool atScreen = screenThrows.Remove(p);
                if (atScreen && Cursor.X > VS.Left && Cursor.X < VS.Right) tgt = Cursor;   // 鼠标挪开了就追着扔
                var b = new Ball();
                b.R = 5.5f * S; b.X = p.X + p.Dir * p.W * 0.45f; b.Y = p.Bottom - p.H * 0.85f;
                float dx = tgt.X - b.X, dy = tgt.Y - b.Y;
                float T0 = Clamp(Math.Abs(dx) / (7f * S), 22, 75);
                b.VX = dx / T0; b.VY = (dy - 0.5f * G * T0 * T0) / T0;
                b.State = 0; b.Thrown = true; b.Owner = p;
                if (atScreen) b.SplatAge = T0;
                Balls.Add(b);
                p.Cool = 4 + (float)Rnd.NextDouble() * 8;
            }
            if (p.ActT <= 0) { p.Act = Pet.Idle; p.ActT = 0.8f + (float)Rnd.NextDouble(); pendingTargets.Remove(p); screenThrows.Remove(p); }
        }

        // ---- 自己堆雪人：先滚身子，再做头，举起来放上去 ----
        bool StartBuild(Pet p, Ledge L)
        {
            if (L == null || Men.Count >= MaxMen || Balls.Count + Men.Count >= MaxObjects) return false;
            foreach (var o in Pets) if (o != p && o.Act == Pet.BuildAct) return false;   // 一次只让一个小伙伴堆
            float left = p.X - Math.Max(L.Rect.Left, VS.Left), right = Math.Min(L.Rect.Right, VS.Right) - p.X;
            int dir = right >= left ? 1 : -1;
            float room = dir > 0 ? right : left;
            if (room < 220 * S) return false;
            foreach (var m in Men) if (m.On == L && (m.X - p.X) * dir > 0 && Math.Abs(m.X - p.X) < 200 * S) return false;
            p.Dir = dir; p.Act = Pet.BuildAct; p.Stage = 0; p.ActT = 12;
            p.BuildR = (17 + (float)Rnd.NextDouble() * 7) * S;
            var b = new Ball(); b.R = 6 * S; b.State = 3; b.Owner = p; b.On = L;
            b.X = p.X + p.Dir * (p.W * 0.45f + b.R); b.Y = p.Bottom - b.R * 0.85f;
            Balls.Add(b); p.Work = b;
            return true;
        }

        void PetBuild(Pet p, float dt, Ledge L)
        {
            float sec = dt / 60f;
            if (p.Stage == 0)
            {
                var b = p.Work;
                if (b == null || b.Dead || b.State != 3) { AbortBuild(p); return; }
                float sp = 0.7f * S;
                float nx = p.X + p.Dir * sp * dt;
                float bx = nx + p.Dir * (p.W * 0.45f + b.R);
                Ledge LB; float sb = SurfaceUnder(bx, p.Bottom - 20 * S, out LB);
                bool blocked = bx - b.R < VS.Left || bx + b.R > VS.Right || LB == null || Math.Abs(sb - p.Bottom) > 25 * S;
                if (blocked || p.ActT <= 0)
                {
                    if (b.R >= 12 * S) FinishBody(p); else AbortBuild(p);
                    return;
                }
                p.X = nx; p.Moving = true; p.Walk += sp * dt;
                float taken = TakeSnow(LB, bx, b.R * 0.6f, 0.035f * S * dt);
                b.R += (0.045f * S + taken * 0.01f) * dt;
                b.X = bx; b.Y = sb - b.R * 0.85f; b.On = LB;
                b.Rot += p.Dir * sp * dt / Math.Max(1f, b.R);
                if (b.R >= p.BuildR) FinishBody(p);
            }
            else if (p.Stage == 1)
            {
                // 举着刚捏好的头
                var bs = p.Base;
                if (bs == null || bs.Dead || bs.State != 1) { AbortBuild(p); return; }
                p.LiftT += sec;
                var h = p.Work;
                h.X = p.X; h.Y = p.Bottom - p.H - h.R * 0.7f;
                if (p.LiftT > 0.8f) { p.Stage = 2; p.LiftT = 0; }
            }
            else if (p.Stage == 2)
            {
                var bs = p.Base; var h = p.Work;
                if (bs == null || bs.Dead || bs.State != 1 || h == null) { AbortBuild(p); return; }
                p.LiftT += sec;
                float t = Clamp(p.LiftT / 0.55f, 0, 1);
                float sx = p.X, sy = p.Bottom - p.H - h.R * 0.7f;
                float ex = bs.X, ey = bs.Y - bs.R * 0.97f - h.R * 0.8f;
                h.X = sx + (ex - sx) * t;
                h.Y = sy + (ey - sy) * t - (float)Math.Sin(t * Math.PI) * 30 * S;
                if (t >= 1)
                {
                    h.State = 1; h.Owner = null; h.On = bs.On;
                    MakeSnowman(bs, h);
                    p.Work = null; p.Base = null; p.Stage = 0;
                    p.Act = Pet.Idle; p.ActT = 1.5f; p.JoyT = 1.8f;
                    p.BuildCool = 45 + (float)Rnd.NextDouble() * 45;
                }
            }
        }

        void FinishBody(Pet p)
        {
            var b = p.Work;
            b.State = 1; b.Owner = null;
            p.Base = b;
            var h = new Ball(); h.R = Math.Max(7 * S, b.R * 0.62f); h.State = 3; h.Owner = p;
            h.X = p.X; h.Y = p.Bottom - p.H - h.R * 0.7f;
            Balls.Add(h);
            p.Work = h; p.Stage = 1; p.LiftT = 0;
            // 转身面向雪人身子，靠近一点
            p.Dir = b.X >= p.X ? 1 : -1;
            p.X = b.X - p.Dir * (b.R + p.W * 0.6f);
        }

        // ================= 礼物 / 圣诞老人 =================
        public void CallSanta()
        {
            if (Sleigh != null) return;
            var sl = new Sleigh();
            sl.Dir = Rnd.Next(2) == 0 ? 1 : -1;
            sl.BaseY = VS.Top + (70 + (float)Rnd.NextDouble() * 90) * S;
            sl.X = sl.Dir > 0 ? VS.Left - 320 * S : VS.Right + 320 * S;
            sl.DropT = 0.6f;
            Sleigh = sl;
            if (Jingle) JinglePending = true;
        }

        void StepSleigh(float dt)
        {
            float sec = dt / 60f;
            if (Sleigh == null)
            {
                if (Santa) { santaTimer -= sec; if (santaTimer <= 0) { CallSanta(); santaTimer = SantaFreq == 0 ? 300 + (float)Rnd.NextDouble() * 300 : (SantaFreq == 2 ? 60 + (float)Rnd.NextDouble() * 60 : 150 + (float)Rnd.NextDouble() * 150); } }
                return;
            }
            var s = Sleigh;
            s.T += sec;
            s.X += s.Dir * 4.2f * S * dt;
            s.Y = s.BaseY + (float)Math.Sin(s.T * 2.0) * 12 * S;
            s.DropT -= sec;
            if (Rnd.NextDouble() < 0.25 * dt) Spark(s.X - s.Dir * (40 + (float)Rnd.NextDouble() * 60) * S, s.Y + (float)(Rnd.NextDouble() * 20) * S, (3 + (float)Rnd.NextDouble() * 3) * S, 2);
            if (s.DropT <= 0 && s.X > VS.Left + 40 * S && s.X < VS.Right - 40 * S && Gifts.Count < MaxGifts)
            {
                // 一次撒一串（2~3 个），在屏幕上方一直撒
                int k = 2 + Rnd.Next(2);
                for (int j = 0; j < k && Gifts.Count < MaxGifts; j++)
                {
                    var g = NewGift(s.X - s.Dir * (24 + j * 10) * S, s.Y + 12 * S, Rnd.Next(5));
                    g.VX = s.Dir * (0.6f + (float)Rnd.NextDouble() * 1.4f) * S + (float)(Rnd.NextDouble() - 0.5) * 1.2f * S;
                    g.VY = (float)(Rnd.NextDouble() * 1.2) * S;
                    Gifts.Add(g);
                }
                s.DropT = 0.28f + (float)Rnd.NextDouble() * 0.5f;
            }
            if ((s.Dir > 0 && s.X > VS.Right + 340 * S) || (s.Dir < 0 && s.X < VS.Left - 340 * S)) Sleigh = null;
        }

        Gift NewGift(float x, float y, int color)
        {
            var g = new Gift();
            g.W = (15 + (float)Rnd.NextDouble() * 8) * S; g.H = g.W * (0.78f + (float)Rnd.NextDouble() * 0.28f);
            g.X = x; g.Y = y; g.VR = (float)(Rnd.NextDouble() - 0.5) * 0.08f;
            g.Color = color; g.Life = 36;
            return g;
        }

        void StepGifts(float dt)
        {
            float sec = dt / 60f;
            foreach (var g in Gifts)
            {
                Ledge L;
                if (g.State == 2) { g.OpenT += sec; if (g.OpenT > 0.45f) g.Dead = true; continue; }
                if (g.State == 3)
                {
                    var c = g.Carrier;
                    if (c == null || !Pets.Contains(c) || c.Carry != g) { g.State = 0; g.Carrier = null; continue; }
                    // 举过头顶，走路时一颠一颠
                    float bob = Math.Abs((float)Math.Sin(c.Walk / (6f * S))) * 2 * S;
                    if (c.Kind == 3) { g.X = c.X - c.Dir * c.W * 0.12f; g.Y = c.Bottom - c.H * 0.5f - g.H * 0.5f - bob; }   // 小鹿驮在背上
                    else { g.X = c.X; g.Y = c.Bottom - c.H - g.H * 0.45f - bob; }
                    g.Rot = (float)Math.Sin(c.T * 5) * 0.06f;
                    continue;
                }
                if (g.State == 1)
                {
                    g.Life -= sec;
                    if (g.Life <= 0) { g.Dead = true; continue; }
                    float contact = g.Y + g.H / 2;
                    float s = SurfaceUnder(g.X, contact - 12 * S, out L);
                    if (L == null || s > contact + 3 * S) { g.State = 0; g.VY = 0; g.On = null; }
                    else { g.Y = s - g.H / 2 + 2 * S; g.On = L; continue; }
                }
                float prev = g.Y + g.H / 2;
                g.VY = Math.Min(g.VY + G * 0.5f * dt, 7 * S);
                g.X += g.VX * dt; g.Y += g.VY * dt; g.Rot += g.VR * dt;
                g.VX *= (float)Math.Pow(0.99, dt);
                if (g.X < VS.Left + g.W) { g.X = VS.Left + g.W; g.VX = Math.Abs(g.VX); }
                if (g.X > VS.Right - g.W) { g.X = VS.Right - g.W; g.VX = -Math.Abs(g.VX); }
                float s2 = SurfaceUnder(g.X, Math.Min(prev, g.Y + g.H / 2) - 6 * S, out L);
                if (L != null && g.Y + g.H / 2 >= s2)
                {
                    g.Y = s2 - g.H / 2 + 2 * S;
                    // 落地先弹一下（只弹一次），再停住
                    if (!g.Bounced && g.VY > 1.6f * S) { g.Bounced = true; g.VY = -g.VY * 0.28f; g.VX *= 0.5f; g.VR = -g.VR * 0.6f; }
                    else { g.State = 1; g.VX = 0; g.VY = 0; g.Rot = 0; g.On = L; }
                }
                if (g.Y > FloorAt(g.X, g.Y)) { g.Y = FloorAt(g.X, g.Y) - g.H / 2 + 2 * S; g.State = 1; g.VX = 0; g.VY = 0; g.Rot = 0; }
                if (g.Y > VS.Bottom + 100) g.Dead = true;
            }
            Gifts.RemoveAll(x => x.Dead);
        }

        // ================= 铲雪车 =================
        public void CallPlow()
        {
            if (Plows.Count > 0) return;
            foreach (var L in Grounds)
            {
                var p = new Plow(); p.L = L; p.X = L.Rect.Left - 10 * S; p.Style = PlowStyle > 0 ? PlowStyle - 1 : Rnd.Next(4);
                Plows.Add(p);
            }
            plowTimer = 0; StatPlows++;
        }

        void StepPlows(float dt)
        {
            float sec = dt / 60f;
            if (PlowMinutes > 0 && Plows.Count == 0)
            {
                plowTimer += sec;
                if (plowTimer > PlowMinutes * 60) CallPlow();
            }
            plowFullCool -= sec;
            if (PlowMinutes > 0 && Plows.Count == 0 && plowFullCool <= 0 && Grounds.Count > 0)   // 选了“不出车”就完全不自动出车
            {
                // 积雪快满了也自动出车
                var L = Grounds[PrimaryGround]; float sum = 0;
                for (int i = 0; i < L.H.Length; i += 4) sum += L.H[i];
                float avg = sum / Math.Max(1, (L.H.Length + 3) / 4);
                if (avg > L.Max * 0.6f) { CallPlow(); plowFullCool = 90; }
            }
            for (int i = Plows.Count - 1; i >= 0; i--)
            {
                var p = Plows[i];
                p.T += sec;
                float prevX = p.X;
                p.X += PlowSpeedPx * dt;
                var L = p.L;
                int a = Math.Max(0, L.Idx(prevX)), b = Math.Min(L.H.Length - 1, L.Idx(p.X));
                float keep = 4f * S;   // 留一层薄雪，铲完还能捏雪球
                for (int c = a; c <= b; c++) { if (L.H[c] > keep) { p.Load += L.H[c] - keep; L.H[c] = keep; } }
                float top = L.Rect.Top;
                // 前面的雪球、礼物被推着走（雪人不碰，铲雪车从旁边开过去）
                foreach (var ball in Balls)
                    if (ball.State == 1 && ball.On == L && ball.X - ball.R < p.X && ball.X > p.X - 20 * S) ball.X = p.X + ball.R;
                foreach (var g in Gifts)
                    if (g.State == 1 && g.On == L && g.X - g.W / 2 < p.X && g.X > p.X - 20 * S) g.X = p.X + g.W / 2;
                // 小伙伴会跳过铲雪车
                foreach (var pt in Pets)
                    if (pt.State == 1 && pt.On == L && pt.X - pt.W / 2 < p.X + 6 * S && pt.X > p.X - 30 * S)
                    {
                        AbortBuild(pt); pt.State = 0; pt.On = null; pt.VY = -8.5f * S; pt.VX = -3.2f * S; pt.JoyT = 1;
                    }
                if (p.X - 130 * S > L.Rect.Right)
                {
                    Plows.RemoveAt(i);
                    foreach (var ball in Balls) if (ball.On == L && ball.X > L.Rect.Right) ball.Dead = true;
                    foreach (var g in Gifts) if (g.On == L && g.X > L.Rect.Right) g.Dead = true;
                }
            }
        }

        public float PlowHeap(Plow p) { return Math.Min(22f * S, (float)Math.Sqrt(p.Load / S) * 0.55f * S); }

        // ================= 每一帧 =================
        public void Step(float dt)
        {
            float sec = dt / 60f;
            T += sec;
            if (WindMode == 0) { if (Rnd.NextDouble() < 0.004 * dt) WindTarget = (float)(Rnd.NextDouble() * 2 - 1) * 1.1f; }
            else WindTarget = WindMode == 1 ? 0 : (WindMode == 2 ? -1.4f : 1.4f);
            Wind += (WindTarget - Wind) * 0.01f * dt;

            int normal = 0;
            foreach (var f in Flakes) if (!f.Chunk) normal++;
            // 补雪花：一帧最多补几片，重新打开下雪时不会一下子冒出一整排
            int target = EffTarget;
            if (Blizzard) WindTarget = Math.Sign(WindTarget == 0 ? 1 : WindTarget) * 1.8f;
            if (Snowing) { int add = Math.Max(2, target / 120); for (; normal < target && add > 0; normal++, add--) Flakes.Add(NewFlake(false)); }
            for (int i = Flakes.Count - 1; i >= 0; i--)
            {
                var f = Flakes[i];
                f.Phase += 0.025f * dt; f.Rot += f.Spin * dt;
                f.VY = Math.Min(f.Fall, f.VY + (f.Chunk ? 0.30f : 0.12f) * S * dt);
                f.VX *= (float)Math.Pow(0.97, dt);
                float nx = f.X + (f.VX + Wind * S * (f.Near ? 1f : 0.55f) + (float)Math.Sin(f.Phase) * f.Sway) * dt;
                float ny = f.Y + f.VY * dt;
                bool landed = false;
                if (f.Near && (Accumulate || f.Chunk)) landed = TryLand(Grounds, f, nx, ny) || TryLand(Active, f, nx, ny);
                f.X = nx; f.Y = ny;
                bool outOf = f.Y > VS.Bottom + 10 || f.X < VS.Left - 200 || f.X > VS.Right + 200;
                if (landed && f.Kind == 1)
                {
                    var cf = AddFx(6, f.X, f.Y, f.VR, 0.7f);
                    if (cf != null) { cf.Rot = f.Rot; cf.Color = f.Design; }
                }
                if (landed || outOf)
                {
                    if (f.Chunk || normal > target || !Snowing) { Flakes.RemoveAt(i); if (!f.Chunk) normal--; }
                    else Flakes[i] = NewFlake(false);
                }
            }

            StepBalls(dt);
            StepMen(dt);
            StepPets(dt);
            StepGifts(dt);
            StepSleigh(dt);
            StepPlows(dt);
            StepFx(dt);
            StepExtras(dt);

            for (int i = Sparkles.Count - 1; i >= 0; i--)
            {
                var sp = Sparkles[i];
                sp.Life -= sec * (sp.Kind == 2 ? 0.9f : 1.4f); sp.Y += sp.VY * dt;
                if (sp.Life <= 0) Sparkles.RemoveAt(i);
            }
            for (int i = Splats.Count - 1; i >= 0; i--) { Splats[i].Life -= sec; if (Splats[i].Life <= 0) Splats.RemoveAt(i); }
            for (int i = Confettis.Count - 1; i >= 0; i--)
            {
                var c = Confettis[i];
                c.VY += G * 0.35f * dt; c.VX *= (float)Math.Pow(0.98, dt); c.VY = Math.Min(c.VY, 3.5f * S);
                c.X += (c.VX + (float)Math.Sin(c.Rot * 3) * 0.5f * S) * dt; c.Y += c.VY * dt; c.Rot += c.VR * dt; c.Life -= sec;
                if (c.Life <= 0 || c.Y > VS.Bottom) Confettis.RemoveAt(i);
            }

            bool fwd = ((int)(T * 60) & 1) == 0;
            foreach (var l in Grounds) Settle(l, fwd, S);
            foreach (var l in Active) Settle(l, fwd, S);
        }

        // 有东西在飞/被拿着 → 外面用更高帧率
        public bool Busy
        {
            get
            {
                if (held != null || Plows.Count > 0 || Sleigh != null || Confettis.Count > 0 || Fxs.Count > 0 || Prizes.Count > 0 || TreeShakeT > 0) return true;
                if (GarlandsBusy) return true;
                foreach (var b in Balls) if (b.State == 0) return true;
                foreach (var m in Men) if (m.State == 0) return true;
                foreach (var p in Pets) if (p.State == 0) return true;
                foreach (var g in Gifts) if (g.State != 1) return true;
                return false;
            }
        }

        // ================= 菜单命令 =================
        public void ShakeAll() { foreach (var l in Active) ShakeOff(l); }
        public void ClearSnow() { foreach (var l in Grounds) Array.Clear(l.H, 0, l.H.Length); foreach (var l in Active) Array.Clear(l.H, 0, l.H.Length); }
        public void ClearObjects()
        {
            foreach (var b in Balls) Shatter(b.X, b.Y, b.R, 0, 0);
            foreach (var m in Men) { Shatter(m.X, m.Bottom - m.RB, m.RB, 0, 0); Shatter(m.X, m.Bottom - m.RB * 2.2f, m.RH, 0, 0); }
            foreach (var p in Pets) { p.Work = null; p.Base = null; p.Stage = 0; p.Carry = null; p.Target = null; p.GiftMan = null; if (p.Act == Pet.BuildAct || p.Act == Pet.GiftAct) p.Act = Pet.Idle; }
            Prizes.Clear();
            Balls.Clear(); Men.Clear(); Gifts.Clear();
            if (!(held is Pet)) held = null;
        }
    }
}
