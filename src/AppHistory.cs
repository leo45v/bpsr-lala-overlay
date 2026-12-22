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
    const int HistoryPage = 9;
    Action<bool> historyShown;
    int histTab; HistRun histRun; MeterHistory.Entry histFight; readonly HashSet<string> histOpen = new();
    Meter histNames; internal static (int Run, bool Fight)? histPick; // names of places, monsters and skills; let go when the page is hidden
    static readonly string Good = "#43D17A", Bad = "#FF6B5E", Grey = "#6E737C";

    sealed class HistRun
    {
        public int Scene; public string Place = "", Difficulty = ""; public bool Dungeon; public DateTime From, To;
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
            if (!on) { host.Content = null; histNames = null; return; }
            histNames ??= new Meter();
            Fill();
        };
        return host;
    }

    (string Name, string Difficulty, bool Dungeon) Place(int scene) =>
        scene == 0 ? (T("Lugar desconocido", "Unknown place"), "", false) : histNames.Scenes.TryGetValue(scene, out var s) ? s : (T($"Lugar {scene}", $"Place {scene}"), "", false);

    /// <summary>Fights one after the other in the same place, with less than 15 minutes between them, are one run.</summary>
    List<HistRun> Runs(List<MeterHistory.Entry> all)
    {
        var runs = new List<HistRun>(); HistRun run = null;
        foreach (var e in all.OrderBy(x => x.When))
        {
            if (run == null || run.Scene != e.Scene || (e.When - run.To).TotalMinutes > 15)
            {
                var p = Place(e.Scene);
                run = new HistRun { Scene = e.Scene, Place = p.Name, Difficulty = p.Difficulty, Dungeon = p.Dungeon, From = e.When, To = e.When };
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
            if (pick.Run < dg.Count) { histRun = dg[pick.Run]; if (pick.Fight) { histFight = histRun.Fights.LastOrDefault(f => f.Boss != "") ?? histRun.Fights[0]; var top = MeterHistory.Load(histFight)?.People.Values.OrderByDescending(p => p.Damage[0]).FirstOrDefault(); if (top != null) histOpen.Add(top.Uuid + top.Name); } }
        }
        if (histFight != null) { HistFight(page, all, runs, again); return page; }
        if (histRun != null) { HistRunPage(page, again); return page; }

        page.Children.Add(new TextBlock { Text = T("Historial de combates", "Fight history"), FontSize = 20, FontWeight = FontWeights.SemiBold, Foreground = Hex(Styles.Ink) });
        page.Children.Add(new TextBlock { Text = T("Tus partidas guardadas: cada mazmorra con sus jefes y sus intentos, y cada combate con su gráfico, el grupo y las habilidades.", "Your saved runs: each dungeon with its bosses and attempts, and each fight with its chart, the group and the skills."), FontSize = 12.5, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 12) });
        page.Children.Add(Segmented(new[] { T("Partidas de mazmorra", "Dungeon runs"), T("Combates contra jefes", "Boss fights"), T("Todos los combates", "All fights"), T("Mejores marcas", "Best records") }, histTab, i => { histTab = i; again(); }));
        var body = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
        page.Children.Add(body);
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
            body.Children.Add(Caption(Day(day.Key), body.Children.Count == 0 ? 0 : 14));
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

    /// <summary>One fight in a list: boss (or "Fight"), pull, place, outcome, time, group and own DPS.</summary>
    UIElement FightRow(MeterHistory.Entry e, HistRun r, int pull, Action again)
    {
        var g = new Grid();
        foreach (var w in new[] { 0.0, 110, 90, 110, 110 }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(w) });
        var left = new StackPanel();
        left.Children.Add(Txt((e.Boss == "" ? T("Combate", "Fight") : e.Boss) + (e.Boss != "" && pull > 0 ? $"  ·  pull {pull}" : ""), 13, bold: e.Boss != ""));
        left.Children.Add(Txt(e.When.ToString("HH:mm") + (r != null ? "  ·  " + r.Place + (r.Difficulty != "" ? " " + r.Difficulty : "") : ""), 11, Styles.Soft));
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
        page.Children.Add(title);
        page.Children.Add(Txt(Day(r.From) + ", " + r.From.ToString("HH:mm") + " – " + r.To.ToString("HH:mm"), 12.5, Styles.Soft));
        page.Children.Add(new Border { Height = 12 });
        int kills = Bosses(r).Count(b => b.Pulls.Any(p => p.Killed == 1));
        page.Children.Add(Tiles((T("DURACIÓN", "DURATION"), MeterLook.Clock(r.Seconds), null), (T("COMBATES", "FIGHTS"), r.Fights.Count.ToString(), null),
            (T("JEFES MUERTOS", "BOSSES KILLED"), $"{kills} / {Bosses(r).Count()}", kills > 0 ? Good : null), (T("MUERTES", "DEATHS"), r.Fights.Sum(f => f.Deaths).ToString(), null),
            (T("TU DAÑO", "YOUR DAMAGE"), MeterLook.Short(r.MyDamage), null), (T("TU DPS", "YOUR DPS"), r.MyDamage > 0 ? MeterLook.Short(r.MyDamage / r.MySeconds) : "–", Styles.Accent)));
        // Bosses with their pulls.
        var bosses = Bosses(r).ToList();
        if (bosses.Count > 0)
        {
            page.Children.Add(Caption(T("Jefes", "Bosses"), 6));
            var box = new StackPanel();
            foreach (var (boss, pulls) in bosses)
            {
                var row = new Grid { Margin = new Thickness(0, 4, 0, 4) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) }); row.ColumnDefinitions.Add(new ColumnDefinition());
                var name = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                name.Children.Add(Txt(boss, 13.5, bold: true));
                var last = pulls.Last(); var (o, oc) = Outcome(pulls.FirstOrDefault(p => p.Killed == 1) ?? last);
                name.Children.Add(Txt($"{pulls.Count} pull{(pulls.Count == 1 ? "" : "s")}" + (o != "" && o != "?" ? "  ·  " + o : ""), 11, o == "" || o == "?" ? Styles.Soft : oc));
                row.Children.Add(name);
                var squares = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
                for (int i = 0; i < pulls.Count; i++)
                {
                    var p = pulls[i]; var (po, pc) = Outcome(p);
                    var sq = new Border
                    {
                        Width = 34, Height = 34, CornerRadius = new CornerRadius(6), Margin = new Thickness(0, 0, 6, 6), Cursor = Cursors.Hand,
                        Background = new SolidColorBrush(Color.FromArgb(0x33, Styles.Parse(pc).R, Styles.Parse(pc).G, Styles.Parse(pc).B)), BorderBrush = Hex(pc), BorderThickness = new Thickness(1.5),
                        Child = new TextBlock { Text = (i + 1).ToString(), FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Hex(Styles.Ink), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
                        ToolTip = $"Pull {i + 1} · {MeterLook.Clock(p.Seconds)}" + (po != "" && po != "?" ? " · " + po : "") + $" · {MeterLook.Short(p.Dps)} DPS"
                    };
                    sq.MouseLeftButtonUp += (_, _) => { histFight = p; histOpen.Clear(); again(); };
                    squares.Children.Add(sq);
                }
                Grid.SetColumn(squares, 1); row.Children.Add(squares);
                box.Children.Add(row);
            }
            page.Children.Add(Card(box, new Thickness(16, 10, 16, 6)));
        }
        page.Children.Add(Caption(T("Todos los combates", "All fights"), 16));
        foreach (var f in r.Fights.AsEnumerable().Reverse().Select(f => (f, n: f.Boss == "" ? 0 : r.Fights.Where(x => x.Boss == f.Boss).ToList().IndexOf(f) + 1)))
            page.Children.Add(FightRow(f.f, null, f.n, again));
    }

    void HistFight(StackPanel page, List<MeterHistory.Entry> all, List<HistRun> runs, Action again)
    {
        var e = histFight;
        var run = runs.FirstOrDefault(r => r.Fights.Contains(e));
        int pull = run == null || e.Boss == "" ? 0 : run.Fights.Where(x => x.Boss == e.Boss).ToList().IndexOf(e) + 1;
        page.Children.Add(Back(histRun != null ? histRun.Place : T("Historial", "History"), () => { histFight = null; again(); }));
        var f = MeterHistory.Load(e);
        if (f == null) { page.Children.Add(Empty(T("No se pudo leer este combate.", "This fight could not be read."))); return; }
        var title = new StackPanel { Orientation = Orientation.Horizontal };
        title.Children.Add(Txt((e.Boss == "" ? T("Combate", "Fight") : e.Boss) + (pull > 0 ? $"  ·  pull {pull}" : ""), 20, bold: true));
        var (o, oc) = Outcome(e);
        if (o != "" && o != "?") { var c = Chip(o, oc); c.Margin = new Thickness(10, 3, 0, 0); title.Children.Add(c); }
        page.Children.Add(title);
        page.Children.Add(Txt(Day(e.When) + ", " + e.When.ToString("HH:mm") + (run != null ? "  ·  " + run.Place + (run.Difficulty != "" ? " " + run.Difficulty : "") : ""), 12.5, Styles.Soft));
        page.Children.Add(new Border { Height = 12 });
        var people = f.People.Values.Where(p => p.Damage[0] > 0 || p.Heal > 0).OrderByDescending(p => p.Damage[0]).ToList();
        double secs = Math.Max(1, e.Seconds); long heal = people.Sum(p => p.Heal), total = Math.Max(1, people.Sum(p => p.Damage[0]));
        page.Children.Add(Tiles((T("DURACIÓN", "DURATION"), MeterLook.Clock(e.Seconds), null), (T("DPS DEL GRUPO", "GROUP DPS"), MeterLook.Short(e.Total / secs), null),
            (T("DAÑO TOTAL", "TOTAL DAMAGE"), MeterLook.Short(e.Total), null), (T("CURACIÓN /S", "HEALING /S"), MeterLook.Short(heal / secs), null),
            (T("MUERTES", "DEATHS"), people.Sum(p => p.Deaths).ToString(), people.Sum(p => p.Deaths) > 0 ? Bad : null), (T("TU DPS", "YOUR DPS"), e.MyDamage > 0 ? MeterLook.Short(MyDps(e)) : "–", Styles.Accent)));
        // Chart: each player's DPS over the fight (10 s average), when the fight saved it.
        var lines = people.Where(p => p.PerSecond.Count > 1 && p.Damage[0] > 0).Take(8).ToList();
        if (lines.Count > 0)
        {
            page.Children.Add(Caption(T("DPS durante el combate", "DPS over the fight"), 4));
            page.Children.Add(Card(Chart(lines, f.Step), new Thickness(14, 12, 14, 10)));
        }
        // The group, each one with its skills when opened.
        page.Children.Add(Caption(T("Grupo", "Group"), 14));
        var table = new StackPanel();
        double[] widths = { 30, 0, 90, 90, 70, 60, 90, 60 };
        Grid Row() { var g = new Grid(); foreach (var w in widths) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(w) }); return g; }
        var head = Row(); head.Margin = new Thickness(12, 0, 12, 4);
        string[] names = { "", T("JUGADOR", "PLAYER"), "DPS", T("DAÑO", "DAMAGE"), "%", T("CRÍT.", "CRIT"), T("CURACIÓN", "HEALING"), T("MUERTES", "DEATHS") };
        for (int i = 1; i < names.Length; i++) { var t = Txt(names[i], 10.5, Styles.Soft, true, i == 1 ? TextAlignment.Left : TextAlignment.Right); Grid.SetColumn(t, i); head.Children.Add(t); }
        table.Children.Add(head);
        foreach (var p in people)
        {
            var g = Row(); bool me = p.Uuid == -1; string key = p.Uuid + p.Name;
            var color = MeterPanel.ColorOf(p.Class);
            var em = App.Emblem(p.Class, new SolidColorBrush(color), 18); g.Children.Add(em);
            var n = Txt(p.Name + (me ? T("  (tú)", "  (you)") : ""), 13, me ? Styles.Accent : null, me); n.Margin = new Thickness(4, 0, 0, 0); Grid.SetColumn(n, 1); g.Children.Add(n);
            string[] vals = { MeterLook.Short(p.Damage[0] / secs), MeterLook.Short(p.Damage[0]), $"{100.0 * p.Damage[0] / total:0.0}%", p.Hits > 0 ? $"{100.0 * p.Crits / p.Hits:0}%" : "–", p.Heal > 0 ? MeterLook.Short(p.Heal) : "–", p.Deaths > 0 ? p.Deaths.ToString() : "–" };
            for (int i = 0; i < vals.Length; i++) { var t = Txt(vals[i], 12.5, i == 0 ? null : i == 5 && p.Deaths > 0 ? Bad : Styles.Soft, i == 0, TextAlignment.Right); Grid.SetColumn(t, i + 2); g.Children.Add(t); }
            // A bar under the row with the share of damage, in the class color.
            var outer = new StackPanel(); outer.Children.Add(g);
            outer.Children.Add(new Border { Height = 3, CornerRadius = new CornerRadius(1.5), Margin = new Thickness(34, 5, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, Width = Math.Max(2, 790.0 * p.Damage[0] / Math.Max(1, people[0].Damage[0])), Background = new SolidColorBrush(Color.FromArgb(0xB0, color.R, color.G, color.B)) });
            if (histOpen.Contains(key)) outer.Children.Add(SkillTable(p, secs));
            table.Children.Add(Clickable(outer, () => { if (!histOpen.Remove(key)) histOpen.Add(key); again(); }, T("Ver sus habilidades", "View their skills")));
        }
        page.Children.Add(table);
        if (MeterLook.On)
        {
            var open = MakeButton(T("Abrir en el medidor", "Open in the meter"), (_, _) => { opened = MeterHistory.Load(e); detailOf = 0; ShowDetail(); MakeMeterWindows(); DrawMeter(true); meterWin.Show(); });
            open.HorizontalAlignment = HorizontalAlignment.Left; open.Margin = new Thickness(0, 10, 0, 0);
            page.Children.Add(open);
        }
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

    /// <summary>Lines of DPS for each player (10 s average), time along the bottom.</summary>
    static UIElement Chart(List<Meter.Fighter> people, int step)
    {
        const double W = 840, H = 190, L = 52, B = 20;
        var c = new Canvas { Width = W, Height = H + B + 26, Margin = new Thickness(0, 8, 0, 0) };
        int n = people.Max(p => p.PerSecond.Count); int win = Math.Max(1, 10 / Math.Max(1, step));
        var series = people.Select(p =>
        {
            var v = new double[n];
            for (int i = 0; i < n; i++) { double s = 0; int k = 0; for (int j = Math.Max(0, i - win + 1); j <= i; j++) { s += j < p.PerSecond.Count ? p.PerSecond[j] : 0; k++; } v[i] = s / (k * step); }
            return (p, v);
        }).ToList();
        double top = Math.Max(1, series.Max(x => x.v.Max())) * 1.1;
        for (int i = 0; i <= 4; i++)
        {
            double y = H - H * i / 4;
            c.Children.Add(new Line { X1 = L, X2 = W, Y1 = y, Y2 = y, Stroke = Hex("#2A2C31"), StrokeThickness = 1 });
            var t = new TextBlock { Text = MeterLook.Short(top * i / 4), FontSize = 10, Foreground = Hex(Styles.Soft), Width = L - 8, TextAlignment = TextAlignment.Right };
            Canvas.SetLeft(t, 0); Canvas.SetTop(t, y - 7); c.Children.Add(t);
        }
        double secs = n * step, every = secs > 600 ? 120 : secs > 240 ? 60 : secs > 90 ? 30 : 10;
        for (double s = 0; s <= secs; s += every)
        {
            var t = new TextBlock { Text = MeterLook.Clock(s), FontSize = 10, Foreground = Hex(Styles.Soft) };
            Canvas.SetLeft(t, L + (W - L) * s / Math.Max(1, secs) - 10); Canvas.SetTop(t, H + 4); c.Children.Add(t);
        }
        foreach (var (p, v) in series.AsEnumerable().Reverse())
        {
            var col = MeterPanel.ColorOf(p.Class); var line = new Polyline { Stroke = new SolidColorBrush(col), StrokeThickness = p.Uuid == -1 ? 2.4 : 1.5, StrokeLineJoin = PenLineJoin.Round, Opacity = p.Uuid == -1 ? 1 : .85 };
            for (int i = 0; i < n; i++) line.Points.Add(new Point(L + (W - L) * (i * step + step) / Math.Max(1, secs), H - H * v[i] / top));
            c.Children.Add(line);
        }
        // Who is who.
        var legend = new WrapPanel();
        foreach (var (p, _) in series)
        {
            var s = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 14, 0) };
            s.Children.Add(new Border { Width = 10, Height = 3, CornerRadius = new CornerRadius(1.5), Background = new SolidColorBrush(MeterPanel.ColorOf(p.Class)), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 5, 0) });
            s.Children.Add(new TextBlock { Text = p.Name, FontSize = 11, Foreground = Hex(p.Uuid == -1 ? Styles.Ink : Styles.Soft) });
            legend.Children.Add(s);
        }
        Canvas.SetLeft(legend, L); Canvas.SetTop(legend, H + B + 6); c.Children.Add(legend);
        return c;
    }
}
