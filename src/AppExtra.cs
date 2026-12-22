using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>
/// The deeper look at a fight, each part off until it is chosen: what your group kept on the boss, the moments of most damage,
/// and who was hit by each mechanic.
/// </summary>
public partial class App
{
    const int BurstTab = 8, HitsTab = 9; // after the ones that were there before, so the numbers of those do not change
    const string TheBoss = "\tboss"; // as the one looked at in the buffs
    bool marksAll; string renaming;

    /// <summary>The meter's choices that the reader has to know.</summary>
    void ApplyExtras() => world.MarkBoss = MeterLook.On && MeterLook.BossMarks;

    sealed record MarkRow(string Key, string Name, string Icon, double Total, List<(double From, double To)> On, List<(string Name, int Class)> By)
    {
        /// <summary>How much of that stretch it was on (0..1).</summary>
        public double In(double a, double b) => b <= a ? 0 : Math.Clamp(On.Sum(s => Math.Max(0, Math.Min(b, s.To) - Math.Max(a, s.From))) / (b - a), 0, 1);
    }
    /// <summary>The debuffs kept in a fight, those of the same name together, the ones on the longest first.</summary>
    static List<MarkRow> MarkRows(Meter.Fight f, double span, bool all)
    {
        var rows = new List<MarkRow>();
        foreach (var g in f.Marks.Values.Select(m => (M: m, N: MarkNames.Of(m.Id))).Where(x => x.N.Icon != "").GroupBy(x => x.N.Name))
        {
            double total = g.Max(x => x.M.Total); if (!all && !BossPrefs.Shown(g.Key, total)) continue;
            var on = new List<(double From, double To)>();
            foreach (var s in g.SelectMany(x => x.M.On).Where(s => s.From < span).OrderBy(s => s.From))
            {
                double to = Math.Min(span, Math.Max(s.To, s.From + .25));
                if (on.Count > 0 && s.From <= on[^1].To + .1) on[^1] = (on[^1].From, Math.Max(on[^1].To, to)); else on.Add((s.From, to));
            }
            var by = g.SelectMany(x => x.M.By).GroupBy(x => x.Key).OrderByDescending(x => x.Sum(y => y.Value)).Select(x => x.Key).ToList();
            if (on.Count > 0) rows.Add(new(g.Key, BossPrefs.Named(g.Key), g.First().N.Icon, total, on, by));
        }
        return rows.OrderByDescending(r => r.In(0, span)).ToList();
    }
    static double Span(Meter.Fight f, double secs) => Math.Max(secs, f.Last - f.Start);

