using System.Drawing.Drawing2D;

/// <summary>Draws a horizontal battery (body + nub) filled to the given level.</summary>
static class BatteryArt
{
    public static readonly Color Green = Color.FromArgb(0x3D, 0xD6, 0x5C);
    public static readonly Color Amber = Color.FromArgb(0xFF, 0xB3, 0x00);
    public static readonly Color Red = Color.FromArgb(0xFF, 0x45, 0x3A);
    public const int Low = 20, Mid = 40;

    public static Color LevelColor(int? p, bool charging, Color normal) =>
        p is not int v ? normal
        : charging ? Green
        : v <= Low ? Red
        : v <= Mid ? Amber
        : normal;

    /// <summary>Vertical battery: nub on top, fills from the bottom up.</summary>
    public static void Draw(Graphics g, RectangleF bounds, int? percent, bool charging, bool dim, Color outline)
    {
        // Draw a horizontal battery rotated 90° counter-clockwise (right -> up, left -> bottom).
        var state = g.Save();
        float cx = bounds.X + bounds.Width / 2, cy = bounds.Y + bounds.Height / 2;
        g.TranslateTransform(cx, cy);
        g.RotateTransform(-90);
        var local = new RectangleF(-bounds.Height / 2, -bounds.Width / 2, bounds.Height, bounds.Width);
        var inner = DrawHorizontal(g, local, percent, charging, dim, outline);
        var m = g.Transform;
        g.Restore(state);

        if (charging)
        {
            var pts = new[] { new PointF(inner.Left, inner.Top), new PointF(inner.Right, inner.Bottom) };
            m.TransformPoints(pts);
            var r = RectangleF.FromLTRB(Math.Min(pts[0].X, pts[1].X), Math.Min(pts[0].Y, pts[1].Y),
                                        Math.Max(pts[0].X, pts[1].X), Math.Max(pts[0].Y, pts[1].Y));
            DrawBolt(g, r);
        }
    }

    static RectangleF DrawHorizontal(Graphics g, RectangleF bounds, int? percent, bool charging, bool dim, Color outline)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var fill = LevelColor(percent, charging, outline);
        if (dim) { outline = Color.FromArgb(140, outline); fill = Color.FromArgb(140, fill); }

        // Body is ~2:1, nub sits on the right.
        float nubW = bounds.Width * 0.09f;
        float bodyW = bounds.Width - nubW - bounds.Width * 0.02f;
        float bodyH = Math.Min(bounds.Height, bodyW * 0.58f);
        float stroke = Math.Max(1.6f, bodyH * 0.12f);
        var body = new RectangleF(bounds.X + stroke / 2, bounds.Y + (bounds.Height - bodyH) / 2 + stroke / 2,
                                  bodyW - stroke, bodyH - stroke);
        float radius = bodyH * 0.2f;

        using (var pen = new Pen(outline, stroke))
        using (var path = Rounded(body, radius))
            g.DrawPath(pen, path);

        // Nub
        float nubH = bodyH * 0.42f;
        var nub = new RectangleF(body.Right + stroke / 2 + bounds.Width * 0.01f, bounds.Y + (bounds.Height - nubH) / 2, nubW, nubH);
        using (var b = new SolidBrush(outline))
        using (var path = Rounded(nub, nubW * 0.45f, leftSquare: true))
            g.FillPath(b, path);

        // Fill level
        float pad = stroke * 0.9f;
        var inner = RectangleF.Inflate(body, -pad, -pad);
        if (percent is int p && p > 0)
        {
            float w = Math.Max(inner.Height * 0.25f, inner.Width * Math.Clamp(p, 0, 100) / 100f);
            using var b = new SolidBrush(fill);
            using var path = Rounded(new RectangleF(inner.X, inner.Y, w, inner.Height), Math.Max(0.5f, radius - pad));
            g.FillPath(b, path);
        }

        return inner;
    }

    static void DrawBolt(Graphics g, RectangleF r)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float h = Math.Min(r.Height * 1.05f, r.Width * 1.25f), w = h * 0.62f;
        float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
        float x = cx - w / 2, y = cy - h / 2;
        var pts = new[]
        {
            new PointF(x + w * 0.62f, y),
            new PointF(x + w * 0.05f, y + h * 0.56f),
            new PointF(x + w * 0.45f, y + h * 0.56f),
            new PointF(x + w * 0.35f, y + h),
            new PointF(x + w * 0.95f, y + h * 0.42f),
            new PointF(x + w * 0.55f, y + h * 0.42f),
        };
        using var path = new GraphicsPath();
        path.AddPolygon(pts);
        using (var pen = new Pen(Color.FromArgb(200, Color.Black), Math.Max(1f, h * 0.12f)) { LineJoin = LineJoin.Round })
            g.DrawPath(pen, path);
        using var b = new SolidBrush(Color.White);
        g.FillPath(b, path);
    }

    public static GraphicsPath Rounded(RectangleF r, float rad, bool leftSquare = false)
    {
        rad = Math.Max(0.1f, Math.Min(rad, Math.Min(r.Width, r.Height) / 2));
        float d = rad * 2;
        var p = new GraphicsPath();
        if (leftSquare)
        {
            p.AddLine(r.X, r.Y, r.Right - rad, r.Y);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddLine(r.Right - rad, r.Bottom, r.X, r.Bottom);
        }
        else
        {
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        }
        p.CloseFigure();
        return p;
    }
}
