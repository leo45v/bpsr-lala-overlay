using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>
/// The history of saved fights: dungeon runs grouped by day, each run with its bosses and their numbered pulls (killed or not),
/// and each fight with its chart, players and skills. Fights are read from disk only while the page is open.
/// </summary>
public partial class App
{
    const int HistoryPage = 11;
    Action<bool> historyShown;
    bool histDelete = Environment.GetCommandLineArgs().Contains("--history-delete"); // the delete buttons are open
    int histTab; HistRun histRun; MeterHistory.Entry histFight; readonly HashSet<string> histOpen = new();
    Meter histNames; internal static (int Run, bool Fight)? histPick; internal static string sharePhoto; // names of places, monsters and skills; let go when the page is hidden
    static readonly string Good = "#43D17A", Bad = "#FF6B5E", Grey = "#6E737C";

    sealed class HistRun
    {
        public int Scene, Master; public string Place = "", Difficulty = ""; public bool Dungeon; public DateTime From, To;
        public readonly List<MeterHistory.Entry> Fights = new();
        public double Seconds => Math.Max(1, (To - From).TotalSeconds);
        public long MyDamage => Fights.Sum(f => f.MyDamage);
        public double MySeconds => Math.Max(1, Fights.Where(f => f.MyDamage > 0).Sum(f => f.Seconds));
    }

    UIElement BuildHistory()
    {
        var host = new ContentControl();
        void Fill() => host.Content = HistoryContent(Fill);
        historyShown = on =>
        {
            if (!on) { host.Content = null; histNames = null; pullsRead.Clear(); buffIcons = null; IconStore.Release(); return; }
            histNames ??= new Meter();
            Fill();
        };
        return host;
    }

    // The game's table has one place for every Master level, and calls it «Master 1»: the level is the one saved with the fight, or none if it was not saved.
    (string Name, string Difficulty, bool Dungeon) Place(int scene, int master = 0) { var p = PlaceOf(scene); return p.Difficulty == "Master 1" ? (p.Name, master > 0 ? $"Master {master}" : "Master", p.Dungeon) : p; }
    static int SameMaster(IEnumerable<MeterHistory.Entry> of) { var l = of.Select(e => e.Master).Distinct().Take(2).ToList(); return l.Count == 1 ? l[0] : 0; }
    (string Name, string Difficulty, bool Dungeon) PlaceOf(int scene) =>
        scene == 0 ? (T("Lugar desconocido", "Unknown place"), "", false) : histNames.Scenes.TryGetValue(scene, out var s) ? s : (T($"Lugar {scene}", $"Place {scene}"), "", false);

    /// <summary>Fights one after the other in the same place, with less than 15 minutes between them, are one run.</summary>
    List<HistRun> Runs(List<MeterHistory.Entry> all)
    {
        var runs = new List<HistRun>(); HistRun run = null;
        foreach (var e in all.OrderBy(x => x.When))
        {
            if (run == null || run.Scene != e.Scene || run.Master != e.Master || (e.When - run.To).TotalMinutes > 15)
            {
                var p = Place(e.Scene, e.Master);
                run = new HistRun { Scene = e.Scene, Master = e.Master, Place = p.Name, Difficulty = p.Difficulty, Dungeon = p.Dungeon, From = e.When, To = e.When };
                runs.Add(run);
            }
            run.Fights.Add(e);
            var end = e.When.AddSeconds(e.Seconds); if (end > run.To) run.To = end;
        }
        runs.Reverse();
        return runs;
    }

    static string Day(DateTime d) => d.Date == DateTime.Today ? T("Hoy", "Today") : d.Date == DateTime.Today.AddDays(-1) ? T("Ayer", "Yesterday") : d.ToString(T("dddd d 'de' MMMM", "dddd, MMMM d"), English ? System.Globalization.CultureInfo.InvariantCulture : new System.Globalization.CultureInfo("es-ES"));
    static double MyDps(MeterHistory.Entry e) => e.MyDamage / Math.Max(1, e.Seconds);

