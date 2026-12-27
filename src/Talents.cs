using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>
/// The talent tree of each spec, as in the game, and which nodes a player has. The game sends your own nodes when you enter,
/// and somebody else's only when they change them (or their class) near you: until then theirs are not known.
/// </summary>
public static class Talents
{
    /// <summary>Type: 1 a small one with a stat, 4 a talent, 5 the first one of the spec. Buff: what the player gets with it (0: the game does not say).</summary>
    public sealed record Node(int Id, double X, double Y, int Type, string Icon, int Buff, string Name, int[] Next);
    public sealed record Spec(int Id, int Class, string Name, List<Node> Nodes);
    /// <summary>The talents a player was seen with, and when.</summary>
    public sealed record Seen(string Name, int Spec, DateTime When, int[] Buffs);

    static List<Spec> specs; static readonly Dictionary<int, string> common = new(), factors = new(), emblems = new();
    public static List<Spec> Specs { get { if (specs == null) lock (common) specs ??= Read(); return specs; } }
    static List<Spec> Read()
    {
        var all = new List<Spec>(); using var s = Pack.Open("Talentos.dat"); if (s == null) return all;
        using var r = new StreamReader(s);
        for (string l; (l = r.ReadLine()) != null;)
        {
            var p = l.Split('\t');
            if (p[0] == "S") all.Add(new(int.Parse(p[1]), int.Parse(p[2]), p[3], new()));
            else if (p[0] == "C") common[int.Parse(p[1])] = p[2];
            else if (p[0] == "E") emblems[int.Parse(p[1])] = p[2];
            else if (p[0] == "F") factors[int.Parse(p[1])] = p[2];
            else if (p[0] == "N") all[^1].Nodes.Add(new(int.Parse(p[1]), double.Parse(p[2], CultureInfo.InvariantCulture), double.Parse(p[3], CultureInfo.InvariantCulture), int.Parse(p[4]), "talent/" + p[5], int.Parse(p[6]), p[7], p[8] == "" ? Array.Empty<int>() : p[8].Split(',').Select(int.Parse).ToArray()));
        }
        return all;
    }
    static Dictionary<int, Spec> roots;
    /// <summary>The spec whose tree starts with a buff, or null.</summary>
    public static Spec ByRoot(int buff) => (roots ??= Specs.ToDictionary(s => s.Nodes.First(n => n.Type == 5).Buff)).GetValueOrDefault(buff);
    /// <summary>A spec as the game calls it.</summary>
    public static string GameName(Spec s) => s.Nodes.First(n => n.Type == 5).Name.Replace(" Expertise", "").Replace(" Slash", "").Replace(" Spec", "");
    public static Spec Of(int spec) => Specs.FirstOrDefault(s => s.Id == spec);
    /// <summary>Talents of the class, outside the tree of the spec.</summary>
    public static string Common(int buff) { _ = Specs; return common.GetValueOrDefault(buff); }

    /// <summary>The emblem factor a buff is of (the game does not say its grade), or null. They come with the talents.</summary>
    public static string Factor(int buff) { if (buff / 10000 != 305) return null; _ = Specs; return factors.GetValueOrDefault(buff); }

    /// <summary>The emblem of the season a buff is of, or null.</summary>
    public static string Emblem(int buff) { if (buff / 10000 != 300) return null; _ = Specs; return emblems.GetValueOrDefault(buff); }

    /// <summary>The buff of a node itself; what a node gives while it works ends in another digit, and those do not say which nodes one has.</summary>
    public static bool Counts(int id) => id % 10 == 0 && (id is >= 2200000 and < 2209000 || Factor(id) != null || Emblems.Has(id));

