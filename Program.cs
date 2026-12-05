using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using Microsoft.Win32;

static class Program
{
    [STAThread]
    static void Main()
    {
        var args = Environment.GetCommandLineArgs();
        if (args.Length > 2 && args[1] == "--preview") { TrayApp.Preview(args[2]); return; }
        using var mutex = new Mutex(true, "MouseBatteryTray_1D57_FA60", out bool first);
        if (!first) return; // already running
        ApplicationConfiguration.Initialize();
        Application.Run(new TrayApp());
    }
}

sealed class TrayApp : ApplicationContext
{
    const ushort Vid = 0x1D57, Pid = 0xFA60;
    const int LowThreshold = 20;
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string AppName = "MouseBattery";

    readonly NotifyIcon tray = new();
    readonly ToolStripMenuItem statusItem = new("Looking for mouse...") { Enabled = false };
    readonly ToolStripMenuItem startupItem = new("Start with Windows");
    readonly SynchronizationContext ui;
    readonly CancellationTokenSource cts = new();
    readonly BatteryPopup popup = new();

    int? percent;          // last known battery %
    bool charging;
    bool asleep;
    bool connected;
    bool lowWarned;
    DateTime lastReport = DateTime.MinValue;
    IntPtr iconHandle;

    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);

    public TrayApp()
    {
        ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();

        startupItem.Checked = IsStartupEnabled();
        startupItem.Click += (_, _) => { SetStartup(!startupItem.Checked); startupItem.Checked = IsStartupEnabled(); };

        var menu = new ContextMenuStrip();
        menu.Items.Add(statusItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(startupItem);
        menu.Items.Add("Exit", null, (_, _) => ExitThread());
        tray.ContextMenuStrip = menu;
        tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) { UpdatePopup(); popup.Toggle(); } };
        popup.ExitApp = ExitThread;
        tray.Visible = true;

        SystemEvents.UserPreferenceChanged += OnThemeChanged;
        Refresh();

        // A watchdog: if no report arrives for a while, mark as not connected.
        var timer = new System.Windows.Forms.Timer { Interval = 5000 };
        timer.Tick += (_, _) =>
        {
            if (connected && DateTime.Now - lastReport > TimeSpan.FromSeconds(15)) { connected = false; Refresh(); }
        };
        timer.Start();

        Task.Run(() => ReaderLoop(cts.Token));
    }

    void OnThemeChanged(object? s, UserPreferenceChangedEventArgs e) => ui.Post(_ => Refresh(), null);

    // ---------- HID reading ----------
    // The receiver sends report 0x03 on usage page 0x000A every ~2 s:
    //   03 55 40 <status> <battery %>   battery report; status bit 1 (0x02) = charging
    //   03 55 FE FF ..                  mouse asleep / out of range
    //   anything else (e.g. 03 55 03 00 00) is some other message and is ignored.
    void ReaderLoop(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var dev = Hid.Enumerate(Vid, Pid).FirstOrDefault(d => d.UsagePage == 0x000A && d.InLen > 0);
                if (dev == null) { SetDisconnected(); ct.WaitHandle.WaitOne(5000); continue; }

                using var h = Hid.Open(dev.Path, true, true);
                if (h.IsInvalid) { SetDisconnected(); ct.WaitHandle.WaitOne(5000); continue; }
                using var fs = new FileStream(h, FileAccess.ReadWrite, dev.InLen, true);
                var buf = new byte[dev.InLen];
                while (!ct.IsCancellationRequested)
                {
                    int n = fs.ReadAsync(buf, 0, buf.Length, ct).GetAwaiter().GetResult();
                    if (n < 5 || buf[0] != 0x03 || buf[1] != 0x55) continue;
                    Log(buf, n);
                    if (buf[2] == 0x40 && buf[4] <= 100) Handle(buf[4], buf[3], false);
                    else if (buf[2] == 0xFE) Handle(0, 0, true);
                }
            }
            catch (OperationCanceledException) { return; }
            catch { SetDisconnected(); ct.WaitHandle.WaitOne(3000); }
        }
    }

    // Keeps a small log of each distinct receiver message (helps if a reading ever looks wrong).
    readonly HashSet<string> seen = new();
    void Log(byte[] buf, int n)
    {
        try
        {
            string hex = Hid.Hex(buf, n);
            if (seen.Count > 200 || !seen.Add(hex)) return;
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MouseBattery");
            Directory.CreateDirectory(dir);
            File.AppendAllText(Path.Combine(dir, "receiver.log"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {hex}{Environment.NewLine}");
        }
        catch { }
    }

    void Handle(byte level, byte status, bool sleeping)
    {
        ui.Post(_ =>
        {
            lastReport = DateTime.Now;
            connected = true;
            if (sleeping)
            {
                asleep = true; // keep last known percent
            }
            else
            {
                asleep = false;
                percent = level;
                charging = (status & 0x02) != 0;
                if (!charging && level <= LowThreshold && !lowWarned)
                {
                    lowWarned = true;
                    tray.ShowBalloonTip(5000, "Mouse battery low", $"Your mouse is at {level}%. Time to charge it.", ToolTipIcon.Warning);
                }
                if (charging || level > LowThreshold + 5) lowWarned = false;
            }
            Refresh();
        }, null);
    }

    void SetDisconnected() => ui.Post(_ => { if (connected) { connected = false; Refresh(); } else Refresh(); }, null);

    // ---------- UI ----------
    void Refresh()
    {
        string text;
        if (!connected && percent == null) text = "Mouse battery: receiver not found";
        else if (percent == null) text = "Mouse battery: waiting for mouse (move it to wake it)";
        else
        {
            text = $"Mouse battery: {percent}%";
            if (charging) text += " (charging)";
            if (asleep) text += " (mouse asleep)";
            if (!connected) text += " (last known)";
        }
        tray.Text = text.Length > 127 ? text[..127] : text;
        statusItem.Text = text;
        SetIcon(DrawIcon());
        UpdatePopup();
    }

    void UpdatePopup()
    {
        popup.Percent = percent; popup.Charging = charging; popup.Asleep = asleep; popup.Connected = connected;
        if (popup.Visible) popup.Invalidate();
    }

    void SetIcon(Bitmap bmp)
    {
        var h = bmp.GetHicon();
        bmp.Dispose();
        var old = tray.Icon;
        tray.Icon = Icon.FromHandle(h);
        old?.Dispose();
        if (iconHandle != IntPtr.Zero) DestroyIcon(iconHandle);
        iconHandle = h;
    }

    static bool LightTaskbar()
    {
        using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return k?.GetValue("SystemUsesLightTheme") is int v && v == 1;
    }

    Bitmap DrawIcon()
    {
        int size = Math.Min(64, Math.Max(16, SystemInformation.SmallIconSize.Width) * 2); // draw big, Windows scales down
        var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.Transparent);
        Color fg = LightTaskbar() ? Color.Black : Color.White;
        BatteryArt.Draw(g, new RectangleF(0, 0, size, size), percent, charging, !connected || asleep, fg);
        return bmp;
    }

    // Renders sample icons to PNGs (for checking how they look).
    public static void Preview(string dir)
    {
        var t = (TrayApp)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(TrayApp));
        void Save(string name, int? p, bool chg, bool conn)
        {
            t.percent = p; t.charging = chg; t.connected = conn; t.asleep = false;
            using var b = t.DrawIcon();
            using var big = new Bitmap(b.Width * 3, b.Height * 3);
            using (var g = Graphics.FromImage(big)) { g.Clear(Color.FromArgb(32, 32, 32)); g.InterpolationMode = InterpolationMode.NearestNeighbor; g.DrawImage(b, 0, 0, big.Width, big.Height); }
            big.Save(Path.Combine(dir, name + ".png"));
        }
        Save("p64", 64, false, true); Save("p15", 15, false, true); Save("p100c", 100, true, true); Save("p35", 35, false, true); Save("none", null, false, false);
        void Pop(string name, int? p, bool chg)
        {
            using var f = new BatteryPopup { Percent = p, Charging = chg, Connected = true };
            f.CreateControl(); f.Size = new Size((int)(280 * f.DeviceDpi / 96f), (int)(168 * f.DeviceDpi / 96f));
            using var b = new Bitmap(f.Width, f.Height);
            f.DrawToBitmap(b, new Rectangle(0, 0, f.Width, f.Height));
            b.Save(Path.Combine(dir, name + ".png"));
        }
        Pop("pop64", 64, false); Pop("popchg", 88, true);
        // App icon: white battery on a dark rounded tile.
        foreach (int sz in new[] { 16, 24, 32, 48, 64, 128, 256 })
        {
            using var b = new Bitmap(sz, sz);
            using (var g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                using (var tile = BatteryArt.Rounded(new RectangleF(0, 0, sz - 0.5f, sz - 0.5f), sz * 0.22f))
                using (var bg = new SolidBrush(Color.FromArgb(0x1F, 0x29, 0x37)))
                    g.FillPath(bg, tile);
                float m = sz * 0.14f;
                t.percent = 75; t.charging = false; t.connected = true; t.asleep = false;
                BatteryArt.Draw(g, new RectangleF(m, m, sz - 2 * m, sz - 2 * m), 75, false, false, Color.White);
            }
            b.Save(Path.Combine(dir, $"icon{sz}.png"));
        }
    }

    // ---------- Startup ----------
    static bool IsStartupEnabled()
    {
        using var k = Registry.CurrentUser.OpenSubKey(RunKey);
        return k?.GetValue(AppName) is string;
    }

    static void SetStartup(bool on)
    {
        using var k = Registry.CurrentUser.CreateSubKey(RunKey);
        if (on) k.SetValue(AppName, $"\"{Application.ExecutablePath}\"");
        else k.DeleteValue(AppName, false);
    }

    protected override void ExitThreadCore()
    {
        cts.Cancel();
        SystemEvents.UserPreferenceChanged -= OnThemeChanged;
        tray.Visible = false;
        tray.Dispose();
        popup.Dispose();
        if (iconHandle != IntPtr.Zero) DestroyIcon(iconHandle);
        base.ExitThreadCore();
    }
}
