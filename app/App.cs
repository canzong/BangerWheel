// Banger Wheel for Live — giriş noktası, tepsi simgesi ve parçaları birbirine bağlayan kod.
//   BangerWheel.exe             arka planda çalışır (Live açılınca Remote Script başlatır)
//   BangerWheel.exe --settings  ayarlar penceresini açar (zaten çalışıyorsa ona açtırır)
//   BangerWheel.exe --debug     %LOCALAPPDATA%\BangerWheel\debug.log dosyasına kayıt yazar
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using SD = System.Drawing;
using WF = System.Windows.Forms;

static class App
{
    public static Config Cfg;
    public static LiveLink Live;
    public static Hook Hook;
    public static Overlay Overlay;
    static SettingsWindow settings;
    static WF.NotifyIcon tray;
    static WF.ToolStripMenuItem selectItem;
    static bool debug, seenLive;

    [STAThread]
    static void Main(string[] args)
    {
        int test = Array.IndexOf(args, "--selftest");
        if (test >= 0) { SelfTest(args[test + 1]); return; }
        bool wantSettings = Array.IndexOf(args, "--settings") >= 0;
        debug = Array.IndexOf(args, "--debug") >= 0;
        bool first;
        var mutex = new Mutex(true, "BangerWheel.Live.Instance", out first);
        var showSettings = new EventWaitHandle(false, EventResetMode.AutoReset, "BangerWheel.Live.ShowSettings");
        if (!first)
        {
            if (wantSettings) showSettings.Set();
            return;
        }

        GCSettings.LatencyMode = GCLatencyMode.SustainedLowLatency;   // hook thread'i GC yüzünden beklemesin
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.DispatcherUnhandledException += (s, e) => { Log("hata: " + e.Exception); e.Handled = true; };

        Cfg = Config.Load();
        Live = new LiveLink(app.Dispatcher);
        Overlay = new Overlay();
        Hook = new Hook(app.Dispatcher)
        {
            Down = Overlay.TriggerDown, Up = Overlay.TriggerUp, Click = Overlay.Click, Cancel = Overlay.Dismiss,
            Wheel = Overlay.Scroll, Key = Overlay.Key,
            Captured = t => { if (settings != null) settings.Captured(t); else Hook.Capture = false; }
        };
        Cfg.ApplyTo(Hook);
        MakeTray();

        new Thread(() => { while (true) { showSettings.WaitOne(); app.Dispatcher.BeginInvoke(new Action(ShowSettings)); } }) { IsBackground = true }.Start();
        new DispatcherTimer(TimeSpan.FromSeconds(4), DispatcherPriority.Background, delegate { WatchLive(app); }, app.Dispatcher);

        Overlay.Warm();
        if (wantSettings) ShowSettings();
        app.Run();
        tray.Dispose();
        GC.KeepAlive(mutex);
    }

    // BangerWheel.exe --selftest <klasör>: ekrana hiçbir şey göstermeden kendini dener ve sonucu klasöre yazar:
    // selftest.txt (geometri + Live'a karşı gezinme), wheel.png ve settings.png (arayüzün çizimi).
    static void SelfTest(string dir)
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        Cfg = Config.Load();
        Live = new LiveLink(app.Dispatcher);
        var lines = new List<string>();
        bool geo = WheelView.SlotAt(0, -100) == 0 && WheelView.SlotAt(71, -71) == 1 && WheelView.SlotAt(100, 0) == 2 && WheelView.SlotAt(0, 100) == 4
            && WheelView.SlotAt(-100, 0) == 6 && WheelView.SlotAt(-71, -71) == 7 && WheelView.SlotAt(10, 10) == -1;
        lines.Add("geometri: " + (geo ? "ok" : "HATA"));

        var wheel = new WheelView(false);
        wheel.SetHot(2);
        wheel.SetSlots(Cfg.Slots);
        wheel.SetKids(0, true);
        wheel.SetKids(2, true);
        wheel.SetCenter("Reverb › Hall", "Large Hall", "↕ 2/9    ↔ 3/14", WheelView.Orange);
        Render(wheel, WheelView.S, WheelView.S, Path.Combine(dir, "wheel.png"));
        Render((FrameworkElement)new SettingsWindow().Content, 966, 700, Path.Combine(dir, "settings.png"));

