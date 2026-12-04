// 测试用：假的 GDI+，把画的东西写成 SVG（只在 Mac 上测试用，不会打包）
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Drawing.Drawing2D;

namespace System.Drawing.Imaging
{
    public enum PixelFormat { Format32bppPArgb }
}

namespace System.Drawing.Drawing2D
{
    public enum SmoothingMode { None, AntiAlias }
    public enum CompositingMode { SourceOver, SourceCopy }
    public enum LineCap { Flat, Round }
    public class GraphicsState { internal float[] M; }
    public class LinearGradientBrush : Brush
    {
        RectangleF r; Color c1, c2; float ang;
        public LinearGradientBrush(RectangleF r, Color c1, Color c2, float angle) { this.r = r; this.c1 = c1; this.c2 = c2; ang = angle; }
        internal override string Fill(Graphics g)
        {
            string id = g.NewId();
            double a = ang * Math.PI / 180; float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
            float dx = (float)Math.Cos(a) * r.Width / 2, dy = (float)Math.Sin(a) * r.Height / 2;
            g.Defs.AppendFormat(CultureInfo.InvariantCulture,
                "<linearGradient id=\"{0}\" gradientUnits=\"userSpaceOnUse\" x1=\"{1}\" y1=\"{2}\" x2=\"{3}\" y2=\"{4}\"><stop offset=\"0\" stop-color=\"{5}\" stop-opacity=\"{6}\"/><stop offset=\"1\" stop-color=\"{7}\" stop-opacity=\"{8}\"/></linearGradient>\n",
                id, cx - dx, cy - dy, cx + dx, cy + dy, Graphics.Hex(c1), c1.A / 255.0, Graphics.Hex(c2), c2.A / 255.0);
            return "fill=\"url(#" + id + ")\"";
        }
        internal override bool Invisible { get { return c1.A == 0 && c2.A == 0; } }
    }
}

namespace System.Drawing
{
    public abstract class Brush : IDisposable
    {
        public void Dispose() { }
        internal abstract string Fill(Graphics g);
        internal abstract bool Invisible { get; }
    }
    public class SolidBrush : Brush
    {
        public Color Color;
        public SolidBrush(Color c) { Color = c; }
        internal override string Fill(Graphics g) { return string.Format(CultureInfo.InvariantCulture, "fill=\"{0}\" fill-opacity=\"{1:0.###}\"", Graphics.Hex(Color), Color.A / 255.0); }
        internal override bool Invisible { get { return Color.A == 0; } }
    }
    public class Pen : IDisposable
    {
        public Color Color; public float Width; public LineCap StartCap, EndCap;
        public Pen(Color c, float w) { Color = c; Width = w; }
        public void Dispose() { }
        internal string Stroke() { return string.Format(CultureInfo.InvariantCulture, "fill=\"none\" stroke=\"{0}\" stroke-opacity=\"{1:0.###}\" stroke-width=\"{2:0.###}\" stroke-linecap=\"round\" stroke-linejoin=\"round\"", Graphics.Hex(Color), Color.A / 255.0, Width); }
    }

    public abstract class Image : IDisposable { public void Dispose() { } }
    public class Bitmap : Image { public Bitmap(int w, int h, System.Drawing.Imaging.PixelFormat f) { } public void SetPixel(int x, int y, Color c) { } }

    public class Graphics : IDisposable
    {
        public static Graphics FromImage(Image i) { return new Graphics(); }
        public void Dispose() { }
        public void DrawImage(Image i, float x, float y, float w, float h) { throw new InvalidOperationException("测试里不用贴图"); }
        public readonly StringBuilder Body = new StringBuilder(), Defs = new StringBuilder();
        float[] m = { 1, 0, 0, 1, 0, 0 };
        int ids;
        public int Calls;
        public SmoothingMode SmoothingMode { get; set; }
        public CompositingMode CompositingMode { get; set; }
        internal string NewId() { return "gr" + (ids++); }
        internal static string Hex(Color c) { return string.Format("#{0:x2}{1:x2}{2:x2}", c.R, c.G, c.B); }
        string T() { return string.Format(CultureInfo.InvariantCulture, " transform=\"matrix({0:0.####} {1:0.####} {2:0.####} {3:0.####} {4:0.##} {5:0.##})\"", m[0], m[1], m[2], m[3], m[4], m[5]); }
        static string F(float v) { return v.ToString("0.##", CultureInfo.InvariantCulture); }

