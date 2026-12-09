// Ayarlar penceresi: dilimlere Live'ın kütüphanesinden öğe atama, tetik tuşu, genel seçenekler.
using System;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

// Kütüphane listesindeki bir satır.
public class Row
{
    public string Name { get; set; }
    public string Sub { get; set; }
    public string Tag { get; set; }
    public List<string> Path;      // null = bilgi satırı, atanamaz
    public bool Loadable;
    public int Rank;
}

class SettingsWindow : Window
{
    const string Xaml = @"
<Border xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' Background='#141417' Padding='22'>
  <Border.Resources>
    <Style TargetType='Button'>
      <Setter Property='Foreground' Value='#EDEDF0'/>
      <Setter Property='Background' Value='#24242A'/>
      <Setter Property='BorderBrush' Value='#34343C'/>
      <Setter Property='Padding' Value='12,7'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='Button'>
            <Border x:Name='b' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1.5' CornerRadius='7' Padding='{TemplateBinding Padding}'>
              <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Opacity' Value='0.8'/></Trigger>
              <Trigger Property='IsEnabled' Value='False'><Setter TargetName='b' Property='Opacity' Value='0.35'/></Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>
    <Style TargetType='TextBox'>
      <Setter Property='Foreground' Value='#EDEDF0'/>
      <Setter Property='Background' Value='#1A1A1F'/>
      <Setter Property='BorderBrush' Value='#34343C'/>
      <Setter Property='CaretBrush' Value='#FF8A00'/>
      <Setter Property='Padding' Value='8,6'/>
    </Style>
    <Style TargetType='ListBoxItem'>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='ListBoxItem'>
            <Border x:Name='b' Background='Transparent' CornerRadius='6' Padding='10,6' Margin='2,1'>
              <ContentPresenter/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='#26262D'/></Trigger>
              <Trigger Property='IsSelected' Value='True'><Setter TargetName='b' Property='Background' Value='#55FF8A00'/></Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>
    <Style TargetType='ScrollBar'>
      <Setter Property='Width' Value='10'/>
      <Setter Property='MinWidth' Value='0'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='ScrollBar'>
            <Track x:Name='PART_Track' IsDirectionReversed='True'>
              <Track.Thumb>
                <Thumb>
                  <Thumb.Template>
                    <ControlTemplate TargetType='Thumb'><Border Background='#44FFFFFF' CornerRadius='4' Margin='2'/></ControlTemplate>
                  </Thumb.Template>
                </Thumb>
              </Track.Thumb>
            </Track>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>
    <Style x:Key='Card' TargetType='Border'>
      <Setter Property='Background' Value='#1A1A1F'/>
      <Setter Property='BorderBrush' Value='#2A2A30'/>
      <Setter Property='BorderThickness' Value='1'/>
      <Setter Property='CornerRadius' Value='10'/>
      <Setter Property='Padding' Value='14'/>
    </Style>
  </Border.Resources>
  <Grid>
  <Grid.ColumnDefinitions>
    <ColumnDefinition Width='430'/><ColumnDefinition Width='24'/><ColumnDefinition Width='*'/>
  </Grid.ColumnDefinitions>

