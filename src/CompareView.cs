using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static LalaOverlay.Language;
using static LalaOverlay.MeterDetail;

namespace LalaOverlay;

/// <summary>Somebody who can be compared: who they are and how to copy their details out of the fight.</summary>
public sealed record Rival(long Key, string Name, int Class, long Damage, bool Me, Func<Meter, DetailData> Build);

/// <summary>
/// Several players of the same fight (or of the same dummy test) side by side, with the look of the details of one player.
/// With two it also says where the difference comes from. The skills are only compared between players of the same class.
/// </summary>
public sealed class CompareView : Border
{
    public const int Most = 5;
    /// <summary>One color per player, not per class: those compared are often of the same one.</summary>
    static readonly string[] Colors = { "#4A9BE8", "#FF9F45", "#E86BB8", "#43C7B5", "#C9A7FF" };
    const string Good = "#5BE08A", Bad = "#EE6B6B";
    public enum Page { Summary, Difference, Skills, Graph, Lost, Rotation, Buffs }

    public Action Closed; public Action<long> Toggled; public Action SameClass; public Action<long> Opened;
    public Page Tab; public int Measure, OpenSkill; public bool Adding;
    readonly CompareGraph graph = new(); readonly StackPanel body = new(); ScrollViewer scroller; Page scrolledTab = (Page)(-1);
    List<DetailData> who = new(); List<long> keys = new(); List<Rival> all = new(); string about = "";
    Loss[] losses;

    public CompareView() { Background = Hex("#121418"); Padding = new Thickness(14, 12, 14, 12); }
    public int Count => who.Count;
    public IReadOnlyList<DetailData> Players => who;
    /// <summary>Everybody of the same class: only then is it fair to go skill by skill.</summary>
    public bool Alike => who.Count > 0 && who.All(d => d.Class == who[0].Class);

    public void Set(List<DetailData> players, List<long> picked, List<Rival> rivals, string title) { who = players; keys = picked; all = rivals; about = title; losses = null; Draw(); }
    static double Rate(double v, DetailData d) => v / Math.Max(1, d.Seconds);
    Loss[] Losses => losses ??= who.Select(d => { try { return LossOf(d); } catch { return null; } }).ToArray();
    static FrameworkElement With(FrameworkElement e, double l, double t, double r, double b) { e.Margin = new Thickness(l, t, r, b); return e; }
    static TextBlock Num(string s, double size, string color, bool strong = false) => Txt(s, size, color, strong ? FontWeights.SemiBold : null, TextAlignment.Right);
    static TextBlock Wrapped(string s, double size, string color) { var t = Txt(s, size, color); t.TextWrapping = TextWrapping.Wrap; t.TextTrimming = TextTrimming.None; return t; }
    static TextBlock Title(string s) => (TextBlock)With(Txt(s.ToUpperInvariant(), 10.5, Styles.Soft, FontWeights.SemiBold), 0, 10, 0, 5);
    static Border Dot(string color, double size = 8) => new() { Width = size, Height = size, CornerRadius = new CornerRadius(size / 2), Background = Hex(color), VerticalAlignment = VerticalAlignment.Center };

    IEnumerable<(Page P, string Name)> Pages()
    {
        yield return (Page.Summary, T("Resumen", "Summary"));
        if (Alike && who.Count == 2) yield return (Page.Difference, T("Por qué ganó", "Why they won"));
        if (Alike && who.Count > 1) yield return (Page.Skills, T("Habilidades", "Skills"));
        yield return (Page.Graph, T("Gráfica", "Graph"));
        if (Losses.Any(x => x != null)) yield return (Page.Lost, T("Daño perdido", "Damage lost"));
        if (Alike && who.Any(d => d.Casts.Count > 0)) yield return (Page.Rotation, T("Rotación", "Rotation"));
        if (Alike && who.Any(d => d.Buffs is { Watched: > 0 })) yield return (Page.Buffs, "Buffs");
    }

