// Ayar dosyası, Live bağlantısı (UDP) ve fare/klavye hook'u.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Threading;

class Slot
{
    public string Label = "", Color = "#FF8A00";
    public bool Loadable = true;                       // false = klasör; içindekiler alt birim olur
    public List<string> Path = new List<string>();     // Live browser yolu: ["audio_effects", "EQ Eight"]
    public List<Slot> Subs = new List<Slot>();         // elle seçilmiş alt birimler (Label + Path); boşsa Live'daki presetler
    public bool Empty { get { return Path.Count == 0; } }

    public static Slot Of(string label, params string[] path) { return new Slot { Label = label, Path = new List<string>(path) }; }
}

// Live browser'ındaki bir öğe (alt birim / preset).
class Node { public string Name; public bool Loadable, Kids; }

class Config
{
    public string Trigger = "XButton1";                // XButton1 | XButton2 | Middle | Key:<vk>
    public bool SelectUnderCursor = true, OnlyInLive = true;
    public Slot[] Slots = new Slot[8];

    public static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BangerWheel");
    static readonly string FilePath = Path.Combine(Dir, "config.json");
    static readonly string[] Palette = { "#FF8A00", "#FFC247", "#7BE08A", "#4FC3F7", "#7E9BFF", "#C58BFF", "#FF7AC6", "#FF6B6B" };

    public static Config Load()
    {
        var c = new Config();
        for (int i = 0; i < 8; i++) c.Slots[i] = new Slot { Color = Palette[i] };
        if (!File.Exists(FilePath)) { c.Defaults(); c.Save(); return c; }
        try
        {
            var d = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(File.ReadAllText(FilePath));
            object v;
            if (d.TryGetValue("trigger", out v)) c.Trigger = Convert.ToString(v);
            if (d.TryGetValue("selectUnderCursor", out v)) c.SelectUnderCursor = Convert.ToBoolean(v);
            if (d.TryGetValue("onlyInLive", out v)) c.OnlyInLive = Convert.ToBoolean(v);
            var slots = (object[])d["slots"];
            for (int i = 0; i < 8 && i < slots.Length; i++)
            {
                var s = slots[i] as Dictionary<string, object>;
                if (s == null) continue;
                if (s.TryGetValue("label", out v)) c.Slots[i].Label = Convert.ToString(v);
                if (s.TryGetValue("color", out v)) c.Slots[i].Color = Convert.ToString(v);
                if (s.TryGetValue("loadable", out v)) c.Slots[i].Loadable = Convert.ToBoolean(v);
                if (s.TryGetValue("path", out v)) foreach (object p in (object[])v) c.Slots[i].Path.Add(Convert.ToString(p));
                if (s.TryGetValue("subs", out v))
                    foreach (object o in (object[])v)
                    {
                        var sd = (Dictionary<string, object>)o;
                        var sub = new Slot { Label = Convert.ToString(sd["label"]) };
                        foreach (object p in (object[])sd["path"]) sub.Path.Add(Convert.ToString(p));
                        c.Slots[i].Subs.Add(sub);
                    }
            }
        }
        catch (Exception e)
        {
            // Bozuk dosyayı ezme: yedekle, varsayılanlarla devam et.
            App.Log("config okunamadı: " + e.Message);
            try { File.Copy(FilePath, FilePath + ".bozuk", true); } catch { }
            c.Defaults();
        }
        return c;
    }

    // Test için başlangıç tekerleği (Live'ın kendi cihazları). Ayarlar penceresinden değiştirilir.
    // Dilim i saat yönünde 12'den başlar, 45° aralıkla: 0=12, 1=1:30, 2=3, 3=4:30, 4=6, 5=7:30, 6=9, 7=10:30.
    void Defaults()
    {
        Slot[] d = {
            Slot.Of("Wavetable", "instruments", "Wavetable"),
            Slot.Of("Reverb", "audio_effects", "Reverb"),
            Slot.Of("Delay", "audio_effects", "Delay"),
            Slot.Of("Glue Compressor", "audio_effects", "Glue Compressor"),
            Slot.Of("EQ Eight", "audio_effects", "EQ Eight"),
            Slot.Of("Saturator", "audio_effects", "Saturator"),
            Slot.Of("MegaSampler", "plugins", "MegaSampler"),
            Slot.Of("Operator", "instruments", "Operator") };
        d[3].Subs.Add(Slot.Of("Compressor", "audio_effects", "Compressor"));
        d[3].Subs.Add(Slot.Of("ToneBoosters ReelBus", "plugins", "TB_ReelBus_v4"));
        d[4].Subs.Add(Slot.Of("Low Cut", "audio_effects", "EQ Eight", "Filter", "LowCut"));
        d[4].Subs.Add(Slot.Of("High Cut", "user_library", "Presets", "Audio Effects", "EQ Eight", "High Cut"));
        d[5].Subs.Add(Slot.Of("Drum Buss", "audio_effects", "Drum Buss"));
        for (int i = 0; i < 8; i++)
        {
            d[i].Color = Slots[i].Color;
            Slots[i] = d[i];
        }
    }

