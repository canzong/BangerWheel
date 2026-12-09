// Tekerleğin çizimi (WheelView) ve ekranda açılan şeffaf pencere (Overlay).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using SD = System.Drawing;
using WF = System.Windows.Forms;

// Dr. Strange portalı: dönen ateş halkaları, rün bandı, mandala, kıvılcım. Hem overlay'de hem ayarlar penceresindeki önizlemede kullanılır.
class WheelView : Canvas
{
    public const double S = 580, C = S / 2, RIN = 100, ROUT = 230, RBACK = 250, RCENTER = 88, DEAD = 44;
    public static readonly Color Orange = Color.FromRgb(0xFF, 0x8A, 0x00);
    static readonly Color Flame = Color.FromRgb(0xFF, 0x9A, 0x2E);
    static readonly FontFamily Font = new FontFamily("Sitka Small, Palatino Linotype, Georgia, Segoe UI");
    static readonly IEasingFunction Ease = new CubicEase { EasingMode = EasingMode.EaseOut };
    static readonly Brush IdleFill = Solid(Color.FromArgb(0x12, 255, 120, 0));
    static readonly Brush EmptyFill = Solid(Color.FromArgb(0x08, 255, 120, 0));
    static readonly Brush HotFill = HotBrush();
    static readonly Brush IdleStroke = Solid(Color.FromArgb(0x80, 255, 165, 70));
    static readonly Brush EmptyStroke = Solid(Color.FromArgb(0x30, 255, 165, 70));
    static readonly Brush HotStroke = Solid(Color.FromRgb(0xFF, 0xF0, 0xC9));
    static readonly Brush GlowFill = Solid(Color.FromRgb(0xFF, 0x7A, 0x00));
    static readonly DoubleCollection HotDash = MakeDash(16 / 2.2, 5 / 2.2);

    public readonly Image Backdrop = new Image { Width = S, Height = S, Stretch = Stretch.Fill };
    readonly Path[] slices = new Path[8], rims = new Path[8];
    readonly Canvas[] groups = new Canvas[8];
    readonly TextBlock[] labels = new TextBlock[8];
    readonly Ellipse[] dots = new Ellipse[8];
    readonly ScaleTransform[] pops = new ScaleTransform[8], grow = new ScaleTransform[8];
    readonly Color[] colors = new Color[8];
    readonly bool[] empty = new bool[8];
    readonly Path glow = new Path { Opacity = 0, Fill = GlowFill };
    readonly TextBlock cTop, cMain, cHint;
    readonly Ellipse backDisc;
    readonly UIElement centerBox;
    readonly Canvas rings = new Canvas { Width = S, Height = S, IsHitTestVisible = false, RenderTransformOrigin = new Point(0.5, 0.5) };
    readonly ScaleTransform ringScale = new ScaleTransform(1, 1);
    readonly RotateTransform ringTurn = new RotateTransform(0);
    readonly List<Spin> spins = new List<Spin>();
    readonly Sparks sparks = new Sparks();
    readonly Stopwatch since = new Stopwatch();
    int hot = -1;

    class Spin { public RotateTransform T; public double Secs; public bool Rev; }

