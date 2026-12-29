using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>
/// The history seen from further away: every pull on one boss, to see how close each one got and what ends them,
/// and a whole night in one picture to share. Both read the saved fights only while they are being looked at.
/// </summary>
public partial class App
{
    /// <summary>What these pages need of one saved fight. The fight itself is let go as soon as this is taken out of it.</summary>
    sealed class Pull
    {
        public MeterHistory.Entry E;
        public readonly List<(string Name, bool Me, int Class, long Damage, long Heal, long Deaths)> People = new();
        public readonly List<(double At, string Name, bool Me, int Skill, bool Buff)> Falls = new();
        public bool Killed => E.Killed == 1;
        /// <summary>How much of the boss was taken off, from 0 to 1.</summary>
        public double Done => Killed ? 1 : E.Life < 0 ? 0 : 1 - Math.Clamp(E.Life, 0, 1);
    }

    const int MostPulls = 60, MostNight = 150;
    static readonly string Gold = "#F2C230", OtherPull = "#7A5560", SoftBad = "#FF8A7A";
    (int Scene, string Boss)? histBoss; DateTime? histNight; readonly HashSet<int> nightPlaces = new();
    readonly Dictionary<(string, long), Pull> pullsRead = new();
    internal static string histShow; // test pictures: "progress" or "night"

    /// <summary>A real attempt: against a boss, with a known end, and not one called off in the first seconds.</summary>
    static bool IsPull(MeterHistory.Entry e) => e.Boss != "" && e.Killed >= 0 && (e.Killed == 1 || e.Seconds >= 10);
    static DateTime NightOf(DateTime d) => d.AddHours(-6).Date; // a night goes on past midnight
    static string PullsText(int n) => n == 1 ? "1 pull" : $"{n} pulls";
    static string KeyOf((string Name, bool Me, int Class, long Damage, long Heal, long Deaths) p) => p.Me ? "\u0001" : p.Name;

    static Pull ReadPull(MeterHistory.Entry e)
    {
        var f = MeterHistory.Load(e); if (f == null) return null;
        var pull = new Pull { E = e };
        foreach (var p in f.People.Values)
        {
            string name = string.IsNullOrEmpty(p.Name) ? "?" : p.Name;
            if (p.Damage[0] > 0 || p.Heal > 0) pull.People.Add((name, p.Uuid == -1, p.Class, p.Damage[0], p.Heal, p.Deaths));
            foreach (var x in p.Falls) { var last = x.Blows.LastOrDefault(b => !b.Heal); pull.Falls.Add((x.At, name, p.Uuid == -1, last.Skill, last.Buff)); }
        }
        return pull;
    }

    /// <summary>A place on the page that fills in once these fights are read, off the window's thread.</summary>
    UIElement WhenRead(List<MeterHistory.Entry> entries, Func<List<Pull>, UIElement> draw)
    {
        var host = new ContentControl { Focusable = false };
        List<Pull> Ready() => entries.Select(e => pullsRead.GetValueOrDefault((e.File, e.Offset))).Where(p => p != null).ToList();
        UIElement Draw() { var l = Ready(); return l.Count == 0 ? Empty(T("No se pudo leer ninguna de estas peleas.", "None of these fights could be read.")) : draw(l); }
        var missing = entries.Where(e => !pullsRead.ContainsKey((e.File, e.Offset))).ToList();
        if (missing.Count == 0) { host.Content = Draw(); return host; }
        host.Content = Empty(T("Leyendo las peleas…", "Reading the fights…"));
        var names = histNames;
        Task.Run(() => missing.Select(ReadPull).ToList()).ContinueWith(t => Dispatcher.BeginInvoke(() =>
        {
            if (histNames == null || histNames != names) return; // the page was left meanwhile
            if (t.IsFaulted) { host.Content = Empty(T("No se pudieron leer las peleas.", "The fights could not be read.")); return; }
            for (int i = 0; i < missing.Count; i++) pullsRead[(missing[i].File, missing[i].Offset)] = t.Result[i];
            host.Content = Draw();
        }));
        return host;
    }

    UIElement Link(string text, Action go)
    {
        var b = new TextBlock { Text = text, FontSize = 11.5, Foreground = Hex(Styles.Accent), Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center };
        b.MouseEnter += (_, _) => b.TextDecorations = TextDecorations.Underline; b.MouseLeave += (_, _) => b.TextDecorations = null;
        b.MouseLeftButtonUp += (_, e) => { e.Handled = true; go(); };
        return b;
    }

    void OpenNight(DateTime when, Action again) { histNight = NightOf(when); nightPlaces.Clear(); again(); }

    // ───────────── Progress on a boss ─────────────

