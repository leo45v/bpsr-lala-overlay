using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>
/// The character stats the game sends for your own character, and which of them the stats panel shows, in which order and color.
/// Percent stats come as hundredths: 4918 is 49.18%.
/// </summary>
public static class Stats
{
    public record Stat(int Id, string Es, string En, bool Percent, string Color) { public string Name => T(Es, En); }

    public static readonly Stat[] All =
    {
        new(11010, "Fuerza", "Strength", false, "#F87171"),
        new(11020, "Intelecto", "Intellect", false, "#818CF8"),
        new(11030, "Agilidad", "Agility", false, "#FB923C"),
        new(11330, "ATK", "ATK", false, "#6EE7FF"),
        new(11340, "MATK", "MATK", false, "#22D3EE"),
        new(11710, "Crítico", "Crit", true, "#FACC15"),
        new(11930, "Haste", "Haste", true, "#FACC15"),
        new(11780, "Suerte", "Luck", true, "#A78BFA"),
        new(11940, "Mastery", "Mastery", true, "#FACC15"),
        new(11950, "Versatilidad", "Versatility", true, "#FACC15"),
        new(11720, "Vel. de ataque", "Attack SPD", true, "#6EE7FF"),
        new(11730, "Vel. de lanzamiento", "Cast Speed", true, "#6EE7FF"),
        new(12510, "Daño crítico", "Crit DMG", true, "#6EE7FF"),
        new(12530, "Multiplicador de Lucky Strike", "Lucky Strike DMG Multiplier", true, "#C4B5FD"),
        new(11760, "Reducción de enfriamiento", "Skill CD Reduction", true, "#38BDF8"),
        new(11960, "Aceleración de enfriamiento", "CD Boost", true, "#38BDF8"),
        new(11350, "Armadura", "Armor", false, "#94A3B8"),
        new(11970, "Bloqueo", "Block", true, "#FDBA74"),
        new(12540, "Reducción por bloqueo", "Block DMG Reduction", true, "#7DD3FC"),
        new(11810, "Escudo", "Shield", true, "#7DD3FC"),
        new(11500, "Ataque de todos los elementos", "All Element Attack", false, "#6EE7FF"),
        new(11510, "Ataque de fuego", "Fire Attack", false, "#EF4444"),
        new(11520, "Ataque de hielo", "Ice Attack", false, "#60A5FA"),
        new(11530, "Ataque de bosque", "Forest Attack", false, "#22C55E"),
        new(11540, "Ataque de trueno", "Thunder Attack", false, "#A78BFA"),
        new(11550, "Ataque de viento", "Wind Attack", false, "#2DD4BF"),
        new(11560, "Ataque de roca", "Rock Attack", false, "#D6A35C"),
        new(11570, "Ataque de luz", "Light Attack", false, "#FDE68A"),
        new(11580, "Ataque de oscuridad", "Dark Attack", false, "#C084FC"),
        new(13100, "Bono de todos los elementos", "All-Element Bonus", true, "#6EE7FF"),
        new(13110, "Bono de fuego", "Fire Bonus", true, "#EF4444"),
        new(13120, "Bono de hielo", "Ice Bonus", true, "#60A5FA"),
        new(13130, "Bono de bosque", "Forest Bonus", true, "#22C55E"),
        new(13140, "Bono de trueno", "Thunder Bonus", true, "#A78BFA"),
        new(13150, "Bono de viento", "Wind Bonus", true, "#2DD4BF"),
        new(13160, "Bono de roca", "Rock Bonus", true, "#D6A35C"),
        new(13170, "Bono de luz", "Light Bonus", true, "#FDE68A"),
        new(13180, "Bono de oscuridad", "Dark Bonus", true, "#C084FC"),
    };

    static readonly Dictionary<int, Stat> byId = All.ToDictionary(s => s.Id);
    public static bool IsStat(int id) => byId.ContainsKey(id);
    public static Stat Of(int id) => byId[id];

    public static string Format(Stat s, long v) => s.Percent ? (v / 100.0).ToString("0.00", CultureInfo.InvariantCulture) + "%" : v.ToString("#,0", CultureInfo.InvariantCulture);

    /// <summary>A row of the panel: the stat, its color and, if it was renamed in that list, its own name.</summary>
    public record Row(int Id, string Color, string Own = null) { public string Name => Own ?? Of(Id).Name; }
    /// <summary>A name typed by hand, or null when it is empty or the usual one.</summary>
    public static string OwnName(int id, string s) { s = string.Join(' ', (s ?? "").Replace(';', ' ').Split((char[])null, StringSplitOptions.RemoveEmptyEntries)); if (s.Length > 30) s = s[..30].Trim(); return s == "" || s == Of(id).Name ? null : s; }

