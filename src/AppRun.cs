using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>The page of a run: its line of time, a card per boss and the group along the whole run. And in a fight, who the boss was on, its casts and its break bar.</summary>
public partial class App
{
    static SolidColorBrush Tint(string c, byte a) => Tint(Styles.Parse(c), a);
    static SolidColorBrush Tint(Color x, byte a) => new(Color.FromArgb(a, x.R, x.G, x.B));
    static void PutAt(Canvas c, UIElement e, double x, double y) { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); c.Children.Add(e); }
    static FrameworkElement ClassPic(int cls, double size) => Emblem(cls, new SolidColorBrush(MeterPanel.ColorOf(cls)), size);
    static WrapPanel Colors3(params (string Name, string Color)[] keys)
    {
        var w = new WrapPanel { Margin = new Thickness(0, 2, 0, 0) };
        foreach (var (n, c) in keys) { w.Children.Add(new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(2), Background = Hex(c) }); var t = Txt(n, 11, Styles.Soft); t.Margin = new Thickness(5, 0, 14, 0); w.Children.Add(t); }
        return w;
    }

    /// <summary>The run from end to end: each fight in its place, by how it ended.</summary>
    void RunLine(StackPanel page, HistRun r, Action again)
    {
        const double W = 868; double all = r.Seconds; var c = new Canvas { Width = W, Height = 40, HorizontalAlignment = HorizontalAlignment.Left };
        PutAt(c, new Border { Width = W, Height = 18, CornerRadius = new CornerRadius(4), Background = Hex("#22242A") }, 0, 0);
        foreach (var f in r.Fights)
        {
            var (o, oc) = Outcome(f); double x = Math.Clamp(W * (f.When - r.From).TotalSeconds / all, 0, W - 3), w = Math.Clamp(W * f.Seconds / all, 3, W - x);
            var b = new Border { Width = w, Height = 18, CornerRadius = new CornerRadius(3), Cursor = Cursors.Hand, Background = f.Boss == "" ? Tint(Grey, 0x70) : Tint(oc, 0xD8), ToolTip = $"{(f.Boss == "" ? T("Combate", "Fight") : f.Boss)} · {f.When:HH:mm} · {MeterLook.Clock(f.Seconds)}" + (o is "" or "?" ? "" : " · " + o) };
            b.MouseLeftButtonUp += (_, _) => { histFight = f; histOpen.Clear(); again(); };
            PutAt(c, b, x, 0);
        }
        PutAt(c, TimeAxis(all, W), 0, 22);
        page.Children.Add(Caption(T("La partida", "The run"), 6)); page.Children.Add(c);
        page.Children.Add(Colors3((T("Jefe muerto", "Boss killed"), Good), ("Wipe", Bad), (T("Otros combates", "Other fights"), Grey)));
    }

    /// <summary>A card per boss: how it ended, the three best and its pulls to open.</summary>
    void BossCards(StackPanel page, List<(string Boss, List<MeterHistory.Entry> Pulls)> bosses, Func<MeterHistory.Entry, Meter.Fight> load, Action again)
    {
        if (bosses.Count == 0) return;
        page.Children.Add(Caption(T("Jefes", "Bosses"), 16)); var cards = new UniformGrid { Columns = Math.Clamp(bosses.Count, 2, 3), Margin = new Thickness(0, 0, -8, 0) };
        foreach (var (boss, pulls) in bosses)
        {
            var show = pulls.LastOrDefault(p => p.Killed == 1) ?? pulls[^1]; var (o, oc) = Outcome(show); int wipes = pulls.Count(p => p.Killed == 0); var s = new StackPanel();
            var line = new DockPanel(); var name = Txt(boss, 14, bold: true); name.ToolTip = boss;
            if (o is not ("" or "?")) { var ch = Chip(o, oc); ch.Margin = new Thickness(8, 1, 0, 0); DockPanel.SetDock(ch, Dock.Right); line.Children.Add(ch); }
            line.Children.Add(name); s.Children.Add(line);
            s.Children.Add(Txt($"{MeterLook.Clock(show.Seconds)}   ·   {pulls.Count} pull{(pulls.Count == 1 ? "" : "s")}" + (wipes > 0 ? $"   ·   {wipes} wipe{(wipes == 1 ? "" : "s")}" : ""), 11.5, Styles.Soft));
            var tops = new StackPanel { Margin = new Thickness(0, 8, 0, 6), MinHeight = 60 };
            if (load(show) is { } f)
                foreach (var p in f.People.Values.Where(p => p.Damage[0] > 0).OrderByDescending(p => p.Damage[0]).Take(3))
                { var g = Cols(24, 0, 70); g.Margin = new Thickness(0, 1, 0, 1); g.Children.Add(ClassPic(p.Class, 15)); Cells(g, false, (null, null), (p.Name, p.Uuid == -1 ? Styles.Accent : Styles.Ink), (MeterLook.Short(p.Damage[0] / Math.Max(1, show.Seconds)), null)); tops.Children.Add(g); }
            s.Children.Add(tops);
            var squares = new WrapPanel();
            for (int i = 0; i < pulls.Count; i++)
            {
                var p = pulls[i]; var (po, pc) = Outcome(p);
                var sq = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(5), Margin = new Thickness(0, 0, 5, 5), Cursor = Cursors.Hand, Background = Tint(pc, 0x33), BorderBrush = Hex(pc), BorderThickness = new Thickness(1.3),
                    Child = new TextBlock { Text = (i + 1).ToString(), FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Hex(Styles.Ink), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
                    ToolTip = $"Pull {i + 1} · {MeterLook.Clock(p.Seconds)}" + (po is "" or "?" ? "" : " · " + po) + $" · {MeterLook.Short(p.Dps)} DPS" };
                sq.MouseLeftButtonUp += (_, _) => { histFight = p; histOpen.Clear(); again(); };
                squares.Children.Add(sq);
            }
            s.Children.Add(squares);
            if (pulls.Any(IsPull)) { var link = (TextBlock)Link(T("Ver el progreso  ›", "See the progress  ›"), () => { histBoss = (pulls[0].Scene, boss); again(); }); link.HorizontalAlignment = HorizontalAlignment.Left; link.Margin = new Thickness(0, 2, 0, 4); s.Children.Add(link); }
            cards.Children.Add(new Border { Child = s, Margin = new Thickness(0, 0, 8, 8), Padding = new Thickness(14, 10, 14, 8), CornerRadius = new CornerRadius(10), Background = Hex(Styles.Card), BorderBrush = Tint(oc, 0x90), BorderThickness = new Thickness(1) });
        }
        page.Children.Add(cards);
    }

    /// <summary>Everybody along the whole run, against bosses: their average, what they did on each boss killed, healing and deaths.</summary>
    void RunGroup(StackPanel page, HistRun r, List<(string Boss, List<MeterHistory.Entry> Pulls)> bosses, Func<MeterHistory.Entry, Meter.Fight> load)
    {
        var fights = r.Fights.Where(f => f.Boss != "").Select(f => (Secs: Math.Max(1, f.Seconds), L: load(f))).Where(x => x.L != null).ToList(); if (fights.Count == 0) return;
        static string Key(Meter.Fighter p) => p.Uuid == -1 ? "\u0001" : p.Name;
        var kills = bosses.Select(b => (b.Boss, F: b.Pulls.LastOrDefault(p => p.Killed == 1))).Where(x => x.F != null).Select(x => (x.Boss, x.F, L: load(x.F))).Where(x => x.L != null).TakeLast(4).ToList();
        var who = fights.SelectMany(f => f.L.People.Values.Where(p => p.Name != "").Select(p => (p, f.Secs))).GroupBy(x => Key(x.p))
            .Select(g => (Key: g.Key, Name: g.Last().p.Name, Class: g.Last().p.Class, Group: g.Max(x => x.p.Group), Dps: g.Sum(x => x.p.Damage[0]) / g.Sum(x => x.Secs), Heal: g.Sum(x => x.p.Heal), Dead: g.Sum(x => x.p.Deaths), Me: g.Last().p.Uuid == -1)).Where(x => x.Dps > 0 || x.Heal > 0).OrderByDescending(x => x.Dps).Take(24).ToList();
        if (who.Count == 0) return;
        page.Children.Add(Caption(T("El grupo en toda la partida", "The group along the whole run"), 12));
        var ws = new[] { 30.0, 0, 90 }.Concat(kills.Select(_ => kills.Count > 3 ? 95.0 : 118.0)).Concat(new[] { 84.0, 70 }).ToArray(); var head = Cols(ws); head.Margin = new Thickness(12, 0, 12, 4);
        // Bosses that share a long name keep only what tells them apart.
        string Short(string b) => b.Contains(": ") ? b[(b.IndexOf(": ") + 2)..] : b;
        Cells(head, true, new (string, string)[] { (null, null), (T("JUGADOR", "PLAYER"), null), (T("DPS MEDIO", "AVG. DPS"), null) }.Concat(kills.Select(k => (Short(k.Boss).ToUpperInvariant(), (string)null))).Concat(new (string, string)[] { (T("CURACIÓN", "HEALING"), null), (T("MUERTES", "DEATHS"), null) }).ToArray());
        page.Children.Add(head);
        var best = kills.Select(k => k.L.People.Values.Select(p => p.Damage[0]).DefaultIfEmpty(0).Max()).ToList();
        foreach (var p in who)
        {
            var g = Cols(ws); g.Children.Add(ClassPic(p.Class, 18));
            Cells(g, false, new (string, string)[] { (null, null), (p.Name + (p.Group > 0 ? $"   G{p.Group}" : ""), p.Me ? Styles.Accent : Styles.Ink), (MeterLook.Short(p.Dps), null) }
                .Concat(kills.Select((k, i) => { var q = k.L.People.Values.FirstOrDefault(z => Key(z) == p.Key); return q == null || q.Damage[0] == 0 ? ("–", Styles.Soft) : (MeterLook.Short(q.Damage[0] / Math.Max(1, k.F.Seconds)), q.Damage[0] == best[i] ? "#F2C230" : Styles.Soft); }))
                .Concat(new[] { (p.Heal > 0 ? MeterLook.Short(p.Heal) : "–", Styles.Soft), (p.Dead > 0 ? p.Dead.ToString() : "–", p.Dead > 0 ? Bad : Styles.Soft) }).ToArray());
            page.Children.Add(new Border { Child = g, Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 0, 0, 3), CornerRadius = new CornerRadius(8), Background = Hex("#1A1B1F") });
        }
        if (kills.Count > 0) page.Children.Add(Colors3((T("El mejor contra ese jefe", "The best against that boss"), "#F2C230")));
    }

    // ---- one fight

    /// <summary>The moments the boss was broken: from the break bar reaching nothing until it fills again.</summary>
    static List<(double From, double To)> Breaks(Meter.Fight f, double secs)
    {
        var l = new List<(double, double)>(); double from = -1; int step = Math.Max(1, f.Step);
        int n = Math.Min(f.BreakCurve.Count, (int)(secs / step) + 1);
        for (int i = 0; i <= n; i++)
        {
            bool broken = i < n && f.BreakCurve[i] is >= 0 and < .005f;
            if (broken && from < 0) from = i * step; else if (!broken && from >= 0) { l.Add((from, i * step)); from = -1; }
        }
        return l;
    }

    /// <summary>Under the lines of the fight, on the same clock: who the boss was on, what it cast and its break bar.</summary>
    void BossLanes(StackPanel body, Meter.Fight f, double secs)
    {
        const double W = 868, L = 52, R = 40, H = 15; double w = W - L - R; bool aims = f.Aims.Count > 0, casts = f.BossCasts.Count > 0, breaks = f.BreakCurve.Any(b => b >= 0);
        if (!aims && !casts && !breaks) return;
        var c = new Canvas { Width = W, HorizontalAlignment = HorizontalAlignment.Left }; double y = 0; double X(double t) => L + w * Math.Clamp(t / secs, 0, 1);
        void Lane(string name) { PutAt(c, Txt(name, 10.5, Styles.Soft, true), L, y); PutAt(c, new Border { Width = w, Height = H, CornerRadius = new CornerRadius(3), Background = Hex("#1A1B1F") }, L, y + 16); }
        var held = f.Aims.Select((a, i) => (a.Name, a.Class, From: (double)a.T, To: Math.Min(secs, i + 1 < f.Aims.Count ? f.Aims[i + 1].T : secs))).Where(a => a.Name != "" && a.To > a.From).ToList();
        if (aims)
        {
            Lane(T("A QUIÉN APUNTABA EL JEFE", "WHO THE BOSS WAS ON"));
            foreach (var a in held)
            {
                double x = X(a.From), q = Math.Max(1.5, X(a.To) - x - .8); var b = new Border { Width = q, Height = H, CornerRadius = new CornerRadius(2), Background = Tint(MeterPanel.ColorOf(a.Class), 0xD0), ClipToBounds = true, ToolTip = $"{a.Name} · {MeterLook.Clock(a.From)} – {MeterLook.Clock(a.To)}" };
                if (q > 46) b.Child = new TextBlock { Text = a.Name, FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = Hex("#0D0F12"), Margin = new Thickness(5, 0, 2, 0), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
                PutAt(c, b, x, y + 16);
            }
            y += 40;
        }
        if (casts)
        {
            Lane(T("CASTEOS DEL JEFE", "BOSS CASTS"));
            foreach (var k in f.BossCasts.Where(k => k.T < secs)) PutAt(c, new Border { Width = Math.Max(2, X(k.T + k.Long) - X(k.T) - .8), Height = H, CornerRadius = new CornerRadius(2), Background = Hex("#F2A030"), ToolTip = $"{CastTitle(histNames, k.Skill)} · {MeterLook.Clock(k.T)} · {k.Long:0.0} s" }, X(k.T), y + 16);
            y += 40;
        }
        if (breaks)
        {
            int step = Math.Max(1, f.Step); var broke = Breaks(f, secs); float low = f.BreakCurve.Take((int)(secs / step) + 1).Where(b => b >= 0).DefaultIfEmpty(1).Min();
            Lane(T("BARRA DE BREAK", "BREAK BAR") + "  ·  " + (broke.Count > 0 ? T($"roto {broke.Count} {(broke.Count == 1 ? "vez" : "veces")}", $"broken {broke.Count} {(broke.Count == 1 ? "time" : "times")}") : T($"no llegó a romperse: lo más bajo fue {low * 100:0}%", $"it never broke: the lowest was {low * 100:0}%")));
            const double Tall = 26; ((Border)c.Children[^1]).Height = Tall;
            // An area that goes down as the bar does.
            var pts = new List<Point>(); float was = 1;
            for (int i = 0; i < f.BreakCurve.Count && i * step <= secs; i++) { if (f.BreakCurve[i] >= 0) was = f.BreakCurve[i]; pts.Add(new(X(i * step), y + 16 + Tall * (1 - was))); }
            if (pts.Count > 1)
            {
                pts.Add(new(pts[^1].X, y + 16 + Tall)); pts.Add(new(pts[0].X, y + 16 + Tall));
                c.Children.Add(new System.Windows.Shapes.Polygon { Points = new PointCollection(pts), Fill = Tint("#C9A640", 0xB0), IsHitTestVisible = false });
            }
            foreach (var (a, b) in broke) PutAt(c, new Border { Width = Math.Max(3, X(b) - X(a)), Height = Tall, CornerRadius = new CornerRadius(2), Background = Hex("#FFE08A"), ToolTip = T($"Roto en {MeterLook.Clock(a)} · unos {b - a:0} s", $"Broken at {MeterLook.Clock(a)} · about {b - a:0} s") }, X(a), y + 16);
            y += 51;
        }
        c.Height = y; body.Children.Add(new Border { Child = c, Margin = new Thickness(13, 10, 0, 0) });
        if (!aims) return;
        var legend = new WrapPanel { Margin = new Thickness(L + 13, 0, 0, 0) }; double all = Math.Max(.1, held.Sum(a => a.To - a.From));
        foreach (var g in held.GroupBy(a => (a.Name, a.Class)).OrderByDescending(g => g.Sum(a => a.To - a.From)).Take(12))
        { legend.Children.Add(ClassPic(g.Key.Class, 14)); double share = 100 * g.Sum(a => a.To - a.From) / all; var t = Txt($"{g.Key.Name}  {(share < 1 ? "<1" : $"{share:0}")}%", 11.5, Styles.Soft); t.Margin = new Thickness(5, 0, 16, 3); legend.Children.Add(t); }
        body.Children.Add(legend);
    }

    /// <summary>Each skill of the boss: when it cast it and how long the cast lasts.</summary>
    void BossCastTable(StackPanel body, Meter.Fight f, double secs)
    {
        if (f.BossCasts.Count == 0) return;
        body.Children.Add(Caption(T("Casteos del jefe", "Boss casts"), 14));
        const double TW = 470; double[] cw = { 30, 0, TW + 14, 60, 60 }; var box = new StackPanel(); var head = Cols(cw); head.Margin = new Thickness(0, 0, 0, 4);
        Cells(head, true, (null, null), (T("HABILIDAD", "SKILL"), null), (null, null), (T("VECES", "TIMES"), null), (T("DURA", "LASTS"), null)); var axis = TimeAxis(secs, TW); Grid.SetColumn(axis, 2); head.Children.Add(axis); box.Children.Add(head);
        foreach (var g in f.BossCasts.Where(k => k.T < secs).GroupBy(k => CastTitle(histNames, k.Skill)).OrderBy(g => g.First().T).Take(40))
        {
            bool nameless = histNames.SkillName(g.First().Skill, false).StartsWith('#'); var line = Cols(cw); line.Margin = new Thickness(0, 3, 0, 3); line.Children.Add(GameIcon(SkillPic(histNames, g.First().Skill, false), 22));
            var track = new Canvas { Width = TW, Height = 14, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center }; PutAt(track, new Border { Width = TW, Height = 1, Background = Hex("#22242A") }, 0, 7);
            foreach (var k in g) PutAt(track, new Border { Width = Math.Max(2, TW * k.Long / secs), Height = 14, CornerRadius = new CornerRadius(2), Background = Hex("#F2A030"), ToolTip = $"{MeterLook.Clock(k.T)} · {k.Long:0.0} s" }, Math.Min(TW - 2, TW * k.T / secs), 0);
            Grid.SetColumn(track, 2); line.Children.Add(track); var d = g.Select(k => k.Long).OrderBy(x => x).ToList();
            Cells(line, false, (null, null), (nameless ? T("Sin nombre todavía", "No name yet") : g.Key, nameless ? Styles.Soft : Styles.Ink), (null, null), (g.Count().ToString(), null), ($"{d[d.Count / 2]:0.0} s", Styles.Soft)); box.Children.Add(line);
        }
        body.Children.Add(Card(box));
    }
}