    public void Save()
    {
        var js = new JavaScriptSerializer();
        var sb = new StringBuilder();
        sb.Append("{\r\n  \"trigger\": ").Append(js.Serialize(Trigger));
        sb.Append(",\r\n  \"selectUnderCursor\": ").Append(SelectUnderCursor ? "true" : "false");
        sb.Append(",\r\n  \"onlyInLive\": ").Append(OnlyInLive ? "true" : "false");
        sb.Append(",\r\n  \"slots\": [");
        for (int i = 0; i < 8; i++)
        {
            Slot s = Slots[i];
            sb.Append(i == 0 ? "\r\n" : ",\r\n").Append("    { \"label\": ").Append(js.Serialize(s.Label));
            sb.Append(", \"color\": ").Append(js.Serialize(s.Color));
            sb.Append(", \"loadable\": ").Append(s.Loadable ? "true" : "false");
            sb.Append(", \"path\": ").Append(js.Serialize(s.Path));
            for (int k = 0; k < s.Subs.Count; k++)
                sb.Append(k == 0 ? ",\r\n      \"subs\": [" : ", ")
                  .Append("{ \"label\": ").Append(js.Serialize(s.Subs[k].Label)).Append(", \"path\": ").Append(js.Serialize(s.Subs[k].Path)).Append(" }")
                  .Append(k == s.Subs.Count - 1 ? "]" : "");
            sb.Append(" }");
        }
        sb.Append("\r\n  ]\r\n}\r\n");
        Directory.CreateDirectory(Dir);
        File.WriteAllText(FilePath, sb.ToString(), new UTF8Encoding(false));
    }

    public void ApplyTo(Hook h)
    {
        int vk = 0;
        if (Trigger.StartsWith("Key:")) int.TryParse(Trigger.Substring(4), out vk);
        h.TrigVk = vk;
        h.TrigMouse = Trigger == "XButton1" ? 1 : Trigger == "XButton2" ? 2 : Trigger == "Middle" ? 3 : 0;
        h.OnlyInLive = OnlyInLive;
    }
}

// Live'ın içindeki Remote Script ile konuşur. Tüm geri çağrılar UI thread'inde çalışır; cevap gelmezse null verilir.
class LiveLink
{
    class Pending { public Action<Dictionary<string, object>> Cb; public DateTime Deadline; }

    readonly UdpClient udp = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
    readonly IPEndPoint live = new IPEndPoint(IPAddress.Loopback, 47011);
    readonly Dictionary<int, Pending> pending = new Dictionary<int, Pending>();
    readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
    readonly Dispatcher ui;
    readonly DispatcherTimer sweeper;
    int nextId;

    public LiveLink(Dispatcher ui)
    {
        this.ui = ui;
        // Live kapalıyken gönderilen paketler Receive'i hataya düşürmesin (SIO_UDP_CONNRESET).
        try { udp.Client.IOControl(unchecked((int)0x9800000C), new byte[] { 0 }, null); } catch { }
        new Thread(Receive) { IsBackground = true }.Start();
        sweeper = new DispatcherTimer(TimeSpan.FromMilliseconds(150), DispatcherPriority.Background, Sweep, ui);
    }

