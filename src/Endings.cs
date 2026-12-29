using System.Windows;
using System.Windows.Media;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>How an icon shows that its buff runs out: some tell the time left all along, and all of them get lively in the last seconds.</summary>
public partial class TrackPanel
{
    public const int Blinks = 0, Clock = 1, Ring = 2, Beat = 3, Drain = 4, Fire = 5;
    public static string[] EndingNames => new[] { T("Parpadeo", "Blink"), T("Reloj", "Clock"), T("Aro", "Ring"), T("Latido", "Heartbeat"), T("Se vacía", "Drains"), T("Fuego", "Fire") };
    public static string[] EndingHelp => new[]
    {
        T("El borde parpadea en rojo al final.", "The border blinks red at the end."), T("Se oscurece como un reloj y al final se pone rojo.", "It darkens like a clock and turns red at the end."),
        T("Un aro de color se va gastando: verde, amarillo y rojo.", "A colored ring is used up: green, yellow and red."), T("Al final el ícono late en rojo, como un corazón.", "At the end the icon beats in red, like a heart."),
        T("Se vacía de arriba abajo y al final se pone rojo.", "It empties from top to bottom and turns red at the end."), T("Al final el ícono arde.", "At the end the icon burns."),
    };
    /// <summary>The clock of the effects; pictures and tests set their own.</summary>
    public static Func<long> Time = () => Environment.TickCount64;

    long setAt;
    /// <summary>The last seconds, for a buff that has none chosen: three, or less if it is short.</summary>
    public static double LastSeconds(double total) => total > 0 ? Math.Min(3, total * .3) : 3;
    /// <summary>The cell as it is at this instant: the time goes on between one update and the next.</summary>
    Cell Now(Cell c)
    {
        if (Style.Bars)
        {
            if (!Runs(c)) return c;
            double to = Math.Max(0, c.Left - Math.Max(0, Time() - setAt) / 1000.0);
            return c with { Below = Tracking.Seconds(to), Fill = Math.Clamp(to / c.Total, .0001, 1), Warn = c.Warn || !c.Skill && c.Last > 0 && to <= c.Last };
        }
        if (Style.Ending == Blinks && !Style.Rings || c.Skill || c.Dim || c.Left < 0 || c.Total <= 0 && Style.Rings) return c;
        double left = Math.Max(0, c.Left - Math.Max(0, Time() - setAt) / 1000.0);
        return c with { Below = Tracking.Seconds(left), Fill = c.Total > 0 ? Math.Clamp(left / c.Total, .0001, 1) : 1, Warn = Style.Ending == Blinks ? c.Warn || c.Last > 0 && left <= c.Last : left <= (c.Last > 0 ? c.Last : LastSeconds(c.Total)) };
    }
    /// <summary>Something that should be on the target and is not.</summary>
    bool Lacks(Cell c) => !Style.Bars && (Style.Ending != Blinks || Style.Rings) && !c.Skill && c.Dim && c.Warn;
    /// <summary>A bar whose time is running: a buff that ends or a skill that comes back.</summary>
    static bool Runs(Cell c) => c.Left > 0 && c.Total > 0;
    /// <summary>Something on it is moving: it is worth redrawing it many times a second.</summary>
    public bool Lively => Style.Bars ? cells.Any(x => Runs(x) && x.Total <= 180) : Style.Rings ? cells.Any(x => Lacks(x) || !x.Skill && !x.Dim && Now(x) is var n && (n.Warn || Runs(n) && n.Total <= 90)) : Style.Ending != Blinks && cells.Any(x => Lacks(x) || Now(x) is var c && Fades(c) && (c.Warn || Style.Ending is Clock or Ring or Drain && c.Total is > 0 and <= 90));
    bool Fades(Cell c) => !Style.Bars && Style.Ending != Blinks && !c.Skill && !c.Dim && c.Main == null && c.Below != "" && c.Fill > 0;