    // glass: arkadaki ekran görüntüsünü bulanıklaştırıp yarı saydam çizer (overlay). false: opak (ayarlar önizlemesi).
    public WheelView(bool glass)
    {
        Width = Height = S;
        Background = Brushes.Transparent;   // boş yerlere tıklama da yakalansın
        if (glass)
        {
            Backdrop.Effect = new BlurEffect { Radius = 28, RenderingBias = RenderingBias.Performance };
            var clip = new Canvas { Width = S, Height = S, Clip = new EllipseGeometry(new Point(C, C), 238, 238), CacheMode = new BitmapCache() };
            clip.Children.Add(Backdrop);
            Children.Add(clip);
        }
        byte a = glass ? (byte)0xD9 : (byte)0xFF, a2 = glass ? (byte)0x80 : (byte)0xFF;
        backDisc = Disc(238, new RadialGradientBrush(Color.FromArgb(a, 0x14, 0x07, 0x00), Color.FromArgb(a2, 0x2A, 0x0E, 0x00)), Color.FromArgb(0, 0, 0, 0));
        Children.Add(backDisc);

        // Dilimlerin arasındaki ince ışınlar ve iç halka.
        for (int i = 0; i < 8; i++)
        {
            double g = (-112.5 + i * 45) * Math.PI / 180;
            Children.Add(new Line { X1 = C + 102 * Math.Cos(g), Y1 = C + 102 * Math.Sin(g), X2 = C + 232 * Math.Cos(g), Y2 = C + 232 * Math.Sin(g),
                Stroke = Solid(Color.FromArgb(0x70, 255, 154, 46)), StrokeThickness = 1, IsHitTestVisible = false });
        }
        Children.Add(Ring(95, Flame, 1.8, null, 1));

        glow.Effect = new BlurEffect { Radius = 26, RenderingBias = RenderingBias.Performance };
        Children.Add(glow);

        for (int i = 0; i < 8; i++)
        {
            pops[i] = new ScaleTransform(1, 1, C, C);
            grow[i] = new ScaleTransform(1, 1, C, C);
            var tg = new TransformGroup();
            tg.Children.Add(pops[i]);
            tg.Children.Add(grow[i]);
            var g = groups[i] = new Canvas { RenderTransform = tg };
            slices[i] = new Path { Data = Sector(i, RIN, ROUT, 9), StrokeLineJoin = PenLineJoin.Round };
            rims[i] = new Path { Data = Arc(i, ROUT - 10, 26), StrokeThickness = 3, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Visibility = Visibility.Hidden };
            labels[i] = new TextBlock { Width = 104, MaxHeight = 36, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap,
                TextTrimming = TextTrimming.CharacterEllipsis, FontFamily = Font, FontSize = 11, FontWeight = FontWeights.SemiBold };
            double ang = (-90 + i * 45) * Math.PI / 180;
            dots[i] = new Ellipse { Width = 9, Height = 9, IsHitTestVisible = false };
            SetLeft(dots[i], C + 211 * Math.Cos(ang) - 4.5);
            SetTop(dots[i], C + 211 * Math.Sin(ang) - 4.5);
            g.Children.Add(slices[i]);
            g.Children.Add(rims[i]);
            g.Children.Add(dots[i]);
            g.Children.Add(labels[i]);
            Children.Add(g);
            colors[i] = Orange;
            empty[i] = true;
        }

        // Dönen dış halkalar. Hepsi tek grupta, ortak ateş parıltısıyla.
        rings.Effect = new DropShadowEffect { Color = Color.FromRgb(0xFF, 0x52, 0x00), BlurRadius = 14, ShadowDepth = 0, Opacity = 1 };
        var rt = new TransformGroup();
        rt.Children.Add(ringScale);
        rt.Children.Add(ringTurn);
        rings.RenderTransform = rt;
        Canvas l1 = Layer(11, false), l2 = Layer(17, true), l3 = Layer(30, false), l4 = Layer(24, true), l5 = Layer(15, false);
        l1.Children.Add(Ring(243, Flame, 3.8, new double[] { 70, 5, 22, 4, 130, 7, 40, 3, 96, 6 }, 1));
        l2.Children.Add(Ring(249, Color.FromRgb(0xFF, 0xD0, 0x8A), 1.2, new double[] { 12, 30, 60, 18, 5, 22 }, 1));
        l3.Children.Add(Ring(236, Color.FromRgb(0xFF, 0x6A, 0x00), 1.6, new double[] { 3, 9 }, 1));
        l4.Children.Add(Ring(267, Color.FromRgb(0xFF, 0xC9, 0x78), 10, new double[] { 2, 5, 7, 3, 1, 6, 4, 4, 9, 3, 2, 7, 5, 2, 1, 8 }, 0.7));
        for (int i = 0; i < 8; i++)
        {
            double ang = (-90 + i * 45) * Math.PI / 180;
            var d = new Rectangle { Width = 14, Height = 14, Fill = Solid(Color.FromRgb(0x1A, 0x08, 0x00)), Stroke = Solid(Color.FromRgb(0xFF, 0xE2, 0xA8)),
                StrokeThickness = 1.2, RenderTransform = new RotateTransform(i * 45 + 45, 7, 7), IsHitTestVisible = false };
            SetLeft(d, C + 267 * Math.Cos(ang) - 7);
            SetTop(d, C + 267 * Math.Sin(ang) - 7);
            l5.Children.Add(d);
        }
        rings.Children.Add(l1);
        rings.Children.Add(l2);
        rings.Children.Add(l3);
        rings.Children.Add(Ring(257, Flame, 0.9, null, 1));
        rings.Children.Add(Ring(277, Flame, 0.9, null, 1));
        rings.Children.Add(l4);
        rings.Children.Add(l5);
        Children.Add(rings);

        Children.Add(Disc(RCENTER, new SolidColorBrush(Color.FromArgb(glass ? (byte)0xB8 : (byte)0xFF, 0x0E, 0x06, 0x02)), Color.FromArgb(0x70, 255, 154, 46)));

        // Ortadaki mandala: iki kare, iki üçgen, noktalı ve kesikli halka.
        Canvas c1 = Layer(20, true), c2 = Layer(13, false), c3 = Layer(7, true);
        var sq1 = new Rectangle { Width = 126, Height = 126, Stroke = Solid(Color.FromRgb(0xFF, 0xB3, 0x5A)), StrokeThickness = 1.1, IsHitTestVisible = false };
        var sq2 = new Rectangle { Width = 126, Height = 126, Stroke = sq1.Stroke, StrokeThickness = 1.1, RenderTransform = new RotateTransform(45, 63, 63), IsHitTestVisible = false };
        SetLeft(sq1, C - 63); SetTop(sq1, C - 63);
        SetLeft(sq2, C - 63); SetTop(sq2, C - 63);
        c1.Children.Add(sq1);
        c1.Children.Add(sq2);
        c2.Children.Add(Tri(-90));
        c2.Children.Add(Tri(90));
        c2.Children.Add(Ring(78, Color.FromRgb(0xFF, 0xD0, 0x8A), 1, new double[] { 1, 5 }, 1));
        c3.Children.Add(Ring(56, Flame, 1.4, new double[] { 20, 6, 4, 6 }, 1));
        Children.Add(c1);
        Children.Add(c2);
        Children.Add(c3);

        cTop = new TextBlock { FontFamily = Font, FontSize = 9.5, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        cMain = new TextBlock { FontFamily = Font, FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = Solid(Color.FromRgb(0xFF, 0xF3, 0xD9)), MaxHeight = 44,
            TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 3, 0, 4) };
        cHint = new TextBlock { FontFamily = Font, FontSize = 9.5, TextAlignment = TextAlignment.Center, Foreground = Solid(Color.FromArgb(0xA6, 255, 220, 170)) };
        var stack = new StackPanel { Width = 150, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        stack.Children.Add(cTop);
        stack.Children.Add(cMain);
        stack.Children.Add(cHint);
        var box = new Grid { Width = RCENTER * 2, Height = RCENTER * 2, IsHitTestVisible = false };
        box.Children.Add(stack);
        SetLeft(box, C - RCENTER);
        SetTop(box, C - RCENTER);
        Children.Add(box);
        centerBox = box;

        Children.Add(sparks);
    }

    public void SetSlots(Slot[] slots)
    {
        for (int i = 0; i < 8; i++)
        {
            empty[i] = slots[i].Empty;
            colors[i] = Hex(slots[i].Color);
            labels[i].Text = empty[i] ? "+" : (slots[i].Label ?? "").ToUpperInvariant();
            labels[i].Measure(new Size(104, 1000));
            double ang = (-90 + i * 45) * Math.PI / 180, r = (RIN + ROUT) / 2;
            SetLeft(labels[i], C + r * Math.Cos(ang) - 52);
            SetTop(labels[i], C + r * Math.Sin(ang) - Math.Min(labels[i].DesiredSize.Height, 36) / 2);
            Paint(i, i == hot, false);
        }
    }

    // Vurgulanan dilim; -1 = hiçbiri.
    public void SetHot(int i)
    {
        if (i == hot) return;
        if (hot >= 0) Paint(hot, false, true);
        hot = i;
        if (i >= 0)
        {
            Paint(i, true, true);
            glow.Data = slices[i].Data;
            if (since.IsRunning) sparks.Burst((-90 + i * 45) * Math.PI / 180);   // seçilen dilimin kenarından kıvılcım
        }
        glow.BeginAnimation(OpacityProperty, new DoubleAnimation(i >= 0 ? 0.85 : 0, TimeSpan.FromMilliseconds(80)));
    }

    // Dilimin alt birimi varsa dış tarafında renkli kısa bir yay görünür.
    public void SetKids(int i, bool has) { rims[i].Visibility = has ? Visibility.Visible : Visibility.Hidden; }

    public void SetCenter(string top, string main, string hint, Color accent)
    {
        cTop.Text = top;
        cTop.Foreground = new SolidColorBrush(accent);
        cMain.Text = main;
        cHint.Text = hint;
        cHint.Visibility = string.IsNullOrEmpty(hint) ? Visibility.Collapsed : Visibility.Visible;
    }

    // Halkalar dönmeye başlar (ayarlar önizlemesi için bu kadarı yeter).
    public void StartSpin()
    {
        foreach (Spin s in spins)
            s.T.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(s.Rev ? 360 : 0, s.Rev ? 0 : 360, TimeSpan.FromSeconds(s.Secs)) { RepeatBehavior = RepeatBehavior.Forever });
        rings.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0.84, TimeSpan.FromMilliseconds(1600)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase() });
    }

    // Açılış: halkalar dönerek büyür, dilimler sırayla yerine gelir, ortadaki yazı en son belirir (toplam ~0,45 sn).
    public void Open()
    {
        since.Restart();
        StartSpin();
        Run(ringScale, ScaleTransform.ScaleXProperty, 0.05, 1, 300, 0, Ease);
        Run(ringScale, ScaleTransform.ScaleYProperty, 0.05, 1, 300, 0, Ease);
        Run(ringTurn, RotateTransform.AngleProperty, -260, 0, 300, 0, Ease);
        Run(backDisc, OpacityProperty, 0, 1, 220, 100, null);
        for (int i = 0; i < 8; i++)
        {
            int at = 140 + i * 18;
            Run(groups[i], OpacityProperty, 0, 1, 140, at, null);
            Run(grow[i], ScaleTransform.ScaleXProperty, 0.7, 1, 140, at, Ease);
            Run(grow[i], ScaleTransform.ScaleYProperty, 0.7, 1, 140, at, Ease);
        }
        Run(centerBox, OpacityProperty, 0, 1, 140, 300, null);
    }

    public void Stop()
    {
        since.Reset();
        foreach (Spin s in spins) s.T.BeginAnimation(RotateTransform.AngleProperty, null);
        rings.BeginAnimation(OpacityProperty, null);
        sparks.Clear();
    }

    // Her karede overlay çağırır: halkadan kıvılcım saçar (açılırken yoğun).
    public void Tick()
    {
        double t = Math.Min(1, since.ElapsedMilliseconds / 240.0);
        sparks.Step(t < 1 ? 12 : 3, 240 * (1 - Math.Pow(1 - t, 3)));
    }

    // Tekerlek merkezine göre (dx, dy) konumundaki dilim; ölü bölgedeyse -1.
    public static int SlotAt(double dx, double dy)
    {
        if (dx * dx + dy * dy < DEAD * DEAD) return -1;
        return (int)Math.Floor((Math.Atan2(dy, dx) * 180 / Math.PI + 112.5 + 360) / 45) % 8;
    }

    void Paint(int i, bool on, bool animate)
    {
        Color c = colors[i];
        slices[i].Fill = on ? HotFill : empty[i] ? EmptyFill : IdleFill;
        slices[i].Stroke = on ? HotStroke : empty[i] ? EmptyStroke : IdleStroke;
        slices[i].StrokeThickness = on ? 2.2 : 1;
        if (on)
        {
            slices[i].StrokeDashArray = HotDash;   // seçili dilimin çizgisi akar
            slices[i].BeginAnimation(Shape.StrokeDashOffsetProperty, new DoubleAnimation(0, -(HotDash[0] + HotDash[1]), TimeSpan.FromMilliseconds(280)) { RepeatBehavior = RepeatBehavior.Forever });
        }
        else
        {
            slices[i].BeginAnimation(Shape.StrokeDashOffsetProperty, null);
            slices[i].ClearValue(Shape.StrokeDashArrayProperty);
        }
        rims[i].Stroke = on ? new SolidColorBrush(c) : Solid(Color.FromArgb(0xB0, 255, 165, 70));
        dots[i].Fill = new SolidColorBrush(c);
        dots[i].Opacity = on ? 1 : empty[i] ? 0.15 : 0.75;
        labels[i].Foreground = on ? Solid(Color.FromRgb(0xFF, 0xF8, 0xE8)) : Solid(Color.FromArgb(empty[i] ? (byte)0x60 : (byte)0xFF, 0xFF, 0xD9, 0xA3));
        if (!animate) return;
        var an = new DoubleAnimation(on ? 1.055 : 1, TimeSpan.FromMilliseconds(on ? 70 : 110)) { EasingFunction = Ease };
        pops[i].BeginAnimation(ScaleTransform.ScaleXProperty, an);
        pops[i].BeginAnimation(ScaleTransform.ScaleYProperty, an);
    }

    static Color Hex(string s)
    {
        try { return (Color)ColorConverter.ConvertFromString(s); } catch { return Orange; }
    }

    static Brush Solid(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }

    static DoubleCollection MakeDash(double on, double off)
    {
        var d = new DoubleCollection { on, off };
        d.Freeze();
        return d;
    }

    static Brush HotBrush()
    {
        var b = new RadialGradientBrush { MappingMode = BrushMappingMode.Absolute, Center = new Point(C, C), GradientOrigin = new Point(C, C), RadiusX = ROUT, RadiusY = ROUT };
        b.GradientStops.Add(new GradientStop(Color.FromArgb(0x40, 0xFF, 0x5A, 0x00), RIN / ROUT));
        b.GradientStops.Add(new GradientStop(Color.FromArgb(0x99, 0xFF, 0x9A, 0x1F), 0.8));
        b.GradientStops.Add(new GradientStop(Color.FromArgb(0xD9, 0xFF, 0xE0, 0x8A), 1));
        b.Freeze();
        return b;
    }

    // from'dan to'ya animasyon. Gecikmeli başlayanlar bekleme sırasında from değerinde durur (yoksa ilk karede yanıp söner).
    static void Run(DependencyObject o, DependencyProperty p, double from, double to, int ms, int delay, IEasingFunction ease)
    {
        var an = (IAnimatable)o;
        an.BeginAnimation(p, null);
        o.SetValue(p, from);
        an.BeginAnimation(p, new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(ms)) { BeginTime = TimeSpan.FromMilliseconds(delay), EasingFunction = ease });
    }

    // Merkez etrafında dönen boş bir katman; secs > 0 ise StartSpin onu döndürür.
    Canvas Layer(double secs, bool rev)
    {
        var rot = new RotateTransform(0);
        spins.Add(new Spin { T = rot, Secs = secs, Rev = rev });
        return new Canvas { Width = S, Height = S, IsHitTestVisible = false, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = rot };
    }

    // Merkezde, dış kenarı r olan halka. Kesik çizgi uzunlukları piksel; WPF kalınlığa oranla istediği için burada bölünür.
    static Ellipse Ring(double r, Color col, double th, double[] dash, double opacity)
    {
        double w = 2 * r + th;
        var e = new Ellipse { Width = w, Height = w, Stroke = Solid(col), StrokeThickness = th, Opacity = opacity, IsHitTestVisible = false };
        if (dash != null)
        {
            var d = new DoubleCollection();
            foreach (double v in dash) d.Add(v / th);
            e.StrokeDashArray = d;
        }
        SetLeft(e, C - w / 2);
        SetTop(e, C - w / 2);
        return e;
    }

    static Polygon Tri(double start)
    {
        var p = new Polygon { Stroke = Solid(Color.FromRgb(0xFF, 0xD0, 0x8A)), StrokeThickness = 1, IsHitTestVisible = false };
        for (int k = 0; k < 3; k++) p.Points.Add(P(86, (start + k * 120) * Math.PI / 180));
        return p;
    }

    static Point P(double r, double a) { return new Point(C + r * Math.Cos(a), C + r * Math.Sin(a)); }

    // i. dilimin halka parçası. Komşu dilimlerle arasında her yarıçapta aynı genişlikte (gap) boşluk kalır.
    static Geometry Sector(int i, double r0, double r1, double gap)
    {
        double a0 = (-112.5 + i * 45) * Math.PI / 180, a1 = a0 + Math.PI / 4;
        double d0 = Math.Asin(gap / 2 / r0), d1 = Math.Asin(gap / 2 / r1);
        var g = new StreamGeometry();
        using (StreamGeometryContext c = g.Open())
        {
            c.BeginFigure(P(r0, a0 + d0), true, true);
            c.ArcTo(P(r0, a1 - d0), new Size(r0, r0), 0, false, SweepDirection.Clockwise, true, true);
            c.LineTo(P(r1, a1 - d1), true, true);
            c.ArcTo(P(r1, a0 + d1), new Size(r1, r1), 0, false, SweepDirection.Counterclockwise, true, true);
        }
        g.Freeze();
        return g;
    }

    static Geometry Arc(int i, double r, double gap)
    {
        double a0 = (-112.5 + i * 45) * Math.PI / 180, a1 = a0 + Math.PI / 4, d = Math.Asin(gap / 2 / r);
        var g = new StreamGeometry();
        using (StreamGeometryContext c = g.Open())
        {
            c.BeginFigure(P(r, a0 + d), false, false);
            c.ArcTo(P(r, a1 - d), new Size(r, r), 0, false, SweepDirection.Clockwise, true, true);
        }
        g.Freeze();
        return g;
    }

    static Ellipse Disc(double r, Brush fill, Color stroke)
    {
        var e = new Ellipse { Width = r * 2, Height = r * 2, Fill = fill, Stroke = new SolidColorBrush(stroke), StrokeThickness = 1, IsHitTestVisible = false };
        SetLeft(e, C - r);
        SetTop(e, C - r);
        return e;
    }
}

