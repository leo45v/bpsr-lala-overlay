using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace LalaOverlay;

/// <summary>Who is on the ground right now: their row of the meter goes gray and dim until they get up.</summary>
public sealed partial class World
{
    /// <summary>What a fallen player left behind may still hit for a few seconds: only after that does a hit say they are up.</summary>
    const double StillLands = 10;

    /// <summary>Whether a player of the fight in course is dead now. In sight, the game says it; out of sight, what was last known of them.</summary>
    public bool IsFallen(Meter.Fight f, Meter.Fighter p)
    {
        lock (gate)
        {
            if (meter == null || f != meter.Now || f.Saved != null) return false; // an earlier fight shows everybody in color
            if (entities.TryGetValue(p.Uuid, out var e))
            {
                if (e.State == Dead) return true;
                p.UpAt = Clock(); return false;
            }
            return p.Down && !f.Ended && p.FellAt > p.UpAt && p.StruckAt < p.FellAt + StillLands;
        }
    }
    /// <summary>For the tests: what the game says of a player.</summary>
    internal string StateOf(long u) => entities.TryGetValue(u, out var e) ? "state " + e.State + " life " + e.Hp : "out of sight";
}

public sealed partial class MeterPanel
{
    /// <summary>How much of a fallen player's row is left to see.</summary>
    const double Faint = .5;
    static readonly Color Ash = Color.FromRgb(0x8A, 0x8F, 0x98);
    static readonly Dictionary<ImageSource, ImageSource> grays = new();

    static Color ColorOf(in MeterView.Row row) => row.Down ? Ash : row.Turned ? Vivid(ColorOf(row.Class)) : ColorOf(row.Class);
    static readonly Dictionary<Color, Color> vivid = new();
    /// <summary>Transformed, a player keeps the color of the class in a brighter, more vivid tone.</summary>
    static Color Vivid(Color c)
    {
        if (vivid.TryGetValue(c, out var made)) return made;
        double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0, max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), w = max - min, l = (max + min) / 2;
        double h = w == 0 ? 0 : max == r ? (g - b) / w % 6 : max == g ? (b - r) / w + 2 : (r - g) / w + 4, s = w == 0 ? 0 : w / (1 - Math.Abs(2 * l - 1));
        h = (h * 60 + 364) % 360; s = Math.Min(1, s + .4); l = Math.Clamp(l + .1, .62, .7);
        double Part(double n) { double k = (n + h / 30) % 12; return l - s * Math.Min(l, 1 - l) * Math.Max(-1, Math.Min(k - 3, Math.Min(9 - k, 1))); }
        return vivid[c] = Color.FromRgb((byte)(Part(0) * 255), (byte)(Part(8) * 255), (byte)(Part(4) * 255));
    }
    /// <summary>A color of the row, or gray while its player is dead.</summary>
    static string Lit(in MeterView.Row row, string hex) => row.Down ? "#8A8F98" : hex;
    /// <summary>The picture, without color while its player is dead.</summary>
    static ImageSource Lit(in MeterView.Row row, ImageSource s)
    {
        if (!row.Down || s is not BitmapSource b) return s;
        if (!grays.TryGetValue(s, out var g)) { var c = new FormatConvertedBitmap(b, PixelFormats.Gray8, null, 0); c.Freeze(); grays[s] = g = c; }
        return g;
    }
}