    static Color C(byte r, byte g, byte b) => Color.FromRgb(r, g, b);
    static readonly Color Hot = C(255, 72, 60), Mild = C(255, 196, 60), Fresh = C(94, 230, 150);
    static SolidColorBrush See(Color c, double a) { var b = new SolidColorBrush(Color.FromArgb((byte)(255 * Math.Clamp(a, 0, 1)), c.R, c.G, c.B)); b.Freeze(); return b; }
    static Color Mix(Color a, Color b, double t) { t = Math.Clamp(t, 0, 1); return C((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t)); }
    static Color Of(Cell c) => c.Warn ? Hot : c.Fill > .5 ? Mix(Mild, Fresh, (c.Fill - .5) * 3) : Mild;
    /// <summary>A soft wave, 0 to 1.</summary>
    static double Wave(double ms) => .5 - .5 * Math.Cos(Time() % (long)ms / ms * 2 * Math.PI);
    /// <summary>Two quick knocks and a rest, like a heart.</summary>
    static double Knock()
    {
        double t = Time() % 700 / 700.0; double K(double at) { double x = (t - at) / .11; return Math.Exp(-x * x); }
        return Math.Max(K(.18), .65 * K(.46));
    }

    /// <summary>A slice of the box from its center, clockwise from the top; from and to go 0 to 1.</summary>
    static Geometry Slice(Rect r, double from, double to)
    {
        if (to - from >= .9995) return new RectangleGeometry(Rect.Inflate(r, 6, 6));
        double R = r.Width * 1.2; var m = new Point(r.X + r.Width / 2, r.Y + r.Height / 2);
        Point At(double t) => new(m.X + R * Math.Sin(t * 2 * Math.PI), m.Y - R * Math.Cos(t * 2 * Math.PI));
        var g = new StreamGeometry();
        using (var x = g.Open()) { x.BeginFigure(m, true, true); x.LineTo(At(from), false, false); x.ArcTo(At(to), new Size(R, R), 0, to - from > .5, SweepDirection.Clockwise, false, false); }
        g.Freeze(); return g;
    }

    /// <summary>Over the picture and inside its shape.</summary>
    void EndInside(DrawingContext d, Rect b, Cell c)
    {
        double s = b.Width, wave = Wave(600);
        switch (Style.Ending)
        {
            case Clock:
                if (c.Fill < 1) d.DrawGeometry(Shade, null, Slice(b, 0, 1 - c.Fill));
                if (c.Warn) d.DrawGeometry(See(Hot, .28 + .3 * wave), null, Slice(b, 1 - c.Fill, 1));
                var m = new Point(b.X + s / 2, b.Y + s / 2); double a = (1 - c.Fill) * 2 * Math.PI;
                d.DrawLine(new Pen(See(c.Warn ? Hot : Colors.White, .9), Math.Max(1, s * .035)), m, new Point(m.X + s * Math.Sin(a), m.Y - s * Math.Cos(a)));
                break;
            case Beat when c.Warn:
                var g = new RadialGradientBrush(Color.FromArgb((byte)(30 + 60 * Knock()), 255, 60, 50), Color.FromArgb((byte)(120 + 120 * Knock()), 200, 10, 20)); g.Freeze(); d.DrawRectangle(g, null, b);
                break;
            case Drain:
                double top = b.Y + s * (1 - c.Fill);
                if (c.Fill < 1) d.DrawRectangle(Shade, null, new Rect(b.X, b.Y, s, s * (1 - c.Fill)));
                if (c.Warn) d.DrawRectangle(See(Hot, .3 + .3 * wave), null, new Rect(b.X, top, s, s * c.Fill));
                if (c.Fill < 1) { d.DrawRectangle(See(Of(c), .3), null, new Rect(b.X, top - s * .04, s, s * .12)); d.DrawRectangle(See(Of(c), 1), null, new Rect(b.X, top, s, Math.Max(1.5, s * .045))); }
                break;
            case Fire when c.Warn: Flames(d, b); break;
        }
    }