    /// <summary>
    /// The nodes among what a player has on. A change sends them all again at once: then only those count. Null: too few to be the whole list.
    /// </summary>
    public static Seen From(string name, Dictionary<int, double> nodes, DateTime when)
    {
        if (nodes == null || nodes.Keys.Count(k => k < 3000000) < Fewest) return null;
        double last = nodes.Values.Max(); var burst = nodes.Where(n => last - n.Value <= 3).Select(n => n.Key).ToHashSet();
        var ids = burst.Count(k => k < 3000000) >= Fewest ? burst : nodes.Keys.ToHashSet();
        // The first node of a tree says the spec.
        var spec = Specs.Where(s => s.Nodes.Any(n => n.Type == 5 && ids.Contains(n.Buff))).OrderByDescending(s => s.Nodes.Count(n => n.Buff != 0 && ids.Contains(n.Buff))).FirstOrDefault();
        if (spec == null || spec.Nodes.Count(n => n.Buff != 0 && ids.Contains(n.Buff)) < 5) return null;
        return new(name, spec.Id, when, ids.OrderBy(i => i).ToArray());
    }
    const int Fewest = 12;
    /// <summary>Seen too far from the fight to be sure they are the ones used in it.</summary>
    public static bool Another(Seen s, DateTime fight) => (s.When - fight).Duration() > TimeSpan.FromHours(1);

