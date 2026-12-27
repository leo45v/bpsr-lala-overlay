using System.Globalization;
using System.Windows;
using System.Windows.Media;

using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>Timer bars: the small panel holds what is coming and the large one what is about to happen.</summary>
public class TimerPanel : FrameworkElement
{
    /// <summary>Seconds before the event at which a bar moves from the small panel to the large one.</summary>
    public static double SoonSeconds = 4;
    public static bool WithIcons = true;
    static SolidColorBrush B(byte a, byte r, byte g, byte b) { var s = new SolidColorBrush(Color.FromArgb(a, r, g, b)); s.Freeze(); return s; }
    static Brush G(int r, int g, int b)
    {
        var s = new LinearGradientBrush(Color.FromArgb(235, (byte)Math.Min(255, r + 38), (byte)Math.Min(255, g + 38), (byte)Math.Min(255, b + 38)), Color.FromArgb(235, (byte)(r * .72), (byte)(g * .72), (byte)(b * .72)), 90); s.Freeze(); return s;
    }
    static readonly Brush Backdrop = B(140, 12, 16, 24), WhiteInk = B(255, 255, 255, 255), Gold = B(255, 255, 220, 120), Gloss = B(70, 255, 255, 255), Tip = B(210, 255, 255, 255);
    static readonly Pen Edge = new(B(210, 8, 10, 16), 1.8), InkOutline = new(B(235, 8, 10, 16), 3) { LineJoin = PenLineJoin.Round };
    static readonly Typeface F = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
    static readonly Brush RedInk = G(214, 54, 54), Violet = G(158, 78, 236), Green = G(32, 156, 82), Blue = G(46, 118, 196), Pink = G(222, 52, 168);
    static Brush Color_(Tone t) => t switch { Tone.Danger => RedInk, Tone.Own => Violet, Tone.Good => Green, Tone.Decoy => Pink, _ => Blue };

    readonly bool big; readonly int capacity;
    double barWidth, height, size, clock;
    List<TimerBar> l = new(); readonly List<string> keys = new(); readonly Dictionary<string, (int Row, double Since)> slots = new();
    public double HalfWidth { get => barWidth; set { barWidth = Math.Clamp(value, 140, 800); UpdateSize(); } }
    public double BarHeight { get => height; set { height = Math.Clamp(value, 16, 110); UpdateSize(); } }
    public double TextHeight { get => size; set { size = Math.Clamp(value, 9, 48); UpdateSize(); } }
    /// <summary>The bar grows by itself if the text does not fit.</summary>
    double RowHeight => Math.Max(height, size * (big ? 2.5 : 1.5));

