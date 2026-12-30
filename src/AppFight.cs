using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>
/// One saved fight, looked at from every side: damage, healing, damage taken, buffs, casts, deaths (each with what happened before it),
/// a timeline with the boss, and side by side with another pull. It can be copied as a picture.
/// </summary>
public partial class App
{
    internal static int fightTab; // kept from fight to fight, so pulls can be flipped through on the same tab
    string fightWho; bool chartAverage, buffsAlways; int fallOpen; MeterHistory.Entry fightVs;
    static Dictionary<int, string> buffIcons; // only while the history is open

    static readonly string Heal_ = "#5BE08A", Hurt = "#FF7A6B";

    /// <summary>An icon that appears when the store has loaded it (icons load in the background).</summary>
    static FrameworkElement GameIcon(string icon, double size)
    {
        var img = new Image { Stretch = Stretch.UniformToFill };
        var b = new Border { Width = size, Height = size, CornerRadius = new CornerRadius(4), Background = Hex("#2A2C31"), Child = img, ClipToBounds = true, VerticalAlignment = VerticalAlignment.Center };
        if (string.IsNullOrEmpty(icon)) { b.Background = null; return b; }
        img.Source = IconStore.Get(icon);
        if (img.Source == null)
        {
            int tries = 0; var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            t.Tick += (_, _) => { img.Source = IconStore.Get(icon); if (img.Source != null || ++tries > 20) t.Stop(); };
            t.Start();
        }
        return b;
    }
    static string BuffIcon(int id) { buffIcons ??= Catalog.Read().BuffIcons; return buffIcons.GetValueOrDefault(id, ""); }
    static string SkillPic(Meter m, int id, bool buff) { string s = m.Imagines.TryGetValue(id, out var im) ? im.Icon : m.SkillIcon(id); return s != "" ? s : BuffIcon(id); }

