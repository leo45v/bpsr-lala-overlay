using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>What the details of one player show, copied out of the fight.</summary>
public sealed class DetailData
{
    public long Uuid; public string Name = ""; public int Class, Rank; public long Power, Season, Deaths, Damage, Heal, Taken; public bool Me; public double Dps, Share, Active, Seconds;
    public long Hits, Crits, Lucky, LuckyDamage, Misses, Max, Kills, TakenHits, TakenMax, TakenCrits, Blocks, Shield, Healed;
    public readonly List<(int Id, string Name, string Icon, long Damage, long Heal, long Hits, long Crits, long Lucky, long Max)> Skills = new();
    public readonly List<(string Name, long Amount)> Wounds = new();
    public readonly List<(string Icon, string Name, float T)> Casts = new();
    public readonly List<(string Icon, string Name, int Tier, long Damage, double Left)> Imagines = new();
    public double[] Series = Array.Empty<double>();

    public static DetailData Sample()
    {
        var d = new DetailData { Name = "Lala", Class = 1, Rank = 1, Power = 78410, Season = 4576, Me = true, Seconds = 222, Damage = 13_600_000, Dps = 61300, Share = .29, Active = .91, Hits = 1420, Crits = 610, Lucky = 380, LuckyDamage = 1_900_000, Max = 420_000, Kills = 3, Taken = 240_767, TakenHits = 51, TakenMax = 34_460, TakenCrits = 6, Blocks = 4, Shield = 18_200, Healed = 96_000, Deaths = 0 };
        var sk = new (string, long, long)[] { ("Divine Sickle", 4_200_000, 18), ("Moonstrike", 3_100_000, 160), ("Thundercut - Stage 1", 2_400_000, 619), ("Blade - Luck", 1_900_000, 0), ("Thunderstrike", 1_100_000, 186), ("Scythe Wheel", 900_000, 74) };
        int k = 0; foreach (var (n, dmg, hits) in sk) d.Skills.Add((k++, n, "", dmg, 0, hits, hits / 2, hits / 4, dmg / Math.Max(1, hits) * 2));
        d.Wounds.Add(("Polar Strike", 120_000)); d.Wounds.Add(("Dark Orb", 80_000)); d.Wounds.Add(("Black Hole", 40_767));
        d.Imagines.Add(("resonance_skill/skill_aoyi_skill_icon_100.png", "Stunt! Blaze Purge", 5, 820_000, 0)); d.Imagines.Add(("resonance_skill/skill_aoyi_skill_icon_018.png", "Arcane! Blazing Axe", 5, 640_000, 47));
        var r = new Random(4); d.Series = Enumerable.Range(0, 222).Select(i => 52000 + 18000 * Math.Sin(i / 9.0) + r.Next(-9000, 9000) + (i % 60 < 8 ? 40000 : 0)).ToArray();
        float tt = 0; for (int i = 0; i < 70; i++) { tt += i % 17 == 9 ? 6.5f : 1.6f + (float)r.NextDouble(); d.Casts.Add(("", sk[r.Next(sk.Length)].Item1, tt)); }
        return d;
    }
}

/// <summary>The details of one player, like the panel that opens on a row of game meters: numbers, skills, hits, a graph, defense and rotation.</summary>
public sealed class MeterDetail : Border
{
    public Action Closed;
    public int Tab;
    readonly StackPanel body = new();
    DetailData last;