  <DockPanel Grid.Column='0'>
    <TextBlock DockPanel.Dock='Top' Text='Tekerlek' FontSize='20' FontWeight='SemiBold'/>
    <TextBlock DockPanel.Dock='Top' Text='Bir dilime tıkla, sonra sağdaki listeden içine ne koyacağını seç.' Foreground='#8A8A94' Margin='0,4,0,0' TextWrapping='Wrap'/>
    <StackPanel DockPanel.Dock='Bottom'>
      <Border Style='{StaticResource Card}'>
        <StackPanel>
          <DockPanel>
            <Button x:Name='clear' DockPanel.Dock='Right' Content='Boşalt' Margin='8,0,0,0'/>
            <TextBlock x:Name='slotTitle' Width='58' VerticalAlignment='Center' Foreground='#8A8A94'/>
            <TextBox x:Name='label'/>
          </DockPanel>
          <TextBlock x:Name='pathText' Foreground='#6E6E78' FontSize='11' Margin='0,8,0,8' TextTrimming='CharacterEllipsis'/>
          <WrapPanel x:Name='colors'/>
        </StackPanel>
      </Border>
      <Border Style='{StaticResource Card}' Margin='0,10,0,0'>
        <StackPanel>
          <TextBlock Text='Tetik tuşu (basılı tut)' Foreground='#8A8A94'/>
          <WrapPanel Margin='0,6,0,0'>
            <Button x:Name='tX1' Content='Yan tuş 1' Margin='0,0,6,0'/>
            <Button x:Name='tX2' Content='Yan tuş 2' Margin='0,0,6,0'/>
            <Button x:Name='tMid' Content='Orta tuş' Margin='0,0,6,0'/>
            <Button x:Name='tCap' Content='Tuş yakala…'/>
          </WrapPanel>
          <CheckBox x:Name='selUnder' Content='Açılırken imlecin altındaki kanalı seç (oraya bir sol tık gönderir)' Foreground='#EDEDF0' Margin='0,12,0,0'/>
          <CheckBox x:Name='onlyLive' Content='Sadece Ableton Live öndeyken çalış' Foreground='#EDEDF0' Margin='0,8,0,0'/>
          <StackPanel Orientation='Horizontal' Margin='0,12,0,0'>
            <Ellipse x:Name='dot' Width='9' Height='9' Fill='#666666' VerticalAlignment='Center'/>
            <TextBlock x:Name='status' Margin='8,0,0,0' Foreground='#8A8A94' Text='Live aranıyor…' TextWrapping='Wrap' Width='370'/>
          </StackPanel>
        </StackPanel>
      </Border>
    </StackPanel>
    <Viewbox x:Name='wheelHost' Margin='0,2,0,6'/>
  </DockPanel>

  <DockPanel Grid.Column='2'>
    <TextBlock DockPanel.Dock='Top' Text='Kütüphane' FontSize='20' FontWeight='SemiBold'/>
    <TextBlock DockPanel.Dock='Top' Text='İsimle ara (ör. reverb) ya da klasörlerde gez. Çift tık: cihazı ata / klasöre gir.' Foreground='#8A8A94' Margin='0,4,0,8' TextWrapping='Wrap'/>
    <TextBox x:Name='search' DockPanel.Dock='Top'/>
    <DockPanel DockPanel.Dock='Top' Margin='0,8,0,8'>
      <Button x:Name='back' DockPanel.Dock='Left' Content='‹ Geri' Margin='0,0,10,0'/>
      <Button x:Name='reindex' DockPanel.Dock='Right' Content='Aramayı yenile'/>
      <TextBlock x:Name='crumb' VerticalAlignment='Center' Foreground='#8A8A94' TextTrimming='CharacterEllipsis'/>
    </DockPanel>
    <DockPanel DockPanel.Dock='Bottom' Margin='0,10,0,0'>
      <Button x:Name='enter' DockPanel.Dock='Right' Content='İçine gir ›' Margin='8,0,0,0'/>
      <Button x:Name='assign' Content='Seçili dilime ata' Background='#FF8A00' BorderBrush='#FF8A00' Foreground='#111114' FontWeight='SemiBold'/>
    </DockPanel>
    <ListBox x:Name='list' Background='#1A1A1F' BorderBrush='#2A2A30' Foreground='#EDEDF0' HorizontalContentAlignment='Stretch' ScrollViewer.HorizontalScrollBarVisibility='Disabled'>
      <ListBox.ItemTemplate>
        <DataTemplate>
          <DockPanel>
            <TextBlock DockPanel.Dock='Right' Text='{Binding Tag}' Foreground='#77FFFFFF' Margin='8,0,0,0' VerticalAlignment='Center'/>
            <StackPanel>
              <TextBlock Text='{Binding Name}' TextTrimming='CharacterEllipsis'/>
              <TextBlock Text='{Binding Sub}' FontSize='11' Foreground='#66FFFFFF' TextTrimming='CharacterEllipsis'><TextBlock.Style><Style TargetType='TextBlock'><Style.Triggers><DataTrigger Binding='{Binding Sub}' Value=''><Setter Property='Visibility' Value='Collapsed'/></DataTrigger></Style.Triggers></Style></TextBlock.Style></TextBlock>
            </StackPanel>
          </DockPanel>
        </DataTemplate>
      </ListBox.ItemTemplate>
    </ListBox>
  </DockPanel>
  </Grid>
</Border>";