    UIElement HistoryContent(Action again)
    {
        var page = new StackPanel { Width = 900, HorizontalAlignment = HorizontalAlignment.Left };
        var all = MeterHistory.List(3000);
        var runs = Runs(all);
        if (histPick is { } pick) // test pictures: open a run (and its last boss fight, with the top player open)
        {
            histPick = null; var dg = runs.Where(r => r.Dungeon).ToList();
            if (pick.Run < dg.Count) { histRun = dg[pick.Run]; if (pick.Fight) { histFight = histRun.Fights.LastOrDefault(f => f.Boss != "") ?? histRun.Fights[0]; var top = MeterHistory.Load(histFight)?.People.Values.OrderByDescending(p => p.Damage[0]).FirstOrDefault(); if (top != null) histOpen.Add(top.Uuid + top.Name); if (sharePhoto != null) { var sf = MeterHistory.Load(histFight); var enc = new System.Windows.Media.Imaging.PngBitmapEncoder(); enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(SharePicture(histFight, sf, sf.People.Values.Where(p => p.Damage[0] > 0 || p.Heal > 0).OrderByDescending(p => p.Damage[0]).ToList(), Day(histFight.When) + "  ·  " + histRun.Place, 1))); using var so = System.IO.File.Create(sharePhoto); enc.Save(so); } } }
        }
        if (histFight != null) { HistFight(page, all, runs, again); return page; }
        if (histShow != null) // test pictures: the boss with most pulls, or its night
        {
            var most = all.Where(IsPull).GroupBy(e => (e.Scene, e.Boss)).OrderByDescending(g => g.Count()).FirstOrDefault();
            if (most != null) { if (histShow == "progress") histBoss = most.Key; else if (histShow == "night") histNight = NightOf(most.First().When); else histTab = 4; } if (histShow == "dummy") histTab = 5; histShow = null;
        }
        if (histBoss != null) { ProgressPage(page, all, again); return page; }
        if (histNight != null) { NightPage(page, all, again); return page; }
        if (histRun != null) { HistRunPage(page, again); return page; }