    /// <summary>What the boss had on it, with the moments it was missing.</summary>
    void MarksOfBoss(StackPanel body, Meter.Fight f, double secs, Action again)
    {
        double span = Span(f, secs); var rows = MarkRows(f, span, marksAll);
        body.Children.Add(Spread(Txt(T("Lo que tu grupo le puso al jefe. Los tramos vacíos son los momentos en que faltó.", "What your group put on the boss. The empty stretches are when it was missing."), 12, Styles.Soft),
            Labeled(T("Mostrar todos", "Show all"), Switch(marksAll, x => { marksAll = x; again(); }))));
        body.Children.Add(new Border { Height = 8 });
        RenameCard(body, again);
        if (rows.Count == 0) { body.Children.Add(Empty(T("Nada que mostrar.", "Nothing to show."))); return; }
        const double W = 340; double[] w = { 30, 0, 120, W + 14, 56, 60, 62 }; var box = new StackPanel(); var head = Cols(w); head.Margin = new Thickness(0, 0, 0, 4);
        Cells(head, true, (null, null), ("DEBUFF", null), (null, null), (null, null), (T("ACTIVO", "UPTIME"), null), (T("HUECOS", "GAPS"), null), (T("MEDIDOR", "METER"), null));
        var by = Txt(T("LO PUSO", "PUT BY"), 10.5, Styles.Soft, true); Grid.SetColumn(by, 2); head.Children.Add(by); var ax = TimeAxis(span, W); Grid.SetColumn(ax, 3); head.Children.Add(ax); box.Children.Add(head);
        foreach (var d in rows)
        {
            var g = Cols(w); g.Margin = new Thickness(0, 4, 0, 4); g.Background = Brushes.Transparent; g.Children.Add(GameIcon(d.Icon, 22)); double up = d.In(0, span);
            var c = new Canvas { Width = W, Height = 14, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
            PutAt(c, new Border { Width = W, Height = 14, CornerRadius = new CornerRadius(3), Background = Hex("#22242A") }, 0, 0); PutAt(c, Stretches(d.On, span, W, 14, Tint(Styles.Accent, 0xD0)), 0, 0);
            Grid.SetColumn(c, 3); g.Children.Add(c);
            if (d.By.Count > 0)
            {
                var who = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, ToolTip = string.Join("\n", d.By.Select(b => b.Name)) };
                who.Children.Add(Emblem(d.By[0].Class, new SolidColorBrush(MeterPanel.ColorOf(d.By[0].Class)), 14)); var wn = Txt(d.By[0].Name, 12, Styles.Soft); wn.Margin = new Thickness(5, 0, 4, 0); wn.MaxWidth = d.By.Count > 1 ? 68 : 92; who.Children.Add(wn); if (d.By.Count > 1) who.Children.Add(Txt($"+{d.By.Count - 1}", 11, Styles.Soft));
                Grid.SetColumn(who, 2); g.Children.Add(who);
            }
            Cells(g, false, (null, null), (d.Name, Styles.Ink), (null, null), (null, null), ($"{up * 100:0}%", up >= .8 ? Good : up >= .5 ? "#F2C230" : Bad), (d.On.Count > 1 ? (d.On.Count - 1).ToString() : "–", Styles.Soft));
            bool seen = BossPrefs.Shown(d.Key, d.Total);
            var eye = new Border { Background = Brushes.Transparent, Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Right, Padding = new Thickness(8, 2, 4, 2), ToolTip = seen ? T("Se ve en el medidor durante la pelea. Clic para quitarlo.", "It shows in the meter during the fight. Click to take it off.") : T("Clic para verlo en el medidor durante la pelea.", "Click to see it in the meter during the fight."),
                Child = new TextBlock { Text = seen ? "\uE73E" : "\uE711", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 13, Foreground = Hex(seen ? Styles.Accent : "#5A5E66") } };
            eye.MouseLeftButtonUp += (_, _) => { BossPrefs.Show(d.Key, !seen); again(); }; Grid.SetColumn(eye, 6); g.Children.Add(eye);
            CanRename(g, d.Key, again); box.Children.Add(g);
        }
        body.Children.Add(Card(box)); body.Children.Add(RenameHint());
    }
    static UIElement Labeled(string text, UIElement control) { var s = new StackPanel { Orientation = Orientation.Horizontal }; var t = Txt(text, 12, Styles.Soft); t.Margin = new Thickness(0, 0, 8, 0); s.Children.Add(t); s.Children.Add(control); return s; }
    static FrameworkElement Stretches(List<(double From, double To)> on, double span, double width, double height, Brush brush)
    {
        var geo = new StreamGeometry(); using (var g = geo.Open()) foreach (var (a, b) in on) { double x = width * a / span, q = Math.Max(1.5, width * (b - a) / span); g.BeginFigure(new Point(x, 0), true, true); g.LineTo(new Point(x + q, 0), false, false); g.LineTo(new Point(x + q, height), false, false); g.LineTo(new Point(x, height), false, false); }
        geo.Freeze(); return new Path { Data = geo, Fill = brush, Width = width, Height = height };
    }

    // ---- your own names
    static TextBlock RenameHint() => new() { Text = T("Clic derecho en un nombre para cambiarlo.", "Right-click a name to change it."), FontSize = 11, Foreground = Hex(Styles.Soft), Margin = new Thickness(2, 6, 0, 0) };
    void CanRename(FrameworkElement e, string key, Action again) => e.MouseRightButtonUp += (_, m) => { m.Handled = true; renaming = key; again(); };
    void RenameCard(StackPanel body, Action again)
    {
        if (renaming == null) return; string key = renaming;
        var t = new TextBox { Text = BossPrefs.Named(key), Width = 260, MaxLength = 40, FontSize = 12.5, Padding = new Thickness(8, 5, 8, 5), Background = Hex("#1C1D21"), Foreground = Hex(Styles.Ink), CaretBrush = Hex(Styles.Ink), BorderBrush = Hex(Styles.Line) };
        void Done(string to) { if (to != null) BossPrefs.Rename(key, to); renaming = null; again(); }
        t.KeyDown += (_, k) => { if (k.Key == Key.Enter) Done(t.Text); else if (k.Key == Key.Escape) Done(null); };
        t.Loaded += (_, _) => { t.Focus(); t.SelectAll(); };
        var s = new StackPanel { Orientation = Orientation.Horizontal }; var l = Txt(T("Nombre", "Name"), 12.5, Styles.Soft); l.Margin = new Thickness(0, 0, 10, 0); s.Children.Add(l); s.Children.Add(t);
        foreach (var (n, to) in new (string, Func<string>)[] { (T("Guardar", "Save"), () => t.Text), (T("El del juego", "The game's"), () => ""), (T("Cancelar", "Cancel"), () => null) }) { var b = MakeButton(n, (_, _) => Done(to())); b.Margin = new Thickness(8, 0, 0, 0); s.Children.Add(b); }
        body.Children.Add(Card(s)); body.Children.Add(new Border { Height = 8 });
    }