    static readonly string[,] Roots = {
        { "instruments", "Enstrümanlar" }, { "audio_effects", "Ses Efektleri" }, { "midi_effects", "MIDI Efektleri" },
        { "plugins", "Plug-in'ler" }, { "max_for_live", "Max for Live" }, { "user_library", "User Library" },
        { "sounds", "Sesler" }, { "drums", "Davullar" }, { "packs", "Paketler" }, { "user_folders", "Klasörlerim" } };
    static readonly string[] Swatches = { "#FF8A00", "#FFC247", "#7BE08A", "#4FC3F7", "#7E9BFF", "#C58BFF", "#FF7AC6", "#FF6B6B", "#E8E8EE" };
    static readonly Brush Accent = new SolidColorBrush(WheelView.Orange), Line = new SolidColorBrush(Color.FromRgb(0x34, 0x34, 0x3C));

    readonly WheelView wheel = new WheelView(false);
    readonly FrameworkElement root;
    readonly TextBox search, label;
    readonly TextBlock slotTitle, pathText, crumb, status;
    readonly ListBox list;
    readonly Button back, enter, assign, tX1, tX2, tMid, tCap;
    readonly CheckBox selUnder, onlyLive;
    readonly Ellipse dot;
    readonly DispatcherTimer pinger;
    List<string> cur = new List<string>();   // kütüphanede gezilen klasör
    List<List<string>> index;                // arama indeksi (cihaz/plug-in yolları)
    int sel;                                 // düzenlenen dilim
    bool filling;                            // kutuları kodla doldururken olayları yok say

    public SettingsWindow()
    {
        Title = "Banger Wheel — Ayarlar";
        Width = 1010;
        Height = 760;
        MinWidth = 900;
        MinHeight = 640;
        Background = new SolidColorBrush(Color.FromRgb(0x14, 0x14, 0x17));
        Foreground = new SolidColorBrush(Color.FromRgb(0xED, 0xED, 0xF0));
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
        FontSize = 13;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Content = root = (FrameworkElement)XamlReader.Parse(Xaml);

        search = Get<TextBox>("search"); label = Get<TextBox>("label");
        slotTitle = Get<TextBlock>("slotTitle"); pathText = Get<TextBlock>("pathText"); crumb = Get<TextBlock>("crumb"); status = Get<TextBlock>("status");
        list = Get<ListBox>("list"); dot = Get<Ellipse>("dot");
        back = Get<Button>("back"); enter = Get<Button>("enter"); assign = Get<Button>("assign");
        tX1 = Get<Button>("tX1"); tX2 = Get<Button>("tX2"); tMid = Get<Button>("tMid"); tCap = Get<Button>("tCap");
        selUnder = Get<CheckBox>("selUnder"); onlyLive = Get<CheckBox>("onlyLive");
        Get<Viewbox>("wheelHost").Child = wheel;
        wheel.StartSpin();

        var colors = Get<WrapPanel>("colors");
        foreach (string hex in Swatches)
        {
            string h = hex;
            var b = new Button { Width = 26, Height = 26, Padding = new Thickness(0), Margin = new Thickness(0, 0, 6, 0), Background = (Brush)new BrushConverter().ConvertFromString(h) };
            b.Click += delegate { Cur.Color = h; Changed(); };
            colors.Children.Add(b);
        }

        wheel.MouseLeftButtonDown += (s, e) =>
        {
            Point p = e.GetPosition(wheel);
            int i = WheelView.SlotAt(p.X - WheelView.C, p.Y - WheelView.C);
            if (i >= 0) Select(i);
        };
        label.TextChanged += delegate { if (!filling) { Cur.Label = label.Text; Changed(); } };
        Get<Button>("clear").Click += delegate { App.Cfg.Slots[sel] = new Slot { Color = Cur.Color }; Changed(); Select(sel); };
        tX1.Click += delegate { SetTrigger("XButton1"); };
        tX2.Click += delegate { SetTrigger("XButton2"); };
        tMid.Click += delegate { SetTrigger("Middle"); };
        tCap.Click += delegate { App.Hook.Capture = true; tCap.Content = "Bir tuşa bas… (Esc: vazgeç)"; };
        selUnder.Click += delegate { App.Cfg.SelectUnderCursor = selUnder.IsChecked == true; Changed(); };
        onlyLive.Click += delegate { App.Cfg.OnlyInLive = onlyLive.IsChecked == true; Changed(); };
        search.TextChanged += delegate { ShowList(); };
        back.Click += delegate { if (cur.Count > 0) { cur.RemoveAt(cur.Count - 1); ShowList(); } };
        enter.Click += delegate { Enter(list.SelectedItem as Row); };
        assign.Click += delegate { Assign(list.SelectedItem as Row); };
        Get<Button>("reindex").Click += delegate { Reindex(); };
        list.SelectionChanged += delegate { Buttons(); };
        list.MouseDoubleClick += delegate
        {
            var r = list.SelectedItem as Row;
            if (r == null || r.Path == null) return;
            if (r.Loadable) Assign(r); else Enter(r);
        };

        pinger = new DispatcherTimer(TimeSpan.FromSeconds(2), DispatcherPriority.Background, delegate { Ping(); }, Dispatcher);
        Closed += delegate { pinger.Stop(); if (App.Hook != null) App.Hook.Capture = false; };

        Sync();
        Select(0);
        ShowList();
        Ping();
        if (!LoadIndex()) Reindex();
    }