    public static string Write(Seen s) => $"{s.Spec}|{s.When.ToString("s", CultureInfo.InvariantCulture)}|{string.Join(",", s.Buffs)}";
    public static Seen Parse(string name, string spec, string when, string buffs)
    {
        try { return int.TryParse(spec, out int id) && Of(id) != null && DateTime.TryParse(when, CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? new(name, id, t, buffs.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray()) : null; }
        catch (FormatException) { return null; }
    }

    /// <summary>
    /// The nodes the game says nothing about (the small ones): a node needs one before it, so those without which a talent they have
    /// could not be reached are sure, and those nothing leads to they cannot have. The rest stays unknown.
    /// </summary>
    public static (HashSet<int> Sure, HashSet<int> Unknown) Rest(Spec spec, HashSet<int> has)
    {
        var by = spec.Nodes.ToDictionary(n => n.Id); var on = spec.Nodes.Where(n => n.Buff != 0 && has.Contains(n.Buff)).Select(n => n.Id).ToHashSet();
        var open = spec.Nodes.Where(n => n.Buff == 0).Select(n => n.Id).ToHashSet(); int root = spec.Nodes.First(n => n.Type == 5).Id;
        HashSet<int> Reach(int without)
        {
            var seen = new HashSet<int> { root }; var left = new Stack<int>(seen);
            while (left.Count > 0) foreach (int id in by[left.Pop()].Next) if (id != without && by.ContainsKey(id) && (on.Contains(id) || open.Contains(id)) && seen.Add(id)) left.Push(id);
            return seen;
        }
        var all = Reach(0); if (!on.IsSubsetOf(all)) return (new(), open); // the tree changed in the game: nothing is sure
        var sure = open.Where(id => !on.IsSubsetOf(Reach(id))).ToHashSet();
        return (sure, open.Where(id => all.Contains(id) && !sure.Contains(id)).ToHashSet());
    }

    /// <summary>Tanks blue, healers green, the rest red, like the game.</summary>
    static string Color(int cls) => cls is 9 or 12 ? "#6DD3FF" : cls is 5 or 13 ? "#6DFFCB" : "#FF7C6D";
    static SolidColorBrush Hex(string h, double a = 1) => (SolidColorBrush)MeterDetail.Hex(h, a);

    /// <summary>Says that the game has not sent them.</summary>
    internal static void None(StackPanel p, bool mine)
    {
        var no = new StackPanel(); no.Children.Add(MeterDetail.Txt(T("No disponible", "Not available"), 14, Styles.Ink, FontWeights.SemiBold));
        var why = MeterDetail.Txt(mine ? T("El juego manda tus talentos al entrar a un mapa. Cambia de mapa con la app abierta y saldrán aquí.", "The game sends your talents when you enter a map. Change maps with the app open and they will show here.")
            : T("El juego no manda los talentos de los demás. Solo llegan si esa persona cambia un talento o su clase cerca de ti, con la app abierta.", "The game does not send other players' talents. They only arrive if that person changes a talent or their class near you, with the app open."), 12, Styles.Soft);
        why.TextWrapping = TextWrapping.Wrap; why.Margin = new Thickness(0, 4, 0, 0); no.Children.Add(why); p.Children.Add(MeterDetail.Card(no));
    }

    /// <summary>The tab with the tree: what they have lit and the rest dark; without the list, it says so.</summary>
    public static void Tab(StackPanel p, Seen s, int cls, bool mine, DateTime? fight)
    {
        var spec = s == null ? null : Of(s.Spec);
        if (spec == null || cls > 0 && spec.Class != cls)
        { None(p, mine); return; }
        var has = s.Buffs.ToHashSet(); string color = Color(spec.Class);
        var (sure, unsure) = Rest(spec, has);
        bool On(Node n) => n.Buff != 0 ? has.Contains(n.Buff) : sure.Contains(n.Id);
        var big = spec.Nodes.Where(n => n.Type != 1).ToList(); int lit = big.Count(On);
        var head = new WrapPanel { Margin = new Thickness(0, 2, 0, 2) };
        head.Children.Add(MeterDetail.Txt(spec.Name, 15, color, FontWeights.SemiBold));
        string day = s.When.Date == DateTime.Today ? s.When.ToString("HH:mm") : s.When.ToString("dd/MM HH:mm");
        var about = MeterDetail.Txt(T($"  ·  {lit} de {big.Count} talentos  ·  vistos {(s.When.Date == DateTime.Today ? "hoy " : "el ")}{day}", $"  ·  {lit} of {big.Count} talents  ·  seen {(s.When.Date == DateTime.Today ? "today " : "")}{day}"), 12, Styles.Soft); about.VerticalAlignment = VerticalAlignment.Center;
        head.Children.Add(about); p.Children.Add(head);
        if (fight is { } f && Another(s, f))
        {
            var warn = MeterDetail.Txt(T("Se vieron en otro momento: en esta pelea pudo llevar otros.", "Seen at another time: they may have had others in this fight."), 11.5, "#F2C230"); warn.TextWrapping = TextWrapping.Wrap; p.Children.Add(warn);
        }

        const double K = 1.62; double left = spec.Nodes.Min(n => n.X) - 13, right = spec.Nodes.Max(n => n.X) + 13, up = spec.Nodes.Min(n => n.Y) - 16, down = spec.Nodes.Max(n => n.Y) + 13;
        var tree = new Canvas { Width = (right - left) * K, Height = (down - up) * K };
        Point At(Node n) => new((n.X - left) * K, (n.Y - up) * K);
        var by = spec.Nodes.ToDictionary(n => n.Id);
        // A talent they have with no lit node before it: they got there by one of the unknown ones, so every way it could be is marked.
        var maybe = new HashSet<(int, int)>(); var trace = new Stack<int>(spec.Nodes.Where(n => n.Type != 5 && On(n) && !spec.Nodes.Any(a => On(a) && a.Next.Contains(n.Id))).Select(n => n.Id));
        while (trace.Count > 0) { int to = trace.Pop(); foreach (var a in spec.Nodes) if (a.Next.Contains(to) && (On(a) || unsure.Contains(a.Id)) && maybe.Add((a.Id, to)) && !On(a)) trace.Push(a.Id); }
        var ways = maybe.SelectMany(m => new[] { m.Item1, m.Item2 }).Where(unsure.Contains).ToHashSet();
        foreach (var a in spec.Nodes) foreach (int id in a.Next) if (by.TryGetValue(id, out var b))
        {
            var (from, to) = (At(a), At(b)); bool dashed = maybe.Contains((a.Id, id)); tree.Children.Add(new Line { StrokeDashArray = dashed ? new DoubleCollection { 2.5, 2 } : null, X1 = from.X, Y1 = from.Y, X2 = to.X, Y2 = to.Y, StrokeThickness = 1.6, Stroke = dashed ? Hex("#F2C230", .9) : On(a) && On(b) ? Hex(color) : Hex("#FFFFFF", .2) });
        }
        foreach (var n in spec.Nodes)
        {
            bool small = n.Type == 1, on = On(n), unknown = unsure.Contains(n.Id); double size = (small ? 13 : n.Type == 5 ? 27 : 22) * K;
            var cell = new Grid { Width = size, Height = size, Background = Brushes.Transparent, Opacity = on || ways.Contains(n.Id) ? 1 : unknown ? .7 : .42 };
            cell.Children.Add(new Ellipse { Fill = Hex("#17120F"), Stroke = on ? Hex(color) : ways.Contains(n.Id) ? Hex("#F2C230") : Hex("#FFFFFF", .45), StrokeThickness = on ? 2.4 : ways.Contains(n.Id) ? 1.8 : 1.2 });
            if (IconStore.Get(n.Icon) is { } pic) cell.Children.Add(new Image { Source = pic, Stretch = Stretch.Uniform, Margin = new Thickness(size * .16) });
            else if (!small) { var t = MeterDetail.Txt(MeterDetail.Initials(n.Name), size * .3, "#C9D7FF", FontWeights.Bold, TextAlignment.Center); t.VerticalAlignment = VerticalAlignment.Center; t.HorizontalAlignment = HorizontalAlignment.Center; cell.Children.Add(t); }
            if (unknown) { var q = MeterDetail.Txt("?", size * .5, "#F2C230", FontWeights.Bold); q.VerticalAlignment = VerticalAlignment.Center; q.HorizontalAlignment = HorizontalAlignment.Center; cell.Children.Add(q); }
            cell.ToolTip = (small ? T("Nodo de estadística", "Stat node") : n.Name) + (ways.Contains(n.Id) ? T(" — puede ser el camino que lleva", " — may be the way they took") : unknown ? T(" — no se sabe si lo lleva", " — not known whether they have it") : on ? "" : T(" — no lo lleva", " — not taken"));
            var c = At(n); Canvas.SetLeft(cell, c.X - size / 2); Canvas.SetTop(cell, c.Y - size / 2); tree.Children.Add(cell);
        }

        var row = new WrapPanel();
        row.Children.Add(new Border { Child = tree, Padding = new Thickness(8), Margin = new Thickness(0, 6, 12, 6), CornerRadius = new CornerRadius(8), Background = new LinearGradientBrush(Hex(color, .05).Color, Hex(color, .2).Color, 90), VerticalAlignment = VerticalAlignment.Top });
        var list = new StackPanel { Width = 250, Margin = new Thickness(0, 6, 0, 6) };
        void Title(string t) { var x = MeterDetail.Txt(t, 10.5, Styles.Soft, FontWeights.SemiBold); x.Margin = new Thickness(0, list.Children.Count == 0 ? 0 : 10, 0, 3); list.Children.Add(x); }
        void Line(string t, string icon, bool on)
        {
            var g = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 1, 0, 1), Opacity = on ? 1 : .55 };
            if (icon != null) g.Children.Add(new Border { Width = 18, Height = 18, Margin = new Thickness(0, 0, 6, 0), Child = IconStore.Get(icon) is { } i ? new Image { Source = i, Stretch = Stretch.Uniform } : null });
            var x = MeterDetail.Txt(t, 12, Styles.Ink); x.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(x); list.Children.Add(g);
        }
        Title(T("LLEVA", "TAKEN")); foreach (var n in big.Where(On).OrderBy(n => n.Y).ThenBy(n => n.X)) Line(n.Name, n.Icon, true);
        var off = big.Where(n => !On(n) && !unsure.Contains(n.Id)).OrderBy(n => n.Y).ThenBy(n => n.X).ToList(); if (off.Count > 0) { Title(T("NO LLEVA", "NOT TAKEN")); foreach (var n in off) Line(n.Name, n.Icon, false); }
        var rest = s.Buffs.Where(b => !big.Any(n => n.Buff == b)).Select(Common).Where(n => n != null).Distinct().ToList();
        if (rest.Count > 0) { Title(T("DE LA CLASE", "FROM THE CLASS")); var x = MeterDetail.Txt(string.Join(", ", rest), 12, Styles.Ink); x.TextWrapping = TextWrapping.Wrap; list.Children.Add(x); }
        row.Children.Add(list); p.Children.Add(row);
        if (unsure.Count > 0) { var note = MeterDetail.Txt(T("«?»: el juego no manda los nodos pequeños. Los encendidos son seguros, porque sin ellos no se llega a los talentos que lleva; de los «?» no se sabe." + (maybe.Count > 0 ? " Línea punteada: llegó a ese talento por uno de esos caminos." : ""), "“?”: the game does not send the small nodes. The lit ones are certain, because the talents they have cannot be reached without them; the “?” ones are not known." + (maybe.Count > 0 ? " Dashed line: they reached that talent by one of those ways." : "")), 11, Styles.Soft); note.TextWrapping = TextWrapping.Wrap; p.Children.Add(note); }
    }
}