    /// <summary>The bosses fought, the latest first: how many pulls each took and how close they got.</summary>
    void ProgressList(StackPanel body, List<MeterHistory.Entry> all, Action again)
    {
        var bosses = all.Where(IsPull).GroupBy(e => (e.Scene, e.Boss)).OrderByDescending(g => g.Max(e => e.When)).Take(100).ToList();
        if (bosses.Count == 0) { body.Children.Add(Empty(T("Todavía no hay combates contra jefes guardados.", "No boss fights saved yet."))); return; }
        foreach (var b in bosses)
        {
            var (place, dif, _) = Place(b.Key.Scene, SameMaster(b)); int kills = b.Count(e => e.Killed == 1); var g = Cols(0, 150, 90, 110);
            var left = new StackPanel(); left.Children.Add(Txt(b.Key.Boss, 13.5, bold: true)); left.Children.Add(Txt(place + (dif != "" ? " " + dif : "") + "  ·  " + Day(b.Max(e => e.When)), 11, Styles.Soft)); g.Children.Add(left);
            var chip = ProgressChip(b.OrderBy(e => e.When).ThenBy(e => e.Offset).ToList()); chip.HorizontalAlignment = HorizontalAlignment.Right; Grid.SetColumn(chip, 1); g.Children.Add(chip);
            void Col(int i, string a, string under, string color = null) { var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; s.Children.Add(Txt(a, 13, color, true, TextAlignment.Right)); s.Children.Add(Txt(under, 10.5, Styles.Soft, align: TextAlignment.Right)); Grid.SetColumn(s, i); g.Children.Add(s); }
            Col(2, b.Count().ToString(), b.Count() == 1 ? "pull" : "pulls");
            double mine = b.Max(MyDps); Col(3, mine > 0 ? MeterLook.Short(mine) : "–", T("tu mejor DPS", "your best DPS"), Styles.Accent);
            var key = b.Key; body.Children.Add(Clickable(g, () => { histBoss = key; again(); }));
        }
    }

    static double LeastLife(IEnumerable<MeterHistory.Entry> l) => l.Where(e => e.Killed != 1 && e.Life >= 0).Select(e => e.Life).DefaultIfEmpty(1).Min();

    static Border ProgressChip(List<MeterHistory.Entry> pulls)
    {
        int first = pulls.FindIndex(e => e.Killed == 1), kills = pulls.Count(e => e.Killed == 1);
        return first < 0 ? Chip(T($"Mejor intento: {LeastLife(pulls) * 100:0}%", $"Best try: {LeastLife(pulls) * 100:0}%"), Gold)
            : Chip(kills == 1 ? T($"Muerto en el pull {first + 1}", $"Killed on pull {first + 1}") : T($"Muerto {kills} veces", $"Killed {kills} times"), Good);
    }

    void ProgressPage(StackPanel page, List<MeterHistory.Entry> all, Action again)
    {
        var (scene, boss) = histBoss.Value;
        page.Children.Add(Back(histRun != null ? histRun.Place : T("Historial", "History"), () => { histBoss = null; again(); }));
        var every = all.Where(e => IsPull(e) && e.Scene == scene && e.Boss == boss).OrderBy(e => e.When).ThenBy(e => e.Offset).ToList();
        if (every.Count == 0) { page.Children.Add(Empty(T("Ya no hay combates guardados contra este jefe.", "There are no saved fights against this boss any more."))); return; }
        int skipped = Math.Max(0, every.Count - MostPulls);
        var title = new StackPanel { Orientation = Orientation.Horizontal }; title.Children.Add(Txt(boss, 20, bold: true)); var chip = ProgressChip(every); chip.Margin = new Thickness(10, 3, 0, 0); title.Children.Add(chip); page.Children.Add(title);
        var (place, dif, _) = Place(scene, SameMaster(every)); string from = Day(every[0].When), to = Day(every[^1].When);
        page.Children.Add(Txt(place + (dif != "" ? " " + dif : "") + "  ·  " + (from == to ? from : from + " – " + to), 12.5, Styles.Soft));
        page.Children.Add(new Border { Height = 12 });
        double fast = every.Where(e => e.Killed == 1).Select(e => e.Seconds).DefaultIfEmpty(0).Min(), mine = every.Max(MyDps);
        page.Children.Add(Tiles(("PULLS", every.Count.ToString(), null),
            fast > 0 ? (T("MUERTO MÁS RÁPIDO", "FASTEST KILL"), MeterLook.Clock(fast), Good) : (T("LO MÁS CERCA", "CLOSEST"), $"{LeastLife(every) * 100:0.#}%", Gold),
            (T("TIEMPO PELEANDO", "TIME FIGHTING"), MeterLook.Clock(every.Sum(e => e.Seconds)), null), (T("TU MEJOR DPS", "YOUR BEST DPS"), mine > 0 ? MeterLook.Short(mine) : "–", Styles.Accent),
            (T("MUERTES POR PULL", "DEATHS PER PULL"), $"{(double)every.Sum(e => e.Deaths) / every.Count:0.#}", null)));
        page.Children.Add(WhenRead(every.Skip(skipped).ToList(), l => ProgressBody(l, skipped, again)));
    }