    T Get<T>(string name) where T : class { return root.FindName(name) as T; }
    Slot Cur { get { return App.Cfg.Slots[sel]; } }   // düzenlenen dilim

    // Hook yeni tetik tuşunu yakaladı (null = vazgeçildi).
    public void Captured(string trigger)
    {
        App.Hook.Capture = false;
        if (trigger != null) SetTrigger(trigger); else Sync();
    }

    void SetTrigger(string t) { App.Cfg.Trigger = t; Changed(); }

    void Changed()
    {
        App.ConfigChanged();
        Sync();
    }

    // Pencereyi ayarların son hâline göre boyar.
    void Sync()
    {
        Config c = App.Cfg;
        wheel.SetSlots(c.Slots);
        wheel.SetCenter("DİLİM " + (sel + 1), Cur.Empty ? "boş" : Cur.Label, "", WheelView.Orange);
        tX1.BorderBrush = c.Trigger == "XButton1" ? Accent : Line;
        tX2.BorderBrush = c.Trigger == "XButton2" ? Accent : Line;
        tMid.BorderBrush = c.Trigger == "Middle" ? Accent : Line;
        bool key = c.Trigger.StartsWith("Key:");
        tCap.BorderBrush = key ? Accent : Line;
        int vk = 0;
        if (key) int.TryParse(c.Trigger.Substring(4), out vk);
        tCap.Content = key ? "Klavye: " + KeyInterop.KeyFromVirtualKey(vk) : "Tuş yakala…";
        selUnder.IsChecked = c.SelectUnderCursor;
        onlyLive.IsChecked = c.OnlyInLive;
        pathText.Text = Cur.Empty ? "Bu dilim boş." : string.Join(" › ", Pretty(Cur.Path));
    }

    void Select(int i)
    {
        sel = i;
        wheel.SetHot(i);
        slotTitle.Text = "Dilim " + (i + 1);
        filling = true;
        label.Text = Cur.Label;
        filling = false;
        Sync();
        Buttons();
    }

    void Buttons()
    {
        var r = list.SelectedItem as Row;
        assign.IsEnabled = enter.IsEnabled = r != null && r.Path != null;
        assign.Content = "Dilim " + (sel + 1) + "'e ata";
    }

    void Assign(Row r)
    {
        if (r == null || r.Path == null) return;
        Cur.Path = new List<string>(r.Path);
        Cur.Label = r.Name;
        Cur.Loadable = r.Loadable;
        Cur.Subs.Clear();   // eski cihazın elle seçilmiş alt birimleri yeni cihaza ait değil
        Changed();
        Select(sel);
    }

    void Enter(Row r)
    {
        if (r == null || r.Path == null) return;
        cur = new List<string>(r.Path);
        if (search.Text.Length > 0) search.Text = ""; else ShowList();   // metni silmek listeyi zaten yeniler
    }