public partial class World
{
    int mySpec; double mySpecAt = double.MinValue;
    /// <summary>The spec you play (0: not known yet). The game sends it when you enter a map and each time you change it.</summary>
    public int MySpec
    {
        get
        {
            lock (gate)
            {
                int cls = MyClass; double now = Clock();
                if (now - mySpecAt >= 0 && now - mySpecAt < .5) return mySpec;
                mySpecAt = now; mySpec = 0; long newest = -1;
                if (me != 0 && entities.TryGetValue(me, out var p))
                    foreach (var (i, id) in p.Buffs)
                        if (i > newest && id is >= 2200000 and < 2209000 && LalaOverlay.Talents.ByRoot(id) is { } s && s.Class == cls) { newest = i; mySpec = s.Id; }
                if (mySpec == 0 && meter != null && meter.Talents.TryGetValue(me, out var seen) && LalaOverlay.Talents.Of(seen.Spec)?.Class == cls) mySpec = seen.Spec;
                return mySpec;
            }
        }
    }

    readonly HashSet<long> nodesChanged = new();
    /// <summary>A node of a player's talents arrived.</summary>
    void NoteNode(Entity e, int id) { (e.Nodes ??= new())[id] = e.NodesAt = Clock(); nodesChanged.Add(e.Uuid); }
    /// <summary>A node went away, unless the same one was put on again.</summary>
    void DropNode(Entity e, long instance)
    {
        if (e.Nodes == null || !e.Buffs.TryGetValue(instance, out int id) || !Talents.Counts(id)) return;
        foreach (var (k, b) in e.Buffs) if (b == id && k != instance) return;
        if (e.Nodes.Remove(id)) { if (id == Sigils.LongFactor) longUlt[e.Uuid] = false; e.NodesAt = Clock(); nodesChanged.Add(e.Uuid); }
    }
    /// <summary>The list comes in pieces: it is read once it has been quiet for a second.</summary>
    void ReadTalents(bool now = false)
    {
        if (nodesChanged.Count == 0 || meter == null) return;
        foreach (var u in nodesChanged.ToArray())
        {
            if (!entities.TryGetValue(u, out var e)) { nodesChanged.Remove(u); continue; }
            if (!now && Clock() - e.NodesAt < 1) continue;
            nodesChanged.Remove(u);
            if (Talents.From(e.Label != "" ? e.Label : names.GetValueOrDefault(u, ""), e.Nodes, DateTime.Now) is { } s)
            {
                meter.KnowTalents(u, s);
                // Their talents say the class too: transformed, the game does not.
                if (!e.ClassSaid && Talents.Of(s.Spec) is { Class: > 0 } spec && spec.Class != e.ClassId) { e.ClassId = spec.Class; KeepClass(u, e); }
            }
        }
    }
    /// <summary>The talents known, to keep them for the next time the app is opened.</summary>
    public string TalentsSaved
    {
        get { lock (gate) return meter == null ? "" : string.Join("\n", meter.Talents.Select(t => $"{t.Key}|{t.Value.Name.Replace('|', '/')}|{LalaOverlay.Talents.Write(t.Value)}")); }
        set { lock (gate) if (meter != null) foreach (var l in value.Split('\n')) { var x = l.TrimEnd('\r').Split('|'); if (x.Length == 5 && long.TryParse(x[0], out long u) && !meter.Talents.ContainsKey(u) && LalaOverlay.Talents.Parse(x[1], x[2], x[3], x[4]) is { } s) meter.Talents[u] = s; } }
    }
}
