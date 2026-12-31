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
        public int Scene, Master; public string Place = "", Difficulty = ""; public bool Dungeon, Tower; public int Low, High; public DateTime From, To;
        public readonly List<MeterHistory.Entry> Fights = new();
        public double Seconds => Math.Max(1, (To - From).TotalSeconds);
        public long MyDamage => Fights.Sum(f => f.MyDamage);
        public double MySeconds => Math.Max(1, Fights.Where(f => f.MyDamage > 0).Sum(f => f.Seconds));
    }

    UIElement BuildHistory()
    {
        var host = new ContentControl();
        string at = HistWhere; void Fill() { host.Content = HistoryContent(Fill); string was = at; at = HistWhere; HistScroll(host, was, at); }
        historyShown = on =>
        {
            if (!on) { host.Content = null; histNames = null; pullsRead.Clear(); lightRead.Clear(); hurtsRead.Clear(); buffIcons = null; IconStore.Release(); return; }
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

    /// <summary>
    /// Fights one after the other in the same place are one run, with less than 15 minutes between them (40 in a raid). Going in again right after a kill is another run:
    /// it is known by a boss that was already dead. The floors of the tower climbed one after the other are one climb. Anything else goes on its own.
    /// </summary>
    List<HistRun> Runs(List<MeterHistory.Entry> all)
    {
        var runs = new List<HistRun>(); HistRun run = null; var l = all.OrderBy(x => x.When).ToList();
        for (int i = 0; i < l.Count; i++)
        {
            var e = l[i]; bool tower = IsTower(e.Scene), loose = IsLoose(e.Scene) || !tower && !PlaceOf(e.Scene).Dungeon, fresh = run == null || loose || run.Tower != tower; double gap = fresh ? 0 : (e.When - run.To).TotalMinutes;
            if (!fresh) fresh = tower ? gap > 20 : run.Scene != e.Scene || run.Master != e.Master || gap > (e.Raid ? 40 : 15) || e.Boss != "" && run.Fights.Any(f => f.Boss == e.Boss && f.Killed == 1) || !e.Raid && e.Boss == "" && run.Fights[^1].Killed == 1 && Again(i, run.Fights[^1].Boss);
            if (fresh)
            {
                var p = Place(e.Scene, e.Master); run = new HistRun { Scene = e.Scene, Master = e.Master, Place = p.Name, Difficulty = tower ? "" : p.Difficulty, Dungeon = p.Dungeon || tower, Tower = tower, Low = e.Scene, High = e.Scene, From = e.When, To = e.When };
                runs.Add(run);
            }
            run.Fights.Add(e); var end = e.When.AddSeconds(e.Seconds); if (end > run.To) run.To = end;
            if (tower) { run.Low = Math.Min(run.Low, e.Scene); run.High = Math.Max(run.High, e.Scene); int a = run.Low - 33100, b = run.High - 33100; run.Place = a == b ? T($"Torre · piso {a}", $"Tower · floor {a}") : T($"Torre · pisos {a} a {b}", $"Tower · floors {a} to {b}"); }
            if (loose) run = null;
        }
        runs.RemoveAll(r => !Loose(r) && r.Fights.All(f => f.Seconds < 5)); runs.Reverse(); return runs;
        // The boss that just died is killed again in a while: this is the way to it, not what was left behind.
        bool Again(int i, string boss) { for (int j = i + 1; j < l.Count && (l[j].When - l[i].When).TotalMinutes < 15; j++) if (l[j].Scene == l[i].Scene && l[j].Boss == boss) return true; return false; }
    }

    static string Day(DateTime d) => d.Date == DateTime.Today ? T("Hoy", "Today") : d.Date == DateTime.Today.AddDays(-1) ? T("Ayer", "Yesterday") : d.ToString(T("dddd d 'de' MMMM", "dddd, MMMM d"), English ? System.Globalization.CultureInfo.InvariantCulture : new System.Globalization.CultureInfo("es-ES"));
    static double MyDps(MeterHistory.Entry e) => e.MyDamage / Math.Max(1, e.Seconds);

    UIElement HistoryContent(Action again)
    {
        var page = new StackPanel { Width = 900, HorizontalAlignment = HorizontalAlignment.Left };
        var all = Settled(MeterHistory.List(3000));
        var runs = Runs(all);
        if (histPick is { } pick) // test pictures: open a run (and its last boss fight, with the top player open)
        {
            histPick = null; var dg = runs.Where(r => !Loose(r)).ToList();
            if (pick.Run < dg.Count) { histRun = dg[pick.Run]; if (pick.Fight) { histFight = histRun.Fights.LastOrDefault(f => f.Boss != "") ?? histRun.Fights[0]; var top = MeterHistory.Load(histFight)?.People.Values.OrderByDescending(p => p.Damage[0]).FirstOrDefault(); if (top != null) histOpen.Add(top.Uuid + top.Name); if (sharePhoto != null) { var sf = MeterHistory.Load(histFight); var enc = new System.Windows.Media.Imaging.PngBitmapEncoder(); enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(SharePicture(histFight, sf, sf.People.Values.Where(p => p.Damage[0] > 0 || p.Heal > 0).OrderByDescending(p => p.Damage[0]).ToList(), Day(histFight.When) + "  ·  " + histRun.Place, 1))); using var so = System.IO.File.Create(sharePhoto); enc.Save(so); } } }
        }
        if (histShow?.StartsWith("erase:") == true) { var file = histShow[6..]; histShow = null; HistErase(file); }
        if (histShow?.StartsWith("taken") == true) { int nth = int.Parse(histShow[5..]); histShow = null; var tr = runs.Where(r => !Loose(r)).OrderByDescending(r => r.Fights.Where(f => f.Boss != "").Sum(f => f.Deaths)).ElementAt(nth % 10); OpenRun(tr); histFight = null; histBy = 2; histOpen.Add("\u0001"); }
        if (histShow?.StartsWith("which") == true) { int nth = int.Parse(histShow[5..]); histShow = null; OpenRun(runs.Where(r => Bosses(r).Count() > 1).ElementAt(nth)); histFight = null; histOpen.Add("\u0002\u0001"); }
        if (histShow?.StartsWith("gear") == true || histShow?.StartsWith("hits") == true) // test picture: the gear of the nth of the latest fight, as its button opens it
        {
            int nth = int.Parse(histShow[4..]); bool hitsOnly = histShow[0] == 'h'; histShow = null; var gf = MeterHistory.Load(runs[0].Fights[^1]); var who = gf.People.Values.OrderByDescending(x => x.Damage[0]).ElementAt(nth % 10);
            var view = new MeterDetail { Tab = nth > 9 ? nth / 10 : hitsOnly ? 0 : 5, ListHeight = double.PositiveInfinity, Width = 720, HorizontalAlignment = HorizontalAlignment.Left }; view.Set(FromMeter(m => Details(m, who.Uuid, gf, which: Meter.All))); return view;
        }
        if (histShow?.StartsWith("see:") == true) { var file = histShow[4..]; histShow = null; HistSee(runs, file); }
        if (histShow?.StartsWith("deaths") == true) { int nth = int.TryParse(histShow[6..], out int dn) ? dn : 0; histShow = null; var dr = runs.Where(r => !Loose(r)).OrderByDescending(r => r.Fights.Where(f => f.Boss != "").Sum(f => f.Deaths)).ElementAt(nth > 99 ? 0 : nth); if (nth > 99) dr = runs.First(r => r.Fights.Any(f => f.Boss != "" && f.When.ToString("HHmm") == nth.ToString())); OpenRun(dr); histFight = null; histBy = 3; var sw = System.Diagnostics.Stopwatch.StartNew(); foreach (var f in dr.Fights) FallsOf(f); System.IO.File.WriteAllText(System.IO.Path.Combine(MeterHistory.Folder, "muertes.ms"), $"{dr.Fights.Count} {dr.Fights.Sum(f => f.Deaths)} {sw.ElapsedMilliseconds} ms"); }
        if (histShow == "gone") { histShow = null; var g = runs.First(r => !Loose(r)); histGone.Add((RunName(g), g.Fights)); } // test picture: only the bar
        if (histShow?.StartsWith("tour:") == true) { var file = histShow[5..]; histShow = null; HistTour(runs, file); }
        if (histFight != null) { HistFight(page, all, runs, again); return page; }
        if (histShow != null) // test pictures: the boss with most pulls, or its night
        {
            var most = all.Where(IsPull).GroupBy(e => (e.Scene, e.Boss)).OrderByDescending(g => g.Count()).FirstOrDefault();
            if (most != null) { if (histShow == "progress") histBoss = most.Key; else if (histShow == "night") histNight = NightOf(most.First().When); else histTab = 1; } if (histShow == "dummy") histTab = 2; if (histShow == "bosses") { histTab = 1; histBossOpen = ""; } histShow = null;
        }
        if (histBoss != null) { ProgressPage(page, all, again); return page; }
        if (histNight != null) { NightPage(page, all, again); return page; }
        if (histRun != null) { HistRunPage(page, runs, again); return page; }

        histRun = null; histTrash = false; UndoBar(page, again);
        var name = Txt(T("Historial", "History"), 20, bold: true); name.Margin = new Thickness(0, 0, 18, 0); var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) }; line.Children.Add(name);
        line.Children.Add(Segmented(new[] { T("Partidas", "Runs"), T("Jefes y marcas", "Bosses and records"), T("Muñeco", "Dummy") }, histTab, i => { histTab = i; again(); }));
        Button erase = null; if (all.Count > 0) { erase = MakeButton(histDelete ? T("Cerrar", "Close") : T("Borrar peleas", "Delete fights"), (_, _) => { histDelete = !histDelete; again(); }); erase.Margin = new Thickness(0, 0, 0, 14); }
        page.Children.Add(Spread(line, erase));
        if (histDelete && all.Count > 0)
        {
            var (days, bytes) = MeterHistory.Size(); var s = new StackPanel();
            s.Children.Add(Txt(T("¿Qué quieres borrar?", "What do you want to delete?"), 13.5, bold: true));
            s.Children.Add(Txt(T($"Tienes {days} {(days == 1 ? "día" : "días")} de peleas guardadas ({bytes / 1048576.0:0.0} MB). Siempre te pregunta antes de borrar.", $"You have {days} {(days == 1 ? "day" : "days")} of saved fights ({bytes / 1048576.0:0.0} MB). It always asks before deleting."), 12, Styles.Soft));
            s.Children.Add(DeleteFights(again));
            page.Children.Add(new Border { Child = s, Padding = new Thickness(14, 11, 14, 5), Margin = new Thickness(0, 0, 0, 12), CornerRadius = new CornerRadius(8), Background = Hex("#1A1B1F"), BorderBrush = Hex(Styles.Line), BorderThickness = new Thickness(1) });
        }
        var body = new StackPanel();
        page.Children.Add(body);
        if (histTab == 2) // the dummy tests: they are kept apart from the fights (and there with the meter off too)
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
        if (histTab == 1) BossesTab(body, all, again); else RunsTab(body, runs, again);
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
            string[] vals = { histNames?.SkillName(k.Id, k.Buff) ?? $"#{k.Id}", MeterLook.Short(k.Damage[0]), MeterLook.Short(k.Damage[0] / secs), $"{100.0 * k.Damage[0] / total:0.0}%", k.Hits > 0 ? k.Hits.ToString() : "–", k.Hits > 0 ? $"{100.0 * k.Crits / k.Hits:0}%" : "–", k.Max > 0 ? MeterLook.Short(k.Max) : "–" };
            for (int i = 0; i < vals.Length; i++) { var t = Txt(vals[i], 12, i == 0 ? null : Styles.Soft, false, i == 0 ? TextAlignment.Left : TextAlignment.Right); Grid.SetColumn(t, i); g.Children.Add(t); }
            box.Children.Add(g);
        }
        if (box.Children.Count == 1) box.Children.Add(Txt(T("Sin habilidades guardadas.", "No skills saved."), 11.5, Styles.Soft));
        return box;
    }
}