    UIElement ProgressBody(List<Pull> all, int skipped, Action again)
    {
        var s = new StackPanel();
        bool farmed = all.All(p => p.Killed); // never a wipe: how long it took says more than its life
        s.Children.Add(Caption(farmed ? T("Cuánto tardó en morir", "How long it took to die") : T("Vida que le quedó al jefe en cada pull", "Life the boss had left on each pull")));
        s.Children.Add(Card(farmed ? TimeChart(all, skipped, again) : LifeChart(all, skipped, again)));
        s.Children.Add(Note((farmed ? T("Mientras más baja la barra, más rápido murió. Haz clic en una para abrir ese combate.", "The shorter the bar, the faster it died. Click one to open that fight.")
            : T("Mientras más baja la barra, más cerca estuvieron de matarlo. Haz clic en una para abrir ese combate. No cuentan los intentos de menos de 10 segundos.", "The lower the bar goes, the closer it was. Click one to open that fight. Tries under 10 seconds do not count."))
            + (skipped > 0 ? T($" Se ven los últimos {all.Count}.", $" The last {all.Count} are shown.") : "")));

        var two = Cols(0, 12, 0); two.Margin = new Thickness(0, 14, 0, 0); two.ColumnDefinitions[2].Width = new GridLength(1, GridUnitType.Star);
        // The first to fall on each pull: that is where it starts to go wrong.
        var firsts = all.Where(p => p.Falls.Count > 0).Select(p => p.Falls.OrderBy(x => x.At).First()).ToList();
        string By((double At, string Name, bool Me, int Skill, bool Buff) x) { string n = x.Skill == 0 ? "" : HitName(histNames, x.Skill, x.Buff); return n == "" || n == T("Ataque", "Attack") ? T("Sin nombre", "No name") : n; }
        var left = new StackPanel(); left.Children.Add(Caption(T("Qué los mata", "What kills you"))); double[] w = { 0, 74, 92 }; var list = new StackPanel();
        var kinds = all.SelectMany(p => p.Falls).GroupBy(By).Select(g => (Name: g.Key, Count: g.Count(), First: firsts.Count(f => By(f) == g.Key))).OrderByDescending(x => x.First).ThenByDescending(x => x.Count).Take(7).ToList();
        if (kinds.Count == 0) list.Children.Add(Note(all.Sum(p => p.E.Deaths) == 0 ? T("Nadie murió en estos pulls.", "Nobody died on these pulls.") : T("Estas peleas se guardaron con una versión anterior, que no anotaba de qué murió cada uno.", "These fights were saved by an earlier version, which did not note what each one died to.")));
        else { var h = Cols(w); Cells(h, true, (T("MECÁNICA", "MECHANIC"), null), (T("MUERTES", "DEATHS"), null), (T("LA PRIMERA", "THE FIRST"), null)); list.Children.Add(h); }
        foreach (var (name, count, first) in kinds) { var r = Cols(w); r.Margin = new Thickness(0, 4, 0, 4); Cells(r, false, (name, Styles.Ink), (count.ToString(), Styles.Soft), (first == 0 ? "–" : PullsText(first), first > 0 ? SoftBad : Styles.Soft)); list.Children.Add(r); }
        left.Children.Add(Card(list)); if (kinds.Count > 0) left.Children.Add(Note(T("«La primera»: en cuántos pulls empezó ahí la caída del grupo.", "\"The first\": on how many pulls the group started to fall there."))); two.Children.Add(left);
        var right = new StackPanel(); right.Children.Add(Caption(T("Tu DPS, pull por pull", "Your DPS, pull by pull"))); right.Children.Add(Card(DpsLine(all, skipped))); Grid.SetColumn(right, 2); two.Children.Add(right);
        s.Children.Add(two);

        s.Children.Add(Caption(T("El grupo en este jefe", "The group on this boss"), 14));
        double[] v = { 26, 0, 74, 110, 110, 90, 130 }; var table = new StackPanel(); var head = Cols(v);
        Cells(head, true, (null, null), (T("JUGADOR", "PLAYER"), null), ("PULLS", null), (T("DPS MEDIO", "AVERAGE DPS"), null), (T("MEJOR DPS", "BEST DPS"), null), (T("MUERTES", "DEATHS"), null), (T("CAE PRIMERO", "FALLS FIRST"), null)); table.Children.Add(head);
        foreach (var p in Group(all).Take(20))
        {
            int f = firsts.Count(x => p.Me ? x.Me : !x.Me && x.Name == p.Name); var r = Cols(v); r.Margin = new Thickness(0, 3, 0, 3); r.Children.Add(ClassPic(p.Class, 16));
            Cells(r, false, (null, null), (p.Name, p.Me ? Styles.Accent : Styles.Ink), (p.Pulls.ToString(), Styles.Soft), (MeterLook.Short(p.Dps), null), (MeterLook.Short(p.Best), Styles.Soft), (p.Deaths.ToString(), Styles.Soft),
                (f == 0 ? "–" : f == 1 ? T("1 vez", "once") : T($"{f} veces", $"{f} times"), f > 1 ? SoftBad : Styles.Soft));
            table.Children.Add(r);
        }
        s.Children.Add(Card(table)); return s;
    }

