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

    static Color ColorOf(in MeterView.Row row) => row.Down ? Ash : ColorOf(row.Class);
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
