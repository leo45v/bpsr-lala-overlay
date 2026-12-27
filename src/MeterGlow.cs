using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace LalaOverlay;

/// <summary>While the boss is in its enrage, its life glows like a neon sign, slowly up and down. Nothing runs outside the enrage.</summary>
public sealed partial class MeterPanel
{
    const double GlowBeat = 1.4; // seconds from one peak to the next
    DispatcherTimer glowClock;
    /// <summary>Test: the moment to draw, in seconds (NaN: the real one).</summary>
    public double GlowAt = double.NaN;

    bool Glows => View.BossEnraged && View.BossLife >= 0 && MeterLook.ShowBoss && !Folded && !View.ShowHistory && !View.Card && IsVisible;
    void KeepGlow()
    {
        if (!Glides || !Glows) { glowClock?.Stop(); return; }
        // While the numbers move they already draw it: this one only fills in when they are still.
        if (glowClock == null) { glowClock = new DispatcherTimer(DispatcherPriority.Render); glowClock.Tick += (_, _) => { if (!Glows) glowClock.Stop(); else if (glideClock is not { IsEnabled: true }) InvalidateVisual(); }; }
        glowClock.Interval = TimeSpan.FromMilliseconds(Math.Max(66, GlideEvery)); if (!glowClock.IsEnabled) glowClock.Start();
    }

    /// <summary>The dark edge that a text needs over the bright red.</summary>
    void Edged(DrawingContext d, string s, double size, double x, Rect r, Typeface f, bool right = false, double max = 0) { var dark = B("#160405", .5); foreach (var (ox, oy) in new[] { (-1.0, 0.0), (1, 0), (0, -1), (0, 1) }) Put(d, s, size, dark, x + ox, r.Y + oy, r.Height, f, right, max); }

    static readonly Brush glowShine = Shine();
    static Brush Shine() { var b = new LinearGradientBrush(Color.FromArgb(110, 255, 220, 220), Color.FromArgb(0, 255, 120, 120), 90); b.Freeze(); return b; }
    void DrawGlow(DrawingContext d, Rect r)
    {
        double t = double.IsNaN(GlowAt) ? Environment.TickCount64 / 1000.0 : GlowAt, k = .5 - .5 * Math.Cos(t / GlowBeat * 2 * Math.PI);
        var life = new Rect(r.X, r.Y, Math.Max(4, r.Width * View.BossLife), r.Height); var halo = B("#FF2438", .07 + .06 * k);
        for (int i = 7; i >= 1; i--) d.DrawRoundedRectangle(halo, null, Rect.Inflate(life, i, i), 4 + i, 4 + i);
        d.DrawRoundedRectangle(B("#1C0B0E", .97), null, r, 4, 4);
        d.DrawRoundedRectangle(B(Color.FromRgb((byte)(224 + 31 * k), (byte)(24 + 34 * k), (byte)(44 + 28 * k))), null, life, 4, 4);
        d.DrawRoundedRectangle(glowShine, null, new Rect(life.X, life.Y, life.Width, 8), 4, 4);
    }
}