// Halkadan teğet yönde fırlayan kıvılcımlar. Her karede Step ile ilerler, OnRender çizgi olarak çizer.
class Sparks : FrameworkElement
{
    struct Spark { public double X, Y, Vx, Vy, L; }
    static readonly Random Rnd = new Random();
    readonly List<Spark> list = new List<Spark>();
    readonly Pen[] pens = new Pen[12];

    public Sparks()
    {
        Width = Height = WheelView.S;
        IsHitTestVisible = false;
        for (int k = 0; k < pens.Length; k++)
        {
            double l = (k + 1) / (double)pens.Length;
            var b = new SolidColorBrush(Color.FromArgb((byte)(255 * l), 255, (byte)(110 + 130 * l), (byte)(70 * l)));
            b.Freeze();
            pens[k] = new Pen(b, 1.5) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            pens[k].Freeze();
        }
    }

    public void Clear() { list.Clear(); InvalidateVisual(); }

    void Add(double a, double r, double s, double outward)
    {
        if (list.Count > 400) return;
        double c = Math.Cos(a), q = Math.Sin(a);
        list.Add(new Spark { X = WheelView.C + r * c, Y = WheelView.C + r * q, Vx = -q * s + c * s * outward, Vy = c * s + q * s * outward, L = 1 });
    }

