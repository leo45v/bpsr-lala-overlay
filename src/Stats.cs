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

    /// <summary>A row of the panel: the stat and its color.</summary>
    public record Row(int Id, string Color);

    /// <summary>The rows shown, in order. By default the stats that matter most for damage.</summary>
    public static List<Row> Shown = Defaults();
    static List<Row> Defaults() => new[] { 11010, 11020, 11030, 11330, 11710, 11930, 11940, 11950, 11780, 12510, 12530, 11720 }.Select(i => new Row(i, Of(i).Color)).ToList();
    public static double TextSize = 13;
    public static int Version; // goes up on every change, so the panel knows when to redraw

    static readonly string File_ = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MapaNappo", "stats.txt");
    public static void Load()
    {
        try
        {
            var l = File.ReadAllLines(File_);
            if (l.Length > 0 && double.TryParse(l[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var size)) TextSize = Math.Clamp(size, 9, 28);
            var rows = new List<Row>();
            foreach (var x in l.Skip(1)) { var p = x.Split(';'); if (p.Length == 2 && int.TryParse(p[0], out int id) && IsStat(id) && rows.All(r => r.Id != id)) rows.Add(new(id, ValidColor(p[1]) ?? Of(id).Color)); }
            Shown = rows;
        }
        catch { }
    }
    public static void Save()
    {
        Version++;
        try { Directory.CreateDirectory(Path.GetDirectoryName(File_)); File.WriteAllLines(File_, Shown.Select(r => $"{r.Id};{r.Color}").Prepend(TextSize.ToString(CultureInfo.InvariantCulture))); } catch { }
    }
    public static void Reset() { Shown = Defaults(); TextSize = 13; Save(); }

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

    public StatsPanel() { RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality); Resize(); }

    double Row => Stats.TextSize * 1.55;
    void Resize() { Width = Stats.TextSize * 19; Height = Math.Max(1, Stats.Shown.Count) * Row + 12; }

    public void Set(IReadOnlyDictionary<int, long> v, int version)
    {
        if (version == drawn && !Sample) return; // nothing new: no redraw, so it costs nothing while the stats stay the same
        values = v; drawn = version; Resize(); InvalidateVisual();
    }

    protected override void OnRender(DrawingContext d)
    {
        var back = new SolidColorBrush(Color.FromArgb(0xD9, 0x10, 0x12, 0x16)); back.Freeze();
        d.DrawRoundedRectangle(back, null, new Rect(0, 0, Width, Height), 6, 6);
        double y = 6, dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        foreach (var r in Stats.Shown)
        {
            var s = Stats.Of(r.Id);
            var c = (Brush)new BrushConverter().ConvertFromString(r.Color); c.Freeze();
            var name = new FormattedText(s.Name, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, Stats.TextSize, c, dpi) { MaxTextWidth = Width * .68, MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis };
            long v = values.TryGetValue(r.Id, out var x) ? x : 0;
            var value = new FormattedText(values.ContainsKey(r.Id) || Sample ? Stats.Format(s, v) : "–", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, Stats.TextSize, c, dpi);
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