    static Brush Hex(string h, double a = 1) { var c = Styles.Parse(h); c.A = (byte)(255 * a); var b = new SolidColorBrush(c); b.Freeze(); return b; }
    static TextBlock Txt(string s, double size, string color, FontWeight? w = null, TextAlignment al = TextAlignment.Left) => new() { Text = s, FontSize = size, Foreground = Hex(color), FontWeight = w ?? FontWeights.Normal, TextAlignment = al, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
    static string Pct(double v) => (v * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%";

    public MeterDetail()
    {
        Width = 440; CornerRadius = new CornerRadius(10); Background = Hex("#121418", .94); BorderBrush = Hex("#FFFFFF", .09); BorderThickness = new Thickness(1); Padding = new Thickness(14, 12, 14, 12);
        Child = body;
    }

    public void Set(DetailData d)
    {
        last = d; body.Children.Clear();
        if (d == null) return;
        var c = MeterPanel.ColorOf(d.Class); var cb = new SolidColorBrush(c); cb.Freeze();
        // Who: emblem, name in the class color, rank, class, power, deaths; and the close button.
        var head = new Grid(); head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); head.ColumnDefinitions.Add(new ColumnDefinition()); head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var em = App.Emblem(d.Class, cb, 30); em.Margin = new Thickness(0, 0, 10, 0); head.Children.Add(em);
        var who = new StackPanel(); Grid.SetColumn(who, 1);
        var line = new StackPanel { Orientation = Orientation.Horizontal };
        line.Children.Add(new TextBlock { Text = d.Name, FontSize = 17, FontWeight = FontWeights.Bold, Foreground = cb });
        if (d.Me) line.Children.Add(new Border { Background = Hex(Styles.Accent, .25), CornerRadius = new CornerRadius(3), Padding = new Thickness(5, 0, 5, 1), Margin = new Thickness(8, 3, 0, 0), VerticalAlignment = VerticalAlignment.Center, Child = Txt(T("YO", "ME"), 10, Styles.Accent, FontWeights.Bold) });
        who.Children.Add(line);
        string cls = App.Classes.FirstOrDefault(x => x.Id == d.Class).Name ?? "?";
        var sub = new TextBlock { FontSize = 11.5, Foreground = Hex(Styles.Soft) };
        sub.Inlines.Add($"#{d.Rank} · {cls}" + (d.Power > 0 ? $" · {T("Poder", "Score")} {d.Power:N0}" : "") + (d.Season > 0 ? $" · {T("Temporada", "Season")} {d.Season:N0}" : ""));
        if (d.Deaths > 0) sub.Inlines.Add(new System.Windows.Documents.Run($" · {T("MUERTES", "DEATHS")} {d.Deaths}") { Foreground = Hex("#EE6B6B"), FontWeight = FontWeights.Bold });
        who.Children.Add(sub); head.Children.Add(who);
        var x = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(5), Cursor = Cursors.Hand, Background = Brushes.Transparent, VerticalAlignment = VerticalAlignment.Top, Child = new TextBlock { Text = "\uE711", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 10, Foreground = Hex(Styles.Soft), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
        x.MouseEnter += (_, _) => x.Background = Hex("#2A2C31"); x.MouseLeave += (_, _) => x.Background = Brushes.Transparent; x.MouseLeftButtonUp += (_, e) => { Closed?.Invoke(); e.Handled = true; };
        Grid.SetColumn(x, 2); head.Children.Add(x);
        body.Children.Add(head);

        // Four numbers.
        var cards = new UniformGrid4(); cards.Margin = new Thickness(0, 12, 0, 10);
        foreach (var (n, v, col) in new[] { ("DPS", MeterLook.Short(d.Dps), Styles.Ink), (T("Daño", "Damage"), MeterLook.Short(d.Damage), Styles.Ink), (T("Aporte", "Share"), Pct(d.Share), Styles.Ink), (T("Activo", "Active"), Pct(d.Active), Styles.Ink) })
        {
            var s = new StackPanel(); s.Children.Add(Txt(n, 10.5, Styles.Soft)); s.Children.Add(Txt(v, 17, col, FontWeights.Bold));
            cards.Add(new Border { Child = s, Background = Hex("#FFFFFF", .045), CornerRadius = new CornerRadius(7), Padding = new Thickness(9, 6, 9, 7), Margin = new Thickness(0, 0, 6, 0) });
        }
        body.Children.Add(cards);

        // Tabs.
        var tabs = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        string[] names = { T("Habilidades", "Skills"), T("Gráfica", "Graph"), T("Golpes", "Hits"), T("Defensa", "Defense"), T("Rotación", "Rotation") };
        for (int i = 0; i < names.Length; i++)
        {
            int k = i; bool on = i == Tab;
            var t = new Border { Padding = new Thickness(0, 4, 0, 5), Margin = new Thickness(0, 0, 16, 0), BorderBrush = on ? Hex(Styles.Accent) : Brushes.Transparent, BorderThickness = new Thickness(0, 0, 0, 2), Cursor = Cursors.Hand, Background = Brushes.Transparent, Child = Txt(names[i], 12.5, on ? Styles.Ink : Styles.Soft, on ? FontWeights.SemiBold : FontWeights.Normal) };
            t.MouseLeftButtonUp += (_, e) => { Tab = k; Set(last); e.Handled = true; };
            tabs.Children.Add(t);
        }
        body.Children.Add(tabs);
        var content = new StackPanel();
        body.Children.Add(new ScrollViewer { Content = content, MaxHeight = 330, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false });
        switch (Tab)
        {
            case 0: Skills(content, d); break;
            case 1: content.Children.Add(Txt(T($"DPS en pelea {MeterLook.Short(d.Dps)} · DPS activo {MeterLook.Short(d.Damage / Math.Max(1, d.Active * d.Seconds))}", $"Fight DPS {MeterLook.Short(d.Dps)} · active DPS {MeterLook.Short(d.Damage / Math.Max(1, d.Active * d.Seconds))}"), 11.5, Styles.Soft)); content.Children.Add(new DpsGraph(d.Series, c) { Height = 170, Margin = new Thickness(0, 4, 0, 4) }); Imagines(content, d); break;
            case 2: Hits(content, d); break;
            case 3: Defense(content, d); break;
            default: Rotation(content, d); break;
        }
    }

    static Grid Row(params (UIElement E, double W)[] cols)
    {
        var g = new Grid();
        foreach (var (e, w) in cols) { g.ColumnDefinitions.Add(new ColumnDefinition { Width = w == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(w) }); Grid.SetColumn(e, g.Children.Count); g.Children.Add(e); }
        return g;
    }
    static UIElement Icon(string icon, string name, double size)
    {
        var g = new Grid { Width = size, Height = size, Margin = new Thickness(0, 0, 7, 0) };
        g.Children.Add(new Border { Background = Hex("#2A2C31"), CornerRadius = new CornerRadius(4) });
        g.Children.Add(Txt(string.Concat(name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(w => char.ToUpperInvariant(w[0]))), size * .38, Styles.Soft, FontWeights.Bold, TextAlignment.Center));
        if (IconStore.Get(icon) is { } pic) g.Children.Add(new Image { Source = pic, Stretch = Stretch.UniformToFill, Clip = new RectangleGeometry(new Rect(0, 0, size, size), 4, 4) });
        return g;
    }

    void Skills(StackPanel p, DetailData d)
    {
        p.Children.Add(Row((Txt(T("Habilidad", "Skill"), 10.5, Styles.Soft), 0), (Txt(T("Daño", "Damage"), 10.5, Styles.Soft, al: TextAlignment.Right), 64), (Txt("DPS", 10.5, Styles.Soft, al: TextAlignment.Right), 56), (Txt(T("Crítico", "Crit"), 10.5, Styles.Soft, al: TextAlignment.Right), 50)));
        long top = Math.Max(1, d.Skills.Count > 0 ? d.Skills.Max(s => Math.Max(s.Damage, s.Heal)) : 1);
        foreach (var s in d.Skills)
        {
            long v = s.Damage > 0 ? s.Damage : s.Heal;
            var name = new StackPanel { Orientation = Orientation.Horizontal }; name.Children.Add(Icon(s.Icon, s.Name, 22)); name.Children.Add(Txt(s.Name, 12, s.Damage > 0 ? Styles.Ink : "#5BE08A"));
            var r = Row((name, 0), (Txt(MeterLook.Short(v), 12, Styles.Ink, FontWeights.SemiBold, TextAlignment.Right), 64), (Txt(MeterLook.Short(v / Math.Max(1, d.Seconds)), 12, Styles.Soft, al: TextAlignment.Right), 56), (Txt(s.Hits > 0 ? Pct((double)s.Crits / s.Hits) : "-", 12, Styles.Soft, al: TextAlignment.Right), 50));
            var bar = new Border { Background = Hex(s.Damage > 0 ? Styles.Accent : "#5BE08A", .16), CornerRadius = new CornerRadius(4), HorizontalAlignment = HorizontalAlignment.Left };
            var cell = new Grid { Margin = new Thickness(0, 2, 0, 0), Height = 28 };
            cell.Children.Add(bar); cell.Children.Add(r); r.Margin = new Thickness(3, 0, 6, 0);
            cell.SizeChanged += (_, e) => bar.Width = e.NewSize.Width * v / top;
            cell.ToolTip = $"{s.Name}\n{T("Golpes", "Hits")}: {s.Hits}   {T("Suerte", "Lucky")}: {(s.Hits > 0 ? Pct((double)s.Lucky / s.Hits) : "-")}   {T("Máximo", "Max")}: {MeterLook.Short(s.Max)}";
            p.Children.Add(cell);
        }
    }

    void Imagines(StackPanel p, DetailData d)
    {
        if (d.Imagines.Count == 0) return;
        p.Children.Add(Txt(T("IMAGINES", "IMAGINES"), 10.5, Styles.Soft, FontWeights.SemiBold)); 
        foreach (var im in d.Imagines)
        {
            var name = new StackPanel { Orientation = Orientation.Horizontal };
            var ic = new Grid { Margin = new Thickness(0, 0, 7, 0) }; var pic = Icon(im.Icon, im.Name, 26); ((FrameworkElement)pic).Margin = new Thickness(0); ic.Children.Add(pic);
            if (im.Tier > 0) ic.Children.Add(new Border { Background = Hex("#F2C230"), CornerRadius = new CornerRadius(2), Padding = new Thickness(3, 0, 3, 0), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, -3, -3), Child = Txt(im.Tier.ToString(), 10, "#1A1300", FontWeights.Bold) });
            name.Children.Add(ic); name.Children.Add(Txt(im.Name, 12, Styles.Ink));
            p.Children.Add(Row((name, 0), (Txt(MeterLook.Short(im.Damage), 12, Styles.Ink, FontWeights.SemiBold, TextAlignment.Right), 64), (Txt(im.Left > 0 ? $"{Math.Ceiling(im.Left):0} s" : T("lista", "ready"), 12, im.Left > 0 ? Styles.Soft : "#5BE08A", al: TextAlignment.Right), 70)));
            ((FrameworkElement)p.Children[^1]).Margin = new Thickness(0, 4, 0, 0);
        }
    }

    static void Bars(StackPanel p, (string Name, double Value, string Color)[] bars)
    {
        foreach (var (n, v, col) in bars)
        {
            var cell = new Grid { Height = 24, Margin = new Thickness(0, 0, 0, 3) };
            var bar = new Border { Background = Hex(col, .55), CornerRadius = new CornerRadius(3), HorizontalAlignment = HorizontalAlignment.Left };
            cell.Children.Add(new Border { Background = Hex("#FFFFFF", .04), CornerRadius = new CornerRadius(3) }); cell.Children.Add(bar);
            var r = Row((Txt(n, 12, Styles.Ink), 0), (Txt(Pct(v), 12, Styles.Ink, FontWeights.SemiBold, TextAlignment.Right), 60)); r.Margin = new Thickness(7, 0, 7, 0); cell.Children.Add(r);
            cell.SizeChanged += (_, e) => bar.Width = e.NewSize.Width * Math.Clamp(v, 0, 1);
            p.Children.Add(cell);
        }
    }
    static void Pairs(StackPanel p, (string Name, string Value)[] items)
    {
        var g = new Grid { Margin = new Thickness(0, 8, 0, 0) }; g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) }); g.ColumnDefinitions.Add(new ColumnDefinition());
        for (int i = 0; i < items.Length; i++)
        {
            if (i % 2 == 0) g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(22) });
            var r = Row((Txt(items[i].Name, 11.5, Styles.Soft), 0), (Txt(items[i].Value, 11.5, Styles.Ink, FontWeights.SemiBold, TextAlignment.Right), 90));
            Grid.SetRow(r, i / 2); Grid.SetColumn(r, i % 2 * 2); g.Children.Add(r);
        }
        p.Children.Add(g);
    }

    void Hits(StackPanel p, DetailData d)
    {
        double h = Math.Max(1, d.Hits);
        Bars(p, new[] { (T("Crítico", "Critical"), d.Crits / h, "#4A9BE8"), (T("Suerte", "Lucky"), d.Lucky / h, "#3CCB94"), (T("Fallados", "Missed"), d.Misses / h, "#EE6B6B") });
        Pairs(p, new[] { (T("Golpes", "Hits"), d.Hits.ToString("N0")), (T("Golpe máximo", "Biggest hit"), MeterLook.Short(d.Max)), (T("Daño de suerte", "Lucky damage"), MeterLook.Short(d.LuckyDamage)), (T("Enemigos derrotados", "Kills"), d.Kills.ToString()), (T("Curación hecha", "Healing done"), MeterLook.Short(d.Heal)), (T("Tiempo activo", "Active time"), MeterLook.Clock(d.Active * d.Seconds)) });
    }

    void Defense(StackPanel p, DetailData d)
    {
        var top = new UniformGrid4(2);
        foreach (var (n, v, col) in new[] { (T("Daño recibido", "Damage taken"), d.Taken.ToString("N0"), Styles.Ink), (T("Golpe más alto recibido", "Biggest hit taken"), d.TakenMax.ToString("N0"), Styles.Ink), (T("Escudo absorbido", "Shield absorbed"), d.Shield.ToString("N0"), "#4A9BE8"), (T("Curación recibida", "Healing received"), d.Healed.ToString("N0"), "#5BE08A") })
        {
            var s = new StackPanel(); s.Children.Add(Txt(n, 10.5, Styles.Soft)); s.Children.Add(Txt(v, 15, col, FontWeights.Bold));
            top.Add(new Border { Child = s, Background = Hex("#FFFFFF", .045), CornerRadius = new CornerRadius(7), Padding = new Thickness(9, 6, 9, 7), Margin = new Thickness(0, 0, 6, 6) });
        }
        p.Children.Add(top);
        Pairs(p, new[] { (T("Golpes recibidos", "Hits taken"), d.TakenHits.ToString()), (T("Críticos recibidos", "Crits taken"), $"{d.TakenCrits} · {(d.TakenHits > 0 ? Pct((double)d.TakenCrits / d.TakenHits) : "0%")}"), (T("Bloqueados", "Blocked"), d.Blocks.ToString()), (T("Muertes", "Deaths"), d.Deaths.ToString()) });
        if (d.Wounds.Count == 0) return;
        p.Children.Add(new TextBlock { Text = T("DAÑO RECIBIDO", "DAMAGE TAKEN"), FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = Hex(Styles.Soft), Margin = new Thickness(0, 10, 0, 4) });
        long most = Math.Max(1, d.Wounds.Max(w => w.Amount));
        Bars(p, d.Wounds.Select(w => ($"{w.Name}  ·  {MeterLook.Short(w.Amount)}", (double)w.Amount / most, "#B3343F")).ToArray());
    }

    void Rotation(StackPanel p, DetailData d)
    {
        var w = new WrapPanel();
        // Between uses, the dead time: more than 2 s without using anything shows as a gray block with the seconds lost.
        double lost = 0; float prev = -1;
        foreach (var c in d.Casts)
        {
            if (prev >= 0 && c.T - prev > 2)
            {
                double gap = c.T - prev - 1; lost += gap;
                w.Children.Add(new Border { Height = 28, MinWidth = 28, Margin = new Thickness(0, 0, 4, 4), Padding = new Thickness(5, 0, 5, 0), CornerRadius = new CornerRadius(4), Background = Hex("#EE6B6B", .14), BorderBrush = Hex("#EE6B6B", .45), BorderThickness = new Thickness(1), ToolTip = T("Tiempo sin usar nada", "Time without using anything"), Child = Txt($"+{gap:0.0}s", 10.5, "#EE9B9B", FontWeights.SemiBold, TextAlignment.Center) });
            }
            prev = c.T;
            var i = Icon(c.Icon, c.Name, 28); ((FrameworkElement)i).Margin = new Thickness(0, 0, 4, 4); ((FrameworkElement)i).ToolTip = $"{MeterLook.Clock(c.T)}  {c.Name}"; w.Children.Add(i);
        }
        if (d.Casts.Count > 0) p.Children.Add(new TextBlock { Text = T($"{d.Casts.Count} usos · tiempo muerto {MeterLook.Clock(lost)} ({lost / Math.Max(1, d.Seconds) * 100:0}%)", $"{d.Casts.Count} uses · dead time {MeterLook.Clock(lost)} ({lost / Math.Max(1, d.Seconds) * 100:0}%)"), FontSize = 11.5, Foreground = Hex(Styles.Soft), Margin = new Thickness(0, 0, 0, 6) });
        if (d.Casts.Count == 0) w.Children.Add(Txt(T("Sin usos todavía", "No uses yet"), 12, Styles.Soft));
        p.Children.Add(w);
    }
}

