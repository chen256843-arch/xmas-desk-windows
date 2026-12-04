// 圣诞桌面 XmasDesk —— Windows 部分：透明窗口、控制窗口、托盘、壁纸、开机自启
// 透明分层窗口 + 按显示器缩放 + 点击穿透的做法参考 kunmumu/desktop-snow (MIT)。C# 5 语法。
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace XmasDesk
{
    static class Native
    {
        public const int GWL_EXSTYLE = -20;
        public const int WS_POPUP = unchecked((int)0x80000000);
        public const int WS_EX_LAYERED = 0x80000, WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_TOPMOST = 0x8, WS_EX_NOACTIVATE = 0x8000000, WS_EX_APPWINDOW = 0x40000;

        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; public POINT(int x, int y) { X = x; Y = y; } }
        [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int CX, CY; public SIZE(int x, int y) { CX = x; CY = y; } }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }
        [StructLayout(LayoutKind.Sequential)]
        public struct BITMAPINFOHEADER
        {
            public uint biSize; public int biWidth, biHeight; public ushort biPlanes, biBitCount;
            public uint biCompression, biSizeImage; public int biXPelsPerMeter, biYPelsPerMeter; public uint biClrUsed, biClrImportant;
        }
        [StructLayout(LayoutKind.Sequential)] public struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public uint dwFlags; }

        public delegate bool EnumProc(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
        // 系统窗口事件（最小化开始 / 隐藏 / 关掉 / 被虚拟桌面藏起来）：一发生就通知，不用等下一次扫描
        public delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);
        [DllImport("user32.dll")] public static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc proc, uint pid, uint tid, uint flags);
        [DllImport("user32.dll")] public static extern bool UnhookWinEvent(IntPtr h);
        [DllImport("winmm.dll")] public static extern uint timeBeginPeriod(uint ms);
        [DllImport("winmm.dll")] public static extern uint timeEndPeriod(uint ms);
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll")] public static extern int GetWindowTextLength(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder sb, int max);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT r, int size);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int size);
        [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr o);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateDIBSection(IntPtr dc, ref BITMAPINFOHEADER bmi, uint usage, out IntPtr bits, IntPtr sec, uint off);
        [DllImport("user32.dll")]
        public static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT dst, ref SIZE size, IntPtr hdcSrc, ref POINT src, int key, ref BLENDFUNCTION blend, int flags);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr ctx);
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr ctx);
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vk);
        [DllImport("user32.dll")] public static extern int GetSystemMetrics(int i);
        [DllImport("user32.dll")] public static extern IntPtr MonitorFromPoint(POINT pt, uint flags);
        [DllImport("user32.dll")] public static extern bool GetMonitorInfo(IntPtr hmon, ref MONITORINFO mi);
        [DllImport("shcore.dll")] public static extern int GetDpiForMonitor(IntPtr hmon, int type, out uint x, out uint y);
        [DllImport("user32.dll")] public static extern IntPtr SetCapture(IntPtr h);
        [DllImport("user32.dll")] public static extern bool ReleaseCapture();
        [DllImport("user32.dll")] public static extern IntPtr SetCursor(IntPtr c);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool SystemParametersInfo(uint a, uint p, string pv, uint f);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool SystemParametersInfo(uint a, uint p, StringBuilder pv, uint f);
        [DllImport("shell32.dll")] public static extern int SHQueryUserNotificationState(out int state);
    }

    // 盖住一个显示器的透明窗口。高缩放（如 200%）的屏幕用“不感知 DPI”的窗口画低分辨率、让系统放大，省很多 CPU。
    class Surface : NativeWindow
    {
        public Rectangle Phys, Log;
        public float Sx = 1f;
        public bool HiddenFull;     // 这块屏幕上有全屏程序，暂时藏起来
        public int FullVotes;       // 连续几次检查结果和现在的状态不一样（连续 2 次才真的藏/显示，防止来回闪）
        public IntPtr FullHwnd;     // 是哪个窗口全屏了（它还全屏着就一直藏，哪怕你去点了别的屏幕）
        public bool Scaled;
        IntPtr memDC, hBmp, oldBmp, bits;
        public Bitmap Canvas;
        public Graphics G;
        public readonly List<Rectangle> Dirty = new List<Rectangle>();
        readonly Overlay owner;

        public Surface(Overlay owner, Rectangle phys, float scale)
        {
            this.owner = owner; Phys = phys; Log = phys;
            IntPtr old = IntPtr.Zero;
            Scaled = scale > 1.01f;
            if (Scaled)
            {
                try
                {
                    IntPtr hmon = Native.MonitorFromPoint(new Native.POINT(phys.Left + phys.Width / 2, phys.Top + phys.Height / 2), 2);
                    old = Native.SetThreadDpiAwarenessContext(new IntPtr(-1));
                    var mi = new Native.MONITORINFO(); mi.cbSize = Marshal.SizeOf(typeof(Native.MONITORINFO));
                    if (Native.GetMonitorInfo(hmon, ref mi)) Log = Rectangle.FromLTRB(mi.rcMonitor.Left, mi.rcMonitor.Top, mi.rcMonitor.Right, mi.rcMonitor.Bottom);
                    if (Log.Width >= phys.Width) Scaled = false;
                }
                catch { Scaled = false; }
                if (!Scaled)
                {
                    if (old != IntPtr.Zero) { Native.SetThreadDpiAwarenessContext(old); old = IntPtr.Zero; }
                    Log = phys;
                }
            }
            var cp = new CreateParams();
            cp.Caption = "XmasDesk";
            cp.Style = Native.WS_POPUP;
            cp.ExStyle = Native.WS_EX_LAYERED | Native.WS_EX_TRANSPARENT | Native.WS_EX_TOOLWINDOW | Native.WS_EX_TOPMOST | Native.WS_EX_NOACTIVATE;
            cp.X = Log.X; cp.Y = Log.Y; cp.Width = Log.Width; cp.Height = Log.Height;
            CreateHandle(cp);
            if (old != IntPtr.Zero) Native.SetThreadDpiAwarenessContext(old);
            Sx = (float)Log.Width / phys.Width;

            var bmi = new Native.BITMAPINFOHEADER();
            bmi.biSize = (uint)Marshal.SizeOf(typeof(Native.BITMAPINFOHEADER));
            bmi.biWidth = Log.Width; bmi.biHeight = -Log.Height; bmi.biPlanes = 1; bmi.biBitCount = 32;
            IntPtr screen = Native.GetDC(IntPtr.Zero);
            hBmp = Native.CreateDIBSection(screen, ref bmi, 0, out bits, IntPtr.Zero, 0);
            memDC = Native.CreateCompatibleDC(screen);
            oldBmp = Native.SelectObject(memDC, hBmp);
            Native.ReleaseDC(IntPtr.Zero, screen);
            Canvas = new Bitmap(Log.Width, Log.Height, Log.Width * 4, PixelFormat.Format32bppPArgb, bits);
            G = Graphics.FromImage(Canvas);
            G.SmoothingMode = SmoothingMode.AntiAlias;
            G.ScaleTransform(Sx, Sx);
        }

        public void Present()
        {
            G.Flush(FlushIntention.Sync);
            IntPtr old = IntPtr.Zero;
            if (Scaled) old = Native.SetThreadDpiAwarenessContext(new IntPtr(-1));
            var dst = new Native.POINT(Log.Left, Log.Top); var size = new Native.SIZE(Log.Width, Log.Height); var src = new Native.POINT(0, 0);
            var blend = new Native.BLENDFUNCTION(); blend.BlendOp = 0; blend.SourceConstantAlpha = 255; blend.AlphaFormat = 1;
            Native.UpdateLayeredWindow(Handle, IntPtr.Zero, ref dst, ref size, memDC, ref src, 0, ref blend, 2);
            if (Scaled) Native.SetThreadDpiAwarenessContext(old);
        }

        public void SetClickThrough(bool on)
        {
            int ex = Native.GetWindowLong(Handle, Native.GWL_EXSTYLE);
            ex = on ? (ex | Native.WS_EX_TRANSPARENT) : (ex & ~Native.WS_EX_TRANSPARENT);
            Native.SetWindowLong(Handle, Native.GWL_EXSTYLE, ex);
        }

        protected override void WndProc(ref Message m)
        {
            if (owner.SurfaceProc(this, ref m)) return;
            base.WndProc(ref m);
        }

        public void Destroy()
        {
            if (G != null) { G.Dispose(); G = null; }
            if (Canvas != null) { Canvas.Dispose(); Canvas = null; }
            if (memDC != IntPtr.Zero) { Native.SelectObject(memDC, oldBmp); Native.DeleteDC(memDC); memDC = IntPtr.Zero; }
            if (hBmp != IntPtr.Zero) { Native.DeleteObject(hBmp); hBmp = IntPtr.Zero; }
            DestroyHandle();
        }
    }

    class Overlay
    {
        public readonly Sim Sim = new Sim();
        readonly List<Surface> surfaces = new List<Surface>();
        readonly HashSet<IntPtr> own = new HashSet<IntPtr>();
        readonly Control invoker = new Control();   // 帧节拍线程通过它把“画一帧”交回界面线程
        readonly FrameClock frames;
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly Native.EnumProc enumProc;
        readonly Native.WinEventProc winEventProc;
        readonly List<IntPtr> hooks = new List<IntPtr>();
        readonly List<IntPtr> enumResult = new List<IntPtr>();
        readonly List<WinInfo> wins = new List<WinInfo>();
        long lastTick, lastWinScan, lastHiddenPoll; double lastFrameMs; int frame;
        // 流畅度自动调节：量每帧画图+上屏花多久（毫秒，平滑过的）
        double renderMs; int liteVotes, capVotes; bool capFps;
        bool paused, clickThrough = true, displayDirty;
        public bool LowPower, AutoBattery = true; bool onBattery;
        // 设置：哪些屏幕不显示 / 全屏时自动藏 / 只下在桌面上（被窗口挡住） / 启动时是否隐藏
        public readonly HashSet<string> OffScreens = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public bool AutoHideFull = true, DesktopOnly, StartPaused;
        public bool Paused { get { return paused; } }

        public Overlay()
        {
            enumProc = (h, l) => { enumResult.Add(h); return true; };
            winEventProc = OnWinEvent;   // 存在字段里，防止被垃圾回收
            invoker.CreateControl(); var ih = invoker.Handle;
            frames = new FrameClock(invoker, Tick);
            SystemEvents.DisplaySettingsChanged += (s, e) => displayDirty = true;
            SystemEvents.SessionSwitch += (s, e) =>
            {
                if (e.Reason == SessionSwitchReason.SessionLock) { Sim.DropHeld(); frames.Stop(); }
                else if (e.Reason == SessionSwitchReason.SessionUnlock && !paused) { lastTick = 0; frames.Start(); }
            };
        }

        public void Start()
        {
            paused = StartPaused;
            BuildSurfaces(true);
            PlaceLayer();
            HookWindowEvents();
            if (!paused) frames.Start();
        }

        // 关窗口/最小化时积雪马上掉：以前要等下一次扫描窗口列表（最多 100 毫秒，最小化动画还会让它“晚一拍”），
        // 现在系统一说“这个窗口要最小化/隐藏/关掉了”就把它上面的雪整片放下去
        void HookWindowEvents()
        {
            try
            {
                uint[,] ranges = { { 0x0016, 0x0016 }, { 0x8001, 0x8003 }, { 0x8017, 0x8017 } };   // MINIMIZESTART / DESTROY~HIDE / CLOAKED
                for (int i = 0; i < ranges.GetLength(0); i++)
                {
                    var h = Native.SetWinEventHook(ranges[i, 0], ranges[i, 1], IntPtr.Zero, winEventProc, 0, 0, 0x0002);   // OUTOFCONTEXT | SKIPOWNPROCESS
                    if (h != IntPtr.Zero) hooks.Add(h);
                }
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        void OnWinEvent(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
        {
            if (hwnd == IntPtr.Zero || idObject != 0 || idChild != 0 || ev == 0x8002) return;   // 只要整个窗口的事件；0x8002 是“显示”
            try { if (!paused) Sim.ReleaseWindow(hwnd.ToInt64()); } catch { }
        }

        // 改了屏幕选择 / 图层模式后调用
        public void ApplyScreens() { BuildSurfaces(true); PlaceLayer(); }
        public void ApplyLayer() { PlaceLayer(); }

        // 最上层（盖住所有窗口）或者只在桌面上（紧贴在桌面上面、被所有窗口挡住）
        void PlaceLayer()
        {
            const uint F = 0x0001 | 0x0002 | 0x0010;   // 不移动、不改大小、不激活
            if (!DesktopOnly)
            {
                foreach (var sf in surfaces) Native.SetWindowPos(sf.Handle, new IntPtr(-1), 0, 0, 0, 0, F);
                return;
            }
            enumResult.Clear();
            Native.EnumWindows(enumProc, IntPtr.Zero);
            IntPtr above = IntPtr.Zero; bool found = false;
            var sb = new StringBuilder(64);
            foreach (var h in enumResult)
            {
                if (own.Contains(h) || !Native.IsWindowVisible(h)) continue;
                sb.Length = 0; Native.GetClassName(h, sb, 64);
                string c = sb.ToString();
                if (c == "Progman" || c == "WorkerW") { found = true; break; }
                if ((Native.GetWindowLong(h, Native.GWL_EXSTYLE) & Native.WS_EX_TOPMOST) == 0) above = h;
            }
            foreach (var sf in surfaces)
            {
                Native.SetWindowPos(sf.Handle, new IntPtr(-2), 0, 0, 0, 0, F);                // 取消“总在最前”
                if (found) Native.SetWindowPos(sf.Handle, above, 0, 0, 0, 0, F);             // 放到桌面正上方
            }
        }

        static float MonitorScale(Rectangle b)
        {
            try
            {
                IntPtr hmon = Native.MonitorFromPoint(new Native.POINT(b.Left + b.Width / 2, b.Top + b.Height / 2), 2);
                uint x, y;
                if (Native.GetDpiForMonitor(hmon, 0, out x, out y) == 0 && x > 0) return x / 96f;
            }
            catch { }
            return 1f;
        }

        string surfacesSig = "";

        // 返回 true = 真的重建了。force=false 时，屏幕配置（哪几块、位置、大小、任务栏、缩放）完全没变就什么都不做
        bool BuildSurfaces(bool force)
        {
            var all = Screen.AllScreens;
            bool anyOn = false;
            foreach (var scr in all) if (!OffScreens.Contains(scr.DeviceName)) anyOn = true;
            var sig = new StringBuilder();
            foreach (var scr in all)
            {
                bool on0 = anyOn ? !OffScreens.Contains(scr.DeviceName) : scr.Primary;
                sig.Append(scr.DeviceName).Append(on0 ? "+" : "-").Append(scr.Primary ? "*" : "").Append(scr.Bounds).Append(scr.WorkingArea).Append(MonitorScale(scr.Bounds)).Append('|');
            }
            if (!force && surfaces.Count > 0 && sig.ToString() == surfacesSig) return false;
            surfacesSig = sig.ToString();

            // 正拿着东西：先放下并释放鼠标捕获（清单 B03）
            Sim.DropHeld(); Native.ReleaseCapture();
            // 同一块屏幕原来因为全屏藏着：重建后接着藏（不然重建那一下会在全屏视频上闪出来）
            var wasHidden = new Dictionary<Rectangle, IntPtr>();
            foreach (var sf in surfaces) if (sf.HiddenFull) wasHidden[sf.Phys] = sf.FullHwnd;
            foreach (var sf in surfaces) sf.Destroy();
            surfaces.Clear(); own.Clear();
            var screens = new List<Rectangle>(); var works = new List<Rectangle>();
            int primary = 0; float ps = 1f; bool gotPrimary = false;
            Rectangle vs = Rectangle.Empty;
            for (int i = 0; i < all.Length; i++)
            {
                var scr = all[i];
                bool on = anyOn ? !OffScreens.Contains(scr.DeviceName) : scr.Primary;   // 全关了就只用主屏
                if (!on) continue;
                float sc = MonitorScale(scr.Bounds);
                if (scr.Primary || !gotPrimary) { primary = screens.Count; ps = sc; gotPrimary = scr.Primary; }
                screens.Add(scr.Bounds); works.Add(scr.WorkingArea);
                vs = vs.IsEmpty ? scr.Bounds : Rectangle.Union(vs, scr.Bounds);
                var sf = new Surface(this, scr.Bounds, sc);
                surfaces.Add(sf); own.Add(sf.Handle);
                if (!clickThrough) sf.SetClickThrough(false);
                IntPtr fh;
                if (AutoHideFull && wasHidden.TryGetValue(scr.Bounds, out fh)) { sf.HiddenFull = true; sf.FullHwnd = fh; }
                if (!paused && !sf.HiddenFull) Native.ShowWindow(sf.Handle, 4);
            }
            if (vs.IsEmpty) vs = SystemInformation.VirtualScreen;
            Sim.SetDisplay(vs, screens, works, primary, ps);
            FsLog("重建显示层：" + screens.Count + " 块屏幕 " + vs);
            return true;
        }

        // ---- 鼠标 ----
        PointF CursorPos()
        {
            Native.POINT p; IntPtr old = IntPtr.Zero;
            try { old = Native.SetThreadDpiAwarenessContext(new IntPtr(-4)); } catch { }
            Native.GetCursorPos(out p);
            if (old != IntPtr.Zero) Native.SetThreadDpiAwarenessContext(old);
            return new PointF(p.X, p.Y);
        }

        void SetClickThrough(bool on)
        {
            if (on == clickThrough) return;
            foreach (var sf in surfaces) sf.SetClickThrough(on);
            clickThrough = on;
        }

        public bool SurfaceProc(Surface sf, ref Message m)
        {
            switch (m.Msg)
            {
                case 0x007E: displayDirty = true; return false;                       // WM_DISPLAYCHANGE
                case 0x0021: m.Result = (IntPtr)3; return true;                       // WM_MOUSEACTIVATE：不抢焦点
                case 0x0020: Native.SetCursor(Cursors.Hand.Handle); m.Result = (IntPtr)1; return true;
                case 0x0201:                                                          // WM_LBUTTONDOWN
                    Sim.MouseDown(CursorPos(), clock.ElapsedMilliseconds);
                    if (Sim.Holding) Native.SetCapture(sf.Handle);
                    m.Result = IntPtr.Zero; return true;
                case 0x0202:                                                          // WM_LBUTTONUP
                    Sim.MouseUp(clock.ElapsedMilliseconds); Native.ReleaseCapture();
                    m.Result = IntPtr.Zero; return true;
                case 0x0215: Sim.MouseUp(clock.ElapsedMilliseconds); return false;    // WM_CAPTURECHANGED
            }
            return false;
        }

        // ---- 窗口列表（从上到下） ----
        static readonly HashSet<string> skip = new HashSet<string> { "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd" };

        void RefreshWindows()
        {
            enumResult.Clear(); wins.Clear();
            Native.EnumWindows(enumProc, IntPtr.Zero);
            var sb = new StringBuilder(64);
            var scrs = Screen.AllScreens;
            foreach (var h in enumResult)
            {
                if (own.Contains(h) || !Native.IsWindowVisible(h) || Native.IsIconic(h)) continue;
                int cloaked;
                if (Native.DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) continue;
                int ex = Native.GetWindowLong(h, Native.GWL_EXSTYLE);
                if ((ex & Native.WS_EX_TOOLWINDOW) != 0 && (ex & Native.WS_EX_APPWINDOW) == 0) continue;
                if ((ex & Native.WS_EX_TRANSPARENT) != 0 && (ex & Native.WS_EX_LAYERED) != 0) continue;
                if (Native.GetWindowTextLength(h) == 0) continue;
                sb.Length = 0; Native.GetClassName(h, sb, 64);
                if (skip.Contains(sb.ToString())) continue;
                Native.RECT r;
                if (Native.DwmGetWindowAttribute(h, 9, out r, 16) != 0) Native.GetWindowRect(h, out r);
                var rect = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
                if (rect.Width < 80 || rect.Height < 40) continue;
                bool onShown = false;
                foreach (var sf in surfaces) { var ph = sf.Phys; if (ph.IntersectsWith(rect)) { onShown = true; break; } }
                if (!onShown) continue;
                bool holds = !Native.IsZoomed(h);
                if (holds) foreach (var s in scrs)
                        if (s.Bounds.Contains(rect.Left + rect.Width / 2, rect.Top + 1) && rect.Top <= s.Bounds.Top + 2) { holds = false; break; }
                var w = new WinInfo(); w.Id = h.ToInt64(); w.Rect = rect; w.HoldsSnow = holds;
                wins.Add(w);
            }
            Sim.SetWindows(wins);

            // 正在用的窗口：它范围里的积雪不抢鼠标（点状态栏、滚动条不会捏到雪）
            var act = Rectangle.Empty;
            IntPtr fgw = Native.GetForegroundWindow();
            if (fgw != IntPtr.Zero && !own.Contains(fgw) && !Native.IsIconic(fgw))
            {
                sb.Length = 0; Native.GetClassName(fgw, sb, 64);
                if (!skip.Contains(sb.ToString()))
                {
                    Native.RECT r;
                    if (Native.DwmGetWindowAttribute(fgw, 9, out r, 16) != 0) Native.GetWindowRect(fgw, out r);
                    act = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
                }
            }
            Sim.ActiveRect = act;
        }

        // 全屏看视频/打游戏/放幻灯片时，把那块屏幕上的雪藏起来（别的屏幕照常）
        // 判断依据只看“前台窗口是不是盖满了整块屏幕”：
        //  · 不再用系统的“免打扰状态”（SHQueryUserNotificationState）当依据——它在桌面静止时也可能在“忙/可通知”之间跳，
        //    而且我们自己盖满屏幕的透明窗口也可能被它当成全屏程序，结果整层装扮一会儿藏一会儿显示（清单 F01）
        //  · 最大化的窗口（不管有没有标题栏）都不算全屏；桌面、任务栏、我们自己的窗口都不算
        //  · 连续 2 次检查结果一致才真的藏起来/显示出来；每次变化记到 fullscreen.log 方便查
        bool CoversAsFullscreen(IntPtr h, Rectangle ph, out string why)
        {
            why = "";
            if (h == IntPtr.Zero || own.Contains(h) || !Native.IsWindow(h) || !Native.IsWindowVisible(h) || Native.IsIconic(h)) return false;
            int cloaked;
            if (Native.DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return false;
            var sb = new StringBuilder(64); Native.GetClassName(h, sb, 64);
            string cls = sb.ToString();
            if (skip.Contains(cls)) return false;
            int ex = Native.GetWindowLong(h, Native.GWL_EXSTYLE);
            if ((ex & Native.WS_EX_TRANSPARENT) != 0 && (ex & Native.WS_EX_LAYERED) != 0) return false;   // 别的透明悬浮层
            if (Native.IsZoomed(h)) return false;                                                            // 最大化 ≠ 全屏
            Native.RECT r; Native.GetWindowRect(h, out r);
            var rect = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
            if (!rect.Contains(ph)) return false;
            why = cls + " " + rect;
            return true;
        }

        void UpdateFullscreen()
        {
            IntPtr fg = IntPtr.Zero;
            if (AutoHideFull) try { fg = Native.GetForegroundWindow(); } catch { }
            foreach (var sf in surfaces)
            {
                bool want = false; string why = "";
                var ph = sf.Phys;
                if (AutoHideFull)
                {
                    try
                    {
                        if (CoversAsFullscreen(fg, ph, out why)) { want = true; if (!sf.HiddenFull) sf.FullHwnd = fg; }
                        else if (sf.HiddenFull && sf.FullHwnd != IntPtr.Zero && CoversAsFullscreen(sf.FullHwnd, ph, out why)) want = true;   // 去点了别的屏幕，这边的视频还全屏着
                    }
                    catch { want = false; }
                }
                if (want == sf.HiddenFull) { sf.FullVotes = 0; continue; }
                // 关掉“自动隐藏”时马上显示；其他情况连续 2 次一致才变
                if (AutoHideFull && ++sf.FullVotes < 2) continue;
                sf.FullVotes = 0;
                sf.HiddenFull = want;
                if (!want) sf.FullHwnd = IntPtr.Zero;
                if (!paused) Native.ShowWindow(sf.Handle, want ? 0 : 4);
                FsLog((want ? "藏起来 " : "显示 ") + ph + (want ? "  因为全屏窗口：" + why : ""));
            }
        }

        static void FsLog(string msg)
        {
            try
            {
                Directory.CreateDirectory(Settings.Dir);
                string f = Path.Combine(Settings.Dir, "fullscreen.log");
                if (File.Exists(f) && new FileInfo(f).Length > 200 * 1024) File.Delete(f);
                File.AppendAllText(f, DateTime.Now.ToString("MM-dd HH:mm:ss") + "  " + msg + Environment.NewLine);
            }
            catch { }
        }

        bool AllHidden { get { foreach (var sf in surfaces) if (!sf.HiddenFull) return false; return true; } }

        void ShowSurfaces(bool show) { foreach (var sf in surfaces) Native.ShowWindow(sf.Handle, show && !sf.HiddenFull ? 4 : 0); }

        void Tick()
        {
            if (paused) return;
            long now = clock.ElapsedMilliseconds;
            // 全部屏幕都因为全屏藏着：250 毫秒查一次就够了
            if (AllHidden && !displayDirty) { if (now - lastHiddenPoll < 250) return; lastHiddenPoll = now; }
            // 这一帧走多少：按实际过去的时间算；和 1 帧（或省电时 2 帧）差不到 2.5 毫秒就当正好，消掉计时的小抖动，动起来更匀
            double nowMs = clock.Elapsed.TotalMilliseconds;
            float dt = 1f;
            if (lastTick != 0)
            {
                double el = nowMs - lastFrameMs, ideal = 16.6667 * frames.Divider;
                dt = Math.Abs(el - ideal) < 2.5 ? frames.Divider : (float)Math.Min(3.0, el / 16.6667);
            }
            lastFrameMs = nowMs;
            lastTick = now; frame++;

            // 全部藏起来时每次都查（250 毫秒一次），退出全屏后雪马上回来
            // 显示器变了（插拔、改分辨率）先处理，哪怕现在全部屏幕都因为全屏藏着（不然新插的屏幕一直出不来）
            if (displayDirty) { displayDirty = false; if (BuildSurfaces(false)) { PlaceLayer(); UpdateFullscreen(); } }
            if (frame % 30 == 0 || AllHidden) UpdateFullscreen();
            if (frame % 30 == 0)
            {
                try { onBattery = SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline; } catch { onBattery = false; }
            }
            if (AllHidden) return;
            if (now - lastWinScan >= 80) { lastWinScan = now; RefreshWindows(); }   // 按时间扫窗口（帧率变高也不会多扫）
            if (frame % (DesktopOnly ? 45 : 120) == 0) PlaceLayer();

            var cur = CursorPos();
            // 左键按在别的程序上（拖窗口、选文字）时不要滚雪球；左右键对调过的话看右键
            int vkL = Native.GetSystemMetrics(23) != 0 ? 0x02 : 0x01;   // SM_SWAPBUTTON
            Sim.MouseBusy = !Sim.Holding && (Native.GetAsyncKeyState(vkL) & 0x8000) != 0;
            Sim.UpdateHeld(cur, now);
            SetClickThrough(!Sim.WantsMouse(cur));
            Sim.Step(dt);
            if (Sim.JinglePending) { Sim.JinglePending = false; Bells.Play(); }

            // 稳定 60 帧；省电（或电脑实在画不过来）时稳定 30 帧
            bool low = LowPower || (AutoBattery && onBattery);
            frames.Divider = (low || capFps) ? 2 : 1;

            long r0 = clock.ElapsedTicks;
            foreach (var sf in surfaces)
            {
                if (sf.HiddenFull) continue;
                Draw.Render(sf.G, Sim, sf.Phys, sf.Dirty, true);
                sf.Present();
            }
            double ms = (clock.ElapsedTicks - r0) * 1000.0 / Stopwatch.Frequency;
            renderMs = renderMs <= 0 ? ms : renderMs * 0.9 + ms * 0.1;
            AdjustQuality();
        }

        // 电脑画不过来时自动降级，画得过来再升回去（都要连续一阵子才变，不会来回跳）：
        //  1. 一帧画图超过 9 毫秒（60 帧的预算是 16.7）：先去掉雪花柔光、灯泡光晕、积雪闪光（Draw.Lite）
        //  2. 去掉了还超过 14 毫秒：改成稳定 30 帧（比 40~50 帧忽快忽慢看着顺）
        void AdjustQuality()
        {
            if (!Draw.Lite) { if (renderMs > 9) { if (++liteVotes > 30) { Draw.Lite = true; liteVotes = 0; FsLog("画面太忙（每帧 " + renderMs.ToString("0.0") + " 毫秒）：去掉柔光"); } } else liteVotes = 0; }
            else { if (renderMs < 4) { if (++liteVotes > 600) { Draw.Lite = false; liteVotes = 0; } } else liteVotes = 0; }
            if (!capFps) { if (Draw.Lite && renderMs > 14) { if (++capVotes > 30) { capFps = true; capVotes = 0; FsLog("还是画不过来（每帧 " + renderMs.ToString("0.0") + " 毫秒）：改成稳定 30 帧"); } } else capVotes = 0; }
            else { if (renderMs < 6) { if (++capVotes > 600) { capFps = false; capVotes = 0; } } else capVotes = 0; }
        }

        public void SetPaused(bool p)
        {
            paused = p;
            if (p) { Sim.DropHeld(); Native.ReleaseCapture(); SetClickThrough(true); frames.Stop(); ShowSurfaces(false); }
            else { lastTick = 0; ShowSurfaces(true); PlaceLayer(); frames.Start(); }
        }

        public void Shutdown()
        {
            frames.Stop();
            foreach (var h in hooks) try { Native.UnhookWinEvent(h); } catch { }
            hooks.Clear();
            foreach (var sf in surfaces) sf.Destroy(); surfaces.Clear();
        }
    }

    // ---- 帧节拍：稳定 60 帧 ----
    // WinForms 自带的计时器只能按 15.6 毫秒一格走，没法均匀地 60 帧（帧间隔会 15.6 / 31 毫秒来回跳，看着一顿一顿）。
    // 这里开一个后台线程，用 1 毫秒精度（timeBeginPeriod）按 16.67 毫秒一拍，每拍只是“通知”界面线程画一帧：
    // 所有逻辑和绘图仍在界面线程里，没有多线程问题；上一帧还没画完就跳过这一拍，不会越积越多。
    class FrameClock
    {
        readonly Control invoker;
        readonly Action tick;
        volatile bool running;
        volatile int gen;
        int pending;
        public volatile int Divider = 1;    // 2 = 每两拍画一帧（30 帧）

        public FrameClock(Control invoker, Action tick) { this.invoker = invoker; this.tick = tick; }

        public void Start()
        {
            if (running) return;
            running = true;
            int my = ++gen;
            var th = new Thread(() => Loop(my));
            th.IsBackground = true; th.Name = "XmasDesk frames"; th.Priority = ThreadPriority.AboveNormal;
            th.Start();
        }

        public void Stop() { running = false; gen++; }

        void Loop(int my)
        {
            try { Native.timeBeginPeriod(1); } catch { }
            try
            {
                var sw = Stopwatch.StartNew();
                const double period = 1000.0 / 60.0;
                double next = period;
                long beat = 0;
                while (running && my == gen)
                {
                    double wait = next - sw.Elapsed.TotalMilliseconds;
                    if (wait > 1.2) Thread.Sleep((int)(wait - 0.8));
                    while (sw.Elapsed.TotalMilliseconds < next) Thread.Yield();   // 最后不到 1 毫秒：让一让 CPU 等到点
                    next += period;
                    double late = sw.Elapsed.TotalMilliseconds - next;
                    if (late > period * 2) next = sw.Elapsed.TotalMilliseconds + period;   // 睡过头（休眠/卡住）就从现在重新算，不补帧
                    if (!(running && my == gen)) break;
                    if (++beat % Math.Max(1, Divider) != 0) continue;
                    if (Interlocked.CompareExchange(ref pending, 1, 0) != 0) continue;   // 上一帧还没画完
                    try { invoker.BeginInvoke(new MethodInvoker(RunTick)); }
                    catch { Interlocked.Exchange(ref pending, 0); if (invoker.IsDisposed) break; }
                }
            }
            finally { try { Native.timeEndPeriod(1); } catch { } }
        }

        void RunTick()
        {
            try { if (running) tick(); }
            catch (Exception ex) { Program.Log(ex); }
            finally { Interlocked.Exchange(ref pending, 0); }
        }
    }

    // ---- 圣诞老人来时的铃铛声（程序里现合成，不用声音文件；默认关） ----
    static class Bells
    {
        static byte[] wav;
        static System.Media.SoundPlayer player;

        public static void Play()
        {
            try
            {
                if (wav == null) wav = Make();
                if (player != null) player.Stop();
                player = new System.Media.SoundPlayer(new MemoryStream(wav));
                player.Play();
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        // 雪橇铃：一串“沙啦沙啦”的小铃铛 + 底下轻轻一个上行的叮咚
        static byte[] Make()
        {
            const int rate = 22050; float secs = 2.2f;
            int n = (int)(rate * secs);
            var buf = new float[n];
            var rnd = new Random(7);
            float[] shakes = { 0f, 0.26f, 0.52f, 0.65f, 0.78f, 1.04f, 1.30f, 1.43f, 1.56f };
            foreach (float t0 in shakes)
                for (int k = 0; k < 4; k++)
                {
                    float start = t0 + k * 0.018f + (float)rnd.NextDouble() * 0.01f;
                    double f = 2600 + rnd.NextDouble() * 1400;
                    AddTone(buf, rate, start, 0.35f, f, 0.10f, 22f);
                    AddTone(buf, rate, start, 0.35f, f * 2.76, 0.04f, 30f);
                }
            double[] chime = { 784, 988, 1175, 1568 };   // G5 B5 D6 G6
            for (int i = 0; i < chime.Length; i++) AddTone(buf, rate, 0.05f + i * 0.26f, 1.1f, chime[i], 0.12f, 3.2f);
            float peak = 0.001f;
            foreach (var v in buf) peak = Math.Max(peak, Math.Abs(v));
            var ms = new MemoryStream();
            var w = new BinaryWriter(ms);
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + n * 2); w.Write(Encoding.ASCII.GetBytes("WAVE"));
            w.Write(Encoding.ASCII.GetBytes("fmt ")); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data")); w.Write(n * 2);
            for (int i = 0; i < n; i++)
            {
                float fade = i > n - 2000 ? (n - i) / 2000f : 1f;
                w.Write((short)(buf[i] / peak * 0.42f * fade * 32767));
            }
            w.Flush();
            return ms.ToArray();
        }

        static void AddTone(float[] buf, int rate, float start, float len, double freq, float amp, float decay)
        {
            int a = (int)(start * rate), b = Math.Min(buf.Length, a + (int)(len * rate));
            for (int i = Math.Max(0, a); i < b; i++)
            {
                double t = (i - a) / (double)rate;
                double att = Math.Min(1.0, t / 0.003);
                buf[i] += (float)(Math.Sin(2 * Math.PI * freq * t) * amp * att * Math.Exp(-decay * t));
            }
        }
    }

    // ---- 设置（%APPDATA%\XmasDesk\settings.ini） ----
    static class Settings
    {
        public static string Dir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "XmasDesk"); } }
        static string FilePath { get { return Path.Combine(Dir, "settings.ini"); } }

        public static void Load(Sim s, Overlay o)
        {
            try
            {
                if (!File.Exists(FilePath)) return;
                foreach (var line in File.ReadAllLines(FilePath))
                {
                    int eq = line.IndexOf('='); if (eq <= 0) continue;
                    string k = line.Substring(0, eq).Trim(), v = line.Substring(eq + 1).Trim();
                    int n; bool isNum = int.TryParse(v, out n); bool b = v == "1";
                    switch (k)
                    {
                        case "snow": if (isNum) s.TargetCount = Math.Max(0, Math.Min(2000, n)); break;
                        case "wind": if (isNum) s.WindMode = Math.Max(0, Math.Min(3, n)); break;
                        case "acc": s.Accumulate = b; break;
                        case "play": s.Play = b; break;
                        case "lights": s.Lights = b; break;
                        case "santa": s.Santa = b; break;
                        case "tree": s.Tree = b; break;
                        case "plow": if (isNum) s.PlowMinutes = Math.Max(0, Math.Min(600, n)); break;
                        case "pets":
                            var parts = v.Split(',');
                            for (int i = 0; i < 4 && i < parts.Length; i++) { int c; if (int.TryParse(parts[i], out c)) s.PetCounts[i] = Math.Max(0, Math.Min(3, c)); }
                            break;
                        case "winlights": s.WinLights = b; break;
                        case "lightsize": if (isNum) s.LightSize = Math.Max(0, Math.Min(2, n)); break;
                        case "palette": if (isNum) s.LightPalette = Math.Max(0, Math.Min(3, n)); break;
                        case "twinkle": if (isNum) s.Twinkle = Math.Max(0, Math.Min(3, n)); break;
                        case "petauto": s.PetAuto = b; break;
                        case "petsize": if (isNum) s.PetSize = Math.Max(0, Math.Min(3, n)); break;
                        case "depth": if (isNum) s.SnowDepth = Math.Max(0, Math.Min(2, n)); break;
                        case "flakesize": if (isNum) s.FlakeSize = Math.Max(0, Math.Min(2, n)); break;
                        case "santafreq": if (isNum) s.SantaFreq = Math.Max(0, Math.Min(2, n)); break;
                        case "jingle": s.Jingle = b; break;
                        case "meteors": s.Meteors = b; break;
                        case "plowstyle": if (isNum) s.PlowStyle = Math.Max(0, Math.Min(4, n)); break;
                        case "plowspeed": if (isNum) s.PlowSpeed = Math.Max(0, Math.Min(2, n)); break;
                        case "stats":
                            var st = v.Split(',');
                            int[] sv = new int[4];
                            for (int i = 0; i < 4 && i < st.Length; i++) int.TryParse(st[i], out sv[i]);
                            s.StatMen = sv[0]; s.StatPlows = sv[1]; s.StatGifts = sv[2]; s.StatBalls = sv[3];
                            break;
                        case "low": o.LowPower = b; break;
                        case "battery": o.AutoBattery = b; break;
                        case "snowing": s.Snowing = b; break;
                        case "crystals": s.Crystals = b; break;
                        case "shown": o.StartPaused = !b; break;
                        case "autohide": o.AutoHideFull = b; break;
                        case "desktoponly": o.DesktopOnly = b; break;
                        case "offscreens":
                            o.OffScreens.Clear();
                            foreach (var d in v.Split('|')) if (d.Trim() != "") o.OffScreens.Add(d.Trim());
                            break;
                    }
                }
                s.SyncPets();
            }
            catch { }
        }

        public static void Save(Sim s, Overlay o)
        {
            try
            {
                Directory.CreateDirectory(Dir);
                var sb = new StringBuilder();
                sb.AppendLine("snow=" + s.TargetCount);
                sb.AppendLine("wind=" + s.WindMode);
                sb.AppendLine("acc=" + (s.Accumulate ? 1 : 0));
                sb.AppendLine("play=" + (s.Play ? 1 : 0));
                sb.AppendLine("lights=" + (s.Lights ? 1 : 0));
                sb.AppendLine("santa=" + (s.Santa ? 1 : 0));
                sb.AppendLine("tree=" + (s.Tree ? 1 : 0));
                sb.AppendLine("plow=" + s.PlowMinutes);
                sb.AppendLine("pets=" + string.Join(",", Array.ConvertAll(s.PetCounts, x => x.ToString())));
                sb.AppendLine("winlights=" + (s.WinLights ? 1 : 0));
                sb.AppendLine("lightsize=" + s.LightSize);
                sb.AppendLine("palette=" + s.LightPalette);
                sb.AppendLine("twinkle=" + s.Twinkle);
                sb.AppendLine("petauto=" + (s.PetAuto ? 1 : 0));
                sb.AppendLine("petsize=" + s.PetSize);
                sb.AppendLine("depth=" + s.SnowDepth);
                sb.AppendLine("flakesize=" + s.FlakeSize);
                sb.AppendLine("santafreq=" + s.SantaFreq);
                sb.AppendLine("jingle=" + (s.Jingle ? 1 : 0));
                sb.AppendLine("meteors=" + (s.Meteors ? 1 : 0));
                sb.AppendLine("plowstyle=" + s.PlowStyle);
                sb.AppendLine("plowspeed=" + s.PlowSpeed);
                sb.AppendLine("stats=" + s.StatMen + "," + s.StatPlows + "," + s.StatGifts + "," + s.StatBalls);
                sb.AppendLine("low=" + (o.LowPower ? 1 : 0));
                sb.AppendLine("battery=" + (o.AutoBattery ? 1 : 0));
                sb.AppendLine("snowing=" + (s.Snowing ? 1 : 0));
                sb.AppendLine("crystals=" + (s.Crystals ? 1 : 0));
                sb.AppendLine("shown=" + (o.Paused ? 0 : 1));
                sb.AppendLine("autohide=" + (o.AutoHideFull ? 1 : 0));
                sb.AppendLine("desktoponly=" + (o.DesktopOnly ? 1 : 0));
                sb.AppendLine("offscreens=" + string.Join("|", new List<string>(o.OffScreens).ToArray()));
                File.WriteAllText(FilePath, sb.ToString());
            }
            catch { }
        }
    }

    // ---- 壁纸：先备份原来的，再换圣诞的；可以恢复 ----
    static class Wallpaper
    {
        const uint SPI_SET = 20, SPI_GET = 0x73, SPIF = 3;
        public static string AppDir { get { return AppDomain.CurrentDomain.BaseDirectory; } }
        public static string Christmas { get { return Path.Combine(AppDir, "christmas.jpg"); } }
        public static string BackupDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "圣诞桌面-原壁纸备份"); }
        }
        static string InfoFile { get { return Path.Combine(BackupDir, "备份信息.txt"); } }

        public static string Current()
        {
            var sb = new StringBuilder(520);
            Native.SystemParametersInfo(SPI_GET, (uint)sb.Capacity, sb, 0);
            return sb.ToString();
        }

        static string RegGet(string name)
        {
            try { using (var k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop")) { object v = k == null ? null : k.GetValue(name); return v == null ? "" : v.ToString(); } }
            catch { return ""; }
        }
        static void RegSet(string name, string val)
        {
            try { using (var k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop", true)) { if (k != null) k.SetValue(name, val); } }
            catch { }
        }

        // 我们实际换上去的壁纸路径记在这里（设置文件夹），判断“是不是我们的壁纸”只认完整路径，不猜文件名（清单 B07）
        static string MarkFile { get { return Path.Combine(Settings.Dir, "applied_wallpaper.txt"); } }

        // 是不是我们换上的圣诞壁纸
        static bool IsOurs(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            if (SamePath(path, Christmas)) return true;
            if (SamePath(path, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"XmasDesk\christmas.jpg"))) return true;
            try
            {
                if (File.Exists(MarkFile))
                {
                    string m = File.ReadAllText(MarkFile, Encoding.UTF8).Trim();
                    if (m != "" && SamePath(path, m)) return true;
                }
            }
            catch { }
            return false;
        }

        // 备份“现在的”壁纸。现在已经是圣诞壁纸就不动（保留上一次的备份）；
        // 用户自己换过壁纸后再装，会备份新的那张
        public static void Backup()
        {
            string cur = Current();
            if (IsOurs(cur)) return;
            Directory.CreateDirectory(BackupDir);
            string copy = "";
            if (!string.IsNullOrEmpty(cur))
            {
                string src = cur;
                if (!File.Exists(src)) src = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Themes\TranscodedWallpaper");
                if (File.Exists(src))
                {
                    string ext = Path.GetExtension(src); if (string.IsNullOrEmpty(ext)) ext = ".jpg";
                    copy = Path.Combine(BackupDir, "原来的壁纸" + ext);
                    if (!SamePath(src, copy)) File.Copy(src, copy, true);
                }
            }
            // cur 为空 = 原来是纯色背景，恢复时也恢复成纯色
            File.WriteAllLines(InfoFile, new[] { cur, copy, RegGet("WallpaperStyle"), RegGet("TileWallpaper") }, Encoding.UTF8);
        }

        static bool SamePath(string a, string b)
        {
            try { return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase); } catch { return false; }
        }

        public static bool ApplyChristmas()
        {
            if (!File.Exists(Christmas)) return false;
            Backup();
            RegSet("WallpaperStyle", "10"); RegSet("TileWallpaper", "0");   // 填充
            bool ok = Native.SystemParametersInfo(SPI_SET, 0, Christmas, SPIF);
            if (ok) try { Directory.CreateDirectory(Settings.Dir); File.WriteAllText(MarkFile, Christmas, Encoding.UTF8); } catch { }
            return ok;
        }

        // onlyIfOurs：只有现在还是圣诞壁纸时才换回去（用户自己换过的就不动）
        public static bool Restore(bool onlyIfOurs) { string why; return Restore(onlyIfOurs, out why); }

        // 返回 false 时 why 说明原因；找不到原来的图片时不会乱改壁纸（清单 B06）
        public static bool Restore(bool onlyIfOurs, out string why)
        {
            why = "";
            if (onlyIfOurs && !IsOurs(Current())) return true;           // 现在不是圣诞壁纸：不用动
            if (!File.Exists(InfoFile)) { why = "没有找到原壁纸的备份记录"; return false; }
            var lines = File.ReadAllLines(InfoFile, Encoding.UTF8);
            if (lines.Length < 2) { why = "备份记录不完整"; return false; }
            string orig = lines[0].Trim(), copy = lines[1].Trim();
            string style = lines.Length > 2 ? lines[2] : "", tile = lines.Length > 3 ? lines[3] : "";
            string use;
            if (orig == "") use = "";                                                  // 原来就是纯色背景
            else if (File.Exists(orig) && !IsOurs(orig)) use = orig;
            else if (copy != "" && File.Exists(copy)) use = copy;
            else
            {
                why = "原来的壁纸图片和备份都找不到了（可能被删掉或挪走了），壁纸先不动。可以在 Windows 设置里自己换一张。";
                return false;
            }
            if (style != "") RegSet("WallpaperStyle", style);
            if (tile != "") RegSet("TileWallpaper", tile);
            if (!Native.SystemParametersInfo(SPI_SET, 0, use, SPIF)) { why = "Windows 没有接受换壁纸的请求"; return false; }
            try { if (File.Exists(MarkFile)) File.Delete(MarkFile); } catch { }
            return true;
        }
    }

    static class Startup
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", Name = "XmasDesk";
        public static bool IsOn()
        {
            try { using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue(Name) != null; } catch { return false; }
        }
        // 返回 true = 设置后读回来确认成功
        public static bool Set(bool on)
        {
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (on) k.SetValue(Name, "\"" + Application.ExecutablePath + "\" --tray");   // 开机时只待在托盘里
                    else k.DeleteValue(Name, false);
                }
            }
            catch (Exception ex) { Program.Log(ex); }
            return IsOn() == on;
        }
    }

    // 桌面快捷方式“圣诞桌面”：双击打开控制窗口
    static class Shortcut
    {
        static string LnkPath { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "圣诞桌面.lnk"); } }

        public static bool Create()
        {
            object sh = null, sc = null;
            try
            {
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                if (t == null) return false;
                sh = Activator.CreateInstance(t);
                sc = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { LnkPath });
                Type st = sc.GetType();
                st.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { Application.ExecutablePath });
                st.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { Path.GetDirectoryName(Application.ExecutablePath) });
                st.InvokeMember("Description", BindingFlags.SetProperty, null, sc, new object[] { "圣诞桌面 控制窗口" });
                st.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
            }
            catch (Exception ex) { Program.Log(ex); }
            finally
            {
                if (sc != null && Marshal.IsComObject(sc)) Marshal.FinalReleaseComObject(sc);
                if (sh != null && Marshal.IsComObject(sh)) Marshal.FinalReleaseComObject(sh);
            }
            return File.Exists(LnkPath);
        }

        public static bool Remove()
        {
            try { if (File.Exists(LnkPath)) File.Delete(LnkPath); } catch (Exception ex) { Program.Log(ex); }
            return !File.Exists(LnkPath);
        }
    }

    class App : ApplicationContext
    {
        readonly Overlay overlay;
        readonly NotifyIcon tray = new NotifyIcon();
        readonly Control invoker = new Control();
        readonly Icon icon;
        ControlForm panel;
        ToolStripMenuItem miSnow, miShow;
        bool trayTipShown;
        public bool Exiting;
        public Overlay Overlay { get { return overlay; } }
        Sim S { get { return overlay.Sim; } }

        public void Save() { Settings.Save(S, overlay); }

        public App(bool welcome, bool showPanel, EventWaitHandle showEvent, EventWaitHandle quitEvent)
        {
            invoker.CreateControl();
            var hnd = invoker.Handle;
            overlay = new Overlay();
            Settings.Load(S, overlay);
            if (welcome) overlay.StartPaused = false;
            overlay.Start();

            icon = MakeIcon();
            var menu = new ContextMenuStrip();
            var open = new ToolStripMenuItem("打开控制窗口", null, (s, e) => ShowPanel());
            open.Font = new Font(open.Font, FontStyle.Bold);
            menu.Items.Add(open);
            menu.Items.Add(new ToolStripSeparator());
            miSnow = new ToolStripMenuItem("下雪"); miSnow.Click += (s, e) => SetSnowing(!S.Snowing);
            miShow = new ToolStripMenuItem("显示装扮"); miShow.Click += (s, e) => SetShown(overlay.Paused);
            menu.Items.Add(miSnow); menu.Items.Add(miShow);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("退出", null, (s, e) => AskExit());
            menu.Opening += (s, e) => { miSnow.Checked = S.Snowing; miShow.Checked = !overlay.Paused; };

            tray.Icon = icon;
            tray.Text = "圣诞桌面（双击打开控制窗口）";
            tray.ContextMenuStrip = menu;
            tray.DoubleClick += (s, e) => ShowPanel();
            tray.Visible = true;

            // 再双击一次快捷方式/程序：让已经在运行的这个打开控制窗口
            if (showEvent != null)
                ThreadPool.RegisterWaitForSingleObject(showEvent, (st, to) =>
                {
                    try { invoker.BeginInvoke(new MethodInvoker(ShowPanel)); } catch { }
                }, null, -1, false);

            // 安装/卸载时会叫正在运行的这个好好退出（托盘图标不会留个空壳）
            if (quitEvent != null)
                ThreadPool.RegisterWaitForSingleObject(quitEvent, (st, to) =>
                {
                    try { invoker.BeginInvoke(new MethodInvoker(ExitThread)); } catch { }
                }, null, -1, true);

            if (showPanel) ShowPanel();
            if (welcome) Balloon("装好啦！开始下雪 ❄  这个窗口可以调各种设置，关掉它会藏到右下角托盘里。");
        }

        public void ShowPanel()
        {
            if (Exiting) return;
            // 控制窗口按“系统 DPI”创建：拖到缩放比例不同的另一块屏幕上时由系统自动缩放，不会忽大忽小
            IntPtr oldCtx = IntPtr.Zero;
            try { oldCtx = Native.SetThreadDpiAwarenessContext(new IntPtr(-2)); } catch { }
            try
            {
                if (panel == null || panel.IsDisposed)
                {
                    Icon fi = null;
                    try { fi = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
                    panel = new ControlForm(this, fi ?? icon);
                }
                panel.SyncState();
                panel.Show();
                if (panel.WindowState == FormWindowState.Minimized) panel.WindowState = FormWindowState.Normal;
                panel.Activate(); panel.BringToFront();
            }
            catch (Exception ex) { Program.Log(ex); Balloon("控制窗口打不开，错误已记到 error.log。右键托盘图标还能用。"); }
            finally { if (oldCtx != IntPtr.Zero) try { Native.SetThreadDpiAwarenessContext(oldCtx); } catch { } }
        }

        public void PanelHidden()
        {
            if (trayTipShown) return;
            trayTipShown = true;
            Balloon("还在下雪哦～ 雪花图标在右下角托盘里，双击它就能再打开控制窗口。");
        }

        public void SetSnowing(bool on)
        {
            S.Snowing = on; Save();
            if (panel != null && !panel.IsDisposed) panel.SyncState();
        }

        public void SetShown(bool on)
        {
            overlay.SetPaused(!on); Save();
            if (panel != null && !panel.IsDisposed) panel.SyncState();
        }

        public void AskExit()
        {
            var r = MessageBox.Show(
                "要退出圣诞桌面吗？\n\n“是”：退出，并把壁纸换回原来的\n“否”：只退出，壁纸先留着\n\n（想暂时不看雪，可以在控制窗口里点“装扮：显示中”把它关掉，不用退出）",
                "退出圣诞桌面", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            if (r == DialogResult.Cancel) return;
            if (r == DialogResult.Yes)
            {
                string why = ""; bool ok = false;
                try { ok = Wallpaper.Restore(true, out why); } catch (Exception ex) { Program.Log(ex); why = "出错了，详细信息记在 error.log"; }
                if (!ok) MessageBox.Show("壁纸没有换回：" + why, "圣诞桌面", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            ExitThread();
        }

        public static bool SafeRun(Func<bool> f) { try { return f(); } catch (Exception ex) { Program.Log(ex); return false; } }
        public void Balloon(string text) { tray.ShowBalloonTip(3000, "圣诞桌面", text, ToolTipIcon.None); }

        public static void ShowHelp()
        {
            MessageBox.Show(
                "❄ 雪会积在任务栏和每个窗口顶上；拖动或关掉窗口，上面的雪会被抖下来。\n\n" +
                "⛄ 堆雪人：\n" +
                "   • 鼠标贴着积雪（任务栏上面、窗口顶上）左右划，不用按键，就会滚出一个雪球，越滚越大\n" +
                "   • 推着雪球碰到别的雪球会一起推走；在窗口顶上滚出边，雪球会掉下去\n" +
                "   • 点一下雪球就拿起来，可以扔、可以甩；在积雪上按住也能直接捏一个\n" +
                "   • 把一个雪球放到另一个静止的雪球上 = 雪人！\n" +
                "   • 点一下雪人它会跳起来挥手；用力甩出去会摔碎\n\n" +
                "🐧 圣诞小伙伴（企鹅、北极熊、姜饼人、小鹿）会自己走路、打雪仗、堆雪人。\n" +
                "   • 用鼠标拎起来：它会吓得冒汗、乱蹬腿；拎到高处松手，会撑开降落伞慢慢飘下来\n" +
                "   • 用雪球砸它们：“啪”一下糊一身雪、被砸得转圈，然后生气地朝你的鼠标扔回来！\n" +
                "   • 点一下小伙伴：转圈跳 / 压扁弹起来 / 往天上扔雪球，三种轮流；连点三下放烟花，大家一起跳\n" +
                "   • 它们会去搬礼物：挂到圣诞树上、送给雪人、或者自己拆开\n\n" +
                "🎅 圣诞老人会不定时飞过撒一串礼物，点礼物会打开，冒出小熊、拐杖糖、金星或铃铛。\n" +
                "🎄 点圣诞树会摇一摇、掉雪、冒爱心；连点三下放极光圈。挂满 9 个礼物会“砰”地炸开。\n" +
                "💡 屏幕顶上和窗口顶上挂着彩灯：鼠标划过灯泡会变亮、左右摇晃、掉金粉。\n" +
                "🌠 偶尔会有流星划过。\n" +
                "🚜 铲雪车会定时清理任务栏上的积雪。\n" +
                "🎬 全屏看视频、打游戏时，那块屏幕上的雪会自动藏起来。\n\n" +
                "控制窗口：开关下雪、隐藏装扮、选在哪块屏幕显示、只下在桌面上（被窗口挡住）等。\n" +
                "关掉控制窗口不会退出，双击右下角托盘的雪花图标可以再打开。",
                "圣诞桌面 玩法说明", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        protected override void ExitThreadCore()
        {
            Exiting = true;
            Save();
            if (panel != null && !panel.IsDisposed) panel.Dispose();
            tray.Visible = false; tray.Dispose();
            overlay.Shutdown();
            base.ExitThreadCore();
        }

        static Icon MakeIcon()
        {
            var bmp = new Bitmap(32, 32);
            using (var gr = Graphics.FromImage(bmp))
            {
                gr.SmoothingMode = SmoothingMode.AntiAlias;
                using (var p = new Pen(Color.FromArgb(120, 200, 255), 3f))
                {
                    p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
                    for (int i = 0; i < 3; i++)
                    {
                        double a = Math.PI / 3 * i + Math.PI / 2;
                        float dx = (float)Math.Cos(a) * 13, dy = (float)Math.Sin(a) * 13;
                        gr.DrawLine(p, 16 - dx, 16 - dy, 16 + dx, 16 + dy);
                    }
                }
                using (var b = new SolidBrush(Color.FromArgb(230, 40, 50))) gr.FillEllipse(b, 12, 12, 8, 8);
            }
            return Icon.FromHandle(bmp.GetHicon());
        }
    }

    static class Program
    {
        public static void Log(Exception ex)
        {
            try
            {
                Directory.CreateDirectory(Settings.Dir);
                File.AppendAllText(Path.Combine(Settings.Dir, "error.log"), DateTime.Now + Environment.NewLine + ex + Environment.NewLine + Environment.NewLine);
            }
            catch { }
        }

        // 安装结果写给“一键安装.bat”看（先写临时文件再改名，脚本不会读到写了一半的）
        static void WriteInstallResult(List<string> lines)
        {
            try
            {
                string f = Path.Combine(Wallpaper.AppDir, "install_result.txt"), tmp = f + ".tmp";
                File.WriteAllLines(tmp, lines.ToArray());
                if (File.Exists(f)) File.Delete(f);
                File.Move(tmp, f);
            }
            catch (Exception ex) { Log(ex); }
        }

        // 叫正在运行的那个退出，最多等 4 秒
        static void QuitRunning()
        {
            try { using (var ev = EventWaitHandle.OpenExisting("XmasDesk_Quit")) ev.Set(); }
            catch { return; }
            int me = Process.GetCurrentProcess().Id;
            for (int i = 0; i < 40; i++)
            {
                bool other = false;
                foreach (var pr in Process.GetProcessesByName("XmasDesk")) { if (pr.Id != me) other = true; pr.Dispose(); }
                if (!other) return;
                Thread.Sleep(100);
            }
        }

        [STAThread]
        static int Main(string[] args)
        {
            try { if (!Native.SetProcessDpiAwarenessContext(new IntPtr(-4))) Native.SetProcessDPIAware(); }
            catch { try { Native.SetProcessDPIAware(); } catch { } }

            string a0 = args.Length > 0 ? args[0].ToLowerInvariant() : "";
            if (a0 == "--restore-wallpaper") { try { Wallpaper.Restore(false); } catch (Exception ex) { Log(ex); } return 0; }
            if (a0 == "--quit") { QuitRunning(); return 0; }
            if (a0 == "--uninstall")
            {
                // 返回码按位：1 壁纸没换回  2 开机自启没取消  4 桌面图标没删掉（卸载脚本据此如实提示）
                int rc = 0;
                try { string why; if (!Wallpaper.Restore(true, out why)) { rc |= 1; Log(new Exception("卸载时换回壁纸失败：" + why)); } }
                catch (Exception ex) { Log(ex); rc |= 1; }
                if (!Startup.Set(false)) rc |= 2;
                if (!Shortcut.Remove()) rc |= 4;
                return rc;
            }

            bool created;
            using (var mutex = new Mutex(true, "XmasDesk_SingleInstance", out created))
            {
                if (!created)
                {
                    // 已经在运行了：叫它把控制窗口打开
                    if (a0 != "--tray") try { using (var ev = EventWaitHandle.OpenExisting("XmasDesk_ShowPanel")) ev.Set(); } catch { }
                    return 0;
                }
                EventWaitHandle showEvent = null, quitEvent = null;
                try { showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, "XmasDesk_ShowPanel"); } catch (Exception ex) { Log(ex); }
                try { quitEvent = new EventWaitHandle(false, EventResetMode.AutoReset, "XmasDesk_Quit"); } catch (Exception ex) { Log(ex); }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += (s, e) => Log(e.Exception);
                AppDomain.CurrentDomain.UnhandledException += (s, e) => { var ex = e.ExceptionObject as Exception; if (ex != null) Log(ex); };

                bool install = a0 == "--install";
                var result = new List<string>();
                if (install)
                {
                    bool wp = false;
                    try { wp = Wallpaper.ApplyChristmas(); } catch (Exception ex) { Log(ex); }
                    result.Add("wallpaper=" + (wp ? "ok" : "fail"));
                    result.Add("startup=" + (Startup.Set(true) ? "ok" : "fail"));
                    result.Add("shortcut=" + (Shortcut.Create() ? "ok" : "fail"));
                }
                App app;
                try { app = new App(install, a0 != "--tray", showEvent, quitEvent); }
                catch (Exception ex)
                {
                    Log(ex);
                    if (install) { result.Add("app=fail"); WriteInstallResult(result); }
                    return 1;
                }
                if (install) { result.Add("app=ok"); WriteInstallResult(result); }
                Application.Run(app);
            }
            return 0;
        }
    }
}