    /// <summary>What the panel shows with a spec (0: with those that have none of their own): the rows in order, the text size and when (0 always, 1 in fights, 2 in fights and while a skill comes back).</summary>
    public class Set { public int Spec, When; /* as wide as its texts need */ public bool Fit; public double Size = 13; public List<Row> Rows = Defaults(); }

    /// <summary>The general one is always there and first.</summary>
    public static readonly List<Set> Sets = new() { new() };
    /// <summary>The one open in the settings and the one used in the game.</summary>
    public static Set Edited = Sets[0], Playing = Sets[0];
    public static Set For(int spec) => Sets.FirstOrDefault(x => x.Spec == spec) ?? Sets[0];
    /// <summary>One for a spec, that starts as a copy of the one open.</summary>
    public static Set Add(int spec)
    {
        if (Sets.FirstOrDefault(x => x.Spec == spec) is { } had) return Edited = had;
        Sets.Add(Edited = new() { Spec = spec, When = Edited.When, Fit = Edited.Fit, Size = Edited.Size, Rows = Edited.Rows.ToList() }); Save(); return Edited;
    }
    public static void Remove(Set x) { if (x == Sets[0] || !Sets.Remove(x)) return; Edited = Sets[0]; if (Playing == x) Playing = Sets[0]; Save(); }

    /// <summary>The rows of the one open. By default the stats that matter most for damage.</summary>
    public static List<Row> Shown => Edited.Rows;
    static List<Row> Defaults() => new[] { 11010, 11020, 11030, 11330, 11710, 11930, 11940, 11950, 11780, 12510, 12530, 11720 }.Select(i => new Row(i, Of(i).Color)).ToList();
    public static double TextSize { get => Edited.Size; set => Edited.Size = value; }
    public static int Version; // goes up on every change, so the panel knows when to redraw

    static string File_ = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MapaNappo", "stats.txt");
    // The general one as always (the size, then id;color); then S;spec;size;when for each and R;id;color for its rows, that older versions skip.
    public static void Load()
    {
        try
        {
            var l = File.ReadAllLines(File_); var all = Sets[0]; Sets.RemoveRange(1, Sets.Count - 1); Edited = Playing = all; all.When = 0; all.Fit = false;
            double Size(string t) => double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? Math.Clamp(v, 9, 28) : 13;
            void Put(Set to, string id, string color) { if (int.TryParse(id, out int i) && IsStat(i) && to.Rows.All(r => r.Id != i)) to.Rows.Add(new(i, ValidColor(color) ?? Of(i).Color)); }
            if (l.Length > 0) all.Size = Size(l[0]);
            all.Rows = new(); Set now = null;
            foreach (var x in l.Skip(1))
            {
                var p = x.Split(';');
                if (p.Length == 2 && p[0] == "F") { if (int.TryParse(p[1], out int f) && Sets.FirstOrDefault(q => q.Spec == f) is { } narrow) narrow.Fit = true; }
                else if (p.Length == 2) Put(all, p[0], p[1]);
                else if (p.Length == 4 && p[0] == "S" && int.TryParse(p[1], out int spec))
                {
                    now = Sets.FirstOrDefault(q => q.Spec == spec); if (now == null) Sets.Add(now = new() { Spec = spec, Size = Size(p[2]), Rows = new() });
                    now.When = p[3] is "1" or "2" ? p[3][0] - '0' : 0;
                }
                else if (p.Length == 4 && p[0] == "N" && int.TryParse(p[1], out int of) && int.TryParse(p[2], out int stat) && IsStat(stat) && Sets.FirstOrDefault(q => q.Spec == of) is { } named && named.Rows.FindIndex(r => r.Id == stat) is >= 0 and var at) named.Rows[at] = named.Rows[at] with { Own = OwnName(stat, p[3]) };
                else if (p.Length == 3 && p[0] == "R" && now != null && now != all) Put(now, p[1], p[2]);
            }
        }
        catch { }
    }
    public static void Save()
    {
        Version++; if (App.NoSaving) return;
        var o = new List<string> { Sets[0].Size.ToString(CultureInfo.InvariantCulture) }; o.AddRange(Sets[0].Rows.Select(r => $"{r.Id};{r.Color}"));
        foreach (var x in Sets.Where(x => x.Spec != 0 || x.When != 0)) { o.Add($"S;{x.Spec};{x.Size.ToString(CultureInfo.InvariantCulture)};{x.When}"); if (x.Spec != 0) o.AddRange(x.Rows.Select(r => $"R;{r.Id};{r.Color}")); }
        o.AddRange(Sets.Where(x => x.Fit).Select(x => $"F;{x.Spec}")); // after its S line; older versions skip it
        foreach (var x in Sets) o.AddRange(x.Rows.Where(r => r.Own != null).Select(r => $"N;{x.Spec};{r.Id};{r.Own}"));
        try { Directory.CreateDirectory(Path.GetDirectoryName(File_)); File.WriteAllLines(File_, o); } catch { }
    }
    public static void Reset() { Edited.Rows = Defaults(); Edited.Size = 13; Save(); }