    static TextBlock Note(string text) => new() { Text = text, FontSize = 11.5, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 6, 0, 0) };

    /// <summary>Everybody over several pulls, by their average DPS on the ones they were in.</summary>
    static List<(string Name, bool Me, int Class, int Pulls, double Dps, double Best, double Damage, double Heal, long Deaths)> Group(List<Pull> all) =>
        all.SelectMany(p => p.People.Select(q => (Secs: Math.Max(1, p.E.Seconds), Q: q))).GroupBy(x => KeyOf(x.Q)).Select(g =>
        {
            var q = g.Last().Q; double dmg = g.Sum(x => (double)x.Q.Damage);
            return (q.Name, q.Me, q.Class, g.Count(), dmg / g.Sum(x => x.Secs), g.Max(x => x.Q.Damage / x.Secs), dmg, g.Sum(x => (double)x.Q.Heal), g.Sum(x => x.Q.Deaths));
        }).OrderByDescending(p => p.Item5).ToList();

    /// <summary>A bar per pull hanging from the full life: how far down the boss was taken.</summary>
    UIElement LifeChart(List<Pull> all, int skipped, Action again)
    {
        const double W = 868, H = 170, L = 38; int n = all.Count; var c = new Canvas { Width = W, Height = H + 48, HorizontalAlignment = HorizontalAlignment.Left };
        foreach (int k in new[] { 100, 75, 50, 25, 0 }) { double y = 18 + H * (100 - k) / 100.0; c.Children.Add(new Line { X1 = L, X2 = W, Y1 = y, Y2 = y, Stroke = Hex("#26282E"), StrokeThickness = 1 }); PutAt(c, Txt($"{k}%", 10.5, Styles.Soft), 4, y - 8); }
        double step = Math.Min(70, (W - L - 6) / n), bw = Math.Min(46, step * .72), record = 0; int every = n <= 24 ? 1 : n <= 40 ? 2 : 5;
        for (int i = 0; i < n; i++)
        {
            var p = all[i]; double done = p.Done, x = L + 8 + i * step, h = Math.Max(3, H * done), mid = x + bw / 2; bool best = !p.Killed && done > record + .001; if (done > record) record = done;
            var bar = new Border { Width = bw, Height = h, CornerRadius = new CornerRadius(0, 0, 4, 4), Background = Tint(p.Killed ? Good : best ? Gold : OtherPull, p.Killed || best ? (byte)0xE0 : (byte)0xA0) }; PutAt(c, bar, x, 18);
            if (p.Killed || best || step >= 18) { var t = Txt(p.Killed ? "✓" : p.E.Life < 0 ? "?" : $"{p.E.Life * 100:0}", bw < 24 ? 9.5 : 11, p.Killed || best ? "#FFFFFF" : Styles.Soft, true); t.TextTrimming = TextTrimming.None; t.Width = 30; t.TextAlignment = TextAlignment.Center; t.IsHitTestVisible = false; PutAt(c, t, mid - 15, h + 34 > H + 18 ? h : h + 19); }
            if ((i + 1) % every == 0 || i == 0) { var q = Txt((skipped + i + 1).ToString(), 10.5, Styles.Soft); q.Width = 30; q.TextAlignment = TextAlignment.Center; PutAt(c, q, mid - 15, H + 22); }
            PutAt(c, Column(p, skipped + i + 1, step, H + 40, again), mid - step / 2, 0);
        }
        var s = new StackPanel(); s.Children.Add(c); s.Children.Add(Colors3((T("Récord hasta ese momento", "Best so far"), Gold), (T("Muerto", "Killed"), Good), (T("Otros pulls", "Other pulls"), OtherPull))); return s;
    }

    /// <summary>The whole column of a pull answers to the mouse, not only its bar: it opens that fight.</summary>
    Border Column(Pull p, int number, double width, double height, Action again)
    {
        var hit = new Border { Width = width, Height = height, Background = Brushes.Transparent, Cursor = Cursors.Hand, ToolTip = $"Pull {number} · {Outcome(p.E).Text} · {MeterLook.Clock(p.E.Seconds)} · {Day(p.E.When)} {p.E.When:HH:mm}" };
        hit.MouseEnter += (_, _) => hit.Background = Tint("#FFFFFF", 0x0D); hit.MouseLeave += (_, _) => hit.Background = Brushes.Transparent;
        hit.MouseLeftButtonUp += (_, _) => { histFight = p.E; fightVs = null; fallOpen = 0; histOpen.Clear(); again(); }; return hit;
    }

    /// <summary>A bar per kill with its time, for a boss that always dies.</summary>
    UIElement TimeChart(List<Pull> all, int skipped, Action again)
    {
        const double W = 868, H = 130, L = 38; int n = all.Count; var c = new Canvas { Width = W, Height = H + 44, HorizontalAlignment = HorizontalAlignment.Left };
        double most = all.Max(p => p.E.Seconds), least = all.Min(p => p.E.Seconds), top = Math.Max(1, most * 1.1), step = Math.Min(70, (W - L - 6) / n), bw = Math.Min(46, step * .72); int every = n <= 24 ? 1 : n <= 40 ? 2 : 5;
        foreach (double k in new[] { 0, .5, 1.0 }) { double y = 18 + H * (1 - k); c.Children.Add(new Line { X1 = L, X2 = W, Y1 = y, Y2 = y, Stroke = Hex("#26282E"), StrokeThickness = 1 }); PutAt(c, Txt(MeterLook.Clock(top * k), 10.5, Styles.Soft), 4, y - 8); }
        for (int i = 0; i < n; i++)
        {
            var p = all[i]; double h = Math.Max(3, H * p.E.Seconds / top), mid = L + 8 + i * step + bw / 2; bool best = p.E.Seconds == least;
            PutAt(c, new Border { Width = bw, Height = h, CornerRadius = new CornerRadius(4, 4, 0, 0), Background = Tint(best ? Gold : Good, best ? (byte)0xE0 : (byte)0x90) }, mid - bw / 2, 18 + H - h);
            if (best || step >= 30) { var t = Txt(MeterLook.Clock(p.E.Seconds), 10.5, best ? "#FFFFFF" : Styles.Soft, true); t.Width = 40; t.TextAlignment = TextAlignment.Center; PutAt(c, t, mid - 20, H - h + 2); }
            if ((i + 1) % every == 0 || i == 0) { var q = Txt((skipped + i + 1).ToString(), 10.5, Styles.Soft); q.Width = 30; q.TextAlignment = TextAlignment.Center; PutAt(c, q, mid - 15, H + 21); }
            PutAt(c, Column(p, skipped + i + 1, step, H + 38, again), mid - step / 2, 0);
        }
        var s = new StackPanel(); s.Children.Add(c); s.Children.Add(Colors3((T("El más rápido", "The fastest"), Gold), (T("Los demás", "The rest"), Good))); return s;
    }

    UIElement DpsLine(List<Pull> all, int skipped)
    {
        var mine = all.Select((p, i) => (I: i, Dps: MyDps(p.E), p.Killed)).Where(x => x.Dps > 0).ToList(); int n = all.Count;
        if (mine.Count == 0) return Txt(T("No hiciste daño en estos pulls.", "You did no damage on these pulls."), 12, Styles.Soft);
        const double W = 408, H = 150; var c = new Canvas { Width = W, Height = H + 26, HorizontalAlignment = HorizontalAlignment.Left }; double top = mine.Max(x => x.Dps) * 1.08;
        double X(int i) => 48 + (W - 60) * (n == 1 ? .5 : (double)i / (n - 1)); double Y(double d) => H * (1 - d / top) + 6;
        foreach (double k in new[] { 0, .5, 1.0 }) { double y = Y(top * k); c.Children.Add(new Line { X1 = 44, X2 = W, Y1 = y, Y2 = y, Stroke = Hex("#26282E") }); PutAt(c, Txt(k == 0 ? "0" : MeterLook.Short(top * k), 10, Styles.Soft), 0, y - 8); }
        c.Children.Add(new Polyline { Stroke = Hex(Styles.Accent), StrokeThickness = 2.2, StrokeLineJoin = PenLineJoin.Round, Points = new PointCollection(mine.Select(x => new Point(X(x.I), Y(x.Dps)))) });
        foreach (var x in mine) PutAt(c, new Ellipse { Width = 7, Height = 7, Fill = Hex(x.Killed ? Good : Styles.Accent), ToolTip = $"Pull {skipped + x.I + 1} · {MeterLook.Short(x.Dps)} DPS" }, X(x.I) - 3.5, Y(x.Dps) - 3.5);
        PutAt(c, Txt($"pull {skipped + 1}", 10.5, Styles.Soft), 44, H + 10); if (n > 1) { var end = Txt($"pull {skipped + n}", 10.5, Styles.Soft, align: TextAlignment.Right); end.Width = 60; PutAt(c, end, W - 60, H + 10); }
        return c;
    }

    // ───────────── The night in one picture ─────────────

    void NightPage(StackPanel page, List<MeterHistory.Entry> all, Action again)
    {
        var night = histNight.Value;
        page.Children.Add(Back(histRun != null ? histRun.Place : T("Historial", "History"), () => { histNight = null; again(); }));
        var of = all.Where(e => IsPull(e) && NightOf(e.When) == night).OrderBy(e => e.When).ThenBy(e => e.Offset).ToList();
        page.Children.Add(Txt(T("Resumen de la noche", "Night summary"), 20, bold: true));
        if (of.Count == 0) { page.Children.Add(new Border { Height = 12 }); page.Children.Add(Empty(T("Ese día no hay combates contra jefes guardados.", "No boss fights saved that day."))); return; }
        var places = of.GroupBy(e => e.Scene).ToList();
        // It starts with the raid if there was one: a night's dungeons are usually with other people.
        if (!places.Any(g => nightPlaces.Contains(g.Key))) { nightPlaces.Clear(); foreach (var g in places.Where(g => !places.Any(IsRaid) || IsRaid(g))) nightPlaces.Add(g.Key); }
        static bool IsRaid(IEnumerable<MeterHistory.Entry> g) => g.Any(e => e.Raid);
        page.Children.Add(Txt(T("Una imagen con todos los jefes, lista para pegar en Discord. Elige qué lugares entran.", "One picture with every boss, ready to paste in Discord. Choose which places go in."), 12.5, Styles.Soft));
        var chips = new WrapPanel { Margin = new Thickness(0, 10, 0, 8) };
        foreach (var g in places)
        {
            int id = g.Key; bool on = nightPlaces.Contains(id); var (name, dif, _) = Place(id, SameMaster(g));
            var c = new Border { CornerRadius = new CornerRadius(7), Padding = new Thickness(10, 4, 10, 5), Margin = new Thickness(0, 0, 6, 6), Cursor = Cursors.Hand, Background = on ? Tint(Styles.Accent, 0x33) : Hex("#1A1B1F"), BorderBrush = on ? Hex(Styles.Accent) : Hex(Styles.Line), BorderThickness = new Thickness(1),
                Child = Txt((on ? "✓  " : "") + name + (dif != "" ? " " + dif : ""), 12, on ? Styles.Ink : Styles.Soft) };
            c.MouseLeftButtonUp += (_, _) => { if (!nightPlaces.Remove(id)) nightPlaces.Add(id); else if (nightPlaces.Count == 0) nightPlaces.Add(id); again(); }; // at least one stays
            chips.Children.Add(c);
        }
        if (places.Count > 1) page.Children.Add(chips); else page.Children.Add(new Border { Height = 12 });
        var chosen = of.Where(e => nightPlaces.Contains(e.Scene)).ToList(); bool raid = chosen.Any(e => e.Raid);
        page.Children.Add(WhenRead(chosen.TakeLast(MostNight).ToList(), l =>
        {
            var picture = Picture(NightCard(night, raid, l)); if (sharePhoto != null) { SavePicture(picture, sharePhoto); sharePhoto = null; }
            var s = new StackPanel(); string text = T("Copiar imagen", "Copy picture"); var copy = MakeButton(text, (_, _) => { }, true); copy.HorizontalAlignment = HorizontalAlignment.Left; copy.Margin = new Thickness(0, 0, 0, 10); copy.ToolTip = T("Para pegarla en Discord", "To paste it in Discord");
            copy.Click += (_, _) =>
            {
                try { Clipboard.SetImage(picture); copy.Content = T("Copiado", "Copied"); } catch { copy.Content = T("No se pudo copiar", "Could not copy"); } // another program may hold the clipboard
                var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) }; t.Tick += (_, _) => { t.Stop(); copy.Content = text; }; t.Start();
            };
            s.Children.Add(copy);
            s.Children.Add(new Border { BorderBrush = Hex(Styles.Line), BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Left, Child = new Image { Source = picture, Width = picture.PixelWidth / 1.5, Stretch = Stretch.Uniform } });
            return s;
        }));
    }

    /// <summary>The picture: totals, a row per boss with its pulls, who stood out, and the group. It never says who fell first: that is only for the own page.</summary>
    UIElement NightCard(DateTime night, bool raid, List<Pull> all)
    {
        const double W = 760; const int MostBosses = 14; var s = new StackPanel { Width = W };
        var bosses = all.GroupBy(p => (p.E.Scene, p.E.Boss)).Select(g => (g.Key.Boss, g.Key.Scene, Pulls: g.ToList())).ToList(); int kills = bosses.Count(b => b.Pulls.Any(p => p.Killed)), wipes = all.Count(p => !p.Killed);
        s.Children.Add(Spread(Txt(raid ? T("Noche de raid", "Raid night") : T("Resumen de la noche", "Night summary"), 24, bold: true), Txt("Lala Overlay", 12.5, Styles.Accent, true)));
        // Always the date: "today" would mean nothing in a picture seen another day.
        string date = night.ToString(T("dddd d 'de' MMMM", "dddd, MMMM d"), English ? System.Globalization.CultureInfo.InvariantCulture : new System.Globalization.CultureInfo("es-ES")); s.Children.Add(Txt(char.ToUpper(date[0]) + date[1..], 12.5, Styles.Soft));
        s.Children.Add(new Border { Height = 12 });
        var tiles = (FrameworkElement)Tiles((T("JEFES MUERTOS", "BOSSES KILLED"), T($"{kills} de {bosses.Count}", $"{kills} of {bosses.Count}"), kills > 0 ? Good : null), ("PULLS", all.Count.ToString(), null), ("WIPES", wipes.ToString(), wipes > 0 ? Bad : null),
            (T("TIEMPO PELEANDO", "TIME FIGHTING"), MeterLook.Clock(all.Sum(p => p.E.Seconds)), null), (T("MUERTES", "DEATHS"), all.Sum(p => p.E.Deaths).ToString(), null)); tiles.Margin = new Thickness(0, 0, -6, 12); s.Children.Add(tiles);
        foreach (var (boss, scene, pulls) in bosses.Take(MostBosses))
        {
            var kill = pulls.Where(p => p.Killed).OrderBy(p => p.E.Seconds).FirstOrDefault(); var (place, dif, _) = Place(scene, SameMaster(pulls.Select(p => p.E))); var g = Cols(0, 130); var a = new StackPanel();
            var t = Cols(0, 0); t.ColumnDefinitions[0].Width = GridLength.Auto; t.Children.Add(Txt(boss, 14.5, bold: true)); var where = Txt(place + (dif != "" ? " " + dif : ""), 12, Styles.Soft); where.Margin = new Thickness(8, 2, 0, 0); Grid.SetColumn(where, 1); t.Children.Add(where); a.Children.Add(t);
            var squares = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            foreach (var p in pulls)
            {
                string col = p.Killed ? Good : Bad; var cell = new Grid { Width = 22, Height = 22, Margin = new Thickness(0, 0, 4, 4) };
                cell.Children.Add(new Border { CornerRadius = new CornerRadius(4), Background = Tint(col, 0x28) }); cell.Children.Add(new Border { CornerRadius = new CornerRadius(4), Background = Tint(col, 0xB0), Height = Math.Max(2, 22 * p.Done), VerticalAlignment = VerticalAlignment.Bottom }); squares.Children.Add(cell);
            }
            a.Children.Add(squares); g.Children.Add(a);
            var r = new StackPanel(); var chip = kill != null ? Chip(T("Muerto", "Killed"), Good) : Chip(T($"Quedó al {LeastLife(pulls.Select(p => p.E)) * 100:0}%", $"Left at {LeastLife(pulls.Select(p => p.E)) * 100:0}%"), Bad); chip.Margin = new Thickness(0); chip.HorizontalAlignment = HorizontalAlignment.Right; r.Children.Add(chip);
            var u = Txt((kill != null ? MeterLook.Clock(kill.E.Seconds) + "  ·  " : "") + PullsText(pulls.Count), 12, Styles.Soft, align: TextAlignment.Right); u.Margin = new Thickness(0, 5, 0, 0); r.Children.Add(u); Grid.SetColumn(r, 1); g.Children.Add(r);
            s.Children.Add(new Border { Child = g, Padding = new Thickness(14, 9, 12, 6), Margin = new Thickness(0, 0, 0, 6), CornerRadius = new CornerRadius(8), Background = Hex(Styles.Card) });
        }
        if (bosses.Count > MostBosses) { int more = bosses.Count - MostBosses; s.Children.Add(Note(more == 1 ? T("y 1 jefe más", "and 1 more boss") : T($"y {more} jefes más", $"and {more} more bosses"))); }

        var people = Group(all); if (people.Count == 0) return s;
        s.Children.Add(Caption(T("Destacados", "Highlights"), 10)); var awards = new UniformGrid { Rows = 1, Margin = new Thickness(0, 0, -8, 4) };
        void Award(string title, string name, bool me, int cls, string value)
        {
            var q = new StackPanel(); q.Children.Add(Txt(title, 10.5, Styles.Soft, true)); var l = Cols(24, 0); l.Margin = new Thickness(0, 5, 0, 1); l.Children.Add(ClassPic(cls, 18)); var nm = Txt(name, 14, me ? Styles.Accent : Styles.Ink, true); Grid.SetColumn(nm, 1); l.Children.Add(nm); q.Children.Add(l); q.Children.Add(Txt(value, 12, Styles.Soft));
            awards.Children.Add(new Border { Child = q, Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(12, 9, 8, 10), CornerRadius = new CornerRadius(8), Background = Hex(Styles.Card), BorderBrush = Tint(Gold, 0x60), BorderThickness = new Thickness(1) });
        }
        var top = people.MaxBy(p => p.Best); Award(T("MEJOR DPS EN UN PULL", "BEST DPS ON A PULL"), top.Name, top.Me, top.Class, MeterLook.Short(top.Best) + " DPS");
        var most = people.MaxBy(p => p.Damage); Award(T("MÁS DAÑO", "MOST DAMAGE"), most.Name, most.Me, most.Class, MeterLook.Short(most.Damage) + T(" en total", " in all"));
        var heal = people.MaxBy(p => p.Heal); if (heal.Heal > 0) Award(T("MÁS CURACIÓN", "MOST HEALING"), heal.Name, heal.Me, heal.Class, MeterLook.Short(heal.Heal) + T(" en total", " in all"));
        if (all.Sum(p => p.E.Deaths) > 0) { var there = people.Where(p => p.Pulls * 2 >= all.Count).DefaultIfEmpty(people.MaxBy(p => p.Pulls)).ToList(); var safe = there.OrderBy(p => (double)p.Deaths / p.Pulls).ThenByDescending(p => p.Pulls).First(); Award(T("QUIEN MENOS MURIÓ", "FEWEST DEATHS"), safe.Name, safe.Me, safe.Class, T($"{safe.Deaths} en {PullsText(safe.Pulls)}", $"{safe.Deaths} in {PullsText(safe.Pulls)}")); }
        s.Children.Add(awards);

        s.Children.Add(Caption(T("El grupo", "The group"), 10)); double[] w = { 24, 24, 0, 60, 90, 90, 90, 70 }; var head = Cols(w); head.Margin = new Thickness(8, 0, 10, 3);
        Cells(head, true, (null, null), (null, null), (null, null), ("PULLS", null), (T("DPS MEDIO", "AVG DPS"), null), (T("MEJOR DPS", "BEST DPS"), null), (T("DAÑO", "DAMAGE"), null), (T("MUERTES", "DEATHS"), null)); var hn = Txt(T("JUGADOR", "PLAYER"), 10.5, Styles.Soft, true); Grid.SetColumn(hn, 2); head.Children.Add(hn); s.Children.Add(head);
        double max = Math.Max(1, people[0].Dps); int rank = 0;
        foreach (var p in people.Take(20))
        {
            var c = MeterPanel.ColorOf(p.Class); var g = Cols(w); g.Margin = new Thickness(8, 0, 10, 0); g.Children.Add(Txt((++rank).ToString(), 11, Styles.Soft)); var pic = ClassPic(p.Class, 16); Grid.SetColumn(pic, 1); g.Children.Add(pic); var name = Txt(p.Name, 13, p.Me ? Styles.Accent : Styles.Ink, true); Grid.SetColumn(name, 2); g.Children.Add(name);
            Cells(g, false, (null, null), (null, null), (null, null), (p.Pulls.ToString(), "#C4C8CF"), (MeterLook.Short(p.Dps), null), (MeterLook.Short(p.Best), "#C4C8CF"), (MeterLook.Short(p.Damage), "#C4C8CF"), (p.Deaths.ToString(), p.Deaths > 0 ? SoftBad : Styles.Soft));
            var cell = new Grid { Height = 25, Margin = new Thickness(0, 0, 0, 3) }; cell.Children.Add(new Border { Background = Hex("#1A1B1F"), CornerRadius = new CornerRadius(5) });
            cell.Children.Add(new Border { Width = Math.Max(3, W * p.Dps / max), HorizontalAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(5), Background = new LinearGradientBrush(Color.FromArgb(120, c.R, c.G, c.B), Color.FromArgb(45, c.R, c.G, c.B), 0) }); cell.Children.Add(g); s.Children.Add(cell);
        }
        if (people.Count > 20) s.Children.Add(Note(T($"y {people.Count - 20} más", $"and {people.Count - 20} more")));
        return s;
    }

    static BitmapSource Picture(UIElement content)
    {
        var frame = new Border { Child = content, Background = Hex("#111214"), Padding = new Thickness(26, 22, 26, 22) }; System.Windows.Documents.TextElement.SetFontFamily(frame, new FontFamily("Segoe UI"));
        frame.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); frame.Arrange(new Rect(frame.DesiredSize)); frame.UpdateLayout();
        var r = new RenderTargetBitmap((int)Math.Ceiling(frame.ActualWidth * 1.5), (int)Math.Ceiling(frame.ActualHeight * 1.5), 144, 144, PixelFormats.Pbgra32); r.Render(frame); r.Freeze();
        return r;
    }

    static void SavePicture(BitmapSource b, string file) { var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); using var o = System.IO.File.Create(file); e.Save(o); }
}