    // Seçilen dilimin dış kenarından dışa doğru bir demet.
    public void Burst(double a)
    {
        for (int n = 0; n < 22; n++) Add(a + (Rnd.NextDouble() - 0.5) * 0.75, 234, (Rnd.NextDouble() - 0.5) * 2.4, 2 + Rnd.NextDouble() * 2.5);
    }

    // n yeni kıvılcım r yarıçapındaki halkadan çıkar; hepsi bir adım ilerler.
    public void Step(int n, double r)
    {
        while (n-- > 0) Add(Rnd.NextDouble() * 6.283, r + Rnd.NextDouble() * 6, 1 + Rnd.NextDouble() * 2.8, 0.45);
        for (int i = list.Count - 1; i >= 0; i--)
        {
            Spark p = list[i];
            p.L -= 0.028;
            if (p.L <= 0) { list.RemoveAt(i); continue; }
            p.X += p.Vx;
            p.Y += p.Vy;
            p.Vy += 0.03;
            list[i] = p;
        }
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        foreach (Spark p in list)
            dc.DrawLine(pens[Math.Max(0, Math.Min(pens.Length - 1, (int)(p.L * pens.Length)))], new Point(p.X, p.Y), new Point(p.X - p.Vx * 3.2, p.Y - p.Vy * 3.2));
    }
}