        var name = new TextBlock { Text = T("Historial de combates", "Fight history"), FontSize = 20, FontWeight = FontWeights.SemiBold, Foreground = Hex(Styles.Ink), VerticalAlignment = VerticalAlignment.Center };
        if (all.Count == 0) page.Children.Add(name);
        else { var erase = MakeButton(histDelete ? T("Cerrar", "Close") : T("Borrar peleas", "Delete fights"), (_, _) => { histDelete = !histDelete; again(); }); erase.Margin = new Thickness(0); page.Children.Add(Spread(name, erase)); }
        page.Children.Add(new TextBlock { Text = T("Tus partidas guardadas: cada mazmorra con sus jefes y sus intentos, y cada combate con su gráfico, el grupo y las habilidades.", "Your saved runs: each dungeon with its bosses and attempts, and each fight with its chart, the group and the skills."), FontSize = 12.5, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 12) });
        if (histDelete && all.Count > 0)
        {
            var (days, bytes) = MeterHistory.Size(); var s = new StackPanel();
            s.Children.Add(Txt(T("¿Qué quieres borrar?", "What do you want to delete?"), 13.5, bold: true));
            s.Children.Add(Txt(T($"Tienes {days} {(days == 1 ? "día" : "días")} de peleas guardadas ({bytes / 1048576.0:0.0} MB). Siempre te pregunta antes de borrar.", $"You have {days} {(days == 1 ? "day" : "days")} of saved fights ({bytes / 1048576.0:0.0} MB). It always asks before deleting."), 12, Styles.Soft));
            s.Children.Add(DeleteFights(again));
            page.Children.Add(new Border { Child = s, Padding = new Thickness(14, 11, 14, 5), Margin = new Thickness(0, 0, 0, 12), CornerRadius = new CornerRadius(8), Background = Hex("#1A1B1F"), BorderBrush = Hex(Styles.Line), BorderThickness = new Thickness(1) });
        }
        page.Children.Add(Segmented(new[] { T("Partidas de mazmorra", "Dungeon runs"), T("Combates contra jefes", "Boss fights"), T("Todos los combates", "All fights"), T("Mejores marcas", "Best records"), T("Progreso por jefe", "Boss progress"), T("Muñeco", "Dummy") }, histTab, i => { histTab = i; again(); }));
        var body = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
        page.Children.Add(body);
        if (histTab == 5) // the dummy tests: they are kept apart from the fights (and there with the meter off too)
        {
            var tests = world.ReadMeter(m => m.Dummy.Done.ToList()) ?? new Dummy().Done;
            if (tests.Count > 1)
            {
                var best = tests.MaxBy(t => t.Dps); var tiles = new WrapPanel { Margin = new Thickness(2, 0, 0, 0) };
                void Fact(string name, string value, string color) { var s = new StackPanel { Margin = new Thickness(0, 0, 34, 0) }; s.Children.Add(Txt(name, 11, Styles.Soft)); s.Children.Add(Txt(value, 15, color, true)); tiles.Children.Add(s); }
                Fact(T("Pruebas", "Tests"), tests.Count.ToString(), Styles.Ink); Fact(T("Mejor DPS", "Best DPS"), $"{MeterLook.Short(best.Dps)}  ·  {TestName(best)}", Good); Fact(T("Última", "Last"), $"{MeterLook.Short(tests[0].Dps)}  ·  {TestName(tests[0])}", Styles.Ink);
                body.Children.Add(tiles);
            }
            TestList(body, tests, again); return page;
        }
        if (all.Count == 0)
        {
            body.Children.Add(Empty(World.SaveFights ? T("Todavía no hay combates guardados. Se guardan solos al terminar cada pelea con el medidor encendido.", "No fights saved yet. They are saved on their own when each fight ends with the meter on.") : T("Guardar las peleas está apagado (Medidor de daño → Historial).", "Saving fights is off (Damage meter → History).")));
            return page;
        }
        switch (histTab)
        {
            case 0: RunList(body, runs.Where(r => r.Dungeon).ToList(), again, T("Todavía no hay partidas de mazmorra guardadas. Las peleas guardadas antes de esta versión no tienen la mazmorra: están en «Todos los combates».", "No dungeon runs saved yet. Fights saved before this version have no dungeon: they are in «All fights».")); break;
            case 2: RunList(body, runs, again, ""); break;
            case 1: BossList(body, runs, again); break;
            case 4: ProgressList(body, all, again); break;
            default: Records(body, runs, again); break;
        }
        return page;
    }

    UIElement Empty(string text)
    {
        var t = new TextBlock { Text = text, FontSize = 12.5, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap, HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center, Margin = new Thickness(20, 26, 20, 26) };
        return new Border { Child = t, BorderBrush = Hex(Styles.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10) };
    }

    Border Clickable(UIElement child, Action click, string tip = null)
    {
        var b = new Border { Child = child, Padding = new Thickness(12, 9, 12, 9), CornerRadius = new CornerRadius(8), Background = Hex("#1A1B1F"), Margin = new Thickness(0, 0, 0, 5), Cursor = Cursors.Hand, ToolTip = tip };
        b.MouseEnter += (_, _) => b.Background = Hex("#23252A"); b.MouseLeave += (_, _) => b.Background = Hex("#1A1B1F");
        b.MouseLeftButtonUp += (_, _) => click();
        return b;
    }

    static TextBlock Txt(string s, double size = 12.5, string color = null, bool bold = false, TextAlignment align = TextAlignment.Left) =>
        new() { Text = s, FontSize = size, Foreground = Hex(color ?? Styles.Ink), FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextAlignment = align, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };

    /// <summary>A boss's attempts in a run: its name and a numbered square per pull.</summary>
    static IEnumerable<(string Boss, List<MeterHistory.Entry> Pulls)> Bosses(HistRun r) =>
        r.Fights.Where(f => f.Boss != "").GroupBy(f => f.Boss).Select(g => (g.Key, g.ToList()));

    static Border Chip(string text, string color) => new()
    {
        Child = new TextBlock { Text = text, FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = Hex(color) },
        Background = new SolidColorBrush(Color.FromArgb(0x26, Styles.Parse(color).R, Styles.Parse(color).G, Styles.Parse(color).B)),
        CornerRadius = new CornerRadius(5), Padding = new Thickness(7, 2, 7, 3), Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center
    };

    static (string Text, string Color) Outcome(MeterHistory.Entry e) => e.Killed switch
    {
        1 => (T("Muerto", "Killed"), Good),
        0 => (e.Life >= 0 ? T($"Wipe · {e.Life * 100:0}%", $"Wipe · {e.Life * 100:0}%") : "Wipe", Bad),
        _ => (e.Boss == "" ? "" : "?", Grey),
    };

    void RunList(StackPanel body, List<HistRun> runs, Action again, string none)
    {
        if (runs.Count == 0) { body.Children.Add(Empty(none)); return; }
        foreach (var day in runs.Take(150).GroupBy(r => r.From.Date))
        {
            var last = day.FirstOrDefault(r => r.Fights.Any(IsPull)); var caption = Caption(Day(day.Key), body.Children.Count == 0 ? 0 : 14);
            if (last == null) body.Children.Add(caption);
            else { var link = (TextBlock)Link(T("Resumen de la noche  ›", "Night summary  ›"), () => OpenNight(last.From, again)); link.VerticalAlignment = VerticalAlignment.Bottom; link.Margin = new Thickness(0, 0, 4, 5); body.Children.Add(Spread(caption, link)); }
            foreach (var r in day)
            {
                var g = new Grid();
                foreach (var w in new[] { 0.0, 120, 120 }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(w) });
                var left = new StackPanel();
                var top = new StackPanel { Orientation = Orientation.Horizontal };
                top.Children.Add(Txt(r.Place, 13.5, bold: true));
                if (r.Difficulty != "") { var c = Chip(r.Difficulty, Styles.Accent); c.Margin = new Thickness(8, 0, 0, 0); top.Children.Add(c); }
                left.Children.Add(top);
                var bosses = new WrapPanel { Margin = new Thickness(0, 5, 0, 0) };
                foreach (var (boss, pulls) in Bosses(r))
                {
                    bool killed = pulls.Any(p => p.Killed == 1), known = pulls.Any(p => p.Killed >= 0);
                    bosses.Children.Add(Chip((killed ? "✓ " : known ? "✕ " : "") + boss + (pulls.Count > 1 ? $" · {pulls.Count} pulls" : ""), killed ? Good : known ? Bad : Grey));
                }
                int trash = r.Fights.Count(f => f.Boss == "");
                if (trash > 0) bosses.Children.Add(Txt(trash == 1 ? T("1 combate", "1 fight") : T($"{trash} combates", $"{trash} fights"), 11, Styles.Soft));
                left.Children.Add(bosses);
                g.Children.Add(left);
                var time = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                time.Children.Add(Txt(MeterLook.Clock(r.Seconds), 13, bold: true, align: TextAlignment.Right));
                time.Children.Add(Txt(r.From.ToString("HH:mm") + " – " + r.To.ToString("HH:mm"), 11, Styles.Soft, align: TextAlignment.Right));
                Grid.SetColumn(time, 1); g.Children.Add(time);
                var dps = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                dps.Children.Add(Txt(r.MyDamage > 0 ? MeterLook.Short(r.MyDamage / r.MySeconds) : "–", 13, Styles.Accent, true, TextAlignment.Right));
                dps.Children.Add(Txt(T("tu DPS", "your DPS"), 11, Styles.Soft, align: TextAlignment.Right));
                Grid.SetColumn(dps, 2); g.Children.Add(dps);
                var run = r;
                body.Children.Add(Clickable(g, () => { histRun = run; again(); }));
            }
        }
    }

    void BossList(StackPanel body, List<HistRun> runs, Action again)
    {
        var fights = runs.SelectMany(r => Bosses(r).SelectMany(b => b.Pulls.Select((p, i) => (Run: r, Fight: p, Pull: i + 1)))).OrderByDescending(x => x.Fight.When).Take(300).ToList();
        if (fights.Count == 0) { body.Children.Add(Empty(T("Todavía no hay combates contra jefes guardados.", "No boss fights saved yet."))); return; }
        foreach (var day in fights.GroupBy(x => x.Fight.When.Date))
        {
            body.Children.Add(Caption(Day(day.Key), body.Children.Count == 0 ? 0 : 14));
            foreach (var x in day) body.Children.Add(FightRow(x.Fight, x.Run, x.Pull, again));
        }
    }

    List<Dummy.Test> savedTests = new(); long savedTestsAt = -10000;
    /// <summary>The dummy tests done in a saved fight: their name, and what kind ("" with none).</summary>
    (string Name, string Kind) TestIn(MeterHistory.Entry e)
    {
        if (Environment.TickCount64 - savedTestsAt > 2000) { savedTests = world.ReadMeter(m => m.Dummy.Done.ToList()) ?? new Dummy().Done; savedTestsAt = Environment.TickCount64; }
        return Dummy.Label(Dummy.Within(savedTests, e.When, e.Seconds));
    }
    string FightName(MeterHistory.Entry e) => TestIn(e).Name is var n && n != "" ? n : e.Boss == "" ? T("Combate", "Fight") : e.Boss;

    /// <summary>One fight in a list: boss (or "Fight", or the name of the dummy test), pull, place, outcome, time, group and own DPS.</summary>
    UIElement FightRow(MeterHistory.Entry e, HistRun r, int pull, Action again)
    {
        var g = new Grid();
        foreach (var w in new[] { 0.0, 110, 90, 110, 110 }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(w) });
        var left = new StackPanel();
        var test = TestIn(e); left.Children.Add(Txt(FightName(e) + (e.Boss != "" && pull > 0 ? $"  ·  pull {pull}" : ""), 13, bold: e.Boss != "" || test.Name != ""));
        if (e.Missing > 0) { var line = new StackPanel { Orientation = Orientation.Horizontal }; var name = left.Children[0]; left.Children.Clear(); line.Children.Add(name); var c = Chip(T($"Faltan datos: {Percent(e.Missing)}", $"Data missing: {Percent(e.Missing)}"), MissingColor); c.Margin = new Thickness(8, 0, 0, 0); line.Children.Add(c); left.Children.Add(line); }
        left.Children.Add(Txt((test.Kind != "" ? test.Kind + "  ·  " : "") + e.When.ToString("HH:mm") + (r != null ? "  ·  " + r.Place + (r.Difficulty != "" ? " " + r.Difficulty : "") : ""), 11, Styles.Soft));
        g.Children.Add(left);
        var (o, oc) = Outcome(e);
        if (o != "") { var c = Chip(o, oc); c.HorizontalAlignment = HorizontalAlignment.Right; Grid.SetColumn(c, 1); g.Children.Add(c); }
        void Col(int i, string a, string b, string color = null) { var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; s.Children.Add(Txt(a, 12.5, color, true, TextAlignment.Right)); s.Children.Add(Txt(b, 10.5, Styles.Soft, align: TextAlignment.Right)); Grid.SetColumn(s, i); g.Children.Add(s); }
        Col(2, MeterLook.Clock(e.Seconds), T("tiempo", "time"));
        Col(3, MeterLook.Short(e.Dps), T("DPS del grupo", "group DPS"));
        Col(4, e.MyDamage > 0 ? MeterLook.Short(MyDps(e)) : "–", T("tu DPS", "your DPS"), Styles.Accent);
        return Clickable(g, () => { histFight = e; histOpen.Clear(); again(); });
    }

    void Records(StackPanel body, List<HistRun> runs, Action again)
    {
        var rows = runs.SelectMany(r => r.Fights.Where(f => f.Boss != "").Select(f => (Run: r, Fight: f))).GroupBy(x => x.Fight.Boss)
            .Select(g => (Boss: g.Key, Best: g.Where(x => x.Fight.MyDamage > 0).OrderByDescending(x => MyDps(x.Fight)).FirstOrDefault(),
                          Fast: g.Where(x => x.Fight.Killed == 1).OrderBy(x => x.Fight.Seconds).FirstOrDefault(), Pulls: g.Count(), Kills: g.Count(x => x.Fight.Killed == 1)))
            .OrderByDescending(x => x.Best.Fight != null ? MyDps(x.Best.Fight) : 0).ToList();
        if (rows.Count == 0) { body.Children.Add(Empty(T("Todavía no hay combates contra jefes guardados.", "No boss fights saved yet."))); return; }
        var list = new StackPanel();
        var head = new Grid { Margin = new Thickness(12, 0, 12, 4) };
        double[] widths = { 0, 150, 150, 90 };
        foreach (var w in widths) head.ColumnDefinitions.Add(new ColumnDefinition { Width = w == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(w) });
        string[] names = { T("JEFE", "BOSS"), T("TU MEJOR DPS", "YOUR BEST DPS"), T("MUERTO MÁS RÁPIDO", "FASTEST KILL"), T("MUERTES / PULLS", "KILLS / PULLS") };
        for (int i = 0; i < names.Length; i++) { var t = Txt(names[i], 10.5, Styles.Soft, true, i == 0 ? TextAlignment.Left : TextAlignment.Right); Grid.SetColumn(t, i); head.Children.Add(t); }
        list.Children.Add(head);
        foreach (var x in rows)
        {
            var g = new Grid();
            foreach (var w in widths) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(w) });
            g.Children.Add(Txt(x.Boss, 13, bold: true));
            var best = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            best.Children.Add(Txt(x.Best.Fight != null ? MeterLook.Short(MyDps(x.Best.Fight)) : "–", 13, Styles.Accent, true, TextAlignment.Right));
            if (x.Best.Fight != null) best.Children.Add(Txt(x.Best.Fight.When.ToString("dd/MM HH:mm"), 10.5, Styles.Soft, align: TextAlignment.Right));
            Grid.SetColumn(best, 1); g.Children.Add(best);
            var fast = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            fast.Children.Add(Txt(x.Fast.Fight != null ? MeterLook.Clock(x.Fast.Fight.Seconds) : "–", 13, bold: true, align: TextAlignment.Right));
            if (x.Fast.Fight != null) fast.Children.Add(Txt(x.Fast.Fight.When.ToString("dd/MM HH:mm"), 10.5, Styles.Soft, align: TextAlignment.Right));
            Grid.SetColumn(fast, 2); g.Children.Add(fast);
            var k = Txt($"{x.Kills} / {x.Pulls}", 12.5, Styles.Soft, align: TextAlignment.Right); Grid.SetColumn(k, 3); g.Children.Add(k);
            var open = x.Best.Fight ?? x.Fast.Fight;
            list.Children.Add(open == null ? new Border { Child = g, Padding = new Thickness(12, 9, 12, 9) } : Clickable(g, () => { histFight = open; histOpen.Clear(); again(); }, T("Ver ese combate", "View that fight")));
        }
        body.Children.Add(list);
    }

    UIElement Back(string text, Action go)
    {
        var b = new TextBlock { Text = "‹  " + text, FontSize = 12.5, Foreground = Hex(Styles.Accent), Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 0, 10), HorizontalAlignment = HorizontalAlignment.Left };
        b.MouseLeftButtonUp += (_, _) => go();
        return b;
    }

    UIElement Tiles(params (string Name, string Value, string Color)[] tiles)
    {
        var g = new UniformGrid { Columns = tiles.Length, Margin = new Thickness(0, 0, 0, 12) };
        foreach (var (n, v, c) in tiles)
        {
            var s = new StackPanel();
            s.Children.Add(Txt(n, 10.5, Styles.Soft, true));
            s.Children.Add(Txt(v, 17, c, true));
            g.Children.Add(new Border { Child = s, Padding = new Thickness(12, 8, 12, 9), Margin = new Thickness(0, 0, 6, 0), CornerRadius = new CornerRadius(8), Background = Hex("#1C1D21") });
        }
        return g;
    }

    void HistRunPage(StackPanel page, Action again)
    {
        var r = histRun;
        page.Children.Add(Back(T("Historial", "History"), () => { histRun = null; again(); }));
        var title = new StackPanel { Orientation = Orientation.Horizontal };
        title.Children.Add(Txt(r.Place, 20, bold: true));
        if (r.Difficulty != "") { var c = Chip(r.Difficulty, Styles.Accent); c.Margin = new Thickness(10, 3, 0, 0); title.Children.Add(c); }
        if (r.Fights.Any(IsPull)) page.Children.Add(Spread(title, MakeButton(T("Resumen de la noche", "Night summary"), (_, _) => OpenNight(r.From, again)))); else page.Children.Add(title);
        page.Children.Add(Txt(Day(r.From) + ", " + r.From.ToString("HH:mm") + " – " + r.To.ToString("HH:mm"), 12.5, Styles.Soft));
        page.Children.Add(new Border { Height = 12 });
        int kills = Bosses(r).Count(b => b.Pulls.Any(p => p.Killed == 1));
        page.Children.Add(Tiles((T("DURACIÓN", "DURATION"), MeterLook.Clock(r.Seconds), null), (T("COMBATES", "FIGHTS"), r.Fights.Count.ToString(), null),
            (T("JEFES MUERTOS", "BOSSES KILLED"), $"{kills} / {Bosses(r).Count()}", kills > 0 ? Good : null), (T("MUERTES", "DEATHS"), r.Fights.Sum(f => f.Deaths).ToString(), null),
            (T("TU DAÑO", "YOUR DAMAGE"), MeterLook.Short(r.MyDamage), null), (T("TU DPS", "YOUR DPS"), r.MyDamage > 0 ? MeterLook.Short(r.MyDamage / r.MySeconds) : "–", Styles.Accent)));
        // Each fight is read from disk once for the whole page, and let go with it.
        var read = new Dictionary<MeterHistory.Entry, Meter.Fight>(); Meter.Fight Load(MeterHistory.Entry e) => read.TryGetValue(e, out var f) ? f : read[e] = MeterHistory.Load(e);
        var bosses = Bosses(r).ToList();
        RunLine(page, r, again); BossCards(page, bosses, Load, again); RunGroup(page, r, bosses, Load);
        page.Children.Add(Caption(T("Todos los combates", "All fights"), 16));
        foreach (var f in r.Fights.AsEnumerable().Reverse().Select(f => (f, n: f.Boss == "" ? 0 : r.Fights.Where(x => x.Boss == f.Boss).ToList().IndexOf(f) + 1)))
            page.Children.Add(FightRow(f.f, null, f.n, again));
    }

    UIElement SkillTable(Meter.Fighter p, double secs)
    {
        var box = new StackPanel { Margin = new Thickness(34, 10, 0, 2) };
        double[] widths = { 0, 90, 80, 60, 60, 60, 80 };
        Grid Row() { var g = new Grid { Margin = new Thickness(0, 1, 0, 1) }; foreach (var w in widths) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(w) }); return g; }
        var head = Row();
        string[] names = { T("HABILIDAD", "SKILL"), T("DAÑO", "DAMAGE"), "DPS", "%", T("GOLPES", "HITS"), T("CRÍT.", "CRIT"), T("MÁXIMO", "MAX") };
        for (int i = 0; i < names.Length; i++) { var t = Txt(names[i], 10, Styles.Soft, true, i == 0 ? TextAlignment.Left : TextAlignment.Right); Grid.SetColumn(t, i); head.Children.Add(t); }
        box.Children.Add(head);
        long total = Math.Max(1, p.Skills.Values.Sum(k => k.Damage[0]));
        foreach (var k in p.Skills.Values.Where(k => k.Damage[0] > 0).OrderByDescending(k => k.Damage[0]).Take(25))
        {
            var g = Row();
            string[] vals = { histNames?.SkillName(k.Id, k.Buff) ?? $"#{k.Id}", MeterLook.Short(k.Damage[0]), MeterLook.Short(k.Damage[0] / secs), $"{100.0 * k.Damage[0] / total:0.0}%", k.Hits.ToString(), k.Hits > 0 ? $"{100.0 * k.Crits / k.Hits:0}%" : "–", MeterLook.Short(k.Max) };
            for (int i = 0; i < vals.Length; i++) { var t = Txt(vals[i], 12, i == 0 ? null : Styles.Soft, false, i == 0 ? TextAlignment.Left : TextAlignment.Right); Grid.SetColumn(t, i); g.Children.Add(t); }
            box.Children.Add(g);
        }
        if (box.Children.Count == 1) box.Children.Add(Txt(T("Sin habilidades guardadas.", "No skills saved."), 11.5, Styles.Soft));
        return box;
    }
}
