using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>
/// The emblems of the season, drawn with their nodes and factors as in the game. What a player has comes with their talents:
/// the buff of the emblem, one for each node taken and one for each factor. Which factor is in which of two equal slots is not sent.
/// </summary>
public static class Emblems
{
    /// <summary>X and Y: where the game draws it.</summary>
    public sealed record Node(int Buff, string Name, string Icon, double X, double Y, string Text);
    public sealed record Emblem(int Buff, string Name, string Icon, string Text, Point Singular, Point Third, List<Node> Nodes) { public string Refine; }
    /// <summary>Type: 2 stasis of any class, 3 inspiration, 4 stasis of the class, 7 singularity.</summary>
    public sealed record Factor(int Buff, string Name, string Icon, int Type, string Text);

    static (List<Emblem> All, Dictionary<int, Factor> Factors, HashSet<int> Buffs) data; static readonly object gate = new();
    static (List<Emblem> All, Dictionary<int, Factor> Factors, HashSet<int> Buffs) Data { get { lock (gate) { if (data.All == null) data = Read(); return data; } } }
    public static List<Emblem> All => Data.All;
    /// <summary>The buff of an emblem or of one of its nodes.</summary>
    public static bool Has(int buff) => buff / 10000 == 300 && Data.Buffs.Contains(buff);
    static (List<Emblem>, Dictionary<int, Factor>, HashSet<int>) Read()
    {
        var all = new List<Emblem>(); var factors = new Dictionary<int, Factor>(); using var s = typeof(Emblems).Assembly.GetManifestResourceStream("Emblemas.dat"); if (s == null) return (all, factors, new());
        using var r = new StreamReader(s); double D(string x) => double.Parse(x, CultureInfo.InvariantCulture);
        for (string l; (l = r.ReadLine()) != null;)
        {
            var p = l.Split('\t');
            if (p[0] == "E") all.Add(new(int.Parse(p[1]), p[2], "emblem/" + p[3], p[4], new(D(p[5]), D(p[6])), new(D(p[7]), D(p[8])), new()));
            else if (p[0] == "R") all[^1].Refine = p[1];
            else if (p[0] == "N") all[^1].Nodes.Add(new(int.Parse(p[1]), p[2], "emblem/" + p[3], D(p[4]), D(p[5]), p[6]));
            else if (p[0] == "F") factors[int.Parse(p[1])] = new(int.Parse(p[1]), p[2], "emblem/" + p[3], int.Parse(p[4]), p[5]);
        }
        return (all, factors, all.SelectMany(e => e.Nodes.Select(n => n.Buff).Append(e.Buff)).ToHashSet());
    }

    /// <summary>The emblem in a list, its nodes and its factors. Before 1.4.3 the nodes were not kept: then none of them is there.</summary>
    public static (Emblem Emblem, HashSet<int> Taken, List<Factor> Factors) Of(int[] buffs)
    {
        var has = buffs.ToHashSet(); var e = All.Where(x => has.Contains(x.Buff)).OrderByDescending(x => x.Nodes.Count(n => has.Contains(n.Buff))).FirstOrDefault();
        return (e, e == null ? new() : e.Nodes.Where(n => has.Contains(n.Buff)).Select(n => n.Buff).ToHashSet(), buffs.Where(Data.Factors.ContainsKey).Distinct().Select(b => Data.Factors[b]).OrderBy(f => f.Buff).ToList());
    }

    /// <summary>The list kept with a fight, or the one known if it is that same one with the nodes of the emblem, which were not kept before.</summary>
    public static Talents.Seen Fuller(Talents.Seen kept, Talents.Seen known) =>
        kept == null || known != null && known.Spec == kept.Spec && known.Buffs.Length > kept.Buffs.Length && (known.When - kept.When).Duration() < TimeSpan.FromMinutes(1) && kept.Buffs.All(known.Buffs.Contains) ? known : kept;

    static SolidColorBrush Hex(string h, double a = 1) => (SolidColorBrush)MeterDetail.Hex(h, a);
    static Brush Round(string inside, string outside, double a = 1) { var b = new RadialGradientBrush(Hex(inside, a).Color, Hex(outside, a).Color); b.Freeze(); return b; }