// Tetik tuşuna basılınca imlecin altında açılan pencere. Tıklamaları kendisi almaz (click-through);
// tüm girdiler Hook'tan gelir, bu yüzden Live'dan odağı hiç çalmaz.
class Overlay : Window
{
    enum Mode { Closed, Held, Click }
    class Entry { public List<Node> Items; public DateTime At; public bool Pending; }

    readonly WheelView wheel = new WheelView(true);
    readonly ScaleTransform zoom = new ScaleTransform(1, 1, WheelView.C, WheelView.C);
    readonly Dictionary<string, Entry> cache = new Dictionary<string, Entry>();
    readonly int[] sub = new int[8], pre = new int[8];   // dilim başına seçili alt birim / preset; -1 = kendisi
    readonly Stopwatch clock = new Stopwatch();
    Mode mode;
    int hot = -1, cx, cy;       // cx, cy: tekerlek merkezi (ekran pikseli)
    double scale = 1;           // ekran ölçeği (150% = 1.5)
    string track = "";
    bool linked = true, firstFrame;
    SD.Bitmap shot;
    WriteableBitmap backdrop;
    public long OpenMs = -1;    // son açılışta tuştan ilk kareye geçen süre

    public Overlay()
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        Width = Height = WheelView.S;
        Left = Top = -20000;
        wheel.RenderTransform = zoom;
        Content = wheel;
        SourceInitialized += delegate
        {
            IntPtr h = new WindowInteropHelper(this).Handle;
            long ex = (long)Native.GetWindowLongPtr(h, Native.GWL_EXSTYLE);
            Native.SetWindowLongPtr(h, Native.GWL_EXSTYLE, (IntPtr)(ex | Native.WS_EX_TRANSPARENT | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE));
            scale = PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M11;
            int px = (int)Math.Round(WheelView.S * scale);
            shot = new SD.Bitmap(px, px, SD.Imaging.PixelFormat.Format32bppRgb);
            backdrop = new WriteableBitmap(px, px, 96 * scale, 96 * scale, PixelFormats.Bgr32, null);
            wheel.Backdrop.Source = backdrop;
        };
        Reload();
    }

    // İlk açılış takılmasın diye pencereyi ve bulanıklık shader'ını ekran dışında bir kere çalıştırır.
    public void Warm()
    {
        Show();
        Grab(0, 0);
        wheel.Open();   // ilk gerçek açılışta gölge/animasyon takılmasın
        Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() => { if (mode == Mode.Closed) { wheel.Stop(); Hide(); } }));
    }

    public void Reload()
    {
        wheel.SetSlots(App.Cfg.Slots);
        if (mode != Mode.Closed) Refresh();
    }

    // --- Hook'tan gelen olaylar ---

    public void TriggerDown()
    {
        if (mode == Mode.Click) { Dismiss(); return; }   // tıkla-seç modunda tuşa tekrar basmak kapatır
        if (mode != Mode.Closed) return;
        Native.POINT p;
        Native.GetCursorPos(out p);
        if (App.Cfg.SelectUnderCursor) Native.Click();
        OpenAt(p.X, p.Y, true);
    }

    // Tekerleği (x, y) ekran pikselinde açar.
    public void OpenAt(int x, int y, bool moveCursor)
    {
        clock.Restart();
        // Tekerlek ekrandan taşmasın: kenara yakınsa merkezi içeri al ve imleci oraya taşı.
        SD.Rectangle scr = WF.Screen.FromPoint(new SD.Point(x, y)).Bounds;
        int half = shot.Width / 2;
        cx = Math.Max(scr.Left + half, Math.Min(scr.Right - half, x));
        cy = Math.Max(scr.Top + half, Math.Min(scr.Bottom - half, y));
        if (moveCursor && (cx != x || cy != y)) Native.SetCursorPos(cx, cy);

        Grab(cx - half, cy - half);
        Left = (cx - half) / scale;
        Top = (cy - half) / scale;
        for (int i = 0; i < 8; i++) sub[i] = pre[i] = -1;
        hot = -1;
        wheel.SetHot(-1);
        mode = Mode.Held;
        firstFrame = true;
        Refresh();
        Show();
        wheel.Open();

        TimeSpan d = TimeSpan.FromMilliseconds(90);
        var grow = new DoubleAnimation(0.9, 1, d) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
        zoom.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
        zoom.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
        wheel.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, d));
        CompositionTarget.Rendering += Frame;

        App.Live.Send("ping", null, r =>
        {
            linked = r != null;
            if (r != null) track = LiveLink.Str(r, "track");
            if (mode != Mode.Closed) Refresh();
        }, 800);
    }

    public void TriggerUp()
    {
        if (mode != Mode.Held) return;
        if (hot >= 0) Commit();
        else if (clock.ElapsedMilliseconds < 300) { mode = Mode.Click; Refresh(); }   // kısa basış: açık kal, tıklayarak seç
        else Dismiss();
    }

    public void Click()
    {
        if (mode == Mode.Closed) return;
        if (hot >= 0) Commit(); else Dismiss();
    }

    public void Scroll(int dir, bool presetLevel)
    {
        if (mode != Mode.Closed) Cycle(presetLevel ? 2 : 1, dir);
    }

    public void Key(int vk)
    {
        if (mode == Mode.Closed) return;
        switch (vk)
        {
            case 0x1B: Dismiss(); break;         // Esc
            case 0x0D: Click(); break;           // Enter
            case 0x26: Cycle(1, -1); break;      // yukarı
            case 0x28: Cycle(1, 1); break;       // aşağı
            case 0x25: Cycle(2, -1); break;      // sol
            case 0x27: Cycle(2, 1); break;       // sağ
        }
    }

    public void Dismiss()
    {
        if (mode == Mode.Closed) return;
        mode = Mode.Closed;
        if (App.Hook != null) App.Hook.Open = false;
        CompositionTarget.Rendering -= Frame;
        wheel.Stop();
        Hide();
    }

    // --selftest: pencereyi göstermeden, gerçek ya da sahte Live'a karşı alt birim/preset gezinmesini dener.
    // 1. dilimde: kendisi -> ilk alt birim -> sonraki preset -> sonraki preset, sonra seçileni yükler.
    public void Probe(Action<List<string>> done)
    {
        var log = new List<string>();
        int step = 0;
        for (int i = 0; i < 8; i++) sub[i] = pre[i] = -1;
        mode = Mode.Held;
        hot = 0;
        Refresh();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        timer.Tick += delegate
        {
            if (step == 1) Cycle(1, 1);
            if (step >= 2) Cycle(2, 1);
            string top, main, hint;
            List<string> target = Resolve(out top, out main, out hint);
            log.Add(step + ": " + top + " | " + main + " | " + hint + " -> " + (target == null ? "(yok)" : string.Join("/", target)));
            if (++step < 4) return;
            timer.Stop();
            App.Live.Send("load", target, r =>
            {
                log.Add("load: " + (r == null ? "cevap yok" : LiveLink.Ok(r) ? "ok, kanal " + LiveLink.Str(r, "track") : LiveLink.Str(r, "err")));
                mode = Mode.Closed;
                hot = -1;
                done(log);
            });
        };
        timer.Start();
    }

    // --- iç işleyiş ---

    // Her karede imlecin açısından vurgulanan dilimi bulur.
    void Frame(object sender, EventArgs e)
    {
        if (firstFrame) { firstFrame = false; OpenMs = clock.ElapsedMilliseconds; App.Log("açılış: " + OpenMs + " ms"); }
        wheel.Tick();
        Native.POINT p;
        Native.GetCursorPos(out p);
        double dx = (p.X - cx) / scale, dy = (p.Y - cy) / scale;
        int h = WheelView.SlotAt(dx, dy);
        // Tıkla-seç modunda tekerleğin dışı "vazgeç" bölgesidir.
        if (mode == Mode.Click && dx * dx + dy * dy > (WheelView.RBACK + 30) * (WheelView.RBACK + 30)) h = -1;
        if (h >= 0 && App.Cfg.Slots[h].Empty) h = -1;
        if (h == hot) return;
        hot = h;
        wheel.SetHot(h);
        Refresh();
    }

    void Commit()
    {
        string top, main, hint;
        List<string> target = Resolve(out top, out main, out hint);
        Dismiss();
        if (target == null) return;
        App.Live.Send("load", target, r =>
        {
            if (r == null) App.Balloon("Live yanıt vermedi. Preferences > Link/Tempo/MIDI > Control Surface listesinde BangerWheel seçili mi?");
            else if (!LiveLink.Ok(r)) App.Balloon("Yüklenemedi: " + LiveLink.Str(r, "err"));
        }, 4000);
    }

    // Tekerlek/ok tuşu: level 1 = alt birimler, level 2 = presetler. Preset yoksa ikisi de alt birimlerde gezer.
    void Cycle(int level, int dir)
    {
        if (hot < 0) return;
        Slot s = App.Cfg.Slots[hot];
        List<Node> k1 = Level1(s);
        if (k1 == null || k1.Count == 0) return;
        int min = s.Loadable ? -1 : 0;
        int a = Math.Min(Math.Max(sub[hot], min), k1.Count - 1);
        List<Node> k2 = null;
        if (level == 2 && a >= 0 && k1[a].Kids)
        {
            k2 = KidsOf(Join(s.Path, k1[a].Name));
            if (k2 == null) return;   // presetler henüz Live'dan gelmedi; yanlışlıkla alt birimi kaydırma
        }
        if (k2 == null || k2.Count == 0)
        {
            sub[hot] = Wrap(a + dir, min, k1.Count - 1);
            pre[hot] = -1;
        }
        else
        {
            int min2 = k1[a].Loadable ? -1 : 0;
            pre[hot] = Wrap(Math.Min(Math.Max(pre[hot], min2), k2.Count - 1) + dir, min2, k2.Count - 1);
        }
        Refresh();
    }

    static int Wrap(int v, int min, int max) { return v > max ? min : v < min ? max : v; }

    static List<string> Join(List<string> path, string name)
    {
        return new List<string>(path) { name };
    }

    void Refresh()
    {
        Slot[] slots = App.Cfg.Slots;
        for (int i = 0; i < 8; i++)
        {
            List<Node> k = slots[i].Empty ? null : Level1(slots[i]);   // açılışta 8 dilimin alt birimlerini de ister
            wheel.SetKids(i, k != null && k.Count > 0);
        }
        string to = string.IsNullOrEmpty(track) ? "" : "→ " + track;
        if (hot < 0)
        {
            string main = !linked ? "Live bağlı değil" : mode == Mode.Click ? "Bir dilime tıkla" : to;
            wheel.SetCenter("BANGER WHEEL", main, mode == Mode.Click ? "Esc: kapat" : "", WheelView.Orange);
            return;
        }
        string top, name, hint;
        Resolve(out top, out name, out hint);
        wheel.SetCenter(top.Length > 0 ? top : to, name, hint, (Color)ColorConverter.ConvertFromString("#FFFFB060"));
    }

    // Vurgulu dilimde şu an seçili olan şeyi çözer: yüklenecek yol (yüklenemiyorsa null) ve merkezde yazacaklar.
    List<string> Resolve(out string top, out string main, out string hint)
    {
        Slot s = App.Cfg.Slots[hot];
        List<Node> k1 = Level1(s);
        int n1 = k1 == null ? 0 : k1.Count;
        top = "";
        main = s.Label;
        hint = n1 > 0 ? "↕ " + n1 + " alt birim" : "";
        int a = Math.Min(sub[hot], n1 - 1);
        if (a < 0 && !s.Loadable)
        {
            if (n1 == 0) { hint = "…"; return null; }   // klasör dilimi, içeriği henüz gelmedi
            a = 0;
        }
        if (a < 0) return s.Path;

        Node n = k1[a];
        List<string> path = s.Subs.Count > 0 ? s.Subs[a].Path : Join(s.Path, n.Name);
        List<Node> k2 = n.Kids ? KidsOf(path) : null;
        int n2 = k2 == null ? 0 : k2.Count;
        top = s.Label;
        main = n.Name;
        hint = "↕ " + (a + 1) + "/" + n1 + (n2 > 0 ? "    ↔ " + n2 + " preset" : "");
        int b = Math.Min(pre[hot], n2 - 1);
        if (b < 0 && !n.Loadable)
        {
            if (n2 == 0) { hint = "↕ " + (a + 1) + "/" + n1 + "    …"; return null; }
            b = 0;
        }
        if (b < 0) return path;

        top = s.Label + " › " + n.Name;
        main = k2[b].Name;
        hint = "↕ " + (a + 1) + "/" + n1 + "    ↔ " + (b + 1) + "/" + n2;
        return k2[b].Loadable ? Join(path, k2[b].Name) : null;
    }

    // Dilimin alt birimleri: config'te elle seçilmişse onlar, yoksa Live'daki klasör içeriği.
    List<Node> Level1(Slot s)
    {
        if (s.Subs.Count == 0) return KidsOf(s.Path);
        return s.Subs.ConvertAll(x => new Node { Name = x.Label, Loadable = true });
    }

    // Bir yolun altındaki öğeler. Önbellekten verir; yoksa ya da 60 sn'den eskiyse Live'dan ister (cevap gelince ekran yenilenir).
    List<Node> KidsOf(List<string> path)
    {
        string key = string.Join("\u001f", path);
        Entry en;
        if (!cache.TryGetValue(key, out en)) cache[key] = en = new Entry();
        if (!en.Pending && (DateTime.UtcNow - en.At).TotalSeconds > 60)
        {
            en.Pending = true;
            App.Live.Send("children", path, r =>
            {
                en.Pending = false;
                if (!LiveLink.Ok(r)) return;
                en.Items = LiveLink.Items(r);
                en.At = DateTime.UtcNow;
                if (mode != Mode.Closed) Refresh();
            });
        }
        return en.Items;
    }

    // Tekerleğin açılacağı bölgenin ekran görüntüsünü alır (buzlu cam arka planı için).
    void Grab(int left, int top)
    {
        using (SD.Graphics g = SD.Graphics.FromImage(shot))
            g.CopyFromScreen(left, top, 0, 0, shot.Size, SD.CopyPixelOperation.SourceCopy);
        SD.Imaging.BitmapData d = shot.LockBits(new SD.Rectangle(0, 0, shot.Width, shot.Height), SD.Imaging.ImageLockMode.ReadOnly, SD.Imaging.PixelFormat.Format32bppRgb);
        backdrop.WritePixels(new Int32Rect(0, 0, shot.Width, shot.Height), d.Scan0, d.Stride * shot.Height, d.Stride);
        shot.UnlockBits(d);
    }
}
