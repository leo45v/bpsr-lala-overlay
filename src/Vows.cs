using System.Windows;
using System.Windows.Media;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>The vows of the Oath Trial: before the boss each one of the team picks one attribute. Here, how each one looks next to a name.</summary>
public static class Vows
{
    public const int Crit = 702103, Haste = 702104, Mastery = 702105, Luck = 702106, Versatility = 702107;
    public static bool Is(int id) => id is >= Crit and <= Versatility;
    public static string NameOf(int id) => id switch { Crit => T("Crítico", "Crit"), Haste => T("Celeridad", "Haste"), Mastery => T("Maestría", "Mastery"), Luck => T("Suerte", "Luck"), Versatility => T("Versatilidad", "Versatility"), _ => "" };
    static readonly Brush Back = Ink("#E0101216"); static readonly Pen None = Line(Ink("#59FFFFFF"), 1);
    static SolidColorBrush Ink(string c) { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(c)); b.Freeze(); return b; }
    static Pen Line(Brush b, double w) { var p = new Pen(b, w); p.Freeze(); return p; }
    // The pictures the game has for each attribute in the character's page, one next to another: Crit, Haste, Mastery, Luck and Versatility.
    static readonly ImageSource[] Pictures = Load();
    static ImageSource[] Load()
    {
        try
        {
            using var s = typeof(Vows).Assembly.GetManifestResourceStream("Votos.png"); var all = new System.Windows.Media.Imaging.BitmapImage(); all.BeginInit(); all.StreamSource = s; all.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad; all.EndInit(); all.Freeze();
            return Enumerable.Range(0, 5).Select(i => { var c = new System.Windows.Media.Imaging.CroppedBitmap(all, new Int32Rect(i * 64, 0, 64, 64)); c.Freeze(); return (ImageSource)c; }).ToArray();
        }
        catch { return new ImageSource[5]; }
    }
    /// <summary>The icon of a vow, or an empty ring for who has not picked one.</summary>
    /// <param name="solid">Over the game, the empty ring has a dark circle behind so that it is seen.</param>
    public static void Draw(DrawingContext d, int id, double x, double y, double size, bool solid = false)
    {
        if (solid && !Is(id)) d.DrawEllipse(Back, null, new Point(x + size / 2, y + size / 2), size * .38, size * .38);
        if (!Is(id)) { d.DrawEllipse(null, None, new Point(x + size / 2, y + size / 2), size * .3, size * .3); return; }
        d.DrawRoundedRectangle(Back, null, new Rect(x - 1, y - 1, size + 2, size + 2), 5, 5); if (Pictures[id - Crit] is { } pic) d.DrawImage(pic, new Rect(x, y, size, size));
    }
    /// <summary>The one a player had on for longest in a fight of before.</summary>
    public static int In(Meter.Fighter p) { int best = 0; double most = 0; foreach (var (id, b) in p.Buffs) if (Is(id) && b.Seconds > most) { best = id; most = b.Seconds; } return best; }
}

public partial class World
{
    // The last vow seen on each player: they keep it when they go out of sight.
    readonly Dictionary<long, int> vows = new();
    /// <summary>The vow a player has now (0: none, or not known).</summary>
    public int VowOf(long uuid)
    {
        lock (gate)
        {
            if (!entities.TryGetValue(uuid, out var e)) return vows.GetValueOrDefault(uuid);
            foreach (int id in e.Buffs.Values) if (Vows.Is(id)) return vows[uuid] = id;
            if (e.Known) vows.Remove(uuid); // all on them is known and there is none
            return vows.GetValueOrDefault(uuid);
        }
    }
}

public partial class World
{
    /// <summary>The vows of your party, and whose each one is, in the order the game lists it; empty alone, in a raid and while nobody has one.</summary>
    public List<(string Name, int Vow)> PartyVows()
    {
        lock (gate)
        {
            if (team.Count < 2 || team.Raid) return new();
            var l = team.InOrder().Select(u => (NameOf(u).Item1 ?? "", VowOf(u))).ToList(); return l.Any(x => Vows.Is(x.Item2)) ? l : new();
        }
    }
}

/// <summary>Over the game: who of your party has which vow, one under another. Without the names, as far apart as the rows of the game's party list, to sit next to it.</summary>
public sealed class VowPanel : FrameworkElement
{
    const double Icon = 22, Pad = 6, Longest = 150;
    /// <summary>How big the window draws it. The size changes the icons and not the room between them, which has to be the one of the game.</summary>
    public static Func<double> Scale = () => 1;
    /// <summary>The rows of the game are 44 apart on a screen 1080 high.</summary>
    static double GameGap => Math.Round(44 * SystemParameters.PrimaryScreenHeight / 1080);
    /// <summary>The room between rows while it is not changed: close together with the names, the one of the game without them.</summary>
    public static double UsualGap => MeterLook.VowNames ? 28 : GameGap;
    public static readonly List<(string, int)> Sample = new() { ("Lala", Vows.Haste), ("Luis", Vows.Crit), ("Marta", Vows.Luck), ("Leo", Vows.Mastery), ("Ana", 0) };
    static readonly Brush Back = Frozen("#D9101216"), White = Frozen("#F2F4F8"), Dim = Frozen("#A7AFBD"); static readonly Typeface Face = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    static Brush Frozen(string c) { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(c)); b.Freeze(); return b; }
    List<(string Name, int Vow)> list = new(); FormattedText[] texts = Array.Empty<FormattedText>(); double row; bool named;
    public VowPanel() { Width = Icon + 4; Height = 200; RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality); }
    public void Set(List<(string Name, int Vow)> l)
    {
        double r = Math.Max(Icon + 2, (MeterLook.VowGap > 0 ? MeterLook.VowGap : UsualGap) / Math.Max(.1, Scale())); if (r == row && named == MeterLook.VowNames && l.SequenceEqual(list)) return;
        list = l.ToList(); row = r; named = MeterLook.VowNames;
        texts = named ? l.Select(x => new FormattedText(x.Name, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Face, 13, Vows.Is(x.Vow) ? White : Dim, 1.25) { MaxTextWidth = Longest, MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis }).ToArray() : Array.Empty<FormattedText>();
        double w = named ? Pad + Icon + 7 + Math.Ceiling(texts.Select(t => t.Width).DefaultIfEmpty(0).Max()) + 10 : Icon + 4, h = (named ? 2 * Pad : 4) + Icon + (Math.Max(1, l.Count) - 1) * r;
        if (w != Width) Width = w; if (h != Height) Height = h; InvalidateVisual();
    }
    protected override void OnRender(DrawingContext d)
    {
        double at = named ? Pad : 2; if (named) d.DrawRoundedRectangle(Back, null, new Rect(0, 0, Width, Height), 7, 7);
        for (int i = 0; i < list.Count; i++)
        {
            Vows.Draw(d, list[i].Vow, at, at + i * row, Icon, !named);
            if (named) d.DrawText(texts[i], new Point(Pad + Icon + 7, at + i * row + (Icon - texts[i].Height) / 2));
        }
    }
}

public sealed partial class MeterPanel
{
    /// <summary>The vow of a row, before its name. Once someone has one, everybody has the place, so the names line up and who lacks it is seen. Gives the room it took.</summary>
    double DrawVow(DrawingContext d, in MeterView.Row row, double x, double y, double h)
    {
        if (!View.Vowed || row.Skill) return 0;
        double s = Math.Min(15, h - 5); Vows.Draw(d, row.Vow, x, y + (h - s) / 2, s); return s + 5;
    }
}