    void Draw()
    {
        double keep = scroller != null && Tab == scrolledTab ? scroller.VerticalOffset : 0;
        body.Children.Clear(); if (who.Count == 0) return;
        body.Children.Add(Head()); body.Children.Add(Pickers());
        var pages = Pages().ToList(); if (pages.All(x => x.P != Tab)) Tab = Page.Summary;
        var tabs = new WrapPanel { Margin = new Thickness(0, 4, 0, 8) };
        foreach (var (page, name) in pages)
        {
            bool on = page == Tab;
            var t = new Border { Tag = page, Padding = new Thickness(0, 4, 0, 5), Margin = new Thickness(0, 0, 16, 0), BorderBrush = on ? Hex(Styles.Accent) : Brushes.Transparent, BorderThickness = new Thickness(0, 0, 0, 2), Cursor = Cursors.Hand, Background = Brushes.Transparent, Child = Txt(name, 12.5, on ? Styles.Ink : Styles.Soft, on ? FontWeights.SemiBold : FontWeights.Normal) };
            t.MouseLeftButtonUp += (_, e) => { e.Handled = true; Tab = page; Draw(); }; tabs.Children.Add(t);
        }
        body.Children.Add(tabs);
        var content = new StackPanel { Margin = new Thickness(0, 0, 6, 0) };
        scroller = new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        if (body.Parent is Grid old) old.Children.Remove(body);
        var frame = new Grid(); frame.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); frame.RowDefinitions.Add(new RowDefinition());
        frame.Children.Add(body); Grid.SetRow(scroller, 1); frame.Children.Add(scroller); Child = frame;
        scrolledTab = Tab; if (keep > 0) { var sv = scroller; sv.Loaded += (_, _) => sv.ScrollToVerticalOffset(keep); }
        switch (Tab)
        {
            case Page.Difference: Difference(content); break;
            case Page.Skills: Skills(content); break;
            case Page.Graph: Graph(content); break;
            case Page.Lost: Lost(content); break;
            case Page.Rotation: Rotation(content); break;
            case Page.Buffs: Buffs(content); break;
            default: Summary(content); break;
        }
    }

    UIElement Head()
    {
        var x = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(5), Cursor = Cursors.Hand, Background = Brushes.Transparent, VerticalAlignment = VerticalAlignment.Top, Child = new TextBlock { Text = "\uE711", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 10, Foreground = Hex(Styles.Soft), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
        x.MouseEnter += (_, _) => x.Background = Hex("#2A2C31"); x.MouseLeave += (_, _) => x.Background = Brushes.Transparent; x.MouseLeftButtonDown += (_, e) => { e.Handled = true; Closed?.Invoke(); };
        var s = new StackPanel(); s.Children.Add(Txt(T("Comparar", "Compare"), 17, Styles.Ink, FontWeights.Bold));
        string cls = Alike ? App.Classes.FirstOrDefault(c => c.Id == who[0].Class).Name ?? "?" : T("clases distintas: solo totales", "different classes: totals only");
        s.Children.Add(Txt(string.Join(" · ", new[] { about, T($"{who.Count} personas", $"{who.Count} players"), cls }.Where(t => !string.IsNullOrEmpty(t))), 11.5, Styles.Soft));
        return Row((s, 0), (x, 24));
    }

    static Border Pill(UIElement child, bool on, string color, string tip, Action click)
    {
        var b = new Border { Child = child, CornerRadius = new CornerRadius(6), Padding = new Thickness(9, 3, 9, 4), Margin = new Thickness(0, 0, 5, 5), Cursor = Cursors.Hand, ToolTip = tip, Background = on ? Hex(color, .22) : Hex("#FFFFFF", .047), BorderThickness = new Thickness(1), BorderBrush = on ? Hex(color) : Hex("#FFFFFF", .08) };
        b.MouseLeftButtonDown += (_, e) => e.Handled = true; b.MouseLeftButtonUp += (_, e) => { e.Handled = true; click(); }; return b;
    }
    static Border Pill(string text, bool on, string tip, Action click) => Pill(Txt(text, 11.5, on ? Styles.Ink : Styles.Soft), on, Styles.Accent, tip, click);

    /// <summary>Who is being compared, each with its color; and, when asked, who else can be.</summary>
    UIElement Pickers()
    {
        var box = new StackPanel { Margin = new Thickness(0, 11, 0, 0) }; var row = new WrapPanel(); box.Children.Add(row);
        UIElement Name(string n, int cls, string color, string sign)
        {
            var s = new StackPanel { Orientation = Orientation.Horizontal }; if (color != null) s.Children.Add(With(Dot(color), 0, 1, 6, 0));
            var em = App.Emblem(cls, new SolidColorBrush(MeterPanel.ColorOf(cls)), 14); s.Children.Add(With(em, 0, 0, 5, 0)); s.Children.Add(Txt(n == "" ? "?" : n, 11.5, color != null ? Styles.Ink : Styles.Soft));
            if (sign != "") s.Children.Add(With(Txt(sign, 10.5, Styles.Soft), 7, 0, 0, 0)); return s;
        }
        for (int i = 0; i < who.Count; i++)
        {
            long k = keys[i]; bool can = who.Count > 2;
            row.Children.Add(Pill(Name(who[i].Name, who[i].Class, Colors[i], can ? "✕" : ""), true, Colors[i], can ? T("Quitar", "Remove") : T("Hacen falta dos", "Two are needed"), () => { if (can) Toggled?.Invoke(k); }));
        }
        var rest = all.Where(r => !keys.Contains(r.Key)).ToList(); if (rest.Count == 0) return box;
        int cls = who[0].Class; var alike = all.Where(r => r.Class == cls).ToList();
        if (alike.Count > 1 && !(Alike && who.Count >= Math.Min(Most, alike.Count))) row.Children.Add(Pill(T("Misma clase", "Same class"), false, T("Comparar solo a los de su misma clase", "Compare only those of the same class"), () => SameClass?.Invoke()));
        row.Children.Add(Pill(Adding ? T("Listo", "Done") : T("+ Agregar", "+ Add"), Adding, T($"Hasta {Most} personas", $"Up to {Most} players"), () => { Adding = !Adding; Draw(); }));
        if (!Adding) return box;
        var more = new WrapPanel(); box.Children.Add(more); bool full = who.Count >= Most;
        foreach (var r in rest.OrderBy(r => r.Class == cls ? 0 : 1).ThenByDescending(r => r.Damage)) { var b = Pill(Name(r.Name, r.Class, null, MeterLook.Short(r.Damage)), false, Styles.Accent, full ? T($"Quita a alguien antes: son {Most} como máximo", $"Remove somebody first: {Most} at most") : T("Agregar", "Add"), () => { if (!full) Toggled?.Invoke(r.Key); }); b.Opacity = full ? .45 : 1; more.Children.Add(b); }
        return box;
    }

    /// <summary>A grid of as many equal columns as players.</summary>
    Grid Columns(Func<int, UIElement> cell)
    {
        var g = new Grid(); for (int i = 0; i < who.Count; i++) { g.ColumnDefinitions.Add(new ColumnDefinition()); var e = cell(i); Grid.SetColumn(e, i); g.Children.Add(e); }
        return g;
    }
    double Side => who.Count switch { 2 => 150, 3 => 128, 4 => 110, _ => 98 };
    Grid Line(UIElement name, Func<int, UIElement> cell) => Row(new[] { (name, 0d) }.Concat(Enumerable.Range(0, who.Count).Select(i => (cell(i), Side))).ToArray());
    UIElement Names() => With(Line(new Border(), i => { var s = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }; s.Children.Add(With(Dot(Colors[i], 7), 0, 1, 5, 0)); var n = Txt(who[i].Name, 11.5, Styles.Ink, FontWeights.SemiBold); n.MaxWidth = Side - 22; s.Children.Add(n); return s; }), 3, 0, 6, 3);

    /// <summary>One line of numbers: the best in green; the others say how far they are.</summary>
    Grid Numbers(UIElement name, double[] v, Func<double, string> say, bool less = false, bool gap = true, bool striped = false)
    {
        var known = v.Where(x => !double.IsNaN(x)).ToArray(); double best = known.Length == 0 ? 0 : less ? known.Min() : known.Max(); bool same = known.Length < 2 || known.All(x => Math.Abs(x - best) < 1e-9);
        var l = Line(name, i =>
        {
            if (double.IsNaN(v[i])) return Num("–", 12, Styles.Soft);
            bool top = !same && Math.Abs(v[i] - best) < 1e-9; var s = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            if (gap && !same && !top && best > 0) s.Children.Add(With(Txt(less ? $"+{(v[i] / best - 1) * 100:0}%" : $"−{(1 - v[i] / best) * 100:0}%", 10.5, "#EE9B9B"), 0, 1, 7, 0));
            s.Children.Add(Txt(say(v[i]), 12, top ? Good : Styles.Ink, top ? FontWeights.Bold : FontWeights.Normal)); return s;
        });
        l.Margin = new Thickness(3, 0, 6, 0); l.Height = 26; if (striped) l.Background = Hex("#FFFFFF", .03); return l;
    }

    // ---- Summary ----
    void Summary(StackPanel p)
    {
        double best = who.Max(d => d.Dps), low = who.Min(d => d.Dps);
        if (who.Count == 2) p.Children.Add(Verdict());
        p.Children.Add(Columns(i =>
        {
            var d = who[i]; var s = new StackPanel(); bool first = d.Dps >= best;
            var top = new StackPanel { Orientation = Orientation.Horizontal }; top.Children.Add(With(App.Emblem(d.Class, new SolidColorBrush(MeterPanel.ColorOf(d.Class)), 18), 0, 0, 6, 0)); var n = Txt(d.Name, 13, Styles.Ink, FontWeights.SemiBold); n.MaxWidth = who.Count > 3 ? 84 : 150; top.Children.Add(n);
            if (d.Me) top.Children.Add(new Border { Background = Hex(Styles.Accent, .25), CornerRadius = new CornerRadius(3), Padding = new Thickness(4, 0, 4, 1), Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Child = Txt(T("YO", "ME"), 9, Styles.Accent, FontWeights.Bold) });
            s.Children.Add(top); s.Children.Add(With(Txt("DPS", 10.5, Styles.Soft), 0, 6, 0, 0)); s.Children.Add(Txt(MeterLook.Short(d.Dps), 20, first ? Good : Styles.Ink, FontWeights.Bold));
            s.Children.Add(Txt(first ? low < best ? T("El más alto", "The highest") : T("Iguales", "Even") : $"−{MeterLook.Short(best - d.Dps)}  ·  −{(1 - d.Dps / best) * 100:0.0}%", 11, first ? Styles.Soft : "#EE9B9B"));
            var track = new Grid { Height = 5, Margin = new Thickness(0, 7, 0, 7) }; track.Children.Add(new Border { Background = Hex("#FFFFFF", .07), CornerRadius = new CornerRadius(2.5) }); var fill = new Border { Background = Hex(Colors[i]), CornerRadius = new CornerRadius(2.5), HorizontalAlignment = HorizontalAlignment.Left }; track.Children.Add(fill); track.SizeChanged += (_, e) => fill.Width = Math.Max(3, e.NewSize.Width * d.Dps / Math.Max(1, best)); s.Children.Add(track);
            void Fact(string name, string value, string color = null) => s.Children.Add(With(Row((Txt(name, 11, Styles.Soft), 0), (Num(value, 11.5, color ?? Styles.Ink, true), who.Count > 3 ? 56 : 74)), 0, 1, 0, 0));
            Fact(T("Daño", "Damage"), MeterLook.Short(d.Damage)); Fact(T("Activo", "Active"), (d.Foe != "" && d.Hits == 0 ? "–" : Pct(d.Active)));
            if (Losses[i] is { } l) { long gone = l.Total; Fact(T("Perdido", "Lost"), gone == 0 ? "0" : "−" + MeterLook.Short(gone), gone == 0 ? Good : Bad); Fact(T("Sin perder", "None lost"), MeterLook.Short(d.Dps + Rate(gone, d)) ); }
            else if (Losses.Any(q => q != null)) { Fact(T("Perdido", "Lost"), "–"); Fact(T("Sin perder", "None lost"), "–"); }
            var card = new Border { Child = s, Background = Hex("#FFFFFF", .045), CornerRadius = new CornerRadius(7), Padding = new Thickness(10, 8, 10, 9), Margin = new Thickness(0, 0, i == who.Count - 1 ? 0 : 6, 0), BorderThickness = new Thickness(0, 2, 0, 0), BorderBrush = Hex(Colors[i]), Cursor = Cursors.Hand, ToolTip = T("Abrir su detalle", "Open their details") };
            long key = keys[i]; card.MouseLeftButtonUp += (_, e) => { e.Handled = true; Opened?.Invoke(key); }; return card;
        }));
        p.Children.Add(Title(T("Frente a frente", "Head to head"))); p.Children.Add(Names());
        int k = 0; void Put(string name, Func<DetailData, double> f, Func<double, string> say, bool less = false, bool gap = true) { var v = who.Select(f).ToArray(); if (v.All(x => double.IsNaN(x) || x == 0)) return; p.Children.Add(Numbers(Txt(name, 12, Styles.Ink), v, say, less, gap, k++ % 2 == 0)); }
        string Pc(double v) => Pct(v); string N(double v) => v.ToString("N0", CultureInfo.InvariantCulture);
        Put(T("Daño", "Damage"), d => d.Damage, MeterLook.Short); Put(T("Golpes", "Hits"), d => Struck(d) == 0 ? double.NaN : Struck(d), N); Put(T("Daño por golpe", "Damage per hit"), d => Struck(d) == 0 ? double.NaN : (double)d.Damage / Math.Max(1, Struck(d)), MeterLook.Short); Put(T("Golpe más fuerte", "Strongest hit"), d => d.Max == 0 ? double.NaN : d.Max, MeterLook.Short);
        Put(T("Crítico", "Crit"), d => d.Hits > 0 ? (double)d.Crits / d.Hits : double.NaN, Pc, gap: false); Put(T("Con suerte", "Lucky"), d => d.Hits > 0 ? (double)d.Lucky / d.Hits : double.NaN, Pc, gap: false); Put(T("Daño de Lucky Strike", "Lucky Strike damage"), d => d.Foe != "" ? double.NaN : d.LuckyDamage, MeterLook.Short);
        if (who.All(d => d.Casts.Count > 0)) { var u = who.Select(Pressed).ToArray(); int q = 0; Put(T("Habilidades por minuto", "Skills per minute"), d => u[q++].Count * 60 / Math.Max(1, d.Seconds), v => v.ToString("0.0", CultureInfo.InvariantCulture)); q = 0; Put(T("Tiempo sin usar nada", "Time using nothing"), d => Idle(u[q++], d.Seconds), MeterLook.Clock, true, false); }
        if (who.Max(Began) >= 2) Put(T("Empezó a pegar", "Began to hit"), Began, MeterLook.Clock, true, false);
        Put(T("Muertes", "Deaths"), d => d.Deaths, N, true, false);
        if (who.Select(d => d.Seconds).Distinct().Count() > 1) { var l = Line(Txt(T("Duración", "Length"), 12, Styles.Ink), i => Num(MeterLook.Clock(who[i].Seconds), 12, Styles.Ink)); l.Margin = new Thickness(3, 0, 6, 0); l.Height = 26; if (k % 2 == 0) l.Background = Hex("#FFFFFF", .03); p.Children.Add(l); }
    }
    static long Struck(DetailData d) => d.Foe == "" && d.Skills.Count > 0 ? d.Skills.Where(s => s.Damage > 0).Sum(s => s.Hits + d.Strikes.GetValueOrDefault(s.Id)) : d.Hits;
    static List<(string Icon, string Name, float T)> Pressed(DetailData d) => Uses(d, d.Echo?.Invoke(), d.Log?.Invoke() is { Length: > 0 } log ? Procs.Sum(log) : null);
    /// <summary>Seconds without using anything: past the first second, when there are more than two. Here whoever came in late or left early also counts, from the start to the end of the fight.</summary>
    static double Idle(List<(string Icon, string Name, float T)> casts, double seconds) { double s = 0, last = 0; foreach (var t in casts.Select(c => (double)c.T).Append(seconds)) { if (t - last > 2) s += t - last - 1; last = Math.Max(last, t); } return s; }
    /// <summary>The second in which they began to hit.</summary>
    static double Began(DetailData d) => Math.Max(0, Array.FindIndex(d.Series, v => v > 0));

    /// <summary>The difference between the two by skill, in DPS: how much of it is hitting more often and how much hitting harder. Both parts add up to the whole.</summary>
    internal static List<(int Id, string Name, string Icon, double Hits, double Force)> Split(DetailData a, DetailData b)
    {
        var l = new List<(int, string, string, double, double)>();
        foreach (var id in a.Skills.Concat(b.Skills).Where(s => s.Damage > 0).Select(s => s.Id).Distinct())
        {
            var x = a.Skills.FirstOrDefault(s => s.Id == id); var y = b.Skills.FirstOrDefault(s => s.Id == id);
            double nx = x.Hits + a.Strikes.GetValueOrDefault(id), ny = y.Hits + b.Strikes.GetValueOrDefault(id), mx = nx > 0 ? x.Damage / nx : 0, my = ny > 0 ? y.Damage / ny : 0;
            if (nx == 0) mx = my; if (ny == 0) my = mx; // the one who did not use it does not hit weaker: only fewer times
            double rx = Rate(nx, a), ry = Rate(ny, b), hits = (rx - ry) * (mx + my) / 2, force = (mx - my) * (rx + ry) / 2;
            double whole = Rate(x.Damage, a) - Rate(y.Damage, b); if (nx == 0 && ny == 0) { hits = whole; force = 0; }
            l.Add((id, x.Name ?? y.Name, x.Icon ?? y.Icon, hits, force));
        }
        return l.OrderByDescending(s => Math.Abs(s.Item4 + s.Item5)).ToList();
    }
    Border Verdict()
    {
        int w = who[0].Dps >= who[1].Dps ? 0 : 1; var a = who[w]; var b = who[1 - w]; double gap = a.Dps - b.Dps;
        var t = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 13, Foreground = Hex(Styles.Ink), LineHeight = 20 };
        void Say(string s, string color = null, bool strong = false) => t.Inlines.Add(new System.Windows.Documents.Run(s) { Foreground = Hex(color ?? Styles.Ink), FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal });
        if (gap < b.Dps * .005) { Say(T("Hicieron casi el mismo daño.", "They did almost the same damage.")); return With(Card(t), 0, 0, 0, 8) as Border; }
        Say(a.Name, Colors[w], true); Say(T(" hizo ", " did ")); Say($"{MeterLook.Short(gap)} DPS", Good, true); Say(T($" más que ", $" more than ")); Say(b.Name, Colors[1 - w], true); Say($" (+{gap / Math.Max(1, b.Dps) * 100:0.0}%). ");
        if (Alike)
        {
            var parts = Split(a, b); double hits = parts.Sum(x => x.Hits), force = parts.Sum(x => x.Force);
            if (hits > 0 && force > 0) Say(T($"Pegó más veces y también más fuerte: {hits / (hits + force) * 100:0}% de la ventaja es por lo primero y {force / (hits + force) * 100:0}% por lo segundo. ", $"They hit more often and also harder: {hits / (hits + force) * 100:0}% of the lead is from the first and {force / (hits + force) * 100:0}% from the second. "));
            else if (hits > 0) Say(T($"Ganó por pegar más veces, aunque {b.Name} pegó más fuerte. ", $"They won by hitting more often, though {b.Name} hit harder. "));
            else Say(T($"Ganó por pegar más fuerte, aunque {b.Name} pegó más veces. ", $"They won by hitting harder, though {b.Name} hit more often. "));
            var most = parts.OrderByDescending(x => x.Hits + x.Force).FirstOrDefault(); if (most.Name != null && most.Hits + most.Force > 0) { Say(T("Donde más ventaja sacó: ", "Where they gained most: ")); Say(most.Name, null, true); Say($" ({MeterLook.Short(most.Hits + most.Force)} DPS). "); }
        }
        if (Began(b) - Began(a) >= 5) Say(T($"{b.Name} empezó a pegar {Began(b) - Began(a):0} segundos después. ", $"{b.Name} began to hit {Began(b) - Began(a):0} seconds later. "));
        if (Losses[w] is { } la && Losses[1 - w] is { } lb)
        {
            double fa = a.Dps + Rate(la.Total, a), fb = b.Dps + Rate(lb.Total, b);
            Say(fb > fa ? T($"Sin golpes comidos por el juego, {b.Name} habría quedado arriba ({MeterLook.Short(fb)} contra {MeterLook.Short(fa)}).", $"With no hits lost to the game, {b.Name} would have come out on top ({MeterLook.Short(fb)} to {MeterLook.Short(fa)}).") : T($"Sin golpes comidos por el juego seguiría arriba: {MeterLook.Short(fa)} contra {MeterLook.Short(fb)}.", $"With no hits lost to the game they would still be on top: {MeterLook.Short(fa)} to {MeterLook.Short(fb)}."), Styles.Soft);
        }
        return With(Card(t), 0, 0, 0, 8) as Border;
    }

    // ---- Why one won (two) ----
    /// <summary>Always by name and in each one's color, never with signs: whose advantage it is has to be seen at once.</summary>
    void Difference(StackPanel p)
    {
        var a = who[0]; var b = who[1]; var parts = Split(a, b); double hits = parts.Sum(x => x.Hits), force = parts.Sum(x => x.Force), all = hits + force;
        int Whose(double v) => v >= 0 ? 0 : 1; string Name(double v) => who[Whose(v)].Name; string Color(double v) => Colors[Whose(v)];
        var g = new UniformGrid4(); void Box(string title, UIElement main, string note) { var s = new StackPanel(); s.Children.Add(Txt(title, 10.5, Styles.Soft)); s.Children.Add(main); s.Children.Add(Txt(note, 11, Styles.Soft)); g.Add(new Border { Child = s, Background = Hex("#FFFFFF", .045), CornerRadius = new CornerRadius(7), Padding = new Thickness(10, 7, 10, 8), Margin = new Thickness(0, 0, 6, 0) }); }
        TextBlock Big(string s, string color) => Txt(s, 16, color, FontWeights.Bold);
        Box(T("Ganó", "Won"), Big(Name(all), Color(all)), T($"por {MeterLook.Short(Math.Abs(all))} DPS", $"by {MeterLook.Short(Math.Abs(all))} DPS"));
        Box(T("Pegó más veces", "Hit more often"), Big(Name(hits), Color(hits)), T($"le dio {MeterLook.Short(Math.Abs(hits))} DPS", $"worth {MeterLook.Short(Math.Abs(hits))} DPS"));
        Box(T("Pegó más fuerte", "Hit harder"), Big(Name(force), Color(force)), T($"le dio {MeterLook.Short(Math.Abs(force))} DPS", $"worth {MeterLook.Short(Math.Abs(force))} DPS"));
        var shown = parts.Where(x => Math.Abs(x.Hits + x.Force) >= .5).ToList(); int mine = shown.Count(x => x.Hits + x.Force > 0);
        var score = new TextBlock { FontSize = 16, FontWeight = FontWeights.Bold, Foreground = Hex(Styles.Soft) }; score.Inlines.Add(new System.Windows.Documents.Run(mine.ToString()) { Foreground = Hex(Colors[0]) }); score.Inlines.Add(new System.Windows.Documents.Run("  –  ")); score.Inlines.Add(new System.Windows.Documents.Run((shown.Count - mine).ToString()) { Foreground = Hex(Colors[1]) });
        Box(T("Habilidades ganadas", "Skills won"), score, $"{a.Name} – {b.Name}"); p.Children.Add(g);

        const double Half = 105, End = 96; bool even = Math.Abs(a.Seconds - b.Seconds) < 1; // with different lengths the hits are told per minute
        var sides = new Grid { Width = Half * 2 }; sides.Children.Add(With(Txt("◂ " + a.Name, 11.5, Colors[0], FontWeights.SemiBold), 0, 0, Half + 6, 0)); sides.Children.Add(With(Txt(b.Name + " ▸", 11.5, Colors[1], FontWeights.SemiBold, TextAlignment.Right), Half + 6, 0, 0, 0));
        p.Children.Add(With(Row((Txt(T("Quién hizo más con cada habilidad, y por qué", "Who did more with each skill, and why"), 11.5, Styles.Soft), 0), (sides, Half * 2), (Num(T("Ventaja en DPS", "Lead in DPS"), 10.5, Styles.Soft), End)), 3, 12, 6, 4));
        double top = Math.Max(1, shown.Count == 0 ? 1 : shown.Max(x => Math.Abs(x.Hits + x.Force))); int k = 0;
        foreach (var x in shown)
        {
            double v = x.Hits + x.Force; int w = Whose(v); var bar = new Grid { Width = Half * 2, Height = 14 }; double long_ = Math.Max(2, (Half - 3) * Math.Abs(v) / top);
            bar.Children.Add(new Border { Width = 1, Background = Hex("#FFFFFF", .22), HorizontalAlignment = HorizontalAlignment.Center });
            bar.Children.Add(new Border { Width = long_, CornerRadius = new CornerRadius(2), Background = Hex(Colors[w], .8), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(w == 0 ? Half - 2 - long_ : Half + 2, 0, 0, 0) });
            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; text.Children.Add(Txt(x.Name ?? "?", 12, Styles.Ink)); var why = Txt(Why(x.Id, who[w], who[1 - w], w == 0 ? x.Hits : -x.Hits, w == 0 ? x.Force : -x.Force, even), 11, Styles.Soft); why.ToolTip = why.Text; text.Children.Add(why);
            var name = new Grid(); name.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); name.ColumnDefinitions.Add(new ColumnDefinition()); name.Children.Add(Icon(x.Icon, x.Name ?? "?", 26)); Grid.SetColumn(text, 1); name.Children.Add(text);
            var end = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; end.Children.Add(Num(MeterLook.Short(Math.Abs(v)), 12.5, Colors[w], true)); end.Children.Add(Num(who[w].Name, 10.5, Colors[w]));
            var r = Row((name, 0), (bar, Half * 2), (end, End)); r.Margin = new Thickness(3, 0, 6, 0); r.Height = 42; if (k++ % 2 == 0) r.Background = Hex("#FFFFFF", .03); p.Children.Add(r);
        }
    }
    /// <summary>In words and with the numbers of both, why the winner of a skill won it. Hits and force: what each gave the winner, in DPS.</summary>
    static string Why(int id, DetailData win, DetailData lose, double hits, double force, bool even)
    {
        double nw = Of(win, id, 1), nl = Of(lose, id, 1), mw = Of(win, id, 2), ml = Of(lose, id, 2);
        if (double.IsNaN(nl) || nl == 0) return T($"Solo le salió a {win.Name}", $"Only {win.Name} had it");
        string Times(double n, DetailData d) => even ? n.ToString("N0", CultureInfo.InvariantCulture) : (n * 60 / Math.Max(1, d.Seconds)).ToString("0.0", CultureInfo.InvariantCulture);
        string often = T($"más golpes: {Times(nw, win)} contra {Times(nl, lose)}", $"more hits: {Times(nw, win)} to {Times(nl, lose)}") + (even ? "" : T(" por minuto", " per minute")), hard = T($"pegó más fuerte: {MeterLook.Short(mw)} por golpe contra {MeterLook.Short(ml)}", $"hit harder: {MeterLook.Short(mw)} a hit to {MeterLook.Short(ml)}");
        double less = Math.Min(hits, force); string s = less > (hits + force) * .25 ? (hits > force ? often + " · " + hard : hard + " · " + often) : hits > force ? often : hard; return char.ToUpper(s[0]) + s[1..];
    }
    static UIElement Named(string icon, string name) { var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.Children.Add(Icon(icon, name ?? "?", 22)); var t = Txt(name ?? "?", 12, Styles.Ink); Grid.SetColumn(t, 1); g.Children.Add(t); return g; }

    // ---- Skill by skill ----
    static string[] MeasureNames => new[] { T("Daño", "Damage"), T("Golpes", "Hits"), T("Promedio", "Average"), T("Máximo", "Highest"), T("Crítico", "Crit"), T("Suerte", "Lucky"), T("Aporte", "Share") };
    static double Of(DetailData d, int id, int measure)
    {
        var s = d.Skills.FirstOrDefault(k => k.Id == id && k.Damage > 0); if (s.Name == null) return double.NaN; double n = s.Hits + d.Strikes.GetValueOrDefault(id);
        return measure switch { 0 => s.Damage, 1 => n, 2 => n > 0 ? s.Damage / n : double.NaN, 3 => s.Max, 4 => s.Hits > 0 ? (double)s.Crits / s.Hits : double.NaN, 5 => s.Hits > 0 ? (double)s.Lucky / s.Hits : double.NaN, _ => (double)s.Damage / Math.Max(1, d.Damage) };
    }
    static string Say(int measure, double v) => measure switch { 1 => v.ToString("N0", CultureInfo.InvariantCulture), >= 4 => Pct(v), _ => MeterLook.Short(v) };
    void Skills(StackPanel p)
    {
        var pills = new WrapPanel { Margin = new Thickness(0, 0, 0, 5) }; for (int i = 0; i < MeasureNames.Length; i++) { int k = i; pills.Children.Add(Pill(MeasureNames[i], Measure == i, null, () => { Measure = k; Draw(); })); }
        p.Children.Add(pills); p.Children.Add(Names());
        var skills = who.SelectMany(d => d.Skills.Where(s => s.Damage > 0)).GroupBy(s => s.Id).Select(g => (g.Key, g.First().Name, g.First().Icon, Top: g.Max(s => s.Damage))).OrderByDescending(s => s.Top).ToList(); long most = skills.Count > 0 ? skills[0].Top : 1;
        foreach (var s in skills)
        {
            bool open = OpenSkill == s.Key; int id = s.Key;
            var bar = new Border { Background = Hex(Styles.Accent, open ? .32 : .16), CornerRadius = new CornerRadius(4), HorizontalAlignment = HorizontalAlignment.Left };
            var cell = new Grid { Margin = new Thickness(0, 2, 0, 0), Height = 28, Cursor = Cursors.Hand, Background = Brushes.Transparent, Tag = "skill" }; cell.Children.Add(bar);
            var l = Numbers(Named(s.Icon, s.Name), who.Select(d => Of(d, id, Measure)).ToArray(), v => Say(Measure, v), gap: Measure < 4); l.Height = double.NaN; cell.Children.Add(l);
            cell.SizeChanged += (_, e) => bar.Width = e.NewSize.Width * s.Top / Math.Max(1, most); cell.MouseLeftButtonUp += (_, e) => { e.Handled = true; OpenSkill = open ? 0 : id; Draw(); };
            p.Children.Add(cell); if (!open) continue;
            var box = new StackPanel(); int row = 0;
            for (int m = 0; m < MeasureNames.Length; m++) { int k = m; box.Children.Add(Numbers(Txt(MeasureNames[m], 12, Styles.Soft), who.Select(d => Of(d, id, k)).ToArray(), v => Say(k, v), gap: m < 4, striped: row++ % 2 == 0)); }
            box.Children.Add(Numbers(Txt("DPS", 12, Styles.Soft), who.Select(d => Rate(Of(d, id, 0), d)).ToArray(), MeterLook.Short, striped: row++ % 2 == 0));
            var low = who.Select(d => d.SkillMore.TryGetValue(id, out var x) && x.Min is > 0 and < long.MaxValue ? x.Min : double.NaN).ToArray(); if (low.Any(v => !double.IsNaN(v))) box.Children.Add(Numbers(Txt(T("Mínimo", "Lowest"), 12, Styles.Soft), low, MeterLook.Short, striped: row++ % 2 == 0));
            var card = Card(box); card.Padding = new Thickness(7, 6, 0, 6); p.Children.Add(card);
        }
    }

    // ---- Graph ----
    void Graph(StackPanel p)
    {
        var pills = new WrapPanel(); pills.Children.Add(Pill("DPS", !graph.Sum, null, () => { graph.Sum = false; Draw(); })); pills.Children.Add(Pill(T("Acumulado", "Accumulated"), graph.Sum, T("El daño que llevaba cada uno en ese momento", "The damage each had done by that moment"), () => { graph.Sum = true; Draw(); })); p.Children.Add(pills);
        (graph.Parent as Panel)?.Children.Remove(graph); graph.Show(who.Select((d, i) => (d.Name, d.Series, d.Dps, Styles.Parse(Colors[i]), d.Falls.Select(f => (double)f.At).ToArray())).ToList()); p.Children.Add(graph);
        const int step = 30; int n = (int)Math.Ceiling(who.Max(d => d.Seconds) / step); if (n < 2) return; int by = n > 20 ? 60 : step; n = (int)Math.Ceiling(who.Max(d => d.Seconds) / by);
        p.Children.Add(Title(T($"Daño cada {by} segundos", $"Damage every {by} seconds"))); p.Children.Add(Names());
        for (int i = 0; i < n; i++) p.Children.Add(Numbers(Txt($"{MeterLook.Clock(i * by)} – {MeterLook.Clock(Math.Min((i + 1) * by, who.Max(d => d.Seconds)))}", 12, Styles.Ink), who.Select(d => d.Series.Skip(i * by).Take(by).Sum()).ToArray(), MeterLook.Short, striped: i % 2 == 0));
    }

    // ---- Damage the game ate ----
    void Lost(StackPanel p)
    {
        p.Children.Add(With(Wrapped(T("Golpes que debieron salir por lo que hizo cada uno y el juego no dio, y el daño que se fue con ellos.", "Hits that should have come out from what each one did and the game did not give, and the damage that went with them."), 11.5, Styles.Soft), 0, 0, 0, 4)); double long_ = who.Max(d => d.Seconds);
        for (int i = 0; i < who.Count; i++)
        {
            var d = who[i]; var s = new StackPanel(); var top = new StackPanel { Orientation = Orientation.Horizontal }; top.Children.Add(With(Dot(Colors[i]), 0, 1, 7, 0)); top.Children.Add(Txt(d.Name, 13, Styles.Ink, FontWeights.SemiBold)); s.Children.Add(top); p.Children.Add(Card(s));
            if (Losses[i] is not { } l) { s.Children.Add(With(Wrapped(T("No se puede saber: de esta clase no se conoce la regla, o de esa persona no se guardaron los golpes.", "It cannot be known: the rule of this class is not known, or their hits were not kept."), 12, Styles.Soft), 0, 4, 0, 0)); continue; }
            long gone = l.Total; var g = new UniformGrid4 { Margin = new Thickness(0, 7, 0, 2) }; void Box(string name, string value, string color) { var b = new StackPanel(); b.Children.Add(Txt(name, 10.5, Styles.Soft)); b.Children.Add(Txt(value, 15, color, FontWeights.Bold)); g.Add(b); }
            Box(l.Name, $"{l.Did:N0} / {l.Should:N0}", Styles.Ink); Box(T("No salieron", "Did not come out"), $"{l.Should - l.Did:N0}  ·  {Pct((double)(l.Should - l.Did) / Math.Max(1, l.Should))}", l.Should > l.Did ? Bad : Good); Box(T("Daño perdido", "Damage lost"), gone == 0 ? "0" : "−" + MeterLook.Short(gone), gone == 0 ? Good : Bad); Box(T("DPS sin perder nada", "DPS with none lost"), $"{MeterLook.Short(d.Dps + Rate(gone, d))}", Styles.Ink); s.Children.Add(g);
            var when = l.Rows.Where(r => r.When != null).SelectMany(r => r.When).OrderBy(t => t).ToArray(); if (when.Length > 0) s.Children.Add(new Moments(when, d.Seconds, long_, Styles.Parse(Bad)));
        }
    }

    // ---- What each one pressed, one over the other ----
    void Rotation(StackPanel p)
    {
        var casts = who.Select(Pressed).ToArray(); double length = who.Max(d => d.Seconds);
        p.Children.Add(Names()); p.Children.Add(Numbers(Txt(T("Usos", "Uses"), 12, Styles.Ink), casts.Select(c => (double)c.Count).ToArray(), v => v.ToString("N0"), striped: true)); p.Children.Add(Numbers(Txt(T("Tiempo sin usar nada", "Time using nothing"), 12, Styles.Ink), casts.Select((c, i) => Idle(c, who[i].Seconds)).ToArray(), MeterLook.Clock, true, false));
        p.Children.Add(Title(T("Segundo a segundo", "Second by second")));
        const int Span = 20, Longest = 30; int n = (int)Math.Ceiling(length / Span);
        for (int i = 0; i < Math.Min(n, Longest); i++) p.Children.Add(new Lanes(casts.Select((c, k) => (Styles.Parse(Colors[k]), c.Where(x => x.T >= i * Span && x.T < (i + 1) * Span).ToList())).ToList(), i * Span, Span));
        if (n > Longest) p.Children.Add(Txt(T($"Se muestran los primeros {Longest * Span / 60} minutos.", $"Showing the first {Longest * Span / 60} minutes."), 11.5, Styles.Soft));
        p.Children.Add(Title(T("Veces que usó cada habilidad", "Times each skill was used"))); p.Children.Add(Names()); int row = 0;
        foreach (var g in casts.SelectMany(c => c).GroupBy(c => c.Name).Select(g => (g.Key, g.First().Icon, N: g.Count())).OrderByDescending(g => g.N).Take(40)) p.Children.Add(Numbers(Named(g.Icon, g.Key), casts.Select(c => (double)c.Count(x => x.Name == g.Key)).ToArray(), v => v.ToString("N0"), gap: false, striped: row++ % 2 == 0));
    }

    void Buffs(StackPanel p)
    {
        var rows = who.Select(d => d.Buffs is { Watched: > 0 } ? App.BuffRows(d.Buffs).ToList() : null).ToArray();
        p.Children.Add(With(Wrapped(T("Qué parte de la pelea tuvo cada buff. No están los que duran siempre, como la comida.", "How much of the fight each buff was on. Those that are always on, such as food, are left out."), 11.5, Styles.Soft), 0, 0, 0, 6)); p.Children.Add(Names()); int k = 0;
        // The same buff can be another id at another level: by name.
        foreach (var g in rows.Where(r => r != null).SelectMany(r => r).GroupBy(b => b.Name).Where(g => g.Any(b => !b.Always)).OrderByDescending(g => g.Max(b => b.Share)).Take(60))
            p.Children.Add(Numbers(Named(g.First().Icon, g.Key), rows.Select(r => r == null ? double.NaN : r.Where(b => b.Name == g.Key).Select(b => b.Share).DefaultIfEmpty(0).Max()).ToArray(), v => $"{v * 100:0}%", gap: false, striped: k++ % 2 == 0));
        if (k == 0) p.Children.Add(Txt(T("Sin buffs que mostrar.", "No buffs to show."), 12, Styles.Soft));
    }

    static FormattedText Word(string s, double size, Brush b, double dpi, bool strong = false) => new(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, strong ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal), size, b, dpi);

    /// <summary>When the game ate hits, on a line as long as the fight.</summary>
    sealed class Moments : FrameworkElement
    {
        readonly float[] at; readonly double own, whole; readonly Color color;
        public Moments(float[] when, double seconds, double longest, Color c) { at = when; own = seconds; whole = Math.Max(1, longest); color = c; Height = 30; Margin = new Thickness(0, 8, 0, 0); ToolTip = string.Join("   ", when.Take(60).Select(t => MeterLook.Clock(t))); }
        protected override HitTestResult HitTestCore(PointHitTestParameters p) => new PointHitTestResult(this, p.HitPoint);
        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth, dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip; var soft = Hex(Styles.Soft); d.DrawRoundedRectangle(Hex("#FFFFFF", .07), null, new Rect(0, 4, w * Math.Min(1, own / whole), 8), 3, 3);
            var c = new SolidColorBrush(color); c.Freeze(); foreach (var t in at) d.DrawRoundedRectangle(c, null, new Rect(Math.Clamp(w * t / whole, 0, w - 2.5), 1, 2.5, 14), 1, 1);
            for (int i = 0; i <= 4; i++) { var f = Word(MeterLook.Clock(whole * i / 4), 9.5, soft, dpi); d.DrawText(f, new Point(Math.Clamp(w * i / 4 - f.Width / 2, 0, w - f.Width), 17)); }
        }
    }

    /// <summary>Some seconds of the rotation: a line per player, each skill where it was pressed.</summary>
    sealed class Lanes : FrameworkElement
    {
        const double Lane = 26, Left = 44; readonly List<(Color C, List<(string Icon, string Name, float T)> Casts)> lanes; readonly double from, span;
        public Lanes(List<(Color, List<(string Icon, string Name, float T)>)> l, double start, double length) { lanes = l; from = start; span = length; Height = 13 + l.Count * Lane + 5; RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality); MouseMove += (_, e) => Tip(e.GetPosition(this)); }
        protected override HitTestResult HitTestCore(PointHitTestParameters p) => new PointHitTestResult(this, p.HitPoint);
        double X(double t) => Left + (ActualWidth - Left - 20) * (t - from) / span;
        void Tip(Point p) { int k = (int)((p.Y - 13) / Lane); object s = null; if (p.Y >= 13 && k < lanes.Count) { var c = lanes[k].Casts.LastOrDefault(x => p.X >= X(x.T) && p.X <= X(x.T) + 20); if (c.Name != null) s = $"{MeterLook.Clock(c.T)}  {c.Name}"; } if (!Equals(s, ToolTip)) ToolTip = s; }
        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth, dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip; var soft = Hex(Styles.Soft); var grid = new Pen(Hex("#FFFFFF", .06), 1); grid.Freeze();
            for (int i = 0; i <= 4; i++) { double x = X(from + span * i / 4); d.DrawLine(grid, new Point(x, 12), new Point(x, Height - 5)); d.DrawText(Word(MeterLook.Clock(from + span * i / 4), 9, soft, dpi), new Point(Math.Min(x + 3, w - 22), 0)); }
            for (int k = 0; k < lanes.Count; k++)
            {
                double y = 13 + k * Lane; var c = new SolidColorBrush(lanes[k].C); c.Freeze(); d.DrawRoundedRectangle(Hex("#FFFFFF", .035), null, new Rect(Left - 6, y, w - Left + 6, Lane - 3), 4, 4); d.DrawRoundedRectangle(c, null, new Rect(Left - 14, y + 2, 4, Lane - 7), 2, 2);
                var n = Word(lanes[k].Casts.Count.ToString(), 11, soft, dpi); d.DrawText(n, new Point(Left - 20 - n.Width, y + 4));
                foreach (var x in lanes[k].Casts) { var r = new Rect(X(x.T), y + 1.5, 20, 20); if (IconStore.Get(x.Icon) is { } pic) { d.PushClip(new RectangleGeometry(r, 4, 4)); d.DrawImage(pic, r); d.Pop(); } else { d.DrawRoundedRectangle(Hex("#2A2C31"), null, r, 4, 4); d.DrawText(Word(x.Name.Length > 0 ? x.Name[..1] : "?", 10.5, Hex("#C9D7FF"), dpi, true), new Point(r.X + 6, r.Y + 3)); } }
            }
        }
    }
}