    /// <summary>Flames that rise from the bottom, three layers from red to yellow, and a few sparks.</summary>
    static void Flames(DrawingContext d, Rect b)
    {
        double s = b.Width, t = Time() % 600000 / 1000.0;
        d.DrawRectangle(See(C(120, 10, 0), .3), null, b);
        foreach (var (color, high, speed, shift) in new[] { (C(230, 40, 10), .86, 5.0, 0.0), (C(255, 130, 20), .62, 6.5, 1.7), (C(255, 225, 110), .34, 8.0, 3.1) })
        {
            var g = new StreamGeometry(); const int N = 4; double w = s / N;
            using (var x = g.Open())
            {
                x.BeginFigure(new Point(b.X, b.Bottom), true, true);
                for (int i = 0; i < N; i++)
                {
                    double h = s * high * (.62 + .38 * Math.Sin(t * speed + i * 2.1 + shift)), left = b.X + i * w, lean = w * .25 * Math.Sin(t * speed * .7 + i);
                    x.LineTo(new Point(left, b.Bottom - h * .25), false, false);
                    x.QuadraticBezierTo(new Point(left + w * .1, b.Bottom - h * .7), new Point(left + w / 2 + lean, b.Bottom - h), false, false);
                    x.QuadraticBezierTo(new Point(left + w * .9, b.Bottom - h * .7), new Point(left + w, b.Bottom - h * .25), false, false);
                }
                x.LineTo(new Point(b.Right, b.Bottom), false, false);
            }
            g.Freeze(); var up = new LinearGradientBrush(Color.FromArgb(70, color.R, color.G, color.B), Color.FromArgb(235, color.R, color.G, color.B), 90); up.Freeze(); d.DrawGeometry(up, null, g);
        }
        for (int i = 0; i < 5; i++)
        {
            double p = (t * (.7 + i * .13) + i * .37) % 1, x = b.X + s * (.12 + .19 * i) + s * .06 * Math.Sin(t * 5 + i * 2);
            d.DrawEllipse(See(C(255, 215, 120), 1 - p), null, new Point(x, b.Bottom - s * p), s * .025, s * .025);
        }
    }

    /// <summary>Around the picture: the ring and the red glow of the last seconds.</summary>
    void EndAround(DrawingContext d, Rect b, Geometry shape, Cell c)
    {
        double s = b.Width, w = Math.Max(2.5, s * .085);
        if (Style.Ending == Ring)
        {
            var color = Of(c); double k = c.Warn ? Wave(500) : 0;
            d.DrawGeometry(null, new Pen(See(C(10, 12, 16), .8), w), shape);
            d.PushClip(Slice(b, 1 - c.Fill, 1));
            d.DrawGeometry(null, new Pen(See(color, .22 + .3 * k), w * 2.1), shape); d.DrawGeometry(null, new Pen(See(Mix(color, Colors.White, .35 * k), 1), w), shape);
            d.Pop(); return;
        }
        if (!c.Warn) return;
        double glow = Style.Ending switch { Beat => Knock(), Fire => .55 + .45 * Wave(330), _ => Wave(600) }; var tone = Style.Ending == Fire ? C(255, 120, 30) : Hot;
        Glow(d, shape, s, tone, glow);
    }
    static void Glow(DrawingContext d, Geometry shape, double s, Color tone, double glow)
    {
        double w = Math.Max(2.5, s * .085); d.DrawGeometry(null, new Pen(See(tone, .15 + .35 * glow), w * 2.1), shape); d.DrawGeometry(null, new Pen(See(tone, .55 + .45 * glow), w * .7), shape);
    }

    /// <summary>One icon that runs out again and again, to choose a style by seeing it.</summary>
    public static Cell Loop(Tracking.Item x, double total = 8, double red = 3)
    {
        double left = total - Time() / 1000.0 % total;
        return new(x?.Icon ?? "", x?.Name ?? "Buff", "", Tracking.Seconds(left), left / total, left <= red, false, false, false);
    }
}
