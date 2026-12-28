using System.Windows;
using System.Windows.Media;

namespace LalaOverlay;

/// <summary>Icons, round or square, with their time as a ring around them, and in the middle how many there are.</summary>
public partial class TrackPanel
{
    public const string RingColor = "#5CC8F2";
    /// <summary>The Phantom Arrows: the buff that says how many go out, and the time until the next ones.</summary>
    public const int ArrowsOut = 3002411, ArrowsBack = 3002412;
    static readonly Dictionary<int, string> Tones = new() { [3051571] = "#FFC94D", [ArrowsBack] = "#FF6FA8", [3002541] = "#FF6FA8" };
    /// <summary>A few buffs have their own color in the ring.</summary>
    public static Cell Toned(Cell c, Tracking.Item it, Tracking.Bar b) => it.Id == ArrowsBack && c.Main != null && (!b.Rings || b.Bars) ? c with { Main = null, Corner = c.Main } : b.Rings && !b.Bars && c.Tone == null && !it.IsSkill && Tones.TryGetValue(it.Id, out var t) ? c with { Tone = t } : c;
    /// <summary>The arrows on a bar: how many went out the last time, and the ring fills until the next ones.</summary>
    public static Cell Arrows(Tracking.Item it, int count, double left, double total) =>
        new(it.Icon, it.Shown, "", left > 0 ? Tracking.Seconds(left) : "", left > 0 && total > 0 ? Math.Clamp(left / total, 0, 1) : 0, false, false, left <= 0, true, Left: left, Total: total, Main: count > 0 ? count.ToString() : null);

    /// <summary>A point of the border of a rounded square, from the middle of the top and clockwise; t goes 0 to 1.</summary>
    static Point Border(Point m, double r, double k, double t)
    {
        double side = 2 * (r - k), bend = Math.PI * k / 2, one = side + bend, at = t * 4 * one + side / 2; int q = (int)(at / one) % 4; double u = at % one, x, y;
        if (u <= side) { x = u - side / 2; y = -r; } else { double a = (u - side) / k; x = side / 2 + k * Math.Sin(a); y = -r + k - k * Math.Cos(a); }
        return q switch { 0 => new(m.X + x, m.Y + y), 1 => new(m.X - y, m.Y + x), 2 => new(m.X - x, m.Y - y), _ => new(m.X + y, m.Y - x) };
    }
    void DrawRing(DrawingContext d, Rect b, Cell c, double dpi)
    {
        double s = b.Width, thick = s * .085, r = s / 2 - thick / 2 - s * .035; var mid = new Point(b.X + s / 2, b.Y + s / 2); bool lacks = c.Dim && c.Warn && !c.Skill, red = c.Warn && !c.Dim, fades = Fades(c), beats = fades && red && Style.Ending == Beat;
        var tone = red ? Hot : fades && Style.Ending == Ring ? Of(c) : (Color)ColorConverter.ConvertFromString(c.Tone is null or Sigils.Gray ? c.Skill && c.Ready ? "#5EE696" : RingColor : c.Tone);
        bool whole = !c.Dim && (c.Skill ? c.Fill <= 0 : c.Left < 0 && c.Fill >= 1); double part = c.Dim && !c.Skill ? 0 : whole ? 1 : Math.Clamp(c.Skill ? 1 - c.Fill : c.Fill, 0, 1);
        if (beats) { double k = 1 + .09 * Knock(); d.PushTransform(new ScaleTransform(k, k, mid.X, mid.Y)); }
        double bent = s * .15; void Around(Brush fill, Pen pen, double rr) { if (Style.Round) d.DrawEllipse(fill, pen, mid, rr, rr); else { double k = Math.Max(1, bent - (r - rr)); d.DrawRoundedRectangle(fill, pen, new Rect(mid.X - rr, mid.Y - rr, rr * 2, rr * 2), k, k); } }
        void Shine(Color color, double a) { foreach (double wide in new[] { 2.9, 2.0 }) Around(null, new Pen(See(color, a), thick * wide), r); }
        if (lacks) Shine(Hot, .12 + .28 * Wave(1100));
        else if (red) Shine(Style.Ending == Fire ? C(255, 120, 30) : Hot, .1 + .3 * (Style.Ending == Beat ? Knock() : Wave(500)));
        else if (whole && (c.Skill && c.Ready || c.Tone != null && c.Tone != Sigils.Gray)) Shine(tone, .22); // it is there to be used
        Around(See(C(20, 22, 27), .86), new Pen(See(C(8, 9, 12), .92), thick * 1.55), r);
        double inner = r - thick * .75; var place = new Rect(mid.X - inner, mid.Y - inner, inner * 2, inner * 2);
        string count = c.Main ?? (c.Corner != "" ? c.Corner : null), time = c.Below != "" && !Style.NoTime ? c.Below : null; bool within = Style.Inside && time != null;
        d.PushClip(Style.Round ? new EllipseGeometry(mid, inner, inner) : new RectangleGeometry(place, s * .09, s * .09)); d.PushOpacity(c.Dim ? .34 : count != null || within ? .62 : 1);
        var img = IconStore.Get(c.Icon); if (img != null) d.DrawImage(img, place); else Label(d, Short(c.Name), mid.X, mid.Y - s * .17, s * .26, Ink, false, dpi);
        d.Pop(); if (fades) EndInside(d, place, c); d.Pop();
        bool off = red && Style.Ending == Blinks && Environment.TickCount64 / 250 % 2 != 0;
        Around(null, new Pen(See(lacks ? Hot : tone, lacks ? .75 : .2), thick), r);
        var line = new Pen(See(tone, off ? .35 : 1), thick) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        if (part >= .999) Around(null, line, r);
        else if (part > .004)
        {
            double a = part * Math.PI * 2; var arc = new StreamGeometry(); using (var g = arc.Open()) if (!Style.Round) { int n = Math.Max(2, (int)(part * 100)); g.BeginFigure(Border(mid, r, bent, 0), false, false); for (int i = 1; i <= n; i++) g.LineTo(Border(mid, r, bent, part * i / n), true, true); } else { g.BeginFigure(new Point(mid.X, mid.Y - r), false, false); g.ArcTo(new Point(mid.X + Math.Sin(a) * r, mid.Y - Math.Cos(a) * r), new Size(r, r), 0, part > .5, SweepDirection.Clockwise, true, false); }
            arc.Freeze(); d.DrawGeometry(null, line, arc);
        }
        void Middle(string t, double at, double size, Brush ink) { double z = s * Math.Min(size, 1.5 / Math.Max(1, t.Length + (t.Length > 3 ? .6 : 0))); Label(d, t, mid.X, mid.Y + s * at - z * .665, z, ink, false, dpi); }
        var late = red && !(fades && Style.Ending is Beat or Fire or Clock or Drain) ? Red : Ink;
        if (within && count != null) { Middle(time, -.1, .3, late); Middle(count, .2, .27, Gold); }
        else if (within) Middle(time, 0, .38, late);
        else if (count != null) Middle(count, 0, .44, Ink);
        if (time != null && !within) Label(d, time, mid.X, b.Bottom, s * .32, red ? Red : Ink, false, dpi);
        if (beats) d.Pop();
    }
}