    public TimerPanel(bool g) { big = g; capacity = g ? 3 : 6; RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality); ResetSizes(); }
    public void ResetSizes() { (barWidth, height, size) = big ? (400, 48, 17) : (270, 26, 13.5); UpdateSize(); }
    void UpdateSize()
    {
        Width = barWidth + 8; Height = (RowHeight + 5) * capacity + 6;
        InvalidateVisual();
    }

    /// <summary>The share of all upcoming bars that belongs to this panel.</summary>
    public List<TimerBar> PickMine(List<TimerBar> all) => all.Where(b => b.Now == big).Take(capacity).ToList();
    public void Set(List<TimerBar> mineList, double now)
    {
        l = mineList; keys.Clear();
        foreach (var b in l) { int same = 0; string k = b.Label; while (keys.Contains(k)) k = b.Label + "#" + ++same; keys.Add(k); } // two enemies can have the same alert
        foreach (var k in slots.Keys.Where(k => !keys.Contains(k)).ToList()) slots.Remove(k);
        // Nothing slides: in the large panel a bar stays in its row until it ends, and a new one takes the first free row.
        for (int i = 0; i < l.Count; i++)
        {
            bool known = slots.TryGetValue(keys[i], out var a); int row = big && known ? a.Row : i;
            if (big && !known) { row = 0; while (slots.Values.Any(q => q.Row == row)) row++; }
            slots[keys[i]] = (row, known ? a.Since : now);
        }
        clock = now; InvalidateVisual();
    }

    /// <summary>Draws text, shrinking it if it does not fit the available width. Returns the width used.</summary>
    static double Caption(DrawingContext d, string s, double x, double y, double t, Brush c, double room, bool alignRight = false)
    {
        FormattedText Get(double z) => new(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, F, z, c, 1.25);
        var f = Get(t);
        if (f.Width > room && room > 0) f = Get(Math.Max(6, t * room / f.Width));
        var g = f.BuildGeometry(new Point(alignRight ? x - f.Width : x, y - f.Height / 2));
        d.DrawGeometry(null, InkOutline, g); d.DrawGeometry(c, null, g);
        return f.Width;
    }

    protected override void OnRender(DrawingContext d)
    {
        double row = RowHeight;
        for (int i = 0; i < l.Count; i++)
        {
            var b = l[i]; var (line, since) = slots[keys[i]]; double y = 3 + line * (row + 5);
            double fresh = Math.Clamp((clock - since) / .12, 0, 1);
            double x = WithIcons ? 4 + row + 3 : 4, w = 4 + barWidth - x;
            var r = new Rect(x, y, w, row);
            d.PushOpacity(.5 + .5 * fresh);
            d.DrawRoundedRectangle(Backdrop, null, r, 5, 5);
            // The large one drains over the last seconds; the small one, over its whole time.
            double part = Math.Clamp(b.Fill ?? b.Remaining / (big && !b.Pinned ? Math.Min(b.Total, SoonSeconds) : b.Total), 0, 1);
            d.PushClip(new RectangleGeometry(r, 5, 5));
            d.DrawRectangle(Color_(b.Tone), null, new Rect(x, y, w * part, row));
            if (part is > 0 and < 1) d.DrawRectangle(Tip, null, new Rect(x + w * part - 2, y, 2, row));
            if (big && (b.Fill == null ? b.Remaining < 1.5 : b.Tone is Tone.Danger or Tone.Decoy) && (int)(clock * 6) % 2 == 0) d.DrawRectangle(Gloss, null, r);
            d.Pop();
            d.DrawRoundedRectangle(null, Edge, r, 5, 5);
            if (WithIcons) Icons.Draw(d, b.IconKind, 4, y, row);
            string s = b.Fill != null ? "" : b.Remaining < 10 && big ? b.Remaining.ToString("0.0", CultureInfo.InvariantCulture).Replace('.', English ? '.' : ',') : Math.Ceiling(b.Remaining).ToString("0");
            double used = s == "" ? 0 : Caption(d, s, x + w - 9, y + row / 2, size * (big ? 1.4 : 1.05), WhiteInk, w * .4, true) + 10;
            double room = w - used - 18;
            if (big && b.Advice != null) { Caption(d, b.Label, x + 9, y + row / 2 - size * .62, size * .8, WhiteInk, room); Caption(d, b.Advice, x + 9, y + row / 2 + size * .5, size, Gold, room); }
            else Caption(d, b.Label, x + 9, y + row / 2, big ? size * 1.08 : size, WhiteInk, room);
            d.Pop();
        }
    }

    public static List<TimerBar> Sample => new() { new(T("Posible guitarra", "Possible guitar"), SoonSeconds * .7, 8.55, Tone.Danger, T("Ejemplo: arrastra para mover", "Example: drag to move"), IconKind: IconKind.Guitar), new(T("Corte 2/5", "Slash 2/5"), SoonSeconds * .85, 2.8, IconKind: IconKind.Slashes), new("Katana", 9, 15.7, IconKind: IconKind.Katana), new(T("Explota el viento", "Wind explodes"), 18, 30.1, Tone.Danger, IconKind: IconKind.Wind), new(T("Ejemplo: arrastra para mover", "Example: drag to move"), 24, 29.6) };
}
