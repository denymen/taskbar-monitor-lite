using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace TaskbarMonitorLite;

/// <summary>Draws one row of rounded "cards", one per metric, into a premultiplied-alpha bitmap.</summary>
static class Renderer
{
    public static int Width(Settings s, int cards, float scale) =>
        cards * (int)(s.GraphWidth * scale) + Math.Max(0, cards - 1) * (int)(s.Spacing * scale);

    public static void Draw(Bitmap target, Sampler sampler, Settings s, float scale, int hovered)
    {
        using var g = Graphics.FromImage(target);
        g.Clear(Color.Transparent);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        bool light = s.IsLight();
        var ink = light ? Color.FromArgb(20, 20, 20) : Color.FromArgb(245, 245, 245);
        var card = light ? Color.White : Color.FromArgb(52, 52, 56);
        using var font = new Font("Segoe UI", s.FontSize * scale, FontStyle.Regular, GraphicsUnit.Pixel);
        using var bold = new Font("Segoe UI Semibold", s.FontSize * scale, FontStyle.Regular, GraphicsUnit.Pixel);
        using var strong = new SolidBrush(ink);
        using var soft = new SolidBrush(Color.FromArgb(170, ink));
        using var near = new StringFormat(StringFormatFlags.NoWrap) { Trimming = StringTrimming.EllipsisCharacter };
        using var far = new StringFormat(near) { Alignment = StringAlignment.Far };

        int width = (int)(s.GraphWidth * scale), height = target.Height - (int)(6 * scale);
        int x = 0, top = (int)(3 * scale);
        for (int i = 0; i < sampler.Metrics.Count; i++, x += width + (int)(s.Spacing * scale))
        {
            var m = sampler.Metrics[i];
            var o = m.Options;
            var bounds = new RectangleF(x + 0.5f, top + 0.5f, width - 1, height - 1);
            var main = Parse(o.Color);
            var other = Parse(o.Color2);
            bool hot = i == hovered;

            using var shape = Rounded(bounds, s.CornerRadius * scale);
            // Alpha never drops to 0, so the whole card stays hoverable and clickable.
            int alpha = Math.Clamp(s.CardOpacity * 255 / 100 + (hot ? 40 : 0), 1, 255);
            using (var back = new SolidBrush(Color.FromArgb(alpha, card)))
                g.FillPath(back, shape);

            var state = g.Save();
            g.SetClip(shape, CombineMode.Intersect);
            DrawGraph(g, m, o, bounds, main, other, scale);
            g.Restore(state);

            bool title = o.Title == Visibility3.Always || (o.Title == Visibility3.Hover && hot);
            bool value = o.Value == Visibility3.Always || (o.Value == Visibility3.Hover && hot);
            float pad = 4 * scale, line = s.FontSize * scale * 1.35f;
            var head = new RectangleF(x + pad, top + 1, width - 2 * pad, line);
            if (title) g.DrawString(o.Id, font, soft, head, near);
            if (value)
            {
                // The value shares the first row when it fits next to the title, otherwise it goes below.
                if (title && g.MeasureString(o.Id, font).Width + g.MeasureString(m.Text, bold).Width > head.Width)
                    head.Y = top + height - line - 1;
                g.DrawString(m.Text, bold, strong, head, far);
            }
            if (hot && m.Detail.Length > 0)
                g.DrawString(m.Detail, font, strong, new RectangleF(x + pad, top + height - line - 1, width - 2 * pad, line), near);
        }
    }

    static void DrawGraph(Graphics g, Sampler.Metric m, CounterSettings o, RectangleF r, Color main, Color other, float scale)
    {
        float room = r.Height * 0.72f; // keep the text row mostly clear
        if (o.Id == "CPU" && o.PerCore && m.Cores.Count > 0)
        {
            float w = (r.Width - 4 * scale) / m.Cores.Count, x = r.Left + 2 * scale;
            using var core = new SolidBrush(Color.FromArgb(210, main));
            foreach (var v in m.Cores.Values)
            {
                float h = Math.Max(1, v / 100 * room);
                g.FillRectangle(core, x, r.Bottom - h, Math.Max(1, w - 1), h);
                x += w;
            }
            return;
        }

        float max = m.FixedMax;
        if (max == 0 && (o.SharedScale || !o.Mirrored))
            foreach (var series in m.Series) max = Math.Max(max, series.Max());

        for (int i = 0; i < m.Series.Length; i++)
        {
            var h = m.Series[i];
            var color = i == 0 ? main : other;
            float scaleMax = Math.Max(1, max > 0 ? max : h.Max());
            bool down = i == 1 && o.Mirrored;
            float lane = m.Series.Length == 2 && o.Mirrored ? r.Height / 2 : room;
            float baseline = m.Series.Length == 2 && o.Mirrored ? r.Top + r.Height / 2 : r.Bottom;

            if (o.Style == GraphStyle.Gauge)
            {
                float thickness = 4 * scale;
                float y = r.Bottom - (m.Series.Length - i) * (thickness + 2 * scale);
                using var track = new SolidBrush(Color.FromArgb(50, color));
                using var fill = new SolidBrush(color);
                g.FillRectangle(track, r.Left + 4 * scale, y, r.Width - 8 * scale, thickness);
                g.FillRectangle(fill, r.Left + 4 * scale, y, (r.Width - 8 * scale) * Math.Min(1, h.Last / scaleMax), thickness);
                continue;
            }
            if (h.Count < 2) continue;

            // The history always spans the full card, newest sample at the right edge.
            float step = r.Width / (h.Count + (o.Style == GraphStyle.Bars ? 0 : -1));
            float full = (float)r.Width;
            var points = new PointF[h.Count];
            for (int p = 0; p < h.Count; p++)
            {
                float v = Math.Min(1, h[p] / scaleMax) * (lane - 1);
                points[p] = new PointF(r.Right - full + p * step, down ? baseline + v : baseline - v);
            }

            if (o.Style == GraphStyle.Bars)
            {
                using var bar = new SolidBrush(Color.FromArgb(200, color));
                foreach (var p in points)
                    g.FillRectangle(bar, p.X, Math.Min(p.Y, baseline), Math.Max(1, step - 1), Math.Abs(p.Y - baseline));
                continue;
            }
            if (o.Style == GraphStyle.Area)
            {
                using var path = new GraphicsPath();
                path.AddLines(points);
                path.AddLine(points[^1].X, baseline, points[0].X, baseline);
                using var fill = new LinearGradientBrush(new RectangleF(r.Left, r.Top - 1, r.Width, r.Height + 2),
                    Color.FromArgb(down ? 30 : 150, color), Color.FromArgb(down ? 150 : 30, color), LinearGradientMode.Vertical);
                g.FillPath(fill, path);
            }
            using var pen = new Pen(color, 1.3f * scale) { LineJoin = LineJoin.Round };
            g.DrawLines(pen, points);
        }
    }

    public static Color Parse(string hex)
    {
        try { return ColorTranslator.FromHtml(hex); }
        catch (Exception) { return Color.DeepSkyBlue; } // hand-edited settings file
    }

    static GraphicsPath Rounded(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d < 1)
        {
            path.AddRectangle(r);
            return path;
        }
        path.AddArc(r.Left, r.Top, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
