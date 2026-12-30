using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>
/// How the history looks: the list of runs by day, the bosses with their records, and the top both a run and its fights share
/// (its bosses and pulls, always at hand). Few colors, each with a meaning: green went well, red wipes and deaths, gold a record.
/// </summary>
public partial class App
{
    int histKind, histOrder, histShown = 40, histBy; string histFind = ""; bool histTrash; string histBossOpen; double histListAt;
    readonly Dictionary<(string, long), Meter.Fight> lightRead = new(); // players and skills of the fights of the run being looked at
    static readonly string BossColor = "#3CCB94", RaidColor = "#A98AF0", RoadColor = "#8A93A3", Panel_ = "#18191C", Over = "#1F2226";

    static Geometry Shape(string d) { var g = Geometry.Parse(d); g.Freeze(); return g; }
    static readonly Dictionary<string, Geometry> histShapes = new()
    {
        ["boss"] = Shape("F0 M12 2a8 8 0 0 0 -8 8c0 3 1.5 5 3.5 6.3V20a1 1 0 0 0 1 1H10v-2h1v2h2v-2h1v2h1.5a1 1 0 0 0 1 -1v-3.7C18.5 15 20 13 20 10a8 8 0 0 0 -8 -8zM8.8 13a2 2 0 1 1 0 -4a2 2 0 0 1 0 4zM15.2 13a2 2 0 1 1 0 -4a2 2 0 0 1 0 4z"),
        ["raid"] = Shape("M3 7l4.5 4L12 4l4.5 7L21 7l-2 10H5zM5 18.5h14V21H5z"),
        ["tower"] = Shape("F0 M6 3h2.5v2h2V3h3v2h2V3H18v6l-1.5 1.5V19H19v2H5v-2h2.5v-8.5L6 9zM10.5 19h3v-4a1.5 1.5 0 0 0 -3 0z"),
        ["fight"] = Shape("F1 M3 4h3.5l11 11l1.7 -1.7l1.3 1.3l-2.2 2.2l3 3l-1.9 1.9l-3 -3l-2.2 2.2l-1.3 -1.3l1.7 -1.6L3 6.5zM21 4h-3.5l-4 4l2.5 2.5l5 -4zM8 12.5L6.5 14l-1.7 -1.7l-1.3 1.3l2.2 2.2l-3 3l1.9 1.9l3 -3l2.2 2.2l1.3 -1.3L9.4 18l1.1 -1.1z"),
        ["road"] = Shape("M4 21v-3h4v-4h4v-4h4V6h5v3h-2v4h-4v4h-4v4z"),
        ["flag"] = Shape("M2 1h1.6v14H2zM4.5 2h9.5l-2.3 3.5L14 9H4.5z"),
    };
    static System.Windows.Shapes.Path Drawn(string shape, string color, double size) => new() { Data = histShapes[shape], Fill = Hex(color), Stretch = Stretch.Uniform, Width = size, Height = size, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    /// <summary>The little drawing of what it was: a boss, a raid, the tower, a fight, the way to the boss.</summary>
    static Border Badge(string shape, string color, double size) => new() { Width = size, Height = size, CornerRadius = new CornerRadius(size * .22), Background = Tint(color, 0x2B), Child = Drawn(shape, color, size * .6), VerticalAlignment = VerticalAlignment.Center };
    static Border Label(string text, string color, string back = null, string tip = null) => new() { Child = new TextBlock { Text = text, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Hex(color) }, Background = back != null ? Hex(back) : Tint(color, 0x24), CornerRadius = new CornerRadius(7), Padding = new Thickness(10, 3, 10, 4), VerticalAlignment = VerticalAlignment.Center, ToolTip = tip };
    /// <summary>A time with its flag: green if it was finished.</summary>
    static Border TimeChip(double secs, bool done, string tip)
    {
        string c = done ? "#4FDC88" : "#C3C8D1"; var s = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; s.Children.Add(Drawn("flag", c, 11));
        s.Children.Add(new TextBlock { Text = secs >= 3600 ? $"{(int)secs / 3600} h {(int)secs / 60 % 60} min" : MeterLook.Clock(secs), FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = Hex(c), Margin = new Thickness(7, 0, 0, 1) });
        return new Border { Child = s, MinWidth = 78, Padding = new Thickness(9, 3, 10, 4), CornerRadius = new CornerRadius(7), Background = done ? Tint(Good, 0x24) : Hex("#25282E"), VerticalAlignment = VerticalAlignment.Center, ToolTip = tip };
    }
    static string BossName(string b) => b.StartsWith("Boss: ") ? b[6..] : b;
    static string Wipes(int n) => n == 1 ? "1 wipe" : $"{n} wipes";

    // ───────────── What a run was ─────────────

    static bool IsTower(int scene) => scene > 33100 && scene < 34000;
    static bool NoName(string boss) => boss is "Boss" or "Jefe";
    /// <summary>Fights saved without their place (Lala was opened when they were already inside) go to the run beside them, and a boss saved without its name takes the only one its dungeon has. Only for showing: the files stay as they are.</summary>
    List<MeterHistory.Entry> Settled(List<MeterHistory.Entry> all)
    {
        var l = all.OrderBy(e => e.When).ToList();
        bool Known(MeterHistory.Entry e) => e.Scene != 0 && !IsLoose(e.Scene) && PlaceOf(e.Scene).Dungeon;
        for (int i = 0; i < l.Count; i++)
        {
            var e = l[i]; if (e.Scene != 0 || e.Boss == "") continue; MeterHistory.Entry best = null; double near = 3600;
            foreach (int way in new[] { -1, 1 })
                for (int j = i + way; j >= 0 && j < l.Count; j += way)
                {
                    double away = Math.Abs((l[j].When - e.When).TotalSeconds); if (away >= near) break;
                    if (Known(l[j]) && Together(l[j], e) && (away < 200 || NoName(e.Boss) || l[j].Boss != "" && Family(l[j].Boss) == Family(e.Boss))) { best = l[j]; near = away; break; }
                }
            if (best != null) l[i] = e with { Scene = best.Scene, Master = best.Master };
        }
        bool Known2(MeterHistory.Entry e) => Known(e) && e.Boss != "";
        var only = l.Where(e => Known2(e) && !NoName(e.Boss)).GroupBy(e => PlaceOf(e.Scene).Name).Where(g => g.Select(e => e.Boss).Distinct().Count() == 1).ToDictionary(g => g.Key, g => g.First().Boss);
        for (int i = 0; i < l.Count; i++) if (NoName(l[i].Boss) && Known(l[i]) && only.TryGetValue(PlaceOf(l[i].Scene).Name, out var name)) l[i] = l[i] with { Boss = name };
        l.Reverse(); return l;
        // Half of them were in both: it is the same group.
        static bool Together(MeterHistory.Entry a, MeterHistory.Entry b) { var x = a.Names.Split('\n', StringSplitOptions.RemoveEmptyEntries); var y = b.Names.Split('\n', StringSplitOptions.RemoveEmptyEntries); return x.Intersect(y).Count() * 2 >= Math.Min(x.Length, y.Length); }
        static string Family(string b) { int k = b.IndexOf(": ", StringComparison.Ordinal); return k > 0 ? b[..k] : b; }
    }
    /// <summary>Places that are not a dungeon run: the guild hall and the event.</summary>
    static bool IsLoose(int scene) => scene == 0 || scene == 12000 || scene is > 9400 and < 9500;
    static bool Loose(HistRun r) => !r.Dungeon || IsLoose(r.Scene);
    static bool IsRaidRun(HistRun r) => r.Fights.Any(f => f.Raid);
    static bool Finished(HistRun r) { var b = Bosses(r).ToList(); return b.Count > 0 && b.All(x => x.Pulls.Any(p => p.Killed == 1)); }
    static double RunDps(HistRun r) { var l = r.Fights.Where(f => f.MyDamage > 0 && f.Boss != "").ToList(); if (l.Count == 0) l = r.Fights.Where(f => f.MyDamage > 0).ToList(); return l.Count == 0 ? 0 : l.Sum(f => (double)f.MyDamage) / Math.Max(1, l.Sum(f => f.Seconds)); }
    /// <summary>What names a run: its boss, or the place in a raid, in the tower and where there was no boss.</summary>
    (string Title, string Shape, string Color) Face(HistRun r)
    {
        var b = Bosses(r).ToList(); if (r.Tower) return (r.Place, "tower", BossColor);
        if (b.Count == 0) return (r.Fights.Count == 1 && TestIn(r.Fights[0]).Name is { Length: > 0 } test ? test : r.Place, "fight", RoadColor);
        bool raid = IsRaidRun(r); if (raid && b.Count > 1 || b.All(x => NoName(x.Boss)) && r.Scene != 0) return (r.Place, "raid", RaidColor);
        return (BossName((b.LastOrDefault(x => x.Pulls.Any(p => p.Killed == 1)).Boss ?? b[^1].Boss)), "boss", raid ? RaidColor : BossColor);
    }
    string UnderRun(HistRun r, string title)
    {
        var l = new List<string>(); if (r.Difficulty != "") l.Add(r.Difficulty); if (title != r.Place) l.Add(r.Place); else if (IsRaidRun(r)) l.Add("Raid");
        int b = Bosses(r).Count(), w = r.Fights.Count(f => f.Killed == 0); if (b > 1) l.Add(T($"{b} jefes", $"{b} bosses")); if (w > 0) l.Add(Wipes(w)); if (b == 0 && r.Fights.Count > 1) l.Add(T($"{r.Fights.Count} combates", $"{r.Fights.Count} fights"));
        return string.Join("  ·  ", l);
    }
    string RunName(HistRun r) => T("la partida de ", "the run of ") + Face(r).Title + ", " + r.From.ToString("HH:mm");
    static bool IsRun(HistRun a, HistRun b) => a != null && b != null && a.Fights.Any(b.Fights.Contains);
    void OpenRun(HistRun r) { histRun = r; histTrash = false; histFight = r.Fights.Count == 1 ? r.Fights[0] : null; fightVs = null; fallOpen = 0; histOpen.Clear(); histBoss = null; histNight = null; }
    void OpenFight(MeterHistory.Entry e) { histFight = e; histTrash = false; fightVs = null; fallOpen = 0; histOpen.Clear(); }

    // ───────────── Deleting ─────────────

    readonly List<(string What, List<MeterHistory.Entry> Fights)> histGone = new(); // what was deleted since Lala opened, to undo it
    static string RunsWord(int n) => n == 1 ? T("1 partida", "1 run") : T($"{n} partidas", $"{n} runs");
    /// <summary>Deletes them at once: instead of a question before, there is a button to undo it after.</summary>
    void Discard(string what, IEnumerable<MeterHistory.Entry> fights, Action again)
    {
        var l = fights.ToList(); if (MeterHistory.Hide(l) == 0) { again(); return; }
        histGone.Add((what, l)); var left = histFight != null && histRun != null ? histRun.Fights.Where(f => !l.Contains(f)).ToList() : new();
        histFight = fightVs = null; histTrash = false; histBoss = null; histNight = null; fightTab = 0; histOpen.Clear(); if (left.Count == 0) histRun = null;
        ListSaved(); again();
    }
    /// <summary>What was just deleted, and the button to bring it back.</summary>
    void UndoBar(StackPanel page, Action again)
    {
        if (histGone.Count == 0) return; var (what, fights) = histGone[^1]; var two = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var undo = MakeButton(T("Deshacer", "Undo"), (_, _) => { MeterHistory.Hide(fights, true); histGone.RemoveAt(histGone.Count - 1); ListSaved(); again(); }, true); undo.Margin = new Thickness(0, 0, 8, 0); two.Children.Add(undo);
        var ok = MakeButton(T("Listo", "Done"), (_, _) => { histGone.Clear(); again(); }); ok.Margin = new Thickness(0); two.Children.Add(ok);
        page.Children.Add(new Border { Child = Spread(Txt(T("Borraste ", "You deleted ") + what, 13, bold: true), two), Padding = new Thickness(14, 8, 10, 8), Margin = new Thickness(0, 0, 0, 12), CornerRadius = new CornerRadius(9), Background = Hex(Panel_), BorderBrush = Hex(Styles.Accent), BorderThickness = new Thickness(1) });
    }

    // ───────────── The list ─────────────

    List<HistRun> Shown(List<HistRun> runs)
    {
        IEnumerable<HistRun> l = runs.Where(r => histKind switch { 1 => !Loose(r) && !IsRaidRun(r), 2 => !Loose(r) && IsRaidRun(r), 3 => Loose(r), _ => !Loose(r) }); string q = histFind.Trim().ToLowerInvariant();
        if (q != "") l = l.Where(r => (r.Place + " " + r.Difficulty).ToLowerInvariant().Contains(q) || r.Fights.Any(f => f.Boss.ToLowerInvariant().Contains(q) || f.Names.Contains(q)));
        return histOrder switch { 1 => l.Where(Finished).OrderBy(r => r.Seconds).ToList(), 2 => l.OrderByDescending(RunDps).ToList(), _ => l.ToList() };
    }

    /// <summary>The best run of each boss: by your DPS and by its time. Only with three or more, before that it says nothing.</summary>
    static (HashSet<HistRun> Dps, HashSet<HistRun> Fast) BestRuns(List<HistRun> runs)
    {
        var dps = new HashSet<HistRun>(); var fast = new HashSet<HistRun>();
        foreach (var g in runs.Where(r => !Loose(r) && Finished(r) && Bosses(r).Count() == 1).GroupBy(r => (Bosses(r).First().Boss, r.Place, r.Difficulty.StartsWith("Master") ? "Master" : r.Difficulty)).Where(g => g.Count() > 2 && !NoName(g.Key.Boss)))
        { dps.Add(g.MaxBy(RunDps)); fast.Add(g.MinBy(r => r.Seconds)); }
        return (dps, fast);
    }

    void RunsTab(StackPanel body, List<HistRun> runs, Action again)
    {
        var tools = new DockPanel { Margin = new Thickness(0, 0, 0, 2), LastChildFill = false }; var sum = new ContentControl { Focusable = false }; var list = new ContentControl { Focusable = false }; var best = BestRuns(runs);
        void Again() { histShown = 40; again(); }
        tools.Children.Add(Segmented(new[] { T("Todo", "All"), T("Mazmorras", "Dungeons"), "Raids", T("Otros", "Other") }, histKind, i => { histKind = i; Again(); }));
        var order = Segmented(new[] { T("Más nuevo", "Newest"), T("Más rápido", "Fastest"), T("Tu mejor DPS", "Your best DPS") }, histOrder, i => { histOrder = i; Again(); }); DockPanel.SetDock(order, Dock.Right); tools.Children.Add(order);
        var box = new TextBox { Text = histFind, FontSize = 12.5, Padding = new Thickness(8, 5, 8, 5), Background = Brushes.Transparent, Foreground = Hex(Styles.Ink), CaretBrush = Hex(Styles.Ink), BorderBrush = Hex(Styles.Line) };
        var hint = Txt(T("Buscar jefe, lugar o jugador", "Find a boss, place or player"), 12.5, Styles.Soft); hint.Margin = new Thickness(11, 0, 0, 0); hint.IsHitTestVisible = false;
        var find = new Grid { Width = 210, Margin = new Thickness(10, 0, 0, 0), Background = Hex("#141518") }; find.Children.Add(hint); find.Children.Add(box); tools.Children.Add(find);
        void Draw()
        {
            hint.Visibility = box.Text == "" ? Visibility.Visible : Visibility.Collapsed; var l = Shown(runs); int kills = l.Sum(r => Bosses(r).Count(b => b.Pulls.Any(p => p.Killed == 1))), wipes = l.Sum(r => r.Fights.Count(f => f.Killed == 0)); double top = l.Where(r => Bosses(r).Any(b => b.Pulls.Any(p => p.Killed == 1))).Select(RunDps).DefaultIfEmpty(0).Max();
            sum.Content = Figures((l.Count.ToString(), l.Count == 1 ? T("partida", "run") : T("partidas", "runs"), null), (kills.ToString(), T("jefes muertos", "bosses killed"), null), (wipes.ToString(), "wipes", wipes > 0 ? SoftBad : null), (top > 0 ? MeterLook.Short(top) : "–", T("tu mejor DPS en una partida", "your best DPS in a run"), top > 0 ? Gold : null));
            list.Content = RunRows(l, best, again, Draw);
        }
        box.TextChanged += (_, _) => { histFind = box.Text; histShown = 40; Draw(); };
        body.Children.Add(sum); body.Children.Add(tools); body.Children.Add(list); Draw();
    }

    static UniformGrid Figures(params (string Value, string Name, string Color)[] all)
    {
        var g = new UniformGrid { Rows = 1, Margin = new Thickness(0, 0, -8, 12) };
        foreach (var (v, n, c) in all) { var s = new StackPanel(); s.Children.Add(Txt(v, 21, c, true)); s.Children.Add(Txt(n, 12, Styles.Soft)); g.Children.Add(new Border { Child = s, Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(15, 8, 12, 10), CornerRadius = new CornerRadius(10), Background = Hex(Panel_), BorderBrush = Hex(Styles.Line), BorderThickness = new Thickness(1) }); }
        return g;
    }

    /// <summary>Rows in one card, with a thin line between them.</summary>
    static Border Rows(IEnumerable<FrameworkElement> rows)
    {
        var s = new StackPanel(); var l = rows.ToList();
        for (int i = 0; i < l.Count; i++) { if (l[i] is Border b) { b.CornerRadius = new CornerRadius(i == 0 ? 9 : 0, i == 0 ? 9 : 0, i == l.Count - 1 ? 9 : 0, i == l.Count - 1 ? 9 : 0); if (i > 0) { b.BorderBrush = Hex(Styles.Line); b.BorderThickness = new Thickness(0, 1, 0, 0); } } s.Children.Add(l[i]); }
        return new Border { Child = s, CornerRadius = new CornerRadius(10), Background = Hex(Panel_), BorderBrush = Hex(Styles.Line), BorderThickness = new Thickness(1) };
    }
    static Border Press(UIElement child, Action click)
    {
        var b = new Border { Child = child, Padding = new Thickness(13, 6, 14, 6), Background = Brushes.Transparent, Cursor = Cursors.Hand };
        b.MouseEnter += (_, _) => b.Background = Hex(Over); b.MouseLeave += (_, _) => b.Background = Brushes.Transparent; b.MouseLeftButtonUp += (_, _) => click(); return b;
    }
    /// <summary>A DPS with its bar under it, against the best ones around.</summary>
    static StackPanel DpsBar(double dps, double top, string name)
    {
        const double W = 140; var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Width = W }; var t = new TextBlock { TextAlignment = TextAlignment.Right };
        t.Inlines.Add(new System.Windows.Documents.Run(dps > 0 ? MeterLook.Short(dps) : "–") { FontSize = 14.5, FontWeight = FontWeights.SemiBold, Foreground = Hex(Styles.Ink) }); t.Inlines.Add(new System.Windows.Documents.Run("  " + name) { FontSize = 11.5, Foreground = Hex(Styles.Soft) }); s.Children.Add(t);
        var bar = new Grid { Height = 5, Margin = new Thickness(0, 4, 0, 0) }; bar.Children.Add(new Border { CornerRadius = new CornerRadius(2.5), Background = Hex("#2A2C32") }); if (dps > 0) bar.Children.Add(new Border { CornerRadius = new CornerRadius(2.5), Background = Hex(BossColor), HorizontalAlignment = HorizontalAlignment.Left, Width = Math.Clamp(W * dps / Math.Max(1, top), 4, W) }); s.Children.Add(bar); return s;
    }
    /// <summary>What most of them reach: one odd huge number must not leave the other bars at nothing.</summary>
    static double TopOf(IEnumerable<double> all) { var l = all.Where(x => x > 0).OrderBy(x => x).ToList(); return l.Count == 0 ? 1 : l[(int)((l.Count - 1) * .93)] * 1.1; }
    static Grid RowGrid(UIElement badge, UIElement left, UIElement mid, UIElement right)
    {
        var g = new Grid(); foreach (var w in new[] { new GridLength(48), new GridLength(1, GridUnitType.Star), GridLength.Auto, new GridLength(154), new GridLength(22) }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
        void Put(UIElement e, int c) { if (e == null) return; Grid.SetColumn(e, c); g.Children.Add(e); }
        if (badge is FrameworkElement f) f.HorizontalAlignment = HorizontalAlignment.Left; if (right is FrameworkElement r) r.HorizontalAlignment = HorizontalAlignment.Right;
        Put(badge, 0); Put(left, 1); Put(mid, 2); Put(right, 3); Put(Txt("›", 17, Styles.Soft, align: TextAlignment.Right), 4); return g;
    }
    static StackPanel Named(string title, string under, params UIElement[] beside)
    {
        var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; var line = new StackPanel { Orientation = Orientation.Horizontal }; line.Children.Add(Txt(title, 14, bold: true)); foreach (var b in beside) if (b != null) { ((FrameworkElement)b).Margin = new Thickness(8, 0, 0, 0); line.Children.Add(b); }
        s.Children.Add(line); s.Children.Add(Txt(under, 11.5, Styles.Soft)); return s;
    }
    static Border Star(string text) => new() { Child = new TextBlock { Text = "★ " + text, FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = Hex(Gold) }, BorderBrush = Tint(Gold, 0xB0), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(6, 0, 6, 1), VerticalAlignment = VerticalAlignment.Center };
    static StackPanel HowItEnded(HistRun r)
    {
        var s = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; var b = Bosses(r).ToList(); int k = b.Count(x => x.Pulls.Any(p => p.Killed == 1)); bool done = b.Count > 0 && k == b.Count;
        if (b.Count > 0 && !done) { var l = k > 0 ? Label(T($"{k} de {b.Count} jefes", $"{k} of {b.Count} bosses"), Gold) : b.Any(x => x.Pulls.Any(p => p.Killed == 0)) ? Label(T("Sin matar", "Not killed"), SoftBad) : null; if (l != null) { l.Margin = new Thickness(0, 0, 8, 0); s.Children.Add(l); } }
        s.Children.Add(TimeChip(r.Seconds, done, done ? T("Completada", "Cleared") : b.Count == 0 ? T("Sin jefe", "No boss") : T("Sin completar", "Not cleared"))); return s;
    }

    UIElement RunRows(List<HistRun> all, (HashSet<HistRun> Dps, HashSet<HistRun> Fast) best, Action again, Action more)
    {
        var s = new StackPanel(); if (all.Count == 0) { var none = Empty(histFind.Trim() != "" ? T("No hay partidas con eso.", "No runs with that.") : histKind == 0 ? T("Todavía no hay partidas de mazmorra ni raid. Lo demás está en «Otros».", "No dungeon or raid runs yet. The rest is in “Other”.") : T("Todavía no hay nada aquí.", "Nothing here yet.")); ((Border)none).Margin = new Thickness(0, 12, 0, 0); return none; }
        var l = all.Take(histShown).ToList(); double top = TopOf(l.Select(RunDps));
        FrameworkElement Row(HistRun r)
        {
            var (title, shape, color) = Face(r); string when = (histOrder == 0 ? "" : Day(r.From) + ", ") + r.From.ToString("HH:mm"), under = UnderRun(r, title); double lost = r.Fights.Max(f => f.Missing);
            return Press(RowGrid(Badge(shape, color, 34), Named(title, when + (under != "" ? "  ·  " + under : ""), best.Dps.Contains(r) ? Star(T("Tu mejor DPS", "Your best DPS")) : null, best.Fast.Contains(r) ? Star(T("La más rápida", "The fastest")) : null, lost > 0 ? Chip(T("Faltan datos", "Data missing"), MissingColor) : null), HowItEnded(r), DpsBar(RunDps(r), top, T("tu DPS", "your DPS"))), () => { OpenRun(r); again(); });
        }
        if (histOrder != 0) { s.Children.Add(new Border { Height = 12 }); s.Children.Add(Rows(l.Select(Row))); }
        else foreach (var day in l.GroupBy(r => r.From.Date))
        {
            string name = Day(day.Key); int n = all.Count(r => r.From.Date == day.Key); var head = new TextBlock { Margin = new Thickness(2, 14, 0, 7) };
            head.Inlines.Add(new System.Windows.Documents.Run(char.ToUpper(name[0]) + name[1..]) { FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = Hex(Styles.Ink) }); head.Inlines.Add(new System.Windows.Documents.Run("   " + (n == 1 ? T("1 partida", "1 run") : T($"{n} partidas", $"{n} runs"))) { FontSize = 12.5, Foreground = Hex(Styles.Soft) });
            var pull = day.FirstOrDefault(r => r.Fights.Any(IsPull)); UIElement link = null; if (pull != null && histKind != 3) { link = Link(T("Resumen de la noche  ›", "Night summary  ›"), () => OpenNight(pull.From, again)); ((FrameworkElement)link).VerticalAlignment = VerticalAlignment.Bottom; ((FrameworkElement)link).Margin = new Thickness(0, 0, 4, 7); }
            var links = new StackPanel { Orientation = Orientation.Horizontal }; if (link != null) links.Children.Add(link);
            if (histFind.Trim() == "") { var wipe = (FrameworkElement)Link(T("Borrar día", "Delete day"), () => Discard(RunsWord(n) + T(" de ", " from ") + (English ? name : name.ToLowerInvariant()), all.Where(r => r.From.Date == day.Key).SelectMany(r => r.Fights), again)); wipe.VerticalAlignment = VerticalAlignment.Bottom; wipe.Margin = new Thickness(16, 0, 4, 7); links.Children.Add(wipe); }
            s.Children.Add(Spread(head, links)); s.Children.Add(Rows(day.Select(Row)));
        }
        if (all.Count > l.Count) { var b = MakeButton(T("Ver más", "Show more"), (_, _) => { histShown += 40; more(); }); b.Margin = new Thickness(0, 14, 0, 0); b.HorizontalAlignment = HorizontalAlignment.Center; s.Children.Add(b); }
        return s;
    }

    // ───────────── Bosses and records ─────────────

    void BossesTab(StackPanel body, List<MeterHistory.Entry> all, Action again)
    {
        var l = all.Where(e => IsPull(e) && !NoName(e.Boss) && !(e.Scene != 0 && IsLoose(e.Scene))).Select(e => (E: e, P: Place(e.Scene, e.Master))).GroupBy(x => (x.E.Boss, x.P.Name, Dif: x.P.Difficulty.StartsWith("Master") ? "Master" : x.P.Difficulty)).OrderByDescending(g => g.Max(x => x.E.When)).Take(100).ToList();
        if (l.Count == 0) { body.Children.Add(Empty(T("Todavía no hay combates contra jefes guardados.", "No boss fights saved yet."))); return; }
        var note = Note(T("Tus jefes, del más reciente al más viejo, con tus mejores marcas. Haz clic en uno para ver sus pulls.", "Your bosses, the latest first, with your records. Click one to see its pulls.")); note.Margin = new Thickness(2, 0, 0, 10); body.Children.Add(note);
        static double Best(IEnumerable<MeterHistory.Entry> of) { var l = of.ToList(); return (l.Any(e => e.Killed == 1 && e.MyDamage > 0) ? l.Where(e => e.Killed == 1) : l).Max(MyDps); } // a wipe in the first seconds is all burst
        double top = TopOf(l.Select(g => Best(g.Select(x => x.E)))); var rows = new List<FrameworkElement>();
        foreach (var g in l)
        {
            var pulls = g.Select(x => x.E).OrderBy(e => e.When).ThenBy(e => e.Offset).ToList(); int kills = pulls.Count(e => e.Killed == 1); double fast = pulls.Where(e => e.Killed == 1).Select(e => e.Seconds).DefaultIfEmpty(0).Min(); string key = g.Key.ToString(); bool open = histBossOpen == key;
            var mid = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; var times = kills > 0 ? Label(kills == pulls.Count ? (kills == 1 ? T("Muerto 1 vez", "Killed once") : T($"Muerto {kills} veces", $"Killed {kills} times")) : T($"Muerto {kills} de {pulls.Count}", $"Killed {kills} of {pulls.Count}"), "#C3C8D1", "#25282E") : Label(T($"Mejor intento: {LeastLife(pulls) * 100:0}%", $"Best try: {LeastLife(pulls) * 100:0}%"), Gold);
            mid.Children.Add(times); if (fast > 0) { var t = TimeChip(fast, true, T("Tu muerte más rápida", "Your fastest kill")); t.Margin = new Thickness(8, 0, 0, 0); mid.Children.Add(t); }
            var row = Press(RowGrid(Badge("boss", pulls.Any(e => e.Raid) ? RaidColor : BossColor, 34), Named(BossName(g.Key.Boss), g.Key.Name + (g.Key.Dif != "" ? "  ·  " + g.Key.Dif : "")), mid, DpsBar(Best(pulls), top, T("tu mejor", "your best"))), () => { histBossOpen = open ? null : key; again(); });
            if (!open) { rows.Add(row); continue; }
            var s = new StackPanel(); s.Children.Add(row); var strip = new WrapPanel { Margin = new Thickness(14, 4, 14, 0) };
            foreach (var p in pulls.TakeLast(MostPulls)) strip.Children.Add(PullSquare(p, p.Killed == 1 ? MeterLook.Clock(p.Seconds) : p.Life >= 0 ? $"{p.Life * 100:0}%" : "?", false, () => { histRun = null; OpenFight(p); again(); }));
            s.Children.Add(strip); var tip = Note(T("Verde: en cuánto murió. Rojo: la vida que le quedó. Haz clic para abrir ese pull.", "Green: how long it took. Red: the life it had left. Click to open that pull.")); tip.Margin = new Thickness(0);
            var link = Link(T("Ver el progreso  ›", "See the progress  ›"), () => { histBoss = (pulls[^1].Scene, pulls[^1].Boss); again(); }); var foot = Spread(tip, link); foot.Margin = new Thickness(14, 2, 14, 11); s.Children.Add(foot); rows.Add(new Border { Child = s });
        }
        body.Children.Add(Rows(rows));
    }

    static Border PullSquare(MeterHistory.Entry p, string text, bool here, Action click)
    {
        bool dead = p.Killed == 1; string back = dead ? "#1F5A3C" : p.Killed == 0 ? "#5A2B28" : "#33363D", over = dead ? "#2A754F" : p.Killed == 0 ? "#763A35" : "#444852"; var (o, _) = Outcome(p);
        var b = new Border { MinWidth = 30, Height = 28, Padding = new Thickness(7, 0, 7, 0), Margin = new Thickness(0, 0, 5, 5), CornerRadius = new CornerRadius(7), Cursor = Cursors.Hand, Background = Hex(back), BorderThickness = new Thickness(1.5), BorderBrush = here ? Hex("#FFFFFF") : Brushes.Transparent, ToolTip = $"{Day(p.When)} {p.When:HH:mm} · {MeterLook.Clock(p.Seconds)}" + (o is "" or "?" ? "" : " · " + o) + $" · {MeterLook.Short(p.Dps)} DPS",
            Child = new TextBlock { Text = text, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = Hex(Styles.Ink), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
        b.MouseEnter += (_, _) => b.Background = Hex(over); b.MouseLeave += (_, _) => b.Background = Hex(back); b.MouseLeftButtonUp += (_, _) => click(); return b;
    }

    // ───────────── A run and its fights: the same top ─────────────

    /// <summary>The way back and the runs before and after, what this is, and its bosses with their pulls. The rest of the page goes under it.</summary>
    void RunTop(StackPanel page, HistRun r, MeterHistory.Entry e, List<HistRun> runs, Action again, UIElement actions, UIElement extra = null)
    {
        var list = Shown(runs); int at = r == null ? -1 : list.FindIndex(x => IsRun(x, r));
        var back = MakeButton("‹  " + (histBoss != null ? T("Progreso", "Progress") : histNight != null && e != null ? T("La noche", "The night") : T("Historial", "History")), (_, _) => { histFight = null; fightVs = null; if (histBoss == null && histNight == null) histRun = null; histTrash = false; again(); }); back.Margin = new Thickness(0); back.HorizontalAlignment = HorizontalAlignment.Left;
        var sides = new StackPanel { Orientation = Orientation.Horizontal }; void Side(string text, int to) { var b = MakeButton(text, (_, _) => { OpenRun(list[to]); again(); }); b.Margin = new Thickness(8, 0, 0, 0); b.IsEnabled = to >= 0 && to < list.Count; if (!b.IsEnabled) b.Opacity = .4; sides.Children.Add(b); }
        if (at >= 0 && histBoss == null) { int step = histOrder == 0 ? 1 : -1; Side(T("‹  Anterior", "‹  Previous"), at + step); Side(T("Siguiente  ›", "Next  ›"), at - step); } page.Children.Add(Spread(back, sides));

        var (title, shape, color) = r != null ? Face(r) : ("", "boss", BossColor); if (e != null && (e.Boss != "" || r == null || r.Fights.Count == 1)) { title = BossName(FightName(e)); shape = e.Boss != "" ? "boss" : "fight"; } else if ((e != null || histTrash) && Bosses(r).Any()) { title = T("Camino al jefe", "On the way to the boss"); shape = "road"; color = RoadColor; }
        var head = new Grid(); head.ColumnDefinitions.Add(new() { Width = GridLength.Auto }); head.ColumnDefinitions.Add(new()); head.ColumnDefinitions.Add(new() { Width = GridLength.Auto }); var badge = Badge(shape, color, 52); badge.Margin = new Thickness(0, 0, 14, 0); head.Children.Add(badge);
        var names = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; var line = new WrapPanel(); var name = Txt(title, 21, bold: true); name.Margin = new Thickness(0, 0, 10, 0); line.Children.Add(name);
        if (e != null) { if (e.Killed == 1) line.Children.Add(TimeChip(e.Seconds, true, T("Muerto", "Killed"))); else if (e.Killed == 0) line.Children.Add(Label(e.Life >= 0 ? T($"Wipe · le quedó {e.Life * 100:0}%", $"Wipe · {e.Life * 100:0}% left") : "Wipe", SoftBad)); } else if (r != null && !histTrash) line.Children.Add(HowItEnded(r));
        if (extra != null) line.Children.Add(extra); names.Children.Add(line); var when = e?.When ?? r.From; string place = r == null ? "" : (title != r.Place ? r.Place : "") + (r.Difficulty != "" ? (title != r.Place ? "  ·  " : "") + r.Difficulty : ""); int people = e?.Players ?? r.Fights.Max(f => f.Players);
        var under = Txt((place != "" ? place + "  ·  " : "") + Day(when) + ", " + when.ToString("HH:mm") + "  ·  " + (people == 1 ? T("1 jugador", "1 player") : T($"{people} jugadores", $"{people} players")), 12.5, Styles.Soft); under.Margin = new Thickness(0, 3, 0, 0); names.Children.Add(under); Grid.SetColumn(names, 1); head.Children.Add(names);
        var card = new StackPanel(); card.Children.Add(head); if (actions != null) { ((FrameworkElement)actions).HorizontalAlignment = HorizontalAlignment.Right; if (e == null) { Grid.SetColumn(actions, 2); head.Children.Add(actions); } else { ((FrameworkElement)actions).Margin = new Thickness(0); sides.Children.Insert(0, actions); } }
        page.Children.Add(new Border { Child = card, Margin = new Thickness(0, 12, 0, 12), Padding = new Thickness(15, 12, 15, 12), CornerRadius = new CornerRadius(12), Background = Hex(Panel_), BorderBrush = Hex(Styles.Line), BorderThickness = new Thickness(1) });
        if (r == null) return; var bosses = Bosses(r).ToList(); var trash = r.Fights.Where(f => f.Boss == "").ToList();
        if (r.Fights.Count > 1 && bosses.Count > 0)
        {
            var strip = new WrapPanel { Margin = new Thickness(0, 0, 0, 3) };
            void Tab(string t, string u, bool on, Border pic, Action go)
            {
                var s = new StackPanel { Orientation = Orientation.Horizontal }; if (pic != null) { pic.Margin = new Thickness(0, 0, 9, 0); s.Children.Add(pic); } var two = new StackPanel(); two.Children.Add(Txt(t, 13, bold: true)); two.Children.Add(Txt(u, 11.5, on ? "#C3C8D1" : Styles.Soft)); s.Children.Add(two); var rest = Hex(on ? Styles.AccentDark : Panel_);
                var b = new Border { Child = s, MinHeight = 48, Padding = new Thickness(11, 5, 13, 6), Margin = new Thickness(0, 0, 7, 7), CornerRadius = new CornerRadius(9), Cursor = Cursors.Hand, Background = rest, BorderBrush = Hex(on ? Styles.Accent : Styles.Line), BorderThickness = new Thickness(1) };
                b.MouseEnter += (_, _) => b.BorderBrush = Hex(Styles.Accent); b.MouseLeave += (_, _) => b.BorderBrush = Hex(on ? Styles.Accent : Styles.Line); b.MouseLeftButtonUp += (_, _) => { go(); again(); }; strip.Children.Add(b);
            }
            Tab(T("Toda la partida", "The whole run"), MeterLook.Clock(r.Seconds), e == null && !histTrash, null, () => { OpenRun(r); histFight = null; });
            foreach (var (boss, pulls) in bosses)
            {
                var kill = pulls.LastOrDefault(p => p.Killed == 1); int w = pulls.Count(p => p.Killed == 0);
                Tab(BossName(boss), (kill != null ? T("Muerto en ", "Killed in ") + MeterLook.Clock(kill.Seconds) : pulls.Any(p => p.Killed == 0) ? T("Sin matar", "Not killed") : MeterLook.Clock(pulls[^1].Seconds)) + (w > 0 ? "  ·  " + Wipes(w) : ""), e?.Boss == boss, Badge("boss", IsRaidRun(r) ? RaidColor : BossColor, 30), () => { histRun = r; OpenFight(kill ?? pulls[^1]); });
            }
            if (trash.Count > 0) Tab(T("Camino al jefe", "On the way"), trash.Count == 1 ? T("1 combate", "1 fight") : T($"{trash.Count} combates", $"{trash.Count} fights"), histTrash || e is { Boss: "" }, Badge("road", RoadColor, 30), () => { OpenRun(r); histFight = null; histTrash = true; });
            page.Children.Add(strip);
        }
        var of = e == null || e.Boss == "" ? new() : r.Fights.Where(f => f.Boss == e.Boss).ToList(); if (of.Count < 2) return;
        var row = new WrapPanel { Margin = new Thickness(0, 0, 0, 5) }; var word = Txt("Pulls", 12.5, Styles.Soft); word.Margin = new Thickness(2, 0, 9, 5); row.Children.Add(word);
        for (int i = 0; i < of.Count; i++) { var p = of[i]; row.Children.Add(PullSquare(p, p.Killed == 1 ? "✓" : (i + 1).ToString(), p == e, () => { OpenFight(p); again(); })); }
        if (of.Any(IsPull) && histBoss == null) { var link = (TextBlock)Link(T("Ver el progreso  ›", "See the progress  ›"), () => { histBoss = (e.Scene, e.Boss); histFight = null; again(); }); link.Margin = new Thickness(8, 0, 0, 5); row.Children.Add(link); }
        page.Children.Add(row);
    }

    /// <summary>The figures of a run or a fight. Those that can be pressed change what is under them.</summary>
    static UniformGrid Buttons(params (string Name, string Value, string Color, bool On, Action Go)[] all)
    {
        var g = new UniformGrid { Rows = 1, Margin = new Thickness(0, 0, -7, 10) };
        foreach (var (n, v, c, on, go) in all)
        {
            var s = new StackPanel(); s.Children.Add(Txt(n, 12, on ? "#C3C8D1" : Styles.Soft)); s.Children.Add(Txt(v, 19, c, true)); var b = new Border { Child = s, Margin = new Thickness(0, 0, 7, 0), Padding = new Thickness(13, 8, 10, 9), CornerRadius = new CornerRadius(9), Background = Hex(on ? Styles.AccentDark : Panel_), BorderBrush = Hex(on ? Styles.Accent : Styles.Line), BorderThickness = new Thickness(1) };
            if (go != null) { b.Cursor = Cursors.Hand; b.MouseEnter += (_, _) => b.BorderBrush = Hex(Styles.Accent); b.MouseLeave += (_, _) => b.BorderBrush = Hex(on ? Styles.Accent : Styles.Line); b.MouseLeftButtonUp += (_, _) => go(); } g.Children.Add(b);
        }
        return g;
    }
    /// <summary>How you did, in one sentence.</summary>
    static TextBlock YouDid(int place, int of, double dps, long deaths)
    {
        var t = new TextBlock { FontSize = 14, Foreground = Hex(Styles.Ink), Margin = new Thickness(2, 0, 0, 8), TextWrapping = TextWrapping.Wrap }; void Add(string s, bool gold = false) => t.Inlines.Add(new System.Windows.Documents.Run(s) { Foreground = Hex(gold ? Gold : Styles.Ink), FontWeight = gold ? FontWeights.SemiBold : FontWeights.Normal });
        string nth = place % 100 is 11 or 12 or 13 ? "th" : (place % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" };
        Add(T("Quedaste ", "You were ")); Add(T($"{place}.º de {of}", $"{place}{nth} of {of}"), true); Add(T(" en daño, con ", " in damage, with ")); Add(MeterLook.Short(dps), true); Add(T(" de DPS", " DPS") + (deaths == 0 ? T(" y sin morir.", " and no deaths.") : deaths == 1 ? T(" y 1 muerte.", " and 1 death.") : T($" y {deaths} muertes.", $" and {deaths} deaths."))); return t;
    }

    sealed class OverRun { public string Name; public int Class; public bool Me; public long Damage, Heal, Taken, Deaths; public readonly Dictionary<(int, bool), (long Damage, long Heal)> Skills = new(); }
    Meter.Fight Light(MeterHistory.Entry e) => lightRead.TryGetValue((e.File, e.Offset), out var f) ? f : lightRead[(e.File, e.Offset)] = MeterHistory.Load(e, true);
    List<OverRun> Together(List<MeterHistory.Entry> fights)
    {
        var all = new Dictionary<string, OverRun>();
        foreach (var p in fights.Select(Light).Where(f => f != null).SelectMany(f => f.People.Values))
        {
            bool me = p.Uuid == -1; string key = me ? "\u0001" : p.Name; if (!all.TryGetValue(key, out var o)) all[key] = o = new() { Name = p.Name == "" ? "?" : p.Name, Class = p.Class, Me = me }; if (p.Class != 0) o.Class = p.Class;
            o.Damage += p.Damage[0]; o.Heal += p.Heal; o.Taken += p.Taken; o.Deaths += p.Deaths; foreach (var k in p.Skills.Values) { var was = o.Skills.GetValueOrDefault((k.Id, k.Buff)); o.Skills[(k.Id, k.Buff)] = (was.Damage + k.Damage[0], was.Heal + k.Heal); }
        }
        return all.Values.Where(o => o.Damage > 0 || o.Heal > 0).ToList();
    }
    /// <summary>A color behind a row, as long as its share of the best one.</summary>
    static Grid Behind(UIElement row, Color color, double share, double width, Thickness pad) { var g = new Grid { Margin = new Thickness(-pad.Left, -pad.Top, -pad.Right, -pad.Bottom) }; g.Children.Add(new Border { Background = Tint(color, 0x48), CornerRadius = new CornerRadius(7), HorizontalAlignment = HorizontalAlignment.Left, Width = Math.Max(4, width * Math.Clamp(share, 0, 1)) }); g.Children.Add(new Border { Child = row, Padding = pad }); return g; }

    /// <summary>What hurt in a fight: its deaths, and what hit each one. Kept without the rest of the fight, which is big.</summary>
    sealed record Hurts(List<(Meter.Fighter P, Meter.Fall X)> Falls, List<(string Who, Meter.Skill Hit)> Wounds);
    readonly Dictionary<(string, long), Hurts> hurtsRead = new(); // of the fights of the run being looked at
    Hurts HurtsOf(MeterHistory.Entry e)
    {
        if (hurtsRead.TryGetValue((e.File, e.Offset), out var l)) return l; var people = MeterHistory.Load(e)?.People.Values.ToList() ?? new();
        return hurtsRead[(e.File, e.Offset)] = new(people.SelectMany(p => p.Falls.Select(x => (P: new Meter.Fighter { Uuid = p.Uuid, Name = p.Name, Class = p.Class }, X: x))).OrderBy(x => x.X.At).ToList(), people.SelectMany(p => p.Wounds.Values.Select(k => (p.Uuid == -1 ? "\u0001" : p.Name, k))).ToList());
    }
    List<(Meter.Fighter P, Meter.Fall X)> FallsOf(MeterHistory.Entry e) => e.Deaths == 0 ? new() : HurtsOf(e).Falls;
    /// <summary>What hit one player (or everybody) in several fights, the same hit added up.</summary>
    UIElement WoundsTable(List<MeterHistory.Entry> fights, string who, double secs)
    {
        var l = fights.SelectMany(e => HurtsOf(e).Wounds).Where(x => who == null || x.Who == who).Select(x => x.Hit).GroupBy(k => HitName(histNames, k.Id, k.Buff)).Select(g => { var one = g.MaxBy(k => k.Taken); return (new Meter.Skill { Id = one.Id, Buff = one.Buff, Hits = g.Sum(k => k.Hits), Max = g.Max(k => k.Max) }, g.Sum(k => k.Taken)); }).ToList();
        if (l.Count > 0) return SmallTable(l, l.Sum(x => x.Item2), secs, true);
        var none = Txt(T("Se guardó sin el detalle de los golpes.", "Saved without the detail of the hits."), 12, Styles.Soft); none.Margin = new Thickness(66, 7, 11, 8); return none;
    }
    /// <summary>Every death of several fights, by fight: what killed each one, and the blows before it.</summary>
    void DeathsTogether(StackPanel page, List<MeterHistory.Entry> fights, Action again)
    {
        var l = fights.Where(e => e.Deaths > 0).Select(e => (E: e, Falls: FallsOf(e))).ToList(); var falls = l.SelectMany(x => x.Falls).ToList(); int k = 0;
        if (falls.Count > 0) { var cap = Caption(T("De qué murieron", "What they died to"), 14); page.Children.Add(cap); var note = Note(T("Haz clic en una muerte para ver los golpes que recibió antes.", "Click a death to see the hits taken before it.")); note.Margin = new Thickness(2, 0, 0, 8); page.Children.Add(note); WhatKilled(page, falls); }
        foreach (var (e, of) in l)
        {
            if (fights.Count > 1)
            {
                var pulls = fights.Where(x => x.Boss == e.Boss).ToList(); string name = BossName(FightName(e)) + (e.Boss != "" && pulls.Count > 1 ? $"  ·  pull {pulls.IndexOf(e) + 1}" : "") + "  ·  " + e.When.ToString("HH:mm") + (e.Killed == 0 ? "  ·  " + Outcome(e).Text : "");
                var link = Link(T("Ver la pelea  ›", "See the fight  ›"), () => { OpenFight(e); again(); }); var line = Spread(Txt(name, 13, bold: true), link); line.Margin = new Thickness(2, 8, 4, 6); page.Children.Add(line);
            }
            foreach (var (p, x) in of) page.Children.Add(FallRow(p, x, k++, again));
            if (of.Count < e.Deaths) page.Children.Add(Note(of.Count == 0 ? T("Esta pelea se guardó sin el detalle de sus muertes.", "This fight was saved without the detail of its deaths.") : T($"De {e.Deaths - of.Count} de sus muertes no quedó el detalle.", $"{e.Deaths - of.Count} of its deaths were saved without detail.")));
        }
    }

    /// <summary>The figures of several fights taken together, and the table of the group by the one chosen.</summary>
    void GroupTogether(StackPanel page, List<MeterHistory.Entry> fights, Action again, List<MeterHistory.Entry> way = null)
    {
        var all = Together(fights); double secs = Math.Max(1, fights.Sum(f => f.Seconds)); long dead = all.Sum(o => o.Deaths); void By(int i) { histBy = i; fallOpen = 0; histOpen.Clear(); again(); }
        page.Children.Add(Buttons((fights.All(f => f.Boss != "") ? T("Tiempo contra jefes", "Time on bosses") : T("Tiempo peleando", "Time fighting"), MeterLook.Clock(secs), null, false, null), (T("DPS del grupo", "Group DPS"), MeterLook.Short(all.Sum(o => o.Damage) / secs), null, histBy == 0, () => By(0)), (T("Curación/s", "Healing/s"), MeterLook.Short(all.Sum(o => o.Heal) / secs), null, histBy == 1, () => By(1)),
            (T("Recibido/s", "Taken/s"), MeterLook.Short(all.Sum(o => o.Taken) / secs), null, histBy == 2, () => By(2)), (T("Muertes", "Deaths"), dead.ToString(), dead > 0 ? SoftBad : null, histBy == 3, () => By(3))));
        var by = all.OrderByDescending(o => o.Damage).ToList(); if (by.FindIndex(o => o.Me) is >= 0 and var mine && by[mine].Damage > 0) page.Children.Add(YouDid(mine + 1, by.Count(o => o.Damage > 0), by[mine].Damage / secs, by[mine].Deaths));
        long Of(OverRun o) => histBy switch { 1 => o.Heal, 2 => o.Taken, 3 => o.Deaths, _ => o.Damage }; var l = all.Where(o => Of(o) > 0).OrderByDescending(Of).Take(24).ToList(); int more = histBy == 3 ? way?.Sum(f => f.Deaths) ?? 0 : 0;
        void OnTheWay() { if (more == 0) return; var link = (TextBlock)Link(more == 1 ? T("Hubo 1 muerte más en el camino al jefe  ›", "There was 1 more death on the way to the boss  ›") : T($"Hubo {more} muertes más en el camino al jefe  ›", $"There were {more} more deaths on the way to the boss  ›"), () => { histTrash = true; fallOpen = 0; again(); }); link.HorizontalAlignment = HorizontalAlignment.Left; link.Margin = new Thickness(2, 10, 0, 4); page.Children.Add(link); }
        if (l.Count == 0) { page.Children.Add(Empty(histBy == 3 ? T("Nadie murió.", "Nobody died.") : T("Nada que mostrar.", "Nothing to show."))); OnTheWay(); return; }
        double[] w = { 28, 28, 0, 100, 100, 62, 76, 84 }; long top = Math.Max(1, Of(l[0])), total = Math.Max(1, l.Sum(Of)); void Cell(Grid g, int i, string text, double size, string color, bool bold = false) { var t = Txt(text, size, color, bold, i < 3 ? TextAlignment.Left : TextAlignment.Right); Grid.SetColumn(t, i); g.Children.Add(t); }
        var head = Cols(w); head.Margin = new Thickness(12, 2, 12, 5); Cell(head, 2, T("Jugador", "Player"), 11.5, Styles.Soft); string[] cols = { histBy switch { 1 => "HPS", 2 or 3 => T("Recibido/s", "Taken/s"), _ => "DPS" }, histBy switch { 1 => T("Curación", "Healing"), 2 or 3 => T("Recibido", "Taken"), _ => T("Daño", "Damage") }, "%", T("Muertes", "Deaths") }; for (int i = 0; i < 4; i++) Cell(head, 3 + i, cols[i], 11.5, Styles.Soft); page.Children.Add(head);
        for (int i = 0; i < l.Count; i++)
        {
            var o = l[i]; var g = Cols(w); var color = MeterPanel.ColorOf(o.Class); long v = histBy == 3 ? o.Taken : Of(o); bool can = histBy < 3; string key = o.Me ? "\u0001" : o.Name;
            Cell(g, 0, (i + 1).ToString(), 12, i == 0 ? Gold : "#C3C8D1", i == 0); var em = ClassPic(o.Class, 19); em.HorizontalAlignment = HorizontalAlignment.Left; Grid.SetColumn(em, 1); g.Children.Add(em); Cell(g, 2, o.Name + (o.Me ? T("  (tú)", "  (you)") : ""), 13.5, o.Me ? "#FFFFFF" : Styles.Ink, true); Cell(g, 3, MeterLook.Short(v / secs), 13.5, null, true); Cell(g, 4, MeterLook.Short(v), 12.5, "#C3C8D1"); Cell(g, 5, $"{100.0 * Of(o) / total:0}%", 12.5, "#C3C8D1"); Cell(g, 6, o.Deaths > 0 ? o.Deaths.ToString() : "–", 12.5, o.Deaths > 0 ? SoftBad : Styles.Soft);
            var into = fights.Where(f => FindIn(f, key) != null).ToList(); string pick = "\u0002" + key;
            if (into.Count > 0) { var see = SeeButton(() => { if (into.Count == 1) SeeIn(into[0], key); else { if (!histOpen.Remove(pick)) histOpen.Add(pick); again(); } }); Grid.SetColumn(see, 7); g.Children.Add(see); }
            var pad = new Thickness(11, 7, 11, 7); var s = new StackPanel(); s.Children.Add(Behind(g, color, (double)Of(o) / top, 898, pad)); ((Grid)s.Children[0]).Margin = new Thickness(0);
            if (into.Count > 1 && histOpen.Contains(pick)) s.Children.Add(WhichFight(fights, into, key));
            if (can && histOpen.Contains(key)) { var t = histBy == 2 ? WoundsTable(fights, key, secs) : TopSkills(o, color); if (t is StackPanel st) st.Margin = new Thickness(st.Margin.Left, 7, 11, 8); s.Children.Add(t); }
            var b = new Border { Child = s, Margin = new Thickness(0, 0, 0, 4), CornerRadius = new CornerRadius(8), Background = Hex(Panel_), BorderThickness = new Thickness(1), BorderBrush = o.Me ? Hex(Styles.Accent) : Brushes.Transparent };
            if (can) { b.Cursor = Cursors.Hand; b.ToolTip = histBy == 2 ? T("Ver qué le pegó", "See what hit them") : T("Ver sus habilidades", "View their skills"); b.MouseEnter += (_, _) => b.Background = Hex("#23262B"); b.MouseLeave += (_, _) => b.Background = Hex(Panel_); b.MouseLeftButtonUp += (_, _) => { if (!histOpen.Remove(key)) histOpen.Add(key); again(); }; }
            page.Children.Add(b);
        }
        if (histBy == 2) { page.Children.Add(Caption(T("Con qué le pegaron al grupo", "What hit the group"), 14)); var t = WoundsTable(fights, null, secs); if (t is StackPanel st) { st.Margin = new Thickness(0); page.Children.Add(Card(st)); } else page.Children.Add(t); }
        if (histBy == 3) { DeathsTogether(page, fights, again); OnTheWay(); }
    }
    /// <summary>A player of the table of several fights, in one of them. You go by who you are, the rest by name.</summary>
    Meter.Fighter FindIn(MeterHistory.Entry e, string key) => InFight(Light(e), key);
    static Meter.Fighter InFight(Meter.Fight f, string key) => f?.People.Values.FirstOrDefault(p => key == "\u0001" ? p.Uuid == -1 : p.Uuid != -1 && (p.Name == "" ? "?" : p.Name) == key);
    void SeeIn(MeterHistory.Entry e, string key) { var f = MeterHistory.Load(e); if (InFight(f, key) is { } p) SeePlayer(e, f, p, null); }
    /// <summary>With several fights, which one to see the detail of.</summary>
    UIElement WhichFight(List<MeterHistory.Entry> fights, List<MeterHistory.Entry> into, string key)
    {
        var row = new WrapPanel { Margin = new Thickness(66, 7, 11, 4) }; var ask = Txt(T("¿De qué pelea?", "Which fight?"), 12.5, Styles.Soft); ask.Margin = new Thickness(0, 0, 9, 5); row.Children.Add(ask);
        foreach (var e in into)
        {
            var same = fights.Where(x => x.Boss == e.Boss).ToList(); string name = (e.Boss == "" ? T("Combate", "Fight") + " " + (same.IndexOf(e) + 1) : BossName(FightName(e)) + (same.Count > 1 ? $"  ·  pull {same.IndexOf(e) + 1}" : "")) + "  ·  " + MeterLook.Clock(e.Seconds);
            var b = new Border { Child = Txt(name, 12.5, Styles.Ink), Tag = "see", Padding = new Thickness(10, 3, 10, 4), Margin = new Thickness(0, 0, 6, 5), CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1), BorderBrush = Hex(Styles.Accent), Background = Hex(Styles.AccentDark), Cursor = Cursors.Hand };
            b.MouseEnter += (_, _) => b.Background = Hex(Styles.Accent); b.MouseLeave += (_, _) => b.Background = Hex(Styles.AccentDark); b.MouseLeftButtonUp += (_, x) => { x.Handled = true; SeeIn(e, key); }; row.Children.Add(b);
        }
        return row;
    }
    UIElement TopSkills(OverRun o, Color color)
    {
        var box = new StackPanel { Margin = new Thickness(66, 7, 11, 8) }; bool heal = histBy == 1; var l = o.Skills.Select(k => (k.Key, V: heal ? k.Value.Heal : k.Value.Damage)).Where(k => k.V > 0).OrderByDescending(k => k.V).Take(8).ToList(); if (l.Count == 0) { box.Children.Add(Txt(T("Sin habilidades guardadas.", "No skills saved."), 12, Styles.Soft)); return box; }
        long all = Math.Max(1, heal ? o.Heal : o.Damage);
        foreach (var ((id, buff), v) in l)
        {
            var g = Cols(26, 220, 0, 90, 54); g.Margin = new Thickness(0, 2, 0, 2); g.Children.Add(GameIcon(SkillPic(histNames, id, buff), 18)); void C(int i, string t, string c) { var x = Txt(t, 12.5, c, false, i == 1 ? TextAlignment.Left : TextAlignment.Right); Grid.SetColumn(x, i); g.Children.Add(x); } C(1, HitName(histNames, id, buff), Styles.Ink); C(3, MeterLook.Short(v), "#C3C8D1"); C(4, $"{100.0 * v / all:0}%", Styles.Soft);
            var bar = new Border { Height = 6, CornerRadius = new CornerRadius(3), Background = Tint(color, 0xD0), HorizontalAlignment = HorizontalAlignment.Left, Width = Math.Max(3, 400.0 * v / l[0].V), Margin = new Thickness(10, 0, 0, 0) }; Grid.SetColumn(bar, 2); g.Children.Add(bar); box.Children.Add(g);
        }
        return box;
    }

    void HistRunPage(StackPanel page, List<HistRun> runs, Action again)
    {
        var r = histRun = runs.FirstOrDefault(x => IsRun(x, histRun)) ?? histRun; UIElement night = null; if (r.Fights.Any(IsPull)) { var b = MakeButton(T("Resumen de la noche", "Night summary"), (_, _) => OpenNight(r.From, again)); b.Margin = new Thickness(0); b.VerticalAlignment = VerticalAlignment.Center; night = b; }
        var acts = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; if (night != null) acts.Children.Add(night); var del = MakeButton(T("Borrar partida", "Delete run"), (_, _) => Discard(RunName(r), r.Fights, again)); del.Margin = new Thickness(8, 0, 0, 0); acts.Children.Add(del);
        var bosses = Bosses(r).ToList(); if (bosses.Count == 0) histTrash = false; var fights = histTrash ? r.Fights.Where(f => f.Boss == "").ToList() : bosses.Count > 0 ? r.Fights.Where(f => f.Boss != "").ToList() : r.Fights;
        UndoBar(page, again); RunTop(page, r, null, runs, again, acts); GroupTogether(page, fights, again, histTrash || bosses.Count == 0 ? null : r.Fights.Where(f => f.Boss == "").ToList());
        if (histTrash || bosses.Count == 0) { page.Children.Add(Caption(T("Todos los combates", "All fights"), 16)); foreach (var f in fights.AsEnumerable().Reverse()) page.Children.Add(FightRow(f, null, 0, again)); return; }
        page.Children.Add(new Border { Height = 10 }); RunLine(page, r, again); if (bosses.Count(b => b.Pulls.Any(p => p.Killed == 1)) > 1) RunGroup(page, r, bosses, Light);
    }

    /// <summary>Test: draws every run and its fights and presses all that can be pressed, and writes down what went wrong.</summary>
    void HistTour(List<HistRun> runs, string file)
    {
        var bad = new List<string>(); int pages = 0, presses = 0; histKind = 0;
        IEnumerable<FrameworkElement> All(DependencyObject o) { foreach (var c in LogicalTreeHelper.GetChildren(o).OfType<DependencyObject>()) { if (c is FrameworkElement f) yield return f; foreach (var x in All(c)) yield return x; } }
        void Try(string what, bool press, Action set)
        {
            try
            {
                set(); var page = HistoryContent(() => { }); pages++; if (!press) return;
                foreach (var x in All(page).Where(f => f is Border or TextBlock && f.Cursor == Cursors.Hand && f.Tag as string != "see").ToList()) { set(); x.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent }); presses++; HistoryContent(() => { }); pages++; }
            }
            catch (Exception e) { bad.Add(what + ": " + e.Message + " " + e.StackTrace?.Split('\n')[0]); }
        }
        void Clear() { histRun = null; histFight = null; histBoss = null; histNight = null; histTrash = false; fightTab = 0; histTab = 0; histBy = 0; histOrder = 0; histFind = ""; histBossOpen = null; histOpen.Clear(); }
        foreach (var r in runs) { Try(r.From + " " + r.Place, false, () => { Clear(); OpenRun(r); }); if (r.Fights.Count > 1) Try(r.From + " way", false, () => { Clear(); OpenRun(r); histFight = null; histTrash = true; }); }
        var some = runs.Where(r => !Loose(r)).ToList(); var raid = some.FirstOrDefault(r => IsRaidRun(r) && r.Fights.Count > 3) ?? some[0]; var tower = some.FirstOrDefault(r => r.Tower); Try("run", true, () => { Clear(); OpenRun(some[1]); }); Try("raid", true, () => { Clear(); OpenRun(raid); }); Try("raid taken", true, () => { Clear(); OpenRun(raid); histFight = null; histBy = 2; }); Try("raid deaths", true, () => { Clear(); OpenRun(raid); histFight = null; histBy = 3; }); foreach (var r in runs.Where(r => r.Fights.Count > 1)) { Try(r.From + " deaths", false, () => { Clear(); OpenRun(r); histFight = null; histBy = 3; }); Try(r.From + " taken", false, () => { Clear(); OpenRun(r); histFight = null; histBy = 2; }); } if (tower != null) Try("tower", true, () => { Clear(); OpenRun(tower); });
        Try("fight", true, () => { Clear(); OpenRun(some[1]); histFight = some[1].Fights[^1]; }); Try("bosses", false, () => { Clear(); histTab = 1; }); for (int k = 0; k < 4; k++) { int q = k; Try("list " + q, false, () => { Clear(); histKind = q; histOrder = q % 3; }); }
        System.IO.File.WriteAllLines(file, new[] { $"runs {runs.Count}, pages {pages}, presses {presses}, wrong {bad.Count}" }.Concat(bad).Concat(runs.Select(r => $"{(Loose(r) ? "o" : "d")}|{r.From:yyyy-MM-dd HH:mm:ss}|{r.Place}|{r.Difficulty}|{r.Fights.Count}|{string.Join(",", r.Fights.Where(f => f.Boss != "").Select(f => f.Boss))}"))); Clear(); histKind = 0;
    }

    /// <summary>Test: builds the detail each button of the table of a run would open, without opening any window.</summary>
    void HistSee(List<HistRun> runs, string file)
    {
        int rows = 0, details = 0, gear = 0; var bad = new List<string>();
        foreach (var r in runs.Take(60))
        {
            foreach (var o in Together(r.Fights)) { rows++; if (!r.Fights.Any(e => FindIn(e, o.Me ? "\u0001" : o.Name) != null)) bad.Add($"{r.From:s} row without fight"); }
            foreach (var e in r.Fights)
            {
                var f = MeterHistory.Load(e); foreach (var q in Light(e).People.Values.Where(p => p.Damage[0] > 0 || p.Heal > 0))
                    try { var p = InFight(f, q.Uuid == -1 ? "\u0001" : q.Name == "" ? "?" : q.Name); if (p == null || q.Name != "" && p.Uuid != q.Uuid) { bad.Add($"{e.When:s} other player"); continue; } var d = FromMeter(m => Details(m, p.Uuid, f, which: Meter.All)); if (d == null) bad.Add($"{e.When:s} no detail"); else { details++; if (d.Gear?.Count > 0) gear++; } } catch (Exception x) { bad.Add($"{e.When:s} {x.Message}"); }
            }
        }
        System.IO.File.WriteAllLines(file, new[] { $"rows {rows}, details {details}, with gear {gear}, wrong {bad.Count}" }.Concat(bad.Take(40)));
    }

    /// <summary>Test (on a copy of the fights): presses the buttons that delete and undo, and writes down how many runs and fights are left each time.</summary>
    void HistErase(string file)
    {
        var log = new List<string>(); UIElement now = null; int All() => MeterHistory.List(9999).Count; void Again() => now = HistoryContent(Again);
        string Sum() => string.Join(" ", System.IO.Directory.GetFiles(MeterHistory.Folder, "*.txt").Select(x => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.IO.File.ReadAllBytes(x)))[..6]));
        IEnumerable<DependencyObject> In(DependencyObject o) { foreach (var k in LogicalTreeHelper.GetChildren(o).OfType<DependencyObject>()) { yield return k; foreach (var x in In(k)) yield return x; } }
        void Say(string what) => log.Add($"{what}: fights {All()}, runs {Runs(Settled(MeterHistory.List(9999))).Count}, where '{HistWhere}', bar '{In(now).OfType<TextBlock>().FirstOrDefault(t => t.Text.StartsWith("Borraste"))?.Text}' {Sum()}");
        void Push(string text) { var b = In(now).OfType<Button>().FirstOrDefault(x => x.Content as string == text); if (b == null) { log.Add("NO BUTTON " + text); return; } b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Say(text); }
        void Tap(string text) { var t = In(now).OfType<TextBlock>().FirstOrDefault(x => x.Text == text); if (t == null) { log.Add("NO LINK " + text); return; } t.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent }); Say(text); }
        Again(); Say("start"); var some = Runs(Settled(MeterHistory.List(9999))).Where(r => !Loose(r)).ToList(); var big = some.First(r => r.Fights.Count > 2); log.Add($"run of {big.Fights.Count}");
        OpenRun(big); Again(); Push("Borrar partida"); Push("Deshacer");
        OpenRun(big); OpenFight(big.Fights[^1]); Again(); Push("Borrar pelea"); Push("Deshacer");
        histRun = null; histFight = null; Again(); Tap("Borrar día"); Tap("Borrar día"); Push("Deshacer"); Push("Deshacer");
        OpenRun(big); Again(); Push("Borrar partida"); var one = some.First(r => r.Fights.Count == 1); OpenRun(one); Again(); Push("Borrar partida"); log.Add($"one of {one.From:s}"); Push("Listo"); MeterHistory.Sweep(); Say("swept"); log.Add("bad " + MeterHistory.List(9999).Count(e => MeterHistory.Load(e) == null)); MeterHistory.Sweep(); Say("swept again");
        System.IO.File.WriteAllLines(file, log);
    }

    /// <summary>Each page opens at its top, and the list comes back where it was left.</summary>
    void HistScroll(ContentControl host, string was, string now)
    {
        if (was == now) return; DependencyObject d = host; while (d != null && d is not ScrollViewer) d = VisualTreeHelper.GetParent(d); if (d is not ScrollViewer s) return;
        if (was == "") histListAt = s.VerticalOffset; double to = now == "" ? histListAt : 0; Dispatcher.BeginInvoke(() => s.ScrollToVerticalOffset(to), System.Windows.Threading.DispatcherPriority.Loaded);
    }
    string HistWhere => histFight != null ? "f" + histFight.File + histFight.Offset : histBoss != null ? "b" + histBoss : histNight != null ? "n" : histRun != null ? "r" + histRun.From + histTrash : "";
}