        Overlay = new Overlay();
        Overlay.Probe(log =>
        {
            lines.AddRange(log);
            // Tekerleği ekranın ortasında yarım saniyeliğine gerçekten aç: çökmüyor mu, kaç ms'de görünüyor?
            Overlay.Warm();
            After(800, () =>
            {
                SD.Rectangle b = WF.Screen.PrimaryScreen.Bounds;
                Overlay.OpenAt(b.Width / 2, b.Height / 2, false);
                After(500, () =>
                {
                    lines.Add("açılış: " + Overlay.OpenMs + " ms");
                    Overlay.Dismiss();
                    File.WriteAllLines(Path.Combine(dir, "selftest.txt"), lines);
                    app.Shutdown();
                });
            });
        });
        app.Run();
    }

    static void After(int ms, Action action)
    {
        DispatcherTimer t = null;
        t = new DispatcherTimer(TimeSpan.FromMilliseconds(ms), DispatcherPriority.Normal, delegate { t.Stop(); action(); }, Dispatcher.CurrentDispatcher);
    }

    static void Render(FrameworkElement e, double w, double h, string file)
    {
        e.Measure(new Size(w, h));
        e.Arrange(new Rect(0, 0, w, h));
        e.UpdateLayout();
        var bmp = new RenderTargetBitmap((int)w, (int)h, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(e);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bmp));
        using (FileStream f = File.Create(file)) png.Save(f);
    }

    public static void ConfigChanged()
    {
        Cfg.Save();
        Cfg.ApplyTo(Hook);
        Overlay.Reload();
        selectItem.Checked = Cfg.SelectUnderCursor;
    }

    public static void Balloon(string text) { tray.ShowBalloonTip(4000, "Banger Wheel", text, WF.ToolTipIcon.Warning); }

    public static void Log(string text)
    {
        if (!debug) return;
        try { File.AppendAllText(Path.Combine(Config.Dir, "debug.log"), DateTime.Now.ToString("HH:mm:ss.fff ") + text + "\r\n"); } catch { }
    }

    static void ShowSettings()
    {
        if (settings == null)
        {
            settings = new SettingsWindow();
            settings.Closed += delegate { settings = null; };
            settings.Show();
        }
        if (settings.WindowState == WindowState.Minimized) settings.WindowState = WindowState.Normal;
        settings.Activate();
    }

    // Live kapanınca uygulama da kapanır (Live onu bir sonraki açılışta yeniden başlatır).
    static void WatchLive(Application app)
    {
        bool live = false;
        foreach (Process p in Process.GetProcesses())
        {
            if (p.ProcessName.StartsWith("Ableton Live", StringComparison.OrdinalIgnoreCase)) live = true;
            p.Dispose();
        }
        if (live) seenLive = true;
        else if (seenLive && settings == null) app.Shutdown();
    }

    static void MakeTray()
    {
        var menu = new WF.ContextMenuStrip();
        menu.Items.Add("Ayarlar…", null, delegate { ShowSettings(); });
        selectItem = new WF.ToolStripMenuItem("İmlecin altındaki kanalı seç") { Checked = Cfg.SelectUnderCursor };
        selectItem.Click += delegate { Cfg.SelectUnderCursor = !Cfg.SelectUnderCursor; ConfigChanged(); };
        menu.Items.Add(selectItem);
        menu.Items.Add(new WF.ToolStripSeparator());
        menu.Items.Add("Çıkış", null, delegate { Application.Current.Shutdown(); });
        tray = new WF.NotifyIcon { Icon = MakeIcon(), Text = "Banger Wheel for Live", ContextMenuStrip = menu, Visible = true };
        tray.DoubleClick += delegate { ShowSettings(); };
    }

    // Turuncu tekerlek simgesi (ayrı bir .ico dosyası taşımamak için çalışırken çizilir).
    static SD.Icon MakeIcon()
    {
        var b = new SD.Bitmap(32, 32);
        using (SD.Graphics g = SD.Graphics.FromImage(b))
        using (var orange = new SD.SolidBrush(SD.Color.FromArgb(255, 138, 0)))
        using (var dark = new SD.SolidBrush(SD.Color.FromArgb(20, 20, 24)))
        using (var pen = new SD.Pen(SD.Color.FromArgb(20, 20, 24), 2.2f))
        {
            g.SmoothingMode = SD.Drawing2D.SmoothingMode.AntiAlias;
            g.FillEllipse(orange, 1, 1, 30, 30);
            for (int i = 0; i < 4; i++)
            {
                double a = (22.5 + i * 45) * Math.PI / 180;
                float dx = (float)(15 * Math.Cos(a)), dy = (float)(15 * Math.Sin(a));
                g.DrawLine(pen, 16 - dx, 16 - dy, 16 + dx, 16 + dy);
            }
            g.FillEllipse(dark, 10, 10, 12, 12);
        }
        return SD.Icon.FromHandle(b.GetHicon());
    }
}