/// <summary>One line per player; under it, what each one had at the moment the pointer is on.</summary>
public sealed class CompareGraph : FrameworkElement
{
    const double Plot = 220, Left = 42, Bottom = 16; const int Span = 5;
    public bool Sum;
    List<(string Name, double[] Raw, double Dps, double[] Line, Color C, double[] Falls)> lines = new(); double pointer = -1; int length;
    public CompareGraph()
    {
        MouseMove += (_, e) => { var p = e.GetPosition(this); Point(p.Y <= Plot ? p.X : -1); };
        MouseLeave += (_, _) => Dispatcher.BeginInvoke(() => { if (!IsMouseOver) Point(-1); }, System.Windows.Threading.DispatcherPriority.Input);
    }
    internal void Point(double x) { if (x == pointer) return; pointer = x; InvalidateVisual(); }
    public void Show(List<(string Name, double[] Series, double Dps, Color C, double[] Falls)> l)
    {
        lines = l.Select(x => { double s = 0; return (x.Name, x.Series, x.Dps, Sum ? x.Series.Select(v => s += v).ToArray() : DpsGraph.Smooth(x.Series, Span), x.C, x.Falls); }).ToList();
        length = lines.Count == 0 ? 0 : lines.Max(x => x.Line.Length); Height = Plot + 36 + 21 * lines.Count; InvalidateVisual();
    }
    protected override HitTestResult HitTestCore(PointHitTestParameters p) => new PointHitTestResult(this, p.HitPoint);
    protected override void OnRender(DrawingContext d)
    {
        double w = ActualWidth, dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip; Brush soft = MeterDetail.Hex(Styles.Soft), ink = MeterDetail.Hex(Styles.Ink);
        FormattedText F(string s, double size, Brush b, bool strong = false) => new(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, strong ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal), size, b, dpi);
        if (length < 2 || w < 80) { d.DrawText(F(T("Sin datos todavía", "No data yet"), 11.5, soft), new Point(Left, 20)); return; }
        double max = Math.Max(1, lines.Max(x => x.Line.Length == 0 ? 0 : x.Line.Max())) * 1.08, h = Plot - Bottom; double X(double i) => Left + (w - Left) * i / (length - 1); double Y(double v) => h * (1 - v / max);
        var grid = new Pen(MeterDetail.Hex("#FFFFFF", .09), 1); grid.Freeze();
        for (int i = 0; i <= 3; i++) { double y = h * i / 3; d.DrawLine(grid, new Point(Left, y), new Point(w, y)); var t = F(MeterLook.Short(max * (3 - i) / 3), 9.5, soft); d.DrawText(t, new Point(Left - 6 - t.Width, Math.Max(0, y - 7))); }
        for (int i = 0; i <= 4; i++) { var t = F(MeterLook.Clock((length - 1) * i / 4.0), 9.5, soft); d.DrawText(t, new Point(Math.Clamp(X((length - 1) * i / 4.0) - t.Width / 2, Left, w - t.Width), h + 3)); }
        foreach (var (_, _, _, l, c, falls) in lines)
        {
            if (l.Length < 2) continue; var g = new StreamGeometry(); using (var s = g.Open()) { s.BeginFigure(new Point(X(0), Y(l[0])), false, false); s.PolyLineTo(Enumerable.Range(1, l.Length - 1).Select(i => new Point(X(i), Y(l[i]))).ToArray(), true, true); } g.Freeze();
            var b = new SolidColorBrush(c); b.Freeze(); var pen = new Pen(b, 1.8) { LineJoin = PenLineJoin.Round }; pen.Freeze(); d.DrawGeometry(null, pen, g);
            foreach (var f in falls) if (f < length) { var t = F("☠", 12, b); d.DrawText(t, new Point(Math.Min(X(f) - t.Width / 2, w - t.Width), h - 16)); }
        }
        int at = pointer >= 0 ? (int)Math.Round(Math.Clamp((pointer - Left) / (w - Left), 0, 1) * (length - 1)) : -1; double top = Plot + 8;
        double Value(double[] l, int i) => l.Length == 0 ? 0 : i < l.Length ? l[i] : Sum ? l[^1] : 0;
        if (at >= 0) { var p = new Pen(MeterDetail.Hex("#FFFFFF", .35), 1); p.Freeze(); d.DrawLine(p, new Point(X(at), 0), new Point(X(at), h)); foreach (var x in lines) { var b = new SolidColorBrush(x.C); b.Freeze(); d.DrawEllipse(b, null, new Point(X(at), Y(Value(x.Line, at))), 3.5, 3.5); } }
        d.DrawRoundedRectangle(MeterDetail.Hex("#FFFFFF", .045), null, new Rect(0, top, w, Height - top), 7, 7);
        d.DrawText(F(at < 0 ? T("En toda la pelea · pasa el cursor por la gráfica", "The whole fight · move over the graph") : Sum ? T($"Hasta {MeterLook.Clock(at)}", $"Up to {MeterLook.Clock(at)}") : $"{MeterLook.Clock(Math.Max(0, at - Span + 1))} – {MeterLook.Clock(at)}", 11.5, at < 0 ? soft : ink, at >= 0), new Point(10, top + 5)); double y0 = top + 24;
        var now = lines.Select(x => (x.Name, x.C, V: at >= 0 ? Value(x.Line, at) : Sum ? x.Raw.Sum() : x.Dps)).OrderByDescending(x => x.V).ToList(); double best = Math.Max(1, now[0].V);
        foreach (var (name, c, v) in now)
        {
            var b = new SolidColorBrush(c); b.Freeze(); var faint = new SolidColorBrush(c) { Opacity = .16 }; faint.Freeze(); d.DrawRoundedRectangle(faint, null, new Rect(6, y0, Math.Max(2, (w - 12) * v / best), 18), 3, 3); d.DrawEllipse(b, null, new Point(15, y0 + 9), 3.5, 3.5); d.DrawText(F(name, 12, ink), new Point(25, y0 + 1));
            var t = F(MeterLook.Short(v) + (Sum ? "" : " DPS"), 12, ink, true); d.DrawText(t, new Point(w - 14 - t.Width, y0 + 1)); if (v < best) { var q = F("−" + MeterLook.Short(best - v), 11, MeterDetail.Hex("#EE9B9B")); d.DrawText(q, new Point(w - 120 - q.Width, y0 + 2)); } y0 += 21;
        }
    }
}