    static Grid Cols(params double[] widths)
    {
        var g = new Grid(); foreach (var w in widths) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(w) });
        return g;
    }
    static void Cells(Grid g, bool header, params (string Text, string Color)[] cells)
    {
        for (int i = 0; i < cells.Length; i++)
        {
            if (cells[i].Text == null) continue;
            var t = Txt(cells[i].Text, header ? 10.5 : 12.5, header ? Styles.Soft : cells[i].Color, header || cells[i].Color == null, i <= 1 ? TextAlignment.Left : TextAlignment.Right);
            Grid.SetColumn(t, i); g.Children.Add(t);
        }
    }

    const int LogTab = 10;
    void HistFight(StackPanel page, List<MeterHistory.Entry> all, List<HistRun> runs, Action again)
    {
        var e = histFight;
        var run = runs.FirstOrDefault(r => r.Fights.Contains(e));
        var pulls = run == null || e.Boss == "" ? new List<MeterHistory.Entry>() : run.Fights.Where(x => x.Boss == e.Boss).ToList();
        int pull = pulls.IndexOf(e) + 1;
        var f = MeterHistory.Load(e);
        if (f == null) { page.Children.Add(Back(T("Historial", "History"), () => { histFight = null; histRun = null; again(); })); page.Children.Add(Empty(T("No se pudo leer este combate.", "This fight could not be read."))); return; }
        string where = Day(e.When) + ", " + e.When.ToString("HH:mm") + (run != null ? "  ·  " + run.Place + (run.Difficulty != "" ? " " + run.Difficulty : "") : "");
        var people = f.People.Values.Where(p => p.Damage[0] > 0 || p.Heal > 0).OrderByDescending(p => p.Damage[0]).ToList();
        Button Copy(string text, string tip, Action act)
        {
            var b = MakeButton(text, (_, _) => { }); b.ToolTip = tip; b.Margin = new Thickness(8, 0, 0, 0);
            b.Click += (_, _) =>
            {
                try { act(); b.Content = T("Copiado", "Copied"); } catch { b.Content = T("No se pudo copiar", "Could not copy"); } // another program may hold the clipboard
                var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(2) }; t.Tick += (_, _) => { t.Stop(); b.Content = text; }; t.Start();
            };
            return b;
        }
        var share = new StackPanel { Orientation = Orientation.Horizontal };
        share.Children.Add(Copy(T("Copiar para el chat", "Copy for the chat"), T("El resumen en texto, para pegarlo en el chat", "The summary as text, to paste it in the chat"), () => Clipboard.SetText(ShareText(e, people))));
        share.Children.Add(Copy(T("Copiar imagen", "Copy picture"), T("Para pegarla en Discord", "To paste it in Discord"), () => Clipboard.SetImage(SharePicture(e, f, people, where, pull))));
        bool record = e.Killed == 1 && e.MyDamage > 0 && all.Where(x => x.Boss == e.Boss && x.MyDamage > 0).Max(MyDps) <= MyDps(e); Border star = record ? Star(T("Tu mejor DPS", "Your best DPS")) : null; if (star != null) star.Margin = new Thickness(8, 0, 0, 0);
        RunTop(page, run, e, runs, again, share, star);
        string trouble = Trouble.Load(e.When); if (Trouble.IsOdd(trouble)) { page.Children.Add(TroubleLine(trouble)); page.Children.Add(new Border { Height = 10 }); } else if (f.Incomplete) { page.Children.Add(MissingLine(f, e.Boss)); page.Children.Add(new Border { Height = 10 }); }
        double secs = Math.Max(1, e.Seconds); long heal = people.Sum(p => p.Heal), taken = f.People.Values.Sum(p => p.Taken), deaths = f.People.Values.Sum(p => p.Deaths);

        string[] tabs = { T("Daño", "Damage"), T("Curación", "Healing"), T("Daño recibido", "Damage taken"), "Buffs", "Casts", T("Muertes", "Deaths"), T("Cronología", "Timeline"), T("Otros intentos", "Other pulls"), "Burst", T("Mecánicas", "Mechanics"), T("Mis golpes", "My hits"), T("Comida y serums", "Food and serums") };
        // The four figures open the main ones; the rest are under them, and the deeper ones only when they are turned on.
        var order = new List<int> { 3, FoodFightTab, 4, 6, 7 }; if (MeterLook.Mechanics) order.Insert(3, HitsTab); if (MeterLook.Burst) order.Insert(3, BurstTab);
        var mine = f.People.Values.FirstOrDefault(p => p.Log.Count > 0 && (p.Own || p.Uuid == -1)); if (mine != null) order.Insert(0, LogTab);
        if (!order.Contains(fightTab) && fightTab is not (0 or 1 or 2 or 5)) fightTab = 0;
        void See(int k) { fightTab = k; renaming = null; histOpen.Clear(); again(); }
        page.Children.Add(Buttons((T("Duración", "Duration"), MeterLook.Clock(e.Seconds), null, false, null), (T("DPS del grupo", "Group DPS"), MeterLook.Short(e.Total / secs), null, fightTab == 0, () => See(0)), (T("Curación/s", "Healing/s"), MeterLook.Short(heal / secs), null, fightTab == 1, () => See(1)),
            (T("Recibido/s", "Taken/s"), MeterLook.Short(taken / secs), null, fightTab == 2, () => See(2)), (T("Muertes", "Deaths"), deaths.ToString(), deaths > 0 ? SoftBad : null, fightTab == 5, () => See(5))));
        var tools = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; void Tool(string text, Action go) { var b = MakeButton(text, (_, _) => go()); b.Margin = new Thickness(8, 0, 0, 0); tools.Children.Add(b); }
        if (people.Count(p => p.Damage[0] > 0) > 1) Tool(T("Comparar jugadores", "Compare players"), () => CompareFight(f, people.Any(p => p.Uuid == -1 && p.Damage[0] > 0) ? -1 : people[0].Uuid, e.Boss));
        if (trouble != null && !Trouble.IsOdd(trouble)) Tool(T("Informe", "Report"), () => ShowTrouble(trouble));
        if (MeterLook.On) Tool(T("Abrir en el medidor", "Open in the meter"), () => { opened = MeterHistory.Load(e); detailOf = 0; ShowDetail(); MakeMeterWindows(); DrawMeter(true); meterWin.Show(); });
        bool whole = run == null || run.Fights.Count == 1; Tool(whole ? T("Borrar partida", "Delete run") : T("Borrar pelea", "Delete fight"), () => Discard(whole && run != null ? RunName(run) : T("la pelea de ", "the fight of ") + BossName(FightName(e)) + ", " + e.When.ToString("HH:mm"), new[] { e }, again));
        int place = people.FindIndex(p => p.Uuid == -1); UIElement did = new Border(); if (place >= 0 && people[place].Damage[0] > 0) { var s = YouDid(place + 1, people.Count(p => p.Damage[0] > 0), people[place].Damage[0] / secs, people[place].Deaths); s.Margin = new Thickness(2, 0, 0, 0); s.VerticalAlignment = VerticalAlignment.Center; did = s; }
        page.Children.Add(Spread(did, tools));
        var row = new WrapPanel { Margin = new Thickness(0, 11, 0, 8) };
        foreach (int i in order)
        {
            int k = i; bool on = i == fightTab;
            var t = new Border { Padding = new Thickness(12, 5, 12, 6), Margin = new Thickness(0, 0, 6, 4), CornerRadius = new CornerRadius(8), BorderBrush = Hex(on ? Styles.Accent : Styles.Line), BorderThickness = new Thickness(1), Cursor = Cursors.Hand, Background = Hex(on ? Styles.AccentDark : Panel_), Child = Txt(tabs[i], 12.5, on ? Styles.Ink : "#C3C8D1", on) };
            t.MouseEnter += (_, _) => t.BorderBrush = Hex(Styles.Accent); t.MouseLeave += (_, _) => t.BorderBrush = Hex(on ? Styles.Accent : Styles.Line); t.MouseLeftButtonUp += (_, _) => See(on ? 0 : k);
            row.Children.Add(t);
        }
        page.Children.Add(row);
        var body = new StackPanel(); page.Children.Add(body);
        bool old = f.People.Values.All(p => p.TakenPer.Count == 0 && p.HealPer.Count == 0 && p.Buffs.Count == 0 && p.Casts.Count == 0);
        if (old && fightTab is not (0 or 7)) body.Children.Add(Empty(T("Esta pelea se guardó con una versión anterior, que solo anotaba el daño. Las nuevas tienen todo.", "This fight was saved by an earlier version, which only noted the damage. New ones have everything.")));
        else switch (fightTab)
        {
            case 0: DamageTab(body, f, people, secs, 0, again); break;
            case 1: DamageTab(body, f, f.People.Values.Where(p => p.Heal > 0).OrderByDescending(p => p.Heal).ToList(), secs, 1, again); break;
            case 2: DamageTab(body, f, f.People.Values.Where(p => p.Taken > 0).OrderByDescending(p => p.Taken).ToList(), secs, 2, again); break;
            case BurstTab: BurstPage(body, f, people, secs); break;
            case HitsTab: HitsPage(body, e, f, again); break;
            case LogTab: { var log = new HitLog(); log.Show(mine.Log.ToArray(), histNames); body.Children.Add(Card(log)); break; }
            case FoodFightTab: body.Children.Add(Card(FoodOfFight(people))); break;
            case 3: BuffsTab(body, f, people, e.Boss, secs, again); break;
            case 4: CastsTab(body, f, people, secs, again); break;
            case 5: FallsTab(body, f, again); break;
            case 6: TimelineTab(body, f, secs); break;
            default: CompareTab(body, e, f, pulls, all, again); break;
        }
    }

    /// <summary>Damage (0), healing (1) or damage taken (2): the chart of everybody and the table under it, each player with their skills when opened.</summary>
    void DamageTab(StackPanel body, Meter.Fight f, List<Meter.Fighter> people, double secs, int what, Action again)
    {
        var foe = what == 0 ? PickFoe(body, f, people, secs, again) : null; if (foe != null) { people = foe.People; secs = foe.Seconds; }
        long Of(Meter.Fighter p) => what == 0 ? p.Damage[0] : what == 1 ? p.Heal : p.Taken;
        List<long> Series(Meter.Fighter p) => what == 0 ? p.PerSecond : what == 1 ? p.HealPer : p.TakenPer;
        if (people.Count == 0) { body.Children.Add(Empty(what == 1 ? T("Nadie curó en esta pelea.", "Nobody healed in this fight.") : T("Nada que mostrar.", "Nothing to show."))); return; }
        if (people.Any(p => Series(p).Count > 1)) body.Children.Add(ChartCard(f, people.Where(p => Of(p) > 0).Select(p => (p.Name == "" ? "?" : p.Name, MeterPanel.ColorOf(p.Class), p.Uuid == -1, Series(p), false)).ToList(), again));
        long total = Math.Max(1, people.Sum(Of)), top = Math.Max(1, Of(people[0]));
        double[] widths = what == 2 ? new double[] { 30, 0, 82, 74, 62, 80, 74, 74, 66, 0.1, 74 } : what == 1 ? new double[] { 30, 0, 82, 82, 62, 58, 0.1, 76, 66, 0.1, 74 } : new double[] { 30, 0, 76, 76, 56, 52, 58, 72, 58, 78, 74 };
        var lost = what == 0 && foe == null ? LostIn(f, people) : null;
        var head = Cols(widths); head.Margin = new Thickness(12, 10, 12, 4);
        Cells(head, true, what switch
        {
            0 => new (string, string)[] { (null, null), (T("JUGADOR", "PLAYER"), null), ("DPS", null), (T("DAÑO", "DAMAGE"), null), ("%", null), (T("CRÍT.", "CRIT"), null), (T("SUERTE", "LUCKY"), null), (T("MÁXIMO", "MAX HIT"), null), (T("ACTIVO", "ACTIVE"), null), (foe != null ? null : T("PERDIDO /S", "LOST /S"), null) },
            1 => new (string, string)[] { (null, null), (T("JUGADOR", "PLAYER"), null), ("HPS", null), (T("CURACIÓN", "HEALING"), null), ("%", null), (T("CRÍT.", "CRIT"), null), (null, null), (T("RECIBIDA", "RECEIVED"), null), (T("MUERTES", "DEATHS"), null) },
            _ => new (string, string)[] { (null, null), (T("JUGADOR", "PLAYER"), null), (T("RECIBIDO", "TAKEN"), null), (T("POR SEG.", "PER SEC."), null), (T("GOLPES", "HITS"), null), (T("EN ESCUDO", "SHIELDED"), null), (T("BLOQUEOS", "BLOCKS"), null), (T("MÁXIMO", "MAX HIT"), null), (T("MUERTES", "DEATHS"), null) },
        });
        body.Children.Add(head);
        foreach (var p in people)
        {
            var g = Cols(widths); bool me = p.Uuid == -1; string key = p.Uuid + p.Name; var color = MeterPanel.ColorOf(p.Class);
            g.Children.Add(Emblem(p.Class, new SolidColorBrush(color), 18));
            string name = (p.Name == "" ? "?" : p.Name) + (me ? T("  (tú)", "  (you)") : "") + (f.Raid && p.Group > 0 ? $"   G{p.Group}" : "");
            string S = "#C3C8D1", dead = p.Deaths > 0 ? SoftBad : S, deaths = p.Deaths > 0 ? p.Deaths.ToString() : "–";
            Cells(g, false, what switch
            {
                0 => new[] { (null, null), (name, me ? "#FFFFFF" : Styles.Ink), (MeterLook.Short(p.Damage[0] / secs), null), (MeterLook.Short(p.Damage[0]), S), ($"{100.0 * p.Damage[0] / total:0.0}%", S), (p.Hits > 0 ? $"{100.0 * p.Crits / p.Hits:0}%" : "–", S), (p.Hits > 0 ? $"{100.0 * p.Lucky / p.Hits:0}%" : "–", S), (p.Max > 0 ? MeterLook.Short(p.Max) : "–", S), (p.Active > 0 || p.Hits > 0 ? $"{100 * Math.Clamp(p.Active / secs, 0, 1):0}%" : "–", S), lost == null ? (null, null) : lost.TryGetValue(p.Uuid, out long gone) ? gone > 0 ? ("−" + MeterLook.Short(gone / secs), Hurt) : ("0", Heal_) : ("–", S) },
                1 => new[] { (null, null), (name, me ? "#FFFFFF" : Styles.Ink), (MeterLook.Short(p.Heal / secs), null), (MeterLook.Short(p.Heal), Heal_), ($"{100.0 * p.Heal / total:0.0}%", S), (HealCrit(p), S), (null, null), (p.Healed > 0 ? MeterLook.Short(p.Healed) : "–", S), (deaths, dead) },
                _ => new (string, string)[] { (null, null), (name, me ? "#FFFFFF" : Styles.Ink), (MeterLook.Short(p.Taken), Hurt), (MeterLook.Short(p.Taken / secs), null), (p.TakenHits > 0 ? p.TakenHits.ToString() : "–", S), (p.Shield > 0 && p.Taken > 0 ? $"{100.0 * p.Shield / p.Taken:0}%" : "–", S), (p.Blocks > 0 ? p.Blocks.ToString() : "–", S), (p.TakenMax > 0 ? MeterLook.Short(p.TakenMax) : "–", S), (deaths, dead) },
            });
            var see = SeeButton(f, p, foe); Grid.SetColumn(see, 10); g.Children.Add(see);
            var outer = new StackPanel(); var pad = new Thickness(12, 9, 12, 9); outer.Children.Add(Behind(g, color, (double)Of(p) / top, 900, pad));
            if (histOpen.Contains(key)) outer.Children.Add(what == 0 ? SkillTable(p, secs) : SmallTable(what == 1 ? p.Skills.Values.Where(k => k.Heal > 0).Select(k => (k, k.Heal)) : p.Wounds.Values.Select(k => (k, k.Taken)), Of(p), secs, what == 2));
            var press = Clickable(outer, () => { if (!histOpen.Remove(key)) histOpen.Add(key); again(); }, what == 2 ? T("Ver qué le pegó", "See what hit them") : T("Ver sus habilidades", "View their skills")); if (me) { press.BorderBrush = Hex(Styles.Accent); press.BorderThickness = new Thickness(1); press.Padding = new Thickness(11, 8, 11, 8); } body.Children.Add(press);
        }
        if (foe != null) { var n = Txt(foe.Note, 11, Styles.Soft); n.Margin = new Thickness(12, 4, 12, 0); n.TextWrapping = TextWrapping.Wrap; body.Children.Add(n); }
        if (lost != null) { var note = Txt(T("Perdido /s: DPS de los golpes que tenían que salir y no salieron. «–»: de esa clase o esa pelea todavía no se puede saber.", "Lost /s: DPS of the hits that should have come out and did not. “–”: not known yet for that class or that fight."), 11, Styles.Soft); note.Margin = new Thickness(12, 4, 12, 0); note.TextWrapping = TextWrapping.Wrap; body.Children.Add(note); }
    }
    /// <summary>The damage each one lost with hits that did not come, for those whose class it is known of.</summary>
    Dictionary<long, long> LostIn(Meter.Fight f, List<Meter.Fighter> people)
    {
        if (lostFight == histFight && lostFound != null) return lostFound;
        lostFight = histFight; return lostFound = FromMeter(m =>
        {
            var all = new Dictionary<long, long>();
            foreach (var p in people)
            {
                if (p.Damage[0] <= 0 || Details(m, p.Uuid, f, which: Meter.All) is not { } d) continue;
                if (MeterDetail.LossOf(d) is { } l) all[p.Uuid] = l.Total + (l.Only ? MeterDetail.CycleLoss(d) ?? 0 : 0); else if (MeterDetail.CycleLoss(d) is { } c) all[p.Uuid] = c;
            }
            return all;
        }) ?? new();
    }
    MeterHistory.Entry lostFight; Dictionary<long, long> lostFound;
    /// <summary>Opens everything about one player of the fight, in its own window.</summary>
    Border SeeButton(Meter.Fight f, Meter.Fighter p, FoeView foe) { var e = histFight; return SeeButton(() => SeePlayer(e, f, p, foe)); }
    void SeePlayer(MeterHistory.Entry e, Meter.Fight f, Meter.Fighter p, FoeView foe)
    {
        var key = (e, p.Uuid, foe?.Name); string boss = e?.Boss ?? "";
        if (foe != null) OpenExtra(m => OnFoe(m, f, p.Uuid, foe), null, key, d => CompareOn(f, d.Uuid, boss, foe)); else OpenExtra(m => Details(m, p.Uuid, f, which: Meter.All), null, key, d => CompareFight(f, d.Uuid, boss));
    }
    static Border SeeButton(Action go)
    {
        var b = new Border { Child = Txt(T("Detalle", "Detail"), 11.5, Styles.Ink, align: TextAlignment.Center), Tag = "see", Margin = new Thickness(10, -2, 0, -2), Padding = new Thickness(0, 2, 0, 3), CornerRadius = new CornerRadius(5), BorderThickness = new Thickness(1), BorderBrush = Hex(Styles.Accent), Background = Hex(Styles.AccentDark), Cursor = Cursors.Hand, ToolTip = T("Todo sobre esta persona: golpes, daño perdido, rotación, buffs. Se pueden abrir varias a la vez", "Everything about this player: hits, damage lost, rotation, buffs. Several can be open at once") };
        b.MouseEnter += (_, _) => b.Background = Hex(Styles.Accent); b.MouseLeave += (_, _) => b.Background = Hex(Styles.AccentDark);
        b.MouseLeftButtonUp += (_, x) => { x.Handled = true; go(); };
        return b;
    }
    static string HealCrit(Meter.Fighter p) { long h = 0, c = 0; foreach (var k in p.Skills.Values) if (k.Heal > 0 && k.Damage[0] == 0) { h += k.Hits; c += k.Crits; } return h > 0 ? $"{100.0 * c / h:0}%" : "–"; }

    UIElement SmallTable(IEnumerable<(Meter.Skill Skill, long Amount)> rows, long total, double secs, bool hurt)
    {
        var box = new StackPanel { Margin = new Thickness(34, 10, 0, 2) }; double[] w = { 26, 0, 90, 80, 60, 70, 80 };
        var head = Cols(w); Cells(head, true, (null, null), (T("HABILIDAD", "SKILL"), null), (T("CANTIDAD", "AMOUNT"), null), (T("POR SEG.", "PER SEC."), null), ("%", null), (T("GOLPES", "HITS"), null), (T("MÁXIMO", "MAX"), null)); box.Children.Add(head);
        foreach (var (k, v) in rows.OrderByDescending(x => x.Amount).Take(25))
        {
            var g = Cols(w); g.Margin = new Thickness(0, 2, 0, 2); g.Children.Add(GameIcon(SkillPic(histNames, k.Id, k.Buff), 18));
            Cells(g, false, (null, null), (HitName(histNames, k.Id, k.Buff), Styles.Ink), (MeterLook.Short(v), hurt ? Hurt : Heal_), (MeterLook.Short(v / secs), Styles.Soft), ($"{100.0 * v / Math.Max(1, total):0.0}%", Styles.Soft), (k.Hits > 0 ? k.Hits.ToString() : "–", Styles.Soft), (k.Max > 0 ? MeterLook.Short(k.Max) : "–", Styles.Soft));
            box.Children.Add(g);
        }
        return box;
    }

    /// <summary>Who to look at: a button per player, you first.</summary>
    Meter.Fighter PickPlayer(StackPanel body, List<Meter.Fighter> people, Action again, string boss = null)
    {
        var order = people.OrderByDescending(p => p.Uuid == -1).ThenByDescending(p => p.Damage[0]).ToList(); if (order.Count == 0) return null;
        var now = order.FirstOrDefault(p => p.Name == fightWho) ?? order[0];
        var wrap = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
        bool onBoss = boss != null && fightWho == TheBoss;
        if (boss != null)
        {
            var b = new Border { Child = Txt(boss + T(" (jefe)", " (boss)"), 12, onBoss ? Styles.Ink : Styles.Soft, onBoss), Padding = new Thickness(10, 4, 11, 5), Margin = new Thickness(0, 0, 5, 5), CornerRadius = new CornerRadius(6), Cursor = Cursors.Hand, Background = onBoss ? Tint("#D9434E", 0x40) : Hex("#1A1B1F"), BorderBrush = Tint("#D9434E", onBoss ? (byte)0xFF : (byte)0x80), BorderThickness = new Thickness(1) };
            b.MouseLeftButtonUp += (_, _) => { fightWho = TheBoss; again(); }; wrap.Children.Add(b);
        }
        foreach (var p in order)
        {
            bool on = p == now && !onBoss; var s = new StackPanel { Orientation = Orientation.Horizontal };
            var em = Emblem(p.Class, new SolidColorBrush(MeterPanel.ColorOf(p.Class)), 14); em.Margin = new Thickness(0, 0, 6, 0); s.Children.Add(em); s.Children.Add(Txt(p.Name == "" ? "?" : p.Name, 12, on ? Styles.Ink : Styles.Soft, on));
            var b = new Border { Child = s, Padding = new Thickness(8, 4, 10, 5), Margin = new Thickness(0, 0, 5, 5), CornerRadius = new CornerRadius(6), Cursor = Cursors.Hand, Background = Hex(on ? Styles.AccentDark : "#1A1B1F"), BorderBrush = Hex(on ? Styles.Accent : Styles.Line), BorderThickness = new Thickness(1) };
            b.MouseLeftButtonUp += (_, _) => { fightWho = p.Name; again(); }; wrap.Children.Add(b);
        }
        body.Children.Add(wrap); return now;
    }

    /// <summary>The buffs worth showing: with a name and a picture; the ones on all the time (food, seals, passives) apart.</summary>
    internal static List<(int Id, string Name, string Icon, double Share, Meter.BuffTime Time, bool Always)> BuffRows(Meter.Fighter p)
    {
        var rows = new List<(int, string, string, double, Meter.BuffTime, bool)>(); if (p.Watched <= 0) return rows;
        HitName(null, 0, true); // makes sure the names are there
        foreach (var (id, b) in p.Buffs)
        {
            string icon = BuffIcon(id); if (icon == "" || !mechanicNames.TryGetValue(id, out var n) || n == "Empty buff") continue;
            double share = Math.Clamp(b.Seconds / p.Watched, 0, 1);
            rows.Add((id, n, icon, share, b, share > .97 && b.Times <= 2));
        }
        // Several ids of the same buff (levels of it): the one that was on the longest.
        return rows.GroupBy(r => (r.Item2, r.Item3)).Select(g => g.MaxBy(r => r.Item4)).OrderByDescending(r => r.Item4).ToList();
    }
    internal static UIElement BuffTable(Meter.Fighter p, bool always, double barWidth, bool narrow = false)
    {
        var box = new StackPanel(); double[] w = narrow ? new double[] { 28, 0, barWidth + 6, 50, 46, 1 } : new double[] { 30, 0, barWidth + 10, 56, 60, 76 };
        var rows = BuffRows(p).Where(r => always || !r.Always).ToList();
        if (rows.Count == 0) { box.Children.Add(Txt(T("Sin buffs que mostrar.", "No buffs to show."), 12, Styles.Soft)); return box; }
        var head = Cols(w); head.Margin = new Thickness(0, 0, 0, 4); Cells(head, true, (null, null), ("BUFF", null), (null, null), (T("ACTIVO", "UPTIME"), null), (T("VECES", "TIMES"), null), (narrow ? null : T("CARGAS", "STACKS"), null)); box.Children.Add(head);
        foreach (var r in rows.Take(60))
        {
            var g = Cols(w); g.Margin = new Thickness(0, 3, 0, 3); g.Children.Add(GameIcon(r.Icon, 22));
            var track = new Grid { Width = barWidth, Height = 8, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
            track.Children.Add(new Border { Background = Hex("#2A2C31"), CornerRadius = new CornerRadius(4) }); track.Children.Add(new Border { Background = Hex(Styles.Accent), CornerRadius = new CornerRadius(4), Width = Math.Max(3, barWidth * r.Share), HorizontalAlignment = HorizontalAlignment.Left });
            Grid.SetColumn(track, 2); g.Children.Add(track);
            double avg = r.Time.Seconds > 0 ? r.Time.Stacks / r.Time.Seconds : 1;
            Cells(g, false, (null, null), (r.Name + (narrow && r.Time.Most > 1 ? $"  x{avg:0.0}" : ""), Styles.Ink), (null, null), ($"{r.Share * 100:0}%", null), (r.Time.Times.ToString(), Styles.Soft), (narrow ? null : r.Time.Most > 1 ? $"{avg:0.0} / {r.Time.Most}" : "–", Styles.Soft));
            box.Children.Add(g);
        }
        return box;
    }
    void BuffsTab(StackPanel body, Meter.Fight f, List<Meter.Fighter> people, string boss, double secs, Action again)
    {
        fightWho ??= fightWho0; bool marks = f.Marks.Count > 0; var p = PickPlayer(body, people, again, marks ? boss : null); if (marks && fightWho == TheBoss) { MarksOfBoss(body, f, secs, again); return; }
        if (p == null) return;
        var toggle = Switch(buffsAlways, x => { buffsAlways = x; again(); });
        body.Children.Add(Spread(Txt(T("Cuánto tiempo tuvo cada buff mientras estaba en pie. En cargas: promedio / máximo.", "How long each buff was on while standing. Stacks: average / most."), 12, Styles.Soft), new StackPanel { Orientation = Orientation.Horizontal, Children = { new TextBlock { Text = T("Mostrar los permanentes", "Show permanent ones"), FontSize = 12, Foreground = Hex(Styles.Soft), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) }, toggle } }));
        body.Children.Add(new Border { Height = 8 });
        body.Children.Add(Card(BuffTable(p, buffsAlways, 280)));
    }

    /// <summary>A strip of marks over the time of the fight.</summary>
    static FrameworkElement Marks(IEnumerable<double> times, double secs, double width, Color color, double height = 14)
    {
        var geo = new StreamGeometry(); double last = -9;
        using (var g = geo.Open()) foreach (double t in times.OrderBy(x => x)) { double x = Math.Clamp(t / secs, 0, 1) * (width - 2); if (x - last < 1.2) continue; last = x; g.BeginFigure(new Point(x + 1, 0), false, false); g.LineTo(new Point(x + 1, height), true, false); }
        geo.Freeze();
        return new Grid { Width = width, Height = height, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Children = { new Border { Background = Hex("#22242A"), Height = 1, VerticalAlignment = VerticalAlignment.Center }, new System.Windows.Shapes.Path { Data = geo, Stroke = new SolidColorBrush(color), StrokeThickness = 2, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top } } };
    }
    static FrameworkElement TimeAxis(double secs, double width)
    {
        var c = new Canvas { Width = width, Height = 14, HorizontalAlignment = HorizontalAlignment.Left }; double every = secs > 600 ? new double[] { 120, 300, 600, 1200, 1800 }.FirstOrDefault(e => secs / e * 44 < width, 3600) : secs > 240 ? 60 : secs > 90 ? 30 : 10;
        for (double s = 0; s < secs - every * .3; s += every) { var t = Txt(MeterLook.Clock(s), 10, Styles.Soft); Canvas.SetLeft(t, width * s / secs); c.Children.Add(t); }
        return c;
    }

    void CastsTab(StackPanel body, Meter.Fight f, List<Meter.Fighter> people, double secs, Action again)
    {
        var p = PickPlayer(body, people, again); if (p == null) return;
        double span = Math.Max(secs, f.Last - f.Start); const double W = 430; double[] w = { 30, 0, W + 14, 60, 64 }; var color = MeterPanel.ColorOf(p.Class);
        var box = new StackPanel(); var head = Cols(w); head.Margin = new Thickness(0, 0, 0, 4);
        Cells(head, true, (null, null), (T("HABILIDAD", "SKILL"), null), (null, null), (T("VECES", "TIMES"), null), (T("POR MIN.", "PER MIN."), null)); var axis = TimeAxis(span, W); Grid.SetColumn(axis, 2); head.Children.Add(axis); box.Children.Add(head);
        // The hits of one skill come with several ids of the same name: they are one row.
        foreach (var g0 in p.Casts.GroupBy(c => HitName(histNames, c.Skill, false)).Where(g => !g.Key.StartsWith(T("Ataque", "Attack"))).OrderByDescending(g => g.Count()).Take(40))
        {
            var times = new List<double>(); foreach (var c in g0.OrderBy(c => c.T)) if (times.Count == 0 || c.T - times[^1] > .8) times.Add(c.T);
            var g = Cols(w); g.Margin = new Thickness(0, 3, 0, 3); g.Children.Add(GameIcon(SkillPic(histNames, g0.First().Skill, false), 22));
            var marks = Marks(times, span, W, color); Grid.SetColumn(marks, 2); g.Children.Add(marks);
            Cells(g, false, (null, null), (g0.Key, Styles.Ink), (null, null), (times.Count.ToString(), null), ($"{times.Count * 60 / secs:0.0}", Styles.Soft));
            box.Children.Add(g);
        }
        if (box.Children.Count == 1) box.Children.Add(Txt(T("Sin usos anotados.", "No uses noted."), 12, Styles.Soft));
        body.Children.Add(Card(box));
        body.Children.Add(new TextBlock { Text = T("Un uso se cuenta por su primer golpe, así que también salen los efectos que pegan solos.", "A use is counted by its first hit, so effects that hit on their own show too."), FontSize = 11, Foreground = Hex(Styles.Soft), Margin = new Thickness(2, 6, 0, 0) });
    }

    /// <summary>What happened to a player before falling: each hit and heal, with the seconds left and the life before it.</summary>
    internal static UIElement FallTable(Meter m, Meter.Fall x, bool narrow = false)
    {
        var box = new StackPanel(); double[] w = narrow ? new double[] { 24, 0, 1, 62, 84 } : new double[] { 26, 0, 190, 90, 110 }; double B = narrow ? 36 : 60;
        var head = Cols(w); head.Margin = new Thickness(0, 0, 0, 3); Cells(head, true, (null, null), (T("HABILIDAD", "SKILL"), null), (narrow ? null : T("DE QUIÉN", "FROM"), null), (T("CANTIDAD", "AMOUNT"), null), (narrow ? T("VIDA", "LIFE") : T("VIDA ANTES", "LIFE BEFORE"), null)); box.Children.Add(head);
        void Row(double at, UIElement icon, string what, string from, string amount, string color, double life, string tip = null, bool soft = false)
        {
            var g = Cols(w); g.Margin = new Thickness(0, 2, 0, 2); g.ToolTip = tip; g.Background = Brushes.Transparent; if (icon != null) g.Children.Add(icon);
            Cells(g, false, (null, null), ($"{(x.At - at < .05 ? "0.0" : $"-{x.At - at:0.0}")}s   {what}", soft ? Styles.Soft : Styles.Ink), (narrow ? null : from, Styles.Soft), (amount, color), (life < 0 ? "–" : $"{life * 100:0}%", Styles.Soft));
            if (life >= 0) { var bar = new Border { Width = B, Height = 5, CornerRadius = new CornerRadius(2.5), Background = Hex("#2A2C31"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(14, 0, 0, 0), Child = new Border { Width = Math.Max(1, B * life), CornerRadius = new CornerRadius(2.5), HorizontalAlignment = HorizontalAlignment.Left, Background = Hex(life > .5 ? Good : life > .25 ? "#F2C230" : Bad) } }; Grid.SetColumn(bar, 4); g.Children.Add(bar); }
            box.Children.Add(g);
        }
        var l = x.Blows; string lost = T("Perdió vida y no quedó anotado por qué", "Lost life, and why was not saved");
        for (int i = 0; i < l.Length;)
        {
            var b = l[i]; int j = i + 1; if (b.Heal) while (j < l.Length && l[j].Heal && !(l[j].Life >= 0 && l[j].Life < l[j - 1].Life - .03)) j++; // heals one after the other, while the life does not go down, are one line
            if (b.Heal && j - i > 1) Row(l[j - 1].At, null, T($"Curaciones ({j - i})", $"Heals ({j - i})"), "", "+" + MeterLook.Short(l[i..j].Sum(k => k.Amount)), Heal_, b.Life, string.Join("\n", l[i..j].GroupBy(k => HitName(m, k.Skill, k.Buff)).Select(k => $"{k.Key}  +{MeterLook.Short(k.Sum(q => q.Amount))}")), true);
            else Row(b.At, GameIcon(SkillPic(m, b.Skill, b.Buff), 18), HitName(m, b.Skill, b.Buff, b.By), b.By > 0 ? m.MonsterName(b.By) : b.By == Meter.Self ? T("él mismo", "themselves") : "", (b.Heal ? "+" : "-") + MeterLook.Short(b.Amount), b.Heal ? Heal_ : Hurt, b.Life, null, b.Heal);
            if (b.Heal && j < l.Length && l[j].Life >= 0 && l[j - 1].Life - l[j].Life is > .03 and var gone) Row(l[j].At, null, lost, "", $"-{gone * 100:0}%", Hurt, l[j - 1].Life);
            i = j;
        }
        if (Meter.AtOnce(x)) Row(x.At, null, T("Una mecánica lo mató de una vez: ese golpe no alcanzaba", "A mechanic killed them at once: that hit was not enough"), "", "", Hurt, -1);
        if (x.Unseen) Row(x.At, null, T("Perdió el resto de la vida y no quedó anotado por qué", "Lost the rest of the life, and why was not saved"), "", $"-{l[^1].Life * 100:0}%", Hurt, l[^1].Life);
        if (x.Blows.Length == 0) box.Children.Add(Txt(T("Sin golpes antes de caer: lo mató una mecánica.", "No hits before falling: a mechanic did it."), 12, Styles.Soft));
        return box;
    }
    void FallsTab(StackPanel body, Meter.Fight f, Action again)
    {
        var falls = f.People.Values.SelectMany(p => p.Falls.Select(x => (P: p, X: x))).OrderBy(x => x.X.At).ToList();
        if (falls.Count == 0) { body.Children.Add(Empty(T("Nadie murió en esta pelea.", "Nobody died in this fight."))); return; }
        WhatKilled(body, falls); for (int i = 0; i < falls.Count; i++) body.Children.Add(FallRow(falls[i].P, falls[i].X, i, again));
    }
    /// <summary>What killed the most, first of all.</summary>
    void WhatKilled(StackPanel body, List<(Meter.Fighter P, Meter.Fall X)> falls)
    {
        var worst = falls.Where(x => !x.X.Unseen && !Meter.AtOnce(x.X)).Select(x => x.X.Blows.LastOrDefault(b => !b.Heal)).Where(b => b.Skill != 0).GroupBy(b => HitName(histNames, b.Skill, b.Buff, b.By)).OrderByDescending(g => g.Count()).Take(4).ToList();
        if (worst.Count > 0) { var chips = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) }; chips.Children.Add(new TextBlock { Text = T("Lo que más mató:", "What killed the most:"), FontSize = 12, Foreground = Hex(Styles.Soft), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) }); foreach (var g in worst) chips.Children.Add(Chip($"{g.Key} · {g.Count()}", Bad)); body.Children.Add(chips); }
    }
    /// <summary>A death: when, who and what killed them; open, every blow and heal before it.</summary>
    UIElement FallRow(Meter.Fighter p, Meter.Fall x, int k, Action again)
    {
            bool open = fallOpen == k; var color = MeterPanel.ColorOf(p.Class);
            var g = Cols(24, 46, 24, 150, 0, 130, 130);
            g.Children.Add(new TextBlock { Text = open ? "\uE70D" : "\uE76C", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 10, Foreground = Hex(Styles.Soft), VerticalAlignment = VerticalAlignment.Center });
            void At(UIElement el, int col) { Grid.SetColumn(el, col); g.Children.Add(el); }
            At(Txt(MeterLook.Clock(x.At), 12.5, Styles.Soft), 1); At(Emblem(p.Class, new SolidColorBrush(color), 17), 2);
            var n = Txt(p.Name == "" ? "?" : p.Name, 13, p.Uuid == -1 ? Styles.Accent : null, true); n.Margin = new Thickness(6, 0, 0, 0); At(n, 3); At(Txt("☠  " + Killer(histNames, x), 12.5, Styles.Ink), 4);
            At(Txt("-" + MeterLook.Short(x.Blows.Where(b => !b.Heal).Sum(b => b.Amount)) + T(" recibido", " taken"), 12, Hurt, align: TextAlignment.Right), 5); At(Txt("+" + MeterLook.Short(x.Blows.Where(b => b.Heal).Sum(b => b.Amount)) + T(" curado", " healed"), 12, Heal_, align: TextAlignment.Right), 6);
            var outer = new StackPanel(); outer.Children.Add(g); if (open) outer.Children.Add(new Border { Child = FallTable(histNames, x), Margin = new Thickness(24, 10, 0, 2) });
            var cell = Clickable(outer, () => { fallOpen = open ? -1 : k; again(); }); if (open) { cell.BorderBrush = Hex(Styles.Accent); cell.BorderThickness = new Thickness(1); }
            return cell;
    }

    void TimelineTab(StackPanel body, Meter.Fight f, double secs)
    {
        List<long> Sum(Func<Meter.Fighter, List<long>> of) { var s = new List<long>(); foreach (var p in f.People.Values) { var v = of(p); while (s.Count < v.Count) s.Add(0); for (int i = 0; i < v.Count; i++) s[i] += v[i]; } return s; }
        body.Children.Add(ChartCard(f, new() { (T("DPS del grupo", "Group DPS"), Colors.White, true, Sum(p => p.PerSecond), false), (T("Daño recibido", "Damage taken"), Styles.Parse("#9A9EA6"), false, Sum(p => p.TakenPer), true) }, null, true));
        double span = Math.Max(secs, f.Last - f.Start); int steps = Math.Max(1, f.Step); double shown = Math.Max(2, Math.Min(f.People.Values.Select(p => Math.Max(p.PerSecond.Count, p.TakenPer.Count)).DefaultIfEmpty(0).Max(), (int)Math.Ceiling((f.Last - f.Start) / steps) + 1)) * steps;
        BossLanes(body, f, shown); const double W = 470; double[] w = { 30, 0, W + 14, 60, 60 };
        var foes = f.Foes.Values.Where(k => k.Times.Count > 0).OrderByDescending(k => k.Damage).ToList();
        if (foes.Count > 0)
        {
            body.Children.Add(Caption(T("Con qué pegaron el jefe y sus adds", "What the boss and its adds hit with"), 14));
            var box = new StackPanel(); var head = Cols(w); head.Margin = new Thickness(0, 0, 0, 4); Cells(head, true, (null, null), (T("HABILIDAD", "SKILL"), null), (null, null), (T("VECES", "TIMES"), null), (T("PRIMERA", "FIRST"), null)); var axis = TimeAxis(span, W); Grid.SetColumn(axis, 2); head.Children.Add(axis); box.Children.Add(head);
            foreach (var g0 in foes.GroupBy(k => HitName(histNames, k.Id, k.Buff, k.By)).OrderBy(g => g.Min(k => k.Times[0])).Take(40))
            {
                var g = Cols(w); g.Margin = new Thickness(0, 3, 0, 3); var one = g0.MaxBy(k => k.Damage); g.Children.Add(GameIcon(SkillPic(histNames, one.Id, one.Buff), 22));
                var times = g0.SelectMany(k => k.Times).Select(t => (double)t).OrderBy(t => t).ToList(); var marks = Marks(times, span, W, Styles.Parse("#F2A030")); Grid.SetColumn(marks, 2); g.Children.Add(marks);
                Cells(g, false, (null, null), (g0.Key, Styles.Ink), (null, null), (times.Count.ToString(), null), (MeterLook.Clock(times[0]), Styles.Soft));
                g.ToolTip = $"{g0.Key} · {MeterLook.Short(g0.Sum(k => k.Damage))} {T("de daño", "damage")} · {g0.Sum(k => k.Hits)} {T("golpes", "hits")}" + (one.By > 0 ? " · " + histNames.MonsterName(one.By) : "");
                box.Children.Add(g);
            }
            body.Children.Add(Card(box));
        }
        BossCastTable(body, f, span);
    }

    /// <summary>Lines over the fight, with the boss's life, the deaths (red) and the revives (green); the mouse shows the numbers of that moment.</summary>
    UIElement ChartCard(Meter.Fight f, List<(string Name, Color Color, bool Main, List<long> Values, bool Dashed)> lines, Action again, bool revives = false)
    {
        var outer = new StackPanel();
        if (again != null) { var seg = Segmented(new[] { T("Suavizado", "Smooth"), T("Media", "Average") }, chartAverage ? 1 : 0, i => { chartAverage = i == 1; again(); }); if (seg is FrameworkElement fe) fe.HorizontalAlignment = HorizontalAlignment.Right; outer.Children.Add(seg); }
        const double W = 868, H = 210, L = 52, R = 40; int step = Math.Max(1, f.Step), n = Math.Max(2, Math.Min(lines.Max(l => l.Values.Count), (int)Math.Ceiling((f.Last - f.Start) / step) + 1)); double secs = n * step;
        var data = lines.Select(l =>
        {
            var v = new double[n]; double sum = 0; int half = Math.Max(1, 4 / step);
            for (int i = 0; i < n; i++)
            {
                if (chartAverage && again != null) { sum += i < l.Values.Count ? l.Values[i] : 0; v[i] = sum / ((i + 1) * step); continue; }
                double s = 0, ws = 0; for (int j = i - half; j <= i + half; j++) { if (j < 0 || j >= n) continue; double q = half + 1 - Math.Abs(j - i); s += q * (j < l.Values.Count ? l.Values[j] : 0); ws += q * step; } v[i] = s / ws;
            }
            return v;
        }).ToList();
        double top = Math.Max(1, data.Max(v => v.Skip(chartAverage ? Math.Min(n - 1, 10 / step) : 0).Max())) * 1.08;
        double X(double t) => L + (W - L - R) * Math.Clamp(t / secs, 0, 1); double Y(double v) => 12 + (H - 12) * (1 - Math.Min(1, v / top));
        var c = new Canvas { Width = W, Height = H + 20, Background = Brushes.Transparent, Margin = new Thickness(0, 6, 0, 0) };
        for (int i = 0; i <= 4; i++)
        {
            double y = 12 + (H - 12) * (1 - i / 4.0); c.Children.Add(new Line { X1 = L, X2 = W - R, Y1 = y, Y2 = y, Stroke = Hex("#26282D"), StrokeThickness = 1 });
            var t = new TextBlock { Text = MeterLook.Short(top * i / 4), FontSize = 10, Foreground = Hex(Styles.Soft), Width = L - 8, TextAlignment = TextAlignment.Right }; Canvas.SetTop(t, y - 7); c.Children.Add(t);
            if (f.BossCurve.Count > 1) { var b = new TextBlock { Text = $"{i * 25}%", FontSize = 10, Foreground = Hex("#A85A5A") }; Canvas.SetLeft(b, W - R + 6); Canvas.SetTop(b, y - 7); c.Children.Add(b); }
        }
        var axis = TimeAxis(secs, W - L - R); Canvas.SetLeft(axis, L); Canvas.SetTop(axis, H + 4); c.Children.Add(axis);
        // Marks of who fell and who got up.
        void Mark(double at, string color, string who)
        {
            double x = X(at); c.Children.Add(new Line { X1 = x, X2 = x, Y1 = 14, Y2 = H, Stroke = Hex(color), StrokeThickness = 1, Opacity = .55, IsHitTestVisible = false });
            var t = new TextBlock { Text = color == Bad ? "☠" : "♥", FontSize = 12, Foreground = Hex(color), FontFamily = new FontFamily("Segoe UI Symbol"), ToolTip = who }; Canvas.SetLeft(t, x - 6); Canvas.SetTop(t, -4); c.Children.Add(t);
        }
        foreach (var p in f.People.Values) { foreach (var x in p.Falls) Mark(x.At, Bad, $"{MeterLook.Clock(x.At)} · {p.Name} · {Killer(histNames, x)}"); if (revives) foreach (var t in p.Revived) Mark(t, Good, $"{MeterLook.Clock(t)} · {p.Name} " + T("revivió", "got up")); }
        Polyline Curve(IEnumerable<Point> pts, Brush b, double thick, bool dashed) => new() { Points = new PointCollection(pts), Stroke = b, StrokeThickness = thick, StrokeLineJoin = PenLineJoin.Round, StrokeDashArray = dashed ? new DoubleCollection { 3, 3 } : null, IsHitTestVisible = false };
        for (int k = lines.Count - 1; k >= 0; k--) { int q = k; var l = Curve(Enumerable.Range(0, n).Select(i => new Point(X((i + .5) * step), Y(data[q][i]))), new SolidColorBrush(lines[k].Color), lines[k].Main ? 2.4 : 1.4, lines[k].Dashed); l.Opacity = lines[k].Main ? 1 : lines.Count > 8 ? .6 : .85; c.Children.Add(l); }
        if (f.BossCurve.Count > 1)
        {
            // The life stays between looks at it; where the boss was away the line holds the last value.
            var pts = new List<Point>(); double was = 1; for (int i = 0; i < Math.Min(n + 1, f.BossCurve.Count); i++) { if (f.BossCurve[i] >= 0) was = f.BossCurve[i]; pts.Add(new(X(i * step), 12 + (H - 12) * (1 - was))); }
            c.Children.Add(new Polyline { Points = new PointCollection(pts), Stroke = Hex("#E05555"), StrokeThickness = 1.6, StrokeDashArray = new DoubleCollection { 1, 1.6 }, IsHitTestVisible = false });
        }
        // The numbers under the mouse.
        var hair = new Line { Y1 = 12, Y2 = H, Stroke = Hex("#6E737C"), StrokeThickness = 1, Visibility = Visibility.Collapsed, IsHitTestVisible = false }; c.Children.Add(hair);
        var tip = new Border { Background = Hex("#101114"), BorderBrush = Hex(Styles.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(9, 6, 9, 7), Visibility = Visibility.Collapsed, IsHitTestVisible = false, MinWidth = 150 }; Panel.SetZIndex(tip, 5); Panel.SetZIndex(c, 1); /* over the names under the chart, that come after it */ c.Children.Add(tip);
        c.MouseMove += (_, e) =>
        {
            double x = e.GetPosition(c).X; if (x < L || x > W - R) { hair.Visibility = tip.Visibility = Visibility.Collapsed; return; }
            int i = Math.Clamp((int)((x - L) / (W - L - R) * n), 0, n - 1); hair.X1 = hair.X2 = x; hair.Visibility = tip.Visibility = Visibility.Visible;
            var s = new StackPanel(); s.Children.Add(Txt(MeterLook.Clock(i * step), 12, bold: true));
            if (i < f.BossCurve.Count && f.BossCurve[i] >= 0) s.Children.Add(Txt(T("Vida del jefe ", "Boss life ") + $"{f.BossCurve[i] * 100:0.0}%", 12, "#E05555"));
            foreach (var (l, v) in lines.Zip(data, (l, v) => (l, v[i])).OrderByDescending(z => z.Item2).Take(12)) { var g = Cols(14, 0, 60); g.Children.Add(new Border { Width = 9, Height = 3, Background = new SolidColorBrush(l.Color), HorizontalAlignment = HorizontalAlignment.Left }); Cells(g, false, (null, null), (l.Name, l.Main ? Styles.Ink : Styles.Soft), (MeterLook.Short(v), Styles.Ink)); s.Children.Add(g); }
            tip.Child = s; tip.Measure(new Size(400, 600)); Canvas.SetLeft(tip, x + 14 + tip.DesiredSize.Width > W ? x - 14 - tip.DesiredSize.Width : x + 14); Canvas.SetTop(tip, 8);
        };
        c.MouseLeave += (_, _) => hair.Visibility = tip.Visibility = Visibility.Collapsed;
        outer.Children.Add(c);
        var legend = new WrapPanel { Margin = new Thickness(L, 4, 0, 0) };
        void Key(string name, Brush b, bool main) { var s = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 14, 2) }; s.Children.Add(new Border { Width = 10, Height = 3, CornerRadius = new CornerRadius(1.5), Background = b, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 5, 0) }); s.Children.Add(new TextBlock { Text = name, FontSize = 11, Foreground = Hex(main ? Styles.Ink : Styles.Soft) }); legend.Children.Add(s); }
        foreach (var l in lines) Key(l.Name, new SolidColorBrush(l.Color), l.Main); if (f.BossCurve.Count > 1) Key(T("Vida del jefe", "Boss life"), Hex("#E05555"), false);
        outer.Children.Add(legend);
        return Card(outer, new Thickness(12, 10, 12, 10));
    }

    void CompareTab(StackPanel body, MeterHistory.Entry e, Meter.Fight f, List<MeterHistory.Entry> pulls, List<MeterHistory.Entry> all, Action again)
    {
        if (e.Boss == "") { body.Children.Add(Empty(T("Solo se comparan peleas contra el mismo jefe.", "Only fights against the same boss can be compared."))); return; }
        // Against what: the other pulls of this run, and your best one ever.
        var others = pulls.Where(p => p != e).ToList(); var best = all.Where(x => x.Boss == e.Boss && x != e && x.MyDamage > 0 && x.Scene == e.Scene).OrderByDescending(MyDps).FirstOrDefault();
        if (best != null && !others.Contains(best)) others.Insert(0, best);
        foreach (var x in all.Where(x => x.Boss == e.Boss && x.Scene == e.Scene && x != e).OrderByDescending(x => x.When)) { if (others.Count >= 14) break; if (!others.Contains(x)) others.Add(x); }
        if (others.Count == 0) { body.Children.Add(Empty(T("Es tu única pelea guardada contra este jefe.", "It is your only saved fight against this boss."))); return; }
        int at = pulls.IndexOf(e); var vs = fightVs != null && others.Contains(fightVs) ? fightVs : at > 0 ? pulls[at - 1] : others[0];
        var wrap = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) }; wrap.Children.Add(new TextBlock { Text = T("Comparar con", "Compare with"), FontSize = 12, Foreground = Hex(Styles.Soft), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 5) });
        string Name(MeterHistory.Entry x) => pulls.IndexOf(x) is >= 0 and var i ? $"Pull {i + 1}" : x.When.ToString("dd/MM HH:mm");
        foreach (var x in others) { bool on = x == vs; var b = new Border { Child = Txt((x == best ? "★ " : "") + Name(x), 12, on ? Styles.Ink : Styles.Soft, on), Padding = new Thickness(9, 4, 9, 5), Margin = new Thickness(0, 0, 5, 5), CornerRadius = new CornerRadius(6), Cursor = Cursors.Hand, Background = Hex(on ? Styles.AccentDark : "#1A1B1F"), BorderBrush = Hex(on ? Styles.Accent : Styles.Line), BorderThickness = new Thickness(1), ToolTip = (x == best ? T("Tu mejor DPS contra este jefe · ", "Your best DPS on this boss · ") : "") + $"{MeterLook.Clock(x.Seconds)} · {Outcome(x).Text}" }; b.MouseLeftButtonUp += (_, _) => { fightVs = x; again(); }; wrap.Children.Add(b); }
        body.Children.Add(wrap);
        var g = MeterHistory.Load(vs); if (g == null) return;
        string A = Name(vs), B = Name(e); double sa = Math.Max(1, vs.Seconds), sb = Math.Max(1, e.Seconds);
        static string Change(double a, double b) => a == 0 ? "" : $"{((b - a) / a >= 0 ? "+" : "")}{(b - a) / a * 100:0.0}%";
        var tiles = new UniformGrid { Columns = 6, Margin = new Thickness(0, 0, 0, 10) };
        void Tile(string n, double a, double b, Func<double, string> show, int better)
        {
            var s = new StackPanel(); s.Children.Add(Txt(n, 10.5, Styles.Soft, true)); s.Children.Add(Txt(show(b), 17, null, true)); bool same = Math.Abs(b - a) < 1e-6 * Math.Max(1, Math.Abs(a));
            s.Children.Add(Txt(show(a) + (Change(a, b) is var ch && ch != "" ? "  ·  " + ch : ""), 11, same || better == 0 ? Styles.Soft : b > a == better > 0 ? Good : Bad)); tiles.Children.Add(new Border { Child = s, Padding = new Thickness(12, 8, 12, 9), Margin = new Thickness(0, 0, 6, 0), CornerRadius = new CornerRadius(8), Background = Hex("#1C1D21") });
        }
        Tile(T("TU DPS", "YOUR DPS"), MyDps(vs), MyDps(e), v => MeterLook.Short(v), 1); Tile(T("DPS DEL GRUPO", "GROUP DPS"), vs.Total / sa, e.Total / sb, v => MeterLook.Short(v), 1); Tile(T("DURACIÓN", "DURATION"), sa, sb, v => MeterLook.Clock(v), 0);
        if (vs.Life >= 0 && e.Life >= 0) Tile(T("VIDA DEL JEFE", "BOSS LIFE"), vs.Life, e.Life, v => $"{v * 100:0.#}%", -1); Tile(T("MUERTES", "DEATHS"), vs.Deaths, e.Deaths, v => $"{v:0}", -1);
        Tile(T("CURACIÓN /S", "HEALING /S"), g.People.Values.Sum(p => p.Heal) / sa, f.People.Values.Sum(p => p.Heal) / sb, v => MeterLook.Short(v), 0); body.Children.Add(tiles);
        double[] w = { 26, 0, 100, 100, 80, 80 };
        StackPanel Table(string first, IEnumerable<(FrameworkElement Icon, string Name, bool Me, double A, double B, string X)> rows, string last)
        {
            var box = new StackPanel(); var head = Cols(w); head.Margin = new Thickness(0, 0, 0, 4); Cells(head, true, (null, null), (first, null), (A.ToUpperInvariant(), null), (B.ToUpperInvariant(), null), (T("CAMBIO", "CHANGE"), null), (last, null)); box.Children.Add(head);
            foreach (var r in rows) { var l = Cols(w); l.Margin = new Thickness(0, 3, 0, 3); l.Children.Add(r.Icon); double ch = r.A == 0 ? double.NaN : (r.B - r.A) / r.A * 100; Cells(l, false, (null, null), (r.Name, r.Me ? Styles.Accent : Styles.Ink), (r.A > 0 ? MeterLook.Short(r.A) : "–", Styles.Soft), (r.B > 0 ? MeterLook.Short(r.B) : "–", null), (double.IsNaN(ch) ? T("nuevo", "new") : r.B == 0 ? "–" : $"{(ch >= 0 ? "+" : "")}{ch:0}%", double.IsNaN(ch) || r.B == 0 || Math.Abs(ch) < .5 ? Styles.Soft : ch > 0 ? Good : Bad), (r.X, Styles.Soft)); box.Children.Add(l); }
            return box;
        }
        body.Children.Add(Caption(T("DPS de cada jugador", "DPS of each player"), 4));
        var was = g.People.Values.GroupBy(p => p.Uuid == -1 ? "\u0001" : p.Name).ToDictionary(x => x.Key, x => x.First()); var now = f.People.Values.GroupBy(p => p.Uuid == -1 ? "\u0001" : p.Name).ToDictionary(x => x.Key, x => x.First());
        body.Children.Add(Card(Table(T("JUGADOR", "PLAYER"), now.Keys.Union(was.Keys).Select(k => (a: was.GetValueOrDefault(k), b: now.GetValueOrDefault(k))).Where(x => (x.a?.Damage[0] ?? 0) + (x.b?.Damage[0] ?? 0) > 0).OrderByDescending(x => x.b?.Damage[0] ?? 0).Take(24)
            .Select(x => { var p = x.b ?? x.a; return ((FrameworkElement)Emblem(p.Class, new SolidColorBrush(MeterPanel.ColorOf(p.Class)), 16), p.Name + (p.Uuid == -1 ? T("  (tú)", "  (you)") : ""), p.Uuid == -1, (x.a?.Damage[0] ?? 0) / sa, (x.b?.Damage[0] ?? 0) / sb, $"{x.a?.Deaths.ToString() ?? "–"} → {x.b?.Deaths.ToString() ?? "–"}"); }), T("MUERTES", "DEATHS"))));
        if (was.TryGetValue("\u0001", out var ma) && now.TryGetValue("\u0001", out var mb))
        {
            body.Children.Add(Caption(T("DPS de tus habilidades", "DPS of your skills"), 14));
            body.Children.Add(Card(Table(T("HABILIDAD", "SKILL"), ma.Skills.Keys.Union(mb.Skills.Keys).Select(k => (k, a: ma.Skills.GetValueOrDefault(k), b: mb.Skills.GetValueOrDefault(k))).Where(x => (x.a?.Damage[0] ?? 0) + (x.b?.Damage[0] ?? 0) > 0).OrderByDescending(x => Math.Max(x.a?.Damage[0] ?? 0, x.b?.Damage[0] ?? 0)).Take(20)
                .Select(x => (GameIcon(SkillPic(histNames, x.k, false), 18), histNames.SkillName(x.k, (x.b ?? x.a).Buff), false, (x.a?.Damage[0] ?? 0) / sa, (x.b?.Damage[0] ?? 0) / sb, $"{x.a?.Hits ?? 0} → {x.b?.Hits ?? 0}")), T("GOLPES", "HITS"))));
        }
    }

    static string ShareText(MeterHistory.Entry e, List<Meter.Fighter> people)
    {
        double secs = Math.Max(1, e.Seconds); long total = Math.Max(1, people.Sum(p => p.Damage[0]));
        return $"{(e.Boss == "" ? T("Combate", "Fight") : e.Boss)} · {MeterLook.Clock(e.Seconds)} · {MeterLook.Short(e.Total / secs)} DPS" + (Outcome(e).Text is var o && o is not ("" or "?") ? " · " + o : "") + (e.Missing > 0 ? T($" · faltan datos: {Percent(e.Missing)}", $" · data missing: {Percent(e.Missing)}") : "") + "\n" +
            string.Join("\n", people.Where(p => p.Damage[0] > 0).Take(20).Select((p, i) => $"{i + 1}. {p.Name} {MeterLook.Short(p.Damage[0] / secs)} ({100.0 * p.Damage[0] / total:0.0}%)"));
    }

    /// <summary>The fight as a picture to share: the title, how it went and every player, in the look of the meter.</summary>
    internal static BitmapSource SharePicture(MeterHistory.Entry e, Meter.Fight f, List<Meter.Fighter> people, string where, int pull)
    {
        double secs = Math.Max(1, e.Seconds); long total = Math.Max(1, people.Sum(p => p.Damage[0])), top = Math.Max(1, people.Count > 0 ? people.Max(p => p.Damage[0]) : 1);
        var s = new StackPanel { Width = 720 };
        var title = new StackPanel { Orientation = Orientation.Horizontal }; title.Children.Add(Txt((e.Boss == "" ? T("Combate", "Fight") : e.Boss) + (pull > 0 ? $"  ·  pull {pull}" : ""), 22, bold: true));
        var (o, oc) = Outcome(e); if (o is not ("" or "?")) { var c = Chip(o, oc); c.Margin = new Thickness(10, 4, 0, 0); title.Children.Add(c); }
        if (e.Missing > 0) { var c = Chip(T($"Faltan datos: {Percent(e.Missing)}", $"Data missing: {Percent(e.Missing)}"), MissingColor); c.Margin = new Thickness(6, 4, 0, 0); title.Children.Add(c); }
        s.Children.Add(Spread(title, Txt("Lala Overlay", 12.5, Styles.Accent, true))); s.Children.Add(Txt(where, 12, Styles.Soft));
        var nums = new UniformGrid { Columns = 4, Margin = new Thickness(0, 12, 0, 12) };
        foreach (var (n, v) in new[] { (T("DURACIÓN", "DURATION"), MeterLook.Clock(e.Seconds)), (T("DPS DEL GRUPO", "GROUP DPS"), MeterLook.Short(e.Total / secs)), (T("DAÑO TOTAL", "TOTAL DAMAGE"), MeterLook.Short(e.Total)), (T("MUERTES", "DEATHS"), f.People.Values.Sum(p => p.Deaths).ToString()) }) { var q = new StackPanel(); q.Children.Add(Txt(n, 10, Styles.Soft, true)); q.Children.Add(Txt(v, 18, null, true)); nums.Children.Add(new Border { Child = q, Background = Hex("#1C1D21"), CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 7, 12, 8), Margin = new Thickness(0, 0, 6, 0) }); }
        s.Children.Add(nums);
        double[] w = { 24, 26, 0, 80, 64, 80, 80, 60 }; var head = Cols(w); head.Margin = new Thickness(8, 0, 10, 3);
        string[] hs = { null, null, T("JUGADOR", "PLAYER"), "DPS", "%", T("DAÑO", "DAMAGE"), "HPS", "☠" }; for (int i = 2; i < hs.Length; i++) { var t = Txt(hs[i], 10, Styles.Soft, true, i == 2 ? TextAlignment.Left : TextAlignment.Right); Grid.SetColumn(t, i); head.Children.Add(t); } s.Children.Add(head);
        int rank = 0;
        foreach (var p in people.Take(24))
        {
            var c = MeterPanel.ColorOf(p.Class); var g = Cols(w); g.Margin = new Thickness(8, 0, 10, 0);
            void At(UIElement el, int col) { Grid.SetColumn(el, col); g.Children.Add(el); }
            At(Txt((++rank).ToString(), 11, Styles.Soft), 0); At(Emblem(p.Class, new SolidColorBrush(c), 17), 1); At(Txt(p.Name == "" ? "?" : p.Name, 13, bold: true), 2); At(Txt(MeterLook.Short(p.Damage[0] / secs), 13, bold: true, align: TextAlignment.Right), 3); At(Txt($"{100.0 * p.Damage[0] / total:0.0}%", 12, "#C4C8CF", align: TextAlignment.Right), 4);
            At(Txt(MeterLook.Short(p.Damage[0]), 12, "#C4C8CF", align: TextAlignment.Right), 5); At(Txt(p.Heal / secs >= 1000 ? MeterLook.Short(p.Heal / secs) : "", 12, Heal_, align: TextAlignment.Right), 6); At(Txt(p.Deaths > 0 ? p.Deaths.ToString() : "", 12, Bad, true, TextAlignment.Right), 7);
            var cell = new Grid { Height = 26, Margin = new Thickness(0, 0, 0, 3) }; cell.Children.Add(new Border { Background = Hex("#1A1B1F"), CornerRadius = new CornerRadius(5) });
            cell.Children.Add(new Border { Width = Math.Max(3, 720.0 * p.Damage[0] / top), HorizontalAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(5), Background = new LinearGradientBrush(Color.FromArgb(120, c.R, c.G, c.B), Color.FromArgb(45, c.R, c.G, c.B), 0), BorderBrush = p.Uuid == -1 ? Hex(Styles.Accent) : null, BorderThickness = new Thickness(p.Uuid == -1 ? 1 : 0) }); cell.Children.Add(g); s.Children.Add(cell);
        }
        var frame = new Border { Child = s, Background = Hex("#111214"), Padding = new Thickness(22, 18, 22, 16) }; System.Windows.Documents.TextElement.SetFontFamily(frame, new FontFamily("Segoe UI"));
        frame.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); frame.Arrange(new Rect(frame.DesiredSize)); frame.UpdateLayout();
        var r = new RenderTargetBitmap((int)Math.Ceiling(frame.ActualWidth * 1.5), (int)Math.Ceiling(frame.ActualHeight * 1.5), 144, 144, PixelFormats.Pbgra32); r.Render(frame); r.Freeze();
        return r;
    }
}