    /// <summary>"#RRGGBB" if the text is a color, null if not.</summary>
    public static string ValidColor(string s)
    {
        s = s?.Trim() ?? ""; if (!s.StartsWith('#')) s = "#" + s;
        return s.Length == 7 && s.Skip(1).All(Uri.IsHexDigit) ? s.ToUpperInvariant() : null;
    }
}

/// <summary>The stats panel over the game: one row per stat, the name in its color and the value on the right.</summary>
public class StatsPanel : FrameworkElement
{
    static readonly Typeface Face = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    IReadOnlyDictionary<int, long> values = new Dictionary<int, long>();
    int drawn = -1;
    public bool Sample;
    /// <summary>The one in the settings shows what is open there; the others, what is used in the game.</summary>
    public bool OfEdited;
    Stats.Set Use => OfEdited ? Stats.Edited : Stats.Playing;

    public StatsPanel() { RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality); Resize(); }

    double Row => Use.Size * 1.55;
    FormattedText Text(string s, Brush b) => new(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, Use.Size, b, VisualTreeHelper.GetDpi(this).PixelsPerDip);
    string Value(Stats.Stat s) => values.ContainsKey(s.Id) || Sample ? Stats.Format(s, values.TryGetValue(s.Id, out var x) ? x : 0) : "–";
    /// <summary>Fitted: the longest name, a small gap and the longest value. Room for two digits and decimals (or five digits) is always kept, so it does not jump while the stats move.</summary>
    double Fitted()
    {
        double name = 0, value = 0;
        foreach (var r in Use.Rows) { var s = Stats.Of(r.Id); name = Math.Max(name, Text(r.Name, Brushes.White).Width); value = Math.Max(value, Math.Max(Text(Value(s), Brushes.White).Width, Text(s.Percent ? "00.00%" : "00,000", Brushes.White).Width)); }
        return Math.Ceiling(20 + name + Use.Size * 1.1 + value);
    }
    void Resize() { Width = Use.Fit && Use.Rows.Count > 0 ? Fitted() : Use.Size * 19; Height = Math.Max(1, Use.Rows.Count) * Row + 12; }

    public void Set(IReadOnlyDictionary<int, long> v, int version)
    {
        if (version == drawn && !Sample) return; // nothing new: no redraw, so it costs nothing while the stats stay the same
        values = v; drawn = version; Resize(); InvalidateVisual();
    }

    protected override void OnRender(DrawingContext d)
    {
        var back = new SolidColorBrush(Color.FromArgb(0xD9, 0x10, 0x12, 0x16)); back.Freeze();
        d.DrawRoundedRectangle(back, null, new Rect(0, 0, Width, Height), 6, 6);
        double y = 6;
        foreach (var r in Use.Rows)
        {
            var s = Stats.Of(r.Id);
            var c = (Brush)new BrushConverter().ConvertFromString(r.Color); c.Freeze();
            var name = Text(r.Name, c); if (!Use.Fit) { name.MaxTextWidth = Width * .68; name.MaxLineCount = 1; name.Trimming = TextTrimming.CharacterEllipsis; }
            var value = Text(Value(s), c);
            double top = y + (Row - name.Height) / 2;
            d.DrawText(name, new Point(10, top));
            d.DrawText(value, new Point(Width - 10 - value.Width, top));
            y += Row;
        }
    }

    /// <summary>Made-up values for the editor and for placing the panel.</summary>
    public static readonly Dictionary<int, long> SampleValues = new()
    {
        [11010] = 4210, [11020] = 512, [11030] = 1033, [11330] = 8138, [11340] = 1200, [11710] = 2875, [11930] = 4918, [11940] = 3184, [11950] = 1611, [11780] = 5637, [12510] = 8000, [12530] = 8671, [11720] = 8068, [11730] = 1500,
    };
}