    // Listeyi doldurur: arama kutusu doluysa arama sonuçları, boşsa gezilen klasör.
    void ShowList()
    {
        string q = search.Text.Trim();
        back.IsEnabled = q.Length == 0 && cur.Count > 0;
        if (q.Length > 0) { crumb.Text = "Arama sonuçları"; Fill(Find(q)); return; }
        crumb.Text = cur.Count == 0 ? "Tüm kütüphane" : string.Join(" › ", Pretty(cur));
        if (cur.Count == 0)
        {
            var rows = new List<Row>();
            for (int i = 0; i < Roots.GetLength(0); i++)
                rows.Add(new Row { Name = Roots[i, 1], Sub = "", Tag = "›", Path = new List<string> { Roots[i, 0] } });
            Fill(rows);
            return;
        }
        var path = new List<string>(cur);
        App.Live.Send("children", path, r =>
        {
            if (search.Text.Trim().Length > 0 || string.Join("/", path) != string.Join("/", cur)) return;   // bu arada başka yere gidildi
            if (!LiveLink.Ok(r)) { Fill(Info(r == null ? "Live yanıt vermedi." : "Açılamadı: " + LiveLink.Str(r, "err"))); return; }
            var rows = new List<Row>();
            foreach (Node n in LiveLink.Items(r))
                rows.Add(new Row { Name = n.Name, Sub = "", Tag = n.Kids ? "›" : "", Path = new List<string>(path) { n.Name }, Loadable = n.Loadable });
            Fill(rows.Count > 0 ? rows : Info("Burası boş."));
        });
    }

    void Fill(List<Row> rows)
    {
        list.ItemsSource = rows;
        Buttons();
    }

    static List<Row> Info(string text) { return new List<Row> { new Row { Name = text, Sub = "", Tag = "" } }; }

    List<Row> Find(string q)
    {
        if (index == null) return Info("Arama listesi henüz hazır değil. Live açıkken 'Aramayı yenile'ye bas.");
        var rows = new List<Row>();
        foreach (List<string> p in index)
        {
            string name = p[p.Count - 1];
            int at = name.IndexOf(q, StringComparison.OrdinalIgnoreCase);
            if (at < 0) continue;
            rows.Add(new Row { Name = name, Sub = string.Join(" › ", Pretty(p.GetRange(0, p.Count - 1))), Tag = "", Path = p, Loadable = true, Rank = at });
        }
        rows.Sort((x, y) => x.Rank != y.Rank ? x.Rank.CompareTo(y.Rank) : string.Compare(x.Name, y.Name, StringComparison.OrdinalIgnoreCase));
        if (rows.Count > 300) rows.RemoveRange(300, rows.Count - 300);
        return rows.Count > 0 ? rows : Info("Sonuç yok.");
    }

    // Yolun ilk parçasını (ör. audio_effects) okunur ada çevirir.
    static List<string> Pretty(List<string> path)
    {
        var p = new List<string>(path);
        for (int i = 0; p.Count > 0 && i < Roots.GetLength(0); i++)
            if (Roots[i, 0] == p[0]) p[0] = Roots[i, 1];
        return p;
    }

    bool LoadIndex()
    {
        try
        {
            string file = System.IO.Path.Combine(Config.Dir, "index.json");
            var d = (Dictionary<string, object>)new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(System.IO.File.ReadAllText(file));
            var all = new List<List<string>>();
            foreach (object o in (object[])d["items"])
            {
                var p = new List<string>();
                foreach (object part in (object[])o) p.Add(Convert.ToString(part));
                if (p.Count > 0) all.Add(p);
            }
            index = all;
            return true;
        }
        catch { return false; }
    }

    // Live'dan cihaz/plug-in listesini yeniden çıkarmasını ister (yeni plug-in kurunca gerekir).
    void Reindex()
    {
        status.Text = "Arama listesi hazırlanıyor…";
        App.Live.Send("index", null, r =>
        {
            if (LiveLink.Ok(r) && LoadIndex()) status.Text = "Arama listesi hazır: " + index.Count + " cihaz ve plug-in.";
            else status.Text = "Arama listesi alınamadı (Live açık ve bağlı mı?).";
            if (search.Text.Trim().Length > 0) ShowList();
        }, 60000);
    }

    void Ping()
    {
        App.Live.Send("ping", null, r =>
        {
            bool ok = LiveLink.Ok(r);
            dot.Fill = new SolidColorBrush(ok ? Color.FromRgb(0x5B, 0xD6, 0x6B) : Color.FromRgb(0xE0, 0x5A, 0x4A));
            if (ok && !status.Text.StartsWith("Arama")) status.Text = "Live " + LiveLink.Str(r, "live") + " bağlı. Seçili kanal: " + LiveLink.Str(r, "track");
            if (!ok) status.Text = "Live bağlı değil. Live'da Preferences › Link/Tempo/MIDI › Control Surface listesinden BangerWheel'i seç.";
        }, 1200);
    }
}