    // ---- the moments of most damage
    static readonly string[] WindowTint = { "#F2C230", "#4CC3FF", "#FF8A5C", "#B48CFF", "#5BE08A", "#FF7AB8" };
    /// <summary>The stretches with much more damage than usual, and the ones with the boss broken; the six that gave the most, in order.</summary>
    static List<(double From, double To, bool Broken)> Bursts(double[] perSec, int step, double span, List<(double From, double To)> breaks)
    {
        int n = perSec.Length; double avg = perSec.Sum() * step / span; var found = new List<(double From, double To, bool Broken)>();
        foreach (var (a, b) in breaks) if (b - a >= 2) found.Add((a, Math.Min(span, b), true));
        for (int i = 0, from = -1; i <= n; i++)
        {
            bool hot = i < n && perSec[i] > avg * 1.65;
            if (hot && from < 0) from = i;
            if (hot || from < 0) continue;
            double a = from * step, b = Math.Min(span, i * step); from = -1;
            if (b - a >= 4 && !found.Any(w => w.Broken && Math.Min(b, w.To) - Math.Max(a, w.From) > .5 * Math.Min(b - a, w.To - w.From))) found.Add((a, b, false));
        }
        double Of((double From, double To, bool) w) { double s = 0; for (int i = (int)(w.From / step); i < n && i * step < w.To; i++) s += perSec[i] * step; return s; }
        return found.OrderByDescending(w => Of(w)).Take(WindowTint.Length).OrderBy(w => w.From).ToList();
    }

