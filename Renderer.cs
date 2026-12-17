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
        var card = Pick(s.CardColor, light ? Color.White : Color.FromArgb(52, 52, 56));
        var shade = light ? Color.FromArgb(150, 255, 255, 255) : Color.FromArgb(150, 0, 0, 0);
        using var titleFont = MakeFont(s.TitleFont, s.TitleFontSize * scale, s.TitleBold);
        using var valueFont = MakeFont(s.ValueFont, s.FontSize * scale, s.ValueBold);
        using var titleBrush = new SolidBrush(Pick(s.TitleColor, Color.FromArgb(180, ink)));
        using var titleShadow = new SolidBrush(Pick(s.TitleShadowColor, shade));
        using var valueBrush = new SolidBrush(Pick(s.ValueColor, ink));
        using var valueShadow = new SolidBrush(Pick(s.ValueShadowColor, shade));
        using var titleOutline = new SolidBrush(Outline(titleBrush.Color));
        using var valueOutline = new SolidBrush(Outline(valueBrush.Color));
        int rim = Math.Max(1, (int)scale);
        // Narrow cards: let text spill into the gap rather than cutting it off.
        using var near = new StringFormat(StringFormatFlags.NoWrap | StringFormatFlags.NoClip);
        using var far = new StringFormat(near) { Alignment = StringAlignment.Far };
        using var middle = new StringFormat(near) { Alignment = StringAlignment.Center };

        int width = (int)(s.GraphWidth * scale), height = target.Height - (int)(6 * scale);
        int x = 0, top = (int)(3 * scale);
        for (int i = 0; i < sampler.Metrics.Count; i++, x += width + (int)(s.Spacing * scale))
        {
            var m = sampler.Metrics[i];
            var o = s.Counters.Find(c => c.Id == m.Options.Id) ?? m.Options; // looks may differ per monitor
            var bounds = new RectangleF(x + 0.5f, top + 0.5f, width - 1, height - 1);
            bool hot = i == hovered;

            using var shape = Rounded(bounds, s.CornerRadius * scale);
            // Alpha never drops to 0, so the whole card stays hoverable and clickable.
            int alpha = Math.Clamp(s.CardOpacity * 255 / 100 + (hot ? 40 : 0), 1, 255);
            using (var back = new SolidBrush(Color.FromArgb(alpha, card)))
                g.FillPath(back, shape);

            var state = g.Save();
            g.SetClip(shape, CombineMode.Intersect);
            float barWidth = s.CurrentBar ? 4 * scale : 0;
            var area = bounds with { Width = bounds.Width - barWidth };
            float level = DrawGraph(g, m, o, area, Parse(o.Color), Parse(o.Color2), scale);
            if (s.CurrentBar)
            {
                using var bar = new SolidBrush(Pick(s.BarColor, Parse(o.Color)));
                g.FillRectangle(bar, area.Right, bounds.Bottom - level * bounds.Height, barWidth, level * bounds.Height);
            }
            g.Restore(state);

            float pad = 3 * scale;
            float Line(Font f) => f.Size * 1.3f;
            RectangleF At(TextPosition p, float line) => new(x + pad,
                p == TextPosition.Top ? top + 1 : p == TextPosition.Bottom ? top + height - line : top + (height - line) / 2,
                width - 2 * pad, line);
            RectangleF Wide(RectangleF box) => RectangleF.Inflate(box, pad + s.Spacing * scale / 2, 0);

            void Text(string text, Font font, Visibility3 when, bool ghost, Brush brush, Brush shadow, RectangleF box, StringFormat format)
            {
                bool visible = when == Visibility3.Always || (when == Visibility3.Hover && hot);
                // Behind visible text while hovered; alone, as a faint hint, before a hover-only text appears.
                if ((hot && visible) || (when == Visibility3.Hover && ghost && !hot))
                {
                    var moved = box;
                    if (hot) moved.Offset(scale, scale);
                    g.DrawString(text, font, shadow, ReferenceEquals(format, middle) ? Wide(moved) : moved, format);
                }
                if (!visible) return;
                var place = ReferenceEquals(format, middle) ? Wide(box) : box;
                // The same text in the contrasting colour, one rim away in all eight directions.
                if (s.TextOutline)
                    for (int dx = -rim; dx <= rim; dx += rim)
                        for (int dy = -rim; dy <= rim; dy += rim)
                        {
                            if (dx == 0 && dy == 0) continue;
                            var around = place;
                            around.Offset(dx, dy);
                            g.DrawString(text, font, brush == titleBrush ? titleOutline : valueOutline, around, format);
                        }
                g.DrawString(text, font, brush, place, format);
                // A dark rim makes light letters look thinner; a second pass gives their edges back some weight.
                if (s.TextOutline && IsLightText(((SolidBrush)brush).Color)) g.DrawString(text, font, brush, place, format);
            }

            string[] values = o.TwoSeries && !o.Summary ? m.Values : [m.Text];
            // Two values take the top and the bottom row; the middle one is all that is left for the title.
            var head = At(values.Length == 2 ? TextPosition.Middle : o.TitlePosition, Line(titleFont));
            if (s.PixelShift) head.Offset(TitleShift(Environment.TickCount64));
            var position = o.ValuePosition;
            // On OLED a title may stay on only while it keeps moving.
            var title = s.TitlesNeedShift && !s.PixelShift && o.Title == Visibility3.Always ? Visibility3.Hover : o.Title;
            bool titleShown = title == Visibility3.Always || (title == Visibility3.Hover && hot);
            bool collides = titleShown && position == o.TitlePosition && values.Length == 1;
            // Same row as the title only if both fit; otherwise the value moves to the opposite edge.
            bool shared = collides && g.MeasureString(m.Label, titleFont).Width + g.MeasureString(m.Text, valueFont).Width <= head.Width;
            if (collides && !shared)
                position = position == TextPosition.Bottom ? TextPosition.Top : TextPosition.Bottom;
            Text(m.Label, titleFont, title, o.TitleShadow, titleBrush, titleShadow, head, shared ? near : middle);

            if (values.Length == 1)
                Text(values[0], valueFont, o.Value, o.ValueShadow, valueBrush, valueShadow, At(position, Line(valueFont)), shared ? far : middle);
            else
            {
                Text(values[0], valueFont, o.Value, o.ValueShadow, valueBrush, valueShadow, At(TextPosition.Top, Line(valueFont)), middle);
                Text(values[1], valueFont, o.Value, o.ValueShadow, valueBrush, valueShadow, At(TextPosition.Bottom, Line(valueFont)), middle);
            }
            if (hot && m.Detail.Length > 0 && values.Length == 1)
            {
                var free = new[] { TextPosition.Middle, TextPosition.Bottom, TextPosition.Top }
                    .First(p => p != position && p != o.TitlePosition);
                Text(m.Detail, titleFont, Visibility3.Always, false, valueBrush, valueShadow, At(free, Line(titleFont)), middle);
            }
        }
    }

    /// <summary>
    /// Titles never change, so on top of the window's own pixel shift they walk a 5×3 px rectangle inside
    /// the card, one pixel every five minutes.
    /// </summary>
    static PointF TitleShift(long milliseconds)
    {
        ReadOnlySpan<(int X, int Y)> orbit =
            [(-2, -1), (-1, -1), (0, -1), (1, -1), (2, -1), (2, 0), (2, 1), (1, 1), (0, 1), (-1, 1), (-2, 1), (-2, 0)];
        var (x, y) = orbit[(int)(milliseconds / 300_000 % orbit.Length)];
        return new PointF(x, y);
    }

    /// <summary>Draws the history and returns the current level (0..1) for the side bar.</summary>
    static float DrawGraph(Graphics g, Sampler.Metric m, CounterSettings o, RectangleF r, Color main, Color second, float scale)
    {
        bool stacked = o.Layout == GraphLayout.Stacked;
        bool cores = o.Id == "CPU" && m.Cores.Count > 0;
        float current = m.FixedMax > 0 ? m.Series[0].Last / m.FixedMax : 0;

        if (cores && o.PerCore)
        {
            float w = (r.Width - 4 * scale) / m.Cores.Count, left = r.Left + 2 * scale;
            using var core = new SolidBrush(Color.FromArgb(210, main));
            foreach (var history in o.Invert ? m.Cores.Values.Reverse() : m.Cores.Values)
            {
                float h = Math.Max(1, history.Last / 100 * (r.Height - 1));
                g.FillRectangle(core, left, r.Bottom - h, Math.Max(1, w - 1), h);
                left += w;
            }
            return Math.Clamp(current, 0, 1);
        }

        // Each layer is a list of samples; stacked layers accumulate on the ones below.
        var layers = new List<(float[] Values, Color Color)>();
        if (cores && stacked)
        {
            int n = m.Cores.Count, index = 0;
            foreach (var history in o.Invert ? m.Cores.Values.Reverse() : m.Cores.Values)
                layers.Add((Samples(history, n), Mix(main, second, n < 2 ? 0 : index++ / (float)(n - 1))));
        }
        else if (m.Series.Length == 2 && o.Layout == GraphLayout.Single)
        {
            var sum = Samples(m.Series[0], 1);
            for (int p = 0; p < sum.Length; p++) sum[p] += m.Series[1][p];
            layers.Add((sum, main));
        }
        else
        {
            for (int i = 0; i < m.Series.Length; i++)
                layers.Add((Samples(m.Series[i], 1), i == 0 ? main : second));
            if (o.Invert) layers.Reverse();
        }

        bool mirrored = layers.Count == 2 && o.Layout == GraphLayout.Mirrored;
        if (stacked)
            for (int l = 1; l < layers.Count; l++)
                for (int p = 0; p < layers[l].Values.Length; p++)
                    layers[l].Values[p] += layers[l - 1].Values[p];

        float max = cores && stacked ? 100 : m.FixedMax;
        if (max == 0 && (!mirrored || o.SharedScale))
            foreach (var layer in layers)
                foreach (var v in layer.Values) max = Math.Max(max, v);
        if (m.FixedMax == 0 && m.Series[0].Count > 0)
        {
            float total = 0, peak = 1;
            foreach (var series in m.Series)
            {
                total += series.Last;
                peak += series.Max();
            }
            current = total / peak;
        }

        // Draw the top of a stack first so the lower layers stay visible.
        for (int n = 0; n < layers.Count; n++)
        {
            int l = stacked ? layers.Count - 1 - n : n;
            var (values, color) = layers[l];
            if (values.Length == 0) continue;
            float scaleMax = Math.Max(1, max > 0 ? max : values.Max());
            bool down = mirrored && l == 1;
            float lane = mirrored ? r.Height / 2 : r.Height;
            float baseline = mirrored ? r.Top + r.Height / 2 : r.Bottom;

            if (o.Style == GraphStyle.Gauge)
            {
                if (stacked && cores && n > 0) continue; // the top of the stack is the total
                float thickness = 4 * scale;
                float y = r.Top + r.Height / 2 - thickness / 2 + (stacked ? 0 : (l - (layers.Count - 1) / 2f) * (thickness + 2 * scale));
                using var track = new SolidBrush(Color.FromArgb(stacked && n > 0 ? 0 : 50, color));
                using var gauge = new SolidBrush(color);
                g.FillRectangle(track, r.Left + 4 * scale, y, r.Width - 8 * scale, thickness);
                g.FillRectangle(gauge, r.Left + 4 * scale, y, (r.Width - 8 * scale) * Math.Min(1, values[^1] / scaleMax), thickness);
                continue;
            }
            if (values.Length < 2) continue;

            // The history always spans the full card, newest sample at the right edge.
            float step = r.Width / (values.Length + (o.Style == GraphStyle.Bars ? 0 : -1));
            var points = new PointF[values.Length];
            for (int p = 0; p < values.Length; p++)
            {
                float v = Math.Min(1, values[p] / scaleMax) * (lane - 1);
                points[p] = new PointF(r.Left + p * step, down ? baseline + v : baseline - v);
            }

            if (o.Style == GraphStyle.Bars)
            {
                using var bar = new SolidBrush(Color.FromArgb(stacked ? 255 : 200, color));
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
                    Color.FromArgb(stacked ? 255 : down ? 30 : 160, color), Color.FromArgb(stacked ? 255 : down ? 160 : 40, color),
                    LinearGradientMode.Vertical);
                g.FillPath(fill, path);
                if (stacked && cores) continue; // 20+ outlines would be noise
            }
            using var pen = new Pen(color, 1.3f * scale) { LineJoin = LineJoin.Round };
            g.DrawLines(pen, points);
        }
        return Math.Clamp(current, 0, 1);
    }

    static float[] Samples(History h, int divide)
    {
        var values = new float[h.Count];
        for (int i = 0; i < values.Length; i++) values[i] = h[i] / divide;
        return values;
    }

    static Color Mix(Color a, Color b, float t) => Color.FromArgb(
        (int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));

    /// <summary>Black around light text, white around dark. The inverse of a grey would be another grey.</summary>
    static Color Outline(Color text) => Color.FromArgb(90, IsLightText(text) ? Color.Black : Color.White);

    static bool IsLightText(Color c) => 0.299f * c.R + 0.587f * c.G + 0.114f * c.B > 128;

    static Color Pick(string hex, Color fallback) => hex.Length == 0 ? fallback : Parse(hex);

    static Font MakeFont(string family, float pixels, bool bold) =>
        new(family, pixels, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);

    /// <summary>#RRGGBB or #AARRGGBB.</summary>
    public static Color Parse(string hex)
    {
        try
        {
            if (hex.Length == 9 && hex[0] == '#') return Color.FromArgb(Convert.ToInt32(hex[1..], 16));
            return ColorTranslator.FromHtml(hex);
        }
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