/// <summary>A row of equal cells (four by default).</summary>
public sealed class UniformGrid4 : System.Windows.Controls.Primitives.UniformGrid
{
    public UniformGrid4(int columns = 4) { Columns = columns; }
    public void Add(UIElement e) => Children.Add(e);
}

/// <summary>The DPS second by second (an average of 5 s), with the average as a line.</summary>
public sealed class DpsGraph : FrameworkElement
{
    readonly double[] series; readonly Color color;
    public DpsGraph(double[] perSecond, Color c) { color = c; series = Smooth(perSecond, 5); }
    static double[] Smooth(double[] s, int w)
    {
        var r = new double[s.Length]; double sum = 0;
        for (int i = 0; i < s.Length; i++) { sum += s[i]; if (i >= w) sum -= s[i - w]; r[i] = sum / Math.Min(i + 1, w); }
        return r;
    }
    protected override void OnRender(DrawingContext d)
    {
        double w = ActualWidth, h = ActualHeight, left = 38, bottom = 16;
        var soft = new SolidColorBrush(Styles.Parse(Styles.Soft)); soft.Freeze();
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        FormattedText T(string s) => new(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 9.5, soft, dpi);
        if (series.Length < 2) { d.DrawText(T(LalaOverlay.Language.T("Sin datos todavía", "No data yet")), new Point(left, h / 2)); return; }
        double max = Math.Max(1, series.Max()) * 1.1, avg = series.Average();
        var grid = new Pen(new SolidColorBrush(Color.FromArgb(22, 255, 255, 255)), 1); grid.Freeze();
        for (int i = 0; i <= 3; i++)
        {
            double y = (h - bottom) * i / 3;
            d.DrawLine(grid, new Point(left, y), new Point(w, y));
            var t = T(MeterLook.Short(max * (3 - i) / 3)); d.DrawText(t, new Point(left - t.Width - 4, Math.Max(0, y - t.Height / 2)));
        }
        double X(int i) => left + (w - left) * i / (series.Length - 1);
        double Y(double v) => (h - bottom) * (1 - v / max);
        var line = new StreamGeometry(); var area = new StreamGeometry();
        using (var g = line.Open()) { g.BeginFigure(new Point(X(0), Y(series[0])), false, false); for (int i = 1; i < series.Length; i++) g.LineTo(new Point(X(i), Y(series[i])), true, true); }
        using (var g = area.Open()) { g.BeginFigure(new Point(X(0), h - bottom), true, true); for (int i = 0; i < series.Length; i++) g.LineTo(new Point(X(i), Y(series[i])), true, true); g.LineTo(new Point(X(series.Length - 1), h - bottom), true, true); }
        line.Freeze(); area.Freeze();
        var fill = new LinearGradientBrush(Color.FromArgb(110, color.R, color.G, color.B), Color.FromArgb(10, color.R, color.G, color.B), 90); fill.Freeze();
        d.DrawGeometry(fill, null, area);
        d.DrawGeometry(null, new Pen(new SolidColorBrush(color), 1.6), line);
        var dash = new Pen(new SolidColorBrush(Styles.Parse(Styles.Accent)), 1) { DashStyle = DashStyles.Dash }; dash.Freeze();
        d.DrawLine(dash, new Point(left, Y(avg)), new Point(w, Y(avg)));
        var a = T(LalaOverlay.Language.T("promedio ", "average ") + MeterLook.Short(avg)); d.DrawText(a, new Point(w - a.Width, Math.Max(0, Y(avg) - a.Height - 1)));
        for (int i = 0; i <= 4; i++) { int s = (series.Length - 1) * i / 4; var t = T(MeterLook.Clock(s)); d.DrawText(t, new Point(Math.Min(w - t.Width, Math.Max(left, X(s) - t.Width / 2)), h - bottom + 2)); }
    }
}