    void BurstPage(StackPanel body, Meter.Fight f, List<Meter.Fighter> people, double secs)
    {
        double span = Span(f, secs); int step = Math.Max(1, f.Step), n = Math.Min(people.Select(p => p.PerSecond.Count).DefaultIfEmpty(0).Max(), (int)Math.Ceiling(span / step) + 1);
        var sum = new double[n]; foreach (var p in people) for (int i = 0; i < Math.Min(n, p.PerSecond.Count); i++) sum[i] += (double)p.PerSecond[i] / step;
        var sm = new double[n]; int half = Math.Max(1, 4 / step); for (int i = 0; i < n; i++) { double s = 0, ws = 0; for (int j = Math.Max(0, i - half); j <= Math.Min(n - 1, i + half); j++) { double q = half + 1 - Math.Abs(i - j); s += q * sum[j]; ws += q; } sm[i] = s / ws; }
        var wins = n < 3 ? new() : Bursts(sm, step, span, Breaks(f, span));
        if (wins.Count == 0) { body.Children.Add(Empty(T("El daño fue parejo: no hay momentos que destaquen.", "The damage was even: no moment stands out."))); return; }
        double all = Math.Max(1, people.Sum(p => (double)p.Damage[0])), avg = all / Math.Max(1, secs);
        // A point holds a few seconds: the ones at the edges count for the part inside.
        double Dmg(Meter.Fighter p, double a, double b) { double s = 0; for (int i = Math.Max(0, (int)(a / step)); i < p.PerSecond.Count && i * step < b; i++) s += p.PerSecond[i] * (Math.Min(b, (i + 1) * step) - Math.Max(a, i * step)) / step; return s; }
        var marks = MarkRows(f, span, false);
        body.Children.Add(Txt(T("Los momentos en que el grupo pegó mucho más de lo normal, y los que tuvo al jefe roto.", "When the group hit much harder than usual, and when the boss was broken."), 12, Styles.Soft)); body.Children.Add(new Border { Height = 8 });

        const double W = 868, H = 150, L = 6; var c = new Canvas { Width = W, Height = H + 40, HorizontalAlignment = HorizontalAlignment.Left }; double top = Math.Max(1, sm.Max()) * 1.06; double X(double t) => L + (W - 2 * L) * Math.Clamp(t / span, 0, 1);
        FrameworkElement Number(int k) => new Border { Width = 20, Height = 18, CornerRadius = new CornerRadius(4), Background = Hex(WindowTint[k]), VerticalAlignment = VerticalAlignment.Center, Child = new TextBlock { Text = (k + 1).ToString(), FontSize = 11.5, FontWeight = FontWeights.Bold, Foreground = Hex("#0D0F12"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
        for (int k = 0; k < wins.Count; k++) { var (a, b, _) = wins[k]; PutAt(c, new Border { Width = Math.Max(2, X(b) - X(a)), Height = H, Background = Tint(WindowTint[k], 0x2C), BorderBrush = Tint(WindowTint[k], 0xC0), BorderThickness = new Thickness(1, 0, 1, 0) }, X(a), 22); PutAt(c, Number(k), (X(a) + X(b)) / 2 - 10, 0); }
        double ya = 22 + H * (1 - Math.Min(1, avg / top)); c.Children.Add(new Line { X1 = L, X2 = W - L, Y1 = ya, Y2 = ya, Stroke = Hex("#6E737C"), StrokeThickness = 1, StrokeDashArray = new DoubleCollection { 4, 4 } }); PutAt(c, Txt(T("media ", "average ") + MeterLook.Short(avg), 10.5, Styles.Soft), W - 90, ya - 17);
        var pl = new Polyline { Stroke = Brushes.White, StrokeThickness = 2, StrokeLineJoin = PenLineJoin.Round }; for (int i = 0; i < n && i * step <= span; i++) pl.Points.Add(new Point(X((i + .5) * step), 22 + H * (1 - sm[i] / top))); c.Children.Add(pl); PutAt(c, TimeAxis(span, W - 2 * L), L, H + 26);
        body.Children.Add(Card(c)); body.Children.Add(new Border { Height = 10 });

        var cards = new UniformGrid { Columns = 3 }; var tot = wins.Select(v => people.Sum(p => Dmg(p, v.From, v.To))).ToArray();
        for (int k = 0; k < wins.Count; k++)
        {
            var (a, b, broken) = wins[k]; var s = new StackPanel(); double rate = tot[k] / (b - a);
            var h = new StackPanel { Orientation = Orientation.Horizontal }; h.Children.Add(Number(k)); var ti = Txt(MeterLook.Clock(a) + T(" a ", " to ") + MeterLook.Clock(b), 14, bold: true); ti.Margin = new Thickness(8, 0, 8, 0); h.Children.Add(ti); if (broken) h.Children.Add(Chip(T("ROTO", "BROKEN"), "#F2C230")); s.Children.Add(Spread(h, Txt($"{b - a:0} s", 12, Styles.Soft)));
            var big = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) }; big.Children.Add(Txt(MeterLook.Short(tot[k]), 20, bold: true)); var sh = Txt(T($"{100 * tot[k] / all:0}% del daño", $"{100 * tot[k] / all:0}% of the damage"), 12, Styles.Soft); sh.Margin = new Thickness(8, 6, 0, 0); big.Children.Add(sh); s.Children.Add(big);
            s.Children.Add(Txt(T($"{MeterLook.Short(rate)} DPS  ·  x{rate / avg:0.0} de lo normal", $"{MeterLook.Short(rate)} DPS  ·  x{rate / avg:0.0} the usual"), 12, Styles.Soft)); s.Children.Add(new Border { Height = 8 });
            var order = people.Select(p => (P: p, D: Dmg(p, a, b))).Where(x => x.D > 0).OrderByDescending(x => x.D).ToList(); var tops = order.Take(5).ToList(); int mine = order.FindIndex(x => x.P.Uuid == -1); if (mine >= 5) tops.Add(order[mine]);
            foreach (var (p, dm) in tops) { bool me = p.Uuid == -1; var g = Cols(22, 0, 62, 40); g.Margin = new Thickness(0, 2, 0, 2); g.Children.Add(Emblem(p.Class, new SolidColorBrush(MeterPanel.ColorOf(p.Class)), 15)); Cells(g, false, (null, null), ((me && mine >= 5 ? $"{mine + 1}. " : "") + (p.Name == "" ? "?" : p.Name), me ? Styles.Accent : Styles.Ink), (MeterLook.Short(dm), null), ($"{100 * dm / Math.Max(1, tot[k]):0}%", Styles.Soft)); s.Children.Add(g); }
            if (marks.Count > 0)
            {
                s.Children.Add(Caption(T("Debuffs en el jefe", "Debuffs on the boss"), 10)); var ics = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
                foreach (var d in marks.Take(14)) { bool on = d.In(a, b) >= .5; var ic = GameIcon(d.Icon, 24); ic.Opacity = on ? 1 : .22; ics.Children.Add(new Border { Child = ic, Margin = new Thickness(0, 0, 4, 4), CornerRadius = new CornerRadius(5), BorderThickness = new Thickness(1.4), BorderBrush = Tint(on ? Good : Bad, on ? (byte)0xB0 : (byte)0x90), ToolTip = $"{d.Name} · {100 * d.In(a, b):0}%" }); }
                s.Children.Add(ics);
                // Missing: only what the group keeps on for a good part of the fight.
                var miss = marks.Where(d => d.In(0, span) >= .25 && d.In(a, b) < .5).Select(d => d.Name).ToList();
                s.Children.Add(new TextBlock { Text = miss.Count == 0 ? T("No faltó ninguno de los habituales", "None of the usual ones was missing") : T("Faltó: ", "Missing: ") + string.Join(", ", miss), FontSize = 11.5, Foreground = Hex(miss.Count == 0 ? Good : "#FF8A7A"), TextWrapping = TextWrapping.Wrap });
            }
            var im = people.SelectMany(p => p.Casts.Where(x => x.T >= a - 4 && x.T < b && histNames.ImagineOf.GetValueOrDefault(x.Skill) > 0).Select(x => (p.Uuid, p.Name, I: histNames.ImagineOf[x.Skill]))).Distinct().Where(x => histNames.Imagines.ContainsKey(x.I)).ToList();
            if (im.Count > 0)
            {
                s.Children.Add(Caption(T($"Imagines usados · {im.Count}", $"Imagines used · {im.Count}"), 10)); var iw = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
                foreach (var g in im.GroupBy(x => x.I).OrderByDescending(g => g.Count()).Take(8)) { var q = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 9, 4), ToolTip = histNames.Imagines[g.Key].Name + "\n" + string.Join(", ", g.Select(x => x.Name)) }; q.Children.Add(GameIcon(histNames.Imagines[g.Key].Icon, 24)); if (g.Count() > 1) { var t = Txt("x" + g.Count(), 12, Styles.Soft, true); t.Margin = new Thickness(4, 0, 0, 0); q.Children.Add(t); } iw.Children.Add(q); }
                s.Children.Add(iw);
            }
            cards.Children.Add(new Border { Child = s, Margin = new Thickness(0, 0, 8, 8), Padding = new Thickness(14, 12, 14, 12), CornerRadius = new CornerRadius(10), Background = Hex(Styles.Card), BorderBrush = Tint(WindowTint[k], 0x90), BorderThickness = new Thickness(1) });
        }
        body.Children.Add(cards);
        if (marks.Count == 0) { body.Children.Add(Txt(T("Con \"Debuffs del jefe\" encendido (Medidor, Análisis), las próximas peleas dirán también qué debuffs había en cada momento.", "With \"Boss debuffs\" on (Meter, Analysis), the next fights will also tell which debuffs were on each time."), 11.5, Styles.Soft)); return; }
        if (wins.Count < 2) return;
        body.Children.Add(Caption(T("Los momentos, lado a lado", "The moments, side by side"), 8)); double[] w = new[] { 30.0, 0 }.Concat(wins.Select(_ => 92.0)).ToArray(); var tb = new StackPanel(); var hd = Cols(w); hd.Margin = new Thickness(0, 0, 0, 4);
        for (int k = 0; k < wins.Count; k++) { var q = Number(k); q.HorizontalAlignment = HorizontalAlignment.Right; Grid.SetColumn(q, k + 2); hd.Children.Add(q); } tb.Children.Add(hd);
        void Line(string icon, string name, string[] v, string[] col) { var g = Cols(w); g.Margin = new Thickness(0, 3, 0, 3); if (icon != null) g.Children.Add(GameIcon(icon, 20)); Cells(g, false, new (string, string)[] { (null, null), (name, Styles.Ink) }.Concat(v.Select((x, k) => (x, col[k]))).ToArray()); tb.Children.Add(g); }
        var rates = wins.Select((v, k) => tot[k] / (v.To - v.From)).ToArray(); Line(null, T("DPS del grupo", "Group DPS"), rates.Select(MeterLook.Short).ToArray(), rates.Select(r => r == rates.Max() ? Good : Styles.Ink).ToArray());
        foreach (var d in marks.Take(14)) { var v = wins.Select(x => d.In(x.From, x.To)).ToArray(); Line(d.Icon, d.Name, v.Select(x => $"{x * 100:0}%").ToArray(), v.Select(x => x >= .8 ? Good : x >= .5 ? "#F2C230" : "#FF8A7A").ToArray()); }
        body.Children.Add(Card(tb));
    }

    // ---- who was hit by each mechanic
    /// <summary>How a mechanic is remembered: by the game's name, or by its number when it has none.</summary>
    static string MechanicKey(Meter m, int id, bool buff) { string s = m.SkillName(id, buff); if (!s.StartsWith('#')) return s; HitName(null, 0, true); return mechanicNames.TryGetValue(id, out var n) ? n : "#" + id; }

    void HitsPage(StackPanel body, MeterHistory.Entry e, Meter.Fight f, Action again)
    {
        // Only what monsters hit with, by name; the ones to dodge first, then those that hurt the most.
        var of = f.Foes.Values.Where(k => k.By > 0 || k.Damage > 0).ToDictionary(k => k.Id, k => MechanicKey(histNames, k.Id, k.Buff));
        long Hits(Meter.Fighter p, string key) => p.Wounds.Values.Where(k => of.TryGetValue(k.Id, out var n) && n == key).Sum(k => k.Hits);
        var who = f.People.Values.Where(p => p.Damage[0] > 0 || p.Heal > 0 || p.Taken > 0).ToList();
        var mechs = f.Foes.Values.Where(k => of.ContainsKey(k.Id)).GroupBy(k => of[k.Id]).Select(g => (Key: g.Key, Damage: g.Sum(k => k.Damage), Dodge: BossPrefs.Dodge(e.Boss, g.Key))).Where(m => m.Dodge || who.Any(p => Hits(p, m.Key) > 0)).OrderByDescending(m => m.Dodge).ThenByDescending(m => m.Damage).ToList();
        if (mechs.Count == 0) { body.Children.Add(Empty(T("Nadie recibió golpes en esta pelea.", "Nobody was hit in this fight."))); return; }
        int un = 0; var names = mechs.ToDictionary(m => m.Key, m => { string n = BossPrefs.Named(m.Key); return n.StartsWith('#') ? T($"Sin nombre {++un}", $"Unnamed {++un}") : n; });
        body.Children.Add(Spread(Txt(T("Cuántos golpes recibió cada uno. Haz clic en las mecánicas que hay que esquivar.", "How many hits each one took. Click the mechanics that should be dodged."), 12, Styles.Soft), Labeled(T("Contar a los tanques", "Count the tanks"), Switch(BossPrefs.CountTanks, x => { BossPrefs.CountTanks = x; BossPrefs.Save(); again(); }))));
        body.Children.Add(new Border { Height = 8 }); RenameCard(body, again);
        Border Mark(int i, bool wide)
        {
            var (key, dmg, dodge) = mechs[i];
            var t = new TextBlock { Text = names[key], FontSize = 10.5, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis, TextAlignment = TextAlignment.Center, Foreground = Hex(dodge ? "#FF8A7A" : Styles.Soft), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, MaxHeight = 44 };
            var b = new Border { Child = t, Margin = new Thickness(wide ? 0 : 3, 0, wide ? 5 : 3, wide ? 5 : 0), Padding = new Thickness(wide ? 9 : 3, 4, wide ? 9 : 3, 4), MinHeight = wide ? 0 : 52, CornerRadius = new CornerRadius(6), Cursor = Cursors.Hand, Background = dodge ? Tint("#D9434E", 0x30) : Hex("#1A1B1F"), BorderBrush = Hex(dodge ? "#D9434E" : Styles.Line), BorderThickness = new Thickness(1),
                ToolTip = $"{names[key]}\n{MeterLook.Short(dmg)} {T("de daño en total", "damage in all")}\n{(dodge ? T("Clic: dejar de marcarla", "Click: stop marking it") : T("Clic: hay que esquivarla", "Click: it should be dodged"))}" };
            b.MouseLeftButtonUp += (_, _) => { BossPrefs.SetDodge(e.Boss, key, !dodge); again(); }; CanRename(b, key, again); return b;
        }
        int most = Math.Min(mechs.Count, 7); double[] w = new[] { 26.0, 0 }.Concat(Enumerable.Repeat(88.0, most)).Concat(new[] { 72.0 }).ToArray(); var box = new StackPanel(); var hd = Cols(w); hd.Margin = new Thickness(0, 0, 0, 6); Cells(hd, true, (null, null), (T("JUGADOR", "PLAYER"), null));
        for (int i = 0; i < most; i++) { var b = Mark(i, false); Grid.SetColumn(b, i + 2); hd.Children.Add(b); }
        var er = Txt(T("MARCADAS", "MARKED"), 10.5, Styles.Soft, true, TextAlignment.Right); Grid.SetColumn(er, most + 2); hd.Children.Add(er); box.Children.Add(hd);
        void Mid(Grid g, int col, string s, string color, bool chip) { var t = new TextBlock { Text = s, FontSize = 12.5, FontWeight = chip ? FontWeights.SemiBold : FontWeights.Normal, Foreground = Hex(color), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; UIElement x = chip ? new Border { Child = t, MinWidth = 34, Padding = new Thickness(6, 1, 6, 2), CornerRadius = new CornerRadius(4), Background = Tint("#D9434E", 0x50), HorizontalAlignment = HorizontalAlignment.Center } : t; Grid.SetColumn(x, col); g.Children.Add(x); }
        bool any = mechs.Any(m => m.Dodge); long Total(Meter.Fighter p) => !BossPrefs.Counts(p.Class) ? 0 : mechs.Where(m => m.Dodge).Sum(m => Hits(p, m.Key)); int row = 0;
        foreach (var (p, bad) in who.Select(p => (p, Total(p))).OrderByDescending(x => x.Item2).ThenBy(x => BossPrefs.Counts(x.p.Class) ? 0 : 1).ThenByDescending(x => x.p.Damage[0]))
        {
            bool counts = BossPrefs.Counts(p.Class); var g = Cols(w); g.Children.Add(Emblem(p.Class, new SolidColorBrush(MeterPanel.ColorOf(p.Class)), 16)); Cells(g, false, (null, null), (p.Name == "" ? "?" : p.Name, p.Uuid == -1 ? Styles.Accent : Styles.Ink));
            for (int i = 0; i < most; i++) { long h = Hits(p, mechs[i].Key); bool red = mechs[i].Dodge && h > 0 && counts; Mid(g, i + 2, h == 0 ? "·" : h.ToString(), h == 0 ? "#4A4E56" : red ? "#FFFFFF" : Styles.Soft, red); }
            var t = Txt(!any ? "" : !counts ? T("tanque", "tank") : bad == 0 ? "✓" : bad.ToString(), counts ? 13 : 11, !counts ? Styles.Soft : bad == 0 ? Good : "#FF8A7A", counts, TextAlignment.Right); Grid.SetColumn(t, most + 2); g.Children.Add(t);
            box.Children.Add(new Border { Child = g, MinHeight = 26, Padding = new Thickness(0, 2, 0, 2), Background = row++ % 2 == 0 ? Tint("#FFFFFF", 0x06) : null });
        }
        body.Children.Add(Card(box));
        if (mechs.Count > most) { body.Children.Add(Caption(T("Las demás", "The rest"), 12)); var wrap = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) }; for (int i = most; i < Math.Min(mechs.Count, most + 30); i++) wrap.Children.Add(Mark(i, true)); body.Children.Add(wrap); }
        body.Children.Add(RenameHint());
    }

    // ---- in the meter, during the fight
    readonly List<(int Id, int Stacks, double Left, double Total)> marksNow = new();
    /// <summary>What is on the boss, and how many hits of the marked mechanics each player took.</summary>
    void FillExtras(Meter m, Meter.Fight f, MeterView v)
    {
        if (MeterLook.BossMarks && v.Doing != null)
        {
            world.MarksNow(f, marksNow);
            foreach (var (id, stacks, left, total) in marksNow)
            {
                var (n, icon) = MarkNames.Of(id); if (icon == "" || !BossPrefs.Shown(n, total)) continue;
                int at = v.Marks.FindIndex(x => x.Name == n);
                if (at < 0) v.Marks.Add((n, icon, stacks, left, total)); else if (left > v.Marks[at].Left) v.Marks[at] = (n, icon, Math.Max(stacks, v.Marks[at].Stacks), left, total);
            }
        }
        if (MeterLook.Mechanics && v.Boss != "" && BossPrefs.AnyDodge(v.Boss)) foreach (var k in f.Foes.Values) if (BossPrefs.Dodge(v.Boss, MechanicKey(m, k.Id, k.Buff))) v.Dodge.Add(k.Id);
    }
    static int BadHits(Meter.Fighter p, MeterView v) { if (v.Dodge.Count == 0 || !BossPrefs.Counts(p.Class)) return 0; long n = 0; foreach (int id in v.Dodge) if (p.Wounds.TryGetValue(id, out var k)) n += k.Hits; return (int)Math.Min(n, 999); }
    /// <summary>For the summary of a fight: each marked mechanic with who took it.</summary>
    IEnumerable<string> BadRecap(Meter m, Meter.Fight f, string boss)
    {
        if (!MeterLook.Mechanics || !BossPrefs.AnyDodge(boss)) yield break;
        var by = f.Foes.Values.Select(k => (k.Id, Key: MechanicKey(m, k.Id, k.Buff))).Where(k => BossPrefs.Dodge(boss, k.Key)).GroupBy(k => k.Key)
            .Select(g => (g.Key, Who: f.People.Values.Where(p => BossPrefs.Counts(p.Class)).Select(p => (p.Name, N: g.Sum(k => p.Wounds.TryGetValue(k.Id, out var x) ? x.Hits : 0))).Where(x => x.N > 0).OrderByDescending(x => x.N).ToList())).Where(x => x.Who.Count > 0).OrderByDescending(x => x.Who.Sum(q => q.N)).ToList();
        foreach (var (key, who) in by.Take(2)) { string n = BossPrefs.Named(key); yield return $"⚠ {(n.StartsWith('#') ? T("Mecánica sin nombre", "Unnamed mechanic") : n)}:  " + string.Join(", ", who.Take(3).Select(x => $"{(x.Name == "" ? "?" : x.Name)} {x.N}")) + (who.Count > 3 ? T($" y {who.Count - 3} más", $" and {who.Count - 3} more") : ""); }
    }

    /// <summary>Tests: everything here on (--extras), with some mechanics marked (--dodge "boss|mechanic"), without touching what the user chose.</summary>
    internal static void TestExtras(string[] a)
    {
        if (!a.Contains("--extras")) return;
        BossPrefs.Memory = true; MeterLook.BossMarks = MeterLook.Burst = MeterLook.Mechanics = true;
        for (int i = 0; i + 1 < a.Length; i++) if (a[i] == "--dodge") { var p = a[i + 1].Split('|'); if (p.Length == 2) BossPrefs.SetDodge(p[0], p[1], true); } else if (a[i] == "--look-at-boss") fightWho0 = TheBoss;
    }
    static string fightWho0;

    /// <summary>The page to turn these on.</summary>
    void ExtrasTab(StackPanel box, Func<string, UIElement, string, bool, Grid> line, Action saved)
    {
        UIElement Flag(bool v, Action<bool> set) => Switch(v, x => { set(x); ApplyExtras(); saved(); });
        box.Children.Add(new TextBlock { Text = T("Vienen apagados. Lo que no enciendas no se anota ni ocupa memoria.", "They come off. What you do not turn on is not noted and takes no memory."), FontSize = 11.5, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });
        box.Children.Add(line(T("Debuffs del jefe", "Boss debuffs"), Flag(MeterLook.BossMarks, x => MeterLook.BossMarks = x), T("Los que le pone tu grupo, con cargas y tiempo, bajo su vida. En el historial, pestaña Buffs: cuánto estuvo cada uno y cuándo faltó. Solo en las peleas desde que lo enciendes.", "The ones your group puts on it, with stacks and time, under its life. In the history, Buffs tab: how long each was on and when it was missing. Only for fights since you turn it on."), false));
        box.Children.Add(line(T("Momentos de más daño (Burst)", "Moments of most damage (Burst)"), Flag(MeterLook.Burst, x => MeterLook.Burst = x), T("Una pestaña más en cada pelea del historial: quién pegó en cada momento, qué debuffs había y cuál faltó.", "One more tab in each fight of the history: who hit in each moment, which debuffs were on and which was missing."), false));
        box.Children.Add(line(T("Quién se comió cada mecánica", "Who took each mechanic"), Flag(MeterLook.Mechanics, x => MeterLook.Mechanics = x), T("Otra pestaña en el historial, donde marcas las que hay que esquivar. En la pelea, el medidor avisa junto al nombre de quien recibe una, y al terminar las resume.", "Another tab in the history, where you mark the ones to dodge. In the fight, the meter warns next to the name of who takes one, and sums them up at the end."), false));
    }
}