    /// <summary>A text of the game: {numbers} in green and [names of effects] in orange.</summary>
    static TextBlock Rich(string text, double size, string color)
    {
        var t = MeterDetail.Txt("", size, color); t.TextWrapping = TextWrapping.Wrap; t.TextTrimming = TextTrimming.None; int from = 0;
        void Put(string s, string c) { var parts = s.Split('¶'); for (int i = 0; i < parts.Length; i++) { if (i > 0) t.Inlines.Add(new LineBreak()); if (parts[i] != "") t.Inlines.Add(c == null ? new Run(parts[i]) : new Run(parts[i]) { Foreground = Hex(c) }); } }
        for (int i = 0; i < text.Length; i++)
        {
            char close = text[i] == '{' ? '}' : text[i] == '[' ? ']' : '\0'; int end = close == '\0' ? -1 : text.IndexOf(close, i); if (end < 0) continue;
            Put(text[from..i], null); Put(text[(i + 1)..end], close == '}' ? "#A9E07A" : "#FF9A6B"); i = end; from = end + 1;
        }
        Put(text[from..], null); return t;
    }
    static object Tip(string name, string text, string state)
    {
        var s = new StackPanel { MaxWidth = 320 }; s.Children.Add(MeterDetail.Txt(name, 13, "#FFFFFF", FontWeights.SemiBold));
        if (state != null) s.Children.Add(MeterDetail.Txt(state, 11, "#F2C230")); if (!string.IsNullOrEmpty(text)) s.Children.Add(Rich(text, 12, "#D9E2F2"));
        return new ToolTip { Content = s, Background = Hex("#1B2347"), BorderBrush = Hex("#7FA8E8", .6), Padding = new Thickness(10, 7, 10, 9) };
    }

    const double K = .57;
    enum Look { On, Off, Unknown }