        public GraphicsState Save() { var s = new GraphicsState(); s.M = (float[])m.Clone(); return s; }
        public void Restore(GraphicsState s) { m = (float[])s.M.Clone(); }
        public void TranslateTransform(float dx, float dy) { m[4] += m[0] * dx + m[2] * dy; m[5] += m[1] * dx + m[3] * dy; }
        public void ScaleTransform(float sx, float sy) { m[0] *= sx; m[1] *= sx; m[2] *= sy; m[3] *= sy; }
        public void RotateTransform(float deg)
        {
            double r = deg * Math.PI / 180; float c = (float)Math.Cos(r), s = (float)Math.Sin(r);
            float a = m[0], b = m[1], cc = m[2], d = m[3];
            m[0] = a * c + cc * s; m[1] = b * c + d * s; m[2] = -a * s + cc * c; m[3] = -b * s + d * c;
        }
        bool Skip(Brush b) { return CompositingMode == CompositingMode.SourceCopy || b.Invisible; }
        void Check(params float[] v) { foreach (var x in v) if (float.IsNaN(x) || float.IsInfinity(x)) throw new Exception("NaN/Infinity 坐标"); }

        public void FillEllipse(Brush b, float x, float y, float w, float h)
        { Check(x, y, w, h); Calls++; if (Skip(b)) return; Body.AppendFormat("<ellipse cx=\"{0}\" cy=\"{1}\" rx=\"{2}\" ry=\"{3}\" {4}{5}/>\n", F(x + w / 2), F(y + h / 2), F(Math.Abs(w / 2)), F(Math.Abs(h / 2)), b.Fill(this), T()); }
        public void DrawEllipse(Pen p, float x, float y, float w, float h)
        { Check(x, y, w, h); Calls++; Body.AppendFormat("<ellipse cx=\"{0}\" cy=\"{1}\" rx=\"{2}\" ry=\"{3}\" {4}{5}/>\n", F(x + w / 2), F(y + h / 2), F(Math.Abs(w / 2)), F(Math.Abs(h / 2)), p.Stroke(), T()); }
        public void FillRectangle(Brush b, float x, float y, float w, float h)
        { Check(x, y, w, h); Calls++; if (Skip(b)) return; Body.AppendFormat("<rect x=\"{0}\" y=\"{1}\" width=\"{2}\" height=\"{3}\" {4}{5}/>\n", F(x), F(y), F(w), F(h), b.Fill(this), T()); }
        string Pts(PointF[] pts) { var sb = new StringBuilder(); foreach (var p in pts) { Check(p.X, p.Y); sb.Append(F(p.X)).Append(',').Append(F(p.Y)).Append(' '); } return sb.ToString(); }
        public void FillPolygon(Brush b, PointF[] pts) { Calls++; if (Skip(b)) return; Body.AppendFormat("<polygon points=\"{0}\" {1}{2}/>\n", Pts(pts), b.Fill(this), T()); }
        public void DrawLines(Pen p, PointF[] pts) { Calls++; Body.AppendFormat("<polyline points=\"{0}\" {1}{2}/>\n", Pts(pts), p.Stroke(), T()); }
        public void DrawLine(Pen p, float x1, float y1, float x2, float y2) { Check(x1, y1, x2, y2); Calls++; Body.AppendFormat("<line x1=\"{0}\" y1=\"{1}\" x2=\"{2}\" y2=\"{3}\" {4}{5}/>\n", F(x1), F(y1), F(x2), F(y2), p.Stroke(), T()); }
        public void DrawArc(Pen p, float x, float y, float w, float h, float start, float sweep)
        {
            Check(x, y, w, h); Calls++;
            float cx = x + w / 2, cy = y + h / 2, rx = w / 2, ry = h / 2;
            double a0 = start * Math.PI / 180, a1 = (start + sweep) * Math.PI / 180;
            Body.AppendFormat(CultureInfo.InvariantCulture, "<path d=\"M {0:0.##} {1:0.##} A {2:0.##} {3:0.##} 0 {4} {5} {6:0.##} {7:0.##}\" {8}{9}/>\n",
                cx + rx * Math.Cos(a0), cy + ry * Math.Sin(a0), rx, ry, Math.Abs(sweep) > 180 ? 1 : 0, sweep > 0 ? 1 : 0, cx + rx * Math.Cos(a1), cy + ry * Math.Sin(a1), p.Stroke(), T());
        }
        public string Svg(int w, int h, string bg)
        {
            return "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"" + w + "\" height=\"" + h + "\" viewBox=\"0 0 " + w + " " + h + "\">\n<defs>\n" + Defs + "</defs>\n" + bg + "\n" + Body + "</svg>\n";
        }
    }
}