    public void Send(string cmd, IList<string> path, Action<Dictionary<string, object>> cb, int timeoutMs = 2000)
    {
        int id = ++nextId;
        pending[id] = new Pending { Cb = cb, Deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs) };
        var msg = new Dictionary<string, object> { { "id", id }, { "cmd", cmd }, { "path", path ?? new List<string>() } };
        byte[] b = Encoding.UTF8.GetBytes(json.Serialize(msg));
        try { udp.Send(b, b.Length, live); } catch (SocketException) { }
    }

    public static bool Ok(Dictionary<string, object> r)
    {
        object v;
        return r != null && r.TryGetValue("ok", out v) && true.Equals(v);
    }

    public static string Str(Dictionary<string, object> r, string key)
    {
        object v;
        return r != null && r.TryGetValue(key, out v) && v != null ? Convert.ToString(v) : "";
    }

    public static List<Node> Items(Dictionary<string, object> r)
    {
        var list = new List<Node>();
        object v;
        if (r == null || !r.TryGetValue("items", out v) || !(v is object[])) return list;
        foreach (object o in (object[])v)
        {
            var a = (object[])o;
            list.Add(new Node { Name = Convert.ToString(a[0]), Loadable = Convert.ToInt32(a[1]) != 0, Kids = Convert.ToInt32(a[2]) != 0 });
        }
        return list;
    }

    void Receive()
    {
        var from = new IPEndPoint(IPAddress.Any, 0);
        while (true)
        {
            try
            {
                string s = Encoding.UTF8.GetString(udp.Receive(ref from));
                ui.BeginInvoke(new Action(() => Dispatch(s)));
            }
            catch (ObjectDisposedException) { return; }
            catch (SocketException) { Thread.Sleep(50); }
        }
    }

    void Dispatch(string s)
    {
        Dictionary<string, object> r = null;
        try { r = json.DeserializeObject(s) as Dictionary<string, object>; } catch { }
        object id;
        Pending p;
        if (r == null || !r.TryGetValue("id", out id) || id == null) return;
        int key = Convert.ToInt32(id);
        if (!pending.TryGetValue(key, out p)) return;
        pending.Remove(key);
        if (p.Cb != null) p.Cb(r);
    }

    void Sweep(object sender, EventArgs e)
    {
        if (pending.Count == 0) return;
        DateTime now = DateTime.UtcNow;
        foreach (int id in new List<int>(pending.Keys))
        {
            Pending p = pending[id];
            if (p.Deadline > now) continue;
            pending.Remove(id);
            if (p.Cb != null) p.Cb(null);
        }
    }
}

// Düşük seviye fare + klavye hook'u. Kendi thread'inde çalışır ve olayları UI thread'ine postalar.
// Geri çağrı çok kısa tutulur: Windows yavaş hook'ları sessizce devre dışı bırakır ve tüm girdiyi geciktirir.
class Hook
{
    public volatile bool Open;            // tekerlek açık: tekerlek/tık/ok tuşları bize gelir
    public volatile bool Capture;         // ayarlar penceresi yeni tetik tuşu bekliyor
    public volatile bool OnlyInLive = true;
    public volatile int TrigMouse = 1;    // 1 = yan tuş 1, 2 = yan tuş 2, 3 = orta tuş, 0 = yok
    public volatile int TrigVk;           // klavye tetiği (sanal tuş kodu), 0 = yok

    public Action Down, Up, Click, Cancel;
    public Action<int, bool> Wheel;       // (yön: +1 sonraki / -1 önceki, preset seviyesi mi)
    public Action<int> Key;               // ok tuşları, Enter, Esc
    public Action<string> Captured;       // yakalanan tetik; null = iptal

    readonly Dispatcher ui;
    Native.HookProc mouseProc, keyProc;   // alan olarak tutulur ki GC toplamasın
    bool eatTrigUp, eatLUp, eatRUp, keyHeld, lastLive;
    uint lastPid;

    public Hook(Dispatcher ui)
    {
        this.ui = ui;
        var t = new Thread(Run) { IsBackground = true, Priority = ThreadPriority.AboveNormal };
        t.Start();
    }

    void Run()
    {
        mouseProc = MouseProc;
        keyProc = KeyProc;
        IntPtr mod = Native.GetModuleHandle(null);
        if (Native.SetWindowsHookEx(Native.WH_MOUSE_LL, mouseProc, mod, 0) == IntPtr.Zero ||
            Native.SetWindowsHookEx(Native.WH_KEYBOARD_LL, keyProc, mod, 0) == IntPtr.Zero)
            App.Log("hook kurulamadı: " + Marshal.GetLastWin32Error());
        Dispatcher.Run();   // hook'lar bu thread'in mesaj döngüsünde yaşar
    }

    void Post(Action a) { if (a != null) ui.BeginInvoke(DispatcherPriority.Send, a); }

