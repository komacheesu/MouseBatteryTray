using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using Microsoft.Win32;

/// <summary>Small flyout shown above the tray when the battery icon is clicked.</summary>
sealed class BatteryPopup : Form
{
    public int? Percent;
    public bool Charging, Asleep, Connected;
    public Action? ExitApp;

    DateTime hiddenAt;
    Rectangle closeRect, exitRect;
    bool hoverClose, hoverExit;
    float S => DeviceDpi / 96f;

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);

    public BatteryPopup()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        DoubleBuffered = true;
        KeyPreview = true;
        Text = "Mouse battery";
    }

    protected override CreateParams CreateParams
    {
        get { var cp = base.CreateParams; cp.ExStyle |= 0x80; /* WS_EX_TOOLWINDOW */ cp.ClassStyle |= 0x20000; /* drop shadow */ return cp; }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int round = 2; // DWMWCP_ROUND (Windows 11 rounded corners)
        DwmSetWindowAttribute(Handle, 33, ref round, 4);
        int dark = LightApps() ? 0 : 1;
        DwmSetWindowAttribute(Handle, 20, ref dark, 4);
    }

    static bool LightApps()
    {
        using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return k?.GetValue("AppsUseLightTheme") is int v && v == 1;
    }

    /// <summary>Show if hidden, hide if shown.</summary>
    public void Toggle()
    {
        if (Visible) { Hide(); return; }
        // Clicking the tray icon while open first deactivates (hides) us; don't immediately reopen.
        if ((DateTime.Now - hiddenAt).TotalMilliseconds < 300) return;
        ShowNearTray();
    }

    void ShowNearTray()
    {
        if (!IsHandleCreated) CreateHandle();
        Size = new Size((int)(280 * S), (int)(168 * S));
        var cursor = Cursor.Position;
        var wa = Screen.FromPoint(cursor).WorkingArea;
        int m = (int)(12 * S);
        int x = Math.Clamp(cursor.X - Width / 2, wa.Left + m, wa.Right - Width - m);
        int y = cursor.Y > wa.Bottom - 4 || cursor.Y > wa.Top + wa.Height / 2
            ? wa.Bottom - Height - m      // taskbar at bottom
            : wa.Top + m;                 // taskbar at top
        Location = new Point(x, y);
        Show();
        Activate();
        SetForegroundWindow(Handle);
    }

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        if (Visible) { Hide(); hiddenAt = DateTime.Now; }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) Hide();
        base.OnKeyDown(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        bool c = closeRect.Contains(e.Location), x = exitRect.Contains(e.Location);
        if (c != hoverClose || x != hoverExit) { hoverClose = c; hoverExit = x; Invalidate(); }
        Cursor = c || x ? Cursors.Hand : Cursors.Default;
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        hoverClose = hoverExit = false; Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            if (closeRect.Contains(e.Location)) Hide();
            else if (exitRect.Contains(e.Location)) { Hide(); ExitApp?.Invoke(); }
        }
        base.OnMouseUp(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        float s = S;
        bool light = LightApps();
        Color bg = light ? Color.FromArgb(0xF3, 0xF3, 0xF3) : Color.FromArgb(0x24, 0x24, 0x24);
        Color fg = light ? Color.FromArgb(0x1A, 0x1A, 0x1A) : Color.White;
        Color sub = light ? Color.FromArgb(0x5F, 0x5F, 0x5F) : Color.FromArgb(0xB4, 0xB4, 0xB4);
        Color hover = light ? Color.FromArgb(0xE0, 0xE0, 0xE0) : Color.FromArgb(0x3A, 0x3A, 0x3A);
        g.Clear(bg);
        using (var border = new Pen(light ? Color.FromArgb(0xD5, 0xD5, 0xD5) : Color.FromArgb(0x40, 0x40, 0x40)))
            g.DrawRectangle(border, 0, 0, Width - 1, Height - 1);

        // Title
        using var tf = new Font("Segoe UI Semibold", 13 * s, GraphicsUnit.Pixel);
        TextRenderer.DrawText(g, "Mouse battery", tf, new Point((int)(16 * s), (int)(14 * s)), sub);

        // Close (X) button
        int cb = (int)(32 * s);
        closeRect = new Rectangle(Width - cb - (int)(8 * s), (int)(8 * s), cb, cb);
        if (hoverClose)
        {
            using var hb = new SolidBrush(Color.FromArgb(0xC4, 0x2B, 0x1C));
            using var hp = BatteryArt.Rounded(closeRect, 5 * s);
            g.FillPath(hb, hp);
        }
        using (var xp = new Pen(hoverClose ? Color.White : sub, 1.6f * s))
        {
            float c = 5.5f * s, cx = closeRect.X + closeRect.Width / 2f, cy = closeRect.Y + closeRect.Height / 2f;
            g.DrawLine(xp, cx - c, cy - c, cx + c, cy + c);
            g.DrawLine(xp, cx + c, cy - c, cx - c, cy + c);
        }

        // Battery graphic
        var art = new RectangleF(22 * s, 44 * s, 54 * s, 104 * s);
        BatteryArt.Draw(g, art, Percent, Charging, !Connected || Asleep, fg);

        // Percentage
        string pct = Percent is int p ? $"{p}%" : "--";
        using var big = new Font("Segoe UI Semibold", 38 * s, GraphicsUnit.Pixel);
        var pctColor = BatteryArt.LevelColor(Percent, Charging, fg);
        if (pctColor == BatteryArt.Amber && light) pctColor = Color.FromArgb(0xB3, 0x6B, 0x00); // readable on light bg
        TextRenderer.DrawText(g, pct, big, new Point((int)(92 * s), (int)(54 * s)), pctColor);

        // Status line
        string status =
            !Connected && Percent == null ? "Receiver not found" :
            Percent == null ? "Move your mouse to wake it" :
            Asleep ? "Mouse asleep (last reading)" :
            !Connected ? "Not connected (last reading)" :
            Charging ? "Charging" : "On battery";
        using var sf = new Font("Segoe UI", 12.5f * s, GraphicsUnit.Pixel);
        TextRenderer.DrawText(g, status, sf, new Point((int)(95 * s), (int)(104 * s)), sub);

        // Exit app button
        var ef = new Font("Segoe UI", 12.5f * s, GraphicsUnit.Pixel);
        var label = "Exit app";
        var sz = TextRenderer.MeasureText(label, ef);
        int bw = sz.Width + (int)(28 * s), bh = (int)(30 * s);
        exitRect = new Rectangle(Width - bw - (int)(14 * s), Height - bh - (int)(14 * s), bw, bh);
        using (var bb = new SolidBrush(hoverExit ? hover : (light ? Color.FromArgb(0xFB, 0xFB, 0xFB) : Color.FromArgb(0x2E, 0x2E, 0x2E))))
        using (var bp = BatteryArt.Rounded(exitRect, 5 * s))
        using (var bpen = new Pen(light ? Color.FromArgb(0xD0, 0xD0, 0xD0) : Color.FromArgb(0x48, 0x48, 0x48)))
        {
            g.FillPath(bb, bp);
            g.DrawPath(bpen, bp);
        }
        TextRenderer.DrawText(g, label, ef, exitRect, fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        ef.Dispose();
    }
}
