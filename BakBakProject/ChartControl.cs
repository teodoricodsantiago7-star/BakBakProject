using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace BakBakProject
{
    internal enum ChartKind { Line, Bars, HBars, Donut }

    internal sealed class ChartPoint
    {
        public string Label;
        public double Value;
        public Color? Color;
    }

    internal sealed class ChartSpec
    {
        public string Title = "";
        public ChartKind Kind = ChartKind.HBars;
        public List<ChartPoint> Points = new List<ChartPoint>();
        public Func<double, string> Fmt = v => v.ToString("N0");
        public string Empty = "No data for this report.";
    }

    internal sealed class DataChart : Control
    {
        private static readonly Color Amber = Color.FromArgb(255, 193, 7);
        private static readonly Color Ink = Color.FromArgb(40, 40, 40);
        private static readonly Color Grid = Color.FromArgb(225, 225, 225);
        private static readonly Color[] Palette =
        {
            Color.FromArgb(255, 193, 7), Color.FromArgb(0, 137, 123), Color.FromArgb(229, 115, 115),
            Color.FromArgb(79, 109, 160), Color.FromArgb(156, 120, 190), Color.FromArgb(120, 144, 156)
        };

        private ChartSpec _spec = new ChartSpec();

        public DataChart()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = Color.White;
            Font = new Font("Segoe UI", 9F);
        }

        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public ChartSpec Spec
        {
            get { return _spec; }
            set { _spec = value ?? new ChartSpec(); Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.White);
            using (var border = new Pen(Grid)) g.DrawRectangle(border, 0, 0, Width - 1, Height - 1);

            using (var titleFont = new Font("Segoe UI", 10.5F, FontStyle.Bold))
                g.DrawString(_spec.Title, titleFont, new SolidBrush(Ink), 12, 8);

            Rectangle area = new Rectangle(12, 36, Width - 24, Height - 46);
            if (area.Width < 60 || area.Height < 40) return;

            if (_spec.Points.Count == 0)
            {
                using (var b = new SolidBrush(Color.DimGray)) g.DrawString(_spec.Empty, Font, b, area.X, area.Y + 6);
                return;
            }

            switch (_spec.Kind)
            {
                case ChartKind.Donut: DrawDonut(g, area); break;
                case ChartKind.HBars: DrawHBars(g, area); break;
                case ChartKind.Line: DrawVertical(g, area, true); break;
                default: DrawVertical(g, area, false); break;
            }
        }

        private static string Shorten(string s, int max)
        {
            s = s ?? "";
            return s.Length <= max ? s : s.Substring(0, max - 1) + "...";
        }

        private void DrawHBars(Graphics g, Rectangle a)
        {
            var pts = _spec.Points;
            double max = Math.Max(1e-9, pts.Max(p => p.Value));
            int rowH = Math.Min(30, Math.Max(16, a.Height / pts.Count));
            int labelW = Math.Min(190, a.Width / 3);
            int valueW = 90;
            int barMax = Math.Max(10, a.Width - labelW - valueW);

            using (var bold = new Font(Font, FontStyle.Bold))
            using (var ink = new SolidBrush(Ink))
            using (var fmt = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap, LineAlignment = StringAlignment.Center })
            {
                for (int i = 0; i < pts.Count; i++)
                {
                    int y = a.Y + i * rowH;
                    if (y + rowH > a.Bottom + 2) break;
                    g.DrawString(pts[i].Label, Font, ink, new RectangleF(a.X, y, labelW - 6, rowH), fmt);
                    int w = Math.Max(2, (int)(barMax * Math.Max(0, pts[i].Value) / max));
                    using (var br = new SolidBrush(pts[i].Color ?? Amber))
                        g.FillRectangle(br, a.X + labelW, y + 3, w, rowH - 6);
                    g.DrawString(_spec.Fmt(pts[i].Value), bold, ink,
                        new RectangleF(a.X + labelW + w + 6, y, valueW + 40, rowH), fmt);
                }
            }
        }

        private void DrawVertical(Graphics g, Rectangle a, bool line)
        {
            var pts = _spec.Points;
            double min = Math.Min(0, pts.Min(p => p.Value));
            double max = Math.Max(0, pts.Max(p => p.Value));
            if (max - min < 1e-9) max = min + 1;

            int left = 56, bottomPad = 34;
            Rectangle plot = new Rectangle(a.X + left, a.Y + 6, a.Width - left - 6, a.Height - bottomPad - 6);
            if (plot.Width < 30 || plot.Height < 20) return;

            Func<double, float> yOf = v => (float)(plot.Bottom - (v - min) / (max - min) * plot.Height);
            float zero = yOf(0);

            using (var gridPen = new Pen(Grid))
            using (var small = new Font("Segoe UI", 8F))
            using (var gray = new SolidBrush(Color.DimGray))
            using (var rightFmt = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center })
            {
                for (int t = 0; t <= 4; t++)
                {
                    double v = min + (max - min) * t / 4;
                    float y = yOf(v);
                    g.DrawLine(gridPen, plot.Left, y, plot.Right, y);
                    g.DrawString(Compact(v), small, gray, new RectangleF(a.X, y - 9, left - 6, 18), rightFmt);
                }

                int n = pts.Count;
                float slot = (float)plot.Width / n;

                if (line)
                {
                    var xy = new PointF[n];
                    for (int i = 0; i < n; i++)
                        xy[i] = new PointF(plot.Left + slot * (i + 0.5f), yOf(pts[i].Value));
                    if (n > 1)
                    {
                        var area = new List<PointF>(xy);
                        area.Add(new PointF(xy[n - 1].X, zero));
                        area.Add(new PointF(xy[0].X, zero));
                        using (var fill = new SolidBrush(Color.FromArgb(70, Amber))) g.FillPolygon(fill, area.ToArray());
                        using (var pen = new Pen(Color.FromArgb(230, 160, 0), 2.5f)) g.DrawLines(pen, xy);
                    }
                    if (n <= 40)
                        foreach (PointF p in xy)
                            using (var dot = new SolidBrush(Color.FromArgb(230, 160, 0)))
                                g.FillEllipse(dot, p.X - 3.5f, p.Y - 3.5f, 7, 7);
                }
                else
                {
                    float bw = Math.Max(3, slot * 0.64f);
                    for (int i = 0; i < n; i++)
                    {
                        float cx = plot.Left + slot * (i + 0.5f);
                        float y = yOf(pts[i].Value);
                        Color c = pts[i].Color ?? (pts[i].Value < 0 ? Color.FromArgb(229, 115, 115) : Amber);
                        using (var br = new SolidBrush(c))
                            g.FillRectangle(br, cx - bw / 2, Math.Min(y, zero), bw, Math.Max(1, Math.Abs(zero - y)));
                    }
                }

                using (var axis = new Pen(Color.Gray)) g.DrawLine(axis, plot.Left, zero, plot.Right, zero);

                int step = Math.Max(1, (int)Math.Ceiling(n / 8.0));
                using (var centre = new StringFormat { Alignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                    for (int i = 0; i < n; i += step)
                    {
                        float cx = plot.Left + slot * (i + 0.5f);
                        g.DrawString(Shorten(pts[i].Label, 11), small, gray, new RectangleF(cx - 40, plot.Bottom + 6, 80, 18), centre);
                    }
            }
        }

        private static string Compact(double v)
        {
            double a = Math.Abs(v);
            if (a >= 1000000) return (v / 1000000).ToString("0.#") + "M";
            if (a >= 1000) return (v / 1000).ToString("0.#") + "k";
            return v.ToString("0.##");
        }

        private void DrawDonut(Graphics g, Rectangle a)
        {
            var pts = _spec.Points.Where(p => p.Value > 0).ToList();
            double total = pts.Sum(p => p.Value);
            if (total <= 0) return;

            int size = Math.Min(a.Height, a.Width / 2);
            var ring = new Rectangle(a.X + 4, a.Y + (a.Height - size) / 2, size, size);
            float angle = -90;
            for (int i = 0; i < pts.Count; i++)
            {
                float sweep = (float)(pts[i].Value / total * 360);
                using (var br = new SolidBrush(pts[i].Color ?? Palette[i % Palette.Length]))
                    g.FillPie(br, ring, angle, sweep);
                angle += sweep;
            }
            int hole = (int)(size * 0.56);
            using (var white = new SolidBrush(Color.White))
                g.FillEllipse(white, ring.X + (size - hole) / 2, ring.Y + (size - hole) / 2, hole, hole);

            using (var big = new Font("Segoe UI", 15F, FontStyle.Bold))
            using (var ink = new SolidBrush(Ink))
            using (var centre = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString(_spec.Fmt(total), big, ink, new RectangleF(ring.X, ring.Y, size, size), centre);

            int lx = ring.Right + 24, ly = a.Y + 6;
            using (var ink = new SolidBrush(Ink))
            using (var bold = new Font(Font, FontStyle.Bold))
                for (int i = 0; i < pts.Count && ly + 20 <= a.Bottom + 4; i++)
                {
                    using (var br = new SolidBrush(pts[i].Color ?? Palette[i % Palette.Length]))
                        g.FillRectangle(br, lx, ly + 3, 12, 12);
                    g.DrawString(Shorten(pts[i].Label, 22), Font, ink, lx + 18, ly);
                    g.DrawString(_spec.Fmt(pts[i].Value) + "  (" + (pts[i].Value / total * 100).ToString("0") + "%)", bold, ink, lx + 18, ly + 16);
                    ly += 40;
                }
        }
    }

    internal sealed class KpiStrip : Control
    {
        private List<KeyValuePair<string, string>> _items = new List<KeyValuePair<string, string>>();

        public KpiStrip()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            SetStyle(ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public List<KeyValuePair<string, string>> Items
        {
            get { return _items; }
            set { _items = value ?? new List<KeyValuePair<string, string>>(); Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int n = Math.Min(4, _items.Count);
            if (n == 0) return;

            int cols = 2, rows = (n + 1) / 2, gap = 8;
            int w = (Width - gap * (cols - 1)) / cols;
            int h = (Height - gap * (rows - 1)) / rows;

            using (var cap = new Font("Segoe UI", 8.5F))
            using (var val = new Font("Bahnschrift SemiCondensed", 15F, FontStyle.Bold))
            using (var gray = new SolidBrush(Color.DimGray))
            using (var ink = new SolidBrush(Color.FromArgb(40, 40, 40)))
            using (var pen = new Pen(Color.FromArgb(225, 225, 225)))
            using (var fmt = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            {
                for (int i = 0; i < n; i++)
                {
                    var r = new Rectangle((i % cols) * (w + gap), (i / cols) * (h + gap), w, h);
                    g.FillRectangle(Brushes.White, r);
                    g.DrawRectangle(pen, r);
                    g.FillRectangle(new SolidBrush(Color.FromArgb(255, 193, 7)), r.X, r.Y, 4, r.Height);
                    g.DrawString(_items[i].Key, cap, gray, new RectangleF(r.X + 14, r.Y + 8, r.Width - 20, 18), fmt);
                    g.DrawString(_items[i].Value, val, ink, new RectangleF(r.X + 14, r.Y + 28, r.Width - 20, r.Height - 32), fmt);
                }
            }
        }
    }
}