    IntPtr MouseProc(int code, IntPtr wp, IntPtr lp)
    {
        int msg = (int)wp;
        // Fare hareketi en sık gelen olay: hiçbir şey okumadan geçir.
        if (code >= 0 && msg != Native.WM_MOUSEMOVE && Marshal.ReadIntPtr(lp, 24) != Native.Magic)
        {
            int hi = Marshal.ReadInt32(lp, 8) >> 16;   // tekerlek deltası ya da X tuşu numarası
            if (Mouse(msg, hi)) return (IntPtr)1;
        }
        return Native.CallNextHookEx(IntPtr.Zero, code, wp, lp);
    }

    bool Mouse(int msg, int hi)
    {
        bool x = msg == Native.WM_XBUTTONDOWN || msg == Native.WM_XBUTTONUP;
        bool m = msg == Native.WM_MBUTTONDOWN || msg == Native.WM_MBUTTONUP;
        int btn = x ? hi : m ? 3 : 0;
        bool down = msg == Native.WM_XBUTTONDOWN || msg == Native.WM_MBUTTONDOWN;
        if (btn != 0 && Capture)
        {
            string name = btn == 1 ? "XButton1" : btn == 2 ? "XButton2" : "Middle";
            if (down) Post(() => Captured(name));
            return true;
        }
        if (btn != 0 && btn == TrigMouse) return down ? TrigDown() : TrigUp();
        if (msg == Native.WM_LBUTTONUP && eatLUp) { eatLUp = false; return true; }
        if (msg == Native.WM_RBUTTONUP && eatRUp) { eatRUp = false; return true; }
        if (!Open) return false;
        switch (msg)
        {
            case Native.WM_LBUTTONDOWN: eatLUp = true; Post(Click); return true;
            case Native.WM_RBUTTONDOWN: eatRUp = true; Post(Cancel); return true;
            case Native.WM_MOUSEWHEEL:
                bool shift = Native.GetAsyncKeyState(0x10) < 0;
                int dir = hi < 0 ? 1 : -1;
                Post(() => Wheel(dir, shift));
                return true;
            case Native.WM_MOUSEHWHEEL:
                int hdir = hi > 0 ? 1 : -1;
                Post(() => Wheel(hdir, true));
                return true;
        }
        return false;
    }

    IntPtr KeyProc(int code, IntPtr wp, IntPtr lp)
    {
        if (code >= 0 && Marshal.ReadIntPtr(lp, 16) != Native.Magic)
        {
            int msg = (int)wp;
            if (Keyboard(Marshal.ReadInt32(lp, 0), msg == Native.WM_KEYDOWN || msg == Native.WM_SYSKEYDOWN)) return (IntPtr)1;
        }
        return Native.CallNextHookEx(IntPtr.Zero, code, wp, lp);
    }

    bool Keyboard(int vk, bool down)
    {
        if (Capture)
        {
            string name = vk == 0x1B ? null : "Key:" + vk;
            if (down) Post(() => Captured(name));
            return true;
        }
        if (vk != 0 && vk == TrigVk)
        {
            if (!down) { keyHeld = false; return TrigUp(); }
            if (keyHeld) return eatTrigUp;   // basılı tutma tekrarı
            keyHeld = true;
            return TrigDown();
        }
        if (!Open) return false;
        if (vk == 0x1B || vk == 0x0D || (vk >= 0x25 && vk <= 0x28))
        {
            if (down) Post(() => Key(vk));
            return true;
        }
        return false;
    }

    bool TrigDown()
    {
        if (!Open && OnlyInLive && !LiveForeground()) return false;   // Live önde değilse tuşa hiç dokunma
        Open = true;
        eatTrigUp = true;
        Post(Down);
        return true;
    }

    bool TrigUp()
    {
        if (!eatTrigUp) return false;
        eatTrigUp = false;
        Post(Up);
        return true;
    }

    bool LiveForeground()
    {
        IntPtr h = Native.GetForegroundWindow();
        if (h == IntPtr.Zero) return false;
        uint pid;
        Native.GetWindowThreadProcessId(h, out pid);
        if (pid != lastPid)
        {
            lastPid = pid;
            try { using (Process p = Process.GetProcessById((int)pid)) lastLive = p.ProcessName.StartsWith("Ableton Live", StringComparison.OrdinalIgnoreCase); }
            catch { lastLive = false; }
        }
        return lastLive;
    }
}
