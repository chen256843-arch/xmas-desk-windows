// 圣诞桌面 XmasDesk —— 绘图（全部用代码画，没有图片文件）
// 只用 Graphics 的少量基本功能，方便在别的平台上出图检查。C# 5 语法。
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace XmasDesk
{
    public static partial class Draw
    {
        static Graphics g;
        static List<Rectangle> dirty;
        static Sim sim;
        static float S;
        static readonly Dictionary<int, SolidBrush> brushes = new Dictionary<int, SolidBrush>();
        static readonly Dictionary<long, Pen> pens = new Dictionary<long, Pen>();

        // ---------- 小工具 ----------
        static SolidBrush B(int a, int r, int gg, int b)
        {
            a = Math.Max(0, Math.Min(255, a));
            int key = (a << 24) | (r << 16) | (gg << 8) | b;
            SolidBrush br;
            if (!brushes.TryGetValue(key, out br)) { br = new SolidBrush(Color.FromArgb(a, r, gg, b)); brushes[key] = br; }
            return br;
        }
        static SolidBrush B(Color c) { return B(c.A, c.R, c.G, c.B); }
        static Pen P(Color c, float w)
        {
            w = Math.Max(0.5f, (float)Math.Round(w * 4) / 4f);
            long key = ((long)c.ToArgb() << 16) ^ (long)(w * 100);
            Pen p;
            if (!pens.TryGetValue(key, out p)) { p = new Pen(c, w); p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; pens[key] = p; }
            return p;
        }
        static Color C(int a, int r, int gg, int b) { return Color.FromArgb(Math.Max(0, Math.Min(255, a)), r, gg, b); }
        static void Ell(Brush b, float cx, float cy, float rx, float ry) { g.FillEllipse(b, cx - rx, cy - ry, rx * 2, ry * 2); }
        static void EllO(Pen p, float cx, float cy, float rx, float ry) { g.DrawEllipse(p, cx - rx, cy - ry, rx * 2, ry * 2); }
        static void Poly(Brush b, params float[] xy)
        {
            var pts = new PointF[xy.Length / 2];
            for (int i = 0; i < pts.Length; i++) pts[i] = new PointF(xy[i * 2], xy[i * 2 + 1]);
            g.FillPolygon(b, pts);
        }
        static void Line(Pen p, float x1, float y1, float x2, float y2) { g.DrawLine(p, x1, y1, x2, y2); }
        static void Dirty(float x, float y, float w, float h)
        {
            dirty.Add(new Rectangle((int)Math.Floor(x) - 3, (int)Math.Floor(y) - 3, (int)Math.Ceiling(w) + 7, (int)Math.Ceiling(h) + 7));
        }
        static bool Hits(Rectangle sf, float x, float y, float r)
        {
            return x + r >= sf.Left && x - r <= sf.Right && y + r >= sf.Top && y - r <= sf.Bottom;
        }
        static float Sin(double a) { return (float)Math.Sin(a); }
        static float Cos(double a) { return (float)Math.Cos(a); }

        static readonly Color[] Festive = {
            Color.FromArgb(235, 45, 55), Color.FromArgb(40, 190, 90), Color.FromArgb(255, 200, 40),
            Color.FromArgb(60, 140, 255), Color.FromArgb(255, 110, 200), Color.FromArgb(250, 250, 250) };

        // ---------- 入口：画一个显示器 ----------
        // sf = 这个显示器在“世界坐标”里的范围；dirtyList 存世界坐标的脏矩形，下一帧先擦掉
        public static void Render(Graphics gr, Sim s, Rectangle sf, List<Rectangle> dirtyList, bool clear)
        {
            g = gr; sim = s; S = s.S; dirty = dirtyList;
            var st = g.Save();
            g.TranslateTransform(-sf.Left, -sf.Top);
            if (clear)
            {
                g.SmoothingMode = SmoothingMode.None;
                g.CompositingMode = CompositingMode.SourceCopy;
                var clr = B(0, 0, 0, 0);
                foreach (var r in dirty) g.FillRectangle(clr, r.X - 2, r.Y - 2, r.Width + 4, r.Height + 4);
                g.CompositingMode = CompositingMode.SourceOver;
            }
            g.SmoothingMode = SmoothingMode.AntiAlias;
            dirty.Clear();

            foreach (var l in s.Grounds) if (Hits(sf, l.Rect.Left + l.Rect.Width / 2f, l.Rect.Top, l.Rect.Width / 2f + l.Max)) DrawPile(l);
            foreach (var l in s.Active) if (Hits(sf, l.Rect.Left + l.Rect.Width / 2f, l.Rect.Top, l.Rect.Width / 2f + l.Max)) DrawPile(l);
            if (s.Tree && s.Grounds.Count > 0) DrawTreeOnGround(sf);
            foreach (var gl in s.Garlands) DrawGarland(gl, sf);
            foreach (var p in s.Plows) if (Hits(sf, p.X - 60 * S, p.L.Rect.Top, 140 * S)) DrawPlow(p);
            foreach (var gf in s.Gifts) if (gf.State != 3 && Hits(sf, gf.X, gf.Y, gf.W * 2f)) DrawGift(gf);
            foreach (var b in s.Balls) if (b.State == 1 && Hits(sf, b.X, b.Y, b.R + 4)) DrawBall(b);
            foreach (var m in s.Men) if (Hits(sf, m.X, m.Bottom - m.RB * 2, m.RB * 3 + m.RH * 2)) DrawSnowman(m);
            foreach (var p in s.Pets) if (Hits(sf, p.X, p.Bottom - p.H, p.H * 2.6f)) DrawPet(p);
            foreach (var gf in s.Gifts) if (gf.State == 3 && Hits(sf, gf.X, gf.Y, gf.W * 2f)) DrawGift(gf);
            foreach (var b in s.Balls) if (b.State != 1 && Hits(sf, b.X, b.Y, b.R + 4)) DrawBall(b);
            if (s.Sleigh != null && Hits(sf, s.Sleigh.X, s.Sleigh.Y, 260 * S)) DrawSleigh(s.Sleigh);

            DrawFlakes(s, sf);
            foreach (var c in s.Confettis) if (Hits(sf, c.X, c.Y, 8 * S)) DrawConfetti(c);
            foreach (var sp in s.Sparkles) if (Hits(sf, sp.X, sp.Y, sp.Size + 2)) DrawSparkle(sp);
            foreach (var fx in s.Fxs) if (Hits(sf, fx.X, fx.Y, fx.R * 2 + 20 * S)) DrawFx(fx);
            foreach (var pz in s.Prizes) if (Hits(sf, pz.X, pz.Y0 - 46 * S, 30 * S)) DrawPrize(pz);
            foreach (var sp in s.Splats) if (Hits(sf, sp.X, sp.Y, sp.R * 1.6f)) DrawSplat(sp);
            g.Restore(st);
        }

        // ---------- 雪花：远处小而淡、带一点蓝；近处大的带柔光；还有一些慢慢转的六角冰晶 ----------
        static SolidBrush[] fbBlue;
        static void DrawFlakes(Sim s, Rectangle sf)
        {
            var fb = flakeBrushes();
            if (fbBlue == null) { fbBlue = new SolidBrush[256]; for (int i = 0; i < 256; i++) fbBlue[i] = new SolidBrush(Color.FromArgb(i, 214, 228, 255)); }
            foreach (var f in s.Flakes)
            {
                if (f.Kind == 1)
                {
                    if (!Hits(sf, f.X, f.Y, f.VR + 2)) continue;
                    DrawCrystal(f);
                    continue;
                }
                if (!Hits(sf, f.X, f.Y, f.R * 2 + 2)) continue;
                float r = f.R, x = f.X, y = f.Y, ext = r;
                if (!f.Near) g.FillEllipse(fbBlue[f.Alpha], x - r, y - r, r * 2, r * 2);
                else
                {
                    if (r > 2.4f * S && !f.Chunk && !Lite)
                    {
                        // 柔光：外面一圈淡的
                        float hr = r * 1.9f; ext = hr;
                        g.FillEllipse(fb[f.Alpha / 6], x - hr, y - hr, hr * 2, hr * 2);
                        g.FillEllipse(fb[f.Alpha / 3], x - r * 1.35f, y - r * 1.35f, r * 2.7f, r * 2.7f);
                    }
                    g.FillEllipse(fb[f.Alpha], x - r, y - r, r * 2, r * 2);
                }
                dirty.Add(new Rectangle((int)(x - ext) - 2, (int)(y - ext) - 2, (int)(ext * 2) + 5, (int)(ext * 2) + 5));
            }
        }

        // 冰晶：Windows 上先画成小图缓存起来（每种花样 12 个角度），再贴上去，省 CPU；出图检查时直接画线
        public static bool UseSprites = true;
        public static bool Lite;   // 电脑画不过来时 Windows 部分会打开：不画柔光、光晕、闪光
        const int SpriteFrames = 12;
        static Bitmap[] sprites; static float spriteS, spriteR; static int spritePx;

        static void DrawCrystal(Flake f)
        {
            float a60 = (float)(Math.PI / 3);
            float rot = f.Rot % a60; if (rot < 0) rot += a60;
            if (UseSprites)
            {
                if (sprites == null || spriteS != S) BuildSprites();
                int fr = (int)(rot / a60 * SpriteFrames) % SpriteFrames;
                var bmp = sprites[f.Design * SpriteFrames + fr];
                float k = f.VR / spriteR, half = spritePx * 0.5f * k;
                g.DrawImage(bmp, f.X - half, f.Y - half, half * 2, half * 2);
            }
            else CrystalShape(f.Design, f.X, f.Y, f.VR, rot, f.Alpha);
            // 偶尔闪一下
            float tw = Sin(f.Phase * 2.3f + f.Design);
            if (tw > 0.93f)
            {
                float gr = f.VR * 0.55f * (tw - 0.93f) / 0.07f;
                var b = B(230, 255, 255, 255);
                Ell(b, f.X, f.Y, gr, gr * 0.14f); Ell(b, f.X, f.Y, gr * 0.14f, gr);
            }
            float e = f.VR + 2;
            dirty.Add(new Rectangle((int)(f.X - e) - 2, (int)(f.Y - e) - 2, (int)(e * 2) + 5, (int)(e * 2) + 5));
        }

        static void BuildSprites()
        {
            if (sprites != null) foreach (var b in sprites) b.Dispose();
            spriteS = S; spriteR = 10.5f * S; spritePx = (int)Math.Ceiling(spriteR * 2 + 6);
            sprites = new Bitmap[4 * SpriteFrames];
            var keep = g;
            try
            {
                for (int d = 0; d < 4; d++)
                    for (int k = 0; k < SpriteFrames; k++)
                    {
                        var bmp = new Bitmap(spritePx, spritePx, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                        using (var gb = Graphics.FromImage(bmp))
                        {
                            gb.SmoothingMode = SmoothingMode.AntiAlias;
                            g = gb;
                            CrystalShape(d, spritePx * 0.5f, spritePx * 0.5f, spriteR, (float)(Math.PI / 3 * k / SpriteFrames), 245);
                        }
                        sprites[d * SpriteFrames + k] = bmp;
                    }
            }
            finally { g = keep; }
        }

        // 4 种六角冰晶花样
        static void CrystalShape(int design, float cx, float cy, float r, float rot, int alpha)
        {
            var col = C(alpha, 238, 246, 255);
            var pen = P(col, Math.Max(0.9f, r * 0.12f));
            var thin = P(col, Math.Max(0.7f, r * 0.085f));
            Ell(B(alpha / 7, 220, 235, 255), cx, cy, r * 0.75f, r * 0.75f);
            for (int i = 0; i < 6; i++)
            {
                double a = rot + i * Math.PI / 3;
                float ux = Cos(a), uy = Sin(a);
                Line(pen, cx + ux * r * 0.12f, cy + uy * r * 0.12f, cx + ux * r, cy + uy * r);
                float[] at, len;
                if (design == 0) { at = new[] { 0.45f, 0.7f }; len = new[] { 0.32f, 0.22f }; }
                else if (design == 1) { at = new[] { 0.3f, 0.5f, 0.7f, 0.86f }; len = new[] { 0.2f, 0.22f, 0.17f, 0.1f }; }
                else if (design == 2) { at = new[] { 0.82f }; len = new[] { 0.2f }; }
                else { at = new[] { 0.55f }; len = new[] { 0.3f }; }
                for (int k = 0; k < at.Length; k++)
                {
                    float bx = cx + ux * r * at[k], by = cy + uy * r * at[k];
                    for (int sd = -1; sd <= 1; sd += 2)
                    {
                        double b = a + sd * Math.PI / 3;
                        Line(thin, bx, by, bx + Cos(b) * r * len[k], by + Sin(b) * r * len[k]);
                    }
                }
                if (design == 3) Ell(B(alpha, 238, 246, 255), cx + ux * r, cy + uy * r, r * 0.11f, r * 0.11f);
            }
            if (design == 2)
            {
                // 中间一块六角形薄片
                var hex = new float[12];
                for (int i = 0; i < 6; i++) { double a = rot + Math.PI / 6 + i * Math.PI / 3; hex[i * 2] = cx + Cos(a) * r * 0.36f; hex[i * 2 + 1] = cy + Sin(a) * r * 0.36f; }
                Poly(B(alpha * 2 / 3, 230, 242, 255), hex);
            }
            Ell(B(alpha, 255, 255, 255), cx, cy, r * 0.13f, r * 0.13f);
        }

        static SolidBrush[] fbCache;
        static SolidBrush[] flakeBrushes()
        {
            if (fbCache == null) { fbCache = new SolidBrush[256]; for (int i = 0; i < 256; i++) fbCache[i] = new SolidBrush(Color.FromArgb(i, 255, 255, 255)); }
            return fbCache;
        }

        // ---------- 积雪 ----------
        // ---------- 积雪 ----------
        // 一段积雪 = 一个“雪堆”：底下压一层淡蓝影子显得有厚度，雪身上白下蓝，顶边一条细蓝线
        // （窗口是白色的也能看清），下面一圈亮白高光；窗口上沿下面投一道很淡的阴影；雪面上有几颗会闪的小亮点。
        static float SmoothH(float[] h, bool[] vis, int j)
        {
            int n = h.Length; float sum = 0, w = 0;
            for (int d = -3; d <= 3; d++)
            {
                int k = j + d;
                if (k < 0 || k >= n || !vis[k]) continue;
                float ww = 4 - Math.Abs(d);
                sum += h[k] * ww; w += ww;
            }
            return w > 0 ? sum / w : h[j];
        }

        static void DrawPile(Ledge l)
        {
            var h = l.H; int n = h.Length;
            float max = 0;
            for (int j = 0; j < n; j++) if (h[j] > max && l.Vis[j]) max = h[j];
            if (max < 0.6f) return;
            float baseY = l.Rect.Top + 1, left = l.Rect.Left;
            Dirty(left - 3, baseY - max - 4 * S, n + 6, max + (l.Ground ? 9 : 22) * S);
            int stepPx = Math.Max(2, (int)Math.Round(2.5f * S));
            var top = new List<PointF>(64);
            int j0 = -1;
            for (int j = 0; j <= n; j += stepPx)
            {
                int jj = Math.Min(j, n - 1);
                bool on = j < n && h[jj] > 0.3f && l.Vis[jj];
                if (on)
                {
                    if (j0 < 0) { j0 = jj; top.Clear(); }
                    top.Add(new PointF(left + jj, baseY - SmoothH(h, l.Vis, jj)));
                }
                if ((!on || j + stepPx > n) && j0 >= 0)
                {
                    DrawMound(top, left + j0 - stepPx * 0.5f, top[top.Count - 1].X + stepPx * 0.5f, baseY, max, l.Ground);
                    j0 = -1;
                }
            }
            if (!l.Ground) DrawIcicles(l, baseY);
            DrawGlints(l, baseY);
        }

        // 窗口上沿积雪厚了，下面挂一排小冰溜子（雪越厚越长）
        static void DrawIcicles(Ledge l, float baseY)
        {
            var h = l.H; int n = h.Length;
            int gap = Math.Max(10, (int)(17 * S));
            var body = B(205, 228, 241, 255);
            var edge = P(C(140, 150, 185, 225), 0.7f * S);
            var shine = P(C(230, 255, 255, 255), 0.7f * S);
            for (int j = gap / 2; j < n - 2; j += gap)
            {
                int hash = (int)((uint)((j * 31 + (int)l.Id * 7919 + 17) * 2654435761u) >> 8);
                if (hash % 3 == 0) continue;
                int col = j + (int)(((((hash >> 3) & 15) / 15f) - 0.5f) * gap * 0.5f);
                if (col < 3 || col >= n - 3 || !l.Vis[col] || !l.Vis[col - 3] || !l.Vis[col + 3]) continue;
                float hh = h[col];
                if (hh < 5f * S) continue;
                float k = 0.45f + ((hash >> 8) & 31) / 31f * 0.55f;
                float len = Math.Min(13f * S, (hh - 4f * S) * 1.1f + 2f * S) * k;
                float w = (1.5f + 1.3f * k) * S;
                float x = l.Rect.Left + col, y = baseY - 0.6f;
                var pts = new[] { new PointF(x - w, y), new PointF(x + w, y), new PointF(x + w * 0.12f, y + len) };
                g.FillPolygon(body, pts);
                Line(edge, x + w, y + 0.5f, x + w * 0.12f, y + len);
                Line(shine, x - w * 0.45f, y + 0.8f * S, x - w * 0.05f, y + len * 0.65f);
                // 尖上偶尔亮一下，像要滴下来的水珠
                float tw = Sin(sim.T * 1.7 + (hash & 255) * 0.05);
                if (tw > 0.8f) Ell(B((int)((tw - 0.8f) * 5 * 230), 255, 255, 255), x + w * 0.12f, y + len, 1.0f * S, 1.0f * S);
            }
        }

        static void DrawMound(List<PointF> top, float x0, float x1, float baseY, float max, bool ground)
        {
            int m = top.Count;
            var body = new PointF[m + 2];
            body[0] = new PointF(x0, baseY);
            top.CopyTo(body, 1);
            body[m + 1] = new PointF(x1, baseY);

            // 1) 窗口上沿下面一道淡淡的阴影（雪压在窗口上的感觉）
            if (!ground)
                using (var sh = new LinearGradientBrush(new RectangleF(x0, baseY - 0.5f, Math.Max(1, x1 - x0), 4 * S + 1), C(60, 70, 95, 150), C(0, 70, 95, 150), 90f))
                    g.FillRectangle(sh, x0 + 1, baseY, Math.Max(1, x1 - x0 - 2), 3.5f * S);

            // 2) 下面错开一点的淡蓝“月光阴影”层，让雪看起来有厚度
            var shade = new PointF[m + 2];
            shade[0] = new PointF(x0, baseY + 0.8f * S);
            for (int i = 0; i < m; i++) shade[i + 1] = new PointF(top[i].X, top[i].Y + 1.8f * S);
            shade[m + 1] = new PointF(x1, baseY + 0.8f * S);
            g.FillPolygon(B(150, 130, 158, 215), shade);

            // 3) 雪身：顶上亮白，越往下越带一点冷蓝
            using (var grad = new LinearGradientBrush(new RectangleF(x0, baseY - max - 1, Math.Max(1, x1 - x0), max + 2),
                                                      C(253, 255, 255, 255), C(250, 208, 224, 247), 90f))
                g.FillPolygon(grad, body);

            if (m >= 2)
            {
                // 4) 高光：顶边往里一点的一条亮白（带一点暖色，像灯光照在雪上）
                var hi = new PointF[m];
                for (int i = 0; i < m; i++) hi[i] = new PointF(top[i].X, Math.Min(baseY - 0.3f, top[i].Y + 1.4f * S));
                g.DrawLines(P(C(235, 255, 253, 246), 1.6f * S), hi);
                // 5) 顶边细线：白窗口上也能分清哪里是雪
                g.DrawLines(P(C(120, 118, 146, 190), 0.9f * S), top.ToArray());
            }
        }

        // 雪面上几颗位置固定、轮流闪一下的小亮点
        static void DrawGlints(Ledge l, float baseY)
        {
            if (Lite) return;
            var h = l.H; int n = h.Length;
            int gap = Math.Max(14, (int)(26 * S));
            float t = sim.T;
            for (int j = gap / 2; j < n; j += gap)
            {
                if (!l.Vis[j] || h[j] < 2.5f * S) continue;
                int hash = (int)((uint)((j + (int)l.Id * 7919) * 2654435761u) >> 8);
                if ((hash & 3) != 0) continue;                       // 只有大约四分之一的位置会闪
                float jit = ((hash >> 4) & 15) / 15f;
                double ph = t * (1.3 + jit * 0.9) + (hash & 1023) * 0.01;
                float a = Sin(ph);
                if (a < 0.55f) continue;
                a = (a - 0.55f) / 0.45f;
                int col = j + (int)((jit - 0.5f) * gap * 0.6f);
                if (col < 0 || col >= n || !l.Vis[col]) continue;
                float x = l.Rect.Left + col, y = baseY - h[col] + (1.2f + jit * Math.Min(3f, h[col] / S * 0.4f)) * S;
                float r = (1.4f + 1.6f * a) * S;
                var pn = P(C((int)(230 * a), 255, 255, 255), 0.8f * S);
                Line(pn, x - r, y, x + r, y);
                Line(pn, x, y - r, x, y + r);
                Ell(B((int)(200 * a), 255, 255, 255), x, y, 0.9f * S, 0.9f * S);
                Ell(B((int)(60 * a), 255, 250, 225), x, y, r * 0.8f, r * 0.8f);
            }
        }

        // ---------- 雪球 / 雪人 ----------
        static void FillSnowBall(float cx, float cy, float rx, float ry)
        {
            if (rx < 0.5f || ry < 0.5f) return;
            using (var br = new LinearGradientBrush(new RectangleF(cx - rx - 1, cy - ry - 1, rx * 2 + 2, ry * 2 + 2), Color.White, C(255, 200, 214, 236), 55f))
                Ell(br, cx, cy, rx, ry);
            EllO(P(C(90, 120, 140, 175), Math.Max(1f, rx * 0.03f)), cx, cy, rx, ry);
        }

        static void DrawBall(Ball b)
        {
            if (b.SplatAge > 0)
            {
                // 朝屏幕飞来的雪球：越飞越大
                float k = 1 + 1.5f * Sim.Clamp(b.Age / b.SplatAge, 0, 1);
                FillSnowBall(b.X, b.Y, b.R * k, b.R * k);
                Dirty(b.X - b.R * k, b.Y - b.R * k, b.R * k * 2, b.R * k * 2);
                return;
            }
            if (b.State == 1)
            {
                // 停在雪上：底下一小片蓝影子，像压进雪里
                Ell(B(70, 110, 140, 200), b.X, b.Y + b.R * 0.8f, b.R * 0.95f, Math.Max(1.2f * S, b.R * 0.22f));
            }
            FillSnowBall(b.X, b.Y, b.R, b.R);
            if (b.R > 4 * S)
            {
                // 左上角柔和的亮光
                Ell(B(120, 255, 255, 255), b.X - b.R * 0.32f, b.Y - b.R * 0.36f, b.R * 0.34f, b.R * 0.26f);
                Ell(B(200, 255, 255, 255), b.X - b.R * 0.38f, b.Y - b.R * 0.42f, b.R * 0.14f, b.R * 0.10f);
            }
            var dot = B(50, 120, 140, 180);
            for (int k = 0; k < 3; k++)
            {
                double a = b.Rot + k * 2.1;
                if (Math.Cos(a * 0.5) < -0.2) continue;
                float px = b.X + Cos(a) * b.R * 0.55f, py = b.Y + Sin(a) * b.R * 0.35f, rr = b.R * 0.12f;
                Ell(dot, px, py, rr, rr);
            }
            Dirty(b.X - b.R, b.Y - b.R, b.R * 2, b.R * 2);
        }

        static readonly Color[] scarfColors = {
            Color.FromArgb(215, 35, 45), Color.FromArgb(40, 160, 80), Color.FromArgb(245, 190, 40), Color.FromArgb(60, 120, 230), Color.FromArgb(230, 90, 170) };

        static void DrawSnowman(Snowman m)
        {
            float t = m.T, RB = m.RB, RH = m.RH;
            bool dancing = m.DanceT < 0 && m.State == 1;
            float breath = 1f + Sin(t * 2.2) * 0.025f;
            float dance = dancing ? Sin(t * 7) : 0f;
            float hop = dancing ? Math.Abs(Sin(t * 7)) * RB * 0.12f : 0f;
            var st = g.Save();
            g.TranslateTransform(m.X, m.Bottom - hop);
            g.RotateTransform(m.Tilt * 57.3f + dance * 7f);

            float headCY = -RB * 1.84f * breath - RH * 0.85f + Sin(t * 2.2 + 0.6) * RB * 0.02f;
            // 树枝手臂
            float shY = -RB * 1.45f * breath;
            double baseL = Math.PI + 0.45, baseR = -0.45, aL, aR;
            if (m.Wave > 0) { aL = baseL - 0.1; aR = -1.0 + Math.Sin(t * 12) * 0.5; }
            else if (dancing) { aL = baseL + Math.Sin(t * 7) * 0.45; aR = baseR + Math.Sin(t * 7) * 0.45; }
            else { aL = baseL + Math.Sin(t * 1.6) * 0.07; aR = baseR - Math.Sin(t * 1.6) * 0.07; }
            if (m.Surprise > 0) { aL = Math.PI + 0.9; aR = -0.9; }
            DrawArm(-RB * 0.78f, shY, aL, RB * 1.05f, RB);
            DrawArm(RB * 0.78f, shY, aR, RB * 1.05f, RB);

            FillSnowBall(0, -RB * breath, RB, RB * breath);
            var coal = B(255, 40, 40, 50);
            float br = RB * 0.075f;
            for (int i = 0; i < 3; i++) Ell(coal, 0, -RB * (1.3f - i * 0.35f) * breath, br, br);
            FillSnowBall(0, headCY, RH, RH);

            // 围巾
            Color sc = scarfColors[m.Style % scarfColors.Length], dark = Mix(sc, Color.Black, 0.25f);
            float neckY = headCY + RH * 0.86f, sw = Sin(t * 3) * RH * 0.05f;
            Poly(B(dark), RH * 0.2f, neckY, RH * 0.62f, neckY, RH * 0.72f + sw, neckY + RH * 0.95f, RH * 0.34f + sw, neckY + RH);
            Ell(B(sc), 0, neckY, RH * 0.98f, RH * 0.2f);
            var sp = P(dark, Math.Max(1f, RH * 0.06f));
            Line(sp, -RH * 0.45f, neckY - RH * 0.14f, -RH * 0.45f, neckY + RH * 0.14f);
            Line(sp, RH * 0.1f, neckY - RH * 0.16f, RH * 0.1f, neckY + RH * 0.16f);

            // 脸
            bool surprised = m.Surprise > 0;
            float er = RH * (surprised ? 0.12f : 0.1f), ey = headCY - RH * 0.12f;
            if (m.BlinkT < 0 && !surprised)
            {
                var ep = P(C(255, 35, 35, 45), Math.Max(1f, RH * 0.06f));
                Line(ep, -RH * 0.32f - er, ey, -RH * 0.32f + er, ey); Line(ep, RH * 0.32f - er, ey, RH * 0.32f + er, ey);
            }
            else { Ell(coal, -RH * 0.32f, ey, er, er); Ell(coal, RH * 0.32f, ey, er, er); }
            // 胡萝卜鼻子
            Poly(B(255, 245, 130, 40), -RH * 0.02f, headCY - RH * 0.04f, RH * 0.72f, headCY + RH * 0.06f, -RH * 0.02f, headCY + RH * 0.18f);
            // 嘴：一串煤点，惊讶时是 O
            if (surprised) EllO(P(C(255, 40, 40, 50), Math.Max(1f, RH * 0.06f)), 0, headCY + RH * 0.42f, RH * 0.1f, RH * 0.13f);
            else for (int i = 0; i < 5; i++)
                {
                    float a = (float)(Math.PI * (0.25 + i * 0.125));
                    Ell(coal, Cos(a) * RH * 0.42f, headCY + RH * 0.08f + Sin(a) * RH * 0.36f, RH * 0.045f, RH * 0.045f);
                }
            DrawHat(m.Style, headCY - RH, RH, t);
            g.Restore(st);
            // 雪人是绕脚底转着画的（歪着、甩动、跳舞）：擦除范围按“转到任何角度都盖得住”的正方形登记，
            // 不然帽尖、树枝手伸出去的部分下一帧擦不掉，留下残影（清单 B10）
            float ext = Math.Max(RB * 2f + RH * 3.4f, RB * 2.4f) + 6 * S;
            Dirty(m.X - ext, m.Bottom - hop - ext, ext * 2, ext * 2);
        }

        static void DrawArm(float sx, float sy, double ang, float len, float RB)
        {
            var p = P(C(255, 110, 72, 40), Math.Max(1.2f, RB * 0.07f));
            float ex = sx + Cos(ang) * len, ey = sy + Sin(ang) * len;
            Line(p, sx, sy, ex, ey);
            float mx = sx + Cos(ang) * len * 0.62f, my = sy + Sin(ang) * len * 0.62f;
            var p2 = P(C(255, 110, 72, 40), Math.Max(1f, RB * 0.05f));
            Line(p2, mx, my, mx + Cos(ang - 0.7) * len * 0.3f, my + Sin(ang - 0.7) * len * 0.3f);
            Line(p2, ex, ey, ex + Cos(ang + 0.6) * len * 0.18f, ey + Sin(ang + 0.6) * len * 0.18f);
        }

        static void DrawHat(int style, float topY, float RH, float t)
        {
            switch (style % 5)
            {
                case 0: // 黑礼帽
                    g.FillRectangle(B(255, 30, 30, 38), -RH * 0.62f, topY - RH * 0.85f, RH * 1.24f, RH * 0.95f);
                    g.FillRectangle(B(255, 200, 30, 40), -RH * 0.62f, topY - RH * 0.2f, RH * 1.24f, RH * 0.18f);
                    Ell(B(255, 30, 30, 38), 0, topY + RH * 0.1f, RH * 1.0f, RH * 0.16f);
                    break;
                case 1: // 圣诞帽
                    Poly(B(255, 210, 30, 40), -RH * 0.85f, topY + RH * 0.15f, RH * 0.85f, topY + RH * 0.15f, -RH * 0.1f, topY - RH * 0.9f, -RH * 0.9f, topY - RH * 0.6f);
                    Ell(B(255, 250, 250, 250), -RH * 0.95f, topY - RH * 0.62f, RH * 0.2f, RH * 0.2f);
                    Ell(B(255, 250, 250, 250), 0, topY + RH * 0.12f, RH * 0.95f, RH * 0.2f);
                    break;
                case 2: // 绿毛线帽
                    Ell(B(255, 40, 150, 75), 0, topY + RH * 0.05f, RH * 0.82f, RH * 0.55f);
                    g.FillRectangle(B(255, 30, 120, 60), -RH * 0.85f, topY + RH * 0.0f, RH * 1.7f, RH * 0.25f);
                    Ell(B(255, 245, 245, 245), 0, topY - RH * 0.55f, RH * 0.22f, RH * 0.22f);
                    break;
                case 3: // 耳罩
                    var bp = P(C(255, 60, 100, 200), Math.Max(1.2f, RH * 0.12f));
                    g.DrawArc(bp, -RH * 0.95f, topY - RH * 0.15f, RH * 1.9f, RH * 1.6f, 180, 180);
                    Ell(B(255, 70, 120, 230), -RH * 0.95f, topY + RH * 0.75f, RH * 0.24f, RH * 0.3f);
                    Ell(B(255, 70, 120, 230), RH * 0.95f, topY + RH * 0.75f, RH * 0.24f, RH * 0.3f);
                    break;
                default: // 鹿角发箍 + 小星星
                    var ap = P(C(255, 140, 90, 45), Math.Max(1.2f, RH * 0.1f));
                    Line(ap, -RH * 0.4f, topY + RH * 0.1f, -RH * 0.7f, topY - RH * 0.7f);
                    Line(ap, -RH * 0.55f, topY - RH * 0.3f, -RH * 0.95f, topY - RH * 0.45f);
                    Line(ap, RH * 0.4f, topY + RH * 0.1f, RH * 0.7f, topY - RH * 0.7f);
                    Line(ap, RH * 0.55f, topY - RH * 0.3f, RH * 0.95f, topY - RH * 0.45f);
                    break;
            }
        }

        static Color Mix(Color a, Color b, float t)
        {
            return Color.FromArgb(a.A, (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        // ---------- 圣诞小伙伴 ----------
        static readonly float[] petDesignH = { 36, 44, 36, 42 };

        static int face;   // 0 平常 1 吓到了（被拎到半空）

        static void DrawPet(Pet p)
        {
            float u = p.H / petDesignH[p.Kind];
            float dh = petDesignH[p.Kind];
            var st = g.Save();
            float hop = p.JoyT > 0 && p.State == 1 ? Math.Abs(Sin(p.T * 12)) * 5 * u : 0;
            if (p.Chute)
            {
                // 像钟摆一样挂在伞下面晃：绕伞的挂点转
                float cy = Sim.ChuteY(p);
                g.TranslateTransform(p.X, cy);
                g.RotateTransform(p.Tilt * 57.3f);
                DrawChute(p);
                g.TranslateTransform(0, p.Bottom - cy);
            }
            else if (p.State == 2)
            {
                // 被拎着：从头顶那里晃
                g.TranslateTransform(p.X, p.Bottom - p.H);
                g.RotateTransform(p.Tilt * 57.3f);
                g.TranslateTransform(0, p.H);
            }
            else
            {
                // 绕身体中间转（被砸飞时打转）
                g.TranslateTransform(p.X, p.Bottom - hop - p.H * 0.5f);
                g.RotateTransform(p.Tilt * 57.3f);
                g.TranslateTransform(0, p.H * 0.5f);
            }
            float sx = 1f, sy = 1f;
            if (p.State == 2) { float w = Sin(p.T * 18) * Math.Min(0.12f, Math.Abs(p.VX) * 0.01f / S); sx = 1 + w; sy = 1 - w; }
            if (p.SquashT > 0) { float k = p.SquashT / 0.25f; sx *= 1 + 0.3f * k; sy *= 1 - 0.25f * k; }
            g.ScaleTransform(u * p.Dir * sx, u * sy);

            float walk = p.Moving ? p.Walk / (5f * S) : 0f;
            if (p.State == 2) walk = p.T * (p.Air > 40f * S ? 30f : 14f);     // 被拎起来手脚乱蹬
            else if (p.Chute) walk = p.T * 4f;                                 // 挂在伞下轻轻晃腿
            bool armsUp = (p.Act == Pet.BuildAct && p.Stage >= 1) || p.Carry != null || p.Chute || (p.State == 2 && p.Air > 40f * S && ((int)(p.T * 6) & 1) == 0);
            float throwA = 0;
            if (p.Act == Pet.ThrowAct && p.State == 1) throwA = p.ActT > 0.35f ? -1.6f * (1 - (p.ActT - 0.35f) / 0.35f) : 1.2f * (p.ActT / 0.35f) - 0.4f;
            bool blink = p.BlinkT < 0, dizzy = p.HitT > 0;
            face = (p.State == 2 && (p.Air > 40f * S || p.AlarmT > 0)) || (p.State == 0 && p.SpinV != 0) ? 1 : 0;
            switch (p.Kind)
            {
                case 0: Penguin(walk, armsUp, throwA, blink, dizzy, p.T); break;
                case 1: Bear(walk, armsUp, throwA, blink, dizzy, p.T); break;
                case 2: Ginger(walk, armsUp, throwA, blink, dizzy, p.T); break;
                default: Deer(walk, armsUp, throwA, blink, dizzy, p.T); break;
            }
            face = 0;
            if (p.SnowT > 0) SnowOnPet(p, dh);
            if (dizzy) DizzyStars(dh + 4, p.T);
            else if (p.AngryT > 0 && p.State == 1) AngerMark(p.Kind == 3 ? 22 : 9, -dh - 2, p.T);
            if (p.AlarmT > 0) Exclaim(p.Kind == 3 ? 14 : 0, -dh - 10 - (0.9f - p.AlarmT) * 6, p.AlarmT);
            g.Restore(st);
            if (p.Chute) Dirty(p.X - p.H * 2.3f, Sim.ChuteY(p) - p.H * 1.2f, p.H * 4.6f, p.H * 3.8f);
            else
            {
                float rr = Math.Max(p.W, p.H) * 1.25f + 24 * u;
                Dirty(p.X - rr, p.Bottom - p.H * 0.5f - rr - hop, rr * 2, rr * 2 + hop);
            }
        }

        // 被雪球砸中：身上糊一坨雪，慢慢往下滑、化掉
        static void SnowOnPet(Pet p, float dh)
        {
            int a = (int)(255 * Math.Min(1f, p.SnowT / 0.8f));
            var b = B(a, 252, 253, 255); var sh = B(a / 3, 190, 205, 230);
            float slide = (3.5f - p.SnowT) * 2.2f;
            float x = p.SnowSide * 7, y = -dh * 0.72f + slide;
            Ell(sh, x + 0.8f, y + 1.2f, 7.5f, 5.8f);
            Ell(b, x, y, 7, 5.5f);
            Ell(b, x - 5, y - 3, 3.6f, 3.2f); Ell(b, x + 5, y - 2, 3.2f, 3);
            Ell(b, x + p.SnowSide * 6, y + 3, 2.6f, 2.4f);
            Ell(b, x - 3, y + 5 + slide * 0.6f, 1.8f, 2.2f);
            Ell(b, x + 2, y + 6.5f + slide, 1.4f, 1.8f);
            Ell(B(a, 255, 255, 255), x - 2, y - 2, 1.6f, 1.2f);
        }

        // 生气的“青筋”符号
        static void AngerMark(float x, float y, float t)
        {
            float k = 1 + 0.15f * Sin(t * 14);
            var pen = P(C(255, 230, 40, 50), 1.7f);
            float r = 4.5f * k, gp = 1.3f * k;
            for (int i = 0; i < 4; i++)
            {
                float sxn = (i == 0 || i == 3) ? -1 : 1, syn = i < 2 ? -1 : 1;
                float cx = x + sxn * gp, cy = y + syn * gp;
                Line(pen, cx + sxn * r * 0.15f, cy + syn * r, cx + sxn * r * 0.15f, cy + syn * r * 0.35f);
                Line(pen, cx + sxn * r * 0.15f, cy + syn * r * 0.35f, cx + sxn * r, cy + syn * r * 0.15f);
            }
        }

        // 刚被拎起来：头顶冒个“！”
        static void Exclaim(float x, float y, float life)
        {
            int a = (int)(255 * Math.Min(1f, life / 0.25f));
            float k = 1 + Math.Max(0, life - 0.7f) * 2;
            var b = B(a, 240, 50, 60);
            Poly(b, x - 2.4f * k, y - 11 * k, x + 2.4f * k, y - 11 * k, x + 1.2f * k, y - 2.5f * k, x - 1.2f * k, y - 2.5f * k);
            Ell(b, x, y + 0.8f * k, 1.6f * k, 1.6f * k);
        }

        static void Eye(float x, float y, float r, bool blink, bool dizzy)
        {
            if (dizzy)
            {
                var pp = P(C(255, 30, 30, 40), 1.1f);
                Line(pp, x - r, y - r, x + r, y + r); Line(pp, x - r, y + r, x + r, y - r);
                return;
            }
            if (face == 1)
            {
                // 吓到：眼睛瞪圆，小小的黑眼珠
                Ell(B(255, 255, 255, 255), x, y, r * 1.45f, r * 1.45f);
                EllO(P(C(255, 30, 30, 40), 0.7f), x, y, r * 1.45f, r * 1.45f);
                Ell(B(255, 25, 25, 35), x + r * 0.2f, y, r * 0.55f, r * 0.55f);
                return;
            }
            if (blink) { Line(P(C(255, 30, 30, 40), 1.2f), x - r, y, x + r, y); return; }
            Ell(B(255, 25, 25, 35), x, y, r, r);
            Ell(B(255, 255, 255, 255), x + r * 0.35f, y - r * 0.35f, r * 0.35f, r * 0.35f);
        }

        static void Penguin(float walk, bool armsUp, float throwA, bool blink, bool dizzy, float t)
        {
            float fl = Math.Max(0, Sin(walk)) * 2.5f, fr = Math.Max(0, -Sin(walk)) * 2.5f;
            var orange = B(255, 250, 150, 40);
            Ell(orange, -5, -1.8f - fl, 5, 2.2f); Ell(orange, 5, -1.8f - fr, 5, 2.2f);
            var navy = B(255, 34, 40, 58);
            // 后面的翅膀
            Flipper(-11, -18, 0.25f + Sin(walk) * 0.15f, navy);
            Ell(navy, 0, -17, 13, 16.5f);
            Ell(B(255, 250, 250, 252), 2, -13.5f, 8.5f, 11.5f);
            // 前面的翅膀（扔雪球时抬起）
            float fa = armsUp ? -2.6f : (throwA != 0 ? -0.3f + throwA : -0.25f - Sin(walk) * 0.15f);
            Flipper(10, -18, fa, navy);
            Eye(5.5f, -25, 2.1f, blink, dizzy);
            Poly(orange, 9, -23.5f, 16, -21.5f, 9, -19.5f);
            Ell(B(120, 255, 120, 140), 7, -20, 2.2f, 1.4f);
            // 红围巾 + 圣诞帽
            Ell(B(255, 215, 35, 45), 0, -17, 12, 2.4f);
            Poly(B(255, 190, 25, 35), -7, -17, -4, -17, -9, -9, -12, -10);
            Poly(B(255, 215, 35, 45), -10, -29.5f, 9, -30.5f, -4, -41, -13, -38);
            Ell(B(255, 250, 250, 250), -13.5f, -38, 2.6f, 2.6f);
            Ell(B(255, 250, 250, 250), -0.5f, -30, 10.5f, 2.6f);
        }

        static void Flipper(float x, float y, float ang, Brush b)
        {
            var st = g.Save();
            g.TranslateTransform(x, y);
            g.RotateTransform(ang * 57.3f);
            Ell(b, 0, 6, 3.2f, 7.5f);
            g.Restore(st);
        }

        static void Limb(float x, float y, float ang, float len, float w, Brush b)
        {
            var st = g.Save();
            g.TranslateTransform(x, y);
            g.RotateTransform(ang * 57.3f);
            Ell(b, 0, len / 2, w / 2, len / 2 + w * 0.2f);
            g.Restore(st);
        }

        static void Bear(float walk, bool armsUp, float throwA, bool blink, bool dizzy, float t)
        {
            var fur = B(255, 246, 243, 234); var shade = B(255, 222, 218, 205); var outline = P(C(255, 175, 170, 158), 1.1f);
            float ll = Math.Max(0, Sin(walk)) * 3, lr = Math.Max(0, -Sin(walk)) * 3;
            Ell(shade, -6, -5 - ll, 5, 6); Ell(shade, 7, -5 - lr, 5, 6);
            Limb(-12, -25, 0.35f + Sin(walk) * 0.2f, 13, 8, shade);
            Ell(fur, 0, -18, 14.5f, 14); EllO(outline, 0, -18, 14.5f, 14);
            Ell(B(255, 252, 250, 244), 2, -15, 8, 8.5f);
            // 绿围巾
            Ell(B(255, 40, 150, 75), 1, -28, 11, 2.6f);
            Poly(B(255, 30, 125, 60), -6, -28, -3, -28, -8, -19, -11, -20);
            // 头
            Ell(fur, -4, -41, 4.2f, 4.2f); Ell(fur, 9, -41, 4.2f, 4.2f);
            Ell(B(255, 235, 190, 190), -4, -41, 2, 2); Ell(B(255, 235, 190, 190), 9, -41, 2, 2);
            Ell(fur, 3, -34, 10.5f, 9.5f); EllO(outline, 3, -34, 10.5f, 9.5f);
            Ell(B(255, 252, 250, 244), 9, -31.5f, 5.2f, 4);
            Ell(B(255, 35, 35, 40), 13, -33, 2.2f, 1.7f);
            Eye(5.5f, -36.5f, 1.6f, blink, dizzy);
            g.DrawArc(P(C(255, 60, 55, 55), 0.9f), 8, -32, 5, 3, 10, 140);
            float aa = armsUp ? -2.7f : (throwA != 0 ? -0.2f + throwA : -0.35f - Sin(walk) * 0.2f);
            Limb(11, -25, aa, 13, 8, fur);
        }

        static void Ginger(float walk, bool armsUp, float throwA, bool blink, bool dizzy, float t)
        {
            var cookie = C(255, 196, 120, 62); var dark = C(255, 140, 82, 38); var icing = P(C(255, 255, 255, 255), 1.4f);
            var limb = P(cookie, 7); var limbO = P(dark, 8.6f);
            float sw = Sin(walk) * 4;
            // 腿
            Line(limbO, -4, -12, -6 + sw, -3.5f); Line(limbO, 4, -12, 6 - sw, -3.5f);
            Line(limb, -4, -12, -6 + sw, -3.5f); Line(limb, 4, -12, 6 - sw, -3.5f);
            // 手
            float aa = armsUp ? -2.4f : (throwA != 0 ? throwA : -0.2f);
            float hx = 8 + Cos(aa) * 8, hy = -21 + Sin(aa) * 8;
            Line(limbO, -8, -21, -14, -15 - Sin(walk)); Line(limb, -8, -21, -14, -15 - Sin(walk));
            Line(limbO, 8, -21, hx, hy); Line(limb, 8, -21, hx, hy);
            Ell(B(dark), 0, -17, 9.8f, 10.8f); Ell(B(cookie), 0, -17, 9, 10);
            Ell(B(dark), 1, -29, 8.8f, 8.8f); Ell(B(cookie), 1, -29, 8, 8);
            // 糖霜
            Line(icing, -14.5f, -17, -12.5f, -14); Line(icing, -7.5f, -5, -5, -4.5f);
            Line(icing, hx - 1, hy - 1, hx + 1, hy + 1); Line(icing, 6 - sw - 2, -4.5f, 6 - sw + 1, -5);
            Eye(-1.5f, -30.5f, 1.4f, blink, dizzy); Eye(4.5f, -30.5f, 1.4f, blink, dizzy);
            g.DrawArc(icing, -1, -30, 6, 4.5f, 20, 140);
            Ell(B(255, 225, 40, 50), 1, -17, 1.8f, 1.8f); Ell(B(255, 40, 170, 80), 1, -11.5f, 1.8f, 1.8f);
            // 红领结
            Poly(B(255, 220, 35, 45), 1, -22, -4, -24.5f, -4, -19.5f); Poly(B(255, 220, 35, 45), 1, -22, 6, -24.5f, 6, -19.5f);
        }

        static void Deer(float walk, bool armsUp, float throwA, bool blink, bool dizzy, float t)
        {
            var fur = B(255, 150, 96, 56); var furD = C(255, 115, 70, 40); var belly = B(255, 215, 180, 140);
            var leg = P(furD, 3.4f); var hoof = P(C(255, 60, 40, 30), 3.6f);
            float s1 = Sin(walk) * 4, s2 = -s1;
            float[] lx = { -12, -6, 9, 15 }; float[] sw = { s1, s2, s2, s1 };
            for (int i = 0; i < 4; i++)
            {
                Line(leg, lx[i], -16, lx[i] + sw[i] * 0.6f, -4);
                Line(hoof, lx[i] + sw[i] * 0.6f, -4, lx[i] + sw[i] * 0.6f, -1.5f);
            }
            Ell(B(255, 250, 250, 250), -18, -23, 3, 2.4f);
            Ell(fur, 0, -20, 18, 8);
            Ell(belly, 0, -16, 12, 3.5f);
            // 脖子和头
            Poly(fur, 8, -24, 14, -18, 20, -33, 14, -37);
            Ell(B(255, 200, 30, 40), 15.5f, -27, 4.5f, 2.2f);
            Ell(B(255, 245, 200, 50), 15.5f, -24.5f, 1.8f, 1.8f);
            var ant = P(C(255, 120, 82, 45), 1.6f);
            Line(ant, 15, -40, 11, -50); Line(ant, 13, -45, 8, -48); Line(ant, 11, -50, 13, -55);
            Line(ant, 18, -40, 21, -51); Line(ant, 20, -46, 25, -48); Line(ant, 21, -51, 19, -55);
            Ell(fur, 13, -39, 3.2f, 1.8f);
            Ell(fur, 19, -36, 6.5f, 5);
            Ell(fur, 24, -34, 4.5f, 3.4f);
            Eye(19, -37.5f, 1.4f, blink, dizzy);
            // 红鼻子（会发光）
            float glow = 0.6f + 0.4f * Sin(t * 4);
            Ell(B((int)(80 * glow), 255, 60, 60), 28, -34.5f, 5, 5);
            Ell(B(255, 230, 30, 40), 28, -34.5f, 2.6f, 2.6f);
            Ell(B(200, 255, 200, 200), 27.3f, -35.3f, 0.8f, 0.8f);
        }

        static void DizzyStars(float h, float t)
        {
            for (int i = 0; i < 3; i++)
            {
                double a = t * 5 + i * 2.1;
                float x = Cos(a) * 9, y = -h + Sin(a) * 2.5f;
                Star(x, y, 2.8f, B(255, 255, 215, 60));
            }
        }

        static void Star(float x, float y, float r, Brush b)
        {
            var pts = new float[20];
            for (int i = 0; i < 10; i++)
            {
                double a = -Math.PI / 2 + i * Math.PI / 5;
                float rr = i % 2 == 0 ? r : r * 0.45f;
                pts[i * 2] = x + Cos(a) * rr; pts[i * 2 + 1] = y + Sin(a) * rr;
            }
            Poly(b, pts);
        }

        // 每种小伙伴的伞配色：主色 / 副色
        static readonly Color[,] chuteCol = {
            { Color.FromArgb(225, 40, 50), Color.FromArgb(250, 250, 250) },
            { Color.FromArgb(40, 160, 85), Color.FromArgb(250, 250, 250) },
            { Color.FromArgb(245, 185, 40), Color.FromArgb(220, 45, 55) },
            { Color.FromArgb(60, 125, 235), Color.FromArgb(250, 250, 250) } };

        static float EaseOutBack(float t) { t = Sim.Clamp(t, 0, 1) - 1; return 1 + t * t * (2.7f * t + 1.7f); }

        // 原点 = 伞的挂点（伞面底边中心）；小伙伴的脚在下面 2.3 个身高处
        static void DrawChute(Pet p)
        {
            float H = p.H, e = EaseOutBack(p.ChuteT);
            float w = H * 0.95f * (0.25f + 0.75f * e), h = H * 0.62f * (0.45f + 0.55f * e);
            float breathe = 1 + 0.03f * Sin(p.T * 3);
            w *= breathe;
            // 伞绳：从伞边连到小伙伴举起的两只手
            float hy = H * 1.45f, hx = p.W * 0.28f;
            var rope = P(C(190, 110, 100, 95), Math.Max(0.7f, H * 0.018f));
            for (int i = 0; i <= 6; i += 2)
            {
                float rx = -w + 2 * w * i / 6f;
                Line(rope, rx, 0, rx < 0 ? -hx : (rx > 0 ? hx : 0), hy);
            }
            DrawCanopy(w, h, p.Kind, 255, 0);
        }

        // 伞面：6 片伞布从顶点弯到边，底边是一个个小弧；右半边稍暗显得立体
        static void DrawCanopy(float w, float h, int kind, int alpha, float squash)
        {
            const int N = 6;
            Color c1 = chuteCol[kind % 4, 0], c2 = chuteCol[kind % 4, 1];
            for (int i = 0; i < N; i++)
            {
                float x0 = -w + 2 * w * i / N, x1 = -w + 2 * w * (i + 1) / N;
                var pts = new List<PointF>();
                for (int k = 0; k <= 6; k++) { double t = k / 6.0 * Math.PI / 2; pts.Add(new PointF(x0 * Sin(t), -h * Cos(t) * (1 - squash))); }
                for (int k = 1; k < 6; k++) { float t = k / 6f; pts.Add(new PointF(x0 + (x1 - x0) * t, h * 0.13f * Sin(t * Math.PI))); }
                for (int k = 6; k >= 0; k--) { double t = k / 6.0 * Math.PI / 2; pts.Add(new PointF(x1 * Sin(t), -h * Cos(t) * (1 - squash))); }
                Color c = i % 2 == 0 ? c1 : c2;
                float dark = i >= N / 2 ? 0.86f : 1f;
                g.FillPolygon(B(alpha, (int)(c.R * dark), (int)(c.G * dark), (int)(c.B * dark)), pts.ToArray());
            }
            // 高光 + 顶上的小星星
            Ell(B(alpha * 70 / 255, 255, 255, 255), -w * 0.38f, -h * 0.62f * (1 - squash), w * 0.2f, h * 0.17f);
            if (squash < 0.5f) Star(0, -h - h * 0.08f, Math.Max(2f, h * 0.16f), B(alpha, 255, 215, 60));
        }

        // ---------- 礼物 ----------
        // ---------- 圣诞老人雪橇 ----------
        static void DrawSleigh(Sleigh sl)
        {
            var st = g.Save();
            g.TranslateTransform(sl.X, sl.Y);
            g.RotateTransform(Sin(sl.T * 2.0 + 1) * 3);
            g.ScaleTransform(S * sl.Dir, S);
            float t = sl.T;
            // 驯鹿
            float[] dx = { 70, 70, 120, 120, 170 }; float[] dy = { -6, 4, -10, 0, -14 };
            var rein = P(C(255, 150, 100, 50), 1.1f);
            for (int i = 0; i < dx.Length; i++) Line(rein, 24, -18, dx[i] + 10, dy[i] - 14);
            for (int i = 0; i < dx.Length; i++) FlyingDeer(dx[i], dy[i] + Sin(t * 8 + i) * 2.5f, t * 8 + i * 1.3f, i == dx.Length - 1, t);
            // 礼物袋
            Ell(B(255, 150, 105, 60), -30, -30, 15, 14);
            g.FillRectangle(B(255, 60, 120, 230), -40, -46, 9, 9);
            g.FillRectangle(B(255, 40, 160, 80), -28, -48, 8, 8);
            // 圣诞老人
            Ell(B(255, 215, 30, 40), -10, -30, 12, 12);
            g.FillRectangle(B(255, 40, 30, 30), -21, -27, 22, 3);
            Ell(B(255, 250, 215, 185), -8, -44, 6.5f, 6.5f);
            Ell(B(255, 250, 250, 250), -6, -38, 7, 6);
            Ell(B(255, 245, 245, 245), -8, -50, 7.5f, 2.2f);
            Poly(B(255, 215, 30, 40), -15, -50, -1, -50, -12, -62, -20, -58);
            Ell(B(255, 250, 250, 250), -20, -58, 2.4f, 2.4f);
            Ell(B(255, 40, 40, 50), -4.5f, -45.5f, 0.9f, 0.9f);
            Limb(-2, -36, -2.2f + Sin(t * 6) * 0.4f, 10, 5, B(255, 215, 30, 40));
            // 雪橇
            Poly(B(255, 200, 25, 35), -42, -4, -40, -28, -26, -24, 14, -14, 24, -24, 30, -10, 22, 2, -36, 2);
            var gold = P(C(255, 245, 195, 60), 2.2f);
            g.DrawLines(gold, new PointF[] { new PointF(-40, -26), new PointF(-26, -22), new PointF(14, -12), new PointF(24, -22) });
            Line(gold, -36, 8, 26, 8);
            g.DrawArc(gold, 22, -2, 12, 10, 270, 180);
            Line(gold, -28, 2, -28, 8); Line(gold, 14, 2, 14, 8);
            g.Restore(st);
            Dirty(sl.X - 220 * S, sl.Y - 80 * S, 440 * S, 110 * S);
        }

        static void FlyingDeer(float x, float y, float ph, bool rudolph, float t)
        {
            var fur = B(255, 140, 90, 52); var leg = P(C(255, 110, 68, 38), 2.2f);
            float a = Sin(ph) * 0.6f;
            Line(leg, x - 9, y - 6, x - 15 + a * 6, y + 3); Line(leg, x - 5, y - 6, x - 10 - a * 6, y + 4);
            Line(leg, x + 7, y - 6, x + 13 + a * 6, y + 2); Line(leg, x + 10, y - 6, x + 17 - a * 6, y + 1);
            Ell(fur, x, y - 9, 13, 5.5f);
            Poly(fur, x + 7, y - 12, x + 12, y - 8, x + 17, y - 19, x + 13, y - 21);
            Ell(fur, x + 17, y - 21, 5, 3.6f);
            Ell(B(255, 250, 250, 250), x - 13, y - 11, 2, 1.6f);
            var ant = P(C(255, 120, 82, 45), 1.2f);
            Line(ant, x + 15, y - 24, x + 12, y - 31); Line(ant, x + 13, y - 28, x + 9, y - 29);
            Line(ant, x + 17, y - 24, x + 19, y - 31);
            if (rudolph)
            {
                float glow = 0.6f + 0.4f * Sin(t * 5);
                Ell(B((int)(90 * glow), 255, 60, 60), x + 22, y - 21, 5, 5);
                Ell(B(255, 230, 30, 40), x + 22, y - 21, 2.2f, 2.2f);
            }
            else Ell(B(255, 60, 40, 30), x + 22, y - 21, 1.3f, 1.3f);
        }

        // ---------- 圣诞树（站在主屏任务栏右边） ----------

        static void DrawTreeOnGround(Rectangle sf)
        {
            float x = sim.TreeX, by = sim.TreeBaseY, ts = sim.TreeScale;
            if (!Hits(sf, x, by - 60 * S * ts, 130 * S * ts)) return;
            var st = g.Save();
            g.TranslateTransform(x, by);
            // 被点了：左右摇几下
            if (sim.TreeShakeT > 0) g.RotateTransform(Sin(sim.T * 26) * 7f * Math.Min(1, sim.TreeShakeT));
            g.ScaleTransform(S * ts, S * ts);
            float t = sim.T;
            g.FillRectangle(B(255, 110, 70, 40), -5, -14, 10, 14);
            var dk = B(255, 22, 110, 55); var lt = B(255, 40, 145, 70); var snow = B(255, 250, 252, 255);
            float[] tw = { 36, 29, 21 }; float[] ty = { -12, -38, -62 }; float[] th = { 34, 32, 30 };
            for (int k = 0; k < 3; k++)
            {
                Poly(dk, -tw[k], ty[k], tw[k], ty[k], 0, ty[k] - th[k]);
                Poly(lt, -tw[k] * 0.15f, ty[k], tw[k] * 0.55f, ty[k], 0, ty[k] - th[k] * 0.85f);
                Poly(snow, -tw[k] * 0.45f, ty[k] - th[k] * 0.55f, 0, ty[k] - th[k] - 1, tw[k] * 0.45f, ty[k] - th[k] * 0.55f, tw[k] * 0.2f, ty[k] - th[k] * 0.62f, 0, ty[k] - th[k] * 0.5f, -tw[k] * 0.2f, ty[k] - th[k] * 0.62f);
            }
            float[] ox = { -22, 14, -6, 24, -16, 8, -10, 12, 0, -26, 28 };
            float[] oy = { -18, -20, -30, -14, -44, -46, -58, -62, -74, -14, -16 };
            for (int k = 0; k < ox.Length; k++)
            {
                float b = 0.55f + 0.45f * Sin(t * 3 + k * 1.9);
                Color c = Festive[k % 5];
                Ell(B((int)(70 * b), c.R, c.G, c.B), ox[k], oy[k], 5.5f, 5.5f);
                Ell(B(255, (int)(c.R * (0.6 + 0.4 * b)), (int)(c.G * (0.6 + 0.4 * b)), (int)(c.B * (0.6 + 0.4 * b))), ox[k], oy[k], 3, 3);
            }
            float sb = 0.75f + 0.25f * Sin(t * 2.5);
            Ell(B((int)(90 * sb), 255, 230, 120), 0, -94, 11, 11);
            Star(0, -94, 8, B(255, 255, 210, 60));
            // 树下的礼物
            g.FillRectangle(B(255, 220, 40, 50), -32, -11, 13, 11); g.FillRectangle(B(255, 255, 215, 70), -27, -11, 3, 11);
            g.FillRectangle(B(255, 60, 120, 230), 20, -9, 12, 9); g.FillRectangle(B(255, 250, 250, 250), 25, -9, 2.5f, 9);
            // 小伙伴挂上去的礼物
            float[] hx = { -18, 16, -4, 20, -22, 6, -12, 12, 0 };
            float[] hy = { -24, -26, -36, -16, -14, -50, -54, -66, -80 };
            for (int k = 0; k < sim.TreeHung.Count && k < hx.Length; k++)
            {
                var s2 = g.Save();
                g.TranslateTransform(hx[k], hy[k] + 3);
                g.RotateTransform(Sin(sim.T * 2 + k) * 6);
                Line(P(C(255, 240, 220, 150), 0.6f), 0, -7, 0, -4);
                GiftBox(8, 7, sim.TreeHung[k], 255, 0, 0);
                g.Restore(s2);
            }
            g.Restore(st);
            float e = 50 * S * ts;
            Dirty(x - e, by - 112 * S * ts, e * 2, 116 * S * ts);
        }

        // ---------- 铲雪车 ----------
        static readonly Color[] plowBody = { Color.FromArgb(250, 190, 30), Color.FromArgb(215, 40, 45), Color.FromArgb(185, 115, 60), Color.FromArgb(150, 205, 240) };

        static void DrawPlow(Plow p)
        {
            float gy = p.L.Rect.Top, x = p.X;
            float heap = sim.PlowHeap(p);
            if (heap > 1) FillSnowBall(x + heap * 0.7f, gy - heap * 0.45f, heap * 1.1f, heap * 0.75f);
            var st = g.Save();
            g.TranslateTransform(x, gy);
            g.ScaleTransform(S, S);
            Color body = plowBody[p.Style % 4], dark = Mix(body, Color.Black, 0.3f);
            // 铲子
            Poly(B(255, 150, 160, 175), -4, -30, 4, -33, 6, 0, -4, 0);
            Line(P(C(255, 90, 95, 105), 3), -14, -16, -4, -16);
            // 车身 + 驾驶室
            g.FillRectangle(B(body), -88, -28, 74, 18);
            g.FillRectangle(B(dark), -88, -14, 74, 4);
            g.FillRectangle(B(body), -66, -50, 32, 24);
            g.FillRectangle(B(255, 170, 215, 245), -60, -46, 20, 12);
            g.FillRectangle(B(255, 250, 252, 255), -68, -53, 36, 4);
            g.FillRectangle(B(255, 70, 70, 75), -84, -40, 4, 12);
            // 闪灯
            bool on = Sin(p.T * 10) > 0;
            Ell(on ? B(255, 255, 150, 30) : B(255, 170, 100, 30), -50, -55, 3.5f, 3);
            if (on) Ell(B(80, 255, 170, 60), -50, -55, 9, 9);
            // 轮子
            float rot = p.X / (9 * S);
            for (int k = 0; k < 2; k++)
            {
                float wx = k == 0 ? -74 : -28;
                Ell(B(255, 35, 35, 40), wx, -9, 9, 9);
                Ell(B(255, 150, 150, 160), wx, -9, 3.5f, 3.5f);
                Line(P(C(255, 90, 90, 100), 1.4f), wx + Cos(rot) * 6, -9 + Sin(rot) * 6, wx - Cos(rot) * 6, -9 - Sin(rot) * 6);
            }
            g.Restore(st);
            Dirty(x - 95 * S, gy - 70 * S, 100 * S + heap * 2.2f, 72 * S);
        }

        // ---------- 小特效 ----------
        static void DrawSparkle(Sparkle sp)
        {
            int a = (int)(255 * Sim.Clamp(sp.Life, 0, 1));
            if (a <= 0) return;
            float x = sp.X, y = sp.Y, s = sp.Size * (0.6f + Math.Min(1, sp.Life) * 0.4f);
            if (sp.Kind == 1)
            {
                var b = B(a, 255, 90, 130);
                Ell(b, x - s * 0.28f, y - s * 0.15f, s * 0.32f, s * 0.32f); Ell(b, x + s * 0.28f, y - s * 0.15f, s * 0.32f, s * 0.32f);
                Poly(b, x - s * 0.58f, y - s * 0.05f, x + s * 0.58f, y - s * 0.05f, x, y + s * 0.6f);
            }
            else if (sp.Kind == 2) Ell(B(a, 255, 225, 120), x, y, s * 0.35f, s * 0.35f);
            else
            {
                var b = B(a, 255, 250, 215);
                Ell(b, x, y, s, s * 0.16f); Ell(b, x, y, s * 0.16f, s);
            }
            Dirty(x - s, y - s, s * 2, s * 2);
        }

        static void DrawFx(Fx f)
        {
            if (DrawFxExtra(f)) return;
            float t = 1 - Sim.Clamp(f.Life / f.Max, 0, 1);   // 0 → 1
            float fade = 1 - t;
            switch (f.Kind)
            {
                case 0:
                {
                    // “啪”：一朵尖尖的白色爆炸星，里面淡黄
                    float r = f.R * (0.55f + 0.6f * (float)Math.Sqrt(t));
                    var pts = new float[24]; var inner = new float[24];
                    for (int i = 0; i < 12; i++)
                    {
                        double a = f.Rot + i * Math.PI / 6;
                        float rr = i % 2 == 0 ? r : r * 0.48f;
                        pts[i * 2] = f.X + Cos(a) * rr; pts[i * 2 + 1] = f.Y + Sin(a) * rr;
                        inner[i * 2] = f.X + Cos(a) * rr * 0.55f; inner[i * 2 + 1] = f.Y + Sin(a) * rr * 0.55f;
                    }
                    Poly(B((int)(240 * fade), 255, 255, 255), pts);
                    Poly(B((int)(220 * fade), 255, 240, 160), inner);
                    Dirty(f.X - r, f.Y - r, r * 2, r * 2);
                    break;
                }
                case 1:
                {
                    float r = f.R * (0.35f + 0.85f * t);
                    EllO(P(C((int)(200 * fade), 255, 255, 255), Math.Max(0.6f, 3.2f * S * fade)), f.X, f.Y, r, r * 0.8f);
                    Dirty(f.X - r - 4 * S, f.Y - r - 4 * S, r * 2 + 8 * S, r * 2 + 8 * S);
                    break;
                }
                case 2:
                {
                    // 落地后伞塌下来：先往旁边倒、压扁，再慢慢淡掉
                    float k = Math.Min(1, t * 2.4f);
                    int a = (int)(255 * Math.Min(1, fade * 2.2f));
                    var st = g.Save();
                    // 塌成扁扁一堆铺在雪上，往外滑一点、微微歪向一边
                    g.TranslateTransform(f.X + f.VX * f.R * 0.35f * k, f.Y + f.R * 0.04f * k);
                    g.RotateTransform(f.VX * 9 * k);
                    DrawCanopy(f.R * 0.95f * (1 - 0.12f * k), f.R * 0.62f, f.Color, a, 0.78f * k);
                    g.Restore(st);
                    Dirty(f.X - f.R * 2, f.Y - f.R * 1.6f, f.R * 4, f.R * 2);
                    break;
                }
                case 3:
                {
                    // 汗珠（水滴形）
                    int a = (int)(230 * Math.Min(1, fade * 2));
                    var b = B(a, 150, 205, 255);
                    float r = f.R;
                    Ell(b, f.X, f.Y, r, r);
                    Poly(b, f.X - r * 0.85f, f.Y - r * 0.5f, f.X + r * 0.85f, f.Y - r * 0.5f, f.X, f.Y - r * 2.4f);
                    Ell(B(a, 235, 248, 255), f.X - r * 0.35f, f.Y - r * 0.2f, r * 0.3f, r * 0.3f);
                    Dirty(f.X - r, f.Y - r * 2.6f, r * 2, r * 3.6f);
                    break;
                }
                case 4:
                {
                    // 开伞/收伞的一圈小烟
                    float r = f.R * (0.4f + 0.8f * t);
                    var b = B((int)(170 * fade), 255, 255, 255);
                    for (int i = 0; i < 9; i++)
                    {
                        double a = f.Rot + i * Math.PI * 2 / 9;
                        float pr = f.R * 0.13f * (1 - 0.5f * t);
                        Ell(b, f.X + Cos(a) * r, f.Y + Sin(a) * r * 0.55f, pr, pr);
                    }
                    Dirty(f.X - r - f.R * 0.2f, f.Y - r, r * 2 + f.R * 0.4f, r * 2);
                    break;
                }
                case 6:
                {
                    // 冰晶落到雪上：缩小、变淡，像化进雪里
                    int a = (int)(235 * fade);
                    float r = f.R * (1 - 0.45f * t);
                    float a60 = (float)(Math.PI / 3), rot = f.Rot % a60; if (rot < 0) rot += a60;
                    if (a > 8) CrystalShape(f.Color % 4, f.X, f.Y, r, rot, a);
                    Dirty(f.X - f.R - 2, f.Y - f.R - 2, f.R * 2 + 4, f.R * 2 + 4);
                    break;
                }
                case 5:
                {
                    // 速度线
                    float len = f.R * (0.6f + 0.4f * fade);
                    Line(P(C((int)(170 * fade), 255, 255, 255), 2f * S), f.X, f.Y, f.X - f.VX * len, f.Y - f.VY * len);
                    float x0 = Math.Min(f.X, f.X - f.VX * len), y0 = Math.Min(f.Y, f.Y - f.VY * len);
                    Dirty(x0 - 3 * S, y0 - 3 * S, Math.Abs(f.VX * len) + 6 * S, Math.Abs(f.VY * len) + 6 * S);
                    break;
                }
            }
        }

        static void DrawSplat(Splat sp)
        {
            int a = (int)(235 * Sim.Clamp(sp.Life / 1.2f, 0, 1));
            var rnd = new Random(sp.Seed);
            var b = B(a, 250, 252, 255);
            Ell(b, sp.X, sp.Y, sp.R * 0.7f, sp.R * 0.62f);
            for (int i = 0; i < 9; i++)
            {
                double ang = rnd.NextDouble() * Math.PI * 2; float d = sp.R * (0.55f + (float)rnd.NextDouble() * 0.5f), r = sp.R * (0.12f + (float)rnd.NextDouble() * 0.2f);
                Ell(b, sp.X + Cos(ang) * d, sp.Y + Sin(ang) * d, r, r);
            }
            float drip = (3.5f - sp.Life) * 6 * S;
            for (int i = 0; i < 3; i++)
            {
                float dx = (float)(rnd.NextDouble() - 0.5) * sp.R, w = sp.R * 0.09f;
                g.FillRectangle(b, sp.X + dx - w, sp.Y, w * 2, sp.R * 0.5f + drip * (0.5f + (float)rnd.NextDouble()));
                Ell(b, sp.X + dx, sp.Y + sp.R * 0.5f + drip, w * 1.3f, w * 1.3f);
            }
            Dirty(sp.X - sp.R * 1.5f, sp.Y - sp.R * 1.5f, sp.R * 3, sp.R * 3 + drip * 1.6f + sp.R);
        }

        static void DrawConfetti(Confetti c)
        {
            Color col = Festive[c.Color % Festive.Length];
            int a = (int)(255 * Sim.Clamp(c.Life, 0, 1));
            float w = 3.5f * S, h = 2 * S * Math.Abs(Cos(c.Rot * 2)) + 0.6f * S;
            float cs = Cos(c.Rot), sn = Sin(c.Rot);
            Poly(B(a, col.R, col.G, col.B),
                c.X + (-w * cs + h * sn), c.Y + (-w * sn - h * cs), c.X + (w * cs + h * sn), c.Y + (w * sn - h * cs),
                c.X + (w * cs - h * sn), c.Y + (w * sn + h * cs), c.X + (-w * cs - h * sn), c.Y + (-w * sn + h * cs));
            Dirty(c.X - 5 * S, c.Y - 5 * S, 10 * S, 10 * S);
        }
    }
}