    /// <summary>The tab of the emblem.</summary>
    public static void Tab(StackPanel p, Talents.Seen s, int cls, bool mine, DateTime? fight)
    {
        var (e, taken, factors) = s == null ? default : Of(s.Buffs);
        if (e == null || cls > 0 && Talents.Of(s.Spec)?.Class != cls) { Talents.None(p, mine); return; }
        bool known = taken.Count > 0;
        var head = new WrapPanel { Margin = new Thickness(0, 2, 0, 2) }; head.Children.Add(MeterDetail.Txt(e.Name, 15, "#8FC1FF", FontWeights.SemiBold));
        bool today = s.When.Date == DateTime.Today; string day = today ? s.When.ToString("HH:mm") : s.When.ToString("dd/MM HH:mm");
        head.Children.Add(MeterDetail.Txt(T($"  ·  {factors.Count} factores  ·  visto {(today ? "hoy " : "el ")}{day}", $"  ·  {factors.Count} factors  ·  seen {(today ? "today " : "")}{day}"), 12, Styles.Soft)); p.Children.Add(head);
        void Note(string t, string color = null, double size = 11) { var x = MeterDetail.Txt(t, size, color ?? Styles.Soft); x.TextWrapping = TextWrapping.Wrap; x.Margin = new Thickness(0, 2, 0, 2); p.Children.Add(x); }
        if (fight is { } f && Talents.Another(s, f)) Note(T("Se vio en otro momento: en esta pelea pudo llevar otro.", "Seen at another time: they may have had another in this fight."), "#F2C230", 11.5);
        if (!known) Note(T("Se guardó antes de que la app anotara los nodos: se sabe el emblema y los factores, pero no qué nodos lleva. " + (mine ? "Cambia de mapa y saldrán." : "Saldrán la próxima vez que el juego los mande."), "It was kept before the app noted the nodes: the emblem and the factors are known, but not which nodes. " + (mine ? "Change maps and they will show." : "They will show the next time the game sends them.")), "#F2C230", 11.5);

        var row = new WrapPanel(); var map = Map(e, taken, factors, known);
        row.Children.Add(new Border { Child = map, Margin = new Thickness(0, 6, 12, 6), CornerRadius = new CornerRadius(10), VerticalAlignment = VerticalAlignment.Top, BorderBrush = Hex("#8FB4F0", .35), BorderThickness = new Thickness(1),
            Background = new LinearGradientBrush(new GradientStopCollection { new(Hex("#1D3390").Color, 0), new(Hex("#3F6EAF").Color, .5), new(Hex("#8296C2").Color, 1) }, new Point(.7, 0), new Point(.4, 1)) });
        var list = new StackPanel { Width = 250, Margin = new Thickness(0, 6, 0, 6) };
        void Title(string t) { var x = MeterDetail.Txt(t, 10.5, Styles.Soft, FontWeights.SemiBold); x.Margin = new Thickness(0, list.Children.Count == 0 ? 0 : 10, 0, 3); list.Children.Add(x); }
        void Item(string name, string icon, string text)
        {
            var g = new Grid { Margin = new Thickness(0, 2, 0, 4) }; g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new ColumnDefinition());
            var pic = new Border { Width = 24, Height = 24, Margin = new Thickness(0, 1, 7, 0), VerticalAlignment = VerticalAlignment.Top, Child = IconStore.Get(icon) is { } i ? new Image { Source = i, Stretch = Stretch.Uniform } : null }; g.Children.Add(pic);
            var t = new StackPanel(); var n = MeterDetail.Txt(name, 12, Styles.Ink, FontWeights.SemiBold); n.TextWrapping = TextWrapping.Wrap; t.Children.Add(n); if (text != "") t.Children.Add(Rich(text, 11, Styles.Soft)); Grid.SetColumn(t, 1); g.Children.Add(t); list.Children.Add(g);
        }
        Title(T("EMBLEMA", "EMBLEM")); Item(e.Name, e.Icon, e.Text);
        if (factors.Count > 0) { Title(T("FACTORES", "FACTORS")); foreach (var x in factors) Item(x.Name, x.Icon, x.Text); }
        if (known) { Title(T("NODOS QUE LLEVA", "NODES TAKEN")); foreach (var n in e.Nodes.Where(n => taken.Contains(n.Buff))) Item(n.Name, n.Icon, n.Text); }
        row.Children.Add(list); p.Children.Add(row);
        Note(T("El juego no manda el grado de los factores" + (factors.Count(x => x.Type == 3) > 1 ? ", ni en qué hueco va cada Inspiration" : "") + ".", "The game does not send the grade of the factors" + (factors.Count(x => x.Type == 3) > 1 ? ", nor in which slot each Inspiration one is" : "") + "."));
    }

    static Canvas Map(Emblem e, HashSet<int> taken, List<Factor> factors, bool known)
    {
        const double W = 720, H = 836; var map = new Canvas { Width = W * K, Height = H * K, ClipToBounds = true }; Point C(double x, double y) => new((x - 185) * K, (y - 84) * K);
        Look State(Node n) => !known ? Look.Unknown : taken.Contains(n.Buff) ? Look.On : Look.Off;
        void Way(Point a, Point b, bool on)
        {
            Line L(double w, Brush c) => new() { X1 = a.X, Y1 = a.Y, X2 = b.X, Y2 = b.Y, StrokeThickness = w, Stroke = c };
            if (on) { map.Children.Add(L(5, Hex("#6FD0FF", .28))); map.Children.Add(L(1.6, Hex("#D3F1FF", .95))); } else map.Children.Add(L(1.2, Hex("#FFFFFF", .3)));
        }
        void Put(FrameworkElement x, Point at) { Canvas.SetLeft(x, at.X - x.Width / 2); Canvas.SetTop(x, at.Y - x.Height / 2); map.Children.Add(x); }
        Ellipse O(double size, Brush fill, Brush line = null, double w = 0) => new() { Width = size, Height = size, Fill = fill, Stroke = line, StrokeThickness = w, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        void Ban(Grid g, double size)
        {
            var s = new Grid { Width = size, Height = size, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; s.Children.Add(O(size, null, Hex("#D5DEEC", .7), 1.6));
            double q = size * .16; s.Children.Add(new Line { X1 = q, Y1 = q, X2 = size - q, Y2 = size - q, Stroke = Hex("#D5DEEC", .7), StrokeThickness = 1.6 }); g.Children.Add(s);
        }
        void Pic(Grid g, string icon, double size, double a = 1) { if (IconStore.Get(icon) is { } i) g.Children.Add(new Image { Source = i, Width = size, Height = size, Stretch = Stretch.Uniform, Opacity = a }); }
        void Small(Point at, string name, string icon, string text, Look look)
        {
            double size = 71 * K; var g = new Grid { Width = size + 12, Height = size + 12 };
            if (look == Look.On) { g.Children.Add(O(size + 9, Hex("#9BD8FF", .25))); g.Children.Add(O(size, Round("#7DB6F6", "#3F7BD2"), Hex("#FFFFFF"), 2)); Pic(g, icon, size * .74); }
            else { g.Children.Add(O(size, Hex("#4A5876", .88), Hex("#AEB9CE", .55), 1.4)); Pic(g, icon, size * .74, .32); if (look == Look.Off) Ban(g, size * .4); else { var q = MeterDetail.Txt("?", size * .5, "#F2C230", FontWeights.Bold); q.HorizontalAlignment = HorizontalAlignment.Center; g.Children.Add(q); } }
            g.ToolTip = Tip(name, text, look == Look.On ? null : look == Look.Off ? T("No lo lleva", "Not taken") : T("No se sabe si lo lleva", "Not known whether they have it")); Put(g, at);
        }
        void Slot(Point at, Factor f, string tint, bool closed = false)
        {
            double size = 94 * K; var g = new Grid { Width = size + 12, Height = size + 12, Opacity = closed ? .6 : 1 };
            if (!closed) g.Children.Add(O(size + 9, Hex("#FFFFFF", .16)));
            g.Children.Add(O(size, Round("#2A1A26", tint), Hex("#FFFFFF", closed ? .4 : .95), closed ? 1.4 : 2)); if (!closed) g.Children.Add(O(size - 8, null, Hex("#FFFFFF", .35), 1));
            if (closed) Ban(g, size * .3); else if (f != null) Pic(g, f.Icon, size * .82); else { var q = MeterDetail.Txt("+", size * .5, "#FFFFFF", FontWeights.Light); q.HorizontalAlignment = HorizontalAlignment.Center; g.Children.Add(q); }
            g.ToolTip = f != null ? Tip(f.Name, f.Text, null) : Tip(closed ? T("Hueco cerrado", "Closed slot") : T("Sin factor", "No factor"), null, null); Put(g, at);
        }
        void Heart(Point at)
        {
            double size = 122 * K; var g = new Grid { Width = 360 * K, Height = 200 * K };
            g.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M0,10 L130,8 L150,0 L170,8 L300,10 L170,12 L150,20 L130,12 Z"), Fill = Hex("#FFFFFF", .75), Stretch = Stretch.Fill, Width = 350 * K, Height = 26 * K });
            g.Children.Add(O(size + 34, Round("#BFE6FF", "#5FB5FF", .32))); g.Children.Add(O(size + 14, null, Hex("#D9F2FF", .6), 1.6)); g.Children.Add(O(size, Round("#5E9EEA", "#2C63BE"), Hex("#FFFFFF"), 2.6)); Pic(g, e.Icon, size * .86);
            g.ToolTip = Tip(e.Name, e.Text, null); Put(g, at);
        }
        var left = factors.ToList(); Factor Take(int type) { var f = left.FirstOrDefault(x => x.Type == type); if (f != null) left.Remove(f); return f; }
        const string Red = "#9A3A2E", Teal = "#2F7D8C", Amber = "#9A5E22", Purple = "#6A2A7E"; var middle = C(545, 452);
        Point i1 = C(345, 552), gs = C(345, 252), rf = C(745, 252), cs = C(745, 552), i2 = C(545, 652), end = C(545, 852), sing = C(e.Singular.X, e.Singular.Y), shut = C(e.Third.X, e.Third.Y);
        Way(middle, i1, true); Way(i1, gs, true); Way(gs, rf, true); Way(rf, cs, true); Way(cs, i2, true);
        // Of these two only one is open: another inspiration or a singularity.
        bool third = factors.Count(f => f.Type == 3) > 2 && factors.All(f => f.Type != 7); Way(rf, sing, !third); Way(rf, shut, third);
        foreach (var n in e.Nodes)
        {
            var at = C(n.X, n.Y); bool on = State(n) == Look.On; var last = e.Nodes[^1];
            if (n == last) continue;
            Way(n.Y > 700 ? i2 : n.X > 800 ? cs : n.Y < 400 ? gs : i1, at, on); if (n.Y > 700) Way(at, end, on && State(last) == Look.On);
        }
        Heart(middle); foreach (var n in e.Nodes) Small(C(n.X, n.Y), n.Name, n.Icon, n.Text, State(n));
        if (e.Refine != null) Small(rf, e.Refine, "emblem/s2talent07_05.png", "Refined ATK {+15%}¶Refined MATK {+15%}¶Refined Armor {+15%}", Look.On);
        Slot(i1, Take(3), Red); Slot(i2, Take(3), Red); Slot(cs, Take(4), Amber); Slot(gs, Take(2), Teal); Slot(sing, Take(7), Purple, third); Slot(shut, third ? Take(3) : null, Red, !third);
        return map;
    }
}
